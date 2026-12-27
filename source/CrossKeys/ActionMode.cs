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
internal sealed unsafe partial class ActionMode(Configuration config)
{
    private const uint StandardMovement = 0;
    private const uint LegacyMovement = 1;
    private const float RadiansPerPixel = 0.0025f;
    private static readonly TimeSpan TapTime = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan DrawTimeout = TimeSpan.FromMilliseconds(500);

    private bool on;
    private bool keyWasDown;
    private bool tapPossible;
    private DateTime tapStart;
    private DateTime lastDraw;
    private bool centered;
    private bool capturing;
    private bool failed;

    /// <summary>True while the mouse belongs to this mode. It pauses for chat, menus, cutscenes and other windows.</summary>
    internal bool Active { get; private set; }

    /// <summary>Follows the mode's own key. A tap only counts when nothing else was pressed with it.</summary>
    internal void UpdateKey(bool keyDown, bool otherPressed, bool listening)
    {
        if (!config.ActionModeEnabled || !config.Enabled || failed)
        {
            SetOn(false);
            return;
        }

        if (config.ActionModeHold)
        {
            SetOn(keyDown && listening);
        }
        else
        {
            if (keyDown && !keyWasDown)
            {
                tapPossible = listening;
                tapStart = DateTime.UtcNow;
            }

            if (otherPressed || !listening) tapPossible = false;
            if (!keyDown && keyWasDown && tapPossible && DateTime.UtcNow - tapStart < TapTime) SetOn(!on);
        }

        keyWasDown = keyDown;
    }

    /// <summary>Turns the camera by how far the mouse moved. Runs before the game's own frame.</summary>
    internal void UpdateCamera(bool allowed)
    {
        if (!Service.ClientState.IsLoggedIn) SetOn(false);

        // While plugin windows are not drawn, for example with the game's interface hidden, the mouse can't be held.
        var drawing = DateTime.UtcNow - lastDraw < DrawTimeout;
        Active = on && allowed && drawing && !IsBusy();
        if (!Active)
        {
            centered = false;
            Release();
            return;
        }

        try
        {
            TurnCamera();
        }
        catch (Exception ex)
        {
            failed = true;
            Active = false;
            SetOn(false);
            Service.Log.Error(ex, "Action combat mode stopped working and was turned off until the plugin reloads.");
        }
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
        if (io.MouseWheel != 0) Zoom(io.MouseWheel);

        if (!config.ActionModeDot) return;
        var center = ImGuiHelpers.MainViewport.Pos + (ImGuiHelpers.MainViewport.Size / 2);
        var drawList = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
        drawList.AddCircleFilled(center, 4, 0xA0000000);
        drawList.AddCircleFilled(center, 2.5f, 0xFFFFFFFF);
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
        var center = new Point { X = rect.Right / 2, Y = rect.Bottom / 2 };
        if (!ClientToScreen(window, ref center) || !GetCursorPos(out var cursor)) return;

        var moved = new Vector2(cursor.X - center.X, cursor.Y - center.Y);
        if (centered && moved == Vector2.Zero) return;
        SetCursorPos(center.X, center.Y);
        if (!centered)
        {
            // The first frame only brings the cursor to the middle.
            centered = true;
            return;
        }

        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->GetActiveCamera();
        if (camera == null) return;

        var (horizontal, vertical) = Turn(moved, config);
        camera->DirH = WrapAngle(camera->DirH + horizontal);
        camera->DirV = Math.Clamp(camera->DirV + vertical, camera->DirVMin, camera->DirVMax);
    }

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
