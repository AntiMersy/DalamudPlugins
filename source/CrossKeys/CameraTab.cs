using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace CrossKeys;

/// <summary>The settings page for the mouse, the camera and when action combat turns itself on and off.</summary>
internal sealed class CameraTab(Configuration config, KeyRows keyRows) : SettingsTab(config)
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

    private static readonly (StartState State, string Name)[] StartStates =
        [(StartState.Off, "Off"), (StartState.On, "On"), (StartState.AsLeft, "As you left it")];

    /// <summary>Action combat itself can't be a reason to turn it on or off.</summary>
    private static readonly (Situation Situation, string Name)[] Reasons =
        Situations.Names.Where(n => n.Situation is not (Situation.ActionCombat or Situation.Talking)).ToArray();

    internal override void Draw()
    {
        Ui.Columns(
            () =>
            {
                DrawMouse();
                Ui.Gap(20);
                DrawCamera();
                Ui.Gap(20);
                DrawSounds();
            },
            () =>
            {
                DrawAutomatic();
                Ui.Gap(20);
                DrawSwitching();
                Ui.Gap(20);
                DrawWindows();
            });
        Ui.Gap();
    }

    private void DrawMouse()
    {
        Ui.Heading("Mouse");
        Pick("Key that hides the mouse", Config.ActionModeKey, ModeKeys, v => Config.ActionModeKey = v);
        Toggle("Hold the key instead of tapping it", Config.ActionModeHold, v => Config.ActionModeHold = v);
        if (!Config.ActionModeHold)
            Toggle("Holding the key frees the mouse", Config.HoldFreesMouse, v => Config.HoldFreesMouse = v, "Until you let go");

        Slider("Mouse speed", Config.ActionModeSensitivity, 0.1f, 4, 1, v => Config.ActionModeSensitivity = v);
        Toggle("Flip left and right", Config.ActionModeInvertX, v => Config.ActionModeInvertX = v);
        Toggle("Flip up and down", Config.ActionModeInvertY, v => Config.ActionModeInvertY = v);
        Toggle("Run where the camera looks", Config.ActionModeLegacyMovement, v => Config.ActionModeLegacyMovement = v,
            "Uses Legacy movement, then puts your own setting back");
    }

    private void DrawCamera()
    {
        Ui.Heading("Camera");
        Slider("Shoulder offset", Config.ShoulderOffset, -2, 2, 1, v => Config.ShoulderOffset = v, " m");
        Toggle("Keep the offset outside action combat", Config.ShoulderAlways, v => Config.ShoulderAlways = v);
        keyRows.Draw(CombatKey.SwapShoulder);
        Slider("Closest zoom", Config.MinZoom, 0, 15, 1, v => Config.MinZoom = v, " m");
        keyRows.Draw(CombatKey.FlipCamera);
        Ui.Gap(4);
        Ui.Note("0 leaves the zoom to the game. If Cammy moves the camera sideways too, both offsets add up.");
    }

    private void DrawSounds()
    {
        Ui.Heading("Sounds");
        Toggle("Switching modes", Config.SoundForMode, v => Config.SoundForMode = v, "Action combat and support mode");
        Toggle("Locking a target", Config.SoundForLock, v => Config.SoundForLock = v);
        Toggle("Next and previous ally", Config.SoundForAlly, v => Config.SoundForAlly = v);
        Toggle("Pointing on a wheel", Config.SoundForWheel, v => Config.SoundForWheel = v);
        Slider("Sound number", Config.SoundNumber, 1, Sound.Last, 0, v => Config.SoundNumber = (int)v);
        Ui.Gap(4);
        if (!Ui.Searching && ImGui.Button("Play it")) Sound.Play(Config.SoundNumber);
    }

    private void DrawAutomatic()
    {
        Ui.Heading("By itself");
        Ui.Note("Your own key still works in between.");
        Ticks("Turn on while", Config.TurnOnWhile, Reasons, "Never");
        Ticks("Stay off while", Config.TurnOffWhile, Reasons, "Never");
        Pick("After logging in", Config.StartState, StartStates, v => Config.StartState = v);
    }

    private void DrawSwitching()
    {
        Ui.Heading("When it switches");
        Toggle("Draw and sheathe your weapon with it", Config.WeaponFollowsMode, v => Config.WeaponFollowsMode = v);
        Toggle("Close open windows when it turns on", Config.CloseWindowsWithMode, v => Config.CloseWindowsWithMode = v);
        Toggle("Show where the mouse comes back", Config.PulseCursor, v => Config.PulseCursor = v, "A short gold ring");
    }

    private void DrawWindows()
    {
        Ui.Heading("Windows");
        Toggle("Open windows free the mouse", Config.FreeMouseForWindows, v => Config.FreeMouseForWindows = v, "Such as the map or your inventory");
        if (!Config.FreeMouseForWindows || Ui.Searching) return;

        Ui.Gap(6);
        Ui.Note("Tick a window to let it stay open without freeing the mouse. Open windows are listed here.");
        ImGui.PushID("windows");
        foreach (var name in OpenWindows.Find().Concat(Config.IgnoredWindows).Distinct().Order().ToList())
        {
            Toggle(name, Config.IgnoredWindows.Contains(name), ignore =>
            {
                if (ignore) Config.IgnoredWindows.Add(name);
                else Config.IgnoredWindows.Remove(name);
            });
        }

        ImGui.PopID();
    }
}
