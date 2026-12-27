using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace ShowTheThing;

/// <summary>Something that can be on a hotbar, such as an action, an item or a macro.</summary>
internal readonly record struct Thing(HotbarSlotType Type, uint Id)
{
    /// <summary>High quality items have a million added to their number, and collectables half of that.</summary>
    private const uint ItemQualityStep = 500_000;

    /// <summary>What is in a slot. Items of any quality count as the same thing.</summary>
    internal static Thing From(HotbarSlotType type, uint id)
        => new(type, type == HotbarSlotType.Item ? id % ItemQualityStep : id);

    internal static unsafe Thing From(HotbarSlot* slot) => From(slot->CommandType, slot->CommandId);

    internal bool IsEmpty => Type == HotbarSlotType.Empty || Id == 0;
}
