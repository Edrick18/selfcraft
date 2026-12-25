using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Industrie: Oberflächen der Gruppe „Lorenbahn“ (Kacheln 0–63 der Gruppe, keine Symbole).</summary>
public static partial class TextureAtlas
{
    /// <summary>Alles Holz und Eisen ist so gemalt, dass Maserung und Walzstriche waagerecht laufen (<see cref="ModelBox.Grain"/>).</summary>
    private static Texel? RailsTexel(int k, int x, int y) => k switch
    {
        Rails.TileBallast => Ballast(x, y),
        Rails.TileSleeper => GateTimber(9401, x, y, (92, 74, 57), 16),
        Rails.TileSleeperEnd => Rings(9405, x, y, (112, 92, 70), (72, 57, 44)),
        Rails.TileRunning => RunningFace(x, y),
        Rails.TileRust => Rolled(9415, x, y, RustLook with { Body = (112, 78, 58), Dull = (84, 65, 55) }, 0, 0.6),
        Rails.TileSpike => Beaten(9419, x, y, IronLook with { Body = (76, 72, 69), Dull = (60, 56, 54), Crusted = 0.16 }, 0, 0.4),
        Rails.TileRubble => Rubble(x, y),
        Rails.TileBeam => GateTimber(9431, x, y, (128, 101, 72), 16),
        Rails.TileBeamEnd => Rings(9435, x, y, (150, 122, 88), (100, 78, 54)),
        Rails.TileStrap => Beaten(9441, x, y, IronLook with { Crusted = 0.06 }),
        Rails.TilePlank => Board(9445, x, y, (134, 110, 82), 7),
        Rails.TileBoard => HaltBoard(x, y),
        Rails.TileWhite => Lacquer(9455, x, y, (206, 202, 190), 0.3),
        Rails.TileRed => Lacquer(9459, x, y, (158, 52, 42), 0.3),
        Rails.TileWeight => Casting(9463, x, y, CastLook),
        Rails.TileBright => Rolled(9467, x, y, IronLook with { Body = (118, 118, 117), Dull = (94, 94, 94) }),
        _ => k >= 32 ? WagonsTexel(k, x, y) : null, // Fahrzeuge: TextureAtlas.Wagons.cs
    };

    /// <summary>
    /// Lauffläche der Schiene: blank gefahrener Stahl, ein mittleres, leicht warmes Grau. Die Räder ziehen feine Riefen längs hinein; wo sie kaum tragen,
    /// bleiben matte, dunklere Flecken. Heller darf die Fläche nicht sein, sonst leuchtet die Spur in der Sonne fast weiß.
    /// </summary>
    private static Texel RunningFace(int along, int across)
    {
        const int seed = 9411;
        double x = along + 0.5, y = across + 0.5;
        int run = Wrap(along + (int)(Hashing.Unit(seed, across, 0, 5) * 32), 32) / 8;
        double groove = Hashing.Unit(seed, across, run, 7), light = MetalGrain(seed, along, across) * 0.55 + Value(seed + 12, x, y, 16) * 6;
        light += groove < 0.28 ? -15 : groove > 0.8 ? 11 : 0;
        double matt = System.Math.Clamp((Value(seed + 13, x, y, 8) + (Hashing.Unit(seed, along, across, 3) - 0.5) * 0.35 - 0.42) * 3, 0, 0.8);
        return MetalLit(Blend((133, 131, 127), (103, 99, 94), matt), light);
    }

    /// <summary>Gleisschotter: kantig gebrochene graue Steine, dicht an dicht, dazwischen dunkle Lücken und etwas Rost vom Eisen darüber.</summary>
    private static Texel Ballast(int px, int py)
    {
        const int seed = 9471;
        double x = px + 0.5, y = py + 0.5, wx = x + Value(seed + 1, x, y, 4) * 0.9, wy = y + Value(seed + 2, x, y, 4) * 0.9;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double grit = Hashing.Unit(seed, px, py, 3) - 0.5, own = Hashing.Unit(seed, id, 0, 4);
        if (d2 - d1 < 0.55) return Tone((74, 69, 64), grit * 14);
        double light = System.Math.Clamp((cx - wx + (cy - wy)) * 8, -15, 18) + (own - 0.5) * 34 + grit * 13;
        double pick = Hashing.Unit(seed, id, 1, 4);
        return Tone(pick < 0.4 ? (128, 124, 119) : pick < 0.72 ? (112, 109, 107) : pick < 0.9 ? (131, 120, 105) : (122, 98, 80), light);
    }

    /// <summary>Trocken gesetzte Bruchsteine unter der Steigung.</summary>
    private static Texel Rubble(int px, int py)
    {
        const int seed = 9481;
        double x = px + 0.5, y = py + 0.5, wx = x + Value(seed + 1, x, y, 8) * 1.4, wy = (y + Value(seed + 2, x, y, 8) * 1.2) * 2;
        // flache Steine: die Zellen sind halb so hoch wie breit
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double grit = Hashing.Unit(seed, px, py, 3) - 0.5, own = Hashing.Unit(seed, id, 0, 4), pick = Hashing.Unit(seed, id, 1, 4);
        if (d2 - d1 < 1) return Tone((70, 65, 59), grit * 12);
        double light = System.Math.Clamp((cy - wy) * 4 + (cx - wx) * 1.5, -16, 17) + (own - 0.5) * 26 + grit * 15 + Fbm(seed + 5, x, y, 8) * 9;
        return Tone(pick < 0.45 ? (124, 119, 112) : pick < 0.8 ? (108, 105, 102) : (128, 114, 96), light);
    }

    /// <summary>
    /// Haltetafel: weiß emailliert mit schwarzem H, in jeder Viertelkachel einmal (8 × 16 Bildpunkte). Der dunkle Rand ist das Blech dahinter; gemalt
    /// nähme er der schmalen Tafel das Weiß, und sie sähe aus ein paar Blöcken Entfernung schwarz aus.
    /// </summary>
    private static Texel HaltBoard(int px, int py)
    {
        int x = px & 7, y = py & 15;
        bool black = x is 2 or 5 && y is >= 3 and <= 12 || y is 7 or 8 && x is >= 2 and <= 5;
        return black ? Lacquer(9455, px, py, (44, 43, 43), 0.05) : Lacquer(9455, px, py, (236, 232, 218), 0.05);
    }
}
