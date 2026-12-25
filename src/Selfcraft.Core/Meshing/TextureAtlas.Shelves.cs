using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauen und Einrichten: Oberflächen der Gruppe „Ablagen“ (Kacheln 0–63 der Gruppe, keine Symbole). Alles Holz ist waagerecht gemasert; in welche
/// Richtung es am Möbel läuft, sagt <see cref="ModelBox.Grain"/>.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ShelvesTexel(int k, int x, int y) => k switch
    {
        Shelves.TilePlank => Planed(8701, x, y, (163, 121, 76), 15),
        Shelves.TileDark => Planed(8711, x, y, (122, 85, 52), 12),
        Shelves.TilePanel => Planed(8721, x, y, (146, 104, 64), 18),
        Shelves.TileEnd => Rings(8731, x, y, (150, 112, 70), (112, 78, 46)),
        Shelves.TileRough => GateTimber(8741, x, y, (172, 138, 95), 32),
        Shelves.TileRoughEnd => Rings(8751, x, y, (184, 150, 106), (140, 106, 70)),
        Shelves.TileBark => BranchBark(x, y),
        Shelves.TileBranchEnd => Rings(8771, x, y, (196, 164, 118), (150, 114, 76)),
        Shelves.TileCord => CordTurns(x, y),
        Shelves.TileIron => GateIron(Wrap(x + 13, 32), Wrap(y + 7, 32)), // wie die Beschläge der Tore, an anderer Stelle geschlagen
        Shelves.TileBrass => Metallic(8791, x, y, (186, 146, 70), 14),
        Shelves.TileCloth => Cloth(x, y),
        Shelves.TileInside => Planed(8792, x, y, (104, 73, 46), 9),
        Shelves.TileSign => Planed(8795, x, y, (196, 160, 112), 9), // ruhig gemasert, damit man die Schrift liest
        Shelves.TileScorch => Planed(8796, x, y, (74, 46, 26), 8),
        Shelves.TilePeg => Planed(8781, x, y, (190, 152, 104), 10),
        _ => null,
    };

    /// <summary>
    /// Gehobeltes Brett: eng beieinander liegende Jahresringe, die sich hier und da zu einer langen Spitze öffnen, feine Poren längs, kein Riss.
    /// </summary>
    private static Texel Planed(int seed, int x, int y, (int R, int G, int B) c, double contrast)
    {
        double px = x + 0.5, py = y + 0.5;
        // Spitzen der Maserung: der Abstand zur Mitte des Bretts wächst zu den Enden hin
        double along = System.Math.Sin((px + 32 * Hashing.Unit(seed, 0, 0, 1)) * System.Math.PI / 16);
        double line = py + Value(seed + 1, px, py, 16) * 2.6 + Value(seed + 2, px, py, 8) * 0.8 + along * 1.7;
        double ring = System.Math.Sin(line * System.Math.PI / 2.67) * 0.5 + System.Math.Sin(line * System.Math.PI / 1.6 + 1.3) * 0.28;
        double v = ring * contrast + Value(seed + 3, px, py, 16) * contrast * 0.5 + (Hashing.Unit(seed + 4, x, y, 1) - 0.5) * 5;
        if (Hashing.Unit(seed + 5, x / 4, y, 1) < 0.07) v -= contrast * 0.7; // Poren
        return Rgb(c.R + v, c.G + v * 0.86, c.B + v * 0.66);
    }

    /// <summary>Stirnholz: Bögen von Jahresringen um einen Kern neben der Kachel, mit feinen Trockenrissen.</summary>
    private static Texel Rings(int seed, int x, int y, (int R, int G, int B) light, (int R, int G, int B) dark)
    {
        double px = x + 0.5, py = y + 0.5, dx = px - 16, dy = py - 16;
        double r = System.Math.Sqrt(dx * dx + dy * dy) + Value(seed, px, py, 8) * 0.9;
        double t = 0.5 + 0.5 * System.Math.Sin(r * System.Math.PI / 1.45), v = (Hashing.Unit(seed + 1, x, y, 1) - 0.5) * 9;
        t *= t;
        if (Hashing.Unit(seed + 2, (int)(System.Math.Atan2(dy, dx) * 9), 0, 1) < 0.08 && r > 5) v -= 16;
        return Rgb(light.R + (dark.R - light.R) * t + v, light.G + (dark.G - light.G) * t + v, light.B + (dark.B - light.B) * t + v * 0.8);
    }

    /// <summary>Rinde eines dünnen Asts, waagerecht: glatt, graubraun, mit helleren Korkstreifen quer und kleinen Astnarben.</summary>
    private static Texel BranchBark(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(8761, px * 0.5, py, 8) * 9 + Fbm(8762, px, py, 8) * 11 + (Hashing.Unit(8763, x, y, 1) - 0.5) * 8;
        if (Hashing.Unit(8764, x, y / 3, 1) < 0.09) v += 17; // Korkwarzen quer zum Ast
        if (Hashing.Unit(8765, x / 6, y, 1) < 0.08) v -= 19; // Risse längs
        var (d1, _, id, _, _) = Cells(8766, px, py, 16);
        if (Hashing.Unit(8767, id, 0, 1) < 0.6)
        {
            if (d1 < 1.3) v -= 26; // Narbe, wo ein Zweig saß
            else if (d1 < 2.3) v += 13;
        }
        return Rgb(108 + v, 86 + v * 0.92, 64 + v * 0.8);
    }

    /// <summary>Weinroter Wollstoff in Köperbindung, mit einem Hauch Falten.</summary>
    private static Texel Cloth(int x, int y)
    {
        double v = (Wrap(x + y, 4) < 2 ? 7 : -7) + (Hashing.Unit(8793, x, y, 1) - 0.5) * 18 + Fbm(8794, x + 0.5, y + 0.5, 16) * 12;
        return Rgb(112 + v, 54 + v * 0.55, 52 + v * 0.55);
    }

    /// <summary>Schnur in engen, leicht schrägen Windungen.</summary>
    private static Texel CordTurns(int x, int y)
    {
        double t = Wrap(y * 4 + x, 16) / 16.0, round = System.Math.Sin(t * System.Math.PI);
        double v = (round - 0.55) * 52 + (Hashing.Unit(8772, x, y, 1) - 0.5) * 14 + Value(8773, x + 0.5, y + 0.5, 8) * 7;
        if (Wrap(x * 2 + y * 3, 7) == 0) v -= 10; // Drall
        return Rgb(176 + v, 150 + v * 0.95, 104 + v * 0.8);
    }
}
