using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>Emotes that play once, in a game that takes them off before the clip's end by where the clip is, as the real one does.</summary>
internal static class OnceScenarios
{
    private const long Frame = 16;
    private const float Blend = .4f;

    /// <summary>One person's body: what <see cref="OnceRound"/> sees of it, and what it does to it.</summary>
    private sealed class Actor(float length, bool ours = true)
    {
        public OnceRound Once { get; } = new();
        public bool On { get; private set; }
        public float Time { get; private set; }

        /// <summary>The game leaves it on at its end, as it did on the player's own GPose actor.</summary>
        public bool Rests { get; init; }
        public List<long> Starts { get; } = [];

        public void TakeOff() => On = false;

        /// <summary>Their own emote arrives.</summary>
        public void Begin() => (On, Time) = (true, 0);

        public OnceStep Tick(double elapsed, float rate, long now)
        {
            if (On)
                Time = Math.Min(length, Time + rate * Frame / 1000);
            if (On && !Rests && Time >= length - Blend)
                On = false;
            var step = Once.Step(On, On ? new PlayingClip(Time, Time < length ? rate : 0, length) : null, ours, elapsed, now);
            if (step == OnceStep.Start)
            {
                Starts.Add(now);
                Begin();
            }
            else if (step == OnceStep.Keep && Phase.Off(Time, Phase.Target(elapsed, 0, length, false), length, false))
                Time = Phase.Target(elapsed, 0, length, false);
            return step;
        }
    }

    /// <summary>What the director does each tick; <paramref name="alone"/>: nobody else goes by the clock, so it goes on as soon as all are through.</summary>
    private static void Play(Actor[] actors, double length, long time, bool alone, float rate = 1, Action<long>? before = null)
    {
        var (pace, round) = (Pace.From(0).Turn(rate, 0), 0);
        for (long now = 0; now < time; now += Frame)
        {
            before?.Invoke(now);
            if (alone && Array.TrueForAll(actors, actor => actor.Once.Over) && Phase.Round(pace.Seconds(now), length).Round == round)
                pace = pace.SkipTo(Phase.Next(pace.Seconds(now), length), now);
            var (rounds, elapsed) = Phase.Round(pace.Seconds(now), length);
            if (rounds != round)
            {
                round = rounds;
                foreach (var actor in actors)
                    actor.Once.Next(now);
            }
            foreach (var actor in actors)
                actor.Tick(elapsed, rate, now);
        }
    }

    private static long[] Between(Actor actor) => [.. actor.Starts.Zip(actor.Starts.Skip(1), (one, next) => next - one)];

    public static void Rounds()
    {
        foreach (var rate in new[] { 1f, .5f, 2 })
            foreach (var alone in new[] { true, false })
                foreach (var rests in new[] { true, false })
                {
                    var actor = new Actor(4.2f) { Rests = rests };
                    Play([actor], 4.2, (long)(17_000 / rate), alone, rate);
                    var takes = (alone && !rests ? 4.2f - Blend : 4.2f) * 1000 / rate;
                    var name = $"at {rate}, {(alone ? "alone" : "with others")}{(rests ? ", left on at its end" : "")}";
                    Check(actor.Starts.Count is 4 or 5 && actor.Starts[0] == 0, $"{name}: begun {actor.Starts.Count} times in about four rounds");
                    Check(Between(actor).All(gap => Math.Abs(gap - takes) <= 4 * Frame), $"{name}: once a round, {string.Join(", ", Between(actor))} ms apart for {takes}");
                }
    }

    /// <summary>The shorter of two waits for the longer one, and both begin the next round together.</summary>
    public static void TwoLengths()
    {
        foreach (var alone in new[] { true, false })
        {
            Actor[] actors = [new(2), new(4.2f)];
            Play(actors, 4.2, 15_000, alone);
            Check(actors[0].Starts.SequenceEqual(actors[1].Starts) && actors[0].Starts.Count is 4 or 5, $"begun together, {string.Join(", ", actors[0].Starts)} and {string.Join(", ", actors[1].Starts)}");
        }
    }

    /// <summary>In the world: everyone's own emote is waited for, and only one that never comes is played here.</summary>
    public static void Arrives()
    {
        var actor = new Actor(4.2f, ours: false);
        Play([actor], 4.2, 12_000, false, before: now =>
        {
            if (now is >= 400 and < 400 + Frame or >= 4600 and < 4600 + Frame)
                actor.Begin();
        });
        Check(actor.Starts.Count == 1 && actor.Starts[0] - 8400 is > OnceRound.OwnTime and < OnceRound.OwnTime + 4 * Frame, $"only the third is played from here: {string.Join(", ", actor.Starts)}");
    }

    public static void TakenOff()
    {
        var actor = new Actor(4.2f);
        // Up to where the round ends.
        Play([actor], 4.2, 3700, true, before: now => { if (now is >= 1000 and < 1500) actor.TakeOff(); });
        Check(actor.Starts.Count == 2 && actor.Starts[1] is > 1400 and < 1700, $"taken off in the middle, it comes back: {string.Join(", ", actor.Starts)}");

        actor = new Actor(4.2f);
        Play([actor], 4.2, 4100, false, before: now => { if (now is >= 2900 and < 4000) actor.TakeOff(); });
        Check(actor.Starts.Count == 1, "but not when the round is nearly over by then");
    }

    /// <summary>A start that does nothing on an emote standing at its end is tried once a round, not in every frame.</summary>
    public static void Stuck()
    {
        var once = new OnceRound();
        var stands = new PlayingClip(4.2f, 0, 4.2f);
        Same(OnceStep.Start, once.Step(true, stands, true, 0, 0), "whatever is on, a round begins with a start");
        for (long now = Frame; now < 4200; now += Frame)
            Check(once.Step(true, stands, true, now / 1000.0, now) == OnceStep.Keep && !once.Over, "the clip of the round before isn't this one's end");
        once.Next(4200);
        Same(OnceStep.Start, once.Step(true, stands, true, 0, 4200), "the next round tries again");
    }

    /// <summary>Someone who comes back from something else, or into sight, has their own emote's time again.</summary>
    public static void ComesBack()
    {
        foreach (var round in new[] { false, true })
        {
            var once = new OnceRound();
            long start = -1;
            for (long now = 0; now < 8000 && start < 0; now += Frame)
            {
                if (round && now == 4000)
                    once.Next(now);
                if (now is >= 3200 and < 5200)
                    once.Away(now);
                else if (once.Step(now < 3200, now < 3200 ? new PlayingClip(now / 1000f, 1, 10) : null, false, (round && now >= 4000 ? now - 4000 : now) / 1000.0, now) == OnceStep.Start)
                    start = now;
            }
            Check(start - 5200 is > OnceRound.OwnTime - 2 * Frame and < OnceRound.OwnTime + 4 * Frame, $"played from here {start - 5200} ms after they are back{(round ? ", a round later" : "")}");
        }
    }

    /// <summary>One's own emote that runs already is never begun again from here.</summary>
    public static void Runs()
    {
        foreach (var clip in new[] { true, false })
            foreach (var from in new long[] { 0, 5000 })
            {
                var once = new OnceRound();
                once.Next(0);
                var last = OnceStep.Wait;
                for (var now = from; now < 7600; now += Frame)
                {
                    last = once.Step(true, clip ? new PlayingClip(Math.Max(5, now / 1000f), 1, 8) : null, false, now / 1000.0, now);
                    Check(last != OnceStep.Start, $"seen from {from} on, {(clip ? "past its half" : "without its clip")}: not begun at {now}");
                }
                Same(OnceStep.Keep, last, "but kept in time");
            }
    }

    /// <summary>A partner's clock may be ahead: their next emote is there before the round, and goes on in it.</summary>
    public static void Early()
    {
        foreach (var ahead in new[] { 60, 300, -60 })
        {
            var actor = new Actor(4.2f, ours: false);
            var begun = 0;
            Play([actor], 4.2, 12_000, false, before: now =>
            {
                if (now >= 4200 * begun - (begun > 0 ? ahead : 0) && begun < 3)
                {
                    actor.Begin();
                    begun++;
                }
                if (now is > 4600 and < 7600 or > 8800 and < 11_600)
                    Check(actor.On, $"{ahead} ms ahead: still on at {now}");
            });
            Check(actor.Starts.Count == 0, $"{ahead} ms ahead: never played from here, {string.Join(", ", actor.Starts)}");
        }
        var once = new OnceRound();
        for (long now = 0; now < 5000; now += Frame)
            once.Step(now is < 3800 or >= 4000 and < 4100, now < 3800 ? new PlayingClip(now / 1000f, 1, 4.2f) : now is >= 4000 and < 4100 ? new PlayingClip(0, 1, 4.2f) : null, false, now / 1000.0, now);
        once.Next(5000);
        Check(once.Step(false, null, true, 0, 5000) == OnceStep.Start, "one that went again before the round doesn't count for it");
    }

    /// <summary>Also one under a second is through when the game has taken it off.</summary>
    public static void Short()
    {
        foreach (var length in new[] { .6f, .8f, 1.1f })
        {
            var actor = new Actor(length);
            Play([actor], length, 3000, true);
            Check(Between(actor).All(gap => gap < length * 1000 - 200), $"{length} s: the next one right after, {string.Join(", ", Between(actor))} ms apart");
        }
    }

    /// <summary>
    /// Drawn again while another plugin keeps poses over a redraw, as Instant Pose does: for a second it puts every new control where the clip was
    /// before, first as it stands there bound, and again once it runs. Each frame is the game's, then that plugin's and Plappy's in either order.
    /// Measured in the game 2026-12-25: a new control comes some 0.1 s after its start, the one before runs on until then, and one that is put near
    /// its end is taken off some 0.2 s later.
    /// </summary>
    public static void PutBack()
    {
        const float length = 4.2f;
        foreach (var plappyLast in new[] { true, false })
            foreach (var at in new[] { 400L, 1300, 2500, 3650, 3740 })
            {
                var (once, pace) = (new OnceRound(), new ClipPace());
                var (clock, round) = (Pace.From(0), 0);
                var controls = new List<(nint Id, float Time, float Speed)>();
                var written = new Dictionary<nint, bool>();
                var (on, drawn, ids, kept, off) = (false, true, (nint)0, 0f, 0f);
                // When the new control comes after a start, and the plugin's own start on the new body.
                var (binds, bound, starts, rounds) = (-1L, 0L, new List<long>(), new List<long>());
                for (long now = 0; now < 14_000; now += Frame)
                {
                    if (now / Frame == at / Frame)
                    {
                        (drawn, on, kept) = (false, false, controls.Count > 0 ? controls[^1].Time : 0);
                        controls.Clear();
                        written.Clear();
                        binds = -1;
                    }
                    var back = at + 180;
                    if (!drawn && now >= back)
                        (drawn, on, binds) = (true, true, now + 100);
                    // The game: a clip runs on, a new control stands for a frame, and one near its end is taken off.
                    controls = [.. controls.Select(one => one with { Time = one.Speed > 0 ? Math.Min(length, one.Time + one.Speed * Frame / 1000) : 0, Speed = 1 })];
                    if (binds >= 0 && now >= binds)
                        (controls, binds, bound) = ([(++ids, 0, 0)], -1, now);
                    if (binds < 0 && now - bound > 200 && controls.Count > 0 && controls[^1].Time >= length - Blend)
                    {
                        on = false;
                        controls.Clear();
                    }
                    if (!plappyLast)
                        Plappy(now);
                    if (now >= back && now < back + 1000)
                        controls = [.. controls.Select(one =>
                        {
                            if (written.TryGetValue(one.Id, out var ran) && (ran || one.Speed == 0 && one.Time != 0))
                                return one;
                            written[one.Id] = one.Speed != 0;
                            return one with { Time = kept };
                        })];
                    if (plappyLast)
                        Plappy(now);
                    if (now > back + 200 && controls.Count == 1 && binds < 0 && controls[0].Speed > 0)
                        off = Math.Max(off, now - Math.Max(back + 100, starts[^1] + 100) > 3 * Frame ? Math.Abs(controls[0].Time - (float)Phase.Round(clock.Seconds(now), length).Elapsed) : 0);
                }
                var name = $"redrawn at {at}, Plappy {(plappyLast ? "after" : "before")} the other";
                Check(off <= Phase.Tolerance + 2 * Frame / 1000f, $"{name}: by the shared clock again, {off} s off at most");
                Check(rounds.Zip(rounds.Skip(1), (one, next) => next - one).All(gap => gap > 3500), $"{name}: no round is skipped, {string.Join(", ", rounds)}");
                Check(starts.Count == rounds.Count + 1, $"{name}: one start a round, {string.Join(", ", starts)}");

                void Plappy(long now)
                {
                    if (once.Over && Phase.Round(clock.Seconds(now), length).Round == round)
                        clock = clock.SkipTo(Phase.Next(clock.Seconds(now), length), now);
                    var (next, elapsed) = Phase.Round(clock.Seconds(now), length);
                    if (next != round)
                    {
                        round = next;
                        rounds.Add(now);
                        once.Next(now);
                        pace = new ClipPace();
                    }
                    if (!drawn)
                        return;
                    var clip = controls.FindLastIndex(one => one is not { Time: 0, Speed: 0 }) is >= 0 and var i ? new PlayingClip(controls[i].Time, controls[i].Speed, length) : (PlayingClip?)null;
                    var step = once.Step(on, clip, true, elapsed, now);
                    if (step == OnceStep.Start)
                    {
                        starts.Add(now);
                        // The clip that is there stays until the new one comes.
                        (on, binds) = (true, now + 100);
                    }
                    if (step != OnceStep.Keep || controls.Count == 0)
                        return;
                    var target = pace.Next((uint)(now / Frame), controls, elapsed, 0, length, false);
                    controls = [.. controls.Select(one => one with { Time = target is { } to && Phase.Off(one.Time, to, length, false) ? to : one.Time, Speed = pace.Speed ?? one.Speed })];
                }
            }
    }

    /// <summary>What a control that stands is taken for: nobody's hold in its first frame, someone's from the second on.</summary>
    public static void Stands()
    {
        var held = new ClipPace();
        held.Next(1, [(1, 1, 1)], 1, 0, 4, false);
        Check(held.Next(2, [(1, 1.1f, 0)], 1.1, 0, 4, false) == null && held.Frozen, "one that ran is held as soon as it stands");
        var fresh = new ClipPace();
        fresh.Next(1, [(1, 1, 1)], 1, 0, 4, false);
        Check(fresh.Next(2, [(2, 3, 0)], 1.1, 0, 4, false) == null && !fresh.Paced, "a new one isn't");
        Check(fresh.Next(3, [(2, 3, 1)], 1.2, 0, 4, false) is 1.2f, "and goes by the clock once it runs");
        Check(fresh.Next(4, [(3, 3, 0)], 1.3, 0, 4, false) == null && fresh.Next(5, [(3, 3, 0)], 1.4, 0, 4, false) == null && fresh.Frozen, "one that goes on standing is held");
        var redrawn = new ClipPace();
        redrawn.Next(1, [(1, 1, 1)], 1, 0, 4, false);
        Check(redrawn.Next(9, [(1, 3, 0)], 1.8, 0, 4, false) == null && !redrawn.Paced, "nor is one with the address of one from before");
    }

    public static void NextOne()
    {
        for (var length = 1.001; length < 20; length += .737)
            for (var round = 0; round < 200; round++)
                if (Phase.Round(Phase.Next((round + .9) * length, length), length) is not (var next, < 1e-3) || next != round + 1)
                    Check(false, $"round {round} of {length} s goes on to the next one's beginning");
        Same(1, Phase.Round(Phase.Next(0, 4.2), 4.2).Round, "also from the very beginning");
    }
}
