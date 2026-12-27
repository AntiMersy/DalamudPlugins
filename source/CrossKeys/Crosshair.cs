using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the crosshair, the lock marker, what can be interacted with and the darkened screen edges.</summary>
internal sealed class Crosshair(Configuration config, ActionMode mode, Aim aim, TabnadoLink tabnado)
{
    private const uint Black = 0xA0000000;
    private const uint Neutral = 0xE0FFFFFF;
    private const uint Hostile = 0xFF4040FF;
    private const uint Interact = 0xFF60E0FF;
    private const uint LockColor = 0xFF30A0FF;
    private const uint CastColor = 0xFFFFD080;

    internal void Draw()
    {
        if (!mode.Active) return;
        var viewport = ImGuiHelpers.MainViewport;
        var drawList = ImGui.GetBackgroundDrawList(viewport);
        if (config.DarkEdges) DrawEdges(drawList, viewport.Pos, viewport.Size);

        var scale = ImGuiHelpers.GlobalScale;
        if (aim.Locked is { } locked) DrawLockMarker(drawList, locked.Position, scale);

        var center = viewport.Pos + tabnado.AimPoint;
        var size = config.CrosshairSize * scale;
        if (config.ActionModeDot) DrawCrosshair(drawList, center, size);

        if (config.ShowInteractName && aim.Interactable is { } thing)
        {
            var name = thing.Name.TextValue;
            var text = config.CombatKeys.TryGetValue(CombatKey.Interact, out var bind) ? $"[{bind.ShortName}] {name}" : name;
            var width = ImGui.CalcTextSize(text).X;
            SlotOverlay.DrawText(drawList, center + new Vector2(-width / 2, size + (14 * scale)), ImGui.GetFontSize(), Interact, text);
        }
    }

    private void DrawCrosshair(ImDrawListPtr drawList, Vector2 center, float size)
    {
        var locked = aim.Locked != null;
        var color = locked ? LockColor : aim.Enemy != null ? Hostile : aim.Interactable != null ? Interact : Neutral;
        drawList.AddCircleFilled(center, 4, Black);
        drawList.AddCircleFilled(center, 2.5f, color);

        // A locked crosshair stays a plain dot, because where it points no longer chooses the target.
        if (!locked)
        {
            // The ring closes in on an enemy.
            var radius = aim.Enemy != null ? size * 0.7f : size;
            for (var i = 0; i < 4; i++)
            {
                var middle = (MathF.PI / 4) + (i * MathF.PI / 2);
                DrawArc(drawList, center, radius, middle - 0.5f, middle + 0.5f, Black, 4);
                DrawArc(drawList, center, radius, middle - 0.5f, middle + 0.5f, color, 2);
            }
        }

        if (config.ShowCastRing && Service.Objects.LocalPlayer is { IsCasting: true, TotalCastTime: > 0 } player)
        {
            var done = Math.Clamp(player.CurrentCastTime / player.TotalCastTime, 0.01f, 1);
            var start = -MathF.PI / 2;
            DrawArc(drawList, center, size * 1.3f, start, start + (done * MathF.Tau), CastColor, 3);
        }
    }

    private static void DrawArc(ImDrawListPtr drawList, Vector2 center, float radius, float from, float to, uint color, float thickness)
    {
        drawList.PathArcTo(center, radius, from, to, 48);
        drawList.PathStroke(color, ImDrawFlags.None, thickness);
    }

    private static void DrawLockMarker(ImDrawListPtr drawList, Vector3 position, float scale)
    {
        if (!Service.GameGui.WorldToScreen(position, out var feet, out var inView) || !inView) return;
        Span<Vector2> corners = [new(0, -12), new(12, 0), new(0, 12), new(-12, 0)];
        for (var i = 0; i < corners.Length; i++)
        {
            var from = feet + (corners[i] * scale);
            var to = feet + (corners[(i + 1) % corners.Length] * scale);
            drawList.AddLine(from, to, Black, 5);
            drawList.AddLine(from, to, LockColor, 2.5f);
        }
    }

    private static void DrawEdges(ImDrawListPtr drawList, Vector2 pos, Vector2 size)
    {
        const uint dark = 0x90000000;
        var end = pos + size;
        var width = size.Y * 0.18f;
        drawList.AddRectFilledMultiColor(pos, new Vector2(end.X, pos.Y + width), dark, dark, 0, 0);
        drawList.AddRectFilledMultiColor(new Vector2(pos.X, end.Y - width), end, 0, 0, dark, dark);
        drawList.AddRectFilledMultiColor(pos, new Vector2(pos.X + width, end.Y), dark, 0, 0, dark);
        drawList.AddRectFilledMultiColor(new Vector2(end.X - width, pos.Y), end, 0, dark, dark, 0);
    }
}
