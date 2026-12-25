using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Ton: Stoffe, Betten, Stroh, Körbe, Ton und Geschirr (Regeln in TextureAtlas.Style.cs). Hier stehen auch die Zeichenhelfer dafür, die die Gruppen
/// Schmuck, Möbel, Lager und Ausrüstung mitbenutzen: <see cref="Woven"/>, <see cref="Quilted"/>, <see cref="Stalks"/>, <see cref="Earthen"/>.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Fahles Stroh, wie es nach einem Sommer aussieht, und ungebleichtes Leinen.</summary>
    private static readonly (int R, int G, int B) StrawColor = (186, 163, 114), LinenColor = (204, 193, 167), TerraCotta = (172, 116, 78);

    private static Texel? ClothStyle(int tile, int x, int y)
    {
        switch (tile)
        {
            // Betten und Stroh
            case BlockRegistry.TileStrawMat: return Stalks(6001, x, y, StrawColor, lying: true);
            case BlockRegistry.TileKilnGrass: return Stalks(6011, x, y, (166, 150, 106), lying: false);
            case BlockRegistry.TileFurPelt: return Pelt(6021, x, y, (118, 93, 70));
            case BlockRegistry.TileQuilt: return Quilted(6031, x, y, (201, 192, 170), diamonds: true);

            // Bienen
            case BlockRegistry.TileSkepStraw: return SkepCoil(x, y);
            case BlockRegistry.TileHive: return WildComb(x, y, full: false);
            case BlockRegistry.TileSkepHoleFull: return WildComb(x, y, full: true);
            case BlockRegistry.TileSkepHole: return Rgb(44 + Fbm(6071, x, y, 8) * 10, 33 + Fbm(6071, x, y, 8) * 8, 25 + Fbm(6071, x, y, 8) * 6);

            // Gebrannter Ton
            case BlockRegistry.TileFiredClay: return Earthen(6101, x, y, TerraCotta);
            case BlockRegistry.TileFireBrickFace: return Earthen(6111, x, y, (190, 170, 138), smoke: 0.5);
            case BlockRegistry.TileFireClayFace: return Earthen(6121, x, y, (184, 175, 154), smoke: 0);
            case BlockRegistry.TileCastingMoldSide: return Earthen(6131, x, y, (152, 107, 78), smoke: 1.4);
            case BlockRegistry.TileCastingMoldTop:
            case BlockRegistry.TileCastingMoldHot: return MoldFace(x, y, tile == BlockRegistry.TileCastingMoldHot);
            case BlockRegistry.TileOilLamp: return LampFace(x, y);

            // Feuerstelle, Brenngrube und Meiler
            case BlockRegistry.TileAsh: return AshHeap(x, y);
            case BlockRegistry.TileCharred: return CharredBark(x, y);
            case BlockRegistry.TileCharcoalPile: return CharcoalHeap(x, y, lit: false);
            case BlockRegistry.TileCharcoalPitLit: return CharcoalHeap(x, y, lit: true);
            case BlockRegistry.TileFirewoodTop: return SplitEnd(x, y);
            case BlockRegistry.TileFirewoodSide: return StackedEnds(x, y);
            case BlockRegistry.TileKilnTop:
            case BlockRegistry.TileKilnSticks: return SticksOver(6221, x, y, Stalks(6012, x, y, (166, 150, 106), lying: false));
            case BlockRegistry.TileKilnSide: return y < 24 ? Stalks(6013, x, y, (166, 150, 106), lying: true) : Rgb(104 + Fbm(6231, x, y, 8) * 26, 80 + Fbm(6231, x, y, 8) * 22, 60 + Fbm(6231, x, y, 8) * 18);
            case BlockRegistry.TileLooseSticks: return SticksOver(6241, x, y, LeafLitter(x, y));
            default: return null;
        }
    }

    // ---------------- Gewebe ----------------

    /// <summary>
    /// Handgewebtes Tuch: jeder Bildpunkt eine Fadenkreuzung, Kette und Schuss ungleich dick und ungleich gefärbt, hier und da ein verdickter Faden, in weiten
    /// Flecken ausgeblichen. <paramref name="twill"/>: Köper mit schrägem Grat statt Leinwandbindung.
    /// </summary>
    private static Texel Woven(int seed, int x, int y, (double R, double G, double B) c, bool twill = false, double wear = 1)
    {
        double px = x + 0.5, py = y + 0.5;
        double k = twill ? Wrap(x + y, 4) switch { 0 => 0.08, 1 => 0.03, 2 => -0.03, _ => -0.1 } : (x + y & 1) == 0 ? 0.045 : -0.045;
        k += (Hashing.Unit(seed, x, y / 8, 1) - 0.5) * 0.15 + (Hashing.Unit(seed, x / 8, y, 2) - 0.5) * 0.15 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.1;
        if (Hashing.Unit(seed, x / 4, y, 4) < 0.035) k += 0.1;
        double fade = Fbm(seed + 5, px, py, 16) * wear;
        k += fade * 0.1;
        return Faded(c, 1 + k, fade * 0.35);
    }

    /// <summary>Farbe mal Helligkeit <paramref name="k"/>; <paramref name="fade"/> über 0 zieht sie zum Grau hin wie ausgeblichen, die Mitte bleibt.</summary>
    private static Texel Faded((double R, double G, double B) c, double k, double fade)
    {
        fade = System.Math.Clamp(fade, 0, 0.5);
        double grey = (c.R * 0.3 + c.G * 0.59 + c.B * 0.11) * 1.06;
        return Rgb((c.R + (grey + 4 - c.R) * fade) * k, (c.G + (grey - c.G) * fade) * k, (c.B + (grey - 8 - c.B) * fade) * k);
    }

    /// <summary>
    /// Gesteppter Stoff: flache Kissen zwischen Nähten, in denen der Stoff sich zusammenzieht. Quadrate von acht Bildpunkten oder Rauten
    /// (<paramref name="diamonds"/>) von sechzehn.
    /// </summary>
    private static Texel Quilted(int seed, int x, int y, (double R, double G, double B) c, bool diamonds)
    {
        int size = diamonds ? 16 : 8, u = diamonds ? Wrap(x + y, 16) : x % 8, v = diamonds ? Wrap(x - y, 16) : y % 8;
        double a = System.Math.Min(u, size - u) / (size * 0.5), b = System.Math.Min(v, size - v) / (size * 0.5); // 0 auf der Naht, 1 in der Mitte
        double puff = System.Math.Min(1, a * 1.7) * System.Math.Min(1, b * 1.7);
        double k = puff * 0.13 - 0.07 + (diamonds ? 0 : (size / 2.0 - v) * 0.012);
        if (a == 0 || b == 0) k -= ((a == 0 ? y : x) & 1) == 0 ? 0.17 : 0.06; // Stich, dazwischen liegt der Faden innen
        else if (puff < 0.45) k += (Hashing.Unit(seed, x, y, 7) - 0.5) * 0.12; // kleine Falten an der Naht
        return Woven(seed, x, y, (c.R * (1 + k), c.G * (1 + k), c.B * (1 + k)), wear: 0.8);
    }

    /// <summary>Die Stoffe der Betten je Epoche.</summary>
    private static Texel BedCloth(int tile, int x, int y)
    {
        switch (tile)
        {
            case BlockRegistry.TileClothLinen: return Woven(6301, x, y, LinenColor);
            case BlockRegistry.TileClothLeather: return ChairLeather(x, y, (121, 88, 66));
            case BlockRegistry.TileClothDrab: return Woven(6303, x, y, (110, 106, 82), twill: true);
            case BlockRegistry.TileClothRed: // schwerer Wollstoff, krapprot, mit weichen Falten
            {
                double fold = System.Math.Cos((x + Value(6304, x + 0.5, y + 0.5, 16) * 1.5) * System.Math.PI / 4) * 0.11;
                return Woven(6305, x, y, (134 * (1 + fold), 68 * (1 + fold), 58 * (1 + fold)), twill: true);
            }
            case BlockRegistry.TileClothWax: // gewachstes Tuch: Fäden zugesetzt, an den Knicken hell aufgebrochen
            {
                double ridge = System.Math.Abs(Value(6306, x + 0.5, y + 0.5, 16) + Value(6307, x + 0.5, y + 0.5, 8) * 0.5);
                double crack = ridge < 0.05 ? 0.14 : ridge < 0.12 ? -0.05 : 0;
                return Woven(6308, x, y, (120 * (1 + crack), 107 * (1 + crack), 76 * (1 + crack)));
            }
            case BlockRegistry.TileClothGreen: return Quilted(6310, x, y, (92, 103, 76), diamonds: false);
            default: return Ticking(6311, x, y);
        }
    }

    /// <summary>Matratzendrell: ungebleicht mit schmalen, ausgewaschen blauen Streifen in der Kette.</summary>
    private static Texel Ticking(int seed, int x, int y)
    {
        bool stripe = x % 8 is 0 or 1 or 4;
        return Woven(seed, x, y, stripe ? (112, 122, 138) : (198, 190, 170), twill: true, wear: stripe ? 1.2 : 0.7);
    }

    /// <summary>Fell: Strähnen aus kurzen Haaren, an der Wurzel dunkel, an der Spitze hell, die sich zu Büscheln neigen.</summary>
    private static Texel Pelt(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        int strand = Wrap((int)System.Math.Floor(px + Value(seed + 1, px, py, 8) * 1.8), 32);
        int from = Wrap(y + (int)(Hashing.Unit(seed, strand, 0, 1) * 8), 32), hair = from / 8;
        double k = from % 8 * 0.045 - 0.17 + (Hashing.Unit(seed, strand, hair, 2) - 0.5) * 0.42 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.14 + Fbm(seed + 4, px, py, 16) * 0.3;
        if (Hashing.Unit(seed, strand, hair, 5) < 0.07) k += 0.2; // einzelne graue Grannen
        return Rgb(c.R * (1 + k), c.G * (1 + k), c.B * (1 + k * 0.9));
    }

    // ---------------- Stroh, Rohr und Weide ----------------

    /// <summary>
    /// Halme kreuz und quer, ohne Naht: jede Lage eine Schar gerader Linien (Q = A·x + B·y, immer ganz, darum wiederholt sie sich nach 32), je
    /// <c>Wide</c> Schritte ein Halm. Die ersten fünf laufen ungefähr längs X, die übrigen steil.
    /// </summary>
    private static readonly (int A, int B, int Wide)[] StalkWays = [(0, 1, 2), (1, 4, 8), (-1, 4, 8), (1, 2, 4), (-1, 2, 4), (2, 1, 4), (-2, 1, 4), (4, 1, 8)];

    /// <summary>Lose Halme, etwa zwei Bildpunkte dick, übereinander; <paramref name="lying"/>: ausgebreitet, alle ungefähr längs X.</summary>
    private static Texel Stalks(int seed, int x, int y, (double R, double G, double B) c, bool lying)
    {
        double top = 0, light = 0, tone = 0;
        for (int i = lying ? 0 : 1; i < (lying ? 4 : StalkWays.Length); i++)
        {
            var (a, b, wide) = StalkWays[i];
            int q = Wrap(a * x + b * y, 32), stalk = q / wide, along = Wrap((b >= 2 || a == 0 ? x : y) + (int)(Hashing.Unit(seed, stalk, i, 1) * 32), 32);
            int length = lying ? 11 : 16, piece = along / length, at = along % length;
            double high = Hashing.Unit(seed, stalk, i * 8 + piece, 2);
            if (high < (lying ? i == 0 ? 0.3 : 0.62 : i < 3 ? 0.5 : 0.76) || high <= top) continue;
            top = high;
            double across = (q % wide + 0.5) / wide;
            light = (across < 0.5 ? 0.09 : -0.09) + (at == 0 ? -0.2 : at == length - 1 ? -0.08 : 0) + (high - 0.8) * 0.45;
            tone = Hashing.Unit(seed, stalk, i * 8 + piece, 3);
        }
        double grit = (Hashing.Unit(seed, x, y, 4) - 0.5) * 0.07;
        if (top == 0) return Rgb(c.R * (0.56 + grit), c.G * (0.53 + grit), c.B * (0.5 + grit)); // Schatten zwischen den Halmen
        double k = 1 + light + grit + (tone - 0.5) * 0.3;
        double brown = tone < 0.16 ? 0.16 : 0; // einzelne ältere, graubraune Halme
        return Faded((c.R * (1 - brown * 0.6), c.G * (1 - brown), c.B * (1 - brown)), k, brown * 2);
    }

    /// <summary>Strohwulst des Bienenkorbs: sechs Wülste übereinander aus Halmen, schräg mit gespaltener Weide umwickelt.</summary>
    private static Texel SkepCoil(int x, int y)
    {
        int row = BrickRows.Length - 1;
        while (BrickRows[row] > y) row--;
        int high = (row + 1 < BrickRows.Length ? BrickRows[row + 1] : TileSize) - BrickRows[row], iy = y - BrickRows[row];
        double t = (iy + 0.5) / high, round = System.Math.Sin(t * System.Math.PI) * 0.34 - 0.2 - (t - 0.4) * 0.16;
        if (iy == high - 1) round -= 0.16;
        double k = 1 + round + (Hashing.Unit(6041, x / 6 + row * 3, y, 1) - 0.5) * 0.18 + (Hashing.Unit(6041, x, y, 2) - 0.5) * 0.07;
        int wrap = Wrap(x - iy + (int)(Hashing.Unit(6042, row, 0, 1) * 8), 8);
        if (wrap == 0 && iy < high - 1) return Rgb(140 * k, 117 * k, 86 * k);
        if (wrap == 1) k -= 0.1; // die Bindung drückt sich ein
        return Rgb(StrawColor.R * k, StrawColor.G * k, StrawColor.B * k);
    }

    /// <summary>
    /// Weidengeflecht: Felder von 8 × 4 Bildpunkten, schachbrettartig läuft ein Paar Ruten vor der Stake (rund, oben hell) oder hinter ihr (die senkrechte Stake,
    /// daneben die Ruten im Schatten). Manche Ruten tragen noch Rinde.
    /// </summary>
    private static Texel Willow(int x, int y)
    {
        int row = y / 4, ly = y % 4, cell = x / 8, lx = x % 8;
        double grit = (Hashing.Unit(6051, x, y, 1) - 0.5) * 0.08 + (Hashing.Unit(6051, x / 5, y, 2) - 0.5) * 0.1, own = Hashing.Unit(6051, row, ly / 2, 3);
        (double R, double G, double B) rod = own < 0.3 ? (122, 97, 72) : (156, 130, 94);
        double k = 1 + grit + (own - 0.5) * 0.16;
        if ((cell + row & 1) == 0)
            return Faded(rod, k + ly switch { 0 => 0.13, 1 => -0.03, 2 => 0.05, _ => -0.34 } - (lx is 0 or 7 ? 0.14 : 0), 0);
        if (lx is 3 or 4) return Faded((134, 109, 80), 1 + grit + (lx == 3 ? 0.08 : -0.12), 0);
        return Faded(rod, k * 0.62 + (ly is 0 or 2 ? 0.06 : -0.06), 0);
    }

    /// <summary>Gedrehter Wulst aus Ruten am Rand eines Korbs.</summary>
    private static Texel WillowRim(int x, int y)
    {
        int turn = Wrap(x + y * 2, 8);
        double k = 1 + turn switch { 0 => -0.32, 1 => 0.02, 2 => 0.14, 3 => 0.08, 4 => -0.12, 5 => 0.06, 6 => 0.02, _ => -0.12 } + (Hashing.Unit(6053, x, y, 1) - 0.5) * 0.1;
        return Rgb(144 * k, 117 * k, 84 * k);
    }

    /// <summary>Hanfseil, rechts gedreht; einzelne Fasern stehen ab.</summary>
    private static Texel HempRope(int seed, int x, int y, (int R, int G, int B) c)
    {
        double k = 1 + Wrap(x + y, 4) switch { 0 => -0.26, 1 => 0.1, 2 => 0.05, _ => -0.05 } + (Hashing.Unit(seed, x, y, 1) - 0.5) * 0.12 + Value(seed + 1, x, y, 8) * 0.05;
        if (Hashing.Unit(seed, x, y, 2) < 0.03) k += 0.16;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Wabenbau eines wilden Volks: wulstige, gewellte Lagen aus altem Wachs mit kleinen, dunklen Zellen; <paramref name="full"/>: voll Honig.</summary>
    private static Texel WildComb(int x, int y, bool full)
    {
        double px = x + 0.5, py = y + 0.5, line = (py + Value(6061, px, py, 16) * 3 + Value(6064, px, py, 8) * 0.8) / 32 * 5, t = line - System.Math.Floor(line);
        double k = 0.84 + System.Math.Sin(t * System.Math.PI) * 0.3 - t * 0.12 + Fbm(6065, px, py, 16) * 0.2 + (Hashing.Unit(6062, x, y, 1) - 0.5) * 0.12;
        var (d1, _, id, _, _) = Cells(6063, px, py, 4);
        bool cell = d1 < 1.15 && t is > 0.15 and < 0.9 && Hashing.Unit(6063, id, 0, 2) < 0.75;
        if (cell && d1 > 0.75) k *= 0.88;
        if (full) return cell ? Rgb(170 * k, 116 * k, 50 * k) : Rgb(200 * k, 158 * k, 90 * k);
        return cell ? Rgb(96 * k, 71 * k, 47 * k) : Rgb(158 * k, 125 * k, 83 * k);
    }

    // ---------------- Ton ----------------

    /// <summary>
    /// Gebrannter Ton von der Scheibe: feine Drehrillen, Magerung aus hellen und dunklen Körnern und Schmauchflecken aus der Brenngrube
    /// (<paramref name="smoke"/> 0 bis etwa 2).
    /// </summary>
    private static Texel Earthen(int seed, int x, int y, (double R, double G, double B) c, double smoke = 1)
    {
        double px = x + 0.5, py = y + 0.5;
        double k = 1 + (Hashing.Unit(seed, 0, y, 1) - 0.5) * 0.2 + (Hashing.Unit(seed, x / 8, y, 2) - 0.5) * 0.13 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.17
            + Value(seed + 4, px, py, 8) * 0.07 + Fbm(seed + 8, px, py, 16) * 0.14;
        double grain = Hashing.Unit(seed, x, y, 5);
        k += grain < 0.018 ? 0.16 : grain > 0.98 ? -0.16 : 0;
        double sooty = System.Math.Clamp((Fbm(seed + 6, px, py, 16) - 0.16) * 2.4, 0, 0.6) * smoke;
        sooty = System.Math.Min(sooty, 0.75);
        return Rgb((c.R + (92 - c.R) * sooty) * k, (c.G + (76 - c.G) * sooty) * k, (c.B + (66 - c.B) * sooty) * k);
    }

    /// <summary>
    /// Vorratsgefäß: um den Bauch zwischen zwei Linien aus hellem Schlicker ein dunkles Zickzackband, mit dem Pinsel gezogen; unten, wo es im Feuer stand, rußig.
    /// </summary>
    private static Texel StorageJar(int x, int y)
    {
        double grit = Hashing.Unit(6141, x, y, 1);
        if (y is 18 or 26 && Hashing.Unit(6141, x / 3, y, 2) > 0.12) return Earthen(6142, x, y, (188 - grit * 10, 168 - grit * 10, 138 - grit * 10), smoke: 0.4);
        if (y is >= 20 and <= 24 && System.Math.Abs(y - 20 - System.Math.Abs(x % 8 - 4)) <= (grit < 0.12 ? 0 : 1)) return Earthen(6142, x, y, (92, 67, 56), smoke: 0);
        double foot = System.Math.Clamp((y - 26 + Value(6143, x + 0.5, 0, 8) * 3) * 0.1, 0, 0.5);
        return Earthen(6142, x, y, (TerraCotta.R - foot * 60, TerraCotta.G - foot * 34, TerraCotta.B - foot * 20));
    }

    /// <summary>Schulter des Gefäßes von oben: Rillen laufen um die Mitte.</summary>
    private static Texel JarShoulder(int x, int y)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5)), k = 0.93 + (Hashing.Unit(6151, (int)(r * 1.2), 0, 1) - 0.5) * 0.16;
        return Earthen(6152, x, y, (TerraCotta.R * k, TerraCotta.G * k, TerraCotta.B * k));
    }

    /// <summary>Inneres eines leeren Gefäßes: dunkler als außen, mit Rillen und einem Rest am Boden.</summary>
    private static Texel VesselDepth(int seed, int x, int y, (double R, double G, double B) c)
    {
        double k = 1 + (Hashing.Unit(seed, 0, y, 1) - 0.5) * 0.12 + (Hashing.Unit(seed, x, y, 2) - 0.5) * 0.12 + Fbm(seed + 3, x + 0.5, y + 0.5, 8) * 0.18;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Gussform von oben: der Ton rund um den Hohlraum (Spalten 8–23, Zeilen 6–25) vom Metall verfärbt; gefüllt glüht er.</summary>
    private static Texel MoldFace(int x, int y, bool hot)
    {
        int inX = System.Math.Min(x - 8, 23 - x), inY = System.Math.Min(y - 6, 25 - y), deep = System.Math.Min(inX, inY); // ab 0 im Hohlraum
        if (deep < 0)
        {
            double near = System.Math.Clamp(1 + (deep + 1) * 0.22, 0, 1) * (hot ? 0.5 : 0.36); // zum Rand hin angesengt
            return Earthen(6131, x, y, (156 - 48 * near, 109 - 37 * near, 79 - 25 * near));
        }
        if (hot)
        {
            double skin = Fbm(6162, x + 0.5, y + 0.5, 8);
            return skin > 0.42 ? Rgb(150, 74, 36) : Rgb(255, 158 + skin * 60 + System.Math.Min(deep, 4) * 9, 58 + skin * 40 + System.Math.Min(deep, 4) * 8);
        }
        double k = 1 + (x == 8 || y == 6 ? -0.24 : x == 23 || y == 25 ? 0.16 : 0);
        return Earthen(6161, x, y, (92 * k, 68 * k, 56 * k), smoke: 0.8);
    }

    /// <summary>Öllampe: außen Ton, von oben (Spalten und Zeilen 10–21) die Schale mit flüssigem Talg, um den Docht rußig.</summary>
    private static Texel LampFace(int x, int y)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
        if (y >= 24 || r >= 5) return Earthen(6172, x, y, TerraCotta);
        return VesselDepth(6171, x, y, r < 1.8 ? (96, 78, 54) : r > 4.2 ? (122, 96, 66) : (170, 147, 104));
    }

    // ---------------- Feuerstelle ----------------

    /// <summary>Asche: feiner grauer Staub in Wehen, darin Krümel von Holzkohle und ein paar helle Flocken.</summary>
    private static Texel AshHeap(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, crumb = Hashing.Unit(6201, x, y, 1);
        double k = 1 + Relief((a, b) => Fbm(6202, a, b, 8), px, py) * 0.32 + Fbm(6203, px, py, 16) * 0.16 + (Hashing.Unit(6201, x, y, 2) - 0.5) * 0.09;
        if (crumb < 0.035) k *= 0.58; else if (crumb > 0.96) k += 0.14;
        return Rgb(128 * k, 122 * k, 114 * k);
    }

    /// <summary>Verkohltes Holz: Würfelbruch, quer zur Faser feine Risse, auf den Kuppen ein Hauch Asche. Ohne Glut: Dochte und Reifen tragen dieselbe Kachel.</summary>
    private static Texel CharredBark(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(6211, px, py + Value(6212, px, py, 8), 8);
        double k = 1 + (Hashing.Unit(6211, id, 0, 1) - 0.5) * 0.36 + System.Math.Clamp((cx - px + (cy - py)) * 0.05, -0.2, 0.24) + (Hashing.Unit(6211, x, y, 2) - 0.5) * 0.16;
        if (d2 - d1 < 0.8) k -= 0.42;
        double ash = d1 < 2.4 && Hashing.Unit(6211, x, y, 3) < 0.16 ? 30 : 0;
        return Rgb(58 * k + ash, 51 * k + ash, 46 * k + ash);
    }

    /// <summary>Holzkohle: gebrochene Stücke mit matten Bruchflächen und hellen Kanten; <paramref name="lit"/>: in den Lücken schwelt es.</summary>
    private static Texel CharcoalHeap(int x, int y, bool lit)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(6215, px + Value(6216, px, py, 4), py, 8);
        double gap = d2 - d1, own = Hashing.Unit(6215, id, 0, 1);
        if (gap < 0.9)
        {
            double glow = Fbm(6217, px, py, 8);
            return lit && glow > -0.05 ? Rgb(176 + glow * 70, 84 + glow * 60, 40 + glow * 20) : Rgb(34 + own * 6, 30 + own * 5, 28 + own * 4);
        }
        double side = (cx - px) * (own < 0.5 ? 1 : 0.4) + (cy - py) * (own < 0.5 ? 0.4 : 1); // Bruchfläche mal nach links, mal nach oben
        double k = 1 + (own - 0.5) * 0.4 + System.Math.Clamp(side * 0.09, -0.26, 0.34) + (Hashing.Unit(6215, own < 0.5 ? x : x / 4, own < 0.5 ? y / 4 : y, 2) - 0.5) * 0.24;
        if (gap < 1.7 && side > 0) k += 0.24;
        return Rgb(64 * k, 60 * k, 58 * k);
    }

    /// <summary>Stirn eines gespaltenen Scheits: flache Jahresringe, vom Mark her Trockenrisse, grau angelaufen.</summary>
    private static Texel SplitEnd(int x, int y)
    {
        double px = x + 0.5 - 16, py = y + 0.5 + 12, r = System.Math.Sqrt(px * px * 0.8 + py * py) + Value(6251, x + 0.5, y + 0.5, 8) * 0.8;
        double k = 1 + (r % 3 < 1 ? -0.14 : 0.05) + (Hashing.Unit(6252, x, y, 1) - 0.5) * 0.12 + Fbm(6253, x + 0.5, y + 0.5, 16) * 0.2;
        if (Hashing.Unit(6252, (int)(System.Math.Atan2(px, py) * 14), (int)r / 7, 2) < 0.13) k -= 0.22;
        return Faded((156, 126, 90), k, Fbm(6254, x + 0.5, y + 0.5, 8) * 0.6);
    }

    /// <summary>Gestapeltes Feuerholz von vorn: runde Stirnseiten, versetzt übereinander, mit Jahresringen, dunkler Rinde und Lücken dazwischen.</summary>
    private static Texel StackedEnds(int x, int y)
    {
        int row = y / 8, shifted = Wrap(x + (row & 1) * 4, 32), log = shifted / 8;
        double own = Hashing.Unit(6261, log, row, 1), u = shifted % 8 - 3.5 + (Hashing.Unit(6261, log, row, 2) - 0.5) * 0.9, v = y % 8 - 3.5 + (Hashing.Unit(6261, log, row, 3) - 0.5) * 0.7;
        double r = System.Math.Sqrt(u * u + v * v) + Value(6262, x + 0.5, y + 0.5, 4) * 0.35, k = 1 + (Hashing.Unit(6262, x, y, 1) - 0.5) * 0.16;
        if (r > 4.3) return Rgb(54 * k, 43 * k, 34 * k);
        if (r > 3.4) return Rgb((96 - v * 5) * k, (75 - v * 4) * k, (56 - v * 3) * k);
        k += (own - 0.5) * 0.34 + (r % 1.7 < 0.7 ? -0.12 : 0.05) - v * 0.02;
        if (own < 0.6 && System.Math.Abs(u * (own - 0.3) * 3 + v) < 0.6 && u > 0) k -= 0.24; // Trockenriss
        return Faded((160, 128, 90), k, own * 0.3);
    }

    /// <summary>Feuchtes Laub und Krümel am Boden.</summary>
    private static Texel LeafLitter(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(6271, px, py, 4);
        double own = Hashing.Unit(6271, id, 0, 1), k = 0.88 + (own - 0.5) * 0.42 + System.Math.Clamp((cy - py) * 0.05, -0.12, 0.12) + (d2 - d1 < 0.5 ? -0.24 : 0) + (Hashing.Unit(6272, x, y, 1) - 0.5) * 0.12;
        return own < 0.25 ? Rgb(104 * k, 92 * k, 62 * k) : Rgb(98 * k, 77 * k, 55 * k);
    }

    /// <summary>Stöcke kreuz und quer über <paramref name="under"/>, mit Schatten an der Unterseite.</summary>
    private static Texel SticksOver(int seed, int x, int y, Texel under)
    {
        for (int i = 3; i < 7; i++)
        {
            var (a, b, _) = StalkWays[i];
            int q = Wrap(a * x + b * y + i * 5, 32), stick = q / 16, at = q % 16, along = Wrap((b == 2 ? x : y) + stick * 13 + i * 7, 32);
            if (at > 5 || Hashing.Unit(seed, stick, i, 1) < 0.34 || along < 5) continue;
            if (at == 5) return Shaded(under, 0.68);
            double k = 1 + (0.16 - at * 0.085) + (Hashing.Unit(seed, along / 5, stick * 8 + i, 2) - 0.5) * 0.2 + (Hashing.Unit(seed, x, y, 3) - 0.5) * 0.1;
            if (along == 5 || along == 31) k += 0.2; // frisch gebrochenes Ende
            return Rgb(112 * k, 88 * k, 64 * k);
        }
        return under;
    }
}
