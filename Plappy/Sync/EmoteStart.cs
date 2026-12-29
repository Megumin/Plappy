namespace Plappy.Sync;

/// <summary>One start of your real emote. A missed loop gets one more try before AnimLock takes away Simple Heels movement.</summary>
internal sealed class EmoteStart
{
    private long? asked;
    private bool done;

    /// <summary>Whether to ask the game now. Seeing even the lead-in means it took the request.</summary>
    public bool Due(bool loops, bool showing, long now)
    {
        done |= showing;
        if (done || asked is { } first && now - first <= OnceRound.OwnTime)
            return false;
        done = !loops || asked != null;
        asked = now;
        return true;
    }
}
