using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;

namespace CrossKeys;

/// <summary>What the player is doing. The numbers are saved, so keep them.</summary>
public enum Situation
{
    ActionCombat = 0,
    InCombat = 1,
    WeaponDrawn = 2,
    InDuty = 3,
    Mounted = 4,
    Crafting = 5,
    Gathering = 6,
    Talking = 7,
}

internal static class Situations
{
    internal static readonly (Situation Situation, string Name)[] Names =
    [
        (Situation.ActionCombat, "Action combat is on"),
        (Situation.InCombat, "In a fight"),
        (Situation.WeaponDrawn, "Weapon drawn"),
        (Situation.InDuty, "In a duty"),
        (Situation.Mounted, "On a mount"),
        (Situation.Crafting, "Crafting"),
        (Situation.Gathering, "Gathering or fishing"),
        (Situation.Talking, "Talking to someone"),
    ];

    internal static bool Any(IEnumerable<Situation> list, ActionMode mode) => list.Any(s => Is(s, mode));

    internal static bool Is(Situation situation, ActionMode mode) => situation switch
    {
        Situation.ActionCombat => mode.Active,
        Situation.InCombat => Service.Condition[ConditionFlag.InCombat],
        Situation.WeaponDrawn => Weapon.IsDrawn,
        Situation.InDuty => Service.Condition[ConditionFlag.BoundByDuty],
        Situation.Mounted => Service.Condition[ConditionFlag.Mounted],
        Situation.Crafting => Service.Condition[ConditionFlag.Crafting],
        Situation.Gathering => Service.Condition[ConditionFlag.Gathering] || Service.Condition[ConditionFlag.Fishing],
        Situation.Talking => Service.Condition[ConditionFlag.OccupiedInQuestEvent] || Service.Condition[ConditionFlag.OccupiedInEvent],
        _ => false,
    };
}
