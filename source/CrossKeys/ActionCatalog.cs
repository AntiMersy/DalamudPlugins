using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;
using Action = Lumina.Excel.Sheets.Action;

namespace CrossKeys;

/// <summary>Something the player can put in a slot.</summary>
internal sealed record CatalogEntry(SlotContent Content, string Name, uint Icon);

/// <summary>Lists what the current character can put in a slot.</summary>
internal static unsafe class ActionCatalog
{
    private const uint HighQuality = 1_000_000;
    private const uint MacrosPerSet = 100;
    private const uint MacroSetStep = 256;

    internal static readonly (string Title, Func<List<CatalogEntry>> Load)[] Pages =
    [
        ("Actions", Actions),
        ("General", General),
        ("Items", Items),
        ("Macros", Macros),
        ("Emotes", Emotes),
        ("Mounts", Mounts),
        ("Minions", Minions),
        ("Accessories", Accessories),
        ("Other", Other),
    ];

    internal static List<CatalogEntry> Actions()
    {
        var job = Service.PlayerState.ClassJob;
        if (!job.IsValid) return [];

        // The category sheet has one yes/no column per job, named after the job's English abbreviation.
        var column = typeof(ClassJobCategory).GetProperty(EnglishAbbreviation(job.RowId));
        var actions = Service.Data.GetExcelSheet<Action>()
            .Where(a => a.IsPlayerAction && !a.IsPvP
                        && a.ClassJobCategory.ValueNullable is { } category
                        && column?.GetValue(category) is true
                        && Service.Unlocks.IsActionUnlocked(a))
            .OrderBy(a => a.IsRoleAction).ThenBy(a => a.ClassJobLevel)
            .Select(a => Entry(HotbarSlotType.Action, a.RowId, a.Name.ExtractText(), a.Icon));
        var crafts = Service.Data.GetExcelSheet<CraftAction>()
            .Where(a => a.ClassJob.RowId == job.RowId && Service.Unlocks.IsCraftActionUnlocked(a))
            .OrderBy(a => a.ClassJobLevel)
            .Select(a => Entry(HotbarSlotType.CraftAction, a.RowId, a.Name.ExtractText(), a.Icon));
        return Valid(actions.Concat(crafts));
    }

    private static List<CatalogEntry> General() => FromSheet<GeneralAction>(
        HotbarSlotType.GeneralAction, a => a.Name.ExtractText(), a => (uint)a.Icon, Service.Unlocks.IsGeneralActionUnlocked);

    private static List<CatalogEntry> Emotes() => FromSheet<Emote>(
        HotbarSlotType.Emote, e => e.Name.ExtractText(), e => e.Icon, Service.Unlocks.IsEmoteUnlocked);

    private static List<CatalogEntry> Mounts() => FromSheet<Mount>(
        HotbarSlotType.Mount, m => m.Singular.ExtractText(), m => m.Icon, Service.Unlocks.IsMountUnlocked);

    private static List<CatalogEntry> Minions() => FromSheet<Companion>(
        HotbarSlotType.Companion, c => c.Singular.ExtractText(), c => c.Icon, Service.Unlocks.IsCompanionUnlocked);

    private static List<CatalogEntry> Accessories() => FromSheet<Ornament>(
        HotbarSlotType.Ornament, o => o.Singular.ExtractText(), o => o.Icon, Service.Unlocks.IsOrnamentUnlocked);

    private static List<CatalogEntry> Other() =>
    [
        .. FromSheet<MainCommand>(HotbarSlotType.MainCommand, c => c.Name.ExtractText(), c => (uint)c.Icon),
        .. FromSheet<Marker>(HotbarSlotType.Marker, m => m.Name.ExtractText(), m => (uint)m.Icon),
        .. FromSheet<FieldMarker>(HotbarSlotType.FieldMarker, m => m.Name.ExtractText(), m => m.UiIcon),
        .. FromSheet<PetAction>(HotbarSlotType.PetAction, a => a.Name.ExtractText(), a => (uint)a.Icon),
        .. FromSheet<BuddyAction>(HotbarSlotType.BuddyAction, a => a.Name.ExtractText(), a => (uint)a.Icon),
    ];

    private static List<CatalogEntry> Items()
    {
        var found = new Dictionary<uint, CatalogEntry>();
        var manager = InventoryManager.Instance();
        if (manager == null) return [];

        var items = Service.Data.GetExcelSheet<Item>();
        foreach (var bag in new[] { InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4 })
        {
            var container = manager->GetInventoryContainer(bag);
            if (container == null) continue;
            for (var i = 0; i < container->Size; i++)
            {
                var owned = container->GetInventorySlot(i);
                if (owned == null || owned->ItemId == 0) continue;
                if (items.GetRowOrDefault(owned->ItemId) is not { } item || item.ItemAction.RowId == 0) continue;
                var highQuality = owned->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality);
                var id = owned->ItemId + (highQuality ? HighQuality : 0);
                var name = item.Name.ExtractText() + (highQuality ? " (HQ)" : string.Empty);
                found[id] = Entry(HotbarSlotType.Item, id, name, item.Icon);
            }
        }

        return Valid(found.Values.OrderBy(e => e.Name));
    }

    private static List<CatalogEntry> Macros()
    {
        var entries = new List<CatalogEntry>();
        var module = RaptureMacroModule.Instance();
        if (module == null) return entries;

        for (uint set = 0; set < 2; set++)
        {
            for (uint i = 0; i < MacrosPerSet; i++)
            {
                var macro = module->GetMacro(set, i);
                if (macro == null || !macro->IsNotEmpty()) continue;
                var name = $"{macro->Name} ({(set == 0 ? "Individual" : "Shared")} {i})";
                entries.Add(Entry(HotbarSlotType.Macro, (set * MacroSetStep) + i, name, macro->IconId));
            }
        }

        return entries;
    }

    private static List<CatalogEntry> FromSheet<T>(
        HotbarSlotType type, Func<T, string> name, Func<T, uint> icon, Func<T, bool>? isUnlocked = null)
        where T : struct, IExcelRow<T>
        => Valid(Service.Data.GetExcelSheet<T>()
            .Where(row => row.RowId != 0 && icon(row) != 0 && (isUnlocked == null || isUnlocked(row)))
            .Select(row => Entry(type, row.RowId, name(row), icon(row))));

    private static string EnglishAbbreviation(uint job)
        => Service.Data.GetExcelSheet<ClassJob>(Dalamud.Game.ClientLanguage.English).GetRow(job).Abbreviation.ExtractText();

    private static CatalogEntry Entry(HotbarSlotType type, uint id, string name, uint icon)
        => new(new SlotContent(type, id), name.Length > 0 ? char.ToUpper(name[0]) + name[1..] : name, icon);

    private static List<CatalogEntry> Valid(IEnumerable<CatalogEntry> entries)
        => entries.Where(e => e.Name.Length > 0 && e.Icon != 0).ToList();
}
