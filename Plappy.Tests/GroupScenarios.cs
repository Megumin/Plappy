using System.Numerics;
using Plappy.Library;
using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

internal static class GroupScenarios
{
    private const float Quarter = MathF.PI / 2;
    // Half a metre in front of the anchor, turned to them.
    private static readonly Placement Facing = new(0, 0, .5f, 180);
    private static readonly Standing Anchor = new(new Vector3(10, 2, -3), Quarter);

    private static Standing Spot(Standing anchor, Placement place)
    {
        var (at, yaw) = LineUp.Spot(anchor.At, anchor.Yaw, place);
        return new Standing(at, yaw);
    }

    private static Standing Shifted(Standing from, Vector3 by, float turn = 0) => new(from.At + by, from.Yaw + turn);

    private static void Same(Standing expected, Standing actual, string name) => Check(!expected.Off(actual), $"{name}: expected {expected}, got {actual}");

    private static GroupPlace Next(Standing anchor, bool anchorMoved, Standing here, Standing? written, Placement place) => GroupPlace.Next(anchor, anchorMoved, here, default, written, place);

    public static void Placed()
    {
        var spot = Spot(Anchor, Facing);
        var first = Next(Anchor, false, new Standing(new Vector3(9, 2, 4), 1), null, Facing);
        Check(first.Moves && first.Place == Facing, "at first everyone is put on their spot, wherever they stood");
        Same(spot, first.Written, "the spot is what was written");

        var still = Next(Anchor, false, spot, spot, Facing);
        Check(!still.Moves && still.Place == Facing && still.Written == spot, "then nothing is written while they stand there");
        var there = Next(Anchor, false, spot, null, Facing);
        Check(!there.Moves && there.Written == spot, "someone who stood there already isn't moved");

        Check(!Next(Anchor, false, Shifted(spot, new Vector3(.0015f, 0, 0), .0015f), spot, Facing).Moves, "a hair off is on it");
        Check(!Next(Anchor, false, Shifted(spot, default, MathF.Tau), spot, Facing).Moves, "a whole turn is none");
    }

    public static void ByHand()
    {
        var spot = Spot(Anchor, Facing);
        var here = Shifted(spot, new Vector3(.3f, .1f, -.2f), .5f);
        var moved = Next(Anchor, false, here, spot, Facing);
        Check(!moved.Moves && moved.Written == here, "moved with a posing plugin, they stay there");
        Same(here, Spot(Anchor, moved.Place), "and that is their spot from now on");
        var after = Next(Anchor, false, here, moved.Written, moved.Place);
        Check(!after.Moves && after.Place == moved.Place, "the next frame leaves them alone");

        Check(Next(Anchor, false, Shifted(spot, new Vector3(0, .003f, 0)), spot, Facing).Place != Facing, "3 mm count");
        Check(Next(Anchor, false, Shifted(spot, default, .003f), spot, Facing).Place != Facing, "a turn on the spot counts");
    }

    public static void WithTheAnchor()
    {
        var spot = Spot(Anchor, Facing);
        var anchor = Shifted(Anchor, new Vector3(1, 0, 2), -Quarter);
        var along = Next(anchor, true, spot, spot, Facing);
        Check(along.Moves && along.Place == Facing, "the anchor takes the others along");
        Same(Spot(anchor, Facing), along.Written, "to the same spot from them");

        // Also from a spot the user gave them.
        var here = Shifted(spot, new Vector3(.4f, 0, 0), 1);
        var own = Next(Anchor, false, here, spot, Facing);
        var taken = Next(anchor, true, here, own.Written, own.Place);
        Check(taken.Moves && taken.Place == own.Place, "with the spot they were moved to");
        Same(Spot(anchor, own.Place), taken.Written, "from where the anchor is now");

        // Both dragged at once: whose doing it was can't be told, so the group stays together.
        var both = Next(anchor, true, here, spot, Facing);
        Check(both.Moves && both.Place == Facing, "moved in the same frame as the anchor, they go back to their spot");
    }

    /// <summary>Simple Heels puts its height back on after every move.</summary>
    public static void Lifted()
    {
        var spot = Spot(Anchor, Facing);
        var heels = new Vector3(0, .08f, 0);
        var (anchor, written, place) = (Anchor, (Standing?)spot, Facing);
        for (var time = 0; time < 5; time++)
        {
            var back = GroupPlace.Next(anchor, false, Shifted(written!.Value, heels), heels, written, place);
            Check(back.Moves && back.Place == Facing, "their heels coming back are no move of the user's, and are taken off again");
            Same(Spot(anchor, Facing), back.Written, "down to the same spot");
            var next = Shifted(anchor, new Vector3(.5f, 0, 0));
            var along = GroupPlace.Next(next, true, Shifted(back.Written, heels), heels, back.Written, back.Place);
            Check(along.Moves && along.Place == Facing, "nor as the anchor moves");
            (anchor, written, place) = (next, along.Written, along.Place);
        }

        var dragged = Shifted(spot, new Vector3(.3f, .1f, 0), .5f);
        var moved = GroupPlace.Next(Anchor, false, Shifted(dragged, heels), heels, spot, Facing);
        Check(!moved.Moves && moved.Written == Shifted(dragged, heels) with { At = Shifted(dragged, heels).At - heels }, "moved by hand with the heels on, they stay there");
        Same(dragged, Spot(Anchor, moved.Place), "and their spot is where they stand without them");
        var after = GroupPlace.Next(Anchor, false, Shifted(dragged, heels), heels, moved.Written, moved.Place);
        Check(after.Moves && after.Place == moved.Place, "then the heels go, and the spot stays");
        Same(dragged, after.Written, "where they were moved to");

        var first = GroupPlace.Next(Anchor, false, spot, heels, null, Facing);
        Check(!first.Moves && !GroupPlace.Next(Anchor, false, spot, heels, first.Written, first.Place).Moves && first.Place == Facing, "drawn on the spot with them from the start is no move either");
    }

    /// <summary>An anchor that goes slower than a move counts for: everyone still follows.</summary>
    public static void Slowly()
    {
        var (anchor, here) = (Anchor, Spot(Anchor, Facing));
        var (written, place) = ((Standing?)here, Facing);
        for (var frame = 0; frame < 200; frame++)
        {
            var next = Shifted(anchor, new Vector3(.001f, 0, 0));
            var group = Next(next, next.Off(anchor), here, written, place);
            (anchor, written, place) = (next, group.Written, group.Place);
            if (group.Moves)
                here = group.Written;
        }
        Check(place == Facing, "a slow anchor is no move of theirs");
        Same(Spot(anchor, Facing), here, "and they keep up");
    }

    // Three roles, the second turned round and nudged.
    private static readonly PairAnimation Three = new() { Roles = [new AnimRole { Up = .1f }, new AnimRole { Left = .05f, Forward = .2f, Turn = 180 }, new AnimRole { Forward = -1, Turn = 30 }] };

    /// <summary>Where everyone stands from the anchor as it begins.</summary>
    private static Placement[] Begun(int anchor, Dictionary<int, Placement> kept)
    {
        var spots = GroupSpots.Of(Three, kept);
        return [.. spots.Select(spot => spot.From(spots[anchor]))];
    }

    private static void Same(Placement expected, Placement actual, string name) => Same(Spot(Anchor, expected), Spot(Anchor, actual), name);

    /// <summary>Places saved in GPose are the same ones the next time, whoever is the anchor.</summary>
    public static void Kept()
    {
        Placement[] moved = [new(.3f, 0, .4f, 170), new(-.2f, .1f, .6f, -100), new(1, -.05f, -.7f, 45)];
        for (var anchor = 0; anchor < 3; anchor++)
            foreach (var before in new Dictionary<int, Placement>[] { [], new() { [anchor] = new(.5f, .2f, 1.5f, -70) } })
            {
                var name = $"role {anchor} as the anchor, {(before.Count == 0 ? "without" : "with")} a place of its own";
                var others = Enumerable.Range(0, 3).Where(role => role != anchor).ToList();
                var saved = GroupSpots.Kept(GroupSpots.Of(Three, before)[anchor], others.Select(role => (role, moved[role])));
                Check(saved.Count == 2 && !saved.ContainsKey(anchor), $"{name}: only the others' are saved");
                var after = new Dictionary<int, Placement>(before);
                foreach (var (role, place) in saved)
                    after[role] = place;
                var again = Begun(anchor, after);
                foreach (var role in others)
                    Same(moved[role], again[role], $"{name}: role {role} is back");

                // With someone else as the anchor the group looks the same.
                var other = Begun(others[0], after);
                Same(moved[others[1]].From(moved[others[0]]), other[others[1]], $"{name}: also from role {others[0]}");
                Same(default(Placement).From(moved[others[0]]), other[anchor], $"{name}: with the first anchor where they were");
            }
    }

    public static void NotKept()
    {
        for (var anchor = 0; anchor < 3; anchor++)
        {
            var none = Begun(anchor, []);
            for (var role = 0; role < 3; role++)
                Same(Placement.Of(Three.Roles[role]).From(Placement.Of(Three.Roles[anchor])), none[role], $"nothing saved: role {role} from {anchor} as the animation has it");
        }
        var place = new Placement(0, 0, 2, 0);
        var one = GroupSpots.Of(Three, new Dictionary<int, Placement> { [1] = place, [7] = place });
        Check(one.Length == 3 && one[1] == place && one[0] == Placement.Of(Three.Roles[0]) && one[2] == Placement.Of(Three.Roles[2]), "a role without a saved place stands as the animation has it");
        Check(GroupSpots.Of(Three, null).SequenceEqual(Three.Roles.Select(Placement.Of)), "and everyone without any");
    }
}
