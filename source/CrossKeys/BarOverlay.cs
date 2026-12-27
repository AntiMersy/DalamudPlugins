using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the player's own hotbars and handles the mouse on them.</summary>
internal sealed class BarOverlay(
    Configuration config, BarSlots slots, Binder binder, GameDrag drag, KeyListener keys, SlotPicker picker)
{
    private const ImGuiWindowFlags BarFlags =
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove
        | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav
        | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoDocking;

    private const uint EmptyFill = 0x000000;
    private const uint Shade = 0x000000;
    private const uint Red = 0xFF4040FF;
    private const uint White = 0xFFFFFFFF;

    private SlotRef? held;
    private bool failed;

    /// <summary>While on, bars can be moved and their slots changed, and clicking does not use them.</summary>
    internal bool Editing { get; set; }

    internal void Draw()
    {
        var mouse = ImGui.GetMousePos();
        SlotRef? hovered = null;

        if (!failed && !Service.Condition[ConditionFlag.BetweenAreas] && !Service.Condition[ConditionFlag.BetweenAreas51])
        {
            try
            {
                foreach (var bar in config.Bars)
                {
                    if (bar.Enabled) hovered = DrawBar(bar, mouse) ?? hovered;
                }
            }
            catch (Exception ex)
            {
                // Most likely a game update moved something. Stop instead of failing on every frame.
                failed = true;
                Service.Log.Error(ex, "Custom hotbars stopped working and were turned off until the plugin reloads.");
            }
        }

        drag.Hovered = hovered;
        FinishHeld(hovered);
    }

    private SlotRef? DrawBar(CustomBar bar, Vector2 mouse)
    {
        var handle = Editing ? ImGui.GetTextLineHeight() + 6 : 0;
        var position = KeepOnScreen(bar, handle);
        var origin = ImGuiHelpers.MainViewport.Pos + position;
        var showEmpty = bar.ShowEmptySlots || Editing || binder.Pointing || drag.Active;
        var hovered = FindHovered(bar, origin, mouse);

        // Gaps and hidden empty slots let the mouse through to the game.
        var interactive = Editing || (hovered is { } h && slots.GetContent(h) != null);

        ImGuiHelpers.ForceNextWindowMainViewport();
        ImGuiHelpers.SetNextWindowPosRelativeMainViewport(position - new Vector2(0, handle));
        ImGui.SetNextWindowSize(bar.Size + new Vector2(0, handle));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        var open = ImGui.Begin($"##CrossKeysBar{bar.Id}", interactive ? BarFlags : BarFlags | ImGuiWindowFlags.NoInputs);
        ImGui.PopStyleVar(3);

        try
        {
            if (!open) return hovered;
            if (Editing) DrawHandle(bar, position, handle);
            for (var i = 0; i < bar.SlotCount; i++)
            {
                var slot = new SlotRef(bar.Id, i);
                var live = slots.Get(slot);
                if (live == null && !showEmpty) continue;
                var min = origin + bar.SlotOffset(i);
                DrawSlot(bar, slot, live, min, min + new Vector2(bar.SlotSize), hovered == slot);
            }
        }
        finally
        {
            ImGui.End();
        }

        return hovered;
    }

    private static SlotRef? FindHovered(CustomBar bar, Vector2 origin, Vector2 mouse)
    {
        for (var i = 0; i < bar.SlotCount; i++)
        {
            var min = origin + bar.SlotOffset(i);
            if (Binder.Contains(min, min + new Vector2(bar.SlotSize), mouse)) return new SlotRef(bar.Id, i);
        }

        return null;
    }

    private void DrawHandle(CustomBar bar, Vector2 position, float height)
    {
        ImGui.SetCursorPos(Vector2.Zero);
        ImGui.InvisibleButton("##handle", new Vector2(bar.Size.X, height));
        if (ImGui.IsItemActive()) bar.Position = position + ImGui.GetIO().MouseDelta;
        if (ImGui.IsItemDeactivated()) config.Save();

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var drawList = ImGui.GetWindowDrawList();
        var color = ImGui.IsItemHovered() || ImGui.IsItemActive() ? ImGuiCol.TitleBgActive : ImGuiCol.TitleBg;
        drawList.AddRectFilled(min, max, ImGui.GetColorU32(color), 4);
        drawList.PushClipRect(min, max, true);
        drawList.AddText(min + new Vector2(5, 3), White, bar.Name);
        drawList.PopClipRect();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Drag to move");
    }

    private void DrawSlot(CustomBar bar, SlotRef slot, LiveSlot? live, Vector2 min, Vector2 max, bool hovered)
    {
        ImGui.SetCursorScreenPos(min);
        ImGui.InvisibleButton($"##slot{slot.Index}", max - min);
        var mouseOver = ImGui.IsItemHovered();
        HandleMouse(slot, live);

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, max, WithAlpha(EmptyFill, 0.35f * bar.Opacity), 4);
        if (live != null) DrawLive(drawList, live, min, max, bar.Opacity);
        drawList.AddRect(min, max, WithAlpha(SlotOverlay.Outline, 0.35f * bar.Opacity), 4);

        if (binder.Pointing) SlotOverlay.DrawOutline(drawList, min, max, binder.Offer(slot, min, max));
        else if (hovered && (drag.Active || held != null)) SlotOverlay.DrawOutline(drawList, min, max, true);

        if ((config.ShowLabels || binder.Pointing) && config.GetBind(slot) is { } bind)
            SlotOverlay.DrawLabel(drawList, min, max, bind.ShortName);

        if (!mouseOver || binder.Pointing || held != null) return;
        var name = live?.Name ?? "Empty slot";
        ImGui.SetTooltip(Editing ? $"{name}\nClick to change, drag to swap, right-click to empty" : name);
    }

    private void HandleMouse(SlotRef slot, LiveSlot? live)
    {
        if (binder.Pointing || DateTime.UtcNow < drag.IgnoreClicksUntil) return;

        var clicked = ImGui.IsItemClicked(ImGuiMouseButton.Left);
        if (!Editing)
        {
            if (clicked && live != null) keys.Click(slot);
        }
        else if (clicked)
        {
            held = slot;
        }
        else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
        {
            slots.SetContent(slot, null);
        }
    }

    /// <summary>Ends a press in edit mode: on the same slot it opens the picker, on another one it swaps the two.</summary>
    private void FinishHeld(SlotRef? hovered)
    {
        if (held is not { } from) return;
        if (!Editing)
        {
            held = null;
            return;
        }

        if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) return;
        held = null;
        if (hovered == from) picker.Open(from);
        else if (hovered is { } to) slots.Swap(from, to);
    }

    private static void DrawLive(ImDrawListPtr drawList, LiveSlot live, Vector2 min, Vector2 max, float opacity)
    {
        live.Update();
        if (live.Icon != 0)
        {
            var icon = Service.Textures.GetFromGameIcon(new GameIconLookup(live.Icon)).GetWrapOrEmpty();
            var tint = live.Usable ? 0xFFFFFFu : 0x707070u;
            drawList.AddImageRounded(icon.Handle, min, max, Vector2.Zero, Vector2.One, WithAlpha(tint, opacity), 4);
        }

        if (live.CooldownLeft > 0)
        {
            // With charges left the action still works, so the cooldown is drawn fainter.
            DrawCooldown(drawList, min, max, live.CooldownLeft, (live.HasCharge ? 0.35f : 0.65f) * opacity);
        }

        var size = max.Y - min.Y;
        if (live.CooldownSeconds > 0 && !live.HasCharge)
        {
            var text = live.CooldownSeconds.ToString();
            var font = SlotOverlay.FitFont(text, size * 0.5f, size - 4);
            var textSize = ImGui.CalcTextSize(text) * font / ImGui.GetFontSize();
            SlotOverlay.DrawText(drawList, ((min + max) - textSize) / 2, font, White, text);
        }

        if (live.Count is { } count)
        {
            var text = count.ToString();
            var font = SlotOverlay.FitFont(text, size * 0.36f, size - 4);
            var textSize = ImGui.CalcTextSize(text) * font / ImGui.GetFontSize();
            SlotOverlay.DrawText(drawList, max - textSize - new Vector2(3, 1), font, count == 0 ? Red : White, text);
        }

        if (!live.InRange)
            SlotOverlay.DrawText(drawList, new Vector2(min.X + 3, max.Y - (size * 0.38f)), size * 0.36f, Red, "X");

        if (live.Highlighted)
        {
            var pulse = 0.6f + (0.4f * MathF.Sin((float)ImGui.GetTime() * 8));
            drawList.AddRect(min, max, WithAlpha(SlotOverlay.Highlight, pulse * opacity), 4, ImDrawFlags.None, 3);
        }

        if (live.Flashing) drawList.AddRectFilled(min, max, WithAlpha(White, 0.35f), 4);
    }

    /// <summary>Shades the part of the clock that is still to go.</summary>
    private static void DrawCooldown(ImDrawListPtr drawList, Vector2 min, Vector2 max, float left, float opacity)
    {
        var center = (min + max) / 2;
        var radius = (max - min).Length() / 2;
        var end = MathF.PI * 1.5f;
        var start = end - (left * MathF.Tau);

        drawList.PushClipRect(min, max, true);
        // ImGui only fills convex shapes, so anything over half a turn is drawn in two parts.
        var middle = Math.Max(start, end - MathF.PI);
        FillWedge(drawList, center, radius, middle, end, opacity);
        if (start < middle) FillWedge(drawList, center, radius, start, middle, opacity);
        drawList.PopClipRect();
    }

    private static void FillWedge(ImDrawListPtr drawList, Vector2 center, float radius, float from, float to, float opacity)
    {
        drawList.PathLineTo(center);
        drawList.PathArcTo(center, radius, from, to, 24);
        drawList.PathFillConvex(WithAlpha(Shade, opacity));
    }

    /// <summary>Where to draw a bar so it can be reached. The saved position stays, in case the window grows again.</summary>
    private static Vector2 KeepOnScreen(CustomBar bar, float handle)
    {
        var first = new Vector2(0, handle);
        var last = Vector2.Max(first, ImGuiHelpers.MainViewport.Size - new Vector2(bar.SlotSize));
        return Vector2.Clamp(bar.Position, first, last);
    }

    private static uint WithAlpha(uint color, float alpha)
        => (color & 0xFFFFFF) | ((uint)(Math.Clamp(alpha, 0, 1) * 255) << 24);
}
