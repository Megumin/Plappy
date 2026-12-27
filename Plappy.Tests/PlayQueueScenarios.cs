using Plappy.Game;
using Plappy.Library;
using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>The playlist as it runs: what starts when, and what becomes of an entry that can't.</summary>
internal static class PlayQueueScenarios
{
    private sealed class Table
    {
        public Director Director { get; } = new();
        public PictureJob Job { get; } = new();
        public Starter Starter { get; }
        public PlayQueue Queue { get; }
        public List<string> Notices { get; } = [];
        public List<string> Reports { get; } = [];
        // How far the playlist's clock is ahead, in milliseconds.
        public long Ahead { get; set; }

        public Table(bool playing = true)
        {
            Starter = new Starter(Director);
            Queue = new PlayQueue(Director, Starter, Job, (_, text) => Reports.Add(text), () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + Ahead);
            Queue.Notice += (text, _) => Notices.Add(text);
            if (playing)
                Director.Play();
            Queue.Tick();
        }

        public string Titles => string.Join(' ', Queue.Items.Select(item => item.Title));
        public string Tried => string.Join(' ', Starter.Tried.Select(request => request.AnimationId));

        public string Id(string title) => Queue.Items.First(item => item.Title == title).Id;

        /// <summary>The animation goes round once, and some ticks pass.</summary>
        public void Loop()
        {
            Queue.Tick();
            Ahead += 2000;
            Director.Loops++;
            Ticks();
        }

        public void Ticks()
        {
            for (var i = 0; i < 3; i++)
                Queue.Tick();
        }

        public void Pass(int milliseconds)
        {
            Ahead += milliseconds;
            Ticks();
        }
    }

    private static Refusal Passing(string why) => new(why, Cause.Passing);

    private static PlayRequest Solo(string id) => new(id, 0, [null], null);

    private static PlayRequest Shared(string id) => new(id, 0, [null, "uid1"], null);

    private static PlayRequest Posed(string id, params CastPick[] picks) => new(id, 0, new string?[picks.Length], picks);

    private static void Add(Table table, int wait, params PlayRequest[] requests)
    {
        foreach (var request in requests)
            Same(null, table.Queue.Add(request, request.AnimationId, wait), $"{request.AnimationId} is added");
    }

    public static void Refused()
    {
        var table = new Table();
        Add(table, 0, Solo("a"), Solo("b"), Solo("c"));
        table.Queue.Tick();
        Same("", table.Tried, "nothing starts in the middle of the animation");
        table.Starter.Answer = _ => new Refusal("Animation Sync is set to Deny for Ann.", Cause.User);
        table.Loop();
        Check(table is { Tried: "a", Titles: "a b c", Director.Started: true }, "when someone says no, all stay and the animation goes on");
        Same("The playlist stopped at \"a\": Animation Sync is set to Deny for Ann.", string.Join('|', table.Notices), "that is told once, with what it was about");
        Same(table.Notices[0], table.Queue.LastNotice?.Text, "for the window too");
        Check(table.Queue.Head == null && table.Queue.Items.All(item => item.Away), "none of them is next now");
        table.Loop();
        table.Loop();
        Check(table is { Tried: "a", Notices.Count: 1 }, "nor is one tried again by itself");
        table.Starter.Answer = _ => null;
        table.Queue.Skip();
        Same("a", table.Queue.Head?.Title, "until the user has a say");
        table.Loop();
        Check(table is { Tried: "a a", Titles: "b c" }, "then it starts");

        table = new Table();
        Add(table, 0, Solo("a"), Solo("b"));
        Add(table, 600, Solo("c"));
        table.Starter.Answer = request => request.AnimationId == "b" ? null : new Refusal("It isn't in your library any more.", Cause.Flaw);
        table.Loop();
        Check(table is { Tried: "a", Titles: "b c", Director.Started: true }, "for one about itself it alone goes, and the next doesn't start in its place at once");
        Same("\"a\" was left out of the playlist: It isn't in your library any more.", string.Join('|', table.Notices), "which is told");
        table.Loop();
        Check(table is { Tried: "a b", Titles: "c" }, "the next starts at the next loop");
        table.Director.Play();
        table.Loop();
        Check(table is { Tried: "a b", Titles: "c" } && table.Queue.SwitchIn > 500, "one whose timer runs waits for it");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Starter.Answer = _ => new Refusal("no", Cause.User);
        table.Loop();
        table.Director.Make();
        table.Director.Play();
        table.Starter.Answer = _ => null;
        table.Loop();
        Same("a a", table.Tried, "another animation ends that as well");
    }

    /// <summary>Something that is over by itself, as the animation goes on.</summary>
    public static void Waits()
    {
        var table = new Table();
        Add(table, 0, Shared("a"), Solo("b"));
        table.Starter.Answer = _ => Passing("Bee is in GPose.");
        table.Loop();
        Check(table is { Tried: "a", Titles: "a b", Director.Started: true, Queue.Starting: null }, "nothing is stopped for it");
        Check(table.Queue.Items is [{ Waiting: "Bee is in GPose", Away: false }, { Waiting: null }] && table.Queue.Head?.Title == "a", "it stays the next, and says what it waits for");
        table.Ticks();
        Same("a", table.Tried, "it isn't tried between two loops");
        table.Loop();
        table.Loop();
        Same("a a a", table.Tried, "but at every one");
        Same("\"a\" waits: Bee is in GPose.", string.Join('|', table.Notices), "which is told once");
        table.Starter.Answer = _ => Passing("Bee is too far away.");
        table.Loop();
        Check(table.Notices.Count == 2 && table.Queue.Items[0].Waiting == "Bee is too far away", "another reason is told too");
        table.Starter.Answer = _ => Passing("Bee is in GPose.");
        table.Loop();
        Check(table.Notices.Count == 2 && table.Queue.Items[0].Waiting == "Bee is in GPose", "the first again isn't");
        table.Starter.Answer = _ => null;
        table.Loop();
        Check(table is { Tried: "a a a a a a", Titles: "b", Notices.Count: 2 } && table.Queue.Items[0].Waiting == null, "once that is over it starts, at a loop");

        // A pose that is one picture can go at any time, so every look is a loop.
        table = new Table();
        Add(table, 0, Solo("a"));
        table.Starter.Answer = _ => Passing("no");
        table.Queue.Tick();
        for (var i = 0; i < 50; i++)
        {
            table.Director.Loops++;
            table.Queue.Tick();
        }
        Same("a", table.Tried, "but not at every frame");
        table.Queue.Move(table.Id("a"), 1);
        Check(table.Queue.Items[0].Waiting == null, "a change by the user has it looked at anew");
        table.Loop();
        Check(table is { Tried: "a a", Notices.Count: 1 }, "without telling the same again");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Starter.Answer = _ => Passing("no");
        table.Loop();
        table.Director.Stop();
        table.Pass(9000);
        Check(table is { Tried: "a", Titles: "a", Queue.Starting: null } && table.Queue.Items[0].Waiting == null, "stopped, nothing waits any more");
    }

    /// <summary>The same with nothing playing.</summary>
    public static void WaitsWithNothing()
    {
        var table = new Table(false);
        Add(table, 600, Solo("a"), Solo("b"));
        table.Starter.Answer = _ => Passing("Bee is too far away.");
        Same(null, table.Queue.Start(), "Start");
        table.Ticks();
        Check(table is { Tried: "a", Queue.Starting: "a" } && table.Queue.Items[0].Waiting == "Bee is too far away", "it waits");
        table.Pass(2000);
        Same("a", table.Tried, "not tried yet");
        table.Pass(1100);
        table.Pass(3100);
        Check(table is { Tried: "a a a", Notices.Count: 1 }, "every three seconds, and told once");
        table.Starter.Answer = _ => null;
        table.Pass(3100);
        Check(table is { Tried: "a a a a", Titles: "b", Queue.Starting: null }, "until it starts");

        // Its clips are being read, or its mod looked through.
        table = new Table(false);
        Add(table, 0, Solo("a"));
        table.Starter.IsReady = false;
        table.Starter.Answer = _ => Passing("Your mods are still being looked through.");
        table.Queue.Start();
        table.Pass(5000);
        Check(table is { Tried: "", Notices.Count: 0, Queue.Starting: "a" }, "what is only a moment isn't told");
        table.Pass(5000);
        table.Pass(5000);
        Check(table is { Tried: "a a", Notices.Count: 1 }, "what takes longer is, once");
        table.Director.Stop();
        table.Pass(5000);
        Check(table is { Tried: "a a", Queue.Starting: null }, "Stop ends that too");

        // Added before the mods were looked through for the first time, which takes some 20 seconds, and started at once.
        table = new Table(false);
        (table.Starter.IsReady, table.Starter.Reading) = (false, _ => false);
        table.Starter.Answer = _ => Passing("Your mods are still being looked through.");
        Add(table, 0, Solo("a"));
        table.Ticks();
        Same(null, table.Queue.Start(), "Start knows it");
        for (var second = 0; second < 25; second++)
        {
            table.Pass(1000);
            Check(table is { Titles: "a", Queue.Starting: "a" }, $"it is still there after {second + 1} s");
        }
        Same("\"a\" waits: Your mods are still being looked through.", string.Join('|', table.Notices), "and says why nothing plays");
        (table.Starter.IsReady, table.Starter.Answer) = (true, _ => new Refusal("It isn't in your library any more.", Cause.Flaw));
        table.Pass(3100);
        Check(table is { Titles: "", Notices.Count: 2 } && table.Notices[1].StartsWith("\"a\" was left out", StringComparison.Ordinal), "once they are known and it isn't among them it goes, by name");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Starter.Answer = _ => Passing("no");
        table.Loop();
        table.Director.End(Ended.Over);
        table.Queue.Tick();
        Same("a", table.Queue.Starting, "an animation that ends by itself leaves it waiting");
        table.Pass(3100);
        Same("a a", table.Tried, "and tried on");
        table.Director.InGPose = true;
        table.Pass(3100);
        table.Director.InGPose = false;
        table.Pass(3100);
        Check(table is { Tried: "a a", Queue.Starting: null }, "but not across a visit to GPose");

        table = new Table(false);
        table.Director.InGPose = true;
        table.Queue.Tick();
        Add(table, 0, Posed("in", new CastPick.You(), new CastPick.Actor(205, 5)));
        table.Director.InGPose = false;
        Add(table, 0, Solo("out"));
        table.Director.InGPose = true;
        table.Queue.Tick();
        table.Starter.Answer = _ => Passing("no");
        table.Queue.Start();
        table.Starter.Answer = _ => null;
        table.Director.InGPose = false;
        table.Pass(3100);
        Check(table is { Tried: "in", Titles: "out", Queue.Starting: null }, "nor does the next outside start for one that went with GPose");

        table = new Table(false);
        table.Queue.Tick();
        PlayRequest world = Posed("world", new CastPick.You(), new CastPick.Actor(200, 5)) with { World = true };
        Add(table, 0, world);
        table.Queue.Start();
        Same("world", table.Tried, "one with a partner only this screen shows starts outside GPose");
        table.Director.End(Ended.Stopped);
        table.Queue.Tick();
        Add(table, 0, world);
        Add(table, 0, Posed("copy", new CastPick.You(), new CastPick.New(new CastSource(CastKind.You))) with { World = true });
        table.Director.InGPose = true;
        table.Queue.Tick();
        Check(table is { Titles: "copy", Queue.Head: null }, "it goes with the partner as GPose begins, and one that adds its partner waits for the end of it");
        Same("Leave GPose first.", table.Queue.Add(world, "world", 0), "and can't be added there");
        table.Director.InGPose = false;
        Add(table, 0, world);
        table.Director.LeftActor = new CastPick.Actor(200, 5);
        table.Queue.Tick();
        table.Director.LeftActor = null;
        table.Queue.Tick();
        Same("copy", table.Titles, "one goes as its partner does, also when someone else has their place at once");

        // The start ended what played, and someone is drawn again.
        table = new Table();
        Add(table, 0, Solo("a"));
        table.Starter.Answer = _ =>
        {
            table.Director.End(Ended.Stopped);
            table.Starter.IsReady = false;
            return Passing("Your character isn't here yet.");
        };
        table.Loop();
        Check(table is { Tried: "a", Notices.Count: 0, Queue.Starting: "a" }, "that moment is waited for");
        (table.Starter.IsReady, table.Starter.Answer) = (true, _ => null);
        table.Queue.Tick();
        Check(table is { Tried: "a a", Titles: "" }, "and no longer");
    }

    /// <summary>One that began and never got to play.</summary>
    public static void Failed()
    {
        var table = new Table();
        Add(table, 0, Solo("a"), Solo("b"));
        table.Loop();
        Same("b", table.Titles, "what begins leaves the list");
        Check(table.Director.Quiet == table.Director.Run, "how it fails is the playlist's to tell");
        table.Director.End(Ended.Problem, "Your invitation was declined.");
        table.Pass(9000);
        Check(table is { Titles: "a b", Tried: "a", Queue.Starting: null, Director.Quiet: 0 } && table.Notices is ["The playlist stopped at \"a\": Your invitation was declined."],
            "someone declines: it is back in its place, the notice names it, and nothing follows");

        table = new Table();
        Add(table, 0, Solo("a"));
        Add(table, 600, Solo("b"), Solo("c"));
        table.Loop();
        table.Director.End(Ended.Problem, ActorBones, Cause.Flaw);
        table.Queue.Tick();
        Check(table is { Titles: "c", Tried: "a b" } && table.Notices is [var bones] && bones.Contains("\"a\"", StringComparison.Ordinal), "one that would fail again is left out, and with nothing playing the next follows at once");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Loop();
        table.Director.Make();
        table.Director.End(Ended.Problem, "of the other", Cause.Flaw);
        table.Queue.Tick();
        Check(table is { Titles: "a", Notices.Count: 0 }, "another took its place and failed: that isn't about this one");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Loop();
        table.Director.Play();
        table.Queue.Tick();
        table.Director.End(Ended.Problem, "Ann left.");
        table.Queue.Tick();
        Check(table is { Titles: "", Notices.Count: 0 }, "once it has played it is used up");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Loop();
        table.Queue.Clear();
        table.Director.End(Ended.Problem, "no");
        table.Queue.Tick();
        Same("", table.Titles, "a list that was emptied stays empty");
    }

    private const string ActorBones = "This animation moves bones the character doesn't have.";

    public static void Elsewhere()
    {
        var table = new Table();
        Add(table, 0, Solo("out"));
        table.Director.InGPose = true;
        table.Queue.Tick();
        Add(table, 0, Posed("in", new CastPick.You()));
        Check(table.Queue.Items is [{ Here: false }, { Here: true }] && table.Queue.Head?.Title == "in", "in GPose the first that belongs there is next");
        table.Loop();
        Check(table is { Tried: "in", Titles: "out" }, "and starts, past the other");
        table.Director.InGPose = false;
        table.Queue.Tick();
        Check(table.Queue.Head?.Title == "out", "which is next outside");

        table = new Table(false);
        table.Director.InGPose = true;
        Add(table, 0, Posed("in", new CastPick.You()));
        table.Director.InGPose = false;
        table.Queue.Tick();
        Check(table.Queue.Head == null && table.Queue.Start() == "Enter GPose first." && table.Queue.SwitchIn == null, "with none that belongs here there is no next, and Start says why");
        Add(table, 600, Solo("out"));
        Check(table.Queue.Start() == null && table is { Tried: "out", Titles: "in" }, "Start takes the next at once, timer or not");
    }

    public static void Stopped()
    {
        var table = new Table(false);
        Add(table, 0, Solo("a"));
        table.Starter.IsReady = false;
        Same(null, table.Queue.Start(), "Start waits for the clips");
        Same("a", table.Queue.Starting, "and says for what");
        table.Queue.Tick();
        table.Director.Stop();
        table.Queue.Tick();
        table.Starter.IsReady = true;
        table.Queue.Tick();
        Check(table is { Tried: "", Titles: "a", Queue.Starting: null }, "Stop ends that, though nothing plays, and the entry stays");
        Same(null, table.Queue.Start(), "pressed again");
        Same("a", table.Tried, "it starts");

        table = new Table(false);
        Add(table, 0, Solo("a"));
        table.Director.Stop();
        table.Starter.IsReady = false;
        table.Queue.Start();
        table.Queue.Tick();
        Same("a", table.Queue.Starting, "a Stop before Start isn't about it");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Queue.Tick();
        table.Director.Stop();
        for (var i = 0; i < 3; i++)
            table.Queue.Tick();
        Check(table is { Tried: "", Titles: "a" }, "nothing follows an animation the user stopped");

        table = new Table();
        Add(table, 0, Solo("a"));
        table.Job.Running = true;
        table.Loop();
        Check(table is { Tried: "", Queue.SwitchIn: null } && table.Queue.Start() == "Plappy is taking pictures.", "nor does anything start among the pictures");
    }

    public static void Over()
    {
        var table = new Table();
        Add(table, 600, Solo("a"), Solo("b"));
        table.Queue.Tick();
        table.Director.End(Ended.Over);
        table.Queue.Tick();
        Check(table is { Tried: "a", Titles: "b" }, "an emote that plays once is followed at once, timer or not");

        table = new Table();
        Add(table, 0, Solo("a"), Solo("b"));
        table.Queue.Tick();
        table.Starter.Answer = request => request.AnimationId == "a" ? new Refusal("gone", Cause.Flaw) : null;
        table.Director.End(Ended.Over);
        table.Queue.Tick();
        Check(table is { Tried: "a", Titles: "b", Queue.Starting: "b" }, "by one entry a tick");
        table.Queue.Tick();
        Check(table is { Tried: "a b", Titles: "" }, "past one that can't");

        table = new Table();
        table.Director.Self = "uid0";
        table.Director.OthersQueues = [new QueueOf("uid1", 1, [new QueueEntry("0001", "theirs", 0, 1)], 0)];
        table.Director.QueueStamp = ("s", 1);
        Add(table, 0, Solo("a"));
        table.Loop();
        Check(table.Tried == "" && table.Queue.Head is { Title: "theirs", Mine: false }, "another's turn is theirs to take");
        table.Director.End(Ended.Over);
        table.Queue.Tick();
        Same("", table.Tried, "also at the end");
    }

    public static void Without()
    {
        var table = new Table();
        Add(table, 60, Shared("two"), Solo("one"), new("three", 0, [null, "uid1", "uid2"], null));
        string Left() => string.Join("; ", table.Queue.Items.Select(item => $"{item.Title}: {item.Without}"));
        Same("two: ; one: ; three: ", Left(), "with nobody there, nobody is left out");
        (table.Director.Self, table.Director.Uids, table.Director.QueueStamp) = ("me", ["uid2", "me", "uid1"], ("s", 1));
        table.Director.People = [new Participant { Uid = "uid2", Name = "Bee" }, new Participant { Uid = "me", Name = "You", You = true }, new Participant { Uid = "uid1", Name = "Ann" }];
        table.Queue.Tick();
        Same("two: Bee; one: Bee and Ann; three: ", Left(), "in an animation of three it is said who is");
        Same("Bee", table.Queue.Without(Shared("x")), "also of one that isn't added yet");
        Same("Bee and Ann", table.Queue.Without(new("x", 0, [null, "uid1", "uid2"], [new CastPick.You()])), "a cast's keeps partners who aren't asked");
        table.Director.OthersQueues = [new QueueOf("uid1", 2, [new QueueEntry("0f0f", "theirs", 60, 1, Out: 0b011), new QueueEntry("0f0e", "all", 60, 1)], 0)];
        table.Director.QueueStamp = ("s", 2);
        table.Queue.Tick();
        Same("theirs: you and Bee; all: ", string.Join("; ", Left().Split("; ").Take(2)), "and of the others'");
        (table.Director.Uids, table.Director.OthersQueues, table.Director.QueueStamp) = ([], [], (string.Empty, 0));
        table.Queue.Tick();
        Same("two: ; one: ; three: ", Left(), "until it is over");
    }

    public static void Told()
    {
        var table = new Table();
        Check(!table.Director.Watching, "without an entry nobody waits for the loop");
        Add(table, 0, Solo("alone"), Shared("a"), Shared("b"));
        table.Queue.Tick();
        Same("a b", string.Join(' ', table.Director.Told.Select(entry => entry.Title)), "what you play alone isn't told");
        Check(table.Director.Watching && table.Director.Told.All(entry => !entry.Away), "with one it is watched");
        table.Director.Aside = true;
        table.Queue.Tick();
        Check(table.Director.Told.All(entry => entry.Away) && table.Queue.Head == null, "in GPose you can start none, and the others hear it");
        table.Director.Aside = false;
        table.Queue.Tick();
        Check(table.Director.Told.All(entry => !entry.Away) && table.Queue.Head?.Title == "alone", "until you are back");
        table.Queue.Clear();
        table.Queue.Tick();
        Check(table.Director is { Told.Count: 0, Watching: false }, "nor are any left once they are cleared");
    }

    public static void Scene()
    {
        var table = new Table(false);
        Same("Enter GPose first.", table.Queue.Add(Posed("a", new CastPick.Actor(205, 5)), "a", 0), "someone in the scene can only be asked for there");
        table.Director.InGPose = true;
        Add(table, 0, Posed("actor", new CastPick.You(), new CastPick.Actor(205, 5)));
        table.Director.Target = (206, 6);
        Add(table, 0, Posed("copy", new CastPick.You(), new CastPick.New(new CastSource(CastKind.Target))));
        table.Director.Target = (-1, 0);
        Add(table, 0, Posed("own", new CastPick.You(), new CastPick.New(new CastSource(CastKind.Target))), Posed("preset", new CastPick.New(new CastSource(CastKind.Preset, Guid.NewGuid()))));
        table.Queue.Move(table.Id("copy"), -1);
        table.Queue.Start();
        Same((206, (nint)6), table.Starter.Tried[0].Target, "a copy of the target is of whom it was at the add");
        table.Director.End(Ended.Problem, "no");
        table.Queue.Tick();
        table.Notices.Clear();
        table.Director.InGPose = false;
        table.Queue.Tick();
        table.Queue.Tick();
        Same("own preset", table.Titles, "with GPose over, those for someone there go");
        Check(table.Notices is [var told] && told.StartsWith("2 entries", StringComparison.Ordinal), "and that is told once");
    }

    public static void Throws()
    {
        var table = new Table();
        Add(table, 0, Solo("a"), Solo("b"));
        table.Starter.Answer = _ => throw new InvalidOperationException();
        table.Loop();
        Check(table is { Titles: "b", Tried: "a", Reports.Count: 1 } && table.Notices is [var told] && told.EndsWith("see the log.", StringComparison.Ordinal), "one that breaks is left out, and logged");
        table.Starter.Answer = _ => null;
        table.Loop();
        Same("a b", table.Tried, "the playlist goes on");

        table = new Table();
        table.Starter.Reading = _ => throw new IOException();
        Add(table, 600, Solo("a"));
        for (var i = 0; i < 5; i++)
            table.Queue.Tick();
        Check(table is { Titles: "a", Reports.Count: 1 }, "one that can't be read ahead is logged once");
    }

    public static void Renamed()
    {
        var table = new Table();
        Add(table, 0, Solo("Old|emote/hug"));
        table.Queue.MoveMod("Old", "New");
        table.Loop();
        Same("New|emote/hug", table.Tried, "an entry follows its mod to another folder");
    }

    public static void Asked()
    {
        var table = new Table();
        Add(table, 60, Shared("Old|emote/hug"), Solo("b"));
        Check(table.Queue.Request(table.Id("Old|emote/hug")) is { AnimationId: "Old|emote/hug", MyRole: 0, Partners: [null, "uid1"], Picks: null }, "what an entry plays, as it was added");
        table.Queue.MoveMod("Old", "New");
        Same("New|emote/hug", table.Queue.Request(table.Id("Old|emote/hug"))?.AnimationId, "and as it is after its mod was renamed");
        table.Director.Self = "me";
        table.Director.OthersQueues = [new QueueOf("uid1", 1, [new QueueEntry("0f0f", "theirs", 60, 1)], 0)];
        table.Director.QueueStamp = ("s", 1);
        table.Queue.Tick();
        Check(table.Queue.Items.Any(item => item is { Id: "0f0f", Mine: false }) && table.Queue.Request("0f0f") == null, "nobody tells it of theirs");
        var gone = table.Id("b");
        table.Queue.Remove(gone);
        Same(null, table.Queue.Request(gone), "nor is it there for one that was taken out");
    }
}
