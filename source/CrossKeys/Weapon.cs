using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace CrossKeys;

internal static unsafe class Weapon
{
    internal static bool IsDrawn
    {
        get
        {
            var state = UIState.Instance();
            return state != null && state->WeaponState.IsUnsheathed;
        }
    }

    internal static bool IsAutoAttacking
    {
        get
        {
            var state = UIState.Instance();
            return state != null && state->WeaponState.AutoAttackState.IsAutoAttacking;
        }
    }

    /// <summary>Puts a drawn weapon away, or draws it.</summary>
    internal static void Toggle() => Set(!IsDrawn);

    /// <summary>Does nothing while casting or on a mount.</summary>
    internal static void Set(bool drawn)
    {
        var state = UIState.Instance();
        if (state == null || state->WeaponState.IsUnsheathed == drawn) return;
        if (Service.Condition[ConditionFlag.Casting] || Service.Condition[ConditionFlag.Mounted]) return;
        state->WeaponState.SetUnsheathed(drawn, true, false);
    }
}
