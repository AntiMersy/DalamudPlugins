using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InCharacter;

/// <summary>Lets a model on this PC write the replies. Ollama and LM Studio both understand these requests.</summary>
internal sealed class LocalSource(Configuration config) : IReplySource, IDisposable
{
    // The first request also loads the model, which can take a while.
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(3) };

    public async Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel)
    {
        var model = config.LocalModel;
        if (model.Length == 0) model = (await Models(cancel).ConfigureAwait(false)).FirstOrDefault() ?? throw new ReplyException("There is no model yet. Download one in Ollama or LM Studio first.");

        var body = new
        {
            model,
            stream = false,
            temperature = 0.9,
            max_tokens = 4000,
            messages = new[]
            {
                new { role = "system", content = Prompt.System(request) },
                new { role = "user", content = Prompt.User(request) },
            },
            response_format = new
            {
                type = "json_schema",
                json_schema = new { name = "replies", strict = true, schema = Prompt.Schema(request) },
            },
        };
        using var json = await Send(() => http.PostAsJsonAsync(Address("chat/completions"), body, cancel), cancel).ConfigureAwait(false);
        try
        {
            return Prompt.Read(json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty, request);
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new ReplyException("The program at this address gave an answer that could not be read.", e);
        }
    }

    /// <summary>The names of the models that are installed.</summary>
    internal async Task<List<string>> Models(CancellationToken cancel)
    {
        using var json = await Send(() => http.GetAsync(Address("models"), cancel), cancel).ConfigureAwait(false);
        if (!json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
        return data.EnumerateArray()
            .Select(m => m.TryGetProperty("id", out var id) ? id.GetString() : null)
            .OfType<string>()
            .Where(id => !id.Contains("embed", StringComparison.OrdinalIgnoreCase))
            .Order()
            .ToList();
    }

    public void Dispose() => http.Dispose();

    private static async Task<JsonDocument> Send(Func<Task<HttpResponseMessage>> send, CancellationToken cancel)
    {
        try
        {
            using var response = await send().ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new ReplyException($"The model program answered with an error ({(int)response.StatusCode}). {text[..Math.Min(text.Length, 200)]}");
            return JsonDocument.Parse(text);
        }
        catch (HttpRequestException e)
        {
            throw new ReplyException("No model program was found at this address. Is Ollama or LM Studio running?", e);
        }
        catch (JsonException e)
        {
            throw new ReplyException("The program at this address is not Ollama or LM Studio.", e);
        }
    }

    private Uri Address(string path)
    {
        var address = config.LocalAddress.Trim().TrimEnd('/');
        if (address.EndsWith("/v1", StringComparison.Ordinal)) address = address[..^3];
        return Uri.TryCreate($"{address}/v1/{path}", UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri
            : throw new ReplyException("The address of the model program is not right. Ollama uses http://localhost:11434.");
    }
}
