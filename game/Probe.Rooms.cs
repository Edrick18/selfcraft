using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket House: <c>HouseKitchen</c> richtet eine Küche über Eck ein, <c>HouseBath</c> ein Bad an einer richtigen Wasserleitung, <c>HouseLiving</c> ein Wohnzimmer mit Ecksofa und
/// brennendem Kamin, <c>HouseLamps</c> zeigt alle Lampen bei Nacht, <c>HouseSorts</c> alle Sorten nebeneinander, <c>HouseItems</c> Symbole, Hand und Boden.
/// </summary>
public partial class Probe
{
    private static ushort HouseId(HousePart part, int style = 0, int facing = 0, int phase = 0, int half = 0, int mount = 0) => HouseIds.Make(part, style, facing, phase, half, mount);

    private static IEnumerable<(BlockPos, ushort)> HouseWhole(BlockPos at, ushort id) => HouseIds.Group(at, id).Select(g => (g.Pos, g.Id));

    /// <summary>Volle Akkus an diese Stellen: was sie berührt, hat Strom.</summary>
    private async Task HousePower(GameSession s, IEnumerable<BlockPos> at)
    {
        var all = at.ToList();
        await ClutterSet(s, [.. all.Select(p => (p, BlockIds.Battery))], "Strom");
        foreach (var p in all) s.Server!.SetBatteryForTest(p, 1);
    }

    private async Task HouseWaits(Func<bool> ready, string what, double seconds = 12)
    {
        if (!await RuinsWait(ready, seconds)) Fail(what);
    }

    private async Task HouseKitchen(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 7, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Counter(HousePart part, int style, int facing) => HouseId(part, style, facing);

        // Wand im Westen, Kacheln hinter der Zeile
        var wall = new List<(BlockPos, ushort)>();
        for (int up = 0; up < 4; up++) for (int z = 0; z <= 6; z++) wall.Add((At(-5, up, z), BlockIds.BirchPlanks));
        await ClutterSet(s, wall, "Westwand");
        const int white = 0, green = 3;
        var things = new List<(BlockPos, ushort)>
        {
            // Zeile an der Nordwand (Rücken nach Norden = 0), um die Ecke an der Westwand (3)
            (At(-4), Counter(HousePart.Base, white, 0)), (At(-3), Counter(HousePart.Drawers, white, 0)), (At(-2), Counter(HousePart.Sink, white, 0)), (At(-1), Counter(HousePart.Base, white, 0)),
            (At(0), Electrics.With(Facings.Make(BlockIds.ElectricStove, 0), false)), (At(1), Counter(HousePart.Drawers, white, 0)), (At(2), Counter(HousePart.Base, white, 0)),
            (At(-4, 0, 1), Counter(HousePart.Drawers, white, 3)), (At(-4, 0, 2), Counter(HousePart.Base, white, 3)), (At(-4, 0, 3), Counter(HousePart.Base, white, 3)),
            (At(-4, 2), HouseId(HousePart.WallCabinet, white, 0)), (At(-3, 2), HouseId(HousePart.WallCabinet, white, 0)), (At(-1, 2), HouseId(HousePart.WallCabinet, white, 0)), (At(1, 2), HouseId(HousePart.WallCabinet, white, 0)), (At(2, 2), HouseId(HousePart.WallCabinet, white, 0)),
            // Geschirr
            (At(-3, 1), HouseId(HousePart.Crockery, 5)), (At(-1, 1), HouseId(HousePart.Crockery, 7)), (At(1, 1), HouseId(HousePart.Crockery, 0)), (At(-4, 1, 1), HouseId(HousePart.Crockery, 6, 3)),
            (At(-4, 1, 2), HouseId(HousePart.Crockery, 2, 3)), (At(-4, 1, 3), HouseId(HousePart.Crockery, 4, 3)), (At(2, 1), HouseId(HousePart.Crockery, 3)),
            (At(-2, 2), HouseId(HousePart.WallClock, 0, 0)),
            // Esstisch
            (At(0, 0, 4), Furniture.WoodTable), (At(1, 0, 4), Furniture.WoodTable), (At(0, 1, 4), HouseId(HousePart.Crockery, HouseIds.WarePlate)), (At(1, 1, 4), HouseId(HousePart.Crockery, HouseIds.WarePlate, 2)),
            // zweite Küche in Grün rechts daneben, Sorten der Fronten
            (At(5), Counter(HousePart.Base, green, 0)), (At(6), Counter(HousePart.Sink, 6, 0)), (At(7), Counter(HousePart.Drawers, 4, 0)),
        };
        await ClutterSet(s, things, "Küche");
        ushort[] fruit = [.. ItemRegistry.All.Where(d => d.Food is not null).Select(d => d.Id).Where(i => ItemRegistry.Get(i).Key is "apple" or "pear" or "orange" or "red_apple" or "cherry" or "peach" or "lemon" or "banana").Take(4)];
        if (fruit.Length == 0) fruit = [ItemIds.Bread];
        for (int i = 0; i < 4; i++) server.PutInContainerForTest(At(-4, 1, 1), i, new ItemStack(fruit[i % fruit.Length], 1));
        server.PutInContainerForTest(At(0, 1, 4), 0, new ItemStack(ItemIds.Bread, 1));
        server.PutInContainerForTest(At(1, 1, 4), 0, new ItemStack(ItemIds.CookedMeat, 1));
        await Seconds(1);
        await FurnishShot(s, Eye(1.8, 2.3, 5.6), Eye(-2, 0.9, 0.8), "kueche_1", 64, 1);
        await FurnishShot(s, Eye(0.2, 2.1, 3.2), Eye(-3.6, 0.9, 0.6), "kueche_ecke", 60);
        await FurnishShot(s, Eye(-1.4, 1.9, 2.0), Eye(-1.6, 0.8, 0.3), "kueche_spuele", 58);
        await FurnishShot(s, Eye(1.6, 1.9, 2.4), Eye(1.2, 1.4, 0.2), "kueche_schrank", 58);
        await FurnishShot(s, Eye(-2.5, 2, 2.5), Eye(-3.9, 1.1, 2), "kueche_geschirr", 52);
        await FurnishShot(s, Eye(1, 2.1, 6), Eye(1, 1, 4.4), "kueche_tisch", 46);
        await FurnishShot(s, Eye(6.5, 1.9, 2.6), Eye(6.5, 0.7, 0.4), "kueche_fronten", 58);
        s.Hud.Visible = true;
    }

    private async Task HouseBath(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 8, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        // Becken und Pumpe hinter der Nordwand, das Rohr unter dem Boden der ersten Reihe
        var pipes = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 0; x++) for (int z = -6; z <= -2; z++) { pipes.Add((At(x, -2, z), BlockIds.Stone)); pipes.Add((At(x, -1, z), BlockIds.Stone)); for (int up = 0; up < 9; up++) pipes.Add((At(x, up, z), BlockIds.Air)); }
        for (int x = -7; x <= 7; x++) pipes.Add((At(x, -1), BlockIds.WaterPipe));
        await ClutterSet(s, pipes, "Rohre");
        await ClutterSet(s, [(At(-7, -1, -4), BlockIds.Water), (At(-6, -1, -4), Facings.Make(BlockIds.Pump, 1)), (At(-6, 0, -4), BlockIds.AxleY), (At(-6, 1, -4), BlockIds.AxleY), (At(-6, 2, -4), PowerNet.Gear(3, 5)), (At(-6, 2, -5), BlockIds.AxleZ),
            (At(-6, 2, -6), Rotors.Make(RotorKind.WindSmall, 1, 2)), (At(-5, -1, -4), BlockIds.WaterPipe), (At(-5, -1, -3), BlockIds.WaterPipe), (At(-5, -1, -2), BlockIds.WaterPipe), (At(-5, -1, -1), BlockIds.WaterPipe)], "Pumpe");
        foreach (var (p, id) in ((BlockPos, ushort)[])[(At(-7, -1, -4), BlockIds.Water), (At(-6, -1, -4), Facings.Make(BlockIds.Pump, 1)), (At(-6, 2, -6), Rotors.Make(RotorKind.WindSmall, 1, 2))])
            if (s.Client.World.GetBlock(p) != id) GD.Print($"PROBE {p}: {BlockRegistry.Get(s.Client.World.GetBlock(p)).Key} statt {BlockRegistry.Get(id).Key}");
        var things = new List<(BlockPos, ushort)>();
        things.AddRange(HouseWhole(At(-6), HouseId(HousePart.Tub, 0, 0)));
        things.AddRange(HouseWhole(At(-3), HouseId(HousePart.Shower)));
        things.AddRange([(At(-1, 0), HouseId(HousePart.Basin)), (At(-1, 1), HouseId(HousePart.Mirror, 1)), (At(0), HouseId(HousePart.Basin)), (At(0, 1), HouseId(HousePart.Mirror, 0)), (At(1, 1), HouseId(HousePart.TowelRail, HomeIds.Pink)),
            (At(2), HouseId(HousePart.Toilet)), (At(4), HouseId(HousePart.Washer)), (At(4, 1), HouseId(HousePart.Mirror, 2)), (At(5, 1), HouseId(HousePart.TowelRail, (int)Dye.Blue)),
            (At(5), HouseId(HousePart.Basin, 1)), (At(6), HouseId(HousePart.Toilet, 2))]);
        await ClutterSet(s, things, "Bad");
        await HousePower(s, [At(4, -2)]); // die Waschmaschine steht über dem Rohr: Strom kommt von der Seite
        await HousePower(s, [At(3)]);
        await HouseWaits(() => server.WaterAt(At(-6)) is { Supply: > 0 }, "Bad: kein Wasser im Rohr", 20);
        await Seconds(2);
        server.ClearInventoryForTest("Probe");
        await RuinsStand(s, Eye(-2.5, 0.01, 2.5));
        foreach (int x in (int[])[-6, -3, -1]) { s.Client.UseBlock(At(x)); await Seconds(0.4); }
        server.PutInContainerForTest(At(4), 0, new ItemStack(ItemIds.LinenOf(Dye.Red), 6));
        await HouseWaits(() => HouseIds.Runs(s.Client.World.GetBlock(At(-6))) && HouseIds.Runs(s.Client.World.GetBlock(At(-3, 1))) && HouseIds.Runs(s.Client.World.GetBlock(At(-1))), "Bad: Wanne, Dusche oder Becken läuft nicht");
        await HouseWaits(() => HouseIds.Runs(s.Client.World.GetBlock(At(4))), "Waschmaschine läuft nicht");
        await FurnishShot(s, Eye(-4.2, 2.4, 3.8), Eye(-4.4, 0.8, 0.2), "bad_laeuft", 60, 1);
        await FurnishShot(s, Eye(-2.5, 1.7, 2.8), Eye(-2.5, 1, 0.4), "bad_dusche", 56);
        if (s.House.Drops < 60) Fail($"Dusche: nur {s.House.Drops} Tropfen");
        await FurnishShot(s, Eye(0.2, 1.9, 2.6), Eye(0, 1, 0.2), "bad_becken", 58);
        await FurnishShot(s, Eye(2.5, 1.7, 2.4), Eye(2.5, 0.6, 0.4), "bad_toilette", 52);
        await FurnishShot(s, Eye(5.4, 2, 3.2), Eye(5.4, 0.9, 0.3), "bad_waschmaschine", 60);
        await HouseWaits(() => HouseIds.TubLevel(s.Client.World.GetBlock(At(-6))) == HouseIds.TubFull && !HouseIds.Runs(s.Client.World.GetBlock(At(-6))), "Wanne wird nicht voll", 45);
        await FurnishShot(s, Eye(-5, 2.6, 2.8), Eye(-5, 0.4, 0.4), "bad_wanne_voll", 52);
        s.Client.UseBlock(At(-5));
        await HouseWaits(() => s.Client.OwnSeat?.At == At(-5), "nicht in der Wanne");
        while (s.Player.View != Player.CameraView.Outside) s.Player.CycleView();
        await Seconds(1);
        await FurnishShot(s, Eye(-4.2, 2.2, 3), Eye(-4.9, 0.7, 0.4), "bad_sitzen", 56);
        await FurnishShot(s, Eye(-7.6, 1.9, 2.4), Eye(-5.2, 0.6, 0.4), "bad_sitzen_2", 56);
        while (s.Player.View != Player.CameraView.First) s.Player.CycleView();
        await FurnishShot(s, Eye(-0.4, 2.6, 6.4), Eye(-0.6, 0.9, 0), "bad_ganz", 72);
        s.Hud.Visible = true;
    }

    private async Task HouseLiving(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 7, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var house = new List<(BlockPos, ushort)>();
        for (int up = 0; up < 4; up++) for (int z = 0; z <= 6; z++) { house.Add((At(-7, up, z), BlockIds.BirchPlanks)); house.Add((At(7, up, z), BlockIds.BirchPlanks)); }
        for (int x = -7; x <= 7; x++) for (int z = -1; z <= 6; z++) house.Add((At(x, 4, z), BlockIds.PinePlanks));
        await ClutterSet(s, house, "Wände");
        int blue = (int)Dye.Blue;
        var things = new List<(BlockPos, ushort)>
        {
            // Ecksofa: an der Westwand entlang, dann mit dem Rücken nach Süden
            (At(-6, 0, 1), HouseId(HousePart.Sofa, blue, 3)), (At(-6, 0, 2), HouseId(HousePart.Sofa, blue, 3)), (At(-6, 0, 3), HouseId(HousePart.Sofa, blue, 3)), (At(-6, 0, 4), HouseId(HousePart.Sofa, blue, 2)), (At(-5, 0, 4), HouseId(HousePart.Sofa, blue, 2)), (At(-4, 0, 4), HouseId(HousePart.Sofa, blue, 2)),
            (At(3, 0, 4), HouseId(HousePart.Sofa, HouseIds.LeatherSofa, 2)), (At(4, 0, 4), HouseId(HousePart.Sofa, HouseIds.LeatherSofa, 2)),
            (At(0), HouseId(HousePart.Fireplace, 0, 0)), (At(-2), HouseId(HousePart.Dresser, 5)), (At(-3), HouseId(HousePart.Nightstand, 5)), (At(2), HouseId(HousePart.Dresser, 0)), (At(3), HouseId(HousePart.Nightstand, 10)),
            (At(-2, 1), HouseId(HousePart.Radio)), (At(2, 1), HouseId(HousePart.Radio, 1)), (At(-3, 1), HouseId(HousePart.TableLamp, 0)), (At(3, 1), HouseId(HousePart.TableLamp, 5)),
            (At(-2, 2), HouseId(HousePart.WallClock, 2)), (At(2, 2), HouseId(HousePart.WallClock, 1)), (At(4, 1), HouseId(HousePart.CoatRack, 5)), (At(5, 1), HouseId(HousePart.CoatRack, 0)),
            (At(-1, 3, 2), HouseId(HousePart.CeilingFan)), (At(3, 3, 2), HouseId(HousePart.CeilingFan, 1)), (At(6, 0, 1), HouseId(HousePart.StandFan, 0, 1)),
        };
        things.AddRange(HouseWhole(At(-5), HouseId(HousePart.TallClock, 3)));
        things.AddRange(HouseWhole(At(-4), HouseId(HousePart.ArcLamp)));
        await ClutterSet(s, things, "Wohnzimmer");
        var chimney = Enumerable.Range(1, 5).Select(up => (At(0, up), Shapes.Of(Shapes.Chimney(Shapes.ChimneyMaterials[0]), BlockIds.BrickWall))).ToList();
        await ClutterSet(s, chimney, "Schornstein");
        await HousePower(s, [At(-2, 1, -1), At(2, 1, -1), At(-3, 1, -1), At(3, 1, -1), At(-1, 4, 2), At(3, 4, 2), At(7, 0, 1), At(-4, 0, -1)]);
        ushort[] clothes = [.. ItemRegistry.All.Select(d => d.Id).Where(Wardrobe.Carries).Where((_, i) => i % 5 == 0).Take(3)];
        for (int i = 0; i < clothes.Length; i++) server.PutInContainerForTest(At(4, 1), i, new ItemStack(clothes[i], 1));
        server.PutInContainerForTest(At(4, 1), 3, new ItemStack(ItemIds.BagItemsFrom, 1));
        server.PutInContainerForTest(At(0), ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 16));
        await Seconds(0.5);
        server.LightForTest(At(0));
        server.SetTimeOfDayForTest(15.6);
        await HouseWaits(() => HouseIds.Of(s.Client.World.GetBlock(At(0))).Phase == 1, "Kamin brennt nicht");
        await HouseWaits(() => s.Client.World.GetBlock(At(-1, 3, 2)) == HouseId(HousePart.CeilingFan, phase: HouseIds.On) && HouseIds.Of(s.Client.World.GetBlock(At(-2, 1))).Phase == HouseIds.On, "Ventilator oder Radio ohne Strom");
        await Seconds(3);
        if (s.House.AngleAt(At(-1, 3, 2)) is not { } first) Fail("Ventilator fehlt dem Zeichner");
        else { await Seconds(0.13); if (Math.Abs(s.House.AngleAt(At(-1, 3, 2))!.Value - first) < 1) Fail("Ventilator dreht sich nicht"); }
        await RuinsStand(s, Eye(-1.5, 0.01, 3));
        if (GameSettings.MusicVolume > 0) await HouseWaits(() => s.Radio.Sounding, "Radio bleibt stumm", 8);
        await RuinsStand(s, Eye(0.5, 0.01, 9.5));
        await FurnishShot(s, Eye(1.5, 2.4, 6.6), Eye(-2.2, 1, 0.4), "wohnen_1", 70, 1);
        await FurnishShot(s, Eye(-0.6, 2.4, 6.4), Eye(3.4, 1, 0.4), "wohnen_2", 70);
        await FurnishShot(s, Eye(-2.6, 2.3, 1.2), Eye(-5.6, 0.4, 3.6), "wohnen_ecksofa", 64);
        await FurnishShot(s, Eye(3.8, 1.7, 1.6), Eye(4, 0.4, 4.4), "wohnen_ledersofa", 56);
        await FurnishShot(s, Eye(0.7, 1.4, 2.7), Eye(0.5, 0.7, 0.4), "wohnen_kamin", 54);
        await FurnishShot(s, Eye(-4, 1.8, 2.2), Eye(-4.4, 1.1, 0.2), "wohnen_standuhr", 60);
        await FurnishShot(s, Eye(-2.2, 1.9, 2), Eye(-2.2, 1.3, 0.2), "wohnen_kommode", 60);
        await FurnishShot(s, Eye(2.7, 1.9, 2), Eye(2.7, 1.3, 0.2), "wohnen_kommode_2", 60);
        await FurnishShot(s, Eye(4.9, 1.7, 2), Eye(4.9, 1.5, 0.2), "wohnen_garderobe", 58);
        await FurnishShot(s, Eye(1, 1.4, 4.4), Eye(0.6, 3.6, 2.4), "wohnen_deckenventilator", 64);
        await FurnishShot(s, Eye(4.4, 1.4, 2), Eye(6.4, 0.6, 1.5), "wohnen_standventilator", 50);
        s.Hud.Visible = true;
    }

    private async Task HouseLamps(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 144, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 10) from z in Enumerable.Range(-1, 3) select (At(x, 4, z), BlockIds.PinePlanks)], "Decke");
        var on = new List<(BlockPos At, ushort Id)>();
        for (int x = -8; x <= -6; x++) on.Add((At(x, 3), HouseId(HousePart.Tube, 0, 0)));
        on.Add((At(-8, 1), HouseId(HousePart.Tube, 0, 0, mount: 1)));
        on.Add((At(-7, 1), HouseId(HousePart.Tube, 0, 0, mount: 1)));
        on.Add((At(-4, 3), HouseId(HousePart.Spot, 0, 0)));
        on.Add((At(-3, 3), HouseId(HousePart.Spot, 1, 0)));
        on.Add((At(-4, 1), HouseId(HousePart.Spot, 1, 0, mount: 1)));
        on.Add((At(-3, 0), HouseId(HousePart.Spot, 0, 0, mount: 2)));
        on.Add((At(-1, 2), HouseId(HousePart.WallLight, 0, 0)));
        on.Add((At(0, 2), HouseId(HousePart.WallLight, 1, 0)));
        for (int x = 1; x <= 4; x++) on.Add((At(x, 3), HouseId(HousePart.Fairy, x < 3 ? 0 : 1, 0, mount: 1)));
        on.AddRange(HouseWhole(At(5), HouseId(HousePart.ArcLamp)).Select(p => (p.Item1, p.Item2)));
        for (int i = 0; i < 6; i++) on.Add((At(-8 + i, 0, 3), HouseId(HousePart.TableLamp, i)));
        foreach (int z in (int[])[3, 5, 7]) on.Add((At(1, 0, z), HouseId(HousePart.PathLight)));
        on.AddRange(HouseWhole(At(4, 0, 4), HouseId(HousePart.LampPost, 0)).Select(p => (p.Item1, p.Item2)));
        on.AddRange(HouseWhole(At(7, 0, 4), HouseId(HousePart.LampPost, 1)).Select(p => (p.Item1, p.Item2)));
        await ClutterSet(s, [.. on], "Lampen");
        await FurnishShot(s, Eye(-3.4, 2.6, 7), Eye(-3.4, 1.6, 0), "lampen_aus_links", 68, 1);
        await FurnishShot(s, Eye(4.6, 2.6, 9), Eye(4.6, 1.6, 0), "lampen_aus_rechts", 68);
        await HousePower(s, [At(-7, 4), At(-9, 1), At(-4, 4), At(-3, 4), At(-4, 1, -1), At(-3, -1), At(-1, 2, -1), At(0, 2, -1), At(0, 3), At(5, -1), .. Enumerable.Range(0, 6).Select(i => At(-8 + i, -1, 3)),
            .. ((int[])[3, 5, 7]).Select(z => At(1, -1, z)), At(4, -1, 4), At(7, -1, 4)]);
        await HouseWaits(() => on.Where(l => HouseIds.IsPowered(l.Id)).All(l => HouseIds.Of(s.Client.World.GetBlock(l.At)).Phase == HouseIds.On), "nicht alle Lampen leuchten: "
            + string.Join(", ", on.Where(l => HouseIds.IsPowered(l.Id) && HouseIds.Of(s.Client.World.GetBlock(l.At)).Phase != HouseIds.On).Select(l => BlockRegistry.Get(l.Id).Key)));
        await FurnishShot(s, Eye(-6.4, 2.2, 3.6), Eye(-6.6, 2, 0), "lampen_roehren", 60);
        await FurnishShot(s, Eye(-3, 1.8, 3), Eye(-3, 1.8, 0), "lampen_strahler", 62);
        await FurnishShot(s, Eye(1.4, 2.4, 3.2), Eye(1.4, 2.4, 0), "lampen_wand", 60);
        await FurnishShot(s, Eye(-5.5, 1.6, 6), Eye(-5.5, 0.4, 3.5), "lampen_tisch", 56);
        server.SetTimeOfDayForTest(23.5);
        await Seconds(2);
        await FurnishShot(s, Eye(-3.4, 2.6, 7), Eye(-3.4, 1.6, 0), "lampen_nacht_links", 68, 1);
        await FurnishShot(s, Eye(4.6, 2.6, 10), Eye(4.6, 1.6, 0), "lampen_nacht_rechts", 68);
        await FurnishShot(s, Eye(5.4, 2.2, 7.4), Eye(5.4, 1.7, 4), "lampen_mast", 66);
        await FurnishShot(s, Eye(2.4, 1.2, 5.6), Eye(1.4, 0.4, 3.6), "lampen_weg", 54);
        // von Hand aus: der Mast und eine Reihe Röhren
        await RuinsStand(s, Eye(-5, 0.01, 2));
        s.Client.UseBlock(At(-7, 3));
        await HouseWaits(() => Enumerable.Range(-8, 3).All(x => HouseIds.Of(s.Client.World.GetBlock(At(x, 3))).Phase == HouseIds.Off), "Röhren gehen nicht aus");
        server.SetTimeOfDayForTest(11);
        s.Hud.Visible = true;
    }

    private async Task HouseSorts(GameSession s)
    {
        var (cx, y, cz) = await FurnishRoom(s, 176, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        async Task Row(string name, IEnumerable<(BlockPos, ushort)> what)
        {
            var put = what.ToList();
            await ClutterSet(s, put, name);
            foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 3.6, 2.7, 6.6), Eye(0.5 + side * 3.6, 1.1, 1), $"sorten_{name}_{(side < 0 ? "links" : "rechts")}", 60);
            await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        }
        await Row("kueche", [.. Enumerable.Range(0, 8).Select(f => (At(f * 2 - 7), HouseId(HousePart.Base, f))), .. Enumerable.Range(0, 8).Select(f => (At(f * 2 - 7, 2), HouseId(HousePart.WallCabinet, f))),
            .. Enumerable.Range(0, 8).Select(f => (At(f * 2 - 7, 0, 3), HouseId(HousePart.Crockery, f)))]);
        await Row("sofas", Enumerable.Range(0, 12).Select(c => (At(c % 6 * 3 - 8, 0, c / 6 * 3), HouseId(HousePart.Sofa, c))));
        await Row("holz", [.. Enumerable.Range(0, HomeIds.Woods).Select(w => (At(w - 6), HouseId(HousePart.Dresser, w))), .. Enumerable.Range(0, HomeIds.Woods).Select(w => (At(w - 6, 2), HouseId(HousePart.CoatRack, w))),
            .. Enumerable.Range(0, HomeIds.Woods).Select(w => (At(w - 6, 0, 3), HouseId(HousePart.Nightstand, w)))]);
        await Row("uhren", [.. Enumerable.Range(0, 6).SelectMany(c => HouseWhole(At(c * 2 - 8), HouseId(HousePart.TallClock, c))), .. Enumerable.Range(0, 3).Select(c => (At(4 + c * 2, 1), HouseId(HousePart.WallClock, c))),
            .. Enumerable.Range(0, 3).Select(c => (At(4 + c * 2, 0, 2), HouseId(HousePart.Fireplace, c)))]);
        await Row("tuecher", [.. Enumerable.Range(0, HomeIds.Cloths).Select(c => (At(c - 5, 2), HouseId(HousePart.TowelRail, c))), .. Enumerable.Range(0, 3).Select(c => (At(c * 2 - 7), HouseId(HousePart.Basin, c))), .. Enumerable.Range(0, 3).Select(c => (At(c * 2 - 1), HouseId(HousePart.Toilet, c))),
            .. Enumerable.Range(0, 3).SelectMany(c => HouseWhole(At(c * 3 - 6, 0, 3), HouseId(HousePart.Tub, c)))]);
        // dasselbe Stück in allen vier Richtungen, von oben
        var turned = new List<(BlockPos, ushort)>();
        HousePart[] parts = [HousePart.Base, HousePart.Toilet, HousePart.Sofa, HousePart.Washer, HousePart.Radio, HousePart.StandFan, HousePart.TallClock];
        for (int p = 0; p < parts.Length; p++) for (int f = 0; f < 4; f++) turned.AddRange(HouseWhole(At(p * 2 - 6, 0, f * 2), HouseId(parts[p], 0, f)));
        await ClutterSet(s, turned, "gedreht");
        await FurnishShot(s, Eye(0.5, 6.5, 9.5), Eye(0.5, 0, 3), "sorten_gedreht", 70);
        s.Hud.Visible = true;
    }

    private async Task HouseItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 208, 6);
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => HouseIds.Is(i) || HouseIds.IsItem(i)).ToList();
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [HouseIds.RawCeramic, HouseIds.Ceramic, .. HouseIds.Kinds.Select(k => k.First), HouseId(HousePart.Crockery, HouseIds.WareBowl), HouseId(HousePart.Mirror, 2), HouseId(HousePart.LampPost, 1)];
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 4 + i % 8 * 1.2, g + 1.4, cz + i / 8 * 1.3), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx, g + 4, cz + 7), new Vec3d(cx, g + 1, cz + 2), "am_boden", 60);
    }
}
