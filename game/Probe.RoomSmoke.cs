using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Rauch im Raum: eine Stube mit Feuerstelle ohne Schornstein, von klarer Luft bis Rauch auf Kopfhöhe, dann Tür auf. Dazu ein kühler Raum mit Fass und Eimer voll Eis.</summary>
public partial class Probe
{
    private async Task RoomSmokeLook(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
        var feet = s.Player.Body.Position.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var parts = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= 14; x++)
        for (int z = -14; z <= 3; z++)
        {
            parts[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 7; y++) parts[P(x, y, z)] = BlockIds.Air;
        }
        void House(int x0, int z0, int sx, int sz, ushort wall, ushort floor)
        {
            for (int x = -1; x <= sx; x++)
            for (int z = -1; z <= sz; z++)
            for (int y = -1; y <= 3; y++)
                parts[P(x0 + x, y, z0 + z)] = y < 0 ? floor : y == 3 || x < 0 || z < 0 || x == sx || z == sz ? wall : BlockIds.Air;
        }
        House(-3, -11, 6, 6, BlockIds.Planks, BlockIds.Planks);
        House(8, -11, 4, 4, BlockIds.Planks, BlockIds.Planks); // aus Holz: kein Keller, nur das Eis kühlt
        BlockPos fire = P(-1, 0, -10), door = P(0, 0, -5), middle = P(0, 1, -8), tub = P(9, 0, -11), pail = P(10, 0, -11), iceDoor = P(9, 0, -7);
        parts[fire.Offset(0, -1, 0)] = BlockIds.Granite;
        parts[fire] = BlockIds.Campfire;
        parts[P(-3, 1, -8)] = parts[P(2, 1, -8)] = BlockIds.Torch;
        parts[P(-3, 0, -8)] = parts[P(2, 0, -8)] = BlockIds.Planks;
        parts[P(2, 0, -11)] = BlockIds.Chest;
        parts[tub] = BlockIds.Barrel;
        parts[pail] = BlockIds.StandingBucket;
        parts[P(11, 0, -11)] = BlockIds.Chest;
        parts[P(8, 0, -8)] = BlockIds.Torch;
        foreach (var d in new[] { door, iceDoor })
            (parts[d], parts[d.Offset(0, 1, 0)]) = (Doors.Make(BlockIds.WoodDoor, 2, false, false), Doors.Make(BlockIds.WoodDoor, 2, false, true));
        server.AirTemperatureForTest = 8;
        server.SetBlocks([.. parts.Select(kv => (kv.Key, kv.Value))]);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.Campfire && s.Client.World.GetBlock(tub) == BlockIds.Barrel, 5, "Stube und Eiskammer stehen");

        var corner = V(1.6, 0, -5.8);
        (double Smoke, double Bottom, int Flues, int Smokers) Room() => server.RoomSmokeForTest(middle) ?? (-1, 0, 0, 0);
        LookFrom(s, corner, V(-1.2, 1.5, -10.5));
        await Seconds(2);
        if (Room() is not { Smoke: 0, Smokers: 2 }) Fail($"nur zwei Fackeln: {Room()}");
        Shot("rauch_1_klar");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 16));
        server.LightForTest(fire);
        await Seconds(6);
        if (Room() is not { Smokers: 3, Smoke: > 1 and < 4 }) Fail($"sechs Sekunden Feuer: {Room()}");

        async Task Fill(double height, string picture)
        {
            double smoke = 36 * (3 - height);
            server.SetRoomSmokeForTest(middle, smoke);
            await Until(() => s.RoomSmoke.ShownForTest is { Fields: 36 } shown && Math.Abs(shown.Bottom - (feet.Y + height)) < 0.15, 8, $"Rauch hängt auf {height:0.0}");
            await Seconds(0.4);
            Shot(picture);
            Note($"{picture}: Unterseite {s.RoomSmoke.ShownForTest.Bottom - feet.Y:0.00} über dem Boden, Luft {s.Client.Stats?.Air:0.0} s, {Room()}");
        }
        await Fill(2.6, "rauch_2_unter_der_decke");
        float full = s.Client.Stats!.MaxAir;
        if (s.Client.Stats.Air < full) Fail("unter der Decke kostet der Rauch noch keine Luft");
        await Fill(1.9, "rauch_3_ueber_dem_kopf");
        int coughs = s.Audio.PlayedCount(Selfcraft.Core.Audio.Sound.Cough);
        await Fill(1.3, "rauch_4_auf_kopfhoehe");
        await Seconds(6);
        Shot("rauch_5_luft_geht_aus");
        if (s.Client.Stats!.Air > full - 4) Fail($"die Luft geht nicht aus: {s.Client.Stats.Air:0.0} von {full:0.0}");
        if (s.Audio.PlayedCount(Selfcraft.Core.Audio.Sound.Cough) <= coughs) Fail("man hört sich nicht husten");
        await Fill(0.5, "rauch_6_dicht");
        LookFrom(s, V(0, 0, 1.5), V(0, 1.4, -5));
        await Seconds(1.2);
        Shot("rauch_7_von_aussen");
        LookFrom(s, corner, V(-1.2, 1.5, -10.5));
        await Seconds(1);
        var open = Doors.Make(BlockIds.WoodDoor, 2, true, false);
        server.SetBlocks([(door, open), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, true, true))]);
        await Until(() => s.Client.Stats is { Smoke: 0 } && s.RoomSmoke.ShownForTest.Fields == 0, 15, "Tür auf, der Rauch ist weg");
        await Until(() => s.Client.Stats is { } st && st.Air >= full, 15, "wieder bei Atem");
        Shot("rauch_8_tuer_auf");

        // ---- Fass und Eimer mit Eis kühlen einen warmen Raum
        server.AirTemperatureForTest = 24;
        BlockPos inside = P(10, 0, -9);
        double Air() => server.ClimateAtForTest(inside).Plant;
        s.Client.SendChat("/heilen");
        LookFrom(s, V(11, 0, -8), V(9.4, 0.4, -11));
        await Seconds(2);
        double before = Air();
        server.PutInContainerForTest(tub, Barrels.IceSlot, new ItemStack(ItemIds.IceLump, 32));
        server.PutInContainerForTest(tub, Barrels.LiquidSlot, new ItemStack(ItemIds.WaterLiquid, 12));
        server.PutInContainerForTest(pail, IceVessels.Bucket.Ice, new ItemStack(ItemIds.IceLump, 7));
        server.PutInContainerForTest(pail, IceVessels.Bucket.Liquid, new ItemStack(ItemIds.WaterLiquid, 2));
        await Until(() => Air() < before - 4, 40, $"der Raum wird kühler: {before:0.0} °C vorher");
        await Seconds(1);
        Shot("eis_1_kuehler_raum");
        Note($"Raum vorher {before:0.0} °C, jetzt {Air():0.0} °C; {s.Hud.LookAtText.Replace("\n", " / ")}");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Stone, 1)); // die leere Hand holte das Eis heraus
        await Until(() => s.Client.Inventory[0].Id == BlockIds.Stone, 4, "Stein in der Hand");
        s.Client.SelectSlot(0);
        s.Client.UseBlock(tub);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container?.Pos == tub, 4, "Fass offen");
        await Seconds(0.6);
        Note($"Fass mit Eis: {s.Client.Container?.Info}");
        if (s.Client.Container?.Info is not { } line || !line.Contains("reicht noch") || !line.Contains("Raum: ")) Fail("das Fass sagt nicht, wie lange das Eis reicht und wie kühl der Raum ist");
        Shot("eis_2_fenster");
        s.InventoryScreen.Close();
        server.AirTemperatureForTest = null;
    }
}
