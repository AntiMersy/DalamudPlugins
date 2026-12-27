using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;

namespace Shared;

/// <summary>The names are saved, so keep them.</summary>
public enum Corner
{
    TopRight,
    TopLeft,
    BottomRight,
    BottomLeft,
}

/// <summary>Draws game icons that are not always square. Status effects are taller than wide.</summary>
internal static class IconArt
{
    /// <summary>Draws an icon as large as fits, in its own shape.</summary>
    /// <param name="trim">How much of a square icon's edge to leave out, as a part of its size.</param>
    internal static void Draw(ITextureProvider textures, ImDrawListPtr drawList, uint icon, Vector2 min, Vector2 max, uint tint, float trim = 0)
    {
        if (Find(textures, icon) is not { } texture) return;
        if (texture.Width != texture.Height)
        {
            trim = 0;
            (min, max) = Fit(texture.Size, min, max);
        }

        drawList.AddImage(texture.Handle, min, max, new Vector2(trim), new Vector2(1 - trim), tint);
    }

    /// <summary>Draws a small icon in a corner of a slot.</summary>
    internal static void DrawInCorner(ITextureProvider textures, ImDrawListPtr drawList, uint icon, Vector2 min, Vector2 max, Corner corner, float size, float opacity = 1)
    {
        if (Find(textures, icon) is not { } texture) return;
        var height = (max.Y - min.Y) * size;
        var part = new Vector2(texture.Height == 0 ? height : height * Math.Min(1, (float)texture.Width / texture.Height), height);
        var left = corner is Corner.TopLeft or Corner.BottomLeft;
        var top = corner is Corner.TopLeft or Corner.TopRight;
        var from = new Vector2(left ? min.X : max.X - part.X, top ? min.Y : max.Y - part.Y);
        drawList.AddImage(texture.Handle, from, from + part, Vector2.Zero, Vector2.One, Theme.Paint(Theme.White, opacity));
    }

    /// <summary>Null for an icon the game has no picture for. Its own lists name some of those.</summary>
    private static IDalamudTextureWrap? Find(ITextureProvider textures, uint icon)
        => icon != 0 && textures.TryGetFromGameIcon(new GameIconLookup(icon), out var texture) ? texture.GetWrapOrEmpty() : null;

    /// <summary>The largest area with this shape in the middle of another one.</summary>
    internal static (Vector2 Min, Vector2 Max) Fit(Vector2 shape, Vector2 min, Vector2 max)
    {
        if (shape.X <= 0 || shape.Y <= 0) return (min, max);
        var room = max - min;
        var size = shape * Math.Min(room.X / shape.X, room.Y / shape.Y);
        var from = min + ((room - size) / 2);
        return (from, from + size);
    }
}
