using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Ausführungen“ (<see cref="VariantTiles"/>): 32 × 32, nahtlos, von vornherein in ihren endgültigen Farben.</summary>
public static partial class TextureAtlas
{
    private static Texel? VariantTexel(int tile, int x, int y) => VariantTiles.IsTile(tile) ? VariantSurface(tile - BlockRegistry.TileVariants0, x, y) : null;

    /// <summary>Für das 16er-Raster genügt einer der vier feinen Punkte: Durchsichtiges ist hier überall gleich durchsichtig.</summary>
    private static Texel? VariantCoarse(int tile, int x, int y) => VariantTexel(tile, x * 2 + 1, y * 2 + 1);

    /// <summary>Holz mit Maserung längs Y: lange Fasern, dazwischen ein paar dunkle Poren.</summary>
    private static Texel Grained(int seed, int x, int y, double r, double g, double b, double depth = 0.16)
    {
        double bend = Value(seed + 5, x + 0.5, y * 0.25 + 0.5, 8) * 2.4;
        double line = System.Math.Sin((x + bend) * System.Math.PI / 4) * 0.5 + (Hashing.Unit(seed, x, y / 9, 3) - 0.5);
        double pore = Hashing.Unit(seed, x, y / 5, 4) > 0.94 ? -0.14 : 0;
        return Tone(r, g, b, 1 + line * depth + pore + Speck(seed, x, y, 0.05));
    }

    private static Texel VariantSurface(int k, int x, int y)
    {
        int seed = 11300 + k * 23;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8), wide = Value(seed + 2, x + 0.5, y + 0.5, 16);
        switch (k)
        {
            case VariantTiles.Copper: // getrieben: versetzte Hammerschläge, jeder oben hell und unten dunkel
            {
                int row = y / 8, dx = (x + row * 4) % 8 - 4, dy = y % 8 - 4;
                double dent = 1 - System.Math.Min(1, (dx * dx + dy * dy) / 16.0);
                return Tone(196, 112, 70, 0.96 + dent * dy * -0.035 + dent * 0.06 + wide * 0.06 + n * 0.05);
            }
            case VariantTiles.Tinned: return Tone(196, 198, 196, 1 + soft * 0.08 + wide * 0.06 + n * 0.05);
            case VariantTiles.CastIron: return Tone(58, 58, 61, 1 + n * 0.22 + soft * 0.1 + wide * 0.06); // körnig aus der Sandform
            case VariantTiles.Steel: // längs geschliffen
                return Tone(186, 190, 193, 1 + (Hashing.Unit(seed, x / 9, y, 1) - 0.5) * 0.12 + System.Math.Sin(x * System.Math.PI / 16) * 0.06 + n * 0.02);
            case VariantTiles.Bakelite: return Tone(40, 38, 38, 1 + soft * 0.1 + n * 0.06 + ((x + y) % 32 is >= 4 and <= 6 ? 0.24 : 0));
            case VariantTiles.Zinc: // Zinkblumen: kantige helle und dunkle Felder
            {
                double best = 99, tone = 0;
                for (int cy = -1; cy <= 4; cy++)
                    for (int cx = -1; cx <= 4; cx++)
                    {
                        int ux = (cx + 4) % 4, uy = (cy + 4) % 4;
                        double px = cx * 8 + Hashing.Unit(seed, ux, uy, 5) * 8, py = cy * 8 + Hashing.Unit(seed, ux, uy, 6) * 8, d = System.Math.Abs(x - px) + System.Math.Abs(y - py);
                        if (d < best) (best, tone) = (d, Hashing.Unit(seed, ux, uy, 7));
                    }
                return Tone(160, 166, 170, 0.92 + tone * 0.18 + n * 0.03);
            }
            case VariantTiles.Spray: return Tone(54, 128, 74, 1 + n * 0.04 + soft * 0.04);
            case VariantTiles.SprayTank: return Tone(224, 230, 222, 1 + n * 0.02 + wide * 0.04);

            case VariantTiles.Terracotta: // auf der Scheibe gedreht: feine Rillen rundum
                return Tone(186, 108, 72, 1 + (y % 4 == 0 ? -0.07 : y % 4 == 1 ? 0.04 : 0) + soft * 0.1 + wide * 0.08 + n * 0.07);
            case VariantTiles.TerraBand: // gemaltes Band: dunkle Zacken auf hellem Grund
            {
                int z = System.Math.Abs(x % 16 - 8), v = y % 16;
                bool dark = v is < 2 or > 13 || v > 3 + z && v < 7 + z;
                return dark ? Tone(70, 44, 36, 1 + n * 0.1) : Tone(214, 178, 128, 1 + n * 0.06 + soft * 0.06);
            }
            case VariantTiles.Pitch: return Tone(38, 30, 26, 1 + soft * 0.2 + n * 0.1); // Harz und Pech im Verschluss
            case VariantTiles.ChestWood: return y % 16 == 0 ? Tone(48, 32, 22, 1 + n * 0.1) : Grained(seed, y, x, 106, 72, 46); // liegende Bohlen
            case VariantTiles.IronBand: return Tone(72, 72, 77, 1 + n * 0.1 + soft * 0.12 + wide * 0.08); // geschmiedet, mit flachen Hammerspuren
            case VariantTiles.DrawerFront: return Grained(seed, y, x, 168, 104, 66, 0.1); // Kirsche, liegend gemasert
            case VariantTiles.CabinetWood: return Grained(seed, x, y, 138, 82, 52, 0.12);
            case VariantTiles.Brass: return Polished(seed, x, y, 206, 168, 84, 0.18);
            case VariantTiles.LockerPaint: return Tone(98, 116, 120, 1 + n * 0.05 + wide * 0.04 + soft * 0.02); // graugrüner Lack
            case VariantTiles.LockerVent: return y % 8 is >= 2 and <= 4 && x % 32 is >= 3 and <= 28 ? Tone(30, 36, 38, 1 + n * 0.1) : y % 8 == 5 ? Tone(132, 150, 154, 1) : Tone(98, 116, 120, 1 + n * 0.05);

            case VariantTiles.HeaterShell: return Tone(226, 220, 204, 1 + n * 0.025 + wide * 0.04);
            case VariantTiles.HeaterCoil or VariantTiles.HeaterCoilLit: // gewendelter Draht vor dunklem Blech
            {
                bool wire = (x + (y % 8 < 4 ? 0 : 2)) % 4 < 2 && y % 8 is >= 1 and <= 6;
                if (k == VariantTiles.HeaterCoil) return wire ? Tone(132, 126, 120, 1 + n * 0.1) : Tone(44, 44, 46, 1 + n * 0.1);
                return wire ? Rgb(255, 150 + n * 30, 54) : Tone(132, 46, 22, 1 + n * 0.1);
            }
            case VariantTiles.Coals or VariantTiles.CoalsLit: // Brocken mit Fugen: glühend leuchten die Fugen
            {
                double best = 99, next = 99, tone = 0;
                for (int cy = -1; cy <= 4; cy++)
                    for (int cx = -1; cx <= 4; cx++)
                    {
                        int ux = (cx + 4) % 4, uy = (cy + 4) % 4;
                        double px = cx * 8 + 1 + Hashing.Unit(seed % 2 + 40, ux, uy, 5) * 6, py = cy * 8 + 1 + Hashing.Unit(seed % 2 + 40, ux, uy, 6) * 6;
                        double d = System.Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                        if (d < best) (next, best, tone) = (best, d, Hashing.Unit(seed, ux, uy, 7));
                        else if (d < next) next = d;
                    }
                double seam = next - best;
                if (k == VariantTiles.Coals) return Tone(50, 47, 46, (seam < 1.2 ? 0.5 : 0.85 + tone * 0.4) + n * 0.14);
                if (seam < 1.6) return Rgb(255, 176 - seam * 30, 60);
                return tone > 0.45 ? Rgb(232 + n * 20, 92 + tone * 40 + n * 24, 30) : Tone(150, 70, 52, 0.7 + tone * 0.5 + n * 0.16); // dazwischen Asche
            }

            case VariantTiles.StoolHide: return Tone(150, 92, 56, 1 + n * 0.08 + soft * 0.12 + wide * 0.08);
            case VariantTiles.RockerWood: return Grained(seed, x, y, 126, 80, 46, 0.13);
            case VariantTiles.RockerCane: // Binsen, dicht verflochten: immer drei liegende, dann drei stehende Halme
            {
                bool lying = (x / 6 + y / 6) % 2 == 0;
                int across = (lying ? y : x) % 6, along = (lying ? x : y) % 6;
                return Tone(206, 172, 112, (across % 2 == 0 ? 1.04 : 0.93) - (along is 0 or 5 ? 0.12 : 0) + (lying ? 0.03 : -0.03) + n * 0.06 + wide * 0.05);
            }
            case VariantTiles.BarVinyl: return Tone(164, 38, 36, 1 + soft * 0.07 + n * 0.04 + ((x + y / 2) % 32 is >= 6 and <= 9 ? 0.16 : 0));
            case VariantTiles.BeanCloth: return Tone(64, 106, 134, Woven2(x, y, 2, 0.12) + soft * 0.1 + wide * 0.08 + n * 0.04);
            case VariantTiles.BeanSeam: return Tone(42, 72, 94, (y % 4 < 2 ? 1.16 : 0.9) + n * 0.06);
            case VariantTiles.GlassTop: return Tone(150, 196, 190, ((x + y) % 32 is >= 5 and <= 9 ? 1.16 : 0.98) + n * 0.02); // die grüne Kante einer dicken Scheibe
            case VariantTiles.Bronze: return Tone(168, 124, 66, 1 + n * 0.1 + soft * 0.12 + wide * 0.08);

            case VariantTiles.PumpPaint: return Tone(46, 84, 62, 1 + n * 0.07 + soft * 0.06 + wide * 0.05); // grüner Lack auf Guss
            case VariantTiles.ThermoScale: // Striche links und rechts der Säule, jeder vierte lang
            {
                bool tick = y % 4 == 0 && (x is >= 4 and <= 11 || x is >= 20 and <= 27) && (y % 16 == 0 || x is >= 8 and <= 23);
                return tick ? Tone(52, 44, 38, 1) : Tone(238, 230, 206, 1 + n * 0.03 + wide * 0.03);
            }
            case VariantTiles.ThermoRed: return Tone(190, 30, 30, x % 32 is >= 8 and <= 12 ? 1.25 : 1);
            case VariantTiles.Gilt: return Polished(seed, x, y, 222, 178, 70, 0.22);

            case VariantTiles.Glassfibre: return Tone(206, 186, 92, 1 + (Hashing.Unit(seed, x, y / 11, 1) - 0.5) * 0.14 + ((x + y) % 32 < 4 ? 0.14 : 0)); // durchscheinend gelb
            case VariantTiles.Carbon: // Köperbindung: schräge Stufen aus zwei Fäden
            {
                int s = (x / 4 + y / 4) % 4;
                return Tone(44, 46, 52, (s < 2 ? 1.35 : 0.8) + (s < 2 ? x % 4 : y % 4) * 0.05 + n * 0.05);
            }
            case VariantTiles.Duffel: return Tone(74, 84, 58, Woven2(x, y, 2, 0.14) + soft * 0.07 + n * 0.05);
            case VariantTiles.ToolCanvas: return Tone(176, 126, 62, Woven2(x, y, 2, 0.16) + soft * 0.08 + n * 0.05);
            case VariantTiles.CourierHide: return Tone(122, 70, 40, 1 + n * 0.07 + soft * 0.12 + wide * 0.1);
            case VariantTiles.Willow: // stehende Staken, darum versetzt geflochtene Ruten
            {
                int col = x / 8, row = y / 4;
                bool over = (col + row) % 2 == 0;
                double round = 1 - System.Math.Abs(y % 4 - 1.5) * 0.12;
                return over || x % 8 is < 2 or > 5 ? Tone(158, 112, 62, round * (over ? 1.08 : 0.84) + n * 0.1 + (Hashing.Unit(seed, col, row, 2) - 0.5) * 0.14) : Tone(122, 82, 44, round + n * 0.1);
            }
            default: return Rgb(255, 0, 255);
        }
    }
}
