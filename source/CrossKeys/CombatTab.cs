using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

/// <summary>The settings page for targeting, keys and mouse buttons in action combat.</summary>
internal sealed class CombatTab(Configuration config, Binder binder, TabnadoLink tabnado, KeyRows keyRows) : SettingsTab(config)
{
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

    internal override void Draw()
    {
        Toggle("Use action combat", Config.ActionModeEnabled, v => Config.ActionModeEnabled = v, Config.ActionModeHold
            ? "Hold the key to hide the mouse and look around. Let go to get the mouse back."
            : "Tap the key to hide the mouse and look around. Tap it again to get the mouse back.");
        Ui.Gap(16);
        Ui.Columns(
            () =>
            {
                DrawTargeting();
                Ui.Gap(20);
                DrawInteract();
                Ui.Gap(20);
                DrawReset();
            },
            () =>
            {
                DrawKeys();
                Ui.Gap(20);
                DrawButtons();
            });
        Ui.Gap();
    }

    private void DrawTargeting()
    {
        Ui.Heading("Targeting");
        Ui.Note(tabnado.Available
            ? "Tabnado finds the enemy. Set how close to the crosshair it must be in /tabnado, Crosshair leeway."
            : "Needs Tabnado 1.10.0 or newer to find the enemy at the crosshair.");
        Toggle("Lock the enemy you attack", Config.AutoLock, v => Config.AutoLock = v, "Until you aim at nobody or untarget",
            "Looking at others does not change the target. Attacking someone else, aiming at nobody or untargeting does.");
        Toggle("Untarget when aiming at nobody", Config.UntargetWhenAimingAway, v => Config.UntargetWhenAimingAway = v, "Allies stay targeted",
            "An enemy you locked with the lock key stays targeted too.\nSet how close counts as aiming at someone in /tabnado, Crosshair leeway.");
        Toggle("Target by looking", Config.TargetByLooking, v => Config.TargetByLooking = v, "No click needed");
        Toggle("Keyboard attacks go to the crosshair", Config.KeysTarget, v => Config.KeysTarget = v, "Not only those on mouse buttons",
            "Mouse buttons always do this, unless it is turned off for them in /tabnado.\nHealing and other skills for friends keep their target.");
        Toggle("Macros go to the crosshair", Config.MacrosTarget, v => Config.MacrosTarget = v, "Macros on your own hotbars",
            "The enemy at the crosshair is targeted before the macro runs, so <t> in it means that enemy.");
        Toggle("Ground skills at the crosshair", Config.GroundAtCrosshair, v => Config.GroundAtCrosshair = v, "Placed right away",
            "Off: the marker follows the crosshair and mouse 1 places it.\nThe Skills page can leave out single skills.");
        Toggle("Skills start auto-attacks", Config.StartAutoAttack, v => Config.StartAutoAttack = v, "Also when the skill is not ready",
            "Auto-attacks can wake sleeping enemies.");
        Toggle("Camera follows the lock", Config.LockTurnsCamera, v => Config.LockTurnsCamera = v, "Pauses while you move the mouse");
        Toggle("Lock key moves the lock", Config.LockSwitches, v => Config.LockSwitches = v, "To whoever is at the crosshair",
            "Off: the lock key always lets go of the lock.");
        Toggle("Outline the target", Config.OutlineTarget, v => Config.OutlineTarget = v, "Red at the crosshair, yellow when locked");
    }

    private void DrawInteract()
    {
        Ui.Heading("Interacting");
        Toggle("People", Config.InteractWithPeople, v => Config.InteractWithPeople = v, "Shops, quests and others to talk to");
        Toggle("Things", Config.InteractWithObjects, v => Config.InteractWithObjects = v, "Chests, aetherytes, gathering and quest objects");
        Toggle("Players", Config.PlayerMenu, v => Config.PlayerMenu = v, "Aim at one for a second, then hold the key for their menu");
        Toggle("Use your target when nothing is aimed at", Config.InteractFallback, v => Config.InteractFallback = v);
    }

    private void DrawReset()
    {
        if (Ui.Searching) return;
        var confirmed = ImGui.GetIO().KeyCtrl;
        ImGui.BeginDisabled(!confirmed);
        if (ImGui.Button("Reset all settings")) Config.ResetSettings();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Theme.Tooltip("Hold Ctrl to reset. Your keys and hotbars stay.");
    }

    private void DrawKeys()
    {
        Ui.Heading("Keys");
        Ui.Note(keyRows.Message.Length > 0
            ? keyRows.Message
            : "These come before hotbar keys. Untarget, support mode and the weapon key always work, the others only while the mouse is hidden.");
        foreach (var (key, _, _) in CombatKeyNames.All) keyRows.Draw(key);
    }

    private void DrawButtons()
    {
        Ui.Heading("Mouse buttons");
        Ui.Note(binder.Fixed != null
            ? "Click the hotbar slot you want. Escape cancels."
            : binder.Message.Length > 0 ? binder.Message : "What each button does while the mouse is hidden.");
        foreach (var bind in MouseBinds)
        {
            // The mode's own key can't be a modifier as well.
            if (bind.Ctrl && Config.ActionModeKey == VirtualKey.CONTROL) continue;
            if (bind.Shift && Config.ActionModeKey == VirtualKey.SHIFT) continue;
            if (bind.Alt && Config.ActionModeKey == VirtualKey.MENU) continue;
            DrawMouseBind(bind);
        }
    }

    private void DrawMouseBind(KeyBind bind)
    {
        var slot = Config.FindSlot(bind);
        var click = Config.FindClick(bind);
        var value = click is { } key ? CombatKeyNames.All.First(k => k.Key == key).Name : slot is { } s ? Config.SlotName(s) : null;
        var popup = $"##does{bind.ShortName}";
        if (Ui.Choice(bind.LongName, value, "Choose", binder.Fixed == bind ? "Click a slot" : null, null, out var removed))
        {
            if (binder.Fixed == bind) binder.Stop();
            else ImGui.OpenPopup(popup);
        }

        if (removed)
        {
            Config.SetClick(bind, null);
            if (slot is { } bound) Config.ClearBind(bound);
        }

        if (!ImGui.BeginPopup(popup)) return;
        if (ImGui.Selectable("Use a hotbar slot..."))
        {
            Config.SetClick(bind, null);
            binder.StartPicking(bind);
        }

        ImGui.Separator();
        foreach (var (choice, name, _) in CombatKeyNames.All)
        {
            if (ImGui.Selectable(name, choice == click)) Config.SetClick(bind, choice);
        }

        ImGui.EndPopup();
    }
}
