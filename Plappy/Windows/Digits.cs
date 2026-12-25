using System.Globalization;
using Plappy.Sync;

namespace Plappy.Windows;

/// <summary>Times and counts as text, each made once: they are drawn every frame.</summary>
internal static class Digits
{
    private static readonly Dictionary<int, string> Times = [], Numbers = [];

    /// <summary>Minutes and seconds. What is left of a second is a whole one, so a countdown is at 0:00 only once it is over.</summary>
    public static string Time(double seconds)
    {
        var whole = (int)Math.Ceiling(Math.Clamp(seconds, 0, ToldQueue.MaxWait));
        if (!Times.TryGetValue(whole, out var text))
            Times[whole] = text = $"{whole / 60}:{whole % 60:00}";
        return text;
    }

    public static string Number(int number)
    {
        if (!Numbers.TryGetValue(number, out var text))
            Numbers[number] = text = $"{number}";
        return text;
    }

    /// <summary>The seconds in "1:30", or in "90"; null for anything else, and for more than an entry can wait.</summary>
    public static int? Parse(string text)
    {
        var parts = text.Split(':');
        var seconds = parts.Length switch
        {
            1 => Whole(parts[0]),
            2 when Whole(parts[1]) is < 60 and var rest => Whole(parts[0]) * 60 + rest,
            _ => null,
        };
        return seconds <= ToldQueue.MaxWait ? (int?)seconds : null;

        static long? Whole(string part) => int.TryParse(part.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
