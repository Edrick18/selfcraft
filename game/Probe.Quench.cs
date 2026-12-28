using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Heißes Metall: ohne Zange verbrennt man sich und lässt es fallen, im Wasser zischt und dampft es, und Eisen und Stahl werden hart und wieder zäh.</summary>
public partial class Probe
{
    private async Task QuenchLook(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        server.ClearLyingForTest();
        server.SetHealthForTest("Probe", 15);
        server.WeatherForce = WeatherForce.Clear;
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.Body.Position.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        ushort iron = Metals.Ingot(Metal.Iron), sword = Metals.Tool(Metal.Steel, MetalTool.Sword), pick = Metals.Tool(Metal.Steel, MetalTool.Pickaxe), axe = Metals.Tool(Metal.Iron, MetalTool.Axe),
            hammer = Metals.Tool(Metal.Steel, MetalTool.Hammer), knife = Metals.Tool(Metal.Iron, MetalTool.Knife), chisel = Chisels.Of(Metal.Steel);
        ItemStack Plain(ushort id) => new(id, 1);
        ItemStack Hard(ushort id) => Hardening.With(new ItemStack(id, 1), HardState.Quenched);
        ItemStack Done(ushort id) => Hardening.With(new ItemStack(id, 1), HardState.Tempered);
        ItemStack Hot(ushort id, double t) => Heat.With(new ItemStack(id, 1), t);
        byte brittle = Hardening.LookOf(HardState.Quenched, 0), done = Hardening.LookOf(HardState.Tempered, 0);

        // ---- Bühne: links ein Becken, rechts die Schmiede, hinten eine Wand mit Werkzeugwänden
        BlockPos barrel = P(0, 0, -3), forge = P(3, 0, -4), anvil = P(5, 0, -3), fire = P(3, 0, -1);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= 8; x++)
        for (int z = -8; z <= 5; z++)
        {
            b[P(x, -2, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = x >= 1 && z <= 0 ? BlockIds.Granite : Soil.Grass(2);
            for (int y = 0; y <= 5; y++) b[P(x, y, z)] = z == -8 && y <= 3 ? BlockIds.Planks : BlockIds.Air;
        }
        for (int x = -6; x <= -3; x++)
        for (int z = -5; z <= -2; z++) b[P(x, -1, z)] = BlockIds.Water;
        for (int x = -3; x <= 0; x++) b[P(x, 1, -7)] = b[P(x, 2, -7)] = Shelves.ToolWall;
        b[barrel] = BlockIds.Barrel;
        b[forge] = BlockIds.Forge;
        b[anvil] = BlockIds.AnvilSouth;
        b[fire] = BlockIds.Campfire;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(anvil) == BlockIds.AnvilSouth && At(P(-4, -1, -3)) == BlockIds.Water && At(P(0, 2, -7)) == Shelves.ToolWall, 8, "Bühne steht");
        server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.WaterLiquid, 40));
        await Seconds(1);

        // ---- Ohne Zange: Der heiße Barren wird aufgehoben, fällt aber gleich vor die Füße
        LookFrom(s, V(-1, 0, 3), V(-1, 0, 0.9));
        await Seconds(0.3);
        server.DropItemForTest(V(-1, 0.3, 0.9), Hot(iron, 1180));
        await Until(() => s.Client.Entities.Values.Any(e => e.ItemId == iron && Hardening.SplitLook(e.Look).Glow == 5), 3, "ein weißgelb glühender Barren liegt am Boden");
        await Seconds(0.5);
        Shot("haerten_01_barren_am_boden");
        float health = s.Client.Stats!.Health;
        LookFrom(s, V(-1, 0, 1.75), V(-1, 0, 0.85));
        await Until(() => s.Client.Stats!.Health < health - 1, 4, "verbrannt");
        await Seconds(0.35);
        Shot("haerten_02_faellt_hin");
        await Seconds(0.8);
        if (s.Client.Inventory.CountOf(iron) != 0) Fail("Der glühende Barren blieb ohne Zange im Gepäck");
        if (!s.Client.Entities.Values.Any(e => e.ItemId == iron)) Fail("Der glühende Barren ist verschwunden");
        Shot("haerten_03_liegt_vor_den_fuessen");
        Note($"Griff ohne Zange: Leben {health:0.0} → {s.Client.Stats!.Health:0.0}");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        health = s.Client.Stats!.Health;
        var lies = s.Client.Entities.Values.First(e => e.ItemId == iron).Position;
        LookFrom(s, new Vec3d(lies.X, feet.Y, lies.Z + 0.9), new Vec3d(lies.X, feet.Y, lies.Z));
        await Until(() => s.Client.Inventory.CountOf(iron) == 1, 5, "mit der Zange aufgehoben");
        await Seconds(0.4);
        if (s.Client.Stats!.Health < health - 0.4f) Fail("Mit der Zange verbrannt");
        Shot("haerten_04_mit_der_zange");

        // ---- Ins Wasser geworfen: zischt, brodelt und dampft
        server.ClearInventoryForTest("Probe");
        LookFrom(s, V(-3.9, 0, 0.2), V(-4.1, -0.3, -2.6));
        await Seconds(0.6);
        int clouds = s.Particles.SteamClouds;
        server.DropItemForTest(V(-4.1, 1.1, -2.5), Hot(iron, 1200));
        await Seconds(0.12);
        Shot("haerten_10_barren_faellt");
        await Until(() => s.Particles.SteamClouds > clouds, 3, "Dampf über dem Wasser");
        foreach (var (wait, name) in new[] { (0.12, "a"), (0.3, "b"), (0.45, "c"), (0.8, "d") })
        {
            await Seconds(wait);
            Shot($"haerten_11_barren_zischt_{name}");
        }
        await Until(() => server.LyingForTest().Any(x => x.Item.Id == iron && Heat.Of(x.Item) <= Heat.Ambient), 4, "der Barren ist kalt");
        await Until(() => s.Client.Entities.Values.Any(e => e.ItemId == iron && e.Look == 0), 2, "und sieht auch so aus");
        await Seconds(1);
        Shot("haerten_12_barren_kalt");

        // ---- Abschrecken im Fass, mit der Maus
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        LookFrom(s, V(0.3, 0, -1.2), V(0.05, 0.85, -3));
        await HandTo(s, 0, Hot(Selfcraft.Core.Content.ToolHeads.HeadOf(sword), 905)); // abschrecken lässt sich nur die Klinge ohne Stiel
        await Until(() => s.Player.HandLooks(Hardening.LookOf(HardState.Plain, 3)), 2, "die Klinge glüht orange in der Zange");
        Shot("haerten_20_klinge_glueht");
        await RightClickOnce(sneak: false);
        await Until(() => Hardening.StateOf(s.Client.Inventory[0]) == HardState.Quenched && s.Particles.SteamClouds > 0, 3, "abgeschreckt");
        Shot("haerten_21_fass_b");
        await Seconds(0.35);
        Shot("haerten_22_fass_c");
        await Until(() => s.Player.HandLooks(brittle), 2, "die Klinge schimmert graublau");
        await Seconds(1.6);
        Shot("haerten_23_klinge_sproede");
        if (server.ContainerSlotsForTest(barrel)[Barrels.LiquidSlot].Count != 39) Fail("Das Abschrecken kostet nicht genau einen Liter");
        Note("Abgeschreckt: " + ItemRegistry.Describe(s.Client.Inventory[0]));

        // ---- In offenes Wasser getaucht, mit der Maus
        LookFrom(s, V(-3.9, 0, -0.4), V(-4, -0.2, -2.7));
        await HandTo(s, 1, Hot(Selfcraft.Core.Content.ToolHeads.HeadOf(pick), 900));
        await Until(() => s.Player.Target is { } t && BlockRegistry.IsLiquid(At(t.Block)), 2, "das Wasser ist anvisiert");
        await RightClickOnce(sneak: false);
        await Until(() => Hardening.StateOf(s.Client.Inventory[1]) == HardState.Quenched, 3, "im Becken abgeschreckt");
        Shot("haerten_24_becken");
        await Seconds(1.5);

        // ---- Dieselbe Klinge in der Hand: ungehärtet, spröde, gehärtet
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        foreach (var (id, key) in new[] { (sword, "schwert"), (pick, "hacke"), (axe, "beil"), (hammer, "hammer"), (chisel, "meissel") })
        {
            LookFrom(s, V(-1.5, 0, -2.6), V(-1.5, 1.2, -8));
            foreach (var (stack, look, name) in new[] { (Plain(id), (byte)0, "1_blank"), (Hard(id), brittle, "2_sproede"), (Done(id), done, "3_gehaertet") })
            {
                await HandTo(s, 0, stack);
                await Until(() => s.Player.HandLooks(look), 2, $"{key} {name}");
                Shot($"haerten_30_hand_{key}_{name}");
            }
        }
        await HandTo(s, 0, ItemStack.Empty);

        // ---- Nebeneinander an der Wand: oben Schwerter und Spitzhacken, unten Äxte und Hämmer, jeweils ungehärtet, spröde, gehärtet, glühend
        void Hang(int y, ushort left, ushort right)
        {
            foreach (var (x, make) in new (int, Func<ushort, ItemStack>)[] { (-3, Plain), (-2, Hard), (-1, Done), (0, id => Hot(id, 1100)) })
            {
                server.PutInContainerForTest(P(x, y, -7), 0, make(left));
                server.PutInContainerForTest(P(x, y, -7), 2, make(right));
            }
        }
        Hang(2, sword, pick);
        Hang(1, axe, hammer);
        await Until(() => s.DisplayView.PartsAt(P(0, 1, -7)) == 2 && s.DisplayView.PartsAt(P(-3, 2, -7)) == 2, 4, "Werkzeuge hängen");
        LookFrom(s, V(-1.5, 0, -4.1), V(-1.5, 1.95, -7));
        await Seconds(0.6);
        Shot("haerten_40_wand");
        LookFrom(s, V(-2, 0.55, -5.55), V(-2, 2.35, -7));
        await Seconds(0.4);
        Shot("haerten_41_wand_nah");
        LookFrom(s, V(-2, 0, -5.55), V(-2, 1.35, -7));
        await Seconds(0.4);
        Shot("haerten_42_wand_unten");

        // ---- Am Boden
        LookFrom(s, V(-1.5, 0, 3.6), V(-1.5, 0.1, 1.9));
        foreach (var (x, stack) in new[] { (-3.0, Plain(sword)), (-2.0, Hard(sword)), (-1.0, Done(sword)), (0.0, Hot(sword, 880)) }) server.DropItemForTest(V(x, 0.2, 1.6), stack);
        await Seconds(0.8);
        Shot("haerten_43_boden");
        await Seconds(0.6);
        Shot("haerten_44_boden_gedreht");

        // ---- Im Gepäck
        server.ClearInventoryForTest("Probe");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        ushort[] row = [sword, pick, axe, hammer, chisel, knife, Metals.Scythe(Metal.Steel), ProspectItems.HammerOf(Metal.Steel), WarfareSample()];
        var room = Room(s);
        for (int i = 0; i < 9; i++)
        {
            server.SetSlotForTest("Probe", room[10 + i], Plain(row[i]));
            server.SetSlotForTest("Probe", room[20 + i], Hard(row[i]));
            server.SetSlotForTest("Probe", room[30 + i], Done(row[i]) with { Data = i * 40 });
        }
        double[] glows = [500, 700, 870, 1050, 1250];
        for (int i = 0; i < 5; i++) server.SetSlotForTest("Probe", i, Hot(i % 2 == 0 ? iron : Metals.Ingot(Metal.Steel), glows[i]));
        for (int i = 0; i < 3; i++) server.SetSlotForTest("Probe", 5 + i, Hot(sword, glows[i * 2]));
        server.SetSlotForTest("Probe", 8, Casting.Molten(Metal.Copper, 100, 1200));
        await Until(() => s.Client.Inventory[room[30]].Id == sword && s.Client.Inventory[8].Id == ItemIds.CrucibleMolten, 4, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("haerten_50_gepaeck");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---- Esse, Amboss, Feuerstelle
        server.ClearInventoryForTest("Probe");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        server.PutInContainerForTest(forge, 0, new ItemStack(ItemIds.Charcoal, 8));
        server.LightForTest(forge);
        server.SetFireTemperatureForTest(forge, 900);
        server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hot(sword, 870));
        server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Hot(axe, 1080));
        LookFrom(s, V(3, 0, -2.2), V(3, 0.75, -4));
        await Until(() => s.DisplayView.PartsAt(forge) >= 1 && s.AnvilView.ToolAt(anvil), 4, "Schwert in der Esse, Axt auf dem Amboss");
        await Seconds(0.6);
        Shot("haerten_60_esse");
        LookFrom(s, V(1.7, 0, -2.9), V(3, 0.75, -4));
        await Seconds(0.4);
        Shot("haerten_60_esse_seitlich");
        LookFrom(s, V(5.2, 0, -1.5), V(5, 0.9, -3));
        await Seconds(0.5);
        Shot("haerten_61_amboss_fertig");
        Note("Blickziel am Amboss: " + s.Hud.LookAtText.Replace("\n", " / "));
        server.SetOffHandForTest("Probe", ItemStack.Empty); // mit der Zange nähme der Klick das Schwert heraus, statt das Fenster zu öffnen
        await Until(() => s.Client.OffHand.IsEmpty, 2, "Zange weggelegt");
        s.Client.UseBlock(forge);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Forge, 3, "Esse offen");
        await Seconds(0.6);
        Shot("haerten_62_esse_fenster");
        Note("Esse: " + s.Client.Container!.Info.Replace("\n", " / "));
        s.SetInventoryOpen(false);
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hot(iron, 1000));
        LookFrom(s, V(3, 0, -2.2), V(3, 0.75, -4));
        await Seconds(1);
        Shot("haerten_62_esse_barren");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 12));
        server.LightCampfireForTest(fire);
        LookFrom(s, V(4.6, 0, 0.6), V(3, 0.7, -1));
        await HandTo(s, 0, Hard(Selfcraft.Core.Content.ToolHeads.HeadOf(sword)));
        s.Client.UseBlock(fire, sneak: true);
        await Until(() => s.DisplayView.PartsAt(fire) >= 1 && s.Client.Inventory[0].IsEmpty, 4, "die harte Klinge liegt über dem Feuer");
        await Seconds(0.8);
        Shot("haerten_63_anlassen");
        await Until(() => Hardening.Tempering(server.ContainerSlotsForTest(fire)[ContainerRules.InputSlot]), 120, "sie läuft an");
        await Seconds(0.8);
        Shot("haerten_64_angelassen");
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle offen");
        await Seconds(0.4);
        Shot("haerten_65_feuerstelle_fenster");
        Note("Feuerstelle: " + s.Client.Container!.Info.Replace("\n", " / "));
        s.SetInventoryOpen(false);

        // ---- Bei Nacht leuchtet die Glut
        s.Client.SendChat("/zeit 0");
        await Until(() => s.Client.Calendar.HourOfDay is < 0.5 or > 23.5, 3, "Mitternacht");
        await HandTo(s, 0, Hot(sword, 1000));
        LookFrom(s, V(1.2, 0, -0.6), V(4, 0.8, -4));
        server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Hot(axe, 1150));
        server.DropItemForTest(V(1.4, 0.3, -3.4), Hot(iron, 900));
        await Seconds(1);
        Shot("haerten_70_nacht");
        s.Client.SendChat("/zeit 11");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 11) < 0.5, 3, "Tag");

        await QuenchOthers(s, V, brittle, done, Hot(sword, 900), Hard(sword), Done(sword));

        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. new[] { barrel, forge, anvil, fire }.Select(p => (p, BlockIds.Air))]);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>Irgendeine härtbare Kriegswaffe aus Stahl.</summary>
    private static ushort WarfareSample() => ItemRegistry.All.Last(d => Hardening.MetalOf(d.Id) == Metal.Steel && d.Tool is { ExtraReach: > 0 }).Id;

    /// <summary>Der Mitspieler hält dieselbe Klinge: glühend, spröde, gehärtet.</summary>
    private async Task QuenchOthers(GameSession s, Func<double, double, double, Vec3d> at, byte brittle, byte done, ItemStack hot, ItemStack hard, ItemStack finished)
    {
        var server = s.Server!;
        await HandTo(s, 0, ItemStack.Empty);
        LookFrom(s, at(-2.6, 0, 3.2), at(-1.2, 0.95, 1.4));
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            Vec3d spot = at(-1.2, 0, 1.4), from = bernd.StartPosition;
            for (int k = 1; k <= 12; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / 12.0), MathF.PI * 0.75f, 0);
                await Seconds(0.05);
            }
            server.SetOffHandForTest("Bernd", new ItemStack(ItemIds.SteelTongs, 1));
            foreach (var (stack, look, name) in new[] { (hot, Hardening.Look(hot), "1_glueht"), (hard, brittle, "2_sproede"), (finished, done, "3_gehaertet") })
            {
                server.SetSlotForTest("Bernd", 0, stack);
                await Until(() => s.Others.HeldLookShown(bernd.PlayerId).Main == look, 4, "Bernds Klinge: " + name);
                await Seconds(0.8);
                Shot($"haerten_80_mitspieler_{name}");
            }
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
            bernd.Dispose();
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist weg");
    }
}
