using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln des Pakets Epochs (<see cref="EpochTiles"/>): 32 × 32, nahtlos, von vornherein in ihren endgültigen Farben.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> EpochIcons = new();

    private static Texel? EpochTexel(int tile, int x, int y)
    {
        if (!EpochTiles.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileEpoch0;
        return k < EpochTiles.Surfaces ? EpochSurface(k, x, y) : EpochIcons.GetOrAdd(k - EpochTiles.Surfaces, n => DrawEpochIcon(EpochTiles.Icons[n]))[y * TileSize + x];
    }

    /// <summary>Für das 16er-Raster: bei den Symbolen deckend, sobald einer der vier feinen Punkte deckt.</summary>
    private static Texel? EpochCoarse(int tile, int x, int y)
    {
        if (!EpochTiles.IsTile(tile)) return null;
        foreach (var (dx, dy) in new[] { (1, 1), (0, 0), (1, 0), (0, 1) })
            if (EpochTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    /// <summary>Werkzeuge fast von der Seite, Blöcke und alles andere schräg von oben.</summary>
    private static Texel[] DrawEpochIcon(ushort item) =>
        EpochIds.IsPowered(item) ? DrawRayIcon(Models.Tool(item)!, (-0.22f, 0.3f, 0.93f), 0.95f)
        : item == EpochIds.RubberRoller || item == EpochIds.RubberBelt ? DrawEpochBelt(item)
        : EpochIds.Is(item) ? DrawRayIcon(Models.Block(item)!, (0.5f, 0.55f, 0.67f), 0.95f)
        : DrawRayIcon(Models.ItemForm(item)!, Items.ArmorParts.IsPart(item) ? (0.42f, 0.3f, 0.86f) : (0.35f, 0.6f, 0.72f), 0.95f);

    /// <summary>Die Rolle mit ihren Scheiben; deren Kachel ist um eine halbe Breite verschoben gemalt, weil ihre Mitte im Spiel am Kachelrand liegt.</summary>
    private static Texel[] DrawEpochBelt(ushort item) => DrawRayIcon(Models.BandIconShape(item), (0.45f, 0.52f, 0.73f), 0.95f);

    // ---------------- Stoffe ----------------

    private static double Speck(int seed, int x, int y, double size) => (Hashing.Unit(seed, x, y, 1) - 0.5) * size;

    private static Texel Tone(double r, double g, double b, double k) => Rgb(r * k, g * k, b * k);

    /// <summary>Grobes Gewebe in Leinwandbindung: Kette und Schuss liegen abwechselnd oben.</summary>
    private static double Woven2(int x, int y, int thread, double depth)
    {
        int cx = x / thread, cy = y / thread;
        bool warp = ((cx + cy) & 1) == 0;
        int across = warp ? x % thread : y % thread, along = warp ? y % thread : x % thread;
        double round = 1 - System.Math.Abs(across - (thread - 1) / 2.0) / thread; // der Faden wölbt sich
        return 1 - depth + depth * round * (along == thread - 1 ? 0.75 : 1) + (warp ? depth * 0.12 : 0);
    }

    private static Texel Brush(int seed, int along, int across, double r, double g, double b, double depth)
    {
        double v = (Hashing.Unit(seed, along / 9, across, 1) - 0.5) * depth + (Hashing.Unit(seed, along / 3, across, 2) - 0.5) * depth * 0.6;
        return Rgb(r + v, g + v, b + v);
    }

    private static Texel EpochSurface(int k, int x, int y)
    {
        int seed = 9100 + k * 13;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        switch (k)
        {
            case EpochTiles.Rubber: // mattes Schwarz mit einem Hauch Talkum
                return Tone(46, 46, 49, 1 + n * 0.09 + soft * 0.06 + (Hashing.Unit(seed, x, y, 5) > 0.985 ? 0.35 : 0));
            case EpochTiles.RawRubber: // Milchsaft, geronnen und am Rauch gebräunt
            {
                double fold = System.Math.Sin((x + wide * 5) * 0.39) * 0.05;
                return Tone(196, 158, 98, 1 + n * 0.05 + soft * 0.09 + fold);
            }
            case EpochTiles.RubberMix: // Krümel: Ruß, gelbe Schwefelpünktchen
                return Hashing.Unit(seed, x, y, 5) > 0.955 ? Rgb(172, 158, 62) : Tone(74, 66, 58, 1 + n * 0.28 + soft * 0.16);

            case EpochTiles.Belt: return RubberBelt(y, x, false);
            case EpochTiles.BeltX: return RubberBelt(x, y, false);
            case EpochTiles.BeltSlope: return RubberBelt(y, x, true);
            case EpochTiles.BeltSlopeX: return RubberBelt(x, y, true);
            case EpochTiles.BeltEdge: // Schnittkante: zwei Gewebelagen zwischen dem Gummi
                return Tone(44, 45, 49, 1 + Speck(seed, x / 2, y, 0.10) + soft * 0.07);
            case EpochTiles.BeltCleat: // Mitnehmer aus hellerem, zähem Gummi, damit man sie laufen sieht
            {
                double v = 1 + (Hashing.Unit(seed, x, 0, 1) - 0.5) * 0.06;
                return x is <= 3 or >= 28 ? Tone(66, 68, 74, v) : Tone(108, 111, 118, v);
            }
            case EpochTiles.BeltHub: return RubberHub((x + 16) % 32, (y + 16) % 32);
            case EpochTiles.BeltInner: // Gewebeseite des Gurts
                return Tone(96, 94, 88, 0.72 * Woven2(x, y, 4, 0.22) + n * 0.05);
            case EpochTiles.BeltWrap:
                return y is 31 or 0 or 1 ? Tone(168, 174, 182, 1 + n * 0.05) : Tone(116, 122, 130, 1 + n * 0.06);

            case EpochTiles.Grit: return EpochGrains(seed, x, y, (122, 58, 48), (176, 104, 84), (70, 32, 30));
            case EpochTiles.DiamondDust: return EpochGrains(seed, x, y, (188, 202, 212), (240, 248, 252), (134, 152, 168));
            case EpochTiles.Flux: return EpochGrains(seed, x, y, (196, 182, 214), (228, 220, 238), (148, 124, 176));
            case EpochTiles.Abrasive: // gebundenes Korn mit durchscheinendem Glasgewebe
            {
                var g = EpochGrains(seed, x, y, (74, 52, 48), (128, 88, 76), (44, 32, 32));
                return x % 8 == 3 || y % 8 == 3 ? Rgb(g.R * 0.9 + 14, g.G * 0.9 + 14, g.B * 0.9 + 12) : g;
            }
            case EpochTiles.DiamondRim: return EpochGrains(seed, x, y, (150, 156, 150), (226, 238, 236), (100, 106, 104));
            case EpochTiles.Disc: return Brush(seed, x, y, 158, 162, 168, 18);
            case EpochTiles.Graphite: // fettig glänzend, waagerechte Drehspuren
                return Tone(66, 68, 74, 1 + (Hashing.Unit(seed, x / 7, y, 1) - 0.5) * 0.16 + soft * 0.08 + n * 0.05);
            case EpochTiles.RawGraphite: return Tone(104, 98, 94, 1 + n * 0.08 + soft * 0.1);
            case EpochTiles.Manganese: // Manganstahl: bläulich mit Walzhaut
                return Tone(112, 118, 130, 1 + (Hashing.Unit(seed, x / 6, y, 1) - 0.5) * 0.09 + wide * 0.09 + n * 0.04);
            case EpochTiles.Melt: // erstarrter Guss, von Rissen durchzogen, darunter noch rot
                return soft > 0.42 ? Rgb(216, 118 + n * 20, 52) : Tone(118, 104, 104, 1 + n * 0.12 + soft * 0.16);
            case EpochTiles.Ceramic: return Tone(226, 225, 218, 1 + n * 0.02 + soft * 0.025);
            case EpochTiles.RawCeramic: return Tone(204, 184, 170, 1 + n * 0.05 + soft * 0.05);
            case EpochTiles.WelderGlass: // tiefgrün, mit einem Lichtreflex schräg darüber
            {
                int d = (x + y) % 32;
                return Tone(28, 70, 46, (d is >= 9 and <= 12 ? 1.75 : d is 15 or 16 ? 1.35 : 1) + n * 0.03);
            }
            case EpochTiles.Aramid: return Tone(206, 178, 98, Woven2(x, y, 4, 0.3) + n * 0.03);
            case EpochTiles.Membrane: // Funktionsstoff mit Karofaden gegen Reißen
                return Tone(92, 128, 138, (x % 8 == 0 || y % 8 == 0 ? 1.14 : 0.98) + n * 0.03 + soft * 0.03);
            case EpochTiles.Battery: // Akkugehäuse: dunkler Kunststoff mit feiner Narbung
                return Tone(52, 55, 61, 1 + n * 0.12 + ((x + y) % 4 == 0 ? 0.05 : 0));
            case EpochTiles.Contact: return Brush(seed, x, y, 214, 178, 92, 16);

            case EpochTiles.Shell: // Gehäuse der Akkugeräte: Petrol, fein genarbt
                return Tone(24, 124, 126, 1 + n * 0.055 + soft * 0.03);
            case EpochTiles.Grip: // Griffgummi mit Noppen
                return Tone(44, 46, 50, x % 4 < 2 && y % 4 < 2 ? 1.28 : 0.94 + n * 0.05);
            case EpochTiles.Chrome: return Brush(seed, x, y, 186, 190, 196, 14);
            case EpochTiles.Accent: return Tone(238, 132, 34, 1 + n * 0.04 + soft * 0.03);
            case EpochTiles.Led: return Tone(120, 236, 120, 1 + n * 0.03);
            case EpochTiles.Vent: return y % 4 < 2 ? Tone(22, 24, 27, 1 + n * 0.08) : Tone(58, 62, 68, 1 + n * 0.06);

            case EpochTiles.Hob or EpochTiles.HobOn: return HobGlass(k == EpochTiles.HobOn, x, y);
            case EpochTiles.Panel or EpochTiles.PanelOn: return HobPanel(k == EpochTiles.PanelOn, x, y);
            case EpochTiles.Brushed: return Brush(seed, x, y, 176, 180, 184, 13);
            case EpochTiles.OvenGlass: // Backfenster: dunkles Glas, Rost dahinter
            {
                int d = (x * 2 + y) % 64;
                return Tone(34, 36, 42, (y % 8 == 5 ? 1.7 : 1) * (d is >= 20 and <= 25 ? 1.5 : 1) + n * 0.03);
            }

            case EpochTiles.FieldPaint: // Feldgrauer Mattlack, an wenigen Stellen bis aufs Blech abgestoßen
                return Hashing.Unit(seed, x, y, 5) > 0.988 ? Rgb(134, 138, 140) : Tone(96, 104, 86, 1 + n * 0.05 + soft * 0.07 + wide * 0.04);
            case EpochTiles.FieldCloth: return Tone(118, 116, 92, Woven2(x, y, 2, 0.14) + soft * 0.05);
            case EpochTiles.Webbing: // Gurtband
                return Tone(122, 104, 74, (y % 4 == 3 ? 0.8 : 1) * (x % 2 == 0 ? 1.04 : 0.96) + n * 0.04);
            case EpochTiles.Split: // Spaltleder der Schweißer: rau, rötlich braun, mit Brandflecken
            {
                double burn = Hashing.Unit(seed, x / 2, y / 2, 6) > 0.985 ? 0.55 : 1;
                return Tone(152, 96, 58, (1 + n * 0.12 + soft * 0.12 + wide * 0.06) * burn);
            }
            case EpochTiles.SplitEdge: // Einfassung mit gelber Kevlarnaht
                return y % 8 is 3 or 4 && x % 4 < 3 ? Tone(224, 188, 84, 1 + n * 0.05) : Tone(98, 60, 40, 1 + n * 0.1);
            case EpochTiles.Mask: // Schweißschild aus schwarzer Presspappe
                return Tone(40, 42, 48, 1 + n * 0.07 + soft * 0.1);
            case EpochTiles.Polymer: return Tone(78, 82, 80, 1 + n * 0.06 + soft * 0.03);
            case EpochTiles.Cordura: return Tone(112, 108, 88, Woven2(x, y, 2, 0.2) + n * 0.03);
            case EpochTiles.CorduraDark: return Tone(58, 60, 58, Woven2(x, y, 2, 0.24) + n * 0.03);
            case EpochTiles.Velcro: return Tone(40, 42, 42, 1 + Speck(seed, x, y, 0.42));
            case EpochTiles.Rivet: return Tone(150, 150, 142, 1 + n * 0.06);
            case EpochTiles.ClearVisor: // Panzerglas, leicht grünlich
            {
                int d = (x + y) % 32;
                return Tone(134, 166, 160, (d is >= 6 and <= 9 or 13 ? 1.3 : 1) + n * 0.02);
            }
            case >= EpochTiles.Fabric and < EpochTiles.FabricEnd: // Stoffe der modernen Kleidung
            {
                var (weave, rgb) = Wardrobe.Fabrics[k - EpochTiles.Fabric + (int)Fab.Denim];
                return Woven(weave, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255, x, y, k);
            }
            default: return Rgb(255, 0, 255);
        }
    }

    /// <summary>Schüttgut: jedes Korn zwei Punkte groß, mit heller und dunkler Seite.</summary>
    private static Texel EpochGrains(int seed, int x, int y, (double R, double G, double B) c, (double R, double G, double B) light, (double R, double G, double B) dark)
    {
        int row = y / 2, cx = (x + row % 2) % 32 / 2;
        double u = Hashing.Unit(seed, cx, row, 3);
        var g = u < 0.2 ? dark : u > 0.8 ? light : c;
        double k = (y % 2 == 0 ? 1.06 : 0.92) + Speck(seed, x, y, 0.08);
        return Tone(g.R, g.G, g.B, k);
    }

    /// <summary>
    /// Oberseite des Gummigurts: glatter schwarzer Gummi, an beiden Seiten eine gelbe Laufkante und die hochgezogene Lippe; auf der Schräge ein
    /// Fischgrätprofil. Längs der Bahn ändert sich kaum etwas, denn es läuft der Riemen und nicht die Kachel.
    /// </summary>
    private static Texel RubberBelt(int along, int across, bool grip)
    {
        int edge = across < 16 ? across - 2 : 29 - across;
        double n = Speck(9402, along, across, 0.07) + Value(9403, along + 0.5, across + 0.5, 16) * 0.05;
        if (edge < 0) return Rgb(20, 20, 22);
        if (edge == 0) return Tone(78, 80, 86, 1 + n);
        if (edge == 1) return Tone(38, 39, 42, 1 + n);
        if (edge is 2 or 3) return Tone(214, 164, 44, 1 + n * 0.8);
        double k = 1 + n + (Hashing.Unit(9404, across, 0, 2) > 0.8 ? 0.14 : 0);
        if (grip)
        {
            int herring = (along + System.Math.Abs(across * 2 - 31) / 2) % 8;
            k += herring is 0 or 1 ? 0.42 : herring == 2 ? -0.2 : 0;
        }
        return Tone(50, 51, 55, k);
    }

    /// <summary>Scheibe der Stahlrolle: blank gedreht, vier Bohrungen, Kugellager in der Mitte (Spalten 12–19, Zeilen 7–25 sind zu sehen).</summary>
    private static Texel RubberHub(int x, int y)
    {
        double n = Speck(9410, x, y, 0.05);
        int col = x - 12;
        if (col is < 0 or > 7 || y is < 7 or > 25) return Tone(74, 80, 88, 1 + n);
        if (y is <= 8 or >= 24) return Tone(178, 184, 192, 1 + n);
        if (y is >= 14 and <= 18 && col is >= 2 and <= 5) return y == 16 && col is 3 or 4 ? Rgb(40, 42, 46) : Tone(204, 168, 86, 1 + n);
        if (y is >= 10 and <= 11 or >= 21 and <= 22 && col is >= 3 and <= 4) return Tone(52, 56, 62, 1 + n);
        return Tone(128, 136, 146, 1 + n);
    }

    /// <summary>
    /// Kochfeld: schwarzes Glas, ein Punkt je halbes Pixel des Blocks. Vier aufgedruckte Felder aus gestrichelten Ringen mit Kreuz; eingeschaltet leuchten die
    /// Ringe rot, das Glas selbst bleibt kalt.
    /// </summary>
    private static Texel HobGlass(bool on, int x, int y)
    {
        double n = Speck(9420, x, y, 0.05);
        if (on) return Tone(244, 78, 44, 1 + n * 2); // leuchtende Linien der Kochfelder
        int d = (x + 2 * y) % 64;
        double shine = d is >= 14 and <= 19 ? 1.5 : d is 23 or 24 ? 1.25 : 1;
        return Tone(27, 28, 33, shine + n);
    }

    /// <summary>Bedienleiste: berührbare Zeichen auf schwarzem Glas, dazwischen die Anzeige.</summary>
    private static Texel HobPanel(bool on, int x, int y)
    {
        double n = Speck(9430, x, y, 0.04);
        int row = y % 8, spot = x % 8;
        if (row is 0 or 7) return Tone(120, 124, 130, 1 + n);
        bool mark = x is < 11 or > 20 && spot is >= 3 and <= 5 && row is >= 3 and <= 5 && (spot == 4 || row == 4);
        bool digit = x is >= 12 and <= 19 && row is >= 2 and <= 5 && (row is 2 or 5 || spot is 4 or 7 or 3 or 0);
        if (digit) return on ? Rgb(250, 92, 56) : Rgb(58, 34, 34);
        if (mark) return on ? Rgb(226, 232, 238) : Rgb(138, 144, 152);
        return Tone(24, 25, 29, 1 + n);
    }
}
