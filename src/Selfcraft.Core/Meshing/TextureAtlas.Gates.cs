using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Falltüren und Tore (<see cref="BlockRegistry.TileGate0"/>): Holz, geschmiedetes Eisen und Stahl, dahinter die Symbole, aus
/// den Modellen gezeichnet.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly Dictionary<int, Texel[]> GateIcons = new();

    private static Texel? GateTexel(int tile, int x, int y)
    {
        switch (tile - BlockRegistry.TileGate0) // Reihenfolge wie in Blocks.Gates.cs
        {
            case 0: return GateTimber(8101, x, y, (134, 99, 62), 8);
            case 1: return GateTimber(8101, y, x, (134, 99, 62), 8);
            case 2: return GateEnd(x, y);
            case 3: return GateIron(x, y);
            case 4: return GatePlate(x, y);
            case 5: return GateTimber(8131, x, y, (98, 70, 45), 32);
            case 6: return GateTimber(8131, y, x, (98, 70, 45), 32);
            case 7: return GateTimber(8141, x, y, (156, 129, 92), 32);
            case 8: return GateTimber(8141, y, x, (156, 129, 92), 32);
            case 9: return GateSlat(x, y);
            case 10: return GateCase(x, y);
            case 11: return GateTrack(x, y);
            case 12: return GateRubber(x, y);
        }
        int n = tile - BlockRegistry.TileGateIcon0;
        if (n < 0 || n >= BlockRegistry.GateItemIds.Length) return null;
        lock (GateIcons)
        {
            if (!GateIcons.TryGetValue(n, out var icon)) GateIcons[n] = icon = DrawRayIcon(Models.GateItem(BlockRegistry.GateItemIds[n]), (0.5f, 0.55f, 0.67f), 0.95f);
            return icon[y * TileSize + x];
        }
    }

    /// <summary>
    /// Behauenes, verwittertes Holz: je Brett (<paramref name="board"/> Bildpunkte breit) ein eigener Ton, Fasern, die sich um einen Ast
    /// biegen, flache Beilspuren quer und dunkle Trockenrisse.
    /// </summary>
    private static Texel GateTimber(int seed, int along, int across, (int R, int G, int B) c, int board)
    {
        int plank = across / board;
        double x = along + 0.5, y = across + 0.5;
        // ein Ast je Brett: die Fasern weichen ihm aus
        double kx = Hashing.Unit(seed, plank, 7, 1) * 32, ky = plank * board + board * (0.35 + 0.3 * Hashing.Unit(seed, plank, 7, 2));
        double dx = x - kx;
        dx -= 32 * System.Math.Round(dx / 32);
        double dy = y - ky, knot = System.Math.Sqrt(dx * dx * 0.45 + dy * dy * 1.6);
        double bend = dy / (1 + knot * knot * 0.35) * 1.4;
        double line = y + Value(seed + 1, x, y, 16) * 1.3 + bend;
        int fibre = Wrap((int)System.Math.Floor(line * 1.5), 48);
        double tone = (Hashing.Unit(seed, plank, 0, 3) - 0.5) * 22 + (Hashing.Unit(seed, fibre, plank, 4) - 0.5) * 24 + Value(seed + 2, x, y, 8) * 7;
        tone += System.Math.Sin((x + Value(seed + 3, x, y, 8) * 3) * System.Math.PI / 8) * 3.5; // Beilspuren
        tone += (Hashing.Unit(seed, along, across, 5) - 0.5) * 7;
        if (Hashing.Unit(seed, along / 5, fibre, 6) < 0.05) tone -= 24; // Riss
        if (knot < 1.5) return Rgb(c.R * 0.5 + tone * 0.4, c.G * 0.46 + tone * 0.35, c.B * 0.42 + tone * 0.3);
        if (knot < 2.4) tone -= 14;
        double grey = Fbm(seed + 4, x, y, 16) * 0.35; // Wetter macht es grau
        double r = c.R + tone, g = c.G + tone * 0.86, b = c.B + tone * 0.68, mean = (r + g + b) / 3;
        grey = System.Math.Clamp(grey, 0, 0.35);
        return Rgb(r + (mean - r) * grey, g + (mean - g) * grey, b + (mean - b) * grey);
    }

    /// <summary>Stirnholz mit schrägen Jahresringen und Sägespuren.</summary>
    private static Texel GateEnd(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double d = System.Math.Abs((px + 5) % 16 - 8) * 0.8 + System.Math.Abs((py + 3) % 16 - 8) + Value(8111, px, py, 8) * 0.8;
        double v = (Hashing.Unit(8112, x, y, 1) - 0.5) * 9 + (y % 4 == 0 ? -5 : 0);
        return d % 2.6 < 1 ? Rgb(106 + v, 76 + v, 47 + v * 0.8) : Rgb(146 + v, 110 + v, 71 + v * 0.8);
    }

    /// <summary>Geschmiedetes Eisen: dunkles Grau mit Hammerschlägen, an ihren Rändern ein Glanz, hier und da Flugrost.</summary>
    private static Texel GateIron(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(8121, px, py, 4);
        double v = (Hashing.Unit(8122, id, 0, 1) - 0.5) * 12 + (Hashing.Unit(8123, x, y, 1) - 0.5) * 6;
        v += System.Math.Clamp((cx - px + (cy - py)) * 3, -8, 11);
        if (d2 - d1 < 0.5) v -= 7;
        if (Fbm(8124, px, py, 8) > 0.6) return Rgb(94 + v, 68 + v * 0.75, 52 + v * 0.55);
        return Rgb(68 + v, 70 + v, 76 + v);
    }

    /// <summary>Platte der Eisenluke: ruhiges, dunkles Schmiedeeisen, flach gehämmert; die Schläge sind nur zu ahnen, damit die Bänder darauf wirken.</summary>
    private static Texel GatePlate(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (_, _, id, cx, cy) = Cells(8125, px, py, 4);
        double v = (Hashing.Unit(8126, id, 0, 1) - 0.5) * 4 + (Hashing.Unit(8127, x, y, 1) - 0.5) * 3 + Value(8128, px, py, 16) * 3;
        v += System.Math.Clamp((cx - px + (cy - py)) * 1.3, -4, 4); // jede Delle fängt oben links etwas Licht
        return Rgb(75 + v, 77 + v, 82 + v);
    }

    /// <summary>Verzinkter Stahl der Lamellen, je acht Bildpunkte hoch: oben ein Glanz, zur Fuge hin dunkler; feine Striche längs und matte Wolken.</summary>
    private static Texel GateSlat(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (y % 8) switch { 0 => 8, 1 => 20, 2 => 11, 3 => 4, 4 => -1, 5 => -7, 6 => -17, _ => -44 };
        v += (Hashing.Unit(8151, y, 0, 1) - 0.5) * 6 + Value(8152, px, py, 16) * 8 + (Hashing.Unit(8153, x / 4, y, 2) - 0.5) * 5;
        if (Fbm(8154, px, py, 8) > 0.62) return Rgb(136 + v, 124 + v * 0.9, 112 + v * 0.8); // Anflug von Rost
        return Rgb(134 + v, 140 + v, 147 + v);
    }

    /// <summary>Lackiertes Blech des Kastens: gedecktes Graugrün, an Kratzern kommt der Stahl hervor.</summary>
    private static Texel GateCase(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(8161, px, py, 16) * 6 + (Hashing.Unit(8162, x, y, 1) - 0.5) * 5;
        double worn = Fbm(8163, px, py, 8);
        if (worn > 0.66) return Rgb(126 + v, 124 + v, 118 + v);
        if (worn > 0.6) return Rgb(104 + v, 78 + v, 58 + v);
        return Rgb(84 + v, 98 + v, 92 + v);
    }

    /// <summary>Schiene: dunkler Stahl mit einer blank gelaufenen Spur und altem Fett.</summary>
    private static Texel GateTrack(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(8171, x, y / 4, 1) - 0.5) * 11 + Fbm(8172, px, py, 8) * 12 + (Hashing.Unit(8173, x, y, 1) - 0.5) * 5;
        return Rgb(76 + v, 79 + v, 85 + v);
    }

    /// <summary>Gummileiste: fast schwarz, staubig, mit zwei Rillen.</summary>
    private static Texel GateRubber(int x, int y)
    {
        double v = (Hashing.Unit(8181, x, y, 1) - 0.5) * 8 + Value(8182, x + 0.5, y + 0.5, 8) * 5 + (y % 4 == 1 ? -8 : 0);
        return Rgb(46 + v, 45 + v, 46 + v);
    }
}
