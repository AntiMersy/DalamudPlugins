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

    private readonly List<SlotRef> shown = [];
    private Vector2 pointer;

    internal bool IsOpen { get; private set; }

    internal void Open()
    {
        shown.Clear();
        if (config.GetBar(config.WheelBar) is not { } bar) return;
        for (var i = 0; i < bar.SlotCount && shown.Count < MaxSlots; i++)
        {
            var slot = new SlotRef(bar.Id, i);
            if (slots.GetContent(slot) != null) shown.Add(slot);
        }

        if (shown.Count == 0) return;
        pointer = Vector2.Zero;
        IsOpen = true;
        mode.MouseTaker = Move;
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
        var half = new Vector2(24 * scale);
        var radius = 110 * scale;
        var choice = Choice(pointer, shown.Count);

        drawList.AddCircleFilled(center, radius + (40 * scale), 0x90000000, 64);
        for (var i = 0; i < shown.Count; i++)
        {
            if (slots.Get(shown[i]) is not { } live) continue;
            var angle = (i * MathF.Tau / shown.Count) - (MathF.PI / 2);
            var middle = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
            var grown = i == choice ? half * 1.25f : half;
            overlay.DrawLive(drawList, live, middle - grown, middle + grown, 1);
            if (i != choice) continue;

            SlotOverlay.DrawOutline(drawList, middle - grown, middle + grown, true);
            var name = live.Name;
            var textSize = ImGui.CalcTextSize(name);
            SlotOverlay.DrawText(drawList, center - (textSize / 2), ImGui.GetFontSize(), 0xFFFFFFFF, name);
        }

        if (choice == null) drawList.AddCircleFilled(center + (pointer * scale), 4 * scale, 0xFFFFFFFF);
    }

    private void Move(Vector2 moved)
    {
        pointer += moved;
        if (pointer.Length() > Reach) pointer = Vector2.Normalize(pointer) * Reach;
    }
}
