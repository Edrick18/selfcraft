using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Industrie: das Walzwerk. Eine Straße (Truhe → Greifer → Esse → Greifer → Walzwerk → Band → Truhe) an einer Dampfmaschine, daneben eines allein
/// an seiner Maschine für Nahbilder von allen Seiten: leer, während jedes Programms, steckengeblieben, vor einer Wand. Dann die Walzprodukte.
/// </summary>
public partial class Probe
{
    private async Task RollingMill(GameSession s)
    {
        var server = s.Server!;
        const int In = ContainerRules.MachineInSlot, Out = ContainerRules.MachineOutSlot;
        ushort iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel);
        ItemStack Hot(ushort id, int count = 1, double t = 1300) => Heat.With(new ItemStack(id, count), t);
        async Task Look(Vec3d from, Vec3d to, double wait = 0.7)
        {
            s.Player.Teleport(from);
            await Seconds(0.1);
            LookFrom(s, from, to);
            await Seconds(wait);
        }

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Aufbau ----------------
        var o = s.Player.WorldPosition.ToBlockPos().Offset(-3, 0, -5);
        BlockPos from = o, forge = o.Offset(2, 0, 0), mill = o.Offset(4, 0, 0), roller = o.Offset(5, 0, 0), to = o.Offset(8, 0, 0);
        BlockPos alone = o.Offset(4, 0, 8), engine = alone.Offset(-3, 0, 0);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -6; x <= 13; x++)
        for (int z = -7; z <= 14; z++)
        {
            for (int y = -4; y <= -2; y++) b[o.Offset(x, y, z)] = BlockIds.Stone;
            b[o.Offset(x, -1, z)] = BlockIds.Gravel;
            for (int y = 0; y <= 8; y++) b[o.Offset(x, y, z)] = BlockIds.Air;
        }
        ushort east = (ushort)(BlockIds.Grabber + 1);
        void Boiler(BlockPos at) // Dampfmaschine nach Osten, das Wasser gefasst unter ihr
        {
            foreach (var (x, z) in ((int, int)[])[(-1, 0), (1, 0), (0, -1), (0, 1)]) if (b[at.Offset(x, -1, z)] == BlockIds.Air) b[at.Offset(x, -1, z)] = BlockIds.BrickWall;
            b[at.Offset(0, -1, 0)] = BlockIds.Water;
            b[at] = Facings.Make(BlockIds.SteamEngine, 1);
        }
        void Stand(BlockPos at, int facing)
        {
            b[at] = (ushort)(Rolling.Mill + facing);
            b[at.Offset(0, 1, 0)] = (ushort)(Rolling.MillTop + facing);
        }
        b[from] = BlockIds.Chest; b[o.Offset(1, 0, 0)] = east; b[forge] = BlockIds.Forge; b[o.Offset(3, 0, 0)] = east;
        Stand(mill, 1);
        b[roller] = (ushort)(BlockIds.BeltRoller + 1); b[o.Offset(6, 0, 0)] = b[o.Offset(7, 0, 0)] = (ushort)(BlockIds.Conveyor + 1); b[to] = BlockIds.Chest;
        b[o.Offset(0, 1, 0)] = b[o.Offset(2, 1, 0)] = BlockIds.Axle;
        b[o.Offset(1, 1, 0)] = b[o.Offset(3, 1, 0)] = BlockIds.Distributor;
        // vom zweiten Verteiler nach Norden hinunter zum Walzwerk und weiter zur Bandrolle
        b[o.Offset(3, 1, -1)] = PowerNet.Gear(3, 4); b[o.Offset(3, 0, -1)] = PowerNet.Gear(0, 2); b[o.Offset(4, 0, -1)] = BlockIds.Distributor; b[o.Offset(5, 0, -1)] = PowerNet.Gear(1, 4);
        Boiler(o.Offset(-1, 1, 0));
        Stand(alone, 2);
        b[alone.Offset(-1, 0, 0)] = b[alone.Offset(-2, 0, 0)] = BlockIds.Axle;
        Boiler(engine);
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => Rolling.IsMill(s.Client.World.GetBlock(mill)) && Rolling.IsMill(s.Client.World.GetBlock(alone)), 10, "die Straße steht");
        foreach (var at in (BlockPos[])[o.Offset(-1, 1, 0), engine])
        {
            server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
            server.LightForTest(at);
        }
        await Until(() => server.PowerAt(mill).Supply == Mechanics.SteamEnginePower && server.PowerAt(alone).Supply == Mechanics.SteamEnginePower && server.PowerAt(roller).Ratio >= 1, 20, "beide Dampfmaschinen treiben");
        Note($"Leer: Straße {server.PowerAt(mill)}, allein {server.PowerAt(alone)}");

        // ---------------- Leer, von allen Seiten ----------------
        await Until(() => s.Mills.PoseAt(alone) is not null && s.Client.Displays.ContainsKey(alone), 5, "das Walzwerk wird gezeichnet");
        float r0 = s.Mills.PoseAt(alone)!.Value.Roll;
        await Seconds(0.5);
        if (s.Mills.PoseAt(alone)!.Value.Roll == r0) Fail("Leer drehen sich die Walzen nicht mit der Welle");
        await Look(Spot(alone, -0.9, 0, -1.9), Spot(alone, 0, 0.9, 0), 1);
        Note("Blickziel leer: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("Blech · leer")) Fail("Beim Anschauen fehlen Programm und Zustand");
        Shot("walz_01_vorn");
        await Look(Spot(alone, 2, 0, -1.2), Spot(alone, 0, 0.9, 0));
        Shot("walz_02_radseite");
        await Look(Spot(alone, 1.1, 0, 2), Spot(alone, 0, 0.9, 0));
        Shot("walz_03_hinten");
        await Look(Spot(alone, -1.6, 0, 1.7), Spot(alone, 0, 0.8, 0));
        Shot("walz_04_kastenseite");
        await Look(Spot(alone, -0.6, 1.2, -1.2), Spot(alone, 0, 1.3, 0));
        Shot("walz_05_oben");
        await Look(Spot(alone, -0.2, -0.6, -1.25), Spot(alone, 0, 0.6, 0));
        Shot("walz_06_grube");

        // ---------------- Ein Blech, von Anfang bis Ende ----------------
        // Von Hand mit der Zange eingelegt
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WoodTongs, 1));
        await Look(Spot(alone, -0.7, 0, -1.9), Spot(alone, 0, 0.75, 0));
        await HandTo(s, 0, Hot(iron));
        await Seconds(0.5);
        Shot("walz_10_mit_zange");
        int heard = s.PassesHeard;
        var begin = DateTime.UtcNow;
        s.Client.UseBlock(alone);
        await Until(() => server.ContainerSlotsForTest(alone)[In].Count == 1, 3, "der Barren liegt darin");
        for (int i = 0; i < 14; i++)
        {
            Shot($"walz_11_blech_{i:00}");
            if (i == 4) Note("Blickziel beim Walzen: " + s.Hud.LookAtText.Replace("\n", " / ") + $"; Stellung {s.Mills.PoseAt(alone)}");
            await Seconds(0.5);
        }
        await Until(() => server.LooseItemCount(ItemIds.IronPlate) == 1, 8, "das Blech fällt hinten heraus");
        double took = (DateTime.UtcNow - begin).TotalSeconds;
        Note($"Ein Blech in {took:0.0} s, {s.PassesHeard - heard} Stiche zu hören");
        if (took is < 7 or > 10.5) Fail($"Das Walzen dauert {took:0.0} s statt {RollMotion.Seconds:0}");
        if (s.PassesHeard - heard != RollMotion.Passes) Fail("Nicht jeder Stich ist zu hören");
        await Look(Spot(alone, 0.9, 0.4, 3.4), Spot(alone, 0, 0.1, 1.2));
        Shot("walz_12_liegt_dahinter");

        // ---------------- Die anderen Programme, mitten im Stich ----------------
        async Task To(RollProgram want)
        {
            await Look(Spot(alone, -0.5, 0, -1.9), Spot(alone, 0, 1.2, 0), 1.2);
            await HandTo(s, 0, ItemStack.Empty); // hinten aufgelesene Stücke wieder aus der Hand
            for (int i = 0; i < 4 && Rolling.View(s.Client.Displays[alone]).Program != want; i++)
            {
                var now = Rolling.View(s.Client.Displays[alone]).Program;
                s.Client.UseBlock(alone.Offset(0, 1, 0));
                await Until(() => Rolling.View(s.Client.Displays[alone]).Program != now, 3, "Handrad gedreht");
            }
        }
        async Task During(int pass, double share)
        {
            await Until(() => s.Mills.PoseAt(alone) is { } p && p.Progress >= RollMotion.StartOf(pass) + share * RollMotion.PassSeconds / RollMotion.Seconds, 12, $"Stich {pass + 1}");
        }
        foreach (var (program, bars) in new[] { (RollProgram.Rail, 1), (RollProgram.BoilerPlate, 2), (RollProgram.Tube, 1) })
        {
            await To(program);
            string name = Rolling.Name(program).ToLowerInvariant();
            await Look(Spot(alone, -0.45, 0.1, -1.6), Spot(alone, 0, 0.8, 0), 0.6);
            if (program == RollProgram.BoilerPlate)
            {
                server.PutInContainerForTest(alone, In, Hot(steel));
                await Seconds(1);
                Note("Blickziel mit einem von zwei Barren: " + s.Hud.LookAtText.Replace("\n", " / "));
                if (!s.Hud.LookAtText.Contains("1 von 2 Barren")) Fail("Beim Anschauen steht nicht, dass ein Barren fehlt");
                Shot("walz_20_wartet");
            }
            server.PutInContainerForTest(alone, In, Hot(steel, bars, 1400));
            await During(0, 0.6);
            Shot($"walz_21_{name}_stich1");
            await During(1, 0.55);
            Shot($"walz_21_{name}_stich2");
            await Look(Spot(alone, 0.55, 0.3, 1.9), Spot(alone, 0, 0.75, 0), 0.2);
            await During(2, 0.8);
            Shot($"walz_22_{name}_stich3");
            await During(4, 0.75);
            Shot($"walz_22_{name}_stich5");
            await During(5, 0.1);
            Shot($"walz_22_{name}_auslauf");
            var output = Rolling.RecipeFor(program, steel)!;
            await Until(() => server.LooseItemCount(output.Output) + s.Client.Inventory.CountOf(output.Output) == output.OutputCount, 5, $"{output.OutputCount} × {ItemRegistry.Get(output.Output).Name}");
        }

        // Von der Seite, in der Dämmerung: Glut, Zunder, Funken
        s.Client.SendChat("/zeit 22");
        await To(RollProgram.Sheet);
        await Look(Spot(alone, -1.9, 0, -0.9), Spot(alone, 0, 0.75, 0), 1.5);
        server.PutInContainerForTest(alone, In, Hot(iron, 1, 1450));
        await During(1, 0.24);
        for (int i = 0; i < 4; i++)
        {
            Shot($"walz_30_nacht_{i}");
            await Seconds(0.25);
        }
        await Look(Spot(alone, -0.4, 0, -1.7), Spot(alone, 0, 0.75, 0), 0.2);
        await During(3, 0.3);
        Shot("walz_31_nacht_vorn_0");
        await During(3, 0.6);
        Shot("walz_31_nacht_vorn_1");
        await Until(() => server.ContainerSlotsForTest(alone)[In].IsEmpty, 10, "fertig");
        s.Client.SendChat("/zeit 10");

        // ---------------- Steckengeblieben und vor einer Wand ----------------
        server.PutInContainerForTest(alone, In, Hot(iron, 1, 1100));
        await During(2, 0.6);
        server.SetBlocks((alone.Offset(-1, 0, 0), BlockIds.Air));
        await Until(() => server.PowerAt(alone).Ratio == 0 && s.Client.WorksRate(alone) == 0, 3, "ohne Welle");
        await Seconds(0.5);
        var held = s.Mills.PoseAt(alone)!.Value;
        await Seconds(1);
        if (s.Mills.PoseAt(alone)!.Value.Roll != held.Roll || s.Mills.PoseAt(alone)!.Value.Progress != held.Progress) Fail("Ohne Welle bewegt sich das Stück weiter");
        server.PutInContainerForTest(alone, In, Hot(iron, 1, 600));
        await Look(Spot(alone, -0.7, 0, -1.8), Spot(alone, 0, 0.75, 0), 1.2);
        Note("Blickziel kalt: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("zu kalt") || !s.Hud.LookAtText.Contains("die Welle steht")) Fail("Beim Anschauen steht nicht, warum es feststeckt");
        Shot("walz_40_steckt");
        await HandTo(s, 0, ItemStack.Empty);
        s.Client.UseBlock(alone);
        await Until(() => s.Client.Inventory[0].Id == iron, 3, "herausgenommen");
        server.SetBlocks([(alone.Offset(-1, 0, 0), BlockIds.Axle), (alone.Offset(0, 0, 1), BlockIds.BrickWall)]);
        server.PutInContainerForTest(alone, In, Hot(iron, 1, 1400));
        await Until(() => Rolling.View(s.Client.Displays[alone]).State == RollState.Blocked, 14, "vor der Wand bleibt es liegen");
        await Look(Spot(alone, -1.3, 0, -1.5), Spot(alone, 0, 0.8, 0.2), 0.8);
        Shot("walz_41_blockiert");
        server.SetBlocks((alone.Offset(0, 0, 1), BlockIds.Air));
        await Until(() => server.ContainerSlotsForTest(alone)[Out].IsEmpty, 3, "wieder frei, fällt es heraus");

        // ---------------- Die Straße ----------------
        server.ClearInventoryForTest("Probe");
        server.PutInContainerForTest(forge, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 60));
        server.LightForTest(forge);
        server.SetFireTemperatureForTest(forge, 1300);
        server.PutInContainerForTest(from, 0, new ItemStack(iron, 2));
        await Look(Spot(o, 3.2, 0, 4.6), Spot(o, 3.4, 0.9, 0), 1);
        Shot("walz_50_strasse");
        begin = DateTime.UtcNow;
        await Until(() => Rolling.View(s.Client.Displays[mill]).State == RollState.Works, 90, "der erste kalte Barren ist durchgeglüht im Walzwerk");
        Note($"Vom kalten Barren in der Truhe bis zwischen die Walzen: {(DateTime.UtcNow - begin).TotalSeconds:0} s");
        await Seconds(2);
        Shot("walz_51_strasse_walzt");
        await Look(Spot(mill, 1.3, 0, 2), Spot(mill, 0.1, 0.8, 0), 1);
        Shot("walz_52_strasse_nah");
        int Sheets() => server.ContainerSlotsForTest(to).Where(x => x.Id == ItemIds.IronPlate).Sum(x => x.Count);
        int lying = server.LooseItemCount(ItemIds.IronPlate);
        await Look(Spot(mill, 2.6, 0, 1.9), Spot(mill, 1, 0.7, 0), 0.2);
        await Until(() => server.LooseItemCount(ItemIds.IronPlate) > lying, 20, "das Blech liegt auf dem Band");
        await Seconds(0.3);
        Shot("walz_53_band");
        await Until(() => Sheets() == 2, 90, "zwei Bleche in der Truhe");
        await Look(Spot(o, 7.2, 0, -3.6), Spot(o, 4, 0.8, 0), 0.8);
        Shot("walz_54_strasse_hinten");

        // ---------------- Die Walzprodukte ----------------
        ushort[] goods = [ItemIds.RailProfile, ItemIds.BoilerPlate, ItemIds.SteelTube];
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        foreach (ushort id in (ushort[])[.. goods, ItemIds.IronPlate, Rolling.Mill])
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Look(Spot(o, 10, 0, 6), Spot(o, 6, 1.4, 9), 0.8);
            Shot($"walz_60_hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        var ground = o.Offset(10, 0, 4);
        for (int i = 0; i < goods.Length; i++) server.DropItemForTest(Spot(ground, i * 0.9 - 0.9, 0.3, 0), new ItemStack(goods[i], 1));
        server.DropItemForTest(Spot(ground, 1.8, 0.3, 0), new ItemStack(ItemIds.IronPlate, 1));
        for (int i = 0; i < 2; i++) // sie drehen sich, einmal sieht man die Breitseite, einmal das Ende
        {
            await Look(Spot(ground, 0.4, 0, 1.75), Spot(ground, 0.4, 0.15, 0), 0.9);
            Shot($"walz_61_boden_{i}");
        }
        for (int i = 0; i < goods.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(goods[i], 12));
        server.SetSlotForTest("Probe", 3, new ItemStack(Rolling.Mill, 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.IronPlate, 5));
        await Seconds(0.5);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("walz_62_rucksack");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---------------- Lexikon ----------------
        s.OpenLexicon("guide:walzwerk");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:walzwerk", 3, "Lexikon: Walzwerk");
        await Seconds(0.5);
        Shot("walz_70_lexikon");
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        foreach (string part in (string[])["Programme", "Walzstraße"])
        {
            s.LexiconScreen.ScrollForProbe(0);
            await Seconds(0.3);
            var heading = s.LexiconScreen.FindChildren("*", nameof(Godot.Label), true, false).OfType<Godot.Label>().LastOrDefault(l => l.Text == part && l.IsVisibleInTree());
            if (heading is null) { Fail("Im Lexikon fehlt der Abschnitt " + part); continue; }
            s.LexiconScreen.ScrollForProbe((int)heading.GlobalPosition.Y - 160);
            await Seconds(0.4);
            Shot("walz_71_lexikon_" + (part == "Programme" ? "programme" : "strasse"));
        }
        s.CloseLexicon();
        s.OpenLexicon($"item:{ItemIds.BoilerPlate}");
        await Seconds(0.8);
        Note("Lexikonseite: " + s.LexiconScreen.PageId);
        Shot("walz_72_lexikon_kesselblech");
        s.CloseLexicon();
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
