using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace ShowTheThing;

/// <summary>The window for choosing the icon and the corner icon of one thing.</summary>
internal sealed class IconPicker : Window
{
    private const int NumbersPerPage = 1000;
    private const float CellSize = 48;

    private readonly Configuration config;
    private readonly IconRules rules;
    private readonly Cures cures;
    private readonly Dictionary<int, List<IconEntry>> pages = [];

    private IconRule rule = new();
    private bool corner;
    private int page;
    private string search = string.Empty;
    private int firstNumber = 210000;
    private List<IconEntry> found = [];
    private (int Page, string Search, int First) foundFor = (-1, string.Empty, 0);

    internal IconPicker(Configuration config, IconRules rules, Cures cures)
        : base("Choose an icon###ShowTheThingPicker", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.rules = rules;
        this.cures = cures;
        AllowPinning = false;
        AllowClickthrough = false;
        Size = new Vector2(680, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(560, 440) };
    }

    private static int NumbersPage => IconCatalog.Pages.Length;

    /// <summary>Opens for one thing. Its own icon is shown next to the new one.</summary>
    internal void Open(Thing thing, string name, uint ownIcon)
    {
        rule = rules.Find(thing) ?? new IconRule { Type = thing.Type, Id = thing.Id };
        rule.Name = name;
        rule.OwnIcon = ownIcon;
        IsOpen = true;
        BringToFront();
    }

    public override void PreDraw()
    {
        Theme.Push();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(22, 18) * ImGuiHelpers.GlobalScale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        Theme.Pop();
    }

    public override void Draw()
    {
        if (Ui.TitleBar("Choose an icon")) IsOpen = false;
        DrawHeader();
        Ui.Gap(8);

        var scale = ImGuiHelpers.GlobalScale;
        var room = ImGui.GetContentRegionAvail();
        if (ImGui.BeginChild("##pages", new Vector2(130 * scale, room.Y)))
        {
            for (var i = 0; i <= NumbersPage; i++)
            {
                if (Ui.ListItem(i == NumbersPage ? "By number" : IconCatalog.Pages[i].Title, page == i)) page = i;
            }
        }

        ImGui.EndChild();
        ImGui.SameLine(0, 16 * scale);
        if (ImGui.BeginChild("##icons", ImGui.GetContentRegionAvail()))
        {
            DrawSearch();
            DrawGrid(FindIcons());
        }

        ImGui.EndChild();
    }

    /// <summary>Shows how the slot looks now, and which of the two icons is being chosen.</summary>
    private void DrawHeader()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var size = new Vector2(64 * scale);
        var min = ImGui.GetCursorScreenPos();
        ImGui.Dummy(size);
        DrawPreview(ImGui.GetWindowDrawList(), rule, min, min + size);

        ImGui.SameLine(0, 16 * scale);
        ImGui.BeginGroup();
        ImGui.TextUnformatted(rule.Name.Length > 0 ? rule.Name : "Unknown");
        if (Ui.Choose("Icon", !corner)) corner = false;
        ImGui.SameLine();
        if (Ui.Choose("Corner icon", corner)) corner = true;
        ImGui.SameLine(0, 24 * scale);
        DrawResets();
        ImGui.EndGroup();
    }

    private void DrawResets()
    {
        if (!corner)
        {
            ImGui.BeginDisabled(rule.Icon == 0);
            if (ImGui.Button("Use its own icon")) rules.SetIcon(rule, 0);
            ImGui.EndDisabled();
            return;
        }

        ImGui.BeginDisabled(rule.CornerIcon == 0 || (rule.CornerIcon == null && cures.GetIcon(rule.Thing) == 0));
        if (ImGui.Button("No corner icon")) rules.SetCornerIcon(rule, 0);
        ImGui.EndDisabled();
        if (cures.GetName(rule.Thing) is not { } cure || rule.CornerIcon == null) return;
        ImGui.SameLine();
        if (ImGui.Button($"Show {cure}")) rules.SetCornerIcon(rule, null);
    }

    /// <summary>Draws a slot with both icons, the same way it looks on a hotbar.</summary>
    internal void DrawPreview(ImDrawListPtr drawList, IconRule shown, Vector2 min, Vector2 max)
    {
        drawList.AddRectFilled(min, max, Theme.Paint(Theme.Panel));
        IconArt.Draw(Service.Textures, drawList, shown.Icon != 0 ? shown.Icon : shown.OwnIcon, min, max, Theme.Paint(Theme.White));
        var small = shown.CornerIcon ?? (config.ShowCures ? cures.GetIcon(shown.Thing) : 0);
        IconArt.DrawInCorner(Service.Textures, drawList, small, min, max, config.Corner, config.CornerSize);
        drawList.AddRect(min, max, Theme.Paint(Theme.Bronze));
    }

    private void DrawSearch()
    {
        ImGui.SetNextItemWidth(-1);
        if (page != NumbersPage)
        {
            ImGui.InputTextWithHint("##search", "Search by name or number", ref search, 64);
            return;
        }

        if (ImGui.InputInt("##first", ref firstNumber, NumbersPerPage, NumbersPerPage * 10)) firstNumber = Math.Clamp(firstNumber, 0, 999_000);
    }

    private List<IconEntry> FindIcons()
    {
        var wanted = (page, search, firstNumber);
        if (foundFor == wanted) return found;
        foundFor = wanted;
        if (page == NumbersPage) return found = IconCatalog.ByNumber((uint)firstNumber, NumbersPerPage);

        if (!pages.TryGetValue(page, out var all)) pages[page] = all = IconCatalog.Load(page);
        return found = search.Length == 0
            ? all
            : all.Where(e => e.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || e.Icon.ToString() == search).ToList();
    }

    /// <summary>Only the rows in view are drawn, because a page can have thousands of icons.</summary>
    private void DrawGrid(List<IconEntry> entries)
    {
        // Each page starts at its top.
        if (!ImGui.BeginChild($"##grid{page}{search}"))
        {
            ImGui.EndChild();
            return;
        }

        if (entries.Count == 0) Ui.Note(page == NumbersPage ? "No icons have these numbers." : "Nothing has this name.");
        var cell = MathF.Floor(CellSize * ImGuiHelpers.GlobalScale);
        var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / cell));
        var rows = (entries.Count + columns - 1) / columns;
        var start = ImGui.GetCursorPos();
        var firstRow = Math.Max(0, (int)((ImGui.GetScrollY() - start.Y) / cell));
        var lastRow = Math.Min(rows, firstRow + (int)(ImGui.GetWindowHeight() / cell) + 2);
        for (var i = firstRow * columns; i < Math.Min(lastRow * columns, entries.Count); i++)
        {
            ImGui.SetCursorPos(start + (new Vector2(i % columns, i / columns) * cell));
            DrawEntry(entries[i], i, cell);
        }

        ImGui.SetCursorPos(start);
        ImGui.Dummy(new Vector2(cell, Math.Max(1, rows * cell)));
        ImGui.EndChild();
    }

    private void DrawEntry(IconEntry entry, int index, float cell)
    {
        var min = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton($"##{index}", new Vector2(cell)))
        {
            if (corner) rules.SetCornerIcon(rule, entry.Icon);
            else rules.SetIcon(rule, entry.Icon);
        }

        var hovered = ImGui.IsItemHovered();
        var gap = new Vector2(MathF.Floor(3 * ImGuiHelpers.GlobalScale));
        var drawList = ImGui.GetWindowDrawList();
        var max = min + new Vector2(cell);
        IconArt.Draw(Service.Textures, drawList, entry.Icon, min + gap, max - gap, Theme.Paint(Theme.White));
        var chosen = entry.Icon == (corner ? rule.CornerIcon : rule.Icon);
        if (chosen || hovered) drawList.AddRect(min + Vector2.One, max - Vector2.One, Theme.Paint(Theme.Gold, chosen ? 1 : 0.6f), 0, ImDrawFlags.None, chosen ? 2 : 1);
        if (hovered) Theme.Tooltip(entry.Name.Length > 0 ? $"{entry.Name}\nNumber {entry.Icon}" : $"Number {entry.Icon}");
    }
}
