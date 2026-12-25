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

    public static void NextOne()
    {
        for (var length = 1.001; length < 20; length += .737)
            for (var round = 0; round < 200; round++)
                if (Phase.Round(Phase.Next((round + .9) * length, length), length) is not (var next, < 1e-3) || next != round + 1)
                    Check(false, $"round {round} of {length} s goes on to the next one's beginning");
        Same(1, Phase.Round(Phase.Next(0, 4.2), 4.2).Round, "also from the very beginning");
    }
}
