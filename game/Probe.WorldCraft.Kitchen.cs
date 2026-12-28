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
/// Probelauf „In der Welt herstellen“, Teil Küche: Käse im Leinentuch auswringen, Honigwaben über dem Eimer auspressen, Kerzen im Topf, den Lehmbackofen aus
/// Feuerton formen und die Seiten dazu.
/// </summary>
public partial class Probe
{
    private async Task WorldCraftKitchen(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ItemStack[] On(BlockPos p) => s.Client.Displays.TryGetValue(p, out var shown) ? shown : [];
        var floor = new Dictionary<BlockPos, ushort>();
        for (int x = -6; x <= 6; x++)
            for (int z = -7; z <= 1; z++) floor[P(x, -1, z)] = BlockIds.Planks;
        for (int i = 0; i < 4; i++) floor[P(-5 + i, 0, -4)] = BlockIds.GroundStorage;
        floor[P(1, 0, -3)] = BlockIds.GroundStorage;
        floor[P(3, 0, -3)] = BlockIds.StandingBucket;
        await PutBlocks(s, floor, "Küche");

        // Käse: alle Stufen nebeneinander, dann selbst gewrungen
        var cloth = GroundWork.For(ItemIds.Linen)!;
        int need = cloth.Strokes(null);
        int[] stages = [0, 1, need / 2, need - 1];
        for (int i = 0; i < stages.Length; i++)
        {
            server.PutInContainerForTest(P(-5 + i, 0, -4), 0, new ItemStack(ItemIds.Linen, 1));
            if (stages[i] > 0) server.SetGroundWorkForTest(P(-5 + i, 0, -4), new GroundWork.Progress(0, ItemIds.Linen, stages[i], need));
        }
        server.PutInContainerForTest(P(1, 0, -3), 0, new ItemStack(ItemIds.Linen, 1));
        await Until(() => On(P(1, 0, -3)).Any(x => x.Id == ItemIds.Linen) && GroundWork.Progress.Read(On(P(-2, 0, -4))) is not null, 4, "das Leinen liegt da");
        await BuildingShot(s, "kueche_01_kaese_stufen", V(-3.5, 0, -2.2), V(-3.6, 0, -4.2), 0.8);
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Salt, 11));
        await HandTo(s, 0, new ItemStack(ItemIds.Quark, 5));
        server.SetSatietyForTest("Probe", 300); // hungrig: Quark und Waben sind essbar und dürfen bei der Arbeit nicht im Mund landen
        await Until(() => s.Client.Stats is { Satiety: < 310 }, 4, "hungrig");
        void StillHungry(string what) { if (s.Client.Stats is not { Satiety: < 310 }) Fail($"{what}: dabei wurde gegessen, Sättigung {s.Client.Stats?.Satiety:0}"); }
        await BuildingShot(s, "kueche_02_quark_vor_leinen", V(1, 0, -1.6), V(0.8, 0, -3.2), 0.5);
        RightMouse(true);
        double from = Time.GetTicksMsec();
        for (int i = 0; i < 3; i++)
        {
            await Seconds(1);
            Shot($"kueche_03_wringen_{i}");
        }
        await Until(() => On(P(1, 0, -3)).Any(x => x.Id == ItemIds.CheeseYoung) && On(P(1, 0, -3)).Any(x => x.Id == ItemIds.Linen), 4, "vier frische Käse, das Leinen daneben");
        Note($"Käse auswringen: {(Time.GetTicksMsec() - from) / 1000:0.0} s, übrig {s.Client.Inventory[0]}");
        await Seconds(2.5); // die Taste bleibt gehalten
        StillHungry("Käse auswringen");
        if (s.Client.Inventory[0] is not { Id: ItemIds.Quark, Count: 1 } || s.Client.Inventory.CountOf(ItemIds.Salt) != 1) Fail($"ein Quark und ein Salz sollten übrig sein: {s.Client.Inventory[0]}, {s.Client.Inventory[1]}");
        RightMouse(false);
        await Seconds(0.3);
        Shot("kueche_04_frischer_kaese");

        // Waben über dem Eimer, zweimal hintereinander, ohne loszulassen
        await HandTo(s, 0, Honey.With(new ItemStack(ItemIds.Honeycomb, 7), Honey.Heath));
        var pail = P(3, 0, -3);
        await BuildingShot(s, "kueche_05_waben_vor_eimer", V(3, 0, -1.7), V(3, 0.3, -3), 0.5);
        RightMouse(true);
        from = Time.GetTicksMsec();
        await Until(() => On(pail) is [_, { Count: 2 }], 4, "zwei Drücke");
        Shot("kueche_06_auspressen_anfang");
        await Until(() => On(pail) is [_, { Count: 5 }], 5, "fünf Drücke");
        Shot("kueche_07_auspressen_ende");
        await Until(() => On(pail) is [{ Count: 2 }], 12, "zwei Liter Honig");
        Note($"Sechs Waben auspressen: {(Time.GetTicksMsec() - from) / 1000:0.0} s, Wachs {s.Client.Inventory.CountOf(ItemIds.Beeswax)}");
        await Seconds(2.5);
        StillHungry("Waben auspressen");
        if (s.Client.Inventory.CountOf(ItemIds.Honeycomb) != 1) Fail($"eine Wabe sollte übrig sein: {s.Client.Inventory[0]}");
        RightMouse(false);
        await Seconds(0.3);
        Shot("kueche_08_honig_im_eimer");
        // Gegenprobe: dieselbe Wabe, neuer Druck, Blick auf den leeren Boden daneben. Jetzt wird sie gegessen
        await BuildingShot(s, "kueche_09_wabe_essen", V(3, 0, -1.7), V(2, 0, 0.5), 0.5);
        RightMouse(true);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Honeycomb) == 0 && s.Client.Stats is { Satiety: > 310 }, 5, "die letzte Wabe essen");
        RightMouse(false);

        // Lehmbackofen: halb und ganz geformt, dann aufgestellt
        feet = await BuildingSite(s);
        server.ClearInventoryForTest("Probe");
        floor = [];
        for (int x = -4; x <= 4; x++)
            for (int z = -5; z <= 1; z++) floor[P(x, -1, z)] = BlockIds.Stone;
        await PutBlocks(s, floor, "Boden");
        var oven = Workpieces.Making(BlockIds.ClayOven).Single();
        await HandTo(s, 0, new ItemStack(ItemIds.FireClay, oven.Cost + 2));
        var spot = P(0, 0, -2);
        Workpiece? Piece() => s.Client.Workpieces.GetValueOrDefault(spot);
        await BuildingShot(s, "kueche_10_feuerton", V(0, 0, 0), V(0, 0, -2), 0.5);
        s.Client.UseBlock(spot.Offset(0, -1, 0));
        await Until(() => s.WorkScreen.IsOpen && Piece() is { Kind: WorkKind.FireClay }, 3, "Feuerton liegt am Boden, Vorlagen offen");
        await Seconds(0.4);
        Shot("kueche_11_vorlagen");
        s.WorkScreen.Choose(oven.Id);
        await Until(() => Piece()?.Recipe == oven.Id, 3, "Ofen gewählt");
        async Task Layers(int first, int end)
        {
            for (int l = first; l < end; l++)
            {
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        if (oven.At(x, y, l)) s.Client.WorkAction(spot, WorkActionKind.Add, x, y, l, 1);
                await Seconds(0.3);
            }
        }
        await Layers(0, 4);
        await Until(() => Piece() is { } p && p.CurrentLayer() == 4, 4, "vier Schichten");
        await BuildingShot(s, "kueche_12_ofen_halb", V(0.3, 0.4, 0), V(0, 0.2, -2), 0.5);
        await Layers(4, oven.Layers - 1);
        await BuildingShot(s, "kueche_13_ofen_fast_fertig", V(0.3, 0.4, 0), V(0, 0.4, -2), 0.5);
        await Layers(oven.Layers - 1, oven.Layers);
        await Until(() => Piece() is null && s.Client.Inventory.CountOf(BlockIds.ClayOven) == 1, 4, "der Ofen ist im Gepäck");
        Note($"Lehmbackofen: {oven.Cost} Feuerton, übrig {s.Client.Inventory.CountOf(ItemIds.FireClay)}");
        await PutBlocks(s, new() { [spot] = BlockIds.ClayOven }, "Ofen");
        await BuildingShot(s, "kueche_14_ofen_steht", V(0.3, 0.4, 0), V(0, 0.4, -2), 0.5);

        // Kerzen im Topf: Fenster der Feuerstelle mit Wachs und Fasern, dann fertig
        var fire = P(2, 0, -2);
        await PutBlocks(s, new() { [fire] = BlockIds.Campfire }, "Feuerstelle");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Beeswax, 6));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.FlaxFibers, 2));
        server.LightForTest(fire);
        await BuildingShot(s, "kueche_15_topf_mit_wachs", V(2, 0, 0), V(2, 0.3, -2), 0.8);
        s.Client.UseBlock(fire);
        await Seconds(1);
        Shot("kueche_16_fenster_kerzen");
        ushort candle = Lamps.ByKey("candle").First;
        ItemStack Made() => server.ContainerSlotsForTest(fire)![ContainerRules.OutputSlot];
        for (int i = 0; i < 60 && Made().Id != candle; i++)
        {
            server.SetFireTemperatureForTest(fire, 300);
            server.SetProgressForTest(fire, 0.9999);
            await Seconds(0.1);
        }
        if (Made() != new ItemStack(candle, 2)) Fail($"zwei Kerzen erwartet, da liegt {Made()}");
        await Seconds(0.5);
        Shot("kueche_17_kerzen_fertig");
        s.Client.CloseInventory();
        s.InventoryScreen.Close();
        await BuildingSite(s);

        // Seiten
        foreach (var (item, name) in new (ushort, string)[] { (candle, "kerze"), (ItemIds.CheeseYoung, "kaese"), (ItemIds.BucketHoney, "honig"), (BlockIds.ClayOven, "ofen"), (ItemIds.BoneMeal, "knochenmehl") })
        {
            s.OpenLexicon($"item:{item}");
            await Seconds(1);
            Shot($"kueche_20_seite_{name}");
        }
        s.CloseLexicon();
        await Seconds(0.3);
    }
}
