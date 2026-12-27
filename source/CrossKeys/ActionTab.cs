using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>The settings pages for action combat, its crosshair and its skill wheel.</summary>
internal sealed class ActionTab(Configuration config, Binder binder, TabnadoLink tabnado, KeyListener keys, SkillWheel wheel)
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
    private float previewReach = 1;

    internal void DrawCombat()
    {
        Toggle("Use action combat", config.ActionModeEnabled, v => config.ActionModeEnabled = v, config.ActionModeHold
            ? "Hold the key to hide the mouse and look around. Let go to get the mouse back."
            : "Tap the key to hide the mouse and look around. Tap it again to get the mouse back.");
        Ui.Gap(16);
        Ui.Columns(
            () =>
            {
                DrawTargeting();
                Ui.Gap(20);
                DrawWindows();
            },
            () =>
            {
                DrawKeys();
                Ui.Gap(20);
                DrawButtons();
                Ui.Gap(20);
                DrawMouse();
            });
        Ui.Gap();
    }

    internal void DrawCrosshair() => Ui.Columns(DrawCrosshairOptions, DrawCrosshairPreview, 0.55f);

    internal void DrawWheel() => Ui.Columns(DrawWheelOptions, DrawWheelPreview, 0.5f);

    private void DrawMouse()
    {
        Ui.Heading("Mouse and camera");
        var current = ModeKeys.FirstOrDefault(k => k.Key == config.ActionModeKey).Name ?? config.ActionModeKey.ToString();
        Ui.Combo("Key that hides the mouse", current, () =>
        {
            foreach (var (key, name) in ModeKeys)
            {
                if (ImGui.Selectable(name, key == config.ActionModeKey)) { config.ActionModeKey = key; config.Save(); }
            }
        });

        Toggle("Hold the key instead of tapping it", config.ActionModeHold, v => config.ActionModeHold = v);
        if (!config.ActionModeHold)
            Toggle("Holding the key frees the mouse", config.HoldFreesMouse, v => config.HoldFreesMouse = v, "Until you let go");

        Slider("Mouse speed", config.ActionModeSensitivity, 0.1f, 4, 1, v => config.ActionModeSensitivity = v);
        Toggle("Flip left and right", config.ActionModeInvertX, v => config.ActionModeInvertX = v);
        Toggle("Flip up and down", config.ActionModeInvertY, v => config.ActionModeInvertY = v);
        Toggle("Run where the camera looks", config.ActionModeLegacyMovement, v => config.ActionModeLegacyMovement = v,
            "Uses Legacy movement, then puts your own setting back");
    }

    private void DrawButtons()
    {
        Ui.Heading("Mouse buttons");
        Ui.Note(binder.Fixed != null
            ? "Click the hotbar slot you want. Escape cancels."
            : binder.Message.Length > 0 ? binder.Message : "Each button uses one hotbar slot while the mouse is hidden.");
        foreach (var bind in MouseBinds)
        {
            // The mode's own key can't be a modifier as well.
            if (bind.Ctrl && config.ActionModeKey == VirtualKey.CONTROL) continue;
            if (bind.Shift && config.ActionModeKey == VirtualKey.SHIFT) continue;
            if (bind.Alt && config.ActionModeKey == VirtualKey.MENU) continue;
            DrawMouseBind(bind);
        }
    }

    private void DrawKeys()
    {
        Ui.Heading("Keys");
        Ui.Note(message.Length > 0
            ? message
            : "These come before hotbar keys. Untarget and the weapon key always work, the others only while the mouse is hidden.");
        foreach (var (key, name, help) in CombatKeys) DrawKey(key, name, help);
    }

    private void DrawKey(CombatKey key, string name, string help)
    {
        var bind = config.CombatKeys.GetValueOrDefault(key);
        var listening = waiting == key && keys.Capture == OnKey;
        if (Ui.Choice(name, bind?.LongName, "Set key", listening ? "Press a key" : null, help, out var removed))
        {
            binder.Stop();
            message = string.Empty;
            waiting = listening ? null : key;
            keys.Capture = listening ? null : OnKey;
        }

        if (removed) { config.CombatKeys.Remove(key); config.Save(); }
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
        Ui.Heading("Targeting");
        Ui.Note(tabnado.Available
            ? "Tabnado finds the enemy. Set how close to the crosshair it must be in /tabnado, Crosshair leeway."
            : "Needs Tabnado 1.10.0 or newer to find the enemy at the crosshair.");
        Toggle("Lock the enemy you attack", config.AutoLock, v => config.AutoLock = v, "Until you aim at nobody or untarget",
            "Looking at others does not change the target. Attacking someone else, aiming at nobody or untargeting does.");
        Toggle("Untarget when aiming at nobody", config.UntargetWhenAimingAway, v => config.UntargetWhenAimingAway = v, "Allies stay targeted",
            "An enemy you locked with the lock key stays targeted too.\nSet how close counts as aiming at someone in /tabnado, Crosshair leeway.");
        Toggle("Target by looking", config.TargetByLooking, v => config.TargetByLooking = v, "No click needed");
        Toggle("Keyboard attacks go to the crosshair", config.KeysTarget, v => config.KeysTarget = v, "Not only those on mouse buttons",
            "Mouse buttons always do this, unless it is turned off for them in /tabnado.\nHealing and other skills for friends keep their target.");
        Toggle("Ground skills at the crosshair", config.GroundAtCrosshair, v => config.GroundAtCrosshair = v, "Placed right away",
            "Off: the marker follows the crosshair and mouse 1 places it.");
        Toggle("Camera follows the lock", config.LockTurnsCamera, v => config.LockTurnsCamera = v, "Pauses while you move the mouse");
        Toggle("Lock key moves the lock", config.LockSwitches, v => config.LockSwitches = v, "To the enemy at the crosshair",
            "Off: the lock key always lets go of a locked enemy.");
        Toggle("Go back to your ally after an attack", config.KeepAlly, v => config.KeepAlly = v, "For healers",
            "Your target stays on the ally while attacks go to the enemy at the crosshair.");
    }

    private void DrawCrosshairOptions()
    {
        Toggle("Show the crosshair", config.ActionModeDot, v => config.ActionModeDot = v, null,
            "Turn off Show crosshair in /tabnado to see only this one.");
        Slider("Crosshair size", config.CrosshairSize, 6, 60, 0, v => config.CrosshairSize = v);
        Toggle("Show casting below it", config.ShowCastRing, v => config.ShowCastRing = v);
        Toggle("Show the name of what you can interact with", config.ShowInteractName, v => config.ShowInteractName = v);
        Toggle("Darken the edges of the screen", config.DarkEdges, v => config.DarkEdges = v);
    }

    /// <summary>Shows the crosshair at its real size, going through what it can be on.</summary>
    private void DrawCrosshairPreview()
    {
        var (drawList, min, max) = PreviewPanel(300);
        const float turn = 2.2f;
        var time = (float)ImGui.GetTime();
        var (aimed, caption) = ((int)(time / turn) % 4) switch
        {
            0 => (Crosshair.Aimed.Nobody, "On nobody"),
            1 => (Crosshair.Aimed.Enemy, "On an enemy"),
            2 => (Crosshair.Aimed.Interactable, "On something to use"),
            _ => (Crosshair.Aimed.Locked, "Enemy locked"),
        };

        var center = (min + max) / 2;
        var size = config.CrosshairSize * ImGuiHelpers.GlobalScale;
        previewReach = Crosshair.Approach(previewReach, aimed);
        if (config.ActionModeDot) Crosshair.Paint(drawList, center, size, aimed, previewReach);
        if (config.ActionModeDot && config.ShowCastRing && aimed == Crosshair.Aimed.Enemy)
            Crosshair.DrawCastBar(drawList, center, size, time % turn / turn);
        Caption(drawList, min, max, config.ActionModeDot ? caption : "Turned off");
    }

    private void DrawWheelOptions()
    {
        Ui.Combo("Hotbar", config.GetBar(config.WheelBar)?.Name ?? "None", () =>
        {
            foreach (var bar in config.Bars)
            {
                if (ImGui.Selectable($"{bar.Name}##{bar.Id}", bar.Id == config.WheelBar)) { config.WheelBar = bar.Id; config.Save(); }
            }
        });

        var (key, name, help) = CombatKeys.First(k => k.Key == CombatKey.Wheel);
        DrawKey(key, name, help);
        Ui.Gap(6);
        Ui.Note(message.Length > 0
            ? message
            : config.Bars.Count == 0
                ? "Make a hotbar in My hotbars first."
                : $"Shows the first {SkillWheel.MaxSlots} filled slots. The hotbar itself can be hidden.");
    }

    private void DrawWheelPreview()
    {
        var (drawList, min, max) = PreviewPanel(340);
        var size = max - min;
        var scale = (Math.Min(size.X, size.Y) - (24 * ImGuiHelpers.GlobalScale)) / (SkillWheel.Radius * 2);
        wheel.DrawPreview(drawList, (min + max) / 2, Math.Min(scale, ImGuiHelpers.GlobalScale));
    }

    private static (ImDrawListPtr DrawList, Vector2 Min, Vector2 Max) PreviewPanel(float height)
    {
        var min = ImGui.GetCursorScreenPos();
        var size = new Vector2(Ui.Width, height * ImGuiHelpers.GlobalScale);
        ImGui.Dummy(size);
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(min, min + size, Theme.Paint(Theme.Scene));
        drawList.AddRect(min, min + size, Theme.Paint(Theme.Bronze));
        return (drawList, min, min + size);
    }

    private static void Caption(ImDrawListPtr drawList, Vector2 min, Vector2 max, string text)
    {
        var size = ImGui.CalcTextSize(text);
        var pos = new Vector2((min.X + max.X - size.X) / 2, max.Y - size.Y - (12 * ImGuiHelpers.GlobalScale));
        drawList.AddText(pos, Theme.Paint(Theme.Text), text);
    }

    private void DrawWindows()
    {
        Ui.Heading("Windows");
        Toggle("Open windows free the mouse", config.FreeMouseForWindows, v => config.FreeMouseForWindows = v, "Such as the map or your inventory");
        if (!config.FreeMouseForWindows) return;

        Ui.Gap(6);
        Ui.Note("Tick a window to let it stay open without freeing the mouse. Open windows are listed here.");
        ImGui.PushID("windows");
        foreach (var name in OpenWindows.Find().Concat(config.IgnoredWindows).Distinct().Order().ToList())
        {
            Toggle(name, config.IgnoredWindows.Contains(name), ignore =>
            {
                if (ignore) config.IgnoredWindows.Add(name);
                else config.IgnoredWindows.Remove(name);
            });
        }

        ImGui.PopID();
    }

    private void Toggle(string label, bool value, Action<bool> set, string? note = null, string? help = null)
    {
        if (!Ui.Toggle(label, ref value, note, help)) return;
        set(value);
        config.Save();
    }

    private void Slider(string label, float value, float min, float max, int decimals, Action<float> set)
    {
        if (Ui.Slider(label, ref value, min, max, decimals: decimals)) set(value);
        if (Ui.Edited) config.Save();
    }

    private void DrawMouseBind(KeyBind bind)
    {
        var slot = config.FindSlot(bind);
        var picking = binder.Fixed == bind;
        if (Ui.Choice(bind.LongName, slot is { } s ? config.SlotName(s) : null, "Choose a slot", picking ? "Click a slot" : null, null, out var removed))
        {
            if (picking) binder.Stop();
            else binder.StartPicking(bind);
        }

        if (removed && slot is { } bound) config.ClearBind(bound);
    }
}
