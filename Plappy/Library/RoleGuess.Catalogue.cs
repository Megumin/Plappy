using System.Text.RegularExpressions;

namespace Plappy.Library;

internal static partial class RoleGuess
{
    /// <summary>A pair and solo options together. Both partners repeat their own motions on the same list of slots.</summary>
    private static List<PairAnimation>? Mixed(ModData mod, List<Part> parts, PeopleHint? hint, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        if (hint is { People: > 2 } || content == null || timing == null || parts.Exists(part => part.Whole || part.Group == null) ||
            !parts.Exists(part => Solo().IsMatch(part.Group!.Name)))
            return null;
        var groups = parts.Where(part => !Solo().IsMatch(part.Group!.Name)).GroupBy(part => part.Group!).ToList();
        if (groups is not [var a, var b] || !groups.Exists(group => PairedName().IsMatch(group.Key.Name)))
            return null;
        var keys = KeysOf(a);
        if (keys.Count < 2 || !keys.SequenceEqual(KeysOf(b)))
            return null;
        var roles = new List<AnimRole>();
        var seen = new HashSet<string>();
        float? length = null;
        foreach (var group in groups)
        {
            if (group.Key.Kind == GroupKind.Combining || group.Count() != keys.Count)
                return null;
            HashSet<string>? previous = null;
            foreach (var part in group)
            {
                var here = new HashSet<string>();
                foreach (var clip in Clips([part], part.Keys[0]))
                {
                    if (content(clip.Local) is not { } id || timing(clip.Local).Seconds is not (> 0 and var seconds) ||
                        (length ??= seconds) != seconds || seen.Contains(id))
                        return null;
                    here.Add(id);
                }
                if (here.Count == 0 || !here.SetEquals(previous ??= here))
                    return null;
            }
            seen.UnionWith(previous!);
            var role = Role(mod, group.Key.Name, keys[0]);
            role.Variants = keys;
            role.Options[group.Key.Name] = [.. group.Select(part => part.Option.Name)];
            foreach (var other in parts.Select(part => part.Group!).Distinct().Where(other => other != group.Key))
                role.Options[other.Name] = [];
            roles.Add(role);
        }
        return [Make(mod, null, string.Join('|', keys), roles)];
    }

    [GeneratedRegex(@"^\s*(\d+)[.):]?\s+")]
    private static partial Regex Numbered();

    [GeneratedRegex(@"\[(?:[fm]?dom(?:-(?<doms>[2-5]))?\s*&\s*[fm]?(?:sub|dom)|giver\s*&\s*receiver|top\s*&\s*bottom)(?:-(?<count>[2-6])\b)?[^\]]*\]", RegexOptions.IgnoreCase)]
    private static partial Regex Partners();

    [GeneratedRegex(@"-big\s*x\s*[fm]\b", RegexOptions.IgnoreCase)]
    private static partial Regex BigPartner();

    [GeneratedRegex(@"\(\s*(?<a>[fm]?dom|giver|top|hugger)\s*-\s*(?<one>[^()/]+?)[/,]\s*(?<b>[fm]?sub|receiver|bottom|hugged)\s*-?\s*(?<two>[^()/]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Sides();

    [GeneratedRegex(@"[(,/.]\s*(?<role>[fm]?(?:dom|sub)[a-z0-9]*|d(?:anus|pussy|oral|hand[lr]?|hole|top|bottom)|hugger\w*|hugged)\s*-\s*(?<slots>[^()/.,]+(?:,(?!\s*\w+\s*-)[^()/.,]+)*)", RegexOptions.IgnoreCase)]
    private static partial Regex Assignment();

    /// <summary>
    /// Compilations number independent animations, many using the very same emotes. Treat an explicitly paired item as a unit.
    /// Mixing their groups pairs unrelated motions, while grouping by emote loses all but the first animation on each pair of slots.
    /// </summary>
    private static List<PairAnimation>? Catalogue(ModData mod, List<Part> parts, PeopleHint? hint, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        var entries = parts.Where(part => part is { Group.Kind: not GroupKind.Combining } && Numbered().IsMatch(part.Option.Name) &&
            (part.Whole || BigPartner().IsMatch(Partners().Match(part.Option.Name).Value))).ToList();
        if (entries.Count(part => Partners().IsMatch(part.Option.Name)) < 2)
            return null;

        var found = new List<PairAnimation>();
        foreach (var part in entries)
        {
            var title = part.Option.Name;
            var tag = Partners().Match(title);
            var count = int.TryParse(tag.Groups["count"].Value, out var number) ? number :
                int.TryParse(tag.Groups["doms"].Value, out var doms) ? doms + 1 : 2;
            var pairs = BySlot(mod, part, count, content, timing);
            if (!tag.Success && pairs == null && SideWord().Matches(title).Select(IsFirst).Distinct().Count() != 2 &&
                !(part.Keys.Count == 2 && PairedName().IsMatch(title) && Synchronized([part], part.Keys, content, timing) &&
                  Clips([part], part.Keys[0]).Select(clip => clip.Code).Intersect(Clips([part], part.Keys[1]).Select(clip => clip.Code)).Any()))
                continue;
            if (pairs == null && count == 2 && part.Keys.Count != 2 && BigPartner().IsMatch(tag.Value))
                pairs = ByBody(mod, part, true, content, timing);
            pairs ??= part.Keys.Count == count ? Keyed(mod, [part], part.Keys, count) : Speeds(mod, [part], part.Keys, count, content, timing);
            if (pairs == null)
                continue;
            foreach (var pair in pairs)
            {
                if (hint is { People: > 0 } && hint.People != pair.Roles.Count ||
                    !Different(content, [.. pair.Roles.Select(Playable)]))
                    continue;
                foreach (var role in pair.Roles)
                    role.Options[part.Group!.Name] = [title];
                pair.Name = $"{mod.Name}: {title}" + (pairs.Count > 1 ? pair.Name[mod.Name.Length..] : "");
                pair.Id += $"|{part.Group!.Name}|{title}";
                found.Add(pair);
            }

            IEnumerable<string> Playable(AnimRole role)
            {
                var clips = Clips([part], role.Key).Where(clip => role.Accepts(clip.Code)).ToList();
                if (content != null && clips.RemoveAll(clip => content(clip.Local) == null) > 0)
                    role.ClipRaces = [.. clips.Select(clip => clip.Code)];
                return clips.Select(clip => clip.Local);
            }
        }

        // Other items have a numbered group of their own, with the usual choices of role, body and speed.
        foreach (var group in parts.Select(part => part.Group).OfType<ModGroup>().Distinct())
        {
            if (group.Kind == GroupKind.Combining || !Numbered().IsMatch(group.Name) ||
                entries.Exists(part => part.Group == group))
                continue;
            var single = mod with { Name = group.Name, Default = new ModOption("Default", 0, new Dictionary<string, string>()), Groups = [group] };
            foreach (var pair in Find(single, hint, content, timing).Where(pair => pair.Roles.Count > 1))
            {
                foreach (var role in pair.Roles)
                    if (!role.Options.ContainsKey(group.Name))
                        role.Options[group.Name] = [.. parts.Where(part => part.Group == group && part.Keys.Intersect(role.Keys()).Any()).Select(part => part.Option.Name)];
                pair.Source = mod.Name;
                pair.Name = $"{mod.Name}: {pair.Name}";
                pair.Id += $"|{group.Name}";
                found.Add(pair);
            }
        }
        // A solo or an unrecognised item may use the very same slot. Keep it selectable under Others.
        var paired = found.SelectMany(pair => pair.Roles).ToList();
        var used = paired.SelectMany(role => role.Options.SelectMany(entry => entry.Value.Select(name => (entry.Key, name)))).ToHashSet();
        var remaining = parts.Where(part => part.Group != null && !used.Contains((part.Group.Name, part.Option.Name))).ToList();
        foreach (var key in paired.SelectMany(role => role.Keys()).Distinct())
        {
            var other = remaining.Where(part => part.Keys.Contains(key) && Clips([part], key).Any()).ToList();
            if (other.Count == 0)
                continue;
            var single = Alone(mod, other, key, true);
            foreach (var group in other.GroupBy(part => part.Group!.Name))
                single.Roles[0].Options[group.Key] = [.. group.Select(part => part.Option.Name)];
            found.Add(single);
        }
        // A search, a sound or a lead-in from another item on the same slot mustn't leak into this one.
        var groups = parts.Where(part => part.Group != null).SelectMany(part => part.Keys.Select(key => (key, part.Group!.Name)))
            .Distinct().ToLookup(row => row.key, row => row.Name);
        foreach (var role in found.SelectMany(pair => pair.Roles))
            foreach (var name in role.Keys().SelectMany(key => groups[key]))
                role.Options.TryAdd(name, []);
        return found;
    }

    /// <summary>
    /// "(Dom-CSit3/Sub-CSit2)" tells the roles even when the keys sort the other way. With several slots on each side,
    /// use their stated order only when the lists account for every slot and the corresponding loops have the same length.
    /// </summary>
    private static List<PairAnimation>? BySlot(ModData mod, Part part, int count, Func<string, string?>? content, Func<string, ClipTiming>? timing)
    {
        var actors = new Dictionary<string, string>();
        var sides = Sides().Match(part.Option.Name);
        // The shorthand "Sub" can also be the start of SubL, SubM and SubR in a group.
        if (count == 2 && sides.Success)
        {
            if (!Assign(sides.Groups["a"].Value, sides.Groups["one"].Value) || !Assign(sides.Groups["b"].Value, sides.Groups["two"].Value))
                return null;
        }
        else if (count > 2 || part.Option.Name.Contains("Hugger", StringComparison.OrdinalIgnoreCase))
        {
            foreach (Match match in Assignment().Matches(part.Option.Name))
                if (!Assign(match.Groups["role"].Value, match.Groups["slots"].Value))
                    return null;
        }
        // A tag like "Dom&Sub-3" can count all three actors, or the three partners of a fourth. Only an
        // assignment of every single slot can establish that extra role.
        var people = actors.Values.Distinct().Count();
        if (people > MaxRoles || people != count && !(count > 2 && people == count + 1) ||
            part.Keys.Except(actors.Keys).Any(key => content == null || Clips([part], key).Any(clip => content(clip.Local) != null)))
            return null;
        var found = new List<PairAnimation>();
        foreach (var set in actors.Keys.GroupBy(Length))
        {
            var rows = set.GroupBy(key => actors[key]).Select(group => group.ToList()).ToList();
            var versions = rows.Max(row => row.Count);
            if (set.Key <= 0 || rows.Count != people || rows.Exists(row => row.Count != 1 && row.Count != versions))
                return null;
            for (var i = 0; i < versions; i++)
            {
                var keys = Order(rows.Select(row => row[row.Count == 1 ? 0 : i]));
                var label = actors.Count == people ? null : string.Join(" + ", keys.Select(AnimPaths.Label));
                found.Add(Make(mod, label, string.Join('|', keys), [.. keys.Select(key => Role(mod, actors[key], key))]));
            }
        }
        return found;

        float Length(string key) => actors.Count == people ? 1 :
            content != null && timing != null && Clips([part], key).Select(clip => content(clip.Local) == null ? 0 : timing(clip.Local).Seconds)
                .Distinct().ToList() is [var length] ? length : 0;

        bool Assign(string actor, string list)
        {
            actor = actor.ToLowerInvariant() switch
            {
                "danus" => "Dom (anal)",
                "dpussy" => "Dom (vaginal)",
                "doral" => "Dom (oral)",
                "dhandl" => "Dom (left hand)",
                "dhandr" => "Dom (right hand)",
                var name when name.StartsWith("hugger", StringComparison.Ordinal) => "Hugger",
                _ => actor,
            };
            var keys = new List<string>();
            foreach (var item in list.Split(',', StringSplitOptions.TrimEntries))
            {
                var name = Between().Replace(item, "").ToLowerInvariant();
                if (name == "dances")
                    continue;
                if (name.Length == 1 && char.IsDigit(name[0]) && keys.Count > 0 &&
                    AnimPaths.PoseOf(keys[^1]).Posture is Posture.Ground or Posture.Chair or Posture.Doze)
                    name = Short(keys[^1])[..^1] + name;
                if (part.Keys.Where(key => Fits(key, name)).ToList() is not [var match] || !actors.TryAdd(match, actor))
                    return false;
                keys.Add(match);
            }
            return keys.Count > 0;
        }

        static bool Fits(string key, string name)
        {
            var slot = Short(key);
            name = name.Replace("groundsit", "gsit").Replace("chairsit", "csit").Replace("bedpose", "bed");
            if (slot == name || slot == name + "up")
                return true;
            return slot.EndsWith("dance", StringComparison.Ordinal) && (name == slot[..1] || name == slot[..1] + "dance" || name == slot[..1] + "dances");
        }

        static string Short(string key) => AnimPaths.PoseOf(key) switch
        {
            (Posture.Ground, var n) => $"gsit{n}",
            (Posture.Chair, var n) => $"csit{n}",
            (Posture.Doze, var n) => $"bed{n}",
            _ => Between().Replace(AnimPaths.Label(key), "").ToLowerInvariant(),
        };
    }
}
