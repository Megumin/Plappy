using System.Text.RegularExpressions;

namespace Plappy.Library;

/// <summary>
/// What a mod's folder in Penumbra's mod list says about it: whether it is a partner animation, and for how many. The user sorted it there, so
/// it counts more than the mod's name. No game access: the offline tests compile this file.
/// </summary>
/// <param name="People">How many take part; 0 when the folder doesn't say.</param>
internal sealed record PeopleHint(bool Paired, int People)
{
    /// <summary>Folders called 2P, 3P and so on; 1P is for one person.</summary>
    public const string Default = "#P";

    /// <summary>The hint of the innermost folder that is one of <paramref name="folders"/>, or null.</summary>
    /// <param name="path">The mod's place in the list, its own name last: <c>Animations/Sex/2P/A mod</c>.</param>
    /// <param name="folders">Folder names with commas between them, a # where the number of people is.</param>
    /// <param name="chosen">Folders the user said something about, by their path from the top: how many, as <see cref="Holding"/> takes it.</param>
    public static PeopleHint? Of(string? path, string folders, IReadOnlyDictionary<string, int>? chosen = null)
    {
        var names = folders.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var above = (path ?? string.Empty).Split('/').SkipLast(1).ToArray();
        for (var depth = above.Length; depth > 0; depth--)
        {
            if (chosen != null && chosen.TryGetValue(string.Join('/', above.Take(depth)), out var said))
                return Holding(said);
            var folder = above[depth - 1];
            foreach (var name in names)
            {
                var match = Regex.Match(folder, $@"(?<!\w){Regex.Escape(name).Replace(@"\#", "(?<people>[1-9])")}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!match.Success)
                    continue;
                return Holding(match.Groups["people"].Success ? match.Groups["people"].Value[0] - '0' : 0);
            }
        }
        return null;
    }

    /// <summary>The hint for a folder of this many: 1 is for one person, 0 for partners, however many.</summary>
    public static PeopleHint Holding(int people) => new(people != 1, people is >= 2 and <= RoleGuess.MaxRoles ? people : 0);
}
