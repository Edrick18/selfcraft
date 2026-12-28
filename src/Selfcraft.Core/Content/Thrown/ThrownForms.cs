using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Thrown;

/// <summary>Kacheln (32 × 32) und Körper der Wurfsachen: eigene Entwürfe.</summary>
internal static class ThrownForms
{
    public const int Leather = 0, Twine = 1, Clay = 2, Reed = 3, Bees = 4, Snow = 5, Stone = 6, Straw = 7, StrawDark = 8, Wood = 9, Rope = 10, Rock = 11, Hole = 12, CrudeArrowIcon = 13, BoneArrowIcon = 14,
        ScrewCopper = 15, ScrewCopperDark = 16, TileCount = 17; // die dunkle Kachel folgt der hellen (Models.ScrewLift)

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index is CrudeArrowIcon or BoneArrowIcon) return ArrowIcon(x, y, index == BoneArrowIcon);
        double n = Noise(x, y, index), soft = Noise(x / 4, y / 4, index + 7);
        var c = index switch
        {
            Leather => Shade(0x8A5A34, 0.82 + 0.2 * soft + 0.1 * n),
            Twine => Shade(0xD2C091, (x + y) / 3 % 2 == 0 ? 0.75 + 0.15 * n : 0.95 + 0.12 * n),
            Clay => Shade(0xB4754E, 0.82 + 0.16 * soft + 0.12 * n),
            Reed => Shade(0xA9A255, x % 5 == 0 ? 0.65 : 0.85 + 0.2 * n),
            Bees => Noise(x / 4, y / 4, 33) > 0.45 ? Shade((x / 2) % 2 == 0 ? 0xE5B22C : 0x2E2416, 0.85 + 0.2 * n) : Shade(0x3A2C18, 0.8 + 0.3 * n),
            Snow => Shade(0xE8EEF4, 0.9 + 0.08 * soft + 0.04 * n),
            Stone => Shade(0x7E7C77, 0.75 + 0.3 * soft + 0.15 * n),
            Straw => Shade(0xD1B35A, Noise(x, y / 8, 5) > 0.6 ? 0.78 + 0.1 * n : 0.95 + 0.15 * n),
            StrawDark => Shade(0xA8893C, Noise(x, y / 8, 9) > 0.55 ? 0.75 + 0.1 * n : 0.95 + 0.15 * n),
            Wood => Shade(0x8A6437, x % 7 == 0 ? 0.72 : 0.9 + 0.14 * n),
            Rope => Shade(0xB49A6A, (x + 2 * y) / 4 % 2 == 0 ? 0.72 + 0.14 * n : 0.95 + 0.14 * n),
            Rock => Shade(0x8D8A84, 0.78 + 0.28 * soft + 0.12 * n),
            ScrewCopper => Shade(0xC8845A, (y % 8 == 0 ? 0.74 : 0.9) + 0.14 * soft + 0.08 * n),
            ScrewCopperDark => Shade(0x7E4C36, (x % 8 == 0 ? 0.78 : 0.92) + 0.12 * soft + 0.08 * n),
            _ => Shade(0x2A2622, 0.85 + 0.2 * n),
        };
        return (c.R, c.G, c.B, 255);
    }

    /// <summary>Ein Pfeil von links unten nach rechts oben: Holzschaft, Spitze aus Feuerstein oder Knochen; der Knochenpfeil ist befiedert.</summary>
    private static (byte R, byte G, byte B, byte A) ArrowIcon(int x, int y, bool bone)
    {
        double along = (x + 0.5 - 16 + (16 - y - 0.5)) / System.Math.Sqrt(2), across = (x + 0.5 - 16 - (16 - y - 0.5)) / System.Math.Sqrt(2);
        double side = System.Math.Abs(across);
        int color = 0;
        if (along is > -16 and < 9 && side < 1.3) color = 0x8A6437;
        if (along is >= 9 and < 17 && side < 4.2 * (17 - along) / 8) color = bone ? 0xE6DCC0 : 0x55565C;
        if (along is >= 7.5 and < 10 && side < 2) color = 0xB49A6A;
        if (bone && along is > -15 and < -7 && side < 3.8 && side >= 1) color = 0xD8D2C4;
        if (color == 0) return default;
        var c = Shade(color, (across < 0 ? 1.12 : 0.88) * (0.94 + 0.12 * Noise(x, y, 51)));
        return (c.R, c.G, c.B, 255);
    }

    private static (byte R, byte G, byte B) Shade(int rgb, double f) =>
        ((byte)System.Math.Clamp((rgb >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb & 255) * f, 0, 255));

    private static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) % 1024 / 1023.0;
        }
    }

    /// <summary>Der Körper eines Wurf- oder Fahrtgegenstands; null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? Form(ushort id, int tiles)
    {
        int leather = tiles + Leather, twine = tiles + Twine, clay = tiles + Clay, reed = tiles + Reed, bees = tiles + Bees, snow = tiles + Snow,
            stone = tiles + Stone, straw = tiles + Straw, dark = tiles + StrawDark, wood = tiles + Wood, rope = tiles + Rope, rock = tiles + Rock, hole = tiles + Hole;
        if (id == ThrownItems.Sling)
            return
            [
                new(5, 1, 6.5f, 11, 3, 9.5f, leather),                                  // Tasche
                new(4.5f, 2.5f, 6.8f, 5.6f, 4.2f, 9.2f, leather), new(10.4f, 2.5f, 6.8f, 11.5f, 4.2f, 9.2f, leather),
                new(4.6f, 4, 7.6f, 5.4f, 13, 8.4f, twine, RotZ: -10, Ox: 5, Oy: 4, Oz: 8), new(10.6f, 4, 7.6f, 11.4f, 13, 8.4f, twine, RotZ: 10, Ox: 11, Oy: 4, Oz: 8),
                new(6.2f, 12.2f, 7.4f, 9.8f, 13.6f, 8.6f, twine),                        // Schlaufe
            ];
        if (id == ThrownItems.BeenadeOpen || id == ThrownItems.Beenade)
        {
            var list = new List<ModelBox>
            {
                new(5, 1, 5, 11, 9, 11, clay),
                new(4.2f, 2.5f, 6, 11.8f, 7.5f, 10, clay), new(6, 2.5f, 4.2f, 10, 7.5f, 11.8f, clay),
                new(4.8f, 4, 4.8f, 11.2f, 5.6f, 11.2f, reed),
                new(6, 9, 6, 10, 10.4f, 10, clay),
            };
            if (id == ThrownItems.BeenadeOpen) list.Add(new(6.6f, 10.3f, 6.6f, 9.4f, 10.5f, 9.4f, hole));
            else
            {
                list.Add(new(6.2f, 10.4f, 6.2f, 9.8f, 11.8f, 9.8f, reed));               // Pfropfen
                list.Add(new(4.1f, 6.2f, 6.6f, 4.4f, 7.4f, 8.2f, bees)); list.Add(new(9.4f, 2.8f, 4.0f, 11, 4.2f, 4.4f, bees));
                list.Add(new(11.6f, 5.8f, 8, 11.9f, 7, 9.4f, bees));
            }
            return list;
        }
        if (id == ThrownItems.Snowball || id == ThrownItems.StoneSnowball)
        {
            var list = new List<ModelBox>
            {
                new(5, 3, 5, 11, 9, 11, snow),
                new(4.2f, 4, 6, 11.8f, 8, 10, snow), new(6, 4, 4.2f, 10, 8, 11.8f, snow), new(6, 2.2f, 6, 10, 9.8f, 10, snow),
            };
            if (id == ThrownItems.StoneSnowball)
            {
                list.Add(new(3.9f, 5, 7, 4.5f, 7, 9.2f, stone)); list.Add(new(7, 9.5f, 6.8f, 9.4f, 10.2f, 9, stone)); list.Add(new(8, 4.4f, 3.9f, 10, 6.2f, 4.5f, stone));
            }
            return list;
        }
        if (id == ThrownItems.SnowGrenade)
            return
            [
                new(4.5f, 2, 4.5f, 11.5f, 9, 11.5f, snow),
                new(3.4f, 3.2f, 5.6f, 12.6f, 7.8f, 10.4f, snow), new(5.6f, 3.2f, 3.4f, 10.4f, 7.8f, 12.6f, snow), new(5.6f, 0.9f, 5.6f, 10.4f, 10.1f, 10.4f, snow),
                new(3.2f, 4.8f, 3.2f, 12.8f, 6, 12.8f, reed),
                new(3.2f, 6.4f, 7, 3.5f, 7.6f, 8.6f, bees), new(7.4f, 4, 3.1f, 9, 5, 3.5f, bees),
            ];
        if (id == ThrownItems.StrawDummy)
            return
            [
                new(7.2f, 0, 7.2f, 8.8f, 8, 8.8f, wood),                                  // Pfahl
                new(5.5f, 0, 5.5f, 10.5f, 0.8f, 10.5f, wood),                             // Fuß
                new(5, 5, 6, 11, 11, 10, straw), new(4.8f, 6.2f, 5.8f, 11.2f, 6.9f, 10.2f, rope), new(4.8f, 9.2f, 5.8f, 11.2f, 9.9f, 10.2f, rope),
                new(1.5f, 9.4f, 7, 14.5f, 10.6f, 9, dark),                                // Arme
                new(0.8f, 9, 6.8f, 2.4f, 11, 9.2f, straw), new(13.6f, 9, 6.8f, 15.2f, 11, 9.2f, straw),
                new(6, 11.4f, 6, 10, 15, 10, straw), new(5.8f, 11.2f, 5.8f, 10.2f, 12, 10.2f, rope), // Kopf
                new(6.5f, 14.9f, 6.5f, 9.5f, 15.8f, 9.5f, dark),
            ];
        if (id == ThrownItems.StoneAnchor)
            return
            [
                new(3.5f, 0, 6, 12.5f, 3, 10, rock), new(4.5f, 3, 6.3f, 11.5f, 8, 9.7f, rock), new(5.5f, 8, 6.6f, 10.5f, 11, 9.4f, rock),
                new(6.8f, 8.2f, 6.45f, 9.2f, 10, 9.55f, hole),
                new(6.6f, 9.4f, 6, 9.4f, 10.4f, 10, rope), new(7.4f, 10.4f, 7.4f, 8.6f, 14, 8.6f, rope), new(6.6f, 13.4f, 7.2f, 9.4f, 15, 8.8f, rope),
            ];
        if (id == ThrownItems.Ratlines)
        {
            var list = new List<ModelBox> { new(3, 0, 7.6f, 4.2f, 16, 8.4f, rope), new(11.8f, 0, 7.6f, 13, 16, 8.4f, rope) };
            for (float y = 1.5f; y < 15; y += 3) list.Add(new(3.2f, y, 7.4f, 12.8f, y + 0.8f, 8.6f, rope));
            return list;
        }
        return null;
    }
}
