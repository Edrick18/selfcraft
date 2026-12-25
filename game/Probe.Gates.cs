using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using GateRules = Selfcraft.Core.World.Gates;

namespace Selfcraft.Game;

/// <summary>
/// Falltüren und Tore: Luke über einer Kellerleiter, Gatter im Flechtzaun mit Schwein, Fallgatter und Rolltor zu, halb offen und offen,
/// zuletzt öffnet der Türantrieb das Rolltor, wenn der Spieler kommt.
/// </summary>
public partial class Probe
{
    private async Task Gates(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            Look(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.05);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        bool Open(BlockPos p) => GateRules.IsOpen(At(p));

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);

        // ---------------- Gelände ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -15; x <= 15; x++)
        for (int z = -14; z <= 10; z++)
        {
            for (int y = -7; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        // Mauer im Norden: links Granit mit Fallgatter, rechts Ziegel mit Rolltor, je vier breit und drei hoch
        for (int x = -7; x <= 7; x++)
        for (int y = 0; y <= 4; y++)
            b[P(x, y, -6)] = x < 0 ? BlockIds.Granite : BlockIds.BrickWall;
        BlockPos[] Gate(int left, ushort item)
        {
            var cells = new List<BlockPos>();
            for (int y = 0; y < 3; y++)
            for (int x = left; x < left + 4; x++)
            {
                cells.Add(P(x, y, -6));
                b[P(x, y, -6)] = GateRules.Lift(item, 0, open: false, top: y == 2);
            }
            return [.. cells];
        }
        var portcullis = Gate(-5, BlockIds.Portcullis);
        var roll = Gate(2, BlockIds.RollGate);
        // Keller links vorn: Leiter an der Westwand, die Falltür bündig im Gras
        for (int x = -11; x <= -9; x++)
        for (int z = 0; z <= 2; z++)
        for (int y = -4; y <= -3; y++) b[P(x, y, z)] = BlockIds.Air;
        for (int y = -4; y <= -2; y++) b[P(-11, y, 1)] = Ladders.Make(LadderKind.Wood, 3);
        BlockPos hatch = P(-11, -1, 1), iron = P(-8, 0, 4);
        b[hatch] = GateRules.Hatch(BlockIds.WoodHatch, 0, open: false, high: true);
        b[P(-10, -3, 0)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[iron] = GateRules.Hatch(BlockIds.IronHatch, 0, open: false, high: false);
        // Weide rechts vorn
        for (int x = 9; x <= 14; x++)
        for (int z = -2; z <= 3; z++)
            if (x is 9 or 14 || z is -2 or 3) b[P(x, 0, z)] = BlockIds.WattleFence;
        BlockPos gate = P(11, 0, 3);
        b[gate] = GateRules.FenceGate(0, open: false);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(P(7, 4, -6)) == BlockIds.BrickWall && GateRules.IsFenceGate(At(gate)) && At(hatch) != BlockIds.Air, 10, "Tore stehen");
        await Seconds(0.8);

        // ---------------- 1. Falltür über der Leiter ----------------
        await Picture("tor_01_luke_zu", V(-9.6, 0, 3.2), V(-11, -0.2, 1), 1.2);
        s.Client.UseBlock(hatch);
        await Expect(() => Open(hatch), 2, "Falltür geht von Hand nicht auf");
        await Picture("tor_02_luke_offen", V(-9.6, 0, 3.2), V(-11, -0.6, 1));
        // auf der Leiter (ohne Eingabe hält man sich fest) gerade hinauf durch den Schacht
        await Picture("tor_03_luke_von_unten", V(-10.92, -3.4, 1), V(-11.08, -0.4, 1), 1.2);
        s.Client.UseBlock(hatch);
        await Expect(() => !Open(hatch), 2, "Falltür geht von Hand nicht zu");
        await Picture("tor_04_luke_zu_von_unten", V(-10.92, -3.4, 1), V(-11.08, -0.4, 1));
        await Picture("tor_05_eisenluke", V(-7, 0, 5.8), V(-8, 0.1, 4));
        s.Client.UseBlock(iron);
        await Expect(() => Open(iron), 2, "eiserne Falltür geht nicht auf");
        await Picture("tor_06_eisenluke_offen", V(-7, 0, 5.8), V(-8, 0.4, 4));

        // ---------------- 2. Gatter mit Schwein ----------------
        int pig = server.SpawnAnimalForTest(EntityKind.Pig, 0, V(11.5, 0, 0.5));
        await Picture("tor_07_gatter_zu", V(10, 0, 6), V(11.3, 0.4, 2), 1.5);
        await Picture("tor_08_gatter_nah", V(11.4, 0, 5), V(11, 0.5, 3));
        s.Client.UseBlock(gate);
        await Expect(() => Open(gate), 2, "Gatter geht nicht auf");
        await Picture("tor_09_gatter_offen", V(10, 0, 6), V(11.3, 0.4, 2));
        server.RemoveCreatureForTest(pig);
        s.Client.UseBlock(gate);
        await Expect(() => !Open(gate), 2, "Gatter geht nicht zu");

        // ---------------- 3. Fallgatter und Rolltor von Hand ----------------
        async Task Lift(string name, BlockPos[] cells, double x)
        {
            // drei Reihen zu vier Blöcken, von unten nach oben
            bool Row(int y) => cells.Skip(y * 4).Take(4).All(Open);
            await Picture($"tor_{name}_1_zu", V(x + 0.8, 0, -2), V(x, 1.3, -6), 1.0);
            s.Client.UseBlock(cells[1]);
            await Until(() => Row(0), 2, $"{name}: unterste Reihe offen");
            await Seconds(0.1); // das Bild des Abschnitts ist dann neu
            Shot($"tor_{name}_2_halb_offen");
            await Expect(() => cells.All(Open), 3, $"{name} geht nicht ganz auf");
            await Picture($"tor_{name}_3_offen", V(x + 0.8, 0, -2), V(x, 1.3, -6), 0.6);
            await Picture($"tor_{name}_4_darunter", V(x + 0.4, 0, -5), V(x - 0.8, 2.9, -6.2), 0.6);
            Look(V(x, 0, -6), V(x, 1.3, -9));
            await Seconds(0.4);
            s.Client.UseBlock(cells[^1]);
            await Seconds(0.8);
            if (!cells.All(Open)) Fail($"{name} schließt, obwohl der Spieler darunter steht");
            Look(V(x + 0.8, 0, -2), V(x, 1.3, -6));
            await Seconds(0.4);
            s.Client.UseBlock(cells[^1]);
            await Expect(() => !cells.Any(Open), 3, $"{name} geht nicht zu");
        }
        await Lift("fallgatter", portcullis, -3.5);
        await Lift("rolltor", roll, 3.5);

        // ---------------- 4. Türantrieb am Rolltor ----------------
        BlockPos drive = P(4, 3, -5), battery = P(7, 0, -5);
        Look(V(3.5, 0, 4), V(3.5, 1.5, -6));
        CableKind cloth = Cables.Kinds[1];
        server.SetBlocks((battery, BlockIds.Battery), (P(7, 1, -5), Cables.Make(cloth, 5)), (P(7, 2, -5), Cables.Make(cloth, 5)), (P(7, 3, -5), Cables.Make(cloth, 5)),
            (P(6, 3, -5), Cables.Make(cloth, 5)), (P(5, 3, -5), Cables.Make(cloth, 5)), (drive, Facings.Make(BlockIds.DoorDrive, 0)));
        await Until(() => At(battery) == BlockIds.Battery, 3, "Akku steht");
        server.SetBatteryForTest(battery, 0.9);
        await Expect(() => Electrics.IsOn(At(drive)), 5, "Türantrieb hat keinen Strom");
        await Seconds(1.5);
        if (roll.Any(Open)) Fail("Das Rolltor steht offen, obwohl niemand in der Nähe ist");
        Shot("tor_antrieb_1_zu");
        Look(V(3.5, 0, -3), V(3.8, 2.2, -6));
        await Expect(() => roll.All(Open), 4, "Der Türantrieb öffnet das Rolltor nicht");
        await Picture("tor_antrieb_2_auf", V(3.5, 0, -3), V(3.8, 2.2, -6), 0.5);
        Look(V(3.5, 0, 4), V(3.5, 1.5, -6));
        await Expect(() => !roll.Any(Open), 6, "Das Rolltor bleibt offen, wenn der Spieler geht");
        Shot("tor_antrieb_3_wieder_zu");

        // ---------------- 5. In der Hand ----------------
        var items = BlockRegistry.GateItemIds;
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 4));
        await Until(() => Enumerable.Range(0, items.Length).All(i => s.Client.Inventory[i].Id == items[i]), 4, "Tore im Gepäck");
        Look(V(0, 0, 6), V(0, 1, -6));
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.8);
            Shot($"tor_hand_{i + 1}");
        }
        server.ClearInventoryForTest("Probe");
    }
}
