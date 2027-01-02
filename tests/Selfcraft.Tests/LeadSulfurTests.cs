using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Blei, Pyrit und Schwefel: wo sie liegen, was man dafür braucht, was sie geben, und dass für sie kein anderes Erz weichen muss.</summary>
public static class LeadSulfurTests
{
    private const int C = WorldConstants.WorldCenter, Mask = WorldConstants.ChunkMask;

    private static readonly long[] Seeds = [4711, 12345, 20261224, 777, 99, 31337, 5, 86420];
    private static readonly OreGrade[] Grades = Enum.GetValues<OreGrade>();

    /// <summary>Die zwölf Blöcke mit Güte: ihr Brocken und wie viele in einem Klumpen stecken.</summary>
    private static readonly (ushort Block, ushort Chunk, int Count)[] Ore =
    [
        .. Grades.Select(g => (Ores.Block(Ores.Lead, g), ItemIds.Galena, ((int[])[3, 4, 5, 7])[(int)g])),
        .. Grades.Select(g => (Minerals.Block(OreVariant.Cerussite, g), ItemIds.Cerussite, ((int[])[3, 4, 5, 7])[(int)g])),
        .. Grades.Select(g => (Ores.Block(Ores.Pyrite, g), ItemIds.Pyrite, ((int[])[2, 4, 6, 8])[(int)g])),
    ];

    private static ushort Pick(Metal m) => Metals.Tool(m, MetalTool.Pickaxe);
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;
    private static double Far(int x, int z, (int X, int Z) from) => Math.Sqrt(Math.Pow(x - from.X, 2) + Math.Pow(z - from.Z, 2));
    private static double Far(Deposit d, (int X, int Z) from) => Far(d.X, d.Z, from);

    /// <summary>Fertige Chunks, jeder nur einmal erzeugt.</summary>
    private sealed class Land(TerrainGenerator gen)
    {
        private readonly Dictionary<ChunkPos, Chunk> _chunks = [];

        public ushort this[int x, int y, int z]
        {
            get
            {
                var pos = new BlockPos(x, y, z).Chunk;
                if (!_chunks.TryGetValue(pos, out var chunk)) _chunks[pos] = chunk = gen.Generate(pos);
                return chunk.Get(x & Mask, y & Mask, z & Mask);
            }
        }

        /// <summary>Was in den fertigen Chunks dort steht, wo das Lager geplant ist.</summary>
        public IEnumerable<(BlockPos Pos, ushort Block)> Body(Deposit d)
        {
            for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
            for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
            {
                var slice = gen.SliceOf(d, x, z);
                for (int y = slice.From; y <= slice.To; y++)
                    if (slice.Holds(y)) yield return (new BlockPos(x, y, z), this[x, y, z]);
            }
        }

        public int Standing(Deposit d) => Body(d).Count(b => OreScan.KindOf(b.Block) == OreTraces.KindOf(d.Kind));

        public List<BlockPos> Crusts(SulfurPatch p)
        {
            var found = new List<BlockPos>();
            for (int y = p.Y - p.Radius; y <= p.Y + p.Radius; y++)
            for (int z = p.Z - p.Radius; z <= p.Z + p.Radius; z++)
            for (int x = p.X - p.Radius; x <= p.X + p.Radius; x++)
                if (this[x, y, z] == Minerals.SulfurCrust) found.Add(new BlockPos(x, y, z));
            return found;
        }
    }

    // ---------------- Abbauen und verarbeiten ----------------

    [Test]
    public static void BronzeOpensTheOresCopperTheCrust()
    {
        foreach (var (block, chunk, count) in Ore)
        {
            var def = BlockRegistry.Get(block);
            int tier = chunk == ItemIds.Galena ? 2 : 3; // Vintage Story: Bleiglanz bricht schon die Kupferspitzhacke
            Assert.True(def.MinTier == tier && def.NeedsTool, $"{def.Name}: Stufe {tier}");
            Assert.Equal((chunk, count), (Ores.Chunk(block), Ores.Nuggets(block)), $"{def.Name}: Brocken im Klumpen");
            foreach (var item in ItemRegistry.All.Where(i => i.Tool is not null))
            {
                bool strong = item.Tool!.Tier >= tier && BlockDrops.Suits(def, item.Tool);
                var drops = BlockDrops.Roll(block, item.Tool, new Random(1));
                bool lumps = drops is [{ Count: 1 or 2 } lump] && lump.Id == OreLumps.Of(block);
                Assert.True(strong ? lumps : drops.Count == 0, $"{item.Name} an {def.Name}: {(strong ? "ein Klumpen, manchmal zwei" : "nichts")}");
            }
            var need = BlockInfo.NeedOf(def, ItemRegistry.Tool(Pick(Metal.Copper)));
            Assert.True(tier == 2 ? need.Text == "Mindestens Kupferspitzhacke (Stufe 2)" && need.Fit == ToolFit.Ready
                    : need.Text == "Mindestens Bronzespitzhacke (Stufe 3)" && need.Fit == ToolFit.Missing && BlockInfo.NeedOf(def, ItemRegistry.Tool(Pick(Metal.Bronze))).Fit == ToolFit.Ready,
                $"Infofeld: {need.Text}");
        }
        var crust = BlockRegistry.Get(Minerals.SulfurCrust);
        var saltpeter = BlockRegistry.Get(BlockIds.SaltpeterOre);
        Assert.Equal((saltpeter.MinTier, saltpeter.NeedsTool, saltpeter.Material), (crust.MinTier, crust.NeedsTool, crust.Material), "abzubauen wie Salpeter");
        var rng = new Random(3);
        var some = Enumerable.Range(0, 400).Select(_ => BlockDrops.Roll(Minerals.SulfurCrust, ItemRegistry.Tool(Pick(Metal.Copper)), rng)).ToList();
        Assert.True(some.All(d => d is [{ Id: ItemIds.Sulfur, Count: 1 or 2 }]) && some.Select(d => d[0].Count).Distinct().Count() == 2, "ein bis zwei Schwefel");
        Assert.Equal(0, BlockDrops.Roll(Minerals.SulfurCrust, null, rng).Count, "nicht von Hand");
    }

    /// <summary>Am Server: Kupfer prallt am Weißbleierz ab, Bronze bricht es; Bleiglanz und die Kruste gehen mit Kupfer.</summary>
    [Test]
    public static void TheServerAsksForBronze()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-blei-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            BlockPos at = feet.Offset(2, 0, 0), marker = feet.Offset(2, 0, 1);
            int sel = a.Inventory.Selected;
            ushort[] blocks = [Ores.Block(Ores.Lead, OreGrade.Rich), Minerals.Block(OreVariant.Cerussite, OreGrade.Poor), Ores.Block(Ores.Pyrite, OreGrade.Medium), Minerals.SulfurCrust];
            foreach (ushort block in blocks)
                foreach (var metal in new[] { Metal.Copper, Metal.Bronze })
                {
                    server.SetBlocks((at, block), (marker, BlockIds.Leaves));
                    server.SetSlotForTest("Anna", sel, new ItemStack(Pick(metal), 1));
                    Assert.Eventually(() => a.World.GetBlock(at) == block && a.World.GetBlock(marker) == BlockIds.Leaves && a.Inventory[sel].Id == Pick(metal), Pump, $"{metal}: bereit");
                    a.RequestBreak(at);
                    a.RequestBreak(marker); // geht von Hand: Ist das Laub weg, hat der Server auch den Schlag davor bearbeitet
                    Assert.Eventually(() => a.World.GetBlock(marker) == BlockIds.Air, Pump, $"{metal}: bearbeitet");
                    bool breaks = metal == Metal.Bronze || block == Minerals.SulfurCrust || block == Ores.Block(Ores.Lead, OreGrade.Rich);
                    Assert.Equal(breaks ? BlockIds.Air : block, a.World.GetBlock(at), $"{BlockRegistry.Get(block).Name} mit {metal}");
                }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>Beide Bleierze sind gleich viel wert und mischbar, Feuerholz genügt; Pyrit gibt allein im Tiegel Schwefel, im offenen Feuer nichts.</summary>
    [Test]
    public static void LeadMeltsOverWoodAndPyriteGivesSulfurInTheCrucible()
    {
        int per = Casting.UnitsPerIngot / Casting.UnitsPerNugget;
        foreach (int galena in new[] { 0, 7, per })
        {
            var charge = Casting.Mix([new ItemStack(ItemIds.Galena, galena), new ItemStack(ItemIds.Cerussite, per - galena)]);
            Assert.True(charge is { Ok: true, Metal: Metal.Lead, Units: Casting.UnitsPerIngot } && charge.MeltTemperature < Heat.FuelTemperature(ItemIds.Firewood), $"{galena} Bleiglanz und {per - galena} Weißbleierz: {charge}");
        }
        foreach (ushort other in new[] { ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.Sphalerite })
            Assert.True(!Casting.Mix([new ItemStack(ItemIds.Galena, 16), new ItemStack(other, 4)]).Ok, $"nicht mit {Name(other)}"); // zu gleichen Teilen mit Zinn wäre es Weichlot (Paket Ores)
        Assert.True(!Casting.CanMelt(ItemIds.Pyrite) && !Casting.CanMelt(ItemIds.Sulfur) && !Casting.FitsCrucible(ItemIds.Sulfur), "beide sind kein Metall");
        Assert.True(Casting.Mix([new ItemStack(ItemIds.Pyrite, 4), new ItemStack(ItemIds.Galena, 20)]).Problem.Contains("allein"), "Pyrit nicht zum Blei");
        foreach (ushort chunk in new[] { ItemIds.Galena, ItemIds.Cerussite })
        {
            Assert.True(Ores.IsLeadChunk(chunk) && Ores.MainChunk(chunk) == ItemIds.Galena, $"{Name(chunk)}: gilt als Bleierz");
            Assert.True(Mechanics.RecipeFor(ContainerKind.ElectricFurnace, chunk) is { Output: ItemIds.LeadIngot, OutputCount: 1 } r && r.InputCount == per, $"{Name(chunk)}: der Elektroofen gibt dasselbe");
        }
        Assert.True(Cooking.Single(ItemIds.Pyrite).Output == 0 && Casting.SulfurFrom < Heat.FuelTemperature(ItemIds.Firewood), "nicht offen im Feuer, aber über Feuerholz");
        var fire = new BlockContainer(default, ContainerKind.Campfire);
        Assert.True(!fire.AcceptsHere(Casting.ContentFirst, ItemIds.Pyrite), "nicht ohne Tiegel");
        fire.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] = new ItemStack(ItemIds.Crucible, 1);
        Assert.True(fire.AcceptsHere(Casting.ContentFirst, ItemIds.Pyrite) && !ContainerRules.Accepts(ContainerKind.Forge, Casting.ContentFirst, ItemIds.Pyrite),
            "in den Tiegel auf der Feuerstelle, nicht in den der Esse");
        // kein geschenktes Blei: Die Pfanne zeigt nur Körner
        var pan = Panning.Chances([.. Enumerable.Repeat((byte)OreTraces.MaxLevel, OreScan.Kinds.Length)]);
        Assert.True(pan.All(c => c.Item is not (ItemIds.Galena or ItemIds.Cerussite or ItemIds.Pyrite or ItemIds.Sulfur)), "Waschpfanne");
    }

    [Test]
    public static void EverythingHasItsNameAndItsPage()
    {
        string[] names = [.. Ore.Select(o => BlockRegistry.Get(o.Block).Name)];
        Assert.True(names.SequenceEqual(["Armer Bleiglanz", "Bleiglanz", "Reicher Bleiglanz", "Ergiebiger Bleiglanz", "Armes Weißbleierz", "Weißbleierz", "Reiches Weißbleierz", "Ergiebiges Weißbleierz",
            "Armer Pyrit", "Pyrit", "Reicher Pyrit", "Ergiebiger Pyrit"]), string.Join(", ", names));
        string text = string.Join("\n", Lexicon.Find("guide:erze")!.Parts.SelectMany(p => p.Lines)), fire = string.Join("\n", Lexicon.Find("guide:tiegel")!.Parts.SelectMany(p => p.Lines));
        foreach (string word in new[] { "Bleiglanz", "Weißbleierz", "Pyrit", "Schwefelkruste", "3 / 4 / 5 / 7", "2 / 4 / 6 / 8", $"{TerrainGenerator.LeadWeathered} Blöcke" })
            Assert.True(text.Contains(word), $"Erztabelle nennt {word}");
        Assert.True(fire.Contains(Name(ItemIds.Pyrite)) && fire.Contains("Schwefel"), "die Tiegelseite nennt den Schwefel");
        foreach (ushort id in new[] { ItemIds.Galena, ItemIds.Cerussite, ItemIds.Pyrite, ItemIds.Sulfur, ItemIds.LeadIngot, Minerals.SulfurCrust, Minerals.LoosePyrite, Minerals.LooseCerussite })
            Assert.True(ItemCatalog.Source(Lexicon.ItemFor(id)).Length > 15, $"{Name(id)}: der Text sagt, woher es kommt ({Name(Lexicon.ItemFor(id))}: {ItemCatalog.Source(Lexicon.ItemFor(id))})");
        Assert.True(ItemCatalog.Source(ItemIds.Sulfur).Contains("Pyrit"), $"Schwefel aus Pyrit: {ItemCatalog.Source(ItemIds.Sulfur)}");
    }

    // ---------------- Wo es liegt ----------------

    [Test]
    public static void ItIsWithinReachAndEnoughForManyShots()
    {
        // Höchstwege über 32 Startzahlen; gezählt wird, was in den fertigen Chunks steht
        long[] seeds = [.. Seeds, .. Enumerable.Range(1, 24).Select(i => 5000L + i * 613)];
        string[] what = ["irgendein Blei", "Bleifeld", "Pyrit", "Schwefelkruste"];
        double[] most = [400, 1000, 600, 200], middle = [200, 500, 250, 100];
        var ways = new double[seeds.Length][];
        var balls = new List<int>[seeds.Length];
        Parallel.For(0, seeds.Length, i =>
        {
            var gen = new TerrainGenerator(seeds[i]);
            var at = gen.FindSpawn(C, C);
            var start = (at.X, at.Z);
            var land = new Land(gen);
            var way = ways[i] = [9999, 9999, 9999, 9999];
            balls[i] = [];
            var near = gen.DepositsNear(at.X, at.Z, 650).OrderBy(d => Far(d, start)).ToList();
            foreach (var (k, kind) in new[] { (0, DepositKind.Lead), (2, DepositKind.Pyrite) })
                way[k] = near.Where(d => d.Kind == kind).Where(d => land.Standing(d) >= 10).Select(d => Far(d, start)).FirstOrDefault(9999);
            foreach (var f in gen.FieldsNear(at.X, at.Z, 1000).Where(f => f.Kind == DepositKind.Lead).OrderBy(f => Far(f.X, f.Z, start)).Take(3))
            {
                int chunks = f.Deposits.Sum(d => land.Body(d).Where(b => Ores.Of(b.Block) is { Kind: Ores.Lead }).Sum(b => Ores.Nuggets(b.Block)));
                if (chunks == 0) continue; // im Meer
                balls[i].Add(chunks * Casting.UnitsPerNugget / Casting.UnitsPerIngot * GunItems.BallsPerMold);
                if (way[1] < 9000) continue;
                way[1] = Far(f.X, f.Z, start);
            }
            way[3] = gen.SulfurNear(at.X, at.Z, 250).OrderBy(p => Far(p.X, p.Z, start)).Where(p => land.Crusts(p).Count >= 10).Select(p => Far(p.X, p.Z, start)).FirstOrDefault(9999);
        });
        for (int k = 0; k < what.Length; k++)
        {
            var all = ways.Select(w => w[k]).Order().ToArray();
            Console.WriteLine($"    {what[k]}: Mitte {all[all.Length / 2]:0}, höchstens {all[^1]:0} Blöcke (erlaubt {most[k]})");
            Assert.True(all[^1] <= most[k] && all[all.Length / 2] <= middle[k], $"{what[k]}: Mitte {all[all.Length / 2]:0}, höchstens {all[^1]:0} bei Startzahl {seeds[Array.FindIndex(ways, w => w[k] == all[^1])]}");
        }
        int[] shots = [.. balls.SelectMany(b => b).Order()];
        Console.WriteLine($"    ein Bleifeld gibt {shots[0]} / {shots[shots.Length / 10]} / {shots[shots.Length / 2]} Kugeln (wenigstens / 10 % / Mitte, {shots.Length} Felder)");
        Assert.True(shots[shots.Length / 10] >= 200 && shots[shots.Length / 2] >= 600, "ein Feld reicht für mehrere hundert Kugeln");
    }

    /// <summary>Tief unten Bleiglanz in Kalkstein und Schiefer, dicht unter dem Gras Weißbleierz: Welches es ist, sagt die Tiefe.</summary>
    [Test]
    public static void LeadIsWeatheredNearTheGrass()
    {
        int deep = 0, high = 0, wrong = 0, blocks = 0;
        foreach (long seed in Seeds.Take(3))
        {
            var gen = new TerrainGenerator(seed);
            var land = new Land(gen);
            foreach (var d in gen.DepositsNear(C, C, 900).Where(d => d.Kind == DepositKind.Lead))
            {
                int depth = gen.GroundWithoutLakes(d.X, d.Z).Height - d.Y;
                bool weathered = d.Variant == OreVariant.Cerussite;
                Assert.True(weathered == depth <= TerrainGenerator.LeadWeathered, $"{seed}: {BlockRegistry.Get(d.Ore).Name} in {depth} Blöcken Tiefe");
                Assert.True(d.Hint == (weathered ? Minerals.LooseCerussite : BlockIds.Air), "Brocken im Gras nur vom Weißbleierz");
                if (weathered) high++;
                else deep++;
                foreach (var (pos, id) in land.Body(d))
                {
                    if (Ores.Of(id) is not { Kind: Ores.Lead } || d.Casing != 0) continue;
                    blocks++;
                    ushort host = gen.HostRock(pos.X, pos.Y, pos.Z);
                    if (!(host is BlockIds.Limestone or BlockIds.Slate || weathered && host is BlockIds.Sandstone or Rocks.Chalk)) wrong++;
                }
            }
        }
        Console.WriteLine($"    {deep} Lager Bleiglanz, {high} Weißbleierz; {blocks} Blöcke in anstehendem Gestein");
        Assert.True(deep >= 20 && high >= 20 && blocks > 2000, "genug zum Prüfen");
        Assert.True(wrong <= blocks / 50, $"nur in seinem Gestein ({wrong} von {blocks} daneben)"); // ein paar gehören zu einem Nachbarlager, das seines mitbringt
    }

    /// <summary>Pyrit begleitet die Kohle: neben jedem Kohlennest ein kleines Nest, bei den Flözen eine Linse im Schiefer.</summary>
    [Test]
    public static void PyriteKeepsToTheCoal()
    {
        int nests = 0, coalNests = 0, lenses = 0, elsewhere = 0;
        foreach (long seed in Seeds.Take(4))
        {
            var gen = new TerrainGenerator(seed);
            var all = gen.DepositsNear(C, C, 1500);
            var coal = gen.DepositsNear(C, C, 1700).Where(d => d.Kind == DepositKind.Coal).ToList();
            coalNests += all.Count(d => d is { Kind: DepositKind.Coal, Nest: true });
            foreach (var d in all.Where(d => d.Kind == DepositKind.Pyrite))
            {
                var by = coal.Where(o => o.Nest == d.Nest).MinBy(o => Far(o, (d.X, d.Z)) - (o.Nest ? 0 : o.RadiusH));
                double way = Far(by, (d.X, d.Z)) - by.RadiusH;
                Assert.True(way <= 11, $"{seed}: Pyrit bei {d.X} {d.Z} liegt {way:0} Blöcke neben der Kohle");
                Assert.True(d.Casing is 0 or BlockIds.Slate, "im Schiefer oder mit ihm"); // ohne Hülle steht er nur im Schiefer; selten liegt genau dort ein anderer Gesteinskörper
                if (d.Casing == 0 && gen.HostRock(d.X, d.Y, d.Z) != BlockIds.Slate) elsewhere++;
                if (d.Nest)
                {
                    nests++;
                    Assert.True(d.Hint == Minerals.LoosePyrite, "mit Brocken im Gras");
                }
                else
                {
                    lenses++;
                    Assert.True(coal.Any(o => !o.Nest && Far(o, (d.X, d.Z)) - o.RadiusH <= 11 && Math.Abs(d.Y - o.Y) <= o.RadiusV + d.RadiusV + 8), $"{seed}: wenige Blöcke über oder unter einem Flöz ({d.X} {d.Y} {d.Z})");
                }
            }
        }
        Console.WriteLine($"    {nests} Nester neben {coalNests} Kohlennestern, {lenses} Linsen bei Flözen");
        Assert.True(elsewhere <= (nests + lenses) / 100, $"im Schiefer ({elsewhere} von {nests + lenses} nicht)");
        Assert.True(nests >= 0.85 * coalNests && nests > 60 && lenses > 25, "zu fast jeder Kohle gehört Pyrit");
    }

    [Test]
    public static void CrustsGrowOnCaveWallsInVolcanicRock()
    {
        int patches = 0, rich = 0, crusts = 0, own = 0, alone = 0;
        foreach (long seed in new long[] { 99, 4711 })
        {
            var gen = new TerrainGenerator(seed);
            var land = new Land(gen);
            var saltpeter = gen.SaltpeterNear(C, C, 800).ToList();
            foreach (var p in gen.SulfurNear(C, C, 700).Take(40))
            {
                patches++;
                if (!p.Pocket) own++;
                var here = land.Crusts(p);
                if (here.Count >= 15) rich++;
                Assert.True(!saltpeter.Any(s => Math.Sqrt(Math.Pow(s.X - p.X, 2) + Math.Pow(s.Y - p.Y, 2) + Math.Pow(s.Z - p.Z, 2)) < p.Radius), "nicht im Salpeter");
                foreach (var c in here)
                {
                    crusts++;
                    ushort[] around = [land[c.X - 1, c.Y, c.Z], land[c.X + 1, c.Y, c.Z], land[c.X, c.Y, c.Z - 1], land[c.X, c.Y, c.Z + 1], land[c.X, c.Y - 1, c.Z], land[c.X, c.Y + 1, c.Z]];
                    Assert.True(around.Take(5).Any(id => !BlockRegistry.IsOpaque(id)), $"{seed}: Kruste bei {c.X} {c.Y} {c.Z} liegt nicht offen");
                    if (!around.Any(id => id is BlockIds.Basalt or Rocks.Andesite or Minerals.SulfurCrust)) alone++; // ein einzelner Block Basalt am Rand einer Ader
                }
            }
        }
        Console.WriteLine($"    {patches} Flecken ({own} im anstehenden Vulkangestein), {crusts} Krusten, {alone} ohne Vulkangestein daneben");
        Assert.True(alone <= crusts / 50, $"Krusten sitzen in Basalt und Andesit ({alone} von {crusts} nicht)");
        Assert.True(patches >= 40 && rich >= 0.8 * patches, $"Flecken haben etwas zu bieten ({rich} von {patches})");
    }

    /// <summary>
    /// Alles andere bleibt Block für Block, wie es ohne Blei und Schwefel wäre: Neues steht nur an Stelle von Gestein, und Brocken liegen nur, wo Luft oder
    /// niedriges Kraut war. Kein Erz und kein Brocken verschiebt sich.
    /// </summary>
    [Test]
    public static void TheRestOfTheWorldStaysTheSame()
    {
        int ore = 0, loose = 0, chunks = 0;
        Parallel.ForEach(Seeds.Take(5), seed =>
        {
            // die kleinen Lager der Tiefe und der Zuwachs kommen danach und weichen den Feldern (und dem Gestein, das ein Bleilager mitbringt) aus
            var with = new TerrainGenerator(seed) { DeepOres = false, RichLodes = false, OreContent = false, ChemistryBeds = false }; // das Paket Ores kommt danach, in was frei ist
            var without = new TerrainGenerator(seed) { LeadAndSulfur = false, DeepOres = false, RichLodes = false, OreContent = false, ChemistryBeds = false };
            bool Late(Deposit d) => d.Kind is DepositKind.Lead or DepositKind.Pyrite;
            var all = with.DepositsNear(C, C, 1500);
            Assert.True(all.Where(d => !Late(d)).SequenceEqual(without.DepositsNear(C, C, 1500)), "dieselben anderen Lager");
            Assert.Equal(with.FindSpawn(C, C), without.FindSpawn(C, C), "derselbe Start");
            Assert.True(with.SaltpeterNear(C, C, 900).SequenceEqual(without.SaltpeterNear(C, C, 900)) && !without.SulfurNear(C, C, 900).Any(), "derselbe Salpeter");
            var places = all.Where(Late).GroupBy(d => (d.Kind, d.Nest)).SelectMany(g => g.Take(4)).Select(d => new BlockPos(d.X, d.Y, d.Z))
                .Concat(with.SulfurNear(C, C, 300).Take(4).Select(p => new BlockPos(p.X, p.Y, p.Z))).Select(p => (p.Chunk.X, p.Chunk.Z)).Distinct();
            foreach (var (cx, cz) in places)
                for (int cy = 0; cy < 8; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    Chunk a = with.Generate(pos), b = without.Generate(pos);
                    Interlocked.Increment(ref chunks);
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                    {
                        ushort now = a.Get(x, y, z), before = b.Get(x, y, z);
                        if (now == before) continue;
                        if (BlockIds.IsDripstone(now) && BlockIds.IsDripstone(before)) continue; // am Schlot hat er dessen Farbe
                        // Sand und Kies nehmen ganz zuletzt die Sorte des Gesteins darunter an: Über einem Lager, das sein eigenes mitbringt, wechseln sie sie
                        if (MoreSands.IsSand(now) && MoreSands.IsSand(before) || MoreSands.IsGravel(now) && MoreSands.IsGravel(before)) continue;
                        bool lump = now is Minerals.LooseCerussite or Minerals.LoosePyrite;
                        Assert.True(lump ? before is BlockIds.Air or BlockIds.SnowLayer || BlockRegistry.Get(before) is { Solid: false, Material: BlockMaterial.Plant } : (BlockRegistry.IsRock(before) || before == BlockIds.PhosphoriteOre && BlockRegistry.IsRock(now)) // die dünnen Phosphoritlagen reißen ab, wo das Lager sein Gestein mitbringt
                            && (BlockRegistry.IsRock(now) || now == Minerals.SulfurCrust || Ores.Of(now) is { Kind: Ores.Lead or Ores.Pyrite }), $"{seed}, Chunk {pos}: aus {BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                        if (lump) Interlocked.Increment(ref loose);
                        else if (!BlockRegistry.IsRock(now)) Interlocked.Increment(ref ore);
                    }
                }
        });
        Console.WriteLine($"    {ore} Blöcke Erz und Kruste und {loose} Brocken in {chunks} Chunks, sonst nur Gestein ringsum");
        Assert.True(ore > 2000 && loose > 60, $"dort liegt wirklich etwas ({ore}, {loose})");
    }

    // ---------------- Suchen ----------------

    [Test]
    public static void EveryWayOfSearchingKnowsThem()
    {
        var gen = new TerrainGenerator(4711);
        var near = gen.DepositsNear(C, C, 1500);
        foreach (var (kind, ore) in new[] { (DepositKind.Lead, OreScan.Lead), (DepositKind.Pyrite, OreScan.Sulfur) })
        {
            var d = near.Where(d => d.Kind == kind && !d.Nest).OrderBy(d => Far(d, (C, C))).First();
            Assert.Equal(ore, OreTraces.KindOf(kind), $"{kind}");
            Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, d.X, d.Z)[ore], $"{kind}: genau über dem Lager");
        }
        var patch = gen.SulfurNear(C, C, 400).OrderBy(p => Far(p.X, p.Z, (C, C))).First();
        Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, patch.X, patch.Z)[OreScan.Sulfur], "auch die Krusten verraten sich");

        foreach (var (block, ore, name, sign) in new[]
                 {
                     (Ores.Block(Ores.Lead, OreGrade.Rich), OreScan.Lead, "Bleiglanz", ItemIds.Galena), (Minerals.Block(OreVariant.Cerussite, OreGrade.Poor), OreScan.Lead, "Weißbleierz", ItemIds.Galena),
                     (Ores.Block(Ores.Pyrite, OreGrade.Bountiful), OreScan.Sulfur, "Pyrit", ItemIds.Sulfur), (Minerals.SulfurCrust, OreScan.Sulfur, "Schwefelkruste", ItemIds.Sulfur),
                 })
        {
            Assert.Equal(ore, OreScan.KindOf(block), $"{name}: Erzscanner");
            Assert.Equal(sign, Prospecting.HammerSign(ore), $"{name}: Zettel des Geologenhammers");
            Assert.True(Prospecting.IsHammerRock(block), $"{name}: der Hammer schlägt eine Probe daraus");
            Assert.Equal(new MarkLook(name, MarkIcon.Ore, OreScan.Kinds[ore].Rgb), MarkRules.OfBlock(block), $"{name}: Marker");
            var core = new DrillCore(0, 0, 0, [BlockIds.Limestone, BlockIds.Slate, block]);
            Assert.Equal($"3 Blöcke, {OreScan.Kinds[ore].Name} ab 3", DrillCore.LabelText(core.Label()), $"{name}: Bohrkern");
        }
        Assert.Equal("Weißbleierz", MarkRules.OfBlock(Minerals.LooseCerussite)!.Value.Name, "der Marker auf einem Brocken nennt das Lager");
    }

    /// <summary>Lohnt sich das Bohren? Wo der Hammer für Blei die höchste Stufe meldet, trifft jedes vierte Loch, tiefe öfter; gezählt in fertigen Chunks.</summary>
    [Test]
    public static void OnTheHighestLevelAHoleOftenHitsLead()
    {
        double holes = 0;
        double[] hits = new double[2];
        int[] reach = [Prospecting.DrillReach, Prospecting.MaxDrillReach];
        object gate = new();
        Parallel.ForEach(Seeds.Take(6), seed =>
        {
            var gen = new TerrainGenerator(seed);
            var land = new Land(gen);
            var rng = new Random(11);
            foreach (var d in gen.DepositsNear(C, C, 1600).Where(d => d.Kind == DepositKind.Lead).OrderBy(_ => rng.Next()).Take(40))
                for (int i = 0; i < 4; i++)
                {
                    int x = d.X + rng.Next(-d.HalfX, d.HalfX + 1), z = d.Z + rng.Next(-d.HalfZ, d.HalfZ + 1);
                    if (d.EdgeDistance(x, z) > 0) continue;
                    int top = gen.SurfaceHeight(x, z);
                    if (top < WorldConstants.SeaLevel) continue;
                    Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, x, z)[OreScan.Lead], "höchste Stufe");
                    int first = Enumerable.Range(0, Prospecting.MaxDrillReach).FirstOrDefault(y => top - y > 0 && OreScan.KindOf(land[x, top - y, z]) == OreScan.Lead, 999);
                    double weight = d.HalfX * d.HalfZ; // auf großen Lagern steht man öfter
                    lock (gate)
                    {
                        holes += weight;
                        for (int r = 0; r < 2; r++) if (first < reach[r]) hits[r] += weight;
                    }
                }
        });
        Console.WriteLine($"    Treffer bis {string.Join(" / ", reach)} Blöcke: {string.Join(" / ", hits.Select(h => $"{100 * h / holes:0} %"))}");
        Assert.True(hits[0] >= 0.2 * holes && hits[1] >= 0.55 * holes, $"{hits[0] / holes:0.00} und {hits[1] / holes:0.00}");
    }

    /// <summary>Blaugraue Körner in der Pfanne, auch vom Fluss gebracht; Erze, aus denen man Werkzeug macht, gehen vor, Chrom bleibt zuletzt.</summary>
    [Test]
    public static void ThePanShowsLeadAfterTheOthers()
    {
        static byte[] Levels(params (int Ore, byte Level)[] found)
        {
            var l = new byte[OreScan.Kinds.Length];
            foreach (var (ore, level) in found) l[ore] = level;
            return l;
        }
        static int[] Shown(byte[] levels) => [.. Panning.GrainsOf(Panning.Grains(levels)).Select(g => g.Ore).Order()];
        Assert.True(Shown(Levels((OreScan.Lead, 5))).SequenceEqual([OreScan.Lead]), "allein");
        Assert.True(Shown(Levels((OreScan.Lead, 1), (OreScan.Tin, 1), (OreScan.Copper, 1), (OreScan.Chrome, 5))).SequenceEqual([OreScan.Copper, OreScan.Tin, OreScan.Lead]), "vor dem Chrom");
        byte[] four = Levels((OreScan.Lead, 5), (OreScan.Tin, 1), (OreScan.Copper, 1), (OreScan.Iron, 1));
        Assert.True(!Shown(four).Contains(OreScan.Lead) && Panning.Sample(four)[OreScan.Lead] == OreTraces.Unknown, "drei andere gehen vor, dann sagt die Probe „unbekannt“");
        Assert.True(Shown(Levels((OreScan.Sulfur, 5))).Length == 0 && Panning.Sample(Levels((OreScan.Sulfur, 5)))[OreScan.Sulfur] == OreTraces.Unknown, "Schwefel schwimmt fort");

        var gen = new TerrainGenerator(4711);
        var d = gen.DepositsNear(C, C, 1500).First(d => d.Kind == DepositKind.Lead && !d.Nest);
        var (x, z) = Enumerable.Range(1, 400).Select(i => (d.X + i * 40, d.Z)).First(p => OreTraces.At(gen, p.Item1, p.Z)[OreScan.Lead] == 0);
        Assert.Equal(OreTraces.CarriedLevel(100), (int)OreTraces.InStream(gen, x, z, [(d.X, d.Z, 100)])[OreScan.Lead], "im Fluss wandern die Körner mit");

        var px = Enumerable.Range(0, 1024).Select(i => TextureAtlas.PixelHi(Prospecting.GrainTile(OreScan.Lead), i % 32, i / 32)).ToList();
        var (r, g, b) = (px.Average(p => p.R), px.Average(p => p.G), px.Average(p => p.B));
        Assert.True(b > r + 8 && b is > 80 and < 190, $"blaugrau ({r:0} {g:0} {b:0})");
    }

    // ---------------- Aussehen ----------------

    /// <summary>Bleiglanz grau, Weißbleierz hell, Pyrit blassgolden, Schwefel kräftig gelb: auf einen Blick zu unterscheiden, auch von dem, womit man sie verwechseln könnte.</summary>
    [Test]
    public static void EachHasItsOwnColour()
    {
        static (double R, double G, double B) Tone(ushort ore)
        {
            var tile = TextureAtlas.BuildTileRgba(Minerals.Cover(ore));
            int[] solid = [.. Enumerable.Range(0, 1024).Where(i => tile[i * 4 + 3] >= 188)];
            return (solid.Average(i => tile[i * 4]), solid.Average(i => tile[i * 4 + 1]), solid.Average(i => tile[i * 4 + 2]));
        }
        var (galena, white, pyrite, sulfur) = (Tone(Ores.Block(Ores.Lead, OreGrade.Rich)), Tone(Minerals.Block(OreVariant.Cerussite, OreGrade.Rich)), Tone(Ores.Block(Ores.Pyrite, OreGrade.Rich)), Tone(Minerals.SulfurCrust));
        var (chalcopyrite, saltpeter) = (Tone(Ores.Block(0, OreGrade.Rich)), Tone(BlockIds.SaltpeterOre));
        Assert.True(Math.Abs(galena.R - galena.B) < 30 && galena.G < 150, $"Bleiglanz ist grau {galena}");
        Assert.True(white.R > galena.R + 40 && white.G > galena.G + 30, $"Weißbleierz ist hell {white}");
        Assert.True(pyrite.R > pyrite.B + 35 && pyrite.R - pyrite.B < sulfur.R - sulfur.B, $"Pyrit ist blassgolden {pyrite}");
        Assert.True(sulfur.R > 150 && sulfur.G > 140 && sulfur.B < sulfur.G - 60, $"Schwefel ist gelb {sulfur}");
        Assert.True(sulfur.G - sulfur.B > saltpeter.G - saltpeter.B + 40, $"kräftiger als Salpeter {saltpeter}");
        Assert.True(Math.Abs(pyrite.R - chalcopyrite.R) + Math.Abs(pyrite.G - chalcopyrite.G) + Math.Abs(pyrite.B - chalcopyrite.B) > 25, $"Pyrit ist kein Kupferkies {chalcopyrite}");
    }
}
