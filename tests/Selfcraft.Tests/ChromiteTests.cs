using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Chromerz: das Erz, für das man Stahl braucht. Dünne Lagen tief im dunklen Gestein, zu finden wie jedes andere Erz, aber nirgends geschenkt.</summary>
public static class ChromiteTests
{
    private const int C = WorldConstants.WorldCenter, Mask = WorldConstants.ChunkMask;

    private static readonly long[] Seeds = [4711, 12345, 20261224, 777, 99, 31337, 5, 86420];

    private static ushort Pick(Metal m) => Metals.Tool(m, MetalTool.Pickaxe);

    private static double Far(Deposit d, int x, int z) => Math.Sqrt(Math.Pow(d.X - x, 2) + Math.Pow(d.Z - z, 2));

    /// <summary>Alle Blöcke des Lagers mit dem, was in den fertigen Chunks dort steht.</summary>
    private static IEnumerable<(BlockPos Pos, ushort Block)> Body(TerrainGenerator gen, Dictionary<ChunkPos, Chunk> chunks, Deposit d)
    {
        for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
        for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
        {
            var slice = gen.SliceOf(d, x, z);
            for (int y = slice.From; y <= slice.To; y++)
            {
                if (!slice.Holds(y)) continue;
                var pos = new BlockPos(x, y, z);
                if (!chunks.TryGetValue(pos.Chunk, out var chunk)) chunks[pos.Chunk] = chunk = gen.Generate(pos.Chunk);
                yield return (pos, chunk.Get(x & Mask, y & Mask, z & Mask));
            }
        }
    }

    [Test]
    public static void OnlySteelGetsThrough()
    {
        var def = BlockRegistry.Get(Minerals.ChromiteOre);
        Assert.True(def is { Name: "Chromerz", MinTier: 5, NeedsTool: true } && def.Hardness > BlockRegistry.Get(Minerals.Block(OreVariant.Magnetite, OreGrade.Medium)).Hardness, "Stufe 5 und härter als Magnetit");
        foreach (var item in ItemRegistry.All.Where(i => i.Tool is not null))
        {
            bool strong = item.Tool!.Tier >= 5 && BlockDrops.Suits(def, item.Tool);
            Assert.Equal(strong, double.IsFinite(BlockDrops.BreakSeconds(def, item.Tool)), item.Name);
            var drops = BlockDrops.Roll(def.Id, item.Tool, new Random(1));
            // Vintage Story: im Schnitt 1,25 Klumpen je Erzblock
            Assert.True(strong ? drops is [{ Id: ItemIds.ChromiteLump, Count: 1 or 2 }] : drops.Count == 0, $"{item.Name}: {(strong ? "ein oder zwei Klumpen" : "nichts")}");
        }
        foreach (ushort tool in new[] { Pick(Metal.Steel), ItemIds.PowerDrill })
            Assert.True(double.IsFinite(BlockDrops.BreakSeconds(def, ItemRegistry.Tool(tool))), $"{ItemRegistry.Get(tool).Name} kommt durch");
        var need = BlockInfo.NeedOf(def, ItemRegistry.Tool(Pick(Metal.Iron)));
        Assert.True(need.Text == "Mindestens Stahlspitzhacke (Stufe 5)" && need.Tool == Pick(Metal.Steel) && need.Fit == ToolFit.Missing, $"Infofeld: {need.Text}");
        Assert.True(BlockInfo.NeedOf(def, ItemRegistry.Tool(Pick(Metal.Steel))).Fit == ToolFit.Ready, "mit Stahl passt es");
        Assert.True(Lexicon.ToolTiers[5].Contains("Chromerz"), "das Lexikon nennt es bei Stufe 5");
    }

    /// <summary>Am Server: Die Eisenspitzhacke prallt ab und nutzt sich nicht ab, die aus Stahl bricht den Block und bringt den Klumpen.</summary>
    [Test]
    public static void TheServerAsksForSteel()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-chrom-" + Guid.NewGuid().ToString("N"));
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
            BlockPos ore = feet.Offset(2, 0, 0), marker = feet.Offset(2, 0, 1);
            int sel = a.Inventory.Selected;
            foreach (var metal in new[] { Metal.Iron, Metal.Steel })
            {
                server.SetBlocks((ore, Minerals.ChromiteOre), (marker, BlockIds.Leaves));
                server.SetSlotForTest("Anna", sel, new ItemStack(Pick(metal), 1));
                Assert.Eventually(() => a.World.GetBlock(ore) == Minerals.ChromiteOre && a.World.GetBlock(marker) == BlockIds.Leaves && a.Inventory[sel].Id == Pick(metal), Pump, $"{metal}: bereit");
                a.RequestBreak(ore);
                a.RequestBreak(marker); // geht von Hand: Ist das Laub weg, hat der Server auch den Schlag davor bearbeitet
                Assert.Eventually(() => a.World.GetBlock(marker) == BlockIds.Air, Pump, $"{metal}: bearbeitet");
                Assert.Equal(metal == Metal.Steel ? BlockIds.Air : Minerals.ChromiteOre, a.World.GetBlock(ore), $"Chromerz mit {metal}");
                // das Laub zum Merken kostet wie jeder abgebaute Block einen Punkt, der Abpraller nichts (die Anzeige kommt mit dem Schlag am Laub)
                Assert.Eventually(() => a.Inventory[sel].Data == (metal == Metal.Steel ? 2 : 1), Pump, $"{metal}: Verschleiß {a.Inventory[sel].Data}");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>Nur aus dem Berg: nicht aus der Pfanne, aus Truhen, von Tieren und Monstern oder als loser Brocken, sonst wäre Stufe 5 umgangen.</summary>
    [Test]
    public static void NothingElseGivesChromite()
    {
        ushort[] lumps = [.. System.Enum.GetValues<OreGrade>().Select(g => OreLumps.Of(OreLumps.ChromiteSort, g))];
        ushort[] chrome = [ItemIds.Chromite, .. lumps, Minerals.ChromiteOre];
        var all = Panning.Chances([.. Enumerable.Repeat((byte)OreTraces.MaxLevel, OreScan.Kinds.Length)]);
        Assert.True(all.All(c => !chrome.Contains(c.Item)), "Waschpfanne");
        foreach (var epoch in RuinChests.Epochs)
            Assert.True(!Loot.ItemsOf(epoch, false).Concat(Loot.ItemsOf(epoch, true)).Any(chrome.Contains), $"Truhe {epoch}");
        Assert.True(Creatures.All.All(c => c.Drops.All(d => !chrome.Contains(d.Item))), "Tiere und Monster");
        var steel = ItemRegistry.Tool(Pick(Metal.Steel));
        foreach (var def in BlockRegistry.All.Where(b => b.Breakable && Core.Content.GradedOres.BaseOf(b.Id) != Minerals.ChromiteOre))
            Assert.True(BlockDrops.Roll(def.Id, steel, new Random(def.Id)).All(d => !chrome.Contains(d.Id)), $"{def.Name} gibt Chrom");
        Assert.True(!Recipes.All.Any(r => chrome.Contains(r.Output.Id)), "nicht im Raster");
        var ways = GroundWork.All.Where(t => chrome.Contains(t.Output.Id)).ToArray();
        Assert.True(ways.Length == 4 && ways.All(w => lumps.Contains(w.Input) && w.Output == OreLumps.Chunks(w.Input)), "Brocken gibt nur der Klumpen unter dem Hammer");
        Assert.True(Mechanics.Recipes.Where(r => chrome.Contains(r.Output)).All(r => lumps.Contains(r.Input)), "auch im Pochwerk");
        foreach (long seed in Seeds.Take(2))
            Assert.True(new TerrainGenerator(seed).DepositsNear(C, C, 1500).Where(d => d.Kind == DepositKind.Chromite).All(d => d.Hint == 0 && !d.Nest), "kein Brocken im Gras");
    }

    [Test]
    public static void ItIsWithinReachAndWorthTheTrip()
    {
        // Höchstweg über 32 Startzahlen; gezählt wird, was in den fertigen Chunks steht
        long[] seeds = [.. Seeds, .. Enumerable.Range(1, 24).Select(i => 5000L + i * 613)];
        var ways = new double[seeds.Length];
        var sizes = new List<int>[seeds.Length];
        Parallel.For(0, seeds.Length, i =>
        {
            var gen = new TerrainGenerator(seeds[i]);
            var start = gen.FindSpawn(C, C);
            var chunks = new Dictionary<ChunkPos, Chunk>();
            sizes[i] = [];
            ways[i] = 9999;
            foreach (var d in gen.DepositsNear(start.X, start.Z, 1300).Where(d => d.Kind == DepositKind.Chromite).OrderBy(d => Far(d, start.X, start.Z)))
            {
                int stands = Body(gen, chunks, d).Count(b => Core.Content.GradedOres.BaseOf(b.Block) == Minerals.ChromiteOre);
                sizes[i].Add(stands);
                if (stands >= 30 && ways[i] > 9000) ways[i] = Far(d, start.X, start.Z);
                if (sizes[i].Count >= 8 && ways[i] < 9000) break;
            }
        });
        var sorted = ways.Order().ToArray();
        int[] size = [.. sizes.SelectMany(s => s).Order()];
        Console.WriteLine($"    Weg: Mitte {sorted[sorted.Length / 2]:0}, höchstens {sorted[^1]:0} Blöcke; ein Lager {size[size.Length / 10]} / {size[size.Length / 2]} / {size[size.Length * 9 / 10]} Blöcke ({size.Length} gezählt)");
        Assert.True(sorted[^1] <= 1200, $"höchstens 1.200 Blöcke vom Start ({sorted[^1]:0} bei Startzahl {seeds[Array.IndexOf(ways, sorted[^1])]})");
        Assert.True(sorted[sorted.Length / 2] is > 200 and < 550, $"im Mittel ein ordentlicher Marsch ({sorted[sorted.Length / 2]:0})");
        Assert.True(size[size.Length / 2] is >= 60 and <= 150, $"ein mittleres Lager reicht für einen Satz Geräte ({size[size.Length / 2]} Blöcke)");
    }

    /// <summary>Tief, dünn und nur in Gneis, Basalt und Andesit: Rings um jede Lage liegt ihr Gestein.</summary>
    [Test]
    public static void ItLiesInThinLayersDeepInDarkRock()
    {
        int beds = 0, blocks = 0, dark = 0;
        foreach (long seed in Seeds.Take(2))
        {
            var gen = new TerrainGenerator(seed);
            foreach (var d in gen.DepositsNear(C, C, 1500).Where(d => d.Kind == DepositKind.Chromite))
            {
                int deep = gen.SurfaceHeight(d.X, d.Z) - d.Y;
                Assert.True(d.Form == DepositForm.Seam && d.Casing == 0 && Core.Content.GradedOres.BaseOf(d.Ore) == Minerals.ChromiteOre, "eine Lage ohne mitgebrachtes Gestein");
                Assert.True(deep >= TerrainGenerator.ChromiteShallow - 12, $"{seed}, {d.X} {d.Y} {d.Z}: liegt tief ({deep})");
                var columns = Body(gen, [], d).GroupBy(b => (b.Pos.X, b.Pos.Z)).ToList();
                if (columns.Count == 0) continue;
                beds++;
                Assert.True(columns.Average(c => c.Count()) < 4.5, "dünn");
                foreach (var (pos, _) in columns.SelectMany(c => c))
                {
                    blocks++;
                    if (gen.HostRock(pos.X, pos.Y, pos.Z) is Rocks.Gneiss or BlockIds.Basalt or Rocks.Andesite) dark++;
                }
            }
        }
        Console.WriteLine($"    {beds} Lagen, {100.0 * dark / blocks:0} % der geplanten Blöcke in Gneis, Basalt oder Andesit");
        Assert.True(beds > 25 && dark > 0.8 * blocks, $"Wirtsgestein ({dark} von {blocks})");
    }

    /// <summary>Alles andere bleibt Block für Block, wie es ohne Chromerz wäre: Es steht nur dort, wo sonst sein Gestein stünde.</summary>
    [Test]
    public static void TheRestOfTheWorldStaysTheSame()
    {
        int found = 0, chunks = 0;
        foreach (long seed in Seeds.Take(2))
        {
            var with = new TerrainGenerator(seed) { DeepOres = false, OreContent = false, RockSands = false }; // Kies richtet sich nach dem Fels darunter; die kleinen Lager der Tiefe kommen danach und weichen den Feldern aus
            var without = new TerrainGenerator(seed) { ChromiteBeds = false, DeepOres = false, OreContent = false, RockSands = false };
            Assert.True(with.DepositsNear(C, C, 1500).Where(d => d.Kind != DepositKind.Chromite).SequenceEqual(without.DepositsNear(C, C, 1500)), "dieselben anderen Lager");
            Assert.Equal(with.FindSpawn(C, C), without.FindSpawn(C, C), "derselbe Start");
            foreach (var d in with.DepositsNear(C, C, 1500).Where(d => d.Kind == DepositKind.Chromite).Take(3))
                for (int cz = d.Z - 32 >> 5; cz <= d.Z + 32 >> 5; cz++)
                for (int cx = d.X - 32 >> 5; cx <= d.X + 32 >> 5; cx++)
                for (int cy = 0; cy < 8; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    Chunk a = with.Generate(pos), b = without.Generate(pos);
                    chunks++;
                    for (int y = 0; y < 32; y++)
                    for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                    {
                        ushort now = a.Get(x, y, z), before = b.Get(x, y, z);
                        if (now == before) continue;
                        Assert.True(Core.Content.GradedOres.BaseOf(now) == Minerals.ChromiteOre && before is Rocks.Gneiss or BlockIds.Basalt or Rocks.Andesite, $"{seed}, Chunk {pos}: aus {BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                        found++;
                    }
                }
        }
        Console.WriteLine($"    {found} Blöcke Chromerz in {chunks} Chunks, sonst kein Unterschied");
        Assert.True(found > 300, $"dort liegt wirklich Chromerz ({found})");
    }

    [Test]
    public static void EveryWayOfSearchingKnowsIt()
    {
        var gen = new TerrainGenerator(4711);
        var d = gen.DepositsNear(C, C, 2000).Where(d => d.Kind == DepositKind.Chromite).OrderBy(d => Far(d, C, C)).First();
        Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, d.X, d.Z)[OreScan.Chrome], "genau über dem Lager");
        Assert.True(OreTraces.At(gen, d.X + d.RadiusH + 20, d.Z)[OreScan.Chrome] >= 3, "daneben schwächer");
        Assert.True(Enumerable.Range(0, 60).Any(i => OreTraces.At(gen, d.X + 100 * i, d.Z)[OreScan.Chrome] is 1 or 2) && Enumerable.Range(0, 60).Any(i => OreTraces.At(gen, d.X + 100 * i, d.Z)[OreScan.Chrome] == 0), "ein Feld verrät sich, aber nicht überall");
        Assert.True(OreTraces.At(gen, d.X, d.Z, e => e.Kind == DepositKind.Chromite)[OreScan.Chrome] == 0, "ist alles abgebaut, bleibt keine Spur");

        Assert.Equal(OreScan.Chrome, OreScan.KindOf(Minerals.ChromiteOre), "Erzscanner und Marker");
        Assert.Equal(ItemIds.Chromite, Prospecting.HammerSign(OreScan.Chrome), "Zettel des Geologenhammers");
        Assert.True(Prospecting.IsHammerRock(Minerals.ChromiteOre), "der Hammer schlägt eine Probe daraus");
        Assert.Equal(new MarkLook("Chromerz", MarkIcon.Ore, OreScan.Kinds[OreScan.Chrome].Rgb), MarkRules.OfBlock(Minerals.ChromiteOre), "Marker");
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++) for (int cy = 0; cy <= 2; cy++) for (int cz = -1; cz <= 1; cz++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz)));
        map.SetBlock(new BlockPos(0, 40, 0), Minerals.ChromiteOre);
        Assert.True(OreScan.Scan(map, new Vec3d(0.5, 46.5, 0.5), new Vec3d(0, -1, 0)) is [{ Kind: OreScan.Chrome }], "ein Punkt auf dem Schirm");
        Assert.True(new DrillCore(0, 0, 0, [BlockIds.Granite, Rocks.Gneiss, Minerals.ChromiteOre]) is var core && DrillCore.LabelText(core.Label()) == "3 Blöcke, Chrom ab 3", $"Bohrkern: {DrillCore.LabelText(core.Label())}");
    }

    /// <summary>Die Pfanne zeigt schwarze Körner mit grünem Schimmer, auch vom Fluss gebracht, aber nur, wo sie keinem Erz im Weg sind, das man schon holen kann.</summary>
    [Test]
    public static void ThePanShowsGrainsOnlyWhereThereIsRoom()
    {
        static byte[] Levels(params (int Ore, byte Level)[] found)
        {
            var l = new byte[OreScan.Kinds.Length];
            foreach (var (ore, level) in found) l[ore] = level;
            return l;
        }
        static int[] Shown(byte[] levels) => [.. Panning.GrainsOf(Panning.Grains(levels)).Select(g => g.Ore).Order()];
        Assert.True(Shown(Levels((OreScan.Chrome, 5))).SequenceEqual([OreScan.Chrome]) && Shown(Levels((OreScan.Chrome, 5), (OreScan.Tin, 1), (OreScan.Copper, 1))).Length == 3, "mit zwei anderen Erzen");
        Assert.True(!Shown(Levels((OreScan.Chrome, 5), (OreScan.Tin, 1), (OreScan.Copper, 1), (OreScan.Iron, 1))).Contains(OreScan.Chrome), "drei andere gehen vor");
        Assert.Equal(OreTraces.Unknown, Panning.Sample(Levels((OreScan.Chrome, 5), (OreScan.Tin, 1), (OreScan.Copper, 1), (OreScan.Iron, 1)))[OreScan.Chrome], "dann sagt die Probe nicht „nichts“, sondern „unbekannt“");

        // Der Fluss trägt die Körner vom Lager hinab: 100 Blöcke weiter unten noch deutlich, wo an Land keine Spur ist
        var gen = new TerrainGenerator(4711);
        var bed = gen.DepositsNear(C, C, 2000).First(d => d.Kind == DepositKind.Chromite);
        var (x, z) = Enumerable.Range(1, 400).Select(i => (bed.X + i * 40, bed.Z)).First(p => OreTraces.At(gen, p.Item1, p.Z)[OreScan.Chrome] == 0);
        Assert.Equal(OreTraces.CarriedLevel(100), (int)OreTraces.InStream(gen, x, z, [(bed.X, bed.Z, 100)])[OreScan.Chrome], "im Fluss wandern sie mit");

        var grains = Models.PanGrains(Panning.Grains(Levels((OreScan.Chrome, 5))));
        int shimmer = grains.Count(g => g.TopTile == Prospecting.ChromeGlintTile);
        Assert.True(grains.Count == Models.ManyGrains && grains.All(g => g.Tile == Prospecting.GrainTile(OreScan.Chrome)) && shimmer >= 2 && shimmer <= grains.Count / 2, $"viele schwarze Körner, einzelne schimmern ({shimmer} von {grains.Count})");
        (double R, double G, double B) Tone(int tile)
        {
            var px = Enumerable.Range(0, 1024).Select(i => TextureAtlas.PixelHi(tile, i % 32, i / 32)).ToList();
            return (px.Average(p => p.R), px.Average(p => p.G), px.Average(p => p.B));
        }
        var (side, glint, tin) = (Tone(Prospecting.GrainTile(OreScan.Chrome)), Tone(Prospecting.ChromeGlintTile), Tone(Prospecting.GrainTile(OreScan.Tin)));
        Assert.True(side.R < 60 && side.G < 60 && side.B < 60, $"schwarz {side}");
        Assert.True(glint.G > glint.R + 15 && glint.G > tin.G + 40, $"von oben grün schimmernd {glint}, Zinnstein {tin}");
    }

    /// <summary>Woran man es im Fels erkennt: dünne schwarze Bänder, die von Block zu Block weiterlaufen, dazwischen das Gestein.</summary>
    [Test]
    public static void ItLooksLikeBands()
    {
        const int Solid = 188;
        static double Uneven(byte[] tile) // wie verschieden viel Erz in den Reihen steckt: 0 überall gleich viel, 0,5 ganze Reihen voll oder leer
        {
            var rows = Enumerable.Range(0, 32).Select(y => Enumerable.Range(0, 32).Count(x => tile[(y * 32 + x) * 4 + 3] >= Solid) / 32.0).ToArray();
            double mean = rows.Average();
            return Math.Sqrt(rows.Average(r => (r - mean) * (r - mean)));
        }
        byte[][] sides = [.. Enumerable.Range(0, Minerals.ChromiteSides).Select(i => TextureAtlas.BuildTileRgba(Minerals.SeamCover(Minerals.ChromiteOre, false, i)))];
        double magnetite = Enum.GetValues<OreGrade>().Max(g => Uneven(TextureAtlas.BuildTileRgba(Minerals.Cover(Minerals.Block(OreVariant.Magnetite, g)))));
        foreach (var side in sides)
        {
            Assert.True(Uneven(side) > 1.4 * magnetite, $"liegt in Bändern ({Uneven(side):0.00}), Magnetit in Körnern ({magnetite:0.00})");
            int[] ore = [.. Enumerable.Range(0, 1024).Where(i => side[i * 4 + 3] >= Solid)];
            Assert.True(ore.Length is > 200 and < 600, $"zwischen den Bändern bleibt Gestein ({ore.Length} von 1024)");
            Assert.True(ore.Average(i => (side[i * 4] + side[i * 4 + 1] + side[i * 4 + 2]) / 3.0) < 80, "schwarz");
        }
        // jede Abwandlung passt an jede andere: Der Sprung über die Blockkante ist nicht größer als zwischen zwei Spalten im Block
        static double Step(byte[] a, int i, byte[] b, int j) => Enumerable.Range(0, 32).Average(y => Enumerable.Range(0, 4).Sum(c => Math.Abs(a[(y * 32 + i) * 4 + c] - b[(y * 32 + j) * 4 + c])) / 4.0);
        foreach (var a in sides)
            foreach (var b in sides)
                Assert.True(Step(a, 31, b, 0) < Enumerable.Range(0, 31).Average(i => Step(a, i, a, i + 1)) * 1.6, "die Bänder laufen über die Blockkante");
    }
}
