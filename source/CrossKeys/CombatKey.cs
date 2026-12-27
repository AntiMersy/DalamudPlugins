namespace CrossKeys;

/// <summary>Things a key can do besides using a slot. Only <see cref="Sheathe"/> and <see cref="Untarget"/> work outside action combat. The names are saved, so keep them.</summary>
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
}
