using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>Slappy &amp; Grabby's DPS controls in the playing view: what they are set to comes with the state, and a change goes out as one.</summary>
internal static class SlappySection
{
    public static readonly string[] Spots = ["Pussy", "Anus", "Oral", "Tits", "L Hand", "R Hand"];

    // Slappy's own colours.
    private static readonly Vector4 Pink = new(1, .55f, .78f, 1), Receive = new(.72f, .28f, .52f, 1), Give = new(.82f, .50f, .12f, 1), Coral = new(1, .45f, .40f, 1);

    /// <summary>A climax lets some of <paramref name="hearts"/> fly.</summary>
    public static void Draw(PlayingState state, ref PlayingActions did, HeartParticles hearts)
    {
        var scale = Theme.Current.Metrics.Scale;
        var gap = 4 * scale;
        DrawStatus(state, scale);
        var (was, now) = (state.Slappy, state.Slappy);

        // All in one row where the panel is wide enough.
        var wide = ImGui.GetContentRegionAvail().X;
        var widest = 0f;
        foreach (var spot in Spots)
            widest = Math.Max(widest, ImGui.CalcTextSize(spot).X);
        var perRow = (wide - gap * (Spots.Length - 1)) / Spots.Length >= widest + 10 * scale ? Spots.Length : Spots.Length / 2;
        var tile = new Vector2(MathF.Floor((wide - gap * (perRow - 1)) / perRow), 0);
        for (var i = 0; i < Spots.Length; i++)
        {
            if (i % perRow != 0)
                ImGui.SameLine(0, gap);
            if (Chip.Draw(Spots[i], Spots[i], i == now.Spot, true, tile, Pink, Coral))
                now = now with { Spot = i };
        }

        ImGui.SetNextItemWidth(wide - Chip.Width("Align") - Chip.Width("Sync") - 2 * gap);
        var receives = now.Receives;
        if (Chip.Switch("##side", ref receives, "Give", "Receive", Give, Receive))
            now = now with { Receives = receives };
        ImGui.SameLine(0, gap);
        if (Chip.Draw("Align", "Align", now.Align, from: Pink, to: Coral))
            now = now with { Align = !now.Align };
        ImGui.SameLine(0, gap);
        if (Chip.Draw("Sync", "Sync", now.Sync, from: Pink, to: Coral))
            now = now with { Sync = !now.Sync };
        Ui.Tooltip("Sync animations");

        var heart = ImGui.GetFrameHeight();
        var percent = ImGui.CalcTextSize("400 %").X;
        ImGui.SetNextItemWidth(wide - percent - heart - 3 * gap);
        var speed = now.Speed;
        if (FancySlider.Draw("##slappy-speed", ref speed, 0, 4, true, true, Pink, Coral))
            now = now with { Speed = speed };
        if (!ImGui.IsItemActive())
            Ui.Tooltip("Slappy's speed. Right-click for 100 %.");
        ImGui.SameLine(0, gap);
        ImGui.AlignTextToFramePadding();
        Ui.Muted(FancySlider.Percent(speed));
        ImGui.SameLine(ImGui.GetCursorStartPos().X + wide - heart, 0);
        if (DrawClimax(hearts, heart))
            did.Climax = true;
        if (now != was)
            did.Slappy = now;
    }

    private static void DrawStatus(PlayingState state, float scale)
    {
        const string notYet = "Not connected yet";
        var palette = Theme.Current.Palette;
        var draw = ImGui.GetWindowDrawList();
        var dot = ImGui.GetCursorScreenPos() + new Vector2(5 * scale, ImGui.GetTextLineHeight() / 2);
        var colour = !state.SlappyLoaded ? palette.Hint : state.DpsOn ? palette.Success : palette.Warning;
        Paint.Glow(draw, dot, 3.5f * scale, Paint.Fade(colour, .4f), 4 * scale);
        draw.AddCircleFilled(dot, 3.5f * scale, ImGui.GetColorU32(colour));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 14 * scale);
        Ui.Muted(!state.SlappyLoaded ? "Slappy isn't loaded" : state.DpsOn ? "DPS is on" : "DPS is off");
        // Until Slappy takes these from other plugins.
        ImGui.SameLine(ImGui.GetCursorStartPos().X + ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(notYet).X, 0);
        Ui.Hint(notYet);
        Ui.Tooltip("Slappy & Grabby doesn't offer these to other plugins yet. They do nothing for now.");
    }

    private static bool DrawClimax(HeartParticles hearts, float size)
    {
        var clicked = ImGui.InvisibleButton("##climax", new Vector2(size));
        var item = ImGuiP.GetItemID();
        var held = ImGui.IsItemActive();
        var centre = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2;
        var lit = Motion.To(Motion.Id(item, 1), ImGui.IsItemHovered() ? 1 : 0, .07f);
        var beat = Motion.Beat(Motion.Id(item, 2), 1 + .6f * lit);
        var wide = size * (.84f + .08f * beat + .08f * lit - (held ? .08f : 0));
        var draw = ImGui.GetWindowDrawList();
        Hearts.Glow(draw, centre, wide * .9f, Paint.Fade(Coral, .3f + .2f * beat + .25f * lit));
        Hearts.Draw(draw, centre, wide, Paint.Mix(Pink, Coral, .35f + .3f * beat));
        if (!held)
            Ui.Tooltip("Climax");
        if (clicked)
            hearts.Burst(centre, 16, .4f);
        return clicked;
    }
}
