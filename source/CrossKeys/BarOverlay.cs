using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the player's own hotbars and handles the mouse on them.</summary>
internal sealed class BarOverlay(
    Configuration config, BarSlots slots, Binder binder, GameDrag drag, KeyListener keys, SlotPicker picker, Support support)
{
    private const ImGuiWindowFlags BarFlags =
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove
        | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav
        | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoDocking;

    /// <summary>The part of a game icon that is cut off on every side, which holds its own round frame.</summary>
    private const float IconEdge = 0.04f;

    private Press? held;
    private bool overAnyBar;
    private bool choosingIcons;
    private bool failed;

    /// <summary>While on, bars can be moved and their slots changed, and clicking does not use them.</summary>
    internal bool Editing { get; set; }

    /// <summary>A mouse press that began on a slot.</summary>
    private sealed class Press(SlotRef slot, LiveSlot? live, Vector2 start, bool canDrag)
    {
        internal SlotRef Slot { get; } = slot;
        internal LiveSlot? Live { get; } = live;
        internal Vector2 Start { get; } = start;
        internal bool CanDrag { get; } = canDrag;
        internal bool Dragging { get; set; }
    }

    /// <summary>Forgets a drag that was cut short. Without this it could end as a drop while no bar is on screen.</summary>
    internal void Cancel()
    {
        held = null;
        drag.Hovered = null;
    }

    internal void Draw()
    {
        var mouse = ImGui.GetMousePos();
        SlotRef? hovered = null;
        overAnyBar = false;
        choosingIcons = ShowTheThingLink.Editing;

        if (failed || Service.Condition[ConditionFlag.BetweenAreas] || Service.Condition[ConditionFlag.BetweenAreas51])
        {
            Cancel();
        }
        else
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

        drag.Hovered = hovered is { } h && config.GetBar(h.Bar) is { } target && CanChange(target) && Shown(h) == h ? hovered : null;
        FollowPress(mouse, hovered, overAnyBar);
    }

    private SlotRef? DrawBar(CustomBar bar, Vector2 mouse)
    {
        var handle = Editing ? ImGui.GetTextLineHeight() + 6 : 0;
        var position = KeepOnScreen(bar, handle);
        var origin = ImGuiHelpers.MainViewport.Pos + position;
        var showEmpty = bar.ShowEmptySlots || Editing || binder.Pointing
            || ((drag.Active || held is { Dragging: true }) && CanChange(bar));
        var hovered = FindHovered(bar, origin, mouse);
        overAnyBar |= Binder.Contains(origin, origin + bar.Size, mouse);

        // Gaps and hidden empty slots let the mouse through to the game.
        var interactive = Editing || (hovered is { } h && slots.GetContent(Shown(h)) != null);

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
                var live = slots.Get(Shown(slot));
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
        var lit = ImGui.IsItemHovered() || ImGui.IsItemActive();
        drawList.AddRectFilled(min, max, Theme.Paint(lit ? Theme.RowLine : Theme.Window, 0.95f));
        drawList.AddRect(min, max, Theme.Paint(lit ? Theme.Gold : Theme.Bronze));
        drawList.PushClipRect(min, max, true);
        drawList.AddText(min + new Vector2(7, 3), Theme.Paint(Theme.Gold), bar.Name);
        drawList.PopClipRect();
        if (ImGui.IsItemHovered()) Theme.Tooltip("Drag to move");
    }

    private void DrawSlot(CustomBar bar, SlotRef slot, LiveSlot? live, Vector2 min, Vector2 max, bool hovered)
    {
        ImGui.SetCursorScreenPos(min);
        ImGui.InvisibleButton($"##slot{slot.Index}", max - min);
        var mouseOver = ImGui.IsItemHovered();
        HandleMouse(bar, slot, live);

        var drawList = ImGui.GetWindowDrawList();
        DrawSlotBack(drawList, min, max, (live != null ? 0.95f : 0.55f) * bar.Opacity);
        DrawSlotBorder(drawList, min, max, bar.Opacity, mouseOver && !binder.Pointing);
        if (live != null) DrawLive(drawList, live, min, max, bar.Opacity);

        if (binder.Pointing) SlotOverlay.DrawOutline(drawList, min, max, binder.Offer(slot, min, max));
        else if (hovered && CanChange(bar) && (drag.Active || held is { Dragging: true })) SlotOverlay.DrawOutline(drawList, min, max, true);

        if ((config.ShowLabels || binder.Pointing) && config.GetBind(slot) is { } bind)
            SlotOverlay.DrawKey(drawList, min, max, bind.ShortName);

        if (!mouseOver || binder.Pointing || held != null) return;
        var name = live?.Name ?? "Empty slot";
        if (choosingIcons && !Editing && live != null) name += "\nClick to change its icon";
        Theme.Tooltip(Editing ? $"{name}\nClick to change, drag to move or take off, right-click to empty" : name);
    }

    private void HandleMouse(CustomBar bar, SlotRef slot, LiveSlot? live)
    {
        if (binder.Pointing || DateTime.UtcNow < drag.IgnoreClicksUntil) return;

        if (ImGui.IsItemClicked(ImGuiMouseButton.Left) && (Editing || live != null))
            held = new Press(slot, live, ImGui.GetMousePos(), CanChange(bar) && Shown(slot) == slot);
        else if (Editing && ImGui.IsItemClicked(ImGuiMouseButton.Right))
            slots.SetContent(slot, null);
    }

    /// <summary>
    /// Follows a pressed slot until the button is let go. A plain click uses the slot, or opens the picker in
    /// edit mode. A drag moves the icon to another slot, or takes it off when it ends away from the bars.
    /// </summary>
    private void FollowPress(Vector2 mouse, SlotRef? hovered, bool overBar)
    {
        if (held is not { } press) return;

        // The slot can change during a press, for example on a job change. Then the press no longer means anything.
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Right) || slots.Get(Shown(press.Slot)) != press.Live)
        {
            held = null;
            return;
        }

        if (press.CanDrag && press.Live != null && Vector2.Distance(press.Start, mouse) > ImGui.GetIO().MouseDragThreshold)
            press.Dragging = true;

        if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            if (press.Dragging) DrawDragged(press.Live!, mouse);
            return;
        }

        held = null;
        if (!press.Dragging)
        {
            if (hovered != press.Slot) return;
            if (Editing) picker.Open(press.Slot);
            else if (choosingIcons && press.Live is { } live) ShowTheThingLink.Choose(live.Content, live.Name, live.OwnIcon);
            else keys.Click(press.Slot);
        }
        else if (hovered is { } to)
        {
            if (to != press.Slot && config.GetBar(to.Bar) is { } bar && CanChange(bar)) slots.Swap(press.Slot, to);
        }
        else if (!overBar)
        {
            slots.SetContent(press.Slot, null);
        }
    }

    private static void DrawDragged(LiveSlot live, Vector2 mouse)
    {
        if (live.Icon == 0) return;
        var half = new Vector2(20) * ImGuiHelpers.GlobalScale;
        DrawIcon(ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport), live.Icon, mouse - half, mouse + half, Theme.Paint(Theme.White, 0.85f));
    }

    /// <summary>The slot whose contents are drawn. In support mode another bar can stand in, but not while editing.</summary>
    private SlotRef Shown(SlotRef slot) => Editing ? slot : support.Map(slot);

    private bool CanChange(CustomBar bar) => Editing || !bar.Locked;

    private string? CooldownText(LiveSlot live)
    {
        if (live.GlobalCooldownSeconds > 0)
            return config.ShowGlobalCooldownSeconds ? live.GlobalCooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture) : null;
        return live.CooldownSeconds > 0 && !live.HasCharge ? live.CooldownSeconds.ToString() : null;
    }

    internal static void DrawSlotBack(ImDrawListPtr drawList, Vector2 min, Vector2 max, float opacity)
        => drawList.AddRectFilled(min, max, Theme.Paint(Theme.Panel, opacity));

    internal static void DrawSlotBorder(ImDrawListPtr drawList, Vector2 min, Vector2 max, float opacity, bool lit)
        => drawList.AddRect(min, max, Theme.Paint(lit ? Theme.Gold : Theme.Bronze, opacity));

    internal static void DrawIcon(ImDrawListPtr drawList, uint icon, Vector2 min, Vector2 max, uint tint)
    {
        IconArt.Draw(Service.Textures, drawList, icon, min, max, tint, IconEdge);
    }

    internal void DrawLive(ImDrawListPtr drawList, LiveSlot live, Vector2 min, Vector2 max, float opacity)
    {
        live.Update();
        if (live.Icon != 0)
        {
            var tint = live.Usable ? Theme.White : 0x707070u;
            DrawIcon(drawList, live.Icon, min + Vector2.One, max - Vector2.One, Theme.Paint(tint, opacity));
        }

        var chosen = live.Chosen;
        IconArt.DrawInCorner(Service.Textures, drawList, chosen.CornerIcon, min + Vector2.One, max - Vector2.One, chosen.Corner, chosen.Size, opacity);

        if (live.CooldownLeft > 0)
        {
            // While only a used charge comes back the action still works, so that is drawn fainter.
            var recharging = live.HasCharge && live.GlobalCooldownSeconds <= 0;
            DrawCooldown(drawList, min, max, live.CooldownLeft, (recharging ? 0.35f : 0.7f) * opacity);
        }

        var size = max.Y - min.Y;
        if (CooldownText(live) is { } text)
        {
            var font = SlotOverlay.FitFont(text, size * 0.5f, size - 4);
            var textSize = ImGui.CalcTextSize(text) * font / ImGui.GetFontSize();
            SlotOverlay.DrawText(drawList, ((min + max) - textSize) / 2, font, Theme.Paint(Theme.White), text);
        }

        if (live.Count is { } count)
        {
            var label = count.ToString();
            var font = SlotOverlay.FitFont(label, size * 0.36f, size - 4);
            var top = max.Y - (ImGui.GetTextLineHeight() * font / ImGui.GetFontSize()) - 1;
            SlotOverlay.DrawText(drawList, new Vector2(min.X + 4, top), font, Theme.Paint(count == 0 ? Theme.Enemy : Theme.White), label);
        }

        if (!live.InRange)
            SlotOverlay.DrawText(drawList, min + new Vector2(4, 1), size * 0.36f, Theme.Paint(Theme.Enemy), "X");

        if (live.Highlighted)
        {
            var pulse = 0.6f + (0.4f * MathF.Sin((float)ImGui.GetTime() * 8));
            drawList.AddRect(min, max, Theme.Paint(Theme.Gold, pulse * opacity), 0, ImDrawFlags.None, 3);
        }

        if (live.Flashing) drawList.AddRectFilled(min, max, Theme.Paint(Theme.PaleGold, 0.4f));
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
        drawList.PathFillConvex(Theme.Paint(Theme.Black, opacity));
    }

    /// <summary>Where to draw a bar so it can be reached. The saved position stays, in case the window grows again.</summary>
    private static Vector2 KeepOnScreen(CustomBar bar, float handle)
    {
        var first = new Vector2(0, handle);
        var last = Vector2.Max(first, ImGuiHelpers.MainViewport.Size - new Vector2(bar.SlotSize));
        return Vector2.Clamp(bar.Position, first, last);
    }
}
