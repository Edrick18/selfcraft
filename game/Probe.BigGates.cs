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
/// Große Holztore: die vier Größen zu, offen und von hinten, jede aus der Nähe, alle zwölf Hölzer, Doppeltore im Torbau, Setzen und Öffnen mit der
/// Maus, dazu im Fach, in der Hand und am Boden.
/// </summary>
public partial class Probe
{
    private async Task BigGatesLook(GameSession s)
    {
        var server = s.Server!;
        void Check(bool ok, string what) { if (ok) Note("  " + what); else Fail(what); }
        var feet = s.Player.WorldPosition.ToBlockPos();
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.Player.Body.Position = At(feet, 0, 0, -9);
        await Seconds(0.5);

        GateSize[] sizes = [GateSize.Tall, GateSize.Square, GateSize.Barn, GateSize.Great];
        // Angel je Größe, alle in z = 3 mit dem Blick nach Süden gesetzt (die Vorderseite zeigt nach Norden)
        int[] spots = [6, 3, 0, -4];

        async Task Build(string name, IEnumerable<(BlockPos, ushort)> blocks)
        {
            server.SetBlocks([.. from x in Enumerable.Range(-14, 29) from z in Enumerable.Range(-8, 18) from up in Enumerable.Range(-1, 11)
                select (feet.Offset(x, up, z), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
            var list = blocks.ToList();
            server.SetBlocks([.. list]);
            await Until(() => list.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 8, $"{name} steht");
            await Seconds(0.6);
        }

        Task View(string name, double fx, double fy, double fz, double tx, double ty, double tz, float fov = 44) =>
            Closeup(s, () => (s.Renderer.ToLocal(At(feet, fx, fy, fz)), s.Renderer.ToLocal(At(feet, tx, ty, tz))), name, fov, 0.7);

        // Wand aus Kalkstein in z = 3, darin je eine Öffnung in Torgröße
        List<(BlockPos, ushort)> Wall(bool open)
        {
            var wall = new Dictionary<BlockPos, ushort>();
            for (int x = -7; x <= 8; x++)
            for (int y = 0; y <= 5; y++)
                wall[feet.Offset(x, y, 3)] = BlockIds.Limestone;
            for (int i = 0; i < sizes.Length; i++)
            {
                var hinge = feet.Offset(spots[i], 0, 3);
                foreach (var (p, _) in BigGates.Cells(hinge, 0, sizes[i], 2, false, false)) wall.Remove(p);
                foreach (var (p, id) in BigGates.Cells(hinge, 0, sizes[i], 2, false, open)) wall[p] = id;
            }
            return wall.Select(kv => (kv.Key, kv.Value)).ToList();
        }

        s.Hud.Visible = false;
        await Build("Wand mit den vier Toren", Wall(false));
        await View("1_vier_zu", 0.5, 2.6, -7.5, 0.5, 2, 3, 46);
        await View("2_vier_zu_schraeg", 9, 3.4, -5, 0, 1.6, 3, 50);
        await View("3_hinten_zu", 0.5, 2.6, 12.5, 0.5, 2, 3, 46);
        await Build("Wand, Tore offen", Wall(true));
        await View("4_vier_offen", 0.5, 3.0, -7.5, 0.5, 1.8, 3, 46);
        await View("5_vier_offen_schraeg", -9, 3.6, -4, 0, 1.4, 3, 50);

        // Jede Größe aus der Nähe, vorn und hinten
        await Build("Wand mit den vier Toren", Wall(false));
        for (int i = 0; i < sizes.Length; i++)
        {
            double middle = spots[i] - (BigGates.Width(sizes[i]) - 1) * 0.5, high = BigGates.Height(sizes[i]) * 0.5;
            double away = System.Math.Max(2.6, BigGates.Height(sizes[i]) * 1.15);
            await View($"6_nah_{i}_vorn", middle + 0.6, high + 0.4, 3 - away - 0.5, middle, high - 0.05, 2.6, 50);
            await View($"7_nah_{i}_hinten", middle - 0.6, high + 0.4, 3 + away, middle, high - 0.05, 3, 50);
        }

        // Alle zwölf Hölzer: je Größe zwei Reihen zu sechs, die hintere auf einem Sockel
        foreach (var size in sizes)
        {
            int width = BigGates.Width(size), height = BigGates.Height(size), step = width + 1;
            int start = 3 * step - 2;
            var blocks = new List<(BlockPos, ushort)>();
            for (int w = 0; w < BigGates.Woods; w++)
            {
                int row = w / 6, x = start - w % 6 * step, z = row == 0 ? 3 : 1, y = row == 0 ? height : 0;
                for (int up = 0; up < y; up++)
                for (int a = 0; a < width; a++)
                    blocks.Add((feet.Offset(x - a, up, z), BlockIds.Limestone));
                blocks.AddRange(BigGates.Cells(feet.Offset(x, y, z), w, size, 2, false, false).Select(c => (c.Pos, c.Id)));
            }
            await Build($"zwölf Hölzer {size}", blocks);
            double dist = System.Math.Max(3 * step + 2, height * 2 + 3);
            await View($"8_hoelzer_{(int)size}", 0.2, height + 0.8, 1 - dist, 0.2, height - 0.2, 3, 52);
        }

        // Torbau: ein Doppeltor aus zwei großen Toren zwischen Türmen, daneben zwei Scheunentore; zu und offen
        List<(BlockPos, ushort)> Castle(bool open)
        {
            var wall = new Dictionary<BlockPos, ushort>();
            for (int x = -10; x <= 10; x++)
            for (int y = 0; y <= (x is -3 or -2 or 3 or 4 ? 6 : 4); y++)
                wall[feet.Offset(x, y, 3)] = BlockIds.Limestone;
            // je ein Doppeltor; gespiegelt sitzt die Angel rechts, und das Tor belegt von dort nach links
            foreach (var (hx, size, wood, mirrored) in new[] { (2, GateSize.Great, 0, false), (-1, GateSize.Great, 0, true), (9, GateSize.Barn, 3, false), (6, GateSize.Barn, 3, true), (-5, GateSize.Barn, 7, false), (-8, GateSize.Barn, 7, true) })
            {
                var hinge = feet.Offset(hx, 0, 3);
                foreach (var (p, _) in BigGates.Cells(hinge, wood, size, 2, mirrored, false)) wall.Remove(p);
                foreach (var (p, id) in BigGates.Cells(hinge, wood, size, 2, mirrored, open)) wall[p] = id;
            }
            return wall.Select(kv => (kv.Key, kv.Value)).ToList();
        }

        await Build("Torbau mit Doppeltoren", Castle(false));
        await View("9_torbau_zu", 0.5, 3.2, -9.5, 0.5, 2.2, 3, 50);
        await Build("Torbau offen", Castle(true));
        await View("10_torbau_offen", 0.5, 3.2, -9.5, 0.5, 2.0, 3, 50);
        await View("11_torbau_offen_schraeg", 7, 4, -6, 0, 1.6, 3, 50);
        s.Hud.Visible = true;

        // Mit der Maus setzen, anschauen, öffnen
        await Build("freier Platz", []);
        ushort great = BigGates.Item(10, GateSize.Great);
        await HandTo(s, 0, new ItemStack(great, 2));
        var spot = feet.Offset(0, 0, 0);
        await Still(s, At(feet, -0.4, 0, -3.2), At(feet, 0, 0, 0), 0.4);
        await Click();
        await Until(() => BigGates.IsHinge(s.Client.World.GetBlock(spot)), 4, "Tor mit der Maus gesetzt");
        Check(BigGates.Cells(spot, 10, GateSize.Great, 2, false, false).All(c => s.Client.World.GetBlock(c.Pos) == c.Id), "alle acht Felder stehen");
        s.Client.SelectSlot(8);
        var viewer = At(feet, 0.3, 0, -3.6);
        await Still(s, viewer, At(feet, -0.6, 2.4, -0.45), 0.7);
        Check(s.Player.Target is { } upper && BigGates.Is(s.Client.World.GetBlock(upper.Block)) && upper.Block.Y == spot.Y + 2, $"oben am Blatt angeschaut ({s.Player.Target?.Block})");
        Shot("12_gesetzt_rahmen_zu");
        await Click();
        await Until(() => BigGates.IsOpen(s.Client.World.GetBlock(spot)), 3, "Klick oben ans Blatt öffnet das ganze Tor");
        await Still(s, viewer, At(feet, -0.6, 1.5, 0), 0.7);
        Check(s.Player.Target is null || !BigGates.Is(s.Client.World.GetBlock(s.Player.Target.Value.Block)), "durch die Öffnung schaut man hindurch");
        Shot("13_offen_durch");
        await Still(s, At(feet, -2.4, 0, -3), At(feet, 0.45, 2.2, -0.5), 0.7);
        Check(s.Player.Target is { } leaf && BigGates.IsOpen(s.Client.World.GetBlock(leaf.Block)), "das offene Blatt ist angeschaut");
        Shot("14_offen_rahmen");

        // Im Fach: alle 48, je vier Größen eines Holzes beieinander
        static int Slot(int i) => i < Inventory.HotbarSize ? i : i + Inventory.BagSlots;
        for (int page = 0; page < 2; page++)
        {
            server.ClearInventoryForTest("Probe");
            var shown = Enumerable.Range(page * 6, 6).SelectMany(w => sizes.Select(size => BigGates.Item(w, size))).ToArray();
            for (int i = 0; i < shown.Length; i++) server.SetSlotForTest("Probe", Slot(i), new ItemStack(shown[i], 1));
            await Until(() => s.Client.Inventory[Slot(shown.Length - 1)].Id == shown[^1], 5, "alle Tore im Fach");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"15_fach_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }

        // In der Hand, vor freiem Himmel
        await Build("freier Himmel", []);
        s.Player.Body.Position = At(feet, 0, 0, 0);
        s.Player.Body.Pitch = -0.15;
        for (int i = 0; i < sizes.Length; i++)
        {
            ushort item = BigGates.Item(new[] { 0, 1, 8, 4 }[i], sizes[i]);
            server.ClearInventoryForTest("Probe");
            await HandTo(s, 0, new ItemStack(item, 1));
            await Seconds(0.4);
            Shot($"16_hand_{i}");
        }

        // Am Boden
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        for (int i = 0; i < sizes.Length; i++) server.DropItemForTest(At(feet, 2.4 - i * 1.6, 0.3, 4.6), new ItemStack(BigGates.Item(i * 3, sizes[i]), 1));
        await Seconds(1.5);
        s.Hud.Visible = false;
        await View("17_am_boden", 0.1, 1.9, 1.2, 0, 0.3, 4.6, 46);
        s.Hud.Visible = true;
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
    }
}
