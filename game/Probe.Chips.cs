using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Moderne: eine kleine Werkstatt mit Lötplatz und Lötautomat, daneben Solarzellen, dahinter eine Freileitung mit Umspannern. Gelötet wird
/// wirklich, Stelle für Stelle mit dem Blick wie im Spiel, samt einem Klecks.
/// </summary>
public partial class Probe
{
    private async Task ChipsLook(GameSession s)
    {
        var server = s.Server!;
        var stand = s.Player.WorldPosition;
        var feet = stand.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        void Turn(Vec3d to)
        {
            var from = s.Player.WorldPosition;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Go(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            await Seconds(0.2);
            Turn(to);
            await Seconds(0.4);
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            await Go(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.1);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        async Task Hold(ushort id, int count)
        {
            server.SetSlotForTest("Probe", 0, count == 0 ? ItemStack.Empty : new ItemStack(id, count));
            s.Client.SelectSlot(0);
            await Until(() => count == 0 ? s.Client.Inventory[0].IsEmpty : s.Client.Inventory[0].Id == id, 3, "in der Hand");
        }
        async Task Window(BlockPos p, ContainerKind kind, string name)
        {
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind && c.Pos == p, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"chips_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        server.AirTemperatureForTest = 14;
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(stand, 50);

        // ---------------- Gelände und Werkstatt ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -16; z <= 12; z++)
        {
            b[P(x, -2, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 14; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        for (int x = -3; x <= 4; x++)
        for (int z = -4; z <= 0; z++)
        {
            b[P(x, -1, z)] = BlockIds.Planks;
            if (z == -4 || x is -3 or 4) for (int y = 0; y <= 2; y++) b[P(x, y, z)] = BlockIds.Planks;
        }
        ushort Copper(int mount) => Cables.Make(Cables.Kinds[0], mount);
        BlockPos table = P(0, 0, -3), robot = P(2, 0, -3), battery = P(1, 0, -3), panel = P(-6, 0, -3);
        b[table] = Facings.Make(BlockIds.SolderTable, 0);
        b[robot] = Facings.Make(BlockIds.SolderRobot, 0);
        b[battery] = BlockIds.Battery;
        // Leitung: von der Wand her über den Geräten entlang, hinunter zum Akku und neben den Lötautomaten
        for (int y = 1; y <= 2; y++) b[P(-2, y, -3)] = b[P(3, y, -3)] = Copper(5);
        for (int x = -1; x <= 2; x++) b[P(x, 2, -3)] = Copper(5);
        b[P(1, 1, -3)] = b[P(3, 0, -3)] = Copper(5);
        b[robot.Offset(0, 1, 0)] = BlockIds.Hopper;
        for (int i = 0; i < 3; i++) b[panel.Offset(-i, 0, 0)] = Facings.Make(BlockIds.SolarPanel, 0);
        b[panel.Offset(0, 0, 2)] = Facings.Make(BlockIds.SolarPanel, 1);
        b[panel.Offset(-2, 0, 2)] = Facings.Make(BlockIds.SolarPanel, 2);
        b[P(-5, 0, -3)] = b[P(-4, 0, -3)] = Copper(3);
        b[P(-3, 0, -3)] = BlockIds.CableDuct;
        b[P(-2, 0, -3)] = b[P(-1, 0, -3)] = Copper(3);
        // Freileitung hinter der Werkstatt: Umspanner, Mast, zwölf Blöcke Draht, Mast, Umspanner, Lampe
        BlockPos poleA = P(-5, 0, -8), poleB = P(8, 0, -8), near = P(-6, 0, -8), far = P(9, 0, -8);
        for (int i = 0; i < Overheads.PoleHeight; i++)
        {
            b[poleA.Offset(0, i, 0)] = Overheads.PoleAt(i, 1);
            b[poleB.Offset(0, i, 0)] = Overheads.PoleAt(i, 1);
        }
        b[near] = b[far] = Facings.Make(BlockIds.Transformer, 0);
        b[near.Offset(-1, 0, 0)] = BlockIds.Battery;
        var furnace = near.Offset(-2, 0, 0);
        b[furnace] = BlockIds.ElectricFurnace;
        b[far.Offset(1, 0, 0)] = Cables.Make(Cables.Kinds[2], 3);
        var yard = far.Offset(2, 0, 0);
        b[yard] = ElectricLamps.Kinds[2].First;
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => At(yard) != BlockIds.Air && At(robot) != BlockIds.Air, 10, "Werkstatt steht");
        server.SetBatteryForTest(battery, 0.9);
        server.SetBatteryForTest(near.Offset(-1, 0, 0), 0.9);
        server.SetWireForTest(poleA.Offset(0, 4, 0), poleB.Offset(0, 4, 0));
        await Seconds(1.5);

        // ---------------- Löten von Hand ----------------
        Vec3d Front(double x = 0, double back = 1.45) => V(table.X - feet.X + x, 0, table.Z - feet.Z + back);
        var top = new Vec3d(table.X + 0.5, table.Y + 0.75, table.Z + 0.6);
        await Picture("chips_01_loetplatz_leer", Front(0.9, 1.9), top);
        await Go(Front(), top);
        await Hold(ItemIds.CircuitBoard, 2);
        s.Client.UseBlock(table);
        await Expect(() => s.SolderView.PartsAt(table) > 0, 3, "Platine liegt nicht auf dem Tisch");
        await Seconds(0.4);
        Shot("chips_02_platine");
        await Hold(ItemIds.Chip, 2);
        s.Client.UseBlock(table);
        s.Client.UseBlock(table);
        await Expect(() => s.Client.Solders[table].Chips == Soldering.ChipsPerBoard, 3, "die Chips liegen nicht auf");
        await Hold(Metals.Ingot(Metal.Tin), 1);
        s.Client.UseBlock(table);
        await Expect(() => s.Client.Solders.TryGetValue(table, out var v) && v is { Open: true, Points: > 0 } && Modern.IsOn(At(table)), 4, "Chips und Zinn liegen nicht bereit");
        await Hold(0, 0);

        Vec3d Spot(float x, float z) => new(table.X + x / 16.0, table.Y + (Soldering.TableTop + Soldering.BoardThick) / 16.0, table.Z + z / 16.0);
        async Task Press(Vec3d at, double wait)
        {
            Turn(at);
            await Seconds(0.12);
            if (s.Player.SolderAim is null) Fail("Blick trifft die Platine nicht");
            s.Player.PressIron(true);
            await Seconds(wait);
        }
        var started = DateTime.UtcNow;
        Turn(Spot(Soldering.PadCenter(0).X, Soldering.PadCenter(0).Z));
        await Seconds(0.4);
        Shot("chips_03_offene_stellen");
        for (int i = 0; i < Soldering.Pads.Length; i++)
        {
            var (x, z) = Soldering.PadCenter(i);
            await Press(Spot(x, z), 0.12);
            if (i is 1 or 9)
            {
                await Seconds(0.1);
                Shot($"chips_0{(i == 1 ? 4 : 6)}_loeten");
            }
            await Expect(() => s.Client.Solders[table].Job.Has(i) || i == Soldering.Pads.Length - 1, 2, $"Stelle {i} ist nicht gelötet");
            if (i != 6) continue;
            var blob = Soldering.Center(Soldering.Spot(23, 32));
            await Press(Spot(blob.X, blob.Z), 0.3);
            Shot("chips_05_klecks");
            await Expect(() => s.Client.Solders[table].Job.Blobs.Count == 1, 2, "kein Klecks");
            await Press(Spot(blob.X, blob.Z), 0.2);
            await Expect(() => s.Client.Solders[table].Job.Blobs.Count == 0, 2, "der Klecks geht nicht ab");
        }
        await Expect(() => s.Client.Solders[table].Board == ItemIds.ControlBoard, 3, "die Steuerplatine ist nicht fertig");
        Note($"gelötet in {(DateTime.UtcNow - started).TotalSeconds:0.0} s");
        await Seconds(0.7);
        Shot("chips_07_fertig");
        s.Client.UseBlock(table);
        await Expect(() => s.Client.Inventory[0].Id == ItemIds.ControlBoard, 3, "die Steuerplatine kommt nicht in die Hand");
        await Seconds(5);
        await Picture("chips_08_in_der_hand", Front(0.5, 2.2), top);

        // ---------------- Lötautomat ----------------
        var hopper = robot.Offset(0, 1, 0);
        server.PutInContainerForTest(hopper, 0, new ItemStack(ItemIds.CircuitBoard, 6));
        server.PutInContainerForTest(hopper, 1, new ItemStack(ItemIds.Chip, 12));
        server.PutInContainerForTest(hopper, 2, new ItemStack(Metals.Ingot(Metal.Tin), 2));
        await Expect(() => Modern.IsOn(At(robot)), 10, "der Lötautomat läuft nicht");
        await Hold(0, 0);
        var inside = new Vec3d(robot.X + 0.5, robot.Y + 0.6, robot.Z + 0.6);
        await Seconds(6);
        await Picture("chips_10_automat", V(2.2, 0, -1.35), inside);
        await Seconds(5.3);
        Shot("chips_11_automat_spaeter");
        await Window(robot, ContainerKind.SolderRobot, "loetautomat");
        await Expect(() => server.ContainerSlotsForTest(robot)[Soldering.OutSlot] is { IsEmpty: false }, 40, "der Automat macht keine Steuerplatine");
        await Picture("chips_12_werkstatt", V(0.8, 0, 1.8), V(0.6, 0.6, -3));

        // ---------------- Solarzellen ----------------
        var solar = new Vec3d(panel.X + 0.5, panel.Y + 0.4, panel.Z + 0.5);
        await Picture("chips_20_solarzelle", V(-6, 0, -1.2 + 0.1), solar);
        Note($"Solarzelle: {Chips.SolarLine(s.Client.World, panel, At(panel), s.Client.Calendar, s.Client.Weather)}, Netz {server.GridAt(panel)?.Net.Made:0} W aus fünf");
        await Picture("chips_21_solarhof", V(-3.6, 0, 2.6), V(-7, 0.2, -2.6));
        await Window(panel, ContainerKind.SolarPanel, "solarzelle");
        server.SetBlocks((panel, Chips.WithSnow(At(panel), true)), (panel.Offset(-1, 0, 0), Chips.WithSnow(At(panel.Offset(-1, 0, 0)), true)));
        await Picture("chips_22_verschneit", V(-6, 0, -1), solar);
        s.Client.UseBlock(panel);
        await Expect(() => !Chips.IsSnowed(At(panel)), 3, "der Schnee geht nicht ab");

        // ---------------- Umspanner ----------------
        await Expect(() => Modern.IsOn(At(near)) && Modern.IsOn(At(far)) && Electrics.IsOn(At(yard)), 6, "die Umspanner melden keine Hochspannung");
        await Picture("chips_30_umspanner", V(-6.3, 0, -5.9), new Vec3d(near.X + 0.5, near.Y + 0.6, near.Z + 0.5));
        await Picture("chips_31_leitung", V(1.5, 0, 4.5), V(1.5, 2.6, -8));
        await Picture("chips_32_gegenseite", V(11.5, 0, -5), V(9, 1.2, -8));

        // ---------------- Elektroofen mit zweiter Zutat ----------------
        server.PutInContainerForTest(furnace, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Quartz, 8));
        await Go(V(-8, 0, -5.8), new Vec3d(furnace.X + 0.5, furnace.Y + 0.5, furnace.Z + 0.5));
        await Seconds(1.5);
        if (Electrics.IsOn(At(furnace))) Fail("Quarz schmilzt ohne Koks");
        server.PutInContainerForTest(furnace, ContainerRules.MachineExtraSlot, new ItemStack(ItemIds.Coke, 8));
        await Expect(() => Electrics.IsOn(At(furnace)), 4, "der Elektroofen schmilzt Quarz mit Koks nicht");
        await Seconds(8);
        await Window(furnace, ContainerKind.ElectricFurnace, "elektroofen");

        // ---------------- nachts ----------------
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Go(Front(), top);
        await Hold(ItemIds.CircuitBoard, 1);
        s.Client.UseBlock(table);
        await Expect(() => s.Client.Solders[table].Board != 0, 3, "keine Platine für die Nacht");
        await Hold(ItemIds.Chip, 2);
        s.Client.UseBlock(table);
        s.Client.UseBlock(table);
        await Expect(() => s.Client.Solders[table].Open, 3, "keine Chips für die Nacht");
        await Hold(0, 0);
        Shot("chips_40_nachts");
        s.Client.SendChat("/zeit 12");

        // ---------------- in der Hand ----------------
        foreach (ushort id in (ushort[])[ItemIds.Silicon, ItemIds.SiliconWafer, ItemIds.GoldWire, ItemIds.Chip, ItemIds.CircuitBoard, BlockIds.SolderTable, BlockIds.SolarPanel, BlockIds.Transformer])
        {
            await Hold(id, 3);
            await Go(V(0, 0, 4), V(0, 0.8, 9));
            await Seconds(0.5);
            Shot($"chips_50_hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        server.AirTemperatureForTest = null;
    }
}
