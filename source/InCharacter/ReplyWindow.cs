using System;
using System.Linq;
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace InCharacter;

/// <summary>The chat, the replies to pick from and the box where the picked one can be changed and sent.</summary>
internal sealed class ReplyWindow : Window
{
    private const int MostTyped = 1000;

    private readonly Configuration config;
    private readonly ChatLog log;
    private readonly Suggester suggester;
    private readonly Action openSettings;

    private string draft = string.Empty;
    private SendTarget target = Channels.Say;

    /// <summary>The target that belongs to the line that is answered. It stays in the list when another one is chosen.</summary>
    private SendTarget ownTarget = Channels.Say;

    private int linesShown;

    internal ReplyWindow(Configuration config, ChatLog log, Suggester suggester, Action openSettings)
        : base("InCharacter###InCharacterReplies", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.log = log;
        this.suggester = suggester;
        this.openSettings = openSettings;
        AllowPinning = false;
        AllowClickthrough = false;
        Size = new Vector2(500, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(400, 560) };
        log.Cleared += Forget;
    }

    private static float Scale => ImGuiHelpers.GlobalScale;

    public override void OnClose() => suggester.Watching = false;

    public override void PreDraw()
    {
        Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(22, 18) * Scale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        Theme.Pop();
    }

    public override void Draw()
    {
        if (Ui.TitleBar("InCharacter"))
        {
            IsOpen = false;
            return;
        }

        if (!Service.Player.IsLoaded)
        {
            Ui.Note("Log in with a character first.");
            return;
        }

        var room = ImGui.GetContentRegionAvail().Y;
        DrawChat(MathF.Floor(room * 0.3f));
        Ui.Gap(4);
        DrawTones();
        DrawAsk();
        Ui.Gap(2);
        var editor = (ImGui.GetTextLineHeight() * 4) + (ImGui.GetFrameHeightWithSpacing() * 2) + (30 * Scale);
        DrawReplies(MathF.Max(60 * Scale, ImGui.GetContentRegionAvail().Y - editor));
        DrawEditor();
    }

    private void DrawChat(float height)
    {
        if (ImGui.BeginChild("##chat", new Vector2(0, height)))
        {
            if (log.Lines.Count == 0) Ui.Note("New lines of chat appear here. The channels that are read can be changed in the settings.");
            foreach (var (line, index) in log.Lines.Select((l, i) => (l, i)).ToList())
            {
                ImGui.PushID(index);
                DrawLine(line);
                ImGui.PopID();
            }

            // Follow the newest line, unless the player scrolled up to read.
            if (linesShown != log.Lines.Count && ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - (60 * Scale)) ImGui.SetScrollHereY(1);
            linesShown = log.Lines.Count;
        }

        ImGui.EndChild();
    }

    private void DrawLine(ChatLine line)
    {
        var width = ImGui.GetContentRegionAvail().X;
        var inset = 10 * Scale;
        var text = line.Describe(n => n);
        var wrap = width - (inset * 2);
        var size = new Vector2(width, ImGui.CalcTextSize(text, false, wrap).Y + (6 * Scale));
        var min = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton("##line", size);
        var hovered = ImGui.IsItemHovered();
        var aimed = suggester.Target == line;
        var drawList = ImGui.GetWindowDrawList();
        if (!line.Mine && (aimed || hovered)) drawList.AddRectFilled(min, min + size, Theme.Paint(Theme.Gold, aimed ? 0.12f : 0.05f));
        if (aimed) drawList.AddRectFilled(min, min + new Vector2(2 * Scale, size.Y), Theme.Paint(Theme.Gold));
        var color = line.Mine ? Theme.Muted : aimed ? Theme.PaleGold : Theme.Text;
        drawList.AddText(ImGui.GetFont(), ImGui.GetFontSize(), min + new Vector2(inset, 3 * Scale), Theme.Paint(color), text, wrap);

        if (line.Mine) return;
        if (hovered) Theme.Tooltip($"{Channels.Groups.First(g => g.Value == Channels.GroupOf(line.Kind)).Name}, {line.Time:HH:mm}\nClick to answer this line.");
        if (!clicked) return;
        suggester.Choose(line);
        if (suggester.Pinned && (config.Source == Source.Phrases || config.Automatic)) suggester.Ask();
    }

    private void DrawTones()
    {
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        using var font = Theme.Small.Push();
        var padding = new Vector2(8, 3) * Scale;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, padding);
        foreach (var tone in Enum.GetValues<Tone>())
        {
            var name = tone.ToString();
            if (tone != 0)
            {
                ImGui.SameLine();
                if (ImGui.GetCursorPosX() + ImGui.CalcTextSize(name).X + (padding.X * 2) > right) ImGui.NewLine();
            }

            var on = config.Tones.Contains(tone);
            if (!Ui.Choose(name, on)) continue;
            if (on) config.Tones.Remove(tone);
            else config.Tones.Add(tone);
            config.Save();
        }

        ImGui.PopStyleVar();
    }

    private void DrawAsk()
    {
        var wish = suggester.Wish;
        if (config.Source != Source.Phrases)
        {
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputTextWithHint("##wish", "What should happen? (optional)", ref wish, 300)) suggester.Wish = wish;
        }

        if (suggester.Busy)
        {
            if (ImGui.Button("Stop")) suggester.Stop();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled("Writing" + new string('.', 1 + ((int)(ImGui.GetTime() * 2) % 3)));
        }
        else
        {
            ImGui.BeginDisabled(suggester.Target == null);
            if (Ui.MainButton(suggester.Replies.Count > 0 && suggester.Answered == suggester.Target ? "Other replies" : "Suggest replies")) suggester.Ask();
            ImGui.EndDisabled();
        }

        if (suggester.Pinned)
        {
            ImGui.SameLine();
            if (ImGui.Button("Follow the chat")) suggester.Unpin();
            if (ImGui.IsItemHovered()) Theme.Tooltip("Answer the newest line again, instead of the one you clicked.");
        }

        const string settings = "Settings";
        var width = ImGui.CalcTextSize(settings).X + (ImGui.GetStyle().FramePadding.X * 2);
        ImGui.SameLine(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - width);
        if (ImGui.Button(settings)) openSettings();
    }

    private void DrawReplies(float height)
    {
        if (ImGui.BeginChild("##replies", new Vector2(0, height)))
        {
            // New replies must not change what is under the mouse just before a click.
            suggester.Watching = !ImGui.IsWindowHovered();
            if (suggester.Problem is { } problem)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Paint(Theme.Enemy));
                ImGui.TextWrapped(problem);
                ImGui.PopStyleColor();
            }

            if (suggester.Answered is { } answered)
            {
                if (answered != suggester.Target) Ui.Note($"These answer an earlier line of {answered.Speaker}.");
                for (var i = 0; i < suggester.Replies.Count; i++)
                {
                    ImGui.PushID(i);
                    if (DrawReply(suggester.Replies[i])) Pick(suggester.Replies[i], answered);
                    ImGui.PopID();
                }
            }
            else if (suggester.Problem == null)
            {
                Ui.Note(suggester.Target == null ? "Replies show up here as soon as someone says something." : "Press Suggest replies, or click another line to answer that one.");
            }
        }

        ImGui.EndChild();
    }

    private static bool DrawReply(Reply reply)
    {
        var width = ImGui.GetContentRegionAvail().X;
        var inset = new Vector2(12, 8) * Scale;
        var wrap = width - (inset.X * 2);
        float labelHeight;
        using (Theme.Small.Push()) labelHeight = ImGui.GetTextLineHeight() + (2 * Scale);
        var size = new Vector2(width, labelHeight + ImGui.CalcTextSize(reply.Text, false, wrap).Y + (inset.Y * 2));
        var min = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton("##reply", size);
        var hovered = ImGui.IsItemHovered();
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, min + size, Theme.Paint(hovered ? Theme.Raised : Theme.Panel));
        drawList.AddRect(min, min + size, Theme.Paint(hovered ? Theme.Gold : Theme.Bronze));
        using (Theme.Small.Push()) drawList.AddText(min + inset, Theme.Paint(Theme.Gold), reply.Tone.ToString());
        drawList.AddText(ImGui.GetFont(), ImGui.GetFontSize(), min + inset + new Vector2(0, labelHeight), Theme.Paint(Theme.Text), reply.Text, wrap);
        return clicked;
    }

    private void Pick(Reply reply, ChatLine answered)
    {
        ownTarget = target = Channels.ReplyTo(answered, config.Writing == Writing.Emote);
        draft = Wrap(reply.Text, ImGui.GetContentRegionAvail().X - (40 * Scale));
    }

    private void DrawEditor()
    {
        ImGui.InputTextMultiline("##draft", ref draft, MostTyped, new Vector2(-1, (ImGui.GetTextLineHeight() * 4) + (14 * Scale)));

        var size = Sender.Size(target, draft);
        var empty = Sender.Clean(draft).Length == 0;
        ImGui.SetNextItemWidth(170 * Scale);
        if (ImGui.BeginCombo("##target", target.Name))
        {
            foreach (var choice in Channels.Always.Prepend(ownTarget).DistinctBy(c => c.Prefix))
                if (ImGui.Selectable(choice.Name, choice.Prefix == target.Prefix)) target = choice;
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(empty || size > Sender.MostBytes);
        if (Ui.MainButton("Send"))
        {
            Sender.Send(target, draft);
            draft = string.Empty;
            suggester.Unpin();
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(empty);
        if (ImGui.Button("Copy")) ImGui.SetClipboardText(Sender.Clean(draft));
        ImGui.EndDisabled();

        if (empty) return;
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        if (size > Sender.MostBytes) ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(Theme.Paint(Theme.Enemy)), $"{size - Sender.MostBytes} too long");
        else ImGui.TextDisabled($"{size}/{Sender.MostBytes}");
    }

    /// <summary>Breaks a text into lines, because the box cannot do that. They become one line again when it is sent.</summary>
    private static string Wrap(string text, float width)
    {
        var wrapped = new StringBuilder();
        var line = string.Empty;
        foreach (var word in text.Split(' '))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && ImGui.CalcTextSize(longer).X > width)
            {
                wrapped.Append(line).Append('\n');
                line = word;
            }
            else
            {
                line = longer;
            }
        }

        return wrapped.Append(line).ToString();
    }

    private void Forget()
    {
        draft = string.Empty;
        ownTarget = target = Channels.Say;
    }
}
