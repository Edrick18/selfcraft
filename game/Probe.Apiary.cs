using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Comb = Selfcraft.Core.Items.Frames;

namespace Selfcraft.Game;

/// <summary>Imkerei: Rauchgerät und Imkerkleidung an der Figur, in der Hand und im Fach, der Rauch am Stock, ein Schwarm am Baum, die Seite im Lexikon.</summary>
public partial class Probe
{
    /// <summary>Nur Honigsorten und Wachstuch, zum schnellen Nachsehen.</summary>
    private async Task WaxClothLook(GameSession s)
    {
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        Task Picture(string name, double fx, double fy, double fz, double tx, double ty, double tz, double wait = 0.8) => BuildingShot(s, name, V(fx, fy, fz), V(tx, ty, tz), wait);
        s.Client.SendChat("/zeit 11");
        await ApiaryHoney(s, P, Picture);
        await ApiaryWrap(s, P, Picture);
    }

    private async Task ApiaryLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        Task Picture(string name, double fx, double fy, double fz, double tx, double ty, double tz, double wait = 0.8) => BuildingShot(s, name, V(fx, fy, fz), V(tx, ty, tz), wait);
        server.HiveStingForTest = 0;
        server.AirTemperatureForTest = 18;
        s.Client.SendChat("/zeit 11");
        var blocks = new List<(BlockPos, ushort)> { (P(0, 0, -5), Hives.MagazineHive(0, open: true)), (P(-2, 0, -5), Hives.LogHive(0)), (P(2, 0, -5), BlockIds.SkepBees) };
        for (int x = -6; x <= 6; x++)
            for (int z = -10; z <= -7; z++) blocks.Add((P(x, 0, z), (ushort)(BlockIds.Flower0 + (x * 3 + z * 5 + 90) % BlockIds.FlowerKinds)));
        server.SetBlocks([.. blocks]);
        await Until(() => Hives.IsOpen(s.Client.World.GetBlock(P(0, 0, -5))), 5, "die Stöcke stehen");
        server.SetHiveForTest(P(0, 0, -5), 20_000, FrameStates, 1);
        server.SetHiveForTest(P(-2, 0, -5), 12_000, [.. Enumerable.Repeat(Comb.Full, 4)], 0);

        await ApiaryClothes(s, V);
        await ApiarySmoke(s, P(0, 0, -5), Picture);
        // Feld und Beeren in Reichweite: ein Wort im Infofeld
        server.SetBlocks((P(-3, -1, -3), BlockIds.Farmland), (P(-3, 0, -3), Farming.Wheat.RipeStage), (P(-4, -1, -3), BlockIds.Farmland), (P(-4, 0, -3), Farming.Wheat.RipeStage),
            (P(-2, 0, -3), BlockIds.BerryBushRipe));
        await Seconds(0.8);
        foreach (int x in new[] { -3, -2 })
        {
            LookFrom(s, V(x, 0, -1.2), V(x, 0.4, -3));
            await Seconds(0.6);
            string plant = s.Hud.LookAtText.Replace("\n", " / ");
            Note("Blickziel: " + plant);
            if (!plant.Contains("bestäubt")) Fail("Im Infofeld fehlt „bestäubt“");
        }
        Shot("imker_15_bestaeubt");
        await ApiaryHoney(s, P, Picture);
        await ApiaryWrap(s, P, Picture);
        await ApiaryAuto(s, P, Picture);
        await ApiaryWinter(s, P(0, 0, -5));
        await ApiarySwarm(s, P(0, 0, -5), P(4, 0, -3), Picture);

        foreach (string page in new[] { "guide:imkern", "guide:automatikbeute" })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.8);
            string shot = page == "guide:imkern" ? "imker_90_lexikon" : "imker_91_lexikon_automatik";
            Shot(shot + "_0");
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 1; i <= 3; i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 620);
                await Seconds(0.4);
                Shot($"{shot}_{i}");
            }
            s.LexiconScreen.Close();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
        server.HiveStingForTest = null;
        server.AirTemperatureForTest = null;
    }

    /// <summary>Drei Figuren in Imkerkleidung (vorn, seitlich, hinten), daneben eine in Strohhut und Leinen; der eigene Arm und die Figur im Inventar.</summary>
    private async Task ApiaryClothes(GameSession s, Func<double, double, double, Vec3d> v)
    {
        var server = s.Server!;
        ushort[] suit = [0, 0, 0, ItemIds.BeeHat, ItemIds.BeeJacket, ItemIds.BeeTrousers, ItemIds.FurBoots, 0];
        ushort[] linen = [0, 0, 0, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0];
        var row = new List<PlayerModel>();
        for (int i = 0; i < 4; i++)
        {
            var look = default(Appearance).With(Feature.Build, i == 1 ? 1 : 0).With(Feature.Hair, i == 1 ? (int)HairStyle.Braid : i);
            var at = v((i - 1.5) * 1.1, 0, -3);
            var figure = new PlayerModel(look) { Position = s.Renderer.ToLocal(at) };
            figure.SetWorn(i == 3 ? linen : suit);
            figure.Rotation = new Vector3(0, i == 2 ? -0.5f : i == 1 ? MathF.PI * 0.8f : MathF.PI, 0);
            if (i == 2) figure.SetLegs(0.45f);
            s.AddChild(figure);
            row.Add(figure);
        }
        await BuildingShot(s, "imker_01_figuren", v(0, 0, 0.2), v(0, 0.95, -3), 1);
        await BuildingShot(s, "imker_02_schleier", v(-1.65, 0.05, -1.5), v(-1.65, 1.55, -3), 0.6);
        await BuildingShot(s, "imker_03_jacke", v(-0.55, -0.4, -1.5), v(-0.55, 1.05, -3), 0.6);
        foreach (var figure in row) figure.QueueFree();

        server.ClearInventoryForTest("Probe");
        for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, suit[slot]);
        await Until(() => s.Client.Armor[ArmorRules.ClothingFirst].Id == ItemIds.BeeHat, 5, "angezogen");
        LookFrom(s, v(0, 0, -2), v(0, 0.6, -5));
        await Seconds(0.8);
        Shot("imker_04_eigener_arm");
        ItemStack[] goods = [new(ItemIds.Smoker, 1), new(ItemIds.BeeHat, 1), new(ItemIds.BeeJacket, 1), new(ItemIds.BeeTrousers, 1), new(ItemIds.StrawHat, 1), new(ItemIds.LinenShirt, 1), new(ItemIds.DryGrass, 16)];
        for (int i = 0; i < goods.Length; i++) server.SetSlotForTest("Probe", i, goods[i]);
        await Until(() => s.Client.Inventory[goods.Length - 1].Id == ItemIds.DryGrass, 4, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("imker_05_im_fach");
        s.SetInventoryOpen(false);
        for (int i = 0; i < 4; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot("imker_06_hand_" + new[] { "rauchgeraet", "hut", "jacke", "hose" }[i]);
        }
        s.Client.SelectSlot(0);
    }

    /// <summary>Die Honigsorten: vier Schleudern mit je einem Eimer, jede in ihrer Farbe, und im Gepäck Waben und Eimer aller fünf.</summary>
    private async Task ApiaryHoney(GameSession s, Func<int, int, int, BlockPos> p, Func<string, double, double, double, double, double, double, double, Task> picture)
    {
        var server = s.Server!;
        var row = Enumerable.Range(0, Honey.Kinds).Select(i => p(i * 2 - 4, 0, 3)).ToList();
        server.SetBlocks([.. row.Select(at => (at, BlockIds.Extractor))]);
        await Until(() => row.All(at => Hives.IsExtractor(s.Client.World.GetBlock(at))), 5, "fünf Schleudern");
        for (int i = 0; i < row.Count; i++)
            server.SetExtractorForTest(row[i], [Comb.FullOf(i), ItemStack.Empty, ItemStack.Empty, ItemStack.Empty, new(ItemIds.HoneyLiquid, 5, 0, i),
                Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 10), i)], i);
        await Seconds(0.6);
        await picture("imker_30_honigsorten", 0, 0.4, 7.4, 0, 0.3, 3, 0.8);
        await picture("imker_31_honigsorten_nah", -1, -0.1, 4.8, -1, 0.2, 3.3, 0.6);
        server.ClearInventoryForTest("Probe");
        var room = Room(s);
        for (int i = 0; i < Honey.Kinds; i++)
        {
            server.SetSlotForTest("Probe", i, new ItemStack(ItemIds.Honeycomb, 4, 0, i));
            server.SetSlotForTest("Probe", room[10 + i], Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 10), i));
            server.SetSlotForTest("Probe", room[20 + i], new ItemStack(ItemIds.HoneyLiquid, 1, 0, i));
        }
        await Until(() => s.Client.Inventory[room[20 + Honey.Kinds - 1]].Id == ItemIds.HoneyLiquid, 4, "alle Sorten im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("imker_32_sorten_im_fach");
        s.SetInventoryOpen(false);
        for (int i = 1; i < 3; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"imker_33_hand_{i}");
        }
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. row.Select(at => (at, BlockIds.Air))]);
    }

    /// <summary>Wachstuch: leer und mit Inhalt im Fach, in der Hand, im Regal; das Handwerksfeld wickelt ein.</summary>
    private async Task ApiaryWrap(GameSession s, Func<int, int, int, BlockPos> p, Func<string, double, double, double, double, double, double, double, Task> picture)
    {
        var server = s.Server!;
        ItemStack cloth = new(ItemIds.WaxCloth, 1);
        ItemStack[] goods =
        [
            cloth, Wrapping.Wrap(new(ItemIds.Bread, 4), cloth), Wrapping.Wrap(new(ItemIds.Cheese, 2), cloth), Wrapping.Wrap(new(ItemIds.RawMeat, 4), cloth), Wrapping.Wrap(new(ItemIds.Berries, 4), cloth),
            Wrapping.Wrap(new(ItemIds.Sandwich, 1, 0, 0x083), cloth), Wrapping.Wrap(new(ItemIds.Pie, 1), cloth), Wrapping.Wrap(new(ItemIds.Soybean, 4), cloth), Wrapping.Wrap(new(ItemIds.FriedFillet, 2), cloth),
        ];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < goods.Length; i++) server.SetSlotForTest("Probe", i, goods[i]);
        var room = Room(s);
        for (int i = 0; i < Wrapping.Seen.Length - 1; i++) server.SetSlotForTest("Probe", room[10 + i], Wrapping.Wrap(new(Wrapping.Seen[i], 1), cloth));
        await Until(() => s.Client.Inventory[room[10 + Wrapping.Seen.Length - 2]].Id == ItemIds.WrappedFood, 4, "alles eingewickelt im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.5);
        Shot("imker_60_wachstuch_im_fach");
        s.SetInventoryOpen(false);
        foreach (var (slot, name) in new[] { (0, "tuch"), (1, "brot"), (3, "fleisch"), (5, "belegt"), (7, "zu") })
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.7);
            Shot("imker_61_hand_" + name);
        }
        Note("In der Hand: " + ItemRegistry.Describe(s.Client.Inventory[1], s.Client.Calendar.TotalDays * Farming.MinutesPerDay));
        var shelf = p(0, 0, 3);
        server.SetBlocks((p(0, 0, 2), BlockIds.Planks), (shelf, Modern.KindAt(Shelves.Board)!.First));
        await Until(() => Shelves.IsShelf(s.Client.World.GetBlock(shelf)), 4, "das Regal steht");
        for (int i = 0; i < 6; i++) server.PutInContainerForTest(shelf, i, goods[i + 1]);
        await Seconds(0.6);
        await picture("imker_62_wachstuch_regal", 0, -0.7, 4.6, 0, 0.5, 3, 0.8);
        server.ClearInventoryForTest("Probe");
        server.SetBlocks((shelf, BlockIds.Air), (p(0, 0, 2), BlockIds.Air));
        // Auch am Boden sieht man, was es ist: Rähmchen leer und voll, Heidehonig, Eingewickeltes
        ItemStack[] lying = [Comb.Empty, Comb.Full, Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 10), 1), goods[1], goods[4], goods[5]];
        var middle = p(0, 0, 3);
        var before = s.Client.Entities.Values.Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item).ToList(); // Reste früherer Bilder zählen nicht mit
        foreach (var e in before) Note($"Lag schon da: {ItemRegistry.Describe(e.Item)}, {e.Position.X - middle.X:0.0} / {e.Position.Y - middle.Y:0.0} / {e.Position.Z - middle.Z:0.0} vom Platz");
        var old = before.Select(e => e.Id).ToHashSet();
        for (int i = 0; i < lying.Length; i++) server.DropItemForTest(new Vec3d(middle.X - 1 + i * 0.6, middle.Y + 0.3, middle.Z + 0.5), lying[i]);
        await picture("imker_63_am_boden", 0, -0.9, 5.4, 0, 0.1, 3, 1.4);
        int Lying() => s.Client.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && !old.Contains(e.Id));
        int there = Lying();
        if (there < lying.Length) Fail($"Am Boden liegen nur {there} von {lying.Length} Dingen");
        foreach (double x in new[] { -0.5, 0.5, 1.6 }) // aufheben, dann ist der Platz wieder frei
        {
            LookFrom(s, new Vec3d(middle.X + x, middle.Y, middle.Z + 0.6), new Vec3d(middle.X + x, middle.Y + 0.5, middle.Z - 2));
            await Seconds(0.8);
        }
        foreach (var e in s.Client.Entities.Values.Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && !old.Contains(e.Id)))
            Note($"Liegt noch: {ItemRegistry.Describe(e.Item)}, {e.Position.X - middle.X:0.0} / {e.Position.Y - middle.Y:0.0} / {e.Position.Z - middle.Z:0.0} vom Platz");
        await Until(() => Lying() == 0, 6, "alles aufgehoben");
        if (!Enumerable.Range(0, s.Client.Inventory.Size).Any(i => s.Client.Inventory[i].Id == lying[5].Id && s.Client.Inventory[i].Extra == lying[5].Extra)) Fail("Das belegte Brot kam nicht so zurück, wie es dalag");
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>
    /// Drei Automatikbeuten: links mit Eimer am Hahn und Steuerkasten, in der Mitte über einem Fass, rechts über Rohre an einem Edelstahltank. Von vorn, von der
    /// Seite, von hinten, dunkel mit Lämpchen und in der Hand.
    /// </summary>
    private async Task ApiaryAuto(GameSession s, Func<int, int, int, BlockPos> p, Func<string, double, double, double, double, double, double, double, Task> picture)
    {
        var server = s.Server!;
        BlockPos left = p(-3, 0, 3), middle = p(0, 1, 3), right = p(3, 0, 3), tank = p(5, 0, 3);
        (BlockPos, ushort)[] blocks =
        [
            (left, AutoHives.Make(0)), (p(-4, 0, 3), BlockIds.Battery), (p(-2, 0, 2), BlockIds.Planks), (p(-1, 0, 3), BlockIds.Battery), (p(-2, 0, 3), Controls.Box(ControlCondition.Stock, false, false, 0)),
            (p(0, 0, 3), BlockIds.Barrel), (middle, AutoHives.Make(0)), (p(0, 0, 2), BlockIds.Planks), (p(0, 1, 2), BlockIds.Battery),
            (right, AutoHives.Make(0)), (p(2, 0, 3), BlockIds.Battery), (p(3, 0, 2), BlockIds.WaterPipe), (p(4, 0, 2), BlockIds.WaterPipe), (p(5, 0, 2), BlockIds.WaterPipe),
            (tank, BlockIds.Tank), (tank.Offset(0, 1, 0), BlockIds.TankTop),
        ];
        server.SetBlocks(blocks);
        await Until(() => AutoHives.Is(s.Client.World.GetBlock(right)), 5, "drei Automatikbeuten");
        foreach (var at in new[] { p(-4, 0, 3), p(-1, 0, 3), p(0, 1, 2), p(2, 0, 3) }) server.SetBatteryForTest(at, 1);
        server.SetControlRuleForTest(p(-2, 0, 3), new(ControlCondition.Stock, true, false, ItemIds.BucketHoney, 5, 0));
        ItemStack honey = new(ItemIds.HoneyLiquid, 6), half = Comb.Make(new(55, 100, false));
        server.SetHiveForTest(left, 30_000, [Comb.Full, half, Comb.Drawn, half, Comb.Full, Comb.Drawn, half, Comb.Drawn, honey, Barrels.Bucket(ItemIds.HoneyLiquid, 10)]);
        server.SetHiveForTest(middle, 18_000, [Comb.Full, half, Comb.Full, Comb.Drawn, half, Comb.Full, Comb.Full, half]);
        server.SetHiveForTest(right, 30_000, [.. Enumerable.Repeat(Comb.Full, 8)]);
        await Until(() => Modern.IsOn(s.Client.World.GetBlock(left)) && Modern.IsOn(s.Client.World.GetBlock(middle)) && Modern.IsOn(s.Client.World.GetBlock(right)), 6, "alle drei haben Strom");
        foreach (var at in new[] { left, middle, right }) server.HiveForTest(at);
        await Until(() => server.ContainerSlotsForTest(tank)[0].Count > 0 && server.ContainerSlotsForTest(p(0, 0, 3))[Barrels.LiquidSlot].Count > 0, 6, "Honig in Tank und Fass");
        await Until(() => server.FurnaceInfoForTest(p(-2, 0, 3)) is { } says && says.Contains("l Honig"), 5, "der Steuerkasten zählt Liter");
        Note($"Im Tank {server.ContainerSlotsForTest(tank)[0].Count} l, im Fass {server.ContainerSlotsForTest(p(0, 0, 3))[Barrels.LiquidSlot].Count} l, Steuerkasten: {server.FurnaceInfoForTest(p(-2, 0, 3))}");
        await picture("imker_50_automatik_reihe", 0.6, 0.3, 7.6, 0.6, 0.7, 3, 1);
        await picture("imker_51_automatik_nah", -3.1, -0.4, 5, -3, 0.45, 3, 0.8);
        string text = s.Hud.LookAtText.Replace("\n", " / ");
        Note("Blickziel: " + text);
        if (!text.Contains("l im Tank")) Fail("Im Infofeld fehlt der Tank");
        await picture("imker_52_automatik_seite", 1.6, 0, 4.6, 3, 0.5, 3, 0.6);
        await picture("imker_53_automatik_hinten", 4.4, 0.6, -0.4, 4, 0.5, 2.6, 0.6);
        s.Client.SendChat("/zeit 22");
        await picture("imker_54_automatik_nacht", -2.4, -0.2, 5.4, -2.6, 0.5, 3, 1.2);
        s.Client.SendChat("/zeit 11");
        await HandTo(s, 0, new ItemStack(BlockIds.AutoHive, 1));
        await picture("imker_55_automatik_hand", 0, 0, 7, 0, 1, 3, 1);
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. blocks.Select(b => (b.Item1, BlockIds.Air))]);
        await Until(() => s.Client.World.GetBlock(right) == BlockIds.Air, 5, "abgeräumt");
    }

    /// <summary>Frost und zu wenig Honig im Stock: keine Biene fliegt, das Infofeld warnt mit einem Wort; ein Eimer Honig füllt die Waben.</summary>
    private async Task ApiaryWinter(GameSession s, BlockPos hive)
    {
        var server = s.Server!;
        server.AirTemperatureForTest = -4;
        server.SetHiveForTest(hive, 18_000, [Comb.Full, Comb.Drawn, Comb.Drawn, Comb.Drawn, Comb.Drawn, Comb.Drawn, Comb.Drawn, Comb.Drawn], open: false);
        LookFrom(s, new Vec3d(hive.X + 0.5, hive.Y, hive.Z + 2.7), new Vec3d(hive.X + 0.5, hive.Y + 0.4, hive.Z + 0.9));
        await Seconds(1.5);
        string text = s.Hud.LookAtText.Replace("\n", " / ");
        Note("Blickziel: " + text);
        if (!text.Contains("Vorrat knapp")) Fail("Das Infofeld warnt nicht vor dem Hunger");
        Shot("imker_40_vorrat_knapp");
        server.SetHiveForTest(hive, open: true);
        LookFrom(s, new Vec3d(hive.X + 0.5, hive.Y, hive.Z + 1.45), new Vec3d(hive.X + 0.5, hive.Y + 0.55, hive.Z + 0.55)); // gefüttert wird von oben in den offenen Stock
        await HandTo(s, 0, Honey.With(Barrels.Bucket(ItemIds.HoneyLiquid, 10), 0));
        await Seconds(0.6);
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
        await Until(() => Barrels.LitersIn(s.Client.Inventory[0]) < 10 || s.Client.Inventory[0].Id == ItemIds.Bucket, 3, "gefüttert");
        await Seconds(0.6);
        Note("Blickziel: " + s.Hud.LookAtText.Replace("\n", " / "));
        Shot("imker_41_gefuettert");
        server.ClearInventoryForTest("Probe");
        server.AirTemperatureForTest = 18;
    }

    /// <summary>Ein kleiner Baum neben dem Stock: Das volle Volk teilt sich, die Traube hängt am Ast und wird mit dem Korb gefangen.</summary>
    private async Task ApiarySwarm(GameSession s, BlockPos hive, BlockPos trunk, Func<string, double, double, double, double, double, double, double, Task> picture)
    {
        var server = s.Server!;
        var tree = new List<(BlockPos, ushort)>();
        for (int dy = 3; dy <= 5; dy++)
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                    if (Math.Abs(dx) + Math.Abs(dz) + (dy - 3) <= 3) tree.Add((trunk.Offset(dx, dy, dz), BlockIds.Leaves));
        for (int dy = 0; dy < 5; dy++) tree.Add((trunk.Offset(0, dy, 0), BlockIds.Log));
        server.SetBlocks([.. tree]);
        server.SetHiveForTest(hive, 20_000, [.. Enumerable.Repeat(Comb.Full, 8)], open: false);
        server.PassDaysForTest(Swarms.UrgeDays * 0.5);
        await Seconds(0.8);
        LookFrom(s, new Vec3d(hive.X + 0.5, hive.Y, hive.Z + 2.7), new Vec3d(hive.X + 0.5, hive.Y + 0.4, hive.Z + 0.9));
        server.HiveForTest(hive);
        await Seconds(0.6);
        string text = s.Hud.LookAtText.Replace("\n", " / ");
        Note("Blickziel: " + text);
        if (!text.Contains("will schwärmen")) Fail("Das Infofeld warnt nicht vor dem Schwärmen");
        server.PassDaysForTest(Swarms.UrgeDays * 0.6);
        server.HiveForTest(hive);
        s.Client.SendChat("/zeit 11");
        var hanging = server.SwarmsForTest();
        if (hanging.Length != 1) { Fail("Kein Schwarm hängt am Baum"); return; }
        var at = hanging[0].Pos;
        await Until(() => s.Client.World.GetBlock(at) == BlockIds.BeeSwarm, 4, "die Traube hängt");
        Note($"Schwarm bei {at}, {hanging[0].Bees:0} Bienen, der Stock steht bei {hive}");
        var middle = at.Center;
        await BuildingShot(s, "imker_20_schwarm_baum", new Vec3d(middle.X - 2.2, hive.Y, middle.Z + 4.2), new Vec3d(middle.X, middle.Y - 0.2, middle.Z), 1.2);
        await BuildingShot(s, "imker_21_schwarm_nah", new Vec3d(middle.X - 0.5, hive.Y + 0.4, middle.Z + 1.5), new Vec3d(middle.X, middle.Y, middle.Z), 0.6);
        await HandTo(s, 0, new ItemStack(BlockIds.Skep, 1));
        LookFrom(s, new Vec3d(middle.X - 0.4, hive.Y, middle.Z + 1.8), middle);
        await Seconds(0.5);
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
        await Until(() => s.Client.Inventory[0].Id == BlockIds.SkepBees, 3, "der Schwarm ist im Korb");
        await Seconds(0.4);
        Shot("imker_22_gefangen");
    }

    private async Task ApiarySmoke(GameSession s, BlockPos hive, Func<string, double, double, double, double, double, double, double, Task> picture)
    {
        LookFrom(s, new Vec3d(hive.X + 0.5, hive.Y, hive.Z + 2.7), new Vec3d(hive.X + 0.5, hive.Y + 0.4, hive.Z + 0.9));
        await Seconds(0.5);
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
        await Until(() => s.Client.Inventory[0].Data == 1, 3, "geräuchert");
        await Seconds(0.25);
        Shot("imker_10_rauch_0");
        await Seconds(0.5);
        Shot("imker_10_rauch_1");
        await Seconds(1.5);
        string text = s.Hud.LookAtText.Replace("\n", " / ");
        Note("Blickziel: " + text);
        if (!text.Contains("ruhig")) Fail("Das Infofeld zeigt nicht, dass das Volk ruhig ist");
        await picture("imker_11_danach", 1.2, 0, -3, 0, 0.5, -5, 0.6);
    }
}
