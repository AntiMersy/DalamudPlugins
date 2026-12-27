using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Shows one of the player's hotbars as a wheel while a key is held. Letting go uses the chosen slot.</summary>
internal sealed class SkillWheel(Configuration config, BarSlots slots, BarOverlay overlay, ActionMode mode)
{
    internal const int MaxSlots = 8;
    private const float DeadZone = 25;
    private const float Reach = 80;
    private const float Ring = 110;

    /// <summary>From the middle to the edge of the wheel, before scaling.</summary>
    internal const float Radius = Ring + 44;

    private readonly List<SlotRef> shown = [];
    private readonly List<SlotRef> preview = [];
    private Vector2 pointer;

    internal bool IsOpen { get; private set; }

    internal void Open()
    {
        Fill(shown);
        if (shown.Count == 0) return;
        pointer = Vector2.Zero;
        IsOpen = true;
        mode.MouseTaker = Move;
    }

    private void Fill(List<SlotRef> list)
    {
        list.Clear();
        if (config.GetBar(config.WheelBar) is not { } bar) return;
        for (var i = 0; i < bar.SlotCount && list.Count < MaxSlots; i++)
        {
            var slot = new SlotRef(bar.Id, i);
            if (slots.GetContent(slot) != null) list.Add(slot);
        }
    }

    /// <summary>Closes the wheel and returns the slot that was chosen, or null when the pointer was in the middle.</summary>
    internal SlotRef? Close()
    {
        if (!IsOpen) return null;
        IsOpen = false;
        mode.MouseTaker = null;
        return Choice(pointer, shown.Count) is { } index ? shown[index] : null;
    }

    /// <summary>Which part of the wheel a direction is in. The first part is at the top and they go clockwise.</summary>
    internal static int? Choice(Vector2 direction, int count)
    {
        if (count == 0 || direction.Length() < DeadZone) return null;
        var turn = (MathF.Atan2(direction.Y, direction.X) + (MathF.PI / 2)) / MathF.Tau;
        return (int)MathF.Round((turn + 1) * count) % count;
    }

    internal void Draw()
    {
        if (!IsOpen) return;
        var scale = ImGuiHelpers.GlobalScale;
        var center = ImGuiHelpers.MainViewport.Pos + (ImGuiHelpers.MainViewport.Size / 2);
        var drawList = ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport);
        var choice = Choice(pointer, shown.Count);
        Paint(drawList, center, scale, shown, choice);
        if (choice == null) Ui.Diamond(drawList, center + (pointer * scale), 5 * scale, Theme.Paint(Theme.Gold));
    }

    /// <summary>Draws the wheel as it would open now, for the settings page. The mouse shows what choosing looks like.</summary>
    internal void DrawPreview(ImDrawListPtr drawList, Vector2 center, float scale)
    {
        Fill(preview);
        var pointed = (ImGui.GetMousePos() - center) / scale;
        var choice = pointed.Length() < Radius ? Choice(pointed, preview.Count) : null;
        Paint(drawList, center, scale, preview, choice);
    }

    private void Paint(ImDrawListPtr drawList, Vector2 center, float scale, List<SlotRef> list, int? choice)
    {
        drawList.AddCircleFilled(center, Radius * scale, Theme.Paint(Theme.Window, 0.88f), 96);
        drawList.AddCircle(center, Radius * scale, Theme.Paint(Theme.Bronze), 96, 1.5f);
        for (var i = 0; i < list.Count; i++)
        {
            if (slots.Get(list[i]) is not { } live) continue;
            var angle = (i * MathF.Tau / list.Count) - (MathF.PI / 2);
            var middle = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Ring * scale);
            var chosen = i == choice;
            var half = new Vector2((chosen ? 29 : 24) * scale);
            var min = middle - half;
            var max = middle + half;
            BarOverlay.DrawSlotBack(drawList, min, max, 1);
            BarOverlay.DrawSlotBorder(drawList, min, max, 1, false);
            overlay.DrawLive(drawList, live, min, max, 1);
            if (!chosen) continue;

            SlotOverlay.DrawOutline(drawList, min, max, true);
            var name = live.Name;
            var font = SlotOverlay.FitFont(name, ImGui.GetFontSize(), (Ring - 34) * 2 * scale);
            var textSize = ImGui.CalcTextSize(name) * font / ImGui.GetFontSize();
            SlotOverlay.DrawText(drawList, center - (textSize / 2), font, Theme.Paint(Theme.Text), name);
        }
    }

    private void Move(Vector2 moved)
    {
        pointer += moved;
        if (pointer.Length() > Reach) pointer = Vector2.Normalize(pointer) * Reach;
    }
}
