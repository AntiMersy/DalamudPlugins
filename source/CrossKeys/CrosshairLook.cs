using System.Collections.Generic;

namespace CrossKeys;

/// <summary>What the crosshair is on, which decides how it looks. The names are saved, so keep them.</summary>
public enum Aimed
{
    Nobody,
    Enemy,
    Interactable,
    Ally,
    Locked,
    Mounted,
}

/// <summary>The names are saved, so keep them.</summary>
public enum CrosshairShape
{
    Diamond,
    Circle,
    Cross,
    Brackets,
    Triangle,
    Dot,
    Hidden,
}

/// <summary>How the crosshair looks on one kind of thing. The colour is red, green, blue.</summary>
public sealed class CrosshairLook
{
    public CrosshairShape Shape { get; set; }
    public uint Color { get; set; }

    internal static CrosshairLook Default(Aimed aimed) => aimed switch
    {
        Aimed.Enemy => new() { Color = 0xE0564A },
        Aimed.Interactable => new() { Color = 0xD2AE6D },
        Aimed.Ally => new() { Color = 0x7FD6A2 },
        Aimed.Locked => new() { Shape = CrosshairShape.Dot, Color = 0xD2AE6D },
        _ => new() { Color = 0xEFE8DB },
    };
}
