using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Pilzzucht: Steintopf, Strohbeet, Pilzkasten und Stamm mit Kerben in allen Stufen, dann dasselbe von Hand.</summary>
public partial class Probe
{
    private static Mushroom Shroom(string key) => Mushrooms.All.Single(m => m.Key == key);

    /// <summary>Alle Stufen nebeneinander.</summary>
    private async Task ShroomFarmLooks(GameSession s)
    {
        var server = s.Server!;
        var feet = await ShroomSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        // Strohbeet: Auslegen, dann das volle Beet je Geflecht, vorn trocken, hinten nass
        var b = new Dictionary<BlockPos, ushort>();
        for (int k = 1; k <= ShroomBeds.BedStages; k++) b[P(-6 + k * 2, 0, -3)] = ShroomBeds.Bed(k * ShroomBeds.GrassPerStage);
        for (int web = 0; web < ShroomBeds.Webs; web++)
        {
            b[P(-4 + web * 2, 0, -5)] = ShroomBeds.Bed(ShroomFarm.GrassPerBed, web);
            b[P(-4 + web * 2, 0, -7)] = ShroomBeds.Bed(ShroomFarm.GrassPerBed, web, true);
        }
        for (int x = 5; x <= 7; x++) for (int z = -7; z <= -5; z++) b[P(x, 0, z)] = ShroomBeds.Bed(ShroomFarm.GrassPerBed, 3); // ein ganzes Feld
        await PutBlocks(s, b, "die Strohbeete liegen da");
        await BuildingShot(s, "zucht_01_beet_auslegen", V(-1, 0, -0.6), V(-1, 0.2, -3.4), 1.2);
        await BuildingShot(s, "zucht_02_beet_nah", V(1.1, 0, -1.2), V(1.9, 0.3, -3), 0.6);
        await HighShot(s, "zucht_03_beete_geflecht", V(-1, 1, -2.4), V(-1, 0, -6), 0.8);
        await BuildingShot(s, "zucht_04_beet_fein", V(0, 0, -3.6), V(0, 0.2, -5), 0.6);
        await BuildingShot(s, "zucht_05_beet_dicht", V(2, 0, -3.6), V(2, 0.2, -5), 0.6);
        await BuildingShot(s, "zucht_06_beetfeld", V(6, 0, -2.6), V(6, 0.2, -6), 0.6);

        // Pilzkasten: leer, halb, voll, beimpft, zugedeckt
        feet = await ShroomSite(s);
        b = [];
        for (int k = 0; k < 5; k++) b[P(-4 + k * 2, 0, -3)] = BlockIds.ShroomBox;
        await PutBlocks(s, b, "die Pilzkästen stehen da");
        for (int k = 1; k < 5; k++)
        {
            var at = P(-4 + k * 2, 0, -3);
            server.PutInContainerForTest(at, ShroomBeds.BoxCompost, new ItemStack(ItemIds.Compost, k == 1 ? 2 : 4));
            server.PutInContainerForTest(at, ShroomBeds.BoxManure, new ItemStack(ItemIds.Manure, k == 1 ? 1 : 4));
            if (k >= 3) server.PutInContainerForTest(at, ShroomBeds.BoxSpawn, SpawnItems.Of(Shroom("field_mushroom")));
            if (k >= 4) server.PutInContainerForTest(at, ShroomBeds.BoxEarth, new ItemStack(BlockIds.Dirt, 1));
        }
        await Until(() => s.Client.Displays.TryGetValue(P(4, 0, -3), out var full) && full.Length > 0, 5, "der Inhalt ist zu sehen");
        await HighShot(s, "zucht_10_kaesten", V(0, 1, 0.6), V(0, 0.3, -3), 1);
        await BuildingShot(s, "zucht_11_kasten_leer", V(-4, 0, -1.3), V(-4, 0.4, -3), 0.6);
        await BuildingShot(s, "zucht_12_kasten_halb", V(-2, 0, -1.3), V(-2, 0.4, -3), 0.6);
        await BuildingShot(s, "zucht_13_kasten_beimpft", V(2, 0, -1.3), V(2, 0.4, -3), 0.6);
        await BuildingShot(s, "zucht_14_kasten_zugedeckt", V(4, 0, -1.3), V(4, 0.4, -3), 0.6);

        // Stamm: angekerbt, fertig, mit Brut, versiegelt; Birke längs, Eiche und Kiefer quer
        feet = await ShroomSite(s);
        ushort[] woods = [BlockIds.BirchLog, BlockIds.Log, BlockIds.PineLog];
        for (int w = 0; w < woods.Length; w++)
            for (int k = 0; k < 4; k++)
            {
                int axis = w == 1 ? LaidLogs.AlongX : LaidLogs.AlongZ;
                var at = P(-3 + k * 2, 0, -3 - w * 2);
                ushort log = ShroomLogs.Of(LaidLogs.Laid(woods[w], axis));
                server.SetShapedForTest(at, log, ShroomLogs.Shape(axis, k == 0 ? 3 : ShroomLogs.Notches.Length));
                if (k >= 2) server.PutInContainerForTest(at, ShroomLogs.SpawnSlot, SpawnItems.Of(Shroom("oyster")));
                if (k >= 3) server.PutInContainerForTest(at, ShroomLogs.SealSlot, new ItemStack(ItemIds.Beeswax, 1));
            }
        await Until(() => s.Client.Displays.TryGetValue(P(3, 0, -7), out var full) && full.Length > 0, 5, "Brut in den Kerben");
        await HighShot(s, "zucht_20_staemme", V(0, 1, 0.4), V(0, 0.3, -4.4), 1.2);
        await BuildingShot(s, "zucht_21_birke_gekerbt", V(-1, 0, -1.4), V(-1, 0.7, -3), 0.6);
        await BuildingShot(s, "zucht_22_birke_brut", V(1.2, 0, -1.4), V(1, 0.7, -3), 0.6);
        await BuildingShot(s, "zucht_23_birke_versiegelt", V(3.4, 0, -1.4), V(3, 0.7, -3), 0.6);
        await BuildingShot(s, "zucht_24_eiche_versiegelt", V(3.3, 0, -3.8), V(3, 0.7, -5), 0.6);

        // Brut im Steintopf: mit Gras, mit Pilz, versiegelt, durchwachsen, daneben zwei Portionen
        feet = await ShroomSite(s);
        ItemStack grass = new(ItemIds.DryGrass, 8), bolete = new(StuffItems.Porcino, 1), water = new(ItemIds.BucketWater, 1, 5);
        ItemStack Fill(ItemStack crock, ItemStack part) => SpawnItems.Fill(crock, part, out _) ?? crock;
        var half = Fill(new ItemStack(ItemIds.Crock, 1), grass);
        var all = Fill(Fill(half, bolete), water);
        var grown = SpawnItems.Grow(SpawnItems.Seal(all), ShroomFarm.CrockMinutes);
        ItemStack[] row = [half, all, SpawnItems.Seal(all), grown, SpawnItems.Of(Shroom("bolete"), 2)];
        b = [];
        for (int k = 0; k < row.Length; k++) b[P(-2 + k, 0, -2)] = BlockIds.GroundStorage;
        await PutBlocks(s, b, "Platz für die Töpfe");
        for (int k = 0; k < row.Length; k++) server.PutInContainerForTest(P(-2 + k, 0, -2), 0, row[k]);
        await Until(() => s.Client.Displays.TryGetValue(P(2, 0, -2), out var last) && last.Length > 0, 5, "die Töpfe stehen da");
        await BuildingShot(s, "zucht_30_toepfe", V(0, 0, 0), V(0, 0.1, -2), 1);
        await BuildingShot(s, "zucht_31_toepfe_nah", V(-1.5, 0, -0.9), V(-1.5, 0.1, -2), 0.6);
        await BuildingShot(s, "zucht_32_toepfe_nah", V(1, 0, -0.9), V(1, 0.1, -2), 0.6);
        await HandTo(s, 0, SpawnItems.Of(Shroom("bolete"), 3));
        await BuildingShot(s, "zucht_33_brut_in_der_hand", V(0, 0, 0.6), V(0, 0.8, -3), 0.8);
        await ShroomSite(s);
    }

    /// <summary>Der Bauplatz unter freiem Himmel: Liegt er am Hang, kommt auch der Berg darüber weg. Wiesenpilze wachsen nur dort, und die Bilder werden heller.</summary>
    private async Task<BlockPos> ShroomSite(GameSession s)
    {
        var feet = await BuildingSite(s);
        var above = new List<(BlockPos, ushort)>();
        for (int y = 13; y <= 80; y++)
        for (int x = -16; x <= 16; x++)
        for (int z = -16; z <= 12; z++)
        {
            var p = feet.Offset(x, y, z);
            if (s.Client.World.GetBlock(p) != BlockIds.Air) above.Add((p, BlockIds.Air));
        }
        if (above.Count == 0) return feet;
        s.Server!.SetBlocks([.. above]);
        await Until(() => above.TrueForAll(b => s.Client.World.GetBlock(b.Item1) == BlockIds.Air), 15, "der Himmel über dem Bauplatz ist frei");
        await Seconds(2);
        return feet;
    }

    /// <summary>Was wächst: jeder Wirt mit jeder Art, die er trägt, am ersten Tag des ersten Schubs; dazu das Infofeld in jeder Stufe und das Ende.</summary>
    private async Task ShroomFarmGrows(GameSession s)
    {
        var server = s.Server!;
        s.Client.SendChat("/wetter klar");
        server.AirTemperatureForTest = 16;
        var feet = await ShroomSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        static int Good(MyceliumHost host) => (int)ShroomFarm.RhythmOf(host).RunUp;
        async Task Days(int days)
        {
            server.PassShroomDaysForTest(days, 1);
            s.Client.SendChat("/zeit 10");
            await Seconds(0.8);
        }
        async Task Says(BlockPos at, Vec3d from, string shot, string part)
        {
            LookFrom(s, from, new Vec3d(at.X + 0.5, at.Y + (at.Y < feet.Y ? 1 : 0.4), at.Z + 0.5)); // am Boden zählt, wo der Blick auftrifft
            await Seconds(0.4); // sonst steht noch der Text vom vorigen Blick da
            await Until(() => s.Player.Target is { } t && t.Block == at && s.Hud.LookAtText.Contains(part), 4, $"{shot}: „{part}“ im Infofeld, da steht „{s.Hud.LookAtText}“");
            Note($"{shot}: {s.Hud.LookAtText.Replace("\n", " / ")}");
            Shot(shot);
        }
        void Spawned(BlockPos at, ushort block, MyceliumHost host, Mushroom kind)
        {
            if (host == MyceliumHost.LaidLog) server.SetShapedForTest(at, block, ShroomLogs.Shape(LaidLogs.AxisOf(ShroomLogs.Whole(block)), ShroomLogs.Notches.Length));
            else server.SetBlocks((at, block));
            (int, ItemStack)[] parts = host switch
            {
                MyceliumHost.LaidLog => [(ShroomLogs.SpawnSlot, SpawnItems.Of(kind)), (ShroomLogs.SealSlot, new(ItemIds.Beeswax, 1))],
                MyceliumHost.StrawBed => [(ShroomBeds.BedStraw, new(ItemIds.DryGrass, 16)), (ShroomBeds.BedSpawn, SpawnItems.Of(kind))],
                _ => [(ShroomBeds.BoxCompost, new(ItemIds.Compost, 4)), (ShroomBeds.BoxManure, new(ItemIds.Manure, 4)), (ShroomBeds.BoxSpawn, SpawnItems.Of(kind)), (ShroomBeds.BoxEarth, new(BlockIds.Dirt, 1))],
            };
            foreach (var (slot, item) in parts) server.PutInContainerForTest(at, slot, item);
            server.PlantFarmForTest(kind.Id, at, host);
        }

        // Strohbeete: jede Art, die im Stroh lebt
        var straw = Mushrooms.All.Where(k => ShroomFarm.Fits(k, MyceliumHost.StrawBed)).ToArray();
        for (int k = 0; k < straw.Length; k++) Spawned(P(-3 + k * 2, 0, -3), ShroomBeds.Bed(16, 1), MyceliumHost.StrawBed, straw[k]);
        await Seconds(0.5);
        await Says(P(-3, 0, -3), V(-3, 0, -1), "zucht_50_beet_info", $"breitet sich aus, noch {Good(MyceliumHost.StrawBed)} Tage");
        await Days(Good(MyceliumHost.StrawBed));
        await HighShot(s, "zucht_51_beete_tragen", V(0, 1, 0.2), V(0, 0.3, -3), 1);
        for (int k = 0; k < straw.Length; k++) await BuildingShot(s, $"zucht_52_beet_{straw[k].Key}", V(-3 + k * 2, 0, -1.3), V(-3 + k * 2, 0.5, -3), 0.6);
        await Says(P(-3, 0, -3), V(-3, 0, -1), "zucht_53_beet_traegt_info", "Pilze");
        server.ClearInventoryForTest("Probe");
        await RightClickOnce();
        await Until(() => CarriedCount(s, straw[0].Id) >= 2, 3, "ein Griff pflückt das ganze Beet");
        await Says(P(-3, 0, -3), V(-3, 0, -1), "zucht_54_beet_ruht_info", "ruht, noch");

        // Pilzkästen: im Dunkeln gewachsen, dann aufgedeckt
        feet = await ShroomSite(s);
        var box = Mushrooms.All.Where(k => ShroomFarm.Fits(k, MyceliumHost.Box)).ToArray();
        for (int k = 0; k < box.Length; k++) Spawned(P(-2 + k * 2, 0, -3), BlockIds.ShroomBox, MyceliumHost.Box, box[k]);
        await Says(P(-2, 0, -3), V(-2, 0, -1), "zucht_55_kasten_zu_hell", "zu hell");
        var shade = new List<BlockPos>();
        for (int x = -4; x <= box.Length * 2; x++) for (int z = -5; z <= -1; z++) for (int y = 0; y <= 1; y++)
            if (y == 1 || x == -4 || x == box.Length * 2 || z is -5 or -1) shade.Add(P(x, y, z));
        server.SetBlocks([.. shade.Select(p => (p, BlockIds.Stone))]);
        await Seconds(0.8);
        await Days(Good(MyceliumHost.Box));
        server.SetBlocks([.. shade.Select(p => (p, BlockIds.Air))]);
        await Seconds(0.8);
        await HighShot(s, "zucht_56_kaesten_tragen", V(0, 1, 0.2), V(0, 0.3, -3), 1);
        for (int k = 0; k < box.Length; k++) await BuildingShot(s, $"zucht_57_kasten_{box[k].Key}", V(-2 + k * 2, 0, -1.3), V(-2 + k * 2, 0.6, -3), 0.6);

        // Liegende Stämme: Baumpilze an der Rinde, andere obenauf und daneben
        feet = await ShroomSite(s);
        ushort[] woods = [BlockIds.BirchLog, BlockIds.Log, BlockIds.PineLog, .. LaidLogs.Blocks.Select(LaidLogs.LogOf)];
        (Mushroom Kind, ushort Wood)[] logs = [.. Mushrooms.All.Where(k => ShroomFarm.Fits(k, MyceliumHost.LaidLog))
            .Select((k, n) => (k, woods[(n % 3)..].Concat(woods).FirstOrDefault(w => ShroomFarm.Fits(k, MyceliumHost.LaidLog, Trees.DefOf(w)?.Kind)))).Where(l => l.Item2 != 0)];
        const int row = 5;
        (int X, int Z) Lies(int k) => (-6 + k % row * 3, -3 - k / row * 4);
        for (int k = 0; k < logs.Length; k++)
            Spawned(P(Lies(k).X, 0, Lies(k).Z), ShroomLogs.Of(LaidLogs.Laid(logs[k].Wood, k % 2 == 0 ? LaidLogs.AlongX : LaidLogs.AlongZ)), MyceliumHost.LaidLog, logs[k].Kind);
        await Seconds(0.5);
        await Says(P(-6, 0, -3), V(-6, 0, -1), "zucht_60_stamm_info", $"breitet sich aus, noch {Good(MyceliumHost.LaidLog)} Tage");
        await Days(Good(MyceliumHost.LaidLog));
        await HighShot(s, "zucht_61_staemme_tragen", V(0, 1, 1), V(0, 0.3, -4.6), 1.2);
        for (int k = 0; k < logs.Length; k++) await BuildingShot(s, $"zucht_62_stamm_{logs[k].Kind.Key}", V(Lies(k).X + 0.9, 0, Lies(k).Z + 2.1), V(Lies(k).X, 0.6, Lies(k).Z), 0.6);

        // In der Erde: neben einem gepflanzten Baum, die Wiesenart daneben im Freien
        feet = await ShroomSite(s);
        server.SetBlocks([.. Enumerable.Range(0, 5).Select(y => (P(3, y, -4), BlockIds.Log))]);
        await HandTo(s, 0, SpawnItems.Of(Shroom("chanterelle"), 2));
        await Says(P(-3, -1, -3), V(-3, 0, -1), "zucht_70_boden_nimmt_nicht_an", "wächst nur in der Erde neben lebenden");
        LookFrom(s, V(1, 0, -1), V(1, -0.1, -3));
        await Seconds(0.4);
        await RightClickOnce();
        await Until(() => server.FarmForTest(P(1, -1, -3)) is not null, 3, "Brut in der Erde");
        await Says(P(1, -1, -3), V(1, 0, -1), "zucht_71_boden_info", "breitet sich aus, noch 108 Tage");
        await HandTo(s, 0, SpawnItems.Of(Shroom("puffball"), 1));
        LookFrom(s, V(-4, 0, -1), V(-4, 0, -3));
        await Seconds(0.4);
        await RightClickOnce();
        await Until(() => server.FarmForTest(P(-4, -1, -3)) is not null, 3, "Brut im Grasboden der Wiese");
        await Days(108);
        await HighShot(s, "zucht_72_am_baum", V(1, 1, 1.4), V(1.6, 0.3, -4), 1.2);
        await HighShot(s, "zucht_73_auf_der_wiese", V(-4, 1, 3), V(-4, 0, -3), 1);
        await ShroomSite(s);
        server.AirTemperatureForTest = null;
    }

    /// <summary>Von Hand: Beet auslegen mit gehaltener Taste, beimpfen; Kasten füllen; Stamm kerben, beimpfen, versiegeln.</summary>
    private async Task ShroomFarmDeeds(GameSession s)
    {
        var server = s.Server!;
        var feet = await ShroomSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        async Task Aim(BlockPos at, Vec3d from, Vec3d to, string what)
        {
            await BuildingShot(s, what, from, to, 0.6);
            await Until(() => s.Player.Target is { } t && t.Block == at, 3, what + ": im Blick");
        }

        // Beet: Taste halten, bis alle sechzehn liegen
        await HandTo(s, 0, new ItemStack(ItemIds.DryGrass, 20));
        await Aim(P(0, -1, -2), V(0, 0, 0), V(0, 0, -2), "zucht_40_gras_vor_erde");
        RightMouse(true);
        await Until(() => ShroomBeds.IsFullBed(At(P(0, 0, -2))), 5, "das Beet ist voll");
        await Seconds(0.8);
        RightMouse(false);
        if (s.Client.Inventory[0].Count != 4) Fail($"sechzehn Trockengras sind ein Beet, übrig sind {s.Client.Inventory[0].Count} statt 4");
        if (ShroomBeds.IsBed(At(P(0, 0, -1))) || ShroomBeds.IsBed(At(P(0, 0, -3)))) Fail("ein zweites Beet daneben");
        Shot("zucht_41_beet_gelegt");
        await HandTo(s, 0, SpawnItems.Of(Shroom("wine_cap"), 2));
        await RightClickOnce();
        await Until(() => ShroomBeds.LookOf(At(P(0, 0, -2))).Web == 1, 3, "Brut auf dem Stroh");
        await Seconds(0.4);
        Shot("zucht_42_beet_beimpft");

        // Kasten hinstellen und füllen
        await HandTo(s, 0, new ItemStack(BlockIds.ShroomBox, 1));
        await Aim(P(2, -1, -2), V(2, 0, 0), V(2, 0, -2), "zucht_43_kasten_in_der_hand");
        await RightClickOnce();
        await Until(() => At(P(2, 0, -2)) == BlockIds.ShroomBox, 3, "der Kasten steht");
        ItemStack[] parts = [new(ItemIds.Compost, 4), new(ItemIds.Manure, 4), SpawnItems.Of(Shroom("field_mushroom")), new(BlockIds.Dirt, 1)];
        for (int k = 0; k < parts.Length; k++)
        {
            int slot = k;
            await HandTo(s, 0, parts[k]);
            LookTo(s, V(2, 0.3, -2));
            await Seconds(0.2);
            await RightClickOnce();
            await Until(() => s.Client.Displays.TryGetValue(P(2, 0, -2), out var shown) && shown[slot].Id == parts[slot].Id, 3, $"{ItemRegistry.Get(parts[slot].Id).Name} im Kasten");
            await Seconds(0.4);
            Shot($"zucht_44_kasten_{k + 1}");
        }

        // Stamm: Birke mit gehaltener Taste, Eiche nur mit Umschalt
        foreach (var (wood, x, sneak) in new[] { (BlockIds.BirchLog, -2, false), (BlockIds.Log, -4, true) })
        {
            var at = P(x, 0, -2);
            await PutBlocks(s, new() { [at] = LaidLogs.Laid(wood, LaidLogs.AlongX) }, "der Stamm liegt da");
            await HandTo(s, 0, new ItemStack(ItemIds.FlintKnife, 1));
            await Aim(at, V(x, 0, -0.3), V(x, 0.7, -2), $"zucht_45_messer_{(sneak ? "eiche" : "birke")}");
            if (sneak) ShiftKey(true);
            await Seconds(0.2);
            double from = Time.GetTicksMsec();
            RightMouse(true);
            await Until(() => ShroomLogs.Is(At(at)) && ShroomLogs.Count(s.Client.World.ShapeAt(at)) >= 2, 4, "zwei Kerben");
            Shot($"zucht_46_kerben_{(sneak ? "eiche" : "birke")}");
            await Until(() => ShroomLogs.Count(s.Client.World.ShapeAt(at)) >= 4, 4, "mit gehaltenem Umschalt weiter");
            if (sneak) ShiftKey(false); // und ohne auch
            await Until(() => ShroomLogs.Count(s.Client.World.ShapeAt(at)) == ShroomLogs.Notches.Length, 6, "alle Kerben");
            Note($"Sechs Kerben mit dem Feuersteinmesser: {(Time.GetTicksMsec() - from) / 1000:0.0} s");
            await Seconds(0.8);
            RightMouse(false);
            if (!ShroomLogs.Is(At(at)) || s.Client.Inventory[0].Data != 1) Fail($"nach sechs Kerben ist Schluss, ein Punkt Abnutzung; es sind {s.Client.Inventory[0].Data}");
            await HandTo(s, 0, SpawnItems.Of(Shroom("shiitake")));
            await RightClickOnce();
            await Until(() => s.Client.Displays.TryGetValue(at, out var shown) && shown.Length > 0, 3, "Brut in den Kerben");
            await HandTo(s, 0, new ItemStack(ItemIds.Beeswax, 1));
            await RightClickOnce();
            await Until(() => s.Client.Displays.TryGetValue(at, out var shown) && !shown[ShroomLogs.SealSlot].IsEmpty, 3, "versiegelt");
            await Seconds(0.4);
            Shot($"zucht_47_versiegelt_{(sneak ? "eiche" : "birke")}");
        }
        await ShroomSite(s);
    }
}
