using System;
using Dalamud.Game.Text;

namespace InCharacter;

/// <summary>One line of chat.</summary>
/// <param name="Speaker">Who wrote it.</param>
/// <param name="Partner">The other person in a tell, also when the player wrote it. Otherwise the same as the speaker.</param>
/// <param name="World">The home world of the partner, when it is known.</param>
internal sealed record ChatLine(XivChatType Kind, string Speaker, string Partner, string? World, string Text, bool Mine)
{
    internal DateTime Time { get; } = DateTime.Now;

    /// <summary>The line as a sentence, such as: Name: "Hello."</summary>
    /// <param name="nameOf">Turns a full name into the one to use.</param>
    internal string Describe(Func<string, string> nameOf)
    {
        // The game writes the whole sentence of its own emotes, and only the part after the name of written ones.
        if (Kind == XivChatType.StandardEmote) return Text.Replace(Speaker, nameOf(Speaker), StringComparison.Ordinal);
        if (Kind != XivChatType.CustomEmote) return $"{nameOf(Speaker)}: {Text}";
        var action = Text.StartsWith(Speaker, StringComparison.Ordinal) ? Text[Speaker.Length..].TrimStart() : Text;
        return $"{nameOf(Speaker)} {action}";
    }
}
