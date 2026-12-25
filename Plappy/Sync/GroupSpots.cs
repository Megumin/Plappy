using Plappy.Library;

namespace Plappy.Sync;

/// <summary>
/// The spots of a group in GPose, by role and all in the animation's own frame, so they fit whoever is the anchor. No game access: the offline
/// tests compile this file.
/// </summary>
internal static class GroupSpots
{
    /// <summary>Where each role stands: the place kept for it, else what the animation says.</summary>
    public static Placement[] Of(PairAnimation animation, IReadOnlyDictionary<int, Placement>? kept) =>
        [.. animation.Roles.Select((role, i) => kept != null && kept.TryGetValue(i, out var place) ? place : Placement.Of(role))];

    /// <summary>
    /// The places to keep for the others, who stand on theirs from the anchor's. <paramref name="anchor"/> is the spot the anchor's role had as
    /// it began: they themselves have moved nowhere from it, they took the group along.
    /// </summary>
    public static Dictionary<int, Placement> Kept(Placement anchor, IEnumerable<(int Role, Placement Place)> others) => others.ToDictionary(other => other.Role, other => other.Place.On(anchor));
}
