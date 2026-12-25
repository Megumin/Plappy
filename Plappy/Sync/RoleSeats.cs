namespace Plappy.Sync;

/// <summary>
/// Which role each row of the role sliders sits on: every role once. A row is a person and stays where it is on screen; only its seat changes.
/// </summary>
internal sealed class RoleSeats
{
    private int[] seats = [];

    /// <summary>Each row on the role of its own number.</summary>
    public RoleSeats(int count) => Resize(count);

    public int Count => seats.Length;

    /// <summary>The role a row sits on.</summary>
    public int this[int row] => seats[row];

    /// <summary>The row that sits on a role, or -1.</summary>
    public int RowAt(int role) => Array.IndexOf(seats, role);

    /// <summary>The role of each row, for <see cref="Carry"/> after a move.</summary>
    public int[] ToArray() => [.. seats];

    /// <summary>Puts a row on a role. Everyone from there to where it was moves one role towards the one it left. Whether anything changed.</summary>
    public bool Move(int row, int role)
    {
        if (row < 0 || row >= seats.Length || role < 0 || role >= seats.Length || seats[row] == role)
            return false;
        var from = seats[row];
        for (var i = 0; i < seats.Length; i++)
            if (from < role && seats[i] > from && seats[i] <= role)
                seats[i]--;
            else if (role < from && seats[i] >= role && seats[i] < from)
                seats[i]++;
        seats[row] = role;
        return true;
    }

    /// <summary>With fewer, the last rows go and the others close up in the order they sit in. With more, the new rows take the new roles.</summary>
    public void Resize(int count)
    {
        var next = new int[count];
        for (var row = 0; row < count; row++)
        {
            next[row] = row;
            if (row >= seats.Length)
                continue;
            next[row] = 0;
            for (var other = 0; other < count && other < seats.Length; other++)
                if (seats[other] < seats[row])
                    next[row]++;
        }
        seats = next;
    }

    /// <summary>What was by role before a move, by role after it: every row keeps its own. <paramref name="before"/> is <see cref="ToArray"/> from before.</summary>
    public T[] Carry<T>(int[] before, T[] byRole)
    {
        var next = new T[seats.Length];
        for (var row = 0; row < seats.Length; row++)
            next[seats[row]] = byRole[before[row]];
        return next;
    }
}
