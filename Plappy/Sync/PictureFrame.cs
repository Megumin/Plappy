using System.Numerics;

namespace Plappy.Sync;

/// <summary>The square of the screen a preview picture is cut from. No game access: the offline tests compile this file.</summary>
internal static class PictureFrame
{
    // Room around the joints, as a part of the square's side; at least Air of it has to be left where the screen's edge cuts the square.
    private const float Margin = .08f, Air = .04f, Least = 48;

    /// <summary>
    /// The square around everybody's joints, which lie between min and max on a screen of this size: its corner and side in pixels. Null when
    /// they aren't all in one: someone is off the screen or at its very edge, or they stand wider apart than the screen is high.
    /// </summary>
    public static (Vector2 Corner, float Side)? Around(Vector2 min, Vector2 max, Vector2 size)
    {
        if (min.X > max.X || min.Y > max.Y)
            return null;
        var side = Math.Min(Math.Max(max.X - min.X, max.Y - min.Y) / (1 - 2 * Margin), Math.Min(size.X, size.Y));
        if (side < Least)
            return null;
        var corner = (min + max) / 2 - new Vector2(side / 2);
        corner = new Vector2(Math.Clamp(corner.X, 0, size.X - side), Math.Clamp(corner.Y, 0, size.Y - side));
        var (from, to) = (corner + new Vector2(side * Air), corner + new Vector2(side * (1 - Air)));
        return min.X < from.X || min.Y < from.Y || max.X > to.X || max.Y > to.Y ? null : (corner, side);
    }
}
