using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Abläufe mit den Mengen und Zeiten von Vintage Story: Fässer mit Restzeit (Häute, Gerbbrühe, Beize, Färbebad), alle Stufen von Haut und Leinen im
/// Gepäck und in der Hand, ein Stapel Fleisch gart Stück für Stück, der Zementationsofen aus Feuerziegeln und die Artikel dazu.
/// </summary>
public partial class Probe
{
    private async Task RecipeTimes(GameSession s)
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
        ItemStack S(ushort id, int n = 1) => new(id, n);

        // ---------------- Fässer ----------------
        (string Name, ItemStack Raw, ItemStack Tank)[] brews =
        [
            ("eingeweichte_haut", S(ItemIds.Hide, 5), S(ItemIds.LimeWater, 50)),
            ("leder", S(ItemIds.TannedHide, 5), S(ItemIds.TanLiquid, 50)),
            ("beize", S(ItemIds.Linen, 10), S(ItemIds.WeakTan, 20)),
            ("faerbebad", S(ItemIds.DyeOf(Dye.Blue), 10), S(ItemIds.WaterLiquid, 10)),
            ("faerben", S(ItemIds.MordantLinen, 5), S(ItemIds.DyeBathOf(Dye.Red), 10)),
            ("ohne_beize", S(ItemIds.Linen, 5), S(ItemIds.DyeBathOf(Dye.Red), 10)),
        ];
        var tubs = Enumerable.Range(0, brews.Length).Select(i => feet.Offset(-5 + i * 2, 0, -4)).ToArray();
        server.SetBlocks([.. tubs.Select(t => (t, BlockIds.Barrel))]);
        await Until(() => tubs.All(t => At(t) == BlockIds.Barrel), 3, "sechs Fässer");
        for (int i = 0; i < tubs.Length; i++)
        {
            server.PutInContainerForTest(tubs[i], Barrels.LiquidSlot, brews[i].Tank);
            server.PutInContainerForTest(tubs[i], Barrels.InputSlot, brews[i].Raw);
        }
        await Seconds(1);
        server.PassDaysForTest(3 / 24.0); // drei Stunden, überall fehlt noch etwas
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        for (int i = 0; i < tubs.Length; i++)
        {
            LookFrom(s, new Vec3d(tubs[i].X + 0.5, feet.Y, tubs[i].Z + 2), tubs[i].Center);
            await Seconds(0.5);
            Note($"{brews[i].Name}: Blickziel „{s.Hud.LookAtText}“");
            s.Client.UseBlock(tubs[i]);
            await Until(() => s.Client.Container?.Pos == tubs[i], 3, "Fass offen");
            await Seconds(0.5);
            Note("  Fenster: " + Barrels.BrewText(s.Client.Container!.Slots, s.Client.Container.Progress));
            Shot($"rezept_0{i + 1}_fass_{brews[i].Name}");
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }
        LookFrom(s, new Vec3d(feet.X, feet.Y + 1.6, feet.Z + 1), new Vec3d(feet.X, feet.Y + 0.6, tubs[0].Z + 0.5));
        await Seconds(0.8);
        Shot("rezept_07_faesser");
        server.PassDaysForTest(DyeItems.Hours / 24);
        await Until(() => server.ContainerSlotsForTest(tubs[4])[Barrels.OutputSlot] == S(ItemIds.LinenOf(Dye.Red), 5)
            && server.ContainerSlotsForTest(tubs[2])[Barrels.OutputSlot] == S(ItemIds.MordantLinen, 10)
            && server.ContainerSlotsForTest(tubs[3])[Barrels.LiquidSlot] == S(ItemIds.DyeBathOf(Dye.Blue), 10), 5, "gebeizt, angesetzt und gefärbt");
        if (server.ContainerSlotsForTest(tubs[5])[Barrels.InputSlot] != S(ItemIds.Linen, 5)) Fail("ungebeiztes Leinen hat sich gefärbt");
        s.Client.SendChat("/zeit 11");

        // ---------------- Häute und Leinen ----------------
        ushort[] goods =
        [
            ItemIds.Hide, ItemIds.SoakedHide, ItemIds.ScrapedHide, ItemIds.TannedHide, ItemIds.Leather, ItemIds.OakBark,
            ItemIds.Linen, ItemIds.MordantLinen, ItemIds.LinenOf(Dye.Brown), ItemIds.LinenOf(Dye.Red),
        ];
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 3.5), new Vec3d(feet.X + 0.5, feet.Y + 1.2, feet.Z + 8));
        foreach (ushort id in new[] { ItemIds.SoakedHide, ItemIds.ScrapedHide, ItemIds.TannedHide, ItemIds.OakBark, ItemIds.MordantLinen })
        {
            await HandTo(s, 0, S(id));
            await Seconds(0.4);
            Shot("rezept_10_hand_" + ItemRegistry.Get(id).Key);
        }
        server.ClearInventoryForTest("Probe");
        var room = Room(s);
        for (int i = 0; i < goods.Length && i < room.Length; i++) server.SetSlotForTest("Probe", room[i], S(goods[i], 2));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("rezept_11_symbole");
        s.SetInventoryOpen(false);
        await Seconds(0.2);

        // ---------------- Garen Stück für Stück ----------------
        var fire = feet.Offset(-3, 0, 1);
        server.LightCampfireForTest(fire);
        await Until(() => At(fire) == BlockIds.CampfireLit, 4, "Feuerstelle brennt");
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.RawMeat, 12));
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Firewood, 3));
        LookFrom(s, new Vec3d(fire.X + 0.5, feet.Y, fire.Z + 2.4), fire.Center);
        await Seconds(0.4);
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Fenster der Feuerstelle");
        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot] is { Id: ItemIds.CookedMeat, Count: >= 2 }, 60, "zwei Stück sind fertig, der Rest gart weiter");
        await Seconds(0.6);
        string info = s.Client.Container!.Info;
        Note("Feuerstelle: " + info);
        if (!info.Contains("danach noch") || !info.Contains("Brennstoff")) Fail("Die Feuerstelle sagt nicht, was noch kommt: " + info);
        Shot("rezept_20_garen");
        s.SetInventoryOpen(false);
        server.SetBlocks((fire, BlockIds.Air));

        // ---------------- Zementationsofen aus Feuerziegeln ----------------
        var core = feet.Offset(4, 0, 2);
        var hatch = core.Offset(0, 0, 1);
        var oven = new List<(BlockPos, ushort)>();
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            oven.Add((core.Offset(dx, 1, dz), BlockIds.FireBrickWall));
            if (dx != 0 || dz != 0) oven.Add((core.Offset(dx, 0, dz), core.Offset(dx, 0, dz) == hatch ? BlockIds.FurnaceHatch : BlockIds.FireBrickWall));
        }
        oven.Add((core, BlockIds.CementationFurnace));
        server.SetBlocks([.. oven]);
        await Until(() => At(hatch) == BlockIds.FurnaceHatch, 3, "Ofen steht");
        if (server.FurnaceInfoForTest(core) is var closed && closed?.Contains("nicht geschlossen") != false) Fail("Ofen aus Feuerziegeln: " + closed);
        server.PutInContainerForTest(core, ContainerRules.FuelSlot, S(ItemIds.Coke, 20));
        server.PutInContainerForTest(core, ContainerRules.CementPackSlot, S(ItemIds.Charcoal, 40));
        server.PutInContainerForTest(core, ContainerRules.CementIronFirst, S(Metals.Ingot(Metal.Iron), 16));
        LookFrom(s, new Vec3d(core.X + 0.5, feet.Y, core.Z + 3.6), hatch.Center);
        await HoldIgnite(s, hatch);
        await Until(() => At(core) == BlockIds.CementationFurnaceLit, 3, "Zementationsofen brennt");
        server.SetCementationForTest(core, 1200, 0.3);
        LookFrom(s, new Vec3d(core.X - 1.9, feet.Y + 0.6, core.Z + 5.2), new Vec3d(core.X + 0.5, feet.Y + 1.3, core.Z + 0.5));
        await Seconds(1.5);
        Shot("rezept_30_zementationsofen");
        server.SetBlocks([(core.Offset(1, 1, 1), BlockIds.BrickWall)]);
        await Until(() => server.FurnaceInfoForTest(core)?.Contains("Feuerziegelmauern (1 darüber)") == true, 3, "eine gewöhnliche Ziegelmauer zählt nicht");

        // ---------------- Lexikon ----------------
        foreach (string page in new[] { "guide:farben", "guide:gerben", "guide:feuerstelle", "guide:oefen" })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.8);
            string shot = "rezept_40_lexikon_" + page[6..];
            Shot(shot + "_0");
            if (s.LexiconScreen.Overflow() is { } over) Fail($"Lexikon {page}: {over}");
            for (int i = 1; i <= 2; i++)
            {
                s.LexiconScreen.ScrollForProbe(620);
                await Seconds(0.4);
                Shot($"{shot}_{i}");
            }
            PressKeyDown(Key.Escape, true);
            PressKeyDown(Key.Escape, false);
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }
}
