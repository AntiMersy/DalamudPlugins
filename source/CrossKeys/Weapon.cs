using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace CrossKeys;

internal static unsafe class Weapon
{
    /// <summary>Puts a drawn weapon away, or draws it. Does nothing while casting or on a mount.</summary>
    internal static void Toggle()
    {
        var state = UIState.Instance();
        if (state == null) return;
        if (Service.Condition[ConditionFlag.Casting] || Service.Condition[ConditionFlag.Mounted]) return;
        state->WeaponState.SetUnsheathed(!state->WeaponState.IsUnsheathed, true, false);
    }
}
