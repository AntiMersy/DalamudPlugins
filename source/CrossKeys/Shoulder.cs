using System;
using System.Numerics;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using GameCamera = FFXIVClientStructs.FFXIV.Client.Game.Camera;

namespace CrossKeys;

/// <summary>Moves the camera to the side of the character, so the character does not cover what is aimed at.</summary>
internal sealed unsafe class Shoulder(Configuration config, ActionMode mode) : IDisposable
{
    private const float Speed = 8;
    private const int LookAtSlot = 15;
    private const int PositionSlot = 16;
    private const int ThirdPerson = 1;

    private Hook<GetPositionDelegate>? hook;
    private float shown;
    private bool failed;

    private delegate void GetPositionDelegate(GameCamera* camera, nint target, Vector3* position, byte swapPerson);

    /// <summary>Call every frame. The game is only changed once an offset is set.</summary>
    internal void Update()
    {
        if (failed) return;
        var goal = config.ShoulderAlways || mode.Active ? config.ShoulderOffset : 0;
        var part = 1 - MathF.Exp(-Speed * (float)Service.Framework.UpdateDelta.TotalSeconds);
        shown = MathF.Abs(goal - shown) < 0.002f ? goal : shown + ((goal - shown) * part);
        if (shown == 0 || hook != null) return;

        var manager = CameraManager.Instance();
        var camera = manager == null ? null : manager->Camera;
        if (camera == null) return;

        var functions = *(nint**)camera;
        if (!IsLookAt(functions[LookAtSlot]))
        {
            failed = true;
            Service.Log.Error("The camera changed in a game update, so the shoulder offset is off.");
            return;
        }

        hook = Service.Hooks.HookFromAddress<GetPositionDelegate>(functions[PositionSlot], GetPosition);
        hook.Enable();
    }

    public void Dispose() => hook?.Dispose();

    /// <summary>
    /// The function to change has no name to find it by, only its place in the camera's table. Its neighbour starts with
    /// known code, so a table that was rearranged by a game update is noticed.
    /// Dalamud's copy of the game code is read, because other camera plugins change the first bytes of the real one.
    /// </summary>
    private static bool IsLookAt(nint function)
    {
        var scanner = Service.Scanner;
        var offset = function - scanner.Module.BaseAddress;
        if (offset < scanner.TextSectionOffset || offset > scanner.TextSectionOffset + scanner.TextSectionSize - 16) return false;
        ReadOnlySpan<byte> start = [0x40, 0x53, 0x48, 0x83, 0xEC, 0x30, 0x44, 0x8B, 0x89];
        return new ReadOnlySpan<byte>((byte*)scanner.SearchBase + offset, start.Length).SequenceEqual(start);
    }

    private void GetPosition(GameCamera* camera, nint target, Vector3* position, byte swapPerson)
    {
        hook!.Original(camera, target, position, swapPerson);
        if (shown == 0 || (int)camera->ZoomMode != ThirdPerson) return;
        var angle = camera->DirH - (MathF.PI / 2);
        position->X -= shown * MathF.Sin(angle);
        position->Z -= shown * MathF.Cos(angle);
    }
}
