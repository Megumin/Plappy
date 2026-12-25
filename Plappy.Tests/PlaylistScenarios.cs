using Plappy.Game;
using Plappy.Library;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>The playlists the user saved, and their file.</summary>
internal static class PlaylistScenarios
{
    private static readonly PlaylistEntry Hug = new("mod a|emote/hug", 60, [1, 0]), Three = new("mod b|emote/dance", 0, [2, 0, 1]);

    private static void InFolder(Action<string> scenario)
    {
        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try { scenario(folder); }
        finally { Directory.Delete(folder, true); }
    }

    private static PlaylistBook Open(string path)
    {
        var book = new PlaylistBook(path);
        book.Load();
        return book;
    }

    private static string Lists(PlaylistBook book) => string.Join("; ", book.All.Select(list => $"{list.Name}: {string.Join(", ", list.Entries.Select(entry => $"{entry.AnimationId} {entry.Wait} [{string.Join(' ', entry.Seats)}]"))}"));

    public static void Kept() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "config", "playlists.json");
        var book = Open(path);
        Check(book.All.Count == 0 && book.Problem == null && !File.Exists(path), "nothing saved yet");
        var evening = book.Add(" Evening ", [Hug, Three]);
        var other = book.Add("Other", []);
        Same("Evening: mod a|emote/hug 60 [1 0], mod b|emote/dance 0 [2 0 1]; Other: ", Lists(book), "as they were made, the name trimmed");
        Check(Lists(Open(path)) == Lists(book) && Open(path).Find(evening.Id)!.Entries.SequenceEqual([Hug, Three]), "saved at once, and read again");

        Same(PlaylistBook.Unnamed, book.NameProblem("  "), "no name");
        Same(PlaylistBook.Taken, book.NameProblem(" evening"), "a name another has, in any case");
        Same(null, book.NameProblem("EVENING", evening.Id), "but its own");
        book.Rename(other.Id, " Later ");
        book.Replace(other.Id, [Three]);
        book.Replace(evening.Id, []);
        book.Rename(Guid.NewGuid(), "Nobody");
        Same("Evening: ; Later: mod b|emote/dance 0 [2 0 1]", Lists(Open(path)), "renamed, and other entries put in");
        book.Replace(evening.Id, [Hug, Three, Hug]);
        book.MoveMod("Mod A", "mod c");
        Same("Evening: mod c|emote/hug 60 [1 0], mod b|emote/dance 0 [2 0 1], mod c|emote/hug 60 [1 0]; Later: mod b|emote/dance 0 [2 0 1]", Lists(Open(path)), "along with a mod's folder");
        book.Delete(evening.Id);
        book.Delete(Guid.NewGuid());
        Check(book.Find(evening.Id) == null && Open(path).All.Select(list => list.Id).SequenceEqual([other.Id]), "deleted");
        Same(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "no file is left beside it");
    });

    public static void Alone() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "playlists.json");
        var solo = Hug with { Alone = true };
        Check(solo != Hug && solo == new PlaylistEntry(Hug.AnimationId, 60, [1, 0], true), "one for you alone is another entry");
        var book = Open(path);
        book.Add("Evening", [Hug, solo]);
        Check(Open(path).All.Single().Entries.SequenceEqual([Hug, solo]), "it is saved");
        Same(1, File.ReadAllText(path).Split("\"Alone\"").Length - 1, "and only in the file of an entry that is so: the others are as they always were");
        File.WriteAllText(path, $$"""
            { "Version": 1, "Playlists": [ { "Id": "{{Guid.NewGuid()}}", "Name": "Before", "Entries": [ { "AnimationId": "{{Hug.AnimationId}}", "Wait": 60, "Seats": [1, 0] } ] } ] }
            """);
        Check(Open(path) is { Problem: null, All: [{ Entries: [var old] }] } && old == Hug, "a file from before it reads as it did");
        File.WriteAllText(path, File.ReadAllText(path).Replace("[1, 0]", "[1, 0], \"Alone\": \"yes\""));
        Check(Open(path) is { Problem: not null, All: [{ Entries.Count: 0 }] }, "one that is broken is left out like any other");
    });

    /// <summary>From the playlist to a saved one and back.</summary>
    public static void Requests()
    {
        static string Seats(IEnumerable<PlaylistEntry> entries) => string.Join(", ", entries.Select(entry => $"{string.Join(' ', entry.Seats)}{(entry.Alone ? " alone" : string.Empty)}"));
        static bool Equal(PlayRequest? one, PlayRequest other) => one != null && one.AnimationId == other.AnimationId && one.MyRole == other.MyRole && one.Partners.SequenceEqual(other.Partners) &&
            (one.Picks == null ? other.Picks == null : other.Picks != null && one.Picks.SequenceEqual(other.Picks));

        PlayRequest[] outside =
        [
            new("a", 1, ["ann", null], null),
            new("b", 0, [null, "bea", "ann"], null),
            new("c", 2, ["bea", "ann", null], null),
            new("d", 1, [null, null, null], null),
            new("e", 0, [null], null),
        ];
        var saved = SavedRequests.Save(outside.Select((request, i) => (request, i * 30)));
        Same("1 0, 0 2 1, 2 1 0, 1 0 2 alone, 0", Seats(saved), "you first, then the others as they come: each keeps their place in every entry");
        Same("a 0, b 30, c 60, d 90, e 120", string.Join(", ", saved.Select(entry => $"{entry.AnimationId} {entry.Wait}")), "with the animations and timers");
        for (var i = 0; i < outside.Length; i++)
            Check(Equal(SavedRequests.Load(saved[i], ["ann", "bea"], null), outside[i]), $"{outside[i].AnimationId} is the same again for the same people");
        Check(SavedRequests.Load(saved[1], ["ann"], null) == null, "one for three needs three");
        Check(Equal(SavedRequests.Load(saved[0], ["cat", "ann"], null), new PlayRequest("a", 1, ["cat", null], null)), "one for two takes the first of the others");
        Check(Equal(SavedRequests.Load(saved[3], ["ann", "bea"], null), outside[3]) && Equal(SavedRequests.Load(saved[3], [], null), outside[3]), "the one for you alone stays so, whoever is picked");
        Check(Equal(SavedRequests.Load(saved[3], [], [new CastPick.You()]), outside[3]), "in GPose too, where it waits for the end of it");

        // In GPose: two new ones that look the same, and nobody who is you.
        var (you, copy, actor) = (new CastPick.You(), new CastPick.New(new CastSource(CastKind.You)), new CastPick.Actor(201, 5));
        PlayRequest[] posed = [new("a", 0, new string?[3], [copy, you, copy]), new("b", 0, new string?[2], [actor, copy]), new("c", 0, new string?[1], [you])];
        saved = SavedRequests.Save(posed.Select(request => (request, 0)));
        Same("1 0 2, 1 0, 0", Seats(saved), "by who is picked");
        Check(saved[0].People == null && saved[1].People is [1, 3] && saved[2].People == null, "the second copy is another person, and so is who comes after");
        Check(SavedRequests.Load(saved[0], [], [you, copy, actor]) is { Picks: [CastPick.New, CastPick.You, CastPick.Actor] }, "and for whoever is picked then");
        Check(SavedRequests.Load(saved[1], [], [you, copy, copy, actor]) is { Picks: { } same } && same.SequenceEqual(posed[1].Picks!), "without you in it, as it was");
        Check(SavedRequests.Load(saved[1], [], [you, copy, actor]) == null && SavedRequests.Needs(saved[1]) == 4, "which needs all four");
        Check(!SavedRequests.WithYou(saved[1]) && SavedRequests.Load(saved[1], ["ann", "bea", "cat"], null) == null, "and is nothing for outside GPose");
        Check(SavedRequests.Save([(posed[1], 0)]) is [{ People: null, Seats: [0, 1] }], "in a list without you at all, the first one picked is the first person");
        Check(SavedRequests.Load(saved[0], ["ann", "bea"], [you, copy]) == null, "the partners from outside don't count there");
        Check(Equal(SavedRequests.Load(saved[2], [], null), new PlayRequest("c", 0, [null], null)), "one with one role is for you, there or outside");
    }

    /// <summary>With others in every entry, they come back as they were.</summary>
    public static void People() => InFolder(folder =>
    {
        PlayRequest[] queued = [new("solo", 1, [null, null, null], null), new("a", 0, [null, "ann"], null), new("b", 0, [null, "bea"], null), new("c", 1, ["bea", null, "ann"], null)];
        var saved = SavedRequests.Save(queued.Select(request => (request, 60)));
        Check(saved[0] is { Alone: true, People: null } && saved[1].People == null && saved[2].People is [0, 2] && saved[3].People == null, "only one that skips a person says who it is for");
        Same("1, 2, 3, 3", string.Join(", ", saved.Select(SavedRequests.Needs)), "how many people each needs");

        var path = Path.Combine(folder, "playlists.json");
        Open(path).Add("Evening", saved);
        var read = Open(path).All.Single().Entries;
        Check(read.SequenceEqual(saved) && saved[2] != saved[2] with { People = null }, "it is saved");
        Same(1, File.ReadAllText(path).Split("\"People\"").Length - 1, "and only in the file of the one that needs it");
        for (var i = 0; i < queued.Length; i++)
            Check(SavedRequests.Load(read[i], ["ann", "bea"], null) is { } request && request.MyRole == queued[i].MyRole && request.Partners.SequenceEqual(queued[i].Partners), $"{queued[i].AnimationId} is the same again");
        Check(SavedRequests.Load(read[1], ["ann"], null) is { Partners: [null, "ann"] } && SavedRequests.Load(read[2], ["ann"], null) == null, "with one partner, only what is for the first one");

        string With(string people) => $$"""{ "Playlists": [ { "Id": "{{Guid.NewGuid()}}", "Name": "A", "Entries": [ { "AnimationId": "a", "Wait": 60, "Seats": [1, 0], "People": {{people}} } ] } ] }""";
        foreach (var good in new[] { "null", "[0, 1]", "[0, 2]", "[1, 5]" })
        {
            File.WriteAllText(path, With(good));
            Check(Open(path) is { Problem: null, All: [{ Entries.Count: 1 }] }, $"it can be read: {good}");
        }
        foreach (var bad in new[] { "[]", "[0]", "[0, 1, 2]", "[1, 1]", "[2, 0]", "[-1, 0]", "3" })
        {
            File.WriteAllText(path, With(bad));
            Check(Open(path) is { Problem: not null, All: [{ Entries.Count: 0 }] }, $"it is left out: {bad}");
        }
    });

    public static void Broken() => InFolder(folder =>
    {
        var path = Path.Combine(folder, "playlists.json");
        var (good, last) = (Guid.NewGuid(), Guid.NewGuid());
        const string hug = """{ "AnimationId": "mod a|emote/hug", "Wait": 60, "Seats": [1, 0] }""";
        string List(string id, string name, string entries, string rest = "") => $$"""{ "Id": "{{id}}", "Name": {{name}}, "Entries": {{entries}}{{rest}} }""";
        File.WriteAllText(path, $$"""
            { "Version": 1, "Playlists": [
              {{List(good.ToString(), "\" Evening \"", $$"""
                [ {{hug}}, 3, null, {}, { "AnimationId": "", "Wait": 1, "Seats": [0] }, { "AnimationId": "x", "Wait": -1, "Seats": [0] }, { "AnimationId": "x", "Wait": 86401, "Seats": [0] },
                  { "AnimationId": "x", "Wait": 1 }, { "AnimationId": "x", "Wait": 1, "Seats": [] }, { "AnimationId": "x", "Wait": 1, "Seats": [0, 0] }, { "AnimationId": "x", "Wait": 1, "Seats": [0, 2] },
                  { "AnimationId": "x", "Wait": "soon", "Seats": [0] }, { "AnimationId": "y", "Wait": 86400, "Seats": [0], "Later": { "a": 1 } } ]
                """)}},
              {{List("no id", "\"A\"", "[]")}}, {{List(Guid.Empty.ToString(), "\"A\"", "[]")}}, {{List(good.ToString(), "\"A\"", "[]")}},
              {{List(Guid.NewGuid().ToString(), "\" \"", "[]")}}, {{List(Guid.NewGuid().ToString(), "null", "[]")}}, {{List(Guid.NewGuid().ToString(), "\"A\"", "7")}}, 3, null,
              {{List(last.ToString(), "\"Last\"", "[]", ", \"Colour\": \"red\"")}}
            ], "Later": 1 }
            """);
        var before = File.ReadAllText(path);
        var book = Open(path);
        Same("Evening: mod a|emote/hug 60 [1 0], y 86400 [0]; Last: ", Lists(book), "only what can be used, also with fields from later");
        Check(book.Problem != null && File.ReadAllText(path + ".bak") == before, "the file as it was is kept beside it");
        book.Add("New", [Hug]);
        Check(book is { Saved: true, Problem: not null } && Open(path).All.Count == 3, "which is still to be known after a save that went well");

        File.WriteAllText(path, $$"""{ "Version": 2, "Later": [], "Playlists": [ {{List(good.ToString(), "\"Evening\"", $"[ {hug} ]", ", \"Later\": 1")}} ] }""");
        Check(Open(path) is { Problem: null, All: [{ Entries.Count: 1 }] }, "fields it doesn't know are no problem");
        foreach (var broken in new[] { "not json", "", "[]", """{ "Playlists": 3 }""" })
        {
            File.WriteAllText(path, broken);
            book = Open(path);
            Check(book.All.Count == 0 && book.Problem != null && File.ReadAllText(path + ".bak") == broken, $"a broken file is kept too: {broken}");
        }
        book.Add("New", [Hug]);
        Same("New: mod a|emote/hug 60 [1 0]", Lists(Open(path)), "and a new one takes its place");
        foreach (var empty in new[] { "{}", "null", """{ "Version": 1, "Playlists": null }""" })
        {
            File.WriteAllText(path, empty);
            Check(Open(path) is { All.Count: 0, Problem: null }, $"nothing in it: {empty}");
        }

        File.WriteAllText(path, $$"""{ "Version": 1, "Playlists": [ {{List(good.ToString(), "\"Evening\"", "[]")}} ] }""");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            book = Open(path);
            book.Add("New", [Three]);
            Check(book is { Problem: not null, Saved: false, All.Count: 1 }, "a file another program has can't be read, and isn't written over");
        }
        book.Rename(good, "Morning");
        Check(book is { Problem: null, Saved: true }, "until it can");
        Same("Morning: ; New: mod b|emote/dance 0 [2 0 1]", Lists(Open(path)), "with the next change it is read, and what was added since put after it");
    });
}
