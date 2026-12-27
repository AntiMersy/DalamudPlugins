using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using GameFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace CrossKeys;

/// <summary>Watches the keyboard and mouse once per frame, before the game reads them, and uses the slots.</summary>
internal sealed unsafe partial class KeyListener : IDisposable
{
    /// <summary>Only used as keys in action combat. Otherwise they belong to the game.</summary>
    private static readonly VirtualKey[] MouseButtons = [VirtualKey.LBUTTON, VirtualKey.RBUTTON];

    private static readonly VirtualKey[] Bindable = Enum.GetValues<VirtualKey>().Where(IsBindable).Distinct().ToArray();

    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(350);

    private readonly Configuration config;
    private readonly BarSlots slots;
    private readonly GameDrag drag;
    private readonly ActionMode mode;
    private readonly Aim aim;
    private readonly Queue<SlotRef> clicks = [];
    private readonly Support support;
    private bool dragFailed;

    /// <summary>The key that holds a wheel open.</summary>
    private VirtualKey wheelKey;

    private (VirtualKey Key, DateTime Start)? interacting;
    private (VirtualKey Key, DateTime Start)? peeking;
    private readonly HashSet<VirtualKey> held = [];
    private readonly HashSet<VirtualKey> blocked = [];

    internal KeyListener(Configuration config, BarSlots slots, GameDrag drag, ActionMode mode, Aim aim, Support support)
    {
        this.config = config;
        this.slots = slots;
        this.drag = drag;
        this.mode = mode;
        this.aim = aim;
        this.support = support;
        Service.Framework.Update += OnUpdate;
    }

    /// <summary>Set once at the start. The wheel needs the hotbars, which need this listener.</summary>
    internal SkillWheel? Wheel { get; set; }

    internal PartyWheel? PartyWheel { get; set; }

    /// <summary>Runs every frame after the aim is up to date.</summary>
    internal Action? Updated { get; set; }

    /// <summary>While set, the next key press goes here instead of using a slot. Escape is passed as null.</summary>
    internal Action<KeyBind?>? Capture { get; set; }

    /// <summary>Uses a clicked slot on the next game frame, together with the key presses.</summary>
    internal void Click(SlotRef slot) => clicks.Enqueue(slot);

    public void Dispose() => Service.Framework.Update -= OnUpdate;

    private void OnUpdate(IFramework framework)
    {
        // Keys that go down while the window is inactive or the player types still count as held,
        // so they do not fire late when that ends.
        var active = IsWindowActive();
        var listening = active && !IsTyping();
        UpdateDrag(active);
        while (clicks.TryDequeue(out var clicked))
        {
            if (CanUseSlots()) slots.Use(support.Map(clicked));
        }

        var pressed = new List<VirtualKey>();
        foreach (var key in Bindable)
        {
            if (!IsDown(key))
            {
                held.Remove(key);
                blocked.Remove(key);
            }
            else if (held.Add(key) && listening)
            {
                pressed.Add(key);
            }
        }

        var clickedButtons = new List<VirtualKey>();
        foreach (var button in MouseButtons)
        {
            if (!IsDown(button)) held.Remove(button);
            else if (held.Add(button)) clickedButtons.Add(button);
        }

        mode.RestoreMovement();
        var keyPressed = pressed.Exists(key => key != config.ActionModeKey);
        mode.UpdateKey(IsDown(config.ActionModeKey), keyPressed, clickedButtons.Count > 0, listening && Capture == null);
        mode.UpdateCamera(listening && Capture == null);
        try
        {
            UpdateCombat(clickedButtons);
            Updated?.Invoke();
        }
        catch (Exception ex)
        {
            mode.Fail(ex);
        }

        if (!listening) return;

        if (Capture != null)
        {
            HandleCapture(pressed);
        }
        else if (config.Enabled && CanUseSlots())
        {
            foreach (var key in pressed) HandlePress(key);
            if (mode.Active)
            {
                foreach (var button in clickedButtons)
                {
                    // Without this a ground skill could not be placed, because the game does not see the click.
                    if (button == VirtualKey.LBUTTON && Aim.PlaceGroundSkill()) continue;
                    if (config.FindClick(WithModifiers(button)) is { } combatKey) UseCombatKey(combatKey, button);
                    else UseSlot(button);
                }
            }
        }

        // The game sees a held key again on every keyboard repeat, so keep hiding it until it is released.
        foreach (var key in blocked) HideFromGame(key);
    }

    /// <summary>Keeps a problem with dragging from stopping the keys as well.</summary>
    private void UpdateDrag(bool active)
    {
        if (dragFailed) return;
        try
        {
            drag.Update(active && IsDown(VirtualKey.LBUTTON));
        }
        catch (Exception ex)
        {
            dragFailed = true;
            Service.Log.Error(ex, "Dragging from the game stopped working and was turned off until the plugin reloads.");
        }
    }

    private void HandleCapture(List<VirtualKey> pressed)
    {
        foreach (var key in pressed)
        {
            blocked.Add(key);
            var capture = Capture;
            if (capture == null) continue;
            capture(key == VirtualKey.ESCAPE ? null : WithModifiers(key));
        }
    }

    private void HandlePress(VirtualKey key)
    {
        if (config.ActionModeEnabled && key == config.ActionModeKey)
        {
            blocked.Add(key);
        }
        else if (config.FindCombatKey(WithModifiers(key)) is { } combatKey && (mode.Active || CombatKeyNames.Always.Contains(combatKey)))
        {
            blocked.Add(key);
            UseCombatKey(combatKey, key);
        }
        else if (UseSlot(key) && config.BlockGameKeys) blocked.Add(key);
    }

    private bool UseSlot(VirtualKey key)
    {
        SlotRef? slot = config.FindSlot(WithModifiers(key)) is { } found ? support.Map(found) : null;
        if (!mode.Active) return slot is { } plain && slots.Use(plain);
        if (slot is { } chosen && PartyWheel?.TryOpen(chosen) == true)
        {
            wheelKey = key;
            return true;
        }

        return aim.Use(slot, key);
    }

    private void UseCombatKey(CombatKey combatKey, VirtualKey key)
    {
        switch (combatKey)
        {
            case CombatKey.ToggleLock: aim.ToggleLock(); break;
            case CombatKey.NextLock: aim.CycleLock(1); break;
            case CombatKey.PreviousLock: aim.CycleLock(-1); break;
            case CombatKey.Interact:
                // On a player it depends on how long the key is held.
                if (aim.Interactable == null && aim.PlayerWithMenu != null) interacting = (key, DateTime.UtcNow);
                else aim.Interact();
                break;
            case CombatKey.FlipCamera:
                ActionMode.FlipCamera();
                peeking = (key, DateTime.UtcNow);
                break;
            case CombatKey.SwapShoulder:
                config.ShoulderOffset = -config.ShoulderOffset;
                config.Save();
                break;
            case CombatKey.Target: aim.TargetAtCrosshair(false); break;
            case CombatKey.Attack: aim.TargetAtCrosshair(true); break;
            case CombatKey.Support: support.Toggle(); break;
            case CombatKey.NextAlly: aim.CycleAlly(1); break;
            case CombatKey.PreviousAlly: aim.CycleAlly(-1); break;
            case CombatKey.Untarget: aim.Untarget(); break;
            case CombatKey.Sheathe: Weapon.Toggle(); break;
            case CombatKey.Wheel:
                Wheel?.Open();
                wheelKey = key;
                break;
        }
    }

    /// <summary>Keeps the aim, the lock and the wheel up to date. While the wheel is open, clicks only close it.</summary>
    private void UpdateCombat(List<VirtualKey> clickedButtons)
    {
        UpdateHeldKeys();
        if (!mode.Active)
        {
            Wheel?.Close();
            PartyWheel?.Close();
            if (!mode.IsOn) aim.Reset();
            return;
        }

        aim.Update();
        if (Wheel is { IsOpen: true } wheel)
        {
            if (clickedButtons.Count > 0) wheel.Close();
            else if (!held.Contains(wheelKey) && wheel.Close() is { } slot && CanUseSlots()) aim.Use(slot, VirtualKey.NO_KEY);
            clickedButtons.Clear();
        }
        else if (PartyWheel is { IsOpen: true } party)
        {
            if (clickedButtons.Count > 0) party.Close();
            else if (!held.Contains(wheelKey) && CanUseSlots()) party.Finish();
            clickedButtons.Clear();
        }
        else if (config.LockTurnsCamera && !mode.MouseMovedLately && aim.Locked is { } locked)
        {
            ActionMode.PullCamera(locked.Position);
        }
    }

    /// <summary>Follows the keys that do something else when they are held.</summary>
    private void UpdateHeldKeys()
    {
        aim.SelfCast = mode.Active && IsHeld(CombatKey.SelfCast);

        if (interacting is { } press)
        {
            var isHeld = held.Contains(press.Key);
            if (mode.Active && isHeld && DateTime.UtcNow - press.Start > HoldTime) aim.OpenPlayerMenu();
            else if (mode.Active && !isHeld) aim.Interact();
            if (!mode.Active || !isHeld || DateTime.UtcNow - press.Start > HoldTime) interacting = null;
        }

        if (peeking is not { } peek || (mode.Active && held.Contains(peek.Key))) return;
        if (DateTime.UtcNow - peek.Start > HoldTime) ActionMode.FlipCamera();
        peeking = null;
    }

    private bool IsHeld(CombatKey key)
        => (config.CombatKeys.TryGetValue(key, out var bind) && held.Contains(bind.Key))
           || config.Clicks.Exists(c => c.Key == key && held.Contains(c.Bind.Key));

    private KeyBind WithModifiers(VirtualKey key)
        => new(key, IsModifierDown(VirtualKey.CONTROL), IsModifierDown(VirtualKey.SHIFT), IsModifierDown(VirtualKey.MENU));

    /// <summary>A modifier that is held only to keep action combat on is not part of a key combination.</summary>
    private bool IsModifierDown(VirtualKey key)
        => IsDown(key) && !(mode.Active && config.ActionModeHold && key == config.ActionModeKey);

    private static void HideFromGame(VirtualKey key)
    {
        if (Service.KeyState.IsVirtualKeyValid(key)) Service.KeyState[key] = false;
    }

    private static bool IsWindowActive()
    {
        var framework = GameFramework.Instance();
        return framework != null && !framework->WindowInactive;
    }

    private static bool IsTyping()
    {
        if (ImGui.GetIO().WantTextInput) return true;
        var atk = RaptureAtkModule.Instance();
        return atk != null && atk->IsTextInputActive();
    }

    private static bool CanUseSlots()
        => Service.ClientState.IsLoggedIn
           && !Service.Condition[ConditionFlag.BetweenAreas]
           && !Service.Condition[ConditionFlag.BetweenAreas51]
           && !Service.Condition[ConditionFlag.OccupiedInCutSceneEvent]
           && !Service.Condition[ConditionFlag.WatchingCutscene]
           && !Service.Condition[ConditionFlag.WatchingCutscene78];

    private static bool IsBindable(VirtualKey key) => key is not (
        VirtualKey.NO_KEY or VirtualKey.LBUTTON or VirtualKey.RBUTTON or VirtualKey.CANCEL
        or VirtualKey.SHIFT or VirtualKey.CONTROL or VirtualKey.MENU
        or VirtualKey.LSHIFT or VirtualKey.RSHIFT or VirtualKey.LCONTROL or VirtualKey.RCONTROL
        or VirtualKey.LMENU or VirtualKey.RMENU or VirtualKey.LWIN or VirtualKey.RWIN
        or VirtualKey.PROCESSKEY or VirtualKey.PACKET);

    private static bool IsDown(VirtualKey key) => (GetAsyncKeyState((int)key) & 0x8000) != 0;

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}
