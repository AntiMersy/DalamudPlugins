using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InCharacter;

/// <summary>Lets DeepSeek write the replies, with the player's own API key.</summary>
internal sealed class DeepSeekSource(Configuration config) : IReplySource, IDisposable
{
    /// <summary>DeepSeek's name for its current Flash model, which is V4.1 Flash. Newer versions take over the same name.</summary>
    private const string Model = "deepseek-flash";

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>Only a test uses another address.</summary>
    internal Uri Address { get; init; } = new("https://api.deepseek.com/chat/completions");

    public async Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel)
    {
        if (Channels.GroupOf(request.Target.Kind) == ChatGroup.Tells && !config.SendTellsToDeepSeek)
            throw new ReplyException("This is a private tell, and those are not sent to DeepSeek. You can allow it in the settings under Source.");

        var key = Configuration.Unprotect(config.ProtectedDeepSeekKey) ?? throw new ReplyException("DeepSeek needs your API key. Enter it in the settings under Source.");
        var body = new
        {
            model = Model,
            stream = false,
            max_tokens = 4000,
            temperature = 1.0,

            // Thinking first makes a short chat reply slower and costs more.
            thinking = new { type = "disabled" },
            messages = new[]
            {
                new { role = "system", content = Prompt.System(request) },
                new { role = "user", content = Prompt.User(request) },
            },
            response_format = new { type = "json_object" },
        };

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, Address) { Content = JsonContent.Create(body) };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var response = await http.SendAsync(message, cancel).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw Refused((int)response.StatusCode, text);

            using var json = JsonDocument.Parse(text);
            var choice = json.RootElement.GetProperty("choices")[0];
            var reason = choice.GetProperty("finish_reason").GetString();
            if (reason == "content_filter") throw new ReplyException("DeepSeek did not want to answer this one. Try another line or a different wish.");
            if (reason != "stop") throw new ReplyException("DeepSeek's answer was cut off. Try again.");
            return Prompt.Read(choice.GetProperty("message").GetProperty("content").GetString() ?? string.Empty, request);
        }
        catch (HttpRequestException e)
        {
            throw new ReplyException("DeepSeek could not be reached. Check your internet connection.", e);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new ReplyException("DeepSeek gave an answer that could not be read. Try again.", e);
        }
    }

    public void Dispose() => http.Dispose();

    private static ReplyException Refused(int status, string answer) => new(status switch
    {
        401 => "DeepSeek did not accept the API key. Check it in the settings under Source.",
        402 => "Your DeepSeek account has no balance left. Top it up at platform.deepseek.com.",
        429 => "DeepSeek got too many requests. Wait a moment and try again.",
        >= 500 => "DeepSeek is busy or down right now. Try again in a moment.",
        _ => $"DeepSeek did not accept the request ({status}). The log has the details.",
    }, new HttpRequestException(answer[..Math.Min(answer.Length, 500)]));
}
