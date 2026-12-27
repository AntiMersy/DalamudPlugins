using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace InCharacter;

/// <summary>Picks from the written replies. Works without a model and without internet.</summary>
internal sealed class PhraseSource : IReplySource
{
    /// <summary>The last ones that were shown, so pressing the button again gives something new.</summary>
    private readonly Dictionary<(Topic, Tone), int> used = [];

    public Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel)
    {
        var topic = TopicOf(request.Target.Text);
        return Task.FromResult(request.Tones.Select(tone => new Reply(tone, Pick(topic, tone, request))).ToList());
    }

    internal static Topic TopicOf(string text)
    {
        foreach (var (topic, words) in Phrases.Signs)
        {
            if (words.Any(w => Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(w)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))) return topic;
        }

        return text.Contains('?') ? Topic.Question : Topic.Any;
    }

    private string Pick(Topic topic, Tone tone, ReplyRequest request)
    {
        var choices = Phrases.All[(topic, tone)];
        lock (used)
        {
            var next = used.TryGetValue((topic, tone), out var last) ? (last + 1) % choices.Length : Random.Shared.Next(choices.Length);
            used[(topic, tone)] = next;
            return Write(choices[next], request);
        }
    }

    internal static string Write((string Action, string Speech) phrase, ReplyRequest request)
    {
        var action = Fill(phrase.Action, request);
        var speech = Fill(phrase.Speech, request);
        return request.Writing switch
        {
            Writing.Speech => speech,
            Writing.Emote => $"{action}. \"{speech}\"",
            _ => $"*{action}* {speech}",
        };
    }

    private static string Fill(string text, ReplyRequest request)
        => text.Replace("{name}", Prompt.FirstName(request.Target.Speaker), StringComparison.Ordinal)
            .Replace("{their}", Phrases.Their(request.Pronouns), StringComparison.Ordinal)
            .Replace("{them}", Phrases.Them(request.Pronouns), StringComparison.Ordinal);
}
