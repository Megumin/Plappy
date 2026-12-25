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

        /// <summary>What was on disk as Penumbra was last asked to assign.</summary>
        public IReadOnlyList<OwnedAssignment> Before { get; private set; } = [];

        /// <summary>As after a restart: only what is on disk.</summary>
        public AssignmentBook Book { get; private set; } = Open(Path.Combine(folder, "partner-presets.json"));

        public IReadOnlyList<OwnedAssignment> Saved => Load(path).Owned;

        public Guid? this[string name, ushort world]
        {
            get => assigned.TryGetValue((name, world), out var collection) ? collection : null;
            set
            {
                if (value is { } collection)
                    assigned[(name, world)] = collection;
                else
                    assigned.Remove((name, world));
            }
        }

        public void Restart() => Book = Open(path);

        public bool Assign(string name, ushort world, Guid collection) =>
            Book.Assign(name, world, () => Away ? (false, null) : (true, this[name, world]), () => Set(name, world, collection));

        /// <summary>The partner of this name leaves, or another one that passes for it.</summary>
        public bool TakeBack(string name, ushort world) => Book.TakeBack(name, world, previous => Set(name, world, previous));

        public bool Set(string name, ushort world, Guid? collection)
        {
            Before = Saved;
            if (Away)
                return false;
            this[name, world] = collection;
            return true;
        }

        private static AssignmentBook Open(string path) => new(Load(path));

        private static PartnerPresetStore Load(string path)
        {
            var store = new PartnerPresetStore(path);
            store.Load();
            return store;
        }
    }

    private static void InWorld(Action<World> scenario)
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try { scenario(new World(folder)); }
        finally { Directory.Delete(folder, true); }
    }

    public static void Taken()
    {
        foreach (var previous in new Guid?[] { null, Theirs, Guid.Empty })
            InWorld(world =>
            {
                world[One, Here] = previous;
                Check(world.Assign(One, Here, Ours) && world[One, Here] == Ours, $"assigned over {previous}");
                Same(new OwnedAssignment(One, Here, previous), world.Before.SingleOrDefault(), "on disk before Penumbra was asked, with what to give back");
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
        Check(world.Assign("partner one", Here, Other) && world[One, Here] == Ours, "assigned over the one left standing");
        Same(new OwnedAssignment(One, Here, Theirs), world.Saved.Single(), "what is given back is still the user's, not Plappy's own");
        world.Away = true;
        Check(!world.Assign(One, Here, Other) && world.Saved.Count == 1, "one that fails over it keeps the record: the old one still stands");
        world.Away = false;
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
        Check(world.Saved.SequenceEqual([new OwnedAssignment(One, Here, Theirs), new OwnedAssignment(One, There, Other)]), "one name on two worlds is two records");
        Check(world.TakeBack(One, There) && world[One, There] == Other && world[One, Here] == Ours, "one is given back without the other");
        Same(new OwnedAssignment(One, Here, Theirs), world.Saved.Single(), "whose record stays");
    });

    public static void Failed() => InWorld(world =>
    {
        world.Away = true;
        Check(!world.Assign(One, Here, Ours) && world.Saved.Count == 0, "nothing is assigned while Penumbra can't say what is there");
        world.Away = false;
        Check(!world.Book.Assign(One, Here, () => (true, Theirs), () => false) && world.Saved.Count == 0, "one Penumbra refuses leaves no record");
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
            Check(!new AssignmentBook(store).Assign(One, Here, () => (true, Theirs), () => asked = true) && !asked && store.Owned.Count == 0 && store.Problem != null,
                "without a record on disk nothing is assigned");
        }
        finally { Directory.Delete(folder, true); }
    }
}
