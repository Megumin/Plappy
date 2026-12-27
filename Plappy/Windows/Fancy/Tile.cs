using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>
/// What a tile of the library is made of: the card, the light behind a preview, the fade under the title, and the frame. There are many of
/// them on screen, so little is drawn for one at rest.
/// </summary>
internal static class Tile
{
    public static float Rounding => 11 * Theme.Current.Metrics.Scale;

    /// <summary>The colour the card has below its preview, where the title is.</summary>
    private static Vector4 Foot => Paint.Mix(Theme.Current.Palette.Window, Paint.Violet, .11f);

    /// <summary>The card. <paramref name="lit"/> goes from 0 to 1 under the mouse, <paramref name="on"/> while it is picked.</summary>
    public static void Back(ImDrawListPtr draw, Vector2 min, Vector2 max, float lit, float on)
    {
        if (lit > 0 || on > 0)
            Paint.Glow(draw, min, max, Paint.Fade(Paint.Mix(Paint.Pink, Paint.Violet, .4f), .18f * lit + .22f * on), Rounding, 6 * Theme.Current.Metrics.Scale);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Foot), Rounding);
    }

    /// <summary>Behind a preview that isn't a picture: a soft light from above.</summary>
    public static void Backdrop(ImDrawListPtr draw, Vector2 at, float side, ImDrawFlags corners) =>
        Paint.GradientRect(draw, at, at + new Vector2(side), Paint.Mix(Foot, Paint.Pink, .13f), Foot, Rounding, down: true, corners);

    /// <summary>In place of a preview there isn't (yet): an icon that says why.</summary>
    public static void StandIn(ImDrawListPtr draw, Vector2 at, float side, FontAwesomeIcon icon) =>
        Paint.Icon(draw, icon, at + new Vector2(.5f, .45f) * side, new Vector4(1, 1, 1, .7f));

    /// <summary>Over the lower part of a picture, so the title can be read on any.</summary>
    public static void Fade(ImDrawListPtr draw, Vector2 at, float side) =>
        Paint.GradientRect(draw, at + new Vector2(0, .64f * side), at + new Vector2(side), Paint.Fade(Foot, 0), Foot, 0, down: true);

    /// <summary>The line round it: hardly there at rest, soft under the mouse, clear while it is picked.</summary>
    public static void Frame(ImDrawListPtr draw, Vector2 min, Vector2 max, float lit, float on)
    {
        var strong = Math.Max(.6f * lit, on);
        if (strong < 1)
            draw.AddRect(min, max, ImGui.GetColorU32(new Vector4(1, 1, 1, .07f * (1 - strong))), Rounding, ImDrawFlags.None, 1);
        if (strong > 0)
            Paint.GradientFrame(draw, min, max, Paint.Fade(Paint.Pink, strong), Paint.Fade(Paint.Violet, strong), Rounding, (1.4f + .8f * on) * Theme.Current.Metrics.Scale);
    }

    /// <summary>An icon in a corner, on a dark spot so it shows on any picture.</summary>
    public static void Badge(ImDrawListPtr draw, FontAwesomeIcon icon, Vector2 centre, Vector4 colour)
    {
        draw.AddCircleFilled(centre, 11 * Theme.Current.Metrics.Scale, ImGui.GetColorU32(new Vector4(0, 0, 0, .38f)));
        Paint.Icon(draw, icon, centre, colour);
    }
}
