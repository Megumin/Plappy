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
            Check(book.Problem != null && book.All.Count == 1, "a file another program has can't be read, and isn't written over");
        }
        book.Rename(good, "Morning");
        Same("Morning: ; New: mod b|emote/dance 0 [2 0 1]", Lists(Open(path)), "with the next change it is read, and what was added since put after it");
    });
}
