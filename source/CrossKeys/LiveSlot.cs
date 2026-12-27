using System;
using System.Runtime.InteropServices;
using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using static FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureHotbarModule;

namespace CrossKeys;

/// <summary>
/// A real game hotbar slot that belongs to no game hotbar. The game's own functions work on it,
/// so its icon, cooldown and use match a normal hotbar.
/// </summary>
internal sealed unsafe class LiveSlot : IDisposable
{
    private const uint HighQuality = 1_000_000;
    private static readonly TimeSpan IconRefresh = TimeSpan.FromSeconds(1);

    private HotbarSlot* slot;
    private DateTime nextIconCheck;
    private DateTime flashUntil;

    internal LiveSlot(SlotContent content)
    {
        Content = content;
        slot = (HotbarSlot*)NativeMemory.AllocZeroed((nuint)sizeof(HotbarSlot));
        slot->Initialize();
        slot->Set(content.Type, content.Id);
    }

    internal SlotContent Content { get; }
    internal uint Icon { get; private set; }
    internal bool Usable { get; private set; }
    internal bool InRange { get; private set; }
    internal bool Highlighted { get; private set; }

    /// <summary>How much of the cooldown is still to go, from 1 down to 0.</summary>
    internal float CooldownLeft { get; private set; }

    /// <summary>Whole seconds left, or 0 when the game shows no number.</summary>
    internal int CooldownSeconds { get; private set; }

    /// <summary>True for an action that is recharging but can still be used.</summary>
    internal bool HasCharge { get; private set; }

    /// <summary>Charges left or items owned, or null when there is nothing to count.</summary>
    internal int? Count { get; private set; }

    internal bool Flashing => DateTime.UtcNow < flashUntil;

    internal string Name
    {
        get
        {
            var name = slot->GetDisplayNameForSlot(slot->ApparentSlotType, slot->ApparentActionId);
            return name.HasValue ? MemoryHelper.ReadSeStringNullTerminated((nint)name.Value).TextValue : string.Empty;
        }
    }

    /// <summary>Reads the current state from the game. Call once per frame while the slot is on screen.</summary>
    internal void Update()
    {
        var module = RaptureHotbarModule.Instance();
        if (module == null || !module->ModuleReady) return;

        // An action can turn into another one, for example in a combo, so what shows is asked for each frame.
        HotbarSlotType type;
        uint id;
        ushort mode;
        GetSlotAppearance(&type, &id, &mode, module, slot);
        var now = DateTime.UtcNow;
        if (type != slot->ApparentSlotType || id != slot->ApparentActionId || now >= nextIconCheck)
        {
            slot->ApparentSlotType = type;
            slot->ApparentActionId = id;
            Icon = (uint)Math.Max(0, slot->GetIconIdForSlot(type, id));
            slot->IconId = Icon;
            nextIconCheck = now + IconRefresh;
        }

        var seconds = 0;
        var elapsed = slot->GetSlotActionCooldownPercentage(&seconds);
        CooldownLeft = elapsed is > 0 and < 100 ? 1 - (elapsed / 100f) : 0;
        CooldownSeconds = CooldownLeft > 0 ? seconds : 0;

        Usable = slot->IsSlotUsable(type, id);
        InRange = slot->IsSlotActionTargetInRange();
        Highlighted = type == HotbarSlotType.Action && ActionManager.Instance()->IsActionHighlighted(ActionType.Action, id);
        Count = type switch
        {
            HotbarSlotType.Action when ActionManager.GetMaxCharges(id, 0) > 1 => (int)slot->GetApparentIconRecastCharges(),
            HotbarSlotType.Item => InventoryManager.Instance()->GetInventoryItemCount(id % HighQuality, id >= HighQuality, false, false),
            _ => null,
        };
        HasCharge = type == HotbarSlotType.Action && Count > 0;
    }

    internal void Use(bool flash)
    {
        var module = RaptureHotbarModule.Instance();
        if (module == null || !module->ModuleReady) return;
        module->ExecuteSlot(slot);
        if (flash) flashUntil = DateTime.UtcNow.AddMilliseconds(150);
    }

    public void Dispose()
    {
        if (slot == null) return;
        slot->PopUpHelp.Dtor();
        NativeMemory.Free(slot);
        slot = null;
    }
}
