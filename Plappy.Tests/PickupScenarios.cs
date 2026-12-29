using System.Text.Json;
using Plappy.Library;
using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>Mods laid out like real ones the scan once missed or got wrong.</summary>
internal static class PickupScenarios
{
    private static readonly PeopleHint Two = new(true, 2), Three = new(true, 3);

    private static ModData Named(string name, string files, params string[] groups) => ModData.Read(name, JsonDocument.Parse($$"""
        { "FileVersion": 4, "Name": "{{name}}", "DefaultData": { "Files": { {{files}} } }, "Groups": [ {{string.Join(", ", groups)}} ] }
        """).RootElement)!;

    private static string Group(string name, params string[] options) => $$"""{ "Name": "{{name}}", "Type": "Single", "Options": [ {{string.Join(", ", options)}} ] }""";

    private static string Option(string name, params string[] files) => $$"""{ "Name": "{{name}}", "Files": { {{string.Join(", ", files)}} } }""";

    /// <summary>Animations as "Top=dance01 + Bottom=dance02(dance02,dance03)", one per line.</summary>
    private static string Said(IEnumerable<PairAnimation> found) => string.Join("; ", found.Select(animation => string.Join(" + ", animation.Roles.Select(role =>
        $"{role.Name}={Short(role.Key)}{(role.Variants.Count > 1 ? $"({string.Join(',', role.Variants.Select(Short))})" : "")}"))));

    private static string Short(string key) => key[(key.LastIndexOf('/') + 1)..];

    public static void Folders()
    {
        Same(new PeopleHint(true, 2), PeopleHint.Of("Animations/Sex/2P/Hug", PeopleHint.Default), "a folder for two");
        Same(new PeopleHint(true, 3), PeopleHint.Of("Animations/2P/3p extras/Hug", PeopleHint.Default), "the innermost folder counts");
        Same(new PeopleHint(false, 0), PeopleHint.Of("Animations/Sex/1P/Hug", PeopleHint.Default), "one person");
        Same(null, PeopleHint.Of("Animations/Idles/Hug 2P", PeopleHint.Default), "the mod's own name is no folder");
        Same(null, PeopleHint.Of("Animations/12P/X2P/Hug", PeopleHint.Default), "only as a word");
        Same(null, PeopleHint.Of("Hug", PeopleHint.Default), "no folder");
        Same(null, PeopleHint.Of(null, PeopleHint.Default), "a mod Penumbra doesn't know");
        Same(null, PeopleHint.Of("Sex/2P/Hug", ""), "folders turned off");
        Same(new PeopleHint(true, 0), PeopleHint.Of("Poses/Couples (new)/Hug", "#P, Couples"), "a folder of the user's own, without a number");
        Same(new PeopleHint(true, 4), PeopleHint.Of("Poses/Group of 4/Hug", "Couples, Group of #"), "or with one");

        var chosen = new Dictionary<string, int> { ["Idles"] = 1, ["Sex"] = 0 };
        Same(new PeopleHint(false, 0), PeopleHint.Of("Idles/Standing/Hug", PeopleHint.Default, chosen), "a folder the user said is for one, and what's inside");
        Same(new PeopleHint(true, 3), PeopleHint.Of("Sex/3P/Hug", PeopleHint.Default, chosen), "a folder further in counts more");
        Same(new PeopleHint(true, 0), PeopleHint.Of("Sex/Hug", "", chosen), "partners, without a number");
        Same(null, PeopleHint.Of("Other/Idles/Hug", PeopleHint.Default, chosen), "the path from the top, not the name");

        var dance = Named("Hips", $"{Pap("emote/dance01", "a.pap")}, {Pap("emote/dance02", "b.pap")}");
        Check(RoleGuess.Find(dance) is [{ Paired: false, Roles.Count: 1 }, { Paired: false, Roles.Count: 1 }], "a solo dance on two emotes stays under the others");
        Same("Role 1=dance01 + Role 2=dance02", Said(RoleGuess.Find(dance, Two)), "in a folder for two it is one for two");
        Check(RoleGuess.Find(Named("Front hug", Pap("emote/pose01_loop", "1.pap")), new PeopleHint(false, 0)) is [{ Paired: false }], "a folder for one counts more than the name");
        var dad = Named("[K] Be Home Soon, Dad! (GSit 2 & 3)", $"{Pap("emote/j_pose02_loop", "a.pap")}, {Pap("emote/j_pose03_loop", "b.pap")}");
        Same("Role 1=j_pose02 + Role 2=j_pose03", Said(RoleGuess.Find(dad, Two)), "a name that says nothing");
        Check(RoleGuess.Find(dad).TrueForAll(animation => !animation.Paired), "and without the folder no pair");
    }

    public static void SoloWords()
    {
        string Start(string key) => Pap(key, "a.pap");
        Check(RoleGuess.Find(Named("Blood Pop", "", Group("Dance", Option("Hands Behind Back", Start("emote/dance16"))), Group("Step", Option("Hands Behind Back", Start("emote/dance_male"))))).TrueForAll(animation => !animation.Paired), "where a hand is names no partner");
        Check(RoleGuess.Find(Named("Fussy", "", Group("Hair Fuss Position A", Option("Ears On", Start("emote/pose02_loop"))))) is [{ Paired: false }], "one role and no word of another is no half");
        Check(RoleGuess.Find(Named("Curious Princess", Start("emote/pose06_loop"))) is [{ Paired: false }], "a princess alone");
        foreach (var name in new[] { "Self Spank", "Dildo Riding", "Fuck Machine", "Solo lap dance" })
            Check(RoleGuess.Find(Named(name, Start("emote/pose06_loop"))) is [{ Paired: false }], $"{name} has no other actor");
        Check(RoleGuess.Find(Named("Dildo Riding", "", Group("Roles", Option("Top", Pap("emote_sp/sp10", "a.pap")), Option("Bottom", Pap("emote_sp/sp10", "b.pap")))))
            is [{ Paired: true, Roles.Count: 2 }], "a prop doesn't discount two actual roles");
        Check(RoleGuess.Find(Named("Throat", "", Group("Giver", Option("On", Start("emote/j_pose01_loop"))), Group("Receiver", Option("On", Start("emote/j_pose02_loop"))))) is [{ Paired: true, Roles.Count: 2 }], "a group for each of two is a pair");
    }

    public static void OneEmote()
    {
        var mod = Named("[B] Couple Cuddle", $"{Pap("emote/pose06_loop", "m.pap")}, {Pap("emote/pose06_loop", "m.pap", "c0701")}, {Pap("emote/pose06_loop", "f.pap", "c0201")}, {Pap("emote/pose06_loop", "f.pap", "c0801")}");
        var found = RoleGuess.Find(mod, Two);
        Same("Male=pose06 + Female=pose06", Said(found), "a clip for men and one for women are two people");
        Check(found[0].Roles is [{ Female: false }, { Female: true }], "each held to its own");
        foreach (var race in new[] { "c0101", "c0801" })
            Same(@"C:\M\m.pap, C:\M\f.pap", string.Join(", ", found[0].Roles.Select(role => OptionPick.Files(mod, @"C:\M", role, Race.Of(race)!, null, null)?.Main)), $"whoever plays it, {race}");
        Same(1, RoleGuess.Find(mod, Two, _ => "same").Single().Roles.Count, "the same clip under two names is one role");
        Same(1, RoleGuess.Find(Named("Couple Cuddle Top", $"{Pap("emote/pose06_loop", "m.pap")}, {Pap("emote/pose06_loop", "f.pap", "c0201")}"), Two).Single().Roles.Count, "one side by its name has a clip per body");

        // Two male paths alone only show a choice by race. The files themselves can tell a different story.
        foreach (var (name, key) in new[] { ("[N] Roe Riding [CheerOn]", "emote_sp/sp10"), ("[N] Roe Riding Loop [CheerJump]", "emote_sp/sp12") })
        {
            mod = Named(name, $"{Pap(key, "all.pap")}, {Pap(key, "roe.pap", "c0901")}");
            found = RoleGuess.Find(mod, Two);
            Check(found is [{ Paired: true, Roles: [{ Female: null }] }], $"{name}: a clip per race is one role");
            Same(@"C:\M\roe.pap", OptionPick.Files(mod, @"C:\M", found[0].Roles[0], Race.Of("c0901")!, null, null)?.Main, $"{name}: a Roegadyn's own");
            foreach (var race in new[] { "c0101", "c0701", "c0801", "c0201" })
                Same(@"C:\M\all.pap", OptionPick.Files(mod, @"C:\M", found[0].Roles[0], Race.Of(race)!, null, null)?.Main, $"{name}: {race} gets the other");
            ClipTiming Timed(string file) => new(10, file == "roe.pap" ? (ushort)901 : (ushort)801);
            var pair = RoleGuess.Find(mod, null, file => file, Timed).Single();
            Check(pair is { Paired: true, Roles.Count: 2 }, "different actors in the headers");
            foreach (var race in Race.All)
                Same(@"C:\M\roe.pap, C:\M\all.pap", string.Join(", ", pair.Roles.Select(role => OptionPick.Files(mod, @"C:\M", role.Clone(), race, null, null)?.Main)), "each follows the right path, also on a clone");
            Same(1, RoleGuess.Find(mod, null, file => file, f => Timed(f) with { Model = 901 }).Single().Roles.Count, "same body");
            Same(1, RoleGuess.Find(mod, null, file => file, f => Timed(f) with { Seconds = f[0] }).Single().Roles.Count, "different lengths");
            Same(1, RoleGuess.Find(mod with { Name = "Solo dance" }, null, file => file, Timed).Single().Roles.Count, "model and duration alone cannot name roles");
            Same(1, RoleGuess.Find(mod, PeopleHint.Holding(1), file => file, Timed).Single().Roles.Count, "one-person override with different models");
        }

        Same("Partner F=j_pose01 + Partner M=j_pose01", Said(RoleGuess.Find(Named("Dinner", "", Group("Actors", Option("F", Pap("emote/j_pose01_loop", "f.pap")), Option("M", Pap("emote/j_pose01_loop", "m.pap")))), Two)), "actors by sex as before");
    }

    public static void SharedEmote()
    {
        const string key = "emote/j_pose01_loop", group = "Animations";
        string Side(string option) => Option(option, Pap(key, option + "-m.pap"), Pap(key, option + "-f.pap", "c0801"));
        var choices = new[] { "F", "M", "F (no sounds)", "M (no sounds)" };
        var mod = Named("[Luci] Held Close", "", Group(group, [.. choices.Select(Side)]).Replace("Single", "Multi"));
        var found = RoleGuess.Find(mod, null, file => file[..1] + file[^5]);
        Same("Partner F=j_pose01 + Partner M=j_pose01", Said(found), "two options supplying different roles on the very same emote");
        Check(found.Single().Paired && found.Single().Id == $"{mod.Folder}|emote/j_pose01", "the emote keeps its id");
        foreach (var race in Race.All)
            for (var mask = -1; mask < 16; mask++)
            {
                var on = choices.Where((_, i) => mask >= 0 && (mask & 1 << i) != 0).ToList();
                var current = mask < 0 ? null : new Dictionary<string, List<string>> { [group] = on };
                var files = found[0].Roles.Select(role => OptionPick.Files(mod, @"C:\M", role, race, null, current)!).ToList();
                Check(files.All(file => file?.Key == key) && files[0].Picked.StartsWith("Animations: F") && files[1].Picked.StartsWith("Animations: M")
                    && files.All(file => !on.Any(name => name[0] == file.Picked[12]) || on.Contains(file.Picked[12..])),
                    $"both roles keep their own sound choices on {race.Code}, mask {mask}");
            }
        Same(1, RoleGuess.Find(mod, null, _ => "same").Single().Roles.Count, "two labels for the same motion");
        Same(1, RoleGuess.Find(mod, null, _ => null).Single().Roles.Count, "unreadable paths can't establish two motions");
        Same(1, RoleGuess.Find(mod, null, f => f.EndsWith("-m.pap") ? "shared" : f).Single().Roles.Count, "the roles coincide on one body");
        Same(1, RoleGuess.Find(mod, PeopleHint.Holding(1)).Single().Roles.Count, "the user's solo folder wins");
        Same(1, RoleGuess.Find(Named("Idle", "", Group(group, Option("F", Pap(key, "f.pap", "c0801")), Option("M", Pap(key, "m.pap"))))).Single().Roles.Count,
            "a file per body without a choice for the same body");
        Same(1, RoleGuess.Find(Named("Side", "", Group("Back Actor", Side("F"), Side("M")))).Single().Roles.Count, "two bodies for one named actor");
        var held = found[0].Roles[0];
        Same(@"C:\M\F-m.pap", OptionPick.Files(mod, @"C:\M", held, Race.Of("c0801")!, null, null, path => path.EndsWith("-m.pap"))?.Main,
            "a missing body file falls back within the chosen role");
        Check(OptionPick.Files(mod, @"C:\M", held, Race.Of("c0801")!, null, null, path => path.StartsWith(@"C:\M\M")) == null,
            "a missing role never borrows the other side");
        var off = held.Clone();
        off.Options[group] = [];
        Check(OptionPick.Files(mod, @"C:\M", off, Race.Of("c0801")!, null, null) == null, "an explicitly disabled group stays off");
    }

    public static void Timing()
    {
        string Seat(int n, string file) => Pap($"emote/j_pose{n:00}_loop", file + ".pap");
        var mod = Named("A moment", $"{Seat(1, "a")}, {Seat(2, "b")}");
        ClipTiming Loop(string file) => new(4, 801);
        Check(RoleGuess.Find(mod, null, file => file, Loop) is [{ Paired: true, Roles.Count: 2 }], "different motions on synchronised seats");
        Check(RoleGuess.Find(mod, null, file => file, file => file[0] == 'a' ? Loop(file) : default).TrueForAll(a => !a.Paired), "no timing is no evidence");
        Check(RoleGuess.Find(mod, null, file => file, file => new(file[0], 801)).TrueForAll(a => !a.Paired), "different lengths");
        Check(RoleGuess.Find(mod, null, _ => "copy", Loop) is [{ Paired: false }], "a copied loop");
        var idles = Named("Idle", $"{Pap("emote/pose01_loop", "a.pap")}, {Pap("emote/pose02_loop", "b.pap", "c0801")}");
        Check(RoleGuess.Find(idles, null, file => file, Loop).TrueForAll(a => !a.Paired), "same-length standing idles");

        var speeds = Named("Couple", string.Join(", ", Enumerable.Range(1, 4).Select(n => Seat(n, n.ToString()))));
        Same("Role 1=j_pose01 + Role 2=j_pose04; Role 1=j_pose02 + Role 2=j_pose03",
            Said(RoleGuess.Find(speeds, null, file => file, file => new(file[0] is '1' or '4' ? 3 : 5, 801))), "speeds can be in opposite orders");
        var copies = RoleGuess.Find(speeds, null, file => file[0] is '1' or '2' ? "a" : file[0] == '3' ? "b" : "padded",
            file => new ClipTiming(file[0] is '1' or '2' ? 3 : 5, 801) { Unpadded = file[0] == '4' ? "b" : null });
        Check(copies is [{ Roles: [{ Variants.Count: 2 }, { Variants.Count: 2 }] }], "a pair of copied slots at each speed is not two pairs");
        var mixed = Named("Bench hug", $"{Seat(1, "a")}, {Seat(2, "b")}, {Pap("emote/dance01", "a.pap")}, {Pap("emote/dance02", "c.pap")}");
        Same(2, RoleGuess.Find(mixed, null, file => file, Loop).Count, "a common top across two postures does not make a threesome");

        var crossed = Named("Riding", string.Join(", ", Seat(1, "m"), Seat(2, "f"),
            Pap("emote/j_pose01_loop", "bad.pap", "c0501"), Pap("emote/j_pose02_loop", "m.pap", "c0201")));
        var pair = RoleGuess.Find(crossed, null, f => f == "bad.pap" ? null : f, f => new(4, f[0] == 'm' ? (ushort)101 : (ushort)801)).Single();
        foreach (var race in Race.All)
            Same(@"C:\M\m.pap, C:\M\f.pap", string.Join(", ", pair.Roles.Select(role => OptionPick.Files(crossed, @"C:\M", role, race, null, null)!.Main)),
                "ignore the broken file and the stray copy on the partner's slot");
    }

    public static void Catalogues()
    {
        string Item(string title, string name) => Option(title, Pap("emote/dance01", name + "-a.pap"), Pap("emote/dance02", name + "-b.pap"));
        var items = Enumerable.Range(1, 14).Select(i => Item($"{i:000} [Dom&Sub] Entry", i.ToString())).ToList();
        items.Add(Item("015 [Solo] Two dances", "solo"));
        items.Add(Option("016 [Dom&Sub] Alias", Pap("emote/dance01", "copy.pap"), Pap("emote/dance02", "copy.pap")));
        var mod = Named("Library", "", Group("Choices", [.. items]).Replace("Single", "Multi"),
            Group("017. Hug", Option("Hugger", Pap("emote/dance01", "hug.pap")), Option("Hugged", Pap("emote/dance01", "other.pap"))));
        var all = RoleGuess.Find(mod, null, file => file);
        var pairs = all.Where(a => a.Paired).ToList();
        Same(15, pairs.Count, "all independent numbered choices, excluding solos and copies");
        Same(15, pairs.DistinctBy(a => a.Id).Count(), "reused slots still have distinct ids");
        var current = new Dictionary<string, List<string>> { ["Choices"] = ["015 [Solo] Two dances"] };
        var singles = all.Where(a => !a.Paired).ToList();
        Check(singles.Count == 2 && singles.All(single => OptionPick.Files(mod, @"C:\M", single.Roles[0], Race.Of("c0801")!, null, current)!.Picked.Contains("[Solo]")),
            "solo choices sharing an emote are still accessible");
        foreach (var pair in pairs)
        {
            var files = pair.Roles.Select(role => OptionPick.Files(mod, @"C:\M", role, Race.Of("c0801")!, null, current)!).ToList();
            Check(files.Count == 2 && files[0].Main != files[1].Main && files.All(file => file.Picked.StartsWith("017. Hug") || pair.Name.EndsWith(file.Picked[9..])),
                $"both roles come from {pair.Name}");
        }
        Check(RoleGuess.Find(mod, PeopleHint.Holding(1)).TrueForAll(a => !a.Paired), "a solo override wins over the catalogue");
        var store = new LibraryStore("unused.json");
        store.SetFound(pairs, new Dictionary<string, ModWords> { [mod.Folder] = ModWords.Of(mod, null) });
        Same(1, store.View(LibraryView.Pairs, null, "Hugger").Count, "unrelated entries that share the same key stay out of searches");
        Same(0, store.View(LibraryView.Pairs, null, "Solo").Count, "the unused solo option stays out of the partner search");

        string Seat(int n) => Pap($"emote/j_pose{n:00}_loop", $"{n}.pap");
        var seats = Named("Seats", "", Group("Set A", Option("001 [Dom&Sub] A (Dom-GSit2/Sub-GSit1)", Seat(1), Seat(2))),
            Group("Set B", Option("001 [Dom&Sub] B (Dom-GSit3/Sub-GSit1,2)", Seat(1), Seat(2), Seat(3)),
                Option("002 [Dom&Sub] New", Seat(1), Seat(2))));
        var positions = RoleGuess.Find(seats, null, f => f, _ => new ClipTiming(4, 801));
        Same(4, positions.DistinctBy(a => a.Id).Count(), "two groups may restart the numbering");
        Same("Sub=j_pose01 + Dom=j_pose02; Sub=j_pose01 + Dom=j_pose03; Sub=j_pose02 + Dom=j_pose03; Role 1=j_pose01 + Role 2=j_pose02",
            Said(positions), "the option names the slots, including the side with variants");

        var groups = Named("Groups", "", Group("Acts",
            Option("1. [Dom-2&Sub] A (Doral-Gsit1/Dpussy-Gsit2/Sub-Gsit3)", Seat(1), Seat(2), Seat(3)),
            Option("2. [Dom&Sub-3] B (Dom-Gsit1/SubL-Gsit2,SubM-Gsit3,SubR-Gsit4)", Seat(1), Seat(2), Seat(3), Seat(4))));
        var actors = RoleGuess.Find(groups, null, f => f);
        Same("Dom (oral)=j_pose01 + Dom (vaginal)=j_pose02 + Sub=j_pose03; Dom=j_pose01 + SubL=j_pose02 + SubM=j_pose03 + SubR=j_pose04",
            Said(actors), "individually named slots tell who does what, even if a number only counts one side");
        Same(1, RoleGuess.Find(groups, Three, f => f).Count(a => a.Paired), "the folder can still constrain the number of people");
        var damaged = Named("Pack", "", Group("Set", Option("1. [Dom&Sub] A (Dom-Gsit1/Sub-Gsit2)", Seat(1), Seat(2), Seat(3)),
            Option("2. [Dom&Sub] B", Seat(1), Seat(2), Pap("emote/j_pose02_loop", "3.pap", "c0801"))));
        var repaired = RoleGuess.Find(damaged, null, f => f == "3.pap" ? null : f).Where(a => a.Paired).ToList();
        Same(2, repaired.Count, "a broken extra slot and an absent body variant don't hide intact pairs");
        Check(repaired.All(a => OptionPick.Files(damaged, @"C:\M", a.Roles[1], Race.Of("c0801")!, null, null)?.Main == @"C:\M\2.pap"),
            "only a readable clip of the specified role");
        var bodies = Named("Sets", "", Group("Animations",
            Option("1. [Dom&Sub-BigxF] Same slot", Pap("emote/dance01", "a.pap"), Pap("emote/dance01", "b.pap", "c0901")),
            Option("2. [Dom&Sub-BigxF] Two speeds", Pap("emote/dance01", "a.pap"), Pap("emote/dance01", "b-copy.pap", "c0901"),
                Pap("emote/dance02", "b.pap"), Pap("emote/dance03", "c.pap"), Pap("emote/dance04", "d.pap")),
            Option("3. Lap dog", Seat(1), Pap("emote/j_pose02_loop", "b.pap", "c0901"))));
        var byBody = RoleGuess.Find(bodies, null, f => f, f => new(f[0] is 'c' or 'd' ? 10 : 30, f[0] is 'b' or 'd' ? (ushort)901 : (ushort)801));
        Same(3, byBody.Count(a => a.Paired), "two speeds, one shared slot and no extra pair from per-race alternatives");
        foreach (var pair in byBody.Where(a => a.Paired))
        {
            var picked = pair.Roles.Select(role => OptionPick.Files(bodies, @"C:\M", role, Race.Of("c0901")!, null, null)!.Main).ToList();
            Check(picked is [@"C:\M\b.pap", @"C:\M\a.pap"] or [@"C:\M\d.pap", @"C:\M\c.pap"], "avoid a copy of the partner on the other slot");
        }

        var sizes = Named("Cuddles", "", Group("My size", Option("Hugging a small partner", Seat(1), Seat(2)),
            Option("Hugging a large partner", Seat(1), Seat(2))));
        Check(RoleGuess.Find(sizes) is [{ Paired: false, Roles: [{ Variants.Count: 2 }] }], "the other side uses a vanilla pose");
        string Repeated(string name, string file) => Group(name, Option("Seat", Pap("emote/j_pose01_loop", file)), Option("Other", Pap("emote/j_pose02_loop", file)));
        var pack = Named("Friendship", "", Repeated("A", "a.pap"), Repeated("B cuddle", "b.pap"), Repeated("B solo", "solo.pap"));
        var together = RoleGuess.Find(pack, null, file => file, _ => new(4, 801)).Single();
        Check(together is { Paired: true, Roles: [{ Variants.Count: 2 }, { Variants.Count: 2 }] }, "two actors repeated on the same emotes");
        Same(@"C:\M\a.pap, C:\M\b.pap", string.Join(", ", together.Roles.Select(role => OptionPick.Files(pack, @"C:\M", role, Race.Of("c0801")!, null, null)?.Main)),
            "only the pair, excluding the solo choices");
        var named = Named("Alice and Bob hug", "", Group("Chair", Option("Alice", Pap("emote/s_pose01_loop", "a.pap")), Option("Bob", Pap("emote/s_pose01_loop", "b.pap"))),
            Group("Floor", Option("Fast Alice", Pap("emote/j_pose02_loop", "fa.pap")), Option("Fast Bob", Pap("emote/j_pose02_loop", "fb.pap"))));
        Same("Alice=j_pose02 + Bob=j_pose02; Alice=s_pose01 + Bob=s_pose01", Said(RoleGuess.Find(named)), "the same named actors on each timeline");

        var versions = Named("Ride", "", Group("Pose", Item("Bed [Pussy]", "b"), Item("Bed [Anal]", "c")));
        Same(2, RoleGuess.Find(versions, Two).Count, "a complete option for each DPS type");
    }

    public static void EmotesPerPerson()
    {
        var treat = Named("Cuckold Treat 3 [Sweat, Hum, Gsit1]", "",
            Group("Dominant Animation Toggle", Option("Hum", Pap("emote/loop_emot19", "a.pap")), Option("Sweat", Pap("emote/loop_emot17", "b.pap"))),
            Group("Submissive Pose Toggle", Option("On", Pap("emote/j_pose01_loop", "c.pap"), Pap("emote/j_pose01_loop", "d.pap", "c0801"))));
        Same("Bottom=j_pose01 + Top=loop_emot17(loop_emot17,loop_emot19)", Said(RoleGuess.Find(treat, Two)), "one with variants");

        // The same motion on several emotes: what tells the files apart is what is in them.
        var amazon = Named("[C]Amazon Pose 1(MaleXFemale)", $"{Pap("emote/loop_emot11", "m.pap")}, {Pap("emote/loop_emot08", "f1.pap", "c0201")}, {Pap("emote/dance03", "f2.pap", "c0201")}");
        Same("Female=dance03(dance03,loop_emot08) + Male=loop_emot11", Said(RoleGuess.Find(amazon, Two, file => file[..1])), "one motion on two emotes is one role");
        var idle = Named("[L] Boob Massage Idle", "", Group("Standing idle", Option("1", Pap("emote/pose01_loop", "i1.pap")), Option("2", Pap("emote/pose02_loop", "i2.pap")),
            Option("3", Pap("emote/pose03_loop", "i3.pap")), Option("4", Pap("emote/pose04_loop", "i4.pap"))));
        var one = RoleGuess.Find(idle, Two, file => Path.GetFileName(file)[..1]).Single();
        Check(one is { Paired: false, Roles: [{ KeyByHand: false, Variants.Count: 4 }] }, "one motion on every slot is one person's, also in a folder for two");
        var same = RoleGuess.Find(Named("[I] Cuddle", $"{Pap("emote/loop_emot07", "a.pap")}, {Pap("emote/loop_emot08", "b.pap")}, {Pap("emote/loop_emot09", "c.pap")}"), Two).Single();
        Check(same.Roles.Count == 2 && same.Roles.TrueForAll(role => role is { KeyByHand: true, Variants.Count: 3 }) && same.Roles[0].Key != same.Roles[1].Key, "three emotes for two, nobody knows whose: each may take any, and starts with another");
    }

    public static void Packs()
    {
        string Pose(string name, string key) => Group(name, Option($"[Top] {name}", Pap(key, "t.pap")), Option($"[Bottom] {name}", Pap(key, "b.pap")));
        var pack = RoleGuess.Find(Named("[N] Bored Pack V1", "", Pose("Standing Arms Held Back", "emote/loop_emot30"), Pose("Another Doggy Style", "emote_sp/sp60"), Pose("Bondage Pose", "emote/loop_emot26"), Pose("Orgasm", "emote/loop_emot24")), Two);
        Same(4, pack.Count, "an animation per emote");
        Check(pack.TrueForAll(animation => animation.Roles is [{ Name: "Top" }, { Name: "Bottom" }] && animation.Roles[0].Key == animation.Roles[1].Key), "with its own top and bottom, also where a place is in the name");
        Same(4, pack.Select(animation => animation.Id).Distinct().Count(), "and an id each");
        Same(4, pack.Select(animation => animation.Name).Distinct().Count(), "and a name each");

        var cuddles = RoleGuess.Find(Named("[P] Chair/Couch Cuddles", "",
            Group("Chair Cuddles Animation", Option("Hugger", Pap("emote/s_pose01_loop", "1.pap")), Option("Hugged", Pap("emote/s_pose04_loop", "4.pap"))),
            Group("Couch Cuddles Animation", Option("Hugger", Pap("emote/s_pose02_loop", "2.pap")), Option("Hugged", Pap("emote/s_pose03_loop", "3.pap")))), Two);
        Same("Hugger=s_pose01 + Hugged=s_pose04; Hugger=s_pose02 + Hugged=s_pose03", Said(cuddles), "a group with both of them is an animation");

        PairedPoses();

        string[] Sits(string file) => [Pap("emote/s_pose01_loop", file + "1.pap"), Pap("emote/s_pose02_loop", file + "2.pap"), Pap("emote/s_pose03_loop", file + "3.pap")];
        Same("Giving=s_pose01 + Receiving=s_pose01; Giving=s_pose02 + Receiving=s_pose02; Giving=s_pose03 + Receiving=s_pose03",
            Said(RoleGuess.Find(Named("Seated Idle", "", Group("Giving", Option("Miqo F", Sits("g"))), Group("Receiving", Option("Standard M", Sits("r")))), Two)), "a group per role that both have every pose");
        var kitties = RoleGuess.Find(Named("Kitties", "", Group("I am a SMALL Kitty:", Option("Hugging a LARGE kitty", Sits("a")), Option("Hugging a SMALL kitty", Sits("b")))), Two);
        Check(kitties is [{ Roles: [{ KeyByHand: true, Variants.Count: 3 }, { KeyByHand: true, Variants.Count: 3 }] }], "options that hold every pose are bodies, not roles");
    }

    private static void PairedPoses()
    {
        const string group = "★ Animation (Pick One)";
        var options = new List<string>();
        foreach (var pose in new[] { 1, 2 })
            foreach (var size in new[] { "Big", "Smaller" })
                foreach (var (place, prefix) in new[] { ("Floor", "j"), ("Chair", "s") })
                {
                    var name = $"(Pose {pose}) {place} {size} Size Difference";
                    options.Add(Option(name, Pap($"emote/{prefix}_pose01_loop", $"{name}-1.pap"), Pap($"emote/{prefix}_pose02_loop", $"{name}-2.pap")));
                }
        var mod = Named("Ride it Like A Pro", "", Group(group, [.. options]).Replace("Single", "Multi"), Group("Sound", Option("On")));
        var found = RoleGuess.Find(mod);
        Same(8, found.Count, "both poses, places and size differences");
        Same(8, found.Select(animation => animation.Id).Distinct().Count(), "versions on the same slots keep their own ids");
        foreach (var option in mod.Groups[0].Options)
        {
            var animation = found.Single(each => each.Name == $"{mod.Name}: {option.Name}");
            var prefix = option.Name.Contains("Floor") ? "j" : "s";
            Check(animation.Paired && animation.Roles.Select(role => role.Key).SequenceEqual([$"emote/{prefix}_pose01", $"emote/{prefix}_pose02"]), "both roles in the right posture");
            var current = new Dictionary<string, List<string>> { [group] = [mod.Groups[0].Options[0].Name] };
            foreach (var role in animation.Roles)
                Same($"{group}: {option.Name}", OptionPick.Files(mod, @"C:\M", role, Race.Of("c0901")!, null, current)?.Picked, "both use the same version despite a collection pick");
        }
        Same(8, RoleGuess.Find(mod, Two).Count, "the same versions in a partner folder");
        Check(RoleGuess.Find(mod, PeopleHint.Holding(1)).TrueForAll(animation => !animation.Paired), "an explicit solo folder wins");
        Check(RoleGuess.Find(mod, null, file => file[..^6]).TrueForAll(animation => !animation.Paired), "each option copying one motion to two slots is still solo");

        var core = Group("Core", Option("Core", Pap("emote/j_pose01_start", "a.pap"), Pap("emote/j_pose02_start", "b.pap")));
        var slow = Option("Slow", Pap("emote/j_pose01_loop", "a1.pap"), Pap("emote/j_pose02_loop", "b1.pap"));
        var fast = Option("Fast", Pap("emote/j_pose01_loop", "a2.pap"), Pap("emote/j_pose02_loop", "b2.pap"));
        Check(RoleGuess.Find(Named("Stand-up Citizens", "", core, Group("Speed Toggle", slow, fast))) is [{ Paired: true, Roles.Count: 2 }], "a shared lead-in doesn't split the pair");
        Check(RoleGuess.Find(Named("Sits", "", core, Group("Speed Toggle", slow))).TrueForAll(animation => !animation.Paired), "the lead-in isn't a second choice");
    }

    public static void ThreePeople()
    {
        var mod = Named("[K] Threesome (Animation)", $"{Pap("emote/dance_elezen", "a.pap")}, {Pap("emote/dance_female", "c.pap")}, {Pap("emote/dance_male", "d.pap")}",
            Group("Middle Actor", Option("Female", Pap("emote/dance_female", "c.pap")), Option("Male/Fem Elezen/FemRoe", Pap("emote/dance_female", "e.pap"))),
            Group("Top Actor", Option("Alternative", Pap("emote/dance_elezen", "f.pap"))));
        Same("Middle=dance_female + Top=dance_elezen + Role 3=dance_male", Said(RoleGuess.Find(mod, Three)), "whoever has no choice is there too");
        Same(3, RoleGuess.Find(mod).Single().Roles.Count, "also without a folder");
    }

    public static void TwoMods()
    {
        string Match(params ModData[] mods)
        {
            var found = mods.SelectMany(mod => RoleGuess.Find(mod, Two)).ToList();
            RoleGuess.Match(found);
            return Said(found.Where(animation => animation.Paired));
        }

        var back = Named("[K] Pet The Kitty (Back) (Squats)", Pap("emote/loop_emot10", "a.pap"),
            Group("Back Actor", Option("Female", Pap("emote/loop_emot10", "b.pap")), Option("Male", Pap("emote/loop_emot10", "c.pap"))));
        Same("Back=loop_emot10", Said(RoleGuess.Find(back, Two)), "a role's group with a version per sex is one role");
        Same("Front=loop_emot09 + Back=loop_emot10", Match(back, Named("[K] PetTheKitty (Front) (Situps)", Pap("emote/loop_emot09", "a.pap"))), "front and back, one name with spaces");
        Same("Female=loop_emot20 + Male=loop_emot20", Match(Named("[N] Good Kitten v1.1 [Female][Confirm]", Pap("emote/loop_emot20", "f.pap", "c0201")), Named("[N] Good Kitten v1.1 [Male][Confirm]", Pap("emote/loop_emot20", "m.pap"))),
            "a sex as the side");
        Same("Top=bed_liedown + Sub=l_pose01", Match(Named("[I] Trib Sub Bottom (For Females)", Pap("emote/l_pose01_loop", "b.pap", "c0201")), Named("[I] Trib Top Dom (For Females)", Pap("emote/bed_liedown_loop", "t.pap", "c0201"))),
            "two words for one side");
        Same("Loop emot09=loop_emot09; Loop emot10=loop_emot10", Match(Named("[K] Kitty Top", Pap("emote/loop_emot09", "a.pap")), Named("[K] Kitty Top Bottom", Pap("emote/loop_emot10", "b.pap"))), "both sides in a name are none");

        var walks = new[] { Named("[J] Walk Female", Pap("emote/pose01_loop", "f.pap", "c0201")), Named("[J] Walk Male", Pap("emote/pose01_loop", "m.pap")) }.SelectMany(mod => RoleGuess.Find(mod)).ToList();
        RoleGuess.Match(walks);
        Same(2, walks.Count, "two idles for two sexes aren't a pair");

        var front = Named("[K] PetTheKitty (Front) (Situps)", Pap("emote/loop_emot09", "d.pap"));
        var sides = RoleGuess.Find(back).Concat(RoleGuess.Find(front)).ToList();
        RoleGuess.Match(sides, solo: new HashSet<string> { front.Folder });
        Same(2, sides.Count, "a solo folder vetoes cross-mod matches too");
        RoleGuess.Match(sides);
        Same(3, sides.Count, "one half identifies the other by name and opposite side");
        var voices = new[] { Named("Bench Top VA", Pap("emote/s_pose01_loop", "one.pap")), Named("Bench Bottom", Pap("emote/s_pose01_loop", "two.pap")) };
        var copies = voices.SelectMany(mod => RoleGuess.Find(mod, Two)).ToList();
        RoleGuess.Match(copies, voices.ToDictionary(mod => mod.Folder), _ => "same");
        Same(2, copies.Count, "a voice variant of the very same motion is not its partner");

        var tagged = new[] { Named("[N] Series (Roe) [Confirm]", Pap("emote/loop_emot20", "r.pap")),
            Named("[N] Series (FMiqo) [Cheer On]", Pap("emote_sp/sp10", "m.pap")), Named("[N] Series (FHyur) [Wave]", Pap("emote_sp/sp11", "f.pap")) }
            .Select(mod => mod with { Author = "N" }).ToDictionary(mod => mod.Folder);
        var together = tagged.Values.SelectMany(mod => RoleGuess.Find(mod)).ToList();
        ClipTiming Timed(string file) => new(12, file.EndsWith("r.pap") ? (ushort)901 : (ushort)801);
        RoleGuess.Match(together, tagged, f => f, timing: f => Timed(f) with { Seconds = f.EndsWith("r.pap") ? 10 : 12 });
        Same(3, together.Count, "same title but different lengths");
        RoleGuess.Match(together, tagged, f => f, timing: Timed);
        Same("Roe=loop_emot20 + FMiqo=sp10; Roe=loop_emot20 + FHyur=sp11", Said(together.Where(a => a.Paired)), "one partner and two alternatives across folders");
    }

    /// <summary>The clip that leads into a pose in another option than the pose.</summary>
    public static void LeadIns()
    {
        string Start(string local) => Pap("emote/j_pose01_start", local);
        string Loop(string local) => Pap("emote/j_pose01_loop", local);
        string Files(ModData mod, Dictionary<string, List<string>>? on = null) => OptionPick.Files(mod, @"C:\M", new AnimRole { Key = "emote/j_pose01" }, Race.Of("c0101")!, null, on) is { } files
            ? string.Join(", ", files.Paps.OrderBy(pap => pap.Key == files.Key ? 0 : 1).Select(pap => Path.GetFileName(pap.Value))) + $" ({files.Picked})" : "none";

        var doggy = Named("[M] Hanging Doggy [Gsit1_2]", "",
            Group("Core", Option("Core", Start("start.pap"), Pap("emote/j_pose02_start", "start2.pap"), Pap("emote/j_pose02_loop", "loop2.pap"))),
            Group("Giver Expression Toggle", Option("Grit Teeth", Loop("teeth.pap")), Option("Smug", Loop("smug.pap"))));
        Same("teeth.pap, start.pap (Giver Expression Toggle: Grit Teeth)", Files(doggy), "an option with only the start doesn't win over the pose");
        Same("smug.pap, start.pap (Giver Expression Toggle: Smug)", Files(doggy, new() { ["Core"] = ["Core"], ["Giver Expression Toggle"] = ["Smug"] }), "the one on in the collection, with it");

        var pinned = Named("[R] Pinned Down", "", Group("Animation", Option("M", Loop("m.pap"), Start("m-start.pap")), Option("F", Loop("f.pap"), Start("f-start.pap"))),
            Group("Shortened start", Option("Off"), Option("On", Start("short.pap"))));
        Same("m.pap, m-start.pap (Animation: M)", Files(pinned), "a start of its own");
        Same("m.pap, short.pap (Animation: M)", Files(pinned, new() { ["Animation"] = ["F"], ["Shortened start"] = ["On"] }), "one put over it, and never another version's");
        Same("loop.pap, start.pap ()", Files(Named("Hug", $"{Loop("loop.pap")}, {Start("old.pap")}", Group("Start", Option("On", Start("start.pap"))))), "over what is always on");
        Same("none", Files(Named("Hug", Start("start.pap"))), "a start alone is no animation");
    }

    public static void Variants()
    {
        var mod = Named("Treat", "", Group("Top", Option("Miqo F", Pap("emote/loop_emot17", "miqo.pap", "c0801")), Option("Roe M", Pap("emote/loop_emot19", "roe.pap", "c0901"))));
        var role = new AnimRole { Mod = "Treat", Key = "emote/loop_emot17", Variants = ["emote/loop_emot17", "emote/loop_emot19"] };
        Same("emote/loop_emot17", OptionPick.Files(mod, @"C:\M", role, Race.Of("c0801")!, null, null)?.Key, "the variant for a body");
        Same("emote/loop_emot19", OptionPick.Files(mod, @"C:\M", role, Race.Of("c0901")!, null, null)?.Key, "and the other's");
        role.KeyByHand = true;
        Same("emote/loop_emot17", OptionPick.Files(mod, @"C:\M", role, Race.Of("c0901")!, null, null)?.Key, "a picked one holds");
        role.Female = true;
        var copy = role.Clone();
        copy.Variants.Clear();
        Check(role.Variants.Count == 2 && copy is { KeyByHand: true, Female: true }, "a copy has its own");

        role.KeyByHand = false;
        var treat = new PairAnimation { Id = "Treat", Name = "Treat", Source = "Treat", Roles = [role, new AnimRole { Name = "Bottom", Key = "emote/j_pose01" }] };
        var told = new HostPacket("0123abcd", "Treat", "Treat", 0, [new PacketRole("uid0", "", "emote/loop_emot19", "", 1, "", default, 0), new PacketRole("uid1", "Bottom", "emote/j_pose01_loop", "", 1, "", default, 0)]);
        Same(new PlayedAs(treat, 1, 0), PlayedAs.Find([treat], told, "uid1"), "a partner's is found by whichever variant they play");

        var folder = Directory.CreateTempSubdirectory("plappy-tests").FullName;
        try
        {
            var store = new LibraryStore(Path.Combine(folder, "library.json"));
            store.Keep(treat);
            store.Save();
            var again = new LibraryStore(Path.Combine(folder, "library.json"));
            again.Load();
            Check(again.Find("Treat")?.Roles[0] is { Variants.Count: 2, KeyByHand: false, Female: true }, "and it is kept");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
