using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Zuchtsack, der ganze Weg von Hand: Brut im Steintopf ziehen, Sack herstellen, im Dampfherd keimfrei machen, ins Regal, beimpfen, beregnen, pflücken.</summary>
public partial class Probe
{
    private async Task ShroomFarmBags(GameSession s)
    {
        var server = s.Server!;
        server.AirTemperatureForTest = 17;
        var feet = await ShroomSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        var oyster = Shroom("oyster");
        BlockPos crockAt = P(5, 0, -2), rack = P(0, 1, -7), sprinkler = P(2, 0, -5), engine = P(-6, 0, -7), stove = P(-6, 0, -6);

        // Was man schon hat: Dampfmaschine mit Dampfherd, Regale unter einem Dach, Beregner mit Pumpe
        ushort shelf = Shelves.Board + 4;
        var b = new Dictionary<BlockPos, ushort>
        {
            [engine] = Facings.Make(BlockIds.SteamEngine, 1), [engine.Offset(-1, 0, 0)] = BlockIds.Water,
            [stove] = Stoves.Make(Stoves.ByKey("kitchen_range"), false, 0),
            [sprinkler] = BlockIds.Sprinkler, [sprinkler.Offset(1, 0, 0)] = BlockIds.Battery,
            [P(2, -1, 6)] = Facings.Make(BlockIds.Pump, 0), [P(2, 0, 6)] = PowerNet.Gear(1, 3), [P(1, 0, 6)] = Facings.Make(BlockIds.ElectricMotor, 1), [P(0, 0, 6)] = BlockIds.Battery,
        };
        foreach (var (x, z) in new[] { (-2, 0), (-1, -1), (-1, 1) }) b[engine.Offset(x, 0, z)] = BlockIds.Stone;
        for (int z = -5; z <= 5; z++) b[P(2, -1, z)] = BlockIds.WaterPipe;
        for (int x = 1; x <= 3; x++) for (int z = 7; z <= 9; z++) b[P(x, -1, z)] = BlockIds.Water;
        for (int x = -1; x <= 1; x++) for (int y = 0; y <= 1; y++) b[P(x, y, -7)] = shelf;
        for (int x = -3; x <= 4; x++) for (int z = -9; z <= -3; z++) b[P(x, 3, z)] = BlockIds.Planks;
        foreach (var (x, z) in new[] { (-3, -9), (4, -9), (-3, -3), (4, -3) }) for (int y = 0; y < 3; y++) b[P(x, y, z)] = BlockIds.Log;
        await PutBlocks(s, b, "Dampfherd, Regale und Beregner stehen");
        server.SetBatteryForTest(P(0, 0, 6), 1);

        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        async Task Take(ushort id)
        {
            if (Slot(id) >= Inventory.HotbarSize) s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2); // Umschalt-Klick legt zuerst in die Taschen
            await Until(() => Slot(id) is >= 0 and < Inventory.HotbarSize, 4, $"{ItemRegistry.Get(id).Name} in der Schnellleiste");
            s.Client.SelectSlot(Slot(id));
            await Seconds(0.4);
        }

        // ---------------- Brut: vom gepflückten Pilz zu vier Portionen ----------------
        var spot = V(4.75, 0, -1.75);
        await HandTo(s, 0, new ItemStack(ItemIds.Crock, 1));
        LookFrom(s, V(4.75, 0, -0.2), spot);
        await Seconds(0.4);
        await RightClickOnce(true);
        await Until(() => s.Client.Displays.TryGetValue(crockAt, out var set) && set.Any(x => x.Id == ItemIds.Crock), 3, "der Steintopf steht am Boden");
        int place = Array.FindIndex(s.Client.Displays[crockAt], x => x.Id == ItemIds.Crock);
        ItemStack Crock() => s.Client.Displays.TryGetValue(crockAt, out var set) ? set[place] : default;
        (ItemStack Held, Func<bool> Done, string What)[] steps =
        [
            (new(ItemIds.DryGrass, 8), () => SpawnItems.GrassIn(Crock()) == 8, "Trockengras im Topf"),
            (new(oyster.Id, 1), () => SpawnItems.KindOf(Crock()) == oyster, "ein Pilz dazu"),
            (new(ItemIds.BucketWater, 1, 5), () => SpawnItems.HasWater(Crock()), "ein Liter Wasser"),
            (new(ItemIds.Beeswax, 1), () => Crock().Id == ItemIds.SpawnCrockSealed, "versiegelt"),
        ];
        foreach (var (held, done, what) in steps)
        {
            await HandTo(s, 0, held);
            LookFrom(s, V(4.75, 0, -0.2), spot + new Vec3d(0, 0.2, 0));
            await Seconds(0.2);
            await RightClickOnce(false);
            await Until(done, 3, what);
        }
        Shot("zucht_80_topf_versiegelt");
        for (int d = 0; d < 10 && Crock().Id != ItemIds.SpawnCrockGrown; d++)
        {
            server.PassDaysForTest(1);
            await Seconds(2.3);
        }
        await Until(() => Crock().Id == ItemIds.SpawnCrockGrown, 3, "der Topf ist durchwachsen");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
        Shot("zucht_81_topf_durchwachsen");
        await RightClickOnce(false);
        await Until(() => CarriedCount(s, ItemIds.Spawn) == 4, 3, "vier Portionen Brut");

        // ---------------- Sack: im Raster, dann in den Dampf ----------------
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.GrowBagRaw);
        for (int i = 0; i < recipe.Inputs.Length; i++) server.SetSlotForTest("Probe", 1 + i, new ItemStack(recipe.Inputs[i], recipe.Amount(i)));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        s.Client.FillRecipe(recipe.Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.GrowBagRaw, 3, "Kunstfaser und Feuerholz liegen im Raster");
        await Seconds(0.4);
        Shot("zucht_82_sack_im_raster");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => CarriedCount(s, ItemIds.GrowBagRaw) == 1, 3, "der Sack ist fertig");
        s.SetInventoryOpen(false);

        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        server.LightForTest(engine);
        LookFrom(s, V(-6, 0, -4.2), V(-6, 0.6, -6));
        await Until(() => s.Player.Target is { } t && t.Block == stove, 3, "der Dampfherd im Blick");
        await RightClickOnce(false);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.Stove }, 4, "Fenster des Dampfherds");
        s.Client.ClickSlot(SlotArea.Inventory, Slot(ItemIds.GrowBagRaw), 2);
        await Until(() => server.ContainerSlotsForTest(stove)[Stoves.PotInputA].Id == ItemIds.GrowBagRaw, 3, "der Sack liegt im Herd");
        await Seconds(3);
        Shot("zucht_83_sack_im_dampf");
        double from = Godot.Time.GetTicksMsec();
        await Until(() => server.ContainerSlotsForTest(stove)[Stoves.PotOutputA].Id == ItemIds.GrowBag, 150, "keimfrei");
        Note($"Dampfherd: {(Godot.Time.GetTicksMsec() - from) / 1000 + 3:0} s bis der Sack keimfrei ist");
        s.Client.ClickSlot(SlotArea.Container, Stoves.PotOutputA, 2);
        await Until(() => CarriedCount(s, ItemIds.GrowBag) == 1, 3, "der Sack kommt aus dem Herd");
        s.SetInventoryOpen(false);

        // ---------------- Regal: hinstellen, beimpfen, beregnen ----------------
        var stand = V(0, 0, -5);
        var aim = V(-0.35, 1.72, -7);
        ItemStack[] On() => server.ContainerSlotsForTest(rack);
        ItemStack Bag() => On().FirstOrDefault(x => x.Id is ItemIds.GrowBag or ItemIds.GrowBagLive);
        await Take(ItemIds.GrowBag);
        LookFrom(s, stand, aim);
        await Until(() => s.Player.Target is { } t && t.Block == rack, 3, "das Regal im Blick");
        await RightClickOnce(false);
        await Until(() => Bag().Id == ItemIds.GrowBag, 3, "der Sack steht im Regal");
        await Seconds(0.4);
        Shot("zucht_84_sack_keimfrei_im_regal");
        await Take(ItemIds.Spawn);
        await RightClickOnce(false);
        await Until(() => Bag().Id == ItemIds.GrowBagLive && CarriedCount(s, ItemIds.Spawn) == 3, 3, "eine Portion Brut darin");
        await Seconds(0.6);
        Note($"Infofeld am trockenen Sack: {s.Hud.LookAtText.Replace("\n", " / ")}");
        Shot("zucht_85_sack_beimpft_trocken");
        server.SetBatteryForTest(sprinkler.Offset(1, 0, 0), 1);
        await Until(() => Controls.IsRaining(At(sprinkler)), 10, "der Beregner läuft unter dem Dach");
        await BuildingShot(s, "zucht_86_beregner_im_regalraum", V(-1.5, 0, -1.6), V(0.6, 1.1, -7), 2);

        int days = 0;
        for (; days < 12 && GrowBags.FruitsIn(Bag()) == 0; days++)
        {
            server.SetBatteryForTest(sprinkler.Offset(1, 0, 0), 1);
            server.SetBatteryForTest(P(0, 0, 6), 1);
            await Until(() => GrowBags.Moisture(Bag()) > 0.35, 60, $"der Beregner macht ihn nass (Tag {days})");
            server.PassDaysForTest(1);
            await Seconds(2.4);
            if (days == 1) await BuildingShot(s, "zucht_87_sack_durchwaechst", stand, aim, 0.6);
        }
        int fruits = GrowBags.FruitsIn(Bag());
        Note($"Erster Schub nach {days} Tagen: {fruits} Pilze, {GrowBags.InfoOf(Bag())}");
        if (days != (int)ShroomFarm.BagRhythm.RunUp) Fail($"der erste Schub kommt nach {days} statt {ShroomFarm.BagRhythm.RunUp} Tagen");
        await BuildingShot(s, "zucht_88_sack_traegt", stand, aim, 0.8);
        Note($"Infofeld am Sack, der trägt: {s.Hud.LookAtText.Replace("\n", " / ")}");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
        await RightClickOnce(false);
        await Until(() => CarriedCount(s, oyster.Id) == fruits, 3, "ein Griff pflückt alle");
        await Seconds(0.4);
        Shot("zucht_89_sack_abgepflueckt");

        // ---------------- Alle Stufen nebeneinander, oben Holz, unten Stroh ----------------
        server.SetBatteryForTest(sprinkler.Offset(1, 0, 0), 0);
        foreach (var (row, straw) in new[] { (1, 0), (0, 1) })
        {
            var kind = Shroom(straw == 1 ? "wine_cap" : "shiitake");
            ItemStack live = GrowBags.Water(GrowBags.Plant((ushort)(ItemIds.GrowBag + straw), kind), 1), third = GrowBags.Grow(live, 36 * 60, 18, true, 0), dense = GrowBags.Grow(live, 90 * 60, 18, true, 0);
            ItemStack[] stages = [new((ushort)(ItemIds.GrowBagRaw + straw), 1), new((ushort)(ItemIds.GrowBag + straw), 1), live, third, dense, GrowBags.Grow(live, 96 * 60, 18, true, 0), GrowBags.Grow(live, 96 * 60, 18, true, 0.99)];
            for (int k = 0; k < 3 * Shelves.ShelfPlaces; k++) // je Brett vier Plätze: oben und unten dieselbe Reihe
                server.PutInContainerForTest(P(k / Shelves.ShelfPlaces - 1, row, -7), k % Shelves.ShelfPlaces, stages.ElementAtOrDefault(k / Shelves.ShelfPlaces * Shelves.PlacesPerBoard + k % Shelves.PlacesPerBoard));
        }
        await Seconds(0.8);
        await BuildingShot(s, "zucht_90_saecke_alle_stufen", V(0, 0, -4.3), V(0, 1.1, -7), 1);
        await BuildingShot(s, "zucht_91_saecke_holz_nah", V(-1, 0, -5.4), V(-1, 1.6, -7), 0.6);
        await BuildingShot(s, "zucht_92_saecke_tragen_nah", V(0, 0, -5.4), V(0, 1.6, -7), 0.6);
        await BuildingShot(s, "zucht_93_saecke_stroh_nah", V(0, 0, -5.2), V(0, 0.6, -7), 0.6);

        // Jede Art, die im Sack wächst, mit dem größten Schub
        var all = Mushrooms.All.SelectMany(k => new[] { ItemIds.GrowBag, (ushort)(ItemIds.GrowBag + 1) }.Where(b => GrowBags.WhyNot(b, k) is null).Select(b => GrowBags.Grow(GrowBags.Water(GrowBags.Plant(b, k), 1), 96 * 60, 18, true, 0.99))).ToArray();
        Note($"{all.Length} Säcke, je Art und Füllung einer");
        for (int k = 0; k < 6 * Shelves.ShelfPlaces; k++) // oben links beginnt es, drei Regale nebeneinander, dann die untere Reihe
            server.PutInContainerForTest(P(k / 4 % 3 - 1, k < 3 * Shelves.ShelfPlaces ? 1 : 0, -7), k / 12 % 2 * 4 + k % 4, all.ElementAtOrDefault(k));
        await Seconds(0.8);
        for (int x = -1; x <= 1; x++)
        {
            await BuildingShot(s, $"zucht_94_saecke_arten_oben_{x + 2}", V(x, 0, -5.8), V(x, 1.85, -7), 0.6);
            await BuildingShot(s, $"zucht_95_saecke_arten_unten_{x + 2}", V(x, 0, -5.8), V(x, 1.35, -7), 0.6);
        }
        await ShroomSite(s);
        server.AirTemperatureForTest = null;
    }
}
