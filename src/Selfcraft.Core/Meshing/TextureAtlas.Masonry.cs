using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten: Oberflächen der Gruppe „Baustoffe“ (Kacheln 0–63 der Gruppe, keine Symbole).</summary>
public static partial class TextureAtlas
{
    private static Texel? MasonryTexel(int k, int x, int y) => k switch
    {
        < Masonry.TilePolished0 => AshlarTexel(k, 0, x, y),
        < Masonry.TilePlaster0 => PolishedTexel(k - Masonry.TilePolished0, 0, x, y),
        < Masonry.TileAshlarMore => PlasterTexel((Dye)(k - Masonry.TilePlaster0), x, y),
        < Masonry.TilePolishedMore => AshlarTexel((k - Masonry.TileAshlarMore) / 2, (k - Masonry.TileAshlarMore) % 2 + 1, x, y),
        < Masonry.TileTimber => PolishedTexel((k - Masonry.TilePolishedMore) / 2, (k - Masonry.TilePolishedMore) % 2 + 1, x, y),
        < Masonry.TileTimberTop => TimberTexel(k - Masonry.TileTimber, x, y),
        Masonry.TileTimberTop => TimberTopTexel(x, y),
        Masonry.TileLoam => Daubed(10700, x, y, PanelLoam),
        Masonry.TilePeg => TimberPegTexel(x, y),
        _ => null,
    };

    // ---------------- Gestein, vom Steinmetz bearbeitet ----------------

    /// <summary>
    /// Farbe von behauenem oder poliertem Gestein in der Reihenfolge von <see cref="Masonry.Rocks"/>, nah am Gestein der Landschaft, nur ohne dessen Risse und Buckel:
    /// Stein wolkig grau, Granit körnig, Kalkstein mit feinen Poren, Sandstein mit Bändern, Schiefer mit Spaltlinien, Basalt fast schwarz mit Bläschen.
    /// <paramref name="depth"/> ist die Kraft der Zeichnung (poliert tritt sie stärker hervor).
    /// </summary>
    private static (double R, double G, double B) DressedRock(int rock, int seed, double x, double y, double depth)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        double cloud = Fbm(seed, x, y, 16) * depth, fine = Value(seed + 7, x, y, 2);
        switch (rock)
        {
            case 0:
            {
                double light = cloud * 11 + fine * 3 + (Hashing.Unit(seed, px, py, 5) < 0.05 ? -11 : 0);
                return (128 + light, 128 + light, 132 + light);
            }
            case 1:
            {
                // Feldspat rosa, Quarz hell, Glimmer dunkel
                var grain = Cells(seed + 1, x, y, 2);
                double kind = Hashing.Unit(seed, grain.Id, 2, 3), light = cloud * 7 + fine * 4;
                var c = kind < 0.36 ? (R: 168.0, G: 141.0, B: 134.0) : kind < 0.52 ? (R: 176.0, G: 170.0, B: 168.0) : kind < 0.66 ? (R: 102.0, G: 95.0, B: 98.0) : (R: 148.0, G: 134.0, B: 132.0);
                double w = depth < 1 ? 0.36 : 0.52; // in der Mauer ruhiger, sonst verschwinden die Fugen
                return (148 + (c.R - 148) * w + light, 134 + (c.G - 134) * w + light, 132 + (c.B - 132) * w + light);
            }
            case 2:
            {
                double pore = Hashing.Unit(seed, px, py, 5) < 0.045 ? -17 : 0, light = cloud * 8 + fine * 3 + pore;
                return (204 + light, 197 + light, 172 + light * 0.95);
            }
            case 3:
            {
                // schräge, ungleich breite Schichten; darüber Sandkörner, sonst sähe er aus wie Holz
                double bed = y + Fbm(seed, x, y, 16) * 4 + Value(seed + 9, x, y, 8) * 1.5;
                double band = (System.Math.Sin(bed * System.Math.PI / 4) + System.Math.Sin(bed * System.Math.PI / 2.3 + 1) * 0.6) * 4.2 * depth;
                double sand = (Hashing.Unit(seed, px, py, 8) - 0.5) * 11 + (Hashing.Unit(seed, px, py, 9) < 0.03 ? -14 : 0), light = band + cloud * 5 + fine * 3 + sand;
                return (216 + light, 183 + light, 132 + light * 0.8);
            }
            case 4:
            {
                // Spaltlinien: feine, waagerechte Striche, je Zeile verschieden hell
                double cleave = (Hashing.Unit(seed, py, px / 9, 6) - 0.5) * 9 + (Hashing.Unit(seed, py, 0, 7) - 0.5) * 8;
                double light = cleave * depth * 0.8 + cloud * 7 + fine * 2;
                return (88 + light, 92 + light, 101 + light);
            }
            case 6 or 7 or 8 or 9 or 10 or 11: return DressedNewRock(rock - Rocks.Old, seed, x, y, cloud, fine, depth); // TextureAtlas.Rocks.cs
            case >= Rocks.Count: return DressedMore(rock - Rocks.Count, seed, x, y, cloud, fine, depth); // TextureAtlas.More.cs
            case >= Rocks.Grouped: return DressedStone(rock - Rocks.Grouped, seed, x, y, cloud, fine, depth); // TextureAtlas.Stone.cs
            default:
            {
                double bubble = Hashing.Unit(seed, px, py, 5) < 0.04 ? -12 : Hashing.Unit(seed, px, py, 6) < 0.05 ? 12 : 0, light = cloud * 7 + fine * 4 + bubble;
                return (62 + light, 60 + light, 62 + light);
            }
        }
    }

    /// <summary>Erdiger Mörtel in der Fuge, nah am Gestein; er liegt tief und wird darum dunkler gezeichnet, als er ist.</summary>
    private static readonly (int R, int G, int B)[] AshlarMortar = [(104, 98, 87), (112, 98, 88), (154, 142, 118), (152, 125, 92), (74, 71, 67), (86, 81, 74),
        (110, 103, 95), (158, 152, 141), (82, 77, 74), (166, 161, 146), (110, 96, 80), (92, 78, 68), (166, 152, 124), (102, 98, 84),
        (100, 89, 76), (86, 92, 84), (84, 88, 70), (114, 70, 52), (98, 93, 87), (72, 67, 57)];

    /// <summary>
    /// Quadermauer: zwei Lagen von 16 Bildpunkten. In der oberen liegt eine Fuge auf der Blockgrenze, in der unteren geht ein Quader über sie hinweg; dieser ist in allen
    /// drei Abwandlungen gleich, die anderen Fugen und Steine wechseln. So stoßen beliebige Abwandlungen nahtlos aneinander, und eine große Mauer zeigt kein Muster.
    /// </summary>
    private static readonly (int Start, int End, int Stone)[][][] AshlarCourses =
    [
        [[(0, 19, 1), (19, 32, 2)], [(24, 40, 0), (8, 24, 3)]],
        [[(0, 32, 4)], [(24, 40, 0), (8, 24, 5)]],
        [[(0, 12, 6), (12, 32, 7)], [(24, 40, 0), (8, 24, 8)]],
    ];

    private static Texel AshlarTexel(int rock, int variant, int px, int py)
    {
        const int courseHeight = 16;
        int seed = 9800 + rock * 40, course = py / courseHeight;
        var stone = _moreX > 0 ? WideAshlar(rock, course, px) : System.Array.Find(AshlarCourses[variant][course], s => px >= s.Start && px < s.End || px + TileSize < s.End);
        int ix = px >= stone.Start ? px - stone.Start : px + SpanX - stone.Start, iy = py - course * courseHeight, w = stone.End - stone.Start - 1, h = courseHeight - 1;
        double grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        int own = seed + 1 + stone.Stone;
        // Die Fuge folgt keiner geraden Linie: hier und da ist die Kante des Steins ein Stück ausgebrochen, an den Ecken weiter
        bool corner = System.Math.Min(ix, w - 1 - ix) + System.Math.Min(iy, h - 1 - iy) < (Hashing.Unit(own, ix * 2 / w, iy * 2 / h, 9) < 0.45 ? 2 : 1);
        bool broken = corner || (iy == h - 1 || iy == 0) && Hashing.Unit(own, ix / 3, iy, 10) < 0.1 || (ix == w - 1 || ix == 0) && Hashing.Unit(own, iy / 3, ix, 11) < 0.1;
        if (iy >= h || ix >= w || broken) // unter dem Stein im Schatten, seitlich etwas heller
        {
            // tief zurückliegend, immer dunkler als der Stein
            double deep = (iy >= h ? 0.56 : broken ? 0.7 : 0.62) + grit * 0.05 + Value(seed + 3, px + 0.5, py + 0.5, 4) * 0.05;
            var joint = AshlarMortar[rock];
            if (joint.G > 150) deep += 0.14; // heller Stein wirft Licht in die Fuge
            return Rgb(joint.R * deep, joint.G * deep, joint.B * deep);
        }

        // jeder Stein anders hell und warm
        double tone = (_moreX > 0 ? WideTone(seed, stone.Stone, course) : Hashing.Unit(seed, stone.Stone, 0, 2) - 0.5) * (rock >= Rocks.Old ? NewRockLook[rock - Rocks.Old].Spread : rock is 2 or 3 ? 50 : rock >= 4 ? 26 : 42), warm = (Hashing.Unit(seed, stone.Stone, 0, 3) - 0.5) * (rock is 1 or 2 or 3 or 10 or 11 or 12 ? 9 : 3);
        var (r, g, b) = DressedRock(rock, own * 13, ix + 0.5, iy + 0.5 + stone.Stone * 5, 0.8);
        double light = tone + (_moreX == 0 ? 0 : rock == 5 ? 5 : rock == 16 ? 4 : rock == 17 ? 5 : 0); // bei diesen dreien fielen im großen Bild viele Steine dunkel aus: wieder so hell wie die Kachel
        int edge = System.Math.Min(System.Math.Min(ix, w - 1 - ix), System.Math.Min(iy, h - 1 - iy));
        double keen = rock >= Rocks.Old ? NewRockLook[rock - Rocks.Old].Keen : rock >= 4 ? 0.7 : rock is 2 or 3 ? 0.85 : 1; // dunkles Gestein: weichere Kanten, sonst sieht es aus wie Blech
        light += (iy == 0 ? 24 : iy == h - 1 ? -26 : ix == 0 ? 11 : ix == w - 1 ? -14 : iy == 1 ? 7 : iy == h - 2 ? -9 : 0) * keen;
        if (edge >= 2)
        {
            // Spiegel: mit dem Spitzeisen aufgeraut, einzelne kurze Hiebe schräg von oben rechts, daneben ein heller Grat
            double Strike(int u, int v) => Hashing.Unit(own, (u + v) / 4, u - v + 64, 4) < 0.16 ? 1 : 0;
            light += (Strike(ix - 1, iy) * 6 - Strike(ix, iy) * 10) * keen;
            light += (Fbm(own + 5, ix + 0.5, iy + 0.5, 8) * 8 + Value(own + 6, ix + 0.5, iy + 0.5, 16) * 7) * keen; // Buckel und Flecken
        }
        double k = 1 + Grain(own * 7, ix, iy) * (rock == 1 ? 0.8 : rock == 0 ? 1.15 : 1) / 130; // jedes Korn ein wenig anders, im Verhältnis, damit auch dunkles Gestein körnig ist
        return Rgb((r + light + warm) * k, (g + light) * k, (b + light - warm) * k);
    }

    /// <summary>Um wie viel der Schliff jedes Gestein dunkler macht (Reihenfolge von <see cref="Masonry.Rocks"/>).</summary>
    private static readonly double[] PolishDeep = [0.9, 0.93, 0.92, 0.92, 0.9, 0.92, 0.92, 0.95, 0.9, 0.95, 0.92, 0.9, 0.93, 0.92, 0.9, 0.9, 0.9, 0.92, 0.92, 0.9, 0.9, 0.93, 0.93];

    /// <summary>
    /// Polierter Stein: eine glatte Platte je Block mit feiner, umlaufender Fase, darin die Zeichnung des Gesteins. Ringsum gleich, damit der Flächenbau sie drehen darf.
    /// </summary>
    private static Texel PolishedTexel(int rock, int variant, int px, int py)
    {
        int seed = 10100 + rock * 50 + variant * 7;
        double x = px + 0.5, y = py + 0.5;
        int edge = System.Math.Min(System.Math.Min(px, TileSize - 1 - px), System.Math.Min(py, TileSize - 1 - py));
        var (r, g, b) = DressedRock(rock, seed, x, y, rock is 2 or 3 ? 1.8 : 1.2);
        double light = Fbm(seed + 11, x, y, 16) * (rock is 2 or 3 or 7 or 9 ? 24 : rock == 5 ? 6 : 9); // sanfte Wolken im geschliffenen Stein
        double worn = Hashing.Unit(seed, (px + py) / 3, (px - py + 64) / 2, 6) < 0.04 ? -4 : 0; // Kratzer vom Gebrauch
        // Adern: leicht geschlängelte Linien quer über die Platte, nach den Enden hin dünner
        double Vein(int s, double width)
        {
            double turn = Hashing.Unit(s, 1, 0, 0) * System.Math.PI, off = (Hashing.Unit(s, 2, 0, 0) - 0.5) * 15;
            double along = (x - 16) * System.Math.Cos(turn) + (y - 16) * System.Math.Sin(turn), across = (y - 16) * System.Math.Cos(turn) - (x - 16) * System.Math.Sin(turn);
            double drift = Value(s + 1, along + 40, 3.5, 8) * 3.2 + Value(s + 2, along + 40, 3.5, 4) * 1.1;
            return System.Math.Max(0, 1 - System.Math.Abs(across - off - drift) / width) * System.Math.Clamp(Value(s + 3, along + 40, 9.5, 8) + 0.65, 0, 1);
        }
        switch (rock)
        {
            case 0: light += Vein(seed + 20, 1.0) * 28 + Vein(seed + 24, 0.8) * 17; break;
            case 2: { double v = Vein(seed + 20, 1.3) + Vein(seed + 24, 1.0) * 0.8; r -= v * 26; g -= v * 34; b -= v * 40; break; } // rostige Linien
            case 4: light += Vein(seed + 20, 0.8) * 7 - 3; break;
            case 5: light += Vein(seed + 20, 0.9) * 20 + Vein(seed + 24, 0.7) * 10 - 3; break;
            case 7: { double v = Vein(seed + 20, 1.7) + Vein(seed + 24, 1.1) * 0.8 + Vein(seed + 28, 0.8) * 0.6; r -= v * 44; g -= v * 42; b -= v * 36; break; } // blaugraue Schlieren
            case Rocks.Count + 7 or Rocks.Count + 8: // roter und grüner Marmor: helle Adern
            {
                double v = System.Math.Min(1, Vein(seed + 20, 1.6) + Vein(seed + 24, 1.0) * 0.8 + Vein(seed + 28, 0.8) * 0.6);
                (r, g, b) = (r + (222 - r) * v * 0.75, g + (210 - g) * v * 0.75, b + (196 - b) * v * 0.75);
                break;
            }
        }
        double keen = rock >= Rocks.Old ? NewRockLook[rock - Rocks.Old].Keen * 0.95 : rock >= 4 ? 0.6 : rock == 1 ? 1.1 : 0.85;
        if (rock == 1 && edge == 0) (r, g, b) = (142, 128, 126); // zwischen den Körnern ginge die Fase sonst verloren
        if (edge == 0) light -= (Hashing.Unit(seed, px / 3, py / 3, 7) < 0.2 ? 28 : 21) * keen;
        else if (edge == 1) light += 9 * keen;
        else light += worn;
        double k = PolishDeep[rock] * (1 + (Hashing.Unit(seed + 17, px, py, 20) - 0.5) * 0.035); // glatt: kaum Korn, dafür dunkler und satter als roh
        double grey = (r + g + b) / 3;
        (r, g, b) = (grey + (r - grey) * 1.25, grey + (g - grey) * 1.25, grey + (b - grey) * 1.25);
        return Rgb((r + light) * k, (g + light) * k, (b + light * 0.96) * k);
    }

    // ---------------- Kalkputz ----------------

    /// <summary>
    /// Farbe von gestrichenem Kalkputz: Erden und Pflanzenfarben in Kalkmilch, matter als dieselbe Farbe auf Leinen. Blass angelegt, weil die Sonne im Spiel die Farben
    /// verstärkt: Rötel, Waid, heller Ocker, grüne Erde, gebrannter Ocker, Caput mortuum, Umbra, Rebschwarz, Asche.
    /// </summary>
    public static (double R, double G, double B) PlasterColor(Dye dye) => dye switch
    {
        Dye.Red => (184, 128, 110),
        Dye.Blue => (122, 135, 149),
        Dye.Yellow => (212, 186, 140),
        Dye.Green => (150, 157, 126),
        Dye.Orange => (202, 150, 112),
        Dye.Purple => (144, 124, 136),
        Dye.Brown => (150, 128, 109),
        Dye.Black => (94, 89, 84),
        Dye.Gray => (164, 159, 149),
        _ => (222, 215, 198),
    };

    /// <summary>
    /// Kalkputz: eine ruhige Wand, mit der Kelle in Bögen aufgezogen, sanft wolkig getrocknet, mit Sandkörnern und seltenen Haarrissen. Der Flächenbau dreht und spiegelt die Kachel je
    /// Block; darum verlaufen die Wolken zum Rand hin, und kein Riss erreicht ihn.
    /// </summary>
    private static Texel PlasterTexel(Dye dye, int px, int py)
    {
        const int seed = 10500;
        double x = px + 0.5, y = py + 0.5;
        var (r, g, b) = PlasterColor(dye);
        double inner = System.Math.Clamp((System.Math.Min(System.Math.Min(x, TileSize - x), System.Math.Min(y, TileSize - y)) - 0.5) / 8, 0, 1);
        double light = Fbm(seed, x, y, 16) * 22 * inner + (Hashing.Unit(seed, px, py, 20) - 0.5) * 11 + Value(seed + 21, x, y, 2) * 5 + Value(seed + 22, x, y, 4) * 5;
        double u = Hashing.Unit(seed, px, py, 21);
        light += u < 0.02 ? -15 : u > 0.98 ? 9 : 0; // Sandkorn: herausgefallen oder im Licht
        // Kellenstriche: je Zelle ein Zug um einen Punkt, an seiner Kante ein feiner Grat
        var pull = Cells(seed + 5, x, y, 16);
        double turn = Hashing.Unit(seed, pull.Id, 0, 6) * System.Math.PI * 2, far = 14 + Hashing.Unit(seed, pull.Id, 0, 7) * 8;
        double dx = x - pull.Cx + System.Math.Cos(turn) * far, dy = y - pull.Cy + System.Math.Sin(turn) * far, ring = System.Math.Sqrt(dx * dx + dy * dy) / 3.3;
        double t = ring - System.Math.Floor(ring), soft = System.Math.Clamp((pull.D2 - pull.D1) / 3, 0, 1);
        light += (t < 0.25 ? 8 : t < 0.5 ? -7 : 0) * soft * System.Math.Clamp(Value(seed + 9, x, y, 8) + 0.4, 0, 1);
        var field = Cells(seed + 31, x + Fbm(seed + 32, x, y, 8) * 3, y + Fbm(seed + 33, x, y, 8) * 3, 16);
        if (inner > 0.4 && field.D2 - field.D1 < 0.6 && x + y < 26) light -= 14; // ein einzelner Haarriss
        double k = 1 + light / 140;
        return Rgb(r * k, g * k, b * k);
    }

    // ---------------- Fachwerk ----------------

    /// <summary>
    /// Balken aus dunkler Eiche, Maserung waagerecht. Fünf Balken von je sechs Bildpunkten (drei Pixel des Modells) übereinander: oben die helle, gebeilte Kante, unten Schatten,
    /// dazwischen Fasern, Trockenrisse und Hiebe des Breitbeils. Am linken und rechten Rand sind alle drei Abwandlungen gleich, damit Balken über Blockgrenzen weiterlaufen.
    /// </summary>
    private static Texel TimberTexel(int variant, int px, int py)
    {
        int beam = System.Math.Min(py / 6, 4), iy = py - beam * 6;
        double light = TimberGrain(px, py, beam, variant);
        light += (iy == 0 ? 13 : iy == 5 ? -15 : iy == 6 || iy == 7 ? -8 : 0) + Grain(10650, px, py) * 0.4;
        return Rgb(114 + light, 90 + light * 0.88, 70 + light * 0.72);
    }

    private static double TimberGrain(int px, int py, int beam, int variant)
    {
        // Abwandlung nur in der Mitte, zum Rand hin die gemeinsame
        double own = System.Math.Clamp(System.Math.Min(px, TileSize - 1 - px) / 5.0, 0, 1);
        double Fibers(int seed)
        {
            // je Zeile ein eigener Verlauf längs der Faser
            double Row(int cell, int salt)
            {
                double f = (double)px / cell;
                int i = (int)System.Math.Floor(f), n = TileSize / cell;
                double t = f - i, a = Hashing.Unit(seed, Wrap(i, n), py, salt), b = Hashing.Unit(seed, Wrap(i + 1, n), py, salt);
                return (a + (b - a) * t * t * (3 - 2 * t)) * 2 - 1;
            }
            return Row(8, 1) * 13 + Row(4, 2) * 10 + Value(seed + 3, px + 0.5, py + 0.5, 8) * 6;
        }
        double light = Fibers(10600) * (1 - own);
        if (own > 0) light += Fibers(10600 + variant * 17) * own;
        // Trockenrisse längs der Faser, mit heller Unterkante
        for (int k = 0; k < 2; k++)
        {
            int start = 5 + (int)(Hashing.Unit(10640 + variant, beam, k, 1) * 12), length = 5 + (int)(Hashing.Unit(10640 + variant, beam, k, 2) * 10);
            int row = beam * 6 + 1 + (int)(Hashing.Unit(10640 + variant, beam, k, 3) * 3), at = px - start;
            if (at < 0 || at >= length || start + length > 28) continue;
            int drift = row + (at > length / 2 && Hashing.Unit(10640 + variant, beam, k, 4) > 0.5 ? 1 : 0);
            if (py == drift) light -= at == 0 || at == length - 1 ? 7 : 14;
            else if (py == drift + 1) light += 5;
        }
        return light;
    }

    /// <summary>Oberseite eines Fachwerks: zwei gebeilte Balken nebeneinander, ruhiger als von der Seite.</summary>
    private static Texel TimberTopTexel(int px, int py)
    {
        int beam = py / 16, iy = py % 16;
        double light = TimberGrain(px, py, beam + 1, 0) * 0.9 + (iy == 0 ? 10 : iy == 15 ? -30 : iy == 14 ? -8 : 0) + (beam == 0 ? 2 : -3);
        return Rgb(118 + light, 93 + light * 0.88, 72 + light * 0.72);
    }

    /// <summary>Holznagel von vorn: helles Stirnholz.</summary>
    private static Texel TimberPegTexel(int px, int py)
    {
        double light = (Hashing.Unit(10690, px / 2, py / 2, 1) - 0.5) * 14;
        return Rgb(150 + light, 124 + light, 96 + light * 0.8);
    }

    /// <summary>Lehm im Gefach: warm und stumpf, mit gehäckseltem Stroh, glattgestrichen, kaum Risse.</summary>
    private static readonly Loam PanelLoam = new((192, 163, 128), Straw: 0.3, Cracks: 0.45, Grit: 0.75);
}
