using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Brocken, Erze, Kohlen, Kristalle, Pulver, Ton und Ziegel als Körper (siehe <c>Models.FormsMaterial.cs</c>). Brocken entstehen aus einigen gegeneinander
/// versetzten und gedrehten Quadern, die immer gleich ausfallen (die Saat ist fest), Pulver als gestufte Haufen, deren Stufen sich gegeneinander drehen.
/// </summary>
public static partial class Models
{
    private static (List<ModelBox>, float)? MfSoftOrRock(ushort id)
    {
        var l = new List<ModelBox>();
        int T(int part) => MfTile(part);
        // ---- Brocken, Erze, Kohlen ----
        if (id == ItemIds.CopperNugget) { MfLump(l, 11, 0, 0, 0, 3.2f, 2.6f, 2.8f, 4, T(MaterialFormParts.NativeCopper)); return (l, 10f); }
        if (id == ItemIds.Cassiterite)
        {
            MfLump(l, 21, 0, 0, 0, 3.4f, 2.8f, 3.0f, 4, T(MaterialFormParts.Cassiterite));
            MfLump(l, 22, 3.6f, -1.4f, 0.8f, 1.3f, 1.1f, 1.2f, 2, T(MaterialFormParts.Cassiterite));
            return (l, 8);
        }
        if (id == ItemIds.IronOreChunk)
        {
            MfLump(l, 31, 0, 0, 0, 3.5f, 2.9f, 3.1f, 4, T(MaterialFormParts.IronOre));
            MfLump(l, 32, -3.6f, -1.2f, 1.2f, 1.4f, 1.2f, 1.3f, 2, T(MaterialFormParts.IronOre));
            return (l, 8.5f);
        }
        // ein einzelner Stein, unregelmäßig und etwas flach
        if (id == ItemIds.StoneChunk) { MfLump(l, 41, 0, 0, 0, 3.5f, 2.3f, 2.9f, 4, BlockRegistry.TileStone); return (l, 8.5f); }
        if (id == ItemIds.Flint) // Knolle: außen die helle Rinde, dazwischen die dunklen, frisch gebrochenen Flächen
        {
            MfLump(l, 51, 0, 0, 0, 3.8f, 2.3f, 3.2f, 5, BlockRegistry.TileCortex, tile2: BlockRegistry.TileToolFlint);
            return (l, 8);
        }
        if (id == ItemIds.GoldNugget) // ein paar runde Goldkörner
        {
            int gold = T(MaterialFormParts.Gold);
            MfBall(l, 0, 0, 0, 2.2f, 1.7f, 2.0f, gold);
            MfBall(l, 3.0f, -0.6f, 0.8f, 1.35f, 1.1f, 1.25f, gold);
            MfBall(l, -2.6f, -0.8f, 1.2f, 1.1f, 0.9f, 1.05f, gold, simple: true);
            MfBall(l, 0.4f, -1.0f, 2.9f, 0.85f, 0.7f, 0.8f, gold, simple: true);
            return (l, 7f);
        }
        if (id == ItemIds.Phosphorite)
        {
            MfLump(l, 71, 0, 0, 0, 3.4f, 2.6f, 3.0f, 4, T(MaterialFormParts.Phosphorite));
            MfLump(l, 72, 3.5f, -1.3f, 0.6f, 1.3f, 1.0f, 1.2f, 2, T(MaterialFormParts.Phosphorite));
            return (l, 8);
        }
        if (id == ItemIds.Coal)
        {
            MfLump(l, 81, 0, 0, 0, 3.4f, 2.9f, 3.1f, 5, T(MaterialFormParts.Coal), spread: 1.25f);
            MfLump(l, 82, 3.7f, -1.5f, 0.5f, 1.2f, 1.0f, 1.1f, 2, T(MaterialFormParts.Coal), spread: 1.3f);
            return (l, 8.5f);
        }
        if (id == ItemIds.Coke)
        {
            MfLump(l, 91, 0, 0, 0, 3.6f, 2.8f, 3.2f, 4, T(MaterialFormParts.Coke));
            MfLump(l, 92, -3.6f, -1.4f, 1.0f, 1.3f, 1.1f, 1.2f, 2, T(MaterialFormParts.Coke));
            return (l, 8.5f);
        }
        if (id == ItemIds.Slag)
        {
            MfLump(l, 101, 0, 0, 0, 3.8f, 1.9f, 3.4f, 4, T(MaterialFormParts.Slag), spread: 1.3f);
            MfLump(l, 102, 3.0f, -0.6f, -1.8f, 1.5f, 0.9f, 1.4f, 2, T(MaterialFormParts.Slag));
            return (l, 8.5f);
        }
        if (id == ItemIds.Bloom) // die Eisenluppe: groß, schwammig, außen die Schlackenhaut
        {
            MfLump(l, 111, 0, 0, 0, 4.4f, 3.4f, 4.0f, 6, T(MaterialFormParts.Bloom), spread: 1.2f);
            MfLump(l, 112, -4.0f, -1.6f, 1.6f, 1.6f, 1.3f, 1.5f, 2, T(MaterialFormParts.Bloom));
            return (l, 11.5f);
        }
        if (id == ItemIds.CalcinedFlint) { MfRubble(l, 121, T(MaterialFormParts.CalcinedFlint)); return (l, 9); }
        if (id == ItemIds.Quicklime) { MfRubble(l, 131, T(MaterialFormParts.Quicklime)); return (l, 9); }
        if (id == ItemIds.Charcoal) { MfCharcoal(l); return (l, 9.5f); }
        if (id == ItemIds.Quartz) return (MfQuartz(), 10.5f);

        // ---- Pulver und Pasten ----
        if (id == ItemIds.Lime) { MfHeap(l, 141, 0, 0, 0, 4.8f, 5, T(MaterialFormParts.Lime)); return (l, 9.5f); }
        if (id == ItemIds.BoneMeal)
        {
            MfHeap(l, 151, 0, 0, 0, 4.6f, 5, T(MaterialFormParts.BoneMeal));
            int bone = BlockRegistry.TileToolBone; // ein paar Knochensplitter darin
            l.Add(MfR(-1.6f, 3.5f, -0.4f, 0.5f, 4.1f, 0.6f, bone, 0, 25, 12, -0.5f, 3.5f, 0));
            l.Add(MfR(1.2f, 2.3f, 1.4f, 3.0f, 2.9f, 2.3f, bone, 8, -30, -10, 2.0f, 2.3f, 1.8f));
            l.Add(MfR(-3.0f, 1.0f, -0.8f, -1.2f, 1.6f, 0.2f, bone, 0, 40, 6, -2, 1.0f, -0.3f));
            return (l, 9);
        }
        if (id == ItemIds.WoodAsh)
        {
            MfHeap(l, 161, 0, 0, 0, 4.8f, 5, T(MaterialFormParts.WoodAsh));
            int coal = T(MaterialFormParts.Charcoal); // verkohlte Reste
            l.Add(MfR(-1.2f, 3.4f, 0.3f, 0.4f, 4.1f, 1.3f, coal, 0, 30, 10, -0.4f, 3.4f, 0.8f));
            l.Add(MfR(1.6f, 1.8f, -1.6f, 3.1f, 2.5f, -0.5f, coal, 10, -20, 5, 2.3f, 1.8f, -1));
            return (l, 9.5f);
        }
        if (id == ItemIds.Potash) { MfRubble(l, 171, T(MaterialFormParts.Potash)); return (l, 9); }
        if (id == ItemIds.Fertilizer)
        {
            MfHeap(l, 181, 0, 0, 0, 4.6f, 5, T(MaterialFormParts.Fertilizer));
            int pellet = T(MaterialFormParts.Lime); // weiße Kügelchen darauf
            foreach (var (x, y, z) in new[] { (-1.6f, 3.0f, 0.8f), (1.4f, 2.7f, -0.6f), (0.2f, 3.6f, 0.4f), (-2.8f, 1.6f, -1.2f), (2.8f, 1.5f, 1.2f) })
                l.Add(MfB(x, y, z, x + 0.9f, y + 0.8f, z + 0.9f, pellet));
            return (l, 9);
        }
        if (id == ItemIds.Saltpeter)
        {
            MfHeap(l, 191, 0, 0, 0, 4.4f, 4, T(MaterialFormParts.Saltpeter));
            // lange, dünne Nadeln, die schräg aus dem Haufen stehen
            foreach (var (x, z, h, rx, rz) in new[] { (-1.6f, 0.6f, 3.4f, 14f, 22f), (0.8f, -1.2f, 3.0f, -16f, -12f), (1.8f, 0.8f, 3.6f, 10f, -24f), (-0.4f, 1.4f, 2.8f, 22f, 6f), (-2.4f, -1.0f, 2.6f, -10f, 30f) })
                l.Add(MfR(x - 0.3f, 2.0f, z - 0.3f, x + 0.3f, 2.0f + h, z + 0.3f, T(MaterialFormParts.Saltpeter), rx, 0, rz, x, 2.0f, z));
            return (l, 9);
        }
        if (id == ItemIds.Mortar)
        {
            MfHeap(l, 201, 0, 0, 0, 4.4f, 4, T(MaterialFormParts.Mortar));
            l.Add(MfR(-2.6f, 3.3f, -0.45f, 2.4f, 4.2f, 0.45f, T(MaterialFormParts.Mortar), 0, 14, 0, 0, 3.3f, 0)); // der Strich der Kelle
            MfBall(l, 3.6f, 0.9f, 1.8f, 1.4f, 1.0f, 1.3f, T(MaterialFormParts.Mortar), simple: true);
            return (l, 9);
        }
        if (id == ItemIds.Daub) // ein feuchter Haufen Lehm, darin und darauf Stroh
        {
            int daub = T(MaterialFormParts.Daub), straw = T(MaterialFormParts.Straw);
            MfBall(l, -0.2f, 0, -0.2f, 3.4f, 1.9f, 3.0f, daub);
            MfBall(l, -3.5f, -0.5f, 0.9f, 2.3f, 1.4f, 2.0f, daub, simple: true);
            MfBall(l, 3.4f, -0.5f, 0.1f, 2.4f, 1.4f, 2.2f, daub, simple: true);
            MfBall(l, 0.8f, -0.6f, 2.9f, 2.2f, 1.3f, 1.8f, daub, simple: true);
            MfBall(l, -0.6f, 1.6f, -0.3f, 2.0f, 1.3f, 1.9f, daub, simple: true);
            foreach (var (x, y, z, rx, rz) in new[] { (-3.8f, 1.0f, 1.6f, 12f, -68f), (-0.6f, 3.0f, 0.6f, -14f, -58f), (1.4f, 1.6f, 2.6f, 8f, 66f), (2.6f, 1.2f, -0.8f, -6f, -44f), (-2.0f, 1.4f, -1.6f, 10f, 34f) })
                l.Add(MfR(x - 0.2f, y - 0.4f, z - 0.2f, x + 0.2f, y + 2.8f, z + 0.2f, straw, rx, 0, rz, x, y, z));
            return (l, 9f);
        }
        if (id == ItemIds.FlintPowder) { MfHeap(l, 221, 0, 0, 0, 4.6f, 5, T(MaterialFormParts.FlintPowder)); return (l, 9); }
        if (id == ItemIds.Manure)
        {
            int dung = T(MaterialFormParts.Manure);
            MfBall(l, -2.0f, 0, 0.5f, 2.3f, 1.8f, 2.2f, dung);
            MfBall(l, 2.1f, 0, -0.3f, 2.4f, 1.9f, 2.3f, dung);
            MfBall(l, 0, 0, 2.5f, 2.0f, 1.6f, 1.9f, dung, simple: true);
            MfBall(l, 0.2f, 2.3f, 0.2f, 2.0f, 1.7f, 2.0f, dung, simple: true);
            int straw = T(MaterialFormParts.Straw);
            l.Add(MfR(-2.6f, 2.6f, 0.0f, -2.1f, 5.4f, 0.5f, straw, 10, 0, 40, -2.4f, 2.6f, 0.2f));
            l.Add(MfR(2.2f, 2.2f, -1.2f, 2.7f, 4.8f, -0.7f, straw, -12, 0, -50, 2.4f, 2.2f, -1));
            return (l, 8.5f);
        }
        if (id == ItemIds.Rot)
        {
            int rot = T(MaterialFormParts.Rot);
            MfHeap(l, 231, 0, 0, 0, 4.4f, 3, rot);
            MfBall(l, -2.0f, 1.5f, 1.2f, 1.2f, 1.0f, 1.2f, rot, simple: true);
            MfBall(l, 1.8f, 1.8f, -1.0f, 1.4f, 1.1f, 1.3f, rot, simple: true);
            MfBall(l, 0.2f, 2.8f, 0.6f, 1.0f, 0.9f, 1.0f, rot, simple: true);
            return (l, 8.5f);
        }

        // ---- Ton und Ziegel ----
        if (id == ItemIds.ClayBall) { MfClay(l, 301, BlockRegistry.TileClay); return (l, 9.5f); }
        if (id == ItemIds.RedClayBall) { MfClay(l, 302, BlockRegistry.TileRedClay); return (l, 9.5f); }
        if (id == ItemIds.FireClay) { MfClay(l, 303, BlockRegistry.TileFireClayFace); return (l, 9.5f); }
        if (id == ItemIds.RawBrick) return (MfBrick(raw: true, BlockRegistry.TileClay), 11);
        if (id == ItemIds.Brick) return (MfBrick(raw: false, T(MaterialFormParts.BrickRed)), 11);
        if (id == ItemIds.RawFireBrick) return (MfBrick(raw: true, BlockRegistry.TileFireClayFace), 11.5f);
        if (id == ItemIds.FireBrick) return (MfBrick(raw: false, BlockRegistry.TileFireBrickFace), 11.5f);
        return MfSoft(id);
    }

    // ---------------- Bausteine ----------------

    /// <summary>
    /// Ein Brocken aus <paramref name="n"/> Quadern: der erste in der Mitte, die anderen versetzt, schmaler und gegeneinander gedreht (um alle drei Achsen), die
    /// Maße <paramref name="rx"/>, <paramref name="ry"/>, <paramref name="rz"/> sind die halbe Ausdehnung; <paramref name="spread"/> macht ihn eckiger,
    /// <paramref name="tile2"/> (falls gesetzt) nimmt jeder zweite Quader.
    /// </summary>
    private static void MfLump(List<ModelBox> list, int seed, float cx, float cy, float cz, float rx, float ry, float rz, int n, int tile, int top = -1,
        float spread = 1, int tile2 = -1)
    {
        for (int i = 0; i < n; i++)
        {
            float u(int k) => MfRand(seed, i, k);
            float f = i == 0 ? 0.78f : 0.5f + 0.3f * u(0);
            float hx = rx * f, hy = ry * (i == 0 ? 0.8f : 0.5f + 0.3f * u(1)), hz = rz * f;
            float ox = i == 0 ? 0 : (u(2) - 0.5f) * 2 * rx * 0.55f, oy = i == 0 ? 0 : (u(3) - 0.5f) * 2 * ry * 0.5f, oz = i == 0 ? 0 : (u(4) - 0.5f) * 2 * rz * 0.55f;
            float ay = (u(5) - 0.5f) * 80 * spread, ax = (u(6) - 0.5f) * 40 * spread, az = (u(7) - 0.5f) * 40 * spread;
            float x = cx + ox, y = cy + oy, z = cz + oz;
            list.Add(MfR(x - hx, y - hy, z - hz, x + hx, y + hy, z + hz, tile2 >= 0 && i % 2 == 1 ? tile2 : tile, ax, ay, az, x, y, z, top: top));
        }
    }

    /// <summary>Ein Häufchen Bruchstücke: unten ein Kranz, darauf wenige, jedes anders groß und anders gedreht.</summary>
    private static void MfRubble(List<ModelBox> list, int seed, int tile)
    {
        (float X, float Y, float Z, float Half)[] at =
        [
            (0, 0, 0, 1.3f), (-2.7f, 0, 0.5f, 1.05f), (2.6f, 0, 0.8f, 1.1f), (0.5f, 0, -2.5f, 1.0f), (-0.9f, 0, 2.6f, 0.95f), (2.0f, 0, -1.8f, 0.8f), (-2.2f, 0, -1.7f, 0.9f),
            (-1.0f, 1.9f, 0.1f, 1.05f), (1.2f, 1.8f, 0.4f, 0.95f), (0.1f, 3.5f, 0, 0.8f),
        ];
        for (int i = 0; i < at.Length; i++)
        {
            var (x, y, z, half) = at[i];
            float u(int k) => MfRand(seed, i, k);
            float hx = half * (0.85f + 0.3f * u(0)), hy = half * (0.6f + 0.35f * u(1)), hz = half * (0.85f + 0.3f * u(2));
            list.Add(MfR(x - hx, y, z - hz, x + hx, y + 2 * hy, z + hz, tile, (u(3) - 0.5f) * 36, u(4) * 90, (u(5) - 0.5f) * 36, x, y + hy, z, top: tile));
        }
    }

    /// <summary>
    /// Gerundeter Klumpen (Halbmaße rx, ry, rz): eine Achteckscheibe in der Mitte, darüber und darunter je eine schmalere, gegen sie verdreht; so ist der Umriss
    /// rund und die Lagen sind sichtbar, ohne Zacken wie bei gekreuzten Würfeln. Mit <paramref name="simple"/> sind die Kappen nur je ein Quader (sechs statt zwölf).
    /// </summary>
    private static void MfBall(List<ModelBox> list, float cx, float cy, float cz, float rx, float ry, float rz, int tile, bool simple = false)
    {
        float a = (rx + rz) / 2;
        if (simple) // zwei gegeneinander verdrehte Quader, der zweite etwas niedriger
        {
            float c = a * 0.8f;
            list.Add(MfR(cx - c, cy - ry, cz - c, cx + c, cy + ry, cz + c, tile, 0, 0, 0, cx, cy, cz, top: tile));
            list.Add(MfR(cx - c, cy - ry * 0.85f, cz - c, cx + c, cy + ry * 0.85f, cz + c, tile, 0, 45, 0, cx, cy, cz, top: tile));
            return;
        }
        MfDiscFlat(list, cx, cz, cy - ry * 0.4f, cy + ry * 0.4f, a, tile, tile);
        MfDiscFlat(list, cx, cz, cy + ry * 0.4f, cy + ry, a * 0.72f, tile, tile, 22);
        MfDiscFlat(list, cx, cz, cy - ry, cy - ry * 0.4f, a * 0.72f, tile, tile, 22);
    }

    /// <summary>
    /// Haufen aus Pulver: <paramref name="layers"/> Lagen von je einer Einheit (<paramref name="h"/>) Höhe, nach oben schmaler, jede Lage ein Stück gegen die
    /// untere um die Hochachse gedreht; so wird aus Quadern ein rundlicher Hügel. Ein paar lose Körner liegen am Rand.
    /// </summary>
    private static void MfHeap(List<ModelBox> list, int seed, float cx, float cz, float y0, float r, int layers, int tile, float h = 0.95f)
    {
        for (int i = 0; i < layers; i++)
        {
            float t = i / (float)layers;
            float half = r * (1 - 0.82f * MathF.Pow(t, 1.25f));
            float turn = (MfRand(seed, i, 0) - 0.5f) * 40 + i * 9;
            MfDiscFlat(list, cx, cz, y0 + i * h, y0 + (i + 1) * h, half, tile, tile, turn); // jede Lage ein Achteck
        }
        for (int i = 0; i < 4; i++) // lose Körner um den Fuß
        {
            float a = MfRand(seed, 90 + i, 0) * MathF.Tau, d = r * (0.95f + 0.25f * MfRand(seed, 90 + i, 1));
            float x = cx + MathF.Cos(a) * d, z = cz + MathF.Sin(a) * d * 0.9f;
            list.Add(MfR(x - 0.45f, y0, z - 0.45f, x + 0.45f, y0 + 0.8f, z + 0.45f, tile, 0, MfRand(seed, 90 + i, 2) * 90, 0, x, y0, z));
        }
    }

    /// <summary>Ein Tonklumpen: ein gerundeter, leicht gedrückter Ballen und ein kleinerer daneben, wie von der Hand abgekniffen.</summary>
    private static void MfClay(List<ModelBox> list, int seed, int tile)
    {
        MfBall(list, 0, 0, 0, 3.4f, 2.8f, 3.2f, tile);
        MfBall(list, 3.3f + MfRand(seed, 0, 0), -1.1f, 0.9f, 1.6f, 1.3f, 1.5f, tile, simple: true);
    }

    /// <summary>
    /// Ziegel: roh mit gerundeten Kanten (drei Platten, jede in einer Richtung kürzer) und Strohhalmen darauf, gebrannt scharfkantig, oben die Mulde (Hohlprägung)
    /// mit schmalem Rand.
    /// </summary>
    private static List<ModelBox> MfBrick(bool raw, int tile)
    {
        var list = new List<ModelBox>();
        if (raw)
        {
            list.Add(MfB(0, 0.5f, 0.5f, 10.4f, 3.1f, 4.7f, tile, top: tile));
            list.Add(MfB(0.5f, 0, 0.5f, 9.9f, 3.6f, 4.7f, tile, top: tile));
            list.Add(MfB(0.5f, 0.5f, 0, 9.9f, 3.1f, 5.2f, tile, top: tile));
            int straw = MfTile(MaterialFormParts.Straw);
            list.Add(MfR(1.4f, 3.5f, 1.0f, 3.8f, 3.9f, 1.5f, straw, 0, 14, 0, 2.6f, 3.5f, 1.2f));
            list.Add(MfR(5.2f, 3.5f, 3.0f, 7.4f, 3.9f, 3.5f, straw, 0, -22, 0, 6.3f, 3.5f, 3.2f));
            list.Add(MfR(7.6f, 3.5f, 1.4f, 9.0f, 3.9f, 1.9f, straw, 0, 36, 0, 8.3f, 3.5f, 1.6f));
        }
        else
        {
            list.Add(MfB(0, 0, 0, 10.4f, 3.0f, 5.2f, tile, top: tile));
            list.Add(MfB(0, 3.0f, 0, 10.4f, 3.6f, 0.9f, tile, top: tile));
            list.Add(MfB(0, 3.0f, 4.3f, 10.4f, 3.6f, 5.2f, tile, top: tile));
            list.Add(MfB(0, 3.0f, 0.9f, 1.2f, 3.6f, 4.3f, tile, top: tile));
            list.Add(MfB(9.2f, 3.0f, 0.9f, 10.4f, 3.6f, 4.3f, tile, top: tile));
        }
        return list;
    }

    /// <summary>
    /// Kristallerz: ein Stück Gestein mit einer Gruppe schräger Säulen aus dem Erz (<paramref name="metal"/> 0 Kupfer, 1 Zinn, 2 Eisen), je besser die
    /// Güte (<paramref name="quality"/> 0 arm bis 3 ergiebig), desto mehr und größere Säulen: zwei, drei, fünf, sieben. Jede Säule hat eine Spitze aus der
    /// helleren Kachel; beide neigen sich um den Fuß.
    /// </summary>
    private static List<ModelBox> MfCrystalOre(int metal, int quality)
    {
        int body = MfTile(MaterialFormParts.CrystalCopper + metal * 2), tip = MfTile(MaterialFormParts.CrystalCopperTip + metal * 2), rock = BlockRegistry.TileStone;
        var list = new List<ModelBox>
        {
            MfB(-3.6f, -0.6f, -2.8f, 3.6f, 0.9f, 2.8f, rock, top: rock),
        };
        MfLump(list, 7 + metal, 0, 0.5f, 0, 4.2f, 1.0f, 3.4f, 3, rock, top: rock, spread: 0.6f);
        (float X, float Z, float H, float W, float Rx, float Rz)[] spots =
        [
            (0, 0, 6.5f, 1.8f, 0, 0), (-2.1f, 0.8f, 4.8f, 1.5f, 0, 16), (2.2f, 0.5f, 5.2f, 1.5f, 0, -15), (0.3f, -2.0f, 4.2f, 1.4f, -16, 0),
            (-0.6f, 2.2f, 3.8f, 1.3f, 14, 4), (-3.4f, -0.6f, 3.0f, 1.2f, 0, 32), (3.4f, -0.9f, 3.2f, 1.2f, 0, -30),
        ];
        int[][] pick = [[0, 2], [0, 1, 2], [0, 1, 2, 3, 4], [0, 1, 2, 3, 4, 5, 6]];
        float size = quality == 0 ? 0.85f : 1;
        foreach (int i in pick[quality])
        {
            var (x, z, h, w, rx, rz) = spots[i];
            h *= size; w *= size;
            const float y0 = 0.8f;
            list.Add(MfR(x - w / 2, y0, z - w / 2, x + w / 2, y0 + h * 0.72f, z + w / 2, body, rx, 0, rz, x, y0, z));
            list.Add(MfR(x - w * 0.32f, y0 + h * 0.72f, z - w * 0.32f, x + w * 0.32f, y0 + h, z + w * 0.32f, tip, rx, 0, rz, x, y0, z));
        }
        return list;
    }

    /// <summary>Quarz: ein Büschel aus vier hellen Säulen mit Spitze auf einem flachen Sockel, die mittlere lang, die anderen schräg nach außen.</summary>
    private static List<ModelBox> MfQuartz()
    {
        int body = MfTile(MaterialFormParts.Quartz), tip = MfTile(MaterialFormParts.QuartzTip);
        var list = new List<ModelBox> { MfB(-2.8f, -0.4f, -2.0f, 2.8f, 0.8f, 2.0f, body, top: body) };
        (float X, float Z, float H, float W, float Rx, float Rz)[] spots =
            [(0, 0, 7.2f, 2.0f, 0, 0), (-1.9f, 0.5f, 5.2f, 1.7f, 0, 18), (2.0f, 0.3f, 5.5f, 1.7f, 0, -16), (0.4f, -1.7f, 4.0f, 1.4f, -14, 0)];
        foreach (var (x, z, h, w, rx, rz) in spots)
        {
            const float y0 = 0.4f;
            list.Add(MfR(x - w / 2, y0, z - w / 2, x + w / 2, y0 + h * 0.74f, z + w / 2, body, rx, 0, rz, x, y0, z));
            list.Add(MfR(x - w * 0.3f, y0 + h * 0.74f, z - w * 0.3f, x + w * 0.3f, y0 + h, z + w * 0.3f, tip, rx, 0, rz, x, y0, z));
        }
        return list;
    }

    /// <summary>Holzkohle: drei Stücke von Ästen, zwei unten nebeneinander, eines obenauf, leicht gegeneinander verdreht, dazu ein abgebrochenes Stück.</summary>
    private static void MfCharcoal(List<ModelBox> list)
    {
        int t = MfTile(MaterialFormParts.Charcoal);
        list.Add(MfR(-3.8f, -2.2f, -2.4f, 3.6f, 0, -0.2f, t, 0, 8, 4, 0, -1.1f, -1.3f));
        list.Add(MfR(-3.4f, -2.1f, 0.2f, 3.9f, 0.1f, 2.4f, t, 0, -10, -5, 0, -1, 1.3f));
        list.Add(MfR(-3.2f, 0, -1.2f, 3.4f, 2.0f, 1.0f, t, 0, 16, 3, 0, 1, 0));
        list.Add(MfR(2.6f, -2.2f, 2.7f, 4.4f, -0.8f, 3.9f, t, 0, 30, 20, 3.5f, -1.5f, 3.3f));
    }
}
