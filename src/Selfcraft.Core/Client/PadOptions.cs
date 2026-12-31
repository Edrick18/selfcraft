namespace Selfcraft.Core.Client;

/// <summary>Die Einstellungen für das Gamepad (Reiter „Steuerung“). Ihr Platz in der Liste steht in <see cref="GameOptions"/>.</summary>
public static class PadOptions
{
    public const string Heading = "Gamepad";

    /// <summary>Werte von <see cref="GameOptions.PadGlyphs"/>.</summary>
    public const int GlyphsAuto = 0, GlyphsXbox = 1, GlyphsPlayStation = 2;

    private static GameOption Make(string key, string name, string hint, OptionStep[] steps, double normal) =>
        new("gamepad", key, OptionTab.Controls, Heading, name, hint, steps, normal, FrameCost.None);

    private static OptionStep[] Percents(double from, double to, double by) =>
        [.. Enumerable.Range(0, (int)System.Math.Round((to - from) / by) + 1).Select(i => System.Math.Round(from + i * by, 2)).Select(v => new OptionStep($"{System.Math.Round(v * 100)} %", v))];

    internal static GameOption Look() => Make("look_speed", "Tempo des Blicks",
        "Wie schnell sich der Blick mit dem rechten Stick dreht.", Percents(0.2, 3, 0.1), 1);

    internal static GameOption Curve() => Make("look_curve", "Kennlinie",
        "Gerade: Der Blick folgt dem Stick eins zu eins. Weich: Kleine Bewegungen werden feiner, das hilft beim Zielen.",
        [new("gerade", 1), new("weich", 1.8), new("sehr weich", 2.6)], 1.8);

    internal static GameOption Dead() => Make("dead_zone", "Tote Zone",
        "So weit darf ein losgelassener Stick danebenstehen, ohne dass etwas geschieht. Größer, wenn der Blick von allein wandert.", Percents(0.05, 0.4, 0.05), 0.15);

    internal static GameOption Invert() => Make("invert", "Blick umkehren",
        "Stick nach vorn schaut nach unten, wie in einem Flugzeug.", GameOptions.OnOff, 0);

    internal static GameOption SneakTap() => Make("sneak_tap", "Schleichen antippen",
        "Kurz angetippt bleibt das Schleichen an, bis du noch einmal tippst; so ist der rechte Daumen frei zum Umsehen. Gehalten gilt es immer nur, solange du hältst.", GameOptions.OnOff, 1);

    internal static GameOption Pointer() => Make("pointer_speed", "Tempo des Zeigers",
        "Wie schnell der linke Stick den Zeiger durch Fenster und Menüs führt.", Percents(0.4, 2, 0.1), 1);

    internal static GameOption Snap() => Make("pointer_snap", "Zeiger rastet ein",
        "Lässt du den Stick los, springt der Zeiger auf das nächste Feld oder den nächsten Knopf.", GameOptions.OnOff, 1);

    internal static GameOption Rumble() => Make("rumble", "Vibration",
        "Das Gamepad rüttelt bei Treffern, Schüssen, Bissen an der Angel und wenn dir etwas weh tut.", [new("aus", 0), new("schwach", 0.5), new("stark", 1)], 1);

    internal static GameOption Glyphs() => Make("glyphs", "Knopfbilder",
        "Welche Zeichen in Hinweisen stehen, solange du mit dem Gamepad spielst. Von selbst: Das Spiel erkennt am Namen des Geräts, was darauf steht.",
        [new("von selbst", GlyphsAuto), new("Xbox", GlyphsXbox), new("PlayStation", GlyphsPlayStation)], GlyphsAuto);

    /// <summary>Welche Zeichen zu einem Gerät gehören, das sich so nennt.</summary>
    public static PadStyle StyleOf(int glyphs, string? device) => glyphs switch
    {
        GlyphsXbox => PadStyle.Xbox,
        GlyphsPlayStation => PadStyle.PlayStation,
        _ => device is not null && new[] { "PS3", "PS4", "PS5", "PlayStation", "DualShock", "DualSense", "Sony" }.Any(n => device.Contains(n, StringComparison.OrdinalIgnoreCase))
            || device == "Wireless Controller" ? PadStyle.PlayStation : PadStyle.Xbox, // so nennt sich ein PlayStation-Gamepad über Bluetooth
    };
}
