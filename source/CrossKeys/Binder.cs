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

    /// <summary>A key chosen beforehand, which goes to the slot that is clicked next.</summary>
    internal KeyBind? Fixed { get; private set; }

    internal string Message { get; private set; } = string.Empty;

    internal void StartSlot(SlotRef slot)
    {
        Fixed = null;
        Pointing = false;
        Target = slot;
        keys.Capture = OnKey;
    }

    /// <summary>Gives <paramref name="bind"/> to the slot the player clicks next.</summary>
    internal void StartPicking(KeyBind bind)
    {
        StartPointing();
        Fixed = bind;
    }

    internal void StartPointing()
    {
        Fixed = null;
        Pointing = true;
        Target = null;
        keys.Capture = OnKey;
    }

    internal void Stop()
    {
        Fixed = null;
        Pointing = false;
        Target = null;
        keys.Capture = null;
    }

    /// <summary>Call before the hotbars are drawn, so a slot that is no longer pointed at is let go.</summary>
    internal void BeginFrame()
    {
        if (Pointing) Target = null;
    }

    /// <summary>Call after the hotbars are drawn, to finish a pick that ends with a click.</summary>
    internal void EndFrame()
    {
        if (Fixed is not { } bind || Target is not { } slot) return;

        // The click is only for choosing, so the game's own hotbar must not use the slot.
        ImGui.SetNextFrameWantCaptureMouse(true);
        if (!ImGui.IsMouseClicked(ImGuiMouseButton.Left)) return;
        Assign(slot, bind);
        Stop();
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

        if (Fixed != null || Target is not { } slot) return;

        Assign(slot, bind);
        if (!Pointing) Stop();
    }

    private void Assign(SlotRef slot, KeyBind bind)
    {
        var previous = config.SetBind(slot, bind);
        Message = $"{config.SlotName(slot)} is now {bind.LongName}.";
        if (previous is { } other) Message += $" It was taken off {config.SlotName(other)}.";
    }
}
