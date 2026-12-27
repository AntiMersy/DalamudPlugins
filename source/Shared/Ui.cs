using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace Shared;

/// <summary>The building blocks of the settings pages: columns of rows with a thin line under each.</summary>
internal static class Ui
{
    private const float RowHeight = 42;
    private const float SliderValueWidth = 48;

    private static readonly ImGuiCol[] SliderColors =
    [
        ImGuiCol.FrameBg, ImGuiCol.FrameBgHovered, ImGuiCol.FrameBgActive,
        ImGuiCol.SliderGrab, ImGuiCol.SliderGrabActive, ImGuiCol.Text,
    ];

    private static float pageWidth;
    private static float columnWidth;

    /// <summary>The slider whose value is being typed, so it is drawn as a text box.</summary>
    private static string? typing;

    private static string filter = string.Empty;

    /// <summary>The page name to show above the first row that is found.</summary>
    private static string? pendingHeading;

    /// <summary>True while only rows that match a search are drawn, without headings and notes.</summary>
    internal static bool Searching => filter.Length > 0;

    /// <summary>Whether the last control was just let go after a change, which is the time to save.</summary>
    internal static bool Edited { get; private set; }

    private static float Scale => ImGuiHelpers.GlobalScale;

    /// <summary>The width rows fill: the current column, or what is left of the window.</summary>
    internal static float Width => columnWidth > 0 ? columnWidth : Room;

    private static float Room
        => pageWidth > 0 ? Math.Min(pageWidth, ImGui.GetContentRegionAvail().X) : ImGui.GetContentRegionAvail().X;

    /// <summary>Draws a page that scrolls. The scroll bar stays in the edge of the window, next to the rows.</summary>
    internal static void Page(string id, Action draw)
    {
        var size = ImGui.GetContentRegionAvail();
        if (ImGui.BeginChild(id, size + new Vector2(18 * Scale, 0)))
        {
            pageWidth = size.X;
            try
            {
                draw();
            }
            finally
            {
                pageWidth = 0;
            }
        }

        ImGui.EndChild();
    }

    /// <summary>Draws only the rows of a page that have this text.</summary>
    /// <returns>True when something was found.</returns>
    internal static bool Search(string text, string page, Action draw)
    {
        filter = text;
        pendingHeading = page;
        ImGui.PushID(page);
        try
        {
            draw();
            return pendingHeading == null;
        }
        finally
        {
            filter = string.Empty;
            pendingHeading = null;
            ImGui.PopID();
        }
    }

    /// <summary>Whether a search leaves this row out. The first row that stays gets the name of its page above it.</summary>
    private static bool IsLeftOut(string label, string? note = null)
    {
        Edited = false;
        if (!Searching) return false;
        if (!label.Contains(filter, StringComparison.OrdinalIgnoreCase) && note?.Contains(filter, StringComparison.OrdinalIgnoreCase) != true) return true;
        if (pendingHeading is not { } page) return false;

        pendingHeading = null;
        var text = filter;
        filter = string.Empty;
        Gap();
        Heading(page);
        filter = text;
        return false;
    }

    /// <summary>Draws two columns next to each other.</summary>
    /// <param name="share">How much of the width the left one gets.</param>
    internal static void Columns(Action left, Action right, float share = 0.5f)
    {
        if (Searching)
        {
            left();
            right();
            return;
        }

        var gap = MathF.Floor(32 * Scale);
        var room = Room - gap;
        var leftWidth = MathF.Floor(room * share);
        var start = ImGui.GetCursorPos();
        var bottom = DrawColumn(start, leftWidth, left);
        bottom = Math.Max(bottom, DrawColumn(start + new Vector2(leftWidth + gap, 0), MathF.Floor(room - leftWidth), right));
        ImGui.SetCursorPos(new Vector2(start.X, bottom));
        ImGui.Dummy(Vector2.Zero);
    }

    private static float DrawColumn(Vector2 start, float width, Action draw)
    {
        ImGui.SetCursorPos(start);
        ImGui.BeginGroup();
        columnWidth = width;
        try
        {
            draw();
        }
        finally
        {
            columnWidth = 0;
            ImGui.EndGroup();
        }

        return ImGui.GetCursorPosY();
    }

    internal static void Gap(float height = 12)
    {
        if (!Searching) ImGui.Dummy(new Vector2(0, height * Scale));
    }

    internal static void Heading(string text)
    {
        if (Searching) return;
        using (Theme.Heading.Push()) ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(Theme.Paint(Theme.Gold)), text);
        ImGui.Dummy(Vector2.Zero);
    }

    internal static void Note(string text)
    {
        if (Searching) return;
        using var font = Theme.Small.Push();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Paint(Theme.Muted));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Width);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }

    /// <summary>A row of page names. Returns the one that is open after any click.</summary>
    internal static int Tabs(string[] names, int open)
    {
        var drawList = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var height = MathF.Floor(38 * Scale);
        var line = MathF.Floor(start.Y + height);
        var windowLeft = ImGui.GetWindowPos().X;
        var windowRight = windowLeft + ImGui.GetWindowWidth();
        drawList.PushClipRect(new Vector2(windowLeft, start.Y), new Vector2(windowRight, line + 2));
        drawList.AddRectFilled(new Vector2(windowLeft, line), new Vector2(windowRight, line + 1), Theme.Paint(Theme.Bronze));
        drawList.PopClipRect();

        var x = start.X;
        for (var i = 0; i < names.Length; i++)
        {
            var size = ImGui.CalcTextSize(names[i]);
            var tab = new Vector2(size.X + (26 * Scale), height);
            var min = new Vector2(x, start.Y);
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton(names[i], tab)) open = i;
            var color = open == i ? Theme.Gold : ImGui.IsItemHovered() ? Theme.Text : Theme.Muted;
            drawList.AddText(min + ((tab - size) / 2), Theme.Paint(color), names[i]);
            if (open == i)
                drawList.AddRectFilled(new Vector2(x, line - (2 * Scale)), new Vector2(x + tab.X, line + 1), Theme.Paint(Theme.Gold));
            x += tab.X;
        }

        ImGui.SetCursorScreenPos(start + new Vector2(0, height));
        ImGui.Dummy(Vector2.Zero);
        return open;
    }

    /// <summary>A name in a list where one is chosen.</summary>
    internal static bool ListItem(string text, bool selected, bool dimmed = false)
    {
        var size = new Vector2(Width, 34 * Scale);
        var min = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(text, size);
        var drawList = ImGui.GetWindowDrawList();
        var max = min + size;
        if (selected || ImGui.IsItemHovered()) drawList.AddRectFilled(min, max, Theme.Paint(Theme.Gold, selected ? 0.12f : 0.06f));
        if (selected) drawList.AddRectFilled(min, new Vector2(min.X + (2 * Scale), max.Y), Theme.Paint(Theme.Gold));

        drawList.PushClipRect(min, max, true);
        var color = selected ? Theme.Gold : dimmed ? Theme.Muted : Theme.Text;
        drawList.AddText(min + new Vector2(12 * Scale, (size.Y - ImGui.GetTextLineHeight()) / 2), Theme.Paint(color), text);
        drawList.PopClipRect();
        return clicked;
    }

    /// <summary>A setting that is on or off. The whole row can be clicked.</summary>
    internal static bool Toggle(string label, ref bool value, string? note = null, string? help = null)
    {
        if (IsLeftOut(label, note)) return false;
        var box = MathF.Floor(20 * Scale);
        var padding = 9 * Scale;
        var side = 4 * Scale;
        var room = Width - box - (24 * Scale);

        var labelHeight = ImGui.CalcTextSize(label, false, room).Y;
        var noteHeight = 0f;
        if (note != null)
        {
            using (Theme.Small.Push()) noteHeight = ImGui.CalcTextSize(note, false, room).Y + (2 * Scale);
        }

        var textHeight = labelHeight + noteHeight;
        var size = new Vector2(Width, MathF.Floor(Math.Max(textHeight, box) + (padding * 2)));
        var min = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(label, size);
        var hovered = ImGui.IsItemHovered();
        if (clicked) value = !value;
        if (hovered && help != null) Theme.Tooltip(help);

        var drawList = ImGui.GetWindowDrawList();
        if (hovered) drawList.AddRectFilled(min, min + size, Theme.Paint(Theme.Gold, 0.05f));
        var text = min + new Vector2(side, (size.Y - textHeight) / 2);
        DrawWrapped(drawList, text, Theme.Text, label, room);
        if (note != null)
        {
            using (Theme.Small.Push()) DrawWrapped(drawList, text + new Vector2(0, labelHeight + (2 * Scale)), Theme.Muted, note, room);
        }

        var boxMin = Whole(min + new Vector2(size.X - box - side, (size.Y - box) / 2));
        DrawCheck(drawList, boxMin, box, value, hovered);
        EndRow(min, size.Y);
        return clicked;
    }

    internal static void DrawCheck(ImDrawListPtr drawList, Vector2 min, float size, bool on, bool hovered)
    {
        var max = min + new Vector2(size);
        drawList.AddRectFilled(min, max, Theme.Paint(Theme.Panel));
        drawList.AddRect(min, max, Theme.Paint(on || hovered ? Theme.Gold : Theme.Bronze));
        if (on) Diamond(drawList, (min + max) / 2, size * 0.3f, Theme.Paint(Theme.Gold));
    }

    internal static void Diamond(ImDrawListPtr drawList, Vector2 center, float radius, uint color)
        => drawList.AddQuadFilled(
            center - new Vector2(0, radius), center + new Vector2(radius, 0),
            center + new Vector2(0, radius), center - new Vector2(radius, 0), color);

    internal static bool Slider(string label, ref float value, float min, float max, string unit = "", int decimals = 0)
    {
        if (IsLeftOut(label)) return false;
        var start = BeginControl(label);
        var typed = BeginSlider(label);
        var changed = ImGui.SliderFloat($"##{label}", ref value, min, max, $"%.{decimals}f", ImGuiSliderFlags.AlwaysClamp);
        EndSlider(label, typed, (value - min) / (max - min), value.ToString($"F{decimals}", CultureInfo.InvariantCulture) + unit);
        EndControl(start);
        return changed;
    }

    internal static bool Slider(string label, ref int value, int min, int max)
    {
        if (IsLeftOut(label)) return false;
        var start = BeginControl(label);
        var typed = BeginSlider(label);
        var changed = ImGui.SliderInt($"##{label}", ref value, min, max, "%d", ImGuiSliderFlags.AlwaysClamp);
        EndSlider(label, typed, (value - min) / (float)(max - min), value.ToString());
        EndControl(start);
        return changed;
    }

    /// <summary>Hides ImGui's own slider. It still does the work, and Ctrl+click still turns it into a text box.</summary>
    private static bool BeginSlider(string label)
    {
        var typed = typing == label;
        ImGui.SetNextItemWidth(MathF.Floor((Width * 0.5f) - (SliderValueWidth * Scale)));
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, 12 * Scale);
        if (typed) return true;

        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        foreach (var color in SliderColors) ImGui.PushStyleColor(color, 0u);
        return false;
    }

    private static void EndSlider(string label, bool typed, float part, string value)
    {
        ImGui.PopStyleVar(typed ? 1 : 2);
        if (!typed) ImGui.PopStyleColor(SliderColors.Length);

        var active = ImGui.IsItemActive();
        if (active && ImGui.GetIO().WantTextInput) typing = label;
        else if (typed && !active) typing = null;
        if (typed) return;

        var lit = active || ImGui.IsItemHovered();
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var reach = 7 * Scale;
        var y = MathF.Floor((min.Y + max.Y) / 2);
        var x = min.X + reach + ((max.X - min.X - (reach * 2)) * Math.Clamp(part, 0, 1));
        var half = MathF.Max(1, MathF.Floor(1.5f * Scale));
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(new Vector2(min.X, y - half), new Vector2(max.X, y + half), Theme.Paint(Theme.Bronze, 0.7f));
        drawList.AddRectFilled(new Vector2(min.X, y - half), new Vector2(x, y + half), Theme.Paint(Theme.Gold));
        Diamond(drawList, new Vector2(x, y), reach + (2 * Scale), Theme.Paint(Theme.Window));
        Diamond(drawList, new Vector2(x, y), reach, Theme.Paint(lit ? Theme.PaleGold : Theme.Gold));

        var size = ImGui.CalcTextSize(value);
        var text = new Vector2(max.X + (SliderValueWidth * Scale) - size.X, y - (size.Y / 2));
        drawList.AddText(text, Theme.Paint(Theme.PaleGold), value);
    }

    internal static bool Position(string label, ref Vector2 value)
    {
        var start = BeginControl(label);
        var changed = ImGui.DragFloat2($"##{label}", ref value, 1, 0, 10000, "%.0f");
        EndControl(start);
        return changed;
    }

    internal static bool TextBox(string label, ref string value, int length)
    {
        var start = BeginControl(label);
        var changed = ImGui.InputText($"##{label}", ref value, length);
        EndControl(start);
        return changed;
    }

    /// <summary>A row with a colour, given as red, green, blue.</summary>
    internal static bool Color(string label, ref uint rgb)
    {
        if (IsLeftOut(label)) return false;
        var start = BeginControl(label);
        var color = new Vector3((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) / 255;
        var changed = ImGui.ColorEdit3($"##{label}", ref color, ImGuiColorEditFlags.DisplayHex);
        if (changed) rgb = ((uint)MathF.Round(color.X * 255) << 16) | ((uint)MathF.Round(color.Y * 255) << 8) | (uint)MathF.Round(color.Z * 255);
        EndControl(start);
        return changed;
    }

    /// <summary>A row with a drop-down list where any number of things can be ticked.</summary>
    internal static bool Ticks<T>(string label, List<T> ticked, IEnumerable<(T Value, string Name)> choices, string none)
    {
        var all = choices.ToList();
        var names = all.Where(c => ticked.Contains(c.Value)).Select(c => c.Name).ToList();
        var changed = false;
        Combo(label, names.Count == 0 ? none : string.Join(", ", names), () =>
        {
            foreach (var (value, name) in all)
            {
                var on = ticked.Contains(value);
                if (!ImGui.Checkbox(name, ref on)) continue;
                if (on) ticked.Add(value);
                else ticked.Remove(value);
                changed = true;
            }
        });
        return changed;
    }

    /// <summary>A row with a drop-down list. <paramref name="choices"/> draws what is in the list.</summary>
    internal static void Combo(string label, string current, Action choices)
    {
        if (IsLeftOut(label)) return;
        var start = BeginControl(label);
        if (ImGui.BeginCombo($"##{label}", current))
        {
            choices();
            ImGui.EndCombo();
        }

        EndControl(start);
    }

    /// <summary>
    /// A row with a box that is clicked to choose something, such as a key. While <paramref name="waiting"/> is given,
    /// the box shows that text. A cross next to the box takes the choice away again.
    /// </summary>
    internal static bool Choice(string label, string? value, string empty, string? waiting, string? help, out bool removed)
    {
        removed = false;
        if (IsLeftOut(label)) return false;
        ImGui.PushID(label);
        var min = ImGui.GetCursorScreenPos();
        var width = Width;
        var height = MathF.Floor(RowHeight * Scale);
        var side = 4 * Scale;
        var drawList = ImGui.GetWindowDrawList();

        var labelSize = ImGui.CalcTextSize(label);
        drawList.AddText(min + new Vector2(side, (height - labelSize.Y) / 2), Theme.Paint(Theme.Text), label);
        if (help != null && ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(min, min + new Vector2(labelSize.X + side, height)))
            Theme.Tooltip(help);

        var text = waiting ?? value ?? empty;
        var textSize = ImGui.CalcTextSize(text);
        var cross = 24 * Scale;
        var room = width - labelSize.X - cross - (side * 3);
        var box = new Vector2(Math.Clamp(textSize.X + (22 * Scale), Math.Min(72 * Scale, room), room), 28 * Scale);
        var boxMin = Whole(min + new Vector2(width - box.X - side, (height - box.Y) / 2));
        var boxMax = Whole(boxMin + box);

        if (value != null && waiting == null)
        {
            ImGui.SetCursorScreenPos(boxMin - new Vector2(cross, 0));
            removed = ImGui.InvisibleButton("##remove", new Vector2(cross, box.Y));
            var over = ImGui.IsItemHovered();
            if (over) Theme.Tooltip("Remove");
            DrawCross(drawList, boxMin + new Vector2(-cross / 2, box.Y / 2), 4 * Scale, Theme.Paint(over ? Theme.Enemy : Theme.Muted, over ? 1 : 0.6f));
        }

        ImGui.SetCursorScreenPos(boxMin);
        var clicked = ImGui.InvisibleButton("##choose", box);
        var hovered = ImGui.IsItemHovered();
        drawList.AddRectFilled(boxMin, boxMax, Theme.Paint(waiting != null ? Theme.RowLine : value != null ? Theme.Raised : Theme.Window));
        drawList.AddRect(boxMin, boxMax, Theme.Paint(waiting != null || hovered ? Theme.Gold : Theme.Bronze));
        drawList.PushClipRect(boxMin, boxMax, true);
        var textX = Math.Max(6 * Scale, (box.X - textSize.X) / 2);
        var color = waiting != null ? Theme.PaleGold : value != null ? Theme.Gold : Theme.Muted;
        drawList.AddText(boxMin + new Vector2(textX, (box.Y - textSize.Y) / 2), Theme.Paint(color), text);
        drawList.PopClipRect();

        EndRow(min, height);
        ImGui.PopID();
        return clicked;
    }

    /// <summary>The filled button, for the one thing a page is most used for.</summary>
    internal static bool MainButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Paint(Theme.Gold));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.Paint(Theme.PaleGold));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.Paint(Theme.Gold, 0.8f));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Paint(Theme.Window));
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(4);
        return clicked;
    }

    /// <summary>One of a few buttons of which one is on.</summary>
    internal static bool Choose(string label, bool on)
    {
        if (on)
        {
            ImGui.PushStyleColor(ImGuiCol.Border, Theme.Paint(Theme.Gold));
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Paint(Theme.Gold));
        }

        var clicked = ImGui.Button(label);
        if (on) ImGui.PopStyleColor(2);
        return clicked;
    }

    /// <summary>The title line of a window, which can be dragged to move it. Returns true when the cross is clicked.</summary>
    internal static bool TitleBar(string title)
    {
        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        float height;
        using (Theme.Title.Push())
        {
            height = ImGui.GetTextLineHeight();
            ImGui.TextUnformatted(title);
        }

        var size = new Vector2(28 * Scale);
        var min = start + new Vector2(width - size.X, (height - size.Y) / 2);
        ImGui.SetCursorScreenPos(min);
        var closed = ImGui.InvisibleButton("##close", size);
        DrawCross(ImGui.GetWindowDrawList(), min + (size / 2), 6 * Scale, Theme.Paint(ImGui.IsItemHovered() ? Theme.Gold : Theme.Muted));
        ImGui.SetCursorScreenPos(start + new Vector2(0, height));
        ImGui.Dummy(Vector2.Zero);
        return closed;
    }

    /// <summary>Moves a point onto whole pixels, so thin borders stay sharp.</summary>
    private static Vector2 Whole(Vector2 point) => new(MathF.Floor(point.X), MathF.Floor(point.Y));

    private static void DrawCross(ImDrawListPtr drawList, Vector2 center, float reach, uint color)
    {
        drawList.AddLine(center - new Vector2(reach), center + new Vector2(reach), color, 1.5f * Scale);
        drawList.AddLine(center + new Vector2(reach, -reach), center + new Vector2(-reach, reach), color, 1.5f * Scale);
    }

    private static void DrawWrapped(ImDrawListPtr drawList, Vector2 pos, uint color, string text, float width)
        => drawList.AddText(ImGui.GetFont(), ImGui.GetFontSize(), pos, Theme.Paint(color), text, width);

    /// <summary>Draws a row's label and gets ready for a control on its right half.</summary>
    private static Vector2 BeginControl(string label)
    {
        var start = ImGui.GetCursorScreenPos();
        var height = RowHeight * Scale;
        var labelY = (height - ImGui.GetTextLineHeight()) / 2;
        var control = Width * 0.5f;
        ImGui.GetWindowDrawList().AddText(start + new Vector2(4 * Scale, labelY), Theme.Paint(Theme.Text), label);
        ImGui.SetCursorScreenPos(Whole(start + new Vector2(Width - control - (4 * Scale), (height - ImGui.GetFrameHeight()) / 2)));
        ImGui.SetNextItemWidth(MathF.Floor(control));
        return start;
    }

    private static void EndControl(Vector2 start)
    {
        Edited = ImGui.IsItemDeactivatedAfterEdit();
        EndRow(start, MathF.Floor(RowHeight * Scale));
    }

    private static void EndRow(Vector2 start, float height)
    {
        var y = start.Y + height;
        ImGui.GetWindowDrawList().AddRectFilled(new Vector2(start.X, y), new Vector2(start.X + Width, y + 1), Theme.Paint(Theme.RowLine));
        ImGui.SetCursorScreenPos(new Vector2(start.X, y + 1));
    }
}
