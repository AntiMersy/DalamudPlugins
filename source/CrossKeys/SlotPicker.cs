using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace CrossKeys;

/// <summary>The window for choosing what goes in a slot.</summary>
internal sealed class SlotPicker : Window
{
    private const int NormalHotbars = 10;
    private const int CrossHotbars = 8;
    private const int NormalSlots = 12;
    private const int CrossHotbarSlots = 16;

    private readonly Configuration config;
    private readonly BarSlots slots;
    private readonly Binder binder;
    private readonly Dictionary<string, List<CatalogEntry>> pages = [];

    private SlotRef target;
    private uint loadedJob;
    private string search = string.Empty;

    /// <summary>The open page: 0 for copying from the game, then the catalog pages in order.</summary>
    private int page;

    internal SlotPicker(Configuration config, BarSlots slots, Binder binder)
        : base("Choose what goes in this slot###CrossKeysSlot", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNavInputs)
    {
        this.config = config;
        this.slots = slots;
        this.binder = binder;
        RespectCloseHotkey = false;
        AllowPinning = false;
        AllowClickthrough = false;
        Size = new Vector2(580, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 420) };
    }

    internal void Open(SlotRef slot)
    {
        target = slot;
        pages.Clear();
        IsOpen = true;
        BringToFront();
    }

    public override void OnClose() => binder.Stop();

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
        if (config.GetBar(target.Bar) is not { } bar)
        {
            IsOpen = false;
            return;
        }

        if (loadedJob != BarSlots.CurrentJob)
        {
            loadedJob = BarSlots.CurrentJob;
            pages.Clear();
        }

        DrawHeader();
        Ui.Gap();

        var room = ImGui.GetContentRegionAvail();
        var listWidth = 130 * ImGuiHelpers.GlobalScale;
        if (ImGui.BeginChild("##pages", new Vector2(listWidth, room.Y)))
        {
            if (Ui.ListItem("Copy", page == 0)) page = 0;
            for (var i = 0; i < ActionCatalog.Pages.Length; i++)
            {
                if (Ui.ListItem(ActionCatalog.Pages[i].Title, page == i + 1)) page = i + 1;
            }
        }

        ImGui.EndChild();
        ImGui.SameLine(0, 16 * ImGuiHelpers.GlobalScale);
        if (ImGui.BeginChild($"##page{page}", ImGui.GetContentRegionAvail()))
        {
            if (page == 0) DrawCopy(bar);
            else DrawList(Load(ActionCatalog.Pages[page - 1]));
        }

        ImGui.EndChild();
    }

    private List<CatalogEntry> Load((string Title, Func<List<CatalogEntry>> Load) source)
    {
        if (!pages.TryGetValue(source.Title, out var entries)) pages[source.Title] = entries = source.Load();
        return entries;
    }

    private void DrawHeader()
    {
        if (Ui.TitleBar("Fill this slot")) IsOpen = false;
        Ui.Note($"{config.SlotName(target)}: {slots.Get(target)?.Name ?? "empty"}");

        var binding = binder.Target == target && !binder.Pointing;
        var bind = config.GetBind(target);
        if (ImGui.Button(binding ? "Press a key..." : bind == null ? "Set a key" : $"Key: {bind.LongName}"))
        {
            if (binding) binder.Stop();
            else binder.StartSlot(target);
        }

        if (bind != null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Remove key")) config.ClearBind(target);
        }

        ImGui.SameLine();
        if (ImGui.Button("Empty this slot")) slots.SetContent(target, null);
    }

    private void DrawList(List<CatalogEntry> entries)
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##search", "Search", ref search, 64);

        if (ImGui.BeginChild("##list"))
        {
            var iconSize = 32 * ImGuiHelpers.GlobalScale;
            var rowSize = new Vector2(ImGui.GetContentRegionAvail().X, iconSize);
            var any = false;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)) continue;
                any = true;

                // Rows out of view are only spaced, so their icons are not loaded.
                if (!ImGui.IsRectVisible(rowSize))
                {
                    ImGui.Dummy(rowSize);
                    continue;
                }

                var pos = ImGui.GetCursorScreenPos();
                if (ImGui.Selectable($"##{i}", slots.GetContent(target) == entry.Content, ImGuiSelectableFlags.None, rowSize))
                    Choose(entry.Content);

                var drawList = ImGui.GetWindowDrawList();
                DrawIcon(drawList, entry.Icon, pos, iconSize, false);
                var textPos = pos + new Vector2(iconSize + 8, (iconSize - ImGui.GetTextLineHeight()) / 2);
                drawList.AddText(textPos, Theme.Paint(Theme.Text), entry.Name);
            }

            if (!any) ImGui.TextDisabled("Nothing here.");
        }

        ImGui.EndChild();
    }

    private unsafe void DrawCopy(CustomBar bar)
    {
        Ui.Note("Click an icon from your game hotbars, or copy a whole hotbar onto this one.");
        var module = RaptureHotbarModule.Instance();
        if (module == null || !module->ModuleReady) return;

        if (ImGui.BeginChild("##copy"))
        {
            for (var i = 0; i < NormalHotbars + CrossHotbars; i++)
            {
                var cross = i >= NormalHotbars;
                var title = cross ? $"Cross hotbar {i - NormalHotbars + 1}" : $"Hotbar {i + 1}";
                DrawGameHotbar(module, bar, i, title, cross ? CrossHotbarSlots : NormalSlots);
            }
        }

        ImGui.EndChild();
    }

    private unsafe void DrawGameHotbar(RaptureHotbarModule* module, CustomBar bar, int hotbar, string title, int count)
    {
        var size = 32 * ImGuiHelpers.GlobalScale;
        var filled = false;
        ImGui.PushID(hotbar);
        for (var i = 0; i < count; i++)
        {
            var slot = module->GetSlotById((uint)hotbar, (uint)i);
            if (GameDrag.ToContent(slot) is not { } content) continue;

            if (!filled)
            {
                filled = true;
                Ui.Gap(4);
                ImGui.TextColored(ImGui.ColorConvertU32ToFloat4(Theme.Paint(Theme.Gold)), title);
                ImGui.SameLine();
                if (ImGui.SmallButton("Copy all")) CopyAll(module, bar, hotbar, count);
            }
            else if (ImGui.GetItemRectMax().X + size + 4 < ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X)
            {
                ImGui.SameLine(0, 4);
            }

            if (ImGui.InvisibleButton($"##{i}", new Vector2(size))) Choose(content);
            var icon = slot->IconId != 0 ? slot->IconId : (uint)Math.Max(0, slot->GetIconIdForSlot(slot->CommandType, slot->CommandId));
            DrawIcon(ImGui.GetWindowDrawList(), icon, ImGui.GetItemRectMin(), size, ImGui.IsItemHovered());
        }

        ImGui.PopID();
    }

    private unsafe void CopyAll(RaptureHotbarModule* module, CustomBar bar, int hotbar, int count)
    {
        for (var i = 0; i < Math.Min(count, bar.SlotCount); i++)
            slots.SetContent(new SlotRef(bar.Id, i), GameDrag.ToContent(module->GetSlotById((uint)hotbar, (uint)i)));
        IsOpen = false;
    }

    private void Choose(SlotContent content)
    {
        slots.SetContent(target, content);
        IsOpen = false;
    }

    private static void DrawIcon(ImDrawListPtr drawList, uint icon, Vector2 min, float size, bool lit)
    {
        var max = min + new Vector2(size);
        BarOverlay.DrawIcon(drawList, icon, min, max, Theme.Paint(Theme.White));
        BarOverlay.DrawSlotBorder(drawList, min, max, 1, lit);
    }
}
