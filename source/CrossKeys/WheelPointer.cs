using System;
using System.Numerics;

namespace CrossKeys;

/// <summary>Follows the mouse while a wheel is open. The camera stands still meanwhile.</summary>
internal sealed class WheelPointer(ActionMode mode, Action<int>? scrolled = null)
{
    private const float DeadZone = 25;
    private const float Reach = 80;

    internal Vector2 Position { get; private set; }

    internal void Start()
    {
        Position = Vector2.Zero;
        mode.MouseTaker = Move;
        mode.ScrollTaker = scrolled ?? (_ => { });
    }

    internal void Stop()
    {
        mode.MouseTaker = null;
        mode.ScrollTaker = null;
    }

    /// <summary>Which part of a wheel a direction is in. The first part is at the top and they go clockwise.</summary>
    internal static int? Choice(Vector2 direction, int count)
    {
        if (count == 0 || direction.Length() < DeadZone) return null;
        var turn = (MathF.Atan2(direction.Y, direction.X) + (MathF.PI / 2)) / MathF.Tau;
        return (int)MathF.Round((turn + 1) * count) % count;
    }

    private void Move(Vector2 moved)
    {
        Position += moved;
        if (Position.Length() > Reach) Position = Vector2.Normalize(Position) * Reach;
    }
}
