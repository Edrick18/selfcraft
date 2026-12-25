using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Höhlen: Modelle der Blöcke ab BlockIds.CaveFrom
public static partial class Models
{
    /// <summary>So viele Abwandlungen hat dieser Block (mindestens 1); der Mesher wählt nach der Stelle in der Welt.</summary>
    private static int CaveVariants(ushort id) => id >= BlockIds.GlowThreads || BlockIds.DripOf(id).Part != DripPart.Pillar ? 5 : 3;

    /// <summary>Modell eines Blocks der Gruppe, oder null (kein Modellblock).</summary>
    private static IReadOnlyList<ModelBox>? CaveModel(ushort id, int variant)
    {
        float U(int k) => (float)Hashing.Unit(6101 + variant * 53, id == BlockIds.GlowThreads ? 1 : id == BlockIds.GlowShroom ? 2 : 0, k, 7);
        if (id == BlockIds.GlowThreads) return GlowThreads(U);
        if (id == BlockIds.GlowShroom) return GlowShrooms(U);
        var (tone, part, hangs) = BlockIds.DripOf(id);
        int tile = BlockRegistry.TileDripstone(tone);
        var list = new List<ModelBox>();
        // Alles stehend gebaut; was hängt, ist an der Waagerechten gespiegelt. Halbe Breiten an Wurzel und Ende: aufeinander folgende
        // Stücke stoßen gleich breit aneinander (Wurzel 6 → 4,4 → 3,1 → Spitze)
        switch (part)
        {
            case DripPart.Cluster:
                for (int i = 0; i < 4 + variant % 3; i++)
                {
                    float a = (i * 0.38f + U(i)) * MathF.Tau, d = i == 0 ? 0.5f : 2.6f + U(10 + i) * 2.8f;
                    Cone(list, tile, 8 + MathF.Cos(a) * d, 8 + MathF.Sin(a) * d, i == 0 ? 2 : 1 + U(20 + i) * 0.7f, 0.35f, 0, i == 0 ? 8 + U(30) * 2 : 3 + U(30 + i) * 4, 3, U(40 + i) * 45);
                }
                break;
            case DripPart.Tip:
                Cone(list, tile, 8, 8, 3.1f, 0.5f, 0, 12.5f + U(0) * 3, 5, U(1) * 45);
                if (U(2) < 0.7f) Beside(list, tile, 2.6f, 3 + U(3) * 5, U);
                break;
            case DripPart.Middle:
                Cone(list, tile, 8, 8, 4.4f, 3.1f, 0, 16, 4, U(1) * 45);
                if (U(2) < 0.8f) Beside(list, tile, 3.6f, 4 + U(3) * 6, U);
                break;
            case DripPart.Thick:
                Cone(list, tile, 8, 8, 6.4f, 4.4f, 0, 16, 4, U(1) * 45);
                Beside(list, tile, 5.2f, 5 + U(3) * 5, U);
                break;
            default:
                Cone(list, tile, 8, 8, 4.4f, 4.4f, 0, 16, 4, U(1) * 45, bulge: 0.35f + 0.3f * U(2));
                break;
        }
        return hangs ? list.Select(p => p with { Y0 = 16 - p.Y1, Y1 = 16 - p.Y0, Oy = 16 - p.Oy, RotX = -p.RotX, RotZ = -p.RotZ }).ToList() : list;
    }

    /// <summary>
    /// Ein Kegel aus <paramref name="rings"/> Ringen, jeder aus zwei um 45° versetzten Quadern (achteckig), von der halben Breite
    /// <paramref name="r0"/> unten zu <paramref name="r1"/> oben; die Ringe wechseln leicht in der Dicke wie bei gewachsenem Tropfstein.
    /// </summary>
    private static void Cone(List<ModelBox> list, int tile, float x, float z, float r0, float r1, float y0, float y1, int rings, float turn, float bulge = 0.18f)
    {
        for (int i = 0; i < rings; i++)
        {
            float a = i / (float)rings, b = (i + 1) / (float)rings, r = r0 + (r1 - r0) * (a + b) / 2;
            if (i > 0 && i < rings - 1) r += i % 2 == 0 ? -bulge : bulge;
            float lo = y0 + (y1 - y0) * a - (i > 0 ? 0.3f : 0), hi = y0 + (y1 - y0) * b;
            float t = turn + i * 11;
            list.Add(new ModelBox(x - r, lo, z - r * 0.78f, x + r, hi, z + r * 0.78f, tile, RotY: t, Ox: x, Oy: 0, Oz: z));
            if (r > 0.7f) list.Add(new ModelBox(x - r * 0.78f, lo + 0.15f, z - r, x + r * 0.78f, hi - 0.15f, z + r, tile, RotY: t + 45, Ox: x, Oy: 0, Oz: z));
        }
    }

    /// <summary>Ein bis zwei kleine Zapfen neben dem großen, an dessen Wurzel.</summary>
    private static void Beside(List<ModelBox> list, int tile, float off, float high, Func<int, float> u)
    {
        for (int i = 0; i < (u(50) < 0.4f ? 2 : 1); i++)
        {
            float a = (u(51) + i * 0.4f) * MathF.Tau, r = 1.1f + u(52 + i) * 0.7f;
            float x = System.Math.Clamp(8 + MathF.Cos(a) * (off + r * 0.6f), 1.5f, 14.5f), z = System.Math.Clamp(8 + MathF.Sin(a) * (off + r * 0.6f), 1.5f, 14.5f);
            Cone(list, tile, x, z, r, 0.4f, 0, high * (1 - 0.35f * i), 3, u(54 + i) * 45);
        }
    }

    /// <summary>Glühwürmchen: dünne Fäden verschiedener Länge von der Decke, an jedem unten und dazwischen leuchtende Tropfen.</summary>
    private static List<ModelBox> GlowThreads(Func<int, float> u)
    {
        var list = new List<ModelBox>();
        int thread = BlockRegistry.TileGlowThread, drop = BlockRegistry.TileGlowDrop;
        int count = 6 + (int)(u(0) * 4);
        for (int i = 0; i < count; i++)
        {
            float x = 2 + u(10 + i) * 12, z = 2 + u(30 + i) * 12, len = 4 + u(50 + i) * 9, w = 0.18f;
            list.Add(new ModelBox(x - w, 16 - len, z - w, x + w, 16, z + w, thread));
            list.Add(new ModelBox(x - 0.45f, 16 - len - 0.7f, z - 0.45f, x + 0.45f, 16 - len + 0.3f, z + 0.45f, drop, RotY: u(70 + i) * 45, Ox: x, Oz: z));
            if (len > 7) list.Add(new ModelBox(x - 0.35f, 16 - len * 0.55f, z - 0.35f, x + 0.35f, 16 - len * 0.55f + 0.7f, z + 0.35f, drop));
        }
        return list;
    }

    /// <summary>Leuchtpilze: drei bis sechs schlanke Stiele mit leuchtenden Hüten, die kleinen weiter außen.</summary>
    private static List<ModelBox> GlowShrooms(Func<int, float> u)
    {
        var list = new List<ModelBox>();
        int cap = BlockRegistry.TileShroomCap, stem = BlockRegistry.TileShroomStem;
        int count = 3 + (int)(u(0) * 4);
        for (int i = 0; i < count; i++)
        {
            float a = (i * 0.38f + u(1)) * MathF.Tau, d = i == 0 ? 0.6f : 2.4f + u(10 + i) * 2.8f, x = 8 + MathF.Cos(a) * d, z = 8 + MathF.Sin(a) * d;
            float high = i == 0 ? 6 + u(20) * 2.5f : 2.2f + u(20 + i) * 3, r = i == 0 ? 2.3f : 1 + u(30 + i) * 0.9f, lean = i == 0 ? 4 : 10 + u(40 + i) * 10;
            float rx = MathF.Sin(a) * lean, rz = -MathF.Cos(a) * lean;
            ModelBox Part(float w, float y0, float y1, int tile, float turn) =>
                new(x - w, y0, z - w, x + w, y1, z + w, tile, RotX: rx, RotY: turn, RotZ: rz, Ox: x, Oy: 0, Oz: z);
            list.Add(Part(0.45f, -0.3f, high, stem, 0));
            list.Add(Part(r, high - 0.2f, high + r * 0.4f, cap, 0));
            list.Add(Part(r * 0.9f, high - 0.1f, high + r * 0.35f, cap, 45));
            list.Add(Part(r * 0.6f, high + r * 0.35f, high + r * 0.75f, cap, 20));
        }
        return list;
    }
}
