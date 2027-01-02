using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Der gemeinsame Ton aller Blöcke, Vorbild Vintage Story: erdig, gedämpft, nichts Grelles und nichts Glattes. Drei Regeln:
/// <list type="number">
/// <item>Farbe: <see cref="Earthy"/> nimmt jeder Kachel die Spitzen (Sättigung über 20 % nur halb, Helles etwas dunkler). Wer eine Kachel zeichnet, wählt
/// trotzdem Naturfarben: Holz braun statt orange, Ziegel rostig statt tomatenrot, Fugen erdig statt weiß oder schwarz.</item>
/// <item>Stück für Stück: Jeder Stein und jedes Brett hat seinen eigenen Ton, oben und links eine helle, unten und rechts eine dunkle Kante
/// (<see cref="Course"/>, <see cref="Board"/>).</item>
/// <item>Korn: Jede Fläche hat kräftige Fasern, Körner oder Flecken in voller Auflösung (32 × 32). Maß ist die Streuung der Helligkeit geteilt durch die mittlere
/// Helligkeit: in Vintage Story etwa 0,18, glatte Flächen liegen unter 0,08. Keine doppelt großen Bildpunkte, keine Pfeile und Zeichen.</item>
/// </list>
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>
    /// Ab dieser Sättigung wird gedämpft, und so viel bleibt vom Rest. Bewusst blasser, als es auf dem Bogen schön aussieht: Die warme Sonne, das Tonemapping
    /// und die Farbabstimmung (SkyController) machen aus 0,4 im Spiel 0,65 (gemessen an Eichenbrettern um 11 Uhr).
    /// </summary>
    private const double SoftFrom = 0.2, SoftKeep = 0.5;

    /// <summary>Farbe eines Pixels der 32er-Textur, so wie sie ins Spiel kommt: gezeichnet (<see cref="Drawn"/>) und in den gemeinsamen Ton gebracht.</summary>
    public static Texel PixelHi(int tile, int x, int y)
    {
        var c = Drawn(tile, x, y);
        return c.A == 0 || KeepsItsColor(tile) ? c : Earthy(c);
    }

    /// <summary>Dämpft eine Farbe: kräftige Farben zur Mitte hin, helle etwas dunkler. Erdfarben bleiben fast gleich.</summary>
    private static Texel Earthy(Texel c)
    {
        double max = System.Math.Max(c.R, System.Math.Max(c.G, c.B)), min = System.Math.Min(c.R, System.Math.Min(c.G, c.B));
        if (max < 1) return c;
        double s = (max - min) / max, keep = s <= SoftFrom ? 1 : (SoftFrom + (s - SoftFrom) * SoftKeep) / s;
        double grey = c.R * 0.299 + c.G * 0.587 + c.B * 0.114, dim = 1 - 0.09 * System.Math.Clamp((max / 255 - 0.35) / 0.4, 0, 1);
        return (Clamp((grey + (c.R - grey) * keep) * dim), Clamp((grey + (c.G - grey) * keep) * dim), Clamp((grey + (c.B - grey) * keep) * dim), c.A);
    }

    private static readonly System.Lazy<HashSet<int>> OwnColors = new(() =>
    {
        // Wasser, Schnee und Eis, alles, was der Shader nach Klima färbt, und der Naturboden: Diese Farben sind im Licht des Spiels abgestimmt
        var keep = new HashSet<int>(VariedTiles) { BlockRegistry.TileLampFlame };
        foreach (var d in BlockRegistry.All)
            if (d.SeasonTinted || d.Material is BlockMaterial.Leaves or BlockMaterial.Soil || d.Render is RenderKind.Plant or RenderKind.Liquid
                || d.Id is BlockIds.SnowLayer or BlockIds.Firn or BlockIds.Ice or BlockIds.SnowyIce)
                foreach (int t in (int[])[d.TileSide, d.TileTop, d.TileBottom]) keep.Add(t);
        return keep;
    });

    /// <summary>
    /// Was leuchtet (Glut, Flammen, Lampen), Laub, Wasser, Schnee und der Naturboden behalten ihre Farbe, ebenso alles, was wächst, gegessen, getrunken oder auf
    /// Wunden gelegt wird: Kräuter, Speisen und Tränke erkennt man an der Farbe.
    /// </summary>
    private static bool KeepsItsColor(int tile)
    {
        tile = BaseTile(tile);
        if (IsSplitWood(tile) || MoreBlocks.Softens(tile)) return false;
        if (tile >= BlockRegistry.TileQuench0 && tile < BlockRegistry.TileQuench0 + BlockRegistry.QuenchTiles) return true; // Glut- und Anlassfarben sind für sich abgestimmt
        if (Peat.IsTile(tile) || ShroomParts.IsTile(tile) || BerryTiles.IsTile(tile)) return true; // Naturboden, Pilze in den Farben ihrer Art, Sträucher und Beeren
        if (GrassTufts.IsTile(tile) || TurfEdges.IsTile(tile) || tile is BlockRegistry.TileGrassBank or BlockRegistry.TileGrassFringe) return true; // färbt der Shader
        if (tile >= BlockRegistry.TileOverlay0 && tile < BlockRegistry.TileOverlay0 + Overlays.TileCount) return true; // Auflagen: von vornherein matt gemalt
        if (Clutter.IsTile(tile) || Clutter.IsFindTile(tile)) return true; // Zierat: Tuch, Bücher, Glasuren in ihren eigenen Farben
        if (Content.FurnishPack.KeepsColor(tile) || Content.HomePack.KeepsColor(tile) || Content.HousePack.KeepsColor(tile) || Content.GardenPack.KeepsColor(tile) || Content.EpochTiles.IsTile(tile) || Content.PreserveTiles.IsTile(tile) || Content.RelicTiles.IsTile(tile) || Content.Wool.WoolTiles.IsTile(tile) || Content.LateTiles.IsTile(tile) || Content.SteelTiles.IsTile(tile) || Content.LeisureTiles.IsTile(tile) || Content.PantryTiles.IsTile(tile) || Content.VariantTiles.IsTile(tile) || Content.DyeingTiles.IsTile(tile)) return true; // Paket Furnish: Gemälde, Teppiche, Tafeln; Paket Homeware
        if (Content.HandcraftPack.KeepsColor(tile)) return true; // Paket Handcraft: Leder, Wurzel, Fisch, Getränke
        if (Content.GlassworksTiles.IsTile(tile)) return true; // Paket Kiln: Glas, Marmor, Schlicker
        if (Content.HearthTiles.IsTile(tile)) return true; // Paket Hearth: grau, färbt der Shader
        if (Content.GameTiles.IsTile(tile)) return true; // Paket Games: Figuren, Felder, Ringe
        if (tile >= BlockRegistry.TileHeal0 && tile < BlockRegistry.TileFormVessel0 + VesselForms.InsideRaw
            || tile >= BlockRegistry.TileFormPlant0 && tile < BlockRegistry.TileFormPlant0 + BlockRegistry.FormPlantTiles) return true;
        return Models.TileGlows(tile) || OwnColors.Value.Contains(tile) || tile >= BlockRegistry.TileMossSide0 && tile < BlockRegistry.TileToolWood || Rocks.KeepsColor(tile) || World.Earthen.KeepsColor(tile) || MoreBlocks.KeepsColor(tile)
            || tile >= Waterlife.Tile(0) && tile < Waterlife.Tile(Modern.GroupTiles) // Wasserwelt: von vornherein matt gemalt
            || Nature.IsTile(tile) || Meadow.IsTile(tile) // ebenso matt gemalt
            || Content.StoneWalls.KeepsColor(tile); // Paket Masonry: Steine in den Farben ihres Felsens
    }

    /// <summary>
    /// Neu gezeichnete Kacheln je Stoffgruppe. Sie gehen allen älteren Zeichnungen vor; die 16er-Grundzeichnung (<see cref="Pixel"/>) bleibt für die Formen
    /// der Gegenstände stehen.
    /// </summary>
    private static Texel? Styled(int tile, int x, int y) =>
        IsSplitWood(tile) ? SplitWood(tile - BlockRegistry.TileSplit0, x, y) :
        TreeSeeds.IsTile(tile) ? TreeSproutTexel(tile - BlockRegistry.TileTreeSprout0, x, y) :
        BerryTiles.IsTile(tile) ? BerryTexel(tile - BlockRegistry.TileBushes0, x, y) :
        ShroomTiles.Is(tile) ? ShroomFarmTexel(tile - BlockRegistry.TileShroomFarm0, x, y) :
        ShroomParts.IsTile(tile) ? ShroomTexel(tile - BlockRegistry.TileShroom0, x, y) :
        GrassTufts.IsTile(tile) ? TuftTexel(tile - BlockRegistry.TileTuft0, x, y) :
        Peat.IsTile(tile) ? PeatTexel(tile - BlockRegistry.TilePeat0, x, y) :
        Wrecks.IsTile(tile) ? WreckTexel(tile - BlockRegistry.TileWreck0, x, y) :
        Clutter.IsTile(tile) ? ClutterTexel(tile - BlockRegistry.TileClutter0, x, y) :
        tile >= BlockRegistry.TileQuench0 && tile < BlockRegistry.TileQuench0 + BlockRegistry.QuenchTiles ? QuenchTexel(tile - BlockRegistry.TileQuench0, x, y) :
        WoodStyle(tile, x, y) ?? WallStyle(tile, x, y) ?? OreStyle(tile, x, y) ?? MetalStyle(tile, x, y) ?? ClothStyle(tile, x, y);

    // ---------------- Mauerwerk ----------------

    /// <summary>Eine Mauer aus Lagen: Oberkanten der Lagen, Breite der Steine und Farben. Gerade viele Lagen, sonst stoßen Blöcke nicht im Verband aneinander.</summary>
    /// <param name="Rows">Oberkante jeder Lage in Bildpunkten, die erste 0.</param>
    /// <param name="Joints">Stoßfugen je Lage (links vom Stein); die Lagen wechseln sich ab.</param>
    /// <param name="Body">Farbe der Steine; jeder Stein liegt irgendwo zwischen <paramref name="Body"/> und <paramref name="Other"/>.</param>
    /// <param name="Joint">Fuge: erdig und nah am Stein, nie weiß oder schwarz.</param>
    /// <param name="Spread">Wie verschieden hell die Steine sind (0–1).</param>
    /// <param name="Wear">Wie abgestoßen Kanten und Ecken sind (0–1).</param>
    /// <param name="Burnt">Anteil der Ziegel, die zu nah am Feuer lagen: fast dunkelbraun.</param>
    private sealed record Coursing(int[] Rows, int[][] Joints, (int R, int G, int B) Body, (int R, int G, int B) Other, (int R, int G, int B) Joint, double Spread = 0.5, double Wear = 0.4,
        double Burnt = 0);

    /// <summary>Sechs Lagen Ziegel, je drei im Block.</summary>
    private static readonly int[] BrickRows = [0, 5, 11, 16, 21, 27];
    private static readonly int[][] BrickJoints = [[0, 11, 21], [5, 16, 27]];

    /// <summary>Vier Lagen größerer Steine, je zwei im Block.</summary>
    private static readonly int[] BlockRows = [0, 8, 16, 24];
    private static readonly int[][] BlockJoints = [[0, 15], [7, 24]];

    /// <summary>
    /// Ein Bildpunkt Mauerwerk: jeder Stein mit eigenem Ton und etwas anderer Breite, beleuchteter Oberkante, Schatten unten, rauer Fläche und abgestoßenen Ecken. Der
    /// Mörtel liegt tief zurück und ist immer dunkler als die Steine.
    /// </summary>
    private static Texel Course(int seed, int px, int py, Coursing m)
    {
        int ly = py % TileSize, row = m.Rows.Length - 1;
        while (m.Rows[row] > ly) row--;
        int top = m.Rows[row], high = (row + 1 < m.Rows.Length ? m.Rows[row + 1] : TileSize) - top - 1, iy = ly - top;
        var joints = m.Joints[row % m.Joints.Length];
        int lay = row + py / TileSize * m.Rows.Length, stones = joints.Length * (1 + _moreX), n = (px / TileSize + 1) * joints.Length;
        int Joint(int i)
        {
            int k = Wrap(i, joints.Length);
            return joints[k] + (i - k) / joints.Length * TileSize + (int)(Hashing.Unit(seed, Wrap(i, stones), lay, 12) * 3) - 1;
        }
        while (Joint(n) > px) n--;
        int left = Joint(n), stone = Wrap(n, stones), ix = px - left - 1, wide = Joint(n + 1) - left - 1; // links die Fuge
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) * 2 - 1;

        bool corner = (ix <= 0 || ix >= wide - 1) && (iy == 0 || iy == high - 1) && Hashing.Unit(seed, stone * 4 + (ix <= 0 ? 0 : 1) + (iy == 0 ? 0 : 2), lay, 4) < 0.35 + m.Wear;
        if (ix < 0 || iy >= high || corner)
        {
            // Mörtel liegt zurück: unter dem Stein im Schatten, fleckig
            double deep = (iy >= high ? 0.5 : corner ? 0.62 : 0.57) + grit * 0.05 + Fbm(seed + 9, x, y, 8) * 0.08;
            return Rgb(m.Joint.R * deep, m.Joint.G * deep, m.Joint.B * deep);
        }
        // Töne reihum hell und dunkel, dazu Zufall: So ist jede Kachel im Mittel gleich hell
        double mix = Hashing.Unit(seed, stone, lay, 2), own = ((stone * 3 + lay * 5) % 7 - 3) * 8 + (Hashing.Unit(seed, stone, lay, 3) - 0.5) * 26;
        double r = m.Body.R + (m.Other.R - m.Body.R) * mix, g = m.Body.G + (m.Other.G - m.Body.G) * mix, b = m.Body.B + (m.Other.B - m.Body.B) * mix;
        if (m.Burnt > 0 && (stone * 5 + lay * 7 + (int)(Hashing.Unit(seed, lay, stone / 4, 13) * 3)) % 20 < m.Burnt * 20)
            (r, g, b, own) = (r * 0.66 + 6, g * 0.72 + 6, b * 0.76 + 6, own * 0.4);
        double light = own * m.Spread + grit * 13 + Value(seed + 5 + stone + lay * 3, x, y, 4) * 15 + Value(seed + 6, x, y, 2) * 9 + Fbm(seed + 7, x, y, 16) * 8 + 9;
        if (iy == 0) light += 16; else if (iy == high - 1) light -= 19;
        if (ix == 0) light += 8; else if (ix == wide - 1) light -= 11;
        if (Hashing.Unit(seed, px / 2, py, 6) < 0.05 * (1 + m.Wear)) light -= 22; // Poren und Kerben
        double k = 1 + light / 130; // im Verhältnis, damit dunkle Steine nicht grau werden
        return Rgb(r * k, g * k, b * k);
    }

    // ---------------- Holz ----------------

    /// <summary>Holz, das eine Weile gestanden hat: brauner und dunkler als frisch gesägt, die Holzart bleibt erkennbar.</summary>
    private static (int R, int G, int B) Seasoned((int R, int G, int B) c)
    {
        double grey = c.R * 0.299 + c.G * 0.587 + c.B * 0.114;
        return ((int)((c.R + (grey - c.R) * 0.14) * 0.96), (int)((c.G + (grey - c.G) * 0.14) * 0.94), (int)((c.B + (grey - c.B) * 0.14) * 0.92));
    }

    /// <summary>Wo auf der Kachel eines Bretterblocks der Stoß dieses Bretts (von oben gezählt) liegt, in Bildpunkten.</summary>
    public static int BoardJoint(int tile, int plank) => (int)(32 * (tile == Content.JoineryPack.OldPlanksTile(0) ? Hashing.Unit(13100, plank, 0, 1) // alte Bretter: OldPlank
        : tile == Content.JoineryPack.OldPlanksTile(1) ? Hashing.Unit(13130, plank, 0, 1) : Hashing.Unit(tile * 101, plank, 0, 8)));

    /// <summary>
    /// Bretter nebeneinander: <paramref name="along"/> läuft mit der Faser, <paramref name="across"/> über die Bretter, jedes <paramref name="board"/> Bildpunkte
    /// breit. Lange Fasern, Äste, Risse, zwischen den Brettern eine dunkle Fuge mit heller Kante darunter; <paramref name="ends"/> zeichnet versetzte Stöße mit Nägeln.
    /// </summary>
    private static Texel Board(int seed, int along, int across, (int R, int G, int B) c, int board, bool ends = true)
    {
        int plank = across / board, iy = across % board;
        double x = along + 0.5, y = across + 0.5;
        double kx = Hashing.Unit(seed, plank, 7, 1) * 32, ky = plank * board + board * (0.35 + 0.3 * Hashing.Unit(seed, plank, 7, 2)), dx = x - kx;
        dx -= 32 * System.Math.Round(dx / 32);
        bool knotty = Hashing.Unit(seed, plank, 7, 3) < 0.35;
        double dy = y - ky, knot = knotty ? System.Math.Sqrt(dx * dx * 0.5 + dy * dy * 1.8) : 99;
        double line = y + Value(seed + 1, x, y, 16) * 0.9 + (knotty ? dy / (1 + knot * knot * 0.35) * 1.3 : 0);
        int fibre = Wrap((int)System.Math.Floor(line * 1.6), 52);
        double run = Hashing.Unit(seed, Wrap(along + (int)(Hashing.Unit(seed, fibre, plank, 8) * 32), 32) / 11, fibre + plank * 60, 9) - 0.5; // Fasern reißen ab
        double light = (Hashing.Unit(seed, plank, 0, 3) - 0.5) * 30 + (Hashing.Unit(seed, fibre, plank, 4) - 0.5) * 36 + run * 34 + Value(seed + 2, x, y, 8) * 8
            + (Hashing.Unit(seed, along / 2, across, 5) - 0.5) * 16;
        if (Hashing.Unit(seed, along / 6, fibre + plank * 60, 6) < 0.025) light -= 20; // Riss
        if (knot < 1.4) light -= 30; else if (knot < 2.3) light -= 13;
        if (iy == board - 1) light -= 46 + grain(along); // Fuge
        else if (iy == board - 2) light -= 9;
        else if (iy == 0) light += 11;
        if (ends)
        {
            int joint = Wrap(along - (int)(Hashing.Unit(seed, plank, 0, 8) * 32), 32);
            if (joint == 0 && iy < board - 1) light -= 38;
            else if (joint == 1) light += 6;
            if (joint is 2 or 30 && (iy == 1 || iy == board - 3)) light -= 24; // Nägel
        }
        double k = System.Math.Max(0.2, 1 + light / 125);
        return Rgb(c.R * k, c.G * k, c.B * (k * 0.85 + 0.15 * System.Math.Min(k, 1)));

        double grain(int at) => (Hashing.Unit(seed, at, plank, 10) - 0.5) * 16;
    }
}
