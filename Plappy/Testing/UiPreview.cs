using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Plappy.Windows;

namespace Plappy.Testing;

/// <summary>The bridge tool <c>plappy_ui</c>: the window that shows Plappy's own widgets and views with made-up data. On the framework thread.</summary>
internal sealed class UiPreview(PreviewWindow window)
{
    public object Run(JsonObject arguments)
    {
        switch ((arguments["action"] as JsonValue)?.ToString() ?? "state")
        {
            case "state":
                break;
            case "show":
                // Both are looked at before anything changes.
                var scene = arguments["scene"]?.ToString();
                if (scene != null && !PreviewWindow.Scenes.Contains(scene))
                    throw new ArgumentException($"scene must be one of {string.Join(", ", PreviewWindow.Scenes)}.");
                if (arguments["roles"] is { } roles)
                    window.Show(int.TryParse(roles.ToString(), out var count) && count is >= PreviewWindow.Fewest and <= PreviewWindow.Most ? count
                        : throw new ArgumentException($"roles must be {PreviewWindow.Fewest} to {PreviewWindow.Most}."));
                window.Show(scene ?? window.Scene);
                if (window.Panel.IsOpen)
                    window.Panel.BringToFront();
                else
                    window.BringToFront();
                break;
            case "hide":
                window.Hide();
                break;
            case "burst":
                Opened("widgets");
                window.Burst();
                break;
            case "transition":
                Opened("transition");
                window.Play(arguments["at"] is not { } at ? null : float.TryParse(at.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && float.IsFinite(seconds) ? seconds
                    : throw new ArgumentException("at must be a number of seconds."));
                break;
            case var other:
                throw new ArgumentException($"plappy_ui has no action '{other}'.");
        }
        var (position, size) = window.Place;
        return new
        {
            open = window.IsOpen || window.Panel.IsOpen, scene = window.Scene, seats = window.Seats, speed = window.Speed, moved = new[] { window.Moved.X, window.Moved.Y, window.Moved.Z, window.Moved.W },
            transition = window.Transition, position = Numbers(position), size = Numbers(size),
        };
    }

    private void Opened(string scene)
    {
        if (!window.IsOpen && !window.Panel.IsOpen || window.Scene != scene)
            throw new ArgumentException($"The preview doesn't show that: show scene {scene} first.");
    }

    private static float[] Numbers(Vector2 vector) => [vector.X, vector.Y];
}
