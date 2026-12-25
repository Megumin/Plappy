using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;

namespace Plappy.Windows.Fancy;

/// <summary>
/// A rounded panel with a title that is as high as what is drawn in it. <see cref="End"/> belongs in a finally. A card can't hold another one,
/// nor anything else that splits the window's draw list into channels (a table has its own).
/// </summary>
internal static class Card
{
    private const float Rounding = 12, PadX = 12, PadY = 10;

    private static Vector2 start;
    private static float wide, regionEnd, workEnd;
    private static bool pushed;

    /// <summary>Ends the card that <see cref="Open"/> began.</summary>
    public readonly ref struct Scope : IDisposable
    {
        public void Dispose() => End();
    }

    /// <summary>A card for a using. What is in it keeps the ids it would have without one.</summary>
    public static Scope Open(string title, FontAwesomeIcon icon)
    {
        Begin(null, title, icon);
        return default;
    }

    /// <summary>
    /// A width of 0 takes what is left of the line. The space left inside (<c>GetContentRegionAvail</c>, wrapped text) ends at its padding. With
    /// an id, the items in it are found under it.
    /// </summary>
    public static void Begin(string? id, string title, FontAwesomeIcon icon, float width = 0)
    {
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        pushed = id != null;
        if (id != null)
            ImGui.PushID(id);
        start = ImGui.GetCursorScreenPos();
        wide = width > 0 ? width : Math.Max(1, ImGui.GetContentRegionAvail().X);
        // The panel goes behind the content, once its height is known.
        draw.ChannelsSplit(2);
        draw.ChannelsSetCurrent(1);
        var window = ImGuiP.GetCurrentWindow();
        (regionEnd, workEnd) = (window.ContentRegionRect.Max.X, window.WorkRect.Max.X);
        window.ContentRegionRect.Max.X = window.WorkRect.Max.X = start.X + wide - PadX * scale;
        ImGui.SetCursorScreenPos(start + new Vector2(PadX, PadY) * scale);
        ImGui.BeginGroup();

        var glyph = Paint.IconSize(icon);
        using (Fonts.Title())
        {
            var at = ImGui.GetCursorScreenPos();
            var height = Math.Max(glyph.Y, ImGui.GetTextLineHeight());
            Paint.Icon(draw, icon, at + new Vector2(glyph.X / 2, height / 2), Paint.Pink);
            Paint.GradientText(draw, at + new Vector2(glyph.X + 7 * scale, (height - ImGui.GetTextLineHeight()) / 2), title, Paint.Pink, Paint.Violet);
            ImGui.Dummy(new Vector2(1, height + 2 * scale));
        }
    }

    public static void End()
    {
        var palette = Theme.Current.Palette;
        var scale = Theme.Current.Metrics.Scale;
        var draw = ImGui.GetWindowDrawList();
        ImGui.EndGroup();
        var size = new Vector2(wide, ImGui.GetItemRectMax().Y + PadY * scale - start.Y);
        draw.ChannelsSetCurrent(0);
        Paint.GradientRect(draw, start, start + size, Paint.Mix(palette.Panel, Paint.Violet, .16f), Paint.Mix(palette.Panel, Paint.Pink, .04f), Rounding * scale, down: true);
        draw.AddRect(start, start + size, ImGui.GetColorU32(Paint.Fade(palette.Accent, .25f)), Rounding * scale, ImDrawFlags.None, 1);
        draw.ChannelsMerge();
        var window = ImGuiP.GetCurrentWindow();
        (window.ContentRegionRect.Max.X, window.WorkRect.Max.X) = (regionEnd, workEnd);
        // The card itself is the item the next one goes below or beside.
        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(size);
        if (pushed)
            ImGui.PopID();
    }
}
