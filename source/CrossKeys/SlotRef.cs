namespace CrossKeys;

/// <summary>Points at one slot: on the game's cross hotbars (bar 0) or on one of the player's own bars.</summary>
public readonly record struct SlotRef(int Bar, int Index)
{
    public bool IsCross => Bar == 0;

    public static SlotRef Cross(int slot) => new(0, slot);
}
