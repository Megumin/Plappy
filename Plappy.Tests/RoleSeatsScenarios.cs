using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

/// <summary>Who sits on which role as the role sliders are dragged.</summary>
internal static class RoleSeatsScenarios
{
    private static string Held(RoleSeats seats) => string.Join(' ', seats.ToArray());

    /// <summary>The seats after some moves, each a row and the role it goes to.</summary>
    private static RoleSeats After(int count, params (int Row, int Role)[] moves)
    {
        var seats = new RoleSeats(count);
        foreach (var (row, role) in moves)
            Check(seats.Move(row, role), $"row {row} moves to {role}");
        return seats;
    }

    public static void Moves()
    {
        Same("0 1", Held(new RoleSeats(2)), "everyone begins on their own");
        Same("1 0", Held(After(2, (0, 1))), "two swap");
        Same("1 0", Held(After(2, (1, 0))), "whoever is dragged");
        Same("0 1", Held(After(2, (0, 1), (0, 0))), "and swap back");

        Same("1 0 2", Held(After(3, (0, 1))), "of three, the third stays");
        Same("2 0 1", Held(After(3, (0, 2))), "across two, both others move up one");
        Same("1 2 0", Held(After(3, (2, 0))), "and down one the other way");
        Same("0 1 2", Held(After(3, (0, 1), (0, 2), (0, 1), (0, 0))), "a drag there and back leaves everyone where they were");
        Same(Held(After(3, (0, 2))), Held(After(3, (0, 1), (0, 2))), "stop by stop or at once is the same");

        Same("0 3 1 2", Held(After(4, (1, 3))), "of four, only those between move");
        Same("0 2 3 1", Held(After(4, (3, 1))), "in both directions");
        Same("1 3 0 2", Held(After(4, (1, 3), (2, 0))), "a second one goes by the seats of now");

        var seats = After(4, (1, 3), (2, 0));
        Same("2 0 3 1", string.Join(' ', Enumerable.Range(0, 4).Select(seats.RowAt)), "the row on each role");
        Same(-1, seats.RowAt(4), "nobody on a role there isn't");
        Same(3, seats[1], "the role of a row");
        Same(4, seats.Count, "how many");
    }

    public static void Refused()
    {
        var seats = After(3, (0, 2));
        foreach (var (row, role) in new[] { (0, 2), (1, 0), (-1, 0), (3, 0), (0, -1), (0, 3) })
            Check(!seats.Move(row, role), $"row {row} to {role} changes nothing");
        Same("2 0 1", Held(seats), "and nobody moved");
        Check(!new RoleSeats(1).Move(0, 0), "alone there is nowhere to go");
        Check(!new RoleSeats(0).Move(0, 0), "nor with nobody");
    }

    public static void Resized()
    {
        var seats = After(3, (0, 2));
        seats.Resize(4);
        Same("2 0 1 3", Held(seats), "one more takes the new role");
        seats.Resize(2);
        Same("1 0", Held(seats), "with fewer they close up in their order");
        seats.Resize(2);
        Same("1 0", Held(seats), "the same number changes nothing");
        seats.Resize(0);
        Same(0, seats.Count, "nobody");
        seats.Resize(3);
        Same("0 1 2", Held(seats), "and from nobody each on their own");
    }

    public static void Carried()
    {
        var seats = new RoleSeats(4);
        string[] people = ["Ann", "Bea", "Cid", "Dee"];
        foreach (var (row, role) in new[] { (0, 2), (3, 0), (1, 3), (1, 1) })
        {
            var before = seats.ToArray();
            seats.Move(row, role);
            people = seats.Carry(before, people);
            Same("Ann Bea Cid Dee", string.Join(' ', Enumerable.Range(0, 4).Select(each => people[seats[each]])), $"every row keeps its person as {row} goes to {role}");
        }
        Same("Dee Bea Cid Ann", string.Join(' ', people), "and the roles have them in the new order");
    }
}
