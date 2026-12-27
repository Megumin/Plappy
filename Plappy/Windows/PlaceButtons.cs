using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

internal enum PlaceAction
{
    None,
    Save,
    MoveBack,
    Forget,
}

/// <summary>
/// What can be done with the place someone was moved to. <paramref name="Group"/>: everyone's in GPose, rather than yours. <paramref name="Playing"/>:
/// whether anything plays.
/// </summary>
internal readonly record struct PlaceState(bool Group, bool CanSave, bool HasSaved, bool Playing)
{
    /// <summary>Whether it is you who is moved, with Simple Heels.</summary>
    public bool MovesBack { get; init; }
}

/// <summary>The buttons that keep and forget places: with their names in the position window, as icons in the playing view.</summary>
internal static class PlaceButtons
{
    public static PlaceAction Draw(PlaceState state)
    {
        var action = PlaceAction.None;
        var save = state.Group ? "Save places" : "Save with this animation";
        if (Chip.Draw(save, save, true, state.CanSave, icon: FontAwesomeIcon.Save))
            action = PlaceAction.Save;
        Ui.Tooltip(SaveTip(state));
        if (state.MovesBack)
        {
            if (Chip.Draw("Move back", "Move back", false, icon: FontAwesomeIcon.Undo))
                action = PlaceAction.MoveBack;
            Ui.Tooltip("To where you were before you moved yourself. A saved position is kept.");
            if (state.HasSaved)
                ImGui.SameLine();
        }
        if (!state.HasSaved)
            return action;
        if (Chip.Draw("Forget saved", "Forget saved", false, icon: FontAwesomeIcon.Trash))
            action = PlaceAction.Forget;
        if (!state.Group)
            Ui.Tooltip("The next time, you are not moved.");
        return action;
    }

    /// <summary>How many <see cref="DrawIcons"/> draws.</summary>
    public static int Icons(PlaceState state) => state.MovesBack ? 3 : 2;

    /// <summary>One below the other, each of a size, with a gap below each.</summary>
    public static PlaceAction DrawIcons(PlaceState state, Vector2 size, float gap)
    {
        var action = PlaceAction.None;
        var at = ImGui.GetCursorScreenPos();
        if (Button("##save", FontAwesomeIcon.Save, state.CanSave, SaveTip(state)))
            action = PlaceAction.Save;
        if (state.MovesBack && Button("##back", FontAwesomeIcon.Undo, true, "Back to where you were before you moved yourself. A saved position is kept."))
            action = PlaceAction.MoveBack;
        if (Button("##forget", FontAwesomeIcon.Trash, state.HasSaved, !state.HasSaved ? "Nothing is saved with this animation."
                : state.Group ? "Forgets the saved places." : "Forgets the saved position. The next time, you are not moved."))
            action = PlaceAction.Forget;
        return action;

        bool Button(string id, FontAwesomeIcon icon, bool enabled, string tip)
        {
            ImGui.SetCursorScreenPos(at);
            at.Y += size.Y + gap;
            var clicked = Chip.Draw(id, string.Empty, false, enabled, size, icon: icon);
            Ui.Tooltip(tip);
            return clicked;
        }
    }

    private static string SaveTip(PlaceState state) => state.Group
        ? state.CanSave ? "Keeps where everyone stands now with this animation." : "For an animation of your library with more than one role."
        : state.CanSave ? "Keeps where you are with this animation. Every time you play this role, you are put there again."
        : state.Playing ? "It hasn't started yet, or isn't in your library." : "Play an animation from the library first.";
}
