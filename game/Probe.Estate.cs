using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Hof von allein: ein Ernte-Portal bei der Arbeit (Totale, von unten, der Greifer im Korn, Schaltkasten, Abladen), seine Schienen, ein
/// Kühlraum und ein Gewächshaus mit Klimagerät, die Fenster, Pflanzerde und alles in der Hand.
/// </summary>
public partial class Probe
{
    private async Task EstateLook(GameSession s)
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
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.02);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }

        server.AirTemperatureForTest = 16;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Gelände ----------------
        const int west = -9, east = 3, near = -2, width = 5;
        BlockPos core = P(west + 1, 0, near);
        BlockPos Plant(int row, int column) => Estate.At(core, 0, row, column);
        int last = east - west - 1;
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 18; x++)
        for (int z = -16; z <= 10; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = Soil.Dirt(2);
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 14; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        CropDef[] crops = [Farming.Wheat, Farming.Wheat, Farming.Rye, Farming.Rye, Farming.Flax, Farming.Flax, Farming.Carrot, Farming.Carrot, Farming.Cabbage, Farming.Cabbage, Farming.Sunflower, Farming.Sunflower];
        for (int row = -1; row <= last; row++)
        {
            foreach (int column in (int[])[-1, width])
            {
                b[Plant(row, column)] = (ushort)(BlockIds.FieldRail + (row == -1 ? 1 : 0) + (row == last ? 2 : 0));
                b[Plant(row, column).Offset(0, -1, 0)] = Soil.Dirt(2);
            }
            for (int column = 0; column < width; column++)
            {
                var crop = crops[Math.Clamp(row + 1, 0, crops.Length - 1)];
                int stage = row is >= 0 and <= 6 && (row * 3 + column) % 7 != 2 ? crop.Stages - 1 : (row + column * 2 & 3) % crop.Stages;
                b[Plant(row, column).Offset(0, -1, 0)] = column >= 3 ? BlockIds.PlantingField : Soil.Farmland(3);
                b[Plant(row, column)] = (ushort)(crop.FirstStage + stage);
            }
        }
        // ein Beregner mitten im Feld: Das Portal fährt darüber hinweg und lässt ihn stehen
        BlockPos sprinkler = Plant(2, 2);
        b[sprinkler] = BlockIds.Sprinkler;
        b[sprinkler.Offset(0, -1, 0)] = BlockIds.WaterPipe;
        b[core] = BlockIds.FieldGantry;
        BlockPos chest = Plant(last + 1, -1), battery = P(west + 3, 0, near + 1);
        b[chest] = BlockIds.Chest;
        b[battery] = BlockIds.Battery;

        // Rechts zwei Räume hinter einer Tür: vorn der Kühlraum aus Granit, dahinter das Gewächshaus
        void Room(int x0, int z0, int sx, int sy, int sz, ushort wall, ushort roof)
        {
            for (int x = -1; x <= sx; x++)
            for (int z = -1; z <= sz; z++)
            for (int y = -1; y <= sy; y++)
                b[P(x0 + x, y, z0 + z)] = y == sy ? roof : x < 0 || z < 0 || x == sx || z == sz ? wall : y < 0 ? BlockIds.Slate : BlockIds.Air;
        }
        Room(7, -3, 5, 3, 4, BlockIds.Granite, BlockIds.Granite);
        Room(7, -12, 7, 4, 7, BlockIds.BrickWall, Glazing.Skylight);
        for (int y = 1; y <= 3; y++) // Fensterwände nach Westen und Norden
        {
            for (int z = -11; z <= -7; z++) b[P(6, y, z)] = Glazing.Pane + 1;
            for (int x = 8; x <= 12; x++) b[P(x, y, -13)] = Glazing.Pane;
        }
        void Door(int x, int z, int facing)
        {
            b[P(x, 0, z)] = Doors.Make(BlockIds.WoodDoor, facing, false, false);
            b[P(x, 1, z)] = Doors.Make(BlockIds.WoodDoor, facing, false, true);
        }
        Door(9, 1, 2);
        Door(10, -5, 2);
        BlockPos cooler = P(9, 1, -3), heater = P(13, 0, -9), store = P(11, 0, -3);
        b[cooler] = Estate.ClimateBlock(0, standing: false, heats: false, on: false);
        b[heater] = Estate.ClimateBlock(1, standing: true, heats: false, on: false);
        b[store] = BlockIds.Chest;
        b[P(7, 0, -3)] = BlockIds.Battery;
        b[P(8, 0, -3)] = b[P(8, 1, -3)] = Cables.Make(Cables.Kinds[1], 5);
        b[P(13, 0, -12)] = BlockIds.Battery;
        b[P(13, 0, -11)] = b[P(13, 0, -10)] = Cables.Make(Cables.Kinds[1], 0);
        b[P(7, 2, -3)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(11, 2, 0)] = Lamps.WallTorch(BlockIds.Torch, 2);
        b[P(8, 1, 0)] = b[P(8, 2, -8)] = BlockIds.Air;
        for (int x = 7; x <= 11; x++)
        for (int z = -11; z <= -7; z++)
        {
            bool water = x == 9 && z is > -11 and < -7;
            b[P(x, -1, z)] = water ? BlockIds.Water : BlockIds.PlantingField;
            if (!water) b[P(x, 0, z)] = (ushort)((x < 9 ? Farming.Wheat : Farming.Carrot).FirstStage + (x * 5 + z * 3 & 3));
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(P(12, 3, -3)) == BlockIds.Granite && Estate.IsGantry(At(core)) && At(P(13, 0, -12)) == BlockIds.Battery, 15, "Hof steht");
        foreach (var p in (BlockPos[])[battery, P(7, 0, -3), P(13, 0, -12)]) server.SetBatteryForTest(p, 1);
        server.SetContainerSettingForTest(cooler, -8, 0);
        await Seconds(1);

        // ---------------- 1. Das Portal bei der Arbeit ----------------
        var estate = s.EstateView;
        await Picture("hof_01_portal_wartet", V(-3, 0, 4.6), V(-5, 1.6, -5), 1.2);
        ushort[] seeds = [ItemIds.WheatSeeds, Farming.Rye.Seed, ItemIds.FlaxSeeds, ItemIds.CarrotSeeds];
        for (int i = 0; i < seeds.Length; i++) server.PutInContainerForTest(core, i, new ItemStack(seeds[i], 24));
        server.PutInContainerForTest(core, Estate.SeedSlots, new ItemStack(ItemIds.Fertilizer, 12));
        await Expect(() => estate.PoseAt(core) is { Arm: > 0.95 }, 12, "Der Greifer senkt sich nicht");
        Shot("hof_02_greifer_unten");
        // Vom Spieler aus unter dem Querträger hindurch
        await Expect(() => estate.PoseAt(core) is { Along: > 1.2 }, 40, "Das Portal fährt nicht weiter");
        Look(V(-1.4, 0, -4.6), V(-8, 1.9, -5));
        await Seconds(0.6);
        await Expect(() => estate.PoseAt(core) is { Arm: > 0.9 }, 8, "Der Greifer senkt sich nicht wieder");
        Shot("hof_03_im_feld");
        double along = estate.PoseAt(core)!.Value.Along;
        Look(V(-8 + along + 1.7, 0, -1), V(-8 + along, 1.5, -5));
        await Seconds(0.4);
        await Expect(() => estate.PoseAt(core) is { Arm: > 0.4 and < 0.8 }, 8, "Der Arm bewegt sich nicht");
        Shot("hof_04_arm_nah");
        Look(V(-8 + along + 0.9, 0, -5.6), V(-8 + along - 0.2, 2.9, -4));
        await Seconds(0.5);
        Shot("hof_05_von_unten");
        await Picture("hof_06_schaltkasten", V(-7.2, 0, 0.6), V(-8, 0.6, -2), 0.6);
        await Picture("hof_07_schiene", V(-11.4, 0, -0.4), V(-8.6, 0.1, -2.2), 0.6);
        await Picture("hof_08_totale", V(3.4, 0, 3.4), V(-4.6, 1.2, -4.6), 0.8);

        await Expect(() => estate.PoseAt(core) is { Along: > 1.9 }, 45, "Das Portal kommt nicht bis zum Beregner");
        await Picture("hof_09_ueber_dem_beregner", V(-8 + 2 + 2.6, 0, -1), V(-8 + 2, 1.0, -5), 0.5);
        await Expect(() => estate.PoseAt(core) is { Along: > 2.9 }, 45, "Das Portal fährt nicht über den Beregner weiter");
        if (!Controls.IsSprinkler(At(sprinkler))) Fail("Der Beregner steht nicht mehr im Feld");

        // ---------------- 2. Fenster ----------------
        async Task Window(BlockPos p, ContainerKind kind, Vec3d from, string name)
        {
            Look(from, new Vec3d(p.X + 0.5, p.Y + 0.5, p.Z + 0.5));
            await Seconds(0.4);
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind && c.Pos == p, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"hof_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        await Window(core, ContainerKind.Gantry, V(-7, 0, 0), "portal");

        // Lexikon: der Artikel zum Portal, danach die Räume
        foreach (string page in (string[])["portal", "klima", "gewaechshaus", "pflanzerde"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen, 3, "Lexikon offen");
            await Seconds(0.5);
            Shot($"hof_lexikon_{page}");
        }
        foreach (bool down in (bool[])[true, false])
            Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.H, Keycode = Godot.Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        await Seconds(0.3);

        // ---------------- 3. Klimagerät ----------------
        await Expect(() => Modern.IsOn(At(cooler)) && Modern.IsOn(At(heater)), 10, "Die Klimageräte laufen nicht");
        await Expect(() => estate.FanAt(cooler) is { Speed: > 10 }, 5, "Der Lüfter dreht sich nicht");
        for (int i = 0; i < 6; i++) server.PutInContainerForTest(store, i, new ItemStack(ItemIds.RawMeat, 8));
        await Picture("hof_10_kuehlraum", V(10.4, 0, 0), V(9, 1.2, -3), 1.2);
        await Picture("hof_11_wandgeraet", V(9.3, 0, -1.4), V(9, 1.5, -3), 0.6);
        await Window(cooler, ContainerKind.Climate, V(9.6, 0, -1), "klimageraet");
        server.AirTemperatureForTest = 2;
        await Expect(() => Estate.Heats(At(heater)) && Modern.IsOn(At(heater)), 6, "Das Gerät heizt nicht");
        await Expect(() => server.ClimateAtForTest(P(8, 0, -6)) is { IsRoom: true, Greenhouse: true }, 12, "Unter echtem Glas ist kein Gewächshaus");
        await Picture("hof_12b_glashaus_aussen", V(2.4, 0, -13.6), V(8, 2, -9), 1.0);
        await Picture("hof_12_gewaechshaus", V(8, 0, -6.4), V(11.4, 0.8, -10.4), 1.0);
        await Picture("hof_13_standgeraet", V(11.6, 0, -8.4), V(13, 0.6, -9), 0.6);
        await Window(heater, ContainerKind.Climate, V(11.6, 0, -8.4), "gewaechshaus");
        server.AirTemperatureForTest = 16;

        // ---------------- 4. Abladen ----------------
        Look(V(5.4, 0, 0.6), V(1.6, 1.2, -3));
        await Expect(() => server.ContainerSlotsForTest(chest).Any(i => !i.IsEmpty), 150, "Die Ernte kommt nicht in der Truhe an");
        Shot("hof_14_abladen");
        await Picture("hof_15_nachgesaet", V(-3, 1.4, 1.4), V(-6, 0, -5), 0.6);

        // ---------------- 5. In der Hand, Pflanzerde ----------------
        server.SetBlocks([.. Enumerable.Range(0, 5).SelectMany(i => (IEnumerable<(BlockPos, ushort)>)[(P(-13 + i, -1, 4), i < 4 ? Soil.Dirt(i + 1) : BlockIds.PlantingSoil), (P(-13 + i, -1, 5), i < 4 ? Soil.Farmland(i + 1) : BlockIds.PlantingField), (P(-13 + i, 0, 3), i < 4 ? Soil.Dirt(i + 1) : BlockIds.PlantingSoil)])]);
        await Picture("hof_16_pflanzerde", V(-11, 0, 7.4), V(-11, -0.4, 4), 0.8);
        ushort[] items = [BlockIds.FieldGantry, BlockIds.FieldRail, BlockIds.ClimateUnit, BlockIds.PlantingSoil];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 4));
        await Until(() => Enumerable.Range(0, items.Length).All(i => s.Client.Inventory[i].Id == items[i]), 4, "Teile im Gepäck");
        Look(V(-3, 0, 6), V(-3, 1, -6));
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.8);
            Shot($"hof_hand_{i + 1}");
        }
        server.ClearInventoryForTest("Probe");
        server.AirTemperatureForTest = null;
    }
}
