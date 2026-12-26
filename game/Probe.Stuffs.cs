using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Stoffe aus der Natur, jeder mit Maus und Tasten gewonnen und benutzt: Lianen schneiden und Seil drehen, Harz absammeln, Pech kochen, Rohrkolben
/// zweimal schneiden und die Wurzel garen, Pilze pflücken und essen, Kompost im Fass reifen lassen und ausbringen, Leinöl pressen und Lampen füllen. Danach
/// alle am Boden, in der Hand, im Fach und im Lexikon.
/// </summary>
public partial class Probe
{
    private async Task StuffsLook(GameSession s)
    {
        var server = s.Server!;
        string only = OS.GetEnvironment("STOFFE_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        server.KeepBagsForTest = false;
        var feet = await CleanGround(s);
        if (Part("seil")) await StuffRope(s, feet);
        if (Part("harz")) await StuffResin(s, feet);
        if (Part("pech")) await StuffPitch(s, feet);
        if (Part("wurzel")) await StuffRoot(s, feet);
        if (Part("pilze")) await StuffShrooms(s, feet);
        if (Part("oel")) await StuffOil(s, feet);
        if (Part("dinge")) await StuffThings(s, feet);
        if (Part("kompost")) await StuffCompost(s, feet); // zuletzt: Danach sind zwanzig Tage vergangen, und das Wetter ist ein anderes
        if (Part("lexikon")) await StuffPages(s);
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    private static int CarriedCount(GameSession s, ushort id) => s.Client.Inventory.CountOf(id);

    /// <summary>Linke Taste halten, bis <paramref name="done"/> gilt.</summary>
    private async Task HoldLeft(Func<bool> done, double seconds, string what)
    {
        LeftButton(true);
        try { await Until(done, seconds, what); }
        finally { LeftButton(false); }
        await Seconds(0.3);
    }

    /// <summary>Einmal rechts klicken, ohne Umschalt-Taste, und warten.</summary>
    private async Task UseOnce(Func<bool> done, double seconds, string what)
    {
        await RightClickOnce(sneak: false);
        await Until(done, seconds, what);
    }

    // ---------------- Seil ----------------

    private async Task StuffRope(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos Vine(int y) => feet.Offset(-6, y, -4);
        server.SetBlocks([(Vine(5), BlockIds.Log), .. Enumerable.Range(1, 4).Select(y => (Vine(y), BlockIds.Vine))]);
        await Until(() => s.Client.World.GetBlock(Vine(1)) == BlockIds.Vine, 5, "die Lianen hängen");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, -6, 0, -1.6), Spot(feet, -6, 3.5, -4));
        await Seconds(1);
        Shot("stoffe_01_lianen");
        await HoldLeft(() => s.Client.World.GetBlock(Vine(3)) == BlockIds.Air, 6, "Liane geschnitten");
        await Until(() => s.Client.World.GetBlock(Vine(1)) == BlockIds.Air, 3, "der Rest fällt mit");
        LookFrom(s, Spot(feet, -6, 0, -3.4), Spot(feet, -6, 0.4, -6));
        await Until(() => CarriedCount(s, ItemIds.VineStrand) == 3, 6, "drei Stränge aufgesammelt");

        s.SetInventoryOpen(true);
        await Seconds(0.4);
        s.Client.FillRecipe(3751);
        await Until(() => s.Client.GridRecipe?.Id == 3751, 3, "die Stränge liegen im Raster");
        await Seconds(0.4);
        Shot("stoffe_02_seil_raster");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => CarriedCount(s, ItemIds.Rope) == 1, 3, "ein Seil");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        Note("Seil aus drei Lianensträngen");
    }

    // ---------------- Harz ----------------

    private async Task StuffResin(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var b = new List<(BlockPos, ushort)>();
        BlockPos fresh = feet.Offset(-2, 1, -5), picked = feet.Offset(1, 1, -5);
        foreach (var foot in new[] { fresh.Offset(0, -1, 0), picked.Offset(0, -1, 0) })
        {
            b.Add((foot.Offset(0, -1, 0), Soil.Dirt(2)));
            for (int y = 0; y < 7; y++) b.Add((foot.Offset(0, y, 0), BlockIds.PineLog));
            for (int y = 4; y <= 7; y++)
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                if ((x, z) != (0, 0) && (y < 6 || x == 0 || z == 0)) b.Add((foot.Offset(x, y, z), BlockIds.PineLeaves));
        }
        b.Add((fresh, BlockIds.ResinLog));
        b.Add((picked, BlockIds.ResinLogPicked));
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(picked) == BlockIds.ResinLogPicked, 5, "die Kiefern stehen");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, -0.5, 0, 0.4), Spot(feet, -0.5, 1.7, -5));
        await Seconds(1.2);
        Shot("stoffe_03_kiefern");

        // Das Harz sitzt je nach Stelle auf den Seiten nach Osten und Westen oder nach Norden und Süden: von dort ansehen, wo es ist
        async Task Face(BlockPos log, string name)
        {
            bool south = WildStuffs.ResinCover(BlockIds.ResinLog, 4, log.X, log.Y, log.Z) > 0;
            var at = log.Center;
            var from = at + (south ? new Vec3d(0.5, -1.5, 1.9) : new Vec3d(1.9, -1.5, 0.5));
            LookFrom(s, new Vec3d(from.X, feet.Y, from.Z), at);
            await Seconds(0.8);
            string seen = s.Hud.LookAtText;
            Shot(name);
            Note($"Blickziel {name}: {seen}");
        }
        await Face(picked, "stoffe_04_harz_wunde");
        await Face(fresh, "stoffe_05_harz_frisch");
        await UseOnce(() => s.Client.World.GetBlock(fresh) == BlockIds.ResinLogPicked && CarriedCount(s, ItemIds.Resin) == 1, 4, "Harz abgesammelt");
        await Seconds(0.6);
        Shot("stoffe_06_harz_abgesammelt");
        server.SetBlockTimerForTest(fresh, 0);
        await Until(() => s.Client.World.GetBlock(fresh) == BlockIds.ResinLog, 6, "neues Harz");
        server.SetBlocks([.. b.Select(p => (p.Item1, p.Item1.Y < feet.Y ? BlockIds.Planks : BlockIds.Air))]);
        await Seconds(0.4);
    }

    // ---------------- Pech ----------------

    private async Task StuffPitch(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var fire = feet.Offset(0, 0, -4);
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Granite), (fire, BlockIds.Campfire));
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.Campfire, 4, "Feuerstelle");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Resin, 4));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.Charcoal, 4));
        server.LightForTest(fire);
        LookFrom(s, Spot(feet, 0.6, 0, -2), Spot(feet, 0, 0.5, -4));
        await Seconds(1.2);
        Shot("stoffe_07_pech_kocht");
        await RightClickOnce(sneak: false);
        await Until(() => s.InventoryScreen.IsOpen || s.WorkScreen.IsOpen, 3, "das Fenster der Feuerstelle");
        await Seconds(0.6);
        Shot("stoffe_08_pech_fenster");
        var end = DateTime.UtcNow.AddSeconds(20);
        while (server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] != new ItemStack(ItemIds.Pitch, 4))
        {
            if (DateTime.UtcNow > end) throw new Exception("aus Harz und Holzkohle wird kein Pech");
            server.SetFireTemperatureForTest(fire, 300);
            server.SetProgressForTest(fire, 0.9999);
            await Seconds(0.1);
        }
        await Seconds(0.6);
        Shot("stoffe_09_pech_fertig");
        await Tap(Key.Escape);
        await Until(() => !s.InventoryScreen.IsOpen && !s.WorkScreen.IsOpen, 3, "Fenster zu");
        server.SetBlocks((fire, BlockIds.Air), (fire.Offset(0, -1, 0), BlockIds.Planks));
        await Seconds(0.4);
        Note("4 Harz und 4 Holzkohle geben 4 Pech");
    }

    // ---------------- Rohrkolbenwurzel ----------------

    private async Task StuffRoot(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var b = new List<(BlockPos, ushort)>();
        for (int x = -5; x <= 5; x++)
        for (int z = -14; z <= -10; z++)
        {
            b.Add((feet.Offset(x, -2, z), Soil.Dirt(2)));
            b.Add((feet.Offset(x, -1, z), z > -11 ? Soil.Grass(2) : BlockIds.Water));
        }
        BlockPos shore = feet.Offset(0, 0, -10);
        foreach (int x in new[] { -4, -3, -1, 0, 2, 3 }) b.Add((feet.Offset(x, 0, -10), BlockIds.Cattail));
        foreach (int x in new[] { -4, -2, -1, 1, 3 }) b.Add((feet.Offset(x, -1, -11), BlockIds.CattailInWater));
        b.Add((feet.Offset(1, 0, -10), BlockIds.CattailCut));
        b.Add((feet.Offset(2, -1, -11), BlockIds.CattailCutInWater));
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(shore) == BlockIds.Cattail, 5, "Rohrkolben am Ufer");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, 1.2, 0, -6.4), Spot(feet, 0.4, 0.3, -10.4));
        await Seconds(1.2);
        Shot("stoffe_10_rohrkolben");
        LookFrom(s, Spot(feet, 0, 0, -8), Spot(feet, 0, 0.4, -10));
        await Seconds(0.4);
        await HoldLeft(() => s.Client.World.GetBlock(shore) == BlockIds.CattailCut, 5, "erster Schnitt");
        await Seconds(0.4);
        Shot("stoffe_11_stoppeln");
        Note("Blickziel Stoppeln: " + s.Hud.LookAtText);
        LookFrom(s, Spot(feet, 0, 0, -8), Spot(feet, 0, 0.12, -10));
        await Seconds(0.3);
        await HoldLeft(() => s.Client.World.GetBlock(shore) == BlockIds.Air, 5, "zweiter Schnitt");
        LookFrom(s, Spot(feet, 0, 0, -9.6), Spot(feet, 0, 0.2, -12));
        await Until(() => CarriedCount(s, ItemIds.CattailRoot) == 1 && CarriedCount(s, ItemIds.ReedStalk) >= 1, 6, "Halm und Wurzel aufgesammelt");

        // garen und essen
        var fire = feet.Offset(0, 0, -4);
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Granite), (fire, BlockIds.Campfire));
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.Campfire, 4, "Feuerstelle");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CattailRoot, 2));
        server.LightForTest(fire);
        LookFrom(s, Spot(feet, 0.6, 0, -2.2), Spot(feet, 0, 0.3, -4));
        await Seconds(1);
        Shot("stoffe_12_wurzel_gart");
        await Until(() => server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] is { Id: ItemIds.CookedCattailRoot, Count: 2 }, 180, "die Wurzeln sind gar");
        await Seconds(0.5);
        Shot("stoffe_13_wurzel_gar");
        server.SetBlocks((fire, BlockIds.Air), (fire.Offset(0, -1, 0), BlockIds.Planks));
        await EatOne(s, new ItemStack(ItemIds.CookedCattailRoot, 1), 60);
    }

    /// <summary>Hungrig machen, eins davon mit gehaltener rechter Taste essen; es muss mindestens so viel Sättigung bringen.</summary>
    private async Task EatOne(GameSession s, ItemStack food, float atLeast)
    {
        string name = ItemRegistry.Get(food.Id).Name;
        s.Client.SendChat("/satt 400");
        await Until(() => s.Client.Stats is { Satiety: > 300 and < 450 }, 4, "hungrig");
        s.Server!.ClearInventoryForTest("Probe");
        await Holding(s, food);
        s.Player.Body.Pitch = 0.6;
        await Seconds(0.3);
        float before = s.Client.Stats?.Satiety ?? 0;
        RightButton(true);
        try { await Until(() => s.Client.Inventory[0].IsEmpty, 6, $"{name} gegessen"); }
        finally { RightButton(false); }
        await Seconds(0.4);
        float after = s.Client.Stats?.Satiety ?? 0;
        Note($"{name}: Sättigung {before:0} → {after:0}");
        if (after < before + atLeast) Fail($"{name} macht kaum satt");
    }

    // ---------------- Pilze ----------------

    private async Task StuffShrooms(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos good = feet.Offset(-1, 0, 3), bad = feet.Offset(1, 0, 3);
        server.SetBlocks((good, StuffItems.Porcino), (bad, StuffItems.FlyAgaric), (feet.Offset(-2, 0, 4), StuffItems.Porcino), (feet.Offset(2, 0, 4), StuffItems.FlyAgaric));
        await Until(() => s.Client.World.GetBlock(bad) == StuffItems.FlyAgaric, 4, "Pilze stehen");
        s.Client.SendChat("/heilen");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, 0, 0, 0.9), Spot(feet, 0, 0.1, 3.2));
        await Seconds(0.8);
        Shot("stoffe_14_pilze");
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 1, 0.75, 1.75)), s.Renderer.ToLocal(Spot(feet, 1, 0.22, 3))), "stoffe_14_pilze_nah_1", 50, 0.4);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, -1, 0.75, 1.75)), s.Renderer.ToLocal(Spot(feet, -1, 0.22, 3))), "stoffe_14_pilze_nah_2", 50, 0.4);
        foreach (var (at, x, id) in new[] { (good, -1.0, StuffItems.Porcino), (bad, 1.0, StuffItems.FlyAgaric) })
        {
            LookFrom(s, Spot(feet, x, 0, 1.4), Spot(feet, x, 0.15, 3));
            await Seconds(0.4);
            Note("Blickziel: " + s.Hud.LookAtText);
            await HoldLeft(() => s.Client.World.GetBlock(at) == BlockIds.Air, 5, "gepflückt");
            LookFrom(s, Spot(feet, x, 0, 2.7), Spot(feet, x, 0.2, 5));
            await Until(() => CarriedCount(s, id) == 1, 5, $"{ItemRegistry.Get(id).Name} aufgesammelt");
        }

        // Was Pilze kosten: dieselbe Wiese leer, voller gekreuzter Bilder (Blumen, so waren auch die Pilze gezeichnet) und voller Pilzkörper, einer auf jedem Block
        var many = new List<BlockPos>();
        for (int x = -14; x <= 14; x++)
        for (int z = 2; z <= 8; z++) many.Add(feet.Offset(x, 0, z));
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0.4, 5));
        await Seconds(1);
        var viewport = GetViewport().GetViewportRid();
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        Engine.MaxFps = 0;
        var kinds = new (string Name, Func<int, ushort> Block)[]
        {
            ("leer", _ => BlockIds.Air), ("Blumen", _ => BlockIds.Flower0), ("Pilze", i => i % 3 == 0 ? StuffItems.FlyAgaric : StuffItems.Porcino),
        };
        var loads = kinds.Select(_ => new List<Load>()).ToArray();
        try
        {
            for (int round = 0; round < 3; round++) // abwechselnd, damit ein langsamer Rechner alle gleich trifft
                for (int k = 0; k < kinds.Length; k++)
                {
                    server.SetBlocks([.. many.Select((p, i) => (p, kinds[k].Block(i)))]);
                    await Until(() => s.Client.World.GetBlock(many[^1]) == kinds[k].Block(many.Count - 1), 5, "die Wiese: " + kinds[k].Name);
                    await Seconds(1);
                    if (round == 0 && k == 2) Shot("stoffe_14_pilze_viele");
                    loads[k].Add(await Weigh(s, [], 3));
                }
        }
        finally
        {
            Engine.MaxFps = limit;
            DisplayServer.WindowSetVsyncMode(sync);
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        static double Middle(List<Load> all, Func<Load, double> of) => all.Select(of).Order().ElementAt(all.Count / 2);
        for (int k = 0; k < kinds.Length; k++)
            Note($"Wiese, {many.Count} Blöcke {kinds[k].Name}: {Middle(loads[k], l => l.Mean):0.00} ms je Bild (Runden {string.Join(" / ", loads[k].Select(l => l.Mean.ToString("0.00")))}), "
                + $"langsamstes Prozent {Middle(loads[k], l => l.Slow):0.00} ms, CPU {Middle(loads[k], l => l.Cpu):0.00} ms, GPU {Middle(loads[k], l => l.Gpu):0.00} ms");
        server.SetBlocks([.. many.Select(p => (p, BlockIds.Air))]);
        await Seconds(0.5);

        // Welche Art was tut, ist in jeder Welt anders: eine harmlose und die mit der Wirkung des Fliegenpilzes der Vorlage
        ushort With(float harm, float high) => Mushrooms.All.First(m => server.ShroomsForTest.Effect(m) == new ShroomEffect(harm, high)).Id;
        await EatOne(s, new ItemStack(With(0, 0), 1), 50);
        if (s.Client.Stats is { Drunk: > 0.02f }) Fail("der harmlose Pilz steigt zu Kopf");
        float life = s.Client.Stats?.Health ?? 0;
        await EatOne(s, new ItemStack(With(6.5f, 0.4f), 1), 50);
        await Seconds(5);
        Shot("stoffe_15_giftpilz_wirkt");
        await Seconds(7);
        float left = s.Client.Stats?.Health ?? 0;
        Note($"Giftpilz: Leben {life:0.0} → {left:0.0}, Rausch {s.Client.Stats?.Drunk:0.00}");
        if (life - left is < 5 or > 7.5f || s.Client.Stats is not { Drunk: > 0.2f }) Fail("der Giftpilz wirkt nicht wie beschrieben");
        s.Client.SendChat("/heilen");
        await Seconds(0.4);
    }

    // ---------------- Kompost ----------------

    private async Task StuffCompost(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos barrel = feet.Offset(-3, 0, -4), field = feet.Offset(-1, -1, -4);
        server.SetBlocks((barrel, BlockIds.Barrel), (field, Soil.Farmland(Soil.DefaultTier)));
        await Until(() => s.Client.World.GetBlock(barrel) == BlockIds.Barrel, 4, "Fass steht");
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        server.PutInContainerForTest(barrel, Barrels.InputSlot, new ItemStack(ItemIds.Rot, 64));
        LookFrom(s, Spot(feet, -2.6, 0, -2), Spot(feet, -3, 0.6, -4));
        await Seconds(1);
        await RightClickOnce(sneak: false);
        await Until(() => s.InventoryScreen.IsOpen || s.WorkScreen.IsOpen, 3, "das Fass ist offen");
        await Seconds(0.6);
        Shot("stoffe_16_fass_verdorbenes");
        server.PassDaysForTest(StuffItems.CompostHours / 24 - 1);
        await Seconds(1);
        if (!server.BarrelForTest(barrel)!.Value.Output.IsEmpty) Fail("der Kompost ist nach 19 Tagen schon fertig");
        server.PassDaysForTest(1.05);
        await Until(() => server.BarrelForTest(barrel)!.Value is { Input.IsEmpty: true, Output: { Id: ItemIds.Compost, Count: 16 } }, 5, "nach 20 Tagen 16 Kompost");
        await Seconds(0.5);
        Shot("stoffe_17_fass_kompost");
        await Tap(Key.Escape);
        await Until(() => !s.InventoryScreen.IsOpen && !s.WorkScreen.IsOpen, 3, "Fenster zu");
        s.Client.SendChat("/zeit 10");

        await Holding(s, new ItemStack(ItemIds.Compost, 2));
        LookFrom(s, Spot(feet, -1, 0, -2.4), Spot(feet, -1, 0, -4));
        await Seconds(0.4);
        await UseOnce(() => s.Client.Inventory[0].Count == 1, 3, "der Acker nimmt den Kompost");
        await Seconds(0.5);
        Shot("stoffe_18_acker_geduengt");
        var soil = server.SoilDetailsAt(field)?.Pending;
        Note($"Acker: {soil}");
        if (soil is not { N: > 35 }) Fail("im Acker fehlt der Stickstoff");
        server.SetBlocks((barrel, BlockIds.Air), (field, BlockIds.Planks));
    }

    // ---------------- Leinöl ----------------

    private async Task StuffOil(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos press = feet.Offset(3, 0, -4), barrel = feet.Offset(5, 0, -4), lampSpot = feet.Offset(1, 0, -4);
        server.SetBlocks((press, BlockIds.FruitPress), (barrel, BlockIds.Barrel));
        await Until(() => s.Client.World.GetBlock(barrel) == BlockIds.Barrel, 4, "Presse und Fass");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.FlaxGrain, 40));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Bucket, 1));
        await Until(() => s.Client.Inventory[1].Id == ItemIds.Bucket, 3, "Eimer im Gepäck");
        (ItemStack Fruit, ItemStack Bucket, double Progress) Press() => server.PressForTest(press)!.Value;
        LookFrom(s, Spot(feet, 3, 0, -2), Spot(feet, 3, 0.6, -4));
        s.Client.SelectSlot(0);
        await Seconds(0.6);
        await UseOnce(() => Press().Fruit is { Id: ItemIds.FlaxGrain, Count: 40 }, 3, "Leinsamen im Korb");
        await Seconds(0.6);
        Shot("stoffe_19_presse_leinsamen");
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        await UseOnce(() => Press().Bucket.Id == ItemIds.Bucket, 3, "Eimer darunter");
        s.Client.SelectSlot(8);
        await Seconds(0.4);
        RightButton(true);
        try { await Until(() => Press() is { Bucket: { Id: ItemIds.BucketLinseedOil, Data: 2 }, Fruit.Count: 10 }, 15, "zwei Liter Leinöl gepresst"); }
        finally { RightButton(false); }
        await Seconds(0.8);
        LookFrom(s, Spot(feet, 3.9, 0, -2.4), Spot(feet, 3, 0.3, -4));
        await Seconds(0.6);
        Shot("stoffe_20_presse_leinoel");
        Note("Blickziel: " + s.Hud.LookAtText);

        // eine Lampe an der Presse, den Rest ins Fass, dort die zweite
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.OilLampEmpty, 2));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.OilLampEmpty, 3, "leere Lampen");
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, 3, 0, -2), Spot(feet, 3, 0.6, -4));
        await Seconds(0.5);
        await UseOnce(() => CarriedCount(s, BlockIds.OilLamp) == 1 && Press().Bucket is { Data: 1 }, 3, "die erste Lampe ist voll");
        s.Client.SelectSlot(8);
        await Seconds(0.3);
        await UseOnce(() => CarriedCount(s, ItemIds.BucketLinseedOil) == 1, 3, "Eimer genommen");
        await Seconds(0.4);
        int slot = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.BucketLinseedOil);
        s.Client.SelectSlot(slot);
        LookFrom(s, Spot(feet, 5, 0, -2.2), Spot(feet, 5, 0.7, -4));
        await Seconds(0.7);
        Shot("stoffe_21_eimer_hand");
        await UseOnce(() => server.BarrelForTest(barrel)!.Value.Liquid is { Id: ItemIds.LinseedOil, Count: 1 }, 3, "Leinöl im Fass");
        await Seconds(0.5);
        LookFrom(s, Spot(feet, 5, 0, -3), Spot(feet, 5, 0.7, -4));
        await Seconds(0.5);
        Shot("stoffe_22_fass_leinoel");
        s.Client.SelectSlot(0);
        await Seconds(0.4);
        await UseOnce(() => CarriedCount(s, BlockIds.OilLamp) == 2 && server.BarrelForTest(barrel)!.Value.Liquid.IsEmpty, 3, "die zweite Lampe ist voll");

        // eine davon aufstellen: Sie brennt
        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.3, 4, "Abend");
        slot = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == BlockIds.OilLamp);
        s.Client.SelectSlot(slot);
        LookFrom(s, Spot(feet, 1, 0, -2.2), Spot(feet, 1, 0, -4));
        await Seconds(0.5);
        await UseOnce(() => s.Client.World.GetBlock(lampSpot) == BlockIds.OilLamp, 3, "die Lampe steht");
        s.Client.SelectSlot(8);
        LookFrom(s, Spot(feet, 2.4, 0, -1.4), Spot(feet, 2.2, 0.3, -4));
        await Seconds(1.2);
        Shot("stoffe_23_lampe_brennt");
        s.Client.SendChat("/zeit 10");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 10) < 0.3, 4, "Vormittag");
        server.SetBlocks((press, BlockIds.Air), (barrel, BlockIds.Air), (lampSpot, BlockIds.Air));
        await Seconds(0.5);
    }

    // ---------------- Boden, Hand, Fach ----------------

    private static readonly ushort[] StuffLine =
        [ItemIds.VineStrand, ItemIds.Rope, ItemIds.Resin, ItemIds.Pitch, ItemIds.CattailRoot, ItemIds.CookedCattailRoot, StuffItems.Porcino, StuffItems.FlyAgaric, ItemIds.Compost, ItemIds.BucketLinseedOil];

    private async Task StuffThings(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        static ItemStack One(ushort id) => id == ItemIds.BucketLinseedOil ? Barrels.Bucket(ItemIds.LinseedOil, 5) : new ItemStack(id, 1);
        ItemStack[] things = [.. StuffLine.Select(One)];
        // je vier in einem Feld, dazu Nachbarn zum Vergleichen
        ItemStack[][] groups =
        [
            things[..4], [things[4], things[5], One(ItemIds.HideGlue), One(ItemIds.Cordage)], [things[8], One(ItemIds.Rot), One(ItemIds.Fertilizer)],
        ];
        foreach (var it in groups.SelectMany(g => g))
            if (!GroundPiles.LiesDown(it.Id)) Fail($"{ItemRegistry.Get(it.Id).Name} lässt sich nicht hinlegen");
        BlockPos At(int i) => feet.Offset(-3 + 2 * i, 0, -4);
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        server.SetBlocks([.. groups.Select((g, i) => (At(i), GroundPiles.BlockFor(g)))]);
        await Until(() => s.Client.World.GetBlock(At(groups.Length - 1)) != BlockIds.Air, 5, "die Stoffe liegen");
        for (int i = 0; i < groups.Length; i++)
            for (int k = 0; k < groups[i].Length; k++) server.PutInContainerForTest(At(i), k, groups[i][k]);
        await Seconds(1);
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0, -4));
        await Seconds(0.7);
        Shot("stoffe_30_boden_alle");
        for (int i = 0; i < groups.Length; i++)
        {
            var at = At(i).Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.35, 0.8, 1.0)), s.Renderer.ToLocal(at + new Vec3d(0, -0.3, 0))), $"stoffe_31_boden_nah_{i + 1}", 42, 0.3);
        }
        // Pilze sind Blöcke und liegen nur als fallen gelassene Dinge da
        ushort[] shrooms = [StuffItems.Porcino, StuffItems.FlyAgaric];
        for (int i = 0; i < shrooms.Length; i++) server.DropItemForTest(Spot(feet, 3 + i * 0.7, 0.1, -4), new ItemStack(shrooms[i], 1));
        await Until(() => shrooms.All(id => s.Client.Entities.Values.Any(e => e.ItemId == id)), 3, "die Pilze liegen da");
        await Seconds(1);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 3.6, 0.9, -2.7)), s.Renderer.ToLocal(Spot(feet, 3.35, 0.2, -4))), "stoffe_31_boden_pilze", 42, 0.3);
        s.Hud.Visible = true;
        server.SetBlocks([.. groups.Select((_, i) => (At(i), BlockIds.Air))]);

        // Eimer stellt man mit Umschalt und Rechtsklick hin
        var pails = new[] { (Barrels.Bucket(ItemIds.LinseedOil, 5), -1), (Barrels.Bucket(ItemIds.WaterLiquid, 5), 0) };
        foreach (var (pail, x) in pails)
        {
            server.ClearInventoryForTest("Probe");
            await Holding(s, pail);
            LookFrom(s, Spot(feet, x, 0, -2.4), Spot(feet, x, 0, -4));
            await Seconds(0.3);
            await RightClickOnce(sneak: true);
            await Until(() => s.Client.World.GetBlock(feet.Offset(x, 0, -4)) != BlockIds.Air, 3, "der Eimer steht");
        }
        await Seconds(0.6);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, -0.1, 1.5, -2.3)), s.Renderer.ToLocal(Spot(feet, -0.5, 0.25, -4))), "stoffe_31_boden_eimer", 42, 0.3);
        server.SetBlocks([.. pails.Select(p => (feet.Offset(p.Item2, 0, -4), BlockIds.Air))]);
        await Seconds(0.4);

        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.4, -6));
        for (int i = 0; i < things.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            await Holding(s, things[i]);
            await Until(() => s.Player.HeldShown == things[i].Id, 3, $"{ItemRegistry.Get(things[i].Id).Name} in der Hand");
            await Seconds(0.4);
            Shot($"stoffe_32_hand_{i + 1:00}");
        }

        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < 9; i++) server.SetSlotForTest("Probe", i, things[i].WithCount(8));
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, things[9], new ItemStack(ItemIds.Rot, 8), new ItemStack(ItemIds.Fertilizer, 8));
        await Until(() => s.Client.Inventory[8].Id == things[8].Id, 3, "Beutel gefüllt");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("stoffe_33_inventar");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
    }

    // ---------------- Lexikon ----------------

    private async Task StuffPages(GameSession s)
    {
        s.OpenLexicon("guide:naturstoffe");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:naturstoffe", 3, "Lexikon: Stoffe aus der Natur");
        await Seconds(0.5);
        for (int i = 1; i <= 8; i++)
        {
            Shot($"stoffe_40_lexikon_{i}");
            if (!s.LexiconScreen.ScrollForProbe(620)) break;
            await Seconds(0.3);
        }
        foreach (ushort id in StuffLine)
        {
            s.OpenLexicon($"item:{id}");
            await Seconds(0.6);
            if (s.LexiconScreen.PageId != $"item:{id}") Fail($"{ItemRegistry.Get(id).Name} hat keine eigene Seite, sondern {s.LexiconScreen.PageId}");
            Shot($"stoffe_41_lexikon_{id}");
        }
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
