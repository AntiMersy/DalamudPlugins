using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace CrossKeys;

internal static unsafe class Weapon
{
    /// <summary>Puts a drawn weapon away. Does nothing when it already is, or while casting or on a mount.</summary>
    internal static void Sheathe()
    {
        var state = UIState.Instance();
        if (state == null || !state->WeaponState.IsUnsheathed) return;
        if (Service.Condition[ConditionFlag.Casting] || Service.Condition[ConditionFlag.Mounted]) return;
        state->WeaponState.SetUnsheathed(false, true, false);
    }
}
