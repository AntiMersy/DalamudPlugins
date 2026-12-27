using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace CrossKeys;

/// <summary>Handles choosing a slot and then giving it the next key pressed.</summary>
internal sealed class Binder(Configuration config, KeyListener keys)
{
    /// <summary>The slot that gets the next key, or null.</summary>
    internal SlotRef? Target { get; private set; }

    /// <summary>True while the slot is chosen by pointing at a hotbar on screen.</summary>
    internal bool Pointing { get; private set; }

    internal string Message { get; private set; } = string.Empty;

    internal void StartSlot(SlotRef slot)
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

    internal void Stop()
    {
        Pointing = false;
        Target = null;
        keys.Capture = null;
    }

    /// <summary>Call before the hotbars are drawn, so a slot that is no longer pointed at is let go.</summary>
    internal void BeginFrame()
    {
        if (Pointing) Target = null;
    }

    /// <summary>Tells the binder where a slot is on screen.</summary>
    /// <returns>True when the player is pointing at it.</returns>
    internal bool Offer(SlotRef slot, Vector2 min, Vector2 max)
    {
        if (!Pointing || !Contains(min, max, ImGui.GetMousePos())) return false;
        Target = slot;
        return true;
    }

    internal static bool Contains(Vector2 min, Vector2 max, Vector2 point)
        => point.X >= min.X && point.X < max.X && point.Y >= min.Y && point.Y < max.Y;

    private void OnKey(KeyBind? bind)
    {
        if (bind == null)
        {
            Stop();
            return;
        }

        if (Target is not { } slot) return;

        var previous = config.SetBind(slot, bind);
        Message = $"{config.SlotName(slot)} is now {bind.LongName}.";
        if (previous is { } other) Message += $" It was taken off {config.SlotName(other)}.";
        if (!Pointing) Stop();
    }
}
