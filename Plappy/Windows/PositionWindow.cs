using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using LinkUi;
using Plappy.Game;

namespace Plappy.Windows;

/// <summary>
/// While it is open, a gizmo on your character moves and turns them; what it did can be kept with the animation that plays. In GPose the gizmo
/// is on whoever of the animation is picked here.
/// </summary>
internal sealed class PositionWindow : ToolWindow
{
    private readonly Director director;
    private readonly PositionGizmo gizmo;
    private int who;

    public PositionWindow(Director director) : base("Position###plappy-position")
    {
        (this.director, gizmo) = (director, new PositionGizmo(director));
        Size = new Vector2(300, 210);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void OnClose() => gizmo.End();

    protected override void OnPostDraw() => gizmo.Draw();

    protected override void DrawContent()
    {
        if (director.MoveProblem is { } problem)
        {
            Ui.HintWrapped(problem);
            return;
        }
        if (director.Grouped)
        {
            DrawGroup();
            return;
        }
        Ui.HintWrapped("Drag the arrows on your character to move, the ring to turn. Everyone sees it through Simple Heels.");
        ImGui.Spacing();
        if (Ui.PrimaryButton("Save with this animation", FontAwesomeIcon.Save, director.CanSave, -1))
            director.SavePosition();
        Ui.Tooltip(director.CanSave ? "Every time you play this role, you are put there again."
            : director.Active ? "It hasn't started yet, or isn't in your library." : "Play an animation from the library first.");
        if (Ui.IconTextButton(FontAwesomeIcon.Undo, "Move back"))
            director.MoveBack();
        Ui.Tooltip("To where you were before you moved yourself. A saved position is kept.");
        if (!director.HasSaved)
            return;
        ImGui.SameLine();
        if (Ui.IconTextButton(FontAwesomeIcon.Trash, "Forget saved"))
            director.ForgetPosition();
        Ui.Tooltip("The next time, you are not moved.");
    }

    /// <summary>In GPose: who the gizmo is on, and the places kept with the animation.</summary>
    private void DrawGroup()
    {
        var names = director.GroupNames;
        if (who >= names.Count)
            who = 0;
        Ui.HintWrapped("Drag the arrows on a character to move, the ring to turn. The first one takes everyone along.");
        ImGui.Spacing();
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##who", names[who]))
        {
            for (var i = 0; i < names.Count; i++)
                if (ImGui.Selectable($"{names[i]}##{i}", i == who) && i != who)
                {
                    // A drag doesn't go on with someone else.
                    gizmo.End();
                    who = i;
                }
            ImGui.EndCombo();
        }
        gizmo.Who = who;
        if (Ui.PrimaryButton("Save places", FontAwesomeIcon.Save, director.CanSaveLineUp, -1))
            director.SaveLineUp();
        Ui.Tooltip(director.CanSaveLineUp ? "Keeps where everyone stands now with this animation in GPose." : "For an animation of your library with more than one role.");
        if (director.HasSavedLineUp && director.PlayingId is { } playing && Ui.IconTextButton(FontAwesomeIcon.Trash, "Forget saved"))
            director.ForgetLineUp(playing);
    }
}
