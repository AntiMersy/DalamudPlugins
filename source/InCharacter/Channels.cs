using System.Collections.Generic;
using Dalamud.Game.Text;

namespace InCharacter;

/// <summary>The channels that are switched on and off together.</summary>
public enum ChatGroup
{
    Say,
    Emotes,
    Yell,
    Tells,
    Party,
    Alliance,
    FreeCompany,
    Linkshells,
    CrossLinkshells,
}

/// <summary>Where a reply goes.</summary>
/// <param name="Name">What the player sees.</param>
/// <param name="Prefix">The command that goes before the text.</param>
internal sealed record SendTarget(string Name, string Prefix);

internal static class Channels
{
    internal static readonly (ChatGroup Value, string Name)[] Groups =
    [
        (ChatGroup.Say, "Say"),
        (ChatGroup.Emotes, "Emotes"),
        (ChatGroup.Yell, "Yell and shout"),
        (ChatGroup.Tells, "Tells"),
        (ChatGroup.Party, "Party"),
        (ChatGroup.Alliance, "Alliance"),
        (ChatGroup.FreeCompany, "Free company"),
        (ChatGroup.Linkshells, "Linkshells"),
        (ChatGroup.CrossLinkshells, "Cross-world linkshells"),
    ];

    internal static readonly SendTarget Say = new("Say", "/say");
    internal static readonly SendTarget Emote = new("Emote", "/em");

    /// <summary>What can always be chosen next to the channel of the line that is answered.</summary>
    internal static readonly SendTarget[] Always = [Say, Emote, new("Yell", "/yell"), new("Party", "/party")];

    private static readonly Dictionary<XivChatType, (ChatGroup Group, SendTarget Target)> Known = Build();

    internal static ChatGroup? GroupOf(XivChatType kind)
        => kind is XivChatType.TellIncoming or XivChatType.TellOutgoing ? ChatGroup.Tells
            : Known.TryGetValue(kind, out var channel) ? channel.Group : null;

    /// <summary>Say, emotes, yell and shout are one conversation, because they are all heard by who stands nearby.</summary>
    internal static bool IsNearby(XivChatType kind)
        => GroupOf(kind) is ChatGroup.Say or ChatGroup.Emotes or ChatGroup.Yell;

    /// <summary>Two lines with the same scene belong to the same conversation.</summary>
    internal static string SceneOf(ChatLine line)
        => IsNearby(line.Kind) ? "nearby"
            : GroupOf(line.Kind) == ChatGroup.Tells ? $"tell {line.Partner}@{line.World}"
            : ReplyTo(line, false).Prefix;

    internal static SendTarget ReplyTo(ChatLine line, bool asEmote)
    {
        if (GroupOf(line.Kind) == ChatGroup.Tells)
            return new SendTarget($"Tell to {line.Partner}", line.World is { } world ? $"/tell {line.Partner}@{world}" : $"/tell {line.Partner}");
        if (asEmote && IsNearby(line.Kind)) return Emote;
        return Known.TryGetValue(line.Kind, out var channel) ? channel.Target : Say;
    }

    private static Dictionary<XivChatType, (ChatGroup Group, SendTarget Target)> Build()
    {
        var party = new SendTarget("Party", "/party");
        var known = new Dictionary<XivChatType, (ChatGroup, SendTarget)>
        {
            [XivChatType.Say] = (ChatGroup.Say, Say),
            [XivChatType.CustomEmote] = (ChatGroup.Emotes, Say),
            [XivChatType.StandardEmote] = (ChatGroup.Emotes, Say),
            [XivChatType.Yell] = (ChatGroup.Yell, new("Yell", "/yell")),
            [XivChatType.Shout] = (ChatGroup.Yell, new("Shout", "/shout")),
            [XivChatType.Party] = (ChatGroup.Party, party),
            [XivChatType.CrossParty] = (ChatGroup.Party, party),
            [XivChatType.Alliance] = (ChatGroup.Alliance, new("Alliance", "/alliance")),
            [XivChatType.FreeCompany] = (ChatGroup.FreeCompany, new("Free company", "/freecompany")),
            [XivChatType.CrossLinkShell1] = (ChatGroup.CrossLinkshells, new("Cross-world linkshell 1", "/cwlinkshell1")),
        };
        for (var i = 0; i < 8; i++)
            known[XivChatType.Ls1 + (ushort)i] = (ChatGroup.Linkshells, new($"Linkshell {i + 1}", $"/linkshell{i + 1}"));
        for (var i = 0; i < 7; i++)
            known[XivChatType.CrossLinkShell2 + (ushort)i] = (ChatGroup.CrossLinkshells, new($"Cross-world linkshell {i + 2}", $"/cwlinkshell{i + 2}"));
        return known;
    }
}
