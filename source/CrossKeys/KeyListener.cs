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

    private readonly Configuration config;
    private readonly BarSlots slots;
    private readonly GameDrag drag;
    private readonly ActionMode mode;
    private readonly TabnadoLink tabnado;
    private readonly Queue<SlotRef> clicks = [];
    private bool dragFailed;
    private readonly HashSet<VirtualKey> held = [];
    private readonly HashSet<VirtualKey> blocked = [];

    internal KeyListener(Configuration config, BarSlots slots, GameDrag drag, ActionMode mode, TabnadoLink tabnado)
    {
        this.config = config;
        this.slots = slots;
        this.drag = drag;
        this.mode = mode;
        this.tabnado = tabnado;
        Service.Framework.Update += OnUpdate;
    }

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
            if (CanUseSlots()) slots.Use(clicked);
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
        var otherPressed = clickedButtons.Count > 0 || pressed.Exists(key => key != config.ActionModeKey);
        mode.UpdateKey(IsDown(config.ActionModeKey), otherPressed, listening && Capture == null);
        mode.UpdateCamera(listening && Capture == null);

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
                    tabnado.Target(button == VirtualKey.LBUTTON ? 1 : 2);
                    UseSlot(button);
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
        if (config.ActionModeEnabled && key == config.ActionModeKey) blocked.Add(key);
        else if (UseSlot(key) && config.BlockGameKeys) blocked.Add(key);
    }

    private bool UseSlot(VirtualKey key) => config.FindSlot(WithModifiers(key)) is { } slot && slots.Use(slot);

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
