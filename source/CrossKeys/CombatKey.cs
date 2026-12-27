namespace CrossKeys;

/// <summary>Things a key can do besides using a slot. Those in <see cref="CombatKeyNames.Always"/> also work outside action combat. The names are saved, so keep them.</summary>
public enum CombatKey
{
    ToggleLock = 0,
    NextLock = 1,
    PreviousLock = 2,
    Interact = 3,
    FlipCamera = 4,
    NextAlly = 5,
    PreviousAlly = 6,
    Wheel = 7,
    Sheathe = 8,
    Untarget = 9,
    Support = 10,
    SelfCast = 11,
    SwapShoulder = 12,
    Target = 13,
    Attack = 14,
}

internal static class CombatKeyNames
{
    internal static readonly CombatKey[] Always = [CombatKey.Sheathe, CombatKey.Untarget, CombatKey.Support];

    internal static readonly (CombatKey Key, string Name, string Help)[] All =
    [
        (CombatKey.ToggleLock, "Lock target", "Keeps your skills on one enemy, wherever the crosshair points. Press it again to let go."),
        (CombatKey.NextLock, "Lock next enemy", "Moves the lock to the next enemy to the right on screen."),
        (CombatKey.PreviousLock, "Lock previous enemy", "Moves the lock to the next enemy to the left on screen."),
        (CombatKey.Target, "Target at the crosshair", "Targets the enemy at the crosshair without using anything."),
        (CombatKey.Attack, "Attack at the crosshair", "Targets the enemy at the crosshair and starts auto-attacking."),
        (CombatKey.Untarget, "Untarget", "Drops your target and the lock. Works with the mouse showing too."),
        (CombatKey.Interact, "Interact", "Talks to or uses what the crosshair is on. Hold it on a player to open their menu."),
        (CombatKey.FlipCamera, "Look behind", "Tap to turn the camera around. Hold to peek and let go to look ahead again."),
        (CombatKey.SwapShoulder, "Swap shoulder", "Moves the camera to your other side. Set how far on the Camera page."),
        (CombatKey.NextAlly, "Next ally", "Targets the next party member, trust member, chocobo or pet."),
        (CombatKey.PreviousAlly, "Previous ally", "The same, the other way around."),
        (CombatKey.Support, "Support mode", "Friendly skills go to the ally at the crosshair. Set it up on the Allies page."),
        (CombatKey.SelfCast, "Self cast (hold)", "While held, friendly skills go to you."),
        (CombatKey.Wheel, "Skill wheel (hold)", "Hold the key, move the mouse to a skill and let go. Click to close it without using anything."),
        (CombatKey.Sheathe, "Sheathe or draw weapon", "Puts your weapon away, or draws it again. Works with the mouse showing too."),
    ];
}
