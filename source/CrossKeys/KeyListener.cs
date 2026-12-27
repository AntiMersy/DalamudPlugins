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

/// <summary>Watches the keyboard once per frame, before the game reads it, and uses the bound slots.</summary>
internal sealed unsafe partial class KeyListener : IDisposable
{
    private static readonly VirtualKey[] Bindable = Enum.GetValues<VirtualKey>().Where(IsBindable).Distinct().ToArray();

    private readonly Configuration config;
    private readonly HashSet<VirtualKey> held = [];
    private readonly HashSet<VirtualKey> blocked = [];

    internal KeyListener(Configuration config)
    {
        this.config = config;
        Service.Framework.Update += OnUpdate;
    }

    /// <summary>While set, the next key press goes here instead of using a slot. Escape is passed as null.</summary>
    internal Action<KeyBind?>? Capture { get; set; }

    public void Dispose() => Service.Framework.Update -= OnUpdate;

    private void OnUpdate(IFramework framework)
    {
        // Keys that go down while the window is inactive or the player types still count as held,
        // so they do not fire late when that ends.
        var active = IsWindowActive();
        var listening = active && !IsTyping();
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

        if (!listening) return;

        if (Capture != null)
        {
            HandleCapture(pressed);
        }
        else if (config.Enabled && CanUseSlots())
        {
            foreach (var key in pressed) HandlePress(key);
        }

        // The game sees a held key again on every keyboard repeat, so keep hiding it until it is released.
        foreach (var key in blocked) HideFromGame(key);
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
        var bind = WithModifiers(key);
        foreach (var (slot, slotBind) in config.Binds)
        {
            if (slotBind != bind) continue;
            if (CrossSlots.Use(slot, config.FlashSlots) && config.BlockGameKeys) blocked.Add(key);
            return;
        }
    }

    private static KeyBind WithModifiers(VirtualKey key)
        => new(key, IsDown(VirtualKey.CONTROL), IsDown(VirtualKey.SHIFT), IsDown(VirtualKey.MENU));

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
