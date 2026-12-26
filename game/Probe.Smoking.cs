using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Räuchern: eine kleine Kammer aus Brettern, Pfanne und Gestell mit der Maus hingestellt, Fleisch, Fisch und Käse aufgehängt, angezündet; die
/// Stücke vorher, mittendrin und fertig, die Kammer von innen und außen, ein Gestell im Freien, alles Neue in der Hand und die Seite im Lexikon.
/// </summary>
public partial class Probe
{
    private async Task Smoking(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        void Turn(Vec3d to)
        {
            var from = s.Player.WorldPosition;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Look(Vec3d from, Vec3d to, double wait = 0.6)
        {
            s.Player.Teleport(from);
            await Seconds(0.15);
            Turn(to);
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

        // Wiese; darauf eine Kammer, innen 3 × 3 und drei hoch, mit Sockel aus Bruchstein, Bretterwänden, Schindeldach und einer Tür nach Süden
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -12; z <= 8; z++)
        {
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 8; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        var mid = feet.Offset(0, 0, -5); // Mitte der Kammer
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        {
            bool wall = x is -2 or 2 || z is -2 or 2;
            b[mid.Offset(x, -1, z)] = BlockIds.BrickWall;
            for (int y = 0; y <= 2; y++) b[mid.Offset(x, y, z)] = !wall ? BlockIds.Air : y == 0 ? BlockIds.BrickWall : BlockIds.Planks;
            b[mid.Offset(x, 3, z)] = BlockIds.Planks;
        }
        b[mid.Offset(0, 0, 2)] = Doors.Make(BlockIds.WoodDoor, 0, false, false);
        b[mid.Offset(0, 1, 2)] = Doors.Make(BlockIds.WoodDoor, 0, false, true);
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(mid.Offset(2, 2, 2)) == BlockIds.Planks, 10, "die Kammer steht");
        var pan = mid.Offset(0, 0, -1);
        var rack = pan.Offset(0, 1, 0);
        var high = mid.Offset(-1, 2, 0);

        // ---------------- Hinstellen ----------------
        await Look(Spot(mid, 0, 0, 0.95), pan.Center + new Vec3d(0, -0.5, 0));
        await HandTo(s, 0, new ItemStack(BlockIds.SmokePan, 1));
        await Seconds(0.4);
        Shot("rauch_01_pfanne_in_der_hand");
        await Click();
        await Until(() => s.Client.World.GetBlock(pan) == BlockIds.SmokePan, 3, "die Pfanne steht");
        await HandTo(s, 0, new ItemStack(BlockIds.SmokeRack, 1));
        await Seconds(0.4);
        Shot("rauch_02_gestell_in_der_hand");
        await Click(); // auf die Pfanne geklickt
        await Until(() => Larder.IsRack(s.Client.World.GetBlock(rack)), 3, "das Gestell steht über der Pfanne");
        if (Larder.RackHoldOf(s.Client.World.GetBlock(rack)) != RackHold.Straddles) Fail("Das Gestell steht nicht über der Pfanne, sondern " + Larder.RackHoldOf(s.Client.World.GetBlock(rack)));
        await HandTo(s, 0, new ItemStack(BlockIds.SmokeRack, 1));
        await Look(Spot(mid, 0.3, 0, 0.5), high.Center + new Vec3d(0, 0.5, 0));
        await Click(); // unter die Decke
        await Until(() => Larder.IsRack(s.Client.World.GetBlock(high)), 3, "das zweite hängt unter der Decke");
        if (Larder.RackHoldOf(s.Client.World.GetBlock(high)) != RackHold.Hangs) Fail("Das zweite Gestell hängt nicht");
        server.ClearInventoryForTest("Probe");
        await Look(Spot(mid, 0.9, 0, 0.95), rack.Center + new Vec3d(-0.2, 0, 0), 0.8);
        Note("Blickziel leer: " + s.Hud.LookAtText);
        Shot("rauch_03_leer");

        // Fackel hinter der linken Schulter, sonst sähe man auf den Bildern nichts; ohne sie gibt es am Ende ein eigenes
        var torch = mid.Offset(-1, 1, 1);
        ushort lit = Enumerable.Range(0, 4).Select(f => (ushort)(BlockIds.TorchWall + f)).First(id => Lamps.Holds(s.Client.World, torch, id));
        async Task Torch(bool on)
        {
            server.SetBlocks((torch, on ? lit : BlockIds.Air));
            await Until(() => s.Client.World.GetBlock(torch) == (on ? lit : BlockIds.Air), 3, on ? "die Fackel hängt" : "die Fackel ist weg");
            await Seconds(3); // Licht, und der Rauch sieht alle zwei Sekunden nach
        }
        await Torch(true);
        Shot("rauch_03_leer_mit_fackel");

        // Grober Blick aufs Bild: dieselbe Ansicht mit und ohne Rauch, oben, wo er steht. Leuchtende Ballen vor dunklen Wänden hellten die hellsten Stellen um
        // 100 von 255 auf (Lauf 953), ein Schwaden um 30. Ob Licht und Farbe stimmen, rechnet der Test SmokeIsLitLikeTheWallsBesideIt nach.
        async Task Compare(string what)
        {
            double[] Tiles()
            {
                var img = GetViewport().GetTexture().GetImage();
                int side = Math.Max(4, img.GetHeight() * 16 / 900);
                var list = new List<double>();
                for (int ty = 5; ty < 15; ty++)
                for (int tx = 28; tx < 75; tx++)
                {
                    double sum = 0;
                    for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++) sum += img.GetPixel(tx * side + x, ty * side + y).Luminance * 255;
                    list.Add(sum / (side * side));
                }
                return [.. list];
            }
            await Look(Spot(mid, 0.15, 0, 0.75), rack.Center + new Vec3d(0, -0.05, 0), 1);
            var smoke = Tiles();
            Shot($"rauch_vergleich_{what}_mit_rauch");
            s.FireView.ShowSmokeForProbe(false);
            await Seconds(0.3);
            var bare = Tiles();
            Shot($"rauch_vergleich_{what}_ohne_rauch");
            s.FireView.ShowSmokeForProbe(true);
            var more = smoke.Zip(bare, (x, y) => x - y).Order().ToArray();
            double bright = more[more.Length * 95 / 100];
            Note($"Rauch {what}: hellt im Mittel um {more.Average():0.0} auf, die hellsten Stellen um {bright:0.0} (von 255; Wand ohne Rauch {bare.Average():0.0})");
            if (bright > 60) Fail($"Der Rauch leuchtet ({what})");
            if (more.Average() < 1) Fail($"Vom Rauch ist fast nichts zu sehen ({what})");
        }

        // ---------------- Beladen ----------------
        async Task Hang(BlockPos at, ItemStack stack, bool all)
        {
            await HandTo(s, 0, stack);
            int before = server.SmokeForTest(at)?.Slots.Sum(x => x.IsEmpty ? 0 : x.Count) ?? 0;
            await Click(all);
            int want = before + (all ? stack.Count : 1);
            await Until(() => (server.SmokeForTest(at)?.Slots.Sum(x => x.IsEmpty ? 0 : x.Count) ?? 0) == want, 3, $"{ItemRegistry.Get(stack.Id).Name} hängt");
        }
        await Look(Spot(mid, 0.25, 0, 0.8), rack.Center);
        await Hang(rack, new ItemStack(ItemIds.RawMeat, 4), true);
        await Hang(rack, new ItemStack(ItemIds.RawPoultry, 2), true);
        await Hang(rack, new ItemStack(ItemIds.RawFillet, 4), true);
        await Hang(rack, new ItemStack(ItemIds.Cheese, 3), true);
        await Look(Spot(mid, 0.4, 0, 0.9), high.Center);
        foreach (var kind in (FishKind[])[FishKind.Trout, FishKind.Pike, FishKind.Salmon, FishKind.Perch])
            await Hang(high, new ItemStack(Fishes.Get(kind).Item, 1), false);
        await Look(Spot(mid, 0, 0, 0.9), pan.Center + new Vec3d(0, -0.35, 0));
        await HandTo(s, 0, new ItemStack(ItemIds.Firewood, 12));
        await Click(true);
        await Until(() => server.SmokeForTest(pan)?.Slots[0].Count == 12, 3, "zwölf Scheite in der Pfanne");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
        Shot("rauch_04_pfanne_mit_holz");

        async Task Views(string name)
        {
            await Look(Spot(mid, 0.15, 0, 0.75), rack.Center + new Vec3d(0, -0.05, 0), 1.2);
            Note($"Blickziel {name}: {s.Hud.LookAtText}");
            Shot($"rauch_{name}_vorn");
            await Look(Spot(mid, 1.05, 0, -0.2), rack.Center + new Vec3d(0, -0.05, 0.1), 0.8);
            Shot($"rauch_{name}_seite");
            await Look(Spot(mid, 0.95, 0, 0.6), high.Center + new Vec3d(0, -0.1, 0), 0.8);
            Shot($"rauch_{name}_fische");
        }
        await Views("05_roh");

        // ---------------- Schwelen ----------------
        await Look(Spot(mid, 0.1, 0, 0.8), pan.Center + new Vec3d(0, -0.35, 0));
        await HoldIgnite(s, pan);
        await Until(() => s.Client.World.GetBlock(pan) == BlockIds.SmokePanLit, 4, "die Pfanne schwelt");
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Smoke.GetValueOrDefault(rack) is { Stand: SmokeStand.Smoking, Space: SmokeSpace.Closed }, 12, "das Gestell räuchert in der geschlossenen Kammer");
        await Until(() => s.Client.Smoke.GetValueOrDefault(high) is { Stand: SmokeStand.Smoking }, 12, "das Gestell unter der Decke auch");
        await Seconds(3);
        Note($"Rauch unter der Decke über {s.FireView.HazeAt(pan)} Feldern, Klang {Sounds.Spot(BlockIds.SmokePanLit)}, Quader am Gestell {s.DisplayView.PartsAt(rack)}, Fische {s.DisplayView.PartsAt(high)}");
        if (s.FireView.HazeAt(pan) != 9) Fail("Der Rauch steht nicht unter der ganzen Decke");
        Shot("rauch_06_pfanne_schwelt");
        await Look(Spot(mid, 0, 0, 1), rack.Center + new Vec3d(0, 0.45, 0), 1);
        s.FireView.ShowSmokeForProbe(false);
        await MeasureFps("In der Kammer ohne Rauch", 3, _ => { });
        s.FireView.ShowSmokeForProbe(true);
        await MeasureFps("In der Kammer mit Rauch", 3, _ => { });
        Shot("rauch_07_kammer_innen");
        await Compare("mit_fackel");
        await Torch(false);
        await Compare("ohne_fackel");
        await Look(Spot(mid, 0, 0, 1), rack.Center + new Vec3d(0, 0.1, 0), 1);
        Shot("rauch_07_kammer_nur_glut");
        await Torch(true);

        server.AgeSmokeForTest(6);
        await Seconds(1);
        await Views("08_halb");
        server.AgeSmokeForTest(7);
        await Views("09_fisch_fertig");
        server.AgeSmokeForTest(12);
        await Views("10_fertig");
        if (s.Client.Smoke[rack].Stand != SmokeStand.Done || s.Client.Smoke[high].Stand != SmokeStand.Done) Fail($"Nicht alles fertig: {s.Client.Smoke[rack]}, {s.Client.Smoke[high]}");

        // ---------------- Von außen ----------------
        await Look(Spot(mid, 0.4, 0, 5.2), mid.Center + new Vec3d(0, 0.9, 0), 1);
        Shot("rauch_11_kammer_aussen_zu");
        s.Client.UseBlock(mid.Offset(0, 0, 2));
        await Until(() => Doors.IsOpen(s.Client.World.GetBlock(mid.Offset(0, 0, 2))), 3, "Tür auf");
        await Look(Spot(mid, 0.15, 0, 4.3), mid.Center + new Vec3d(0, 0.55, 0), 3);
        Shot("rauch_12_kammer_aussen_offen");
        Note("Tür offen: " + Larder.SmokeText(s.Client.Smoke[rack]) + $", Rauch unter {s.FireView.HazeAt(pan)} Feldern");

        // Abnehmen: mit Umschalt alles Fertige
        await Look(Spot(mid, 0.2, 0, 0.85), rack.Center);
        s.Client.SelectSlot(8);
        await Seconds(0.2);
        await Click(true);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.SmokedMeat) == 4 && s.Client.Inventory.CountOf(ItemIds.SmokedCheese) == 3, 3, "alles Fertige abgenommen");
        await Look(Spot(mid, 0.6, 0, 0.9), high.Center);
        await Click();
        await Until(() => s.Client.Inventory.CountOf(ItemIds.SmokedFish) > 4, 3, "ein Haken abgenommen");
        Note($"Aus Filets und Forelle: {s.Client.Inventory.CountOf(ItemIds.SmokedFish)} Räucherfisch");

        // ---------------- Im Freien ----------------
        server.ClearInventoryForTest("Probe");
        var open = feet.Offset(6, 0, -4);
        server.SetBlocks((open, BlockIds.SmokePan), (open.Offset(0, 1, 0), Larder.Rack(0, RackHold.Straddles)),
            (open.Offset(3, 0, 0), Larder.Rack(1, RackHold.Stands)), (open.Offset(-2, 0, -4), BlockIds.Planks), (open.Offset(-2, 1, -4), BlockIds.Planks),
            (open.Offset(0, 0, -4), BlockIds.Planks), (open.Offset(0, 1, -4), BlockIds.Planks), (open.Offset(-1, 1, -4), Larder.Rack(0, RackHold.Walls)));
        await Until(() => s.Client.World.GetBlock(open) == BlockIds.SmokePan, 3, "Gestell im Freien");
        await Look(Spot(open, 0.2, 0, 1.6), open.Offset(0, 1, 0).Center);
        await Hang(open.Offset(0, 1, 0), new ItemStack(ItemIds.RawMeat, 8), true);
        await Look(Spot(open, 3, 0, 1.6), open.Offset(3, 0, 0).Center);
        await Hang(open.Offset(3, 0, 0), new ItemStack(Fishes.Get(FishKind.Pike).Item, 1), false);
        await Look(Spot(open, 0, 0, 1.5), open.Center + new Vec3d(0, -0.35, 0));
        await HandTo(s, 0, new ItemStack(Trees.LogOf(TreeKind.Oak), 3));
        await Click(true);
        await Until(() => server.SmokeForTest(open)?.Slots[0].Count == 3, 3, "drei Stämme in der Pfanne");
        await HoldIgnite(s, open);
        await Until(() => s.Client.World.GetBlock(open) == BlockIds.SmokePanLit, 4, "schwelt im Freien");
        server.ClearInventoryForTest("Probe");
        await Seconds(6);
        await Look(Spot(open, 1.3, 0, 2.2), open.Offset(0, 1, 0).Center, 1);
        Note("Im Freien: " + Larder.SmokeText(s.Client.Smoke[open.Offset(0, 1, 0)]));
        Shot("rauch_13_im_freien");
        await Look(Spot(open, 3.4, 0, 2), open.Offset(3, 0, 0).Center, 0.8);
        Shot("rauch_14_auf_beinen");
        await Look(Spot(open, -1, 0, -2), open.Offset(-1, 1, -4).Center, 0.8);
        Shot("rauch_15_zwischen_waenden");
        // Drei Gestelle nebeneinander mit demselben Behang: roh, halb, fertig
        BlockPos[] three = [feet.Offset(-9, 1, -5), feet.Offset(-7, 1, -5), feet.Offset(-5, 1, -5)];
        server.SetBlocks([.. three.SelectMany(p => new[] { (p.Offset(0, -1, 0), BlockIds.SmokePan), (p, Larder.Rack(0, RackHold.Straddles)) })]);
        await Until(() => Larder.IsRack(s.Client.World.GetBlock(three[2])), 3, "drei Gestelle");
        foreach (var p in three)
        {
            await Look(new Vec3d(p.X + 0.5, feet.Y, p.Z + 2.2), p.Center);
            foreach (var stack in (ItemStack[])[new(ItemIds.RawMeat, 3), new(ItemIds.RawPoultry, 2), new(Fishes.Get(FishKind.Trout).Item, 1), new(ItemIds.Cheese, 2)])
                await Hang(p, stack, true);
        }
        server.ClearInventoryForTest("Probe");
        server.SetSmokedForTest(three[1], 0.5);
        server.SetSmokedForTest(three[2], 1);
        var across = new Vec3d(three[1].X + 0.5, three[1].Y + 0.42, three[1].Z + 0.5);
        await Look(new Vec3d(across.X, feet.Y, across.Z + 2.6), across, 1.5);
        Shot("rauch_21_roh_halb_fertig");
        await Look(new Vec3d(across.X + 0.3, feet.Y, across.Z - 2.6), across, 1);
        Shot("rauch_22_roh_halb_fertig_hinten");
        for (int i = 0; i < 3; i++)
        {
            var p = three[i];
            await Look(new Vec3d(p.X + 1.0, feet.Y, p.Z + 1.95), new Vec3d(p.X + 0.5, p.Y + 0.42, p.Z + 0.5), 0.8);
            Shot("rauch_23_nah_" + new[] { "roh", "halb", "fertig" }[i]);
        }

        s.Client.SendChat("/zeit 23");
        await Look(Spot(open, 0.6, 0, 2.1), open.Offset(0, 1, 0).Center + new Vec3d(0, -0.4, 0), 2);
        Shot("rauch_16_nachts");
        s.Client.SendChat("/zeit 11");

        // ---------------- In der Hand ----------------
        await Look(Spot(feet, 0, 0, 3), Spot(feet, 0, 1.5, 12), 0.8);
        foreach (ushort id in (ushort[])[ItemIds.SmokedMeat, BlockIds.SmokePan])
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Seconds(0.5);
            Shot("rauch_17_hand_" + ItemRegistry.Get(id).Key);
        }
        WearPacks(s); // die Taschenplätze bleiben frei, ein früherer Tod hat die Rucksäcke gekostet
        await Until(() => Room(s).Length >= 20, 4, "zwanzig Felder frei");
        int slot = 0;
        foreach (ushort id in LarderItems.Ids.Where(i => i >= ItemIds.SmokedMeat).Append(BlockIds.SmokeRack).Append(BlockIds.SmokePan)) server.SetSlotForTest("Probe", Room(s)[slot++], new ItemStack(id, 2));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("rauch_18_symbole");
        s.SetInventoryOpen(false);

        // ---------------- Lexikon ----------------
        s.OpenLexicon("guide:raeuchern");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:raeuchern", 3, "Lexikon: Räuchern");
        await Seconds(0.5);
        Shot("rauch_19_lexikon");
        for (int i = 0; i < 4 && s.LexiconScreen.ScrollForProbe(560); i++)
        {
            await Seconds(0.3);
            Shot($"rauch_20_lexikon_{i}");
        }
        await Tap(Key.Escape);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
