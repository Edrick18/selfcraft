using System;
using System.Collections.Generic;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

// Schmuck in der Hand und am Boden: flach hingelegte Schlaufen aus kleinen Quadern, um die Mitte des Blocks.
public static partial class Models
{
    private static int JewelSwatch(JewelStuff s) => s > JewelStuff.Coral ? LateTiles.Tile(LateJewels.Surface(s)) : DecoTile(ShelfArt.Swatch0 + (int)s);

    internal static IReadOnlyList<ModelBox> JewelForm(Jewel j)
    {
        var l = new List<ModelBox>();
        int main = JewelSwatch(j.Main), accent = JewelSwatch(j.Accent);

        // eine Schlaufe aus Stücken, jedes längs der Tangente gedreht; jedes zweite einen Hauch höher, sonst flimmern die Stöße
        void Loop(float cx, float cz, float rx, float rz, float y, float tall, float wide, int parts, int tile, int other, Func<int, bool>? skip = null)
        {
            for (int i = 0; i < parts; i++)
            {
                if (skip?.Invoke(i) == true) continue;
                float a = i * MathF.Tau / parts, x = cx + rx * MathF.Cos(a), z = cz + rz * MathF.Sin(a);
                float tx = -rx * MathF.Sin(a), tz = rz * MathF.Cos(a);
                float length = MathF.Sqrt(tx * tx + tz * tz) * MathF.Tau / parts * 1.12f, lift = (i & 1) * 0.03f;
                l.Add(new ModelBox(x - length / 2, y, z - wide / 2, x + length / 2, y + tall + lift, z + wide / 2, (i & 1) == 0 ? tile : other,
                    RotY: MathF.Atan2(-tz, tx) * 180 / MathF.PI, Ox: x, Oy: y, Oz: z, Du: i * 0.13f % 1));
            }
        }
        // ein Klötzchen auf der Schlaufe
        void Bead(float cx, float cz, float rx, float rz, float degrees, float y, float size, float tall, int tile)
        {
            float a = degrees * MathF.PI / 180, x = cx + rx * MathF.Cos(a), z = cz + rz * MathF.Sin(a);
            l.Add(new ModelBox(x - size / 2, y, z - size / 2, x + size / 2, y + tall, z + size / 2, tile, RotY: -degrees, Ox: x, Oy: y, Oz: z, Du: degrees * 0.011f % 1));
        }
        void Block(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => l.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        switch (j.Style)
        {
            case JewelStyle.Seeds:
                Loop(8, 8, 3, 3, 0, 0.45f, 0.5f, 12, main, main);
                for (int i = 0; i < 9; i++)
                {
                    float at = 25 + i * 37;
                    if (j.Accent == JewelStuff.Feather) Bead(8, 8, 4.1f, 4.1f, at, 0.05f, 2.1f, 0.2f, accent);
                    else Bead(8, 8, 3, 3, at, 0.1f, j.Accent == JewelStuff.Bamboo ? 1.5f : 1.15f, j.Accent == JewelStuff.Flint ? 0.55f : 0.95f, accent);
                }
                break;
            case JewelStyle.Amulet:
                Loop(8, 7, 3.6f, 4, 0, 0.35f, 0.4f, 16, main, main);
                if (j.Accent == JewelStuff.Shell)
                    for (int i = 0; i < 5; i++) Bead(8, 7, 3.6f, 4, 30 + i * 30, 0.1f, 1.7f, 0.6f, accent);
                else if (j.Accent == JewelStuff.Pine)
                {
                    Block(6.9f, 0, 10.6f, 9.1f, 1.5f, 11.8f, accent);
                    Block(7.15f, 0, 11.8f, 8.85f, 1.3f, 12.9f, accent);
                    Block(7.5f, 0, 12.9f, 8.5f, 1, 13.8f, accent);
                }
                else
                {
                    Block(6.9f, 0, 10.8f, 9.1f, 1.5f, 13.4f, accent);
                    Block(6.7f, 0, 10.4f, 9.3f, 1.7f, 11.2f, j.Accent == JewelStuff.Acorn ? JewelSwatch(JewelStuff.Walnut) : main);
                }
                break;
            case JewelStyle.Bracers:
                for (int k = 0; k < 2; k++)
                {
                    float x = 2.6f + k * 6.2f;
                    Block(x, 0, 4, x + 0.8f, 3.4f, 12, main); // zwei Wangen, Boden und Deckel: hohl wie eine Schiene
                    Block(x + 3.8f, 0, 4, x + 4.6f, 3.4f, 12, main);
                    Block(x + 0.8f, 0, 4.02f, x + 3.8f, 0.8f, 11.98f, main);
                    Block(x + 0.8f, 2.6f, 4.02f, x + 3.8f, 3.4f, 11.98f, main);
                    for (int i = 0; i < 3; i++) Block(x + 0.5f, 3.4f, 5.2f + i * 2.5f, x + 4.1f, 3.65f, 5.8f + i * 2.5f, accent);
                }
                break;
            case JewelStyle.Band:
            {
                bool armlet = j.Key == "bronze_armlet";
                Loop(8, 8, 3.1f, 3.1f, 0, armlet ? 2 : 1.1f, armlet ? 0.9f : 0.75f, 14, main, main);
                if (j.Accent != j.Main)
                    for (int i = 0; i < 3; i++) Bead(8, 8, 3.1f, 3.1f, 60 + i * 30, (armlet ? 2 : 1.1f) - 0.1f, 0.9f, 0.45f, accent);
                break;
            }
            case JewelStyle.Chain:
                Loop(8, 8, 4, 4.8f, 0, 0.35f, 0.65f, 22, main, main);
                break;
            case JewelStyle.Torc:
                Loop(8, 8, 4, 4, 0, 1, 1, 18, main, main, i => i is 4 or 5);
                Bead(8, 8, 4, 4, 68, 0, 1.6f, 1.4f, accent);
                Bead(8, 8, 4, 4, 122, 0, 1.6f, 1.4f, accent);
                break;
            case JewelStyle.Gem:
                Loop(8, 7, 3.6f, 4.2f, 0, 0.35f, 0.5f, 20, main, main);
                Block(6.5f, 0, 10.7f, 9.5f, 0.8f, 13.7f, main);
                Block(7.1f, 0.8f, 11.3f, 8.9f, 1.5f, 13.1f, accent);
                break;
            case JewelStyle.Pearls:
                Loop(8, 8, 4.2f, 4.8f, 0.2f, 0.25f, 0.25f, 22, accent, accent);
                for (int i = 0; i < 20; i++) Bead(8, 8, 4.2f, 4.8f, i * 18 + 9, 0, 1.05f, 1, main);
                break;
            case JewelStyle.Collar:
                Loop(8, 8, 4.1f, 4.4f, 0, 0.55f, 2.2f, 18, main, main, i => i is 13 or 14);
                for (int i = 0; i < 5; i++) Bead(8, 8, 4.1f, 4.4f, 30 + i * 30, 0.5f, i == 2 ? 1.4f : 1, 0.55f, accent);
                break;
            case JewelStyle.Diadem:
                Loop(8, 8, 3.8f, 3.8f, 0, 0.9f, 0.55f, 18, main, main);
                Block(6.8f, 0, 11.4f, 9.2f, 2.6f, 12.2f, main);
                Block(7.45f, 0.9f, 12.15f, 8.55f, 2, 12.5f, accent);
                break;
            case JewelStyle.Watch: // Armbanduhr: Lederband, Gehäuse mit Krone, das Zifferblatt schaut nach vorn
                Loop(8, 7, 3.3f, 3.3f, 0, 1.9f, 0.45f, 16, accent, accent, i => i is 3 or 4 or 5);
                Block(6.6f, -0.35f, 9.7f, 9.4f, 2.25f, 11, main);
                Block(6.2f, 0, 9.75f, 9.8f, 1.9f, 10.9f, main);
                Block(6.75f, -0.1f, 10.9f, 9.25f, 2, 11.15f, JewelSwatch(JewelStuff.Dial));
                Block(9.75f, 0.7f, 10.1f, 10.25f, 1.25f, 10.6f, main); // Krone zum Aufziehen
                Block(7.3f, 0.2f, 3.35f, 8.7f, 1.7f, 3.95f, main); // Schließe
                break;
            default:
                Loop(8, 8, 3.8f, 3.8f, 0, 1.6f, 0.65f, 18, main, main);
                for (int i = 0; i < 6; i++)
                {
                    Bead(8, 8, 3.8f, 3.8f, i * 60 + 30, 1.55f, 0.75f, 1.5f, main);
                    Bead(8, 8, 4.18f, 4.18f, i * 60 + 30, 0.45f, 0.65f, 0.7f, accent);
                }
                break;
        }
        return l;
    }
}
