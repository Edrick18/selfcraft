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
/// Paket Garden: <c>GardenYard</c> baut ein Haus mit Dachrinne, Regentonne, Pergola, Hecken, Brunnen, Sitzplatz, Grill und Briefkasten und bedient alles mit echten Klicks,
/// <c>GardenConcrete</c> Beton, Schalung, Treppen und eine Straße mit Markierungen, <c>GardenDoors</c> Glastüren, Schiebetüren und Jalousien, <c>GardenSorts</c> alle Sorten in allen
/// Richtungen, <c>GardenItems</c> die Symbole und die Stücke in der Hand.
/// </summary>
public partial class Probe
{
    private static ushort GardenTrellis(int finish, int facing, int growth) => (ushort)(GardenIds.Trellis + finish * GardenIds.Growths * 4 + growth * 4 + facing);

    private static ushort GardenPost(int finish, int growth) => (ushort)(GardenIds.PergolaPost + finish * GardenIds.Growths + growth);

    private static ushort GardenBeam(int finish, bool alongZ, int growth) => (ushort)(GardenIds.PergolaBeam + (finish * 2 + (alongZ ? 1 : 0)) * GardenIds.Growths + growth);

    private static ushort GardenShape(ushort material, bool stair, int state = 0) =>
        stair ? Shapes.Stair(Array.FindIndex(Shapes.Materials, m => m.Block == material), state & 3, state >= 4) : Shapes.Slab(Array.FindIndex(Shapes.Materials, m => m.Block == material), state);

    /// <summary>Ein echter Rechtsklick mit diesem Stapel in der Hand.</summary>
    private async Task GardenUse(GameSession s, BlockPos at, ItemStack held, Func<bool> then, string what, bool sneak = false)
    {
        s.Server!.ClearInventoryForTest("Probe");
        s.Server.SetSlotForTest("Probe", 0, held);
        await Until(() => s.Client.Inventory[0].Id == held.Id, 3, "in der Hand");
        s.Client.SelectSlot(0);
        await Seconds(0.15);
        s.Client.UseBlock(at, sneak);
        await Until(then, 4, what);
    }

    private async Task GardenYard(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 15);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        s.Hud.Visible = false;

        // Haus: weiße Betonwand, Ziegeldach nach Süden, große Schiebetür, links ein Fenster mit Jalousie
        var house = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= 7; x++)
        for (int z = -8; z <= 9; z++) house.Add((At(x, -1, z), BlockIds.Grass));
        ushort wall = (ushort)(GardenIds.Smooth + 1 + (int)Dye.White);
        for (int up = 0; up < 3; up++)
        for (int x = -6; x <= 3; x++)
        for (int z = -7; z <= -3; z++)
        {
            if (z is > -7 and < -3 && x is > -6 and < 3) { if (up == 0) house.Add((At(x, -1, z), BlockIds.PinePlanks)); continue; }
            bool window = z == -3 && x is -5 or -4 && z == -3 && up < 2;
            house.Add((At(x, up, z), z == -3 && x is 0 or 1 && z == -3 && up < 2 ? BlockIds.Air : window ? Glazing.Block : up == 0 ? (ushort)(GardenIds.Boarded) : wall));
        }
        for (int x = -7; x <= 4; x++)
        {
            for (int i = 0; i < 3; i++) { house.Add((At(x, 3 + i, -3 - i), Roofs.Slope(RoofKind.Tile, 0))); if (i < 2) house.Add((At(x, 3 + i, -7 + i), Roofs.Slope(RoofKind.Tile, 2))); }
            house.RemoveAt(house.Count - 1);
            house.Add((At(x, 5, -5), Roofs.Ridge(RoofKind.Tile)));
        }
        for (int i = 0; i < 2; i++) for (int k = 0; k <= i; k++) for (int z = -4 - k; z >= -6 + k; z--) { house.Add((At(-6, 3 + k, z), wall)); house.Add((At(3, 3 + k, z), wall)); }
        await ClutterSet(s, [.. house.GroupBy(h => h.Item1).Select(h => h.Last())], "Haus");
        await RuinsStand(s, Eye(0.5, 0.01, 6.5));

        var things = new List<(BlockPos, ushort)>();
        void Put(int x, int up, int z, int id) => things.Add((At(x, up, z), (ushort)id));
        // Rinne an der Traufe, Fallrohr, Tonne
        for (int x = -7; x <= 4; x++) Put(x, 2, -2, GardenIds.Gutter);
        for (int up = 1; up >= 1; up--) Put(4, up, -2, GardenIds.Downpipe);
        Put(4, 0, -2, GardenIds.RainBarrel);
        // Schiebetüren und Jalousien
        for (int half = 0; half < 2; half++)
        {
            Put(0, half, -3, Doors.Make(GardenIds.GlassSlider, 0, false, half == 1));
            Put(1, half, -3, Doors.Make((ushort)(GardenIds.GlassSlider + 16), 0, false, half == 1));
            Put(-5, half, -2, GardenIds.BlindId(3, 0, BlindState.Half));
            Put(-4, half, -2, GardenIds.BlindId(3, 0, BlindState.Half));
        }
        // Rankgitter an der Wand
        for (int up = 0; up < 2; up++) Put(-2, up, -2, GardenTrellis(1, 0, GardenIds.Growth(1, 3)));
        Put(-6, 0, -2, GardenTrellis(1, 0, GardenIds.Growth(3, 3)));
        Put(-6, 1, -2, GardenTrellis(1, 0, GardenIds.Growth(3, 2)));
        // Pergola rechts vorn über einer Terrasse
        for (int x = 3; x <= 7; x++) for (int z = 1; z <= 5; z++) Put(x, -1, z, x == 3 || x == 7 || z == 1 || z == 5 ? BlockIds.Grass : GardenIds.Boarded);
        foreach (int x in (int[])[3, 7]) foreach (int z in (int[])[1, 5]) for (int up = 0; up < 3; up++) Put(x, up, z, GardenPost(0, z == 1 ? GardenIds.Growth(x == 3 ? 2 : 4, 3) : up == 0 ? 0 : 0));
        foreach (int z in (int[])[1, 3, 5]) for (int x = 3; x <= 7; x++) if (x is not (3 or 7) || z != 3) Put(x, 3, z, GardenBeam(0, false, z == 5 ? 0 : GardenIds.Growth(x < 5 ? 2 : 4, z == 1 ? 3 : 2)));
        foreach (int x in (int[])[3, 7]) for (int z = 2; z <= 4; z++) Put(x, 3, z, GardenBeam(0, true, z < 4 ? GardenIds.Growth(x == 3 ? 2 : 4, z == 2 ? 3 : 1) : 0));
        Put(4, 0, 3, GardenIds.Table); Put(5, 0, 3, GardenIds.Table);
        Put(4, 0, 2, GardenIds.Bench); Put(5, 0, 2, GardenIds.Bench); // Lehne im Norden
        Put(4, 0, 4, GardenIds.Chair + 2); Put(5, 0, 4, GardenIds.Chair + 2);
        // Grillplatz mit Schirm, Brunnen
        int red = 1 + (int)Dye.Red;
        Put(0, 0, 2, GardenIds.Grill);
        Put(-2, 0, 2, GardenIds.Parasol + red * 4 + 2); Put(-2, 1, 2, GardenIds.Parasol + red * 4 + 3);
        Put(-3, 0, 2, GardenIds.Chair + 4 + 3);
        Put(-6, 0, 2, GardenIds.Well); Put(-6, 1, 2, GardenIds.WellTop);
        // Hecke mit Bogen am Südrand, Briefkasten daneben
        for (int x = -7; x <= 2; x++)
        {
            if (x == -1) { Put(x, 1, 7, GardenIds.HedgeId(0, HedgeForm.Arch)); continue; }
            Put(x, 0, 7, GardenIds.HedgeId(0, x > 0 ? HedgeForm.LowTrimmed : HedgeForm.Trimmed));
            if (x <= 0) Put(x, 1, 7, GardenIds.HedgeId(0, x < -5 ? HedgeForm.Wild : HedgeForm.Trimmed));
        }
        for (int z = 3; z < 7; z++) Put(-7, 0, z, GardenIds.HedgeId(5, HedgeForm.LowWild));
        Put(1, 0, 8, GardenIds.Mailbox);
        for (int z = -2; z <= 9; z++) if (z != 2) Put(-1, -1, z, GardenIds.Asphalt);
        await ClutterSet(s, [.. things.GroupBy(h => h.Item1).Select(h => h.Last())], "Garten");
        await FurnishShot(s, Eye(0.5, 3.4, 13), Eye(0, 1.4, 0), "garten_1", 70, 1);
        await FurnishShot(s, Eye(8.5, 3.2, 7.5), Eye(0.5, 1, 0), "garten_2", 66);
        await FurnishShot(s, Eye(-8, 3, 6), Eye(1, 0.8, 0), "garten_3", 66);
        await FurnishShot(s, Eye(4.9, 2.2, 1.2), Eye(3.6, 1.2, -2.2), "regentonne", 60);
        await FurnishShot(s, Eye(3, 4.2, 0.6), Eye(1.5, 2.8, -2), "rinne_nah", 56);
        await FurnishShot(s, Eye(-4.8, 1.8, 4.4), Eye(-5.5, 0.9, 2.5), "brunnen", 60);
        await FurnishShot(s, Eye(-5, 2.6, 3.4), Eye(-5.6, 0.7, 2.5), "brunnen_innen", 60);
        await FurnishShot(s, Eye(-2.8, 1.6, 0.6), Eye(-3, 1.1, -2), "rankgitter", 62);
        await FurnishShot(s, Eye(5, 2, 8), Eye(5.4, 1.6, 2), "pergola", 66);
        await FurnishShot(s, Eye(5, 1.6, 6.6), Eye(5, 0.6, 3), "sitzgruppe", 60);
        await FurnishShot(s, Eye(-0.5, 1.7, 10.5), Eye(-0.6, 1.1, 7.5), "heckenbogen", 60);
        await FurnishShot(s, Eye(2.6, 1.5, 10), Eye(1.5, 0.7, 8.5), "briefkasten", 52);

        // Wasser: Der Brunnen gibt einen Eimer her, die Tonne füllt sich bei Regen
        server.PutInContainerForTest(At(-6, 0, 2), 0, new ItemStack(ItemIds.WaterLiquid, 40));
        await RuinsStand(s, Eye(-4.5, 0.01, 3.5));
        await GardenUse(s, At(-6, 1, 2), new ItemStack(ItemIds.Bucket, 1), () => s.Client.Inventory[0].Id == ItemIds.BucketWater, "Eimer am Brunnen gefüllt");
        s.Client.SendChat("/wetter regen");
        await RuinsStand(s, Eye(2.5, 0.01, 0.5));
        server.PutInContainerForTest(At(4, 0, -2), 0, new ItemStack(ItemIds.WaterLiquid, 5));
        int before = server.ContainerSlotsForTest(At(4, 0, -2))[0].Count;
        s.Client.SendChat("/zeit 12");
        await Until(() => server.ContainerSlotsForTest(At(4, 0, -2))[0].Count > before, 90, "Regen läuft vom Dach in die Tonne");
        Note($"Regentonne: {before} l, dann {server.ContainerSlotsForTest(At(4, 0, -2))[0].Count} l, {GardenRules.RoofArea(s.Client.World, At(4, 0, -2))} Blöcke Dach");
        server.PutInContainerForTest(At(4, 0, -2), 0, new ItemStack(ItemIds.WaterLiquid, 80));
        await Seconds(1);
        await FurnishShot(s, Eye(4.6, 1.9, -0.6), Eye(4.5, 0.7, -1.6), "tonne_im_regen", 60);
        s.Client.SendChat("/wetter klar");
        await Seconds(1);

        // Grill: füllen, auflegen, anzünden
        await RuinsStand(s, Eye(0.5, 0.01, 4));
        var grill = At(0, 0, 2);
        await GardenUse(s, grill, new ItemStack(ItemIds.Charcoal, 4), () => s.Client.Inventory[0].Count == 3, "Holzkohle liegt");
        ushort[] food = [.. ItemRegistry.All.Select(d => d.Id).Where(GardenRules.Grills).Take(4)];
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            await GardenUse(s, grill, new ItemStack(food[i % food.Length], 1), () => server.ContainerSlotsForTest(grill)[k].Id != 0, $"Stück {i + 1} liegt auf");
        }
        await FurnishShot(s, Eye(1.6, 1.7, 3.4), Eye(0.5, 0.6, 2.5), "grill_kalt", 50);
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        server.LightGrillForTest(grill);
        await Until(() => GardenIds.IsGrillLit(Block(grill)), 5, "der Grill brennt");
        await FurnishShot(s, Eye(1.6, 1.7, 3.4), Eye(0.5, 0.6, 2.5), "grill_an", 50, 1.5);
        await Until(() => server.ContainerSlotsForTest(grill).Take(4).All(x => !x.IsEmpty && !GardenRules.Grills(x.Id)), 90, "alles gar");
        await FurnishShot(s, Eye(0.9, 1.6, 3.2), Eye(0.5, 0.75, 2.5), "grill_gar", 46);

        // Bedienen: Schirm zu, Schiebetür auf, Jalousie hoch, Hecke schneiden, Durchgang
        await RuinsStand(s, Eye(-0.5, 0.01, 0.5));
        await GardenUse(s, At(-2, 0, 2), new ItemStack(ItemIds.Stick, 1), () => !GardenIds.IsParasolOpen(Block(At(-2, 1, 2))), "der Schirm klappt zu");
        await GardenUse(s, At(0, 0, -3), new ItemStack(ItemIds.Stick, 1), () => Doors.IsOpen(Block(At(0, 1, -3))) && Doors.IsOpen(Block(At(1, 0, -3))), "beide Schiebetüren gehen auseinander");
        await GardenUse(s, At(-4, 1, -2), new ItemStack(ItemIds.Stick, 1), () => GardenIds.BlindStateOf(Block(At(-5, 1, -2))) == BlindState.Up, "alle Jalousien gehen hoch");
        await RuinsStand(s, Eye(-4.5, 0.01, 9.2));
        ushort shears = ItemRegistry.All.First(d => ToolItems.IsShears(d.Id)).Id;
        await GardenUse(s, At(-6, 1, 7), new ItemStack(shears, 1), () => GardenIds.FormOf(Block(At(-7, 1, 7))) == HedgeForm.Trimmed, "die Hecke ist geschnitten");
        await GardenUse(s, At(-4, 0, 7), new ItemStack(shears, 1), () => Block(At(-4, 0, 7)) == BlockIds.Air && GardenIds.FormOf(Block(At(-4, 1, 7))) == HedgeForm.Arch, "ein Durchgang", sneak: true);
        server.ClearInventoryForTest("Probe");
        await FurnishShot(s, Eye(0.5, 2.4, 3.8), Eye(-0.6, 1.2, -2.5), "bedient_haus", 72);
        await FurnishShot(s, Eye(-4, 2, 12), Eye(-3, 0.9, 7), "bedient_hecke", 62);

        // Briefkasten selbst aufstellen: Der Name steht auf dem Schild; mit Post steht das Fähnchen
        await RuinsStand(s, Eye(3.5, 0.01, 10.5));
        server.SetSlotForTest("Probe", 0, new ItemStack(GardenIds.Mailbox + 24, 1));
        await Until(() => s.Client.Inventory[0].Id == GardenIds.Mailbox + 24, 3, "Briefkasten in der Hand");
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.RequestPlace(At(3, 0, 8), 2);
        await Until(() => GardenIds.IsMailbox(Block(At(3, 0, 8))), 4, "der Briefkasten steht");
        await Seconds(0.5);
        float front = 0.5f, facing = GardenIds.Facing(Block(At(3, 0, 8)));
        var (fx, fz) = facing switch { 0 => (0f, front), 1 => (-front, 0f), 2 => (0f, -front), _ => (front, 0f) };
        await FurnishShot(s, Eye(3.5 + fx * 2.2, 0.85, 8.5 + fz * 2.2), Eye(3.5, 0.62, 8.5), "briefkasten_name", 50);
        server.PutInContainerForTest(At(3, 0, 8), 0, new ItemStack(ItemIds.Stick, 3));
        await Until(() => GardenIds.HasMail(Block(At(3, 0, 8))), 6, "das Fähnchen steht");
        await FurnishShot(s, Eye(3.5 + fx * 2.4 + fz * 1.4, 1.1, 8.5 + fz * 2.4 - fx * 1.4), Eye(3.5, 0.62, 8.5), "briefkasten_post", 50);
        // Aus der Höhe: Haus, Weg und Garten von oben
        await FurnishShot(s, Eye(0.5, 26, 20), Eye(0.5, 0, 0), "von_oben", 50, 1);
        s.Hud.Visible = true;
    }

    private async Task GardenConcrete(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 80, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        s.Hud.Visible = false;
        var walls = new List<(BlockPos, ushort)>();
        for (int h = 0; h < GardenIds.Hues; h++)
        for (int up = 0; up < 2; up++)
        {
            walls.Add((At(h - 5, up), (ushort)(GardenIds.Smooth + h)));
            walls.Add((At(h - 5, up + 2), (ushort)(GardenIds.Boarded + h)));
        }
        await ClutterSet(s, walls, "Betonwände");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 2.8, 2.2, 5.4), Eye(0.5 + side * 2.8, 2, 1), $"beton_{(side < 0 ? "links" : "rechts")}", 60, 1);
        await FurnishShot(s, Eye(-3.4, 2.4, 2.6), Eye(-4, 2, 1), "beton_nah", 50);

        // Treppen und Halbblöcke, eine Rampe hinauf
        var steps = new List<(BlockPos, ushort)>();
        for (int k = 0; k < 4; k++)
        {
            ushort m = (ushort)(k switch { 0 => GardenIds.Smooth, 1 => GardenIds.Boarded, 2 => GardenIds.Smooth + 1 + (int)Dye.Red, _ => GardenIds.Asphalt });
            for (int i = 0; i < 3; i++)
            {
                steps.Add((At(k * 3 - 5, i, 5 - i), GardenShape(m, true)));
                for (int up = 0; up < i; up++) steps.Add((At(k * 3 - 5, up, 5 - i), m));
                steps.Add((At(k * 3 - 4, i / 2, 5 - i), i % 2 == 0 ? GardenShape(m, false) : m));
            }
        }
        await ClutterSet(s, [.. walls.Select(w => (w.Item1, BlockIds.Air))], "abräumen");
        await ClutterSet(s, steps, "Treppen");
        await FurnishShot(s, Eye(4, 3.4, 9.6), Eye(0, 0.9, 4), "treppen", 60);
        await ClutterSet(s, [.. steps.Select(w => (w.Item1, BlockIds.Air))], "abräumen");

        // Gießen mit echten Klicks
        var forms = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++) forms.Add((At(x, 0, 1), GardenIds.Formwork));
        for (int x = -4; x <= 4; x += 2) forms.Add((At(x, 0, 3), (ushort)(GardenIds.Fresh + (x + 4) / 2)));
        await ClutterSet(s, forms, "Schalung");
        await RuinsStand(s, Eye(0.5, 0.01, 4.5));
        int blue = 1 + (int)Dye.Blue;
        foreach (int x in (int[])[-1, 0, 1, 2]) await GardenUse(s, At(x, 0, 1), new ItemStack((ushort)(GardenIds.Fresh + (x == 2 ? blue : 0)), 2), () => GardenIds.IsPoured(Block(At(x, 0, 1))), "gegossen");
        foreach (int x in (int[])[0, 1, 2]) server.SetBlockTimerForTest(At(x, 0, 1), 0);
        await Until(() => ((int[])[0, 1, 2]).All(x => GardenIds.IsCured(Block(At(x, 0, 1)))), 8, "fest geworden");
        foreach (int x in (int[])[1, 2]) await GardenUse(s, At(x, 0, 1), new ItemStack(ItemIds.Stick, 1), () => GardenIds.IsBoarded(Block(At(x, 0, 1))), "ausgeschalt");
        server.ClearInventoryForTest("Probe");
        await FurnishShot(s, Eye(0.5, 2.3, 5.6), Eye(0.5, 0.4, 1.6), "schalung", 62);
        await FurnishShot(s, Eye(-0.4, 2, 2.9), Eye(-0.2, 0.7, 1.4), "schalung_nah", 56);
        await ClutterSet(s, [.. forms.Select(w => (w.Item1, BlockIds.Air))], "abräumen");

        // Straße: Asphalt mit allen Markierungen
        var road = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++) for (int z = 0; z <= 10; z++) road.Add((At(x, -1, z), GardenIds.Asphalt));
        for (int x = -9; x <= 9; x++) { road.Add((At(x, 0, -1), GardenShape(GardenIds.Smooth, false))); road.Add((At(x, 0, 11), GardenShape(GardenIds.Smooth, false))); }
        await ClutterSet(s, road, "Straße");
        const int RoadFace = 2; // Oberseite
        void Mark(string key, int x, int z, int look, bool yellow = false)
        {
            var l = Overlays.ByKey(key);
            server.SetOverlayForTest(At(x, -1, z), RoadFace, key, OverlayItems.HueFor(yellow ? GardenIds.YellowRoadPaint : GardenIds.WhiteRoadPaint, l), Overlays.TurnFor(RoadFace, look));
        }
        for (int x = -9; x <= 1; x++) { Mark("road_edge", x, 0, 1); Mark(x < -2 ? "road_dash" : "road_line", x, 3, 1); Mark("road_edge_right", x, 6, 1); }
        for (int z = 0; z <= 6; z++) Mark("road_zebra", 3, z, 1);
        for (int z = 4; z <= 6; z++) Mark("road_stop", 1, z, 3);
        for (int x = 5; x <= 9; x++) { Mark("road_double", x, 3, 1, true); Mark("road_edge", x, 0, 1); }
        Mark("road_arrow", -6, 5, 1); Mark("road_arrow_left", -3, 5, 1); Mark("road_arrow_right", -4, 1, 3);
        for (int x = -9; x <= -6; x++) for (int z = 8; z <= 9; z++) Mark("road_hatch", x, z, 0, true);
        Mark("road_parking", -3, 9, 0); Mark("road_parking", -1, 9, 0); Mark("road_bike", 2, 9, 0);
        for (int z = 8; z <= 10; z++) { Mark("road_line", -4, z, 0); Mark("road_line", -2, z, 0); Mark("road_line", 0, z, 0); }
        Mark("road_curve", 6, 8, 0); Mark("road_line", 7, 8, 1); Mark("road_line", 6, 9, 0); Mark("road_tee", 6, 10, 0);
        for (int x = 7; x <= 9; x++) Mark("road_yield", x, 6, 0);
        await Seconds(1);
        await RuinsStand(s, Eye(0.5, 0.01, 12.5));
        await FurnishShot(s, Eye(0.5, 8.4, 13), Eye(0.5, 0, 5), "strasse", 72, 1);
        await FurnishShot(s, Eye(-9.4, 1.7, 5.2), Eye(-2, -0.4, 3.6), "strasse_lauf", 70);
        await FurnishShot(s, Eye(-1, 3.4, 12.6), Eye(-0.6, 0, 8.8), "strasse_symbole", 62);
        await FurnishShot(s, Eye(-4.2, 1.6, 6.4), Eye(-4.6, 0, 5.2), "strasse_nah", 56);
        s.Hud.Visible = true;
    }

    private async Task GardenDoors(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort[] kinds = [GardenIds.GlassDoor, GardenIds.SteelGlassDoor, GardenIds.GlassSlider, GardenIds.WoodSlider];
        // Türen in der Nordwand, je zu und auf; dahinter Gras
        var put = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++) put.Add((At(x, -1, -2), BlockIds.Grass));
        for (int k = 0; k < 4; k++)
        for (int open = 0; open < 2; open++)
        for (int up = 0; up < 2; up++) put.Add((At(-8 + k * 4 + open * 2, up, -1), Doors.Make(kinds[k], 0, open == 1, up == 1)));
        await ClutterSet(s, put, "Türen");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 4, 1.7, 4.4), Eye(0.5 + side * 4 - 0.5, 1.1, -0.5), $"tueren_{(side < 0 ? "links" : "rechts")}", 60, 1);
        await FurnishShot(s, Eye(1.4, 1.6, 1.2), Eye(1.2, 1.1, -0.6), "schiebetuer_nah", 60);

        // Paar aus echten Klicks: die zweite wird die Gegenseite
        var opening = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++) for (int up = 0; up < 4; up++) opening.Add((At(x, up, -1), x is >= -1 and <= 2 && up < 2 || x is >= -7 and <= -5 && up is 1 or 2 && x is >= -7 and <= -5 || x is >= 5 and <= 7 && up is 1 or 2 && x is >= 5 and <= 7 ? BlockIds.Air : BlockIds.Planks));
        await ClutterSet(s, opening, "Öffnungen");
        await ClutterSet(s, [.. from x in (int[])[-7, -6, -5, 5, 6, 7] from up in (int[])[1, 2] select (At(x, up, -1), Glazing.Block)], "Fenster");
        await RuinsStand(s, Eye(0.5, 0.01, 2.5));
        server.SetSlotForTest("Probe", 0, new ItemStack(GardenIds.GlassSlider, 4));
        await Until(() => s.Client.Inventory[0].Id == GardenIds.GlassSlider, 3, "in der Hand");
        s.Client.SelectSlot(0);
        await Seconds(0.6);
        foreach (int x in (int[])[0, 1])
        {
            s.Client.RequestPlace(At(x, 0, -1), 2);
            await Until(() => GardenIds.IsSlider(s.Client.World.GetBlock(At(x, 1, -1))), 4, "Schiebetür steht");
        }
        if (GardenIds.SlidesRight(s.Client.World.GetBlock(At(0, 0, -1))) == GardenIds.SlidesRight(s.Client.World.GetBlock(At(1, 0, -1)))) Fail("Die Schiebetüren sind kein Paar");
        server.ClearInventoryForTest("Probe");
        // Jalousien: links geschlossen, rechts halb, außen Tageslicht
        await ClutterSet(s, [.. from x in (int[])[-7, -6, -5] from up in (int[])[1, 2] select (At(x, up), GardenIds.BlindId(0, 0, BlindState.Shut)),
            .. from x in (int[])[5, 6, 7] from up in (int[])[1, 2] select (At(x, up), GardenIds.BlindId(2, 0, BlindState.Half))], "Jalousien");
        await FurnishShot(s, Eye(0.5, 2, 6), Eye(0.5, 1.3, 0), "paar_zu", 72);
        s.Client.UseBlock(At(1, 0, -1));
        await Until(() => Doors.IsOpen(s.Client.World.GetBlock(At(0, 0, -1))) && Doors.IsOpen(s.Client.World.GetBlock(At(1, 1, -1))), 4, "beide gehen auf");
        await FurnishShot(s, Eye(0.5, 1.7, 3.2), Eye(1, 1, -0.5), "paar_auf", 62);
        await FurnishShot(s, Eye(-4.6, 1.9, 2.4), Eye(-5.6, 1.6, 0), "jalousie_zu", 56);
        await FurnishShot(s, Eye(5, 1.9, 2.4), Eye(6.2, 1.6, 0), "jalousie_halb", 56);
        await ClutterSet(s, [.. from x in (int[])[5, 6, 7] from up in (int[])[1, 2] select (At(x, up), GardenIds.BlindId(3, 0, BlindState.Up))], "Jalousien hoch");
        await FurnishShot(s, Eye(5, 1.9, 2.4), Eye(6.2, 1.6, 0), "jalousie_auf", 56);
        s.Hud.Visible = true;
    }

    private async Task GardenSorts(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 144, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        async Task Show(string name, List<(BlockPos At, ushort Id)> put, double wide = 4, double up = 1, double back = 6.5, double high = 2.6)
        {
            await ClutterSet(s, put, name);
            if (wide > 0) foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * wide, high, back), Eye(0.5 + side * wide, up, 1), $"{name}_{(side < 0 ? "links" : "rechts")}", 60, 0.8);
            else await FurnishShot(s, Eye(0.5, high, back), Eye(0.5, up, 1), name, 62, 0.8);
            await ClutterSet(s, [.. put.Select(p => (p.At, BlockIds.Air))], "abräumen");
        }
        // Möbel in allen Anstrichen und Richtungen
        var list = new List<(BlockPos At, ushort Id)>();
        for (int f = 0; f < 3; f++)
        {
            list.Add((At(f * 6 - 8), (ushort)(GardenIds.Bench + f * 4))); list.Add((At(f * 6 - 7), (ushort)(GardenIds.Bench + f * 4)));
            list.Add((At(f * 6 - 5), (ushort)(GardenIds.Chair + f * 4)));
            for (int dir = 0; dir < 4; dir++) list.Add((At(f * 6 - 8 + dir, 0, 5), (ushort)(GardenIds.Chair + f * 4 + dir)));
            list.Add((At(f * 6 - 8, 0, 2), (ushort)(GardenIds.Table + f))); list.Add((At(f * 6 - 7, 0, 2), (ushort)(GardenIds.Table + f))); list.Add((At(f * 6 - 5, 0, 2), (ushort)(GardenIds.Table + f)));
        }
        await Show("moebel", list, back: 9, high: 3, up: 0.4);
        // Schirme
        list = [];
        for (int h = 0; h < GardenIds.Hues; h++) for (int up = 0; up < 2; up++) list.Add((At((h - 5) * 2, up, h % 2 * 2), (ushort)(GardenIds.Parasol + h * 4 + (h % 4 == 3 ? 0 : 2) + up)));
        await Show("schirme", list, wide: 5, back: 8, high: 2.8);
        // Hecken: jede Art jung, geschnitten, wild, niedrig
        list = [];
        for (int k = 0; k < GardenIds.Hedges; k++)
        for (int form = 0; form < 5; form++) list.Add((At(k * 3 - 8 + form % 2, 0, form / 2 * 3), GardenIds.HedgeId(k, (HedgeForm)form)));
        await Show("hecken", list, wide: 4.4, back: 11, up: 0.4, high: 3.6);
        // Rankgitter: jede Pflanze in drei Stufen
        list = [];
        for (int c = 0; c < GardenIds.Climbers; c++) for (int st = 1; st <= 3; st++) list.Add((At(c * 3 - 9 + st, 0, 0), GardenTrellis(c % 3, 0, GardenIds.Growth(c, st))));
        await Show("ranken", list, wide: 4.6, back: 5, up: 0.5, high: 1.4);
        for (int c = 0; c < GardenIds.Climbers; c++)
        {
            var plant = new List<(BlockPos At, ushort Id)>();
            for (int x = -1; x <= 1; x++) for (int up = 0; up < 2; up++) plant.Add((At(x, up), GardenTrellis(0, 0, GardenIds.Growth(c, 3))));
            plant.Add((At(2), GardenPost(0, GardenIds.Growth(c, 3)))); plant.Add((At(2, 1), GardenPost(0, GardenIds.Growth(c, 3))));
            for (int x = 1; x <= 3; x++) plant.Add((At(x, 2), GardenBeam(0, false, GardenIds.Growth(c, 3))));
            await Show($"pflanze_{c}", plant, wide: 0, back: 4, high: 1.7, up: 1.2);
        }
        // Pergola kahl, frisch bepflanzt und halb bewachsen
        list = [];
        for (int f = 0; f < 3; f++)
        {
            for (int up = 0; up < 2; up++) list.Add((At(f * 4 - 4, up), GardenPost(f, f == 0 ? 0 : GardenIds.Growth(f + 1, f))));
            for (int x = -1; x <= 1; x++) list.Add((At(f * 4 - 4 + x, 2), GardenBeam(f, false, f == 0 ? 0 : GardenIds.Growth(f + 1, f))));
        }
        await Show("pfosten", list, back: 5, high: 2);
        // Rinnen, Rohre, Briefkästen, Grill, Tonne, Brunnen in vier Richtungen
        list = [];
        for (int m = 0; m < 3; m++)
        {
            for (int x = 0; x < 3; x++) list.Add((At(m * 5 - 7 + x, 2), (ushort)(GardenIds.Gutter + m * 4)));
            list.Add((At(m * 5 - 6, 1), (ushort)(GardenIds.Downpipe + m * 4))); list.Add((At(m * 5 - 6, 0), (ushort)(GardenIds.Downpipe + m * 4)));
        }
        for (int x = -8; x <= 8; x++) for (int up = 0; up < 3; up++) list.Add((At(x, up, -1), GardenIds.Smooth));
        await Show("rinnen", list, back: 5.4);
        list = [];
        for (int c = 0; c < 4; c++) { list.Add((At(c * 2 - 7), (ushort)(GardenIds.Mailbox + c * 8))); list.Add((At(c * 2 - 7, 0, 3), (ushort)(GardenIds.Mailbox + c * 8 + 4 + c))); }
        for (int f = 0; f < 4; f++) { list.Add((At(f * 2 + 2), (ushort)(GardenIds.Grill + f))); list.Add((At(f * 2 + 2, 0, 3), (ushort)(GardenIds.Well + f))); list.Add((At(f * 2 + 2, 1, 3), (ushort)(GardenIds.WellTop + f))); }
        await Show("kaesten", list, back: 8, up: 0.5);
        s.Hud.Visible = true;
    }

    private async Task GardenItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 176, 6);
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => GardenIds.Is(i) || GardenIds.IsItem(i)).ToList();
        for (int page = 0; page * 22 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 22).Take(22).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i < 10 ? i : i + 4, new ItemStack(part[i], 1)); // 10 bis 13 sind die Taschenplätze
            await Until(() => s.Client.Inventory[part.Count + (part.Count > 10 ? 3 : -1)].Id == part[^1], 5, $"{ItemRegistry.Get(part[^1]).Key} im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [GardenIds.Cement, GardenIds.RawMeal, GardenIds.WhiteRoadPaint, GardenIds.Seedling + 1, GardenIds.Fresh, GardenIds.Formwork, GardenIds.Asphalt, GardenShape(GardenIds.Boarded, true), GardenIds.GlassDoor, GardenIds.GlassSlider,
            GardenIds.BlindId(0), GardenIds.HedgeId(0), GardenIds.Trellis, GardenIds.PergolaPost, GardenIds.PergolaBeam, GardenIds.Well, GardenIds.RainBarrel, GardenIds.Gutter, GardenIds.Downpipe, GardenIds.Bench, GardenIds.Chair, GardenIds.Table,
            GardenIds.Parasol + 4, GardenIds.Grill, GardenIds.Mailbox];
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 3 + i % 7 * 1.1, g + 1.4, cz + i / 7 * 1.2), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx + 0.3, g + 3.8, cz + 6), new Vec3d(cx + 0.3, g + 1, cz + 1.6), "am_boden", 58);
    }
}
