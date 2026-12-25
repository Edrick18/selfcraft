using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Strom (Epoche 7): ein kleiner Hof, vorn offen. Links ein Wasserrad am Bach und ein Windrotor auf seinem Mast, an beiden nur ein Dynamo
/// dazu; rechts eine Dampfmaschine mit Dampfgenerator. Alle hängen an derselben Leitung in ein Haus mit Akkus, Lampen, Türantrieb und
/// Geräten. Geprüft wird die Reihenfolge des Nutzers: erst reicht das Vorhandene für Licht, dann bringt der Dampf ein Mehrfaches.
/// </summary>
public partial class Probe
{
    private async Task Electricity(GameSession s)
    {
        var server = s.Server!;
        var stand = s.Player.WorldPosition;
        var feet = stand.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        CableKind copper = Cables.Kinds[0], cloth = Cables.Kinds[1], heavy = Cables.Kinds[2];
        const int east = 0, west = 1, up = 2, down = 3, north = 5; // Seiten wie PowerNet.Dirs

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        // Aufnahmen von oben: solange steht ein Stein unter den Füßen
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
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.25);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.RemoveCreaturesNearForTest(stand, 50);
        await SetHour(12);

        // ---------------- Gelände: Wiese, freier Himmel ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -16; z <= 15; z++)
        {
            b[P(x, -3, z)] = BlockIds.Granite;
            b[P(x, -2, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 14; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        // Freier Himmel über dem Windrotor
        for (int y = 15; y <= 50; y++)
        for (int x = -7; x <= -3; x++) b[P(x, y, -11)] = b[P(x, y, -12)] = BlockIds.Air;

        // ---------------- Bach mit Wasserrad (Achse Ost–West), daran der Dynamo ----------------
        var wheel = P(-11, 0, -5);
        for (int z = -4; z <= 4; z++)
        {
            b[wheel.Offset(0, -2, z)] = BlockIds.Granite;
            b[wheel.Offset(-1, -1, z)] = b[wheel.Offset(1, -1, z)] = BlockIds.Granite;
            b[wheel.Offset(0, -1, z)] = BlockIds.Air;
        }
        b[wheel.Offset(0, -1, -4)] = b[wheel.Offset(0, -1, 4)] = BlockIds.Granite;
        b[wheel.Offset(0, -1, -3)] = BlockIds.Water;
        b[wheel] = BlockIds.WaterWheel;
        var waterDynamo = wheel.Offset(1, 0, 0);
        b[waterDynamo] = Facings.Make(BlockIds.Dynamo, 3);

        // ---------------- Windrotor auf einem Mast, dahinter der Dynamo ----------------
        var rotor = P(-5, 6, -11);
        var windDynamo = rotor.Offset(0, 0, -1);
        for (int y = 0; y < 6; y++) b[P(-5, y, -12)] = BlockIds.Planks;
        b[rotor] = Rotors.Make(RotorKind.WindSmall, 1, Rotors.SmallSailSets);
        b[windDynamo] = Facings.Make(BlockIds.Dynamo, 2);
        for (int y = 0; y <= 6; y++) b[P(-4, y, -12)] = Cables.Make(copper, west);

        // ---------------- Dampfmaschine über Wasser, daran der Dampfgenerator ----------------
        var engine = P(10, 0, -7);
        var steam = engine.Offset(1, 0, 0);
        b[engine.Offset(0, -1, 0)] = BlockIds.Water;
        b[engine] = Facings.Make(BlockIds.SteamEngine, 1);
        b[steam] = Facings.Make(BlockIds.SteamGenerator, 3);

        // ---------------- Haus: Rückwand, Seiten, Dach; vorn offen ----------------
        for (int x = -5; x <= 5; x++)
        for (int z = -5; z <= 0; z++)
        {
            b[P(x, -1, z)] = BlockIds.Planks;
            b[P(x, 4, z)] = BlockIds.Planks;
            if (z == -5 || Math.Abs(x) == 5)
                for (int y = 0; y <= 3; y++) b[P(x, y, z)] = BlockIds.Planks;
        }
        var doorAt = P(5, 0, -1);
        b[P(-5, 1, -4)] = b[P(5, 1, -4)] = BlockIds.CableDuct;

        // Leitung vom Bach und vom Windrotor zum Haus (Kupfer), vom Dampf (Starkstrom), im Haus an der Rückwand über den Geräten
        for (int z = -5; z <= -4; z++) b[P(-9, 0, z)] = Cables.Make(copper, down);
        for (int x = -8; x <= -6; x++) b[P(x, 0, -4)] = Cables.Make(copper, down);
        for (int z = -11; z <= -5; z++) b[P(-6, 0, z)] = Cables.Make(copper, down);
        b[P(-5, 0, -11)] = b[P(-4, 0, -11)] = Cables.Make(copper, down);
        b[P(-6, 1, -4)] = Cables.Make(copper, east);
        for (int x = 11; x >= 6; x--) b[P(x, 0, -4)] = Cables.Make(heavy, down);
        b[P(11, 0, -6)] = b[P(11, 0, -5)] = Cables.Make(heavy, down);
        b[P(6, 1, -4)] = Cables.Make(heavy, west);
        for (int x = -4; x <= 4; x++) b[P(x, 1, -4)] = Cables.Make(heavy, north);

        // Geräte an der Rückwand, Vorderseite nach Süden
        BlockPos batteryA = P(-4, 0, -4), batteryB = P(-3, 0, -4), furnace = P(-1, 0, -4), fridge = P(0, 0, -4), stove = P(1, 0, -4), charger = P(3, 0, -4), radio = P(4, 0, -4);
        b[batteryA] = b[batteryB] = BlockIds.Battery;
        b[furnace] = BlockIds.ElectricFurnace;
        b[fridge] = BlockIds.Fridge;
        b[stove] = BlockIds.ElectricStove;
        b[charger] = BlockIds.Charger;
        b[radio] = BlockIds.RadioBoard;

        // Licht: Schalter an der Rückwand, darüber die Leitung zur Decke
        var toggle = P(-2, 2, -4);
        b[toggle] = Facings.Make(BlockIds.PowerSwitch, 0);
        b[P(-2, 3, -4)] = Cables.Make(cloth, north);
        for (int x = -3; x <= 3; x++) b[P(x, 3, -3)] = Cables.Make(cloth, up);
        b[P(-2, 3, -3)] = Cables.Make(cloth, up);
        BlockPos[] pendants = [P(-3, 3, -2), P(0, 3, -2), P(3, 3, -2)];
        foreach (var p in pendants) b[p] = ElectricLamps.Kinds[1].First;
        var bulb = P(4, 3, -3);
        b[bulb] = ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Wall, 1);
        var standing = P(-4, 0, -2);
        b[P(-4, 0, -3)] = Cables.Make(cloth, down);
        b[standing] = ElectricLamps.Kinds[2].First;
        var yard = P(-8, 0, 1);
        for (int z = -3; z <= 0; z++) b[P(-8, 0, z)] = Cables.Make(copper, down);
        b[yard] = ElectricLamps.Kinds[3].First;
        b[yard.Offset(0, 1, 0)] = ElectricLamps.Make(ElectricLamps.Kinds[3], Mount.Floor, top: true);

        // Tür in der Ostwand mit Antrieb, Leitung an der Wand entlang
        var drive = P(4, 2, -1);
        b[P(4, 1, -3)] = b[P(4, 1, -2)] = b[P(4, 2, -2)] = Cables.Make(cloth, east);
        b[drive] = Facings.Make(BlockIds.DoorDrive, 1);
        ushort door = Doors.Make(BlockIds.WoodDoor, 1, false, false), doorTop = Doors.Make(BlockIds.WoodDoor, 1, false, true);
        b[doorAt] = door;
        b[doorAt.Offset(0, 1, 0)] = doorTop;

        // Motor mit Mühle über einem Winkelgetriebe, draußen vor der Tür
        BlockPos motor = P(8, 0, -2), gear = P(9, 0, -2), mill = P(9, 1, -2);
        b[P(8, 0, -3)] = Cables.Make(heavy, down);
        b[motor] = Facings.Make(BlockIds.ElectricMotor, 1);
        b[gear] = PowerNet.Gear(1, 2);
        b[mill] = BlockIds.Millstone;

        // Truhe ohne Leitung für das Funkbrett und den Herd
        var chest = P(-4, 0, 0);
        b[chest] = BlockIds.Chest;

        // Kabelmuster: jede Art über Boden, Innenecke, Wand und Außenkante
        for (int k = 0; k < 3; k++)
        {
            int z = 4 + k;
            for (int y = 0; y <= 1; y++) b[P(6, y, z)] = b[P(7, y, z)] = BlockIds.Granite;
            for (int x = 3; x <= 5; x++) b[P(x, 0, z)] = Cables.Make(Cables.Kinds[k], down);
            b[P(5, 1, z)] = Cables.Make(Cables.Kinds[k], east);
            b[P(6, 2, z)] = b[P(7, 2, z)] = Cables.Make(Cables.Kinds[k], down);
        }

        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(wheel) == BlockIds.WaterWheel && At(batteryA) == BlockIds.Battery && At(mill) == BlockIds.Millstone && Electrics.Is(At(steam)), 10, "Hof steht");
        server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Leather, 5));

        double Made() => server.GridAt(batteryA)?.Net.Made ?? 0;
        double Water() => server.GridAt(waterDynamo)?.Net.Made ?? 0;

        // ---------------- 1. Nur Rad und Rotor: reicht für Licht und nebenbei für den Akku ----------------
        await Expect(() => Water() >= Rotors.SmallWaterMax * Electrics.DynamoWattsPerForce - 1, 15, "Dynamo am Wasserrad macht keinen Strom");
        double calm = Made();
        Note($"Wasserrad und Windrotor zusammen: {calm:0} W, ohne Brennstoff");
        if (server.GridAt(steam) is { Net.Made: var one } && Math.Abs(one - calm) > 60) Fail("Dampfseite und Radseite hängen nicht am selben Netz");
        await Expect(() => ElectricLamps.IsOn(At(standing)) && ElectricLamps.IsOn(At(yard.Offset(0, 1, 0))), 6, "Stehlampe und Hoflampe brennen nicht");
        if (pendants.Any(p => ElectricLamps.IsOn(At(p)))) Fail("Hängelampen brennen, obwohl der Schalter aus ist");

        await Picture("strom_1_hof_tag", V(-1, 6, 12), V(-1, 1.5, -5), 1.5);
        await Picture("strom_2_wasserrad_dynamo", V(-7.4, 1, -2.2), V(-10.6, 0.6, -5));
        await Picture("strom_3_windrotor_dynamo", V(-1.6, 6, -14.4), V(-5, 6.6, -11.6));
        await Picture("strom_4_kabel_muster", V(2.6, 1, 8.4), V(5.4, 0.7, 5));

        // ---------------- 2. Schalter: Licht im Haus ----------------
        await SetHour(0);
        server.RemoveCreaturesNearForTest(stand, 50);
        await Picture("strom_5_haus_nacht_schalter_aus", V(0, 1.2, 5), V(0, 1.4, -4), 1.5);
        Look(V(-2, 0, -2.6), V(-2, 2.3, -4));
        await Seconds(0.5);
        s.Client.UseBlock(toggle);
        await Expect(() => pendants.All(p => ElectricLamps.IsOn(At(p))) && ElectricLamps.IsOn(At(bulb)), 5, "Schalter macht kein Licht");
        await Picture("strom_6_haus_nacht_licht", V(0, 1.2, 5), V(0, 1.4, -4), 1.5);
        await Picture("strom_7_hof_nacht", V(-3, 5, 11), V(-2, 1, -5), 1.2);
        await MeasureFps("Hof mit Strom bei Nacht im Bild", 2, _ => { });

        // ---------------- 3. Dampf: ein Mehrfaches, solange Kohle da ist ----------------
        await SetHour(12);
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 24));
        server.LightForTest(engine);
        await Expect(() => Made() >= calm * 0.5 + Mechanics.SteamEnginePower * Electrics.SteamWattsPerForce - 5, 12, "Dampfgenerator bringt kein Mehrfaches");
        Note($"Mit Dampf: {Made():0} W");
        await Picture("strom_8_dampfgenerator", V(12.4, 1, -4.4), V(10.6, 0.5, -7), 1.2);
        await Expect(() => server.GridAt(batteryA) is { Got: > 50 }, 5, "Akku lädt nicht mit Dampf");

        // ---------------- 4. Motor, Türantrieb ----------------
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 8));
        await Expect(() => Electrics.IsOn(At(motor)) && server.PowerAt(mill).Supply > 0, 8, "Elektromotor treibt die Mühle nicht");
        await Picture("strom_9_motor_muehle", V(6.8, 1, 0.8), V(8.8, 0.7, -2));
        await ElectricDevices(s, P, Look, V, Picture, Expect);
    }
}
