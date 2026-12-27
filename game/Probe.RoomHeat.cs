using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Räume heizen: eine Stube mit Feuerstelle im Winter, dazu Truhen in Stube, Sonne und Keller mit ihrer Anzeige.</summary>
public partial class Probe
{
    private async Task RoomHeatLook(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
        var feet = s.Player.Body.Position.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        var parts = new Dictionary<BlockPos, ushort>();
        for (int x = -11; x <= 9; x++)
        for (int z = -11; z <= 3; z++)
        {
            parts[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 7; y++) parts[P(x, y, z)] = BlockIds.Air;
        }
        void House(int x0, int z0, int sx, int sz, ushort wall, ushort floor, ushort roof)
        {
            for (int x = -1; x <= sx; x++)
            for (int z = -1; z <= sz; z++)
            for (int y = -1; y <= 3; y++)
                parts[P(x0 + x, y, z0 + z)] = y < 0 ? floor : y == 3 ? roof : x < 0 || z < 0 || x == sx || z == sz ? wall : BlockIds.Air;
        }
        House(-9, -9, 5, 5, BlockIds.Planks, BlockIds.Planks, BlockIds.Planks);
        House(3, -9, 4, 4, BlockIds.Granite, BlockIds.Granite, BlockIds.Granite);
        BlockPos fire = P(-7, 0, -9), warmChest = P(-9, 0, -8), warmTorch = P(-5, 1, -7), door = P(-7, 0, -4);
        BlockPos coldChest = P(4, 0, -9), jar = P(5, 0, -9), coldTorch = P(3, 1, -7), coldDoor = P(4, 0, -5), sunChest = P(0, 0, -3);
        parts[P(-7, -1, -9)] = BlockIds.Granite;
        parts[fire] = BlockIds.Campfire;
        parts[warmChest] = parts[coldChest] = parts[sunChest] = BlockIds.Chest;
        parts[jar] = BlockIds.Vessel;
        parts[warmTorch] = parts[coldTorch] = BlockIds.Torch;
        foreach (var d in new[] { door, coldDoor })
            (parts[d], parts[d.Offset(0, 1, 0)]) = (Doors.Make(BlockIds.WoodDoor, 2, false, false), Doors.Make(BlockIds.WoodDoor, 2, false, true));
        server.AirTemperatureForTest = -8;
        server.SetBlocks([.. System.Linq.Enumerable.Select(parts, kv => (kv.Key, kv.Value))]);
        await Until(() => s.Client.World.GetBlock(coldChest) == BlockIds.Chest && s.Client.World.GetBlock(fire) == BlockIds.Campfire, 5, "Haus und Keller stehen");
        foreach (var c in new[] { warmChest, coldChest, sunChest })
        {
            server.PutInContainerForTest(c, 0, new ItemStack(ItemIds.RawMeat, 6));
            server.PutInContainerForTest(c, 1, new ItemStack(ItemIds.Carrot, 12));
        }

        async Task<string> Open(BlockPos at, Vec3d from, string picture)
        {
            LookFrom(s, from, at.Center);
            await Seconds(0.6);
            s.Client.UseBlock(at);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container?.Pos == at, 4, "Fenster offen");
            await Seconds(0.5);
            string info = s.Client.Container?.Info ?? "";
            Shot(picture);
            Note($"{picture}: {info}");
            s.InventoryScreen.Close();
            await Seconds(0.3);
            return info;
        }
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var parlour = V(-5.6, 0, -5.3);

        // ---- Winter, −8 °C: die Stube erst kalt, dann mit Feuer
        LookFrom(s, V(-7, 0, 1.5), V(-7, 1.4, -5));
        await Seconds(1.5);
        Shot("raum_1_haus_von_aussen");
        LookFrom(s, parlour, V(-7.6, 0.6, -8.5));
        await Until(() => s.Client.Stats is { } st && MathF.Abs(st.Temperature + 8) < 1, 6, "in der kalten Stube −8 °C");
        await Seconds(0.8);
        Shot("raum_2_stube_kalt");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 16));
        server.LightForTest(fire);
        const double goal = Thermal.FireMax; // bei diesem Frost heizt die Feuerstelle eine Stube bis an ihre Grenze
        await Seconds(20);
        double between = s.Client.Stats?.Temperature ?? -99;
        Shot("raum_3_stube_wird_warm");
        if (between < -6 || between > goal - 2) Fail($"nach 20 s sind es {between:0.0} °C (am Ende {goal:0.0})");
        server.SetRoomTemperatureForTest(P(-7, 1, -7), goal - 3); // der Rest dauert sonst Minuten
        await Until(() => s.Client.Stats is { } st && Math.Abs(st.Temperature - goal) < 1, 120, $"die Stube erreicht {goal:0} °C");
        Note($"Stube mit Feuerstelle: draußen −8 °C, nach 20 s {between:0.0} °C, am Ende {s.Client.Stats?.Temperature:0.0} °C");
        Shot("raum_4_stube_warm");
        string warm = await Open(warmChest, parlour, "raum_5_truhe_in_der_stube");
        if (warm.Contains('−') || !warm.Contains("Essen verdirbt mit")) Fail($"Truhe in der warmen Stube: {warm}");

        // ---- Sommer, 24 °C: Sonne gegen Keller
        server.AirTemperatureForTest = 24;
        server.SetRoomTemperatureForTest(coldChest, Farming.CellarTemperature);
        await Seconds(31); // so lange gilt eine gemerkte Temperatur
        string sun = await Open(sunChest, V(0.3, 0, -0.9), "raum_6_truhe_in_der_sonne");
        string cellar = await Open(coldChest, V(4.6, 0, -6.6), "raum_7_truhe_im_keller");
        string clay = await Open(jar, V(4.6, 0, -6.6), "raum_8_gefaess_im_keller");
        if (!sun.Contains("24 °C") || sun.Contains("Keller")) Fail($"Truhe im Freien: {sun}");
        // Wer im Keller steht, wärmt ihn ein wenig: 50 bis 59 %
        if (!cellar.Contains("Keller, 5 °C: Essen verdirbt mit 5") || !clay.Contains("Keller")) Fail($"im Keller: {cellar} / {clay}");
        LookFrom(s, V(4.8, 0, -6.4), V(4.6, 0.6, -9));
        await Seconds(0.8);
        Shot("raum_9_keller");
        server.AirTemperatureForTest = null;
    }
}
