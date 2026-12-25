using LinkUi;
using Plappy.Windows.Fancy;

namespace Plappy.Windows;

/// <summary>The library, or what stands in for it, and the panel as <see cref="ViewSwitch"/> sees them.</summary>
internal sealed class ViewPair(ToolWindow library, PlayingWindow panel, Curtain curtain) : IViewPair
{
    public bool LibraryOpen { get => library.IsOpen; set => library.IsOpen = value; }

    public bool LibraryFolded => library.IsCollapsed;

    public bool PanelOpen { get => panel.IsOpen; set => panel.IsOpen = value; }

    public void StartHeart() => curtain.Start();

    public void StopHeart() => curtain.Stop();

    public bool StepHeart() => curtain.Step();

    public void Shrink() => curtain.Shrink();
}
