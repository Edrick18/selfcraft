using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BagServerTests.Game;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Farbige Keramik (World/Clays.cs): Farben nach Ton und Brand, Glasuren, und alles, was ein Gefäß kann, in jeder Farbe.</summary>
public static class ClaysTests
{
    private static ItemStack S(ushort id, ClayHue hue, int count = 1, int data = 0, int extra = 0) => new ItemStack(id, count, data, extra) { Hue = (byte)hue };

    private static readonly ushort[] Bases = [BlockIds.Vessel, Decor.FlowerPot, Decor.FlowerBowl, BlockIds.OilLamp];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Kennungen ----------------

    [Test]
    public static void EveryStyleIsItsOwnBlockAndKnowsItsFamily()
    {
        Assert.True(Clays.First == 46512 && Clays.End == 46720, "vergebene Nummern");
        Assert.Equal(44, Clays.Kin(BlockIds.Vessel).Count(), "Vorratsgefäß: bisher, neun Farben, 34 Muster");
        Assert.Equal(20, Clays.Kin(Decor.FlowerPot).Count(), "Blumentopf: zehn Glasuren");
        Assert.Equal(21, Clays.Kin(Decor.FlowerBowl).Count(), "Blumenschale: elf Glasuren");
        Assert.Equal(10, Clays.Kin(BlockIds.OilLamp).Count(), "Öllampe: nur Farben");
        var names = new HashSet<string>();
        foreach (ushort basis in Bases)
            foreach (ushort id in Clays.Kin(basis))
            {
                var def = BlockRegistry.Get(id);
                var plain = BlockRegistry.Get(basis);
                Assert.True(names.Add(def.Name), $"{def.Name}: eigener Name");
                Assert.True(Clays.Base(id) == basis && Clays.In(basis, Clays.Of(id)) == id && def.Drop == id, $"{def.Name}: Familie und Abbau");
                Assert.True(def.Hardness == plain.Hardness && def.Solid == plain.Solid && def.LightEmission == plain.LightEmission, $"{def.Name}: Werte wie bisher");
                Assert.True(ItemRegistry.MaxStack(id) == ItemRegistry.MaxStack(basis) && ContainerRules.KindOf(id) == ContainerRules.KindOf(basis), $"{def.Name}: stapelt und fasst wie bisher");
                Assert.True(ItemCatalog.EntryOf(id) == basis && ItemCatalog.Family(basis).Contains(id) && CreativeItems.Offers(id) && ItemCatalog.Source(id).Length + ItemCatalog.ProcessesFor(id).Count() > 0 || basis == BlockIds.OilLamp, $"{def.Name}: im Nachschlagewerk");
                Assert.True(Bulk.InWay(id) == Bulk.InWay(basis) && Models.Item(id).Positions.Count == Models.Item(basis).Positions.Count, $"{def.Name}: dieselbe Form");
            }
        Assert.Equal(BlockIds.StoragePipe, Clays.Base(BlockIds.StoragePipe), "anderes bleibt");
    }

    [Test]
    public static void EveryColorLooksDifferent()
    {
        foreach (ushort basis in Bases)
        {
            var seen = new HashSet<string>();
            foreach (ushort id in Clays.Kin(basis)) Assert.True(seen.Add(string.Join(",", Models.Item(id).Layers.Distinct().Order())), $"{Name(id)}: eigenes Bild");
        }
        foreach (ushort id in new[] { ItemIds.Bowl, ItemIds.CookingPot, ItemIds.Crock, ItemIds.Crucible, Stowage.Jug, WaterCans.Empty, ItemIds.OilLampEmpty, ItemIds.BowlSoup, ItemIds.PotSoup, ItemIds.WoundSalve, Metals.FiredMold(Metals.RawMold(MoldShape.Ingot)) })
        {
            Assert.True(Clays.Carries(id), $"{Name(id)} trägt eine Farbe");
            var seen = new HashSet<string>();
            for (int hue = 0; hue < Clays.Hues; hue++)
            {
                var s = S(id, (ClayHue)hue);
                Assert.True(seen.Add(string.Join(",", Models.Item(s, null).Layers.Distinct().Order())), $"{Name(id)}: {(ClayHue)hue} sieht anders aus");
                Assert.True(HeldLook.Of(s).Hue == hue && ReferenceEquals(Models.Item(HeldLook.Of(s), null), Models.Item(s, null)), $"{Name(id)}: Mitspieler sehen dieselbe Farbe");
                Assert.True(hue == 0 || ItemRegistry.Describe(s).Contains(Clays.NameOf((ClayHue)hue)), $"{ItemRegistry.Describe(s)}: der Name nennt die Farbe");
            }
        }
        foreach (ushort id in new[] { ItemIds.Cup, ItemIds.Brick, ItemIds.FlintAxe, ItemIds.Bucket }) Assert.True(!Clays.Carries(id), $"{Name(id)}: keine Tonfarbe");
    }

    // ---------------- Formen und Brennen ----------------

    [Test]
    public static void ClayAndHatchesDecideTheColor()
    {
        var raw = new ItemStack(ItemIds.RawBowl, 3);
        var red = Clays.Formed(raw, WorkKind.RedClay);
        var fire = Clays.Formed(raw, WorkKind.FireClay);
        Assert.True(Clays.Formed(raw, WorkKind.Clay) == raw && red.Hue == (byte)ClayHue.Earth && fire.Hue == (byte)ClayHue.Fire, "der Ton steckt in der Rohware");
        Assert.Equal(S(ItemIds.Bowl, ClayHue.Plain, 3), Clays.Fired(raw), "Grube, blauer Ton: wie bisher");
        Assert.Equal(S(ItemIds.Bowl, ClayHue.Earth, 3), Clays.Fired(red), "Grube, roter Ton: erdorange");
        Assert.Equal(S(ItemIds.Bowl, ClayHue.Fire, 3), Clays.Fired(fire), "Grube, Feuerton: hell");
        ClayHue[] fromBlue = [ClayHue.Cream, ClayHue.Gray, ClayHue.Black, ClayHue.Black], fromRed = [ClayHue.Tan, ClayHue.Orange, ClayHue.Red, ClayHue.Brown]; // Vintage Story
        for (int open = 0; open < 4; open++)
        {
            Assert.Equal(S(ItemIds.Bowl, fromBlue[open], 3), Clays.Fired(raw, open), $"blauer Ton, {open} Klappen");
            Assert.Equal(S(ItemIds.Bowl, fromRed[open], 3), Clays.Fired(red, open), $"roter Ton, {open} Klappen");
            Assert.Equal(S(ItemIds.Bowl, ClayHue.Fire, 3), Clays.Fired(fire, open), $"Feuerton, {open} Klappen");
        }
        Assert.Equal(new ItemStack(Clays.In(BlockIds.Vessel, (int)ClayHue.Brown), 1), Clays.Fired(Clays.Formed(new ItemStack(ItemIds.RawVessel, 1), WorkKind.RedClay), 3), "Vorratsgefäß: eigene Kennung");
        Assert.Equal(new ItemStack(ItemIds.Brick, 4), Clays.Fired(new ItemStack(ItemIds.RawBrick, 4)), "Ziegel brennen wie bisher");
        Assert.True(Clays.Fired(new ItemStack(ItemIds.Bowl, 1)).IsEmpty && Clays.Fired(ItemStack.Empty).IsEmpty, "Gebranntes nicht noch einmal");
        // Vintage Story: alle Gefäße und Gussformen aus allen drei Tonen
        ushort[] ware = [.. Workpieces.For(WorkKind.Clay).Select(r => r.Output.Id).Where(Clays.Carries).Distinct()];
        Assert.True(ware.Length > 15 && ware.All(id => Workpieces.For(WorkKind.FireClay).Any(r => r.Output.Id == id)), "auch aus Feuerton");
        Assert.True(Workpieces.For(WorkKind.FireClay).First().Kind == WorkKind.FireClay && !Workpieces.For(WorkKind.FireClay).Any(r => r.Output.Id is ItemIds.RawCup), "Eigenes zuerst, keine Becher");
    }

    [Test]
    public static void ThePitKeepsTheClaysColor()
    {
        using var g = new Game(settings: new WorldSettings { DayLengthMinutes = 1 });
        var pits = new[] { g.Feet.Offset(3, -2, 0), g.Feet.Offset(3, -2, 3) };
        var blocks = new List<(BlockPos, ushort)>();
        foreach (var pit in pits)
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    for (int y = -1; y <= 0; y++) blocks.Add((pit.Offset(x, y, z), x == 0 && z == 0 && y == 0 ? BlockIds.PitKiln : BlockIds.Stone));
        foreach (var pit in pits) blocks.Add((pit.Offset(0, 1, 0), BlockIds.Air));
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => pits.All(p => g.Block(p) == BlockIds.PitKiln), "zwei Gruben");
        g.Server.PutInContainerForTest(pits[0], 0, S(ItemIds.RawVessel, ClayHue.Earth));
        g.Server.PutInContainerForTest(pits[1], 0, S(ItemIds.RawBowl, ClayHue.Fire));
        g.Server.PutInContainerForTest(pits[1], 1, new ItemStack(ItemIds.RawCookingPot, 1));
        foreach (var pit in pits)
        {
            g.Server.PutInContainerForTest(pit, ContainerRules.KilnFuelSlot, new ItemStack(ItemIds.Charcoal, 8));
            g.Server.PutInContainerForTest(pit, ContainerRules.KilnGrassSlot, new ItemStack(ItemIds.DryGrass, FireRules.KilnGrass));
            g.Server.PutInContainerForTest(pit, ContainerRules.KilnSticksSlot, new ItemStack(ItemIds.Stick, FireRules.KilnSticks));
            g.Server.IgniteForTest(pit);
            g.Wait(() => g.Block(pit) == BlockIds.PitKilnLit, "die Grube brennt");
            g.Server.SetProgressForTest(pit, 0.999);
        }
        ushort vessel = Clays.In(BlockIds.Vessel, (int)ClayHue.Earth);
        g.Wait(() => g.Block(pits[0]) == vessel, "das rote Vorratsgefäß steht als Block da", 30000);
        g.Wait(() => g.Server.ContainerSlotsForTest(pits[1]) is { } slots && slots.Contains(S(ItemIds.Bowl, ClayHue.Fire)) && slots.Contains(new ItemStack(ItemIds.CookingPot, 1)), "Feuerton bleibt hell, blauer Ton wie bisher", 30000);
    }

    // ---------------- Benutzen ----------------

    [Test]
    public static void VesselsKeepTheirColorWhateverYouDo()
    {
        var pot = S(ItemIds.CookingPot, ClayHue.Black);
        var full = Clays.Like(pot, Cooking.PackPot(MealKind.Soup, 6, 80000, 5));
        Assert.True(full.Hue == (byte)ClayHue.Black && Cooking.Servings(full) == 6, "gekocht");
        var bowl = S(ItemIds.Bowl, ClayHue.Cream);
        var (rest, portion) = Cooking.Draw(full, bowl, 0);
        Assert.True(rest.Hue == (byte)ClayHue.Black && Cooking.Servings(rest) == 5 && portion is { Id: ItemIds.BowlSoup, Hue: (byte)ClayHue.Cream, Extra: 5 }, "die Schüssel behält ihre Farbe, der Topf seine");
        var (left, crock) = Cooking.Draw(rest, S(ItemIds.Crock, ClayHue.Red), 0);
        Assert.True(crock.Hue == (byte)ClayHue.Red && Cooking.Servings(crock) == 4 && Cooking.Servings(left) == 1, "der Steintopf auch");
        Assert.Equal(pot, Cooking.Draw(left, bowl, 0).From, "leer ist es wieder der schwarze Topf");
        var sealing = Cooking.Seal(crock, 0);
        Assert.True(sealing.Hue == crock.Hue && Cooking.Unseal(sealing, 0).Hue == crock.Hue, "versiegelt und geöffnet");
        Assert.Equal(bowl, Cooking.EatFrom(portion, 5000).Bowl, "aufgegessen: die cremefarbene Schüssel");
        Assert.True(Farming.Spoiled(full) == pot && Farming.Spoiled(portion) == bowl, "verdorben bleibt das Gefäß");
        Assert.True(Clays.HueOf(WaterCans.Filled(S(WaterCans.Empty, ClayHue.Orange))) == ClayHue.Orange && WaterCans.Poured(WaterCans.Filled(S(WaterCans.Empty, ClayHue.Orange)), 9999) == S(WaterCans.Empty, ClayHue.Orange), "Gießkanne");
        // Raster: der Talg macht aus der leeren Öllampe eine volle in derselben Farbe
        ItemStack[] grid = [S(ItemIds.OilLampEmpty, ClayHue.Gray), new(ItemIds.Tallow, 1), default, default, default, default, default, default, default];
        Assert.Equal(new ItemStack(Clays.In(BlockIds.OilLamp, (int)ClayHue.Gray), 1), Clays.Crafted(Recipes.Match(grid)!.Output, grid), "graue Öllampe");
        Assert.True(Recipes.Accepts(BlockIds.OilLamp, Clays.In(BlockIds.OilLamp, 4)) && !Recipes.Accepts(BlockIds.Vessel, Clays.In(BlockIds.OilLamp, 4)), "jede Öllampe taugt als Zutat");
        Assert.True(!pot.SameKind(new ItemStack(ItemIds.CookingPot, 1)) && pot.SameKind(S(ItemIds.CookingPot, ClayHue.Black)), "nur gleiche Farben stapeln sich");
    }

    [Test]
    public static void CookedAndServedInColorAndSeenByOthers()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos chest, ground, lampAt;
            var bowl = S(ItemIds.Bowl, ClayHue.Cream);
            ushort vessel = Clays.Glazed(BlockIds.Vessel).First(), lamp = Clays.In(BlockIds.OilLamp, (int)ClayHue.Red);
            using (var g = new Game(dir))
            {
                var fire = g.Feet.Offset(2, 0, 0);
                chest = g.Feet.Offset(0, 0, -2);
                ground = g.Feet.Offset(0, 0, 2);
                lampAt = g.Feet.Offset(-2, 0, 0);
                g.Server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.CampfireLit), (lampAt.Offset(-1, 0, 0), BlockIds.Stone));
                g.Wait(() => g.Block(fire) == BlockIds.CampfireLit, "Feuer");
                g.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 8));
                g.Server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot, ClayHue.Black));
                g.Server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Cabbage, 2));
                g.Server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.RawMeat, 2));
                g.Server.PutInContainerForTest(fire, Casting.ContentFirst + 2, Barrels.Bucket(ItemIds.WaterLiquid, 4));
                g.Server.LightForTest(fire);
                g.Wait(() => g.Server.ContainerSlotsForTest(fire)![ContainerRules.OutputSlot] is { Id: ItemIds.PotSoup, Hue: (byte)ClayHue.Black }, "Suppe im schwarzen Topf", 90000);
                g.Fresh();
                g.Set(0, bowl);
                g.A.SelectSlot(0);
                g.A.UseBlock(fire);
                g.Wait(() => g.A.Inventory.Snapshot().Any(s => s is { Id: ItemIds.BowlSoup, Hue: (byte)ClayHue.Cream }), "geschöpft in die cremefarbene Schüssel");

                // Der Zweite sieht die Farbe in der Hand
                g.B = g.Join("Bert");
                g.A.SelectSlot(System.Array.FindIndex(g.A.Inventory.Snapshot(), s => s.Id == ItemIds.BowlSoup));
                g.Wait(() => g.B.HeldOf(g.A.PlayerId) is { Id: ItemIds.BowlSoup, Hue: (byte)ClayHue.Cream }, "Bert sieht die Farbe");

                // Bemaltes Gefäß aufstellen und füllen
                g.Fresh();
                g.Set(0, new ItemStack(vessel, 1));
                g.A.SelectSlot(0);
                g.A.RequestPlace(chest, 2);
                g.Wait(() => g.Block(chest) == vessel && g.B.World.GetBlock(chest) == vessel, "das bemalte Gefäß steht, auch bei Bert");
                g.Server.PutInContainerForTest(chest, 0, bowl.WithCount(3));

                // Farbiges abstellen und wieder nehmen
                g.Set(0, bowl);
                g.A.UseBlock(ground.Offset(0, -1, 0), sneak: true);
                g.Wait(() => g.Server.ContainerSlotsForTest(ground) is { } slots && slots.Contains(bowl), "abgestellt");
                g.Wait(() => g.B.Displays.TryGetValue(ground, out var shown) && shown.Any(s => s is { Id: ItemIds.Bowl, Hue: (byte)ClayHue.Cream }), "Bert sieht sie stehen");

                // Die Öllampe hängt sich in ihrer Farbe an die Wand
                g.Set(0, new ItemStack(lamp, 1));
                g.A.RequestPlace(lampAt, 0);
                g.Wait(() => Lamps.IsOilMounted(g.Block(lampAt)) && Clays.Of(g.Block(lampAt)) == (int)ClayHue.Red, "rote Öllampe an der Wand");
                g.B.Dispose();
                g.B = null;
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.Block(chest) == vessel && g.Server.ContainerSlotsForTest(chest) is { } slots && slots[0] == bowl.WithCount(3), "Gefäß und Inhalt nach dem Neustart");
                g.Wait(() => g.Server.ContainerSlotsForTest(ground) is { } slots && slots.Contains(bowl), "die Schüssel am Boden auch");
                g.Fresh();
                g.A.RequestBreak(lampAt);
                g.Wait(() => g.A.Inventory.CountOf(lamp) + g.Server.LooseItemCount(lamp) == 1, "abgebaut: dieselbe Lampe");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void GlazedPotsTakePlantsAndSwallowThem()
    {
        using var rig = new Rig();
        ushort pot = Clays.Glazed(Decor.FlowerPot).Last(), bowl = Clays.In(Decor.FlowerBowl, (int)ClayHue.Gray), poppy = BlockIds.Flower0;
        rig.Build((rig.At(1, -1), BlockIds.Dirt), (rig.At(2, -1), BlockIds.Dirt), (rig.At(1), bowl), (rig.At(2), BlockIds.Fern));
        rig.Hold(poppy, 3);
        for (int i = 1; i <= 3; i++)
        {
            rig.Client.UseBlock(rig.At(1));
            int left = 3 - i;
            Assert.Eventually(() => rig.Client.Inventory.CountOf(poppy) == left, rig.Pump, $"{i}. Mohn in der grauen Schale");
        }
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(rig.At(1), out var shown) && shown.Count(s => s.Id == poppy) == 3, rig.Pump, "alle drei sind zu sehen");
        rig.Hold(pot, 1);
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == pot, rig.Pump, "der glasierte Topf steht an der Stelle des Farns");
        Assert.Equal(BlockIds.Fern, rig.Server.ContainerSlotsForTest(rig.At(2))[0].Id, "der Farn steckt darin");
        Assert.True(Models.Shown(pot, [new ItemStack(BlockIds.Fern, 1)]).Count == Models.Shown(Decor.FlowerPot, [new ItemStack(BlockIds.Fern, 1)]).Count, "und ist zu sehen wie im alten Topf");
    }

    // ---------------- Woher Glasiertes kommt ----------------

    [Test]
    public static void GlazedWareComesFromTradersAndRuins()
    {
        var sold = TraderLists.All.SelectMany(t => t.Selling).Select(o => o.Item).ToHashSet();
        ushort[] glazed = [.. Clays.Glazed(BlockIds.Vessel), .. Clays.Glazed(Decor.FlowerPot), .. Clays.Glazed(Decor.FlowerBowl)];
        Assert.Equal(55, glazed.Length, "34 Muster, 10 und 11 Glasuren");
        Assert.True(glazed.Count(sold.Contains) >= 40, $"beim Händler: {glazed.Count(sold.Contains)}");
        Assert.True(Clays.Glazed(Decor.FlowerPot).All(sold.Contains), "jeder glasierte Blumentopf ist zu kaufen");
        foreach (ushort id in glazed)
        {
            Assert.True(!Recipes.All.Any(r => r.Output.Id == id) && !ItemCatalog.ProcessesFor(id).Any(), $"{Name(id)}: nicht herzustellen");
            Assert.True(ItemCatalog.Source(id).Contains("Ruinen"), $"{Name(id)}: die Herkunft steht dabei");
        }
        foreach (ushort basis in new[] { BlockIds.Vessel, Decor.FlowerPot, Decor.FlowerBowl })
        {
            var found = Enumerable.Range(0, 5000).Select(i => Clays.Found(basis, i / 5000.0)).ToList();
            Assert.True(Clays.Kin(basis).All(found.Contains), $"{Name(basis)}: jede Sorte steht irgendwo in Ruinen");
            Assert.True(found.Count(id => id == basis) is > 1500 and < 2500, "oft genug die gewöhnliche");
        }
        Assert.Equal(BlockIds.Chest, Clays.Found(BlockIds.Chest, 0.9), "anderes bleibt");
        Assert.True(Clays.Glazed(Decor.FlowerPot).All(id => LootTablesHave(id)), "glasierte Töpfe liegen in reichen Truhen");
        static bool LootTablesHave(ushort id) => Enum.GetValues<Epoch>().Any(e => Loot.Table(e, rich: true).Any(f => f.Item == id));
    }
}
