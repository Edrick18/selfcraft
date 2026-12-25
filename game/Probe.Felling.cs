using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bäume fällen: ein kleiner Hain, ein Baum fällt ab dem Schnitt ganz, sein Laub verschwindet in unter zwei Sekunden, der Nachbar bleibt.</summary>
public partial class Probe
{
    private async Task Felling(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        void Look(double fx, double fy, double fz, double tx, double ty, double tz)
        {
            s.Player.Teleport(new Vec3d(feet.X + 0.5 + fx, feet.Y + fy, feet.Z + 0.5 + fz));
            double x = tx - fx, y = ty - (fy + 1.62), z = tz - fz;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        server.ClearInventoryForTest("Probe");
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -20; z <= 6; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = Soil.Dirt(2);
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 22; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        List<BlockPos> Plant(BlockPos root, TreeKind kind, int seed)
        {
            double Coin(int x, int y, int z) => ((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (seed * 7919)) * 2654435761u >> 8) % 1000 / 1000.0;
            var shape = Trees.Shape(kind, Trees.TrunkHeight(kind, (ulong)seed), Coin).ToList();
            foreach (var t in shape)
                if (!Trees.IsLog(b.GetValueOrDefault(root.Offset(t.Dx, t.Dy, t.Dz)))) b[root.Offset(t.Dx, t.Dy, t.Dz)] = t.Id;
            return shape.Select(t => root.Offset(t.Dx, t.Dy, t.Dz)).ToList();
        }
        BlockPos oak = P(0, 0, -7), beside = P(7, 0, -8), pine = P(-9, 0, -9);
        var tree = Plant(oak, TreeKind.Oak, 5);
        var next = Plant(beside, TreeKind.Oak, 8);
        Plant(pine, TreeKind.Pine, 3);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => At(p.Key) == p.Value), 12, "Hain steht");
        await Seconds(1.5);

        server.SetSlotForTest("Probe", 0, new ItemStack(Metals.Tool(Metal.Iron, MetalTool.Axe), 1));
        await Until(() => !s.Client.Inventory[0].IsEmpty, 3, "Beil");
        s.Client.SelectSlot(0);
        Look(-1.5, 0, 4.5, 1.2, 4.6, -7);
        await Seconds(1.2);
        Shot("baum_1_steht");

        // Der Schnitt sitzt im zweiten Stamm: der unterste bleibt als Stumpf
        var cut = oak.Offset(0, 1, 0);
        var falls = Trees.Find(s.Client.World, cut);
        int logs = falls.Count(p => Trees.IsLog(At(p)));
        var trunk2 = next.Where(p => Trees.IsLog(At(p))).ToList();
        Note($"Eiche: {falls.Count} Blöcke fallen, davon {logs} Stämme; Fällen dauert {Trees.Resistance(s.Client.World, falls):0.0} × so lange wie ein Stamm");
        Look(0, 0, -3.8, 0, 1.4, -7);
        await Seconds(0.3);
        int Have(ushort id) => server.LooseItemCount(id) + s.Client.Inventory.CountOf(id);
        var before = (Wood: Have(BlockIds.Log), Sticks: Have(ItemIds.Stick), Seeds: Have(ItemIds.OakSeed)); // was von früheren Schritten herumliegt
        var watch = System.Diagnostics.Stopwatch.StartNew();
        s.Client.RequestBreak(cut);
        Look(-1.5, 0, 4.5, 1.2, 4.6, -7);
        await Until(() => At(oak.Offset(0, 3, 0)) == BlockIds.Air, 3, "Stamm fällt");
        Shot("baum_2_stamm_weg");
        await Seconds(0.35);
        Shot("baum_3_laub_verschwindet");
        await Until(() => falls.All(p => At(p) == BlockIds.Air), 4, "Laub weg");
        Note($"Alles weg nach {watch.Elapsed.TotalSeconds:0.0} s");
        if (watch.Elapsed.TotalSeconds > 3) Fail("Das Laub braucht zu lange");
        await Seconds(1.2);
        Shot("baum_4_gefaellt");
        if (At(oak) != BlockIds.Log) Fail("Der Stumpf unter dem Schnitt fehlt");
        // Eine Astspitze des Nachbarn, die näher am gefällten Stamm liegt, darf mitgehen; sein Stamm und seine übrigen Äste nicht
        var missing = trunk2.Where(p => !Trees.IsLog(At(p))).ToList();
        Note($"Nachbareiche: {missing.Count} von {trunk2.Count} Stücken Holz fielen mit: {string.Join(" ", missing.Select(p => $"({p.X - beside.X},{p.Y - beside.Y},{p.Z - beside.Z})"))}");
        if (missing.Count > 2 || missing.Any(p => p.X == beside.X && p.Z == beside.Z)) Fail("Vom Nachbarbaum fehlt Holz");
        int wood = Have(BlockIds.Log) - before.Wood;
        Note($"Ausbeute: {wood} Stämme, {Have(ItemIds.Stick) - before.Sticks} Stöcke, {Have(ItemIds.OakSeed) - before.Seeds} Eichensamen (vorher lagen {before.Wood} Stämme da)");
        if (wood != logs) Fail($"{logs} Stämme gefällt, {wood} Holz");

        // Der nächste mitten in der Bewegung gemessen: ruckelt es, wenn eine Krone verschwindet?
        Look(6, 0, -4.8, 7, 1.4, -8);
        await Seconds(0.4);
        s.Client.RequestBreak(beside);
        await MeasureFps("Baum verschwindet im Bild", 2, _ => { });
        await Until(() => next.All(p => At(p) == BlockIds.Air || Trees.IsLeaves(At(p))), 3, "zweiter Baum");
        await Seconds(0.5);
        Look(-1.5, 0, 4.5, 1.2, 4.6, -7);
        await Seconds(0.8);
        Shot("baum_5_beide_weg");
        server.ClearInventoryForTest("Probe");
    }
}
