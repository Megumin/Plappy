using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Plappy.Sync;

namespace Plappy.Game;

/// <summary>
/// The speed of a character's timelines: what starts and ends an emote's clips, on the body and on its props, with its sounds and effects. The
/// game computes it anew every frame, so Plappy's part goes on right after. Set from the framework thread.
/// </summary>
internal sealed unsafe class TimelineSpeed : IDisposable
{
    // Read from the game itself (2026.11.25). ClientStructs' TimelineContainer.CalculateAndApplyOverallSpeed is a twin of this one that nothing
    // calls: they are the same up to the last four numbers here. This one is called for every character in its update.
    private const string Compute = "40 53 48 83 EC 30 48 8B D9 0F 29 74 24 ?? 48 8B 49 08 E8 ?? ?? ?? ?? 0F 28 F0 0F 57 C9 0F 2F F1 0F 86 ?? ?? ?? ?? 48 8B 4B 08 48 8B 01 FF 50 10 " +
        "83 F8 08 75 60 48 8B 4B 08 48 89 7C 24 ?? E8 ?? ?? ?? ?? 48 8B F8 48 85 C0 74 45 66 83 B8 ?? ?? ?? ?? ?? 74 3B 48 8D 88 ?? ?? ?? ?? E8 ?? ?? ?? ?? 84 C0 74 2B 0F B7 8F ?? ?? ?? ?? " +
        "E8 ?? ?? ?? ?? 48 85 C0 74 1A 0F B6 40 50 66 0F 6E C0 0F 5B C0 F3 0F 59 C6 0F 28 F0 F3 0F 5E 35 ?? ?? ?? ?? 48 8B 7C 24 ?? 0F B6 83 ?? ?? ?? ?? A8 02";
    // In Flags3: the speed goes on the timelines later in the same update, and only with this set.
    private const byte Changed = 4;

    private delegate void ComputeDelegate(TimelineContainer* timeline);

    private readonly TimedActors timed = new();
    private readonly HookWatch watch = new();
    private readonly IPluginLog log;
    private readonly Hook<ComputeDelegate>? hook;
    // The game calls it for every character it updates, so for any at all is enough.
    private volatile bool ran;

    public TimelineSpeed(IGameInteropProvider interop, IPluginLog log)
    {
        this.log = log;
        try
        {
            hook = interop.HookFromSignature<ComputeDelegate>(Compute, Computed);
            hook.Enable();
        }
        catch (Exception e)
        {
            hook?.Dispose();
            hook = null;
            log.Warning(e, "This game version doesn't have the function that sets a timeline's speed, so an animation's speed goes on its clips instead.");
        }
    }

    /// <summary>Whether it can be set at all, which only shows once the game has called the function. If not, the clips have to get the speed one by one.</summary>
    public bool Works => watch.Works;

    /// <summary>Every tick, before anything is set. <paramref name="idle"/>: nothing plays. <paramref name="present"/>: a character is there and drawn.</summary>
    public void Look(bool idle, bool present, long now)
    {
        if (hook != null && watch.Look(ran, idle, present, now))
            log.Warning("The game doesn't call the function found for a timeline's speed, so an animation's speed goes on its clips instead.");
    }

    /// <summary>These characters' timelines go at <paramref name="rate"/> times the game's speed, and nobody else's. Told every tick.</summary>
    public void Set(IReadOnlyList<nint> characters, float rate) => timed.Set(Works ? characters : [], rate);

    private void Computed(TimelineContainer* timeline)
    {
        ran = true;
        if (timed.Of((nint)timeline->OwnerObject) is not { } actor)
        {
            hook!.Original(timeline);
            return;
        }
        timeline->OverallSpeed = actor.Before(timeline->OverallSpeed);
        hook!.Original(timeline);
        timeline->OverallSpeed = actor.After(timeline->OverallSpeed);
        // Every frame: a prop that has just been made gets it too.
        timeline->Flags3 |= Changed;
    }

    /// <summary>The game has its own speed on everyone again with its next update.</summary>
    public void Dispose()
    {
        timed.Set([], 1);
        hook?.Dispose();
    }
}
