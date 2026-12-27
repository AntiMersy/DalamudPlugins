using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The extras that go with switching action combat on and off.</summary>
internal sealed class ModeEffects(Configuration config)
{
    private static readonly TimeSpan PulseTime = TimeSpan.FromMilliseconds(500);

    private DateTime pulseStart;

    internal void OnToggled(bool on)
    {
        if (config.SoundForMode) Sound.Play(config.SoundNumber);
        if (config.WeaponFollowsMode) Weapon.Set(on);
        if (on && config.CloseWindowsWithMode) OpenWindows.CloseAll(config.IgnoredWindows);
        if (!on && config.PulseCursor) pulseStart = DateTime.UtcNow;
    }

    /// <summary>Shows where the cursor came back.</summary>
    internal void Draw()
    {
        var part = (float)((DateTime.UtcNow - pulseStart) / PulseTime);
        if (part >= 1) return;
        var radius = (8 + (38 * part)) * ImGuiHelpers.GlobalScale;
        ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport)
            .AddCircle(ImGui.GetMousePos(), radius, Theme.Paint(Theme.Gold, 1 - part), 48, 3);
    }
}
