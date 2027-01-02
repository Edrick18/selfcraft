using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbau Schritt 2: Tiegel, Temperatur, Gießen in Formen am Boden, Einschmelzen.</summary>
public static class CastingTests
{
    [Test]
    public static void CrucibleMixUnitsAndTemperatures()
    {
        ItemStack Cu(int n) => new(ItemIds.CopperNugget, n);
        ItemStack Sn(int n) => new(ItemIds.Cassiterite, n);

        var copper = Casting.Mix([Cu(6)]);
        Assert.True(copper.Ok && copper.Metal == Metal.Copper && copper.Units == 30 && copper.MeltTemperature == 1084, "6 Kupferbrocken: 30 Einheiten Kupfer (5 je Brocken), schmilzt bei 1084 °C");
        var bronze = Casting.Mix([Cu(18), Sn(2)]);
        Assert.True(bronze.Ok && bronze.Metal == Metal.Bronze && bronze.Units == 100, "18 Kupfer und 2 Zinn: 100 Einheiten Bronze (10 % Zinn)");
        Assert.True(Casting.Mix([Cu(23), Sn(2)]).Ok && Casting.Mix([Cu(11), Sn(1)]).Ok, "8 % und 8,3 % Zinn: Bronze");
        Assert.True(Casting.Mix([Cu(7), Sn(1)]).Problem.Contains("Zu viel Zinn") && Casting.Mix([Cu(12), Sn(1)]).Problem.Contains("Zu wenig Zinn"),
            "12,5 % ist zu viel, 7,7 % zu wenig (Vintage Story: 8 bis 12 %)");
        Assert.True(!Casting.Mix([Cu(5), Sn(5)]).Ok && Casting.Mix([Cu(5), Sn(5)]).Problem.Contains("Zu viel Zinn"), "halb und halb ist keine Bronze");
        Assert.True(Casting.Mix([Cu(128), Cu(128), Cu(128), Cu(128)]).Ok, "vier volle Felder Brocken passen (2560 Einheiten)");
        Assert.True(Casting.Mix([new ItemStack(Metals.Ingot(Metal.Copper), 26)]).Problem.Contains("Zu viel für einen Tiegel"), "26 Barren (2600 Einheiten) passen nicht");
        Assert.True(!Casting.Mix([Cu(2), new ItemStack(Metals.Ingot(Metal.Bronze), 1)]).Ok, "Bronze nicht mit Kupfer mischen");
        Assert.True(Casting.Mix([Sn(3)]) is { Ok: true, Metal: Metal.Tin, MeltTemperature: 232 }, "Zinn schmilzt bei 232 °C");

        // Fertige Werkzeuge und Köpfe lassen sich nicht wieder einschmelzen (Vintage Story)
        ushort pick = Metals.Tool(Metal.Bronze, MetalTool.Pickaxe);
        Assert.Equal(0, Casting.Units(new ItemStack(pick, 1), out _), "Werkzeug nicht in den Tiegel");
        Assert.Equal(0, Casting.Units(new ItemStack(Selfcraft.Core.Content.ToolHeads.HeadOf(pick), 1), out _), "Kopf nicht in den Tiegel");
        Assert.Equal(100, Casting.Units(new ItemStack(Metals.Ingot(Metal.Copper), 1), out _), "ein Barren sind 100 Einheiten");
        Assert.True(Enum.GetValues<MoldShape>().All(s => Casting.CastUnits(s) == (s == MoldShape.Anvil ? 900 : s == MoldShape.HelveHead ? 200 : s == MoldShape.Bell ? 600 : 100)),
            "jede Form braucht 100 (20 Brocken), der Stielhammerkopf 200, die Glocke 600, der Amboss 900");
        Assert.True(Casting.MeltSeconds(100) == 30 && Casting.MeltSeconds(500) == 150 && Casting.MeltSeconds(5) == 5, "30 s je 20 Brocken, mindestens 5 s");

        // Tiegel mit Metall: Inhalt und Temperatur in einer Zahl
        var molten = Casting.Molten(Metal.Bronze, 73, 1187);
        Assert.True(Casting.Unpack(molten.Data) == (Metal.Bronze, 73, 1187), "Packen und Entpacken");
        Assert.True(Casting.Unpack(Casting.Molten(Metal.Copper, 2560, 1300).Data) == (Metal.Copper, 2560, 1300), "ein voller Tiegel passt in die Zahl");
        var crucible = new BlockContainer(new BlockPos(0, 0, 0), ContainerKind.Campfire);
        crucible.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] = new ItemStack(ItemIds.Crucible, 1);
        var left = crucible.Insert(new ItemStack(ItemIds.CopperNugget, 64));
        left = crucible.Insert(new ItemStack(ItemIds.CopperNugget, 64));
        Assert.True(left.IsEmpty && crucible.Slots[Casting.ContentFirst].Count == 128, "128 Brocken in einem Feld des Tiegels");
        var cursor = ItemStack.Empty;
        crucible.Click(Casting.ContentFirst, ref cursor, right: false);
        Assert.True(cursor.Count == 64 && crucible.Slots[Casting.ContentFirst].Count == 64, "heraus kommt höchstens ein Stapel");
        int old = (int)Metal.Copper | 20 << 3 | 1150 << 11; // Tiegel aus einem alten Spielstand: 20 Einheiten waren ein Barren
        Assert.True(Casting.Unpack(old) == (Metal.Copper, 100, 1150), "alter Tiegel: ein Barren werden 100 Einheiten");
        Assert.True(ItemRegistry.Describe(molten).Contains("73 Einheiten") && ItemRegistry.Describe(molten).Contains("flüssig"), "Beschreibung des Tiegels");

        // Holz kommt nicht an Kupfer heran, Holzkohle schon; Zinn schmilzt schon im Holzfeuer
        Assert.True(Heat.FuelTemperature(BlockIds.Log) < Heat.MeltPoint(Metal.Copper) && Heat.FuelTemperature(ItemIds.Charcoal) > Heat.MeltPoint(Metal.Copper),
            "Kupfer braucht Holzkohle");
        Assert.True(Heat.FuelTemperature(ItemIds.Stick) > Heat.MeltPoint(Metal.Tin), "Zinn schmilzt im Holzfeuer");

        // Heiße Barren stapeln sich nicht mit kalten, abgekühlt wieder schon
        var hot = Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 1), 900);
        var cold = new ItemStack(Metals.Ingot(Metal.Copper), 1);
        Assert.True(hot.Data == 900 && !hot.SameKind(cold) && ItemRegistry.Describe(hot).Contains("glüht"), "heißer Barren glüht und stapelt sich nicht");
        for (int i = 0; i < 600; i++) Heat.Cool(ref hot, 1);
        Assert.True(hot.Data == 0 && hot.SameKind(cold), "nach zehn Minuten kalt und stapelbar");

        // Herstellen: Tiegel aus Ton geformt und gebrannt; der Schmelzofen ist ersetzt
        Assert.True(Workpieces.Making(ItemIds.RawCrucible).Any() && FireRules.Fired(ItemIds.RawCrucible) == ItemIds.Crucible, "Tiegel formen und brennen");
        Assert.True(!ItemCatalog.RecipesFor(BlockIds.Smelter).Any() && !ItemCatalog.Listed.Any(d => d.Id == BlockIds.Smelter), "kein Schmelzofen mehr");
        Assert.True(ItemCatalog.ProcessesFor(Metals.CastResult(MoldShape.Pickaxe, Metal.Copper)).Any(p => p.Station == ContainerKind.Casting && p.Verb == "schmelzen und gießen"),
            "die Liste erklärt das Gießen");
        Assert.True(ContainerRules.Accepts(ContainerKind.Campfire, ContainerRules.VesselSlot(ContainerKind.Campfire), ItemIds.Crucible)
                    && ContainerRules.Accepts(ContainerKind.Forge, Casting.ContentFirst, ItemIds.CopperNugget)
                    && !ContainerRules.Accepts(ContainerKind.Campfire, Casting.ContentFirst, ItemIds.IronOreChunk), "Felder für Tiegel und Inhalt");
    }

    /// <summary>
    /// Hochofen-Weg B, Teil 3: Roheisen schmilzt im Tiegel zu Gusseisen (100 Einheiten je Stück, nur allein), das man in Formen für Topf,
    /// Zahnrad und Rohr gießt; die Barrenform gibt wieder Roheisen. Das Zahnrad zählt in Rezepten wie das hölzerne, das Rohr gibt
    /// Wasserrohre. Der Frischherd nimmt Holzkohle oder Koks und Roheisen.
    /// </summary>
    [Test]
    public static void CastIronMoldsAndRules()
    {
        Assert.True(Casting.Units(new ItemStack(ItemIds.PigIron, 1), out var m) == 100 && m == Metal.CastIron, "eine Massel Roheisen: 100 Einheiten Gusseisen");
        var pig = Casting.Mix([new ItemStack(ItemIds.PigIron, 2)]);
        Assert.True(pig is { Ok: true, Metal: Metal.CastIron, Units: 200, MeltTemperature: 1200 }, $"zwei Roheisen: 200 Einheiten, flüssig ab 1200 °C ({pig})");
        Assert.True(!Casting.Mix([new ItemStack(ItemIds.PigIron, 1), new ItemStack(ItemIds.CopperNugget, 4)]).Ok, "nicht mit Kupfer mischen");
        Assert.True(Heat.FuelTemperature(ItemIds.Charcoal) > Heat.MeltPoint(Metal.CastIron) && Heat.FuelTemperature(ItemIds.Coal) >= Heat.MeltPoint(Metal.CastIron),
            "Holzkohle schmilzt Gusseisen");
        Assert.Equal("Gusseisen", Metals.Name(Metal.CastIron), "Name");
        Assert.True(Metals.CastResult(MoldShape.Ingot, Metal.CastIron) == ItemIds.PigIron && Metals.CastResult(MoldShape.Pot, Metal.CastIron) == Selfcraft.Core.Content.VariantIds.IronPot
                    && Metals.CastResult(MoldShape.Gear, Metal.CastIron) == ItemIds.CastIronGear && Metals.CastResult(MoldShape.Pipe, Metal.CastIron) == ItemIds.CastIronPipe,
            "Gusseisen zu Massel, Topf, Zahnrad und Rohr");
        Assert.True(Metals.CastResult(MoldShape.Pickaxe, Metal.CastIron) == 0 && Metals.CastResult(MoldShape.Gear, Metal.Copper) == 0
                    && Metals.CastResult(MoldShape.Pot, Metal.Bronze) == 0, "kein Werkzeug aus Gusseisen, keine Kupferzahnräder");
        foreach (var shape in Metals.CastIronShapes)
        {
            ushort raw = Metals.RawMold(shape), mold = Metals.Mold(shape);
            Assert.True(Workpieces.Making(raw).Any() && FireRules.Fired(raw) == mold && Metals.MoldOf(mold) == shape && Metals.IsRawMold(raw)
                        && !Metals.IsRawMold(mold) && Casting.CastUnits(shape) == 100, $"Form {Metals.ShapeName(shape)}: aus Ton formen, brennen, 100 Einheiten");
            Assert.True(ItemCatalog.ProcessesFor(Metals.CastResult(shape, Metal.CastIron)).Any(p => p.Station == ContainerKind.Casting && p.Input == ItemIds.PigIron),
                $"die Liste erklärt den Guss ({Metals.ShapeName(shape)})");
        }
        Assert.True(Metals.Mold(MoldShape.Anvil) == ItemIds.AnvilMold && FireRules.Fired(ItemIds.RawAnvilMold) == ItemIds.AnvilMold
                    && FireRules.Fired(Metals.RawMold(MoldShape.Ingot)) == Metals.Mold(MoldShape.Ingot), "alte Formen unverändert");

        // Rezepte: Gusseisenzahnrad wie ein Zahnrad, Gusseisenrohr zu Wasserrohren
        Assert.True(Recipes.Accepts(Recipes.AnyGear, ItemIds.CastIronGear) && Recipes.Accepts(Recipes.AnyGear, ItemIds.Gear)
                    && Recipes.Variants(Recipes.AnyGear).Contains(ItemIds.CastIronGear), "Gusseisenzahnrad zählt als Zahnrad");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.Sawmill && r.Inputs.Contains(Recipes.AnyGear)), "Sägewerk braucht ein Zahnrad (beliebig)");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.WaterPipe && r.Output.Count == 2 && r.Inputs.SequenceEqual([ItemIds.CastIronPipe])),
            "ein Gusseisenrohr gibt zwei Wasserrohre");
        var grid = new ItemStack[9];
        grid[4] = new ItemStack(ItemIds.CastIronPipe, 1);
        Assert.True(Recipes.Match(grid)?.Output.Id == BlockIds.WaterPipe, "im Raster");

        // Frischherd
        Assert.True(ContainerRules.Accepts(ContainerKind.Finery, ContainerRules.FuelSlot, ItemIds.Charcoal)
                    && ContainerRules.Accepts(ContainerKind.Finery, ContainerRules.FuelSlot, ItemIds.Coke)
                    && !ContainerRules.Accepts(ContainerKind.Finery, ContainerRules.FuelSlot, ItemIds.Firewood)
                    && ContainerRules.Accepts(ContainerKind.Finery, ContainerRules.InputSlot, ItemIds.PigIron)
                    && !ContainerRules.Accepts(ContainerKind.Finery, ContainerRules.InputSlot, ItemIds.IronOreChunk), "Frischherd: Holzkohle oder Koks und Roheisen");
        Assert.True(Mechanics.FineryProduct(1) == ItemIds.BlisterSteel && Mechanics.FineryProduct(0) == ItemIds.Bloom
                    && Mechanics.FinerySeconds(0) == 2 * Mechanics.FinerySeconds(1), "Stahl kürzer, Schmiedeeisen doppelt so lange");
        Assert.True(Heat.FuelTemperature(ItemIds.Charcoal) < Mechanics.FineryWorkTemperature
                    && Heat.FuelTemperature(ItemIds.Charcoal) + Mechanics.BlowerHeat > Mechanics.FineryWorkTemperature, "nur mit Wind heiß genug");
        Assert.True(ItemCatalog.Processes().Count(p => p.Station == ContainerKind.Finery && p.Input == ItemIds.PigIron) == 2, "beide Ziele im Nachschlagewerk");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.FineryForge), "Frischherd herstellbar");
        Assert.True(BlockRegistry.Get(BlockIds.FineryForgeLit).LightEmission > 0 && Flames.Of(BlockIds.FineryForgeLit).Count > 0, "brennend hell mit Flamme");
    }

    /// <summary>Roheisen am Feuer schmelzen und in die Zahnradform am Boden gießen: ein Gusseisenzahnrad.</summary>
    [Test]
    public static void PigIronCastsIntoGear()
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
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
            var spots = FreeSpots(a.World, feet).Take(2).ToList();
            var fire = spots[0];
            server.SetBlockForTest(fire, BlockIds.Campfire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle steht");
            Give(a, ItemIds.Crucible, 1);
            Give(a, ItemIds.PigIron, 1);
            Give(a, ItemIds.Charcoal, 6);
            Give(a, ItemIds.FireDrill, 1);
            Give(a, ItemIds.GearMold, 1);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.GearMold) == 1 && a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "alles bekommen");

            a.UseBlock(fire);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire, Pump, "Feuerstelle offen");
            foreach (var id in new[] { ItemIds.Charcoal, ItemIds.Crucible, ItemIds.PigIron })
            {
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Inventory.CountOf(id) == 0, Pump, $"{ItemRegistry.Get(id).Name} liegt in der Feuerstelle");
            }
            Assert.True(a.Container!.Slots[Casting.ContentFirst].Id == ItemIds.PigIron, "Roheisen im Tiegel");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(fire, false);
            a.Ignite(fire, true);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer brennt");
            Assert.Eventually(() => a.Container?.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] is { Id: ItemIds.CrucibleMolten } c && Heat.Of(c) > 1270, Pump,
                "Tiegel mit flüssigem Gusseisen", timeoutMs: 40000);
            Assert.True(Casting.Unpack(a.Container!.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)].Data) is { Metal: Metal.CastIron, Units: 100 }, "100 Einheiten Gusseisen");

            var moldSpot = spots[1];
            a.SelectSlot(SlotOf(ItemIds.GearMold));
            Pump();
            a.UseBlock(moldSpot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(moldSpot) == BlockIds.CastingMold, Pump, "Zahnradform steht am Boden");
            a.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
            Assert.Eventually(() => SlotOf(ItemIds.CrucibleMolten) >= 0, Pump, "heißer Tiegel im Inventar");
            a.SelectSlot(SlotOf(ItemIds.CrucibleMolten));
            Pump();
            a.UseBlock(moldSpot);
            Assert.Eventually(() => server.MoldAt(moldSpot) is { Metal: Metal.CastIron, Units: 100 } && a.Inventory.CountOf(ItemIds.Crucible) == 1, Pump, "gegossen");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            Assert.Eventually(() => server.MoldAt(moldSpot).Temperature < Casting.TakeOutBelow, Pump, "das Gusseisen ist abgekühlt", timeoutMs: 30000);
            a.UseBlock(moldSpot);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CastIronGear) == 1, Pump, "Gusseisenzahnrad aus der Form genommen");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>Aus der Kugelform fallen acht Bleikugeln, nicht eine.</summary>
    [Test]
    public static void LeadFillsTheBallMoldWithEightBalls()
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
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1));
            var spots = FreeSpots(a.World, feet).Take(2).ToList();
            var (fire, moldSpot) = (spots[0], spots[1]);
            server.SetBlockForTest(fire, BlockIds.Campfire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle steht");
            foreach (var (id, n) in new[] { (ItemIds.Crucible, 1), (ItemIds.LeadIngot, 1), (ItemIds.Charcoal, 6), (ItemIds.FireDrill, 1), (ItemIds.BallMold, 1) })
                Give(a, id, n);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.BallMold) == 1 && a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "alles bekommen");
            a.UseBlock(fire);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire, Pump, "Feuerstelle offen");
            foreach (var id in new[] { ItemIds.Charcoal, ItemIds.Crucible, ItemIds.LeadIngot })
            {
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Inventory.CountOf(id) == 0, Pump, $"{ItemRegistry.Get(id).Name} liegt in der Feuerstelle");
            }
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(fire, false);
            a.Ignite(fire, true);
            Assert.Eventually(() => a.Container?.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] is { Id: ItemIds.CrucibleMolten }, Pump,
                "Tiegel mit flüssigem Blei", timeoutMs: 40000);
            a.SelectSlot(SlotOf(ItemIds.BallMold));
            Pump();
            a.UseBlock(moldSpot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(moldSpot) == BlockIds.CastingMold, Pump, "Kugelform steht am Boden");
            a.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
            Assert.Eventually(() => SlotOf(ItemIds.CrucibleMolten) >= 0, Pump, "heißer Tiegel im Inventar");
            a.SelectSlot(SlotOf(ItemIds.CrucibleMolten));
            Pump();
            a.UseBlock(moldSpot);
            Assert.Eventually(() => server.MoldAt(moldSpot) is { Metal: Metal.Lead, Units: 100 }, Pump, "gegossen");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            Assert.Eventually(() => server.MoldAt(moldSpot).Temperature < Casting.TakeOutBelow, Pump, "das Blei ist abgekühlt", timeoutMs: 30000);
            a.UseBlock(moldSpot);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.LeadBall) == GunItems.BallsPerMold, Pump, "acht Kugeln aus der Form");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>Zwei Barrenformen in einem Block (Vintage Story): nacheinander gefüllt und geleert, beim Abbauen kommen beide zurück.</summary>
    [Test]
    public static void TwoIngotMoldsShareABlock()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1));
            var spot = FreeSpots(a.World, feet).First();
            ushort mold = Metals.Mold(MoldShape.Ingot), ingot = Casting.Result(MoldShape.Ingot, Metal.Copper);
            server.SetSlotForTest("Anna", 0, new ItemStack(mold, 2));
            server.SetSlotForTest("Anna", 1, Casting.Molten(Metal.Copper, 200, 1200));
            Assert.Eventually(() => a.Inventory[0].Count == 2 && a.Inventory[1].Id == ItemIds.CrucibleMolten, Pump, "Formen und Tiegel");

            a.SelectSlot(0);
            a.UseBlock(spot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.CastingMold, Pump, "die erste Form steht");
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory.CountOf(mold) == 0, Pump, "die zweite Form steht dabei");

            a.SelectSlot(1);
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory[1].Id == ItemIds.CrucibleMolten && Casting.Unpack(a.Inventory[1].Data).Units == 100, Pump, "erste Form voll");
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory[1].Id == ItemIds.Crucible, Pump, "zweite Form voll");

            a.SelectSlot(2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (a.Inventory.CountOf(ingot) < 2 && sw.Elapsed.TotalSeconds < 40)
            {
                a.UseBlock(spot);
                var wait = System.Diagnostics.Stopwatch.StartNew();
                while (wait.Elapsed.TotalSeconds < 0.5) { Pump(); Thread.Sleep(10); }
            }
            Assert.True(a.Inventory.CountOf(ingot) == 2, "zwei Barren: " + a.Inventory.CountOf(ingot));
            Assert.True(a.World.GetBlock(spot) == BlockIds.CastingMold, "die Formen bleiben stehen");

            a.RequestBreak(spot);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && server.LooseItemCount(mold) + a.Inventory.CountOf(mold) == 2, Pump, "beide Formen zurück");
            Assert.True(server.LooseItemCount(ItemIds.CrucibleMolten) == 0, "kein Tiegel fällt heraus");

            // Auch mit vollen Formen abgebaut: Der Inhalt der zweiten ist kein Tiegel
            server.ClearInventoryForTest("Anna");
            server.ClearLyingForTest();
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1));
            server.SetSlotForTest("Anna", 0, new ItemStack(mold, 2));
            server.SetSlotForTest("Anna", 1, Casting.Molten(Metal.Copper, 200, 1200));
            Assert.Eventually(() => a.Inventory[0].Count == 2 && a.Inventory[1].Id == ItemIds.CrucibleMolten, Pump, "Formen und Tiegel noch einmal");
            a.SelectSlot(0);
            a.UseBlock(spot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.CastingMold, Pump, "Form steht wieder");
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory.CountOf(mold) == 0, Pump, "zweite Form dabei");
            a.SelectSlot(1);
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory[1].Id == ItemIds.CrucibleMolten && Casting.Unpack(a.Inventory[1].Data).Units == 100, Pump, "erste voll");
            a.UseBlock(spot);
            Assert.Eventually(() => a.Inventory[1].Id == ItemIds.Crucible, Pump, "zweite voll");
            a.RequestBreak(spot);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.Air && server.LooseItemCount(mold) + a.Inventory.CountOf(mold) == 2, Pump, "beide Formen wieder zurück");
            Assert.True(server.LooseItemCount(ItemIds.CrucibleMolten) == 0 && a.Inventory.CountOf(ItemIds.CrucibleMolten) == 0, "flüssiges Metall geht verloren, ohne Tiegel");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void MeltPourTakeOutAndRemelt()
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
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
            var spots = FreeSpots(a.World, feet).Take(3).ToList();
            var fire = spots[0];
            server.SetBlockForTest(fire, BlockIds.Campfire);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.Campfire, Pump, "Feuerstelle steht");

            Give(a, ItemIds.Crucible, 1);
            Give(a, ItemIds.CopperNugget, 20);
            Give(a, ItemIds.Charcoal, 20); // zweimal schmelzen und dazwischen abkühlen
            Give(a, ItemIds.FireDrill, 1);
            Give(a, Metals.Mold(MoldShape.Pickaxe), 1);
            Give(a, Metals.Mold(MoldShape.Ingot), 1);
            Assert.Eventually(() => a.Inventory.CountOf(Metals.Mold(MoldShape.Ingot)) == 1 && a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "alles bekommen");

            // Holzkohle, Tiegel und Kupfer in die Feuerstelle, anzünden
            a.UseBlock(fire);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire && a.Container.Slots.Length == ContainerRules.FireSlots, Pump, "Feuerstelle offen, mit Tiegelplatz");
            foreach (var id in new[] { ItemIds.Charcoal, ItemIds.Crucible, ItemIds.CopperNugget })
            {
                a.ClickSlot(SlotArea.Inventory, SlotOf(id), 2);
                Assert.Eventually(() => a.Inventory.CountOf(id) == 0, Pump, $"{ItemRegistry.Get(id).Name} liegt in der Feuerstelle");
            }
            Assert.True(a.Container!.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)].Id == ItemIds.Crucible && a.Container.Slots[Casting.ContentFirst].Id == ItemIds.CopperNugget,
                "Tiegel und Kupfer an ihrem Platz");
            Assert.True(a.Container.Info.Contains("100 Einheiten Kupfer"), $"Anzeige nennt den Inhalt: {a.Container.Info}");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            a.Ignite(fire, false);
            a.Ignite(fire, true);
            Assert.Eventually(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, Pump, "Feuer brennt");

            // Das Feuer heizt auf, das Kupfer schmilzt; erst gut über 1084 °C herausnehmen
            Assert.Eventually(() => a.Container?.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] is { Id: ItemIds.CrucibleMolten } c && Heat.Of(c) > 1270, Pump,
                "Tiegel mit flüssigem Kupfer, heiß genug zum Gießen", timeoutMs: 40000);
            var molten = Casting.Unpack(a.Container!.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)].Data);
            Assert.True(molten.Metal == Metal.Copper && molten.Units == 100, "100 Einheiten Kupfer im Tiegel");
            Assert.True(a.Container.Slots.Skip(Casting.ContentFirst).All(s => s.IsEmpty), "Brocken sind geschmolzen");

            // Spitzhackenform auf den Boden stellen
            var moldSpot = spots[1];
            a.SelectSlot(SlotOf(Metals.Mold(MoldShape.Pickaxe)));
            Pump();
            a.UseBlock(moldSpot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(moldSpot) == BlockIds.CastingMold, Pump, "Form steht am Boden");

            // Tiegel nehmen und gießen
            a.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
            Assert.Eventually(() => SlotOf(ItemIds.CrucibleMolten) >= 0, Pump, "heißer Tiegel im Inventar");
            a.SelectSlot(SlotOf(ItemIds.CrucibleMolten));
            Pump();
            a.UseBlock(moldSpot);
            Assert.Eventually(() => server.MoldAt(moldSpot) is { Metal: Metal.Copper, Units: 100 } && a.Inventory.CountOf(ItemIds.Crucible) == 1, Pump,
                "gegossen, der Tiegel ist leer");
            Assert.Eventually(() => a.World.GetBlock(moldSpot) == BlockIds.CastingMoldHot, Pump, "die Form glüht");

            // Noch flüssig: nichts herausnehmen; erstarrt: der Kopf einer Kupferspitzhacke
            ushort pick = Metals.CastResult(MoldShape.Pickaxe, Metal.Copper);
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            Assert.Eventually(() => server.MoldAt(moldSpot).Temperature < Heat.MeltPoint(Metal.Copper), Pump, "das Kupfer erstarrt", timeoutMs: 20000);
            a.UseBlock(moldSpot); // fest, aber noch über 200 °C: bleibt in der Form
            Thread.Sleep(300);
            Pump();
            Assert.Equal(0, a.Inventory.CountOf(pick), "erst unter 200 °C aus der Form");
            Assert.Eventually(() => server.MoldAt(moldSpot).Temperature < Casting.TakeOutBelow, Pump, "das Kupfer ist abgekühlt", timeoutMs: 30000);
            a.UseBlock(moldSpot);
            Thread.Sleep(300);
            Pump();
            Assert.Eventually(() => a.Inventory.CountOf(pick) == 1, Pump, "Kopf der Kupferspitzhacke aus der Form genommen, ganz ohne Stock");
            Assert.True(server.MoldAt(moldSpot) is { Metal: null, Units: 0 }, "Form wieder leer");

            // Noch einmal schmelzen, daraus einen Barren gießen
            Give(a, ItemIds.CopperNugget, 20);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CopperNugget) == 20, Pump, "neue Brocken");
            a.UseBlock(fire);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Campfire, Pump, "Feuerstelle wieder offen");
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Crucible), 2);
            Pump();
            a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.CopperNugget), 2);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.CopperNugget) == 0 && a.Inventory.CountOf(ItemIds.Crucible) == 0, Pump, "Brocken und Tiegel in der Feuerstelle");
            Assert.Eventually(() => a.Container?.Slots[ContainerRules.VesselSlot(ContainerKind.Campfire)] is { Id: ItemIds.CrucibleMolten } c && Heat.Of(c) > 1250, Pump,
                "Brocken geschmolzen", timeoutMs: 40000);
            var ingotSpot = spots[2];
            a.SelectSlot(SlotOf(Metals.Mold(MoldShape.Ingot)));
            Pump();
            a.UseBlock(ingotSpot.Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(ingotSpot) == BlockIds.CastingMold, Pump, "Barrenform steht");
            a.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
            Assert.Eventually(() => SlotOf(ItemIds.CrucibleMolten) >= 0, Pump, "Tiegel wieder in der Hand");
            a.SelectSlot(SlotOf(ItemIds.CrucibleMolten));
            Pump();
            a.UseBlock(ingotSpot);
            Assert.Eventually(() => server.MoldAt(ingotSpot) is { Metal: Metal.Copper, Units: 100 } && a.Inventory.CountOf(ItemIds.Crucible) == 1, Pump,
                "100 Einheiten in die Barrenform, der Tiegel ist leer");
            a.SelectSlot(SlotOf(ItemIds.FireDrill));
            Pump();
            Assert.Eventually(() => server.MoldAt(ingotSpot).Temperature < Casting.TakeOutBelow, Pump, "der Barren ist abgekühlt", timeoutMs: 30000);
            a.UseBlock(ingotSpot);
            ushort ingot = Metals.Ingot(Metal.Copper);
            Assert.Eventually(() => a.Inventory.CountOf(ingot) == 1, Pump, "Kupferbarren aus der Form");
            int first = a.Inventory.Snapshot().First(s => s.Id == ingot).Data;
            Assert.True(first > 100 && first < Casting.TakeOutBelow, $"der Barren kommt noch heiß heraus ({first} °C)");
            Assert.Eventually(() => a.Inventory.Snapshot().First(s => s.Id == ingot).Data < first - 50, Pump, "und kühlt ab", timeoutMs: 10000);
        }
        finally { Cleanup(dir); }
    }

    // ---------------- Hilfen ----------------

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    /// <summary>Feuer zehnmal so schnell: schnell genug für den Test, langsam genug, um den Tiegel heiß zur Form zu tragen.</summary>
    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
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
                if (world.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
