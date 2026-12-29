using System.Text.RegularExpressions;

namespace Plappy.Library;

/// <summary>
/// Finds the animations in a mod and who plays which part. Mods have no field for it, so this goes by where the user sorted them
/// (<see cref="PeopleHint"/>) and how their authors lay them out: two poses in one mod, one group per role, one option per role on the same
/// pose, or only one side, whose partner's may be a mod of its own (<see cref="Match"/>). Whatever it gets wrong, the user puts right in the
/// editor. No game access: the offline tests compile this file.
/// </summary>
internal static partial class RoleGuess
{
    public const int MaxRoles = 6;

    // Names a partner animation has and a solo dance or idle doesn't, for mods in no folder that says so.
    [GeneratedRegex(@"\b(kiss\w*|smooch\w*|hug\w*|embrac\w*|cuddl\w*|snuggl\w*|spoon\w*|couple\w*|partner\w*|duo|pair\w*|threesome|foursome|orgy|2p|3p|4p|ff?m|mm?f|fxf|mxf|fxm|mxm|" +
        @"lap\s?(pillow|cat|dog|sit|dance|sex|grinding)|lapcat|carry|piggyback|princess (carry|hold)|sex|fuck\w*|doggy\w*|missionary|cowgirl|blowjob|handjob|bj|breeding|mating|riding|69|sandwich\w*|bukkake|giving head|eating (out|ass)|\w*lingus|grope|" +
        @"high\s?five|holding hands|hand\s?hold\w*|slow\s?dance|waltz|massage|spank\w*|slam|plap\w*|(thigh|foot|boob|tit)\s?job|boob\w*\scuddles|spit\s?roast|gang\s?bang|(3|three)some|scissoring|tribbing|face\s?sitting|making out|paizuri|giver|recei?ver|recie?ver|" +
        @"(female|male|futa)\s?(x|on)\s?(female|male|futa)|[fm]x[fm]x[fm])\b", RegexOptions.IgnoreCase)]
    private static partial Regex PairedName();

    // Also used for solo poses. Only consider these with complementary, synchronised clips on one slot.
    [GeneratedRegex(@"\b(oral|pussy)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ContactName();

    [GeneratedRegex(@"\b[fm](?: (?:big|tall|standard|small))? x [fm]\b", RegexOptions.IgnoreCase)]
    private static partial Regex BodyPair();

    [GeneratedRegex(@"\b(\p{L}{2,})\s+(?:and|&|x)\s+(\p{L}{2,})\b", RegexOptions.IgnoreCase)]
    private static partial Regex TwoNames();

    [GeneratedRegex(@"\b(top|bottom|giver|giving|receiver|reciever|receiving|taker|taking|middle|front|back|(?:left|right)(?!\s+(?:hand|arm|leg|foot)\b)|center|centre|hugging|hugged|massaging|massaged|sitting on|sat on|lap pillow|on lap|dom|sub|dominant|submissive|hugger|" +
        @"big spoon|little spoon|held person|standing person|partner|actor|person|player|spanked|spanker|stepping on|stepped on|fingered|manipulator|groping|groped)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RoleWord();

    // In an option's name these are mostly where a limb is ("Hands Behind Back"), which says nothing about a partner.
    [GeneratedRegex(@"^(front|back|left|right|center|centre|sitting on)$", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceWord();

    // "Head Position" is a pose's detail.
    [GeneratedRegex(@"\b(i want to be|i am|i'm|role|which one|who are you|(?<!\b(head|hands?|arms?|legs?|ears?|eyes?|tail|hair|body)\s+)position|actor|partner number)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RoleGroup();

    // "Actors: F / M" picks a role, but some authors name a solo mod's only group that way too: not enough to make one a partner animation.
    [GeneratedRegex(@"\b(roles|positions|actors|partners)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RolesGroup();

    [GeneratedRegex(@"\b(actors?|roles|partners)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ActorGroup();

    // An option that is only a body's sex ("F", "M (no sounds)"): one per role when the mod has a single emote.
    [GeneratedRegex(@"^(f|m|fem|female|male|masc|woman|man|girl|boy)$")]
    private static partial Regex SexOnly();

    [GeneratedRegex(@"\b(?:(?<f>f|fem|female|feminine|woman|girl)|m|male|masc|masculine|man|boy)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SexWord();

    // The two sides of a mod's name, when each side is a mod of its own.
    [GeneratedRegex(@"\b(?:(?<a0>top)|(?<b0>bottom)|(?<a1>giver|giving)|(?<b1>receiver|reciever|receiving|taker|taking)|(?<a2>dom|dominant)|(?<b2>sub|submissive)|(?<a3>hugging|hugger)|(?<b3>hugged)|(?<a4>big spoon)|(?<b4>little spoon)|" +
        @"(?<a5>sitting on)|(?<b5>sat on))\b", RegexOptions.IgnoreCase)]
    private static partial Regex SideWord();

    // Weaker ones, for names without any of those: "Laying on Back Top" is a top.
    [GeneratedRegex(@"\b(?:(?<a>front)|(?<b>back))\b", RegexOptions.IgnoreCase)]
    private static partial Regex EndWord();

    [GeneratedRegex(@"\b(?:(?<a>female)|(?<b>male))\b", RegexOptions.IgnoreCase)]
    private static partial Regex SexSide();

    // What may differ between the two: the version, and "VA" for one with voices.
    [GeneratedRegex(@"\bv?\d+(\.\d+)+\w?\b|\bv\d+\w?\b|\bva\b|\bno (sounds?|voices?|spank(ing)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex VersionWord();

    [GeneratedRegex(@"[\W_]+")]
    private static partial Regex Between();

    [GeneratedRegex(@"\[[^\]]*\]|\([^)]*\)")]
    private static partial Regex Bracketed();

    // Two trailing tags: the actor or body, then the emote.
    [GeneratedRegex(@"[\[(](?<role>[^\])]+)[\])]\s*\[[^\]]+\]\s*$")]
    private static partial Regex ActorAndEmote();

    [GeneratedRegex(@"\bsolo\b", RegexOptions.IgnoreCase)]
    private static partial Regex Solo();

    // A word like "riding" on its own doesn't imply that another actor is missing from one of these.
    [GeneratedRegex(@"\b(solo|self|masturbat\w*|dildos?|sybian|fuck ?machine|horse)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SoloAction();

    [GeneratedRegex(@"^\W*(off|none|disabled?|no|vanilla|-+)\W*$", RegexOptions.IgnoreCase)]
    private static partial Regex OffName();

    // What tells an option with sounds from the same one without, in a name of only words. A number after it may only count the options.
    [GeneratedRegex(@"\b(?:(?:(?:no|without|with|w o|w) ?)?(?:sounds?|sfx|audio|voices?|va|moans?|noises?)(?: (?:on|off|muted|disabled))?|silent|silenced|soundless|muted?)\b(?<number> \d+$)?")]
    private static partial Regex SoundWord();

    private static bool NamesRole(string option) => option.Length < 60 && RoleWord().Matches(option).Any(word => !PlaceWord().IsMatch(word.Value));

    public static bool IsOff(string option) => option.Length == 0 || OffName().IsMatch(option);

    /// <summary>One set of files in the mod and the emotes it holds.</summary>
    /// <param name="Whole">Whether it holds several emotes, so its name can't be one role's.</param>
    private sealed record Part(ModGroup? Group, ModOption Option, List<string> Keys, bool Whole);

    /// <param name="hint">What the user's folders say about the mod, ahead of its name and layout.</param>
    /// <param name="content">What tells one of the mod's files from another by what is in it; without it, their paths do.</param>
    /// <param name="timing">Timing and model of a single motion, after asking for its content.</param>
    public static List<PairAnimation> Find(ModData mod, PeopleHint? hint = null, Func<string, string?>? content = null, Func<string, ClipTiming>? timing = null)
    {
        var parts = Parts(mod);
        var all = KeysOf(parts);
        if (all.Count == 0)
            return [];

        // On four slots check for pairs of aliases before treating them as four actors, including differently aligned exports.
        if (all.Count == 4 && content is { } raw && timing != null && all.Select(key => AnimPaths.PoseOf(key).Posture).Distinct().Count() == 1)
            content = file => raw(file) is { } id ? timing(file).Unpadded ?? id : null;
        var catalogue = hint?.Paired == false ? null : Catalogue(mod, parts, hint, content, timing) ?? Mixed(mod, parts, hint, content, timing);
        var paired = hint?.Paired ?? (catalogue != null || PairedName().IsMatch(mod.Name) || PairedPoses(parts, content) ||
                     all.Count > 1 && (BodyPair().IsMatch(mod.Name) || parts.Exists(part => part.Whole && BodyPair().IsMatch(part.Option.Name))) ||
                     all.Count == 1 && SharedSlot(parts, content) ||
                     parts.Any(part => part.Group is { } group && (NamesRole(part.Option.Name) || RoleGroup().Matches(group.Name).Any(word => word.Index == 0 || !word.Value.Equals("position", StringComparison.OrdinalIgnoreCase)))) ||
                     // A group for each role: "Giver", "Receiver".
                     parts.Select(part => part.Group?.Name).OfType<string>().Distinct().Count(NamesRole) > 1 ||
                     Synchronized(parts, all, content, timing));
        var people = hint?.People ?? 0;
        if (people == 0 && all.Count > 3 && mod.Name.Contains("threesome", StringComparison.OrdinalIgnoreCase))
            people = 3;
        // A choice of seat by race, or the very same side ("Hugging") in every size on every seat.
        // These supply one person. Their partner uses the game's own pose.
        if (hint?.Paired != true && all.Count > 1 && catalogue == null && Labels(parts).Count == 0 &&
            (parts.Select(part => part.Group).Distinct().Count() > 2 && parts.TrueForAll(part => !part.Whole &&
                part.Group != null && (!Clips([part], part.Keys[0]).Any() || Words(part.Group.Name).Split(' ').All(OptionPick.IsBody))) ||
             parts.Count > 1 && parts.TrueForAll(part => part.Group != null && part.Keys.Count == all.Count && SideWord().Match(part.Option.Name) is { Success: true, Index: 0 }) &&
                parts.Select(part => Said(part.Option.Name)).Distinct().ToList() is [{ Side: true }]))
        {
            var role = Role(mod, AnimPaths.Label(all[0]), all[0]);
            role.Variants = all;
            return [Make(mod, null, string.Join('|', all), [role])];
        }
        // One motion on several emotes, with no word of who does what, is one person's to do on any of them, whatever the folder says.
        if (catalogue == null && all.Count > 1 && content != null && Labels(parts).Count == 0 && OneMotion(parts, all, content))
        {
            // A second emote may carry just one side of a complete pair on a shared slot.
            if (paired && people is 0 or 2 && all.Count == 2 && parts is [{ Group: null }])
            {
                if (!SideWord().IsMatch(mod.Name) && ByBody(mod, parts[0], false, content, timing) is [var separate])
                {
                    separate.Paired = true;
                    return [separate];
                }
                foreach (var key in all)
                    if (TwoClips(mod, parts, key, content) is [var pair])
                    {
                        pair.Paired = true;
                        foreach (var side in pair.Roles)
                            side.Variants = all.Where(slot => Clips(parts, slot).Any(clip => clip.Female == side.Female)).ToList();
                        return [pair];
                    }
            }
            var role = Role(mod, AnimPaths.Label(all[0]), all[0]);
            role.Variants = all;
            return [Make(mod, null, string.Join('|', all), [role])];
        }
        var found = !paired ? [] : catalogue != null ? catalogue : all.Count > 1 ? Speeds(mod, parts, all, people, content, timing) ?? Several(mod, parts, all, people, content)
            : SameKey(mod, parts, all[0]) is { Count: > 0 } roles ? roles : people > 2 ? [] : TwoClips(mod, parts, all[0], content);
        if (found.Count == 0 && hint?.Paired != false && people is 0 or 2 && parts is [{ Group: null, Whole: false } part] &&
            (paired || ContactName().IsMatch(mod.Name)) && !SideWord().IsMatch(mod.Name) && AnimPaths.PoseOf(all[0]).Posture != Posture.Stand &&
            ByBody(mod, part, false, content, timing) is { } split)
        {
            paired = true;
            found = split;
        }
        // Every emote that is in none of them, which is all when nothing says who does what, on its own, to be put together by hand. One the mod
        // only has the start or end of can't be played.
        var whole = parts.SelectMany(part => part.Option.Files.Keys).Select(AnimPaths.Parse).OfType<PapPath>().Where(pap => AnimPaths.PlaysOn(pap.Key)).Select(pap => AnimPaths.Family(pap.Key)).ToHashSet();
        var covered = found.SelectMany(animation => animation.Roles).SelectMany(role => role.Variants.Append(role.Key)).ToHashSet();
        found = [.. found, .. all.Where(key => whole.Contains(key) && !covered.Contains(key)).Select(key => Alone(mod, parts, key, all.Count > 1))];
        // A mod with no role but one is only half of a pair when more than a word in its options says so: an idle has "Position A" too.
        var half = hint != null || SideWord().IsMatch(mod.Name) || mod.Groups.Any(group => ActorGroup().IsMatch(group.Name)) ||
            PairedName().IsMatch(mod.Name) && !SoloAction().IsMatch(mod.Name);
        foreach (var animation in found)
            // One that is left over beside whole ones isn't half of a pair.
            animation.Paired = paired && (animation.Roles.Count > 1 || half && found.TrueForAll(other => other.Roles.Count == 1));
        return found;
    }

    private static List<Part> Parts(ModData mod)
    {
        var parts = new List<Part> { Of(null, mod.Default) };
        foreach (var group in mod.Groups)
            foreach (var option in group.Kind == GroupKind.Combining ? group.Containers : group.Options)
                parts.Add(Of(group, option));
        parts.RemoveAll(part => part.Keys.Count == 0);
        return parts;

        static Part Of(ModGroup? group, ModOption option)
        {
            var keys = Keys(option);
            return new Part(group, option, keys, keys.Count > 1);
        }
    }

    /// <summary>
    /// An unnamed set of seats, or one option supplying several emotes together. Require a common loop length across bodies and
    /// different motions. Exclude standing idle packs, alternatives on separate emotes and copies of the same dance.
    /// </summary>
    private static bool Synchronized(List<Part> parts, List<string> all, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        if (all.Count is < 2 or > 5 || content == null || timing == null)
            return false;
        var posture = AnimPaths.PoseOf(all[0]).Posture;
        if (posture == Posture.Stand || all.Any(key => AnimPaths.PoseOf(key).Posture != posture))
            return false;
        var together = parts.Exists(part => part.Keys.Count == all.Count);
        if (!together && (posture == Posture.Emote || all.Count != 2 || all.Any(key => AnimPaths.PoseOf(key).Number == 0)))
            return false;
        var motions = new List<HashSet<string>>();
        var models = new HashSet<ushort>();
        var sexes = new HashSet<bool>();
        float? length = null;
        foreach (var key in all)
        {
            var here = new HashSet<string>();
            foreach (var clip in Clips(parts, key))
            {
                if (content(clip.Local) is not { } id)
                    return false;
                sexes.Add(clip.Female);
                if (!here.Add(id))
                    continue;
                var (seconds, model) = timing(clip.Local);
                models.Add(model);
                length ??= seconds;
                // Exports of the same frame count can round to adjacent floats.
                if (seconds <= 0 || Math.Abs(seconds - length.Value) > .0001f)
                    return false;
            }
            if (here.Count == 0 || motions.Exists(other => other.Overlaps(here) && !other.SetEquals(here)))
                return false;
            if (!motions.Exists(other => other.SetEquals(here)))
                motions.Add(here);
        }
        return motions.Count is >= 2 and <= 4 && (together && posture != Posture.Emote || models.Count > 1 || sexes.Count > 1);
    }

    /// <summary>Pairs of synchronised loops, sometimes in the order A1, B1, B2, A2. Each speed must have both roles.</summary>
    private static List<PairAnimation>? Speeds(ModData mod, List<Part> parts, List<string> all, int people, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        if (all.Count is < 4 or > 12 || people is not (0 or 2) || content == null || timing == null ||
            all.Select(key => AnimPaths.PoseOf(key).Posture).Distinct().Count() != 1)
            return null;
        var labelled = Labels(parts).Count > 0;
        if (labelled && Labelled(parts) is not { Count: 2 } || !labelled && all.Count != 4)
            return null;
        var sets = all.GroupBy(key => Clips(parts, key).Select(clip => content(clip.Local) == null ? 0 : timing(clip.Local).Seconds)
            .Distinct().ToList() is [var length] ? length : 0).ToList();
        if (sets.Count < 2 || sets.Any(set => set.Key <= 0 || (labelled ? Labels(On(parts, [.. set])).Count != 2 : set.Count() != 2)))
            return null;
        var found = new List<PairAnimation>();
        foreach (var set in sets)
        {
            var pairs = set.Count() == 2 ? Keyed(mod, parts, [.. set], 2)
                : Rows(mod, null, parts, Labelled(On(parts, [.. set]))!, true);
            foreach (var pair in pairs)
            {
                if (OneMotion(parts, [.. pair.Roles.Select(role => role.Key)], content))
                    return null;
                pair.Name = $"{mod.Name}: {string.Join(" + ", set.Select(AnimPaths.Label))}";
                found.Add(pair);
            }
        }
        return found;
    }

    /// <summary>
    /// "F" and "M" on the same emote can simply be versions for different bodies. When both supply different motions for the very
    /// same body and slot, they are a choice of roles. Ignore sound twins and a group that already names just one side.
    /// </summary>
    private static bool SharedSlot(List<Part> parts, Func<string, string?>? content)
    {
        foreach (var group in parts.Where(part => part.Group is { Kind: not GroupKind.Combining }).GroupBy(part => part.Group!))
        {
            if (Said(group.Key.Name) is { } said && !IsPerson(said.Word))
                continue;
            var choices = group.Where(part => SexOnly().IsMatch(Plain(part.Option.Name)) && !HasSoundWord(part.Option.Name)).ToList();
            if (choices is not [var a, var b] || SexWord().Match(a.Option.Name).Groups["f"].Success == SexWord().Match(b.Option.Name).Groups["f"].Success)
                continue;
            if (a.Option.Files.Keys.Intersect(b.Option.Files.Keys).Any(path => AnimPaths.Parse(path) is { } pap &&
                AnimPaths.PlaysOn(pap.Key) && Race.Of(pap.Race) != null) && Different(content, ClipsOf(a), ClipsOf(b)))
                return true;

            static IEnumerable<string> ClipsOf(Part part) => Clips([part], part.Keys[0]).Select(clip => clip.Local);
        }
        return false;
    }

    /// <summary>Every role has at least one readable loop, and none of its loops can be picked for another role.</summary>
    private static bool Different(Func<string, string?>? content, params IEnumerable<string>[] roles)
    {
        var seen = new HashSet<string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roles)
        {
            var files = role.Select(file => content == null ? file : content(file)).ToList();
            if (files.Count == 0 || files.Contains(null) || seen.Overlaps(files))
                return false;
            seen.UnionWith(files);
        }
        return true;
    }

    /// <summary>
    /// A choice of complete pairs, even without role names: each option supplies two different motions on two seats of the same kind.
    /// A single pair of slots, a pack of solo emotes or the same motion copied to both seats isn't enough.
    /// </summary>
    private static bool PairedPoses(List<Part> parts, Func<string, string?>? content)
    {
        if (parts.Count < 2)
            return false;
        ModGroup? group = null;
        var choices = 0;
        foreach (var part in parts)
        {
            if (part.Keys is not [var a, var b])
                return false;
            var (posture, number) = AnimPaths.PoseOf(a);
            var (other, secondNumber) = AnimPaths.PoseOf(b);
            if (posture is not (Posture.Ground or Posture.Chair or Posture.Doze) || posture != other || number == 0 || secondNumber == 0)
                return false;
            var first = MotionsOf(part, a).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var second = MotionsOf(part, b).ToList();
            // A separate group can supply the lead-ins for every version.
            if (first.Count == 0 && second.Count == 0)
                continue;
            group ??= part.Group;
            if (group is null or { Kind: GroupKind.Combining } || part.Group != group ||
                first.Count == 0 || second.Count == 0 || first.Overlaps(second))
                return false;
            choices++;
        }
        return choices >= 2;

        IEnumerable<string> MotionsOf(Part part, string key) =>
            Clips([part], key).Select(clip => content?.Invoke(clip.Local) ?? clip.Local);
    }

    private static PairAnimation Alone(ModData mod, List<Part> parts, string key, bool named) =>
        Make(mod, named ? AnimPaths.Label(key) : null, key, [Role(mod, On(parts, [key]).Select(part => part.Group == null ? null : Said(part.Group.Name)?.Word).OfType<string>().Distinct().ToList() is [var word] ? word : AnimPaths.Label(key), key)]);

    private const int SideKinds = 6, MostMatches = 12;

    /// <summary>
    /// Puts single-sided mods together whose names differ only in the side ("Bed Top [Bomb Dance]", "Bed Bottom Female V1.1 [Gold Dance]"): one
    /// more animation for each top and bottom that fit. The sides themselves stay, among the animations that aren't a partner one.
    /// </summary>
    public static void Match(List<PairAnimation> found, IReadOnlyDictionary<string, ModData>? mods = null, Func<string, string?>? content = null,
        IReadOnlySet<string>? solo = null, Func<string, ClipTiming>? timing = null)
    {
        var sides = new Dictionary<(int Kind, string Name), (List<(PairAnimation Of, Group Word)> First, List<(PairAnimation Of, Group Word)> Second)>();
        var singles = found.Where(a => a.Roles.Count == 1 && a.Name == a.Source && solo?.Contains(a.Roles[0].Mod) != true).ToList();
        foreach (var single in singles)
        {
            if (SideOf(single.Source, single.Paired) is not { } side)
                continue;
            var name = Common(single.Source, side.Words);
            if (name.Length < 3)
                continue;
            if (!sides.TryGetValue((side.Kind, name), out var both))
                sides[(side.Kind, name)] = both = ([], []);
            (side.First ? both.First : both.Second).Add((single, side.Words[0]));
        }
        // A series can give the names of the bodies instead of opposite role words. Require one loop per mod, different
        // emotes, the same author, title and duration, and just one side with alternatives. Explicit pairs take precedence.
        if (mods != null && content != null && timing != null)
        {
            var matched = sides.Values.Where(both => both.First.Count > 0 && both.Second.Count > 0)
                .SelectMany(both => both.First.Concat(both.Second)).Select(side => side.Of).ToHashSet();
            var tagged = singles.Where(single => !matched.Contains(single) && single.Author.Length > 0 &&
                AnimPaths.PoseOf(single.Roles[0].Key).Posture == Posture.Emote)
                .Select(single => (Of: single, Tag: ActorAndEmote().Match(single.Source))).Where(row => row.Tag.Success && row.Tag.Index >= 3);
            foreach (var set in tagged.GroupBy(row => (row.Of.Author, Title: row.Of.Source[..row.Tag.Index].TrimEnd())))
            {
                var count = set.Count();
                if (count is < 2 or > 4 || set.DistinctBy(row => row.Of.Roles[0].Key).Count() != count ||
                    set.DistinctBy(row => row.Tag.Groups["role"].Value, StringComparer.OrdinalIgnoreCase).Count() != count)
                    continue;
                var parts = new List<(PairAnimation Of, Group Word, bool Female, string Id, float Length)>();
                foreach (var (single, tag) in set)
                {
                    var role = single.Roles[0];
                    if (!mods.TryGetValue(role.Mod, out var mod) || role.Variants.Count > 0 ||
                        Parts(mod) is not [{ Group: null } part] || Clips([part], role.Key).ToList() is not [var clip])
                        break;
                    var file = Path.Combine(role.Mod, clip.Local);
                    if (content(file) is not { } id || timing(file) is not { Seconds: > 0 } time || Race.Of(time.Model) is not { } model)
                        break;
                    parts.Add((single, tag.Groups["role"], model.Female, id, time.Seconds));
                }
                if (parts.Count != count || parts.DistinctBy(p => p.Id).Count() != count || parts.DistinctBy(p => p.Length).Count() != 1 ||
                    Math.Min(parts.Count(p => p.Female), parts.Count(p => !p.Female)) != 1)
                    continue;
                sides[(SideKinds + 3, $"{set.Key.Author}|{set.Key.Title}")] = (
                    [.. parts.Where(p => !p.Female).Select(p => (p.Of, p.Word))], [.. parts.Where(p => p.Female).Select(p => (p.Of, p.Word))]);
            }
        }
        foreach (var ((kind, _), (first, second)) in sides.Where(entry => entry.Value.First.Count > 0 && entry.Value.Second.Count > 0))
        {
            // Sometimes only one of Front and Back has an actor group. Neither word by itself makes an idle a partner pose.
            if (kind == SideKinds + 1 && !first.Concat(second).Any(side => side.Of.Paired))
                continue;
            var only = first.Count == 1 && second.Count == 1;
            foreach (var ((a, word), (b, other)) in first.SelectMany(a => second.Select(b => (a, b))).Take(MostMatches))
            {
                // Two voice packs can have opposite names but replace every body with exactly the same motion.
                if (a.Roles[0].Key == b.Roles[0].Key && MotionsOf(a.Roles[0]) is { Count: > 0 } ids && !ids.Contains(null) &&
                    ids.SetEquals(MotionsOf(b.Roles[0])))
                    continue;
                var title = a.Source[..word.Index].TrimEnd(' ', '-', '[', '(', '|');
                if (title.Length < 3)
                    title = b.Source;
                var (mine, theirs) = (a.Roles[0].Clone(), b.Roles[0].Clone());
                var tagged = kind == SideKinds + 3;
                (mine.Name, theirs.Name) = tagged ? (word.Value, other.Value) : (Capital(word.Value), Capital(other.Value));
                found.Add(new PairAnimation
                {
                    Id = $"{mine.Mod}|{mine.Key}|{theirs.Mod}|{theirs.Key}",
                    Name = only ? title : tagged ? $"{title}: {mine.Name} + {theirs.Name}" : $"{title}: {a.Source[word.Index..]} + {b.Source[other.Index..]}",
                    Source = $"{a.Source} + {b.Source}",
                    Author = a.Author,
                    Roles = [mine, theirs],
                    Paired = true,
                });
            }
            foreach (var (single, _) in first.Concat(second))
                single.Paired = false;
        }

        HashSet<string?> MotionsOf(AnimRole role) => content != null && mods != null && mods.TryGetValue(role.Mod, out var mod)
            ? Clips(Parts(mod), role.Key).Select(clip => content(Path.Combine(role.Mod, clip.Local))).ToHashSet() : [];
    }

    /// <summary>
    /// The side a mod's name gives, or null for none or both. Several words are one side when they agree ("Sub Bottom"). Front and back, then
    /// female and male, only tell sides apart in names without a better word, and only of a partner animation.
    /// </summary>
    private static (int Kind, bool First, List<Match> Words)? SideOf(string name, bool paired)
    {
        foreach (var (words, weaker) in new[] { (SideWord().Matches(name).ToList(), 0), (EndWord().Matches(name).ToList(), 1), (SexSide().Matches(name).ToList(), 2) })
        {
            if (words.Count == 0)
                continue;
            if (weaker > 0)
                return (weaker == 1 || paired) && words.Select(word => word.Groups["a"].Success).Distinct().ToList() is [var front] ? (SideKinds + weaker, front, words) : null;
            var kinds = Enumerable.Range(0, SideKinds).Where(i => words.Any(word => word.Groups[$"a{i}"].Success || word.Groups[$"b{i}"].Success)).ToList();
            return words.Select(IsFirst).Distinct().ToList() is [var first] ? (kinds[0], first, words) : null;
        }
        return null;
    }

    /// <summary>
    /// What two sides' names have in common: without the side, version, body and what is in brackets, but for the author's in front, and
    /// without the spaces ("PetTheKitty", "Pet The Kitty").
    /// </summary>
    private static string Common(string name, List<Match> side)
    {
        var rest = name;
        foreach (var word in side.AsEnumerable().Reverse())
            rest = rest.Remove(word.Index, word.Length);
        var author = rest.StartsWith('[') && rest.IndexOf(']') is > 0 and var end && end < side[0].Index ? rest[..(end + 1)] : string.Empty;
        rest = VersionWord().Replace(Bracketed().Replace(rest[author.Length..], " "), " ");
        return (author + string.Concat(Between().Split(rest).Where(word => word.Length > 0 && !OptionPick.IsBody(word)))).ToLowerInvariant();
    }

    private static List<string> Keys(ModOption option) =>
        Order(option.Files.Keys.Select(AnimPaths.Parse).OfType<PapPath>().Select(pap => AnimPaths.Family(pap.Key)));

    private static List<string> Order(IEnumerable<string> keys) => [.. keys.Distinct(StringComparer.Ordinal).OrderBy(key => key, StringComparer.Ordinal)];

    private static List<string> KeysOf(IEnumerable<Part> parts) => Order(parts.SelectMany(part => part.Keys));

    /// <summary>The parts as far as they hold these emotes.</summary>
    private static List<Part> On(List<Part> parts, List<string> keys) =>
        [.. parts.Select(part => part with { Keys = [.. part.Keys.Where(keys.Contains)] }).Where(part => part.Keys.Count > 0)];

    /// <summary>The role an option is for, by its own name or its group's: null when neither says, or each names another side.</summary>
    private static string? Label(Part part)
    {
        if (part.Group == null)
            return null;
        var group = Said(part.Group.Name) is { } told && !IsPerson(told.Word) ? told : ((string Word, bool Side)?)null;
        if (part.Whole || Said(part.Option.Name) is not { } own || IsPerson(own.Word))
            return group?.Word;
        // "Arms Held Back" is a place, "[Top]" a side.
        if (group == null || own.Side && !group.Value.Side)
            return own.Word;
        return own.Side && own.Word != group.Value.Word ? null : group.Value.Word;
    }

    /// <summary>A word that only says it is about somebody, not who: "Tall person".</summary>
    private static bool IsPerson(string word) => word is "Person" or "Player" or "Partner" or "Actor";

    private static List<string> Labels(List<Part> parts) => [.. parts.Select(Label).OfType<string>().Distinct()];

    /// <summary>
    /// The role a name gives, the same for "giving" as for "giver": a side before a place ("[Top] Arms Held Back"), and what is in brackets
    /// only without another. Null for none, or both sides ("top x bottom").
    /// </summary>
    private static (string Word, bool Side)? Said(string name)
    {
        var texts = new[] { Bracketed().Replace(name, " "), name };
        // The receiving person can be on top. "Top (Receiver)" and "Receiver (Top)" are the same side.
        if (SideWord().Matches(name).Where(word => word.Groups["a0"].Success || word.Groups["b0"].Success).ToList() is [var position] &&
            SideWord().Matches(texts[0]).Any(word => word.Groups["a1"].Success || word.Groups["b1"].Success))
            return (Capital(position.Value), true);
        if (texts.Select(text => SideWord().Matches(text).ToList()).FirstOrDefault(words => words.Count > 0) is { } sides)
            return sides.Select(IsFirst).Distinct().Count() > 1 ? null : (Capital(sides[0].Value) switch
            {
                "Giving" => "Giver",
                "Receiving" or "Reciever" => "Receiver",
                "Taking" => "Taker",
                "Dom" or "Dominant" => "Top",
                "Sub" or "Submissive" => "Bottom",
                var side => side,
            }, true);
        return texts.Select(text => RoleWord().Match(text)).FirstOrDefault(word => word.Success) is { } place ? (Capital(place.Value), false) : null;
    }

    private static bool IsFirst(Match side) => Enumerable.Range(0, SideKinds).Any(i => side.Groups[$"a{i}"].Success);

    /// <summary>
    /// A mod with several emotes. One that has every role in options of its own ("Top [Water]", "Bottom [Water]") is an animation by itself;
    /// the others are put together.
    /// </summary>
    private static List<PairAnimation> Several(ModData mod, List<Part> parts, List<string> all, int people, Func<string, string?>? content)
    {
        if (people is 0 or 2 && NamedRoles(mod, parts, all, content) is { } named)
            return named;
        var found = new List<PairAnimation>();
        var rest = new List<string>();
        foreach (var key in all)
        {
            var own = On(parts, [key]);
            // An option with several emotes has both halves on them, and isn't half of one with another option.
            if (own.Exists(part => part.Whole) || Labels(own).Count < Math.Max(2, people))
            {
                rest.Add(key);
                continue;
            }
            found.AddRange(ByLabels(mod, own, key).Select(animation => OnEmote(mod, animation, key)));
        }
        if (found.Count == 0)
            return Together(mod, parts, all, people, content);
        if (rest.Count == 1)
            found.Add(Alone(mod, parts, rest[0], true));
        else if (rest.Count > 1)
            foreach (var animation in Together(mod, On(parts, rest), rest, people, content))
            {
                if (animation.Name == mod.Name)
                    animation.Name = $"{mod.Name}: {string.Join(" + ", animation.Roles.Select(role => AnimPaths.Label(role.Key)))}";
                found.Add(animation);
            }
        return found;
    }

    /// <summary>"Alice and Bob" where the choices on every emote are the two names, sometimes prefixed by a version.</summary>
    private static List<PairAnimation>? NamedRoles(ModData mod, List<Part> parts, List<string> all, Func<string, string?>? content)
    {
        if (parts.Exists(part => part.Whole) || TwoNames().Match(Bracketed().Replace(mod.Name, " ")) is not { Success: true } names)
            return null;
        var first = names.Groups[1].Value;
        var second = names.Groups[2].Value;
        var found = new List<PairAnimation>();
        foreach (var key in all)
        {
            var here = parts.Where(part => part.Keys.Contains(key) && Clips([part], key).Any()).ToList();
            if (here.Select(part => part.Group).Distinct().ToList() is not [{ Kind: not GroupKind.Combining } group])
                return null;
            var choices = here.GroupBy(part => Bracketed().Replace(part.Option.Name, " ").Trim(), StringComparer.OrdinalIgnoreCase).ToList();
            var before = found.Count;
            foreach (var choice in choices)
            {
                var name = choice.Key;
                if (!name.Equals(first, StringComparison.OrdinalIgnoreCase) && !name.EndsWith(" " + first, StringComparison.OrdinalIgnoreCase))
                    continue;
                var prefix = name[..^first.Length];
                var other = choices.FirstOrDefault(row => string.Equals(row.Key, prefix + second, StringComparison.OrdinalIgnoreCase));
                if (choice.ToList() is not [var a] || other?.ToList() is not [var b] ||
                    !Different(content, Clips([a], key).Select(clip => clip.Local), Clips([b], key).Select(clip => clip.Local)))
                    return null;
                var title = prefix.Trim();
                found.Add(OnEmote(mod, Make(mod, title.Length > 0 ? title : null, title.Length > 0 ? $"{key}|{title}" : key,
                    [Pick(first, a), Pick(second, b)]), key));
            }
            if ((found.Count - before) * 2 != here.Count)
                return null;

            AnimRole Pick(string name, Part part)
            {
                var role = Role(mod, name, key);
                role.Options[group.Name] = [part.Option.Name];
                return role;
            }
        }
        return found;
    }

    /// <summary>One of several emotes that are an animation each, named after it.</summary>
    private static PairAnimation OnEmote(ModData mod, PairAnimation animation, string key)
    {
        animation.Name = animation.Name == mod.Name ? $"{mod.Name}: {AnimPaths.Label(key)}" : $"{animation.Name}, {AnimPaths.Label(key)}";
        return animation;
    }

    /// <summary>More emotes than people, and every one of them has a group per role: an animation each.</summary>
    private static List<PairAnimation>? EachEmote(ModData mod, List<Part> parts, List<string> all, int people)
    {
        if (all.Count <= Math.Max(people, 2))
            return null;
        var found = all.Select(key => OwnGroups(mod, On(parts, [key]), key).Select(animation => OnEmote(mod, animation, key)).ToList()).ToList();
        if (people == 0 && found[0] is [var first])
            people = first.Roles.Count;
        return found.TrueForAll(each => each is [var only] && only.Roles.Count == people) ? [.. found.SelectMany(each => each)] : null;
    }

    /// <summary>One emote with its roles in options, each role with those that name it, over all groups.</summary>
    private static List<PairAnimation> ByLabels(ModData mod, List<Part> own, string key)
    {
        var groups = own.Where(part => Label(part) != null).GroupBy(part => part.Group!).ToList();
        // Several animations when they are versions of it: "Slow TOP", "Slow BOTTOM", "Fast TOP", "Fast BOTTOM".
        if (groups.Count == 1 && SameKey(mod, own, key) is { Count: > 1 } versions)
            return versions;
        return [Make(mod, null, key, [.. Labels(own).Take(MaxRoles).Select(label =>
        {
            var role = Role(mod, label, key);
            foreach (var group in groups)
                if (group.Any(part => Label(part) != label))
                    role.Options[group.Key.Name] = [.. group.Where(part => Label(part) == label).Select(part => part.Option.Name).Distinct()];
            return role;
        })])];
    }

    private static List<PairAnimation> Together(ModData mod, List<Part> parts, List<string> all, int people, Func<string, string?>? content) =>
        EachGroup(mod, parts, all, people) ?? Counted(mod, parts, all, people) ?? EachEmote(mod, parts, all, people) ??
        Motions(mod, parts, all, people, content) ?? Variants(mod, parts, people) ?? Groups(mod, parts, people) ?? Keyed(mod, parts, all, people);

    /// <summary>Groups that each have every role in their options are an animation each: "Chair: Hugger / Hugged", "Couch: Hugger / Hugged".</summary>
    private static List<PairAnimation>? EachGroup(ModData mod, List<Part> parts, List<string> all, int people)
    {
        // "Person licking", "Person sucking": an emote each needs nothing more than their names, whatever the number of people.
        if (parts.TrueForAll(part => part.Group == parts[0].Group && Said(part.Option.Name) is { } said && IsPerson(said.Word)) && parts.Count == all.Count)
            return Keyed(mod, parts, all, all.Count);
        // A pack can label both sides of one set and just name the other set. The two sets cover disjoint pairs of slots.
        if (all.Count == 4 && people is 0 or 2 && parts.TrueForAll(part => part.Group != null && !part.Whole))
        {
            var pairs = parts.GroupBy(part => part.Group!).Where(group => KeysOf(group).Count == 2).ToList();
            if (pairs.Count == 2 && KeysOf(pairs.SelectMany(group => group)).Count == 4 &&
                pairs.Any(group => Labels([.. group]).Count == 0) && pairs.Any(group => Labelled([.. group]) is { Count: 2 }))
                return [.. pairs.SelectMany(group => Keyed(mod, parts, KeysOf(group), 2).Select(pair =>
                {
                    pair.Name = $"{mod.Name}: {group.Key.Name}";
                    return pair;
                }))];
        }
        var sets = parts.Where(part => part.Group != null).GroupBy(part => part.Group!).Where(group => group.All(part => !part.Whole && Said(part.Option.Name) != null))
            .Select(group => (Group: group.Key, Keys: KeysOf(group), Rows: Labelled([.. group]))).ToList();
        if (sets.Exists(set => set.Rows is not { Count: >= 2 } rows || rows.Count < set.Keys.Count && (people == 0 || rows.Count < people)) ||
            !sets.SelectMany(set => set.Keys).Order(StringComparer.Ordinal).SequenceEqual(all))
            return null;
        // One role per emote.
        if (sets is [var only] && only.Rows!.Count == all.Count)
            return Keyed(mod, parts, all, all.Count);
        return [.. sets.SelectMany(set => Rows(mod, sets.Count > 1 ? set.Group.Name : null, parts, set.Rows!))];
    }

    /// <summary>More emotes than people, but as many roles in the names or groups as people: the emotes of one are its variants.</summary>
    private static List<PairAnimation>? Counted(ModData mod, List<Part> parts, List<string> all, int people)
    {
        if (people == 0 || all.Count <= people)
            return null;
        if (Labelled(parts) is { } labelled && labelled.Count == people)
            return Rows(mod, null, parts, labelled);
        // An option with several emotes has more than one role in it.
        if (parts.Exists(part => part.Group == null || part.Whole))
            return null;
        var rows = new List<(string Name, List<string> Keys)>();
        foreach (var group in parts.GroupBy(part => part.Group!))
        {
            var (name, keys) = (Bracketed().Replace(group.Key.Name, " ").Trim(), KeysOf(group));
            foreach (var row in rows.Where(row => row.Keys.Intersect(keys).Any()).ToList())
            {
                rows.Remove(row);
                (name, keys) = (row.Name, Order(row.Keys.Concat(keys)));
            }
            rows.Add((name, keys));
        }
        // With enough emotes for everyone in each, they are rather versions of the animation.
        return rows.Count == people && rows.Exists(row => row.Keys.Count < people) ? Rows(mod, null, parts, rows) : null;
    }

    /// <summary>The emotes by the role their options name, or null unless each has exactly one.</summary>
    private static List<(string Name, List<string> Keys)>? Labelled(List<Part> parts)
    {
        var rows = new List<(string Name, List<string> Keys)>();
        foreach (var key in KeysOf(parts))
        {
            if (Labels(On(parts, [key])) is not [var label])
                return null;
            if (rows.Find(row => row.Name == label) is { Keys: { } keys })
                keys.Add(key);
            else
                rows.Add((label, [key]));
        }
        return rows;
    }

    /// <summary>
    /// Roles with the emotes of each: an animation per posture all of them have, and in one posture as many as they have emotes in it. Where
    /// they have different numbers, or choose one of theirs in a group, those are variants of the role.
    /// </summary>
    /// <param name="same">Whether the emotes of a role are known to be one and the same.</param>
    private static List<PairAnimation> Rows(ModData mod, string? part, List<Part> parts, List<(string Name, List<string> Keys)> rows, bool same = false)
    {
        var found = new List<PairAnimation>();
        foreach (var posture in same ? [] : Enum.GetValues<Posture>())
        {
            var here = rows.Select(row => (row.Name, Keys: row.Keys.FindAll(key => AnimPaths.PoseOf(key).Posture == posture))).ToList();
            var count = here[0].Keys.Count;
            if (here.Exists(row => row.Keys.Count == 0))
                continue;
            if (here.TrueForAll(row => row.Keys.Count == count) && (count == 1 || !here.Exists(row => Choice(row.Keys))))
                for (var i = 0; i < count; i++)
                    found.Add(One([.. here.Select(row => (row.Name, new List<string> { row.Keys[i] }))]));
            else
                found.Add(One(here));
        }
        if (found.Count == 0)
            found.Add(One(rows));
        if (found.Count > 1)
            foreach (var animation in found)
                animation.Name = $"{animation.Name}{(part == null ? ": " : ", ")}{string.Join(" + ", animation.Roles.Select(role => AnimPaths.Label(role.Key)))}";
        return found;

        PairAnimation One(List<(string Name, List<string> Keys)> of) => Make(mod, part, string.Join('|', of.SelectMany(row => row.Keys)), [.. of.Select(row =>
        {
            var role = Role(mod, row.Name, row.Keys[0]);
            if (row.Keys.Count > 1)
                role.Variants = row.Keys;
            return role;
        })]);

        // Whether a group lets you have one of them at a time.
        bool Choice(List<string> keys) => parts.Where(each => each.Group is { Kind: GroupKind.Single }).GroupBy(each => each.Group!)
            .Any(group => keys.TrueForAll(key => group.Any(each => each.Keys.Contains(key))) && group.All(each => each.Keys.Intersect(keys).Count() < 2));
    }

    /// <summary>
    /// Options that hold both halves: a size or speed is one animation, while options on different poses ("Bed", "Bench") are one animation each.
    /// </summary>
    private static List<PairAnimation>? Variants(ModData mod, List<Part> parts, int people)
    {
        var whole = parts.Where(part => part.Group != null && (people > 0 ? part.Keys.Count == people : part.Keys.Count is >= 2 and <= MaxRoles)).ToList();
        if (whole.Count == 0)
            return null;
        // A size difference or a named contact describes the pair, as opposed to a size variant of one role.
        var shared = whole.Count > 1 && whole.TrueForAll(part => part.Group == whole[0].Group && part.Keys.Count == 2 &&
            (part.Option.Name.Contains("size difference", StringComparison.OrdinalIgnoreCase) ||
             part.Option.Name.Contains("[Anal]", StringComparison.OrdinalIgnoreCase) || part.Option.Name.Contains("[Pussy]", StringComparison.OrdinalIgnoreCase)));
        var sets = whole.GroupBy(part => string.Join('|', part.Keys) + (shared ? $"|{part.Option.Name}" : "")).ToList();
        return [.. sets.Take(12).Select(set =>
        {
            var first = set.First();
            // In a pack, different groups reuse the same emotes. The named choice must supply both roles.
            var fixedPick = sets.Count > 1;
            var names = Names(parts, first.Keys);
            var roles = first.Keys.Select((key, i) =>
            {
                var role = Role(mod, names[i], key);
                if (fixedPick)
                    role.Options[first.Group!.Name] = [.. set.Where(part => part.Group == first.Group).Select(part => part.Option.Name)];
                return role;
            });
            return Make(mod, sets.Count > 1 ? first.Option.Name : null, set.Key, [.. roles]);
        })];
    }

    /// <summary>
    /// One group per role ("Animation Toggle Top", "Animation Toggle Bottom"), paired in each posture they have. What is always on and in no
    /// group is one more role: a mod that lets only two of three people choose.
    /// </summary>
    private static List<PairAnimation>? Groups(ModData mod, List<Part> parts, int people)
    {
        var groups = parts.Where(part => part.Group != null).GroupBy(part => part.Group!).Select(group => (Group: group.Key, Keys: KeysOf(group))).ToList();
        if (groups.Count is < 2 or > MaxRoles || groups.SelectMany(group => group.Keys).GroupBy(key => key).Any(key => key.Count() > 1) ||
            groups.Any(group => !RoleWord().IsMatch(group.Group.Name)))
            return null;
        var rows = groups.Select(group => (Name: RoleName(group.Group.Name), group.Keys)).ToList();
        // The same two group roles again, in the same order, are another version of the pair.
        if (rows.Count == 4 && people is 0 or 2 && rows.TrueForAll(row => row.Keys.Count == 1) &&
            rows[0].Name != rows[1].Name && rows[0].Name == rows[2].Name && rows[1].Name == rows[3].Name)
            return Rows(mod, null, parts, [.. rows.Take(2).Select((row, i) => (row.Name, new List<string> { row.Keys[0], rows[i + 2].Keys[0] }))]);
        if (rows.DistinctBy(row => row.Name).Count() < rows.Count)
            rows = [.. groups.Select(group => (Bracketed().Replace(group.Group.Name, " ").Trim(), group.Keys))];
        if (KeysOf(parts).Except(rows.SelectMany(row => row.Keys)).ToList() is { Count: > 0 } others && rows.Count < (people > 0 ? people : MaxRoles))
            rows.Add(($"Role {rows.Count + 1}", others));
        return people > 0 && rows.Count != people ? null : Rows(mod, null, parts, rows);
    }

    /// <summary>
    /// One emote per role. With more emotes than people, neighbouring poses are an animation each, such as on two emotes and on two chair poses;
    /// when they don't come out even, everyone may take any of them. Without a number of people, up to four emotes are one animation.
    /// </summary>
    private static List<PairAnimation> Keyed(ModData mod, List<Part> parts, List<string> all, int people)
    {
        var names = Names(parts, all);
        // A long list of separately toggled solo poses has no implicit partner on the next slot.
        if (people == 0 && all.Count > 4 && parts.TrueForAll(part => !part.Whole))
            return [];
        var postures = all.GroupBy(key => AnimPaths.PoseOf(key).Posture).Select(posture => posture.ToList()).ToList();
        var twice = all.Count == 4 && postures.Count == 2 && postures.TrueForAll(posture => posture.Count == 2);
        if (people == 0 ? all.Count <= 4 && !twice : all.Count <= people)
            return [Make(mod, null, string.Join('|', all), [.. all.Select((key, i) => Role(mod, names[i], key))])];
        var each = people == 0 ? 2 : people;
        foreach (var posture in postures.Where(posture => people == 0 ? !twice : posture.Count % each != 0))
            // The posture's own idle is one that is there anyway.
            posture.RemoveAll(key => AnimPaths.PoseOf(key) is (not Posture.Emote, 0));
        if (people > 0 && postures.Exists(posture => posture.Count % each != 0))
            return [Make(mod, null, string.Join('|', all), [.. Enumerable.Range(0, people).Select(i =>
            {
                var role = Role(mod, $"Role {i + 1}", all[i]);
                (role.Variants, role.KeyByHand) = ([.. all], true);
                return role;
            })])];
        return [.. postures.SelectMany(posture => posture.Chunk(each)).Where(set => set.Length == each).Take(12).Select(set =>
            Make(mod, string.Join(" + ", set.Select(AnimPaths.Label)), string.Join('|', set), [.. Names(parts, [.. set]).Zip(set, (name, key) => Role(mod, name, key))]))];
    }

    /// <summary>What the roles on these emotes are called: as the options say when that tells them apart, else by number.</summary>
    private static List<string> Names(List<Part> parts, List<string> keys)
    {
        var told = keys.Select(key =>
        {
            // The only option on this emote names the role ("big m giver back").
            var on = On(parts, [key]).Where(part => part.Group != null).ToList();
            var own = on.Select(part => part.Whole ? string.Empty : part.Option.Name).Distinct().ToList();
            return own.Count == 1 && !IsOff(own[0]) && RoleWord().IsMatch(own[0]) ? (Name: own[0], Longer: own[0])
                : Labels(on) is [var label] ? (Name: label, Longer: on.Select(part => part.Group!.Name).Distinct().ToList() is [var group] ? group : label) : (Name: string.Empty, Longer: string.Empty);
        }).ToList();
        // "Giver" twice is told apart by the groups: "Giving (Vaginal)", "Giving (Blowjob)".
        return [.. told.Select((name, i) => Once(name.Name, other => other.Name) ? name.Name : Once(name.Longer, other => other.Longer) ? name.Longer : $"Role {i + 1}")];

        bool Once(string name, Func<(string Name, string Longer), string> of) => name.Length > 0 && told.Count(other => of(other) == name) == 1;
    }

    /// <summary>Whether every emote plays a motion that another of them plays too, all linked.</summary>
    private static bool OneMotion(List<Part> parts, List<string> all, Func<string, string?> content)
    {
        var known = new HashSet<string>();
        foreach (var key in all)
        {
            var motions = Clips(parts, key).Select(clip => content(clip.Local) ?? clip.Local).ToList();
            if (known.Count > 0 && !known.Overlaps(motions) || motions.Count == 0)
                return false;
            known.UnionWith(motions);
        }
        return true;
    }

    /// <summary>
    /// The same motion on several emotes, for whichever a body has: one role with variants, when that leaves as many as there are people.
    /// </summary>
    private static List<PairAnimation>? Motions(ModData mod, List<Part> parts, List<string> all, int people, Func<string, string?>? content)
    {
        if (all.Count <= Math.Max(people, 2) || content == null ||
            people == 0 && (all.Count > 5 || all.Select(key => AnimPaths.PoseOf(key).Posture).Distinct().Count() != 1))
            return null;
        var rows = new List<(List<string> Keys, HashSet<string> Motions)>();
        foreach (var key in all)
        {
            var motions = Clips(parts, key).Select(clip => content(clip.Local) ?? clip.Local).ToHashSet();
            if (motions.Count == 0)
                return null;
            if (rows.Find(row => people == 0 ? row.Motions.SetEquals(motions) : row.Motions.Overlaps(motions)) is { Keys: { } keys, Motions: { } known })
            {
                keys.Add(key);
                known.UnionWith(motions);
            }
            else
                rows.Add(([key], motions));
        }
        if (people == 0 ? rows.Count is < 2 || rows.Count == all.Count || rows.Any(row => Labels(On(parts, row.Keys)).Count > 1) : rows.Count != people)
            return null;
        if (Labelled(parts) is { } labelled && labelled.Count == rows.Count && labelled.All(role => rows.Exists(row => row.Keys.SequenceEqual(role.Keys))))
            return Rows(mod, null, parts, labelled, true);
        // "Male" and "Female" where that tells them apart.
        var sexes = rows.Select(row => row.Keys.SelectMany(key => Clips(parts, key)).Select(clip => clip.Female).Distinct().ToList()).ToList();
        var told = sexes.TrueForAll(sex => sex.Count == 1) && sexes.DistinctBy(sex => sex[0]).Count() == rows.Count;
        return Rows(mod, null, parts, [.. rows.Select((row, i) => (told ? SexName(sexes[i][0]) : $"Role {i + 1}", row.Keys))], true);
    }

    /// <summary>
    /// One emote with one clip for men and another for women: a couple whose two halves are picked by the body. Clips by race or size within a
    /// sex are versions of one role, and so are all of a mod that is one side by its name.
    /// </summary>
    private static List<PairAnimation> TwoClips(ModData mod, List<Part> parts, string key, Func<string, string?>? content)
    {
        if (SideWord().IsMatch(mod.Name) || Labels(parts).Count > 0 || !Clips(parts, key).Any())
            return [];
        foreach (var part in parts)
            foreach (var clip in Clips([part], key).GroupBy(file => file.Key))
            {
                var clips = clip.Select(file => (file.Female, Content: content?.Invoke(file.Local) ?? file.Local)).Distinct().ToList();
                if (clips.Count != 2 || clips[0].Female == clips[1].Female || clips[0].Content == clips[1].Content)
                    return [];
            }
        return [Make(mod, null, key, [.. new[] { false, true }.Select(female =>
        {
            var role = Role(mod, SexName(female), key);
            role.Female = female;
            return role;
        })])];
    }

    /// <summary>
    /// Some authors put both parts on male paths, or one on Roegadyn and the other on every smaller body. Use the actual
    /// skeletons only with a partner hint and matching loop lengths. A compilation can supply several speeds and body choices.
    /// </summary>
    private static List<PairAnimation>? ByBody(ModData mod, Part part, bool big, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        if (content == null || timing == null)
            return null;
        var rows = new List<(string Key, string Code, string Motion, float Seconds, bool First)>();
        foreach (var key in part.Keys)
        {
            var clips = Clips([part], key).ToList();
            if (clips.Select(clip => clip.Key).Distinct().Count() != 1)
                return null;
            foreach (var clip in clips)
            {
                if (content(clip.Local) is not { } id)
                    continue;
                if (timing(clip.Local) is not { Seconds: > 0 } time || Race.Of(time.Model) is not { } model)
                    return null;
                rows.Add((key, clip.Code, id, time.Seconds, big ? model.Size == BodySize.Big : !model.Female));
            }
        }
        if (rows.DistinctBy(row => row.Key).Count() != part.Keys.Count ||
            rows.GroupBy(row => row.Key).Any(key => key.Select(row => row.Seconds).Distinct().Count() != 1))
            return null;
        var found = new List<PairAnimation>();
        foreach (var speed in rows.GroupBy(row => row.Seconds))
        {
            var keys = speed.GroupBy(row => row.Key).ToList();
            // With a dedicated slot for one actor, ignore copies of it on a partner's slot.
            if (keys.Where(key => keys.Count == 1 || key.All(row => row.First)).ToList() is not [var main])
                return null;
            var first = main.Where(row => row.First).ToList();
            if (first.Count == 0 || !speed.Any(row => !row.First))
                return null;
            foreach (var key in keys.Where(key => key.Any(row => !row.First)))
            {
                var second = key.Where(row => !row.First).ToList();
                if (first.Select(row => row.Motion).Intersect(second.Select(row => row.Motion)).Any() ||
                    !big && first.DistinctBy(row => row.Motion).Count() > 1 && second.DistinctBy(row => row.Motion).Count() > 1)
                    return null;
                var a = Role(mod, big ? "Big" : "Male", main.Key);
                var b = Role(mod, big ? "Partner" : "Female", key.Key);
                a.ClipRaces = [.. first.Select(row => row.Code)];
                b.ClipRaces = [.. second.Select(row => row.Code)];
                var slots = Order([a.Key, b.Key]);
                found.Add(Make(mod, slots.Count == 1 ? null : string.Join(" + ", slots.Select(AnimPaths.Label)), string.Join('|', slots), [a, b]));
            }
        }
        return found.Count == 0 ? null : found;
    }

    /// <summary>The clips that play on an emote, with whose they are.</summary>
    private static IEnumerable<(string Key, bool Female, string Local, string Code)> Clips(List<Part> parts, string key)
    {
        foreach (var (path, local) in parts.SelectMany(part => part.Option.Files))
            if (AnimPaths.Parse(path) is { } pap && AnimPaths.Family(pap.Key) == key && Race.Of(pap.Race) is { } race &&
                AnimPaths.PlaysOn(pap.Key))
                yield return (pap.Key, race.Female, local, race.Code);
    }

    private static string SexName(bool female) => female ? "Female" : "Male";

    /// <summary>One emote for everyone, the role an option of a group: "I want to be: On Top / On Bottom", "1 / 2".</summary>
    private static List<PairAnimation> SameKey(ModData mod, List<Part> parts, string key)
    {
        foreach (var group in parts.Where(part => part.Group is { Kind: not GroupKind.Combining }).GroupBy(part => part.Group!))
        {
            var options = group.Select(part => part.Option.Name).Where(name => !IsOff(name)).Distinct().ToList();
            if (Versions(mod, group.Key, options, key) is { } versions)
                return versions;
            // "Back Actor: Female / Male" is one role with a version for each body.
            if (Said(group.Key.Name) is { } said && !IsPerson(said.Word) && options.TrueForAll(name => SexOnly().IsMatch(Plain(name))))
                continue;
            var roles = options.Where(name => RoleWord().IsMatch(name) || SexOnly().IsMatch(Plain(name))).ToList();
            if ((RoleGroup().IsMatch(group.Key.Name) || RolesGroup().IsMatch(group.Key.Name)) && options.Count is >= 2 and <= MaxRoles)
                roles = options;
            else if (roles.Count > 1 && roles.TrueForAll(name => RoleWord().IsMatch(name)) && roles.Select(RoleName).Distinct().ToList() is [not ("Person" or "Player" or "Partner" or "Actor")])
                // The same word in each is no role ("Throwing it back", "Throwing it back slow"), unless it only says that they are people ("Tall person").
                continue;
            // "Bottom (no sounds)" is the bottom again.
            if (roles.DistinctBy(Plain).ToList() is { Count: >= 2 } distinct)
                roles = distinct;
            if (roles.Where((name, i) => !roles.Take(i).Any(other => OnlySounds(name, other, options))).ToList() is { Count: >= 2 } heard)
                roles = heard;
            if (roles.Count is < 2 or > MaxRoles)
                continue;
            return [Make(mod, null, key, [.. roles.Select(name =>
            {
                var role = Role(mod, name.Length <= 2 ? $"Partner {name}" : name, key);
                // With and without sounds are versions of it, and the one on in the collection is taken.
                role.Options[group.Key.Name] = [name, .. options.Where(other => !roles.Contains(other) && OnlySounds(name, other, options))];
                return role;
            })])];
        }
        return OwnGroups(mod, parts, key);
    }

    /// <summary>Whether two options of a group are the same but for the sounds: "M" and "M (no sounds)".</summary>
    private static bool OnlySounds(string a, string b, List<string> options)
    {
        return (HasSoundWord(a) || HasSoundWord(b)) && Rest(a) is { Length: > 0 } rest && rest == Rest(b);

        // The number of "F (no sounds) 2" says nothing, unless there is an "F 2".
        string Rest(string option) => Words(SoundWord().Replace(Words(option), match => match.Groups["number"].Value is { Length: > 0 } number &&
            options.Exists(other => !HasSoundWord(other) && Words(other).EndsWith(number, StringComparison.Ordinal)) ? number : " "));
    }

    private static bool HasSoundWord(string option) => SoundWord().IsMatch(Words(option));

    private static string Words(string name) => Between().Replace(name, " ").Trim().ToLowerInvariant();

    /// <summary>
    /// Options that are several versions of each role: "Bottom", "Top x1", "Top x2" are two people, and "Slow TOP", "Slow BOTTOM", "Fast TOP",
    /// "Fast BOTTOM" two animations of two. A role with versions left has all of them picked, and the body decides. Null for anything else.
    /// </summary>
    private static List<PairAnimation>? Versions(ModData mod, ModGroup group, List<string> options, string key)
    {
        var named = new List<(string Option, string Role, string Version)>();
        foreach (var option in options)
        {
            var plain = Bracketed().Replace(option, " ");
            // Two role words are one role more exactly told ("Top left"), not a version.
            // A description after the colon can name a different place ("Standing person V2: middle version").
            var title = plain.Split(':', 2)[0];
            if (RoleWord().Matches(RoleWord().IsMatch(title) ? title : plain) is not [var word])
                return null;
            named.Add((option, Capital(word.Value), string.Join(' ', Between().Split(plain.Remove(word.Index, word.Length)).Where(rest => rest.Length > 0 && !OptionPick.IsBody(rest)))));
        }
        var roles = named.Select(each => each.Role).Distinct().ToList();
        if (roles.Count is < 2 or > MaxRoles || named.Count == roles.Count)
            return null;
        var sets = named.GroupBy(each => each.Version, StringComparer.OrdinalIgnoreCase).Where(set => roles.TrueForAll(role => set.Any(each => each.Role == role))).ToList();
        return sets.Count < 2 ? [Of(null, key, named)] : [.. sets.Take(12).Select(set => Of(set.Key.Length == 0 ? "Normal" : set.Key, $"{key}|{set.Key}", [.. set]))];

        PairAnimation Of(string? part, string id, List<(string Option, string Role, string Version)> from) => Make(mod, part, id, [.. roles.Select(name =>
        {
            var role = Role(mod, name, key);
            // "Top no sounds" is an animation of its own here, and also a version of "Top".
            role.Options[group.Name] = [.. from.Where(each => each.Role == name).Select(each => each.Option)
                .SelectMany(option => HasSoundWord(option) ? [option] : options.Where(other => other == option || OnlySounds(option, other, options))).Distinct()];
            return role;
        })]);
    }

    /// <summary>
    /// One emote, a group or more per role ("TOP Option", "Bottom Option"; "Male Options", "F Option"): each role picks in its own groups and
    /// nothing in the others'.
    /// </summary>
    private static List<PairAnimation> OwnGroups(ModData mod, List<Part> parts, string key)
    {
        var groups = parts.Select(part => part.Group).OfType<ModGroup>().Where(group => group.Kind != GroupKind.Combining).Distinct()
            .Select(group => (Group: group, Role: GroupRole(group.Name))).Where(row => row.Role != null).ToList();
        var roles = groups.Select(row => row.Role!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (roles.Count is < 2 or > MaxRoles)
            return [];
        return [Make(mod, null, key, [.. roles.Select(name =>
        {
            var role = Role(mod, name, key);
            foreach (var other in groups.Where(row => !string.Equals(row.Role, name, StringComparison.OrdinalIgnoreCase)))
                role.Options[other.Group.Name] = [];
            return role;
        })])];
    }

    /// <summary>The role a group's name gives, or null: a role word, else a single sex outside its brackets ("Male Options").</summary>
    private static string? GroupRole(string group)
    {
        var plain = Bracketed().Replace(group, " ");
        if (RoleWord().IsMatch(plain))
            return RoleName(plain);
        var sexes = SexWord().Matches(plain).Select(match => match.Groups["f"].Success ? "F" : "M").Distinct().ToList();
        return sexes is [var sex] ? $"Partner {sex}" : null;
    }

    private static string Plain(string option) => option.IndexOf('(') is > 0 and var at ? option[..at].Trim().ToLowerInvariant() : option.ToLowerInvariant();

    private static string RoleName(string group) => RoleWord().Match(group) is { Success: true } word ? Capital(word.Value) : group;

    private static string Capital(string word) => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    private static AnimRole Role(ModData mod, string name, string key) => new() { Name = name, Mod = mod.Folder, Key = key };

    private static PairAnimation Make(ModData mod, string? part, string id, List<AnimRole> roles) => new()
    {
        Id = $"{mod.Folder}|{id}",
        Name = part == null ? mod.Name : $"{mod.Name}: {part}",
        Source = mod.Name,
        Author = mod.Author,
        Roles = roles,
    };
}
