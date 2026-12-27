using System;
using Dalamud.Bindings.ImGui;

namespace CrossKeys;

/// <summary>A short walk through action combat that sets the most important keys.</summary>
internal sealed class Guide : SettingsTab
{
    private readonly (string Title, string Text, Action Draw)[] steps;
    private int step;

    internal Guide(Configuration config, KeyRows keyRows)
        : base(config)
    {
        steps =
        [
            ("Looking around", "Tap Ctrl to hide the mouse. Moving it then turns the camera, and the mouse buttons use skills. Tap Ctrl again to get the mouse back, or hold it to borrow the mouse for a moment. The key can be changed on the Camera page.",
                () => Toggle("Use action combat", config.ActionModeEnabled, v => config.ActionModeEnabled = v)),
            ("Aiming", "Attacks go to the enemy at the crosshair, and ground skills land there. This needs the Tabnado plugin.",
                () =>
                {
                    Toggle("Target by looking", config.TargetByLooking, v => config.TargetByLooking = v, "No click needed");
                    Toggle("Ground skills at the crosshair", config.GroundAtCrosshair, v => config.GroundAtCrosshair = v);
                }),
            ("Interacting", "Aim at someone to talk to, a chest or an aetheryte and press this key. Hold it on a player for their menu.",
                () => keyRows.Draw(CombatKey.Interact)),
            ("Locking a target", "A lock keeps your skills on one enemy, wherever you look. The other two keys move it to the enemies next to that one.",
                () =>
                {
                    keyRows.Draw(CombatKey.ToggleLock);
                    keyRows.Draw(CombatKey.NextLock);
                    keyRows.Draw(CombatKey.PreviousLock);
                }),
            ("Skill wheel", "Hold this key to open a wheel, move the mouse to a skill and let go. Choose the hotbar it shows on the Wheels page.",
                () => keyRows.Draw(CombatKey.Wheel)),
            ("Helping others", "Go through your party with these keys. In support mode, healing goes to the ally at the crosshair.",
                () =>
                {
                    keyRows.Draw(CombatKey.NextAlly);
                    keyRows.Draw(CombatKey.PreviousAlly);
                    keyRows.Draw(CombatKey.Support);
                }),
        ];
        IsOpen = !config.GuideSeen && config.CombatKeys.Count == 0;
    }

    internal bool IsOpen { get; private set; }

    internal void Toggle()
    {
        IsOpen = !IsOpen;
        step = 0;
        if (!IsOpen) Finish();
    }

    internal override void Draw()
    {
        var (title, text, draw) = steps[step];
        Ui.Gap(24);
        Ui.Note($"Step {step + 1} of {steps.Length}");
        Ui.Heading(title);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Ui.Width);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        Ui.Gap(16);
        draw();
        Ui.Gap(24);

        if (step > 0)
        {
            if (ImGui.Button("Back")) step--;
            ImGui.SameLine();
        }

        var isLast = step == steps.Length - 1;
        if (Ui.MainButton(isLast ? "Finish" : "Next"))
        {
            if (isLast) Finish();
            else step++;
        }

        if (isLast) return;
        ImGui.SameLine();
        if (ImGui.Button("Skip")) Finish();
    }

    private void Finish()
    {
        IsOpen = false;
        step = 0;
        Config.GuideSeen = true;
        Config.Save();
    }
}
