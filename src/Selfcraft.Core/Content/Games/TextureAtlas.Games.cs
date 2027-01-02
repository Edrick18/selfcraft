using T = Selfcraft.Core.Content.GameTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Oberflächen des Pakets Games (<see cref="Content.GameTiles"/>), 32 × 32.</summary>
public static partial class TextureAtlas
{
    internal static Texel GameTexel(int k, int x, int y)
    {
        int seed = 14500 + k * 29;
        double n = Speck(seed, x, y, 1), soft = Value(seed + 1, x + 0.5, y + 0.5, 8);
        double grain = Value(seed + 2, x * 1.6 + Value(seed + 3, x * 0.2, y * 0.35, 6) * 2, y * 0.18, 4); // Maserung längs Y
        switch (k)
        {
            case T.Maple: return LsTone(222, 190, 140, 1 + grain * 0.12 + n * 0.025);
            case T.Ebony: return LsTone(62, 42, 34, 1 + grain * 0.22 + n * 0.04);
            case T.Light: return LsTone(224, 196, 148, 1 + grain * 0.1 + n * 0.02);
            case T.Dark: return LsTone(118, 72, 44, 1 + grain * 0.18 + n * 0.03);
            case T.Walnut: return LsTone(92, 58, 38, 1 + grain * 0.2 + n * 0.04);
            case T.Felt: return LsTone(40, 88, 62, 1 + n * 0.09 + soft * 0.06);
            case T.Red: return LsTone(138, 46, 36, 1 + n * 0.06 + soft * 0.1);
            case T.Cream: return LsTone(214, 190, 150, 1 + n * 0.05 + soft * 0.08);
            case T.Bone: return LsTone(236, 228, 206, 1 + n * 0.02 + soft * 0.04);
            case T.Coil: // Halme nebeneinander, im Abstand mit Schnur umwickelt
            {
                double straw = Value(seed + 4, x * 0.35, y * 1.9, 3);
                bool bind = (x + y / 8 * 5) % 16 < 2;
                return bind ? LsTone(150, 104, 54, 1 + n * 0.08) : LsTone(214, 176, 92, 1 + straw * 0.2 + n * 0.08 + (y % 8 == 0 ? -0.22 : 0));
            }
            case T.Straw: // abgeschnittene Halme
                return n > 0.3 ? LsTone(150, 114, 54, 1) : LsTone(210, 172, 92, 1 + n * 0.22 + soft * 0.12);
            case T.RingWhite or T.RingBlack or T.RingBlue or T.RingRed or T.RingGold: // mit dem Pinsel, das Stroh oder Holz darunter zeichnet sich ab
            {
                var (r, g, b) = k switch { T.RingWhite => (230, 224, 206), T.RingBlack => (44, 42, 42), T.RingBlue => (58, 112, 158), T.RingRed => (184, 48, 38), _ => (230, 186, 54) };
                double ridge = Value(seed + 4, x * 0.3, y * 1.7, 3);
                return LsTone(r, g, b, 1 + ridge * 0.13 + n * 0.06 + soft * 0.06);
            }
            case T.EndGrain: // Jahresringe um die Mitte, feine Risse nach außen
            {
                double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy) + Value(seed + 5, x, y, 9) * 1.4, turn = System.Math.Atan2(dy, dx);
                double ring = System.Math.Sin(d * 2.1);
                bool crack = d > 5 && System.Math.Abs(System.Math.Sin(turn * 2.5 + 0.7)) < 0.045 * (d / 9);
                return crack ? LsTone(104, 74, 44, 1) : LsTone(196, 156, 104, 1 + ring * 0.1 + n * 0.05 + (d > 15 ? -0.1 : 0));
            }
            case T.Boards: // acht schmale Dielen, geölt
            {
                int plank = x / 4;
                double tone = Gen.Hashing.Unit(seed, plank, 0, 3) * 0.16 - 0.08, run = Value(seed + 7 + plank, x * 1.5, y * 0.14, 4);
                return LsTone(206, 158, 98, 1 + tone + run * 0.12 + n * 0.02 + (x % 4 == 0 ? -0.2 : 0));
            }
            case T.Resin: // dunkelrot marmoriert
            {
                double vein = System.Math.Abs(Value(seed + 8, x + soft * 9, y + soft * 7, 9));
                return LsTone(118, 24, 30, 1 + soft * 0.3 + n * 0.04 + System.Math.Max(0, 0.16 - vein) * 2.2);
            }
            case T.PinWood: return LsTone(238, 222, 190, 1 + grain * 0.06 + n * 0.015);
            case T.PinRed: return LsTone(186, 38, 34, 1 + n * 0.03 + soft * 0.05);
            case T.Rubber: return LsTone(52, 50, 50, 1 + n * 0.1 + soft * 0.08 + (x % 8 == 0 ? -0.18 : 0));
            case T.Slate: // abgewischte Kreide in Schlieren
                return LsTone(58, 66, 66, 1 + n * 0.05 + soft * 0.08 + System.Math.Max(0, Value(seed + 9, x * 0.25, y * 1.1, 5)) * 0.16);
            default: return LsTone(188, 170, 130, 1 + n * 0.08 + ((x + y) % 4 < 2 ? 0.1 : -0.12));
        }
    }
}
