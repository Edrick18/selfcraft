using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Holders = Selfcraft.Core.World.TorchHolders;

namespace Selfcraft.Game;

/// <summary>
/// Die Fackel selbst: brennend, unangezündet und abgebrannt, stehend, an der Wand und im Halter, aus der Nähe bei Tag und Nacht; dann
/// in der eigenen Hand, in der Hand eines Mitspielers und im Inventar.
/// </summary>
public partial class Probe
{
    private async Task TorchLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        Dictionary<BlockPos, ushort> Stage()
        {
            var area = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 6; z++)
            {
                area[feet.Offset(x, -2, z)] = BlockIds.Granite;
                area[feet.Offset(x, -1, z)] = BlockIds.Granite;
                for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
            }
            for (int x = -6; x <= 6; x++)
            for (int y = 0; y <= 4; y++)
                area[feet.Offset(x, y, -4)] = BlockIds.Stone;
            return area;
        }

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Body.Position = from;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.RemoveCreaturesNearForTest(stand, 40);

        // ---------------- stehend (vorn), an der Wand (hinten oben) und im Halter (hinten ganz außen) ----------------
        ushort[] torches = [BlockIds.Torch, BlockIds.TorchUnlit, BlockIds.TorchBurnedOut];
        var placed = new List<(BlockPos Pos, ushort Id)>();
        for (int i = 0; i < 3; i++)
        {
            placed.Add((feet.Offset(i - 1, 0, -3), torches[i]));
            placed.Add((feet.Offset(i - 1, 1, -3), Lamps.WallTorch(torches[i], 0)));
        }
        placed.Add((feet.Offset(-2, 1, -3), Holders.Make(Holders.Kinds[3], HolderState.Lit, 0)));
        placed.Add((feet.Offset(2, 1, -3), Holders.Make(Holders.Kinds[2], HolderState.Lit, 0)));

        await SetHour(12);
        var scene = Stage();
        foreach (var (pos, id) in placed) scene[pos] = id;
        server.SetBlocks([.. scene.Select(p => (p.Key, p.Value))]);
        foreach (var (pos, id) in placed) await Until(() => At(pos) == id, 6, $"{BlockRegistry.Get(id).Name} steht");

        var middle = new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 2.6);
        Look(new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 0.4), middle);
        await Seconds(1.2);
        Shot("fackel_1_alle_tag");
        Look(new Vec3d(feet.X + 2.1, feet.Y, feet.Z - 1.2), new Vec3d(feet.X + 0.1, feet.Y + 0.9, feet.Z - 2.8));
        await Seconds(0.8);
        Shot("fackel_2_schraeg");
        // ganz nah: die brennende und die unangezündete Wandfackel
        Look(new Vec3d(feet.X + 0.1, feet.Y, feet.Z - 1.55), new Vec3d(feet.X + 0.05, feet.Y + 1.55, feet.Z - 2.8));
        await Seconds(0.8);
        Shot("fackel_3_nah");
        await SetHour(0);
        server.RemoveCreaturesNearForTest(stand, 40);
        Look(new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 0.4), middle);
        await Seconds(1.2);
        Shot("fackel_4_nacht");
        foreach (var (pos, id) in placed)
            if (At(pos) != id) Fail($"{BlockRegistry.Get(id).Name} ist nicht mehr da");

        // ---------------- in der eigenen Hand ----------------
        await SetHour(12);
        server.SetBlocks([.. Stage().Select(p => (p.Key, p.Value))]);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.TorchUnlit, 1));
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Torch) == 1 && s.Client.Inventory.CountOf(BlockIds.TorchUnlit) == 1, 4, "Fackeln im Gepäck");
        Look(stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3.0));
        s.Client.SelectSlot(0);
        await Until(() => s.Player.HeldShown == BlockIds.Torch, 4, "Fackel in der Hand");
        await Seconds(0.8);
        Shot("fackel_5_hand");
        s.Client.SelectSlot(1);
        await Until(() => s.Player.HeldShown == BlockIds.TorchUnlit, 4, "unangezündete Fackel in der Hand");
        await Seconds(0.8);
        Shot("fackel_6_hand_aus");

        // ---------------- in der Hand eines Mitspielers ----------------
        server.ClearInventoryForTest("Probe");
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                var spot = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.5);
                var from = bernd.StartPosition;
                int steps = 10 + (int)Math.Sqrt((spot.X - from.X) * (spot.X - from.X) + (spot.Z - from.Z) * (spot.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Torch, 1));
                await Until(() => bernd.Inventory[0].Id == BlockIds.Torch, 4, "Bernd hat die Fackel");
                bernd.SelectSlot(0);
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == BlockIds.Torch, 4, "Figur zeigt die Fackel");
                Look(new Vec3d(spot.X + 0.8, feet.Y, spot.Z + 1.7), new Vec3d(spot.X - 0.2, feet.Y + 1.0, spot.Z));
                await Seconds(0.8);
                Shot("fackel_7_mitspieler");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");

        // ---------------- Symbole im Inventar ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 8));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.TorchUnlit, 8));
        await Until(() => s.Client.Inventory.CountOf(BlockIds.TorchUnlit) == 8, 4, "Fackeln im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("fackel_8_inventar");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = stand;
    }
}
