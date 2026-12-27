using System.Collections.Generic;
using Lumina.Excel.Sheets;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>Knows which status effect an item removes, such as poison for an Antidote.</summary>
internal sealed class Cures
{
    /// <summary>What all items that cure something do. Their first value is the status effect.</summary>
    private const uint CureAction = 842;

    private readonly Dictionary<uint, Status?> known = [];

    internal uint GetIcon(Thing thing) => Find(thing)?.Icon ?? 0;

    internal string? GetName(Thing thing) => Find(thing)?.Name.ExtractText();

    private Status? Find(Thing thing)
    {
        if (thing.Type != HotbarSlotType.Item) return null;
        if (!known.TryGetValue(thing.Id, out var status)) known[thing.Id] = status = Load(thing.Id);
        return status;
    }

    private static Status? Load(uint item)
    {
        if (Service.Data.GetExcelSheet<Item>().GetRowOrDefault(item)?.ItemAction.ValueNullable is not { } action) return null;
        return action.Action.RowId == CureAction ? Service.Data.GetExcelSheet<Status>().GetRowOrDefault(action.Data[0]) : null;
    }
}
