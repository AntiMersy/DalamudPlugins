using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

/// <summary>The settings page for action combat.</summary>
internal sealed class ActionTab(Configuration config, Binder binder, TabnadoLink tabnado, KeyListener keys)
{
    private static readonly (VirtualKey Key, string Name)[] ModeKeys =
    [
        (VirtualKey.CONTROL, "Ctrl"),
        (VirtualKey.MENU, "Alt"),
        (VirtualKey.SHIFT, "Shift"),
        (VirtualKey.CAPITAL, "Caps Lock"),
        (VirtualKey.OEM_3, "` (below Escape)"),
        (VirtualKey.MBUTTON, "Middle mouse"),
        (VirtualKey.XBUTTON1, "Mouse 4"),
        (VirtualKey.XBUTTON2, "Mouse 5"),
    ];

    private static readonly KeyBind[] MouseBinds =
    [
        new(VirtualKey.LBUTTON, false, false, false),
        new(VirtualKey.RBUTTON, false, false, false),
        new(VirtualKey.LBUTTON, false, true, false),
        new(VirtualKey.RBUTTON, false, true, false),
        new(VirtualKey.LBUTTON, true, false, false),
        new(VirtualKey.RBUTTON, true, false, false),
        new(VirtualKey.LBUTTON, false, false, true),
        new(VirtualKey.RBUTTON, false, false, true),
    ];

    private static readonly (CombatKey Key, string Name, string Help)[] CombatKeys =
    [
        (CombatKey.ToggleLock, "Lock target", "Keeps your skills on one enemy, wherever the crosshair points. Press it again to let go."),
        (CombatKey.NextLock, "Lock next enemy", "Moves the lock to the next enemy to the right on screen."),
        (CombatKey.PreviousLock, "Lock previous enemy", "Moves the lock to the next enemy to the left on screen."),
        (CombatKey.Untarget, "Untarget", "Drops your target and the lock. Works with the mouse showing too."),
        (CombatKey.Interact, "Interact", "Talks to or uses what the crosshair is on."),
        (CombatKey.FlipCamera, "Look behind", "Turns the camera around."),
        (CombatKey.NextAlly, "Next ally", "Targets the next party member, trust member, chocobo or pet."),
        (CombatKey.PreviousAlly, "Previous ally", "The same, the other way around."),
        (CombatKey.Wheel, "Skill wheel (hold)", "Hold the key, move the mouse to a skill and let go. Click to close it without using anything."),
        (CombatKey.Sheathe, "Sheathe or draw weapon", "Puts your weapon away, or draws it again. Works with the mouse showing too."),
    ];

    private string message = string.Empty;
    private CombatKey? waiting;

    internal void Draw()
    {
        Checkbox("Use action combat", config.ActionModeEnabled, v => config.ActionModeEnabled = v);
        ImGui.TextUnformatted(config.ActionModeHold
            ? "Hold the key to hide the mouse and look around. Let go to get the mouse back."
            : "Tap the key to hide the mouse and look around. Tap it again to get the mouse back.");
        ImGui.Separator();

        ImGui.PushItemWidth(220);
        Section("Mouse and camera", DrawMouse, true);
        Section("Mouse buttons", DrawButtons, true);
        Section("Keys", DrawKeys, true);
        Section("Targeting", DrawTargeting, true);
        Section("Crosshair", DrawCrosshair);
        Section("Skill wheel", DrawWheel);
        Section("Windows that free the mouse", DrawWindows);
        ImGui.PopItemWidth();
    }

    private void DrawMouse()
    {
        var current = ModeKeys.FirstOrDefault(k => k.Key == config.ActionModeKey).Name ?? config.ActionModeKey.ToString();
        if (ImGui.BeginCombo("Key", current))
        {
            foreach (var (key, name) in ModeKeys)
            {
                if (ImGui.Selectable(name, key == config.ActionModeKey)) { config.ActionModeKey = key; config.Save(); }
            }

            ImGui.EndCombo();
        }

        Checkbox("Hold the key instead of tapping it", config.ActionModeHold, v => config.ActionModeHold = v);
        if (!config.ActionModeHold)
            Checkbox("Holding the key frees the mouse until you let go", config.HoldFreesMouse, v => config.HoldFreesMouse = v);

        Slider("Mouse speed", config.ActionModeSensitivity, 0.1f, 4, "%.1f", v => config.ActionModeSensitivity = v);
        Checkbox("Flip left and right", config.ActionModeInvertX, v => config.ActionModeInvertX = v);
        Checkbox("Flip up and down", config.ActionModeInvertY, v => config.ActionModeInvertY = v);
        Checkbox("Run where the camera looks", config.ActionModeLegacyMovement, v => config.ActionModeLegacyMovement = v,
            "Uses the game's Legacy movement while the mode is on, then puts your own setting back.");
    }

    private void DrawButtons()
    {
        foreach (var bind in MouseBinds)
        {
            // The mode's own key can't be a modifier as well.
            if (bind.Ctrl && config.ActionModeKey == VirtualKey.CONTROL) continue;
            if (bind.Shift && config.ActionModeKey == VirtualKey.SHIFT) continue;
            if (bind.Alt && config.ActionModeKey == VirtualKey.MENU) continue;
            DrawMouseBind(bind);
        }

        ImGui.TextDisabled(binder.Fixed != null
            ? "Click the hotbar slot you want. Escape cancels."
            : binder.Message.Length > 0 ? binder.Message : "Each button uses one hotbar slot while the mouse is hidden.");
    }

    private void DrawKeys()
    {
        ImGui.TextDisabled("These come before hotbar keys. Untarget and the weapon key always work, the others only while the mouse is hidden.");
        foreach (var (key, name, help) in CombatKeys)
        {
            ImGui.PushID((int)key);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted($"{name}:");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(help);
            ImGui.SameLine(200);

            var bind = config.CombatKeys.GetValueOrDefault(key);
            var listening = waiting == key && keys.Capture == OnKey;
            if (ImGui.Button(listening ? "Press a key..." : bind?.LongName ?? "Choose a key"))
            {
                binder.Stop();
                waiting = listening ? null : key;
                keys.Capture = listening ? null : OnKey;
            }

            if (bind != null)
            {
                ImGui.SameLine();
                if (ImGui.Button("Remove")) { config.CombatKeys.Remove(key); config.Save(); }
            }

            ImGui.PopID();
        }

        if (message.Length > 0) ImGui.TextDisabled(message);
    }

    private void OnKey(KeyBind? bind)
    {
        keys.Capture = null;
        message = string.Empty;
        if (bind == null || waiting is not { } key) return;
        waiting = null;
        if (bind.Key == config.ActionModeKey)
        {
            message = $"{bind.LongName} already hides the mouse.";
            return;
        }

        config.SetCombatKey(key, bind);
        if (config.FindSlot(bind) is { } slot) message = $"{bind.LongName} also belongs to {config.SlotName(slot)}, which it won't use {(key is CombatKey.Sheathe or CombatKey.Untarget ? "any more" : "while the mouse is hidden")}.";
    }

    private void DrawTargeting()
    {
        ImGui.TextDisabled(tabnado.Available
            ? "Tabnado finds the enemy. Set how close to the crosshair it must be in /tabnado, Crosshair leeway."
            : "Needs Tabnado 1.10.0 or newer to find the enemy at the crosshair.");
        Checkbox("Attacks on keyboard keys go to the enemy at the crosshair", config.KeysTarget, v => config.KeysTarget = v,
            "Mouse buttons always do this, unless it is turned off for them in /tabnado.\nHealing and other skills for friends keep their target.");
        Checkbox("Target enemies just by looking at them", config.TargetByLooking, v => config.TargetByLooking = v);
        Checkbox("Untarget when the crosshair is on nobody", config.UntargetWhenAimingAway, v => config.UntargetWhenAimingAway = v,
            "Lets go of enemies only. Allies stay targeted, and so does an enemy you locked with the lock key.\nSet how close counts as aiming at someone in /tabnado, Crosshair leeway.");
        Checkbox("Place ground skills at the crosshair right away", config.GroundAtCrosshair, v => config.GroundAtCrosshair = v,
            "Off: the marker follows the crosshair and mouse 1 places it.");
        Checkbox("Lock the enemy you attack", config.AutoLock, v => config.AutoLock = v,
            "Looking at others does not change the target. Attacking someone else, aiming at nobody or untargeting does.");
        Checkbox("The lock key moves the lock to the enemy at the crosshair", config.LockSwitches, v => config.LockSwitches = v,
            "Off: the lock key always lets go of a locked enemy.");
        Checkbox("The camera follows the locked enemy", config.LockTurnsCamera, v => config.LockTurnsCamera = v);
        Checkbox("Go back to your ally after an attack", config.KeepAlly, v => config.KeepAlly = v,
            "For healers: your target stays on the ally while attacks go to the enemy at the crosshair.");
    }

    private void DrawCrosshair()
    {
        Checkbox("Show the crosshair", config.ActionModeDot, v => config.ActionModeDot = v,
            "It turns red on an enemy and yellow on something to interact with.\nTurn off Show crosshair in /tabnado to see only this one.");
        Slider("Crosshair size", config.CrosshairSize, 6, 60, "%.0f", v => config.CrosshairSize = v);
        Checkbox("Show casting around it", config.ShowCastRing, v => config.ShowCastRing = v);
        Checkbox("Show the name of what you can interact with", config.ShowInteractName, v => config.ShowInteractName = v);
        Checkbox("Darken the edges of the screen", config.DarkEdges, v => config.DarkEdges = v);
    }

    private void DrawWheel()
    {
        var name = config.GetBar(config.WheelBar)?.Name;
        if (ImGui.BeginCombo("Hotbar", name ?? "None"))
        {
            foreach (var bar in config.Bars)
            {
                if (ImGui.Selectable($"{bar.Name}##{bar.Id}", bar.Id == config.WheelBar)) { config.WheelBar = bar.Id; config.Save(); }
            }

            ImGui.EndCombo();
        }

        ImGui.TextDisabled(config.Bars.Count == 0
            ? "Make a hotbar in My hotbars first."
            : $"Shows the first {SkillWheel.MaxSlots} filled slots. The hotbar itself can be hidden.");
    }

    private void DrawWindows()
    {
        Checkbox("Free the mouse while a game window is open", config.FreeMouseForWindows, v => config.FreeMouseForWindows = v);
        if (!config.FreeMouseForWindows) return;

        ImGui.TextDisabled("Tick a window to let it stay open without freeing the mouse.");
        foreach (var name in OpenWindows.Find().Concat(config.IgnoredWindows).Distinct().Order().ToList())
        {
            Checkbox(name, config.IgnoredWindows.Contains(name), ignore =>
            {
                if (ignore) config.IgnoredWindows.Add(name);
                else config.IgnoredWindows.Remove(name);
            });
        }
    }

    private static void Section(string title, System.Action draw, bool open = false)
    {
        if (ImGui.CollapsingHeader(title, open ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None)) draw();
    }

    private void Checkbox(string label, bool value, System.Action<bool> set, string? help = null)
    {
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            config.Save();
        }

        if (help != null && ImGui.IsItemHovered()) ImGui.SetTooltip(help);
    }

    private void Slider(string label, float value, float min, float max, string format, System.Action<float> set)
    {
        if (ImGui.SliderFloat(label, ref value, min, max, format, ImGuiSliderFlags.AlwaysClamp)) set(value);
        if (ImGui.IsItemDeactivatedAfterEdit()) config.Save();
    }

    private void DrawMouseBind(KeyBind bind)
    {
        ImGui.PushID(bind.ShortName);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted($"{bind.LongName}:");
        ImGui.SameLine(200);
        var slot = config.FindSlot(bind);
        var picking = binder.Fixed == bind;
        if (ImGui.Button(picking ? "Click a slot..." : slot is { } s ? config.SlotName(s) : "Choose a slot"))
        {
            if (picking) binder.Stop();
            else binder.StartPicking(bind);
        }

        if (slot is { } bound)
        {
            ImGui.SameLine();
            if (ImGui.Button("Remove")) config.ClearBind(bound);
        }

        ImGui.PopID();
    }
}
