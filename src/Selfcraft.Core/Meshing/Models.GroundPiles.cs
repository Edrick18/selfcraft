using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using MfMetal = Selfcraft.Core.Items.Metal;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was am Boden liegt (<see cref="GroundPiles"/>): Haufen, die mit der Menge wachsen (Models.GroundHeaps.cs), Kleines in den Vierteln des Blocks, lange
/// Werkzeuge zu zweit nebeneinander oder an die Wand gelehnt, Großes allein. Jedes Ding ist sein eigener Körper aus der Hand.
/// </summary>
public static partial class Models
{
    /// <summary>Wie viele Felder hier Körper zeigen (nicht Geschirr, das zeichnet <see cref="Shown"/>).</summary>
    public static int GoodsShown(ushort block, IReadOnlyList<ItemStack> items)
    {
        if (ContainerRules.KindOf(block) != ContainerKind.GroundStorage) return 0;
        int n = 0;
        for (int i = 0; i < items.Count && i < ContainerRules.GroundSlots; i++)
            if (!items[i].IsEmpty && GroundPiles.LiesDown(items[i].Id)) n++;
        return n;
    }

    /// <param name="block">Der Block, in dem es liegt; er sagt, ob es an einer Wand lehnt.</param>
    public static void EmitGoods(MeshData m, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns = null, ushort block = 0)
    {
        var work = GroundWork.Progress.Read(items);
        bool leans = GroundPiles.IsLeaning(block);
        if (!leans && GroundPiles.HeapAt(items) is { } heap)
        {
            var (id, count) = (items[0].Id, items[0].Count);
            if (work is { } top && top.Fits(items)) // das oberste Stück ist in Arbeit, der Rest liegt darunter
            {
                if (count > 1) Copy(m, GroundHeaps.Of(id, count - 1) == heap ? HeapMesh(id, count - 1) : BuildHeap(id, count - 1, 0, heap), sky, light);
                EmitWorked(m, top, BuildHeap(id, count, count - 1), () => Lying(GroundWork.For(id)!.Output, 0, guns), sky, light);
            }
            else Copy(m, Heated(HeapMesh(id, count), items[0]), sky, light);
            return;
        }
        bool pairs = GroundPiles.InPairs(items), single = items.Take(ContainerRules.GroundSlots).Count(s => !s.IsEmpty) == 1;
        for (int i = 0; i < items.Count && i < ContainerRules.GroundSlots; i++)
        {
            var it = items[i];
            if (work is { } busy && busy.Slot == i && busy.Fits(items)) // Models.GroundWork.cs
            {
                bool alone = GroundPiles.FillsBlock(items, i);
                EmitWorked(m, busy, Lying(it.WithCount(1), i, guns, alone), () => Lying(GroundWork.For(it.Id)!.Output, i, guns, alone), sky, light);
                if (it.Count == 1) continue;
                it = it.WithCount(it.Count - 1);
            }
            if (it.IsEmpty || !GroundPiles.LiesDown(it.Id)) continue;
            if (leans) LeanTool(m, UprightTool(it, guns), i % 2, GroundPiles.WallOf(block), sky, light);
            else if (pairs) LayTool(m, UprightTool(it, guns), i % 2, it.Id, sky, light);
            else if (GroundPiles.IsLamp(it.Id)) Pile(m, Item(it.Id), 1, 1, i, 0, QuarterAt(i), (6.4f, 11, 6.4f), 0.8f, sky, light, lit: true);
            else LaySmall(m, it, i, guns, sky, light, GroundPiles.FillsBlock(items, i), single);
        }
    }

    /// <summary>Kleines in seinem Viertel, Großes allein in der Mitte. Liegen in einem Feld mehrere (nach einem Handgriff am Boden), sieht man jedes.</summary>
    private static void LaySmall(MeshData m, ItemStack it, int slot, GunBook? guns, float sky, float light, bool alone, bool single = false)
    {
        var body = GoodsBody(it, guns);
        if (body.IsEmpty) return;
        if (StandsAsTower(m, it, body, slot, sky, light)) return; // Einmachglas und Dosen (Content/Preserves)
        if (it.Count > 1)
        {
            bool wide = alone || single; // solange sonst nichts im Block liegt, haben sie den ganzen
            int count = System.Math.Min(it.Count, MostInAField);
            var (x, _, z) = QuarterAt(slot);
            LaySeveral(m, OneOfMany(Laid(body, GoodsBody(SizedLike(it.Id))), count), count, slot * 7 + it.Id, wide ? (8, 8) : (x, z), wide ? 15 : 7.4f, sky, light);
            return;
        }
        if (TrueLength(it.Id) is > 0 and var length)
        {
            LayStruck(m, OnItsBack(IsArrowhead(it.Id) ? Straight(body) : body), length, alone ? (8, 0, 8) : QuarterAt(slot), alone || single, it.Id * 7 + slot, sky, light);
            return;
        }
        // ein Falter liegt auch allein nicht blockgroß da, sondern etwa so groß, wie er flog
        float most = Entities.Butterflies.SpeciesOf(it.Id) is not null ? 0.6f : alone ? 1 : 0.75f;
        Pile(m, Laid(body, GoodsBody(SizedLike(it.Id))), 1, 1, slot * 7 + it.Id, 0, alone ? (8, 0, 8) : QuarterAt(slot), alone ? (15, 14, 15) : (7.4f, 9, 7.4f), most, sky, light,
            SizeOf(it.Id, true));
    }

    /// <summary>Mehr Stücke zeigt ein Feld nie. Die größte Menge aus einem Handgriff ist kleiner: 13 Filets aus einem riesigen Thunfisch.</summary>
    private const int MostInAField = 16;

    /// <summary>
    /// Mehrere Stücke in einem Feld (Brotscheiben, Filets, junger Käse), jedes für sich zu sehen: in Reihen mit Luft dazwischen. Erst wenn sie dabei zu klein
    /// würden, liegen die Reihen wie Dachziegel übereinander. <paramref name="room"/> ist die Breite, die sie haben (Pixel): das Viertel oder der ganze Block.
    /// </summary>
    private static void LaySeveral(MeshData m, MeshData flat, int count, int seed, (float X, float Z) at, float room, float sky, float light)
    {
        const float Apart = 1.1f, Over = 0.65f, Least = 0.25f; // Abstand in Stückbreiten; so klein darf eins werden, ehe sie übereinander rücken
        var (low, high) = BoundsOf(flat);
        float w = (high.X - low.X) * 16, d = (high.Z - low.Z) * 16;
        (int Cols, float Scale) Fit(float pitch)
        {
            (int Cols, float Scale) best = (1, 0);
            for (int c = 1; c <= count; c++) // so viele nebeneinander, dass jedes möglichst groß bleibt
            {
                int r = (count + c - 1) / c;
                float s = MathF.Min(0.75f, MathF.Min(room / (w * (1 + (c - 1) * Apart)), room / (d * (1 + (r - 1) * pitch))));
                if (s > best.Scale) best = (c, s);
            }
            return best;
        }
        float pitch = Apart;
        var (cols, scale) = Fit(pitch);
        if (scale < Least) (cols, scale) = Fit(pitch = Over);
        int rows = (count + cols - 1) / cols;
        if (pitch > 1 && rows > 1) pitch = MathF.Min(1.35f, (room / (d * scale) - 1) / (rows - 1)); // was an Platz übrig ist, trennt die Reihen
        for (int n = 0; n < count; n++)
        {
            int row = n / cols, col = n % cols, inRow = System.Math.Min(cols, count - row * cols);
            float yaw = ((float)Gen.Hashing.Unit(5137, seed, n, 1) - 0.5f) * 6 + (w > 1.5f * d && (row + col) % 2 == 1 ? 180 : 0); // Längliches liegt Kopf an Schwanz
            float x = at.X + (col - (inRow - 1) / 2f) * w * scale * Apart, z = at.Z + (row - (rows - 1) / 2f) * d * scale * pitch;
            Put(m, flat, scale, yaw, 0, (x, pitch < 1 ? row * 0.2f : 0, z), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), sky, light);
        }
    }

    /// <summary>Ein Stück für viele: ohne die Unterseite, die niemand sieht, und ab sieben ohne seine kleinsten Kanten.</summary>
    private static MeshData OneOfMany(MeshData body, int count)
    {
        if (count > 6) body = Coarse(body, 5);
        var m = new MeshData();
        for (int i = 0; i + 3 < body.VertexCount; i += 4) // je Fläche vier Ecken und sechs Verweise
        {
            if (body.Normals[i * 3 + 1] < -0.9f) continue;
            int shift = m.VertexCount - i;
            for (int v = i; v < i + 4; v++)
                Vertex(m, body.Positions[v * 3], body.Positions[v * 3 + 1], body.Positions[v * 3 + 2], (body.Normals[v * 3], body.Normals[v * 3 + 1], body.Normals[v * 3 + 2]),
                    body.Uvs[v * 2], body.Uvs[v * 2 + 1], (int)body.Layers[v], 1, 1, 0);
            for (int k = i / 4 * 6; k < i / 4 * 6 + 6; k++) m.Indices.Add(body.Indices[k] + shift);
        }
        return m;
    }

    /// <summary>
    /// Geschlagenes und Geschmiedetes liegt so groß da, wie es vom Stein oder vom Amboss kam. Ist es länger als sein Viertel, rückt es zur Mitte, solange es
    /// allein im Block liegt; daneben ist es so klein, dass jedes in seinem Viertel bleibt.
    /// </summary>
    private static void LayStruck(MeshData m, MeshData flat, float length, (float X, float Y, float Z) at, bool single, int seed, float sky, float light)
    {
        var (low, high) = BoundsOf(flat);
        float w = (high.X - low.X) * 16, d = (high.Z - low.Z) * 16, scale = MathF.Min(length, single ? 15.4f : 7.4f) / MathF.Max(w, d);
        float yaw = ((float)Gen.Hashing.Unit(5131, seed, 1, 1) - 0.5f) * MathF.Min(10, 40 / length);
        static float Inside(float at, float size) => System.Math.Clamp(at, MathF.Min(8, size / 2 + 0.4f), MathF.Max(8, 15.6f - size / 2));
        Put(m, flat, scale, yaw, 0, (Inside(at.X, w * scale), 0, Inside(at.Z, d * scale)), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), sky, light);
    }

    /// <summary>Ein einzelnes Stück so hingelegt, wie es in diesem Feld liegt.</summary>
    private static MeshData Lying(ItemStack one, int slot, GunBook? guns, bool alone = false)
    {
        var m = new MeshData();
        LaySmall(m, one.WithCount(1), slot, guns, 1, 1, alone);
        return m;
    }

    private static (float X, float Y, float Z) QuarterAt(int slot) => (slot % 2 == 0 ? 4.1f : 11.9f, 0, slot < 2 ? 4.1f : 11.9f);

    /// <summary>Lang hingelegt, der Kopf im Osten: je Hälfte des Blocks eins.</summary>
    private static void LayTool(MeshData m, MeshData upright, int half, int seed, float sky, float light)
    {
        if (upright.IsEmpty) return;
        var flat = new MeshData(); // Länge nach X, Dicke nach oben
        // Der Kescher hat seinen Beutel hinten (+Z): Er liegt darauf, der Beutel flach gedrückt unter dem Reif, statt wie eine Haube darüber zu stehen
        bool net = seed == ItemIds.ButterflyNet;
        const float behind = 0.8f / 16; // dicker sind Stiel und Reif nicht
        for (int i = 0; i < upright.VertexCount; i++)
        {
            float x = upright.Positions[i * 3], y = upright.Positions[i * 3 + 1], z = upright.Positions[i * 3 + 2];
            var n = (X: upright.Normals[i * 3], Y: upright.Normals[i * 3 + 1], Z: upright.Normals[i * 3 + 2]);
            if (net) (x, z, n.X, n.Z) = (-x, -(z > behind ? behind + (z - behind) * 0.2f : z), -n.X, -n.Z);
            Vertex(flat, y, z, x, (n.Y, n.Z, n.X), upright.Uvs[i * 2], upright.Uvs[i * 2 + 1], (int)upright.Layers[i], 1, 1, 0);
        }
        flat.Indices.AddRange(upright.Indices);
        var (low, high) = BoundsOf(flat);
        float scale = MathF.Min(ToolScale, MathF.Min(15.4f / ((high.X - low.X) * 16), 7.7f / ((high.Z - low.Z) * 16)));
        float yaw = ((float)Gen.Hashing.Unit(5111, seed, half, 1) - 0.5f) * 5;
        Put(m, flat, scale, yaw, 0, (8, 0, half == 0 ? 4 : 12), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), sky, light);
    }

    /// <summary>So groß ist ein Werkzeug am Boden höchstens gegenüber dem in der Hand.</summary>
    private const float ToolScale = 0.85f;

    /// <summary>Schräg an die Wand gestellt, zu der <paramref name="wall"/> zeigt: je Hälfte eins, das rechte eine Spur steiler.</summary>
    private static void LeanTool(MeshData m, MeshData upright, int half, int wall, float sky, float light)
    {
        if (upright.IsEmpty) return;
        var (low, high) = BoundsOf(upright);
        float scale = MathF.Min(ToolScale, MathF.Min(15.4f / ((high.Y - low.Y) * 16), 7.8f / ((high.X - low.X) * 16)));
        var (s, c) = SinCos(half == 0 ? 15 : 12.5f);
        var tilted = new MeshData();
        for (int i = 0; i < upright.VertexCount; i++)
        {
            float y = upright.Positions[i * 3 + 1], z = upright.Positions[i * 3 + 2], ny = upright.Normals[i * 3 + 1], nz = upright.Normals[i * 3 + 2];
            Vertex(tilted, upright.Positions[i * 3], y * c + z * s, -y * s + z * c, (upright.Normals[i * 3], ny * c + nz * s, -ny * s + nz * c),
                upright.Uvs[i * 2], upright.Uvs[i * 2 + 1], (int)upright.Layers[i], 1, 1, 0);
        }
        tilted.Indices.AddRange(upright.Indices);
        (low, high) = BoundsOf(tilted);
        Put(m, tilted, scale, 0, wall, (half == 0 ? 4 : 12, 0, 0.12f), ((low.X + high.X) / 2, low.Y, low.Z), sky, light);
    }

    /// <summary>Ein fertiges Netz im Licht dieser Stelle anfügen.</summary>
    private static void Copy(MeshData m, MeshData body, float sky, float light)
    {
        int start = m.VertexCount, count = body.VertexCount;
        m.Positions.AddRange(body.Positions);
        m.Normals.AddRange(body.Normals);
        m.Uvs.AddRange(body.Uvs);
        m.Layers.AddRange(body.Layers);
        m.Tints.AddRange(body.Tints);
        m.Shades.AddRange(body.Shades);
        System.Runtime.InteropServices.CollectionsMarshal.SetCount(m.SkyLight, start + count);
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.SkyLight)[start..].Fill(sky);
        System.Runtime.InteropServices.CollectionsMarshal.SetCount(m.BlockLight, start + count);
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.BlockLight)[start..].Fill(light);
        m.Indices.EnsureCapacity(m.Indices.Count + body.Indices.Count);
        foreach (int i in body.Indices) m.Indices.Add(start + i);
    }

    /// <summary>Das Bild eines Haufens, solange das Spiel noch nicht weiß, was darauf liegt: drei Barren.</summary>
    private static readonly ModelBox[] PileSign = Separate(
        [.. new[] { (0f, 1.8f), (0f, 8.6f), (3.1f, 5.2f) }.SelectMany(at => MfIngot(ToolMaterials.SurfaceTile(MfMetal.Copper), ToolMaterials.EdgeTile(MfMetal.Copper))
            .Select(b => b with { X0 = b.X0 + 2, X1 = b.X1 + 2, Y0 = b.Y0 + at.Item1, Y1 = b.Y1 + at.Item1, Z0 = b.Z0 + at.Item2, Z1 = b.Z1 + at.Item2 }))]).ToArray();
}
