using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Meilenstein 4: Erze, Metalle, Öfen, Amboss, Lager, Rüstung, Türen und Karren.</summary>
public static class MetalTests
{
    [Test]
    public static void OresLieInDepositsAndNeedTheRightPickaxe()
    {
        var gen = new TerrainGenerator(4711);
        const int n = WorldConstants.ChunkSize;
        int c = WorldConstants.WorldCenter;
        var spawn = gen.FindSpawn(c, c);

        // Jede Erzart in vertretbarer Entfernung vom Start (keine Mindestentfernung mehr für Zinn)
        double Nearest(DepositKind kind) => gen.DepositsNear(spawn.X, spawn.Z, 1500).Where(d => d.Kind == kind)
            .Select(d => System.Math.Sqrt((double)(d.X - spawn.X) * (d.X - spawn.X) + (double)(d.Z - spawn.Z) * (d.Z - spawn.Z)))
            .DefaultIfEmpty(double.MaxValue).Min();
        double cu = Nearest(DepositKind.Copper), sn = Nearest(DepositKind.Tin), fe = Nearest(DepositKind.Iron), coal = Nearest(DepositKind.Coal);
        Console.WriteLine($"    Nächste Lagerstätten vom Start: Kupfer {cu:0}, Zinn {sn:0}, Eisen {fe:0}, Kohle {coal:0} Blöcke");
        Assert.True(cu < 150 && fe < 400, $"Kupfer ({cu:0}) und Eisen ({fe:0}) nah am Start");
        Assert.True(sn < 500, $"Zinn in Reichweite ({sn:0})");
        Assert.True(coal < 600, $"Kohle in Reichweite ({coal:0})");

        // Über viele Gebiete: Zinn grob ein Fünftel von Kupfer, Eisen am häufigsten
        var volume = new Dictionary<DepositKind, double>();
        for (int rz = -12; rz < 12; rz++)
        for (int rx = -12; rx < 12; rx++)
            foreach (var d in gen.DepositsInRegion(c / TerrainGenerator.RegionSize + rx, c / TerrainGenerator.RegionSize + rz))
                volume[d.Kind] = volume.GetValueOrDefault(d.Kind) + d.Volume;
        double ratio = volume[DepositKind.Tin] / volume[DepositKind.Copper];
        Console.WriteLine($"    Zinn zu Kupfer: 1 zu {1 / ratio:0.0}, Eisen zu Kupfer {volume[DepositKind.Iron] / volume[DepositKind.Copper]:0.0}");
        Assert.True(ratio is > 1 / 9.0 and < 1 / 3.0, $"Zinn zu Kupfer etwa 1 zu 5 (1 zu {1 / ratio:0.0})");
        Assert.True(volume[DepositKind.Iron] > volume[DepositKind.Copper], "Eisen ist das häufigste Erz");

        // Das nächste Kupfernest wirklich erzeugen: Erz im Gestein, darüber lose Brocken
        var dep = gen.DepositsNear(spawn.X, spawn.Z, 400).Where(d => d is { Kind: DepositKind.Copper, Nest: true })
            .OrderBy(d => (long)(d.X - spawn.X) * (d.X - spawn.X) + (long)(d.Z - spawn.Z) * (d.Z - spawn.Z)).First();
        int ore = 0, hints = 0;
        int surface = gen.SurfaceHeight(dep.X, dep.Z);
        for (int cz = (dep.Z - 12) >> 5; cz <= (dep.Z + 12) >> 5; cz++)
        for (int cx = (dep.X - 12) >> 5; cx <= (dep.X + 12) >> 5; cx++)
        for (int cy = (dep.Y - dep.RadiusV) >> 5; cy <= (surface + 1) >> 5; cy++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
            for (int ly = 0; ly < n; ly++)
            for (int lz = 0; lz < n; lz++)
            for (int lx = 0; lx < n; lx++)
            {
                ushort id = chunk.Get(lx, ly, lz);
                if (Ores.Of(id) is { Kind: 0 }) ore++;
                else if (id == dep.Hint) hints++;
            }
        }
        Console.WriteLine($"    Kupferlagerstätte {surface - dep.Y} Blöcke tief: {ore} Erzblöcke, {hints} lose Brocken darüber");
        Assert.True(ore >= 20, $"Kupfererz im Nest ({ore})");
        Assert.True(surface - dep.Y <= TerrainGenerator.HintDepth && hints > 0, "lose Kupferbrocken über dem Nest");

        // Gesteinsarten, Flüsse und Sumpf kommen alle vor
        var rocks = new HashSet<ushort>();
        int rivers = 0, swamps = 0;
        for (int z = c - 3000; z < c + 3000; z += 37)
        for (int x = c - 3000; x < c + 3000; x += 37)
        {
            int h = gen.SurfaceHeight(x, z);
            rocks.Add(gen.RockAt(x, h - 12, z, h));
            if (gen.IsRiver(x, z)) rivers++;
            if (gen.IsSwamp(x, z, h)) swamps++;
        }
        foreach (var r in new[] { BlockIds.Granite, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Limestone, BlockIds.Basalt })
            Assert.True(rocks.Contains(r), $"{BlockRegistry.Get(r).Name} kommt vor");
        Console.WriteLine($"    Stichprobe: {rivers} Fluss-, {swamps} Sumpfsäulen");
        Assert.True(rivers > 0 && swamps > 0, "Flüsse und Sümpfe gibt es");

        var rng = new Random(1);
        // ohne Metall: eine gedachte Spitzhacke der Stufe 1 (die aus Feuerstein gibt es nicht mehr)
        ToolInfo? Pick(Metal? m) => m is { } metal ? ItemRegistry.Tool(Metals.Tool(metal, MetalTool.Pickaxe)) : new ToolInfo(ToolKind.Pickaxe, 2.2f, 60, 2.5f);
        Assert.True(BlockDrops.Roll(BlockIds.CopperOre, Pick(null), rng).Count == 0, "Kupfererz nicht mit Feuerstein");
        Assert.True(BlockDrops.Roll(BlockIds.CopperOre, Pick(Metal.Copper), rng).Any(s => s.Id == OreLumps.Of(BlockIds.CopperOre)), "Kupfererz mit Kupfer");
        Assert.True(BlockDrops.Roll(BlockIds.Granite, Pick(null), rng).Count == 0 && BlockDrops.Roll(BlockIds.Granite, null, rng).Count == 0,
            "Gestein nicht ohne Kupferspitzhacke");
        Assert.Equal(ItemIds.StoneChunk, BlockDrops.Roll(BlockIds.Granite, Pick(Metal.Copper), rng).Single().Id, "Granit mit Kupfer gibt Brocken");
        Assert.True(BlockDrops.Roll(BlockIds.TinOre, Pick(null), rng).Count == 0, "Zinn nicht mit Feuerstein");
        Assert.True(BlockDrops.Roll(BlockIds.TinOre, Pick(Metal.Copper), rng).Any(s => s.Id == OreLumps.Of(BlockIds.TinOre)), "Zinn mit Kupfer");
        Assert.True(BlockDrops.Roll(BlockIds.IronOre, Pick(Metal.Copper), rng).Count == 0, "Eisen nicht mit Kupfer");
        Assert.True(BlockDrops.Roll(BlockIds.IronOre, Pick(Metal.Bronze), rng).Any(s => s.Id == OreLumps.Of(BlockIds.IronOre)), "Eisen mit Bronze");
        Assert.True(BlockInfo.NeedOf(BlockRegistry.Get(BlockIds.IronOre), Pick(null)) is { Fit: ToolFit.Missing } need && need.Text.Contains("Bronze"),
            "Anzeige nennt die Bronzespitzhacke");
        Assert.True(Pick(Metal.Steel)!.Speed > Pick(Metal.Iron)!.Speed && Pick(Metal.Iron)!.Durability > Pick(Metal.Copper)!.Durability,
            "bessere Metalle sind schneller und halten länger");

        // Rezepte eindeutig, Talg von Tieren, Salpeter und Phosphorit düngen
        Recipes.CheckDistinct();
        Assert.True(Creatures.Get(EntityKind.Bear).Drops.Any(d => d.Item == ItemIds.Tallow), "Bär gibt Fett");
        Assert.True(Nutrients.IsFertilizer(ItemIds.Saltpeter) && Nutrients.IsFertilizer(ItemIds.Phosphorite), "Salpeter und Phosphorit düngen");
        Assert.True(FireRules.Fired(BlockIds.Log) == 0 && FireRules.Fired(Metals.RawMold(MoldShape.Axe)) == Metals.Mold(MoldShape.Axe),
            "Brenngrube brennt Gussformen; Holzkohle kommt aus dem Meiler");
        float full = ArmorRules.Protection(Enumerable.Range(0, 4).Select(p => new ItemStack(Metals.Armor(Metal.Iron, (ArmorPiece)p), 1)).ToArray());
        Assert.True(System.Math.Abs(full - Metals.SetProtection(Metal.Iron)) < 1e-4, $"volle Eisenrüstung schützt {full:P0}");
    }

    [Test]
    public static void SmelterAlloysBronzeAndCastsInMolds()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var spot = FreeSpots(a.World, feet).First();
            server.SetBlockForTest(spot, BlockIds.Smelter);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Smelter, Pump, "Schmelzofen steht");

            Give(a, ItemIds.Cassiterite, 1);
            Give(a, ItemIds.CopperNugget, 7);
            Give(a, Metals.Mold(MoldShape.Ingot), 1);
            Give(a, ItemIds.Charcoal, 8);
            Give(a, ItemIds.FireDrill, 1);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "alles bekommen");

            a.UseBlock(spot);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Smelter, Pump, "Schmelzofen offen");
            // Zinn zuerst: die Reihenfolge darf keine Rolle spielen
            foreach (var id in new[] { ItemIds.Cassiterite, ItemIds.CopperNugget, Metals.Mold(MoldShape.Ingot), ItemIds.Charcoal })
            {
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Inventory.CountOf(id) == 0, Pump, $"{ItemRegistry.Get(id).Name} liegt im Ofen");
            }
            Assert.True(a.Container!.Slots[ContainerRules.FuelSlot].Id == ItemIds.Charcoal
                        && a.Container.Slots[ContainerRules.SmelterMoldSlot].Id == Metals.Mold(MoldShape.Ingot), "Holzkohle und Form an ihrem Platz");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(spot, false);
            a.Ignite(spot, true);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.SmelterLit, Pump, "Ofen brennt");
            ushort bronze = Metals.Ingot(Metal.Bronze);
            Assert.Eventually(() => a.Container is { } c && c.Slots[ContainerRules.SmelterOutputSlot].Id == bronze
                                    && c.Slots[ContainerRules.SmelterOutputSlot].Count == 4, Pump, "vier Bronzebarren gegossen");
            Assert.Equal((0, 0, 0), server.MeltAt(spot), "Schmelze aufgebraucht");
            Assert.Equal(new ItemStack(Metals.Mold(MoldShape.Ingot), 1), a.Container!.Slots[ContainerRules.SmelterMoldSlot], "die Form nutzt sich nicht ab");

            // Umgießen: zwei Bronzebarren in die Spitzhacken-Form (braucht drei Einheiten, ein Barren sind zwei)
            a.ClickSlot(SlotArea.Container, ContainerRules.SmelterOutputSlot, 2);
            a.ClickSlot(SlotArea.Container, ContainerRules.SmelterMoldSlot, 2);
            Give(a, Metals.Mold(MoldShape.Pickaxe), 1);
            Assert.Eventually(() => a.Inventory.CountOf(bronze) == 4 && SlotOf(Metals.Mold(MoldShape.Pickaxe)) >= 0, Pump, "Barren und neue Form im Inventar");
            a.ClickSlot(SlotArea.Inventory, SlotOf(Metals.Mold(MoldShape.Pickaxe)), 2);
            Pump();
            a.ClickSlot(SlotArea.Inventory, SlotOf(bronze), 2);
            ushort pick = Metals.CastResult(MoldShape.Pickaxe, Metal.Bronze);
            Assert.Eventually(() => a.Container is { } c && c.Slots[ContainerRules.SmelterOutputSlot].Id == pick, Pump, "Bronzespitzhacke gegossen");
            Assert.Eventually(() => server.MeltAt(spot).Bronze == 5 && a.Container!.Info.Contains("5 Bronze"), Pump,
                "acht Einheiten geschmolzen, drei vergossen: fünf bleiben flüssig, die Anzeige nennt sie");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void BloomeryForgeAndAnvilMakeIronAndSteel()
    {
        string dir = TempDir();
        try
        {
            // Feuer nur zehnmal so schnell: die Luppe soll auf dem Amboss nicht schon nach einer Sekunde zu kalt sein. Kurzer Tag: der
            // Rennofen brennt 10 Spielstunden.
            using var server = new GameServer(Options(dir, new WorldSettings { DayLengthMinutes = 0.5f }, fireSpeed: 10));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => Enumerable.Range(-1, 3).All(x => Enumerable.Range(-1, 3).All(z => a.World.HasChunk(feet.Offset(x * 4, 0, z * 4).Chunk))), Pump, "alle Chunks ringsum"); // sonst liegen die Plätze je nach Last anders
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
            var spots = FreeSpots(a.World, feet).ToList();
            var bloomery = spots[0];
            var forge = spots.First(p => System.Math.Abs(p.X - bloomery.X) + System.Math.Abs(p.Z - bloomery.Z) >= 3);
            var anvil = forge.Offset(0, 1, 0);
            server.SetBlockForTest(bloomery, BlockIds.Bloomery);
            server.SetBlockForTest(forge, BlockIds.Forge);
            server.SetBlockForTest(anvil, BlockIds.Anvil);
            Assert.Eventually(() => a.World.GetBlock(anvil) == BlockIds.Anvil, Pump, "Blöcke stehen");

            ushort hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
            Give(a, ItemIds.IronOreChunk, 44);
            Give(a, ItemIds.Charcoal, 12);
            Give(a, ItemIds.FireDrill, 1);
            Give(a, hammer, 1);
            Assert.Eventually(() => a.Inventory.CountOf(hammer) == 1, Pump, "alles bekommen");

            // Umbau Schritt 4: Ohne Kamin zündet der Rennofen nicht. Er hat kein Fenster, Erz und Holzkohle kommen aus der Hand hinein
            string Look() => HearthView.BloomeryText(a.Displays.GetValueOrDefault(bloomery));
            ItemStack[] Slots() => server.ContainerSlotsForTest(bloomery);
            a.SelectSlot(SlotOf(ItemIds.IronOreChunk));
            Pump();
            for (int i = 0; i < 9; i++) a.UseBlock(bloomery, many: true);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.IronOreChunk) == 0, Pump, "Erz liegt drin");
            a.SelectSlot(SlotOf(ItemIds.Charcoal));
            Pump();
            for (int i = 0; i < 8; i++) a.UseBlock(bloomery);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Charcoal) == 6 && Slots()[ContainerRules.FuelSlot].Count == 6, Pump, "sechs Holzkohle liegen drin, mehr nimmt er nicht");
            Assert.True(a.Container is null, "kein Fenster");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(bloomery, false);
            a.Ignite(bloomery, true);
            Thread.Sleep(300);
            Pump();
            Assert.True(a.World.GetBlock(bloomery) == BlockIds.Bloomery, "ohne Kamin bleibt der Rennofen kalt");
            Assert.True(BlockInfo.StateText(a.World, bloomery, BlockIds.Bloomery).Contains("Kein Kamin"), "die Anzeige nennt, was fehlt");
            // Vintage-Treue 6, Teil 3: ein Kamin reicht (Vintage Story); je Luppe 20 Brocken und eine Holzkohle, ein Brand 10 Spielstunden
            server.SetBlockForTest(bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney);
            a.Ignite(bloomery, false);
            a.Ignite(bloomery, true);
            Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.BloomeryLit, Pump, "mit einem Kamin brennt er (ohne Blasebalg)");
            Assert.Eventually(() => Slots()[ContainerRules.InputSlot].Count == 4 && Slots()[ContainerRules.FuelSlot].Count == 4, Pump,
                "beim Anzünden genommen: 40 Brocken und 2 Holzkohle für zwei Luppen");
            Assert.Eventually(() => Look().Contains("Brennt: 2 Luppen"), Pump, "die Anzeige nennt den Brand");
            Assert.Eventually(() => Slots()[ContainerRules.OutputSlot] is { Id: ItemIds.Bloom, Count: 2 }, Pump, "zwei Luppen");
            Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.Bloomery, Pump, "nach dem Brand geht er aus");
            a.SelectSlot(9);
            Pump();
            a.UseBlock(bloomery);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bloom) == 2, Pump, "die leere Hand nimmt zuerst die Luppen");
            a.SelectSlot(a.Inventory[9].IsEmpty ? 9 : 8);
            Pump();
            a.UseBlock(bloomery);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.IronOreChunk) == 4 && a.Inventory.CountOf(ItemIds.Charcoal) == 10, Pump, "dann die vier übrigen Brocken und vier Holzkohle");

            // Esse anzünden (mit dem Feuerbohrer in der Hand würde der Rechtsklick sie gleich anzünden, also erst öffnen)
            a.SelectSlot(SlotOf(hammer));
            Pump();
            a.UseBlock(forge);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "Esse offen");
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Charcoal), 2);
            Assert.Eventually(() => a.Container!.Slots[ContainerRules.FuelSlot].Id == ItemIds.Charcoal, Pump, "Holzkohle in der Esse");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(forge, false);
            a.Ignite(forge, true);
            Assert.Eventually(() => a.World.GetBlock(forge) == BlockIds.ForgeLit, Pump, "Esse brennt");
            a.CloseInventory();

            // Umbau Schritt 3: die Luppe in der Esse erhitzen (Feld „Erhitzen“) und auf dem Amboss zum Barren ausschmieden
            a.UseBlock(forge);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "Esse wieder offen");
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Bloom), 2);
            Assert.Eventually(() => a.Container!.Slots[ContainerRules.ForgeHeatSlot] is { Id: ItemIds.Bloom, Count: 2 }, Pump, "Luppen in der Glut");
            Assert.Eventually(() => Heat.Of(a.Container!.Slots[ContainerRules.ForgeHeatSlot]) > 1150, Pump, "Luppen glühen", timeoutMs: 30000);
            a.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bloom) == 2, Pump, "glühende Luppen im Inventar");
            a.CloseInventory();
            a.SelectSlot(SlotOf(ItemIds.Bloom));
            Pump();
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is { Item.Id: ItemIds.Bloom }, Pump, "Luppe liegt auf dem Amboss, Fenster offen");
            Assert.Equal(1, a.Inventory.CountOf(ItemIds.Bloom), "nur eine Luppe aufgelegt");
            var recipe = Forging.For(ItemIds.Bloom).Single();
            a.SmithAction(SmithActionKind.Select, anvil, recipe: recipe.Id);
            Assert.Eventually(() => a.PieceOn(anvil) is not null, Pump, "Vorlage gewählt");
            Assert.True(a.PieceOn(anvil)!.Volume > Forging.VoxelsPerIngot && a.PieceOn(anvil)!.MetalCount >= Forging.VoxelsPerIngot && a.PieceOn(anvil)!.SlagCount > 0,
                "die Luppe ist größer als ein Barren: mindestens ein Barren Metall, dazu Schlacke");
            var moves = SmithSolver.Plan(a.PieceOn(anvil)!);
            Assert.True(moves.Count > 0 && moves.All(m => !m.AddIngot), "ohne nachzulegen lösbar");
            a.SelectSlot(SlotOf(hammer));
            Pump();
            foreach (var m in moves) a.SmithMove(anvil, m);
            ushort iron = Metals.Ingot(Metal.Iron);
            Assert.Eventually(() => a.Inventory.CountOf(iron) == 1 && a.Smith is null, Pump, "Eisenbarren geschmiedet, Fenster zu");
            Assert.Eventually(() => a.Inventory[a.Inventory.Selected].Data == moves.Count, Pump, "Hammer nutzt sich bei jedem Schlag ab");
            Assert.Equal(0, server.SmithPieceCount, "fertige Stücke merkt sich der Server nicht weiter");

            // Umbau Schritt 4: Die Esse kohlt nicht mehr auf, die Felder „Eisen“ und „Stahl“ nehmen nichts an
            Assert.True(!ContainerRules.Accepts(ContainerKind.Forge, ContainerRules.InputSlot, iron), "die Esse nimmt kein Eisen zum Aufkohlen");
            Assert.True(ContainerRules.SlotHidden(ContainerKind.Forge, ContainerRules.InputSlot), "das Feld ist ausgeblendet");

            // Stahl im Zementationsofen: Zementierkiste, ringsum Feuerziegelmauern mit einer Ofenklappe, darüber 3 × 3 davon
            static int Cheb(BlockPos p, BlockPos q) => System.Math.Max(System.Math.Abs(p.X - q.X), System.Math.Abs(p.Z - q.Z));
            var core = spots.Where(p => Cheb(p, feet) == 3).OrderByDescending(p => System.Math.Min(Cheb(p, bloomery), Cheb(p, forge))).First();
            Assert.True(System.Math.Min(Cheb(core, bloomery), Cheb(core, forge)) >= 2, "Platz für den Ofen");
            server.SetBlockForTest(core, BlockIds.CementationFurnace);
            int sx = System.Math.Sign(feet.X - core.X), sz = sx != 0 ? 0 : System.Math.Sign(feet.Z - core.Z);
            var hatch = core.Offset(sx, 0, sz);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dz != 0) server.SetBlockForTest(core.Offset(dx, 0, dz), BlockIds.FireBrickWall);
            Assert.Eventually(() => a.World.GetBlock(core.Offset(1, 0, 1)) == BlockIds.FireBrickWall, Pump, "Ring steht");
            Assert.True(server.FurnaceInfoForTest(core)?.Contains("9 darüber") == true, "ohne Decke ist der Ofen nicht geschlossen");
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dz != 0) server.SetBlockForTest(core.Offset(dx, 1, dz), BlockIds.FireBrickWall);
            Assert.Eventually(() => server.FurnaceInfoForTest(core) is { } t && t.Contains("1 darüber"), Pump, "noch fehlt ein Stein über der Kiste");
            server.SetBlockForTest(core.Offset(0, 1, 0), BlockIds.FireBrickWall);
            server.SetBlockForTest(core.Offset(-sx, 0, -sz).Offset(sz, 0, sx), BlockIds.FurnaceHatch); // Klappe an einer Ecke zählt nicht
            Assert.Eventually(() => server.FurnaceInfoForTest(core) is { } t && t.Contains("1 rundherum"), Pump, "eine Ecke muss Mauer sein");
            server.SetBlockForTest(core.Offset(-sx, 0, -sz).Offset(sz, 0, sx), BlockIds.FireBrickWall);
            server.SetBlockForTest(hatch, BlockIds.FurnaceHatch);
            Assert.Eventually(() => a.World.GetBlock(hatch) == BlockIds.FurnaceHatch && server.FurnaceInfoForTest(core) is { } t && t.Contains("kein Eisen eingelegt"),
                Pump, "geschlossen, mit Klappe an der Seite");

            // Über die Klappe öffnen und füllen: Brennstoff, Holzkohle zum Einpacken, den Eisenbarren
            Give(a, ItemIds.Charcoal, 4);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Charcoal) >= 4, Pump, "Holzkohle bekommen");
            a.SelectSlot(SlotOf(hammer));
            Pump();
            a.UseBlock(hatch);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Cementation, Pump, $"die Klappe öffnet die Zementierkiste (steht bei {server.PositionForTest("Anna")}, Klappe {hatch}, Kiste {core}, Esse {forge}, Rennofen {bloomery})");
            int coalSlot = SlotOf(ItemIds.Charcoal);
            a.ClickSlot(SlotArea.Inventory, coalSlot, 0); // alle an den Mauszeiger
            Pump();
            a.ClickSlot(SlotArea.Container, ContainerRules.FuelSlot, 1); // eine Holzkohle als Brennstoff
            a.ClickSlot(SlotArea.Container, ContainerRules.CementPackSlot, 1); // drei zum Einpacken (2,5 je Barren, aufgerundet)
            a.ClickSlot(SlotArea.Container, ContainerRules.CementPackSlot, 1);
            a.ClickSlot(SlotArea.Container, ContainerRules.CementPackSlot, 1);
            a.ClickSlot(SlotArea.Inventory, coalSlot, 0); // den Rest zurück
            Assert.Eventually(() => a.Container!.Slots[ContainerRules.CementPackSlot] is { Id: ItemIds.Charcoal, Count: 3 }
                && a.Container.Slots[ContainerRules.FuelSlot] is { Id: ItemIds.Charcoal, Count: 1 }, Pump, "Brennstoff und Packkohle liegen drin");
            a.ClickSlot(SlotArea.Inventory, SlotOf(iron), 2);
            Assert.Eventually(() => a.Container!.Slots[ContainerRules.CementIronFirst].Id == iron, Pump, "Eisen eingepackt");
            a.CloseInventory();
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(hatch, false);
            a.Ignite(hatch, true);
            Assert.Eventually(() => a.World.GetBlock(core) == BlockIds.CementationFurnaceLit, Pump, "über die Klappe angezündet");

            // 160 Stunden abwarten wäre zu lang: fast fertig und heiß setzen, der Rest läuft von selbst
            server.SetCementationForTest(core, 1200, 0.995);
            ushort steel = ItemIds.BlisterSteel;
            a.SelectSlot(SlotOf(hammer));
            Pump();
            a.UseBlock(hatch);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.Cementation } c && c.Slots[ContainerRules.CementIronFirst].Id == steel, Pump,
                "aus Eisen wurde Blasenstahl", timeoutMs: 20000);
            Assert.True(a.Container!.Slots[ContainerRules.CementPackSlot] is { Id: ItemIds.Charcoal, Count: 2 }, "von der Packkohle ist eine verbraucht");

            // Vintage-Treue 7, Teil 4c: den glühenden Blasenstahl am Amboss zu einem Stahlbarren ausschmieden
            a.ClickSlot(SlotArea.Container, ContainerRules.CementIronFirst, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BlisterSteel) == 1, Pump, "glühender Blasenstahl im Inventar");
            a.CloseInventory();
            a.SelectSlot(SlotOf(ItemIds.BlisterSteel));
            Pump();
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is { Item.Id: ItemIds.BlisterSteel }, Pump, "Blasenstahl liegt auf dem Amboss");
            a.SmithAction(SmithActionKind.Select, anvil, recipe: Forging.For(ItemIds.BlisterSteel).Single().Id);
            Assert.Eventually(() => a.PieceOn(anvil) is not null, Pump, "Vorlage Stahlbarren gewählt");
            var slag = SmithSolver.Plan(a.PieceOn(anvil)!);
            Assert.True(slag.Count > 0 && slag.All(m => !m.AddIngot), "Schlacke abschlagen, ohne nachzulegen");
            a.SelectSlot(SlotOf(hammer));
            Pump();
            foreach (var m in slag) a.SmithMove(anvil, m);
            Assert.Eventually(() => a.Inventory.CountOf(Metals.Ingot(Metal.Steel)) == 1 && a.Smith is null, Pump, "Stahlbarren geschmiedet");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>
    /// Lagerbrett an der Leitung (wie ein Terminal am Kabel): Rechtsklick mit dem Lagerbuch auf die Seite einer Lagerleitung macht daraus
    /// eine Leitung mit Platte; sie gehört zum Netz und öffnet das Lager. Als eigener Block lässt es sich nicht mehr setzen. Abbauen nimmt
    /// erst die Platte ab, die Leitung bleibt. Durch die Seite mit der Platte verbindet sich keine Leitung.
    /// </summary>
    [Test]
    public static void StorageBoardAttachesToPipe()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            long Stored(ushort id) => a.Terminal?.Entries.Where(e => e.ItemId == id).Sum(e => e.Count) ?? -1;
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Leitung – Leitung – Truhe, zwei Blöcke vor dem Spieler (Süden); die Platte kommt an die Nordseite, zum Spieler hin
            var pipe = feet.Offset(0, 1, 2);
            var chest = pipe.Offset(2, 0, 0);
            foreach (var (p, id) in new[] { (pipe, BlockIds.StoragePipe), (pipe.Offset(1, 0, 0), BlockIds.StoragePipe), (chest, BlockIds.Chest) })
                server.SetBlockForTest(p, id);
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest, Pump, "Leitung und Truhe");
            server.PutInContainerForTest(chest, 0, new ItemStack(BlockIds.Log, 7));

            Give(a, BlockIds.Terminal2, 1);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Terminal2) == 1, Pump, "Lagerbuch bekommen");
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == BlockIds.Terminal2));
            Pump();

            // als eigener Block: abgelehnt
            var free = pipe.Offset(0, 1, 0);
            a.RequestPlace(free);
            for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); }
            Assert.True(a.World.GetBlock(free) == BlockIds.Air && a.Inventory.CountOf(BlockIds.Terminal2) == 1, "nicht als eigener Block");

            // an die Nordseite der Leitung
            a.AttachToPipe(pipe, 5);
            ushort part = StorageParts.Make(2, 5);
            Assert.Eventually(() => a.World.GetBlock(pipe) == part && a.Inventory.CountOf(BlockIds.Terminal2) == 0, Pump, "Platte sitzt an der Leitung");
            Assert.True(BlockRegistry.TerminalTier(part) == 2 && BlockRegistry.IsStorageNode(part) && BlockRegistry.Get(part).Interactable
                && BlockRegistry.Get(part).Name == "Lagerleitung mit Lagerbuch" && !ItemCatalog.Listed.Any(d => d.Id == part), "Leitung mit Lagerbuch");

            // Bild: die Leitung läuft nach Osten weiter, nicht zur Platte hin; vorn an der Nordseite liegen die Fächer
            int mask = Selfcraft.Core.Meshing.Models.ConnectMask(part, (dx, dy, dz) => a.World.GetBlock(pipe.Offset(dx, dy, dz)));
            Assert.Equal(0b000001, mask, "Leitung nur nach Osten");
            Assert.True(!BlockRegistry.PipeConnects(BlockIds.StoragePipe, part, 4) && BlockRegistry.PipeConnects(BlockIds.StoragePipe, part, 1),
                "eine Leitung im Norden dockt nicht an der Platte an, eine im Osten schon");
            var boxes = Selfcraft.Core.Meshing.Models.Connected(part, mask);
            int screen = BlockRegistry.Get(BlockIds.Terminal2).TileSide;
            Assert.True(boxes.Any(b => b.Tile == screen && b.Z1 < 1) && boxes.All(b => b.Tile != screen || b.Z1 < 1), "Fächer an der Nordkante");

            // öffnen: das Lager mit der Truhe
            a.UseBlock(pipe);
            Assert.Eventually(() => a.Terminal is { Tier: 2, Chests: 1 } && Stored(BlockIds.Log) == 7, Pump, "Lagerbuch an der Leitung zeigt die Truhe");
            a.CloseInventory();

            // abbauen: erst die Platte, die Leitung bleibt
            a.RequestBreak(pipe);
            Assert.Eventually(() => a.World.GetBlock(pipe) == BlockIds.StoragePipe, Pump, "Leitung bleibt");
            Assert.Eventually(() => server.LooseItemCount(BlockIds.Terminal2) + a.Inventory.CountOf(BlockIds.Terminal2) == 1, Pump, "Lagerbuch fällt heraus");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void StorageBoardSeesAllChestsAndKontorAutomates()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            long Stored(ushort id) => a.Terminal?.Entries.Where(e => e.ItemId == id).Sum(e => e.Count) ?? -1;
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Lagerbrett – Leitung – Truhe – zweite Truhe (Truhen leiten weiter)
            var t = feet.Offset(0, 1, 2);
            var pipe = t.Offset(1, 0, 0);
            var chest1 = t.Offset(2, 0, 0);
            var chest2 = t.Offset(2, 0, 1);
            foreach (var (p, id) in new[] { (t, BlockIds.Terminal1), (pipe, BlockIds.StoragePipe), (chest1, BlockIds.Chest), (chest2, BlockIds.Chest) })
                server.SetBlockForTest(p, id);
            Assert.Eventually(() => a.World.GetBlock(chest2) == BlockIds.Chest, Pump, "Lager gebaut");

            Give(a, BlockIds.Log, 10);
            Give(a, ItemIds.Flint, 20);
            Give(a, ItemIds.Berries, 6);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Berries) == 6, Pump, "alles bekommen");

            a.UseBlock(chest1);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Chest && a.Container.Slots.Length == ContainerRules.ChestSlots, Pump, "Truhe offen");
            a.ClickSlot(SlotArea.Inventory, SlotOf(BlockIds.Log), 2);
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Flint), 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 0 && a.Inventory.CountOf(BlockIds.Log) == 0, Pump, "in der Truhe");
            a.UseBlock(chest2);
            Assert.Eventually(() => a.Container?.Pos == chest2, Pump, "zweite Truhe offen");
            a.ContainerSetting(SettingKey.ChestRule, (int)ItemCategory.Food);
            Assert.Eventually(() => a.Container!.Setting == (int)ItemCategory.Food && a.Container.Info.Contains("Essen"), Pump, "Regel: Essen");
            a.CloseInventory();

            a.UseBlock(t);
            Assert.Eventually(() => a.Terminal is { Tier: 1, Chests: 2 } && Stored(BlockIds.Log) == 10 && Stored(ItemIds.Flint) == 20, Pump,
                "Lagerbrett zeigt beide Truhen");
            Assert.True(a.Container is null, "kein Block-Fenster dazu");

            // Einlagern mit Umschalt+Klick: Beeren landen nach der Regel in der zweiten Truhe
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Berries), 2);
            Assert.Eventually(() => Stored(ItemIds.Berries) == 6 && a.Inventory.CountOf(ItemIds.Berries) == 0, Pump, "Beeren eingelagert");

            // Herausnehmen an den Mauszeiger und zurück, dann mit Umschalt ins Inventar
            a.TerminalClick(ItemIds.Flint, 0, 0);
            Assert.Eventually(() => a.Cursor is { Id: ItemIds.Flint, Count: 20 } && Stored(ItemIds.Flint) == 0, Pump, "Feuerstein am Mauszeiger");
            a.TerminalClick(0, 0, 0);
            Assert.Eventually(() => a.Cursor.IsEmpty && Stored(ItemIds.Flint) == 20, Pump, "wieder eingelagert");
            a.TerminalClick(ItemIds.Flint, 0, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 20, Pump, "Feuerstein im Inventar");
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Flint), 2);
            Assert.Eventually(() => Stored(ItemIds.Flint) == 20, Pump, "und zurück ins Lager");

            // Herstellen aus dem Lager: Holzstamm kommt ins Raster (das Beil aus dem Inventar daneben) und wird nachgefüllt
            const int Shingles = 10 * RoofingItems.ShinglesPerLog;
            Give(a, ItemIds.FlintAxe, 1);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FlintAxe) == 1, Pump, "Beil");
            a.FillRecipe(Recipes.All.Single(r => r.Output.Id == ItemIds.WoodShingle).Id);
            Assert.Eventually(() => a.Grid.Any(x => x.Id == BlockIds.Log) && a.Grid.Any(x => x.Id == ItemIds.FlintAxe), Pump, "Holzstamm aus dem Lager im Raster, Beil daneben");
            a.ClickSlot(SlotArea.Output, 0, 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.WoodShingle) == Shingles && Stored(BlockIds.Log) == 0, Pump,
                "alle zehn Stämme zu Schindeln, das Raster wurde aus dem Lager nachgefüllt");
            a.CloseInventory();

            // Lagerkontor: anheften, Annahmetruhe und Ausgabetruhe
            server.SetBlockForTest(t, BlockIds.Terminal3);
            var input = t.Offset(-1, 0, 0);
            var output = t.Offset(0, 1, 0);
            server.SetBlockForTest(input, BlockIds.InputChest);
            server.SetBlockForTest(output, BlockIds.OutputChest);
            Assert.Eventually(() => a.World.GetBlock(output) == BlockIds.OutputChest, Pump, "Kontor gebaut");
            a.UseBlock(t);
            Assert.Eventually(() => a.Terminal is { Tier: 3 }, Pump, "Lagerkontor offen");
            a.TerminalPin(ItemIds.Berries);
            Assert.Eventually(() => a.Terminal!.Pinned.Contains(ItemIds.Berries), Pump, "Beeren angeheftet");
            a.CloseInventory();

            a.UseBlock(input);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.InputChest, Pump, "Annahmetruhe offen");
            for (int left = Shingles; left > 0; left = a.Inventory.CountOf(ItemIds.WoodShingle)) // zwei Stapel
            {
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.WoodShingle), 2);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.WoodShingle) < left, Pump, "Schindeln in der Annahmetruhe");
            }
            Assert.Eventually(() => a.Container!.Slots.All(s => s.IsEmpty), Pump, "Annahmetruhe hat alles ins Lager gegeben");
            a.CloseInventory();

            Give(a, ItemIds.Flint, 1);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 1, Pump, "ein Feuerstein als Muster");
            a.UseBlock(output);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.OutputChest, Pump, "Ausgabetruhe offen");
            int marker = SlotOf(ItemIds.Flint);
            a.ClickSlot(SlotArea.Inventory, marker, 0);
            Assert.Eventually(() => a.Cursor.Id == ItemIds.Flint, Pump, "Muster am Mauszeiger");
            a.ContainerSetting(SettingKey.OutputItem, 0);
            Assert.Eventually(() => a.Container!.Setting == ItemIds.Flint, Pump, "Sorte gewählt");
            a.ClickSlot(SlotArea.Inventory, marker, 0);
            a.ContainerSetting(SettingKey.OutputAmount, 10 - ItemRegistry.MaxStack(ItemIds.Flint));
            Assert.Eventually(() => a.Container!.Setting2 == 10 && a.Container.Slots.Where(s => s.Id == ItemIds.Flint).Sum(s => s.Count) == 10,
                Pump, "Ausgabetruhe hält zehn Feuersteine bereit");
            a.CloseInventory();
            a.UseBlock(t);
            Assert.Eventually(() => Stored(ItemIds.Flint) == 10 && Stored(ItemIds.WoodShingle) == Shingles, Pump, "Rest bleibt im Lager, die Schindeln sind angekommen");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void ArmorIsWornAndKeptWithKeepEquipment()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir, new WorldSettings { DeathPenalty = DeathPenalty.KeepEquipment }));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            for (int p = 0; p < ArmorRules.ArmorSlots; p++) Give(a, Metals.Armor(Metal.Iron, (ArmorPiece)p), 1);
            Give(a, ItemIds.Flint, 5);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 5, Pump, "alles bekommen");

            // Falsches Feld: der Helm passt nicht ins Kleidungsfeld für den Kopf (Vintage-Treue 8, Teil 5)
            a.ClickSlot(SlotArea.Inventory, SlotOf(Metals.Armor(Metal.Iron, ArmorPiece.Helmet)), 0);
            Assert.Eventually(() => !a.Cursor.IsEmpty, Pump, "Helm am Mauszeiger");
            a.ClickSlot(SlotArea.Armor, ArmorRules.ClothingFirst, 0);
            Thread.Sleep(150);
            Pump();
            Assert.True(a.Armor[ArmorRules.ClothingFirst].IsEmpty && !a.Cursor.IsEmpty, "Helm nicht unter der Kleidung");
            a.ClickSlot(SlotArea.Armor, (int)ArmorPiece.Helmet, 0);
            Assert.Eventually(() => a.Armor[(int)ArmorPiece.Helmet].Id == Metals.Armor(Metal.Iron, ArmorPiece.Helmet), Pump, "Helm auf dem Kopf");
            for (int p = 1; p < ArmorRules.ArmorSlots; p++)
            {
                ushort id = Metals.Armor(Metal.Iron, (ArmorPiece)p);
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Armor[p].Id == id, Pump, $"{ItemRegistry.Get(id).Name} angezogen mit Umschalt+Klick");
            }
            Assert.True(System.Math.Abs(ArmorRules.Protection(a.Armor) - Metals.SetProtection(Metal.Iron)) < 1e-4, "voller Schutz");

            a.SendChat("/schaden 1000");
            Assert.Eventually(() => a.IsDead, Pump, "gestorben");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 0, Pump, "Feuerstein verloren");
            Assert.True(a.Armor.Take(ArmorRules.ArmorSlots).All(s => !s.IsEmpty), "Rüstung bleibt mit „Ausrüstung behalten“");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void DoorsStandTwoHighAndOpenTogether()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -4, 4 }.All(dx => new[] { -4, 4 }.All(dz => new[] { -3, 3 }.All(dy => a.World.HasChunk(feet.Offset(dx, dy, dz).Chunk)))), Pump, "Chunks ringsum, auch der Boden");
            var spot = FreeSpots(a.World, feet).First(p => a.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air);
            var top = spot.Offset(0, 1, 0);
            Give(a, BlockIds.WoodDoor, 1);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.WoodDoor) == 1, Pump, "Tür bekommen");
            a.SelectSlot(SlotOf(BlockIds.WoodDoor));
            Pump();
            a.RequestPlace(spot);
            Assert.Eventually(() => Doors.IsDoor(a.World.GetBlock(spot)) && Doors.IsUpper(a.World.GetBlock(top)), Pump, "Tür steht zwei Blöcke hoch");
            Assert.True(!Doors.IsOpen(a.World.GetBlock(spot)) && BlockRegistry.IsSolid(a.World.GetBlock(spot)), "zu und fest");
            a.UseBlock(top);
            Assert.Eventually(() => Doors.IsOpen(a.World.GetBlock(spot)) && Doors.IsOpen(a.World.GetBlock(top)), Pump, "beide Hälften offen");
            Assert.True(!BlockRegistry.IsSolid(a.World.GetBlock(spot)), "offen kann man durchgehen");
            a.RequestBreak(top);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && a.World.GetBlock(top) == BlockIds.Air, Pump, "beide Hälften weg");
            a.SendMove(new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5), 0, 0);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.WoodDoor) == 1, Pump, "die Tür liegt am Boden und wird aufgesammelt");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void CartCarriesCargoFollowsAndIsSaved()
    {
        string dir = TempDir();
        try
        {
            BlockPos spot;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                spot = FreeSpots(a.World, feet).First();
                Give(a, ItemIds.Cart, 1);
                Give(a, ItemIds.Flint, 10);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 10, Pump, "alles bekommen");
                a.SelectSlot(SlotOf(ItemIds.Cart));
                Pump();
                a.UseBlock(spot.Offset(0, -1, 0));
                Assert.Eventually(() => server.Carts().Length == 1 && a.Entities.Values.Any(e => e.Kind == EntityKind.Cart), Pump, "Karren steht");
                Assert.Equal(0, a.Inventory.CountOf(ItemIds.Cart), "Karren nicht mehr im Inventar");
                int id = a.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;

                a.UseEntity(id);
                Assert.Eventually(() => a.Container?.Kind == ContainerKind.Cart, Pump, "Ladefläche offen");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Flint), 2);
                Assert.Eventually(() => a.Container!.Slots[0] is { Id: ItemIds.Flint, Count: 10 }, Pump, "Feuerstein geladen");
                a.CloseInventory();
                a.Attack(id);
                Thread.Sleep(200);
                Pump();
                Assert.Equal(1, server.Carts().Length, "beladen lässt er sich nicht aufheben");

                a.UseEntity(id, shift: true);
                Assert.Eventually(() => server.Carts()[0].Pulled, Pump, "angespannt");
                var start = server.Carts()[0].Position;
                var away = new Vec3d(start.X + 6, a.StartPosition.Y + 2, start.Z);
                a.SendMove(away, 0, 0);
                Assert.Eventually(() =>
                {
                    var p = server.Carts()[0].Position;
                    return System.Math.Abs(p.X - start.X) > 1.5;
                }, Pump, "Karren rollt hinterher");
                a.SendMove(a.StartPosition, 0, 0);
                Thread.Sleep(100);
            }

            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Cart), Pump, "Karren nach dem Neustart da");
                int id = a.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
                var cart = server.Carts()[0];
                a.SendMove(cart.Position + new Vec3d(1, 0, 0), 0, 0);
                Thread.Sleep(100);
                a.UseEntity(id);
                Assert.Eventually(() => a.Container is { Kind: ContainerKind.Cart } c && c.Slots[0] is { Id: ItemIds.Flint, Count: 10 }, Pump,
                    "Ladung nach dem Neustart noch da");
                a.ClickSlot(SlotArea.Container, 0, 2);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 10, Pump, "ausgeladen");
                a.CloseInventory();
                a.Attack(id);
                Assert.Eventually(() => server.Carts().Length == 0 && a.Inventory.CountOf(ItemIds.Cart) == 1, Pump, "leer wieder aufgehoben");
            }
        }
        finally { Cleanup(dir); }
    }

    // ---------------- Hilfen ----------------

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    private static ServerOptions Options(string dir, WorldSettings? settings = null, double fireSpeed = 30) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 2025, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = fireSpeed, Settings = settings,
    };

    private static void Give(GameClient a, ushort id, int count) => a.SendChat($"/gib {ItemRegistry.Get(id).Key} {count}");

    /// <summary>Plätze nahe den Füßen, an denen man etwas auf festen Boden stellen kann.</summary>
    private static IEnumerable<BlockPos> FreeSpots(ChunkMap world, BlockPos feet)
    {
        for (int r = 2; r <= 3; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r || (dx + dz) % 2 != 0) continue;
            for (int dy = -2; dy <= 2; dy++)
            {
                var p = feet.Offset(dx, dy, dz);
                // seit Grafik-Plan Teil 25 mehr Wald am Start: Gras, Farn, Blumen, Gebüsch und Stöcke ersetzt der Test einfach
                ushort here = world.GetBlock(p);
                bool free = here == BlockIds.Air || here is BlockIds.Shrub or BlockIds.LooseSticks || Selfcraft.Core.Meshing.ChunkMesher.IsGrassLike(BlockRegistry.Get(here));
                if (free && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
