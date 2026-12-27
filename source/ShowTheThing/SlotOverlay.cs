using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>Draws the corner icons over the game's hotbars, and lets the player click the slot they want to change.</summary>
internal sealed unsafe class SlotOverlay(Configuration config, IconRules rules, IconPicker picker)
{
    private readonly List<(Vector2 Min, Vector2 Max)> windows = [];
    private bool failed;

    /// <summary>True while a click on a slot chooses it instead of using it.</summary>
    internal bool Editing { get; set; }

    internal void Draw()
    {
        if (failed || !Service.ClientState.IsLoggedIn) return;
        try
        {
            FindWindows();
            GameHotbars.Visit(DrawSlot);
        }
        catch (Exception ex)
        {
            // Most likely a game update moved something. Stop instead of failing on every frame.
            failed = true;
            Service.Log.Error(ex, "The corner icons stopped working and were turned off until the plugin reloads.");
        }
    }

    private void DrawSlot(AtkComponentDragDrop* component, HotbarSlot* slot)
    {
        if (!CrossSlots.TryGetRect(component, out var min, out var max)) return;
        var middle = (min + max) / 2;
        if (windows.Any(w => Contains(w.Min, w.Max, middle))) return;

        var thing = Thing.From(slot);
        var drawList = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
        IconArt.DrawInCorner(Service.Textures, drawList, rules.GetCornerIcon(thing), min, max, config.Corner, config.CornerSize);
        if (Editing) DrawChoice(drawList, slot, thing, min, max);
    }

    private void DrawChoice(ImDrawListPtr drawList, HotbarSlot* slot, Thing thing, Vector2 min, Vector2 max)
    {
        var hovered = Contains(min, max, ImGui.GetMousePos()) && !ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow);
        drawList.AddRect(min, max, Theme.Paint(hovered ? Theme.Gold : Theme.PaleGold, hovered ? 1 : 0.55f), 0, ImDrawFlags.None, hovered ? 3 : 1);
        if (!hovered) return;

        // The click is only for choosing, so the game's hotbar must not use the slot.
        ImGui.SetNextFrameWantCaptureMouse(true);
        var name = GetName(slot);
        Theme.Tooltip($"{name}\nClick to change its icon");
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) picker.Open(thing, name, slot->IconId);
    }

    private static string GetName(HotbarSlot* slot)
    {
        var name = slot->GetDisplayNameForSlot(slot->ApparentSlotType, slot->ApparentActionId);
        return name.HasValue ? MemoryHelper.ReadSeStringNullTerminated((nint)name.Value).TextValue : string.Empty;
    }

    /// <summary>Plugins draw over the whole game, so slots behind an open game window have to be left out.</summary>
    private void FindWindows()
    {
        windows.Clear();
        var manager = RaptureAtkUnitManager.Instance();
        if (manager == null) return;
        ref var units = ref manager->AllLoadedUnitsList;
        for (var i = 0; i < units.Count && i < units.Entries.Length; i++)
        {
            var unit = units.Entries[i].Value;
            if (unit == null || !unit->IsReady || !unit->IsVisible || unit->WindowNode == null || unit->RootNode == null || !unit->RootNode->IsVisible()) continue;
            var min = ImGuiHelpers.MainViewport.Pos + new Vector2(unit->X, unit->Y);
            windows.Add((min, min + (new Vector2(unit->RootNode->Width, unit->RootNode->Height) * unit->Scale)));
        }
    }

    private static bool Contains(Vector2 min, Vector2 max, Vector2 point)
        => point.X >= min.X && point.X < max.X && point.Y >= min.Y && point.Y < max.Y;
}
