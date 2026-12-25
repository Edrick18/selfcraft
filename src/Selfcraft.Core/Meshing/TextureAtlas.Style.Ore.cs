using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton: Gestein, Erze und Boden (Regeln in TextureAtlas.Style.cs). Jedes Erz hat neben der Farbe eine eigene Gestalt, damit man es auch bei
/// schwachem Licht erkennt: Kupferkies als verästelte, messinggelbe Brocken mit grünen Rändern, Zinnstein als dunkle Kristalle in hellen Quarzgängen,
/// Hämatit als rostrote Nester mit dunklem Kern, Salpeter als weiße Kruste, Phosphorit als runde Knollen, Kohle als kantige, glänzende Brocken. Die
/// übrigen Erze zeichnet TextureAtlas.Minerals.cs.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? OreStyle(int tile, int x, int y)
    {
        switch (tile)
        {
            case BlockRegistry.TileBedrock: return Bedrock(x + 0.5, y + 0.5);
            case BlockRegistry.TileLimestone: return Limestone(x + 0.5, y + 0.5);
            case >= BlockRegistry.TileOre0 and < BlockRegistry.TileOre0 + 5: return OreRock(tile - BlockRegistry.TileOre0, OreGrade.Medium, x, y);
            case >= BlockRegistry.TileGradedOre0 and < BlockRegistry.TileGradedOre0 + 9:
            {
                int i = tile - BlockRegistry.TileGradedOre0;
                return OreRock(i / 3, (i % 3) switch { 0 => OreGrade.Poor, 1 => OreGrade.Rich, _ => OreGrade.Bountiful }, x, y);
            }
            case BlockRegistry.TileCoalOre: return OreRock(5, OreGrade.Medium, x, y);
            case BlockRegistry.TileBogIron: return BogIron(x, y);
            case BlockRegistry.TileFarmland: return Tilled(tile, x, y, SoilColor(Soil.DefaultTier), Soil.DefaultTier);
            case >= BlockRegistry.TileSoil0 and < BlockRegistry.TileSoil0 + 12 when (tile - BlockRegistry.TileSoil0) % 3 == 2:
            {
                int k = (tile - BlockRegistry.TileSoil0) / 3, tier = k < 2 ? k : k + 1;
                return Tilled(tile, x, y, SoilColor(tier), tier);
            }
            case BlockRegistry.TileCharcoalPile: return CharcoalHeap(x, y);
            case BlockRegistry.TileFireClayFace: return ClayHi(8590, x + 0.5, y + 0.5, (186, 173, 147));
            case BlockRegistry.TileLooseStones: return StoneHi(8595, x + 0.5, y + 0.5);
            case BlockRegistry.TileLooseCopper: return OreTexel(0, 3, x, y);
            case BlockRegistry.TileLooseTin: return OreTexel(1, 3, x, y);
            case BlockRegistry.TileLooseIron: return OreTexel(2, 3, x, y);
            case BlockRegistry.TileLooseSticks: return SticksOnLitter(x, y);
            default: return CropTiles.Value.Contains(tile) ? CropHi(tile, x, y) : null;
        }
    }

    /// <summary>Platz des Schiefers unter den verwitterten Gesteinen (<see cref="BlockRegistry.StainedRockTiles"/>).</summary>
    private const int SlateStain = 3;

    /// <summary>Wie der Flächenbau Gestein und Erze wendet (siehe <see cref="Orientation"/>); null für alles andere.</summary>
    private static int? RockTurns(int tile) => tile switch
    {
        BlockRegistry.TileSlate or BlockRegistry.TileStain0 + SlateStain or BlockRegistry.TileWeathered0 + SlateStain => 1, // liegende Schuppen; gedreht sähe die Wand geflochten aus
        BlockRegistry.TileStone or BlockRegistry.TileGranite or BlockRegistry.TileSandstone or BlockRegistry.TileBasalt or BlockRegistry.TileGravel or BlockRegistry.TileClay or BlockRegistry.TileRedClay
            or >= BlockRegistry.TileStain0 and < BlockRegistry.TileStain0 + 6 or >= BlockRegistry.TileWeathered0 and < BlockRegistry.TileWeathered0 + 6
            or BlockRegistry.TileBedrock or BlockRegistry.TileLimestone or BlockRegistry.TileCoalOre or BlockRegistry.TileBogIron or >= BlockRegistry.TileOre0 and < BlockRegistry.TileOre0 + 5
            or >= BlockRegistry.TileGradedOre0 and < BlockRegistry.TileGradedOre0 + 9 or BlockRegistry.TileFlintVein => 5,
        _ when Glazing.IsVeinTile(tile) || Minerals.IsOreTile(tile) => 5,
        _ => null,
    };

    // ---------------- Gestein ----------------

    /// <summary>Grundfels: fast schwarz, in Platten zerbrochen, die Bruchkanten fangen ein wenig Licht.</summary>
    private static Texel Bedrock(double x, double y)
    {
        const int seed = 8510;
        double wx = x + Fbm(seed + 1, x, y, 16) * 5, wy = y + Fbm(seed + 2, x, y, 16) * 5;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double h(double a, double b) => Fbm(seed + 4, a, b, 16) * 0.6 + Fbm(seed + 5, a, b, 4) * 0.4;
        double light = Relief(h, x, y) * 30 + h(x, y) * 7 + (Hashing.Unit(seed, id, 0, 1) - 0.5) * 15 + System.Math.Clamp((cx - wx + (cy - wy)) * 1.3, -8, 9)
            + (Hashing.Unit(seed, (int)x, (int)y, 2) - 0.5) * 6;
        if (d2 - d1 < 0.6) light -= 15;
        else if (d2 - d1 < 1.5 && cx - wx + (cy - wy) > 0) light += 7;
        return Rgb(57 + light, 55 + light, 56 + light * 1.02);
    }

    /// <summary>
    /// Raue Bruchfläche im Licht von oben links, etwa −1..1: Buckel von vier und zwei Bildpunkten. Größere Formen bleiben schwach, weil man auf einer
    /// Felswand sonst jeden Block einzeln sähe.
    /// </summary>
    private static double Rough(int seed, double x, double y) =>
        Relief((a, b) => Value(seed, a, b, 4) * 0.6 + Value(seed + 1, a, b, 2) * 0.5, x, y) * 0.8 + Relief((a, b) => Value(seed + 2, a, b, 8), x, y) * 0.5;

    /// <summary>Einsprengling in einem Teil der 4er-Zellen: Kennzahl der Zelle (0..1) und wie weit der Punkt darin liegt (über 0: drin).</summary>
    private static (double Pick, double Depth) Fleck(int seed, double x, double y, double small, double large)
    {
        var (d1, _, id, _, _) = Cells(seed, x + Value(seed + 1, x, y, 2) * 0.6, y + Value(seed + 2, x, y, 2) * 0.6, 4);
        return (Hashing.Unit(seed, id, 0, 3), small + (large - small) * Hashing.Unit(seed, id, 1, 3) - d1);
    }

    /// <summary>Riss: −1 im Spalt, etwas über 0 an der beleuchteten Kante daneben, sonst 0; nur dort offen, wo ein Rauschen über <paramref name="closed"/> liegt.</summary>
    private static double Fissure(int seed, double x, double y, double closed)
    {
        if (Value(seed + 3, x, y, 8) < closed) return 0;
        double wx = x + Fbm(seed + 1, x, y, 8) * 5, wy = y + Fbm(seed + 2, x, y, 8) * 5;
        var (d1, d2, _, cx, cy) = Cells(seed, wx, wy, 16);
        return d2 - d1 < 0.8 ? -1 : d2 - d1 < 2 && cx - wx + (cy - wy) > 0 ? 0.35 : 0;
    }

    /// <summary>Stein: in schräge Flächen gebrochen, grau in grau gesprenkelt.</summary>
    private static Texel StoneHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 1, x, y, 8) * 3, wy = y + Fbm(seed + 2, x, y, 8) * 3;
        var (d1, d2, id, cx, cy) = Cells(seed + 60, wx, wy, 8);
        double turn = Hashing.Unit(seed, id, 0, 61) * System.Math.Tau, light = ((wx - cx) * System.Math.Cos(turn) + (wy - cy) * System.Math.Sin(turn)) * 2.4;
        if (d2 - d1 < 0.6) light -= 7;
        var (pick, depth) = Fleck(seed + 70, x, y, 0.5, 1.7);
        if (depth > 0) light += pick < 0.24 ? -25 : pick > 0.78 ? 20 : 0;
        light += Rough(seed, x, y) * 35 + Fissure(seed + 80, x, y, 0.15) * 36 + Value(seed + 50, x, y, 16) * 5 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 12;
        return Tone((122, 122, 126), light);
    }

    /// <summary>Granit: ein Gemenge aus Kristallen, rosa Feldspat, grauer Quarz, weißer Plagioklas und dunkle Nester aus Glimmer.</summary>
    private static Texel GraniteHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 1, x, y, 4) * 2.4, wy = y + Fbm(seed + 2, x, y, 4) * 2.4;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double k = Hashing.Unit(seed, id, 0, 3), light = Rough(seed + 5, x, y) * 27 + System.Math.Clamp((cx - wx + (cy - wy)) * 2.5, -7, 8) + Value(seed + 9, x, y, 16) * 5
            + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 15 + Fissure(seed + 60, x, y, 0.3) * 34;
        if (d2 - d1 < 0.4) light -= 6;
        // Glimmer: schwarze Schuppen, in Nestern dichter
        double mica = Value(seed + 31, x + y, y - x, 4) * 0.55 + Value(seed + 32, x, y, 4) * 0.4 + Value(seed + 12, x, y, 8) * 0.08;
        if (mica > 0.36) return Rgb(100 + light * 0.7, 93 + light * 0.7, 93 + light * 0.7);
        return k < 0.34 ? Rgb(166 + light, 146 + light, 138 + light) : k < 0.6 ? Rgb(148 + light, 142 + light, 141 + light)
            : k < 0.72 ? Rgb(178 + light, 167 + light, 160 + light) : Rgb(148 + light, 133 + light, 129 + light);
    }

    /// <summary>
    /// Sandstein: weich gewellte Lagen mit feiner Schrägschichtung, sandiges Korn, ausgewaschene Löcher und einzelne rostige Schlieren.
    /// </summary>
    private static Texel SandstoneHi(int seed, double x, double y)
    {
        double layer = (y + Fbm(seed, x, y, 16) * 3.2) / 4;
        int li = (int)System.Math.Floor(layer);
        double f = layer - li, light = (Hashing.Unit(seed, Wrap(li, 8), 0, 71) - 0.5) * 20;
        if (f < 0.14 && Value(seed + 30, x, y, 8) > -0.2) light -= 15; // Fuge zwischen zwei Lagen, nur stellenweise
        light += System.Math.Sin((x + y * 2 + Fbm(seed + 8, x, y, 8) * 5) * System.Math.Tau / 4) * 4;
        var (pick, depth) = Fleck(seed + 40, x, y, 0.4, 1.9);
        if (depth > 0) light += pick < 0.24 ? -42 : pick > 0.84 ? 18 : 0;
        double rust = System.Math.Clamp((Fbm(seed + 21, x, y, 8) - 0.18) * 2.4, 0, 1);
        light += Rough(seed + 4, x, y) * 38 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 34 + Fissure(seed + 60, x, y, 0.4) * 30;
        return Rgb(203 + light - rust * 14, 175 + light - rust * 21, 128 + light - rust * 22);
    }

    /// <summary>Schiefer: lauter dünne, gegeneinander versetzte Schuppen, oben mit heller Lippe, unten im Schatten.</summary>
    private static Texel SlateHi(int seed, double x, double y)
    {
        // liegende Zellen, viermal so breit wie hoch
        double wx = x + Fbm(seed + 1, x, y, 8) * 2, wy = (y + Fbm(seed + 2, x, y, 16) * 2.4) * 4;
        var (d1, d2, id, _, cy) = Cells(seed, wx, wy, 16);
        double own = Hashing.Unit(seed, id, (int)System.Math.Floor(wy / 32) & 3, 70), light = (own - 0.5) * 17 + System.Math.Clamp((cy - wy) * 1.3, -11, 11);
        if (d2 - d1 < 1.6) light -= 12;
        light += Rough(seed + 5, x, y) * 15 + Value(seed + 7, x, y, 16) * 5 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 9 + Fissure(seed + 60, x, y, 0.35) * 20;
        if (own > 0.8 && Hashing.Unit(seed, (int)x, (int)y, 8) < 0.12) light += 22; // Glimmer auf den Spaltflächen
        return Tone((79, 84, 92), light);
    }

    /// <summary>Basalt: dicht und dunkel, voller Gasblasen, mit einzelnen hellen Feldspatnadeln; Säulenfugen nur stellenweise.</summary>
    private static Texel BasaltHi(int seed, double x, double y)
    {
        double light = Rough(seed + 3, x, y) * 13 + Value(seed + 5, x, y, 8) * 4 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 7 + Fissure(seed + 60, x, y, -0.1) * 18;
        var (d1, _, id, cx, cy) = Cells(seed + 20, x, y, 4);
        double pick = Hashing.Unit(seed, id, 0, 3), size = 0.6 + Hashing.Unit(seed, id, 1, 3) * 1.1;
        if (pick < 0.36) light += d1 < size ? -17 : d1 < size + 1 && x - cx + (y - cy) > 0.6 ? 13 : 0; // Blase mit heller Unterkante
        else if (pick > 0.86 && System.Math.Abs((x - cx) * 0.8 + (y - cy) * (pick > 0.93 ? 0.6 : -0.6)) < 0.5 && d1 < 1.6) light += 26;
        return Tone((55, 55, 59), light);
    }

    /// <summary>Kalkstein: warmes Hellgrau, mit Poren, versteinerten Schalen, hellen Kalkspatfäden und Rissen; keine Schichtstreifen.</summary>
    private static Texel Limestone(double x, double y)
    {
        const int seed = 8530;
        double light = Rough(seed, x, y) * 48 + Value(seed + 7, x, y, 16) * 6 + Value(seed + 5, x, y, 8) * 12 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 24
            + Fissure(seed + 60, x, y, 0.25) * 36;
        double warm = Value(seed + 8, x, y, 16) * 0.6 + Value(seed + 9, x, y, 8) * 0.4;
        double spar = System.Math.Abs(Value(seed + 11, x, y, 16) + Value(seed + 12, x, y, 8) * 0.4);
        if (spar < 0.04 && Value(seed + 13, x, y, 8) > 0) light += 18;
        // Schalen: kurze helle Bögen mit Schatten innen
        var (d1, _, id, cx, cy) = Cells(seed + 30, x, y, 8);
        if (Hashing.Unit(seed, id, 0, 5) < 0.4)
        {
            double r = 1.3 + Hashing.Unit(seed, id, 1, 5) * 1.2, turn = Hashing.Unit(seed, id, 2, 5) * System.Math.Tau;
            if ((x - cx) * System.Math.Cos(turn) + (y - cy) * System.Math.Sin(turn) > -0.4) light += System.Math.Abs(d1 - r) < 0.5 ? 20 : d1 < r ? -16 : 0;
        }
        var (pick, depth) = Fleck(seed + 40, x, y, 0.4, 1.1);
        if (depth > 0) light += pick < 0.4 ? -24 : pick > 0.84 ? 14 : 0; // Poren
        return Rgb(184 + light + warm * 5, 177 + light + warm * 2, 160 + light - warm * 5);
    }

    /// <summary>
    /// Das Gestein in einer Erzkachel, Bildpunkt für Bildpunkt wie im Steinblock daneben. Der gemeinsame Ton dunkelt Erzkacheln etwas ab, die Landschaft
    /// nicht; das wird hier vorweg ausgeglichen, sonst zeichnete sich jeder Erzblock als Kästchen ab.
    /// </summary>
    private static (double R, double G, double B) HostRock(int x, int y)
    {
        var c = Terrain(BlockRegistry.TileStone, 0, x, y)!.Value;
        var toned = Earthy(c);
        double k = (c.R + c.G + c.B) / (double)System.Math.Max(1, toned.R + toned.G + toned.B);
        return (c.R * k, c.G * k, c.B * k);
    }

    // ---------------- Erze ----------------

    /// <summary>Wie viel der Fläche eine Güte mit Erz füllt (arm bis ergiebig).</summary>
    private static readonly double[] OreShare = [0.12, 0.21, 0.32, 0.44];


    /// <summary>Schwellen je Erz und Güte: So viel vom Erzbild liegt darüber, wie <see cref="OreShare"/> und <see cref="PlainShare"/> verlangen.</summary>
    private static readonly System.Lazy<double[][]> OreCuts = new(() => [.. Enumerable.Range(0, OreLooks).Select(kind =>
    {
        if (IsSeam(kind)) return [];
        double[] all = [.. Enumerable.Range(0, TileSize * TileSize).Select(i => OreField(kind, i % TileSize + 0.5, i / TileSize + 0.5)).Order()];
        return (double[])[.. (PlainShare(kind) is { } only ? [only] : OreShare).Select(s => all[(int)((1 - s) * (all.Length - 1))])];
    })]);

    /// <summary>
    /// Das Erzbild: je höher der Wert, desto eher liegt dort Erz. Jedes Erz hat seine Gestalt. Kein Bild ist größer als ein Viertel der Kachel, sonst sähe man
    /// in jedem Block denselben Klecks in der Mitte.
    /// </summary>
    private static double OreField(int kind, double x, double y)
    {
        int seed = OreSeed(kind);
        double rim = System.Math.Max(System.Math.Abs(x - TileSize / 2), System.Math.Abs(y - TileSize / 2)) - 12.5;
        double fine = Value(seed + 1, x, y, 4) * 0.3 + Value(seed + 2, x, y, 2) * 0.14 - (rim > 0 ? rim * rim * 0.006 : 0); // am Rand weniger, dort schnitte der Nachbar das Erz ab
        if (kind > LookCoal) return MineralField(kind, seed, x, y, fine);
        switch (kind)
        {
            case 0: return Value(seed, x, y, 8) * 0.75 + Value(seed + 1, x, y, 4) * 0.2 + fine; // viele kleine, verästelte Brocken
            case 1: return fine * 0.6 - System.Math.Abs(Value(seed, x, y - x, 8) + Value(seed + 3, x, y, 8) * 0.5); // schmale Gänge
            case 2: return Value(seed, x, y, 8) * 0.7 + Value(seed + 8, x + y, y - x, 8) * 0.4 + fine; // rundliche Nester
            case 3: return Value(seed + 7, x + y, y - x, 8) * 0.5 + Value(seed + 3, x, y, 8) * 0.25 + fine * 1.4; // ausgefranste Krusten (x + y und y − x: schräges Raster, läuft nahtlos durch)
            default:
            {
                var (d1, _, id, _, _) = Cells(seed, x + Value(seed + 1, x, y, 4) * 0.8, y + Value(seed + 2, x, y, 4) * 0.8, 8);
                return 1 + Hashing.Unit(seed, id, 0, 1) * 4.4 - d1; // Phosphorit: Knollen
            }
        }
    }

    /// <summary>Wie tief ein Punkt im Erz liegt, in Bildpunkten (0 am Rand, darunter der Abstand davon).</summary>
    private static double OreDepth(int kind, int grade, double x, double y) => (OreField(kind, x, y) - OreCuts.Value[kind][grade]) * (kind == 4 ? 1 : 4.5);

    /// <summary>Erz im grauen Stein, wie der Block in der Hand und im Fach aussieht: <see cref="OreCover"/> auf Stein.</summary>
    private static Texel OreRock(int kind, OreGrade grade, int px, int py)
    {
        var host = HostRock(px, py);
        var (r, g, b, a) = OreCover(kind, grade, px, py);
        return Rgb(host.R + (r - host.R) * a, host.G + (g - host.G) * a, host.B + (b - host.B) * a);
    }

    /// <summary>
    /// Das Erz ohne Gestein, die Deckkraft von 0 bis 1: Es liegt etwas erhaben, das Gestein daneben ist vom Erz verfärbt und unten rechts beschattet. Beides
    /// liegt als halb durchsichtiger Hof auf jedem Untergrund.
    /// </summary>
    private static (double R, double G, double B, double A) OreCover(int kind, OreGrade grade, int px, int py, int variant = 0, bool flat = false)
    {
        int g = PlainShare(kind) is null ? (int)grade : 0;
        bool seam = IsSeam(kind); // Kohle: Abwandlung und Oberseite des Flözes, siehe TextureAtlas.Seams.cs
        double Depth(double a, double b) => seam ? SeamDepth(kind, variant, flat, a, b) : OreDepth(kind, g, a, b);
        double x = px + 0.5, y = py + 0.5, depth = Depth(x, y);
        double rise = System.Math.Clamp(Depth(x + 0.7, y + 0.7) - Depth(x - 0.7, y - 0.7), -1.6, 1.6);
        double near = System.Math.Clamp(1 + depth / 2.2, 0, 1);
        // Zum Rand der Kachel läuft der Hof aus, sonst stünde um jeden Erzblock ein dunkles Kästchen
        if (depth <= 0 && !seam) near *= System.Math.Clamp((TileSize / 2 - System.Math.Max(System.Math.Abs(x - TileSize / 2), System.Math.Abs(y - TileSize / 2))) / 4, 0.1, 1);
        double dim = 1 - near * (rise < 0 ? 0.32 : 0.16);
        double stain = near * (kind == LookChromite ? 0.7 : kind is 3 or LookMagnetite or LookBismuth or LookGalena or LookCerussite or LookSulfur ? 0.55 : seam ? 0.22 : 0.4); // was sonst im hellen Kalk oder im dunklen Basalt unterginge, steht in einem kräftigeren Hof
        (int R, int G, int B) halo = kind switch { 0 => (104, 114, 98), 1 => (152, 148, 140), 2 => (130, 96, 76), 3 => (104, 97, 86), 4 => (122, 112, 96),
            LookCoal => (84, 82, 84), _ => MineralHalo(kind) };
        double a = 1 - (1 - stain) * dim, part = near > 0 ? stain * dim / a : 0.71; // ganz außen derselbe Ton, sonst zögen die kleineren Stufen Schwarz herein
        (double R, double G, double B, double A) hue = (halo.R * part, halo.G * part, halo.B * part, a);
        if (depth <= 0) return hue;
        var ore = seam ? SeamTexel(kind, variant, flat, depth, px, py, rise * 9) : OreTexel(kind, depth, px, py, rise * 9);
        double cover = kind is 3 or LookLimonite or LookSulfur ? System.Math.Clamp(0.4 + depth * 0.45, 0, 1) : 1; // die Krusten laufen dünn aus
        double all = cover + a * (1 - cover), own = cover / all;
        return (hue.R + (ore.R - hue.R) * own, hue.G + (ore.G - hue.G) * own, hue.B + (ore.B - hue.B) * own, all);
    }

    /// <summary>
    /// Das Erz selbst (0 Kupferkies, 1 Zinnstein, 2 Hämatit, 3 Salpeter, 4 Phosphorit, 5 Steinkohle, danach die Gruppe „Erze“) an einer Stelle, die <paramref name="depth"/> tief darin liegt. Die
    /// Farben sind blasser gewählt als das Erz in der Hand: Das Sonnenlicht macht sie im Spiel kräftiger.
    /// </summary>
    private static Texel OreTexel(int kind, double depth, int px, int py, double light = 0)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = OreSeed(kind);
        if (kind > LookCoal) return MineralTexel(kind, seed, depth, px, py, light);
        var (d1, d2, id, cx, cy) = Cells(seed + 40, x + Value(seed + 46, x, y, 4) * 0.6, y + Value(seed + 47, x, y, 4) * 0.6, 4);
        double face = Hashing.Unit(seed, id, 0, 7), grit = Hashing.Unit(seed, px, py, 8) - 0.5, tilt = System.Math.Clamp((cx - x + (cy - y)) * 4, -10, 12);
        light += grit * 14;
        switch (kind)
        {
            case 0:
                // Kupferkies: messinggelb, stellenweise kupfrig angelaufen, am Rand und in Nestern grün verwittert, einzelne blanke Stellen
                if (Value(seed + 44, x, y, 4) * 0.7 + Value(seed + 45, x, y, 2) * 0.3 + (depth < 0.6 ? 0.2 : 0) > 0.36) return Rgb(70 + light, 102 + light + face * 10, 84 + light + face * 4);
                if (face > 0.8 && d1 < 0.9) return Rgb(220 + light, 194 + light, 134 + light);
                light += (face - 0.5) * 26 + tilt;
                if (Value(seed + 43, x, y, 8) > 0.4) return Rgb(172 + light, 126 + light * 0.9, 84 + light * 0.8);
                return Rgb(178 + light, 142 + light * 0.95, 76 + light * 0.75);
            case 1:
                // Zinnstein: dunkle, kantige Kristalle mit fettigem Glanz, dazwischen milchiger Gangquarz. Der Quarz ist hell, sonst übersieht man das Erz bei Fackellicht
                if (face < 0.46 && d2 - d1 > 0.5)
                    return tilt > 5 ? Rgb(162 + light, 138 + light, 112 + light) : Rgb(54 + light * 0.7, 44 + light * 0.7, 40 + light * 0.7);
                light += Value(seed + 45, x, y, 4) * 10;
                return Rgb(204 + light, 200 + light, 190 + light);
            case 2:
            {
                // Roteisenstein: außen ockriger Rost, innen gebändertes Rotbraun, im Kern dunkel und matt glänzend
                if (depth < 0.5) return Rgb(156 + light, 112 + light * 0.9, 78 + light * 0.8);
                light += System.Math.Sin((depth + Value(seed + 44, x, y, 8) * 0.8) * 4) * 6 + (face - 0.5) * 14 + tilt * 0.6;
                if (depth > 1.9 + face) return face > 0.72 && d1 < 1 ? Rgb(134 + light, 126 + light, 126 + light) : Rgb(78 + light, 64 + light, 62 + light);
                return Rgb(140 + light, 74 + light * 0.8, 56 + light * 0.75);
            }
            case 3:
                // Salpeter blüht aus: weiße, faserige Kruste
                light += Value(seed + 44, x, y, 4) * 9 + System.Math.Min(depth, 2) * 5 + (face - 0.5) * 10;
                return Rgb(186 + light, 182 + light, 170 + light);
            case 4:
                // Phosphorit: gerollte Knollen mit dunkler Rinde und blassen Schalen
                if (depth < 0.5) return Rgb(84 + light, 72 + light, 56 + light);
                light += System.Math.Sin(depth * 4) * 7;
                return Rgb(166 + light, 151 + light, 122 + light); // blasser als Kupferkies, sonst verwechselt man die beiden
            default:
                // Steinkohle bricht in glänzende Würfel; der Glanz zeigt sie auch im Dunkeln
                light = light * 0.7 + (face - 0.5) * 18 + tilt;
                if (d2 - d1 < 0.5) light -= 12;
                if (face > 0.62 && tilt is > 2 and < 8) return Rgb(146 + light, 150 + light, 159 + light); // hell genug, um auch in dunklem Schiefer zu blinken
                return Rgb(46 + light, 44 + light, 46 + light);
        }
    }

    /// <summary>Raseneisenerz: rostige, löchrige Knollen in nasser Erde.</summary>
    private static Texel BogIron(int px, int py)
    {
        const int seed = 8950;
        double x = px + 0.5, y = py + 0.5;
        double Depth(double a, double b)
        {
            var (d1, _, id, _, _) = Cells(seed, a, b, 8);
            return 1.8 + Hashing.Unit(seed, id, 0, 1) * 2.8 - d1 + Value(seed + 4, a, b, 4) * 0.9;
        }
        double depth = Depth(x, y);
        if (depth <= 0)
        {
            var soil = SoilHi(seed + 6, x, y, (88, 74, 62), Soil.DefaultTier);
            double near = System.Math.Clamp(1 + depth / 1.4, 0, 1), dim = 1 - near * 0.24;
            return Rgb((soil.Item1 + 14 * near) * dim, soil.Item2 * dim, soil.Item3 * dim);
        }
        double light = System.Math.Clamp(Depth(x + 0.6, y + 0.6) - Depth(x - 0.6, y - 0.6), -1.2, 1.2) * 14 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 14 + Fbm(seed + 7, x, y, 8) * 12;
        if (Hashing.Unit(seed, px, py, 3) < 0.08) return Rgb(62 + light * 0.4, 42 + light * 0.3, 32 + light * 0.3); // Poren
        if (depth < 0.7) return Rgb(82 + light, 60 + light * 0.8, 47 + light * 0.7);
        return Fbm(seed + 8, x, y, 8) > 0.26 ? Rgb(132 + light, 108 + light * 0.9, 80 + light * 0.75) : Rgb(108 + light, 80 + light * 0.85, 64 + light * 0.75);
    }

    // ---------------- Boden ----------------

    /// <summary>
    /// Ackerboden von oben: vier flach gezogene Furchen je Block, die Kämme krümelig im Licht, unten feuchter Schatten. Karger Boden zeigt Steinchen,
    /// fruchtbarer helle Humuskrümel, überall liegen ein paar Wurzelfasern.
    /// </summary>
    private static Texel Tilled(int tile, int px, int py, (int R, int G, int B) c, int tier)
    {
        int seed = 8960 + tile * 7;
        double x = px + 0.5, y = py + 0.5;
        double turn = (y + Fbm(8961, x, y, 16) * 1.8) * System.Math.Tau / 8, ridge = System.Math.Cos(turn), slope = System.Math.Sin(turn); // Kamm +1, Furche −1
        double wx = x + Fbm(seed + 1, x, y, 8) * 2, wy = y + Fbm(seed + 2, x, y, 8) * 2;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double clod = Hashing.Unit(seed, id, 0, 1), size = 1.2 + clod * 1.6 + ridge * 0.4;
        double light = ridge * 13 - slope * 5 + (ridge < -0.55 ? -8 : 0) + Fbm(seed + 3, x, y) * 9 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 10;
        if (d1 < size) light += System.Math.Clamp((cx - wx + (cy - wy)) * 6, -13, 15) + (clod - 0.4) * 14; // Krume
        else if (d2 - d1 < 0.7) light -= 9;
        double speck = Hashing.Unit(seed, px, py, 3);
        if (tier <= 1 && speck < 0.035) return Tone((140, 134, 124), light * 0.7);
        if (tier >= 3 && speck < 0.035) light += 26;
        if (speck > 0.988) return Rgb(c.R * 0.9 + 34 + light * 0.5, c.G * 0.9 + 28 + light * 0.5, c.B * 0.9 + 14 + light * 0.4); // Wurzelfaser
        // frisch gewendet: dunkler als die Erde daneben und eine Spur grauer
        double grey = c.R * 0.299 + c.G * 0.587 + c.B * 0.114, k = 0.8 * (1 + light / System.Math.Max(48, grey));
        return Rgb((c.R + (grey - c.R) * 0.16) * k, (c.G + (grey - c.G) * 0.16) * k, (c.B + (grey - c.B) * 0.16) * k);
    }

    /// <summary>Ton: speckig verschmiert, mit Sandkörnern, kleinen Löchern und Trockenrissen.</summary>
    private static Texel ClayHi(int seed, double x, double y, (int R, int G, int B) c)
    {
        double smear = Fbm(seed + 9, x + Fbm(seed, x, y, 8) * 5, y, 8), light = Rough(seed + 4, x, y) * 20 + smear * 13 + Value(seed + 12, x, y, 16) * 4
            + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 22 + Fissure(seed + 60, x, y, 0.3) * 30;
        var (pick, depth) = Fleck(seed + 40, x, y, 0.3, 1.3);
        if (depth > 0) light += pick < 0.16 ? -24 : pick > 0.88 ? 16 : 0;
        return Tone(c, light);
    }

    /// <summary>Kies: rund geschliffene Steine, faustgroße zwischen kleinen, erdige Schatten dazwischen.</summary>
    private static Texel GravelHi(int seed, double x, double y)
    {
        double wx = x + Value(seed + 1, x, y, 8) * 1.5, wy = y + Value(seed + 2, x, y, 8) * 1.5;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double size = 1.9 + Hashing.Unit(seed, id, 1, 30) * 1.7;
        if (d1 > size || d2 - d1 < 0.9 || Hashing.Unit(seed, id, 2, 30) < 0.3)
        {
            bool shade = d1 < size + 1 && Hashing.Unit(seed, id, 2, 30) >= 0.3; // Schatten unter dem großen Stein
            (d1, d2, id, cx, cy) = Cells(seed + 5, x, y, 4);
            (id, size) = (id + 1000, 2);
            if (shade || d2 - d1 < 0.7) return Tone((84, 77, 71), (Hashing.Unit(seed, (int)x, (int)y, 4) - 0.5) * 12);
            (wx, wy) = (x, y);
        }
        double k = Hashing.Unit(seed, id, 0, 30), light = System.Math.Clamp((cx - wx + (cy - wy)) * 13 / size, -17, 19) + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 11 + (k * 17 % 1 - 0.5) * 12;
        return Tone(k < 0.3 ? (142, 135, 131) : k < 0.6 ? (122, 117, 114) : k < 0.85 ? (138, 127, 112) : (106, 102, 104), light);
    }

    /// <summary>Verkohlte Reste und Holzkohle: längliche, rissige Stücke übereinander, in den Ritzen graue Asche.</summary>
    private static Texel CharcoalHeap(int px, int py)
    {
        const int seed = 9010;
        double x = px + 0.5, y = py + 0.5;
        // Zellen doppelt so breit wie hoch: liegende Stücke
        double wx = x + Fbm(seed + 1, x, y, 16) * 3, wy = (y + Fbm(seed + 2, x, y, 16) * 3) * 2;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double own = Hashing.Unit(seed, id, 0, 1), grit = (Hashing.Unit(seed, px, py, 2) - 0.5) * 8, ash = Fbm(seed + 3, x, y, 16);
        if (d2 - d1 < 0.9) return ash > 0.12 ? Rgb(96 + grit, 91 + grit, 86 + grit) : Rgb(22 + grit * 0.5, 20 + grit * 0.5, 20 + grit * 0.5);
        double light = (own - 0.5) * 18 + System.Math.Clamp((cy - wy) * 3.2 + (cx - wx), -12, 15) + grit;
        if (Hashing.Unit(seed, (int)System.Math.Floor(wx) & 31, id, 4) < 0.16) light -= 13; // Risse quer zur Faser
        if (own > 0.72 && cy - wy is > 0.6 and < 2.4) light += 22; // glänzender Bruch
        double dust = ash > 0.3 ? 0.4 : 0;
        return Rgb(46 + light + (104 - 46) * dust, 42 + light + (99 - 42) * dust, 41 + light + (94 - 41) * dust);
    }

    /// <summary>Stöcke auf altem Laub (Symbol und Bruchstücke der losen Stöcke).</summary>
    private static Texel SticksOnLitter(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        (double X0, double Y0, double X1, double Y1, double Half)[] sticks = [(1, 7, 30, 19, 1.5), (6, 29, 25, 3, 1.4), (0, 23, 19, 31, 1.2)];
        for (int k = 0; k < sticks.Length; k++)
        {
            var (x0, y0, x1, y1, half) = sticks[k];
            double dx = x1 - x0, dy = y1 - y0, len = System.Math.Sqrt(dx * dx + dy * dy), along = ((x - x0) * dx + (y - y0) * dy) / len, off = ((x - x0) * dy - (y - y0) * dx) / len;
            if (along < 0 || along > len || System.Math.Abs(off + Value(9041 + k, x, y, 8) * 0.8) > half) continue;
            double light = off * 12 + (Hashing.Unit(9044, (int)along / 5, (int)(off * 1.5 + 4), k) - 0.5) * 22;
            return Rgb(116 + light, 90 + light, 62 + light * 0.8);
        }
        return DtLitter(x, y);
    }

    // ---------------- Nutzpflanzen ----------------

    /// <summary>Feldfrüchte und Setzlinge, deren Vorlage noch in 16 × 16 gezeichnet ist.</summary>
    private static readonly System.Lazy<HashSet<int>> CropTiles = new(() =>
        [.. BlockRegistry.All.Where(d => d.Render == RenderKind.Plant && !d.SeasonTinted && d.TileSide < BlockRegistry.TileFlower0 && d.Id is not (BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.TallGrassCut)).Select(d => d.TileSide)]);

    /// <summary>
    /// Feldfrucht in voller Auflösung: glättet die Stufen der 16er-Vorlage, zeichnet den Blättern Licht und Schatten und dämpft das Grün wie bei allen Blöcken
    /// (der Shader färbt Feldfrüchte nicht nach dem Klima, neben dem Rasen leuchteten sie sonst).
    /// </summary>
    private static Texel CropHi(int tile, int x, int y)
    {
        int sx = x / 2, sy = y / 2, hx = (x & 1) * 2 - 1, hy = (y & 1) * 2 - 1;
        Texel At(int dx, int dy) => sx + dx is >= 0 and < 16 && sy + dy is >= 0 and < 16 ? Pixel(tile, sx + dx, sy + dy) : Clear;
        var (own, side, level) = (At(0, 0), At(hx, 0), At(0, hy));
        bool cut = side.A > 0 == level.A > 0 && side.A > 0 != At(-hx, 0).A > 0 && level.A > 0 != At(0, -hy).A > 0; // Ecke einer Stufe
        if (cut) own = side;
        if (own.A == 0) return Clear;
        double r = own.R, g = own.G, b = own.B, n = 1;
        foreach (var c in (ReadOnlySpan<Texel>)[side, level])
            if (c.A > 0) (r, g, b, n) = (r + c.R * 0.35, g + c.G * 0.35, b + c.B * 0.35, n + 0.35);
        double light = (Hashing.Unit(9100 + tile, x, y, 1) - 0.5) * 16 + (side.A > 0 ? 0 : hx < 0 ? 9 : -13) + (y - 16) * -0.5;
        var toned = Earthy(Rgb(r / n + light, g / n + light, b / n + light * 0.7));
        double grey = toned.R * 0.299 + toned.G * 0.587 + toned.B * 0.114; // noch etwas matter: Pflanzen stehen voll im Licht
        return Rgb((toned.R + (grey - toned.R) * 0.14) * 0.95, (toned.G + (grey - toned.G) * 0.14) * 0.95, (toned.B + (grey - toned.B) * 0.14) * 0.95);
    }
}
