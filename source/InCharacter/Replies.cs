using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace InCharacter;

/// <summary>Everything a source needs to write replies.</summary>
/// <param name="Self">The name of the player's character.</param>
/// <param name="FullName">The name of the player's character in the game, as it is in the lines.</param>
/// <param name="Kind">What the game knows about the character, such as the race.</param>
/// <param name="Lines">The conversation, oldest first.</param>
/// <param name="Target">The line to answer.</param>
/// <param name="Wish">What the player wants to happen in the reply. Can be empty.</param>
internal sealed record ReplyRequest(
    string Self,
    string FullName,
    string Kind,
    string Pronouns,
    Character Character,
    string Place,
    IReadOnlyList<ChatLine> Lines,
    ChatLine Target,
    IReadOnlyList<Tone> Tones,
    Writing Writing,
    Length Length,
    string Wish);

internal sealed record Reply(Tone Tone, string Text);

internal interface IReplySource
{
    /// <exception cref="ReplyException">With a text for the player when it does not work out.</exception>
    Task<List<Reply>> Write(ReplyRequest request, CancellationToken cancel);
}

/// <summary>Something went wrong that the player can read about and often do something about.</summary>
internal sealed class ReplyException(string message, Exception? inner = null) : Exception(message, inner);
