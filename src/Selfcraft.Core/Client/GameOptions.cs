using System.Globalization;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Alle Einstellungen des Spielers. Die Vorgaben der Grafik ergeben das Bild, wie es ohne eigene Wahl aussieht (Stufe „Hoch“); Stufen und Texte sind
/// vorläufig, von Claude gesetzt.
/// </summary>
public static class GameOptions
{
    public static readonly OptionStep[] OnOff = ComfortOptions.Switch;

    private const string View = "Bild", Light = "Licht und Schatten", Nature = "Wasser, Himmel und Natur", Load = "Rechenlast",
        Window = "Fenster", Eye = "Ansicht", Board = "Info-Tafel", Overlay = "Anzeigen im Spiel", Colors = "Farben der Welt", Volume = "Lautstärke", Mouse = "Maus",
        Walking = "Bewegung", Work = "Von selbst", Saves = "Spielstände";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Gleich weite Stufen von <paramref name="from"/> bis <paramref name="to"/>.</summary>
    private static OptionStep[] Range(double from, double to, double by, Func<double, string> text) =>
        [.. Enumerable.Range(0, (int)System.Math.Round((to - from) / by) + 1).Select(i => System.Math.Round(from + i * by, 4)).Select(v => new OptionStep(text(v), v))];

    private static OptionStep[] Levels(params string[] names) => [.. names.Select((name, i) => new OptionStep(name, i))];

    private static string Percent(double v) => $"{System.Math.Round(v * 100)} %";

    private static OptionStep[] Percents(params double[] parts) => [.. parts.Select(p => new OptionStep(Percent(p), p))];

    // ---------------- Grafik ----------------

    private static GameOption Graphic(string key, string heading, string name, string hint, OptionStep[] steps, double normal, FrameCost cost) =>
        new("graphics", key, OptionTab.Graphics, heading, name, hint, steps, normal, cost);

    public static readonly GameOption ViewDistance = Graphic("view_distance", View, "Sichtweite",
        "So weit siehst du das Land, dahinter verschwindet es im Dunst. Mehr Sicht heißt viel mehr zu zeichnen und mehr zu laden. Auf einem fremden Server gilt höchstens, was er erlaubt.",
        Range(ViewRange.Min, ViewRange.Max, 1, v => $"{v * WorldConstants.ChunkSize:0} Blöcke"), ViewRange.Start, FrameCost.High);

    public static readonly GameOption FarLand = Graphic("far_land", View, "Fernsicht",
        "Hinter der Sichtweite siehst du das Land noch bis hierhin, je weiter weg, desto gröber: Berge, Wälder, Küsten und was andere dort gebaut haben, dazu Regen und Schnee, die weit weg fallen. Kostet weniger als mehr Sichtweite, nur 8192 Blöcke kosten viel Bildrate. Auf einem fremden Server gilt höchstens, was er erlaubt.",
        [new("aus", 0), .. new[] { 1024, 2048, 4096, 8192 }.Select(v => new OptionStep($"{v} Blöcke", v))], 4096, FrameCost.Medium);

    /// <summary>Eine Zelle des Fernlands ist höchstens so groß wie ihr Abstand geteilt durch diese Zahl (<see cref="FarLand.Around"/>).</summary>
    public static readonly GameOption FarDetail = Graphic("far_detail", View, "Feinheit der Ferne",
        "Wie fein das Land hinter der Sichtweite gezeichnet wird. Fein zeigt Bäume, Stufen und Bauten auch weit draußen einzeln. Kostet Bildrate und viel Speicher der Grafikkarte, und die Ferne füllt sich langsamer.",
        [new("grob", 96), new("mittel", 128), new("fein", 192), new("sehr fein", 256)], 192, FrameCost.Medium).When(v => v[FarLand!] > 0);

    public static readonly GameOption RenderScale = Graphic("render_scale", View, "Auflösung",
        "Mit wie vielen Bildpunkten die Welt gezeichnet wird, gemessen am Fenster. Weniger ist schneller und unschärfer. Mehr als 100 % glättet jede Kante, kostet aber viel. Schrift und Fenster bleiben immer scharf.",
        Percents(0.25, 0.33, 0.5, 0.6, 0.67, 0.75, 0.85, 1, 1.25, 1.5, 1.75, 2), 1, FrameCost.High);

    public const int Bilinear = 0, Fsr1 = 1, Fsr2 = 2;

    public static readonly GameOption Upscaler = Graphic("upscaler", View, "Hochrechnen",
        "Wie ein Bild unter 100 % Auflösung auf die Größe des Fensters kommt. Einfach wird weich. FSR 1 hält Kanten schärfer. FSR 2 nimmt frühere Bilder dazu und ist am schärfsten, kostet aber mehr, und Bewegtes kann nachziehen.",
        Levels("einfach", "FSR 1", "FSR 2"), Fsr1, FrameCost.Low).When(v => v[RenderScale!] < 1);

    public static readonly GameOption Sharpness = Graphic("sharpness", View, "Nachschärfen",
        "Wie stark FSR das hochgerechnete Bild schärft.",
        Range(0, 1, 0.1, Percent), 0.9, FrameCost.None).When(v => v[RenderScale!] < 1 && v[Upscaler!] > Bilinear);

    public const int NoAntialiasing = 0, Fxaa = 1, Smaa = 2, Msaa2 = 3, Msaa4 = 4, Taa = 5;

    public static readonly GameOption Antialiasing = Graphic("antialiasing", View, "Kantenglättung",
        "Nimmt schrägen Kanten die Treppen. FXAA kostet fast nichts und macht das Bild etwas weich, SMAA bleibt schärfer. MSAA glättet nur Kanten von Blöcken, nicht die Lücken im Laub. TAA beruhigt auch flirrendes Laub, dafür kann Bewegtes nachziehen.",
        Levels("aus", "FXAA", "SMAA", "MSAA 2×", "MSAA 4×", "TAA"), NoAntialiasing, FrameCost.Medium);

    public const int NoShadows = 0, HighShadows = 4;

    public static readonly GameOption Shadows = Graphic("shadow_level", Light, "Schatten",
        "Schatten der Sonne: wie weit sie reichen, wie scharf und wie weich sie sind. Für die Schatten wird die Welt aus Sicht der Sonne noch einmal gezeichnet.",
        Levels("aus", "sehr niedrig", "niedrig", "mittel", "hoch", "sehr hoch"), HighShadows, FrameCost.High)
        .Formerly("shadows", old => old switch { <= 0 => 0, < 2 => 2, _ => HighShadows }); // früher: aus, niedrig, hoch

    public static readonly GameOption CornerShade = Graphic("corner_shade", Light, "Raumschatten",
        "Dunkelt Winkel, Fugen und den Boden dicht an Dingen ab (SSAO). Hohe Stufe: feiner und weiter.",
        Levels("aus", "niedrig", "hoch"), 1, FrameCost.Medium);

    public static readonly GameOption Glow = Graphic("glow", Light, "Leuchten",
        "Feuer, Glut und glühendes Metall strahlen über ihren Rand hinaus.",
        [new("aus", 0), new("schwach", 0.35), new("mittel", 0.7), new("stark", 1.1)], 0.7, FrameCost.Low);

    public static readonly GameOption FogLight = Graphic("fog_light", Light, "Licht im Dunst",
        "Dünner Dunst in der Nähe, in dem die Sonne Lichtfahnen durch Laub und Fenster zeichnet. Höhere Stufen zeichnen sie feiner.",
        Levels("aus", "niedrig", "hoch", "sehr hoch"), 2, FrameCost.Medium);

    public static readonly GameOption SunRays = Graphic("sun_rays", Light, "Sonnenstrahlen",
        "Strahlen, die um die Sonne aus Wolken, Laub und Bergen brechen, vor allem morgens und abends.",
        Levels("aus", "niedrig", "hoch", "sehr hoch"), 2, FrameCost.Low);

    public static readonly GameOption Vignette = Graphic("vignette", Light, "Dunkle Bildecken",
        "Zu den Ecken hin wird das Bild sanft dunkler, der Blick bleibt in der Mitte.",
        Levels("aus", "schwach", "mittel", "stark"), 2, FrameCost.None);

    public static readonly GameOption MovingLights = Graphic("moving_lights", Light, "Scheinwerfer",
        "So viele Lampen von Booten und Grubenloks beleuchten zugleich Wasser und Land, die nächsten zuerst.",
        Levels("aus", "1", "2"), 2, FrameCost.Low);

    public static readonly GameOption Reflection = Graphic("reflection", Nature, "Wasserspiegelung",
        "Im Wasser spiegeln sich Ufer, Bäume und Berge. Aus: Es spiegelt nur den Himmel.",
        [new("aus", 0), new("niedrig", 8), new("hoch", 16), new("sehr hoch", 32)], 16, FrameCost.Low);

    public static readonly GameOption Glint = Graphic("glint", Nature, "Sonnenglanz",
        "Die Sonne glitzert auf Wasser und Glas.", OnOff, 1, FrameCost.None);

    public static readonly GameOption Sway = Graphic("sway", Nature, "Wehendes Laub",
        "Gras, Blumen und Laub bewegen sich im Wind.",
        [new("aus", 0), new("schwach", 0.5), new("wie der Wind", 1)], 1, FrameCost.None);

    public static readonly GameOption Particles = Graphic("particles", Nature, "Teilchen",
        "Wie viele Regentropfen, Flocken, Splitter, Funken, Blätter und Rauchwolken zu sehen sind.",
        Percents(0.1, 0.25, 0.5, 0.75, 1), 1, FrameCost.Low);

    public static readonly GameOption Clouds = Graphic("clouds", Nature, "Wolken",
        "Wolken am Himmel. Einfach: ohne feine Ränder. Wetter und Licht bleiben gleich.",
        Levels("aus", "einfach", "fein"), 2, FrameCost.Low);

    public static readonly GameOption Uploads = Graphic("upload_time", Load, "Zeit für neues Land",
        "So lange gibt das Spiel in jedem Bild neues Land an die Grafikkarte. Kurz: ruhigeres Bild beim Laufen, das Land erscheint aber später.",
        [new("1 ms", 1), new("2,5 ms", 2.5), new("5 ms", 5), new("10 ms", 10)], 2.5, FrameCost.Low);

    public static readonly GameOption FarAnimals = Graphic("far_animals", Load, "Ferne Tiere",
        "Wie flüssig Tiere in der Ferne laufen. Nahe Tiere laufen immer flüssig.",
        Levels("sparsam", "gewöhnlich", "fein"), 1, FrameCost.Low);

    // ---------------- Anzeige ----------------

    /// <summary>
    /// Die Sprache, in der das Spiel schreibt (<see cref="Selfcraft.Core.Language.Lang"/>). Sie steht auf jedem Reiter ganz oben und in beiden Sprachen da, damit jeder sie findet, und wird
    /// nicht mit zurückgesetzt.
    /// </summary>
    public static readonly GameOption Language = new("display", "language", OptionTab.Display, "Sprache / Language", "Sprache / Language",
        "In dieser Sprache schreibt das Spiel, sofort und überall. Im Mehrspieler liest jeder seine eigene. Schilder und Namen bleiben, wie die Spieler sie geschrieben haben.",
        [new("Deutsch", 0), new("English", 1)], 0, FrameCost.None);

    private static GameOption Show(string key, string heading, string name, string hint, OptionStep[] steps, double normal, FrameCost cost = FrameCost.None) =>
        new("display", key, OptionTab.Display, heading, name, hint, steps, normal, cost);

    public const int Windowed = 0, Borderless = 1, Fullscreen = 2, Exclusive = 3;

    public static readonly GameOption WindowMode = Show("window_mode", Window, "Fenstermodus",
        "Ganzer Bildschirm: Du wechselst schnell zu anderen Programmen. Vollbild: Das Spiel hat den Bildschirm für sich, das kann die Verzögerung etwas senken.",
        Levels("Fenster", "ohne Rahmen", "ganzer Bildschirm", "Vollbild"), Windowed);

    public static readonly GameOption WindowSize = Show("window_size", Window, "Fenstergröße",
        "Nur im Fenster. Was nicht auf den Bildschirm passt, wird kleiner. Du kannst das Fenster auch am Rand ziehen.",
        [new("1280 × 720", 720), new("1366 × 768", 768), new("1600 × 900", 900), new("1920 × 1080", 1080), new("2560 × 1440", 1440), new("3200 × 1800", 1800), new("3840 × 2160", 2160)], 900, FrameCost.High).When(v => v[WindowMode!] <= Borderless);

    /// <summary>So breit gehört zu einer Höhe aus <see cref="WindowSize"/>.</summary>
    public static int WidthFor(int height) => height == 768 ? 1366 : height * 16 / 9;

    /// <summary>So viele Bildschirme lassen sich einzeln wählen; welche es gibt, weiß erst das Spiel.</summary>
    public const int Screens = 4;

    public static readonly GameOption Screen = Show("screen", Window, "Bildschirm",
        "Auf welchem Bildschirm das Spiel steht.",
        [new("wie Windows", 0), .. Enumerable.Range(1, Screens).Select(i => new OptionStep($"Bildschirm {i}", i))], 0);

    public const int VSyncOff = 0, VSyncOn = 1, VSyncAdaptive = 2;

    public static readonly GameOption VSync = Show("vsync", Window, "VSync",
        "Wartet auf den Bildschirm, damit das Bild nicht reißt; die Bildrate steigt dann nicht über seine. Anpassend: wartet nur, solange das Spiel mitkommt.",
        Levels("aus", "an", "anpassend"), VSyncOn);

    public static readonly GameOption MaxFps = Show("max_fps", Window, "Höchste Bildrate",
        "Mehr Bilder je Sekunde zeichnet das Spiel nicht. Ein Deckel hält den Rechner kühl und leise.",
        [.. new[] { 30, 60, 75, 90, 120, 144, 165, 180, 200, 240, 300, 360 }.Select(n => new OptionStep(n.ToString(), n)), new("unbegrenzt", 1000)], 1000);

    public static readonly GameOption FpsShown = Show("show_fps", Window, "Bildrate anzeigen",
        "Zeigt oben links, wie viele Bilder je Sekunde das Spiel gerade zeichnet.", OnOff, 0);

    public static readonly GameOption Fov = Show("fov", Eye, "Sichtfeld",
        "Wie weit du nach oben und unten siehst. Ein weites Sichtfeld zeigt mehr und wirkt schneller, am Rand verzerrt es.",
        Range(50, 110, 1, v => $"{v:0}°"), 75, FrameCost.Low);

    public static readonly GameOption UiScale = Show("ui_scale", Eye, "Größe der Oberfläche",
        "Schrift, Fenster und Schnellleiste. Größer als das Bild werden sie nie: In einem kleinen Fenster gilt, was gerade noch passt.",
        Percents(0.75, 1, 1.25, 1.5, 1.75, 2), 1);

    public static readonly GameOption OutlineWidth = Show("outline_width", Eye, "Rahmen am Block",
        "Wie dick die Linien um den Block sind, den du anschaust.",
        [new("aus", 0), new("fein", 1), new("mittel", 2), new("dick", 4)], 1);

    public static readonly GameOption OutlineColor = Show("outline_color", Eye, "Farbe des Rahmens",
        "Farbe dieser Linien.",
        Levels("schwarz", "weiß", "gelb", "rot", "blau"), 0).When(v => v.On(OutlineWidth!));

    public static readonly GameOption Dizziness = Show("dizziness", Eye, "Schwanken im Rausch",
        "Wie stark das Bild schwankt, wenn du zu viel getrunken hast.",
        Percents(0, 0.25, 0.5, 0.75, 1), 1);

    public const int TopRight = 0, TopLeft = 1, BottomRight = 2, BottomLeft = 3;

    public static readonly GameOption InfoBoard = Show("info_board", Board, "Info-Tafel",
        "Holztafel mit Datum, Uhrzeit, Wetter, Raum und Temperaturen. Ist sie aus, erscheint nur noch die Warnung, wenn du auskühlst.", OnOff, 1);

    public static readonly GameOption InfoCorner = Show("info_corner", Board, "Ecke der Tafel",
        "Wo die Tafel hängt. Die kleine Karte und die Leisten unten lassen ihr Platz.",
        Levels("oben rechts", "oben links", "unten rechts", "unten links"), TopRight).When(v => v.On(InfoBoard!));

    public static readonly GameOption LookInfo = Show("look_info", Overlay, "Blockinfo",
        "Zeigt oben in der Mitte, was du anschaust und womit man es abbaut.", OnOff, 1);

    public static readonly GameOption Coordinates = Show("coordinates", Overlay, "Koordinaten",
        "Zeigt oben rechts, wo du stehst und in welche Himmelsrichtung du schaust, wenn die Welt das erlaubt.", OnOff, 0);

    public static readonly GameOption Hints = Show("hints", Overlay, "Bedienhinweise",
        "Zeigt unter dem Fadenkreuz, was die Tasten an dieser Stelle tun.", OnOff, 0);

    public static readonly GameOption Brightness = Show("brightness", Colors, "Helligkeit",
        "Macht die Welt heller oder dunkler. Fenster und Schrift bleiben, wie sie sind.", Range(0.5, 1.5, 0.05, Percent), 1);

    public static readonly GameOption Gamma = Show("gamma", Colors, "Gamma",
        "Hebt oder senkt vor allem die dunklen Stellen; Weiß bleibt Weiß.", Range(0.5, 2, 0.05, v => v.ToString("0.00", German)), 1);

    public static readonly GameOption Contrast = Show("contrast", Colors, "Kontrast",
        "Abstand zwischen Hell und Dunkel.", Range(0.5, 1.5, 0.05, Percent), 1);

    public static readonly GameOption Saturation = Show("saturation", Colors, "Farbkraft",
        "Wie kräftig die Farben sind. 0 % ist schwarz-weiß.", Range(0, 2, 0.1, Percent), 1);

    public static readonly GameOption Sepia = Show("sepia", Colors, "Sepia",
        "Tönt die Welt braun wie ein altes Foto.", Range(0, 1, 0.1, Percent), 0);

    // ---------------- Ton ----------------

    private static GameOption Loudness(string key, string name, string hint, double normal) =>
        new("audio", key, OptionTab.Sound, Volume, name, hint, Range(0, 1, 0.05, Percent), normal, FrameCost.None);

    public static readonly GameOption MasterVolume = Loudness("volume", "Alles", "Lautstärke aller Klänge. Ganz links ist es still.", 0.8);
    public static readonly GameOption NatureVolume = Loudness("landscape", "Natur", "Vögel, Grillen, Bäche und Brandung.", 1).Formerly("nature", v => v); // stand früher mit dem Wetter zusammen
    public static readonly GameOption HandlingVolume = Loudness("handling", "Bedienung", "Fenster, Knöpfe und Gegenstände im Inventar.", 1);
    public static readonly GameOption MusicVolume = Loudness("music", "Musik", "Ruhige Stücke, die ab und zu erklingen, passend zu Tageszeit und Wetter. Ganz links ist sie aus.", 1);

    // ---------------- Steuerung ----------------

    public static readonly GameOption MouseSpeed = new("controls", "mouse_sensitivity", OptionTab.Controls, Mouse, "Tempo der Maus",
        "Wie schnell sich der Blick mit der Maus dreht.", Range(0.00025, 0.0075, 0.00025, v => Percent(v / 0.0025)), 0.0025, FrameCost.None);

    public static readonly GameOption SprintToggle = new("controls", "sprint_toggle", OptionTab.Controls, Walking, "Rennen per Antippen",
        "Einmal antippen und du rennst, bis du stehen bleibst oder noch einmal tippst. Aus: du rennst nur, solange du die Taste hältst.", OnOff, 0, FrameCost.None);

    public static readonly GameOption AutoKnap = new("controls", "auto_knap", OptionTab.Controls, Work, "Klopfen von selbst",
        "Beim Klopfen von Stein hältst du nur die Taste, jeder Schlag sitzt. F am Werkstück stellt es ebenso um.", OnOff, 0, FrameCost.None);

    public static readonly GameOption AutoClay = new("controls", "auto_clay", OptionTab.Controls, Work, "Tonformen von selbst",
        "Beim Formen von Ton hältst du nur die Taste, jeder Würfel sitzt. F am Werkstück stellt es ebenso um.", OnOff, 0, FrameCost.None);

    public static readonly GameOption AutoSmith = new("controls", "auto_smith", OptionTab.Controls, Work, "Schmieden von selbst",
        "Am Amboss hältst du nur die Taste, jeder Schlag sitzt. F am Amboss stellt es ebenso um.", OnOff, 0, FrameCost.None);

    public static readonly GameOption AutoRefill = new("controls", "auto_refill", OptionTab.Controls, Work, "Nachrücken",
        "Geht in der Hand etwas aus oder zerbricht das Werkzeug, rückt Ersatz aus den Taschen nach.", OnOff, 1, FrameCost.None);

    public static readonly GameOption Backups = new("saves", "backups", OptionTab.Controls, Saves, "Sicherungen",
        "So viele frühere Stände behält das Spiel je Welt. Sie entstehen beim Öffnen der Welt und während du spielst; zurück geht es im Hauptmenü bei der Welt. Unverändertes Land brauchen sie nur einmal.",
        [.. new[] { 3, 5, 10, 15, 20, 30, 50 }.Select(n => new OptionStep(n.ToString(), n))], Server.WorldBackups.DefaultCount, FrameCost.None);

    public static readonly GameOption BackupEvery = new("saves", "backup_minutes", OptionTab.Controls, Saves, "Sichern alle",
        "So oft kommt in einer langen Sitzung eine Sicherung dazu. Die Pause zählt nicht mit.",
        [.. new[] { 10, 20, 30, 45, 60, 120 }.Select(n => new OptionStep($"{n} Minuten", n)), new("nur beim Öffnen", 100000)], Server.WorldBackups.DefaultInterval.TotalMinutes, FrameCost.None);
    // Gamepad: die Texte stehen in PadOptions.cs
    public static readonly GameOption PadLook = PadOptions.Look(), PadCurve = PadOptions.Curve(), PadDead = PadOptions.Dead(), PadInvert = PadOptions.Invert(),
        PadSneakTap = PadOptions.SneakTap(), PadPointer = PadOptions.Pointer(), PadSnap = PadOptions.Snap(), PadRumble = PadOptions.Rumble(), PadGlyphs = PadOptions.Glyphs();

    /// <summary>Alle, in der Reihenfolge des Fensters.</summary>
    public static readonly GameOption[] All =
    [
        ViewDistance, FarLand, FarDetail, RenderScale, Upscaler, Sharpness, Antialiasing,
        Shadows, CornerShade, Glow, FogLight, SunRays, Vignette, MovingLights,
        Reflection, Glint, Sway, Particles, Clouds,
        Uploads, FarAnimals,
        Language,
        WindowMode, WindowSize, Screen, VSync, MaxFps, FpsShown,
        Fov, UiScale, OutlineWidth, OutlineColor, Dizziness,
        InfoBoard, InfoCorner, LookInfo, Coordinates, Hints,
        ComfortOptions.CrossShape, ComfortOptions.CrossSize, ComfortOptions.CrossColor,
        Brightness, Gamma, Contrast, Saturation, Sepia,
        ComfortOptions.ColorAid, ComfortOptions.ColorAidStrength,
        MasterVolume, NatureVolume, HandlingVolume, MusicVolume,
        ComfortOptions.WeatherVolume, ComfortOptions.BeastVolume, ComfortOptions.MachineVolume, ComfortOptions.WeaponVolume, ComfortOptions.InstrumentVolume, ComfortOptions.StepVolume,
        ComfortOptions.SoundTexts,
        MouseSpeed, ComfortOptions.InvertMouse, SprintToggle, ComfortOptions.SneakToggle, AutoKnap, AutoClay, AutoSmith, AutoRefill,
        PadLook, PadCurve, PadDead, PadInvert, PadSneakTap, PadPointer, PadSnap, PadRumble, PadGlyphs,
        Backups, BackupEvery,
    ];

    /// <summary>Höchstens so groß wird die Oberfläche in einem Fenster dieser Größe, damit jedes Fenster des Spiels noch hineinpasst (sie sind für 1280 × 720 gebaut).</summary>
    public static double FittingUi(double wish, int width, int height) =>
        System.Math.Max(System.Math.Min(wish, 1), System.Math.Min(wish, System.Math.Min(width / 1280.0, height / 720.0)));
}
