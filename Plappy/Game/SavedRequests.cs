using Plappy.Library;

namespace Plappy.Game;

/// <summary>
/// Turns what is in the playlist into the entries of a saved one, and back. A saved one keeps which of its people take which roles, by numbers,
/// not who they are: they are picked anew when it is loaded. No game access: the offline tests compile this file.
/// </summary>
internal static class SavedRequests
{
    /// <summary>
    /// The entries for these requests. The user is number 0. The others are numbered as they first come in the list, so someone has the same number
    /// in all of its entries, whatever role they take.
    /// </summary>
    public static List<PlaylistEntry> Save(IEnumerable<(PlayRequest Request, int Wait)> queued)
    {
        List<(PlayRequest Request, int Wait)> all = [.. queued];
        // In GPose the user needn't be in any of it.
        var first = all.Exists(each => each.Request.Picks?.Any(pick => pick is CastPick.You) != false) ? 1 : 0;
        // Someone can take several roles as copies: each copy counts as a person.
        var people = new List<(object? Who, int Copy)>();
        var entries = new List<PlaylistEntry>();
        foreach (var (request, wait) in all)
        {
            var roles = request.Picks?.Length ?? request.Partners.Length;
            // With one role there is no other way to play it, also in GPose.
            if (roles > 1 && request is { Picks: null, Shared: false })
            {
                entries.Add(new PlaylistEntry(request.AnimationId, wait, [request.MyRole, .. Enumerable.Range(0, roles).Where(role => role != request.MyRole)], true));
                continue;
            }
            var seated = new List<(int Person, int Role)>();
            var here = new List<object?>();
            for (var role = 0; role < roles; role++)
            {
                if (request.Picks != null ? request.Picks[role] is CastPick.You : role == request.MyRole)
                {
                    seated.Add((0, role));
                    continue;
                }
                object? who = request.Picks != null ? request.Picks[role] : request.Partners[role];
                var person = (who, here.Count(other => Equals(other, who)));
                here.Add(who);
                if (!people.Contains(person))
                    people.Add(person);
                seated.Add((first + people.IndexOf(person), role));
            }
            seated.Sort();
            var numbers = seated.ConvertAll(seat => seat.Person);
            entries.Add(new PlaylistEntry(request.AnimationId, wait, [.. seated.Select(seat => seat.Role)], People: numbers.SequenceEqual(Enumerable.Range(0, roles)) ? null : [.. numbers]));
        }
        return entries;
    }

    /// <summary>How many people have to be there for an entry, the user among them: up to its highest number, also when it skips someone.</summary>
    public static int Needs(PlaylistEntry entry) => entry.Alone ? 1 : (entry.People?[^1] ?? entry.Seats.Length - 1) + 1;

    /// <summary>Whether the user is in it, without whom it only plays in GPose.</summary>
    public static bool WithYou(PlaylistEntry entry) => entry.People is null or [0, ..];

    /// <summary>
    /// The request of a saved entry for the user and <paramref name="partners"/>, or in GPose for <paramref name="cast"/>, the user first in both:
    /// each takes the place of the number they have there. Null when it needs more people than there are, or outside GPose is without the user.
    /// </summary>
    public static PlayRequest? Load(PlaylistEntry entry, IReadOnlyList<string> partners, IReadOnlyList<CastPick>? cast)
    {
        var seats = entry.Seats;
        var uids = new string?[seats.Length];
        if (entry.Alone)
            return new PlayRequest(entry.AnimationId, seats[0], uids, null);
        if ((cast?.Count ?? partners.Count + 1) < Needs(entry) || cast == null && !WithYou(entry))
            return null;
        var picks = cast == null ? null : new CastPick[seats.Length];
        for (var seat = 0; seat < seats.Length; seat++)
        {
            var person = entry.People?[seat] ?? seat;
            if (picks != null)
                picks[seats[seat]] = cast![person];
            else if (person > 0)
                uids[seats[seat]] = partners[person - 1];
        }
        return new PlayRequest(entry.AnimationId, seats[0], uids, picks);
    }
}
