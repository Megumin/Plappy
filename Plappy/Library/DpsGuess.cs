using System.Numerics;
using System.Text.RegularExpressions;
using Plappy.Sync;

namespace Plappy.Library;

/// <summary>
/// Picks the DPS that goes with an animation from how the bodies are to each other over the clip. A clip that poses the shaft says it all: whatever
/// the shaft goes through is the spot. Without one, two pelvises have to be close, face each other the right way and move; a mouth has to be on a
/// crotch. The name only settles what that leaves open. In doubt there is none: a wrong one asks a partner for something nobody meant.
/// No game access: the offline tests compile this file.
/// </summary>
internal static partial class DpsGuess
{
    private const int Samples = 24;
    private const int Pussy = 0, Butthole = 1, Mouth = 2, LeftHand = 3, RightHand = 4, Breasts = 5;

    // Metres. A hand or a chest near a shaft is often only near it, so either comes after anything else the shaft could be in.
    internal const float OnCrotch = .07f;
    private const float Through = .06f, SecondThrough = .09f, InHand = .05f, Named = .1f, NamedBreasts = .14f, Aside = .06f, Unposed = .1f;
    private const float FrontFirst = .01f;

    /// <param name="Second">Too far to say anything alone: it only counts beside another shaft in the same person.</param>
    private readonly record struct Match(int Giver, int Receiver, int Spot, float Cost, bool Second = false);

    [GeneratedRegex(@"\b(anal|anus|butthole|buttsex|sodomy)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnalWord();

    [GeneratedRegex(@"\b(vaginal|vagina|vag)\b|\[pussy\]", RegexOptions.IgnoreCase)]
    private static partial Regex VaginalWord();

    [GeneratedRegex(@"\b(blow ?jobs?|bj|oral|fellatio|deep ?throat\w*|penis licking|giving head)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OralWord();

    [GeneratedRegex(@"\b(hand ?jobs?|hj|wank\w*|jerk\w*|strok(e|es|ing)|milking)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HandWord();

    [GeneratedRegex(@"\b(finger(ing|ed|s)?|fingerbang\w*|fisting)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FingerWord();

    [GeneratedRegex(@"\b(boob ?jobs?|tit ?jobs?|tit ?fuck\w*|ti(tt|dd)y ?(fuck|plap)\w*|paizuri|breast ?sex)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BreastWord();

    [GeneratedRegex(@"\b(thigh ?(job|sex|fuck)\w*|foot ?jobs?|scissor\w*|tribb?\w*|hot ?dog\w*|grind(ing|s)?|frott\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OutsideWord();

    [GeneratedRegex(@"\b(sex\w*|fuck\w*|nsfw|doggy\w*|cowgirl|cowboy|missionary|bronco|riding|ride|plap\w*|pound\w*|breed\w*|mating|blow ?job|bj|creampie|penetrat\w*|anal|dp|threesome)\b|cuddlesex", RegexOptions.IgnoreCase)]
    private static partial Regex SexWord();

    [GeneratedRegex(@"\b(cuddl\w*|hug\w*|snuggl\w*|kiss\w*|mak(e|ing) ?out|spoon\w*|sfw|pillow|lap ?dog|embrac\w*|massag\w*|nap\w*|sleep\w*|carry|piggyback)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SoftWord();

    // Often just the replaced emote ("Ball Dance"). Only exclude guesses made on posture alone.
    [GeneratedRegex(@"\bdanc(e|ing)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DanceWord();

    /// <summary>A group can list alternatives for a role. Only its actual pick or an unambiguous single option speaks for it.</summary>
    private static string Words(AnimRole role, RoleFiles file)
    {
        var option = file.Picked[(file.Picked.IndexOf(": ", StringComparison.Ordinal) is >= 0 and var at ? at + 2 : 0)..];
        return string.Join(' ', role.Options.Values.Where(picks => picks.Count == 1).Select(picks => picks[0])
            .Prepend(role.Name).Append(option).Where(word => !string.IsNullOrWhiteSpace(word)).Distinct()).Replace('_', ' ');
    }

    public static string Words(PairAnimation animation, IEnumerable<RoleFiles> files) =>
        Words(animation.Name, animation.Roles.Zip(files, Words));

    private static string Words(string title, IEnumerable<string> roles) =>
        string.Join(' ', roles.Prepend(title.Replace('_', ' ')).Where(word => !string.IsNullOrWhiteSpace(word)).Distinct());

    /// <summary>Two givers can explicitly name different spots. Keep their hints separate, even when both are close to both spots.</summary>
    public static List<DpsLink> Find(IReadOnlyList<WireActor> actors, PairAnimation animation, IEnumerable<RoleFiles> files)
    {
        var roles = animation.Roles.Zip(files, Words).ToList();
        return roles.Count != actors.Count ? [] : Find(actors, Words(animation.Name, roles), [.. roles.Select(Preferred)]);
    }

    private static int? Preferred(string words) => (AnalWord().IsMatch(words), VaginalWord().IsMatch(words)) switch
    {
        (true, false) => Butthole,
        (false, true) => Pussy,
        _ => null,
    };

    /// <summary>The links between <paramref name="actors"/>, who are the animation's roles in order, every one of them.</summary>
    public static List<DpsLink> Find(IReadOnlyList<WireActor> actors, string words) => Find(actors, words, null);

    private static List<DpsLink> Find(IReadOnlyList<WireActor> actors, string words, int?[]? preferred)
    {
        // A clip made for a body Plappy doesn't play on is nobody's here.
        if (actors.Count < 2 || actors.Any(actor => Race.Of(actor.Clip.Race) == null) || actors is [var a, var b] && a.SamePose(b))
            return [];
        var matches = new List<Match>();
        var shared = preferred?.Any(spot => spot != null) == true ? null : Preferred(words);
        for (var giver = 0; giver < actors.Count; giver++)
            for (var receiver = 0; receiver < actors.Count; receiver++)
                if (giver != receiver)
                    Between(new Pair(actors[giver], actors[receiver]), giver, receiver, words,
                        preferred?[giver] ?? preferred?[receiver] ?? shared, matches);
        return Pick(matches, actors);
    }

    /// <summary>What a guess comes to on the bodies that play it: a male one takes in the butthole what the clip has a pussy for.</summary>
    public static IEnumerable<DpsLink> OnBodies(IEnumerable<DpsLink> links, Func<int, bool> female) =>
        links.Select(link => link.Spot == Pussy && !female(link.Receiver) ? link with { Spot = Butthole } : link).DistinctBy(link => (link.Receiver, link.Spot));

    /// <summary>The best first; one place for each shaft (two hands of one person are one place) and one shaft for each spot.</summary>
    private static List<DpsLink> Pick(List<Match> matches, IReadOnlyList<WireActor> actors)
    {
        var picked = new List<Match>();
        foreach (var match in matches.OrderBy(match => match.Cost))
        {
            if (picked.Count == DpsLink.Most)
                break;
            var hand = match.Spot is LeftHand or RightHand;
            if (picked.Exists(link => link.Receiver == match.Receiver && link.Spot == match.Spot) ||
                picked.Exists(link => link.Giver == match.Giver && !(hand && link.Receiver == match.Receiver && link.Spot is LeftHand or RightHand)) ||
                // Two pelvises join one way round.
                match.Spot is Pussy or Butthole && picked.Exists(link => link.Giver == match.Receiver && link.Receiver == match.Giver && link.Spot is Pussy or Butthole) ||
                match.Second && !picked.Exists(link => link.Receiver == match.Receiver && link.Spot is Pussy or Butthole))
                continue;
            picked.Add(match);
        }

        // The closest shaft can be closest to both openings. With two posed givers, compare both assignments together,
        // including the direction each opening faces. Only swap for a pair of existing candidates with a direct hit.
        for (var i = 0; i < picked.Count; i++)
        {
            var front = picked[i];
            if (front.Spot != Pussy || front.Cost >= Unposed || !actors[front.Giver].Clip.Posed)
                continue;
            var j = picked.FindIndex(link => link.Spot == Butthole && link.Receiver == front.Receiver && link.Cost < Unposed);
            if (j < 0 || !actors[picked[j].Giver].Clip.Posed)
                continue;
            var back = picked[j];
            Match? Other(Match link) => matches.Where(m => m.Giver == link.Giver && m.Receiver == link.Receiver && m.Cost < Unposed &&
                m.Spot == (link.Spot == Pussy ? Butthole : Pussy)).Select(m => (Match?)m).FirstOrDefault();
            if (Other(front) is { } a && Other(back) is { } b && (!a.Second || !b.Second) &&
                Fit(a) + Fit(b) < Fit(front) + Fit(back))
                (picked[i], picked[j]) = (a, b);
        }
        return [.. picked.Select(match => new DpsLink(match.Giver, match.Receiver, match.Spot))];

        float Fit(Match link)
        {
            var pair = new Pair(actors[link.Giver], actors[link.Receiver]);
            var way = link.Spot == Pussy ? pair.Posture(Mark.Pussy, Mark.PussyOut).Way : pair.Posture(Mark.Butthole, Mark.ButtholeOut).Way;
            // How far off the approach is 3 cm outside the opening.
            return link.Cost + .06f * MathF.Sin(way * MathF.PI / 360);
        }
    }

    private static void Between(Pair pair, int giver, int receiver, string words, int? preferred, List<Match> matches)
    {
        var posed = pair.Giver.Clip.Posed;
        var outside = OutsideWord().IsMatch(words);
        var (named, soft) = (SexWord().IsMatch(words), SoftWord().IsMatch(words));
        var before = matches.Count;
        var near = false;
        int? moving = null;
        // A rig can hold a shaft in a static hug too. Look for relative movement before treating that as contact.
        if (posed && !outside && (named || !soft || pair.Posture(Mark.Pussy, Mark.PussyOut).Travel >= .015f))
        {
            var (front, back) = (pair.Shaft(Mark.Pussy), pair.Shaft(Mark.Butthole));
            near = Math.Min(front.Off, back.Off) < SecondThrough;
            // The two marks can be only a few cm apart. An explicit choice rules out the other, but cannot create a hit.
            if (preferred == null)
                preferred = moving = pair.AnimatedOpening(front.Off, back.Off);
            if (preferred != Butthole)
                Add(Pussy, front, SecondThrough, .15f, 1, 0, preferred == Pussy && back is { Off: < Through, Along: >= .15f });
            if (preferred != Pussy)
                Add(Butthole, back, SecondThrough, .15f, 1, preferred == Butthole ? 0 : FrontFirst,
                    preferred == Butthole && front is { Off: < Through, Along: >= .15f });
        }
        var oral = OralWord().IsMatch(words);
        var crotch = pair.Crotch(Mark.Mouth);
        if (posed || oral && !pair.Receiver.Clip.Posed && crotch < Named)
            Add(Mouth, pair.Shaft(Mark.Mouth, oral && posed), Through, .15f, 1, 0);
        // Also for a posed one that goes through nothing: the pose may be for another body. Someone whose shaft isn't posed doesn't give to someone
        // whose is.
        if (!outside && (posed || !pair.Receiver.Clip.Posed) && pair.Joined(named, soft || DanceWord().IsMatch(words)) is { } apart)
        {
            matches.Add(new Match(giver, receiver, preferred ?? Pussy, Unposed + apart));
            // The other one is there for a second person.
            if (preferred == null)
                matches.Add(new Match(giver, receiver, Butthole, Unposed + apart + .05f));
        }

        if (crotch < OnCrotch)
            matches.Add(new Match(giver, receiver, Mouth, crotch));

        var (hands, fingers, breasts) = (HandWord().IsMatch(words), FingerWord().IsMatch(words), BreastWord().IsMatch(words));
        foreach (var (spot, mark) in new[] { (LeftHand, Mark.LeftHand), (RightHand, Mark.RightHand) })
        {
            if (posed || hands)
                Add(spot, pair.Shaft(mark), hands ? Named : InHand, .15f, .95f, hands ? 0 : Aside);
            if (fingers && pair.Crotch(mark) is < Named and var reach)
                matches.Add(new Match(giver, receiver, spot, reach));
        }
        if (posed || breasts)
            Add(Breasts, pair.Shaft(Mark.Chest), breasts ? NamedBreasts : Through, .2f, .95f, breasts ? 0 : Aside);

        // A long stroke can pass through for only part of the loop. Never displace a direct match with one of these.
        if (near && (!soft || named) && !matches.Skip(before).Any(m => !m.Second) &&
            Math.Abs(pair.Giver.Clip.Duration - pair.Receiver.Clip.Duration) <= .0001f)
        {
            if (preferred != Butthole)
                Add(Pussy, pair.Shaft(Mark.Pussy, true), Through, .15f, 1, Unposed);
            if (preferred != Pussy)
                Add(Butthole, pair.Shaft(Mark.Butthole, true), Through, .15f, 1, Unposed);
        }

        void Add(int spot, (float Off, float Along) shaft, float within, float from, float to, float later, bool adjacent = false)
        {
            if (moving == spot || shaft.Off < within && shaft.Along >= from && shaft.Along <= to)
                matches.Add(new Match(giver, receiver, spot, shaft.Off + later, moving != spot && !adjacent && shaft.Off >= Through && spot is Pussy or Butthole));
        }
    }

    /// <summary>Two of the actors over one round of the giver's clip.</summary>
    internal sealed class Pair(WireActor giver, WireActor receiver)
    {
        public WireActor Giver => giver;

        public WireActor Receiver => receiver;

        /// <summary>
        /// Some authors move just one opening on its own track. Measure its distance to the hip joint so turning or moving the
        /// whole body doesn't count. Require a synchronised, posed shaft aimed into it and close for its size.
        /// </summary>
        public int? AnimatedOpening(float front, float back)
        {
            var clip = receiver.Clip;
            if (Math.Abs(giver.Clip.Duration - clip.Duration) > .0001f || clip.Frames.Length != clip.Marks.Length || clip.Frames.Length < 2)
                return null;
            var (mark, outward, spot, miss) = (Travel(Mark.Pussy), Travel(Mark.Butthole)) switch
            {
                (> .01f, < .005f) => (Mark.Pussy, Mark.PussyOut, Pussy, front),
                (< .005f, > .01f) => (Mark.Butthole, Mark.ButtholeOut, Butthole, back),
                _ => default,
            };
            if (mark == default || miss >= .15f)
                return null;
            var aligned = 0;
            for (var i = 0; i < Samples; i++)
            {
                var axis = giver.At(Mark.Shaft, Time(i)) - giver.At(Mark.ShaftEnd, Time(i));
                if (miss < axis.Length() / 2 && Angle(axis, receiver.At(outward, Time(i)) - receiver.At(mark, Time(i))) <= 45)
                    aligned++;
            }
            return aligned >= Samples / 2 ? spot : null;

            float Travel(Mark at)
            {
                var (min, max) = (float.MaxValue, 0f);
                for (var i = 0; i < clip.Frames.Length; i++)
                {
                    var d = Vector3.Distance(clip.Marks[i][(int)at], clip.Frames[i][0]);
                    (min, max) = (Math.Min(min, d), Math.Max(max, d));
                }
                return max - min;
            }
        }

        /// <summary>How far a mark of the receiver is from the giver's shaft, and how far along it, from 0 at its base to 1. The shaft goes on a little past its last bone.</summary>
        public (float Off, float Along) Shaft(Mark mark, bool intermittent = false)
        {
            var (off, along) = (new float[Samples], new float[Samples]);
            var points = new Vector3[(int)Mark.ShaftEnd + 2];
            for (var i = 0; i < Samples; i++)
            {
                var at = receiver.At(mark, Time(i));
                for (var j = 0; j <= (int)Mark.ShaftEnd; j++)
                    points[j] = giver.At((Mark)j, Time(i));
                points[^1] = points[^2] * 2 - points[^3];
                var (best, length) = (float.MaxValue, 0f);
                for (var j = 0; j + 1 < points.Length; j++)
                {
                    var step = points[j + 1] - points[j];
                    var part = Math.Clamp(Vector3.Dot(at - points[j], step) / Math.Max(step.LengthSquared(), 1e-9f), 0, 1);
                    var distance = Vector3.Distance(at, points[j] + step * part);
                    if (distance < best)
                        (best, along[i]) = (distance, length + step.Length() * part);
                    length += step.Length();
                }
                off[i] = best;
                along[i] /= Math.Max(length, 1e-6f);
            }
            // Alternating partners or a long stroke. Require contact in at least a quarter of the frames, with
            // distance, reach and (for an opening) both directions satisfied at the same time.
            if (intermittent)
            {
                var outward = mark == Mark.Pussy ? Mark.PussyOut : Mark.ButtholeOut;
                if (mark != Mark.Mouth && Posture(mark, outward).Travel < .015f)
                    return (float.MaxValue, 0);
                var hits = Enumerable.Range(0, Samples).Where(i => off[i] < Through && along[i] >= .15f && (mark == Mark.Mouth || Facing(Time(i)))).ToArray();
                if (hits.Length < Samples / 4)
                    return (float.MaxValue, 0);
                return (Median([.. hits.Select(i => off[i])]), Median([.. hits.Select(i => along[i])]));

                bool Facing(float time)
                {
                    var from = giver.At(Mark.Shaft, time);
                    var to = receiver.At(mark, time);
                    return Angle(to - from, giver.At(Mark.ShaftEnd, time) - from) <= 45 &&
                        Angle(from - to, receiver.At(outward, time) - to) <= 65;
                }
            }
            return (Median(off), Median(along));
        }

        /// <summary>How far a mark of the receiver is from the giver's crotch, whichever they have.</summary>
        public float Crotch(Mark mark) => Median([.. Enumerable.Range(0, Samples).Select(i =>
        {
            var at = receiver.At(mark, Time(i));
            return Math.Min(Vector3.Distance(at, giver.At(Mark.Shaft, Time(i))), Vector3.Distance(at, giver.At(Mark.Pussy, Time(i))));
        })]);

        /// <summary>Whether the two pelvises are joined, by posture alone: near, in front of the giver, open to them, and moving. How far apart, or null.</summary>
        public float? Joined(bool named, bool soft)
        {
            if (soft && !named)
                return null;
            var (apart, line, way, travel, close) = Posture(Mark.Pussy, Mark.PussyOut);
            if (travel < (named ? .015f : .03f) || line > 45 || way > (named ? 65 : 50))
                return null;
            // A long stroke can spend much of the loop apart. Require simultaneous reach and alignment for a quarter of it.
            return apart <= (named ? .18f : .15f) || travel >= .06f && close >= Samples / 4 &&
                Math.Abs(giver.Clip.Duration - receiver.Clip.Duration) <= .0001f ? apart : null;
        }

        /// <summary>
        /// How an opening of the receiver is to the base of the giver's shaft: how far, how many degrees off the shaft's way it is, how many degrees
        /// the shaft is off the way it faces, and by how much the distance changes.
        /// </summary>
        public (float Apart, float Line, float Way, float Travel, int Close) Posture(Mark opening, Mark outOf)
        {
            var (near, line, way) = (new float[Samples], new float[Samples], new float[Samples]);
            var close = 0;
            for (var i = 0; i < Samples; i++)
            {
                var from = giver.At(Mark.Shaft, Time(i));
                var to = receiver.At(opening, Time(i));
                near[i] = Vector3.Distance(from, to);
                line[i] = Angle(to - from, giver.At(Mark.ShaftEnd, Time(i)) - from);
                way[i] = Angle(from - to, receiver.At(outOf, Time(i)) - to);
                if (near[i] <= .18f && line[i] <= 45 && way[i] <= 50)
                    close++;
            }
            return (Median(near), Median(line), Median(way), near.Max() - near.Min(), close);
        }

        private float Time(int sample) => giver.Clip.Duration * sample / Samples;

        private static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(a, b) / Math.Max(a.Length() * b.Length(), 1e-9f), -1, 1)) * 180 / MathF.PI;

        private static float Median(float[] values)
        {
            Array.Sort(values);
            return (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
        }
    }
}
