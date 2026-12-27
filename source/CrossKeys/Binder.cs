namespace CrossKeys;

/// <summary>Handles choosing a slot and then giving it the next key pressed.</summary>
internal sealed class Binder(Configuration config, KeyListener keys)
{
    /// <summary>The slot that gets the next key, or null.</summary>
    internal int? Target { get; private set; }

    /// <summary>True while the slot is chosen by pointing at the real hotbar.</summary>
    internal bool Pointing { get; private set; }

    internal string Message { get; private set; } = string.Empty;

    internal void StartSlot(int slot)
    {
        Pointing = false;
        Target = slot;
        keys.Capture = OnKey;
    }

    internal void StartPointing()
    {
        Pointing = true;
        Target = null;
        keys.Capture = OnKey;
    }

    internal void PointAt(int? slot) => Target = slot;

    internal void Stop()
    {
        Pointing = false;
        Target = null;
        keys.Capture = null;
    }

    private void OnKey(KeyBind? bind)
    {
        if (bind == null)
        {
            Stop();
            return;
        }

        if (Target is not { } slot) return;

        var previous = config.SetBind(slot, bind);
        Message = $"{CrossSlots.Name(slot)} is now {bind.LongName}.";
        if (previous is { } other) Message += $" It was taken off {CrossSlots.Name(other)}.";
        if (!Pointing) Stop();
    }
}
