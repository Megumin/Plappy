using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using LinkUi;
using Plappy.Game;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>Move yourself during a real loop, independently of the library, the playing panel and the gizmo's target.</summary>
internal sealed class MoveOverlay : Window
{
    private readonly Configuration config;
    private readonly Director director;
    private readonly PlayingControl playing;
    private readonly PictureJob job;
    private readonly IGameGui gui;
    private (Vector3 At, float Yaw)? held;
    private int generation;

    public MoveOverlay(Configuration config, Director director, PlayingControl playing, PictureJob job, IGameGui gui)
        : base("Plappy: Move###plappy-loop-move", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoDocking |
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoFocusOnAppearing)
    {
        (this.config, this.director, this.playing, this.job, this.gui) = (config, director, playing, job, gui);
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
    }

    public override void PreOpenCheck()
    {
        // The game updates between the framework tick and drawing. Don't use the previous loop's drag for even one frame.
        if (config.MoveOverlay && !director.Active)
            director.ObserveMoveLoop();
        var loop = director.LocalLoop;
        IsOpen = loop.Show(config.MoveOverlay, playing.Plays || director.Active || job.Running || gui.GameUiHidden) && director.CanMoveSelf;
        if (!IsOpen || generation != loop.Generation)
            LetGo();
        generation = loop.Generation;
    }

    public override void PreDraw()
    {
        var view = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(view.WorkPos + view.WorkSize * new Vector2(.95f, .65f), ImGuiCond.FirstUseEver, new Vector2(1, .5f));
        ImGui.SetNextWindowSize(new Vector2(232 * Theme.Current.Metrics.Scale + 2 * ImGui.GetStyle().WindowPadding.X, 0));
    }

    public override void Draw()
    {
        if (director.Drawn() is not { } drawn)
            return;
        var scale = Theme.Current.Metrics.Scale;
        var pad = MathF.Round(72 * scale);
        var icon = MathF.Round(30 * scale);
        var at = ImGui.GetCursorScreenPos();
        var right = at.X + ImGui.GetContentRegionAvail().X;
        var did = new PlayingActions();
        // A held control must not carry a drag from one loop into another.
        ImGui.PushID(generation);
        PlayingView.DrawPad(pad, icon, PlayingControl.Facing(held?.Yaw ?? drawn.Yaw), ref did);
        ImGui.SetCursorScreenPos(new Vector2(right - icon, at.Y));
        if (Chip.Draw("##hide", string.Empty, false, size: new Vector2(icon), icon: FontAwesomeIcon.Times))
            director.LocalLoop.Dismiss();
        Ui.Tooltip("Hide Move for this loop.");
        ImGui.SetCursorScreenPos(new Vector2(right - icon, at.Y + pad - icon));
        if (Chip.Draw("##back", string.Empty, false, size: new Vector2(icon), icon: FontAwesomeIcon.Undo))
            director.MoveBack();
        Ui.Tooltip("Reset your temporary Simple Heels offset.");
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(1, pad));
        PlayingView.DrawSensitivity(config.MoveSensitivity, ref did);
        ImGui.PopID();
        playing.SetSensitivity(did);
        if (!did.Held)
        {
            LetGo();
            return;
        }
        var target = held ?? drawn;
        if (playing.Step(did, drawn.At, ref target))
            director.MoveTo(target.At, target.Yaw);
        held = target;
    }

    private void LetGo()
    {
        if (held == null)
            return;
        held = null;
        director.MoveDone();
    }
}
