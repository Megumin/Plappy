using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>The row below the play buttons that puts an animation into the playlist: its timer, and the button.</summary>
internal static class QueueRow
{
    /// <summary>True when it is to be added. Some of <paramref name="hearts"/> fly from the button then.</summary>
    public static bool Draw(ref int wait, bool enabled, string tip, HeartParticles hearts)
    {
        var scale = Theme.Current.Metrics.Scale;
        wait = WaitField.Draw("##queue-wait", wait, 76 * scale, FontAwesomeIcon.Clock) ?? wait;
        ImGui.SameLine(0, 6 * scale);
        var clicked = Chip.Draw("##queue-add", "Add to playlist", false, enabled, new Vector2(ImGui.GetContentRegionAvail().X, 0), icon: FontAwesomeIcon.List);
        if (clicked)
            hearts.Burst((ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) / 2, 14, .4f);
        Ui.Tooltip(tip);
        return clicked;
    }
}
