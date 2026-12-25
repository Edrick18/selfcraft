using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Holders = Selfcraft.Core.World.TorchHolders;

namespace Selfcraft.Game;

/// <summary>
/// Fackelhalter: alle sechs Arten leer, mit erloschener und mit brennender Fackel an einer Steinwand, als Übersicht und je zwei Arten
/// aus der Nähe (von vorn und schräg) bei Tag und bei Nacht; dann die sechs Gegenstände im Inventar und einer in der Hand.
/// </summary>
public partial class Probe
{
    private async Task TorchHolders(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        HolderState[] states = [HolderState.Empty, HolderState.Unlit, HolderState.Lit];

        // Boden und eine Steinwand bei z = -4, davor bei z = -3 die Halter (Wand im Norden, Richtung 0)
        Dictionary<BlockPos, ushort> Stage()
        {
            var area = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 6; z++)
            {
                area[feet.Offset(x, -2, z)] = BlockIds.Granite;
                area[feet.Offset(x, -1, z)] = BlockIds.Planks;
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

        // Die Halter setzen (Spalte, Höhe) und warten, bis sie beim Spieler stehen
        async Task Build(List<(int X, int Y, ushort Id)> parts)
        {
            var area = Stage();
            foreach (var (x, y, id) in parts) area[feet.Offset(x, y, -3)] = id;
            server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
            foreach (var (x, y, id) in parts) await Until(() => At(feet.Offset(x, y, -3)) == id, 6, $"{BlockRegistry.Get(id).Name} steht");
        }

        void StillThere(List<(int X, int Y, ushort Id)> parts)
        {
            foreach (var (x, y, id) in parts)
                if (At(feet.Offset(x, y, -3)) != id) Fail($"{BlockRegistry.Get(id).Name} ist nicht mehr da");
        }

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar"); // Regen löscht die Fackeln
        server.RemoveCreaturesNearForTest(stand, 40);

        // ---------------- Übersicht: je Spalte eine Art, unten leer, darüber erloschen und brennend ----------------
        List<(int X, int Y, ushort Id)> all =
        [
            .. from k in Enumerable.Range(0, Holders.Kinds.Length)
               from r in Enumerable.Range(0, states.Length)
               select (k - 3, r, Holders.Make(Holders.Kinds[k], states[r], 0)),
        ];
        await SetHour(12);
        await Build(all);
        Look(new Vec3d(feet.X, feet.Y, feet.Z + 0.6), new Vec3d(feet.X, feet.Y + 1.5, feet.Z - 3.0));
        await Seconds(1.2);
        StillThere(all);
        Shot("halter_1_alle_tag");
        await SetHour(0);
        server.RemoveCreaturesNearForTest(stand, 40);
        await Seconds(1.2);
        Shot("halter_1_alle_nacht");

        // ---------------- aus der Nähe: je zwei Arten (oben und unten), Spalten leer, erloschen, brennend ----------------
        for (int pair = 0; pair < Holders.Kinds.Length / 2; pair++)
        {
            List<(int X, int Y, ushort Id)> parts =
            [
                .. from row in Enumerable.Range(0, 2)
                   from r in Enumerable.Range(0, states.Length)
                   select (r - 1, 2 - row, Holders.Make(Holders.Kinds[pair * 2 + row], states[r], 0)),
            ];
            string name = $"halter_{pair + 2}_{Holders.Kinds[pair * 2].Key.Split('_')[0]}_{Holders.Kinds[pair * 2 + 1].Key.Split('_')[0]}";
            var middle = new Vec3d(feet.X + 0.5, feet.Y + 1.95, feet.Z - 2.7);
            var front = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 0.7);
            await SetHour(12);
            server.RemoveCreaturesNearForTest(stand, 40);
            await Build(parts);
            Look(front, middle);
            await Seconds(1.2);
            StillThere(parts);
            Shot(name + "_tag");
            // schräg von der Seite: Profil, Arme und Schalen
            Look(new Vec3d(feet.X + 2.7, feet.Y, feet.Z - 1.4), middle);
            await Seconds(0.8);
            Shot(name + "_schraeg");
            await SetHour(0);
            server.RemoveCreaturesNearForTest(stand, 40);
            Look(front, middle);
            await Seconds(1.2);
            Shot(name + "_nacht");
        }

        // ---------------- der eiserne allein, ganz nah vor einer Holzwand ----------------
        {
            var area = Stage();
            for (int x = -6; x <= 6; x++)
            for (int y = 0; y <= 4; y++)
                area[feet.Offset(x, y, -4)] = BlockIds.Planks;
            List<(int X, int Y, ushort Id)> irons = [.. from r in Enumerable.Range(0, states.Length) select (r - 1, 1, Holders.Make(Holders.Kinds[3], states[r], 0))];
            foreach (var (x, y, id) in irons) area[feet.Offset(x, y, -3)] = id;
            await SetHour(12);
            server.RemoveCreaturesNearForTest(stand, 40);
            server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
            foreach (var (x, y, id) in irons) await Until(() => At(feet.Offset(x, y, -3)) == id, 6, "eiserne Halter stehen");
            var middle = new Vec3d(feet.X + 0.5, feet.Y + 1.55, feet.Z - 2.75);
            Look(new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.15), middle);
            await Seconds(1.2);
            Shot("halter_9_eisen_nah");
            Look(new Vec3d(feet.X + 1.9, feet.Y, feet.Z - 1.65), middle);
            await Seconds(0.8);
            Shot("halter_9_eisen_schraeg");
        }

        // ---------------- im Inventar und in der Hand ----------------
        await SetHour(12);
        server.SetBlocks([.. Stage().Select(p => (p.Key, p.Value))]);
        s.Player.Body.Position = stand;
        server.ClearInventoryForTest("Probe");
        foreach (var kind in Holders.Kinds) s.Client.SendChat($"/gib {kind.Key} 1");
        await Until(() => Holders.Kinds.All(k => s.Client.Inventory.CountOf(k.First) == 1), 6, "alle sechs Halter im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("halter_5_inventar");
        s.SetInventoryOpen(false);

        ushort bronze = Holders.Kinds[2].First;
        int slot = Enumerable.Range(0, Inventory.HotbarSize).FirstOrDefault(i => s.Client.Inventory[i].Id == bronze, -1);
        if (slot < 0) Fail("Fackelhalter: der bronzene liegt nicht in der Schnellleiste");
        else
        {
            s.Client.SelectSlot(slot);
            await Until(() => s.Player.HeldShown == bronze, 4, "Halter in der Hand");
            Look(stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3.0));
            await Seconds(0.8);
            Shot("halter_6_hand");
        }

        // ---------------- mit der Maus: Halter setzen, Fackel hinein und heraus, abgebrannte Fackel wieder anzünden ----------------
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. Stage().Select(p => (p.Key, p.Value))]);
        var cell = feet.Offset(-1, 1, -3);
        var burned = feet.Offset(1, 1, -3);
        ushort iron = Holders.Kinds[3].First;
        server.SetSlotForTest("Probe", 0, new ItemStack(iron, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Torch, 2));
        server.SetBlocks((burned, Lamps.WallTorch(BlockIds.TorchBurnedOut, 0)));
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Torch) == 2 && At(cell) == BlockIds.Air
            && At(burned) == Lamps.WallTorch(BlockIds.TorchBurnedOut, 0), 6, "Wand mit abgebrannter Fackel, Halter im Gepäck");

        var front2 = new Vec3d(feet.X - 0.5, feet.Y, feet.Z - 0.8);
        s.Client.SelectSlot(0);
        Look(front2, new Vec3d(feet.X - 0.5, feet.Y + 1.5, feet.Z - 3.0));
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => At(cell) == iron, 4, "der Halter hängt an der angeklickten Wand");
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => At(cell) == Holders.With(iron, HolderState.Lit), 4, "die Fackel steckt brennend im Halter");
        Shot("halter_7_selbst_gesteckt");
        s.Client.SelectSlot(2); // leere Hand
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => At(cell) == iron && s.Client.Inventory.CountOf(BlockIds.Torch) == 2, 4, "die Fackel ist wieder in der Hand");

        s.Client.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].Id == BlockIds.Torch));
        Look(new Vec3d(feet.X + 1.5, feet.Y, feet.Z - 0.8), new Vec3d(feet.X + 1.5, feet.Y + 1.5, feet.Z - 3.0));
        await Seconds(0.4);
        RightButton(true);
        await Seconds(1.8);
        RightButton(false);
        await Until(() => At(burned) == Lamps.WallTorch(BlockIds.Torch, 0), 4, "die abgebrannte Fackel brennt wieder");
        Shot("halter_8_wieder_angezuendet");
        server.ClearInventoryForTest("Probe");
    }
}
