using System.Numerics;
using System.Text.RegularExpressions;
using Plappy.Sync;

namespace Plappy.Library;

/// <summary>
/// Finds the roles that face the wrong way. Most mods make everyone on one spot, facing one way; some make them facing each other, and then a
/// role has to be turned round. Where the bodies meet tells which: a shaft at a spot that is open to it only after a half turn. The pelvises alone
/// don't, since they hardly move when turned. In doubt a role stays as it was made: some are meant to face the same way.
/// A standing hug or kiss can also have both people made right over each other. Only then infer spacing from the reach of the two poses.
/// No game access: the offline tests compile this file.
/// </summary>
internal static partial class FacingGuess
{
    // Metres: it meets this near once turned, and as it was made not even this far off.
    private const float Meets = .06f, Apart = .09f;
    private const float Nearer = 3;
    private const int Samples = 24;
    // Degrees.
    private const float Toward = 45, Open = 65;

    /// <summary>
    /// The degrees each of <paramref name="actors"/> is to be turned by, 0 or 180. The first never is, nor one that is <paramref name="held"/>.
    /// Only their turns count, not where else they are put: that is the user's own nudge over what the mod has.
    /// </summary>
    public static float[] Find(IReadOnlyList<WireActor> actors, Func<int, bool> held)
    {
        var turns = new float[actors.Count];
        // A clip made for a body Plappy doesn't play on is nobody's here.
        if (actors.Count < 2 || actors.Any(actor => Race.Of(actor.Clip.Race) == null) || actors is [var a, var b] && a.SamePose(b))
            return turns;
        actors = [.. actors.Select(actor => actor with { Place = new Placement(0, 0, 0, actor.Place.Turn) })];
        var settled = actors.Where((_, role) => role == 0 || held(role)).ToList();
        var open = Enumerable.Range(1, actors.Count - 1).Where(role => !held(role)).ToList();
        // The surest first, each against those who already stand right: two who both have to turn would look right to each other.
        while (open.Count > 0)
        {
            var (role, actor, turn, _) = open.Select(each => Settle(each, actors[each], settled)).MinBy(each => each.Cost);
            turns[role] = turn;
            settled.Add(actor);
            open.Remove(role);
        }
        return turns;
    }

    [GeneratedRegex(@"\b(kiss\w*|hug\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Embrace();

    /// <summary>Automatic turns and, for an overlapping upright pair, the second role's horizontal shift. Neither moves the anchor.</summary>
    public static (float[] Turns, Vector2 Shift) Align(PairAnimation animation, IReadOnlyList<WireActor> actors)
    {
        var turns = Find(actors, animation.FacingHeld);
        if (actors is not [var a, var b] || turns[1] != 0 || animation.FacingHeld(1) || a.Place != default || b.Place != default ||
            a.Clip.Posed || b.Clip.Posed || Race.Of(a.Clip.Race) == null || Race.Of(b.Clip.Race) == null || a.SamePose(b) ||
            Math.Abs(a.Clip.Duration - b.Clip.Duration) > .0001f ||
            Embrace().Match(animation.Name) is not { Success: true } word || animation.Name.Contains("from behind", StringComparison.OrdinalIgnoreCase))
            return (turns, default);
        var kiss = word.Value.StartsWith("kiss", StringComparison.OrdinalIgnoreCase);
        // After a half turn, B's point (x,z) is at (-x,-z), so their two points meet when B moves by their sum.
        // A kiss meets at the lips. In a hug, split the reach between each person's upper spine and the other's arms.
        var shifts = new List<Vector2>();
        for (var i = 0; i < Samples; i++)
        {
            var time = a.Clip.Duration * i / Samples;
            Vector3 Joint(WireActor actor, int joint) => actor.Clip.At(joint, time + actor.Lead);
            Vector3 Reach(WireActor actor) => kiss ? actor.At(Mark.Mouth, time)
                : Joint(actor, 3) * .5f + (actor.At(Mark.LeftHand, time) + actor.At(Mark.RightHand, time)) * .25f;
            var (hip, other) = (Joint(a, 0), Joint(b, 0));
            if (hip.Y < .7f || other.Y < .7f || Vector3.Distance(hip, other) > Meets || Vector3.Distance(Joint(a, 3), Joint(b, 3)) > Meets ||
                Joint(a, WireClip.Head).Y - hip.Y < .35f || Joint(b, WireClip.Head).Y - other.Y < .35f)
                continue;
            var (one, two) = (Reach(a), Reach(b));
            if (one.Z - hip.Z > .05f && two.Z - other.Z > .05f && (!kiss || Math.Abs(one.Y - two.Y) < Meets))
                shifts.Add(new Vector2(one.X + two.X, one.Z + two.Z));
        }
        if (shifts.Count < Samples * 3 / 4)
            return (turns, default);
        float Middle(Func<Vector2, float> axis) => shifts.Select(axis).Order().ElementAt(shifts.Count / 2);
        var shift = new Vector2(Middle(point => point.X), Middle(point => point.Y));
        if (shift.Length() is < .15f or > .6f || shifts.Count(point => Vector2.Distance(point, shift) < Meets) < Samples * 3 / 4)
            return (turns, default);
        turns[1] = 180;
        return (turns, shift);
    }

    /// <summary>Applies just the automatic adjustments to a copy for playing. The library's own stays as it is.</summary>
    public static PairAnimation Put(PairAnimation animation, IReadOnlyList<float> turns, Vector2 shift = default)
    {
        var placed = animation.Clone();
        foreach (var (role, turn) in placed.Roles.Zip(turns))
            role.Turn += turn;
        if (placed.Roles is [_, var second])
        {
            second.Left += shift.X;
            second.Forward += shift.Y;
        }
        return placed;
    }

    private static (int Role, WireActor Actor, float Turn, float Cost) Settle(int role, WireActor made, List<WireActor> settled)
    {
        var turned = made with { Place = made.Place with { Turn = made.Place.Turn + 180 } };
        var (asMade, after) = (Contact(made, settled), Contact(turned, settled));
        return after.Reaches && asMade.Joined > Apart && asMade.Near > Nearer * after.Joined && !settled.Exists(Overlaps)
            ? (role, turned, 180, after.Joined) : (role, made, 0, asMade.Joined);

        // Turning towards one partner can put the whole torso inside a different partner for most of the loop.
        // A hand, the heads or the hips alone coming together is fine.
        bool Overlaps(WireActor other)
        {
            var together = 0;
            for (var i = 0; i < Samples; i++)
            {
                var time = made.Clip.Duration * i / Samples;
                Vector3 Joint(WireActor actor, int joint) => actor.Place.Put(actor.Clip.At(joint, time + actor.Lead));
                bool Close(WireActor actor, int joint) => Vector3.DistanceSquared(Joint(actor, joint), Joint(other, joint)) < .15f * .15f;
                bool Inside(WireActor actor) => Close(actor, 0) && Close(actor, 3) && Close(actor, WireClip.Head);
                if (Inside(turned) && !Inside(made))
                    together++;
            }
            return together >= Samples * 3 / 4;
        }
    }

    /// <summary>
    /// How near a shaft and a spot for it come between someone and any of the others, whoever gives: whichever way they point, and only when they
    /// point at each other.
    /// </summary>
    private static (float Near, float Joined, bool Reaches) Contact(WireActor actor, List<WireActor> others)
    {
        var (near, joined) = (float.MaxValue, float.MaxValue);
        var reaches = false;
        foreach (var other in others)
        {
            Between(actor, other);
            Between(other, actor);
        }
        return (near, joined, reaches);

        void Between(WireActor giver, WireActor receiver)
        {
            // Someone whose shaft isn't posed doesn't give to someone whose is.
            if (!giver.Clip.Posed && receiver.Clip.Posed)
                return;
            var pair = new DpsGuess.Pair(giver, receiver);
            foreach (var (opening, outOf) in new[] { (Mark.Pussy, Mark.PussyOut), (Mark.Butthole, Mark.ButtholeOut) })
            {
                var posture = pair.Posture(opening, outOf);
                Add(pair.Shaft(opening).Off, posture.Line <= Toward && posture.Way <= Open);
            }
            if (giver.Clip.Posed)
                Add(pair.Shaft(Mark.Mouth).Off, true);
            else
                Add(pair.Crotch(Mark.Mouth), true, DpsGuess.OnCrotch);
        }

        void Add(float off, bool facing, float reach = Meets)
        {
            near = Math.Min(near, off);
            if (facing)
            {
                joined = Math.Min(joined, off);
                reaches |= off < reach;
            }
        }
    }
}
