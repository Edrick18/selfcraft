using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Wasserwelt: was am Grund der Gewässer wächst, steht im richtigen Wasser und in der richtigen Tiefe, passt an jeder Chunk-Grenze und verdrängt das
/// Wasser nicht: Es fließt, trägt, zieht und bleibt zurück, wenn man etwas pflückt.
/// </summary>
public static partial class WaterlifeTests
{
    private const int S = WorldConstants.ChunkSize, Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;
    private const long Seed = 4711;

    private static (TerrainGenerator Gen, Climate Climate) World(long seed)
    {
        var climate = new Climate(seed, new WorldSettings(), C);
        return (new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature }, climate);
    }

    /// <summary>Die Welt, wie sie erzeugt wird, Chunk für Chunk bei Bedarf.</summary>
    private sealed class Made(TerrainGenerator gen) : IBlockAccess
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = [];
        public ushort GetBlock(int x, int y, int z)
        {
            var pos = new ChunkPos(x >> 5, y >> 5, z >> 5);
            if (!_chunks.TryGetValue(pos, out var chunk)) _chunks[pos] = chunk = gen.Generate(pos);
            return chunk.Get(x & 31, y & 31, z & 31);
        }
        public bool IsLoaded(int x, int y, int z) => true;
    }

    // ---------------- Wo was wächst ----------------

    private sealed class Tally
    {
        public int Columns, Grown;
        public readonly HashSet<ushort> Kinds = [];
        public double Share => Grown / (double)System.Math.Max(1, Columns);
    }

    [Test]
    public static void EverythingGrowsInItsOwnWaterAndDepth()
    {
        var tally = new Dictionary<string, Tally>();
        foreach (long seed in (long[])[Seed, 777, 20261224])
        {
            var here = new Dictionary<string, int>(); // je Startzahl gleich viele Stellen
            var (gen, climate) = World(seed);
            var world = new Made(gen);
            int warmAt = C;
            while (climate.MeanTemperature(C, warmAt) < 24 && warmAt < C + 40000) warmAt += 100;
            foreach (int cz in (int[])[C, warmAt])
                foreach (var (x, z) in InWater(gen, cz, 9, 4))
                {
                    var g = gen.GroundAt(x, z);
                    int depth = g.Water - g.Height;
                    ushort water = gen.WaterAt(new BlockPos(x, g.Water, z));
                    if (!BlockRegistry.IsStillWater(water)) continue; // Eis
                    double mean = climate.MeanTemperature(x, z);
                    string where = Streams.Is(water) ? "Fluss" : g.Water > Sea ? "See" : mean < TerrainGenerator.CoolSeaBelow ? "Meer kühl" : mean > TerrainGenerator.WarmSeaAbove ? "Meer warm" : "Meer gemischt";
                    if (!tally.TryGetValue(where, out var t)) tally[where] = t = new Tally();
                    if (here.GetValueOrDefault(where) >= 350) continue;
                    here[where] = here.GetValueOrDefault(where) + 1;
                    t.Columns++;
                    ushort low = world.GetBlock(x, g.Height + 1, z);
                    if (depth <= 2 && (BlockIds.IsErratic(low) || BlockIds.IsErratic(world.GetBlock(x, g.Height + 2, z)))) continue; // ein Findling am Ufer steht mit dem Fuß im Wasser
                    if (Waterlife.Is(low) || BlockRegistry.IsOpaque(low)) t.Grown++;
                    bool sea = where.StartsWith("Meer", StringComparison.Ordinal);
                    // Sumpf auf Meereshöhe: dort wächst, was in Seen wächst
                    var habitat = where switch { "Fluss" => WaterHabitat.River, "See" => WaterHabitat.Lake, "Meer kühl" => WaterHabitat.CoolSea, "Meer warm" => WaterHabitat.WarmSea, _ => WaterHabitat.CoolSea | WaterHabitat.WarmSea };
                    for (int y = g.Height + 1; y <= g.Water + 1; y++)
                    {
                        ushort id = world.GetBlock(x, y, z);
                        string at = $"{where}, {depth} tief, {mean:0} Grad, Startzahl {seed}, {x} {y - g.Height} {z}: {BlockRegistry.Get(id).Name}";
                        if (BlockRegistry.IsRock(id) || Waterlife.IsReefRock(id) || id == BlockIds.VentStone) // Riff, Klippe oder Schlot
                            Assert.True(sea && depth >= 4 && g.Water - y >= 2, $"Fels nur im Meer und mit Wasser darüber: {at}");
                        if (Modern.GroupOf(id) != ModernGroup.Waterlife && !Nature.IsWet(id)) continue;
                        var place = Waterlife.PlaceOf(id);
                        t.Kinds.Add(place.Block);
                        Assert.True(place.Fits(habitat, depth) || sea && depth <= 4 && place.Fits(WaterHabitat.Lake, depth), $"richtiges Wasser und richtige Tiefe, {at}");
                        if (!Waterlife.Is(id))
                        {
                            Assert.Equal(y == g.Water + 1, Waterlife.IsAfloat(id), $"was schwimmt, liegt auf der Fläche, Fels darunter, {at}");
                            if (y == g.Water + 1) Assert.True(Waterlife.Holds(world, new BlockPos(x, y, z), id), $"hat Wasser oder nahen Grund unter sich, {at}");
                            continue;
                        }
                        if (where == "Fluss") Assert.Equal(Streams.IndexOf(water), Streams.IndexOf(id), $"dieselbe Strömung wie das Wasser daneben, {at}");
                        Assert.True(y < g.Water || depth == 1 && y == g.Water, $"nie im obersten Block, außer wo es nur einen gibt, {at}");
                        Assert.True(world.GetBlock(x, y - 1, z) != id || Waterlife.IsTall(id) || Waterlife.Clings(id), $"nur Hohes steht übereinander, {at}");
                        Assert.True(Waterlife.Holds(world, new BlockPos(x, y, z), id), $"hat festen Halt, {at}");
                    }
                }
        }
        foreach (var (where, t) in tally) Console.WriteLine($"      {where}: {t.Grown} von {t.Columns} Säulen bewachsen ({t.Share:P0}), {t.Kinds.Count} Arten");
        foreach (string where in (string[])["See", "Fluss", "Meer kühl", "Meer warm"])
        {
            Assert.True(tally.TryGetValue(where, out var t) && t.Columns >= 150, $"{where}: genug Stellen");
            Assert.True(t!.Share is > 0.3 and < 0.75, $"{where}: bewachsen, aber nicht zugewuchert ({t.Share:P0})");
        }
        Assert.True(tally["See"].Kinds.Count >= 9 && tally["Fluss"].Kinds.Count >= 4 && tally["Meer kühl"].Kinds.Count >= 14 && tally["Meer warm"].Kinds.Count >= 14, "überall mehrere Arten");
    }

    /// <summary>
    /// Geflutete Säulen in einem weiten Gitter von Chunks um (Weltmitte, <paramref name="cz"/>), dicht beieinander, damit wenige Chunks entstehen;
    /// <paramref name="around"/> Schritte zu je <paramref name="step"/> Chunks in jede Richtung.
    /// </summary>
    private static IEnumerable<(int X, int Z)> InWater(TerrainGenerator gen, int cz, int around, int step)
    {
        for (int j = -around; j <= around; j++)
        for (int i = -around; i <= around; i++)
        {
            int px = ((C >> 5) + i * step) * S, pz = ((cz >> 5) + j * step) * S;
            for (int z = 1; z < S; z += 5)
            for (int x = 1; x < S; x += 5)
                if (gen.GroundAt(px + x, pz + z).Flooded) yield return (px + x, pz + z);
        }
    }

    /// <summary>In Flecken: Neben Bewachsenem steht viel öfter wieder etwas als im Mittel.</summary>
    [Test]
    public static void ItGrowsInPatches()
    {
        var (gen, _) = World(Seed);
        var world = new Made(gen);
        int columns = 0, grown = 0, beside = 0, both = 0;
        foreach (var (x, z) in InWater(gen, C, 14, 2))
        {
            bool? Has(int px, int pz) => gen.GroundAt(px, pz) is { Flooded: true } g && g.Water - g.Height >= 2 ? Waterlife.Is(world.GetBlock(px, g.Height + 1, pz)) : null;
            if (Has(x, z) is not { } here || Has(x + 2, z) is not { } there) continue;
            columns++;
            if (here) grown++;
            if (!here) continue;
            beside++;
            if (there) both++;
        }
        double share = grown / (double)columns, near = both / (double)System.Math.Max(1, beside);
        Console.WriteLine($"      {columns} Säulen, {share:P0} bewachsen, zwei Blöcke neben Bewachsenem {near:P0}");
        Assert.True(columns > 500 && near > share * 1.35, $"Bestände statt Streu ({near:P0} gegen {share:P0})");
    }

    /// <summary>Die Reihenfolge der Chunks ändert nichts, und kein Bestand bricht an einer Chunk-Grenze ab.</summary>
    [Test]
    public static void ChunkBordersFit()
    {
        var (a, _) = World(Seed);
        var (b, _) = World(Seed);
        var chunks = new List<ChunkPos>();
        for (int far = 0; far < 60 && chunks.Count < 36; far++)
        for (int k = 0; k < System.Math.Max(1, far * 4) && chunks.Count < 36; k++)
        {
            double w = k * System.Math.Tau / System.Math.Max(1, far * 4);
            int cx = (C >> 5) + (int)(System.Math.Cos(w) * far), cz = (C >> 5) + (int)(System.Math.Sin(w) * far);
            if (a.GroundAt(cx * S + 16, cz * S + 16) is not { Flooded: true } g) continue;
            var at = new ChunkPos(cx, (g.Height + 1) >> 5, cz);
            foreach (var pos in (ChunkPos[])[at, new ChunkPos(at.X + 1, at.Y, at.Z)])
                if (!chunks.Contains(pos)) chunks.Add(pos);
        }
        var first = chunks.ToDictionary(p => p, a.Generate);
        int grown = 0;
        foreach (var pos in Enumerable.Reverse(chunks))
        {
            var again = b.Generate(pos);
            for (int y = 0; y < S; y++)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                Assert.Equal(first[pos].Get(x, y, z), again.Get(x, y, z), $"{pos} {x} {y} {z}");
                if (Waterlife.Is(again.Get(x, y, z))) grown++;
            }
        }
        Assert.True(grown > 800, $"in {chunks.Count} Chunks wächst etwas ({grown})");

        // Zwei Säulen nebeneinander tragen an der Naht genauso oft dasselbe wie an jeder anderen Stelle des Chunks; hohe Pflanzen gehen über die
        // Grenze in der Höhe hinweg
        var world = new Made(a);
        var pairs = new int[S];
        var same = new int[S];
        int tallOver = 0;
        foreach (var pos in chunks.Where(p => chunks.Contains(new ChunkPos(p.X + 1, p.Y, p.Z))))
            for (int z = 0; z < S; z++)
            for (int i = 0; i < S; i++)
            {
                int x = pos.X * S + i, wz = pos.Z * S + z;
                if (a.GroundAt(x, wz) is not { Flooded: true } g || a.GroundAt(x + 1, wz) is not { Flooded: true } n || g.Water - g.Height < 2 || n.Water - n.Height < 2) continue;
                pairs[i]++;
                if (Waterlife.Is(world.GetBlock(x, g.Height + 1, wz)) == Waterlife.Is(world.GetBlock(x + 1, n.Height + 1, wz))) same[i]++;
                for (int y = g.Height + 1; y < g.Water; y++)
                    if ((y & 31) == 31 && Waterlife.IsTall(world.GetBlock(x, y, wz)) && world.GetBlock(x, y + 1, wz) == world.GetBlock(x, y, wz)) tallOver++;
            }
        double Share(int i) => same[i] / (double)System.Math.Max(1, pairs[i]);
        double atSeam = Share(S - 1), least = Enumerable.Range(0, S - 1).Min(Share), most = Enumerable.Range(0, S - 1).Max(Share);
        Console.WriteLine($"      gleich wie daneben: an der Naht {atSeam:P0} von {pairs[S - 1]}, innen {least:P0} bis {most:P0}; {tallOver} Pflanzen über eine Höhengrenze");
        Assert.True(pairs[S - 1] > 150 && atSeam > least - 0.03, $"Naht {atSeam:P0}, innen {least:P0} bis {most:P0}");
    }

    // ---------------- Wasser bleibt Wasser ----------------

    [Test]
    public static void PlantsAreWater()
    {
        int seen = 0;
        foreach (var def in BlockRegistry.All.Where(d => Waterlife.Is(d.Id)))
        {
            seen++;
            Assert.True(BlockRegistry.IsStillWater(def.Id) && BlockRegistry.IsLiquid(def.Id), $"{def.Name} ist zugleich Wasser");
            Assert.Equal(0, BlockRegistry.FlowLevel(def.Id), $"{def.Name}: Quelle");
            Assert.True(!def.Solid, $"{def.Name}: man schwimmt hindurch");
            Assert.Equal(BlockRegistry.Get(BlockIds.Water).LightOpacity, def.LightOpacity, $"{def.Name}: so hell wie Wasser");
            Assert.True(!BlockRegistry.IsFreeOnLand(def.Id), $"{def.Name}: kein Platz an Land");
        }
        Assert.True(seen >= 28 + 4 * Waterlife.StreamStates, $"alle Zustände ({seen})");
        for (int k = 0; k < 2 * Streams.Directions; k++)
        {
            ushort water = (ushort)(BlockIds.RiverWater + k);
            foreach (ushort kind in (ushort[])[BlockIds.Crowfoot, BlockIds.RiverGrass, BlockIds.WaterMoss, BlockIds.RiverMussels])
            {
                ushort id = Waterlife.In(kind, water)!.Value;
                Assert.Equal(kind, Modern.ItemOf(id), "bleibt dieselbe Art");
                Assert.Equal(Streams.PaceOf(water), Streams.PaceOf(id), "zieht gleich stark");
                Assert.Equal(Streams.DirectionOf(water), Streams.DirectionOf(id), "in dieselbe Richtung");
            }
            Assert.True(Waterlife.In(BlockIds.Stonewort, water) is null, "Armleuchteralgen stehen nicht in der Strömung");
        }
    }

    [Test]
    public static void NoFormFlickersAndEveryPieceIsPainted()
    {
        List<string> bad = [], sizes = [];
        foreach (var kind in Waterlife.Kinds.Where(k => k.Render == RenderKind.Model))
            for (int variant = 0; variant < Models.VariantsOf(kind.First); variant++)
                foreach (var end in Enum.GetValues<WaterlifeEnd>())
                {
                    var m = new MeshData();
                    Models.Emit(m, Models.WaterlifeForm(kind.First, variant, end), 0, 0, 0, 1, 0);
                    Assert.True(m.VertexCount > 0, $"{kind.Name}, Abwandlung {variant}, {end}: hat eine Form");
                    var labels = Enumerable.Repeat("", m.VertexCount / 4).ToList();
                    if (FlickerTests.Pairs(m, labels).Any()) bad.Add($"{kind.Name} {variant} {end}");
                    // unten steckt es ein Stück im Boden, oben ragt es höchstens eine Spitze weit in das Wasser darüber; nur das Blätterdach reicht bis unter
                    // die Fläche. Was schwimmt, hängt bis einen Block tief ins Wasser
                    float low = Enumerable.Range(0, m.VertexCount).Min(i => m.Positions[i * 3 + 1]), high = Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + 1]);
                    bool afloat = Waterlife.IsAfloat(kind.First);
                    if (low < (afloat ? -1.15f : -0.3f) || high > (afloat ? 1.3f : end == WaterlifeEnd.Canopy && Waterlife.IsTall(kind.First) ? 1.88f : 1.15f) || low > 0.02f) sizes.Add($"{kind.Name} {variant} {end}: {low:0.00} bis {high:0.00}");
                }
        for (int k = 0; k < 2 * Models.WaterlifeVariants; k++) // Wurzeln und Moos an der Uferwand, an jeder der vier Wände
            for (int wall = 2; wall < 6; wall++)
            {
                var m = new MeshData();
                var form = Models.BankGrowth(k % 2 == 0, k / 2);
                if (k % 2 == 0) Models.EmitHanging(m, form, wall, 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
                else Models.EmitClinging(m, form, wall, 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
                if (FlickerTests.Pairs(m, Enumerable.Repeat("", m.VertexCount / 4).ToList()).Any()) bad.Add($"Uferwand {k} {wall}");
                int axis = wall < 4 ? 0 : 2; // steht an seiner Wand und nicht mitten im Wasser
                float far = Enumerable.Range(0, m.VertexCount).Average(i => MathF.Abs(m.Positions[i * 3 + axis] - (wall % 2 == 0 ? 0 : 1)));
                if (far > 0.3f) sizes.Add($"Uferwand {k} {wall}: im Mittel {far:0.00} von der Wand");
            }
        Assert.True(sizes.Count == 0, $"{sizes.Count} Formen passen in der Höhe nicht: {string.Join(", ", sizes.Take(12))}");
        Assert.True(bad.Count == 0, $"{bad.Count} Formen flimmern: {string.Join(", ", bad.Take(8))}");
    }

    // ---------------- Auf dem Server ----------------

    private sealed class Pond : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];

        public Pond()
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = Seed, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off },
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
        }

        public void Until(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, () => Anna.Poll(Events.Add), what, ms);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => Anna.World.GetBlock(b.Pos) == b.Id), "Blöcke stehen", 40000);
        }

        /// <summary>Steinkasten voll Wasser neben Anna, innen 5 × <paramref name="deep"/> × 5; gibt die unterste Wasserecke zurück.</summary>
        public BlockPos Box(int deep, ushort water = BlockIds.Water)
        {
            var from = Feet.Offset(2, 0, -2);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 5; x++)
            for (int z = -1; z <= 5; z++)
            for (int y = -1; y <= deep; y++)
            {
                bool inside = x is >= 0 and < 5 && z is >= 0 and < 5;
                blocks.Add((from.Offset(x, y, z), !inside || y < 0 ? BlockIds.Stone : y < deep ? water : BlockIds.Air));
            }
            Set([.. blocks]);
            return from;
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>Pflücken lässt Wasser zurück, und über einem fehlenden Fuß treibt die ganze Pflanze ab.</summary>
    [Test]
    public static void PickingLeavesWater()
    {
        using var w = new Pond();
        var p = w.Box(5);
        var tall = p.Offset(1, 0, 1);
        var low = p.Offset(3, 0, 3);
        w.Set([.. Enumerable.Range(0, 4).Select(k => (tall.Offset(0, k, 0), BlockIds.Kelp)), (low, BlockIds.Stonewort)]);
        w.Anna.RequestBreak(low);
        w.Until(() => w.Anna.World.GetBlock(low) == BlockIds.Water, "Wasser bleibt zurück");
        w.Anna.RequestBreak(tall.Offset(0, 1, 0));
        w.Until(() => Enumerable.Range(1, 3).All(k => w.Anna.World.GetBlock(tall.Offset(0, k, 0)) == BlockIds.Water), "der Rest darüber treibt ab");
        Assert.Equal(BlockIds.Kelp, w.Anna.World.GetBlock(tall), "der Fuß steht noch");
        Thread.Sleep(1500);
        w.Until(() => true, "Pause");
        for (int x = 0; x < 5; x++)
        for (int z = 0; z < 5; z++)
            Assert.True(BlockRegistry.IsStillWater(w.Anna.World.GetBlock(p.Offset(x, 4, z))), "das Becken ist noch voll");
    }

    /// <summary>Setzen: nur ins Wasser und auf festen Grund; im Fluss bekommt die Pflanze dessen Strömung, was sie nicht verträgt, hält dort nicht.</summary>
    [Test]
    public static void PlantingNeedsWaterAndGround()
    {
        using var w = new Pond();
        var p = w.Box(3);
        ushort stream = Streams.Make(1, 0, fast: false);
        var river = p.Offset(4, 0, 4);
        w.Set((river, stream), (river.Offset(-1, 0, 0), stream));
        ushort[] bag = [BlockIds.Waterweed, BlockIds.Crowfoot, BlockIds.Kelp];
        for (int i = 0; i < bag.Length; i++) w.Server.SetSlotForTest("Anna", i, new ItemStack(bag[i], 8));
        w.Until(() => Enumerable.Range(0, bag.Length).All(i => w.Anna.Inventory[i].Id == bag[i]), "Pflanzen im Gepäck");
        void Place(ushort id, BlockPos at)
        {
            w.Anna.SelectSlot(Array.IndexOf(bag, id));
            w.Anna.RequestPlace(at);
        }
        Place(BlockIds.Waterweed, p);
        w.Until(() => w.Anna.World.GetBlock(p) == BlockIds.Waterweed, "steht im Wasser");
        Place(BlockIds.Crowfoot, river);
        w.Until(() => w.Anna.World.GetBlock(river) == Waterlife.In(BlockIds.Crowfoot, stream), "im Fluss mit seiner Strömung");
        Place(BlockIds.Kelp, p.Offset(2, 0, 0));
        w.Until(() => w.Anna.World.GetBlock(p.Offset(2, 0, 0)) == BlockIds.Kelp, "Tang am Grund");
        Place(BlockIds.Kelp, p.Offset(2, 1, 0));
        w.Until(() => w.Anna.World.GetBlock(p.Offset(2, 1, 0)) == BlockIds.Kelp, "Tang auf Tang");
        Place(BlockIds.Waterweed, p.Offset(0, 1, 2));
        Place(BlockIds.Waterweed, river.Offset(-1, 0, 0));
        w.Until(() => w.Events.OfType<ClientEvent.Chat>().Any(e => e.Text.StartsWith("Wasserpest:", StringComparison.Ordinal)), "Absage mit Grund");
        Thread.Sleep(400);
        w.Until(() => true, "Pause");
        Assert.Equal(BlockIds.Water, w.Anna.World.GetBlock(p.Offset(0, 1, 2)), "schwebt nicht im Wasser");
        Assert.Equal(stream, w.Anna.World.GetBlock(river.Offset(-1, 0, 0)), "Wasserpest hält nicht in der Strömung");
    }

    /// <summary>Unter einer Wasserpflanze ist Seegrund, kein Land: Die Hacke macht daraus keinen Acker, wohl aber aus der gleichen Erde unter hohem Gras.</summary>
    [Test]
    public static void NobodyTillsTheLakeBed()
    {
        using var w = new Pond();
        var p = w.Box(1);
        BlockPos bed = p.Offset(1, -1, 1), bare = p.Offset(0, -1, 3), land = w.Feet.Offset(-2, -1, 0); // das Land liegt neben dem Becken, sonst läuft das Wasser ins Gras
        w.Set((bed, BlockIds.Dirt), (bed.Offset(0, 1, 0), BlockIds.Waterweed), (bare, BlockIds.Dirt), (land, BlockIds.Dirt), (land.Offset(0, 1, 0), BlockIds.TallGrass));
        w.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.FlintHoe, 1));
        w.Until(() => w.Anna.Inventory[0].Id == ItemIds.FlintHoe, "Hacke in der Hand");
        w.Anna.SelectSlot(0);
        w.Anna.UseBlock(bed);
        w.Anna.UseBlock(bare);
        w.Anna.UseBlock(land);
        w.Until(() => Soil.IsFarmland(w.Anna.World.GetBlock(land)), "an Land wird es Acker");
        Assert.Equal(BlockIds.Dirt, w.Anna.World.GetBlock(bed), "unter der Wasserpest bleibt es Grund");
        Assert.Equal(BlockIds.Dirt, w.Anna.World.GetBlock(bare), "unter blankem Wasser auch");
        Assert.True(w.Anna.World.GetBlock(bed.Offset(0, 1, 0)) == BlockIds.Waterweed && w.Anna.World.GetBlock(land.Offset(0, 1, 0)) != BlockIds.Water, "Aufbau stimmt");
    }

    /// <summary>Wasser fließt an einer Pflanze weiter, der Fluss zieht durch sie hindurch, und man schwimmt darin wie in Wasser.</summary>
    [Test]
    public static void WaterFlowsOnThroughPlants()
    {
        using var w = new Pond();
        var p = w.Box(2);
        var gate = p.Offset(5, 0, 2);          // Loch in der Wand, davor eine Rinne
        w.Set((p.Offset(4, 0, 2), BlockIds.Waterweed), (p.Offset(4, 1, 2), BlockIds.Water));
        w.Set([.. Enumerable.Range(1, 4).SelectMany(k => new[] { (gate.Offset(k, -1, 0), BlockIds.Stone), (gate.Offset(k, 0, 0), BlockIds.Air), (gate.Offset(k, 0, 1), BlockIds.Stone), (gate.Offset(k, 0, -1), BlockIds.Stone) })]);
        w.Server.SetBlocks((gate, BlockIds.Air)); // nicht auf die Luft warten: das Wasser ist oft schneller da als die Nachricht
        w.Until(() => BlockRegistry.IsFlowingWater(w.Anna.World.GetBlock(gate)) && BlockRegistry.IsFlowingWater(w.Anna.World.GetBlock(gate.Offset(2, 0, 0))), "aus dem Bewuchs fließt es hinaus");
        Assert.Equal(BlockIds.Waterweed, w.Anna.World.GetBlock(p.Offset(4, 0, 2)), "die Pflanze bleibt stehen");

        ushort stream = Streams.Make(0, 1, fast: true);
        var plain = new FakeWorld(stream);
        var grown = new FakeWorld(Waterlife.In(BlockIds.Crowfoot, stream)!.Value);
        var at = new Vec3d(8.5, 3.2, 8.5);
        Assert.Equal(Waters.CurrentAt(plain, at), Waters.CurrentAt(grown, at), "der Fluss zieht durch den Hahnenfuß wie daneben");
        Assert.True(Waters.CurrentAt(grown, at).Z > 0.5, "und zwar deutlich");
    }

    /// <summary>Boden bis 2, darüber drei Blöcke Wasser, das am Grund bewachsen ist.</summary>
    private sealed class FakeWorld(ushort low) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= 2 ? BlockIds.Stone : y == 3 ? low : y <= 5 ? Streams.Is(low) && Waterlife.Is(low) ? (ushort)(BlockIds.RiverWater + Streams.IndexOf(low)) : low : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }
}
