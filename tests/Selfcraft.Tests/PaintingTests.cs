using Selfcraft.Core.Painting;

namespace Selfcraft.Tests;

/// <summary>Gemalte Flächen der Oberfläche: gleich bei gleicher Startzahl, nie mit gerader Kante, Text darauf lesbar, Zustände auf den ersten Blick verschieden.</summary>
public static class PaintingTests
{
    private static readonly (int R, int G, int B) Ink = (0x2e, 0x1f, 0x10), InkSoft = (0x5b, 0x44, 0x28), Burnt = (0x24, 0x15, 0x0a), Bright = (0xfb, 0xf0, 0xd4);

    private static double Light((int R, int G, int B) c)
    {
        static double One(int v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : System.Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * One(c.R) + 0.7152 * One(c.G) + 0.0722 * One(c.B);
    }

    /// <summary>Kontrast nach WCAG, 1 bis 21.</summary>
    private static double Contrast(double a, double b) => (System.Math.Max(a, b) + 0.05) / (System.Math.Min(a, b) + 0.05);

    /// <summary>Helligkeiten aller deckenden Punkte in einem Feld.</summary>
    private static double[] Lights(Sheet s, int x0, int y0, int x1, int y1) =>
        [.. from y in Enumerable.Range(y0, y1 - y0) from x in Enumerable.Range(x0, x1 - x0) where s.Has(x, y) select Light(Sheet.Rgb(s.What[y * s.W + x], s.Tone[y * s.W + x]))];

    private static readonly (string Name, Func<int, int, uint, Sheet> Paint)[] All =
    [
        ("Fenster", Shells.Window), ("Überschrift", Shells.Title), ("Pergament", (w, h, seed) => Papers.Parchment(w, h, false, seed)), ("Karte", (w, h, seed) => Papers.Parchment(w, h, true, seed)),
        .. Enum.GetValues<Press>().Select(p => ($"Knopf {p}", (Func<int, int, uint, Sheet>)((w, h, seed) => Carvings.Button(w, h, p, seed)))),
        ("Brett aus einem Stück", (w, h, seed) => Carvings.Button(w, h, Press.Normal, seed, true)),
        .. Enum.GetValues<Press>().Select(p => ($"Vorlage {p}", (Func<int, int, uint, Sheet>)((w, h, seed) => Notices.Board(w, h, 19, p, seed)))),
        .. Enum.GetValues<Press>().Select(p => ($"Griff {p}", (Func<int, int, uint, Sheet>)((w, h, seed) => Carvings.Grip(w, h, p, seed)))),
        .. Enum.GetValues<Hold>().Select(p => ($"Feld {p}", (Func<int, int, uint, Sheet>)((w, h, seed) => Carvings.Slot(w, h, p, seed)))),
        ("Mulde", Carvings.Pit), ("Textrille", Carvings.Groove), ("Rinne", Carvings.Track), ("Farbe", (w, h, seed) => Carvings.Paint(w, h, Stuff.Ochre, seed)), ("Fokus", (w, h, seed) => Carvings.Ring(w, h, Stuff.Chalk, seed)),
        ("Leder", Carvings.Patch), ("Liste", Carvings.Tray), ("Zeile", Carvings.Mark), ("Balken", Carvings.Bar), ("Leiste", Carvings.Shelf),
        ("Zeile der Regeln", (w, h, seed) => Glyphs.Line(w, h, false, false, seed)), ("Zeile unter der Maus", (w, h, seed) => Glyphs.Line(w, h, true, false, seed)), ("Zeile mit Tasten", (w, h, seed) => Glyphs.Line(w, h, true, true, seed)),
        ("Rötelstrich", Glyphs.Mark), ("Siegel", Glyphs.Seal), ("Kartenrahmen", Glyphs.Border), ("Bretterwand", Glyphs.Backdrop),
        ("Pinselzug", (w, h, seed) => Inks.Wash(w, h, Stuff.Paper, 8, seed)), ("Gewählte Zeile", Inks.Row), ("Federstrich", Inks.Line), ("Maßstab", Inks.Ruler), ("Schild", Inks.Board), ("Bohrkern", Inks.Round),
        ("Schildzeile", (w, h, seed) => Inks.Rule(w, h, false, seed)), ("Schildzeile gewählt", (w, h, seed) => Inks.Rule(w, h, true, seed)),
        .. Enum.GetValues<Fire>().Select(f => ($"Feuer {f}", (Func<int, int, uint, Sheet>)((w, h, seed) => Meters.Flame(w, h, f, seed, 0.7)))),
        ("Dampf", (w, h, seed) => Meters.Steam(w, h, true, seed)), ("Kein Dampf", (w, h, seed) => Meters.Steam(w, h, false, seed)), ("Hitzeband", (w, h, seed) => Meters.Glow(w, h, 1600, seed)),
        ("Nötige Menge", Meters.Need), ("Kerbe", Meters.Notch), ("Lampenring", (w, h, seed) => Meters.Lamp(w, h, false, seed)), ("Lampenglas", (w, h, seed) => Meters.Lamp(w, h, true, seed)),
        ("Lücke im Satz", (w, h, seed) => Meters.Swipe(w, h, 10, false, seed)), ("Offene Lücke", (w, h, seed) => Meters.Swipe(w, h, 7, true, seed)), ("Tintenstrich", Meters.Line),
        ("Leinen", Meters.Niche), ("Baumscheibe", Meters.Slice),
    ];

    [Test]
    public static void EverySizeCanBePainted()
    {
        var bad = new List<string>();
        foreach (var (name, paint) in All)
        foreach (int w in (int[])[1, 2, 3, 5, 8, 13, 21, 40, 97, 300])
        foreach (int h in (int[])[1, 2, 3, 5, 8, 13, 21, 40, 97])
            try { paint(w, h, 3); }
            catch (Exception e) { bad.Add($"{name} {w} × {h}: {e.GetType().Name}"); }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    [Test]
    public static void SameSeedPaintsTheSamePicture()
    {
        foreach (var (name, paint) in All)
        {
            var first = paint(90, 30, 4).Rgba();
            Assert.True(first.AsSpan().SequenceEqual(paint(90, 30, 4).Rgba()), $"{name}: zweimal gemalt, zwei Bilder");
            Assert.True(!first.AsSpan().SequenceEqual(paint(90, 30, 5).Rgba()), $"{name}: jede Spielart sieht gleich aus");
        }
    }

    /// <summary>Kein langes gerades Stück am Umriss: Für jede Seite der längste Lauf, in dem die Fläche an derselben Stelle beginnt.</summary>
    [Test]
    public static void NoEdgeIsStraight()
    {
        var bad = new List<string>();
        foreach (var (name, most) in new[] { ("Fenster", 0.25), ("Überschrift", 0.35), ("Pergament", 0.1), ("Karte", 0.1), ("Knopf Normal", 0.85) })
        {
            var paint = All.First(a => a.Name == name).Paint;
            for (uint seed = 1; seed <= 4; seed++)
            {
                var s = name.StartsWith("Knopf") ? paint(100, 21, seed) : paint(500, 300, seed);
                foreach (int side in (int[])[0, 1, 2, 3])
                {
                    bool flat = side < 2;
                    int length = flat ? s.W : s.H, deep = flat ? s.H : s.W, run = 0, best = 0, last = -1;
                    for (int a = 0; a < length; a++)
                    {
                        int at = 0;
                        while (at < deep && !(flat ? s.Has(a, side == 0 ? at : deep - 1 - at) : s.Has(side == 2 ? at : deep - 1 - at, a))) at++;
                        run = at == last ? run + 1 : 1;
                        (last, best) = (at, System.Math.Max(best, run));
                    }
                    if (best > length * most) bad.Add($"{name}, Startzahl {seed}, Seite {side}: {best} von {length} gerade");
                }
            }
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    /// <summary>Tinte auf den Pinselzügen hinter Tabellen und Listen, eingebrannte Schrift auf dem Schild.</summary>
    [Test]
    public static void WritingIsReadableOnRowsAndSigns()
    {
        var grounds = new (string Name, Func<uint, Sheet> Paint, (int, int, int) Ink, double Least)[]
        {
            ("Tabellenkopf", seed => Inks.Wash(300, 14, Stuff.Paper, 7, seed), Ink, 5), ("Zeile", seed => Inks.Wash(300, 14, Stuff.Paper, 8, seed), Ink, 6),
            ("Zeile unter der Maus", seed => Inks.Wash(300, 14, Stuff.Ochre, 10, seed), Ink, 5), ("Entfernung darin", seed => Inks.Wash(300, 14, Stuff.Ochre, 10, seed), InkSoft, 3.5),
            ("Gewählte Zeile", seed => Inks.Row(169, 15, seed), Burnt, 4.5), ("Schild", seed => Inks.Board(200, 110, seed), Burnt, 4.5),
        };
        foreach (var (name, paint, ink, least) in grounds)
            for (uint seed = 1; seed <= 6; seed++)
            {
                var s = paint(seed);
                int edge = name == "Schild" ? 16 : 0;
                var lights = name == "Gewählte Zeile" ? Lights(s, 4, 3, s.W - 4, s.H - 4) : Lights(s, edge, edge, s.W - edge, s.H - edge); // wo die Schrift steht
                System.Array.Sort(lights);
                double dark = lights[lights.Length / (edge > 0 ? 8 : 20)]; // die Fuge zwischen den Dielen und Äste ausgenommen
                Assert.True(Contrast(dark, Light(ink)) >= least, $"{name} ({seed}): Kontrast {Contrast(dark, Light(ink)):0.0}");
            }
    }

    [Test]
    public static void InkIsReadableOnParchment()
    {
        foreach (bool card in (bool[])[false, true])
            for (uint seed = 1; seed <= 8; seed++)
            {
                var s = Papers.Parchment(300, 160, card, seed);
                var lights = Lights(s, 14, 12, s.W - 16, s.H - 14);
                System.Array.Sort(lights);
                double dark = lights[lights.Length / 200]; // die dunkelsten 0,5 Prozent sind Knicke und Flecken
                Assert.True(Contrast(dark, Light(Ink)) >= (card ? 6 : 7), $"Tinte auf Pergament (Karte {card}, {seed}): {Contrast(dark, Light(Ink)):0.0}");
                Assert.True(Contrast(dark, Light(InkSoft)) >= 4, $"Blasse Tinte auf Pergament (Karte {card}, {seed}): {Contrast(dark, Light(InkSoft)):0.0}");
            }
    }

    [Test]
    public static void ButtonsAreReadableAndTellTheirStateApart()
    {
        for (uint seed = 1; seed <= 8; seed++)
        {
            var mean = Enum.GetValues<Press>().ToDictionary(p => p, p => Lights(Carvings.Button(100, 21, p, seed), 14, 5, 90, 16).Average());
            foreach (var p in (Press[])[Press.Normal, Press.Down]) Assert.True(Contrast(mean[p], Light(Bright)) >= 4.5, $"Knopf {p} ({seed}): Schrift {Contrast(mean[p], Light(Bright)):0.0}");
            Assert.True(Contrast(mean[Press.Chosen], Light(Burnt)) >= 5, $"Gewählter Knopf ({seed}): Schrift {Contrast(mean[Press.Chosen], Light(Burnt)):0.0}");
            foreach (var (a, b) in new[] { (Press.Normal, Press.Hover), (Press.Normal, Press.Down), (Press.Normal, Press.Off), (Press.Hover, Press.Chosen) })
                Assert.True(Contrast(mean[a], mean[b]) >= 1.25, $"Knopf {a} und {b} ({seed}): zu ähnlich ({Contrast(mean[a], mean[b]):0.00})");
            Assert.True(Carvings.Button(100, 21, Press.Chosen, seed).What.Count(w => w == Stuff.Ochre) > 150, $"Gewählter Knopf ({seed}): kein Ockerstrich");
        }
    }

    [Test]
    public static void SlotsDifferFromEachOtherAndInEveryState()
    {
        var looks = Enumerable.Range(1, 12).Select(k => Convert.ToHexString(Carvings.Slot(26, 26, Hold.Plain, (uint)k).Rgba())).Distinct().Count();
        Assert.Equal(12, looks, "Spielarten eines Felds");
        // Der Gegenstand liegt auf der Mitte: Sie ist bei jedem Feld dunkel und ruhig
        foreach (var state in Enum.GetValues<Hold>().Where(h => h != Hold.Empty))
            for (uint seed = 1; seed <= 12; seed++)
            {
                var lights = Lights(Carvings.Slot(26, 26, state, seed), 5, 5, 21, 21);
                Assert.True(lights.Average() < 0.13, $"Feld {state} ({seed}): Grund zu hell ({lights.Average():0.00})");
                Assert.True(lights.Max() - lights.Min() < 0.12, $"Feld {state} ({seed}): Grund zu unruhig");
            }
    }

    /// <summary>Die Zeichen, auf die es ankommt, sind auf Pergament und Leder deutlich zu sehen, und eine Stufe sieht nie aus wie eine andere.</summary>
    [Test]
    public static void GlyphsStandOutFromTheirGround()
    {
        double paper = Light(Sheet.Rgb(Stuff.Paper, 9));
        Sheet[] steps = [Glyphs.Step(false, false, false), Glyphs.Step(false, true, false), Glyphs.Step(true, true, false), Glyphs.Step(true, false, true)];
        Assert.Equal(steps.Length, steps.Select(s => Convert.ToHexString(s.Rgba())).Distinct().Count(), "Verschiedene Stufenzeichen");
        foreach (var (name, sign) in new[] { ("Vorgabe", steps[1]), ("gewählt", steps[2]), ("abweichend", steps[3]), ("zurück", Glyphs.Undo(false)), ("Schloss", Glyphs.Lock()), ("Probe", Glyphs.Dab(true)), ("offene Probe", Glyphs.Dab(false)) })
            Assert.True(Contrast(paper, Lights(sign, 0, 0, sign.W, sign.H).Average()) >= 3, $"Zeichen „{name}“ auf Pergament: {Contrast(paper, Lights(sign, 0, 0, sign.W, sign.H).Average()):0.0}");
        var seal = Glyphs.Seal(20, 11, 1);
        Assert.True(Contrast(Lights(seal, 5, 3, 15, 8).Average(), Light(Bright)) >= 5, "Zahl auf dem Siegel");
    }

    [Test]
    public static void InkIsReadableOnTheBrushStrokes()
    {
        foreach (int tone in (int[])[10, 9, 7])
            for (uint seed = 1; seed <= 8; seed++)
            {
                var lights = Lights(Meters.Swipe(90, 17, tone, tone == 7, seed), 6, 2, 82, 14);
                Assert.True(Contrast(lights.Average(), Light(Ink)) >= 4.5, $"Tinte auf Ocker {tone} ({seed}): {Contrast(lights.Average(), Light(Ink)):0.0}");
            }
    }

    /// <summary>Je weniger vom Scheit übrig ist, desto weniger brennt; Glut und Aus sind auf den ersten Blick verschieden.</summary>
    [Test]
    public static void FlameShrinksWithTheFuel()
    {
        static int Burning(Sheet s) => s.What.Count(w => w is Stuff.RedChalk or Stuff.Ochre or Stuff.Chalk);
        int last = 0;
        foreach (double high in (double[])[0.2, 0.4, 0.6, 0.8, 1])
        {
            int now = Burning(Meters.Flame(24, 28, Fire.Burning, 3, high));
            Assert.True(now > last, $"Flamme bis {high:0.0}: {now} Punkte, davor {last}");
            last = now;
        }
        Assert.Equal(0, Burning(Meters.Flame(24, 28, Fire.Out, 3)), "Farbe in der erloschenen Flamme");
        Assert.True(Burning(Meters.Flame(24, 28, Fire.Embers, 3)) > 30, "Glut ist nicht zu sehen");
    }

    /// <summary>Vor dem Leinen müssen sich weißes wie schwarzes Haar, helle Haut und dunkles Eisen abheben.</summary>
    [Test]
    public static void FigureStandsOutFromTheLinen()
    {
        var s = Meters.Niche(75, 150, 1);
        double linen = Lights(s, 8, 12, 67, 140).Average();
        foreach (var (name, r, g, b) in new[] { ("weißes Haar", 0xDC, 0xD9, 0xD2), ("schwarzes Haar", 0x17, 0x14, 0x1A), ("helle Haut", 0xE6, 0xBF, 0x99), ("sehr dunkle Haut", 0x4A, 0x30, 0x22) })
            Assert.True(Contrast(linen, Light((r, g, b))) >= 1.6, $"{name} vor dem Leinen: {Contrast(linen, Light((r, g, b))):0.0}");
    }

    /// <summary>Beim Ziehen am Schieber oder wenn ein Balken wächst, darf das Muster der Farbe nicht springen.</summary>
    [Test]
    public static void PaintStaysWhereItIsWhenTheBarGrows()
    {
        var shorter = Carvings.Paint(60, 5, Stuff.Ochre, 1, 0);
        var longer = Carvings.Paint(90, 5, Stuff.Ochre, 1, 0);
        for (int y = 0; y < 5; y++)
        for (int x = 0; x < 58; x++)
            Assert.Equal(longer.Tone[y * 90 + x], shorter.Tone[y * 60 + x], $"Farbe bei {x}, {y}");
    }

    /// <summary>Kleckse zeigen die Farbe, für die sie stehen, und heben sich durch ihren dunklen Rand auch hell vom Pergament ab.</summary>
    [Test]
    public static void DabsKeepTheirColor()
    {
        foreach (int rgb in (int[])[0x15151A, 0xFBE3CF, 0x3F6FBF, 0xA2302D])
        for (uint seed = 1; seed <= 6; seed++)
        {
            var dab = Notices.Dab(12, 12, rgb, seed);
            for (int c = 0; c < 3; c++)
            {
                double inner = Enumerable.Range(0, 36).Average(i => (double)dab[((3 + i / 6) * 12 + 3 + i % 6) * 4 + c]);
                Assert.True(System.Math.Abs(inner - (rgb >> 16 - 8 * c & 255)) < 9, $"Klecks {rgb:x6} ({seed}): Farbanteil {c} ist {inner:0}");
            }
            int first = Enumerable.Range(0, 12).First(x => dab[(5 * 12 + x) * 4 + 3] > 0);
            Assert.True(dab[(5 * 12 + first) * 4] < (rgb >> 16) * 0.6, $"Klecks {rgb:x6} ({seed}): kein dunkler Rand");
        }
    }
}
