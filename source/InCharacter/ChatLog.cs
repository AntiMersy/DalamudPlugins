using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;

namespace InCharacter;

/// <summary>Remembers the last lines of the channels that are read. Nothing is written to disk.</summary>
internal sealed class ChatLog : IDisposable
{
    private const int MostLines = 200;

    private readonly Configuration config;
    private readonly List<ChatLine> lines = [];

    internal ChatLog(Configuration config)
    {
        this.config = config;
        Service.Chat.ChatMessageUnhandled += OnMessage;
        Service.ClientState.Logout += OnLogout;
    }

    internal event Action<ChatLine>? Added;

    internal event Action? Cleared;

    internal IReadOnlyList<ChatLine> Lines => lines;

    internal void Clear()
    {
        lines.Clear();
        Cleared?.Invoke();
    }

    /// <summary>The last lines of the conversation this line is part of, oldest first, with the line itself among them.</summary>
    internal static List<ChatLine> Conversation(IReadOnlyList<ChatLine> lines, ChatLine line, int count)
    {
        var scene = Channels.SceneOf(line);
        var all = lines.Where(l => Channels.SceneOf(l) == scene).ToList();
        var at = all.IndexOf(line);
        if (at < 0) return [line];

        // The line can be an old one. What came after it matters too, but never at the cost of the line itself.
        var start = Math.Clamp(all.Count - count, 0, at);
        return all.GetRange(start, Math.Min(count, all.Count - start));
    }

    public void Dispose()
    {
        Service.Chat.ChatMessageUnhandled -= OnMessage;
        Service.ClientState.Logout -= OnLogout;
    }

    private void OnLogout(int type, int code) => Clear();

    private void OnMessage(IChatMessage message)
    {
        if (Channels.GroupOf(message.LogKind) is not { } group || !config.Channels.Contains(group)) return;
        var text = message.Message.TextValue.Trim();
        if (text.Length == 0) return;

        var own = Service.Player.CharacterName;
        var (name, world) = ReadName(message.Sender);
        var mine = message.LogKind == XivChatType.TellOutgoing
            || message.SourceKind == XivChatRelationKind.LocalPlayer
            || (world == null && name == own);

        // A busy place is full of the game's own emotes. Only those that have to do with the player say something.
        if (message.LogKind == XivChatType.StandardEmote && !mine && message.TargetKind != XivChatRelationKind.LocalPlayer) return;

        var line = new ChatLine(message.LogKind, mine ? own : name, name, world, text, mine);
        lines.Add(line);
        if (lines.Count > MostLines) lines.RemoveAt(0);
        Added?.Invoke(line);
    }

    private static (string Name, string? World) ReadName(SeString sender)
    {
        if (sender.Payloads.OfType<PlayerPayload>().FirstOrDefault() is { } player)
            return (player.PlayerName, player.World.ValueNullable?.Name.ExtractText());

        // Without a link the name can have the game's own signs in front of it, such as the number in the party.
        return (sender.TextValue.Trim().TrimStart([.. PrivateSigns()]).Trim(), null);
    }

    private static IEnumerable<char> PrivateSigns()
    {
        for (var c = '\uE000'; c <= '\uF8FF'; c++) yield return c;
    }
}
