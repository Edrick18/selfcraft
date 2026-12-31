using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Aussehen der Leitungen: Kabel, Schalter, Durchführung, Akku und Lampen. Geprüft wird, was man im Spiel sehen würde: Die Stränge treffen
/// sich genau dort, wo auch das Netz eine Verbindung kennt, nichts flimmert, und Zustände sind zu unterscheiden.
/// </summary>
public static class ElectricLineModelTests
{
    private static readonly ushort[] AllCables = [.. Cables.Kinds.SelectMany(k => Enumerable.Range(0, 6).Select(m => Cables.Make(k, m)))];
    private static readonly ushort[] Switches = [.. Enumerable.Range(0, 8).Select(n => (ushort)(BlockIds.PowerSwitch + n))];
    private static readonly ushort[] Batteries = [.. Enumerable.Range(0, 5).Select(n => (ushort)(BlockIds.Battery + n))];
    private static readonly ushort[] LampIds = [.. ElectricLamps.Kinds.SelectMany(k => Enumerable.Range(0, k.Variants).Select(n => (ushort)(k.First + n)))];
    private static readonly ushort[] Own = [.. AllCables, .. Switches, .. Batteries, .. LampIds];

    private static int StrandTile(int kind) => kind switch { 0 => Electrics.TileCopperWire, 1 => Electrics.TileCloth, 3 => Selfcraft.Core.Content.SteelTiles.Tile(Selfcraft.Core.Content.SteelTiles.Sheath), _ => Electrics.TileSheath };

    private static string Name(ushort id) => $"{BlockRegistry.Get(id).Key} ({id})";

    private static bool Same(ushort a, ushort b) => Models.Block(a)!.SequenceEqual(Models.Block(b)!);

    /// <summary>Leser für die Nachbarn: nur diese Versätze sind belegt, der Rest ist Luft.</summary>
    private static Func<int, int, int, ushort> Around(params (BlockPos At, ushort Id)[] set) =>
        (x, y, z) => set.FirstOrDefault(s => s.At == new BlockPos(x, y, z)).Id;

    private static BlockPos Step(int d) => PowerNet.Step(new BlockPos(0, 0, 0), d);

    private static IReadOnlyList<ModelBox> With(ushort id, params (BlockPos At, ushort Id)[] neighbors) => Models.LineContext(id, Around(neighbors));

    private static (float Lo, float Hi) Span(in ModelBox b, int axis) => axis switch { 0 => (b.X0, b.X1), 1 => (b.Y0, b.Y1), _ => (b.Z0, b.Z1) };

    /// <summary>Querschnitte der Stränge auf der Blockgrenze in Richtung <paramref name="d"/> (auf den beiden anderen Achsen, geordnet).</summary>
    /// <param name="slack">So weit darf das Ende eingerückt sein (gegen Flimmern), sonst liegt es genau auf der Grenze.</param>
    private static List<(float U0, float U1, float V0, float V1)> Ends(IReadOnlyList<ModelBox> boxes, int d, int kind, float slack = 0)
    {
        int axis = PowerNet.AxisOf(d), u = axis == 0 ? 1 : 0, v = 3 - axis - u;
        var list = new List<(float, float, float, float)>();
        foreach (var b in boxes)
        {
            if (b.Tile != StrandTile(kind) || b.RotX != 0 || b.RotY != 0 || b.RotZ != 0) continue;
            var s = Span(b, axis);
            if ((d & 1) == 0 ? s.Hi < 16 - slack : s.Lo > slack) continue;
            var (a, c) = (Span(b, u), Span(b, v));
            list.Add((a.Lo, a.Hi, c.Lo, c.Hi));
        }
        list.Sort();
        return list;
    }

    /// <summary>So viele Quader enden drüben haargenau im selben Querschnitt.</summary>
    private static int Alike(List<(float U0, float U1, float V0, float V1)> a, List<(float U0, float U1, float V0, float V1)> b)
    {
        static bool Near(float p, float q) => MathF.Abs(p - q) < 0.001f;
        return a.Count(p => b.Exists(q => Near(p.U0, q.U0) && Near(p.U1, q.U1) && Near(p.V0, q.V0) && Near(p.V1, q.V1)));
    }

    /// <summary>Anteil der Querschnitte <paramref name="of"/>, den <paramref name="by"/> bedeckt (abgetastet, weil sich die Quader überdecken).</summary>
    private static float Covered(List<(float U0, float U1, float V0, float V1)> of, List<(float U0, float U1, float V0, float V1)> by)
    {
        static bool In(List<(float U0, float U1, float V0, float V1)> list, float u, float v) => list.Any(p => u > p.U0 && u < p.U1 && v > p.V0 && v < p.V1);
        int all = 0, hit = 0;
        for (float u = 0.05f; u < 16; u += 0.1f)
        for (float v = 0.05f; v < 16; v += 0.1f)
        {
            if (!In(of, u, v)) continue;
            all++;
            if (In(by, u, v)) hit++;
        }
        return all == 0 ? 0 : (float)hit / all;
    }

    /// <summary>
    /// Kommen die beiden Enden zusammen? Gleiche Art: derselbe Querschnitt, haargenau (dicke Kabel aus mindestens zwei Lagen). Liegt eines der Kabel an der gemeinsamen Grenze
    /// selbst (dort hängt es), liegt es ihr flach an und muss das Ende des anderen nur ganz bedecken. Verschiedene Arten überdecken sich:
    /// der dünnere wenigstens zur Hälfte im dickeren.
    /// </summary>
    private static void AssertMeet(IReadOnlyList<ModelBox> a, int ka, bool flatA, IReadOnlyList<ModelBox> b, int kb, bool flatB, int d, string what)
    {
        int back = PowerNet.Opposite(d);
        float slackA = flatA ? 0.21f : 0, slackB = flatB ? 0.21f : 0;
        var ea = Ends(a, d, ka, slackA);
        var eb = Ends(b, back, kb, slackB);
        Assert.True(ea.Count > 0 && eb.Count > 0, $"{what}: ein Strang endet vor der Grenze ({ea.Count}, {eb.Count})");
        if (ka != kb) Assert.True(MathF.Max(Covered(ea, eb), Covered(eb, ea)) > 0.5f, $"{what}: nur {Covered(ea, eb):0.00} und {Covered(eb, ea):0.00} bedeckt");
        else if (!flatA && !flatB) Assert.True(Alike(ea, eb) >= (ka == 0 ? 1 : 2), $"{what}: die Stränge treffen sich versetzt: {string.Join(" ", ea)} gegen {string.Join(" ", eb)}");
        else Assert.True(MathF.Max(flatA ? Covered(eb, ea) : 0, flatB ? Covered(ea, eb) : 0) > 0.9f, $"{what}: Ende nicht bedeckt ({Covered(eb, ea):0.00}, {Covered(ea, eb):0.00})");
    }

    // ---------------- Stränge ----------------

    /// <summary>Alle Paare von Kabeln (Art × Fläche) an allen sechs Seiten: verbunden heißt gleicher Querschnitt an derselben Stelle, sonst nichts.</summary>
    [Test]
    public static void StrandsMeetExactlyWhereTheNetConnects()
    {
        int met = 0, apart = 0;
        foreach (ushort a in AllCables)
        foreach (ushort b in AllCables)
            for (int d = 0; d < 6; d++)
            {
                int back = PowerNet.Opposite(d), ka = Cables.Of(a).Index, kb = Cables.Of(b).Index;
                var ma = With(a, (Step(d), b));
                var mb = With(b, (Step(back), a));
                string what = $"{Name(a)} und {Name(b)} in Richtung {d}";
                if (!Cables.Touches(a, d, b))
                {
                    Assert.True(ReferenceEquals(ma, Models.Block(a)) && ReferenceEquals(mb, Models.Block(b)), $"{what}: nicht verbunden, also kein Strang");
                    apart++;
                    continue;
                }
                AssertMeet(ma, ka, Cables.MountDir(a) == d, mb, kb, Cables.MountDir(b) == back, d, what);
                met++;
            }
        Console.WriteLine($"        {met} Paare verbunden, {apart} nicht");
        Assert.True(met > 1000, "die meisten Paare verbinden sich");
    }

    /// <summary>Um die Außenkante: Beide Stränge ragen über ihre Grenze und durchdringen sich in der Ecke; ein voller Block davor trennt sie.</summary>
    [Test]
    public static void StrandsMeetAroundOuterEdges()
    {
        int met = 0;
        foreach (ushort a in AllCables)
        foreach (ushort b in AllCables)
            for (int d = 0; d < 6; d++)
            {
                int mount = Cables.MountDir(a);
                if (PowerNet.AxisOf(mount) == PowerNet.AxisOf(d) || Cables.MountDir(b) != PowerNet.Opposite(d)) continue;
                var at = PowerNet.Step(Step(d), mount);
                var back = new BlockPos(-at.X, -at.Y, -at.Z);
                string what = $"{Name(a)} und {Name(b)} um die Kante {d}";
                var ma = With(a, (at, b));
                var mb = With(b, (back, a));
                var outA = ma.Where(p => p.Tile == StrandTile(Cables.Of(a).Index) && Beyond(p, d)).ToList();
                var outB = mb.Where(p => p.Tile == StrandTile(Cables.Of(b).Index) && Beyond(p, PowerNet.Opposite(mount))).ToList();
                Assert.True(outA.Count > 0 && outB.Count > 0, $"{what}: ein Strang hört an der Kante auf");
                float shared = outA.Max(p => outB.Max(q => Shared(p, q, at)));
                float half = Cables.Of(a).Index == 0 || Cables.Of(b).Index == 0 ? 0.6f : 1.3f; // halbe Dicke des dünneren
                Assert.True(shared > half * half * half, $"{what}: in der Ecke bleibt eine Lücke ({shared:0.00} px³)");
                Assert.True(ReferenceEquals(With(a, (at, b), (Step(d), BlockIds.Stone)), Models.Block(a)), $"{what}: durch den Stein davor geht kein Strang");
                met++;
            }
        Assert.Equal(Cables.Kinds.Length * Cables.Kinds.Length * 24, met, "je Artenpaar 24 Kanten");

        static bool Beyond(in ModelBox b, int d) => (d & 1) == 0 ? Span(b, d >> 1).Hi > 16.5f : Span(b, d >> 1).Lo < -0.5f;
        static float Shared(in ModelBox p, in ModelBox q, BlockPos at)
        {
            float v = 1;
            for (int axis = 0; axis < 3; axis++)
            {
                var (a, b) = (Span(p, axis), Span(q, axis));
                float shift = 16 * (axis == 0 ? at.X : axis == 1 ? at.Y : at.Z);
                v *= MathF.Max(0, MathF.Min(a.Hi, b.Hi + shift) - MathF.Max(a.Lo, b.Lo + shift));
            }
            return v;
        }
    }

    /// <summary>Kabel an Schaltern, Lampen, Durchführung, Akku und Maschinen: das Kabel reicht bis an die Grenze, und das kleine Teil streckt ihm denselben Strang entgegen.</summary>
    [Test]
    public static void CablesReachFittingsAndMachines()
    {
        ushort[] parts = [.. Switches, .. LampIds, BlockIds.CableDuct, BlockIds.Battery, BlockIds.Dynamo, BlockIds.ElectricMotor, BlockIds.DoorDrive];
        int stubs = 0;
        foreach (ushort part in parts)
        foreach (ushort cable in AllCables)
            for (int d = 0; d < 6; d++)
            {
                if (!Cables.Touches(cable, d, part)) continue;
                int back = PowerNet.Opposite(d), kind = Cables.Of(cable).Index;
                string what = $"{Name(cable)} zu {Name(part)} in Richtung {d}";
                var own = With(cable, (Step(d), part));
                bool flat = Cables.MountDir(cable) == d;
                if (flat && Models.HasLineContext(part)) continue; // an Schaltern und Lampen hält kein Kabel
                Assert.True(Ends(own, d, kind, flat ? 0.21f : 0).Count > 0, $"{what}: das Kabel endet vor der Grenze");
                if (!Models.HasLineContext(part) || Electrics.MountDir(part) == back) continue; // das Gehäuse reicht bis an die Grenze, oder die Lampe hängt an dieser Fläche
                AssertMeet(own, kind, flat, With(part, (Step(back), cable)), kind, false, d, what);
                stubs++;
            }
        Assert.True(stubs > 500, $"nur {stubs} Anschlüsse geprüft");
        // zwei Lampen nebeneinander versorgen sich nicht: kein Draht dazwischen
        ushort lamp = ElectricLamps.Kinds[0].First;
        Assert.True(ReferenceEquals(With(lamp, (Step(0), lamp)), Models.Block(lamp)), "zwischen zwei Lampen kein Draht");
    }

    /// <summary>Innen hängt jedes Kabelmodell zusammen: Von jedem Quader kommt man über Berührungen zu jedem anderen.</summary>
    [Test]
    public static void EveryStrandLeadsToTheKnot()
    {
        var rng = new Random(7);
        ushort[] others = [.. AllCables, BlockIds.CableDuct, BlockIds.Battery, BlockIds.Dynamo, .. LampIds, .. Switches];
        for (int n = 0; n < 1500; n++)
        {
            ushort id = AllCables[rng.Next(AllCables.Length)];
            var model = With(id, RandomNeighbors(rng, others));
            var seen = new HashSet<int> { 0 };
            var queue = new Queue<int>(seen);
            while (queue.TryDequeue(out int k))
                for (int j = 0; j < model.Count; j++)
                    if (!seen.Contains(j) && Enumerable.Range(0, 3).All(x => Span(model[k], x).Lo <= Span(model[j], x).Hi + 0.21f && Span(model[j], x).Lo <= Span(model[k], x).Hi + 0.21f))
                    {
                        seen.Add(j);
                        queue.Enqueue(j);
                    }
            Assert.True(seen.Count == model.Count, $"{Name(id)}: {model.Count - seen.Count} Quader hängen in der Luft (Schlüssel {n})");
        }
    }

    private static (BlockPos, ushort)[] RandomNeighbors(Random rng, ushort[] from)
    {
        var list = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
            if ((x, y, z) != (0, 0, 0) && rng.NextDouble() < 0.45) list.Add((new BlockPos(x, y, z), from[rng.Next(from.Length)]));
        return [.. list];
    }

    /// <summary>
    /// Die Stränge zeigen genau die Nachbarn, mit denen das Netz rechnet. Geprüft am Kupferkabel: Es läuft auf Haltern, berührt also nur
    /// dort eine Blockgrenze, wo es weitergeht; der Weg ist bei allen Arten derselbe.
    /// </summary>
    [Test]
    public static void PictureAndNetAgree()
    {
        var rng = new Random(11);
        ushort[] others = [.. AllCables, .. AllCables, .. Switches, .. LampIds, BlockIds.CableDuct, BlockIds.Battery, BlockIds.Dynamo, BlockIds.Stone];
        for (int n = 0; n < 3000; n++)
        {
            ushort id = AllCables[rng.Next(6)];
            const int kind = 0;
            var p = new BlockPos(0, 200, 0);
            var w = new ElectricTests.Blocks();
            w.Set[p] = id;
            var near = RandomNeighbors(rng, others);
            foreach (var (at, other) in near) w[at.X, 200 + at.Y, at.Z] = other;
            var links = PowerGrid.Links(w, p, id).ToHashSet();
            var model = With(id, near);
            for (int d = 0; d < 6; d++)
            {
                bool side = links.Contains(PowerNet.Step(p, d));
                bool around = PowerNet.AxisOf(d) != PowerNet.AxisOf(Cables.MountDir(id)) && links.Contains(Cables.Around(p, Cables.MountDir(id), d));
                Assert.Equal(side || around, Ends(model, d, kind).Count > 0, $"{Name(id)} in Richtung {d} (Welt {n})");
                Assert.Equal(around, model.Any(b => (d & 1) == 0 ? Span(b, d >> 1).Hi > 16.5f : Span(b, d >> 1).Lo < -0.5f), $"{Name(id)} um die Kante {d} (Welt {n})");
            }
        }
    }

    [Test]
    public static void SameNeighborsGiveTheSameModel()
    {
        var rng = new Random(3);
        ushort[] others = [.. AllCables, .. LampIds, BlockIds.CableDuct];
        for (int n = 0; n < 300; n++)
        {
            ushort id = n % 3 == 0 ? LampIds[rng.Next(LampIds.Length)] : AllCables[rng.Next(AllCables.Length)];
            if (!Models.HasLineContext(id)) continue;
            var near = RandomNeighbors(rng, others);
            var first = With(id, near);
            Assert.True(ReferenceEquals(first, With(id, near)), $"{Name(id)}: jedes Mal ein neues Modell");
            Assert.True(ReferenceEquals(first, Models.LineModel(Models.LineKey(id, Around(near)))), "der Schlüssel führt zum selben Modell");
        }
    }

    // ---------------- Maße und Flimmern ----------------

    /// <summary>
    /// Jedes Modell bleibt in seinem Block. Einzige Ausnahme: Der Strang um eine Außenkante füllt die Ecke und ragt dazu nach dieser Seite
    /// ein Stück hinaus.
    /// </summary>
    [Test]
    public static void ModelsStayInTheirBlock()
    {
        const float eps = 0.02f / 16;
        foreach (ushort id in Own.Append(BlockIds.CableDuct))
        {
            if (Models.Block(id) is { } block) Inside(Models.Bounds(block), $"{Name(id)}");
            var item = Models.Item(id).Positions; // um den Mittelpunkt
            float Edge(int axis, bool max) => 0.5f + (max ? item.Where((_, i) => i % 3 == axis).Max() : item.Where((_, i) => i % 3 == axis).Min());
            Inside((Edge(0, false), Edge(1, false), Edge(2, false), Edge(0, true), Edge(1, true), Edge(2, true)), $"{Name(id)} als Gegenstand");
        }
        var rng = new Random(5);
        ushort[] others = [.. AllCables, .. LampIds, .. Switches, BlockIds.CableDuct, BlockIds.Battery];
        ushort[] lines = [.. Own.Where(Models.HasLineContext)];
        for (int n = 0; n < 3000; n++)
        {
            ushort id = lines[rng.Next(lines.Length)];
            var near = Around(RandomNeighbors(rng, others));
            var b = Models.Bounds(Models.LineContext(id, near));
            for (int d = 0; d < 6; d++)
            {
                int mount = Electrics.MountDir(id);
                float over = d switch { 0 => b.X1 - 1, 1 => -b.X0, 2 => b.Y1 - 1, 3 => -b.Y0, 4 => b.Z1 - 1, _ => -b.Z0 };
                var (s, h) = (PowerNet.Dirs[d], PowerNet.Dirs[mount]);
                bool around = PowerNet.AxisOf(d) != PowerNet.AxisOf(mount)
                              && Cables.TouchesAround(id, d, near(s.X, s.Y, s.Z), near(s.X + h.X, s.Y + h.Y, s.Z + h.Z));
                float most = around ? Models.LineOverhang / 16 : eps;
                Assert.True(over <= most, $"{Name(id)} ragt in Richtung {d} um {over * 16:0.00} Pixel hinaus");
            }
        }

        static void Inside((float X0, float Y0, float Z0, float X1, float Y1, float Z1) b, string what) =>
            Assert.True(b.X0 >= -eps && b.Y0 >= -eps && b.Z0 >= -eps && b.X1 <= 1 + eps && b.Y1 <= 1 + eps && b.Z1 <= 1 + eps, $"{what} ragt hinaus: {b}");
    }

    /// <summary>
    /// Zimmer voller Leitungen, so gesetzt, wie ein Spieler es könnte: Weder in einem Modell noch zwischen Nachbarn liegen zwei Flächen
    /// deckungsgleich übereinander.
    /// </summary>
    [Test]
    public static void NothingFlickersInWiredRooms()
    {
        var pos = new ChunkPos(0, 3, 0);
        int parts = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var rng = new Random(seed);
            var map = Air();
            // ein Klotz mit Stufen: Innenecken, Außenkanten, Wände, Decke
            for (int x = 10; x <= 14; x++)
            for (int z = 10; z <= 14; z++)
            {
                map.SetBlock(new BlockPos(x, 104, z), BlockIds.Stone);
                map.SetBlock(new BlockPos(x, 108, z), BlockIds.Stone);
                if (x == 10 || z == 10 || x == 12 && z == 12) for (int y = 105; y < 108; y++) map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
            }
            for (int n = 0; n < 60; n++)
            {
                var at = new BlockPos(rng.Next(9, 16), rng.Next(103, 110), rng.Next(9, 16));
                if (map.GetBlock(at) != BlockIds.Air) continue;
                ushort? id = rng.Next(8) switch
                {
                    0 => BlockIds.Battery,
                    1 => BlockIds.CableDuct,
                    2 => ElectricLamps.Place(map, at, ElectricLamps.Kinds[rng.Next(3)].First, rng.Next(4), rng.Next(6)),
                    3 when Enumerable.Range(0, 4).Select(f => Facings.Make(BlockIds.PowerSwitch, f)).FirstOrDefault(s => Cables.Holds(map, at, s)) is > 0 and var s
                        => Electrics.With(s, rng.Next(2) == 0),
                    _ => Cables.Place(map, at, Cables.Kinds[rng.Next(3) == 0 ? rng.Next(Cables.Kinds.Length) : seed % Cables.Kinds.Length].First, rng.Next(4), rng.Next(6)),
                };
                if (id is not { } part) continue;
                map.SetBlock(at, part);
                parts++;
            }
            var mesh = ChunkMesher.Build(map, pos).Opaque;
            var hits = FlickerTests.Pairs(mesh, [.. Enumerable.Range(0, mesh.VertexCount / 4).Select(q => $"Kachel {mesh.Layers[q * 4] - BlockRegistry.TileElectric0}")]).ToList();
            Assert.True(hits.Count == 0, $"Zimmer {seed}: {hits.Count} Paare flimmernder Flächen: {string.Join("; ", hits.Take(4))}");
        }
        Assert.True(parts > 800, $"nur {parts} Teile gesetzt");
    }

    private static ChunkMap Air()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 2; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
        return map;
    }

    /// <summary>Ein Kabel am Rand des Chunks: Ändert sich der Nachbar drüben, auch der um die Kante, sieht das Netz hier anders aus.</summary>
    [Test]
    public static void StrandsCrossChunkBorders()
    {
        var pos = new ChunkPos(0, 3, 0);
        var map = Air();
        map.SetBlock(new BlockPos(31, 103, 8), BlockIds.Stone);
        map.SetBlock(new BlockPos(31, 104, 8), Cables.Make(Cables.Kinds[0], 3));
        int alone = ChunkMesher.Build(map, pos).Opaque.VertexCount;
        float Reach() => ChunkMesher.Build(map, pos).Opaque.Positions.Where((_, i) => i % 3 == 0).Max();
        Assert.True(Reach() <= 32, "allein endet es im Block");

        map.SetBlock(new BlockPos(32, 103, 8), Cables.Make(Cables.Kinds[0], 1)); // drüben um die Außenkante, schräg im Nachbarchunk
        Assert.True(Reach() > 32.1f, "der Strang geht um die Kante in den Nachbarchunk");
        map.SetBlock(new BlockPos(32, 103, 8), BlockIds.Air);
        Assert.Equal(alone, ChunkMesher.Build(map, pos).Opaque.VertexCount, "ohne Partner wieder wie zuvor");

        map.SetBlock(new BlockPos(32, 104, 8), Cables.Make(Cables.Kinds[0], 3));
        var joined = ChunkMesher.Build(map, pos).Opaque;
        bool end = false;
        for (int v = 0; v < joined.VertexCount; v++)
            end |= (int)joined.Layers[v] == Electrics.TileCopperWire && joined.Positions[v * 3] == 32 && joined.Positions[v * 3 + 1] > 8.05f;
        Assert.True(end, "der Strang reicht genau bis zur Chunkgrenze");
    }

    // ---------------- Zustände ----------------

    [Test]
    public static void OnAndOffLookDifferent()
    {
        foreach (ushort off in Switches.Concat(LampIds).Where(id => !Electrics.IsOn(id)))
        {
            ushort on = Electrics.With(off, true);
            var kind = ElectricLamps.Of(off);
            if (kind is { Tall: true } && !ElectricLamps.Placement(off).Top) continue; // der Mast der Hoflampe hat kein Licht
            Assert.True(!Same(off, on), $"{Name(off)}: an und aus sehen gleich aus");
            if (kind is null) continue;
            bool Lit(ushort id) => Models.Block(id)!.Any(b => Models.TileGlows(b.Tile));
            Assert.True(Lit(on) && !Lit(off), $"{Name(off)}: leuchtet nur an");
            Assert.True(BlockRegistry.Emission(on) > 0 && BlockRegistry.Emission(off) == 0, $"{Name(off)}: gibt nur an Licht");
        }
        // Der offene Hebel steht weit von der Wand ab, geschlossen liegt er flach an
        static float Depth(ushort id) => Models.Bounds(Models.Block(id)!).Z1;
        Assert.True(Depth(BlockIds.PowerSwitch) > 0.55f, "aus: der Hebel steht vor");
        Assert.True(Depth(Electrics.With(BlockIds.PowerSwitch, true)) < 0.3f, "an: der Hebel liegt an");
    }

    /// <summary>Der gekippte Hebel zeigt an jeder Wand in den Raum, nicht in die Wand oder zur Seite.</summary>
    [Test]
    public static void SwitchLeverPointsIntoTheRoom()
    {
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(BlockIds.PowerSwitch, f);
            var (dx, _, dz) = PowerNet.Dirs[PowerNet.Opposite(Electrics.MountDir(id))];
            var lever = Models.Block(id)!.Where(b => b.RotX != 0 || b.RotZ != 0).ToList();
            Assert.True(lever.Count >= 4, "Messer, Steg und Griff kippen");
            var b = Models.Bounds(lever);
            float x = (b.X0 + b.X1) / 2 - 0.5f, z = (b.Z0 + b.Z1) / 2 - 0.5f;
            float away = dx != 0 ? (dx > 0 ? b.X1 : 1 - b.X0) : dz > 0 ? b.Z1 : 1 - b.Z0;
            Assert.True(away > 0.55f, $"Richtung {f}: der Hebel reicht nur {away:0.00} in den Raum");
            Assert.True(MathF.Abs(dx != 0 ? z : x) < 0.05f, $"Richtung {f}: der Hebel steht schief ({x:0.00}, {z:0.00})");
        }
    }

    /// <summary>Fünf Ladestände: von jeder der vier Seiten zählt man so viele leuchtende Lampen, wie der Stand sagt, die übrigen dunkel.</summary>
    [Test]
    public static void BatteryShowsItsChargeOnAllFourSides()
    {
        for (int level = 0; level < 5; level++)
        {
            var model = Models.Block(Batteries[level])!;
            foreach (int d in new[] { 0, 1, 4, 5 })
            {
                int Count(int tile) => model.Count(b => b.Tile == tile && ((d & 1) == 0 ? Span(b, d >> 1).Hi > 15.8f : Span(b, d >> 1).Lo < 0.2f));
                Assert.Equal(level, Count(Electrics.TileCellOn), $"Stand {level}, Seite {d}: leuchtende Lampen");
                Assert.Equal(4 - level, Count(Electrics.TileCellOff), $"Stand {level}, Seite {d}: dunkle Lampen");
            }
        }
        // und nichts verdeckt sie: vor der Lampe steht an jeder Seite kein anderer Quader
        foreach (var lamp in Models.Block(Batteries[4])!.Where(b => b.Tile == Electrics.TileCellOn))
            Assert.True(lamp.X0 < 0.2f || lamp.X1 > 15.8f || lamp.Z0 < 0.2f || lamp.Z1 > 15.8f, "die Lampen sitzen vorn");
        static float Contrast(int on, int off)
        {
            static double Mean(int tile) => TextureAtlas.BuildTileRgba(tile).Where((_, i) => i % 4 < 3).Average(c => c);
            return (float)(Mean(on) - Mean(off));
        }
        Assert.True(Contrast(Electrics.TileCellOn, Electrics.TileCellOff) > 80, "leuchtende und dunkle Lampen heben sich ab");
        Assert.True(Contrast(Electrics.TileGlassOn, Electrics.TileGlassOff) > 50 && Contrast(Electrics.TileShadeOn, Electrics.TileShade) > 15, "Glas und Schirm werden heller");
    }

    /// <summary>Symbole von Kabeln, Lampen und den übrigen Teilen: je zwei unterscheiden sich in einem großen Teil der Bildpunkte.</summary>
    [Test]
    public static void IconsAreEasyToTellApart()
    {
        ushort[] ids = [.. Cables.Kinds.Select(k => k.First), BlockIds.CableDuct, BlockIds.PowerSwitch, BlockIds.Battery, .. ElectricLamps.Kinds.Select(k => k.First)];
        var icons = ids.Select(id => TextureAtlas.BuildTileRgba(Electrics.IconTile(id))).ToArray();
        for (int i = 0; i < ids.Length; i++)
        {
            int filled = Enumerable.Range(0, icons[i].Length / 4).Count(p => icons[i][p * 4 + 3] > 0);
            Assert.True(filled > icons[i].Length / 4 * 0.15, $"{Name(ids[i])}: Symbol fast leer ({filled} Punkte)");
            for (int j = i + 1; j < ids.Length; j++)
            {
                int differ = 0, any = 0;
                for (int p = 0; p < icons[i].Length; p += 4)
                {
                    bool a = icons[i][p + 3] > 0, b = icons[j][p + 3] > 0;
                    if (!a && !b) continue;
                    any++;
                    if (a != b || Enumerable.Range(0, 3).Sum(c => System.Math.Abs(icons[i][p + c] - icons[j][p + c])) > 60) differ++; // gedämpfte Farben liegen näher beieinander
                }
                Assert.True(differ > any * 0.5, $"Symbole von {Name(ids[i])} und {Name(ids[j])}: nur {100 * differ / any} % verschieden");
            }
        }
    }

    // ---------------- Licht ----------------

    /// <summary>Elektrisches Licht brennt ruhig: Seine Ecken tragen den Anteil, der das Flackern abstellt; Fackeln flackern weiter.</summary>
    [Test]
    public static void ElectricLightIsSteadyAndFireIsNot()
    {
        var pos = new ChunkPos(0, 3, 0);
        ushort bulb = Electrics.With(ElectricLamps.Kinds[0].First, true);
        ChunkMap Hall(params (int X, ushort Id)[] lights)
        {
            var map = Air();
            for (int x = 1; x <= 30; x++)
            for (int z = 4; z <= 12; z++)
            for (int y = 100; y <= 105; y++)
                if (y is 100 or 105 || x is 1 or 30 || z is 4 or 12) map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
            foreach (var (x, id) in lights) map.SetBlock(new BlockPos(x, 101, 8), id);
            return map;
        }
        static float Steady(MeshData m, int v) => v < m.Steady.Count ? m.Steady[v] : 0;

        var lamp = ChunkMesher.Build(Hall((8, bulb)), pos).Opaque;
        int lit = 0;
        for (int v = 0; v < lamp.VertexCount; v++)
            if (lamp.BlockLight[v] > 0)
            {
                Assert.True(Steady(lamp, v) > 0.99f, $"Ecke {v} im Lampenlicht flackert ({Steady(lamp, v):0.00})");
                lit++;
            }
        Assert.True(lit > 100 && lamp.Cool.Count == 0, "das Lampenlicht ist warm");
        Assert.Equal(0, ChunkMesher.Build(Hall((8, BlockIds.Torch)), pos).Opaque.Steady.Count, "Fackellicht flackert, das Fach fehlt");

        var both = ChunkMesher.Build(Hall((5, bulb), (24, BlockIds.Torch)), pos).Opaque;
        float At(float x) => Enumerable.Range(0, both.VertexCount).Where(v => both.Positions[v * 3] == x && both.Positions[v * 3 + 1] == 5 && both.Normals[v * 3 + 1] == 1).Average(v => Steady(both, v));
        Assert.True(At(6) > 0.95f && At(23) < 0.05f && At(16) is > 0.02f and < 0.98f, $"dazwischen gemischt: {At(6):0.00}, {At(16):0.00}, {At(23):0.00}");

        // Die Ladelampen des Akkus leuchten selbst, ohne Licht abzugeben: auch sie stehen still
        var battery = ChunkMesher.Build(Hall((8, Batteries[4])), pos).Opaque;
        Assert.True(Enumerable.Range(0, battery.VertexCount).Where(v => (int)battery.Layers[v] == Electrics.TileCellOn).All(v => Steady(battery, v) == 1), "Ladelampen flackern nicht");

        // die Stärke des Lichts bleibt, wie die Spielregeln sie kennen
        var map = Hall((5, bulb), (24, BlockIds.Torch), (14, BlockIds.GlowShroom));
        var plain = LightRegion.Compute(map, 0, 90, 0, 32, 32, 32);
        var toned = LightRegion.Copy(map, 0, 90, 0, 32, 32, 32);
        toned.ComputeLight(map, tones: true);
        Assert.True(plain.Steady is null && plain.Block.AsSpan().SequenceEqual(toned.Block), "die Lichtstärken bleiben gleich");
    }

    /// <summary>Der Kasten zum Anvisieren umschließt, was man sieht: höchstens gut einen Pixel daneben.</summary>
    [Test]
    public static void AimBoxesFitTheModels()
    {
        var off = new List<string>();
        foreach (ushort id in Switches.Concat(LampIds))
        {
            var m = Models.Bounds(Models.Block(id)!);
            var (x0, y0, z0, x1, y1, z1) = BlockRegistry.Get(id).Box;
            (string, float, float)[] sides =
                [("x0", x0, m.X0), ("y0", y0, m.Y0), ("z0", z0, m.Z0), ("x1", x1, m.X1), ("y1", y1, m.Y1), ("z1", z1, m.Z1)];
            foreach (var (side, box, model) in sides)
                if (MathF.Abs(box - model * 16) > 1.3f) off.Add($"{Name(id)}: {side} Kasten {box}, Modell {model * 16:0.0}");
        }
        Assert.True(off.Count == 0, string.Join("; ", off));
    }
}
