using Selfcraft.Core.Language;

namespace Selfcraft.Core.Players;

/// <summary>Eine Geste der Figur. Die Nummern gehen über das Netz: neue nur hinten anfügen.</summary>
public enum Gesture : byte { None, Wave, Cheer, Nod, Shake, Bow, Point, Laugh, Clap, Shrug }

/// <summary>Eine Geste der Auswahl. <paramref name="Words"/>: so darf sie hinter „/geste“ heißen, dazu ihr Name in beiden Sprachen.</summary>
public sealed record GestureInfo(Gesture Gesture, string Name, double Seconds, string[] Words);

/// <summary>Die Gesten in der Reihenfolge des Auswahlrads, oben beginnend und im Uhrzeigersinn (Vintage Story: /emote; Dauer nach dessen Bewegungen).</summary>
public static class Gestures
{
    /// <summary>So weit weg (Blöcke) wird eine Geste noch gezeigt.</summary>
    public const double Range = 96;

    /// <summary>So weit darf man sich dabei bewegen, bevor sie endet: Ein Rutscher zählt noch nicht als Laufen.</summary>
    public const double Slack = 0.2;

    /// <summary>So viele Gesten nimmt der Server auf einmal an, und so viele kommen je Sekunde dazu.</summary>
    public const double Burst = 4, PerSecond = 1;

    public static readonly GestureInfo[] All =
    [
        new(Gesture.Wave, "Winken", 2.7, ["wave", "wink"]),
        new(Gesture.Cheer, "Jubeln", 1.8, ["cheer", "hurra"]),
        new(Gesture.Clap, "Klatschen", 2.4, ["clap", "applaus"]),
        new(Gesture.Nod, "Nicken", 2, ["nod", "ja"]),
        new(Gesture.Point, "Zeigen", 2.6, ["point", "dort"]),
        new(Gesture.Shake, "Kopfschütteln", 2, ["shake", "nein"]),
        new(Gesture.Shrug, "Schulterzucken", 1.8, ["shrug", "achsel"]),
        new(Gesture.Bow, "Verbeugen", 2.2, ["bow", "knicks"]),
        new(Gesture.Laugh, "Lachen", 2.4, ["laugh", "haha"]),
    ];

    public static GestureInfo? Of(Gesture gesture) => Array.Find(All, g => g.Gesture == gesture);

    /// <summary>Die Geste, die jemand mit <paramref name="text"/> meint, deutsch oder englisch; auch ein eindeutiger Anfang genügt.</summary>
    public static GestureInfo? Find(string text)
    {
        string wish = text.Trim().ToLowerInvariant();
        if (wish.Length == 0) return null;
        bool Is(GestureInfo g, Func<string, bool> fits) => fits(g.Name.ToLowerInvariant()) || fits(Phrasebook.English.Say(g.Name).ToLowerInvariant()) || g.Words.Any(fits);
        if (Array.Find(All, g => Is(g, w => w == wish)) is { } exact) return exact;
        var begins = Array.FindAll(All, g => Is(g, w => w.StartsWith(wish, StringComparison.Ordinal)));
        return begins.Length == 1 ? begins[0] : null;
    }
}
