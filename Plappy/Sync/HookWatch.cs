namespace Plappy.Sync;

/// <summary>
/// Whether a hook can be relied on. That its pattern was found doesn't say that the game calls the function: after a patch it may be one that
/// nothing calls. No game access: the offline tests compile this file.
/// </summary>
internal sealed class HookWatch
{
    /// <summary>How long a character may be there without the hook running before that is worth a word, in milliseconds.</summary>
    public const long Patience = 5000;

    // Since when there has been one; null while there is none.
    private long? since;
    private bool told;

    public bool Works { get; private set; }

    /// <summary>
    /// Every tick; true once, when the hook should have run by now. It counts from the first look with nothing playing (<paramref name="idle"/>):
    /// an animation that began without it goes on without it, or its speed would be there twice.
    /// </summary>
    public bool Look(bool ran, bool idle, bool present, long now)
    {
        Works |= ran && idle;
        if (ran || !present)
        {
            since = null;
            return false;
        }
        since ??= now;
        if (told || now - since < Patience)
            return false;
        return told = true;
    }
}
