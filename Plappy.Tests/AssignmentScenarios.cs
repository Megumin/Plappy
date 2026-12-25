using Plappy.Library;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>What a preset's name has in Penumbra, over partners that come, go and vanish.</summary>
internal static class AssignmentScenarios
{
    private const string One = "Partner One", Two = "Partner Two";
    private const ushort Here = 40, There = 41;

    private static readonly Guid Theirs = Guid.NewGuid(), Ours = Guid.NewGuid(), Other = Guid.NewGuid();

    /// <summary>Penumbra's individual assignments, and Plappy's file beside it.</summary>
    private sealed class World(string folder)
    {
        private readonly string path = Path.Combine(folder, "partner-presets.json");
        private readonly Dictionary<(string, ushort), Guid> assigned = [];

        public bool Away { get; set; }

        /// <summary>A collection the user has deleted.</summary>
        public Guid? Deleted { get; set; }

        /// <summary>What was on disk as Penumbra was last asked to assign.</summary>
        public IReadOnlyList<OwnedAssignment> Before { get; private set; } = [];

        /// <summary>As after a restart: only what is on disk.</summary>
        public AssignmentBook Book { get; private set; } = Open(Path.Combine(folder, "partner-presets.json"));

        public IReadOnlyList<OwnedAssignment> Saved => Load(path).Owned;

        public Guid? this[string name, ushort world]
        {
            // Penumbra knows a name in any case.
            get => assigned.TryGetValue((name.ToLowerInvariant(), world), out var collection) ? collection : null;
            set
            {
                if (value is { } collection)
                    assigned[(name.ToLowerInvariant(), world)] = collection;
                else
                    assigned.Remove((name.ToLowerInvariant(), world));
            }
        }

        public void Restart() => Book = Open(path);

        public bool Assign(string name, ushort world, Guid collection) =>
            Book.Assign(name, world, collection, () => Now(name, world), () => Set(name, world, collection) == AssignAnswer.Done);

        /// <summary>The partner of this name leaves, or another one that passes for it.</summary>
        public bool TakeBack(string name, ushort world) => Book.TakeBack(name, world, () => Now(name, world), previous => Set(name, world, previous));

        public (bool, Guid?) Now(string name, ushort world) => Away ? (false, null) : (true, this[name, world]);

        private AssignAnswer Set(string name, ushort world, Guid? collection)
        {
            Before = Saved;
            if (Away)
                return AssignAnswer.Failed;
            if (collection != null && collection == Deleted)
                return AssignAnswer.Missing;
            this[name, world] = collection;
            return AssignAnswer.Done;
        }

        private static AssignmentBook Open(string path) => new(Load(path));

        private static PartnerPresetStore Load(string path)
        {
            var store = new PartnerPresetStore(path);
            store.Load();
            return store;
        }
    }

    private static void InWorld(Action<World> scenario) => InFolder(folder => scenario(new World(folder)));

    private static void InFolder(Action<string> scenario)
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try { scenario(folder); }
        finally { Directory.Delete(folder, true); }
    }

    public static void Taken()
    {
        foreach (var previous in new Guid?[] { null, Theirs, Guid.Empty })
            InWorld(world =>
            {
                world[One, Here] = previous;
                Check(world.Assign(One, Here, Ours) && world[One, Here] == Ours, $"assigned over {previous}");
                Same(new OwnedAssignment(One, Here, previous, Ours), world.Before.SingleOrDefault(), "on disk before Penumbra was asked, with what to give back");
                Check(world.TakeBack(One, Here) && world[One, Here] == previous && world.Saved.Count == 0, $"given back: {previous}, and no record left");
                Check(world.TakeBack(One, Here) && world[One, Here] == previous, "a second time changes nothing");
            });
    }

    public static void Again() => InWorld(world =>
    {
        world[One, Here] = Theirs;
        world.Assign(One, Here, Ours);
        // The game closed, and the next partner of that name has another collection.
        world.Restart();
        Check(world.Assign("partner one", Here, Other) && world[One, Here] == Other, "assigned over the one left standing");
        Same(new OwnedAssignment("partner one", Here, Theirs, Other), world.Saved.Single(), "what is given back is still the user's, not Plappy's own");
        world.Away = true;
        Check(!world.Assign(One, Here, Ours) && world.Saved.Count == 1, "one that fails over it keeps the record: the old one still stands");
        world.Away = false;
        var before = world.Saved.Single();
        Check(!world.Book.Assign(One, Here, Ours, () => world.Now(One, Here), () => false), "so does one Penumbra refuses");
        Same(before, world.Saved.Single(), "as it was");
        Check(world.TakeBack(One, Here) && world[One, Here] == Theirs, "and the user's comes back");
    });

    public static void Vanished() => InWorld(world =>
    {
        world[One, Here] = Theirs;
        world.Assign(One, Here, Ours);
        world.Assign(Two, Here, Ours);
        world.Away = true;
        Check(!world.TakeBack(Two, Here) && world.Saved.Count == 2, "with Penumbra away the record stays");
        world.Away = false;
        // One is gone without a word, and Plappy with it.
        world.Restart();
        Same(One, string.Join(", ", world.Book.Left(name => name == Two).Select(record => record.Name)), "not for a name someone has now");
        foreach (var record in world.Book.Left(_ => false))
            Check(world.TakeBack(record.Name, record.World), $"another partner that leaves clears {record.Name}");
        Check(world[One, Here] == Theirs && world[Two, Here] == null && world.Saved.Count == 0, "each has what it had before");
    });

    public static void Worlds() => InWorld(world =>
    {
        (world[One, Here], world[One, There]) = (Theirs, Other);
        world.Assign(One, Here, Ours);
        world.Assign(One, There, Ours);
        Check(world.Saved.SequenceEqual([new OwnedAssignment(One, Here, Theirs, Ours), new OwnedAssignment(One, There, Other, Ours)]), "one name on two worlds is two records");
        Check(world.TakeBack(One, There) && world[One, There] == Other && world[One, Here] == Ours, "one is given back without the other");
        Same(new OwnedAssignment(One, Here, Theirs, Ours), world.Saved.Single(), "whose record stays");
    });

    public static void Changed()
    {
        // What the user assigns, or takes away, after a crash left Plappy's there.
        foreach (var since in new Guid?[] { Other, null, Guid.Empty })
            InWorld(world =>
            {
                world[One, Here] = Theirs;
                world.Assign(One, Here, Ours);
                world.Restart();
                world[One, Here] = since;
                Check(world.TakeBack(One, Here) && world[One, Here] == since && world.Saved.Count == 0, $"the user's later {since} stays, and the record goes");
            });
        InWorld(world =>
        {
            world.Assign(One, Here, Ours);
            world.Restart();
            world[One, Here] = Other;
            Check(!world.Book.Assign(One, Here, Ours, () => world.Now(One, Here), () => false) && world.Saved.Count == 0 && world[One, Here] == Other,
                "one that fails over a changed assignment leaves no record: nothing of Plappy's stands there");
        });
        InWorld(world =>
        {
            world[One, Here] = Theirs;
            world.Assign(One, Here, Ours);
            world.Restart();
            world[One, Here] = Other;
            Check(world.Assign(One, Here, Ours) && world[One, Here] == Ours, "assigned over what the user changed it to");
            Same(new OwnedAssignment(One, Here, Other, Ours), world.Saved.Single(), "which is what is given back now");
            Check(world.TakeBack(One, Here) && world[One, Here] == Other && world.Saved.Count == 0, "and it is");
        });
    }

    public static void Older()
    {
        // Saved before what Plappy assigned was kept with it.
        void InOld(Action<World> scenario) => InFolder(folder =>
        {
            File.WriteAllText(Path.Combine(folder, "partner-presets.json"),
                $$"""{ "Version": 1, "Presets": [], "OwnedAssignments": [ { "Name": "{{One}}", "World": {{Here}}, "Previous": "{{Theirs}}" } ] }""");
            var world = new World(folder);
            world[One, Here] = Ours;
            Same(new OwnedAssignment(One, Here, Theirs, null), world.Saved.Single(), "an older record is read");
            scenario(world);
        });
        InOld(world => Check(world.TakeBack(One, Here) && world[One, Here] == Theirs && world.Saved.Count == 0, "and still gives back"));
        InOld(world =>
        {
            Check(world.Assign(One, Here, Other), "assigned over it");
            Same(new OwnedAssignment(One, Here, Theirs, Other), world.Saved.Single(), "it keeps what to give back, and now says what is Plappy's");
        });
    }

    public static void Deleted() => InWorld(world =>
    {
        world[One, Here] = Theirs;
        world.Assign(One, Here, Ours);
        world.Deleted = Theirs;
        Check(world.TakeBack(One, Here) && world[One, Here] == null && world.Saved.Count == 0, "with the user's collection deleted since, the assignment is taken away");
        world[One, Here] = Other;
        world.Assign(One, Here, Ours);
        Check(!world.Book.TakeBack(One, Here, () => world.Now(One, Here), _ => AssignAnswer.Failed) && world[One, Here] == Ours && world.Saved.Count == 1,
            "any other failure keeps it and the record");
    });

    public static void Failed() => InWorld(world =>
    {
        world.Away = true;
        Check(!world.Assign(One, Here, Ours) && world.Saved.Count == 0, "nothing is assigned while Penumbra can't say what is there");
        world.Away = false;
        Check(!world.Book.Assign(One, Here, Ours, () => (true, Theirs), () => false) && world.Saved.Count == 0, "one Penumbra refuses leaves no record");
    });

    public static void Unsaved()
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try
        {
            // Its folder's name is a file's, so nothing can be written there.
            var file = Path.Combine(folder, "file");
            File.WriteAllText(file, string.Empty);
            var store = new PartnerPresetStore(Path.Combine(file, "partner-presets.json"));
            store.Load();
            var asked = false;
            Check(!new AssignmentBook(store).Assign(One, Here, Ours, () => (true, Theirs), () => asked = true) && !asked && store.Owned.Count == 0 && store.Problem != null,
                "without a record on disk nothing is assigned");
        }
        finally { Directory.Delete(folder, true); }
    }
}
