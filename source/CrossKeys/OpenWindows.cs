using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace CrossKeys;

/// <summary>Finds the game windows that are open and need the mouse.</summary>
internal static unsafe class OpenWindows
{
    /// <summary>Things to click that have no window frame, which is how the others are recognised.</summary>
    private static readonly HashSet<string> Frameless =
        ["AreaMap", "Talk", "SelectString", "SelectIconString", "SelectYesno", "CutSceneSelectString", "ContextMenu", "AddonContextSub", "SystemMenu"];

    internal static List<string> Find()
    {
        var found = new List<string>();
        var atk = RaptureAtkUnitManager.Instance();
        if (atk == null) return found;

        ref var units = ref atk->AllLoadedUnitsList;
        for (var i = 0; i < units.Count && i < units.Entries.Length; i++)
        {
            var unit = units.Entries[i].Value;
            if (unit == null || !unit->IsReady || !unit->IsVisible || unit->RootNode == null || !unit->RootNode->IsVisible()) continue;

            // The game's own interface parts, such as hotbars and gauges, have names that start with an underscore.
            var name = unit->NameString;
            if (name.StartsWith('_')) continue;
            if (unit->WindowNode != null || Frameless.Contains(name)) found.Add(name);
        }

        return found;
    }

    /// <summary>Closes every window with a frame, except the ones the player lets stay open.</summary>
    internal static void CloseAll(List<string> keep)
    {
        var atk = RaptureAtkUnitManager.Instance();
        if (atk == null) return;
        foreach (var name in Find().Where(n => !keep.Contains(n) && !Frameless.Contains(n)))
        {
            var unit = atk->GetAddonByName(name);
            if (unit != null) unit->Close(true);
        }
    }
}
