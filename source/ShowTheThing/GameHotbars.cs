using System;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>Goes through the game's hotbars that are on screen.</summary>
internal static unsafe class GameHotbars
{
    internal static readonly string[] Normal =
    [
        "_ActionBar", "_ActionBar01", "_ActionBar02", "_ActionBar03", "_ActionBar04",
        "_ActionBar05", "_ActionBar06", "_ActionBar07", "_ActionBar08", "_ActionBar09",
    ];

    internal static readonly string[] All = [.. Normal, "_ActionCross", "_ActionDoubleCrossL", "_ActionDoubleCrossR"];

    internal delegate void Visitor(AtkComponentDragDrop* component, HotbarSlot* slot);

    /// <summary>Calls <paramref name="visit"/> for every filled slot.</summary>
    internal static void Visit(Visitor visit)
    {
        var manager = RaptureAtkUnitManager.Instance();
        var module = RaptureHotbarModule.Instance();
        if (manager == null || module == null || !module->ModuleReady) return;

        foreach (var name in Normal)
        {
            var addon = (AddonActionBarBase*)manager->GetAddonByName(name);
            if (addon == null || !addon->IsReady || !addon->IsVisible || addon->DisplayPetBar) continue;
            for (var i = 0; i < Math.Min(addon->ActionBarSlotVector.Count, addon->SlotCount); i++)
                VisitSlot(visit, addon->ActionBarSlotVector[i].ComponentDragDrop, module->GetSlotById(addon->RaptureHotbarId, (uint)i));
        }

        for (var i = 0; i < CrossSlots.Count; i++) VisitSlot(visit, CrossSlots.GetComponent(i), CrossSlots.GetSlot(i));
    }

    private static void VisitSlot(Visitor visit, AtkComponentDragDrop* component, HotbarSlot* slot)
    {
        if (component != null && slot != null && !Thing.From(slot).IsEmpty) visit(component, slot);
    }
}
