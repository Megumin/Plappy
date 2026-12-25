using Dalamud.Plugin.Services;

namespace Plappy.Game;

/// <summary>
/// The redraws that were put off as an animation ended for another: whoever goes right on into that one is drawn again with its files, which
/// takes the old ones off them as well, so they vanish once and not twice. Something is only owed while an animation plays or is about to, and
/// whoever isn't drawn again by it gets the redraw from here (<see cref="Pay"/>). Framework thread only.
/// </summary>
internal sealed class OwedRedraws(PenumbraLink penumbra, IObjectTable objects)
{
    private readonly Dictionary<int, (nint Address, Action After)> owed = [];

    /// <param name="after">What follows the redraw, when it is made from here.</param>
    public void Owe(int index, nint address, Action after) => owed[index] = (address, after);

    /// <summary>Whether the actor still has files from the animation before loaded.</summary>
    public bool Owes(int index) => owed.TryGetValue(index, out var one) && objects.GetObjectAddress(index) == one.Address;

    /// <summary>They are drawn again for another reason, or gone.</summary>
    public void Settled(int index) => owed.Remove(index);

    /// <summary>Makes them all, but for the actors at <paramref name="going"/>.</summary>
    public void Pay(IReadOnlyCollection<int>? going = null)
    {
        foreach (var (index, (_, after)) in owed.Where(one => going?.Contains(one.Key) != true).ToArray())
        {
            var here = Owes(index);
            owed.Remove(index);
            if (!here)
                continue;
            penumbra.Redraw(index);
            after();
        }
    }
}
