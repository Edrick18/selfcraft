using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Time;

/// <summary>
/// Wetter je Gegend: Wetterlagen ziehen als Felder über die Welt. Ein Feld ist reines Rauschen, das der Wind mitnimmt (<see cref="Drift"/>) und das sich
/// dabei langsam wandelt. So hängt alles nur an Zeit, Ort und <see cref="Seed"/>: Server, jeder Mitspieler und das Nachholen über lange Zeit rechnen
/// überall dasselbe, ohne Zustand und ohne Speichern. Die Lagen liegen quer zum Wind (Fronten), sind ein bis zwei Kilometer breit und ziehen in
/// einem Spieltag gut vier Kilometer weit: Hier regnet es, zwei Kilometer weiter scheint die Sonne.
/// </summary>
public sealed class WeatherField
{
    private readonly PerlinNoise _bands, _cells, _region, _detail, _hail, _haze, _wind;

    public WeatherField(int seed)
    {
        Seed = seed;
        PerlinNoise Noise(int which) => new(unchecked((long)Hashing.Hash(seed, which, 0x57E77, 38)));
        (_bands, _cells, _region, _detail, _hail, _haze, _wind) = (Noise(1), Noise(2), Noise(3), Noise(4), Noise(5), Noise(6), Noise(7));
    }

    /// <summary>Die Startzahl des Wetters. Das Spiel bekommt sie vom Server; auf die Startzahl der Welt lässt sie nicht schließen.</summary>
    public int Seed { get; }

    /// <summary>Gibt es in dieser Welt Sandstürme (Weltregel)? Server und Spiel setzen es beide aus den Regeln.</summary>
    public bool Dusty { get; set; } = true;

    /// <summary>Aus der Startzahl der Welt die des Wetters: in eine Richtung verrührt und auf die Hälfte gekürzt.</summary>
    public static int SeedOf(long worldSeed) => unchecked((int)(Hashing.Hash(worldSeed, 0x3E77, 0x5EED, 0x0038) >> 17));

    // ---------------- Zug ----------------

    /// <summary>Um diese Richtung pendelt der Wind (gezählt wie <see cref="World.Wind.Yaw"/>); quer dazu liegen die Fronten.</summary>
    public const double Prevailing = 1.234;

    /// <summary>So weit (Blöcke) zieht das Wetter an einem Spieltag in Hauptrichtung; mit dem Pendeln quer dazu ist der Weg rund ein Viertel länger.</summary>
    public const double BlocksPerDay = 3400;

    private static readonly (double X, double Z) Along = (-System.Math.Sin(Prevailing), -System.Math.Cos(Prevailing));
    private static readonly (double X, double Z) Across = (-System.Math.Cos(Prevailing), System.Math.Sin(Prevailing));

    /// <summary>So schnell zieht das Wetter gerade, in Hauptrichtung und quer dazu, als Vielfaches von <see cref="BlocksPerDay"/>.</summary>
    private static (double Along, double Across) Steer(double days) =>
        (1 + 0.25 * System.Math.Sin(days * 0.71 + 1), 1.05 * System.Math.Sin(days * 1.3 + 0.4) + 0.45 * System.Math.Sin(days * 3.1 + 2.2));

    /// <summary>Wohin das Wetter zieht, und so weht auch der Wind; gezählt wie <see cref="World.Wind.Yaw"/>.</summary>
    public static double Heading(double days)
    {
        var (along, across) = Steer(days);
        return Prevailing + System.Math.Atan2(across, along);
    }

    /// <summary>So weit (Blöcke, x und z) ist alles Wetter seit dem Tag 0 gezogen: die Summe über <see cref="Steer"/>, geschlossen gerechnet.</summary>
    public static (double X, double Z) Drift(double days)
    {
        var (along, across) = Way(days);
        return (along * Along.X + across * Across.X, along * Along.Z + across * Across.Z);
    }

    private static (double Along, double Across) Way(double days) =>
        (BlocksPerDay * (days - 0.25 / 0.71 * System.Math.Cos(days * 0.71 + 1)),
            BlocksPerDay * (-1.05 / 1.3 * System.Math.Cos(days * 1.3 + 0.4) - 0.45 / 3.1 * System.Math.Cos(days * 3.1 + 2.2)));

    /// <summary>Die Stelle im Rahmen des ziehenden Wetters: in Zugrichtung und quer dazu.</summary>
    private static (double A, double C) Riding(double x, double z, double days)
    {
        var (along, across) = Way(days);
        return (x * Along.X + z * Along.Z - along, x * Across.X + z * Across.Z - across);
    }

    // ---------------- Lagen ----------------

    /// <summary>
    /// Wetterlage 0 (beständig) bis 1 (Unwetter) an einem Ort zu einer Zeit. Wie oft sie wie hoch ist, gleicht der alten, weltweiten Lage: Die
    /// Schwellen (<see cref="Weather.Threshold"/>) und damit, wie viel es im Jahr regnet, blieben gleich.
    /// </summary>
    public float Front(double x, double z, double days)
    {
        var (a, c) = Riding(x, z, days);
        double n = _bands.Noise(a / 2900, days * 0.45, c / 5200)
            + 0.55 * _cells.Noise(a / 1250 + 0.37, days * 1.1, c / 1700)
            + 0.6 * _region.Noise(a / 11000 + 0.71, days * 0.21, c / 11000)
            + 0.14 * _detail.Noise(a / 430, days * 3.1, c / 430);
        return (float)System.Math.Clamp(Middle + Gain * n, 0, 1);
    }

    /// <summary>Lage und Streckung des Rauschens, so gewählt, dass es gleich oft regnet wie vor den Gegenden (WeatherFieldTests).</summary>
    private const double Middle = 0.507, Gain = 0.79;

    // ---------------- Wind ----------------

    /// <summary>So weit (Blöcke) läuft der Wind einer Front voraus: Erst rauscht es in den Bäumen, dann fallen die ersten Tropfen.</summary>
    public const double GustLead = 380;

    /// <summary>
    /// Wie sehr eine nahe Front den Wind auffrischt, 0 bis 1. Er springt schon auf, wenn sie noch <see cref="GustLead"/> Blöcke entfernt ist, am kräftigsten
    /// an ihrer steilen Vorderseite.
    /// </summary>
    public double Gust(double x, double z, double days)
    {
        var (sin, cos) = System.Math.SinCos(Heading(days));
        float here = Front(x, z, days), behind = Front(x + sin * GustLead, z + cos * GustLead, days); // von dort weht es her
        double strong = Smooth(0.64, 0.92, System.Math.Max(here, behind));
        return System.Math.Min(1, strong * (0.75 + 1.2 * System.Math.Clamp(behind - here, 0, 0.4)));
    }

    /// <summary>
    /// Die Windlage dieser Gegend läuft der Uhr um so viele Spieltage voraus oder nach: So weht es nicht überall gleich, und doch kommen alle Windlagen
    /// überall gleich oft vor.
    /// </summary>
    public double WindShift(double x, double z) => 0.6 * _wind.Noise(x / 7000 + 0.31, z / 7000 + 0.77);

    // ---------------- Hagel, Dunst und Nebel, Polarlicht ----------------

    /// <summary>
    /// Steht hier gerade ein Hagelkern, 0 bis 1? Nur ein Fleck von wenigen hundert Blöcken im ziehenden Gewitter; ob das Wetter dazu passt, sagt
    /// <see cref="Weather.HailIn"/>.
    /// </summary>
    public float HailCore(double x, double z, double days)
    {
        var (a, c) = Riding(x, z, days);
        return (float)System.Math.Clamp((_hail.Noise(a / 800 + 0.5, days * 1.6, c / 1100 + 0.5) - 0.3) / 0.14, 0, 1);
    }

    /// <summary>Wie dunstig die Luftmasse über diesem Ort ist, 0 bis 1; große Felder, die einen halben bis ganzen Tag über einem Ort stehen.</summary>
    public double MurkAt(double x, double z, double days, double rain01)
    {
        var (a, c) = Riding(x, z, days);
        double n = _haze.Noise(a / 5200 + 0.13, days * 0.37, c / 7400) + 0.25 * _haze.Noise(a / 1300 + 7.7, days * 0.9 + 9.1, c / 1300);
        // In nassen Gegenden viel öfter als in trockenen, wie in Vintage Story (haze.json: dort bekommt nasses Klima das Fünffache)
        return System.Math.Clamp((n - (0.45 - 0.2 * System.Math.Clamp(rain01, 0, 1))) / 0.24, 0, 1);
    }

    /// <summary>Unter diesem Jahresmittel (°C) zeigt sich Polarlicht, ab dem zweiten in voller Pracht.</summary>
    public const double AuroraBelow = 3, AuroraFull = -6;

    /// <summary>
    /// Wie hell heute Nacht das Polarlicht steht, 0 bis 1, nach dem Jahresmittel des Orts. Etwa jede dritte Nacht bleibt ohne, und in einer Nacht
    /// schwillt es an und ab. Dass es dafür dunkel und klar sein muss, rechnet das Bild.
    /// </summary>
    public float Aurora(double mean, double days)
    {
        double cold = System.Math.Clamp((AuroraBelow - mean) / (AuroraBelow - AuroraFull), 0, 1);
        if (cold <= 0) return 0;
        int night = (int)System.Math.Floor(days - 0.5); // von Mittag bis Mittag, der Wechsel fällt in den Tag
        double might = System.Math.Clamp((Hashing.Unit(Seed, night, 0xA0, 0) - 0.3) / 0.45, 0, 1);
        if (might <= 0) return 0;
        double wave = 0.72 + 0.28 * System.Math.Sin(days * 41 + Hashing.Unit(Seed, night, 0xA0, 1) * 6.28) * System.Math.Sin(days * 17.3);
        return (float)(might * wave * (0.35 + 0.65 * cold) * System.Math.Min(1, cold * 4));
    }

    private static double Smooth(double from, double to, double v)
    {
        double t = System.Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
