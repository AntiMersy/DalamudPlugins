using System;
using System.Linq;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace InCharacter;

/// <summary>Puts a line in the game's chat, as if it was typed there.</summary>
internal static unsafe class Sender
{
    /// <summary>The most bytes the game takes in one line, with the command.</summary>
    internal const int MostBytes = 500;

    /// <summary>What a player can type. The game takes everything else out of the line.</summary>
    private const AllowedEntities Typeable = AllowedEntities.UppercaseLetters | AllowedEntities.LowercaseLetters
        | AllowedEntities.Numbers | AllowedEntities.SpecialCharacters | AllowedEntities.CharacterList | AllowedEntities.OtherCharacters
        | AllowedEntities.Payloads | AllowedEntities.Unknown9 | AllowedEntities.CJK;

    /// <summary>Signs that models like and the game may not take, with what is typed instead.</summary>
    private static readonly (string Fancy, string Plain)[] Signs =
        [("\u2018", "'"), ("\u2019", "'"), ("\u201C", "\""), ("\u201D", "\""), ("\u2013", "-"), ("\u2014", " - "), ("\u2026", "...")];

    /// <summary>Makes one line of a text, without signs that cannot be typed.</summary>
    internal static string Clean(string text)
    {
        foreach (var (fancy, plain) in Signs) text = text.Replace(fancy, plain, StringComparison.Ordinal);
        var clean = new StringBuilder(text.Length);
        foreach (var c in text.Select(c => char.IsWhiteSpace(c) ? ' ' : c))
        {
            if (char.IsControl(c) || (c == ' ' && (clean.Length == 0 || clean[^1] == ' '))) continue;
            clean.Append(c);
        }

        return clean.ToString().TrimEnd();
    }

    /// <summary>The whole line. It always starts with the command of a channel, so the text can never be a command itself.</summary>
    internal static string Line(SendTarget target, string text) => $"{target.Prefix} {Clean(text)}";

    internal static int Size(SendTarget target, string text) => Encoding.UTF8.GetByteCount(Line(target, text));

    internal static void Send(SendTarget target, string text)
    {
        if (Clean(text).Length == 0 || Size(target, text) > MostBytes) return;
        var line = Line(target, text);
        Service.Framework.RunOnFrameworkThread(() =>
        {
            var module = UIModule.Instance();
            if (module == null || !Service.ClientState.IsLoggedIn) return;
            var message = Utf8String.FromString(line);
            message->SanitizeString(Typeable, null);
            module->ProcessChatBoxEntry(message);
            message->Dtor(true);
        });
    }
}
