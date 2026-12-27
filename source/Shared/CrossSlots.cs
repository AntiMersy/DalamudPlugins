using System.Numerics;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace Shared;

/// <summary>
/// The slots on screen, numbered 0-15 for the main cross hotbar, 16-23 for the left double cross hotbar
/// and 24-31 for the right one. Every group of four runs left, up, right, down.
/// A number means a place on screen, so its contents follow the set that is showing.
/// </summary>
internal static unsafe class CrossSlots
{
    internal const int WxhbLeft = 16;
    internal const int WxhbRight = 24;
    internal const int Count = 32;

    private const int FirstCrossBar = 10;
    private const int LastCrossBar = 17;

    private static readonly string[] Directions = ["left", "up", "right", "down"];

    internal static string Name(int slot)
    {
        var side = slot switch
        {
            < 8 => "LT",
            < WxhbLeft => "RT",
            < WxhbRight => "Upper left",
            _ => "Upper right",
        };
        var half = slot % 8 < 4 ? "D-pad" : "buttons";
        return $"{side} {half} {Directions[slot % 4]}";
    }

    /// <summary>Whether the double cross hotbars are set to show their D-pad half too.</summary>
    internal static bool WxhbShowsDPad(int first)
    {
        var addon = (AddonActionDoubleCrossBase*)GetAddon(first, out _);
        return addon != null && addon->ShowDPadSlots != 0;
    }

    /// <summary>Finds what is in a slot now, or null when that bar is not loaded.</summary>
    internal static RaptureHotbarModule.HotbarSlot* GetSlot(int slot)
    {
        var module = RaptureHotbarModule.Instance();
        var addon = GetAddon(slot, out var index);
        if (module == null || !module->ModuleReady || addon == null) return null;

        int bar;
        if (slot < WxhbLeft)
        {
            if (((AddonActionCross*)addon)->DisplayPetBarCross) return module->PetCrossHotbar.GetHotbarSlot((uint)index);
            bar = addon->RaptureHotbarId;
        }
        else
        {
            var wxhb = (AddonActionDoubleCrossBase*)addon;
            bar = wxhb->BarTarget;
            if (wxhb->UseLeftSide == 0) index += 8;
        }

        return bar is >= FirstCrossBar and <= LastCrossBar ? module->GetSlotById((uint)bar, (uint)index) : null;
    }

    /// <summary>Uses a slot once, the same way the game does for its own hotbars.</summary>
    /// <returns>False when the bar is not loaded, so the key can be left to the game.</returns>
    internal static bool Use(int slot, bool flash)
    {
        var target = GetSlot(slot);
        if (target == null) return false;
        if (target->CommandType == RaptureHotbarModule.HotbarSlotType.Empty) return true;

        RaptureHotbarModule.Instance()->ExecuteSlot(target);

        if (flash)
        {
            var addon = GetAddon(slot, out var index);
            if (addon != null && addon->IsVisible && index < addon->ActionBarSlotVector.Count)
                addon->PulseActionBarSlot(index);
        }

        return true;
    }

    /// <summary>Finds where a slot is drawn. False when it is hidden.</summary>
    internal static bool TryGetRect(int slot, out Vector2 min, out Vector2 max)
    {
        min = max = default;
        var addon = GetAddon(slot, out _);
        return addon != null && addon->IsVisible && TryGetRect(GetComponent(slot), out min, out max);
    }

    /// <summary>Finds where any slot of the game's hotbars is drawn. False when it is hidden.</summary>
    internal static bool TryGetRect(AtkComponentDragDrop* component, out Vector2 min, out Vector2 max)
    {
        min = max = default;
        if (component == null || component->OwnerNode == null) return false;

        var node = (AtkResNode*)component->OwnerNode;
        var scale = Vector2.One;
        for (var n = node; n != null; n = n->ParentNode)
        {
            if (!n->IsVisible()) return false;
            scale *= new Vector2(n->ScaleX, n->ScaleY);
        }

        min = ImGuiHelpers.MainViewport.Pos + new Vector2(node->ScreenX, node->ScreenY);
        max = min + new Vector2(node->Width, node->Height) * scale;
        return true;
    }

    internal static AtkComponentDragDrop* GetComponent(int slot)
    {
        var addon = GetAddon(slot, out var index);
        return addon != null && index < addon->ActionBarSlotVector.Count
            ? addon->ActionBarSlotVector[index].ComponentDragDrop
            : null;
    }

    private static AddonActionBarBase* GetAddon(int slot, out int index)
    {
        var (name, first) = slot switch
        {
            < WxhbLeft => ("_ActionCross", 0),
            < WxhbRight => ("_ActionDoubleCrossL", WxhbLeft),
            _ => ("_ActionDoubleCrossR", WxhbRight),
        };
        index = slot - first;

        var addon = GetAddon(name);
        return addon != null && addon->IsReady ? addon : null;
    }

    private static AddonActionBarBase* GetAddon(string name)
    {
        var manager = RaptureAtkUnitManager.Instance();
        return manager == null ? null : (AddonActionBarBase*)manager->GetAddonByName(name);
    }
}
