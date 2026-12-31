using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using EarthTiles = Selfcraft.Core.World.Earthen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauen mit Erde (<see cref="Earthen"/>): verdichtete Erde aus flach gedrückten Klumpen, gestampfte Erde in Lagen, Kalkerde fahl mit weißen Sprenkeln. Der Verlauf der Lagen
/// ist in allen Abwandlungen gleich, darum laufen sie von Block zu Block weiter; Körner, Steinchen und Flecken wechseln. Dahinter die Kacheln des Erddachs und des Stampfers.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? EarthenTexel(int k, int x, int y) => k switch
    {
        < EarthTiles.TileVaried => EarthTexel(k, 0, x, y),
        < EarthTiles.TileMore + 2 * EarthTiles.TileVaried => EarthTexel((k - EarthTiles.TileMore) / 2, (k - EarthTiles.TileMore) % 2 + 1, x, y),
        EarthTiles.TileSod => SodCover(x, y),
        EarthTiles.TileSodEdge => SodEdge(x, y),
        EarthTiles.TileStalks => Stalks(x, y),
        EarthTiles.TileTufts => Tufts(x, y),
        EarthTiles.TileUnder => StickLayer(x, y),
        EarthTiles.TileStick => MaulHandle(x, y) is var p ? Rgb(p.R * 0.84, p.G * 0.82, p.B * 0.8) : null,
        EarthTiles.TileStickEnd => MfMul((150, 122, 88), 1 + Fbm(12460, x + 0.5, y + 0.5, 8) * 0.3 + (Hashing.Unit(12461, x, y, 1) - 0.5) * 0.24),
        EarthTiles.TileMaul => MaulWood(x, y),
        EarthTiles.TileMaulEnd => MaulEnd(x, y),
        EarthTiles.TileHandle => MaulHandle(x, y),
        EarthTiles.TileRammer => ModelIconPixel(EarthTiles.Tile(k), x, y),
        _ => null,
    };

    private static readonly (int R, int G, int B) DarkEarth = (122, 97, 75), LightEarth = (172, 145, 111);

    private static Texel EarthTexel(int k, int variant, int px, int py)
    {
        int seed = 12100 + k * 40 + variant * 7919;
        double x = px + 0.5, y = py + 0.5;
        return k switch
        {
            EarthTiles.TilePacked => PackedEarth(seed, x, y, DarkEarth, sandy: false),
            EarthTiles.TilePackedLight => PackedEarth(seed, x, y, LightEarth, sandy: true),
            EarthTiles.TileLime => LimedEarth(seed, x, y),
            EarthTiles.TileTop => TampedTop(seed, x, y, (112, 87, 67), 0),
            EarthTiles.TileTopLight => TampedTop(seed, x, y, (166, 136, 101), 0),
            EarthTiles.TileLimeTop => TampedTop(seed, x, y, (190, 178, 157), 1),
            _ when k < EarthTiles.TileRammedLight => RammedLifts(seed, 12700, x, y, (EarthLayers)(k - EarthTiles.TileRammed), light: false),
            _ => RammedLifts(seed, 12740, x, y, (EarthLayers)(k - EarthTiles.TileRammedLight), light: true),
        };
    }

    /// <summary>Mit den Händen zusammengedrückt: flache Klumpen mit weichen Kanten, dazwischen feine Risse, Wurzelfäden und Steinchen. Helle Erde ist sandig, ihr Korn feiner.</summary>
    private static Texel PackedEarth(int seed, double x, double y, (int R, int G, int B) c, bool sandy)
    {
        int px = (int)x, py = (int)y;
        double wx = x + Fbm(seed + 1, x, y, 8) * 3.4, wy = y + Fbm(seed + 2, x, y, 8) * 3.4;
        var (d1, d2, id, cx, cy) = Cells(seed + 3, wx, wy, 8);
        double gap = d2 - d1, light = (Hashing.Unit(seed, id, 0, 4) - 0.5) * 20 + System.Math.Clamp(((cx - wx) + (cy - wy)) * 1.5, -9, 9);
        if (gap < 0.8) light -= 20 - gap * 9; // Fuge zwischen zwei Klumpen, nicht überall gleich tief
        else if (gap < 1.7) light += 4;
        light += Fbm(seed + 5, x, y, 16) * 9 + Grain(seed + 6, px, py) * (sandy ? 0.95 : 0.8);
        var pebble = Cells(seed + 7, x, y, 8);
        double size = 0.7 + Hashing.Unit(seed, pebble.Id, 0, 8) * 0.9;
        if (pebble.D1 < size && Hashing.Unit(seed, pebble.Id, 0, 9) < 0.24)
        {
            double lit = (pebble.Cx - x + pebble.Cy - y) * 9 + (Hashing.Unit(seed, px, py, 10) - 0.5) * 8;
            return sandy ? Rgb(191 + lit, 172 + lit, 143 + lit) : Rgb(141 + lit, 125 + lit, 107 + lit);
        }
        double root = Straw(seed + 11, px, py, sandy ? 0.06 : 0.09);
        double k = 1 + light / 125;
        return Rgb(c.R * k + root * 22, c.G * k + root * 20, c.B * k + root * 12);
    }

    /// <summary>Eine Lage gestampfter Erde: Oberkante, Farbe, wie viele Steinchen darin liegen (0–1).</summary>
    private readonly record struct Lift(double Top, int R, int G, int B, double Stones = 0.15);

    private static readonly Lift[][] DarkLifts =
    [
        [new(0, 126, 99, 75), new(2.5, 105, 80, 59), new(7, 137, 107, 81), new(8.5, 116, 91, 70), new(13.5, 130, 97, 69), new(15.5, 98, 75, 56), new(20.5, 141, 113, 87), new(22, 119, 91, 67), new(27.5, 103, 79, 61)],
        [new(0, 128, 101, 77, 0.3), new(11, 98, 76, 58, 0.2), new(20, 138, 103, 74, 0.35)],
        [new(0, 124, 98, 75), new(6.5, 101, 77, 57), new(12.5, 137, 109, 82), new(19, 110, 82, 60), new(26, 130, 97, 70)],
        [new(0, 120, 94, 72, 0.1), new(10, 118, 100, 80, 1), new(16.5, 104, 80, 60, 0.1), new(25, 130, 102, 78, 0.2)],
        [new(0, 122, 96, 73)], // ohne Lagen (PlainRammed)
        [new(0, 118, 92, 70), new(3.5, 70, 54, 42), new(6, 126, 99, 76), new(10.5, 76, 58, 44), new(12, 114, 88, 66), new(17.5, 66, 51, 40), new(20.5, 129, 102, 78), new(25, 74, 57, 43), new(27, 116, 90, 68)],
        [new(0, 124, 97, 74, 0.25), new(10, 66, 51, 40, 0.15), new(17, 132, 103, 77, 0.3), new(26, 78, 60, 46, 0.15)],
    ];

    private static readonly Lift[][] LightLifts =
    [
        [new(0, 186, 155, 115), new(2.5, 162, 127, 89), new(7, 200, 173, 134), new(8.5, 176, 144, 106), new(13.5, 190, 150, 106), new(15.5, 155, 122, 86), new(20.5, 206, 181, 144), new(22, 179, 144, 104), new(27.5, 160, 131, 95)],
        [new(0, 188, 158, 119, 0.3), new(11, 158, 121, 84, 0.2), new(20, 198, 173, 136, 0.35)],
        [new(0, 184, 154, 115), new(6.5, 158, 122, 85), new(12.5, 198, 172, 134), new(19, 166, 130, 92), new(26, 190, 158, 116)],
        [new(0, 182, 151, 113, 0.1), new(10, 172, 152, 124, 1), new(16.5, 160, 126, 90, 0.1), new(25, 192, 164, 125, 0.2)],
        [new(0, 182, 152, 114)],
        [new(0, 184, 154, 115), new(3.5, 122, 92, 64), new(6, 194, 166, 127), new(10.5, 130, 98, 68), new(12, 178, 146, 106), new(17.5, 116, 87, 61), new(20.5, 200, 174, 136), new(25, 128, 97, 67), new(27, 182, 150, 111)],
        [new(0, 188, 158, 119, 0.25), new(10, 118, 89, 62, 0.15), new(17, 196, 170, 131, 0.3), new(26, 134, 102, 71, 0.15)],
    ];

    /// <summary>
    /// Gestampfte Erde: jede Schüttung mit eigener Farbe, unten dicht und dunkel, oben locker und körnig. <paramref name="common"/> gibt den Verlauf der Lagen vor, er ist in allen
    /// Abwandlungen derselbe.
    /// </summary>
    private static Texel RammedLifts(int seed, int common, double x, double y, EarthLayers layers, bool light)
    {
        int px = (int)x, py = (int)y;
        var lifts = (light ? LightLifts : DarkLifts)[(int)layers];
        if (layers == EarthLayers.FineDark) layers = EarthLayers.Fine; // gleiche Körnung wie die dünnen Lagen
        double bend = layers == EarthLayers.Wavy ? 3.6 : layers == EarthLayers.Fine ? 1.5 : 1.3;
        double v = y + Value(common + (int)layers, x, 0.5, 16) * bend + Value(common + 5 + (int)layers, x, 0.5, 8) * bend * 0.45;
        v += (Hashing.Unit(seed + 9, px, py, 1) - 0.5) * (layers == EarthLayers.Fine ? 1.2 : 0.9); // krümelige Grenzen: Erde, keine Bretter
        v -= TileSize * System.Math.Floor(v / TileSize);
        int n = lifts.Length - 1;
        while (n > 0 && lifts[n].Top > v) n--;
        var c = lifts[n];
        double height = (n + 1 < lifts.Length ? lifts[n + 1].Top : TileSize) - c.Top, deep = (v - c.Top) / height, left = height * (1 - deep);
        double tone = Grain(seed, px, py) * (0.75 + 0.35 * (1 - deep)) + Fbm(seed + 2, x, y, 16) * 8 - deep * (height > 6 ? 11 : 2);
        if (left < 1) tone -= Value(seed + 3, x, y, 4) > (layers == EarthLayers.Fine ? 0.25 : -0.35) ? layers == EarthLayers.Fine ? 11 : 15 : 2; // Stampffuge, hier und da verschmiert
        else if (v - c.Top < 1) tone += layers == EarthLayers.Fine ? 3 : 7;
        double share = c.Stones;
        var stone = Cells(seed + 7, x, y, share > 0.9 ? 4 : 8);
        double size = share > 0.9 ? 1.0 + Hashing.Unit(seed, stone.Id, 0, 8) * 0.9 : 0.6 + Hashing.Unit(seed, stone.Id, 0, 8) * 1.1;
        if (stone.D1 < size && Hashing.Unit(seed, stone.Id, 0, 9) < System.Math.Min(share, 0.82) && deep is > 0.08 and < 0.94)
        {
            double lit = (stone.Cx - x + stone.Cy - y) * 9 + (Hashing.Unit(seed, px, py, 10) - 0.5) * 9, pick = Hashing.Unit(seed, stone.Id, 0, 11);
            (double R, double G, double B) s = pick < 0.4 ? (152, 143, 130) : pick < 0.75 ? (128, 116, 103) : (164, 138, 112);
            double up = light ? 24 : 0;
            return Rgb(s.R + up + lit, s.G + up + lit, s.B + up * 0.8 + lit);
        }
        double k = 1 + tone / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Kalkerde: fahl und dicht, die Lagen nur noch blass zu ahnen, darin weiße Kalknester und wenige haarfeine Risse.</summary>
    private static Texel LimedEarth(int seed, double x, double y)
    {
        int px = (int)x, py = (int)y;
        double wx = x + Fbm(seed + 13, x, y, 8) * 2.6, wy = y + Fbm(seed + 14, x, y, 8) * 2.6;
        double tone = Grain(seed, px, py) * 0.62 + Fbm(seed + 2, x, y, 16) * 11 + Fbm(seed + 4, x, y, 4) * 6;
        var crack = Cells(seed + 15, wx, wy, 16);
        if (Value(seed + 16, x, y, 8) > 0.1 && crack.D2 - crack.D1 < 0.8) tone -= 24;
        var nest = Cells(seed + 7, x + Value(seed + 8, x, y, 4), y + Value(seed + 9, x, y, 4), 4);
        double size = 0.55 + Hashing.Unit(seed, nest.Id, 0, 8) * 1.1, pick = Hashing.Unit(seed, nest.Id, 0, 9);
        if (nest.D1 < size && pick < 0.22) return Tone((226, 219, 203), (nest.Cx - x + nest.Cy - y) * 6 + tone * 0.3);
        if (nest.D1 < size * 0.8 && pick > 0.9) return Tone((150, 137, 119), tone * 0.5);
        double k = 1 + tone / 135, warm = Fbm(seed + 18, x, y, 8) * 5;
        return Rgb((196 + warm) * k, 184 * k, (163 - warm) * k);
    }

    /// <summary>Oberseite von oben gestampft: die runden Abdrücke des Stampfers überlappen sich, jeder mit einem weichen Rand.</summary>
    private static Texel TampedTop(int seed, double x, double y, (int R, int G, int B) c, double lime)
    {
        int px = (int)x, py = (int)y;
        var (d1, d2, id, cx, cy) = Cells(seed + 3, x + Value(seed + 1, x, y, 8) * 1.2, y + Value(seed + 2, x, y, 8) * 1.2, 16);
        double tone = (Hashing.Unit(seed, id, 0, 4) - 0.5) * 10 + Grain(seed + 6, px, py) * 0.72 + Fbm(seed + 5, x, y, 8) * 8;
        double rim = d1 - 6.4 - Hashing.Unit(seed, id, 0, 5) * 1.4;
        if (System.Math.Abs(rim) < 0.9) tone += (cx - x + cy - y) > 0 ? -11 : 10; // Rand des Abdrucks: oben links Schatten, unten rechts Licht
        if (d2 - d1 < 0.8) tone -= 7;
        var pebble = Cells(seed + 7, x, y, 8);
        if (pebble.D1 < 0.7 + Hashing.Unit(seed, pebble.Id, 0, 8) * 0.7 && Hashing.Unit(seed, pebble.Id, 0, 9) < 0.26 + lime * 0.3)
            return Tone(lime > 0 ? (224, 217, 201) : (c.R + 30, c.G + 34, c.B + 36), (pebble.Cx - x + pebble.Cy - y) * 7);
        double k = 1 + tone / 125;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    // ---------------- Erddach ----------------

    /// <summary>Grobe, dunkle Erde auf dem Dach: dicke Klumpen, Wurzelfäden, dürre Halme und hier und da ein Rest Grün.</summary>
    private static Texel SodCover(int px, int py)
    {
        const int seed = 12420;
        double x = px + 0.5, y = py + 0.5, wx = x + Fbm(seed + 8, x, y, 8) * 3, wy = y + Fbm(seed + 9, x, y, 8) * 3;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double light = ((cx - wx) + (cy - wy)) * 5 + (Hashing.Unit(seed, id, 0, 2) - 0.5) * 22 + Fbm(seed + 5, x, y, 16) * 12 + Grain(seed + 6, px, py) * 0.5;
        if (d2 - d1 < 0.6) light -= 15;
        double stalk = Straw(seed + 11, px, py, 0.3), weed = Fbm(seed + 21, x, y, 8);
        if (stalk > 0) return Rgb(152 + light * 0.7, 128 + light * 0.7, 82 + light * 0.5);
        if (weed > 0.34 && Hashing.Unit(seed, px, py, 22) < 0.5) return Rgb(84 + light * 0.7, 92 + light * 0.7, 48 + light * 0.4);
        return Rgb(88 + light, 69 + light * 0.92, 52 + light * 0.8);
    }

    /// <summary>Die Erde an der Kante: krümelig abgebrochen, Wurzeln und die Enden der Halme schauen heraus.</summary>
    private static Texel SodEdge(int px, int py)
    {
        const int seed = 12440;
        double x = px + 0.5, y = py + 0.5;
        var (d1, d2, id, cx, cy) = Cells(seed, x + Value(seed + 1, x, y, 4), y + Value(seed + 2, x, y, 4), 4);
        double light = ((cx - x) + (cy - y)) * 5 + (Hashing.Unit(seed, id, 0, 2) - 0.5) * 24 + (Hashing.Unit(seed, px, py, 6) - 0.5) * 16 - (d2 - d1 < 0.6 ? 18 : 0);
        double u = Hashing.Unit(seed, px, py, 7);
        return u < 0.09 ? Rgb(160 + light * 0.5, 134 + light * 0.5, 84 + light * 0.4) : Rgb(80 + light, 62 + light * 0.92, 47 + light * 0.8);
    }

    /// <summary>Halme an der Traufe: einzeln und verschieden lang, dürr bis graugrün; dazwischen ist die Kachel durchsichtig. Zeile 0 sitzt am Dach.</summary>
    private static Texel Stalks(int px, int py)
    {
        const int seed = 12450;
        double tuft = Hashing.Unit(seed, px / 4, 0, 1), own = Hashing.Unit(seed, px, 0, 2);
        int length = own < 0.4 ? 0 : 2 + (int)(own * tuft * 11);
        if (py > length) return (120, 104, 62, 0);
        double tone = (Hashing.Unit(seed, px, 0, 3) - 0.5) * 48 + (Hashing.Unit(seed, px, py, 4) - 0.5) * 14 - py * 2;
        return Hashing.Unit(seed, px, 0, 5) < 0.28 ? Rgb(104 + tone, 110 + tone, 60 + tone * 0.6) : Rgb(158 + tone, 134 + tone * 0.94, 84 + tone * 0.7);
    }

    /// <summary>Büschel auf der Dachfläche: weit auseinander, unten voller Erde, damit sie von oben keine Striche ziehen. Zeile 0 sitzt am Boden.</summary>
    private static Texel Tufts(int px, int py)
    {
        const int seed = 12452;
        double tuft = Hashing.Unit(seed, px / 4, 0, 1), own = Hashing.Unit(seed, px, 0, 2);
        int length = tuft < 0.42 || own < 0.3 ? -1 : 2 + (int)(own * tuft * 11);
        if (py > length) return (104, 88, 56, 0);
        double tone = (Hashing.Unit(seed, px, 0, 3) - 0.5) * 40 + (Hashing.Unit(seed, px, py, 4) - 0.5) * 12, root = System.Math.Clamp(1 - py / 3.5, 0, 1) * 0.75;
        var (r, g, b) = Hashing.Unit(seed, px, 0, 5) < 0.45 ? (96 + tone, 102 + tone, 56 + tone * 0.6) : (138 + tone, 116 + tone * 0.94, 72 + tone * 0.7);
        return Rgb(r + (74 - r) * root, g + (57 - g) * root, b + (42 - b) * root);
    }

    /// <summary>Untersicht: Stöcke dicht an dicht, durch die Lücken drückt sich Erde.</summary>
    private static Texel StickLayer(int px, int py)
    {
        const int seed = 12455;
        double x = px + 0.5, y = py + 0.5, v = y + Value(seed, x, y, 16) * 0.9;
        int stick = Wrap((int)System.Math.Floor(v / 4), 8);
        double t = v / 4 - System.Math.Floor(v / 4), tone = (Hashing.Unit(seed, stick, 0, 1) - 0.5) * 30 + (Hashing.Unit(seed, px / 3, py, 2) - 0.5) * 16 + (Hashing.Unit(seed, px, py, 3) - 0.5) * 9;
        if (t > 0.78 || Value(seed + 5, x, y, 8) > 0.62) return Rgb(64 + tone * 0.6, 50 + tone * 0.5, 39 + tone * 0.4);
        tone += (0.4 - t) * 40;
        return Rgb(118 + tone, 94 + tone * 0.9, 68 + tone * 0.76);
    }

    // ---------------- Holzstampfer ----------------

    /// <summary>Der Klotz: entrindeter Stamm, Fasern der Länge nach (senkrecht), unten von der Erde dunkel, mit einem Trockenriss.</summary>
    private static Texel MaulWood(int px, int py)
    {
        const int seed = 12490;
        double x = px + 0.5, y = py + 0.5;
        int fibre = Wrap((int)System.Math.Floor(x + Value(seed, x, y, 16) * 1.3), TileSize);
        double tone = (Hashing.Unit(seed, fibre, 0, 1) - 0.5) * 26 + (Hashing.Unit(seed, fibre, py / 7, 2) - 0.5) * 16 + Value(seed + 3, x, y, 8) * 9 + (Hashing.Unit(seed, px, py, 4) - 0.5) * 8;
        if (System.Math.Abs(x - 21 - Value(seed + 5, 0.5, y, 8) * 1.4) < 0.6) tone -= 40;
        double soiled = System.Math.Clamp((y - 20 + Value(seed + 6, x, y, 8) * 5) / 12, 0, 0.75);
        double r = 156 + tone, g = 124 + tone * 0.92, b = 86 + tone * 0.78;
        return Rgb(r + (92 - r) * soiled, g + (72 - g) * soiled, b + (54 - b) * soiled);
    }

    /// <summary>Hirnholz des Klotzes: Jahresringe um die Mitte, abgestoßen und voller Erde.</summary>
    private static Texel MaulEnd(int px, int py)
    {
        const int seed = 12495;
        double x = px - 15.5, y = py - 15.5, r = System.Math.Sqrt(x * x + y * y) + Value(seed, px + 0.5, py + 0.5, 8) * 1.2;
        double tone = (System.Math.Sin(r * 1.9) > 0.35 ? -20 : 4) + (Hashing.Unit(seed, px, py, 1) - 0.5) * 18, soil = System.Math.Clamp(0.3 + Fbm(seed + 2, px + 0.5, py + 0.5, 8) * 0.8, 0, 0.8);
        return Rgb(158 + tone + (88 - 158) * soil, 126 + tone * 0.9 + (69 - 126) * soil, 88 + tone * 0.76 + (52 - 88) * soil);
    }

    /// <summary>Der Stiel: ein geschälter Ast, wo die Hände greifen glatt und dunkel.</summary>
    private static Texel MaulHandle(int px, int py)
    {
        const int seed = 12498;
        double x = px + 0.5, y = py + 0.5, tone = (Hashing.Unit(seed, px, py / 6, 1) - 0.5) * 22 + Value(seed + 2, x, y, 8) * 9 + (Hashing.Unit(seed, px, py, 3) - 0.5) * 8;
        if (Cells(seed + 4, x, y, 16) is { D1: < 1.7 } knot) return Rgb(94 + tone * 0.5 + knot.D1 * 8, 70 + tone * 0.5 + knot.D1 * 7, 47 + tone * 0.4 + knot.D1 * 5);
        return Rgb(140 + tone, 112 + tone * 0.92, 78 + tone * 0.8);
    }
}
