using System.Numerics;
using System.Text.Json.Nodes;
using Plappy.Windows;

namespace Plappy.Testing;

/// <summary>The bridge tool <c>plappy_ui</c>: the window that shows Plappy's own widgets with made-up data. On the framework thread.</summary>
internal sealed class UiPreview(PreviewWindow window)
{
    public object Run(JsonObject arguments)
    {
        switch ((arguments["action"] as JsonValue)?.ToString() ?? "state")
        {
            case "state":
                break;
            case "show":
                if (arguments["roles"] is { } roles)
                    window.Show(int.TryParse(roles.ToString(), out var count) && count is >= PreviewWindow.Fewest and <= PreviewWindow.Most ? count
                        : throw new ArgumentException($"roles must be {PreviewWindow.Fewest} to {PreviewWindow.Most}."));
                window.IsOpen = true;
                window.BringToFront();
                break;
            case "hide":
                window.IsOpen = false;
                break;
            case "burst":
                if (!window.IsOpen)
                    throw new ArgumentException("The preview isn't open: show it first.");
                window.Burst();
                break;
            case var other:
                throw new ArgumentException($"plappy_ui has no action '{other}'.");
        }
        var (at, size) = window.Place;
        return new { open = window.IsOpen, seats = window.Seats, position = Numbers(at), size = Numbers(size) };
    }

    private static float[] Numbers(Vector2 vector) => [vector.X, vector.Y];
}
