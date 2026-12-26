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
/// Trocknen: drei Gestelle mit der Maus zu einer Reihe gestellt, Fleisch und Fisch mit der Maus aufgehängt, roh, halb und fertig nebeneinander, im Wind,
/// im Regen und unter einem Dach, wirklich über Tage getrocknet, alles Neue in der Hand und die Seiten im Lexikon.
/// </summary>
public partial class Probe
{
    private async Task Drying(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        async Task Look(Vec3d from, Vec3d to, double wait = 0.6)
        {
            s.Player.Teleport(from);
            await Seconds(0.15);
            var at = s.Player.WorldPosition;
            double x = to.X - at.X, y = to.Y - (at.Y + 1.62), z = to.Z - at.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(wait);
        }
        async Task Click(bool shift = false)
        {
            if (shift) ShiftKey(true);
            await Seconds(0.05);
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            await Seconds(0.1);
            if (shift) ShiftKey(false);
            await Seconds(0.2);
        }
        int Hanging(BlockPos at) => server.DryForTest(at)?.Slots.Sum(x => x.IsEmpty ? 0 : x.Count) ?? 0;
        async Task Hang(BlockPos at, ItemStack stack, bool all)
        {
            await HandTo(s, 0, stack);
            int want = Hanging(at) + (all ? stack.Count : 1);
            await Click(all);
            await Until(() => Hanging(at) == want, 3, $"{ItemRegistry.Get(stack.Id).Name} hängt");
        }
        DryView View(BlockPos at) => s.Client.Drying.GetValueOrDefault(at);

        // Wiese
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -14; z <= 8; z++)
        {
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 8; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(12, -1, 8)) == Soil.Grass(2), 10, "die Wiese steht");
        BlockPos[] row = [feet.Offset(-1, 0, -5), feet.Offset(0, 0, -5), feet.Offset(1, 0, -5)];

        // ---------------- Hinstellen ----------------
        foreach (var p in row)
        {
            await Look(Spot(p, 0, 0, 2.2), p.Center + new Vec3d(0, -0.5, 0));
            await HandTo(s, 0, new ItemStack(BlockIds.DryRack, 1));
            if (p == row[0]) Shot("dorr_01_gestell_in_der_hand");
            await Click();
            await Until(() => Larder.IsDryRack(s.Client.World.GetBlock(p)), 3, "das Gestell steht");
        }
        for (int i = 0; i < 3; i++)
        {
            var (before, after) = Larder.DryRow(s.Client.World.GetBlock(row[i]));
            if (before != i > 0 || after != i < 2) Fail($"Gestell {i + 1} schließt nicht richtig an: davor {before}, danach {after}");
        }
        server.ClearInventoryForTest("Probe");
        await Look(Spot(row[1], 0, 0, 2.4), row[1].Center, 0.8);
        LooksLike(s, "Leer");
        Shot("dorr_02_reihe_leer");
        await Look(Spot(row[1], 1.9, 0, 1.7), row[1].Center + new Vec3d(0.3, 0, 0), 0.8);
        Shot("dorr_03_reihe_leer_schraeg");

        // ---------------- Aufhängen ----------------
        foreach (var p in row)
        {
            await Look(Spot(p, 0, 0, 1.7), p.Center);
            if (p == row[0])
            {
                await HandTo(s, 0, new ItemStack(ItemIds.RawMeat, 2));
                await Click();
                await Until(() => Hanging(p) == 1, 3, "ein Stück Fleisch hängt nach einem Rechtsklick");
                await Click();
                await Until(() => Hanging(p) == 2, 3, "das zweite auch");
            }
            else await Hang(p, new ItemStack(ItemIds.RawMeat, 2), true);
            await Hang(p, new ItemStack(ItemIds.RawFillet, 2), true);
            await Hang(p, new ItemStack(Fishes.Get(FishKind.Trout).Item, 1), false);
            await Hang(p, new ItemStack(ItemIds.RawPoultry, 2), true);
        }
        // voll: ein fünftes Stück bleibt in der Hand
        await HandTo(s, 0, new ItemStack(ItemIds.RawMeat, 1));
        await Click();
        await Seconds(0.4);
        if (Hanging(row[2]) != 7 || s.Client.Inventory.CountOf(ItemIds.RawMeat) != 1) Fail($"Am vollen Gestell hängen {Hanging(row[2])} Stücke, in der Hand {s.Client.Inventory.CountOf(ItemIds.RawMeat)}");
        server.ClearInventoryForTest("Probe");
        LooksLike(s, "Trocknet, noch");
        server.SetDriedForTest(row[1], 0.5);
        server.SetDriedForTest(row[2], 1);
        await Until(() => View(row[2]).Stand == DryStand.Done, 5, "das dritte ist fertig");
        await Look(Spot(row[2], 0, 0, 1.7), row[2].Center, 0.8);
        LooksLike(s, "Fertig getrocknet");
        var across = row[1].Center + new Vec3d(0, 0.02, 0);
        await Look(across + new Vec3d(0, -0.52, 2.5), across, 1);
        Shot("dorr_04_roh_halb_fertig");
        await Look(across + new Vec3d(0.3, -0.52, -2.5), across, 0.8);
        Shot("dorr_05_roh_halb_fertig_hinten");
        await Look(across + new Vec3d(3, -0.52, 1.2), across + new Vec3d(0.5, 0, 0), 0.8);
        Shot("dorr_06_seite");
        for (int i = 0; i < 3; i++)
        {
            await Look(Spot(row[i], 0.3, 0, 1.35), row[i].Center, 0.8);
            Shot("dorr_07_nah_" + new[] { "roh", "halb", "fertig" }[i]);
        }

        // ---------------- Im Wind ----------------
        await Look(Spot(row[1], 0.2, 0, 1.5), row[1].Center, 0.5);
        double Differs(Image one, Image two)
        {
            // der Ausschnitt in der Mitte, wo die Stücke hängen
            int w = one.GetWidth(), h = one.GetHeight(), changed = 0, all = 0;
            for (int y = h * 3 / 10; y < h * 6 / 10; y += 3)
            for (int x = w * 3 / 10; x < w * 7 / 10; x += 3, all++)
                if (Math.Abs(one.GetPixel(x, y).Luminance - two.GetPixel(x, y).Luminance) > 0.05) changed++;
            return 100.0 * changed / all;
        }
        double Moves(string name, List<Image> frames)
        {
            double most = frames.Skip(1).Max(f => Differs(frames[0], f));
            Note($"Wind {name}: höchstens {most:0.0} % der Bildpunkte in der Mitte ändern sich gegen das erste Bild");
            return most;
        }
        async Task<List<Image>> Frames(string? shot)
        {
            var list = new List<Image>();
            for (int i = 0; i < 5; i++)
            {
                if (shot is not null) Shot($"{shot}_{i}");
                list.Add(GetViewport().GetTexture().GetImage());
                await Seconds(0.45);
            }
            return list;
        }
        double swaying = Moves("im Freien", await Frames("dorr_08_wind"));

        // ---------------- Abnehmen ----------------
        await Look(Spot(row[2], 0, 0, 1.7), row[2].Center);
        s.Client.SelectSlot(8);
        await Seconds(0.2);
        await Click(true);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.DriedMeat) == 4 && Hanging(row[2]) == 0, 3, "alles Fertige abgenommen");
        Note($"Abgenommen: {s.Client.Inventory.CountOf(ItemIds.DriedMeat)} Trockenfleisch, {s.Client.Inventory.CountOf(ItemIds.DriedFish)} Trockenfisch");
        server.ClearInventoryForTest("Probe");

        // ---------------- Unter einem Dach, in einem Raum und im Regen ----------------
        BlockPos roofed = feet.Offset(-6, 0, -6), closed = feet.Offset(7, 0, -6);
        var more = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -1; z <= 1; z++) more.Add((roofed.Offset(x, 3, z), BlockIds.Planks));
        foreach (int x in (int[])[-2, 2])
        foreach (int z in (int[])[-1, 1])
        for (int y = 0; y < 3; y++) more.Add((roofed.Offset(x, y, z), Trees.LogOf(TreeKind.Oak)));
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = 0; y <= 3; y++)
            if (x is -2 or 2 || z is -2 or 2 || y == 3) more.Add((closed.Offset(x, y, z), BlockIds.Planks));
        more.Add((closed.Offset(0, 0, 2), Doors.Make(BlockIds.WoodDoor, 0, false, false)));
        more.Add((closed.Offset(0, 1, 2), Doors.Make(BlockIds.WoodDoor, 0, false, true)));
        server.SetBlocks([.. more, (roofed, BlockIds.DryRack), (closed, BlockIds.DryRack)]);
        await Until(() => Larder.IsDryRack(s.Client.World.GetBlock(closed)), 5, "Dach und Raum stehen");
        var torch = closed.Offset(-1, 1, 1);
        server.SetBlocks((torch, Enumerable.Range(0, 4).Select(f => (ushort)(BlockIds.TorchWall + f)).First(id => Lamps.Holds(s.Client.World, torch, id))));
        foreach (var p in (BlockPos[])[roofed, closed, row[2]])
        {
            await Look(Spot(p, 0, 0, p == closed ? 1.2 : 1.7), p.Center);
            await Hang(p, new ItemStack(ItemIds.RawMeat, 4), true);
            await Hang(p, new ItemStack(ItemIds.RawFillet, 2), true);
            await Hang(p, new ItemStack(Fishes.Get(FishKind.Pike).Item, 1), false);
        }
        server.ClearInventoryForTest("Probe");
        await Look(Spot(closed, 0.2, 0, 1.1), closed.Center, 1);
        LooksLike(s, "stehender Luft");
        Shot("dorr_09_im_raum");
        double still = Moves("im Raum", await Frames("dorr_09_raum"));
        if (swaying < 2 || still > swaying / 10) Fail($"Im Freien schwingt es ({swaying:0.0} %), im Raum nicht ({still:0.0} %)");
        await Look(Spot(roofed, 0.8, 0, 3), roofed.Center + new Vec3d(0, 0.5, 0), 1);
        Shot("dorr_10_unter_dem_dach");
        s.Client.SendChat("/wetter regen");
        await Until(() => View(row[0]).Stand == DryStand.Wet, 40, "im Regen ist es zu nass");
        await Until(() => View(roofed).Stand == DryStand.DampAir, 10, "unter dem Dach trocknet es langsam weiter");
        await Look(Spot(row[0], 0, 0, 1.7), row[0].Center, 1);
        LooksLike(s, "Zu nass zum Trocknen");
        await Look(across + new Vec3d(0.6, -0.52, 2.4), across, 2);
        Shot("dorr_11_im_regen");
        await Look(Spot(roofed, 0.3, 0, 1.8), roofed.Center, 1);
        LooksLike(s, "unter dem Dach");
        Shot("dorr_12_dach_im_regen");
        s.Client.SendChat("/wetter klar");
        await Until(() => View(row[0]).Stand == DryStand.Drying, 60, "nach dem Regen geht es weiter");

        // Wirklich trocknen lassen: Tage vergehen, das Wetter bleibt klar
        double left = View(row[2]).Hours;
        server.PassDaysForTest(1);
        await Until(() => View(row[2]).Hours < left - 5 || View(row[2]).Stand == DryStand.Done, 8, "ein Tag später ist es trockener");
        Note($"Frisch behängt noch {left:0.0} Std., einen Tag später: {Larder.DryText(View(row[2]))}, im Raum: {Larder.DryText(View(closed))}");
        for (int day = 0; day < 12 && View(row[2]).Stand != DryStand.Done; day++)
        {
            server.PassDaysForTest(1);
            await Seconds(1.2);
        }
        if (View(row[2]).Stand != DryStand.Done) Fail("Nach zwölf Tagen nicht fertig: " + Larder.DryText(View(row[2])));
        Note("Ein paar Tage später: " + Larder.DryText(View(row[2])));
        s.Client.SendChat("/zeit 17.5");
        await Look(Spot(feet, 3.2, 0, -1.2), across + new Vec3d(0, 0.1, 0), 2);
        Shot("dorr_13_abend");
        s.Client.SendChat("/zeit 11");

        // ---------------- Was drei volle Gestelle kosten ----------------
        // dieselbe Kamera abwechselnd mit und ohne Gestelle, damit ein langsamer Rechner beides gleich trifft
        await Look(across + new Vec3d(0, -0.52, 2.5), across, 1);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        List<Load> bare = [], full = [];
        for (int round = 0; round < 4; round++)
        {
            server.SetBlocks([.. row.Select(p => (p, BlockIds.Air))]);
            await Until(() => row.All(p => s.Client.World.GetBlock(p) == BlockIds.Air && s.DisplayView.PartsAt(p) == 0), 8, "die Gestelle sind weg");
            await Seconds(1);
            bare.Add(await Weigh(s, [], 4));
            if (round == 0) Shot("dorr_13_kosten_ohne");
            server.SetBlocks([.. row.Select((p, i) => (p, Larder.DryRack(0, i > 0, i < 2)))]);
            foreach (var p in row)
                server.HangForTest(p, new(ItemIds.RawMeat, 2), new(ItemIds.RawFillet, 2), new(Fishes.Get(FishKind.Trout).Item, 1), new(ItemIds.RawPoultry, 2));
            await Until(() => row.All(p => s.DisplayView.PartsAt(p) > 30), 8, "die Gestelle hängen voll");
            await Seconds(1);
            full.Add(await Weigh(s, [], 4));
            if (round == 0) Shot("dorr_13_kosten_mit");
        }
        DisplayServer.WindowSetVsyncMode(sync);
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        static double Middle(List<Load> all, Func<Load, double> of) => all.Select(of).Order().Skip(all.Count / 2 - 1).Take(2).Average();
        double Cost(Func<Load, double> of) => Middle(full, of) - Middle(bare, of);
        for (int i = 0; i < full.Count; i++) Note($"Durchgang {i + 1}: ohne {1000 / bare[i].Mean:0} Bilder/s, mit {1000 / full[i].Mean:0}");
        Note($"Drei volle Trockengestelle kosten {Cost(l => l.Mean):0.00} ms je Bild ({100 * Cost(l => l.Mean) / Middle(bare, l => l.Mean):0.0} % von {Middle(bare, l => l.Mean):0.00} ms), "
            + $"Zeichnen CPU {Cost(l => l.Cpu):0.00} ms, GPU {Cost(l => l.Gpu):0.00} ms, {Cost(l => l.Calls):0} von {Middle(full, l => l.Calls):0} Zeichenaufrufen");

        // ---------------- In der Hand ----------------
        await Look(Spot(feet, 0, 0, 3), Spot(feet, 0, 1.5, 12), 0.8);
        foreach (ushort id in (ushort[])[ItemIds.DriedMeat, ItemIds.DriedFish, BlockIds.DryRack])
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Seconds(0.5);
            Shot("dorr_14_hand_" + ItemRegistry.Get(id).Key);
        }
        // am Boden, rohes Fleisch zum Vergleich daneben
        ushort[] lying = [ItemIds.RawMeat, ItemIds.DriedMeat, ItemIds.DriedFish, BlockIds.DryRack];
        for (int i = 0; i < lying.Length; i++) server.DropItemForTest(Spot(feet, -0.9 + i * 0.6, 0.3, 5.4), new ItemStack(lying[i], 1));
        await Look(Spot(feet, 0, 0, 3), Spot(feet, 0, 0.1, 5.4), 1.2);
        Shot("dorr_14_am_boden");
        WearPacks(s); // die Taschenplätze bleiben frei, ein früherer Tod hat die Rucksäcke gekostet
        await Until(() => Room(s).Length >= 20, 4, "zwanzig Felder frei");
        int slot = 0;
        foreach (ushort id in (ushort[])[BlockIds.DryRack, ItemIds.RawMeat, ItemIds.DriedMeat, ItemIds.SmokedMeat, ItemIds.CuredMeat, ItemIds.RawFillet, ItemIds.DriedFish, ItemIds.SmokedFish])
            server.SetSlotForTest("Probe", Room(s)[slot++], new ItemStack(id, 2));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("dorr_15_symbole");
        s.SetInventoryOpen(false);

        // ---------------- Lexikon ----------------
        foreach (string page in (string[])["trocknen", "vorrat", "erste-tage"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, "Lexikon: " + page);
            await Seconds(0.5);
            Shot($"dorr_16_lexikon_{page}");
            for (int i = 1; i < (page == "vorrat" ? 1 : 5) && s.LexiconScreen.ScrollForProbe(560); i++)
            {
                await Seconds(0.3);
                Shot($"dorr_16_lexikon_{page}_{i}");
            }
            await Tap(Key.Escape);
            await Seconds(0.3);
        }
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. b.Where(x => x.Value == BlockIds.Air).Select(x => (x.Key, x.Value))]);
        await Seconds(0.3);
    }
}
