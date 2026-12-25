using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Freileitung: drei Masten auf einer Wiese, links Akkus, rechts ein Haus mit Isolator an der Wand. Der Spieler spannt die Drähte selbst, danach brennt im
/// Haus Licht.
/// </summary>
public partial class Probe
{
    private async Task PowerLines(GameSession s)
    {
        var server = s.Server!;
        var stand = s.Player.WorldPosition;
        var feet = stand.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        const int west = 1, up = 2, down = 3;
        var copper = Cables.Kinds[0];

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            var under = new BlockPos((int)Math.Floor(from.X), (int)Math.Floor(from.Y) - 1, (int)Math.Floor(from.Z));
            bool perch = At(under) == BlockIds.Air;
            if (perch)
            {
                server.SetBlocks((under, BlockIds.Stone));
                await Until(() => At(under) == BlockIds.Stone, 3, $"Standplatz für {name}");
            }
            Look(new Vec3d(from.X, under.Y + 1, from.Z), to);
            await Seconds(wait);
            Shot(name);
            if (perch) server.SetBlocks((under, BlockIds.Air));
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.RemoveCreaturesNearForTest(stand, 60);
        await SetHour(11);

        // ---------------- Wiese ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 50; x++)
        for (int z = -14; z <= 12; z++)
        {
            b[P(x, -2, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        // ---------------- Akkus links am ersten Mast ----------------
        BlockPos first = P(-8, 0, -4), second = P(14, 0, -4), third = P(36, 0, -4);
        BlockPos[] batteries = [P(-11, 0, -4), P(-11, 0, -3)];
        foreach (var p in batteries) b[p] = BlockIds.Battery;
        b[P(-10, 0, -4)] = b[P(-9, 0, -4)] = Cables.Make(copper, down);
        // ---------------- Haus rechts, zur Leitung hin geschlossen, vorn offen ----------------
        for (int x = 42; x <= 48; x++)
        for (int z = -7; z <= -1; z++)
        {
            b[P(x, -1, z)] = b[P(x, 4, z)] = BlockIds.Planks;
            if (x is 42 or 48 || z == -7)
                for (int y = 0; y <= 3; y++) b[P(x, y, z)] = y == 0 ? BlockIds.Granite : BlockIds.Planks;
        }
        BlockPos insulator = P(41, 3, -4), lamp = P(45, 3, -4);
        b[P(42, 3, -4)] = BlockIds.CableDuct;
        b[P(43, 3, -4)] = Cables.Make(copper, west);
        b[P(44, 3, -4)] = Cables.Make(copper, up);
        b[lamp] = ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Ceiling);
        // Isolatoren aus der Nähe: an der Wand, unter der Decke, am Boden
        b[P(4, 0, 6)] = b[P(4, 1, 6)] = b[P(4, 2, 6)] = b[P(3, 2, 6)] = BlockIds.Granite;
        b[P(3, 0, 6)] = Overheads.InsulatorOn(0);
        b[P(3, 1, 6)] = Overheads.InsulatorOn(up);
        b[P(2, 0, 6)] = Overheads.InsulatorOn(down);
        b[insulator] = Overheads.InsulatorOn(0);

        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        foreach (var p in batteries) server.SetBatteryForTest(p, 0.9);
        await Until(() => Overheads.IsInsulator(At(insulator)) && Electrics.Is(At(batteries[0])) && At(P(48, 4, -7)) == BlockIds.Planks, 15, "Wiese und Haus stehen");
        foreach (var p in (BlockPos[])[first, second, third]) server.SetPoleForTest(p, 1);
        BlockPos HeadOf(BlockPos foot) => foot.Offset(0, Overheads.PoleHeight - 1, 0);
        await Until(() => Overheads.IsHead(At(HeadOf(first))) && Overheads.IsHead(At(HeadOf(third))), 8, "Masten stehen");

        await Picture("leitung_1_mast", V(-5.4, 0, 1.4), V(-8, 2.6, -4));
        await Picture("leitung_2_mastkopf", V(-5.6, 4, -1.4), V(-8, 4.4, -4));
        await Picture("leitung_3_isolatoren", V(1.4, 0, 8.6), V(3.1, 0.7, 6));

        // ---------------- Spannen wie ein Spieler ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.OverheadWire, 12));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.OverheadWire, 4, "Freileitung in der Hand");
        var wires = s.Client.World.Wires;
        Look(V(-5.6, 0, -2.4), V(-8, 1.4, -4));
        await Seconds(0.4);
        s.Client.UseBlock(first.Offset(0, 1, 0));
        await Until(() => s.Client.WireStart is not null, 4, "erster Mast gewählt");
        await Picture("leitung_4_draht_zur_hand", V(1, 0, 0), V(-8, 4.2, -4));
        if (!s.WireView.Drawn.Hand) Fail("Kein Draht zur Hand gezeichnet");
        Look(V(26.4, 0, 0), V(-8, 4.2, -4));
        await Seconds(0.8);
        Shot("leitung_5_zu_weit_rot");

        BlockPos[] rest = [second, third, insulator];
        for (int i = 0; i < rest.Length; i++)
        {
            var p = rest[i];
            Look(new Vec3d(p.X - 1.6, feet.Y, p.Z + 2.4), new Vec3d(p.X + 0.5, p.Y + 0.8, p.Z + 0.5));
            await Seconds(0.5);
            s.Client.UseBlock(p);
            int want = i + 1;
            await Until(() => wires.All.Count == want, 5, $"Draht {want} gespannt");
        }
        if (s.Client.Inventory[0].Count != 12 - 3 - 3 - 1) Fail($"Verbrauch: {12 - s.Client.Inventory[0].Count} Stück statt 7");
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.WireStart is null, 4, "leere Hand vergisst das Ende");
        await Seconds(0.3);
        if (s.WireView.Drawn != (3, false)) Fail($"Gezeichnet: {s.WireView.Drawn}, erwartet drei Drähte und keiner zur Hand");
        await Until(() => ElectricLamps.IsOn(At(lamp)), 8, "die Lampe im Haus brennt");
        Note($"Netz am Isolator: {server.GridAt(insulator)?.Net}");

        await Picture("leitung_6_strecke", V(4, 5, 11), V(16, 3, -4), 1.5);
        await Picture("leitung_7_unter_dem_draht", V(3, 0, -2.4), V(14, 4.6, -4));
        await Picture("leitung_8_haus", V(36.6, 0, 2.6), V(42, 2.6, -4), 1.2);
        Look(V(38.6, 0, -4), V(41, 3.4, -4));
        await Seconds(0.8);
        Shot("leitung_9_isolator_am_haus");
        Look(V(-6, 0, -2), V(-8, 0.6, -4));
        await Seconds(0.8);
        Shot("leitung_10_fuss_mit_kabel");

        await SetHour(21);
        server.RemoveCreaturesNearForTest(stand, 60);
        await Picture("leitung_11_abend", V(30, 2, 9), V(43, 2, -4), 1.5);
        await MeasureFps("Freileitung im Bild", 2, _ => { });
        await SetHour(11);

        // ---------------- In der Hand und als Symbole ----------------
        ushort[] items = [BlockIds.PowerPole, BlockIds.Insulator, ItemIds.OverheadWire];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 1));
        await Until(() => Enumerable.Range(0, items.Length).All(i => s.Client.Inventory[i].Id == items[i]), 4, "Teile im Gepäck");
        Look(V(6, 0, 4), V(20, 2, -4));
        string[] names = ["mast", "isolator", "freileitung"];
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.8);
            Shot($"leitung_hand_{names[i]}");
        }
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("leitung_symbole");
        s.SetInventoryOpen(false);

        // Ein Mast fällt: seine Drähte kommen als Gegenstand herunter, das Licht geht aus
        server.SetBlocks((second.Offset(0, -1, 0), BlockIds.Air));
        await Until(() => wires.All.Count == 1 && At(HeadOf(second)) == BlockIds.Air, 5, "Mast ohne Boden fällt mit seinen Drähten");
        await Until(() => !ElectricLamps.IsOn(At(lamp)), 5, "ohne Leitung kein Licht");
        await Seconds(0.3);
        if (s.WireView.Drawn.Wires != 1) Fail("Abgenommene Drähte bleiben im Bild");
        server.ClearInventoryForTest("Probe");
    }
}
