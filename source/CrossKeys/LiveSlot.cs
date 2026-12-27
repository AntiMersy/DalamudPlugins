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
    /// <summary>The recast group of the global cooldown, as numbered in the action sheet.</summary>
    private const byte GlobalCooldownGroup = 58;

    private const uint HighQuality = 1_000_000;
    private static readonly TimeSpan IconRefresh = TimeSpan.FromSeconds(1);

    private HotbarSlot* slot;
    private bool usesGlobalCooldown;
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

    /// <summary>The icon to show, which the player can have changed in ShowTheThing.</summary>
    internal uint Icon { get; private set; }

    /// <summary>The icon the game has for it.</summary>
    internal uint OwnIcon { get; private set; }

    internal ChosenIcons Chosen { get; private set; }
    internal bool Usable { get; private set; }
    internal bool InRange { get; private set; }
    internal bool Highlighted { get; private set; }

    /// <summary>How much of the cooldown is still to go, from 1 down to 0.</summary>
    internal float CooldownLeft { get; private set; }

    /// <summary>Whole seconds left, or 0 when the game shows no number.</summary>
    internal int CooldownSeconds { get; private set; }

    /// <summary>True for an action that is recharging but can still be used.</summary>
    internal bool HasCharge { get; private set; }

    /// <summary>Seconds of global cooldown left while that is what <see cref="CooldownLeft"/> shows, otherwise 0.</summary>
    internal float GlobalCooldownSeconds { get; private set; }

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
            OwnIcon = (uint)Math.Max(0, slot->GetIconIdForSlot(type, id));
            slot->IconId = OwnIcon;
            Chosen = ShowTheThingLink.Find(Content);
            Icon = Chosen.Icon != 0 ? Chosen.Icon : OwnIcon;
            usesGlobalCooldown = UsesGlobalCooldown(type, id);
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
        ApplyGlobalCooldown();
    }

    /// <summary>
    /// Shows the global cooldown on the actions it holds back. An action's own cooldown stays when it takes longer,
    /// unless the action still has a charge, because then only the global cooldown is in the way.
    /// </summary>
    private void ApplyGlobalCooldown()
    {
        GlobalCooldownSeconds = 0;
        if (!usesGlobalCooldown) return;

        // The game counts recast groups from 0, the sheet from 1.
        var recast = ActionManager.Instance()->GetRecastGroupDetail(GlobalCooldownGroup - 1);
        if (recast == null || !recast->IsActive || recast->Total <= 0) return;

        var left = recast->Total - recast->Elapsed;
        if (left <= 0 || (!HasCharge && CooldownSeconds > MathF.Ceiling(left))) return;

        GlobalCooldownSeconds = left;
        CooldownLeft = Math.Min(1, left / recast->Total);
    }

    /// <summary>Abilities off the global cooldown are in other groups. Some weaponskills have it as their second group.</summary>
    private static bool UsesGlobalCooldown(HotbarSlotType type, uint id)
        => type == HotbarSlotType.Action
           && Service.Data.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault(id) is { } action
           && (action.CooldownGroup == GlobalCooldownGroup || action.AdditionalCooldownGroup == GlobalCooldownGroup);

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
