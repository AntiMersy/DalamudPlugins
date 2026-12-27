using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;
using Action = Lumina.Excel.Sheets.Action;

namespace CrossKeys;

/// <summary>The settings page with exceptions for single skills.</summary>
internal sealed class SkillsTab(Configuration config) : SettingsTab(config)
{
    private const float ColumnWidth = 92;

    private List<Entry>? entries;
    private uint loadedJob;
    private string search = string.Empty;

    private sealed record Entry(uint Id, string Name, uint Icon, bool IsGround, bool IsFriendly);

    internal override void Draw()
    {
        if (entries == null || loadedJob != BarSlots.CurrentJob)
        {
            loadedJob = BarSlots.CurrentJob;
            entries = Load();
        }

        Ui.Heading("Skill rules");
        Ui.Note("For the skills of your current job. Ignore aim: the skill keeps the target the game would give it. "
                + "By hand: a ground skill waits for a second press. Party wheel: hold its key to choose an ally.");
        Ui.Gap(4);
        ImGui.SetNextItemWidth(260 * ImGuiHelpers.GlobalScale);
        ImGui.InputTextWithHint("##skill", "Search skills", ref search, 64);
        DrawTitles();
        foreach (var entry in entries)
        {
            if (entry.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)) DrawEntry(entry);
        }

        if (entries.Count == 0) Ui.Note("Log in to see your skills.");
        Ui.Gap();
    }

    private static List<Entry> Load()
    {
        var found = new List<Entry>();
        var sheet = Service.Data.GetExcelSheet<Action>();
        foreach (var entry in ActionCatalog.Actions())
        {
            if (entry.Content.Type != HotbarSlotType.Action || sheet.GetRowOrDefault(entry.Content.Id) is not { } action) continue;
            found.Add(new Entry(entry.Content.Id, entry.Name, entry.Icon, action.TargetArea, Aim.IsFriendly(action)));
        }

        return found;
    }

    private static void DrawTitles()
    {
        using var font = Theme.Small.Push();
        var scale = ImGuiHelpers.GlobalScale;
        var start = ImGui.GetCursorScreenPos();
        var right = start.X + Ui.Width;
        string[] titles = ["Ignore aim", "By hand", "Party wheel"];
        for (var i = 0; i < titles.Length; i++)
        {
            var x = right - ((titles.Length - i) * ColumnWidth * scale) + ((ColumnWidth * scale) - ImGui.CalcTextSize(titles[i]).X) / 2;
            ImGui.GetWindowDrawList().AddText(new Vector2(x, start.Y), Theme.Paint(Theme.Muted), titles[i]);
        }

        ImGui.Dummy(new Vector2(0, ImGui.GetTextLineHeight()));
    }

    private void DrawEntry(Entry entry)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var start = ImGui.GetCursorScreenPos();
        var height = MathF.Floor(38 * scale);
        var size = new Vector2(Ui.Width, height);

        // Rows out of view are only spaced, so their icons are not loaded.
        if (!ImGui.IsRectVisible(size))
        {
            ImGui.Dummy(size);
            return;
        }

        var drawList = ImGui.GetWindowDrawList();
        var icon = new Vector2(30 * scale);
        var iconMin = start + new Vector2(4 * scale, (height - icon.Y) / 2);
        BarOverlay.DrawIcon(drawList, entry.Icon, iconMin, iconMin + icon, Theme.Paint(Theme.White));
        BarOverlay.DrawSlotBorder(drawList, iconMin, iconMin + icon, 1, false);
        drawList.AddText(start + new Vector2(46 * scale, (height - ImGui.GetTextLineHeight()) / 2), Theme.Paint(Theme.Text), entry.Name);

        ImGui.PushID((int)entry.Id);
        var right = start.X + size.X;
        DrawTick(right - (3 * ColumnWidth * scale), start.Y, height, 0, Config.SkipAiming, entry.Id);
        if (entry.IsGround) DrawTick(right - (2 * ColumnWidth * scale), start.Y, height, 1, Config.PlaceByHand, entry.Id);
        if (entry.IsFriendly) DrawTick(right - (ColumnWidth * scale), start.Y, height, 2, Config.PartyWheelSkills, entry.Id);
        ImGui.PopID();

        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(size);
        drawList.AddRectFilled(start + new Vector2(0, height), start + new Vector2(size.X, height + 1), Theme.Paint(Theme.RowLine));
    }

    private void DrawTick(float x, float y, float height, int column, HashSet<uint> rules, uint id)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var box = MathF.Floor(20 * scale);
        ImGui.SetCursorScreenPos(new Vector2(x, y));
        var clicked = ImGui.InvisibleButton($"##tick{column}", new Vector2(ColumnWidth * scale, height));
        var min = new Vector2(MathF.Floor(x + (((ColumnWidth * scale) - box) / 2)), MathF.Floor(y + ((height - box) / 2)));
        Ui.DrawCheck(ImGui.GetWindowDrawList(), min, box, rules.Contains(id), ImGui.IsItemHovered());
        if (!clicked) return;
        if (!rules.Remove(id)) rules.Add(id);
        Config.Save();
    }
}
