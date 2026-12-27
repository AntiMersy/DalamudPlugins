using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>Draws the crosshair, the lock marker, what can be interacted with and the darkened screen edges.</summary>
internal sealed class Crosshair(Configuration config, ActionMode mode, Aim aim, TabnadoLink tabnado, AssistPanel panel)
{
    /// <summary>How far the crosshair closes in on an enemy.</summary>
    private const float Closed = 0.72f;

    private const float CloseSpeed = 12;
    private static readonly Vector2[] Sides = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    private static readonly Vector2[] Corners = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];

    private const float KickSize = 0.35f;
    private static readonly TimeSpan KickTime = TimeSpan.FromMilliseconds(180);

    private float reach = 1;

    internal void Draw()
    {
        var viewport = ImGuiHelpers.MainViewport;
        var drawList = ImGui.GetBackgroundDrawList(viewport);
        if (config.DarkEdges && WantsEdges()) DrawEdges(drawList, viewport.Pos, viewport.Size);
        if (!mode.Active) return;

        var scale = ImGuiHelpers.GlobalScale;
        if (aim.Locked is { } locked) DrawLockMarker(drawList, locked.Position, scale, Theme.Gold);
        if (aim.LockedAlly is { } ally) DrawLockMarker(drawList, ally.Position, scale, Theme.Ally);

        var center = viewport.Pos + tabnado.AimPoint;
        var size = config.CrosshairSize * scale;
        if (config.ActionModeDot) DrawCrosshair(drawList, center, size);
        if (config.ActionModeDot && config.ShowCastRing && Service.Objects.LocalPlayer is { IsCasting: true, TotalCastTime: > 0 } player)
            DrawCastBar(drawList, center, size, player.CurrentCastTime / player.TotalCastTime);

        panel.Draw(drawList, center);
        if (config.ShowInteractName && (aim.Interactable ?? aim.PlayerWithMenu) is { } thing)
        {
            var name = thing.Name.TextValue;
            var hold = aim.Interactable == null ? "Hold " : string.Empty;
            var text = config.CombatKeys.TryGetValue(CombatKey.Interact, out var bind) ? $"[{hold}{bind.ShortName}] {name}" : name;
            var width = ImGui.CalcTextSize(text).X;
            SlotOverlay.DrawText(drawList, center + new Vector2(-width / 2, (size * 1.4f) + (20 * scale)), ImGui.GetFontSize(), Theme.Paint(Theme.PaleGold), text);
        }
    }

    private void DrawCrosshair(ImDrawListPtr drawList, Vector2 center, float size)
    {
        var aimed = Situations.Is(Situation.Mounted, mode) ? Aimed.Mounted
            : aim.Locked != null || aim.LockedAlly != null ? Aimed.Locked
            : aim.Enemy != null ? Aimed.Enemy
            : aim.Interactable != null ? Aimed.Interactable
            : aim.Ally != null ? Aimed.Ally : Aimed.Nobody;
        reach = Approach(reach, aimed);
        var kick = config.CrosshairKick ? Kick(DateTime.UtcNow - aim.LastUse) : 0;
        var look = config.LookFor(aimed);
        var shape = aimed != Aimed.Locked && Situations.Any(config.ShapeWhile, mode) ? config.SituationShape : look.Shape;
        Paint(drawList, center, size, shape, look.Color, reach + kick, config.CrosshairOpacity);
    }

    private bool WantsEdges()
    {
        if (config.EdgesWhile.Count == 0) return mode.Active;
        return config.EdgesNeedAll ? config.EdgesWhile.TrueForAll(s => Situations.Is(s, mode)) : Situations.Any(config.EdgesWhile, mode);
    }

    /// <summary>How much wider the crosshair is shortly after using a skill.</summary>
    internal static float Kick(TimeSpan since)
        => since < KickTime ? KickSize * (1 - (float)(since / KickTime)) : 0;

    /// <summary>Moves the size of the crosshair a little towards what fits <paramref name="aimed"/>.</summary>
    internal static float Approach(float reach, Aimed aimed)
    {
        var goal = aimed == Aimed.Enemy ? Closed : 1;
        return reach + ((goal - reach) * Math.Min(1, ImGui.GetIO().DeltaTime * CloseSpeed));
    }

    /// <param name="rgb">Red, green, blue.</param>
    internal static void Paint(ImDrawListPtr drawList, Vector2 center, float size, CrosshairShape shape, uint rgb, float reach, float opacity)
    {
        if (shape == CrosshairShape.Hidden) return;
        var color = Theme.Paint(Theme.Rgb(rgb), opacity);
        var shade = Theme.Paint(Theme.Black, 0.6f * opacity);
        var middle = Math.Clamp(size * 0.15f, 3, 6);
        Ui.Diamond(drawList, center, middle + 2, shade);
        Ui.Diamond(drawList, center, middle, color);

        PaintShape(drawList, center, size * reach, shape, shade, 4);
        PaintShape(drawList, center, size * reach, shape, color, 2);
    }

    private static void PaintShape(ImDrawListPtr drawList, Vector2 center, float radius, CrosshairShape shape, uint color, float thickness)
    {
        switch (shape)
        {
            case CrosshairShape.Diamond:
                drawList.AddQuad(
                    center + (Sides[0] * radius), center + (Sides[1] * radius),
                    center + (Sides[2] * radius), center + (Sides[3] * radius), color, thickness);
                PaintSpokes(drawList, center, radius * 0.84f, radius * 1.36f, color, thickness);
                break;
            case CrosshairShape.Circle:
                drawList.AddCircle(center, radius, color, 64, thickness);
                PaintSpokes(drawList, center, radius * 0.8f, radius * 1.2f, color, thickness);
                break;
            case CrosshairShape.Cross:
                PaintSpokes(drawList, center, radius * 0.45f, radius * 1.15f, color, thickness);
                break;
            case CrosshairShape.Brackets:
                foreach (var corner in Corners)
                {
                    var at = center + (corner * radius);
                    drawList.PathLineTo(at - new Vector2(corner.X * radius * 0.5f, 0));
                    drawList.PathLineTo(at);
                    drawList.PathLineTo(at - new Vector2(0, corner.Y * radius * 0.5f));
                    drawList.PathStroke(color, ImDrawFlags.None, thickness);
                }

                break;
            case CrosshairShape.Triangle:
                drawList.AddTriangle(
                    center + (new Vector2(0, 1.1f) * radius), center + (new Vector2(-1, -0.7f) * radius),
                    center + (new Vector2(1, -0.7f) * radius), color, thickness);
                break;
        }
    }

    private static void PaintSpokes(ImDrawListPtr drawList, Vector2 center, float from, float to, uint color, float thickness)
    {
        foreach (var side in Sides) drawList.AddLine(center + (side * from), center + (side * to), color, thickness);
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

    private static void DrawLockMarker(ImDrawListPtr drawList, Vector3 position, float scale, uint color)
    {
        if (!Service.GameGui.WorldToScreen(position, out var feet, out var inView) || !inView) return;
        Span<Vector2> corners = [new(0, -12), new(12, 0), new(0, 12), new(-12, 0)];
        for (var i = 0; i < corners.Length; i++)
        {
            var from = feet + (corners[i] * scale);
            var to = feet + (corners[(i + 1) % corners.Length] * scale);
            drawList.AddLine(from, to, Theme.Paint(Theme.Black, 0.6f), 5);
            drawList.AddLine(from, to, Theme.Paint(color), 2.5f);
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
