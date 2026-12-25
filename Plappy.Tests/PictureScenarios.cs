using System.Numerics;
using Plappy.Sync;
using static Plappy.Tests.Support;

namespace Plappy.Tests;

internal static class PictureScenarios
{
    private static readonly Vector2 Screen = new(3440, 1440);

    private static (Vector2 Corner, float Side)? Around(float left, float top, float right, float bottom) => PictureFrame.Around(new(left, top), new(right, bottom), Screen);

    public static void Frame()
    {
        // A pair in the middle of the screen: the square is their height and the room around them, centred on them.
        var middle = Around(1500, 400, 1900, 1100);
        Check(middle is { } found && Math.Abs(found.Side - 700 / .84f) < .01f && Math.Abs(found.Corner.X + found.Side / 2 - 1700) < .01f && Math.Abs(found.Corner.Y + found.Side / 2 - 750) < .01f,
            "a pair in the middle");

        // Near an edge the square is pushed back onto the screen and they are still whole in it.
        var low = Around(1500, 580, 1900, 1380);
        Check(low is { } pushed && Math.Abs(pushed.Corner.Y + pushed.Side - 1440) < .01f && pushed.Corner.Y + pushed.Side * .96f >= 1380, "near the bottom edge");
        Check(Around(100, 400, 500, 1100) is { Corner.X: >= 0 }, "near the left edge");

        // Someone partly or wholly off the screen is no picture, whichever edge.
        Same(null, Around(1096, 1114, 2207, 2497), "feet far below the screen");
        Same(null, Around(1500, 700, 1900, 1436), "feet at the very edge");
        Same(null, Around(-200, 400, 300, 1100), "off to the left");
        Same(null, Around(3200, 400, 3600, 1100), "off to the right");
        Same(null, Around(1500, -300, 1900, 600), "head above the screen");
        Same(null, Around(4000, 400, 4400, 1100), "wholly off it");

        // On the screen, but wider apart than the screen is high: the square can't hold both.
        Same(null, Around(800, 500, 2600, 900), "wider than the screen is high");
        Check(Around(1100, 500, 2300, 900) is { Side: > 1200 and <= 1440 }, "as wide as still fits");

        // Nobody, and a group too far away to see.
        Same(null, PictureFrame.Around(new(float.MaxValue), new(float.MinValue), Screen), "nobody");
        Same(null, Around(1700, 700, 1720, 730), "too small");

        // An upright screen: the width is the limit.
        Check(PictureFrame.Around(new(300, 600), new(700, 1300), new(1080, 1920)) is { Side: > 800 }, "an upright screen");
        Same(null, PictureFrame.Around(new(20, 600), new(1060, 1300), new(1080, 1920)), "an upright screen, too wide");
    }
}
