using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace CrossKeys;

internal sealed class SettingsWindow : Window
{
    private const float SlotSize = 44;
    private const float Step = 48;
    private const float DiamondWidth = Step * 3;
    private const float DiamondGap = 10;

    private static readonly string[] Pages = ["Keys", "My hotbars", "Combat", "Crosshair", "Skill wheel"];

    // Left, up, right, down: the order the game stores each group of four in.
    private static readonly Vector2[] DiamondOffsets = [new(0, 0.5f), new(1, 0), new(2, 0.5f), new(1, 1)];

    private readonly Configuration config;
    private readonly Binder binder;
    private readonly BarOverlay overlay;
    private readonly BarsTab barsTab;
    private readonly ActionTab actionTab;
    private int page;

    internal SettingsWindow(
        Configuration config, Binder binder, BarOverlay overlay, TabnadoLink tabnado, KeyListener keys, SkillWheel wheel)
        : base("CrossKeys###CrossKeysSettings", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.binder = binder;
        this.overlay = overlay;
        barsTab = new BarsTab(config, overlay);
        actionTab = new ActionTab(config, binder, tabnado, keys, wheel);

        Size = new Vector2(780, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(700, 420) };

        // These belong to the title bar, which this window draws itself.
        AllowPinning = false;
        AllowClickthrough = false;

        // Escape ends binding, so it must not close the window as well.
        RespectCloseHotkey = false;
    }

    public override void OnClose()
    {
        binder.Stop();
        overlay.Editing = false;
    }

    public override void PreDraw()
    {
        Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(26, 20) * ImGuiHelpers.GlobalScale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        Theme.Pop();
    }

    public override void Draw()
    {
        // The wide edge is only for the window itself, not for lists and tooltips opened from it.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * ImGuiHelpers.GlobalScale);
        if (Ui.TitleBar("CrossKeys")) IsOpen = false;
        page = Ui.Tabs(Pages, page);

        Ui.Page($"##page{page}", DrawPage);
        ImGui.PopStyleVar();
    }

    private void DrawPage()
    {
        Ui.Gap();
        switch (page)
        {
            case 0: DrawKeys(); break;
            case 1: barsTab.Draw(); break;
            case 2: actionTab.DrawCombat(); break;
            case 3: actionTab.DrawCrosshair(); break;
            case 4: actionTab.DrawWheel(); break;
        }
    }

    private void DrawKeys()
    {
        Ui.Columns(DrawLeftOptions, DrawRightOptions);
        Ui.Gap();
        DrawInstructions();
        Ui.Gap();

        DrawRow([("Upper left", CrossSlots.WxhbLeft), ("Upper right", CrossSlots.WxhbRight)]);
        Ui.Gap();
        DrawRow([("LT", 0), ("RT", 8)]);
        Ui.Gap();
    }

    private void DrawLeftOptions()
    {
        var enabled = config.Enabled;
        if (Ui.Toggle("Use my keys", ref enabled)) { config.Enabled = enabled; config.Save(); }

        var block = config.BlockGameKeys;
        if (Ui.Toggle("Bound keys skip the game's normal hotbars", ref block, help: "Off: a bound key also does its normal job in the game.\nMouse buttons always keep their normal job."))
        {
            config.BlockGameKeys = block;
            config.Save();
        }
    }

    private void DrawRightOptions()
    {
        var labels = config.ShowLabels;
        if (Ui.Toggle("Show key names on the hotbar", ref labels)) { config.ShowLabels = labels; config.Save(); }

        var flash = config.FlashSlots;
        if (Ui.Toggle("Flash the slot when it is used", ref flash)) { config.FlashSlots = flash; config.Save(); }
    }

    private void DrawInstructions()
    {
        if (Ui.MainButton(binder.Pointing ? "Done" : "Bind on the hotbars"))
        {
            if (binder.Pointing) binder.Stop();
            else binder.StartPointing();
        }

        ImGui.SameLine();
        ImGui.BeginGroup();
        if (binder.Pointing)
            Ui.Note("Point at a cross hotbar slot or one of your own and press a key. Escape ends this.");
        else if (binder.Target is { } slot)
            Ui.Note($"Press a key for {config.SlotName(slot)}. Escape cancels.");
        else
            Ui.Note("Or click a slot here, then press a key. Right-click removes the key.");
        Ui.Note(binder.Message.Length > 0 ? binder.Message : " ");
        ImGui.EndGroup();
    }

    private void DrawRow((string Title, int First)[] halves)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var start = ImGui.GetCursorPos();
        var titleHeight = ImGui.GetTextLineHeightWithSpacing();
        var halfWidth = (DiamondWidth * 2 + DiamondGap) * scale;
        var edge = Math.Max(0, (ImGui.GetContentRegionAvail().X - (halfWidth * 2) - (30 * scale)) / 2);

        for (var i = 0; i < halves.Length; i++)
        {
            var (title, first) = halves[i];
            var origin = start + new Vector2(edge + (i * (halfWidth + 30 * scale)), 0);
            ImGui.SetCursorPos(origin + new Vector2((halfWidth - ImGui.CalcTextSize(title).X) / 2, 0));
            ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(Theme.Paint(Theme.Gold)), title);

            for (var index = 0; index < 8; index++)
            {
                var slot = first + index;
                if (!IsShown(slot, first)) continue;

                var offset = DiamondOffsets[index % 4] * Step;
                if (index >= 4) offset.X += DiamondWidth + DiamondGap;
                ImGui.SetCursorPos(origin + new Vector2(0, titleHeight) + offset * scale);
                DrawSlot(slot, SlotSize * scale);
            }
        }

        ImGui.SetCursorPos(start);
        ImGui.Dummy(new Vector2(0, titleHeight + Step * 2 * scale));
    }

    private bool IsShown(int slot, int first)
        => slot < CrossSlots.WxhbLeft || slot - first >= 4 || config.Binds.ContainsKey(slot) || CrossSlots.WxhbShowsDPad(first);

    private unsafe void DrawSlot(int slot, float size)
    {
        ImGui.InvisibleButton($"##slot{slot}", new Vector2(size));
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var hovered = ImGui.IsItemHovered();
        if (ImGui.IsItemClicked(ImGuiMouseButton.Left)) binder.StartSlot(SlotRef.Cross(slot));
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right)) config.ClearBind(SlotRef.Cross(slot));

        var drawList = ImGui.GetWindowDrawList();
        BarOverlay.DrawSlotBack(drawList, min, max, 1);

        var contents = CrossSlots.GetSlot(slot);
        if (contents != null && contents->IconId != 0)
        {
            BarOverlay.DrawIcon(drawList, contents->IconId, min, max, Theme.Paint(Theme.White));
        }

        var selected = binder.Target == SlotRef.Cross(slot);
        BarOverlay.DrawSlotBorder(drawList, min, max, 1, selected || hovered);
        if (selected) SlotOverlay.DrawOutline(drawList, min, max, true);

        var bound = config.Binds.TryGetValue(slot, out var bind);
        if (bound) SlotOverlay.DrawKey(drawList, min, max, bind!.ShortName);
        if (hovered) Theme.Tooltip($"{CrossSlots.Name(slot)}\n{(bound ? bind!.LongName : "No key")}");
    }
}
