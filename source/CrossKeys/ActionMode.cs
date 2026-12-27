using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Config;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace CrossKeys;

/// <summary>
/// Action combat: the mouse cursor is hidden, moving the mouse turns the camera, and the mouse buttons are free
/// to use hotbar slots.
/// </summary>
internal sealed unsafe partial class ActionMode(Configuration config, TabnadoLink tabnado)
{
    private const float PullSpeed = 5;
    private const uint StandardMovement = 0;
    private const uint LegacyMovement = 1;
    private const float RadiansPerPixel = 0.0025f;
    private static readonly TimeSpan MoveTime = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan TapTime = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan DrawTimeout = TimeSpan.FromMilliseconds(500);

    private bool on;
    private bool keyWasDown;
    private bool tapPossible;
    private DateTime tapStart;
    private DateTime lastDraw;
    private Point? anchor;
    private DateTime lastMove;
    private bool freed;
    private bool ignoreWindows;
    private bool capturing;
    private bool failed;
    private bool wasLoggedIn;
    private bool turnsOn;
    private bool turnsOff;
    private bool onBefore;

    /// <summary>True while the mouse belongs to this mode. It pauses for chat, menus, cutscenes and other windows.</summary>
    internal bool Active { get; private set; }

    /// <summary>True from switching the mode on until switching it off, also while it is paused.</summary>
    internal bool IsOn => on;

    /// <summary>True while the mode is on but game windows have the mouse.</summary>
    internal bool PausedByWindows { get; private set; }

    /// <summary>While the player turns the camera, nothing else should. Without this a locked enemy could not be looked away from.</summary>
    internal bool MouseMovedLately => DateTime.UtcNow - lastMove < MoveTime;

    /// <summary>While set, mouse movement goes here instead of turning the camera.</summary>
    internal Action<Vector2>? MouseTaker { get; set; }

    /// <summary>While set, scrolling goes here instead of zooming: 1 for down, -1 for up.</summary>
    internal Action<int>? ScrollTaker { get; set; }

    /// <summary>Told when the player, or a situation they chose, switches the mode.</summary>
    internal Action<bool>? Toggled { get; set; }

    /// <summary>Follows the mode's own key. A tap only counts when nothing else was pressed with it.</summary>
    internal void UpdateKey(bool keyDown, bool keyPressed, bool mousePressed, bool listening)
    {
        if (!config.ActionModeEnabled || !config.Enabled || failed)
        {
            SetOn(false);
            return;
        }

        if (config.ActionModeHold)
        {
            Switch(keyDown && listening);
        }
        else
        {
            if (keyDown && !keyWasDown)
            {
                tapPossible = listening;
                tapStart = DateTime.UtcNow;
            }

            // Clicks are what the freed mouse is for, but a key means the mode's key is held as a modifier.
            if (keyPressed || !listening || (mousePressed && !freed)) tapPossible = false;
            var isTap = DateTime.UtcNow - tapStart < TapTime;
            freed = on && config.HoldFreesMouse && keyDown && tapPossible && !isTap;
            if (!keyDown && keyWasDown && tapPossible && isTap)
            {
                // With a window open the mode is on but paused, so a tap means "go on anyway".
                if (PausedByWindows) ignoreWindows = true;
                else Switch(!on);
            }
        }

        keyWasDown = keyDown;
        UpdateSituations();
    }

    /// <summary>
    /// Switches the mode when a situation the player chose begins or ends. In between, the player's own switching counts.
    /// </summary>
    private void UpdateSituations()
    {
        if (!Service.ClientState.IsLoggedIn)
        {
            wasLoggedIn = false;
            return;
        }

        if (!wasLoggedIn)
        {
            wasLoggedIn = true;
            turnsOn = turnsOff = false;
            if (!config.ActionModeHold && (config.StartState == StartState.On || (config.StartState == StartState.AsLeft && config.WasOn))) SetOn(true);
        }

        if (config.ActionModeHold) return;
        var off = Situations.Any(config.TurnOffWhile, this);
        if (off != turnsOff)
        {
            turnsOff = off;
            if (off)
            {
                onBefore = on;
                Switch(false);
            }
            else if (onBefore)
            {
                Switch(true);
            }
        }

        var turnOn = !off && Situations.Any(config.TurnOnWhile, this);
        if (turnOn == turnsOn) return;
        turnsOn = turnOn;
        if (!off) Switch(turnOn);
    }

    private void Switch(bool value)
    {
        if (on == value) return;
        SetOn(value);
        Toggled?.Invoke(value);
        if (config.StartState != StartState.AsLeft) return;
        config.WasOn = value;
        config.Save();
    }

    /// <summary>Turns the camera by how far the mouse moved. Runs before the game's own frame.</summary>
    internal void UpdateCamera(bool allowed)
    {
        if (!Service.ClientState.IsLoggedIn) SetOn(false);

        // While plugin windows are not drawn, for example with the game's interface hidden, the mouse can't be held.
        var drawing = DateTime.UtcNow - lastDraw < DrawTimeout;
        Active = on && allowed && drawing && !freed && !IsBusy() && !HasOpenWindow();
        if (!Active)
        {
            anchor = null;
            Release();
            return;
        }

        try
        {
            TurnCamera();
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>Turns the mode off for good, so a problem in it does not stop the hotbar keys as well.</summary>
    internal void Fail(Exception ex)
    {
        failed = true;
        Active = false;
        MouseTaker = null;
        ScrollTaker = null;
        SetOn(false);
        Service.Log.Error(ex, "Action combat mode stopped working and was turned off until the plugin reloads.");
    }

    /// <summary>Hides the cursor and keeps mouse clicks away from the game. Call on every drawn frame.</summary>
    internal void Draw()
    {
        lastDraw = DateTime.UtcNow;
        if (!Active)
        {
            Release();
            return;
        }

        var io = ImGui.GetIO();
        capturing = true;
        var stage = AtkStage.Instance();
        if (stage != null && stage->AtkCursor.IsVisible) stage->AtkCursor.Hide();

        // Plugin windows must not react to the hidden cursor either.
        io.ConfigFlags |= ImGuiConfigFlags.NoMouse;
        ImGui.SetMouseCursor(ImGuiMouseCursor.None);
        ImGui.SetNextFrameWantCaptureMouse(true);

        // The wheel is kept from the game together with the buttons, so zooming is done here.
        if (io.MouseWheel == 0) return;
        if (ScrollTaker is { } taker) taker(io.MouseWheel > 0 ? -1 : 1);
        else Zoom(io.MouseWheel);
    }

    /// <summary>Turns the mode off and gives everything back.</summary>
    internal void Stop()
    {
        SetOn(false);
        Active = false;
        Release();
    }

    /// <summary>Puts the movement setting back if the game closed while the mode had changed it.</summary>
    internal void RestoreMovement()
    {
        if (on || !config.RestoreStandardMovement || !Service.ClientState.IsLoggedIn) return;
        Service.GameConfig.UiControl.Set(nameof(UiControlOption.MoveMode), StandardMovement);
        config.RestoreStandardMovement = false;
        config.Save();
    }

    private void SetOn(bool value)
    {
        if (on == value) return;
        on = value;
        freed = false;
        ignoreWindows = false;
        PausedByWindows = false;
        if (on) UseLegacyMovement();
        else RestoreMovement();
    }

    /// <summary>With Standard movement the character ignores where the camera looks, so aiming with it would not work.</summary>
    private void UseLegacyMovement()
    {
        if (!config.ActionModeLegacyMovement) return;
        if (!Service.GameConfig.UiControl.TryGet(nameof(UiControlOption.MoveMode), out uint mode) || mode != StandardMovement) return;
        config.RestoreStandardMovement = true;
        config.Save();
        Service.GameConfig.UiControl.Set(nameof(UiControlOption.MoveMode), LegacyMovement);
    }

    private void Release()
    {
        if (!capturing) return;
        capturing = false;
        ImGui.GetIO().ConfigFlags &= ~ImGuiConfigFlags.NoMouse;
        ImGui.SetNextFrameWantCaptureMouse(false);
        var stage = AtkStage.Instance();
        if (stage != null) stage->AtkCursor.Show();
    }

    private void TurnCamera()
    {
        var window = Service.PluginInterface.UiBuilder.WindowHandlePtr;
        if (!GetClientRect(window, out var rect)) return;

        // The cursor waits at the crosshair, so the game's own ground skills aim there too.
        var aim = tabnado.AimPoint;
        var next = new Point { X = Math.Clamp((int)aim.X, 0, rect.Right - 1), Y = Math.Clamp((int)aim.Y, 0, rect.Bottom - 1) };
        if (!ClientToScreen(window, ref next) || !GetCursorPos(out var cursor)) return;
        if (cursor.X != next.X || cursor.Y != next.Y) SetCursorPos(next.X, next.Y);

        // The first frame only brings the cursor there.
        var moved = anchor is { } from ? new Vector2(cursor.X - from.X, cursor.Y - from.Y) : Vector2.Zero;
        anchor = next;

        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->GetActiveCamera();
        if (camera == null) return;
        if (config.MinZoom > 0 && camera->Distance < config.MinZoom) camera->Distance = Math.Min(config.MinZoom, camera->MaxDistance);

        if (MouseTaker is { } taker)
        {
            taker(moved);
            return;
        }

        if (moved == Vector2.Zero) return;
        lastMove = DateTime.UtcNow;

        var (horizontal, vertical) = Turn(moved, config);
        camera->DirH = WrapAngle(camera->DirH + horizontal);
        camera->DirV = Math.Clamp(camera->DirV + vertical, camera->DirVMin, camera->DirVMax);
    }

    /// <summary>Turns the camera to look behind.</summary>
    internal static void FlipCamera()
    {
        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->GetActiveCamera();
        if (camera != null) camera->DirH = WrapAngle(camera->DirH + MathF.PI);
    }

    /// <summary>Turns the camera a little towards a place. Call every frame.</summary>
    internal static void PullCamera(Vector3 target)
    {
        if (Service.Objects.LocalPlayer is not { } player) return;
        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->GetActiveCamera();
        if (camera == null) return;
        var part = 1 - MathF.Exp(-PullSpeed * (float)Service.Framework.UpdateDelta.TotalSeconds);
        camera->DirH = WrapAngle(camera->DirH + (WrapAngle(AngleTo(target - player.Position) - camera->DirH) * part));
    }

    /// <summary>The camera's angle is measured from the side it stands on, so it is half a turn from where it looks.</summary>
    internal static float AngleTo(Vector3 direction) => WrapAngle(MathF.Atan2(direction.X, direction.Z) + MathF.PI);

    /// <summary>The game's angles grow to the left and upwards, the mouse position to the right and downwards.</summary>
    internal static (float Horizontal, float Vertical) Turn(Vector2 moved, Configuration config)
    {
        var turn = -moved * RadiansPerPixel * config.ActionModeSensitivity;
        return (config.ActionModeInvertX ? -turn.X : turn.X, config.ActionModeInvertY ? -turn.Y : turn.Y);
    }

    internal static float WrapAngle(float angle) => MathF.IEEERemainder(angle, MathF.Tau);

    private static void Zoom(float steps)
    {
        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->GetActiveCamera();
        if (camera == null) return;
        camera->Distance = Math.Clamp(camera->Distance - steps, camera->MinDistance, camera->MaxDistance);
    }

    private bool HasOpenWindow()
    {
        PausedByWindows = false;
        if (!on || !config.FreeMouseForWindows) return false;
        var open = OpenWindows.Find().Exists(name => !config.IgnoredWindows.Contains(name));
        if (!open) ignoreWindows = false;
        PausedByWindows = open && !ignoreWindows;
        return PausedByWindows;
    }

    private static bool IsBusy()
        => Service.Condition[ConditionFlag.BetweenAreas]
           || Service.Condition[ConditionFlag.BetweenAreas51]
           || Service.Condition[ConditionFlag.OccupiedInCutSceneEvent]
           || Service.Condition[ConditionFlag.WatchingCutscene]
           || Service.Condition[ConditionFlag.WatchingCutscene78]
           || Service.Condition[ConditionFlag.OccupiedInEvent]
           || Service.Condition[ConditionFlag.OccupiedInQuestEvent];

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ClientToScreen(nint window, ref Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetCursorPos(int x, int y);
}
