using System.Numerics;
using Dalamud.Bindings.ImGui;
using LinkUi;
using Plappy.Game;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>
/// While it is open, a gizmo on your character moves and turns them; what it did can be kept with the animation that plays. In GPose the gizmo
/// is on whoever of the animation is picked here or in the playing view.
/// </summary>
internal sealed class PositionWindow : ToolWindow
{
    private readonly Director director;
    private readonly PositionGizmo gizmo;

    public PositionWindow(Director director) : base("Position###plappy-position")
    {
        (this.director, gizmo) = (director, new PositionGizmo(director));
        Size = new Vector2(300, 210);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <summary>In GPose, whom of the animation's people the gizmo is on.</summary>
    public int Who
    {
        get => gizmo.Who;
        set
        {
            if (gizmo.Who == value)
                return;
            // A drag doesn't go on with someone else.
            gizmo.End();
            gizmo.Who = value;
        }
    }

    /// <summary>What can be done with the places of what plays now.</summary>
    public PlaceState Places => director.Grouped ? new PlaceState(true, director.CanSaveLineUp, director is { HasSavedLineUp: true, PlayingId: not null }, director.Active)
        : new PlaceState(false, director.CanSave, director.HasSaved, director.Active);

    public void Do(PlaceAction action)
    {
        switch (action)
        {
            case PlaceAction.Save when director.Grouped: director.SaveLineUp(); break;
            case PlaceAction.Save: director.SavePosition(); break;
            case PlaceAction.MoveBack: director.MoveBack(); break;
            case PlaceAction.Forget when director is { Grouped: true, PlayingId: { } playing }: director.ForgetLineUp(playing); break;
            case PlaceAction.Forget: director.ForgetPosition(); break;
        }
    }

    public override void OnClose() => gizmo.End();

    protected override void OnPostDraw() => gizmo.Draw();

    protected override void DrawContent()
    {
        if (director.MoveProblem is { } problem)
        {
            Notice.Draw(Severity.Info, problem);
            return;
        }
        if (director.Grouped)
            DrawGroup();
        else
        {
            Ui.HintWrapped("Drag the arrows on your character to move, the ring to turn. Everyone sees it through Simple Heels.");
            ImGui.Spacing();
        }
        Do(PlaceButtons.Draw(Places));
    }

    /// <summary>In GPose: who the gizmo is on.</summary>
    private void DrawGroup()
    {
        var names = director.MoveNames;
        if (Who >= names.Count)
            Who = 0;
        Ui.HintWrapped("Drag the arrows on a character to move, the ring to turn. The last choice in the list moves everyone together.");
        ImGui.Spacing();
        ImGui.SetNextItemWidth(-1);
        if (!ImGui.BeginCombo("##who", names[Who]))
            return;
        for (var i = 0; i < names.Count; i++)
            if (ImGui.Selectable($"{names[i]}##{i}", i == Who))
                Who = i;
        ImGui.EndCombo();
    }
}
