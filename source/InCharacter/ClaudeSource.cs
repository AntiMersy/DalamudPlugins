using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace InCharacter;

/// <summary>Lets Claude write the replies, with the player's own API key.</summary>
internal sealed class ClaudeSource(Configuration config) : IReplySource
{
    /// <summary>The models to choose from. The cost is an estimate for one press of the button with 20 lines of chat.</summary>
    internal static readonly (string Id, string Name, string Cost)[] Models =
    [
        ("claude-opus-5-6", "Claude Opus 5.6", "best writing, about 1 to 2 US cents each time"),
        ("claude-sonnet-5-6", "Claude Sonnet 5.6", "about half the price of Opus"),
        ("claude-haiku-5-5", "Claude Haiku 5.5", "fast and simple, far below 1 cent each time"),
    ];

    private AnthropicClient? client;
    private string? clientKey;

    public async Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel)
    {
        if (Channels.GroupOf(request.Target.Kind) == ChatGroup.Tells && !config.SendTellsToClaude)
            throw new ReplyException("This is a private tell, and those are not sent to Claude. You can allow it in the settings under Source.");

        var key = Configuration.Unprotect(config.ProtectedKey) ?? throw new ReplyException("Claude needs your API key. Enter it in the settings under Source.");
        if (client == null || clientKey != key)
        {
            client = new AnthropicClient { ApiKey = key, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 1 };
            clientKey = key;
        }

        // Haiku is the one model here that has no other model to fall back on when it declines.
        var canFallBack = !config.ClaudeModel.Contains("haiku", StringComparison.Ordinal);
        var parameters = new MessageCreateParams
        {
            Model = config.ClaudeModel,
            MaxTokens = 8000,
            System = Prompt.System(request),
            Messages = [new BetaUserMessageParam { Content = Prompt.User(request) }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Low,
                Format = new BetaJsonOutputFormat { Schema = Prompt.Schema(request) },
            },
        };
        if (canFallBack) parameters = parameters with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };

        BetaMessage message;
        try
        {
            message = await client.Beta.Messages.Create(parameters, cancel).ConfigureAwait(false);
        }
        catch (AnthropicUnauthorizedException e)
        {
            throw new ReplyException("Claude did not accept the API key. Check it in the settings under Source.", e);
        }
        catch (AnthropicPaymentRequiredException e)
        {
            throw new ReplyException("Your Claude Console account has no credit left.", e);
        }
        catch (AnthropicRateLimitException e)
        {
            throw new ReplyException("Claude got too many requests. Wait a moment and try again.", e);
        }
        catch (Anthropic5xxException e)
        {
            throw new ReplyException("Claude is busy or down right now. Try again in a moment.", e);
        }
        catch (AnthropicApiException e)
        {
            throw new ReplyException(e.Message.Contains("credit balance", StringComparison.OrdinalIgnoreCase)
                ? "Your Claude Console account has no credit left."
                : $"Claude did not accept the request ({(int)e.StatusCode}). The log has the details.", e);
        }
        catch (AnthropicIOException e)
        {
            throw new ReplyException("Claude could not be reached. Check your internet connection.", e);
        }

        if (message.StopReason == "refusal") throw new ReplyException("Claude did not want to answer this one. Try another line or a different wish.");
        if (message.StopReason != "end_turn") throw new ReplyException("Claude's answer was cut off. Try again.");
        var text = message.Content.Select(b => b.Value).OfType<BetaTextBlock>().LastOrDefault()?.Text ?? string.Empty;
        return Prompt.Read(text, request);
    }
}
