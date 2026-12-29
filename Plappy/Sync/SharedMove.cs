using System.Numerics;

namespace Plappy.Sync;

/// <summary>One partner's new place relative to where the host stands. Slappy can skip packets, so never send a delta.</summary>
internal readonly record struct SharedMove(int Role, int Number, Placement Place)
{
    // Four decimals on the wire.
    public static bool InReach(Placement place, bool rounded = false) => new Vector3(place.Left, place.Up, place.Forward).Length() <= LineUp.Reach + (rounded ? .0001f : 0) &&
        Math.Abs(place.Turn) <= 360;
}

/// <summary>Roles in the host's order. Turn a group about the person the handles sit on.</summary>
internal readonly record struct MoveTarget(string Name, int Pivot, int Mask)
{
    public bool Includes(int role) => (Mask & 1 << role) != 0;

    public static MoveTarget[] Choices(IReadOnlyList<string> names, int self)
    {
        var all = (1 << names.Count) - 1;
        var mine = 1 << self;
        var choices = new List<MoveTarget> { new("Self", self, mine) };
        for (var i = 0; i < names.Count; i++)
            if (i != self)
                choices.Add(new MoveTarget(names[i], i, 1 << i));
        if (names.Count > 2)
            choices.Add(new MoveTarget("Partners", choices[1].Pivot, all ^ mine));
        choices.Add(new MoveTarget("All", self, all));
        return [.. choices];
    }
}

/// <summary>Keep the formation from the start of the drag. Partners can still be catching up with a previous frame.</summary>
internal sealed class SharedDrag(MoveTarget target, IReadOnlyList<Standing> start)
{
    private readonly Placement[] relative = [.. start.Select(one => Placement.Between(start[target.Pivot].At, start[target.Pivot].Yaw, one.At, one.Yaw))];

    public MoveTarget Target => target;

    /// <summary>Stop the whole group at the reach limit, so no one gets left behind.</summary>
    public bool TryPlace(Placement pivot, Span<Placement> result)
    {
        for (var i = 0; i < relative.Length; i++)
        {
            if (!target.Includes(i))
                continue;
            result[i] = relative[i].On(pivot);
            if (!SharedMove.InReach(result[i]))
                return false;
        }
        return true;
    }
}
