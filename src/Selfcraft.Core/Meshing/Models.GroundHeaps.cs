using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Haufen am Boden (<see cref="GroundHeaps"/>): Barren, Bretter und Stangen kreuzweise geschichtet, Leder und Bleche gestapelt, Brocken
/// geschüttet, Erz und Pulver lose verstreut. Ein Haufen aus 64 Stück hätte Tausende Flächen; was im Inneren liegt und niemand sieht, fällt darum weg
/// (<see cref="Heap.Finish"/>), und jeder Haufen wird nur einmal gebaut (<see cref="HeapMesh"/>).
/// </summary>
public static partial class Models
{
    /// <summary>So viele fertige Haufen bleiben gemerkt. In einem Lager liegen meist volle und damit gleiche.</summary>
    private const int HeapsKept = 160;

    private static readonly ConcurrentDictionary<(ushort Item, int Count), MeshData> HeapsBuilt = new();
    private static readonly ConcurrentDictionary<ushort, MeshData> HeapBodies = new();

    /// <summary>Der Haufen aus so vielen Stück, in vollem Licht; geteilt, nicht verändern.</summary>
    internal static MeshData HeapMesh(ushort item, int count)
    {
        if (HeapsBuilt.TryGetValue((item, count), out var known)) return known;
        if (HeapsBuilt.Count >= HeapsKept) HeapsBuilt.Clear();
        return HeapsBuilt[(item, count)] = BuildHeap(item, count);
    }

    /// <summary>Einen Haufen neu bauen, ohne den Speicher. Mit <paramref name="from"/> nur die Stücke ab diesem (geschüttet und gestapelt, für die Arbeit am obersten).</summary>
    /// <param name="kind">Die Art, wenn es nicht die ist, die zu dieser Menge gehört.</param>
    public static MeshData BuildHeap(ushort item, int count, int from = 0, PileKind? kind = null) => Stacked(item, count, from, kind)?.Finish() ?? new MeshData();

    /// <summary>Für die Tests: aus wie vielen Stücken der Haufen gebaut ist und wie viele davon wenigstens eine Fläche zeigen.</summary>
    public static (int Built, int Seen) HeapPieces(ushort item, int count)
    {
        var heap = Stacked(item, count, 0, null);
        if (heap is null) return (0, 0);
        heap.Finish();
        return (heap.Built, heap.Seen);
    }

    private static Heap? Stacked(ushort item, int count, int from, PileKind? kind)
    {
        kind ??= GroundHeaps.Of(item, count);
        if (kind is null) return null;
        count = System.Math.Clamp(count, 1, kind.Size); // ein alter, größerer Haufen sieht voll aus
        from = System.Math.Min(from, count - 1);
        var heap = new Heap();
        switch (kind.Shape)
        {
            case PileShape.Bars: Crossed(heap, item, count, kind, 2, 4); break;
            case PileShape.Bricks: Crossed(heap, item, count, kind, 2, 3); break;
            case PileShape.Tiles: Crossed(heap, item, count, kind, 2, kind.Row, turned: false); break;
            case PileShape.Poles or PileShape.Pipes: Crossed(heap, item, count, kind, 1, kind.Row); break;
            case PileShape.Boards: BoardHeap(heap, item, count, kind.Size); break;
            case PileShape.Sheets: SheetHeap(heap, item, count, kind, from); break;
            case PileShape.Coils: CoilHeap(heap, item, count, kind); break;
            case PileShape.Coals: Poured(heap, item, count * 2, 4, 8.4f, 5.5f, from * 2, kind.Tall * 4f / kind.Size); break; // zwei Brocken je Stück
            case PileShape.Lumps: Poured(heap, item, count, 8, 6.6f, 5, from, kind.Tall * 16f / kind.Size); break;
            case PileShape.Loose: Strewn(heap, item, count, from); break;
        }
        return heap;
    }

    /// <summary>Der Körper eines Stücks im Haufen, flach hingelegt und die längste Seite nach X.</summary>
    private static MeshData HeapBody(ushort item) => HeapBodies.GetOrAdd(item, static id =>
    {
        if (id == ItemIds.Stick) return Straight(Boxes(StickPiece()));
        if (id == ItemIds.Bone) return Boxes(BonePiece(MainTile(id)));
        if (id == ItemIds.BambooStakes) return Straight(Boxes(CanePiece(MainTile(id))));
        if (id == ItemIds.ReedStalk) return Boxes(ReedPiece(MainTile(id)));
        if (GroundPiles.IsStave(id)) return Straight(Boxes(StavePiece(MainTile(id))));
        if (id is ItemIds.PlantFiber or ItemIds.FlaxFibers) return Boxes([.. ReedPiece(MainTile(id)), new(-0.9f, 0, -0.95f, 0.9f, 1.8f, 0.9f, BlockRegistry.TileToolCord)]); // Büschel, mit Zwirn umwickelt
        if (ArmorParts.IsChainRings(id)) return Boxes(RingPiece(MainTile(id)));
        if (id == ItemIds.SteelTube) return Boxes(PipePiece(Rolling.Tile(Rolling.TileTube), Rolling.Tile(Rolling.TileBore), flanged: false));
        if (id == ItemIds.CastIronPipe) return Boxes(PipePiece(MfTile(MaterialFormParts.CastIron), Rolling.Tile(Rolling.TileBore), flanged: true));
        if (id is ItemIds.ClayBall or ItemIds.RedClayBall or ItemIds.FireClay) return Boxes(BallPiece(MainTile(id)));
        if (id == ItemIds.Glass) // nur der Rand, die Scheibe selbst ist durchsichtig; die Schnittkanten decken, sonst zählt niemand die Scheiben im Stapel
        {
            int rim = GT(Glazing.TileRim), edge = Stainless.Tile(Stainless.TileGlass);
            ModelBox Side(float x0, float z0, float x1, float z1) => new(x0, 0, z0, x1, 1, z1, edge, TopTile: rim);
            return Boxes([Side(-7.2f, -7.2f, 7.2f, -6.3f), Side(-7.2f, 6.3f, 7.2f, 7.2f), Side(-7.2f, -6.3f, -6.3f, 6.3f), Side(6.3f, -6.3f, 7.2f, 6.3f)]);
        }
        var shape = GroundPiles.HeapOf(id)?.Shape ?? PileShape.None;
        var body = GoodsBody(id);
        if (shape is PileShape.Poles or PileShape.Pipes || Content.DecoRoofIds.IsRoofTile(id) || id == ItemIds.Feather) body = Straight(body);
        return Laid(Coarse(body, shape switch { PileShape.Bars or PileShape.Bricks or PileShape.Poles => 3, PileShape.Tiles => 4, PileShape.Sheets => 6, PileShape.Coils or PileShape.Loose => 9, _ => 5 }));
    });

    /// <summary>Nur die größten Quader eines Körpers: In einem Haufen aus 64 Stück sieht man die kleinen Kanten nicht, sie kosten aber jedes Mal Flächen.</summary>
    private static MeshData Coarse(MeshData body, int boxes)
    {
        const int Box = 24; // Ecken eines Quaders: sechs Flächen zu vier
        if (body.VertexCount % Box != 0 || body.VertexCount <= boxes * Box) return body;
        float Area(int box)
        {
            float sum = 0;
            for (int f = box * Box; f < (box + 1) * Box; f += 4) sum += FaceArea(body, f);
            return sum;
        }
        var m = new MeshData();
        foreach (int box in Enumerable.Range(0, body.VertexCount / Box).OrderByDescending(Area).Take(boxes))
        {
            int shift = m.VertexCount - box * Box;
            for (int i = box * Box; i < (box + 1) * Box; i++)
                Vertex(m, body.Positions[i * 3], body.Positions[i * 3 + 1], body.Positions[i * 3 + 2], (body.Normals[i * 3], body.Normals[i * 3 + 1], body.Normals[i * 3 + 2]),
                    body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i], 1, 1, 0);
            for (int k = box * 36; k < (box + 1) * 36; k++) m.Indices.Add(body.Indices[k] + shift);
        }
        return m;
    }

    private static float FaceArea(MeshData body, int from)
    {
        System.Numerics.Vector3 P(int k) => new(body.Positions[(from + k) * 3], body.Positions[(from + k) * 3 + 1], body.Positions[(from + k) * 3 + 2]);
        return System.Numerics.Vector3.Cross(P(1) - P(0), P(3) - P(0)).Length();
    }

    private static MeshData Boxes(IReadOnlyList<ModelBox> parts)
    {
        var m = new MeshData();
        Emit(m, parts, 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>Was schräg oder stehend gebaut ist, gerade gerückt: die Länge nach X.</summary>
    private static MeshData Straight(MeshData body)
    {
        float mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
        int n = body.VertexCount;
        for (int i = 0; i < n; i++) (mx, my) = (mx + body.Positions[i * 3] / n, my + body.Positions[i * 3 + 1] / n);
        for (int i = 0; i < n; i++)
        {
            float x = body.Positions[i * 3] - mx, y = body.Positions[i * 3 + 1] - my;
            (xx, yy, xy) = (xx + x * x, yy + y * y, xy + x * y);
        }
        float turn = -0.5f * MathF.Atan2(2 * xy, xx - yy) * 180 / MathF.PI; // die Achse, entlang der die Ecken am weitesten streuen
        if (MathF.Abs(turn) < 4) return body;
        var (s, c) = SinCos(turn);
        var m = new MeshData();
        for (int i = 0; i < body.VertexCount; i++)
            Vertex(m, body.Positions[i * 3] * c - body.Positions[i * 3 + 1] * s, body.Positions[i * 3] * s + body.Positions[i * 3 + 1] * c, body.Positions[i * 3 + 2],
                (body.Normals[i * 3] * c - body.Normals[i * 3 + 1] * s, body.Normals[i * 3] * s + body.Normals[i * 3 + 1] * c, body.Normals[i * 3 + 2]),
                body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i], 1, 1, 0);
        m.Indices.AddRange(body.Indices);
        return m;
    }

    /// <summary>Die Kachel, die an diesem Gegenstand am meisten Fläche hat: für seinen Haufen und seine Splitter.</summary>
    public static int MainTile(ushort item)
    {
        var body = GoodsBody(item);
        var area = new Dictionary<int, float>();
        for (int i = 0; i + 3 < body.VertexCount; i += 4)
        {
            int tile = (int)body.Layers[i];
            area[tile] = area.GetValueOrDefault(tile) + FaceArea(body, i);
        }
        return area.Count == 0 ? ItemRegistry.Get(item).Tile : area.MaxBy(a => a.Value).Key;
    }

    // ---------------- Stücke, die gestapelt anders aussehen als in der Hand ----------------

    /// <summary>Stehend gebaut, damit die Rinde der Länge nach läuft; <see cref="Straight"/> legt ihn hin.</summary>
    private static List<ModelBox> StickPiece()
    {
        int bark = MfTile(MaterialFormParts.Bark), end = BlockRegistry.TileWoodEnd;
        return
        [
            new(-0.75f, -7.5f, -0.75f, 0.75f, -0.6f, 0.75f, bark, end),
            new(-0.5f, -0.6f, -0.6f, 0.95f, 7.4f, 0.8f, bark, end, Du: 0.3f),
        ];
    }

    private static List<ModelBox> BonePiece(int tile) =>
    [
        new(-5, 0.35f, -0.55f, 5, 1.45f, 0.55f, tile, Grain: 0),
        new(-7.3f, 0.1f, -0.95f, -4.9f, 1.6f, 0.05f, tile, Grain: 0),
        new(-7, 0.2f, 0, -4.7f, 1.7f, 0.95f, tile, Grain: 0, Du: 0.4f),
        new(4.7f, 0.1f, -0.95f, 7.1f, 1.6f, 0.05f, tile, Grain: 0),
        new(5, 0.2f, 0, 7.3f, 1.7f, 0.95f, tile, Grain: 0, Du: 0.4f),
    ];

    private static List<ModelBox> CanePiece(int tile)
    {
        var l = new List<ModelBox> { new(-0.65f, -7.6f, -0.65f, 0.65f, 7.6f, 0.65f, tile) };
        foreach (float y in (float[])[-3.6f, 3]) l.Add(new(-0.8f, y, -0.8f, 0.8f, y + 0.5f, 0.8f, tile, Du: 0.5f)); // Knoten
        return l;
    }

    private static List<ModelBox> StavePiece(int tile) =>
    [
        new(-1.7f, -7.7f, 0.1f, 1.6f, -0.4f, 1.9f, tile),
        new(-1.4f, -0.4f, 0, 1.8f, 7.6f, 1.7f, tile, Du: 0.4f, Dv: 0.2f),
    ];

    /// <summary>Ein Rohr: drei Quader ergeben das Achteck, in der dunklen Öffnung sieht man die Bohrung.</summary>
    private static List<ModelBox> PipePiece(int tile, int bore, bool flanged)
    {
        var l = new List<ModelBox>();
        void Ring(float x0, float x1, float r)
        {
            l.Add(new(x0, -r, -r * 0.42f, x1, r, r * 0.42f, tile, Grain: 0));
            l.Add(new(x0, -r * 0.42f, -r, x1, r * 0.42f, r, tile, Grain: 0, Dv: 0.3f));
            l.Add(new(x0, -r * 0.72f, -r * 0.72f, x1, r * 0.72f, r * 0.72f, tile, Grain: 0, Dv: 0.6f));
        }
        Ring(-7.6f, 7.6f, 1.6f);
        if (flanged)
        {
            Ring(-7.7f, -6.6f, 2);
            Ring(6.6f, 7.7f, 2);
        }
        l.Add(new(-7.75f, -0.95f, -0.95f, 7.75f, 0.95f, 0.95f, bore));
        return l;
    }

    /// <summary>Ein Bund Kettenringe im Haufen, zusammengefallen: zwei Ringe, die ineinander hängen.</summary>
    private static List<ModelBox> RingPiece(int tile) =>
    [
        new(-2.7f, 0, -1.6f, 1.1f, 0.7f, -0.8f, tile), new(-2.7f, 0, 0.8f, 1.1f, 0.7f, 1.6f, tile), new(-2.7f, 0.05f, -0.8f, -1.9f, 0.65f, 0.8f, tile), new(0.3f, 0.05f, -0.8f, 1.1f, 0.65f, 0.8f, tile),
        new(-0.7f, 0.6f, -0.45f, 2.7f, 1.3f, 0.45f, tile),
    ];

    private static List<ModelBox> BallPiece(int tile) =>
    [
        new(-3, 0.8f, -2, 3, 4.6f, 2, tile),
        new(-2, 0.8f, -3, 2, 4.6f, 3, tile, Du: 0.3f),
        new(-2.2f, 0, -2.2f, 2.2f, 5.4f, 2.2f, tile, Dv: 0.4f),
    ];

    private static List<ModelBox> ReedPiece(int tile) =>
    [
        new(-7.7f, 0.1f, -0.8f, 6.8f, 0.9f, -0.05f, tile, Grain: 0),
        new(-7, 0.3f, 0.02f, 7.7f, 1.1f, 0.75f, tile, Grain: 0, Du: 0.35f),
        new(-6.4f, 0.95f, -0.45f, 7.2f, 1.7f, 0.3f, tile, Grain: 0, Du: 0.7f),
    ];

    // ---------------- Anordnungen ----------------

    /// <summary><paramref name="ends"/> Stücke hintereinander, <paramref name="rows"/> nebeneinander, die nächste Lage quer darüber.</summary>
    private static void Crossed(Heap heap, ushort item, int count, PileKind kind, int ends, int rows, bool turned = true)
    {
        var body = HeapBody(item);
        if (body.IsEmpty) return;
        var (low, high) = BoundsOf(body);
        int per = ends * rows, layers = (kind.Size / kind.Each + per - 1) / per;
        count = (count + kind.Each - 1) / kind.Each;
        float tall = kind.Tall * 2f / layers, along = 16f / ends, wide = 16f / rows;
        var (length, width, thick) = TrueBar(item) ?? (along - 0.35f, wide - 0.15f, tall);
        if (count > 1 || kind.Shape != PileShape.Bricks) thick = tall; // ein Ziegel allein ist so flach, wie er geformt wurde; im Haufen füllen 24 den Block
        float sx = length / ((high.X - low.X) * 16), sz = width / ((high.Z - low.Z) * 16), sy = thick / ((high.Y - low.Y) * 16);
        for (int n = 0; n < count; n++)
        {
            int layer = n / per, row = n % per / ends, end = n % ends;
            float Off(int salt) => (float)Gen.Hashing.Unit(5103, layer, n, salt) - 0.5f;
            heap.Add(body, (sx, sy, sz), Off(1) * (ends == 1 ? 1.2f : 2.4f), turned ? layer % 2 : 0, ((end + 0.5f) * along + Off(2) * 0.3f, layer * tall, (row + 0.5f) * wide), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2));
        }
        heap.Core(turned ? 1.6f : 2.2f, (count / per - (turned ? 0.4f : 1.7f)) * tall, MainTile(item));
    }

    /// <summary>Länge, Breite und Höhe eines Barrens oder Ziegels, wie er vom Amboss oder vom Tonformen kommt; null, wenn er so groß ist, wie sein Platz im Haufen.</summary>
    private static (float Length, float Width, float Height)? TrueBar(ushort item)
    {
        if (GroundPiles.HeapOf(item) is not { Shape: PileShape.Bars or PileShape.Bricks or PileShape.Tiles } || item == ItemIds.PeatPiece) return null;
        if (item is ItemIds.Brick or ItemIds.RawBrick or ItemIds.FireBrick or ItemIds.RawFireBrick || Content.OreIds.IsKilnBrick(item) || Content.HouseIds.IsCeramic(item)) return (6, 4, 2);
        if (Content.GlazeIds.IsTileItem(item)) return (7, 6, 1); // Keramikfliesen, so groß wie in der Vorlage geformt
        ushort raw = Content.DecoRoofIds.IsRoofTile(item) ? ItemIds.RawRoofTile : item; // alle kommen aus derselben Vorlage
        if (Workpieces.Making(raw).FirstOrDefault() is { } shaped)
        {
            var (wide, deep, high, _) = Workpieces.Single(shaped);
            return (System.Math.Max(wide, deep), System.Math.Min(wide, deep), high);
        }
        return item is ItemIds.WoodShingle or ItemIds.SlatePlate ? null : (Forging.IngotX1 - Forging.IngotX0 + 1, Forging.IngotY1 - Forging.IngotY0 + 1, Forging.IngotHeight);
    }

    /// <summary>Vier Bretter je Lage, jedes mit einem anderen Stück der Maserung und eine Spur vor oder zurück.</summary>
    private static void BoardHeap(Heap heap, ushort item, int count, int size)
    {
        // Die Kachel des Bretterblocks zeigt vier Bretter übereinander, jedes mit einem Stoß: Jedes Stück ist genau eines davon, vom Stoß an
        int tile = BlockRegistry.Get(Boards.BlockOf(item)).TileSide, layers = size / 4;
        float tall = 16f / layers;
        for (int n = 0; n < count; n++)
        {
            int layer = n / 4, row = n % 4;
            float Off(int salt) => (float)Gen.Hashing.Unit(5117, layer, n, salt) - 0.5f;
            float push = Off(1) * 0.7f, z = row * 4 + 0.07f;
            int plank = (n + layer) % 4;
            heap.Add(Boxes([new(0.3f, 0, 0, 15.7f, tall - 0.06f, 3.86f, tile, Grain: 0, Du: TextureAtlas.BoardJoint(tile, plank) / 32f, Dv: plank * 0.25f)]), (1, 1, 1), 0, layer % 2, (8 + push, layer * tall, z + 1.93f), (0.5f, 0, 1.93f / 16));
        }
        heap.Core(1.2f, (count / 4 - 0.4f) * tall, tile);
    }

    /// <summary>Flaches übereinander, jedes ein wenig verdreht; Leder und Tuch als Lappen mit unregelmäßigem Rand. Damit man die Lagen zählen kann, trennt sie eine Fuge,
    /// jede steht gegen die darunter ein wenig vor, und jede zweite ist etwas dunkler.</summary>
    private static void SheetHeap(Heap heap, ushort item, int count, PileKind kind, int from)
    {
        float tall = kind.Tall * 2f / kind.Size, seam = MathF.Min(0.35f, tall * 0.35f), wideX = 7.1f, wideZ = 6.7f;
        if (StruckPiece(item) is { } plate) wideX = wideZ = plate.Longest / 2f; // so groß wie auf dem Amboss; gewalzte Bleche sind größer
        bool cloth = item is ItemIds.Leather or ItemIds.Linen or ItemIds.MordantLinen or ItemIds.Sailcloth or Content.GlazeIds.PinkLinen || Content.GlazeIds.IsDyedLeather(item)
            || DyeItems.KindOf(item) == DyeItemKind.Linen || Content.DyeingIds.IsShadeLinen(item) || item == Content.DyeingIds.SilkCloth;
        var body = item is ItemIds.Glass or ItemIds.Sail or ItemIds.LargeSail ? HeapBody(item) : null; // Bleche und Tücher sind einfache Platten
        int tile = MainTile(item);
        var (low, high) = body is null ? default : BoundsOf(body);
        for (int n = from; n < count; n++)
        {
            float Off(int salt) => (float)Gen.Hashing.Unit(5119, item, n, salt) - 0.5f;
            float gap = n > 0 ? seam : 0, thick = tall - gap; // die Fuge liegt unten: Oben endet der Haufen, wo sein Block endet
            var at = (8 + (n % 2 == 0 ? -0.45f : 0.45f) + Off(1) * 0.2f, n * tall + gap, 8 + (n / 2 % 2 == 0 ? -0.45f : 0.45f) + Off(2) * 0.2f);
            float dim = n % 2 == 0 ? 1 : 0.8f; // nach der Lage, damit sich beim Dazulegen nichts umfärbt
            if (body is null)
                heap.Add(Boxes(cloth ? Lappet(tile, thick, n) : [new(-wideX, 0, -wideZ, wideX, thick - 0.04f, wideZ, tile, Du: Off(4) * 0.4f, Dv: Off(5) * 0.4f)]), (1, 1, 1), Off(3) * 5, cloth ? n % 4 : 0, at, (0, 0, 0), dim: dim);
            else
            {
                float wide = (high.X - low.X) * 16, deep = (high.Z - low.Z) * 16, scale = MathF.Min(14.6f / wide, 14.6f / deep);
                float stretch = MathF.Min(1.35f, 13.6f / (deep * scale)); // Bleche sind breiter als tief: etwas strecken, damit der Stapel den Platz füllt
                heap.Add(body, (scale, thick / ((high.Y - low.Y) * 16), scale * stretch), Off(3) * 5, n % 2 * 2, at, ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2),
                    item == ItemIds.Glass ? -1 : 0.3f, dim); // ein Rahmen verdeckt nicht, was in seiner Mitte liegt
            }
        }
        if (from > 0) return;
        if (item != ItemIds.Glass)
        {
            heap.Core(cloth ? 3 : 9.1f - wideZ, (count - 1) * tall, tile);
            return;
        }
        // Glas auf Glas ist trüb und grün, erst die oberste Scheibe ist durchsichtig
        heap.Core(1.7f, (count - 1.5f) * tall, GT(Glazing.TileRim));
        heap.Add(Boxes([new(-6.4f, 0, -6.4f, 6.4f, tall * 0.4f, 6.4f, GT(Glazing.TileGlass))]), (1, 1, 1), 0, 0, (8, (count - 0.7f) * tall, 8), (0, 0, 0), -1);
    }

    /// <summary>Ein zusammengelegtes Stück Tuch oder Leder: die Mitte und Ränder, die verschieden weit reichen.</summary>
    private static List<ModelBox> Lappet(int tile, float tall, int n)
    {
        float R(int salt) => (float)Gen.Hashing.Unit(5121, n, salt, 3);
        float t = tall - 0.03f, a = 5.6f + R(1) * 0.5f, b = 5.5f + R(2) * 0.5f;
        return
        [
            new(-a, 0, -b, a, t, b, tile, Du: R(3), Dv: R(4)),
            new(-a + 0.6f, 0, -b - 0.8f - R(5), a - 1.2f, t, -b, tile, Du: R(6)),
            new(-a + 1.4f, 0, b, a - 0.5f, t, b + 0.7f + R(7), tile, Du: R(8)),
            new(-a - 0.8f - R(9), 0, -b + 0.8f, -a, t, b - 1.1f, tile, Dv: R(10)),
            new(a, 0, -b + 1.3f, a + 0.7f + R(11), t, b - 0.4f, tile, Dv: R(12)),
        ];
    }

    /// <summary>Vier oder sechs Rollen, Stränge oder Klumpen je Lage, bei sechs drei nebeneinander und die nächste Lage quer.</summary>
    private static void CoilHeap(Heap heap, ushort item, int count, PileKind kind)
    {
        var body = HeapBody(item);
        if (body.IsEmpty) return;
        var (low, high) = BoundsOf(body);
        int row = kind.Row, layers = (kind.Size + row - 1) / row;
        float tall = kind.Tall * 2f / layers, w = (high.X - low.X) * 16, d = (high.Z - low.Z) * 16, scale = (row == 4 ? 7.7f : 5.4f) / MathF.Max(w, d);
        for (int n = 0; n < count; n++)
        {
            int layer = n / row, k = (n + layer) % row;
            float Off(int salt) => (float)Gen.Hashing.Unit(5123, layer, k, salt) - 0.5f;
            int turns = (int)(Gen.Hashing.Unit(5123, layer, k, 9) * 4);
            var (x, z) = row == 4 ? (k % 2 == 0 ? 4.2f : 11.8f, k < 2 ? 4.2f : 11.8f) : (3 + k % 3 * 5, k < 3 ? 4.6f : 11.4f);
            (x, z) = (x + Off(2) * 0.4f, z + Off(3) * 0.4f);
            if (row != 4 && layer % 2 == 1) (x, z) = (z, x);
            for (int t = 0; t < turns; t++) (x, z) = (z, 16 - x); // die Vierteldrehung gilt dem Stück, sein Platz bleibt
            heap.Add(body, (scale, MathF.Min(scale * 1.2f, tall * 1.2f / ((high.Y - low.Y) * 16)), scale), Off(1) * 40, turns,
                (x, layer * tall + k * 0.03f, z), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2));
        }
        heap.Core(4.6f, (count / row - 1) * tall, MainTile(item));
    }

    /// <summary>Wie viel von seinem Umriss ein Körper ausfüllt (0–1, grob): die Quader zusammen gegen den Kasten ringsum.</summary>
    private static float Filled(MeshData body)
    {
        var (low, high) = BoundsOf(body);
        float inside = 0; // Rauminhalt nach dem Satz von Gauß: je Fläche Abstand mal Inhalt durch drei
        for (int i = 0; i + 3 < body.VertexCount; i += 4)
            inside += (body.Positions[i * 3] * body.Normals[i * 3] + body.Positions[i * 3 + 1] * body.Normals[i * 3 + 1] + body.Positions[i * 3 + 2] * body.Normals[i * 3 + 2]) * FaceArea(body, i) / 3;
        return inside / MathF.Max(1e-6f, (high.X - low.X) * (high.Y - low.Y) * (high.Z - low.Z));
    }

    private static readonly (float X, float Z)[] FourSpots = [(4.4f, 4.4f), (11.6f, 4.4f), (4.4f, 11.6f), (11.6f, 11.6f)];

    /// <summary>Acht Stellen je Lage, die mittleren zuerst; die nächste Lage liegt quer und damit in den Lücken.</summary>
    private static readonly (float X, float Z)[] EightSpots = [(5, 8), (11, 8), (8, 3), (8, 13), (3, 3.2f), (13, 12.8f), (13, 3.2f), (3, 12.8f)];

    /// <summary>Durcheinander geschüttet: Die Lagen, jede um <paramref name="step"/> höher, greifen ineinander, damit es ein Haufen ist und kein Turm.</summary>
    private static void Poured(Heap heap, ushort item, int count, int per, float widest, float tallest, int from, float step)
    {
        var body = HeapBody(item);
        if (body.IsEmpty) return;
        var (low, high) = BoundsOf(body);
        float wide = MathF.Max(high.X - low.X, high.Z - low.Z) * 16, tall = (high.Y - low.Y) * 16, scale = MathF.Min(widest / wide, tallest / tall);
        float shrink = Filled(body) > 0.3f ? 0.6f : -1; // Kristalle verdecken nicht, was hinter ihnen liegt
        for (int n = from; n < count; n++)
        {
            int layer = n / per, k = n % per;
            float Off(int salt) => (float)Gen.Hashing.Unit(5107, layer, k, salt) - 0.5f;
            var (x, z) = (per == 4 ? FourSpots : EightSpots)[k];
            if (layer % 2 == 1) (x, z) = (z, 16 - x);
            float lift = MathF.Max(0, MathF.Min(layer * step, 16 - tall * scale)), reach = 7.9f - wide * scale / 2; // nichts ragt aus dem Block
            heap.Add(body, (scale, scale, scale), Off(1) * 360, 0, (8 + System.Math.Clamp(x - 8 + Off(2) * 1.6f, -reach, reach), lift, 8 + System.Math.Clamp(z - 8 + Off(3) * 1.6f, -reach, reach)),
                ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), shrink);
        }
        if (from == 0) heap.Core(3.4f, (count / per - 1.4f) * step, MainTile(item));
    }

    /// <summary>Lose auf dem Boden: jedes Stück für sich an seiner Stelle (<see cref="GroundHeaps.Place"/>), keins genau so groß wie das andere.</summary>
    private static void Strewn(Heap heap, ushort item, int count, int from)
    {
        bool whole = count == 1 && TrueLength(item) > 0; // allein so groß, wie es vom Amboss kam (Nägel und Bänder)
        var body = whole ? OnItsBack(GoodsBody(item)) : HeapBody(item);
        if (body.IsEmpty) return;
        var (low, high) = BoundsOf(body);
        float wide = MathF.Max(high.X - low.X, high.Z - low.Z) * 16, fit = whole ? TrueLength(item) / wide : MathF.Min(4.6f / wide, 3.4f / ((high.Y - low.Y) * 16)), reach = 7.9f - wide * fit / 2;
        for (int n = from; n < count; n++)
        {
            var (x, z, turn) = GroundHeaps.Place(item, n);
            float scale = whole ? fit : fit * (0.84f + 0.16f * (float)Gen.Hashing.Unit(5131, item, n, 9));
            heap.Add(body, (scale, scale, scale), whole ? turn / 30 : turn, 0, (8 + System.Math.Clamp(x - 8, -reach, reach), 0, 8 + System.Math.Clamp(z - 8, -reach, reach)), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), -1);
        }
    }

    /// <summary>
    /// Sammelt die Stücke eines Haufens und lässt weg, was man nicht sieht: Seiten, vor denen ringsum andere Stücke liegen, und die Unterseite.
    /// </summary>
    private sealed class Heap
    {
        private readonly MeshData _all = new();
        private readonly List<(float X0, float Y0, float Z0, float X1, float Y1, float Z1, int Piece)> _solid = [];
        private readonly List<int> _pieceOf = []; // je Fläche das Stück, zu dem sie gehört
        private int _pieces, _cores;

        /// <summary>Stücke im Haufen (ohne den dunklen Kern) und, nach <see cref="Finish"/>, wie viele davon zu sehen sind.</summary>
        public int Built => _pieces - _cores;

        public int Seen { get; private set; }

        private readonly HashSet<int> _core = [];

        /// <param name="shrink">So viel kleiner ist das, was ein Stück sicher verdeckt, als sein Umriss; unter 0 verdeckt es nichts.</param>
        /// <summary>Ein Stück dazu: gestreckt, um die Hochachse gedreht, in Vierteldrehungen um die Mitte des Blocks, mit dem Punkt <paramref name="foot"/> bei <paramref name="at"/> (Pixel).</summary>
        public void Add(MeshData body, (float X, float Y, float Z) scale, float yaw, int turns, (float X, float Y, float Z) at, (float X, float Y, float Z) foot, float shrink = 0.3f, float dim = 1)
        {
            var (s, c) = SinCos(yaw);
            int start = _all.VertexCount;
            (float X, float Z) Turn(float x, float z)
            {
                (x, z) = (x * c + z * s, -x * s + z * c);
                for (int k = 0; k < (turns & 3); k++) (x, z) = (-z, x);
                return (x, z);
            }
            var (bx, bz) = (at.X / 16 - 0.5f, at.Z / 16 - 0.5f);
            for (int k = 0; k < (turns & 3); k++) (bx, bz) = (-bz, bx);
            (float X, float Y, float Z) low = (99, 99, 99), high = (-99, -99, -99);
            for (int i = 0; i < body.VertexCount; i++)
            {
                var (px, pz) = Turn((body.Positions[i * 3] - foot.X) * scale.X, (body.Positions[i * 3 + 2] - foot.Z) * scale.Z);
                float x = 0.5f + bx + px, y = at.Y / 16 + (body.Positions[i * 3 + 1] - foot.Y) * scale.Y, z = 0.5f + bz + pz;
                var (nx, nz) = Turn(body.Normals[i * 3], body.Normals[i * 3 + 2]);
                float ny = body.Normals[i * 3 + 1];
                Vertex(_all, x, y, z, (nx, ny, nz), body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i], Shade(nx, ny, nz) * dim, 1, 0);
                low = (MathF.Min(low.X, x * 16), MathF.Min(low.Y, y * 16), MathF.Min(low.Z, z * 16));
                high = (MathF.Max(high.X, x * 16), MathF.Max(high.Y, y * 16), MathF.Max(high.Z, z * 16));
            }
            foreach (int i in body.Indices) _all.Indices.Add(start + i);
            for (int i = 0; i < body.VertexCount / 4; i++) _pieceOf.Add(_pieces);
            if (shrink < 0) { _pieces++; return; }
            float round = MathF.Max(shrink, MathF.Abs(s) * MathF.Min(high.X - low.X, high.Z - low.Z) * 0.35f); // gedreht füllt es sein Rechteck nicht aus
            _solid.Add((low.X + round, low.Y - 0.05f, low.Z + round, high.X - round, high.Y - 0.05f, high.Z - round, _pieces++));
        }

        /// <summary>Ein dunkler Kern bis zur Höhe <paramref name="top"/>: Durch die Fugen sieht man ihn und nicht die Wiese dahinter.</summary>
        public void Core(float inset, float top, int tile)
        {
            if (top < 0.8f) return;
            int start = _all.VertexCount;
            Emit(_all, [new(inset, 0, inset, 16 - inset, top, 16 - inset, tile)], 0, 0, 0, 1, 0);
            for (int i = start; i < _all.VertexCount; i++) _all.Shades[i] *= 0.5f;
            for (int i = start; i < _all.VertexCount; i += 4) _pieceOf.Add(_pieces);
            _core.Add(_pieces);
            _cores++;
            _solid.Add((inset, -1, inset, 16 - inset, top, 16 - inset, _pieces++));
        }

        public MeshData Finish()
        {
            var m = new MeshData();
            var shown = new HashSet<int>();
            Span<(float X, float Y, float Z)> p = stackalloc (float, float, float)[5];
            for (int f = 0; f < _pieceOf.Count; f++)
            {
                int from = f * 4;
                (float X, float Y, float Z) mid = (0, 0, 0), n = (_all.Normals[from * 3], _all.Normals[from * 3 + 1], _all.Normals[from * 3 + 2]);
                for (int k = 0; k < 4; k++)
                {
                    p[k] = (_all.Positions[(from + k) * 3] * 16, _all.Positions[(from + k) * 3 + 1] * 16, _all.Positions[(from + k) * 3 + 2] * 16);
                    mid = (mid.X + p[k].X / 4, mid.Y + p[k].Y / 4, mid.Z + p[k].Z / 4);
                }
                if (n.Y < -0.9f && mid.Y < 0.3f) continue; // liegt auf dem Boden
                p[4] = mid;
                bool seen = false;
                for (int k = 0; k < 5 && !seen; k++)
                {
                    // ein Stück zur Mitte hin und eine Spur vor der Fläche
                    float far = MathF.Abs(p[k].X - mid.X) + MathF.Abs(p[k].Y - mid.Y) + MathF.Abs(p[k].Z - mid.Z), t = MathF.Min(0.12f, 0.5f / MathF.Max(far, 0.01f));
                    float x = p[k].X * (1 - t) + mid.X * t + n.X * 0.4f, y = p[k].Y * (1 - t) + mid.Y * t + n.Y * 0.4f, z = p[k].Z * (1 - t) + mid.Z * t + n.Z * 0.4f;
                    bool covered = false;
                    foreach (var b in _solid)
                        if (b.Piece != _pieceOf[f] && x > b.X0 && x < b.X1 && y > b.Y0 && y < b.Y1 && z > b.Z0 && z < b.Z1) { covered = true; break; }
                    seen = !covered;
                }
                if (!seen) continue;
                if (!_core.Contains(_pieceOf[f])) shown.Add(_pieceOf[f]);
                int at = m.VertexCount;
                for (int v = from; v < from + 4; v++)
                    Vertex(m, _all.Positions[v * 3], _all.Positions[v * 3 + 1], _all.Positions[v * 3 + 2], n, _all.Uvs[v * 2], _all.Uvs[v * 2 + 1], (int)_all.Layers[v], _all.Shades[v], 1, 0);
                for (int k = 0; k < 6; k++) m.Indices.Add(at + _all.Indices[f * 6 + k] - from);
            }
            Seen = shown.Count;
            return m;
        }
    }
}
