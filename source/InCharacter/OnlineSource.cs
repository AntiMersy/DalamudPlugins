using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InCharacter;

/// <summary>A paid service that is asked in the same way as DeepSeek.</summary>
/// <param name="Site">Where the account is, for what the player has to do there.</param>
internal sealed record OnlineService(string Name, Uri Address, string Site)
{
    internal static readonly OnlineService DeepSeek = new("DeepSeek", new Uri("https://api.deepseek.com/chat/completions"), "platform.deepseek.com");
    internal static readonly OnlineService TokenHarbor = new("Token Harbor", new Uri("https://tokenharbor.ai/v1/chat/completions"), "tokenharbor.ai");
}

/// <summary>Lets an online service write the replies, with the player's own API key.</summary>
/// <param name="settings">Reads what the player chose for this service.</param>
internal sealed class OnlineSource(OnlineService service, Func<OnlineSettings> settings) : IReplySource, IDisposable
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(90) };

    public async Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel)
    {
        var chosen = settings();
        if (Channels.GroupOf(request.Target.Kind) == ChatGroup.Tells && !chosen.SendTells)
            throw new ReplyException($"This is a private tell, and those are not sent to {service.Name}. You can allow it in the settings under Source.");

        var key = Configuration.Unprotect(chosen.ProtectedKey) ?? throw new ReplyException($"{service.Name} needs your API key. Enter it in the settings under Source.");
        if (chosen.Model.Trim().Length == 0) throw new ReplyException($"Choose a model for {service.Name} in the settings under Source.");

        try
        {
            var (status, text) = await Send(Body(request, chosen.Model.Trim(), false), key, cancel).ConfigureAwait(false);

            // Not every model knows the extra settings. The replies can also be read without them.
            if (status is 400 or 422) (status, text) = await Send(Body(request, chosen.Model.Trim(), true), key, cancel).ConfigureAwait(false);
            if (status is < 200 or > 299) throw Refused(status, text);

            using var json = JsonDocument.Parse(text);
            var choice = json.RootElement.GetProperty("choices")[0];
            var reason = choice.TryGetProperty("finish_reason", out var finish) ? finish.GetString() : null;
            if (reason == "content_filter") throw new ReplyException($"{service.Name} did not want to answer this one. Try another line or a different wish.");
            if (reason == "length") throw new ReplyException("The answer was cut off. Try again.");
            return Prompt.Read(choice.GetProperty("message").GetProperty("content").GetString() ?? string.Empty, request);
        }
        catch (HttpRequestException e)
        {
            throw new ReplyException($"{service.Name} could not be reached. Check your internet connection.", e);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new ReplyException($"{service.Name} gave an answer that could not be read. Try again.", e);
        }
    }

    public void Dispose() => http.Dispose();

    private static Dictionary<string, object> Body(ReplyRequest request, string model, bool plain)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = model,
            ["stream"] = false,
            ["messages"] = new[]
            {
                new { role = "system", content = Prompt.System(request) },
                new { role = "user", content = Prompt.User(request) },
            },

            // A model that thinks first needs room for that too.
            ["max_tokens"] = plain ? 16000 : 4000,
        };
        if (plain) return body;

        // Thinking first makes a short chat reply slower and costs more.
        body["thinking"] = new { type = "disabled" };
        body["response_format"] = new { type = "json_object" };
        return body;
    }

    private async Task<(int Status, string Text)> Send(Dictionary<string, object> body, string key, CancellationToken cancel)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, service.Address) { Content = JsonContent.Create(body) };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await http.SendAsync(message, cancel).ConfigureAwait(false);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
    }

    private ReplyException Refused(int status, string answer)
    {
        var problem = status switch
        {
            401 => $"{service.Name} did not accept the API key. Check it in the settings under Source.",
            402 => $"Your {service.Name} account has no balance left. Top it up at {service.Site}.",
            429 => $"{service.Name} got too many requests, or a free allowance is used up. Wait a moment and try again.",
            >= 500 => $"{service.Name} is busy or down right now. Try again in a moment.",
            _ => $"{service.Name} did not accept the request ({status}).",
        };
        if (Reason(answer) is { } reason) problem += $" It says: {reason}";
        return new ReplyException(problem, new HttpRequestException(answer[..Math.Min(answer.Length, 500)]));
    }

    /// <summary>What the service itself says is wrong.</summary>
    private static string? Reason(string answer)
    {
        try
        {
            using var json = JsonDocument.Parse(answer);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("error", out var error)) return null;
            if (error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message)) error = message;
            if (error.ValueKind != JsonValueKind.String) return null;
            var text = Sender.Clean(error.GetString()!);
            return text.Length == 0 ? null : text[..Math.Min(text.Length, 200)];
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
