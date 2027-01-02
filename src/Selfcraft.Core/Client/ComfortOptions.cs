namespace Selfcraft.Core.Client;

/// <summary>
/// Einstellungen zum bequemeren Spielen: Maus und Schleichen, Fadenkreuz, Lautstärke je Art von Klang, Hilfen beim Sehen und Hören. Sie stehen mit in
/// <see cref="GameOptions.All"/>. Diese Klasse fragt beim Anlegen nichts aus <see cref="GameOptions"/> ab, weil die Tabelle dort sie schon braucht.
/// </summary>
public static class ComfortOptions
{
    /// <summary>Die beiden Stufen jedes Schalters; <see cref="GameOptions.OnOff"/> sind dieselben.</summary>
    internal static readonly OptionStep[] Switch = [new("aus", 0), new("an", 1)];

    private const string Mouse = "Maus", Walking = "Bewegung", Cross = "Fadenkreuz", Sight = "Hilfe beim Sehen", Hearing = "Hilfe beim Hören", Volume = "Lautstärke";

    private static OptionStep[] Levels(params string[] names) => [.. names.Select((name, i) => new OptionStep(name, i))];

    private static OptionStep[] Percents(int from, int to, int by) =>
        [.. Enumerable.Range(0, (to - from) / by + 1).Select(i => from + i * by).Select(p => new OptionStep($"{p} %", p / 100.0))];

    // ---------------- Steuerung ----------------

    public static readonly GameOption InvertMouse = new("controls", "invert_mouse", OptionTab.Controls, Mouse, "Oben und unten tauschen",
        "Schiebst du die Maus von dir weg, schaust du nach unten, ziehst du sie heran, nach oben.", Switch, 0, FrameCost.None);

    public static readonly GameOption SneakToggle = new("controls", "sneak_toggle", OptionTab.Controls, Walking, "Schleichen per Antippen",
        "Einmal antippen und du schleichst, bis du noch einmal tippst oder rennst. Im Sitzen, im Wasser, beim Fliegen und in Fahrzeugen gilt weiter das Halten. Aus: du schleichst nur, solange du die Taste hältst.",
        Switch, 0, FrameCost.None);

    // ---------------- Fadenkreuz ----------------

    public const int CrossPlus = 0, CrossGap = 1, CrossDot = 2, CrossRing = 3, CrossCorner = 4, CrossNone = 5;

    public static readonly GameOption CrossShape = new("display", "cross_shape", OptionTab.Display, Cross, "Form des Fadenkreuzes",
        "Das Zeichen in der Mitte des Bildes. Beim Zielen mit Bogen, Armbrust und Speer zeigen weiter vier Striche, wohin der Schuss gehen kann.",
        Levels("Kreuz", "Kreuz mit Lücke", "Punkt", "Ring", "Winkel", "keins"), CrossPlus, FrameCost.None);

    public static readonly GameOption CrossSize = new("display", "cross_size", OptionTab.Display, Cross, "Größe des Fadenkreuzes",
        "Wie groß das Fadenkreuz und die Striche beim Zielen sind.",
        [new("gewöhnlich", 1), new("groß", 2), new("sehr groß", 3)], 1, FrameCost.None);

    public static readonly GameOption CrossColor = new("display", "cross_color", OptionTab.Display, Cross, "Farbe des Fadenkreuzes",
        "Womit das Fadenkreuz und die Striche beim Zielen gezogen sind. Der dunkle Saum bleibt.",
        Levels("Kreide", "Gelb", "Grün", "Hellblau", "Rot", "Rosa"), 0, FrameCost.None);

    /// <summary>Die Farben zu <see cref="CrossColor"/>; mit ihnen wird die Kreide getönt.</summary>
    public static readonly (float R, float G, float B)[] CrossColors = [(1, 1, 1), (1, 0.86f, 0.2f), (0.4f, 1, 0.4f), (0.45f, 0.85f, 1), (1, 0.38f, 0.32f), (1, 0.55f, 0.95f)];

    // ---------------- Sehen und Hören ----------------

    public const int NoAid = 0, RedWeak = 1, GreenWeak = 2, BlueWeak = 3;

    public static readonly GameOption ColorAid = new("display", "color_aid", OptionTab.Display, Sight, "Farbhilfe",
        "Verschiebt Farben, die du schlecht unterscheidest, in solche, die du siehst. Wer Rot und Grün verwechselt, hat meist eine Grünschwäche, seltener eine Rotschwäche.",
        Levels("aus", "Rotschwäche", "Grünschwäche", "Blauschwäche"), NoAid, FrameCost.Low);

    public static readonly GameOption ColorAidStrength = new GameOption("display", "color_aid_strength", OptionTab.Display, Sight, "Stärke der Farbhilfe",
        "Wie weit die Farben verschoben werden.", Percents(25, 100, 25), 1, FrameCost.None).When(v => v[ColorAid!] > 0);

    public static readonly GameOption SoundTexts = new("audio", "sound_texts", OptionTab.Sound, Hearing, "Geräusche als Text",
        "Schreibt unten rechts, was ringsum zu hören ist: Tiere, Monster, Türen, Maschinen, Donner. Ein Pfeil zeigt, von welcher Seite es kommt, Gefahr steht in Rot. Was du selbst tust, steht nicht da.",
        Switch, 0, FrameCost.None);

    // ---------------- Lautstärke je Art ----------------

    private static GameOption Loudness(string key, string name, string hint) =>
        new("audio", key, OptionTab.Sound, Volume, name, hint, Percents(0, 100, 5), 1, FrameCost.None);

    public static readonly GameOption WeatherVolume = Loudness("weather", "Wetter", "Regen, Hagel, Wind, Donner und was das Haus im Sturm von sich gibt.")
        .Formerly("nature", v => v); // stand früher mit auf dem Regler Natur

    public static readonly GameOption BeastVolume = Loudness("beasts", "Tiere und Monster", "Stimmen, Schritte und Angriffe von Tieren und Monstern. Vögel gehören zur Natur.");
    public static readonly GameOption MachineVolume = Loudness("machines", "Maschinen", "Mühlen, Dampf, Strom, Bahn, Motorboote, Werkzeugmaschinen, Hausgeräte, Feuer und Glut.");
    public static readonly GameOption WeaponVolume = Loudness("weapons", "Waffen", "Schüsse, Treffer, Schilde, Laden und Sprengungen.");
    public static readonly GameOption InstrumentVolume = Loudness("instruments", "Instrumente", "Was du und andere auf Instrumenten spielen, Plattenspieler und die Handglocke. Die Turmglocke gehört zu den Schritten und dem Handwerk.");
    public static readonly GameOption StepVolume = Loudness("steps", "Schritte und Handgriffe", "Gehen, Abbauen, Setzen, Handwerk, Türen, Essen, Angeln und alles, was sonst von Hand geschieht.");
}
