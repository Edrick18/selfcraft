using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vorrat, Teil Salz: Siedepfanne hinstellen, Meerwasser eingießen, sieden, Salz herausnehmen; Fässer vor und nach dem Pökeln, ihr Fenster mit der
/// Restzeit, belegte Brote und alle neuen Stücke in der Hand.
/// </summary>
public partial class Probe
{
    private async Task Curing(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -10; x <= 10; x++)
        for (int z = -12; z <= 8; z++)
        {
            b[feet.Offset(x, -2, z)] = BlockIds.Stone;
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Seconds(1.5);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        async Task Click(Func<bool> done, string what)
        {
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            await Until(done, 3, what);
        }

        // ---------------- Siedepfanne ----------------
        var fire = feet.Offset(-1, 0, -4);
        var pan = fire.Offset(0, 1, 0);
        var second = feet.Offset(2, 0, -4);
        server.LightCampfireForTest(fire);
        server.LightCampfireForTest(second);
        await Until(() => At(fire) == BlockIds.CampfireLit && At(second) == BlockIds.CampfireLit, 4, "zwei Feuerstellen brennen");
        LookFrom(s, new Vec3d(fire.X + 0.9, feet.Y, fire.Z + 2.9), fire.Center + new Vec3d(0, 0.1, 0));
        await HandTo(s, 0, new ItemStack(Larder.CopperPan, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.8);
        Shot("vorrat_01_pfanne_in_der_hand");
        await Click(() => Modern.ItemOf(At(pan)) == Larder.CopperPan, "Pfanne auf der Feuerstelle");
        (int Water, int Salt) Pan() => server.SaltPanForTest(pan)!.Value;
        if (Modern.IsOn(At(pan))) Fail("die leere Pfanne siedet");
        LookFrom(s, new Vec3d(pan.X + 1.7, feet.Y, pan.Z + 2), pan.Center + new Vec3d(0, -0.4, 0));
        await Seconds(0.8);
        Shot("vorrat_02_pfanne_leer");
        for (int i = 1; i <= 2; i++)
        {
            await HandTo(s, 0, Larder.SeaBucket(Barrels.BucketLiters));
            if (i == 1) Note("Eimer: " + ItemRegistry.Describe(s.Client.Inventory[0]));
            LookFrom(s, new Vec3d(pan.X + 0.9, feet.Y, pan.Z + 2.2), pan.Center + new Vec3d(0, -0.3, 0));
            await Seconds(0.4);
            int want = i;
            await Click(() => Pan().Water > (want - 1) * 10 && s.Client.Inventory[0].Id == ItemIds.Bucket, i + ". Eimer Meerwasser");
        }
        await Until(() => Modern.IsOn(At(pan)), 3, "sie siedet");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, new Vec3d(pan.X + 1.7, feet.Y, pan.Z + 2), pan.Center + new Vec3d(0, -0.4, 0));
        await Seconds(2.5);
        Shot("vorrat_03_pfanne_siedet");
        LooksLike(s, "l Meerwasser");
        server.AdvanceSaltPanForTest(pan, Larder.BoilSeconds * 11);
        await Until(() => Pan().Salt >= 5, 3, "Kruste am Boden");
        await Seconds(1.2);
        Shot("vorrat_04_pfanne_kruste");
        LookFrom(s, new Vec3d(pan.X + 0.2, feet.Y + 0.6, pan.Z + 1.5), pan.Center + new Vec3d(0, -0.4, 0));
        await Seconds(0.15);
        Shot("vorrat_05_pfanne_von_oben");
        server.AdvanceSaltPanForTest(pan, Larder.BoilSeconds * 12);
        await Until(() => Pan() == (0, 10) && !Modern.IsOn(At(pan)), 4, "zwanzig Liter, zehn Salz");
        // daneben die aus Bronze, zum Vergleich
        server.SetBlocks([(second.Offset(0, 1, 0), Larder.BronzePan)]);
        await Until(() => At(second.Offset(0, 1, 0)) == Larder.BronzePan, 3, "Bronzepfanne");
        server.PutInContainerForTest(second.Offset(0, 1, 0), Larder.PanWaterSlot, new ItemStack(ItemIds.WaterLiquid, 30));
        LookFrom(s, new Vec3d(pan.X + 1.2, feet.Y, pan.Z + 2.1), pan.Center + new Vec3d(0, -0.4, 0));
        await Seconds(1.2);
        LooksLike(s, "10 Salz");
        Shot("vorrat_06_pfanne_salz");
        LookFrom(s, new Vec3d(feet.X + 1, feet.Y, fire.Z + 4.4), new Vec3d(feet.X + 1, feet.Y + 0.9, fire.Z + 0.5));
        await Seconds(1.2);
        Shot("vorrat_07_beide_pfannen");
        LookFrom(s, new Vec3d(pan.X + 0.9, feet.Y, pan.Z + 2.2), pan.Center + new Vec3d(0, -0.3, 0));
        await Seconds(0.3);
        await Click(() => s.Client.Inventory.CountOf(ItemIds.Salt) == 10 && Pan() == (0, 0), "Salz in der Hand");
        await Seconds(0.7);
        Shot("vorrat_08_salz_in_der_hand");
        server.SetBlocks([(pan, BlockIds.Air), (second.Offset(0, 1, 0), BlockIds.Air), (fire, BlockIds.Air), (second, BlockIds.Air)]);

        // ---------------- Fässer ----------------
        var tubs = Enumerable.Range(0, 6).Select(i => feet.Offset(-4 + i * 2 - (i > 2 ? 6 : 0) + 1, 0, i > 2 ? -3 : -5)).ToArray();
        server.SetBlocks([.. tubs.Select(t => (t, BlockIds.Barrel))]);
        await Until(() => tubs.All(t => At(t) == BlockIds.Barrel), 3, "sechs Fässer");
        void Fill(BlockPos t, ItemStack raw, ItemStack salt, ItemStack tank)
        {
            server.PutInContainerForTest(t, Larder.BarrelSaltSlot, salt);
            server.PutInContainerForTest(t, Barrels.LiquidSlot, tank);
            server.PutInContainerForTest(t, Barrels.InputSlot, raw);
        }
        ItemStack S(ushort id, int n) => new(id, n);
        Fill(tubs[0], S(ItemIds.RawMeat, 24), S(ItemIds.Salt, 48), default);
        Fill(tubs[1], S(ItemIds.RawFillet, 16), S(ItemIds.Salt, 32), default);
        Fill(tubs[2], S(ItemIds.RawMeat, 6), default, default); // ohne Salz
        Fill(tubs[3], S(ItemIds.Cabbage, 30), default, S(ItemIds.BrineLiquid, 40));
        Fill(tubs[4], S(ItemIds.Carrot, 24), default, S(ItemIds.BrineLiquid, 45));
        Fill(tubs[5], default, S(ItemIds.Salt, 5), S(ItemIds.WaterLiquid, 20)); // Salz fehlt noch
        server.ClearInventoryForTest("Probe");
        async Task Tub(int i, string name, string looks)
        {
            LookFrom(s, new Vec3d(tubs[i].X + 0.5, feet.Y, tubs[i].Z + 1.45), tubs[i].Center + new Vec3d(0, 0.25, 0));
            await Seconds(0.8);
            LooksLike(s, looks);
            Shot(name);
        }
        await Seconds(1.2);
        LookFrom(s, new Vec3d(tubs[4].X + 0.9, feet.Y, tubs[4].Z + 2.6), tubs[4].Center + new Vec3d(0, 0.2, 0));
        await Seconds(0.8);
        Shot("vorrat_09_fass_im_stehen");
        // auf einem Hocker, um in die Fässer zu sehen
        server.SetBlocks([(feet, BlockIds.Planks)]);
        await Until(() => At(feet) == BlockIds.Planks, 3, "Hocker");
        LookFrom(s, new Vec3d(feet.X + 0.3, feet.Y + 1, feet.Z + 0.3), new Vec3d(feet.X - 0.3, feet.Y + 0.4, feet.Z - 3.4));
        await Seconds(1);
        Shot("vorrat_10_faesser_vorher");
        await Tub(0, "vorrat_11_fass_fleisch_vorher", "Pökelfleisch, noch 4 Tage");
        await Tub(1, "vorrat_12_fass_fisch_vorher", "Pökelfisch, noch 4 Tage");
        await Tub(3, "vorrat_13_fass_kohl_vorher", "Sauerkraut, noch 5 Tage");
        await Tub(4, "vorrat_14_fass_moehren_vorher", "noch 5 Tage");
        // Fenster: Restzeit
        await Seconds(0.3);
        server.PassDaysForTest(1.5);
        LookFrom(s, new Vec3d(tubs[0].X + 0.5, feet.Y, tubs[0].Z + 1.45), tubs[0].Center);
        await Seconds(0.4);
        s.Client.UseBlock(tubs[0]);
        await Until(() => s.Client.Container is { Kind: ContainerKind.Barrel, Progress: > 0.3f }, 3, "Fass offen, die Zeit läuft");
        await Seconds(0.6);
        Shot("vorrat_15_fenster_poekeln");
        Note("Fenster: " + Larder.CureText(s.Client.Container!.Slots, s.Client.Container.Progress));
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.Client.UseBlock(tubs[5]);
        await Until(() => s.Client.Container?.Pos == tubs[5], 3, "Fass mit Wasser offen");
        await Seconds(0.6);
        Shot("vorrat_16_fenster_salz_fehlt");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        server.PassDaysForTest(Larder.PickleDays);
        await Until(() => server.ContainerSlotsForTest(tubs[0])[Barrels.OutputSlot] is { Id: ItemIds.CuredMeat, Count: 24 }
            && server.ContainerSlotsForTest(tubs[3])[Barrels.OutputSlot] is { Id: ItemIds.Sauerkraut, Count: 30 }, 4, "gepökelt und eingelegt");
        s.Client.SendChat("/zeit 11");
        LookFrom(s, new Vec3d(feet.X + 0.3, feet.Y + 1, feet.Z + 0.3), new Vec3d(feet.X - 0.3, feet.Y + 0.4, feet.Z - 3.4));
        await Seconds(1.5);
        Shot("vorrat_20_faesser_nachher");
        await Tub(0, "vorrat_21_fass_fleisch_nachher", "24 Pökelfleisch");
        await Tub(1, "vorrat_22_fass_fisch_nachher", "16 Pökelfisch");
        await Tub(3, "vorrat_23_fass_kohl_nachher", "30 Sauerkraut, 10 l Lake");
        await Tub(4, "vorrat_24_fass_moehren_nachher", "21 l Lake");
        LookFrom(s, new Vec3d(tubs[0].X - 1.4, feet.Y, tubs[0].Z + 2.4), tubs[0].Center);
        await Seconds(0.8);
        Shot("vorrat_25_fass_von_der_seite");

        // ---------------- Brot ----------------
        var board = feet.Offset(3, 0, -3);
        server.SetBlocks([(board, BlockIds.Planks), (board.Offset(0, 1, 0), BlockIds.BreadBoard), (board.Offset(1, 0, 0), BlockIds.Planks), (board.Offset(1, 1, 0), BlockIds.BreadBoard)]);
        await Until(() => At(board.Offset(1, 1, 0)) == BlockIds.BreadBoard, 3, "Brotbretter");
        ushort[][] plates = [[ItemIds.CuredMeat, ItemIds.PickledVegetables], [ItemIds.CuredFish, ItemIds.Sauerkraut]];
        for (int i = 0; i < 2; i++)
        {
            server.PutInContainerForTest(board.Offset(i, 1, 0), Sandwiches.BaseSlot, S(ItemIds.BreadSlice, 1));
            for (int k = 0; k < 2; k++) server.PutInContainerForTest(board.Offset(i, 1, 0), Sandwiches.FirstTopping + k, S(plates[i][k], 1));
        }
        LookFrom(s, new Vec3d(board.X + 1, feet.Y + 0.05, board.Z + 1.7), new Vec3d(board.X + 1, feet.Y + 1.05, board.Z + 0.5));
        await Seconds(1.5);
        Shot("vorrat_26_brote");

        // ---------------- In der Hand ----------------
        LookFrom(s, new Vec3d(feet.X + 3.5, feet.Y, feet.Z + 3.5), new Vec3d(feet.X + 3.5, feet.Y + 1.2, feet.Z + 8));
        foreach (var (id, name) in new[]
                 {
                     (Larder.RockSalt, "steinsalz"), (ItemIds.SaltLump, "brocken"), (ItemIds.Salt, "salz"), (ItemIds.BucketBrine, "eimer_lake"), (ItemIds.CuredMeat, "poekelfleisch"),
                     (ItemIds.CuredFish, "poekelfisch"), (ItemIds.PickledVegetables, "gemuese"), (ItemIds.Sauerkraut, "sauerkraut"), (Larder.BronzePan, "bronzepfanne"),
                 })
        {
            await HandTo(s, 0, id == ItemIds.BucketBrine ? Barrels.Bucket(ItemIds.BrineLiquid, 10) : new ItemStack(id, 1));
            await Seconds(0.7);
            Shot("vorrat_30_hand_" + name);
        }
        // Symbole
        server.ClearInventoryForTest("Probe");
        ushort[] icons = [Larder.RockSalt, ItemIds.SaltLump, ItemIds.Salt, Larder.CopperPan, Larder.BronzePan, ItemIds.CuredMeat, ItemIds.CuredFish, ItemIds.PickledVegetables, ItemIds.Sauerkraut];
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(icons[i], i + 1));
        server.SetSlotForTest("Probe", icons.Length, Barrels.Bucket(ItemIds.BrineLiquid, 10));
        server.SetSlotForTest("Probe", icons.Length + 1, Larder.SeaBucket(10));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("vorrat_40_symbole");
        s.SetInventoryOpen(false);
        s.OpenLexicon("guide:vorrat");
        await Seconds(0.9);
        Shot("vorrat_41_lexikon");
        for (int page = 2; page <= 4 && s.LexiconScreen.ScrollForProbe(620); page++)
        {
            await Seconds(0.4);
            Shot($"vorrat_41_lexikon_{page}");
        }
        s.CloseLexicon();
        MouseCapture.Capture();
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([(feet, BlockIds.Air), .. tubs.Select(t => (t, BlockIds.Air)), (board.Offset(0, 1, 0), BlockIds.Air), (board.Offset(1, 1, 0), BlockIds.Air), (board, BlockIds.Air), (board.Offset(1, 0, 0), BlockIds.Air)]);
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.6, feet.Z - 5));
        await Seconds(0.5);
    }

    /// <summary>Steht das beim Anschauen da?</summary>
    private void LooksLike(GameSession s, string part)
    {
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains(part)) Fail($"beim Anschauen fehlt „{part}“: {s.Hud.LookAtText}");
    }
}
