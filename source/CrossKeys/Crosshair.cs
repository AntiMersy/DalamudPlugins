using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the crosshair, the lock marker, what can be interacted with and the darkened screen edges.</summary>
internal sealed class Crosshair(Configuration config, ActionMode mode, Aim aim, TabnadoLink tabnado)
{
    /// <summary>How far the crosshair closes in on an enemy.</summary>
    private const float Closed = 0.72f;

    private const float CloseSpeed = 12;

    private float reach = 1;

    /// <summary>What the crosshair is on, which decides its colour.</summary>
    internal enum Aimed
    {
        Nobody,
        Enemy,
        Interactable,
        Locked,
    }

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
        if (config.ActionModeDot && config.ShowCastRing && Service.Objects.LocalPlayer is { IsCasting: true, TotalCastTime: > 0 } player)
            DrawCastBar(drawList, center, size, player.CurrentCastTime / player.TotalCastTime);

        if (config.ShowInteractName && aim.Interactable is { } thing)
        {
            var name = thing.Name.TextValue;
            var text = config.CombatKeys.TryGetValue(CombatKey.Interact, out var bind) ? $"[{bind.ShortName}] {name}" : name;
            var width = ImGui.CalcTextSize(text).X;
            SlotOverlay.DrawText(drawList, center + new Vector2(-width / 2, (size * 1.4f) + (20 * scale)), ImGui.GetFontSize(), Theme.Paint(Theme.PaleGold), text);
        }
    }

    private void DrawCrosshair(ImDrawListPtr drawList, Vector2 center, float size)
    {
        var aimed = aim.Locked != null ? Aimed.Locked
            : aim.Enemy != null ? Aimed.Enemy
            : aim.Interactable != null ? Aimed.Interactable : Aimed.Nobody;
        reach = Approach(reach, aimed);
        Paint(drawList, center, size, aimed, reach);
    }

    /// <summary>Moves the size of the crosshair a little towards what fits <paramref name="aimed"/>.</summary>
    internal static float Approach(float reach, Aimed aimed)
    {
        var goal = aimed == Aimed.Enemy ? Closed : 1;
        return reach + ((goal - reach) * Math.Min(1, ImGui.GetIO().DeltaTime * CloseSpeed));
    }

    internal static void Paint(ImDrawListPtr drawList, Vector2 center, float size, Aimed aimed, float reach)
    {
        var color = Theme.Paint(aimed switch
        {
            Aimed.Enemy => Theme.Enemy,
            Aimed.Interactable or Aimed.Locked => Theme.Gold,
            _ => Theme.Text,
        });
        var shade = Theme.Paint(Theme.Black, 0.6f);
        var middle = Math.Clamp(size * 0.15f, 3, 6);
        Ui.Diamond(drawList, center, middle + 2, shade);
        Ui.Diamond(drawList, center, middle, color);

        // A locked crosshair stays a plain point, because where it points no longer chooses the target.
        if (aimed == Aimed.Locked) return;

        var radius = size * reach;
        PaintFrame(drawList, center, radius, shade, 4);
        PaintFrame(drawList, center, radius, color, 2);
    }

    /// <summary>Draws the diamond and the short lines through its corners.</summary>
    private static void PaintFrame(ImDrawListPtr drawList, Vector2 center, float radius, uint color, float thickness)
    {
        Span<Vector2> corners = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
        drawList.AddQuad(
            center + (corners[0] * radius), center + (corners[1] * radius),
            center + (corners[2] * radius), center + (corners[3] * radius), color, thickness);
        foreach (var corner in corners)
            drawList.AddLine(center + (corner * radius * 0.84f), center + (corner * radius * 1.36f), color, thickness);
    }

    internal static void DrawCastBar(ImDrawListPtr drawList, Vector2 center, float size, float done)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var width = Math.Max(size * 1.6f, 40 * scale);
        var min = center + new Vector2(-width / 2, (size * 1.36f) + (8 * scale));
        var max = min + new Vector2(width, 4 * scale);
        drawList.AddRectFilled(min - Vector2.One, max + Vector2.One, Theme.Paint(Theme.Black, 0.6f));
        drawList.AddRectFilled(min, max, Theme.Paint(Theme.Bronze));
        drawList.AddRectFilled(min, new Vector2(min.X + (width * Math.Clamp(done, 0, 1)), max.Y), Theme.Paint(Theme.Gold));
    }

    private static void DrawLockMarker(ImDrawListPtr drawList, Vector3 position, float scale)
    {
        if (!Service.GameGui.WorldToScreen(position, out var feet, out var inView) || !inView) return;
        Span<Vector2> corners = [new(0, -12), new(12, 0), new(0, 12), new(-12, 0)];
        for (var i = 0; i < corners.Length; i++)
        {
            var from = feet + (corners[i] * scale);
            var to = feet + (corners[(i + 1) % corners.Length] * scale);
            drawList.AddLine(from, to, Theme.Paint(Theme.Black, 0.6f), 5);
            drawList.AddLine(from, to, Theme.Paint(Theme.Gold), 2.5f);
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
