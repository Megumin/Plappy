using System.Numerics;

namespace Plappy.Sync;

/// <summary>Where someone is drawn, and the way they face (radians).</summary>
internal readonly record struct Standing(Vector3 At, float Yaw)
{
    private const float Move = .002f, Turn = .002f;

    /// <summary>Whether the two are farther apart than anyone sees.</summary>
    public bool Off(Standing other) => Vector3.Distance(At, other.At) > Move || Math.Abs(LineUp.Wrap(Yaw - other.Yaw)) > Turn;
}

/// <summary>
/// One of a group in GPose, who stands on a spot from the anchor's: the spot to keep, where they are now as far as Plappy knows, and whether
/// they still have to be put there. No game access: the offline tests compile this file.
/// </summary>
internal readonly record struct GroupPlace(Placement Place, Standing Written, bool Moves)
{
    /// <summary>
    /// Where someone belongs. Moved from where they were last put (<paramref name="written"/>, null before the first time) while the anchor stood
    /// still, it was the user with a posing plugin: that is their spot from now on. Otherwise they go where theirs is, also after the anchor
    /// moved, which takes the group along. <paramref name="lifted"/> is the draw offset in <paramref name="here"/>: Simple Heels puts it back on
    /// after every move, so it is taken off again and is no move of the user's.
    /// </summary>
    public static GroupPlace Next(Standing anchor, bool anchorMoved, Standing here, Vector3 lifted, Standing? written, Placement place)
    {
        var stands = here with { At = here.At - lifted };
        if (!anchorMoved && written is { } last && stands.Off(last))
            return new GroupPlace(Placement.Between(anchor.At, anchor.Yaw, stands.At, stands.Yaw), stands, false);
        var (at, yaw) = LineUp.Spot(anchor.At, anchor.Yaw, place);
        var spot = new Standing(at, yaw);
        return here.Off(spot) ? new GroupPlace(place, spot, true) : new GroupPlace(place, written ?? stands, false);
    }
}
