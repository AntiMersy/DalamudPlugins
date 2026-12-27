using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>
/// Shows one of the player's hotbars as a wheel while a key is held. Letting go uses the chosen slot. Scrolling goes
/// through the actions of the part that is pointed at, or on to the next wheel.
/// </summary>
internal sealed class SkillWheel
{
    internal const int MaxSlots = 8;
    internal const int MaxWheels = 5;
    private const int MaxActions = 5;
    private const float Ring = 110;

    /// <summary>From the middle to the edge of the wheel, before scaling.</summary>
    internal const float Radius = Ring + 44;

    private readonly Configuration config;
    private readonly BarSlots slots;
    private readonly BarOverlay overlay;
    private readonly WheelPointer pointer;
    private List<Slice> shown = [];
    private int wheel;
    private int? lastChoice;

    internal SkillWheel(Configuration config, BarSlots slots, BarOverlay overlay, ActionMode mode)
    {
        this.config = config;
        this.slots = slots;
        this.overlay = overlay;
        pointer = new WheelPointer(mode, Scroll);
    }

    /// <summary>One part of the wheel, with the action that is chosen in it.</summary>
    private sealed class Slice(List<SlotRef> actions)
    {
        internal List<SlotRef> Actions { get; } = actions;
        internal int Index { get; set; }
        internal SlotRef Current => Actions[Index];
    }

    internal bool IsOpen { get; private set; }

    internal void Open()
    {
        var bars = Wheels();
        if (bars.Count == 0) return;
        wheel = Math.Min(wheel, bars.Count - 1);
        shown = Fill(bars[wheel]);
        lastChoice = null;
        IsOpen = true;
        pointer.Start();
    }

    /// <summary>Closes the wheel and returns the slot that was chosen, or null when the pointer was in the middle.</summary>
    internal SlotRef? Close()
    {
        if (!IsOpen) return null;
        IsOpen = false;
        pointer.Stop();
        return WheelPointer.Choice(pointer.Position, shown.Count) is { } index ? shown[index].Current : null;
    }

    internal void Draw()
    {
        if (!IsOpen) return;
        var scale = ImGuiHelpers.GlobalScale * config.WheelScale;
        var center = ImGuiHelpers.MainViewport.Pos + (ImGuiHelpers.MainViewport.Size / 2);
        var drawList = ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport);
        var choice = WheelPointer.Choice(pointer.Position, shown.Count);
        if (choice != lastChoice && choice != null && config.SoundForWheel) Sound.Play(config.SoundNumber);
        lastChoice = choice;
        Paint(drawList, center, scale, shown, choice);
        PaintDots(drawList, center + new Vector2(0, (Radius + 16) * scale), scale, Wheels().Count, wheel);
        if (choice == null) Ui.Diamond(drawList, center + (pointer.Position * scale), 5 * scale, Theme.Paint(Theme.Gold));
    }

    /// <summary>Draws a wheel as it would open now, for the settings page. The mouse shows what choosing looks like.</summary>
    internal void DrawPreview(ImDrawListPtr drawList, Vector2 center, float scale, int bar)
    {
        var preview = Fill(bar);
        var pointed = (ImGui.GetMousePos() - center) / scale;
        var choice = pointed.Length() < Radius ? WheelPointer.Choice(pointed, preview.Count) : null;
        Paint(drawList, center, scale, preview, choice);
    }

    /// <summary>Draws the round background that both kinds of wheel stand on.</summary>
    internal static void PaintDisc(ImDrawListPtr drawList, Vector2 center, float scale)
    {
        drawList.AddCircleFilled(center, Radius * scale, Theme.Paint(Theme.Window, 0.88f), 96);
        drawList.AddCircle(center, Radius * scale, Theme.Paint(Theme.Bronze), 96, 1.5f);
    }

    /// <summary>The middle of one part of a wheel.</summary>
    internal static Vector2 Place(int index, int count, Vector2 center, float scale)
    {
        var angle = (index * MathF.Tau / count) - (MathF.PI / 2);
        return center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Ring * scale);
    }

    /// <summary>Writes a name in the middle of a wheel, small enough to fit there.</summary>
    internal static void PaintName(ImDrawListPtr drawList, Vector2 center, float scale, string name)
    {
        var font = SlotOverlay.FitFont(name, ImGui.GetFontSize(), (Ring - 34) * 2 * scale);
        var size = ImGui.CalcTextSize(name) * font / ImGui.GetFontSize();
        SlotOverlay.DrawText(drawList, center - (size / 2), font, Theme.Paint(Theme.Text), name);
    }

    private static void PaintDots(ImDrawListPtr drawList, Vector2 center, float scale, int count, int current)
    {
        if (count < 2) return;
        for (var i = 0; i < count; i++)
        {
            var at = center + new Vector2((i - ((count - 1) / 2f)) * 16 * scale, 0);
            Ui.Diamond(drawList, at, (i == current ? 5 : 4) * scale, Theme.Paint(i == current ? Theme.Gold : Theme.Bronze));
        }
    }

    /// <summary>The hotbars that have something to show as a wheel.</summary>
    private List<int> Wheels()
        => config.ExtraWheels.Prepend(config.WheelBar).Distinct().Where(id => Fill(id).Count > 0).Take(MaxWheels).ToList();

    private List<Slice> Fill(int id)
    {
        if (config.GetBar(id) is not { } bar) return [];
        var filled = Enumerable.Range(0, bar.SlotCount).Select(i => new SlotRef(bar.Id, i)).Where(s => slots.GetContent(s) != null);
        var groups = config.WheelRows
            ? filled.GroupBy(s => s.Index % bar.Columns).OrderBy(g => g.Key).Select(g => g.Take(MaxActions).ToList())
            : filled.Select(s => new List<SlotRef> { s });
        return groups.Take(MaxSlots).Select(g => new Slice(g)).ToList();
    }

    private void Scroll(int step)
    {
        if (WheelPointer.Choice(pointer.Position, shown.Count) is { } index && shown[index] is { Actions.Count: > 1 } slice)
        {
            slice.Index = Around(slice.Index + step, slice.Actions.Count);
            return;
        }

        var bars = Wheels();
        if (bars.Count < 2) return;
        wheel = Around(wheel + step, bars.Count);
        shown = Fill(bars[wheel]);
    }

    private static int Around(int index, int count) => ((index % count) + count) % count;

    private void Paint(ImDrawListPtr drawList, Vector2 center, float scale, List<Slice> list, int? choice)
    {
        PaintDisc(drawList, center, scale);
        for (var i = 0; i < list.Count; i++)
        {
            if (slots.Get(list[i].Current) is not { } live) continue;
            var middle = Place(i, list.Count, center, scale);
            var chosen = i == choice;
            var half = new Vector2((chosen ? 29 : 24) * scale);
            var min = middle - half;
            var max = middle + half;
            BarOverlay.DrawSlotBack(drawList, min, max, 1);
            BarOverlay.DrawSlotBorder(drawList, min, max, 1, false);
            overlay.DrawLive(drawList, live, min, max, 1);
            PaintDots(drawList, new Vector2(middle.X, max.Y + (7 * scale)), scale * 0.6f, list[i].Actions.Count, list[i].Index);
            if (!chosen) continue;

            SlotOverlay.DrawOutline(drawList, min, max, true);
            PaintName(drawList, center, scale, live.Name);
        }
    }
}
