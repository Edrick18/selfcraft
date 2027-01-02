using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Pantry: <c>PantryGearShow</c> jedes Gerät in jedem Zustand von nahem, <c>PantryWork</c> ein Becher Kaffee, geröstet und gebrüht am Feuer, und eine Tafel Schokolade,
/// <c>PantryGrowth</c> alle Wuchsstufen und wilde Bestände, <c>PantryThings</c> Symbole, Hand, Boden, Regal, das Anschauen bei 1280 × 720 und die Lexikonseiten.
/// </summary>
public partial class Probe
{
    private static ItemStack PantryBeans(ushort id, int n) => new(id, n);

    private async Task PantryGearShow(GameSession s)
    {
        var server = s.Server!;
        server.AirTemperatureForTest = 18;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 2) => new(cx + x, y + up, cz + z);

        // Stellt eine Reihe auf, setzt die Zustände, fotografiert paarweise von nahem und räumt wieder ab
        async Task Row(string name, int up, double high, params (ushort Block, Action<BlockPos> State)[] row)
        {
            int left = -(row.Length - 1);
            await ClutterSet(s, [.. row.SelectMany((r, i) => up == 0 ? new[] { (At(left + i * 2), r.Block) } : [(At(left + i * 2), BlockIds.Campfire), (At(left + i * 2, 1), r.Block)])], name);
            for (int i = 0; i < row.Length; i++) row[i].State(At(left + i * 2, up));
            await Seconds(0.6);
            for (int i = 0; i < row.Length; i += 2)
            {
                double x = cx + left + i * 2 + (i + 1 < row.Length ? 1.5 : 0.5);
                await FurnishShot(s, new Vec3d(x + 0.25, y + up + high + 1.15, cz + 4.75), new Vec3d(x, y + up + high * 0.55, cz + 2.5), $"{name}_{i / 2}", 44);
            }
            await ClutterSet(s, [.. row.SelectMany((r, i) => new[] { (At(left + i * 2, 1), (ushort)0), (At(left + i * 2), (ushort)0) })], name + " abgeräumt");
        }

        int Jug(int cups, int sort, int water, int powder, int grounds) => new BrewLook(cups, sort, water, powder, sort % 3, grounds, false).Pack();
        void Set(BlockPos p, int setting) => server.SetPantryForTest(p, setting);

        await Row("kessel", 1, 0.5, (PantryIds.Kettle, _ => { }), (PantryIds.Kettle, p => server.SetPantryForTest(p, 2, temperature: 60)), (PantryIds.Kettle, p => server.SetPantryForTest(p, 4, temperature: 100)),
            (PantryIds.Make(PantryGear.Kettle, 1), p => server.SetPantryForTest(p, 4, temperature: 20)));
        await Row("pfanne", 1, 0.3, [(PantryIds.RoastPan, _ => { }), .. new[] { 0, 1, 2, 3, 4 }.Select(i => (PantryIds.Make(PantryGear.RoastPan, i & 3),
            (Action<BlockPos>)(p => server.SetPantryForTest(p, progress: new[] { 0, 45, 75, 105, 135 }[i], first: PantryBeans(PantryIds.GreenCoffee, 8))))),
            (PantryIds.RoastPan, p => server.SetPantryForTest(p, progress: 0, first: PantryBeans(PantryIds.CocoaBeans, 8))), (PantryIds.RoastPan, p => server.SetPantryForTest(p, progress: 75, first: PantryBeans(PantryIds.CocoaBeans, 5)))]);
        await Row("trommel", 0, 1, (PantryIds.Drum, _ => { }), (PantryIds.Drum, p => server.SetPantryForTest(p, progress: 0, first: PantryBeans(PantryIds.GreenCoffee, 32), burn: 200)),
            (PantryIds.Make(PantryGear.DrumLit), p => server.SetPantryForTest(p, progress: 100, first: PantryBeans(PantryIds.GreenCoffee, 32), burn: 300)), (PantryIds.Make(PantryGear.Drum, 2), _ => { }));
        await Row("kanne", 0, 0.6, (PantryIds.Jug, _ => { }), (PantryIds.Jug, p => Set(p, Jug(0, 1, 0, 4, 0))), (PantryIds.Jug, p => Set(p, Jug(1, 1, 3, 4, 0))), (PantryIds.Jug, p => Set(p, Jug(4, 2, 0, 0, 4))),
            (PantryIds.Jug, p => Set(p, Jug(4, 3, 0, 0, 0))), (PantryIds.Make(PantryGear.Jug, 1), p => Set(p, Jug(2, 0, 0, 0, 0))));
        await Row("espresso", 1, 0.5, (PantryIds.Moka, _ => { }), (PantryIds.Moka, p => Set(p, Jug(0, 2, 3, 3, 0))), (PantryIds.Moka, p => Set(p, Jug(3, 2, 0, 0, 3))), (PantryIds.Make(PantryGear.Moka, 1), _ => { }));
        await Row("maschine", 0, 0.7, (PantryIds.Brewer, _ => { }), (PantryIds.Brewer, p => Set(p, Jug(0, 1, 4, 4, 0))), (PantryIds.Brewer, p => Set(p, Jug(4, 1, 0, 0, 4))), (PantryIds.Make(PantryGear.Brewer, 2), _ => { }));
        await Row("gaerkiste", 0, 0.7, [(PantryIds.FermentBox, _ => { }), .. Enumerable.Range(0, 5).Select(i => (PantryIds.Make(PantryGear.FermentBox, 0),
            (Action<BlockPos>)(p => server.SetPantryForTest(p, new FermentLook(i == 0 ? 5 : 16, i, i == 2).Pack(), progress: i * 24.5))))]);
        int Pot(CauldronStuff stuff, int amount, int mass = 0, int sugar = 0, int milk = 0, int flavor = 0) => new CauldronLook(stuff, amount, mass, sugar, milk, flavor, false, 0).Pack();
        await Row("kupferkessel", 1, 0.6, (PantryIds.Cauldron, _ => { }), (PantryIds.Cauldron, p => Set(p, Pot(0, 0, 4, 2))), (PantryIds.Cauldron, p => Set(p, Pot(0, 0, 4, 2, 2))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Sap, 20))),
            (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Syrup, 8))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Massecuite, 4))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Charred, 1))),
            (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Dark, 4))));
        await Row("kupferkessel2", 1, 0.6, (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Milk, 4))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Drink, 8))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Caramel, 4))),
            (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Herb, 2))), (PantryIds.Cauldron, p => Set(p, Pot(CauldronStuff.Fruit, 4))), (PantryIds.Cauldron, p => Set(p, Pot(0, 0, 0, 4, 0, 1))));
        (ushort, Action<BlockPos>) Mold(PantryGear g, int sort, int filling, int firm, int molasses = 0) =>
            (PantryIds.Make(g), p => server.SetPantryForTest(p, new MoldLook(sort, filling, firm, molasses).Pack(), progress: firm / 7.0 * (g == PantryGear.LoafMoldFull ? 12 : 2)));
        await Row("tafelform", 0, 0.1, (PantryIds.BarMold, _ => { }), Mold(PantryGear.BarMoldFull, 0, 0, 0), Mold(PantryGear.BarMoldFull, 0, 0, 7), Mold(PantryGear.BarMoldFull, 1, 0, 7));
        await Row("pralinenform", 0, 0.1, (PantryIds.PralineMold, _ => { }), Mold(PantryGear.PralineMoldFull, 0, 0, 0), Mold(PantryGear.PralineMoldFull, 0, 1, 1), Mold(PantryGear.PralineMoldFull, 1, 2, 7),
            Mold(PantryGear.PralineMoldFull, 1, 3, 7), Mold(PantryGear.PralineMoldFull, 2, 0, 7), Mold(PantryGear.PralineMoldFull, 3, 0, 7), Mold(PantryGear.PralineMoldFull, 4, 0, 7));
        await Row("zuckerhut", 0, 0.8, (PantryIds.LoafMold, _ => { }), Mold(PantryGear.LoafMoldFull, 0, 0, 1), Mold(PantryGear.LoafMoldFull, 0, 0, 4, 1), Mold(PantryGear.LoafMoldFull, 0, 0, 7, 4));
        (ushort, Action<BlockPos>) Crock(ushort liquid, int n, double hours, int red, int mother) =>
            (PantryIds.VinegarCrock, p => server.SetPantryForTest(p, progress: hours, first: liquid == 0 ? ItemStack.Empty : new ItemStack(liquid, n), phase: mother, red: red));
        ushort wine = Drinks.All.First(d => PantryRules.Sours(d.Liquid)).Liquid;
        await Row("essigtopf", 0, 0.7, Crock(0, 0, 0, 0, 0), Crock(wine, 10, 0, 1, 0), Crock(wine, 10, 130, 0, 0), Crock(PantryIds.VinegarLiquid, 10, 0, 1, 1), Crock(PantryIds.VinegarLiquid, 4, 0, 0, 1), Crock(0, 0, 0, 0, 1));

        // Gedeck: leer, zwei Tassen Kaffee, drei verschiedene
        ushort cups = HouseIds.Items(HousePart.Crockery).Skip(2).First();
        await Row("gedeck", 0, 0.2, (cups, _ => { }), (cups, p => Set(p, 2 | 2 << 3)), (cups, p => Set(p, 1 | 5 << 3 | 6 << 6)));
        server.AirTemperatureForTest = null;
    }

    private async Task PantryWork(GameSession s)
    {
        var server = s.Server!;
        server.AirTemperatureForTest = 18;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 2) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        int Look(BlockPos p) => server.PantryForTest(p)?.Look ?? -1;
        await RuinsStand(s, Eye(0.5, 0.01, 4.4));
        int[] fires = [-4, -2, 0, 2];
        foreach (int x in fires) { server.SetBlocks([(At(x), BlockIds.Campfire)]); server.LightCampfireForTest(At(x)); }
        BlockPos kettle = At(-4, 1), pan = At(-2, 1), moka = At(0, 1), pot = At(2, 1), jug = At(-3, 0, 3), drum = At(4);
        await ClutterSet(s, [(kettle, PantryIds.Kettle), (pan, PantryIds.RoastPan), (moka, PantryIds.Moka), (pot, PantryIds.Cauldron), (jug, PantryIds.Jug), (drum, PantryIds.Drum)], "Küche");

        await GardenUse(s, kettle, Barrels.Bucket(ItemIds.WaterLiquid, 4), () => KettleLook.Of(Look(kettle)).Liters > 0, "Wasser im Kessel");
        for (int i = 0; i < 3 && KettleLook.Of(Look(kettle)).Liters < 4; i++) { s.Client.UseBlock(kettle); await Seconds(0.3); }
        await GardenUse(s, moka, new ItemStack(PantryIds.GroundDark, 3), () => BrewLook.Of(Look(moka)).Powder > 0, "Pulver im Espressokocher");
        for (int i = 0; i < 3 && BrewLook.Of(Look(moka)).Powder < 3; i++) { s.Client.UseBlock(moka); await Seconds(0.3); }
        await GardenUse(s, moka, Barrels.Bucket(ItemIds.WaterLiquid, 3), () => BrewLook.Of(Look(moka)).Water > 0, "Wasser im Espressokocher");
        for (int i = 0; i < 3 && BrewLook.Of(Look(moka)).Water < 3; i++) { s.Client.UseBlock(moka); await Seconds(0.3); }
        await GardenUse(s, pan, new ItemStack(PantryIds.GreenCoffee, 8), () => RoastLook.Of(Look(pan)).Count > 0, "Bohnen in der Pfanne");
        await GardenUse(s, pot, new ItemStack(PantryIds.CocoaMass, 2), () => CauldronLook.Of(Look(pot)).Mass > 0, "Kakaomasse im Kessel");
        for (int i = 0; i < 3 && CauldronLook.Of(Look(pot)).Mass < 2; i++) { s.Client.UseBlock(pot); await Seconds(0.3); }
        await GardenUse(s, pot, new ItemStack(PantryIds.Sugar, 1), () => CauldronLook.Of(Look(pot)).Sugar > 0, "Zucker im Kessel");
        await FurnishShot(s, Eye(-0.4, 2.6, 6.6), Eye(-0.4, 0.9, 2.5), "arbeit_0_feuer", 62);

        // Im Kessel rühren und die Trommel drehen, wie es die gehaltene Taste meldet
        server.SetPantryForTest(drum, progress: 20, first: new ItemStack(PantryIds.GreenCoffee, 32), burn: 300);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
        var end = DateTime.UtcNow.AddSeconds(20);
        bool shot = false;
        while (CauldronLook.Of(Look(pot)).Stuff != CauldronStuff.Dark && DateTime.UtcNow < end)
        {
            s.Client.Grind(pot);
            await Seconds(0.2);
            if (!shot && CauldronLook.Of(Look(pot)).Part >= 3)
            {
                shot = true;
                for (int i = 0; i < 3; i++)
                {
                    s.Client.Grind(pot);
                    await FurnishShot(s, Eye(2.8, 2.5, 4.1), Eye(2.5, 1.45, 2.5), $"arbeit_1_ruehren_{i}", 40, 0.3);
                }
            }
        }
        if (CauldronLook.Of(Look(pot)).Stuff != CauldronStuff.Dark) Fail("Die Schokolade wurde beim Rühren nicht fertig: " + CauldronLook.Of(Look(pot)));
        await GardenUse(s, pot, new ItemStack(PantryIds.BarMold, 1), () => s.Client.Inventory.CountOf(PantryIds.Make(PantryGear.BarMoldFull)) == 1, "Form gegossen");
        await Seconds(0.5);
        Shot("arbeit_2_form_in_der_hand");

        double before = server.PantryForTest(drum)!.Value.Progress;
        server.SetBlocks([(drum, PantryIds.Make(PantryGear.DrumLit))]);
        server.SetPantryForTest(drum, progress: 20, first: new ItemStack(PantryIds.GreenCoffee, 32), burn: 300);
        await Seconds(0.4);
        for (int i = 0; i < 12; i++) { s.Client.Grind(drum); if (i % 4 == 3) await FurnishShot(s, Eye(5.2, 1.6, 4.6), Eye(4.5, 0.6, 2.5), $"arbeit_3_trommel_{i / 4}", 42, 0.2); else await Seconds(0.2); }
        double after = server.PantryForTest(drum)!.Value.Progress;
        Note($"Rösttrommel: Fortschritt {before:0.0} → {after:0.0} s nach dem Drehen");
        if (after <= before) Fail("Die Trommel röstet beim Drehen nicht");

        // Aufgießen und einschenken
        await Until(() => BrewLook.Of(Look(moka)).Cups == 3, 45, "Espresso durchgelaufen");
        await FurnishShot(s, Eye(0.8, 2.3, 4), Eye(0.5, 1.4, 2.5), "arbeit_4_espresso", 40);
        await Until(() => KettleLook.Of(Look(kettle)).Heat == 2, 45, "Wasser kocht");
        await Until(() => s.Kitchen.Steams(kettle) && s.Kitchen.Steams(moka), 5, "Dampf über Kessel und Espressokocher");
        await FurnishShot(s, Eye(-3.1, 2.3, 4), Eye(-3.5, 1.4, 2.5), "arbeit_5_wasser_kocht", 40);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
        s.Client.UseBlock(kettle, true);
        await Until(() => s.Client.Inventory.CountOf(PantryIds.Kettle) == 1, 4, "Kessel in der Hand");
        var hot = Enumerable.Range(0, s.Client.Inventory.Size).Select(i => s.Client.Inventory[i]).First(i => i.Id == PantryIds.Kettle);
        await Seconds(0.5);
        Shot("arbeit_6_kessel_in_der_hand");
        await GardenUse(s, jug, new ItemStack(PantryIds.GroundMedium, 4), () => BrewLook.Of(Look(jug)).Powder > 0, "Pulver im Filter");
        for (int i = 0; i < 4 && BrewLook.Of(Look(jug)).Powder < 4; i++) { s.Client.UseBlock(jug); await Seconds(0.3); }
        await GardenUse(s, jug, hot, () => BrewLook.Of(Look(jug)).Water > 0 || BrewLook.Of(Look(jug)).Cups > 0, "aufgegossen");
        await Seconds(1.5);
        await FurnishShot(s, Eye(-2.1, 1.3, 4.6), Eye(-2.5, 0.35, 3.5), "arbeit_7_tropft", 40);
        await Until(() => BrewLook.Of(Look(jug)).Cups >= 1, 30, "Kaffee in der Kanne");
        await GardenUse(s, jug, new ItemStack(ItemIds.Cup, 1), () => s.Client.Inventory.CountOf(PantryIds.CupCoffee) == 1, "eingeschenkt");
        await Seconds(0.5);
        Shot("arbeit_8_becher_in_der_hand");
        await Until(() => RoastLook.Of(Look(pan)).Stage >= 2, 90, "Bohnen mittel geröstet");
        await FurnishShot(s, Eye(-1.2, 2.3, 4), Eye(-1.5, 1.3, 2.5), "arbeit_9_pfanne", 40);
        server.AirTemperatureForTest = null;
    }

    private async Task PantryGrowth(GameSession s)
    {
        var server = s.Server!;
        server.AirTemperatureForTest = 26;
        var (cx, g, cz) = await ClutterGround(s, 48, 15);
        BlockPos At(int x, int z) => new(cx + x, g + 1, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, g + 1 + up, cz + z);
        s.Hud.Visible = false;
        for (int i = 0; i < PantryIds.CoffeeStages; i++) server.SetPantryPlantForTest(At(-5 + i * 2, 0), PantryPlant.Coffee, i);
        for (int i = 0; i < PantryIds.CaneForms; i++) server.SetPantryPlantForTest(At(-5 + i * 2, 5), PantryPlant.Cane, i);
        await ClutterSet(s, [.. Enumerable.Range(0, PantryIds.BeetStages).SelectMany(i => new[] { (new BlockPos(cx - 5 + i * 2, g, cz + 9), BlockIds.Farmland), (At(-5 + i * 2, 9), (ushort)(PantryIds.Beet + i)) })], "Zuckerrüben");
        await RuinsSettle(s);
        for (int i = 0; i < 3; i++) await FurnishShot(s, Eye(-3.7 + i * 4, 1.5, 3.1), Eye(-3.5 + i * 4, 0.55, 0.5), $"kaffee_{i}", 50);
        for (int i = 0; i < 3; i++) await FurnishShot(s, Eye(-3.7 + i * 4, 2.2, 8.9), Eye(-3.5 + i * 4, 1.1, 5.5), $"zuckerrohr_{i}", 54);
        for (int i = 0; i < 3; i++) await FurnishShot(s, Eye(-3.7 + i * 4, 1.3, 11.8), Eye(-3.5 + i * 4, 0.2, 9.5), $"zuckerruebe_{i}", 48);
        await FurnishShot(s, Eye(4.8, 1.1, 1.4), Eye(5.4, 0.6, 0.5), "kaffee_reif_nah", 46);
        await FurnishShot(s, Eye(0.5, 3.6, 12), Eye(0.5, 0.6, 2), "pflanzen_alle", 62);

        // Kakaobäume in allen Stufen
        await ClutterSet(s, [.. from x in Enumerable.Range(-6, 13) from z in new[] { 0, 5, 9 } from up in new[] { 0, 1, 2 } select (new BlockPos(cx + x, g + 1 + up, cz + z), (ushort)0)], "abgeräumt");
        for (int i = 0; i < 6; i++) server.SetPantryPlantForTest(At(-12 + i * 5, -4), PantryPlant.Cocoa, i);
        await RuinsSettle(s);
        await Seconds(0.6);
        for (int i = 0; i < 6; i++) await FurnishShot(s, Eye(-11.2 + i * 5, 2.2, 0.8), Eye(-11.5 + i * 5, 1.6, -3.5), $"kakao_{i}", 58);
        await FurnishShot(s, Eye(12.2, 1.6, -1.9), Eye(13.5, 1.4, -3.5), "kakao_reif_nah", 50);
        await FurnishShot(s, Eye(1, 7, 12), Eye(1, 2.5, -4), "kakao_alle", 70);

        // Ernten: der Spieler greift an den reifen Strauch
        server.SetPantryPlantForTest(At(0, 2), PantryPlant.Coffee, 5);
        await RuinsStand(s, Eye(0.5, 0.01, 4.2));
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.World.GetBlock(At(0, 2)) == PantryIds.CoffeeRipe, 5, "reifer Strauch");
        LookFrom(s, Eye(0.5, 0.01, 4.2), Eye(0.5, 0.6, 2.5));
        s.Hud.Visible = true;
        await Seconds(0.8);
        Shot("ansehen_kaffeestrauch");
        s.Client.UseBlock(At(0, 2));
        await Until(() => s.Client.Inventory.CountOf(PantryIds.Cherries) > 0, 4, "Kirschen gepflückt");
        Note($"Kaffeestrauch: {s.Client.Inventory.CountOf(PantryIds.Cherries)} Kirschen, danach {BlockRegistry.Get(s.Client.World.GetBlock(At(0, 2))).Key}");
        server.AirTemperatureForTest = null;
    }

    private async Task PantryThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 8);
        var size = s.GetWindow().Size;
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => PantryIds.Is(i) || PantryIds.IsItem(i)).ToList();
        for (int page = 0; page * 22 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 22).Take(22).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i < 10 ? i : i + 4, new ItemStack(part[i], 1)); // 10 bis 13 sind die Taschenplätze
            await Until(() => s.Client.Inventory[part.Count + (part.Count > 10 ? 3 : -1)].Id == part[^1], 5, $"{ItemRegistry.Get(part[^1]).Key} im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (ushort id in items)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.5);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int page = 0; page * 24 < items.Count; page++)
        {
            var part = items.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.DropItemForTest(new Vec3d(cx - 3 + i % 8 * 0.9, g + 1.3, cz - 6 + page * 4 + i / 8 * 0.9), new ItemStack(part[i], 1));
            await Seconds(1.5);
            await FurnishShot(s, new Vec3d(cx + 0.2, g + 3, cz - 2.8 + page * 4), new Vec3d(cx + 0.2, g + 1, cz - 5.1 + page * 4), $"am_boden_{page}", 62);
        }

        s.GetWindow().Size = new Vector2I(1280, 720);
        foreach (string page in new[] { "guide:kaffee", "guide:schokolade", "guide:zucker", "guide:essig" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.8);
            Shot("lexikon_" + page[6..] + "_0");
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 1; i <= 2; i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 560);
                await Seconds(0.4);
                Shot($"lexikon_{page[6..]}_{i}");
            }
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }

        // Anschauen: Name, Zustand und Tasten
        BlockPos jug = new(cx, g + 1, cz + 5), pot = new(cx + 2, g + 1, cz + 5), set = new(cx - 2, g + 1, cz + 5);
        ushort cups = HouseIds.Items(HousePart.Crockery).Skip(2).First();
        await ClutterSet(s, [(jug, PantryIds.Jug), (pot, PantryIds.VinegarCrock), (set, cups)], "zum Anschauen");
        server.SetPantryForTest(jug, new BrewLook(3, 1, 0, 0, 0, 3, false).Pack());
        server.SetPantryForTest(pot, progress: 60, first: new ItemStack(Drinks.All.First(d => PantryRules.Sours(d.Liquid)).Liquid, 10));
        server.SetPantryForTest(set, 2 | 2 << 3);
        var feet = new Vec3d(cx + 0.5, g + 1.01, cz + 7.6);
        await RuinsStand(s, feet);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Cup, 3));
        await Seconds(0.5);
        foreach (var (at, high, name) in new[] { (jug, 0.3, "kanne"), (pot, 0.4, "essigtopf"), (set, 0.1, "gedeck") })
        {
            LookFrom(s, feet, new Vec3d(at.X + 0.5, at.Y + high, at.Z + 0.5));
            await Seconds(1);
            Shot($"ansehen_{name}_1280");
        }
        s.GetWindow().Size = size;
    }
}
