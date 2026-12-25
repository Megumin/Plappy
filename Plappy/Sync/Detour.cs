using System.Text.RegularExpressions;

namespace Plappy.Sync;

/// <summary>
/// Someone who went on from the animation to something else on purpose. An emote that plays once is only a detour: once it is over, they come
/// back. Another loop or pose is where they want to be, so they <paramref name="stay"/> there, also after it. No game access: the offline tests
/// compile this file.
/// </summary>
internal sealed partial class Detour(bool stay)
{
    // The mode of what they left can last a moment into the next emote.
    private const long LoopTime = 1000;
    // Between two emotes there may be a moment of nothing.
    private const long OverTime = 500;

    // What the game goes back to by itself: the standing idles, with a weapon drawn in any style or a parasol, and the numbered standing poses,
    // with a parasol too. Keys from the game's ActionTimeline sheet (2026-12-25).
    [GeneratedRegex(@"^((normal|battle|battle/style\d+|ornament)/idle(_rrp)?|emote/pose\d\d_loop|ornament_sp/[^/]+/onm_pose\d\d_loop)$")]
    private static partial Regex Idles();

    // In the game's normal mode, any of its idles, as for an accessory or a tool in hand.
    [GeneratedRegex(@"(^|/)(o_)?idle[^/]*$")]
    private static partial Regex AnyIdle();

    private bool stays = stay;
    private long? loopsSince, idleSince;

    /// <summary>Whether timeline <paramref name="key"/> is one the game goes back to by itself; <paramref name="normal"/>: they are in its normal mode.</summary>
    public static bool Rests(string? key, bool normal) => key != null && (Idles().IsMatch(key) || normal && AnyIdle().IsMatch(key));

    /// <summary>Whether they are to come back now. <paramref name="loops"/>: they are in another loop or pose; <paramref name="idle"/>: in nothing of their own.</summary>
    public bool Over(bool loops, bool idle, long now)
    {
        loopsSince = loops ? loopsSince ?? now : null;
        idleSince = idle && !loops ? idleSince ?? now : null;
        stays |= now - loopsSince >= LoopTime;
        return !stays && now - idleSince >= OverTime;
    }
}
