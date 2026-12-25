using Plappy.Library;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

internal static class PresetScenarios
{
    private static PartnerPreset Named(string name) => new(Guid.NewGuid(), name, null, null, null);

    private static void InFolder(Action<string> scenario)
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try { scenario(folder); }
        finally { Directory.Delete(folder, true); }
    }

    private static PartnerPresetStore Open(string path)
    {
        var store = new PartnerPresetStore(path);
        store.Load();
        return store;
    }

    public static void Names()
    {
        // Instant Edit's own cases.
        foreach (var name in new[] { "Partner One", "Xb Yq", "Partner One-two", "O'neil One", "Abcdefghij Klmnopqrst" })
            Check(PartnerPreset.IsPlayerName(name), $"a player's name: {name}");
        foreach (var name in new[]
                 {
                     "", "Partner", "partner One", "XIVBridgeTest Partner", "A One", "Abcdefghijklmnop One", "Abcdefghijk Klmnopqrst", "Partner O--ne", "Partner O-'ne",
                     "Partner O'-ne", "Partner  One", "Partner One Two", "Partner One-Two", " Partner One",
                 })
            Check(!PartnerPreset.IsPlayerName(name), $"no player's name: \"{name}\"");
    }

    public static void Problems()
    {
        var other = Named("Partner One");
        Same(null, PartnerPreset.Problem("  Partner One ", [], Guid.NewGuid(), "Player One"), "a free name, trimmed");
        Same(PartnerPreset.Yours, PartnerPreset.Problem("player one", [], Guid.NewGuid(), "Player One"), "your own name");
        Same(PartnerPreset.Taken, PartnerPreset.Problem("partner one", [other], Guid.NewGuid(), null), "another preset's name");
        Same(null, PartnerPreset.Problem("Partner One", [other], other.Id, null), "its own name");
        Same(PartnerPreset.FirstLast, PartnerPreset.Problem("Partner", [], Guid.NewGuid(), null), "one name only");
    }

    public static void Store() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "config", "partner-presets.json");
        var store = Open(path);
        Check(store.Presets.Count == 0 && store.Owned.Count == 0 && store.Problem == null && !File.Exists(path), "nothing saved yet");

        var full = new PartnerPreset(Guid.NewGuid(), " Partner One ", new PartnerLink(Guid.NewGuid(), "Mods"), new PartnerLink(Guid.NewGuid(), "Look"), new PartnerLink(Guid.NewGuid(), "Tall"));
        var kept = full with { Name = "Partner One" };
        var second = Named("Partner Two");
        store.Keep(full);
        store.Keep(second);
        Check(store.Presets.SequenceEqual([kept, second]) && Open(path).Presets.SequenceEqual([kept, second]), "saved with every link, the name trimmed");
        kept = kept with { Name = "Partner Three", Design = null };
        store.Keep(kept);
        Check(Open(path).Presets.SequenceEqual([kept, second]), "kept again, it stays in its place");

        var owned = new OwnedAssignment("Partner Two", 40, Guid.NewGuid(), Guid.NewGuid());
        Check(store.Own(owned) && store.Own(new OwnedAssignment("partner two", 40, null, Guid.NewGuid())), "an assignment of Plappy's");
        var again = Open(path);
        Check(again.Owned.SequenceEqual([owned]) && again.Owns("PARTNER TWO", 40) == owned && again.Owns("Partner Two", 41) == null && again.Owns("Partner Three", 40) == null,
            "saved once, as it was first, and found in any case");
        again.Remove(kept.Id);
        again.Remove(Guid.NewGuid());
        Check(Open(path) is var left && left.Presets.SequenceEqual([second]) && left.Owned.SequenceEqual([owned]), "a removed preset, its assignment still there");
        again.Disown("PARTNER two", 41);
        Check(Open(path).Owned.Count == 1, "another world's isn't it");
        again.Disown("PARTNER two", 40);
        Check(again.Owned.Count == 0 && Open(path).Owned.Count == 0, "no longer owned");
        Same(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "no file is left beside it");
    });

    public static void Dropped() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "partner-presets.json");
        var (good, last) = (Guid.NewGuid(), Guid.NewGuid());
        string Preset(string id, string name, string rest = "") => $$"""{ "Id": "{{id}}", "Name": {{name}}{{rest}} }""";
        string New() => Guid.NewGuid().ToString();
        string Assigned(string name, int world) => $$"""{ "Name": "{{name}}", "World": {{world}}, "Previous": null }""";
        File.WriteAllText(path, $$"""
            { "Version": 1, "Presets": [
              {{Preset(good.ToString(), "\" Partner One \"")}},
              { "Name": "Partner Two" },
              {{Preset(Guid.Empty.ToString(), "\"Partner Two\"")}},
              {{Preset("no id", "\"Partner Two\"")}},
              {{Preset(New(), "null")}},
              {{Preset(New(), "\"Partner\"")}},
              {{Preset(New(), "\"partner one\"")}},
              {{Preset(New(), "\"Partner Two\"", """, "Collection": { "Name": "No id" }""")}},
              {{Preset(New(), "\"Partner Two\"", $$""", "Design": { "Id": "{{New()}}" }""")}},
              {{Preset(good.ToString(), "\"Partner Two\"")}},
              3,
              {{Preset(last.ToString(), "\"Partner Two\"", $$""", "Profile": { "Id": "{{New()}}", "Name": "Tall" }, "Later": 1""")}}
            ], "OwnedAssignments": [ {{Assigned("Partner One", 40)}}, {{Assigned("partner one", 40)}}, {{Assigned("Partner One", 41)}}, {{Assigned("", 40)}},
              { "World": 40 }, "Partner Two", 3, null, { "Name": "Partner Two", "World": 40, "Previous": "{{last}}" } ] }
            """);
        var before = File.ReadAllText(path);
        var store = Open(path);
        Same($"Partner One {good}, Partner Two {last}", string.Join(", ", store.Presets.Select(preset => $"{preset.Name} {preset.Id}")), "only what can be used");
        Same($"Partner One 40 , Partner One 41 , Partner Two 40 {last}", string.Join(", ", store.Owned.Select(owned => $"{owned.Name} {owned.World} {owned.Previous}")), "the assignments");
        Check(store.Problem != null && File.ReadAllText(path + ".bak") == before, "the file as it was is kept beside it");

        File.WriteAllText(path, "not json");
        store = Open(path);
        Check(store.Presets.Count == 0 && store.Problem != null && File.ReadAllText(path + ".bak") == "not json", "a broken file is kept too");
        foreach (var empty in new[] { "{}", "null", """{ "Version": 1, "Presets": null, "OwnedAssignments": null }""" })
        {
            File.WriteAllText(path, empty);
            Check(Open(path) is { Presets.Count: 0, Owned.Count: 0, Problem: null }, $"nothing in it: {empty}");
        }

        File.WriteAllText(path, $$"""{ "Version": 1, "Presets": [ {{Preset(good.ToString(), "\"Partner One\"")}} ], "OwnedAssignments": [ {{Assigned("Partner One", 40)}} ] }""");
        var added = Named("Partner Two");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = Open(path);
            store.Keep(added);
            Check(store.Problem != null && store.Presets.SequenceEqual([added]), "a file another program has can't be read, and isn't written over");
            Check(!store.Own(new OwnedAssignment("Partner One", 40, last, good)) && store.Owned.Count == 0, "nor is an assignment kept that isn't on disk");
        }
        Check(store.Own(new OwnedAssignment("Partner One", 40, last, good)), "with the next change it is read");
        store = Open(path);
        Check(store.Problem == null && store.Presets.Select(preset => preset.Id).SequenceEqual([good, added.Id]) && store.Owned.SequenceEqual([new OwnedAssignment("Partner One", 40, null, null)]),
            "what was changed since is put over it, and the assignment that was there is the one that counts");
    });

    public static void Book() => InFolder(folder =>
    {
        var (own, others) = (Path.Combine(folder, "own.json"), Path.Combine(folder, "others.json"));
        var (both, theirs) = (new PartnerPreset(Guid.NewGuid(), "Partner One", null, null, null), new PartnerPreset(Guid.NewGuid(), "Partner Two", null, null, null));
        Open(own).Keep(both);
        var store = Open(others);
        store.Keep(both with { Name = "Partner Three" });
        store.Keep(theirs);
        var book = new PresetBook(own, others);
        Same(both, book.Own.Single(), "Plappy's own");
        Same(theirs, book.Others.Single(), "Instant Edit's, but for the one Plappy has too");
        Same(both, book.Find(both.Id), "of two with one id, Plappy's own");
        Same(theirs, book.Find(theirs.Id), "one of Instant Edit's");
        Same(null, book.Find(Guid.NewGuid()), "one that is gone");
        Same(0, new PresetBook(own, Path.Combine(folder, "none", "others.json")).Others.Count, "without Instant Edit");
    });

    public static void Others() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "partner-presets.json");
        var (id, collection) = (Guid.NewGuid(), Guid.NewGuid());
        var text = $$"""
            {"Version":1,"Presets":[{"Id":"{{id}}","Name":"Partner One","Collection":{"Id":"{{collection}}","Name":"Duo"},"Design":null,"Profile":null},{"Name":"Partner Two"}],"OwnedAssignments":["Partner One"]}
            """;
        File.WriteAllText(path, text);
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            Same(new PartnerPreset(id, "Partner One", new PartnerLink(collection, "Duo"), null, null), PartnerPresetStore.ReadOthers(path).Single(), "Instant Edit's preset, also while it has the file open");
        Check(File.ReadAllText(path) == text && Directory.GetFiles(folder).Length == 1, "its file is only read");
        Same(0, PartnerPresetStore.ReadOthers(Path.Combine(folder, "none", "partner-presets.json")).Count, "a missing file");
        Same(0, PartnerPresetStore.ReadOthers(folder).Count, "a folder");
        foreach (var broken in new[] { "", "{ not json", "[]", "null", """{ "Presets": 3 }""" })
        {
            File.WriteAllText(path, broken);
            Same(0, PartnerPresetStore.ReadOthers(path).Count, $"a broken file: {broken}");
        }
    });
}
