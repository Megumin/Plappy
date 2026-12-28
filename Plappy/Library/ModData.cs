using System.Text.Json;

namespace Plappy.Library;

internal enum GroupKind
{
    Single,
    Multi,
    Combining,
}

/// <summary>One option of a mod (or its default files): game path to the file inside the mod's folder.</summary>
/// <param name="Id">Penumbra's own id for it, which a rename keeps; empty for one without.</param>
internal sealed record ModOption(string Name, int Priority, IReadOnlyDictionary<string, string> Files, string Id = "");

/// <summary>An option group. For a combining group <see cref="Containers"/> are its 2^n combinations, indexed by the picked options' bits.</summary>
/// <param name="Parent">The id of the option it is shown under in Penumbra, or empty.</param>
/// <param name="Title">What Penumbra shows in place of its name, or empty.</param>
internal sealed record ModGroup(string Name, GroupKind Kind, int Priority, ulong Default, IReadOnlyList<ModOption> Options, IReadOnlyList<ModOption> Containers, string Parent = "", string Title = "")
{
    /// <summary>Its name as the user reads it. Settings go by <see cref="Name"/>.</summary>
    public string Shown() => Title.Length > 0 ? Title : Name;

    /// <summary>What holds its files: its options, or a combining group's combinations.</summary>
    public IReadOnlyList<ModOption> Holders() => Kind == GroupKind.Combining ? Containers : Options;

    /// <summary>The options the mod's author picked by default.</summary>
    public List<string> DefaultPicks() => Kind == GroupKind.Single
        ? Options.Count == 0 ? [] : [Options[(int)Math.Min(Default, (ulong)Options.Count - 1)].Name]
        : [.. Options.Where((_, i) => i < 64 && (Default >> i & 1) != 0).Select(option => option.Name)];

    /// <summary>The files the picked options give, the strongest first.</summary>
    public IEnumerable<ModOption> Active(IReadOnlyCollection<string> picks)
    {
        if (Kind == GroupKind.Combining)
        {
            var bits = 0;
            for (var i = 0; i < Options.Count && i < 30; i++)
                if (picks.Contains(Options[i].Name))
                    bits |= 1 << i;
            return bits < Containers.Count ? [Containers[bits]] : [];
        }
        var picked = Options.Where(option => picks.Contains(option.Name));
        return Kind == GroupKind.Single ? picked.Take(1) : picked.OrderByDescending(option => option.Priority);
    }
}

/// <summary>One animation of a pack: the id of the option that turns it on, the pack's name, and the group it is in.</summary>
internal sealed record PackEntry(string Id, string Pack, string Category);

/// <summary>
/// The files of a Penumbra mod, read from its meta.json (file version 4: everything in one file). Nothing is written. No game access: the
/// offline tests compile this file.
/// </summary>
/// <param name="Entry">Set when this is only one animation of a pack: see <see cref="Entries"/>.</param>
internal sealed record ModData(string Folder, string Name, string Author, ModOption Default, IReadOnlyList<ModGroup> Groups, PackEntry? Entry = null)
{
    // Fewer options than this with groups of their own are rather versions or parts of one animation.
    private const int PackSize = 4;

    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>The mod in <paramref name="directory"/>; null for one in a layout older than Penumbra 1.7's.</summary>
    public static ModData? Load(string directory)
    {
        using var stream = File.OpenRead(Path.Combine(directory, "meta.json"));
        using var document = JsonDocument.Parse(stream, Lenient);
        return Read(Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)), document.RootElement);
    }

    public static ModData? Read(string folder, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || Number(root, "FileVersion") != 4)
            return null;
        var groups = new List<ModGroup>();
        if (root.TryGetProperty("Groups", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var node in list.EnumerateArray())
                if (Group(node) is { } group)
                    groups.Add(group);
        var files = root.TryGetProperty("DefaultData", out var data) ? Files(data) : new Dictionary<string, string>();
        return new ModData(folder, Text(root, "Name") is { Length: > 0 } name ? name : folder, Text(root, "Author"), new ModOption("Default", 0, files), groups);
    }

    /// <summary>
    /// The animations of a pack, each as if it were a mod of its own; empty for any other mod. A pack turns each on with an option of a multi
    /// group and has the groups that belong to one under its option. An entry has that option, what is under it, and the groups without
    /// animations that are for all of them, such as one for the sounds. The names of the groups stay, so the collection's settings fit.
    /// </summary>
    public List<ModData> Entries()
    {
        if (Entry != null)
            return [];
        var under = Groups.Where(group => group.Parent.Length > 0).ToLookup(group => group.Parent, StringComparer.OrdinalIgnoreCase);
        if (under.Count == 0)
            return [];
        var top = Groups.Where(group => group.Parent.Length == 0).Select(group => (Group: group, Options: group.Options.Select(option => (Option: option, Under: Under(option))).ToList())).ToList();
        var entries = top.Where(row => row.Group.Kind == GroupKind.Multi).SelectMany(row => row.Options.Select(option => (row.Group, option.Option, option.Under)))
            .Where(row => row.Option.Id.Length > 0 && (Animates(row.Option) || row.Under.Exists(HasAnimation))).ToList();
        // Options named after roles are the halves of one animation.
        if (entries.Count < PackSize || !entries.Exists(entry => entry.Under.Count > 0) || entries.Count(entry => RoleGuess.NamesRole(entry.Option.Name)) * 2 >= entries.Count)
            return [];
        var shared = top.Where(row => !HasAnimation(row.Group) && !row.Options.Exists(option => option.Under.Exists(HasAnimation)))
            .SelectMany(row => row.Options.SelectMany(option => option.Under).Prepend(row.Group)).ToHashSet();
        // What is always on is a part of each, but for the animations in it: those are the pack's own.
        var always = Default with { Files = Default.Files.Where(file => AnimPaths.Parse(file.Key) == null).ToDictionary(file => file.Key, file => file.Value) };
        return [.. entries.Select(entry =>
        {
            var own = entry.Under.Concat(shared).ToHashSet();
            return this with
            {
                Name = entry.Option.Name,
                Default = always,
                Groups = [.. Groups.Where(group => group == entry.Group || own.Contains(group)).Select(group => group == entry.Group ? group with { Options = [entry.Option], Default = 0 } : group)],
                Entry = new PackEntry(entry.Option.Id, Name, entry.Group.Shown()),
            };
        })];

        // Groups can be under options of groups that are under one themselves.
        List<ModGroup> Under(ModOption option)
        {
            var found = new List<ModGroup>();
            var open = new Queue<ModOption>([option]);
            while (open.TryDequeue(out var next))
                foreach (var group in next.Id.Length == 0 ? [] : under[next.Id].Where(group => !found.Contains(group)).ToList())
                {
                    found.Add(group);
                    foreach (var each in group.Options)
                        open.Enqueue(each);
                }
            return found;
        }
    }

    /// <summary>The mod without the animations of its <see cref="Entries"/>, for those that are in none.</summary>
    public ModData Without(List<ModData> entries)
    {
        var (options, groups) = (entries.Select(entry => entry.Entry!.Id).ToHashSet(), entries.SelectMany(entry => entry.Groups).Select(group => group.Name).ToHashSet());
        return this with { Groups = [.. Groups.Select(group => groups.Contains(group.Name) ? group with { Options = [.. group.Options.Where(option => group.Parent.Length == 0 && !options.Contains(option.Id))], Containers = [] } : group)] };
    }

    private static bool Animates(ModOption option) => option.Files.Keys.Any(path => AnimPaths.Parse(path) != null);

    private static bool HasAnimation(ModGroup group) => group.Holders().Any(Animates);

    private static ModGroup? Group(JsonElement node)
    {
        GroupKind? kind = Text(node, "Type") switch
        {
            "Single" or "" => GroupKind.Single,
            "Multi" => GroupKind.Multi,
            "Combining" => GroupKind.Combining,
            _ => null,
        };
        if (kind is not { } known)
            return null;
        var settings = node.TryGetProperty("DefaultSettings", out var picks) && picks.ValueKind == JsonValueKind.Number && picks.TryGetUInt64(out var value) ? value : 0;
        return new ModGroup(Text(node, "Name"), known, Number(node, "Priority"), settings, Options(node, "Options"),
            known == GroupKind.Combining ? Options(node, "Containers") : [], Text(node, "ParentSetting"), Text(node, "DisplayName"));
    }

    private static List<ModOption> Options(JsonElement node, string property)
    {
        var options = new List<ModOption>();
        if (node.TryGetProperty(property, out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var option in list.EnumerateArray())
                options.Add(new ModOption(Text(option, "Name"), Number(option, "Priority"), Files(option), Text(option, "Id")));
        return options;
    }

    private static Dictionary<string, string> Files(JsonElement node)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("Files", out var list) && list.ValueKind == JsonValueKind.Object)
            foreach (var file in list.EnumerateObject())
                if (file.Value.ValueKind == JsonValueKind.String && file.Value.GetString() is { Length: > 0 } local)
                    files[AnimPaths.Normalize(file.Name)] = local;
        return files;
    }

    private static string Text(JsonElement node, string property) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private static int Number(JsonElement node, string property) =>
        node.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;
}
