namespace Selfcraft.Core.Time;

/// <summary>Ein Stern am festen Himmel: Richtung im Rahmen des Himmels (zum Himmelspol zeigt Z), Helligkeit 0 bis 1, Farbe 0 (blau) bis 1 (rot).</summary>
public readonly record struct Star(double X, double Y, double Z, float Light, float Warmth);

/// <summary>Ein Sternbild: seine Sterne (Stellen in <see cref="Stars.All"/>) und die Linien dazwischen als Paare.</summary>
public sealed record Constellation(string Key, string Name, string Shows, int[] Members, (int A, int B)[] Lines)
{
    /// <summary>Mitte des Bildes, im Rahmen des Himmels.</summary>
    public (double X, double Y, double Z) Middle { get; init; }
}

/// <summary>Ein Wandelstern: Name, Helligkeit, scheinbare Größe im Fernrohr (Bogenmaß) und wie er läuft.</summary>
public sealed record Planet(string Key, string Name, float Light, float Radius, double Start, double PerYear, double Swing, double Tilt);

/// <summary>Eine Sternschnuppe im Rahmen der Welt: von wo nach wo (Richtungen), wie weit sie ist (0 bis 1) und wie hell.</summary>
public readonly record struct Meteor((double X, double Y, double Z) From, (double X, double Y, double Z) To, double Share, float Light);

/// <summary>
/// Der feste Sternhimmel dieser Welt: eigene Sternbilder, schwache Sterne dazwischen, die Milchstraße, vier Wandelsterne und Sternschnuppen. Alles steht
/// von vornherein fest oder folgt allein aus Zeit und Breite, damit jeder Mitspieler denselben Himmel sieht. Der Himmel dreht sich einmal am Tag um den Pol im
/// Norden und rückt mit der Jahreszeit weiter; so hoch wie die Breite steht der Pol über dem Horizont, am Äquator liegt er darauf. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Stars
{
    /// <summary>Breite, solange der Server noch keine geschickt hat.</summary>
    public const double HomeLatitude = 48;

    private const double Deg = System.Math.PI / 180;

    /// <summary>Ein Bild, wie man es am Himmel sieht: Mitte (Stunde und Höhe des Himmels in Grad), je Stern waagerecht und senkrecht in Grad und Helligkeit, dann Linien.</summary>
    private sealed record Sketch(string Key, string Name, string Shows, double Ra, double Dec, (double X, double Y, double Light)[] Dots, (int A, int B)[] Lines);

    private static readonly Sketch[] Sketches =
    [
        new("mill", "Das Mühlrad", "Es dreht sich um den Nagel, den Stern, der nie wandert. Unter ihm liegt Norden.", 0, 90,
            [(0, 0, 1), (0, 11, 0.55), (9.5, 5.5, 0.62), (9.5, -5.5, 0.5), (0, -11, 0.66), (-9.5, -5.5, 0.52), (-9.5, 5.5, 0.58)],
            [(1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 1), (0, 1), (0, 3), (0, 5)]),
        new("plough", "Der Pflug", "Steht im Frühling hoch. Die zwei Sterne seiner Schar zeigen auf den Nagel.", 170, 54,
            [(-13, 4, 0.72), (-8, 7, 0.66), (-3, 4.5, 0.7), (2, 3, 0.6), (9, 5, 0.86), (10, -4, 0.8), (3, -4.5, 0.62)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 3)]),
        new("owl", "Die Eule", "Zwei helle Augen nebeneinander, am besten in Winternächten zu sehen.", 62, 44,
            [(-3.2, 3, 0.9), (3.2, 3.4, 0.88), (0, -0.6, 0.5), (-7.5, 7.5, 0.5), (7.5, 8, 0.52), (-7, -5, 0.56), (7, -5, 0.54), (0, -10.5, 0.6)],
            [(3, 0), (0, 2), (2, 1), (1, 4), (3, 5), (4, 6), (5, 7), (6, 7)]),
        new("stag", "Der Hirsch", "Trägt ein weites Geweih und zieht durch die Sommernächte.", 256, 46,
            [(-9, -7, 0.55), (-7, 0, 0.7), (3, 1, 0.66), (5, -7.5, 0.54), (7.5, 6, 0.82), (4, 12, 0.5), (11, 12.5, 0.52), (13.5, 8, 0.48)],
            [(0, 1), (1, 2), (2, 3), (2, 4), (4, 5), (4, 6), (4, 7)]),
        new("anvil", "Der Amboss", "Schwer und breit, mit dem roten Funken auf der Bahn. Er geht im Winter auf.", 108, 18,
            [(-10, 5, 0.64), (-3, 5.5, 0.7), (6, 5, 0.97), (3, 0, 0.5), (4.5, -6, 0.68), (-4.5, -6, 0.66), (-3, 0, 0.48)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 0)]),
        new("barge", "Die Barke", "Fährt im Herbst den Himmelsäquator entlang, genau im Süden steht ihr Mast.", 18, 4,
            [(-11, 0, 0.62), (-6, -4.5, 0.6), (5, -4.5, 0.64), (11, 1, 0.6), (0, 0, 0.5), (0, 11, 0.84), (7, 3.5, 0.5)],
            [(0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 4)]),
        new("bow", "Der Bogen", "Gespannt im Frühlingshimmel, der helle Stern ist die Pfeilspitze.", 202, 14,
            [(-1, 11.5, 0.6), (5, 6.5, 0.62), (7, 0, 0.58), (5, -6.5, 0.64), (-1, -11.5, 0.6), (-6, 0, 0.5), (13, 0.5, 0.95)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 0), (5, 6)]),
        new("jug", "Der Krug", "Aus ihm fließt die Milchstraße, sagt man. Ein Bild des Spätsommers.", 318, 16,
            [(-3.5, 8, 0.6), (4, 8, 0.66), (6, 1, 0.58), (3, -7, 0.72), (-3, -7, 0.7), (-5.5, 1, 0.56), (11, 5, 0.5)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 0), (1, 6), (6, 2)]),
        new("sickle", "Die Sichel", "Wenn sie am Abend sinkt, ist Erntezeit.", 150, -8,
            [(-8, 5, 0.64), (-3.5, 9, 0.66), (3, 8.5, 0.68), (7, 3.5, 0.66), (6.5, -3, 0.78), (3.5, -8.5, 0.5), (1.5, -13, 0.52)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]),
        new("lantern", "Die Laterne", "Ein kleines, gleichmäßiges Viereck mit einem hellen Licht darin, mitten in der Milchstraße.", 288, 12,
            [(0, 9, 0.55), (-4.5, 4.5, 0.58), (4.5, 4.5, 0.6), (-4.5, -5, 0.56), (4.5, -5, 0.58), (0, -0.5, 1)],
            [(0, 1), (0, 2), (1, 2), (1, 3), (2, 4), (3, 4), (0, 5)]),
        new("angler", "Der Angler", "Sitzt im Winter über dem Süden, seine Schnur hängt fast bis zum Horizont.", 66, -12,
            [(-9, 8, 0.6), (-8, 1, 0.7), (-11, -5, 0.52), (-3, -2.5, 0.54), (2, 9.5, 0.58), (8, 12, 0.6), (9, 2, 0.5), (9, -8, 0.88)],
            [(0, 1), (1, 2), (1, 3), (1, 4), (4, 5), (5, 6), (6, 7)]),
        new("horseshoe", "Das Hufeisen", "Offen nach Süden. Wer es ganz sieht, hat Glück auf dem Weg.", 238, -2,
            [(-4, -8, 0.62), (-6.5, -2, 0.6), (-5, 4.5, 0.64), (0, 7.5, 0.76), (5, 4.5, 0.66), (6.5, -2, 0.6), (4, -8, 0.64)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]),
        new("key", "Der Schlüssel", "Schließt im Herbst das alte Jahr ab.", 348, 44,
            [(-9, 3.5, 0.62), (-5.5, 0, 0.6), (-9, -4, 0.64), (-12.5, 0, 0.58), (1, 0, 0.5), (8, 0, 0.74), (8, -5, 0.52), (4, -4.5, 0.48)],
            [(0, 1), (1, 2), (2, 3), (3, 0), (1, 4), (4, 5), (5, 6), (4, 7)]),
        new("serpent", "Die Schlange", "Windet sich tief im Süden. Im hohen Norden geht sie nie auf.", 212, -42,
            [(-13, 4, 0.58), (-8, -1, 0.6), (-3, 3.5, 0.62), (2, -1.5, 0.66), (7, 3, 0.6), (12, 0.5, 0.86), (14.5, 4.5, 0.5)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]),
        new("anchor", "Der Anker", "Das Zeichen der warmen Meere: Steht er senkrecht, zeigt er nach Süden.", 98, -46,
            [(0, 10, 0.7), (-4, 6, 0.5), (4, 6, 0.5), (0, 0, 0.48), (0, -9, 0.92), (-7.5, -4.5, 0.62), (7.5, -4.5, 0.64)],
            [(0, 3), (1, 2), (3, 4), (4, 5), (4, 6)]),
        new("fox", "Der Fuchs", "Schleicht in Sommernächten dicht über den südlichen Horizont.", 322, -30,
            [(-12, 1.5, 0.56), (-6, -1, 0.58), (1, 0.5, 0.64), (6, 3.5, 0.84), (9.5, 7, 0.5), (11, 1.5, 0.54), (2, -6, 0.5), (-5, -7, 0.5)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (3, 5), (2, 6), (1, 7)]),
    ];

    /// <summary>So schief liegt die Bahn der Sonne und der Wandelsterne zum Himmelsäquator.</summary>
    public const double Obliquity = 23.4;

    public static readonly Planet[] Planets =
    [
        new("messenger", "Die Botin", 1.5f, 0.0011f, 0, 1, 44, 1.5), // pendelt um die Sonne: Abend- und Morgenstern
        new("rust", "Das Rostauge", 1.05f, 0.0008f, 250, 0.53, 0, -1),
        new("elder", "Der Alte", 1.3f, 0.0019f, 140, 0.13, 0, 0.8),
        new("ringbearer", "Der Ringträger", 0.95f, 0.0013f, 320, 0.055, 0, -1.6),
    ];

    // ---------------- Katalog ----------------

    /// <summary>Der Himmel ist in die sechs Seiten eines Würfels mit so vielen Feldern je Kante geteilt; in jedem steht höchstens ein Stern (so findet ihn der Himmel mit einem Blick).</summary>
    public const int Cells = 40, Faces = 6;

    /// <summary>So weit hält ein Stern Abstand vom Rand seines Felds (Anteil).</summary>
    private const double Edge = 0.1;

    private static readonly (Star[] Stars, Constellation[] Figures, int[] Grid) Built = Build();

    /// <summary>Alle Sterne, die der Sternbilder zuerst.</summary>
    public static IReadOnlyList<Star> All => Built.Stars;

    public static IReadOnlyList<Constellation> Figures => Built.Figures;

    /// <summary>Welcher Stern in diesem Feld steht, −1 für keinen.</summary>
    public static int InCell(int face, int u, int v) => Built.Grid[(face * Cells + v) * Cells + u];

    /// <summary>Der Nagel: der Polarstern.</summary>
    public static Star Pole => All[0];

    private static (double X, double Y, double Z) Norm(double x, double y, double z)
    {
        double l = System.Math.Sqrt(x * x + y * y + z * z);
        return (x / l, y / l, z / l);
    }

    /// <summary>Richtung im Rahmen des Himmels zu Stunde und Höhe (Grad).</summary>
    public static (double X, double Y, double Z) Direction(double ra, double dec) =>
        (System.Math.Cos(dec * Deg) * System.Math.Cos(ra * Deg), System.Math.Cos(dec * Deg) * System.Math.Sin(ra * Deg), System.Math.Sin(dec * Deg));

    /// <summary>Seite des Würfels und Stelle darauf (0 bis <see cref="Cells"/>) einer Richtung; dieselbe Rechnung wie im Shader des Himmels.</summary>
    public static (int Face, double U, double V) Cell(double x, double y, double z)
    {
        double ax = System.Math.Abs(x), ay = System.Math.Abs(y), az = System.Math.Abs(z);
        var (face, u, v) = ax >= ay && ax >= az ? (x > 0 ? 0 : 1, y / ax, z / ax) : ay >= az ? (y > 0 ? 2 : 3, x / ay, z / ay) : (z > 0 ? 4 : 5, x / az, y / az);
        // gleichmäßiger verteilt als die bloße Teilung
        const double k = 4 / System.Math.PI;
        return (face, (System.Math.Atan(u) * k + 1) / 2 * Cells, (System.Math.Atan(v) * k + 1) / 2 * Cells);
    }

    private static (double X, double Y, double Z) FromCell(int face, double u, double v)
    {
        double a = System.Math.Tan((u / Cells * 2 - 1) * System.Math.PI / 4), b = System.Math.Tan((v / Cells * 2 - 1) * System.Math.PI / 4);
        return face switch
        {
            0 => Norm(1, a, b), 1 => Norm(-1, a, b), 2 => Norm(a, 1, b), 3 => Norm(a, -1, b), 4 => Norm(a, b, 1), _ => Norm(a, b, -1),
        };
    }

    private static (Star[], Constellation[], int[]) Build()
    {
        var stars = new List<Star>();
        var grid = new int[Faces * Cells * Cells];
        System.Array.Fill(grid, -1);

        bool Put((double X, double Y, double Z) d, double light, double warmth)
        {
            var (face, u, v) = Cell(d.X, d.Y, d.Z);
            int cu = System.Math.Clamp((int)u, 0, Cells - 1), cv = System.Math.Clamp((int)v, 0, Cells - 1), at = (face * Cells + cv) * Cells + cu;
            if (grid[at] >= 0) return false;
            // vom Rand des Felds weg, höchstens um Bruchteile eines Grads
            var p = FromCell(face, cu + System.Math.Clamp(u - cu, Edge, 1 - Edge), cv + System.Math.Clamp(v - cv, Edge, 1 - Edge));
            grid[at] = stars.Count;
            stars.Add(new Star(p.X, p.Y, p.Z, (float)light, (float)warmth));
            return true;
        }

        var figures = new List<Constellation>();
        for (int k = 0; k < Sketches.Length; k++)
        {
            var s = Sketches[k];
            var c = Direction(s.Ra, s.Dec);
            // Osten und Norden am Himmel: Wer nach Süden blickt, hat Osten links
            (double X, double Y) east = (-System.Math.Sin(s.Ra * Deg), System.Math.Cos(s.Ra * Deg));
            (double X, double Y, double Z) north = (-System.Math.Sin(s.Dec * Deg) * System.Math.Cos(s.Ra * Deg), -System.Math.Sin(s.Dec * Deg) * System.Math.Sin(s.Ra * Deg), System.Math.Cos(s.Dec * Deg));
            var members = new int[s.Dots.Length];
            for (int i = 0; i < s.Dots.Length; i++)
            {
                double x = -System.Math.Tan(s.Dots[i].X * Deg), y = System.Math.Tan(s.Dots[i].Y * Deg);
                members[i] = stars.Count;
                double warmth = s.Key == "anvil" && i == 2 ? 1 : Gen.Hashing.Unit(5150, k, i, 1);
                if (!Put(Norm(c.X + east.X * x + north.X * y, c.Y + east.Y * x + north.Y * y, c.Z + north.Z * y), s.Dots[i].Light, warmth))
                    throw new InvalidOperationException($"Sternbild {s.Key}: Stern {i} steht im Feld eines anderen");
            }
            figures.Add(new Constellation(s.Key, s.Name, s.Shows, members, [.. s.Lines.Select(l => (members[l.A], members[l.B]))]) { Middle = c });
        }

        // Dazwischen schwache Sterne, in der Milchstraße dichter
        for (int i = 0; i < 5200; i++)
        {
            double z = Gen.Hashing.Unit(5151, i, 0, 0) * 2 - 1, a = Gen.Hashing.Unit(5151, i, 1, 0) * System.Math.Tau, r = System.Math.Sqrt(1 - z * z);
            var d = (X: r * System.Math.Cos(a), Y: r * System.Math.Sin(a), Z: z);
            double off = d.X * Galaxy.X + d.Y * Galaxy.Y + d.Z * Galaxy.Z, band = System.Math.Exp(-off * off * 18);
            if (Gen.Hashing.Unit(5151, i, 2, 0) > 0.34 + 0.66 * band) continue;
            double dim = Gen.Hashing.Unit(5151, i, 3, 0);
            Put(d, 0.05 + 0.34 * System.Math.Pow(dim, 3.2), Gen.Hashing.Unit(5151, i, 4, 0));
        }
        return ([.. stars], [.. figures], grid);
    }

    // ---------------- Milchstraße ----------------

    /// <summary>Richtung, um die sich das Band der Milchstraße legt, und seine hellste Stelle darin (im Rahmen des Himmels).</summary>
    public static readonly (double X, double Y, double Z) Galaxy = Direction(195, 26), Bulge = Crossed(Galaxy, Direction(195, 90));

    private static (double X, double Y, double Z) Crossed((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        Norm(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    // ---------------- Lauf ----------------

    /// <summary>Wo die Sonne gerade zwischen den Sternen steht (Grad auf ihrer Bahn): einmal im Jahr herum.</summary>
    public static double SunLongitude(GameCalendar calendar) => (calendar.YearFraction - 0.22) * 360;

    /// <summary>Welche Stunde des Himmels (Grad) gerade genau im Süden steht.</summary>
    public static double Sidereal(GameCalendar calendar) => SunLongitude(calendar) + (calendar.HourOfDay - 12) * 15;

    /// <summary>
    /// Der Rahmen des Himmels in der Welt (x Osten, y oben, z Süden): wohin seine drei Achsen zeigen. Die dritte zeigt zum Pol im Norden, der so hoch steht wie die
    /// Breite (Grad).
    /// </summary>
    public static ((double X, double Y, double Z) X, (double X, double Y, double Z) Y, (double X, double Y, double Z) Pole) Frame(double latitude, double sidereal)
    {
        var (sin, cos) = System.Math.SinCos(latitude * Deg);
        var (sl, cl) = System.Math.SinCos(sidereal * Deg);
        // im Süden steht der Himmelsäquator auf (0, cos, sin), im Westen auf (−1, 0, 0)
        return ((-sl, cos * cl, sin * cl), (cl, cos * sl, sin * sl), (0, sin, -cos));
    }

    /// <summary>Eine Richtung am Himmel in der Welt.</summary>
    public static (double X, double Y, double Z) ToWorld((double X, double Y, double Z) d, double latitude, double sidereal)
    {
        var (x, y, p) = Frame(latitude, sidereal);
        return (x.X * d.X + y.X * d.Y + p.X * d.Z, x.Y * d.X + y.Y * d.Y + p.Y * d.Z, x.Z * d.X + y.Z * d.Y + p.Z * d.Z);
    }

    /// <summary>Wo ein Wandelstern jetzt steht, im Rahmen des Himmels.</summary>
    public static (double X, double Y, double Z) At(Planet p, GameCalendar calendar)
    {
        double years = calendar.TotalDays / (calendar.DaysPerYear);
        double lon = p.Swing > 0 ? SunLongitude(calendar) + p.Swing * System.Math.Sin(years * System.Math.Tau / 1.6) : p.Start + 360 * p.PerYear * years;
        double lat = p.Tilt * System.Math.Sin((lon + p.Start) * Deg);
        var (x, y, z) = Direction(lon, lat);
        var (se, ce) = System.Math.SinCos(Obliquity * Deg);
        return (x, y * ce - z * se, y * se + z * ce);
    }

    // ---------------- Sternschnuppen ----------------

    /// <summary>So lange leuchtet eine (Spieltage; am gewöhnlichen Tag etwa eine Sekunde), und so viele Zeitfenster hat ein Tag.</summary>
    private const int MeteorSlots = 1440;

    /// <summary>In diesen Nächten des Jahres (Anteil des Jahres) fallen sie dicht: die Nächte der Funken im Sommer und die Eisnächte im Winter.</summary>
    public static readonly double[] Showers = [0.62, 0.95];

    /// <summary>Wie dicht heute Nacht Sternschnuppen fallen: Anteil der Zeitfenster mit einer.</summary>
    public static double MeteorShare(GameCalendar calendar)
    {
        double night = System.Math.Floor(calendar.TotalDays - 0.5) + 0.5, year = calendar.DaysPerYear;
        double most = 0;
        foreach (double at in Showers)
        {
            double away = System.Math.Abs(calendar.YearFraction - at);
            away = System.Math.Min(away, 1 - away) * year;
            most = System.Math.Max(most, 1 - away / 1.5);
        }
        return 0.03 + 0.4 * System.Math.Max(0, most) + 0.03 * Gen.Hashing.Unit(5152, (int)night, 0, 0);
    }

    /// <summary>Die Sternschnuppe, die gerade fällt; null, wenn keine zu sehen ist. Für alle Spieler dieselbe.</summary>
    public static Meteor? MeteorNow(GameCalendar calendar)
    {
        double t = calendar.TotalDays * MeteorSlots;
        int slot = (int)System.Math.Floor(t);
        double U(int k) => Gen.Hashing.Unit(5153, slot, k, 0);
        if (U(0) >= MeteorShare(calendar)) return null;
        double lasts = 0.35 + 0.4 * U(1), share = (t - slot) / lasts;
        if (share >= 1) return null;
        double turn = U(2) * System.Math.Tau, high = 0.35 + 0.95 * U(3), way = U(4) * System.Math.Tau, far = 0.18 + 0.3 * U(5);
        var from = (X: System.Math.Cos(high) * System.Math.Sin(turn), Y: System.Math.Sin(high), Z: System.Math.Cos(high) * System.Math.Cos(turn));
        var to = Norm(from.X + far * System.Math.Cos(way), from.Y - far * (0.25 + 0.5 * U(6)), from.Z + far * System.Math.Sin(way));
        return new Meteor(from, to, share, (float)(0.45 + 0.9 * U(7) * U(7)));
    }

    // ---------------- Beobachten ----------------

    /// <summary>
    /// Wie gut man jetzt Sterne sieht, 0 bis 1: erst in der Nacht, und Wolken, Nebel und Staub verdecken sie. Danach richten sich Fernrohr und Sternkarte.
    /// </summary>
    public static double Seeing(GameCalendar calendar, WeatherState weather)
    {
        double dark = System.Math.Clamp((-calendar.SunElevation - 0.05) / 0.15, 0, 1);
        return dark * (1 - System.Math.Clamp(weather.Overcast * 1.4, 0, 1)) * (1 - System.Math.Clamp(weather.Haze * 1.5, 0, 1)) * (1 - System.Math.Clamp(weather.Dust * 2, 0, 1));
    }

    /// <summary>Ab so guter Sicht lohnt sich der Blick nach oben.</summary>
    public const double ClearEnough = 0.45;

    /// <summary>Die Sternbilder, deren Mitte jetzt wenigstens so hoch (Grad) über dem Horizont steht, hoch stehende zuerst.</summary>
    public static IEnumerable<(Constellation Figure, double Height)> Above(double latitude, GameCalendar calendar, double least = 10)
    {
        double lst = Sidereal(calendar);
        return Figures.Select(f => (f, System.Math.Asin(System.Math.Clamp(ToWorld(f.Middle, latitude, lst).Y, -1, 1)) / Deg)).Where(f => f.Item2 >= least).OrderByDescending(f => f.Item2);
    }
}
