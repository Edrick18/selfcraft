using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>In der Welt herstellen: liegende Stämme aller Hölzer, Hinlegen mit Umschalt, Hacken Scheit für Scheit mit gehaltener Taste, Schwenk zum nächsten Stamm.</summary>
public partial class Probe
{
    private static readonly ushort[] WoodLogs = [.. Trees.All.Where(t => t.Placed != 0).Select(t => t.Log).Distinct()];

    private int Loose(GameSession s, ushort item) =>
        s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == item).Sum(e => e.Count) + s.Client.Inventory.CountOf(item);

    private async Task WorldCraftLogs(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        // Alle Hölzer: aufrecht, längs und quer; davor Holzstapel, Blockhauswand und Reste in jeder Stufe
        var b = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < WoodLogs.Length; i++)
        {
            int x = -11 + i * 2;
            b[P(x, 0, -9)] = Trees.Placed(WoodLogs[i]);
            b[P(x, 0, -7)] = LaidLogs.Laid(WoodLogs[i], LaidLogs.AlongX);
            b[P(x, 0, -5)] = LaidLogs.Laid(WoodLogs[i], LaidLogs.AlongZ);
        }
        await PutBlocks(s, b, "alle Hölzer liegen");
        await HighShot(s, "holz_01_alle_oben", V(-5.5, 4, 0), V(-5.5, 0, -7), 1.2);
        await HighShot(s, "holz_02_alle_oben_rechts", V(5.5, 4, 0), V(5.5, 0, -7), 1.2);
        await BuildingShot(s, "holz_03_liegend_nah", V(-9.5, 0, -2.4), V(-9.5, 0.3, -5), 1);

        feet = await BuildingSite(s);
        b = [];
        for (int x = -7; x <= -3; x++) // Blockhausecke: Lagen im Wechsel
            for (int y = 0; y < 4; y++) b[P(x, y, -8)] = LaidLogs.Laid(BlockIds.PineLog, LaidLogs.AlongX);
        for (int z = -7; z <= -4; z++)
            for (int y = 0; y < 4; y++) b[P(-7, y, z)] = LaidLogs.Laid(BlockIds.PineLog, LaidLogs.AlongZ);
        for (int x = 2; x <= 5; x++)
            for (int y = 0; y < 5 - x + 1 && y < 3; y++) b[P(x, y, -7)] = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ);
        await PutBlocks(s, b, "Wand und Stapel stehen");
        await BuildingShot(s, "holz_04_blockhaus_stapel", V(-1.5, 0, 0), V(-1.5, 1.4, -8), 1.2);

        feet = await BuildingSite(s);
        ushort[] woods = [BlockIds.Log, BlockIds.BirchLog, BlockIds.WalnutLog];
        var shapes = new List<(BlockPos, ushort, byte[])>();
        for (int w = 0; w < woods.Length; w++)
            for (int k = 0; k < 3; k++)
            {
                int left = 9 - 3 * k;
                shapes.Add((P(-5 + k * 2, 0, -4 - w * 2), LaidLogs.Worked(Trees.Placed(woods[w])), LaidLogs.Rest(LaidLogs.Upright, left, false, 2)));
                shapes.Add((P(2 + k * 2, 0, -4 - w * 2), LaidLogs.Worked(LaidLogs.Laid(woods[w], LaidLogs.AlongX)), LaidLogs.Rest(LaidLogs.AlongX, left, false, 0)));
            }
        foreach (var (p, id, bits) in shapes) server.SetShapedForTest(p, id, bits);
        await Until(() => shapes.All(x => At(x.Item1) == x.Item2), 5, "Reste liegen");
        await HighShot(s, "holz_05_reste_aufrecht", V(-3, 2, -1), V(-3, 0, -6), 1.2);
        await HighShot(s, "holz_06_reste_liegend", V(4, 2, -1), V(4, 0, -6), 1.2);

        // Hinlegen: Umschalt und Rechtsklick, dann ohne Umschalt aufrecht
        feet = await BuildingSite(s);
        await HandTo(s, 0, new ItemStack(BlockIds.Log, 8));
        await BuildingShot(s, "holz_07_stamm_in_der_hand", V(0, 0, 0), V(0, -0.1, -2.2), 0.6);
        ShiftKey(true);
        await Seconds(0.15);
        await RightClickOnce();
        await Until(() => LaidLogs.Lies(At(P(0, 0, -2))), 3, "mit Umschalt liegt er");
        ShiftKey(false);
        if (At(P(0, 0, -2)) != LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ)) Fail($"liegt längs zum Blick, ist aber {BlockRegistry.Get(At(P(0, 0, -2))).Name}");
        await Seconds(0.4);
        Shot("holz_08_hingelegt");
        await BuildingShot(s, "holz_09_vor_dem_zweiten", V(2, 0, 0), V(2, -0.1, -2.2), 0.4);
        await RightClickOnce();
        await Until(() => At(P(2, 0, -2)) == BlockIds.LogPlaced, 3, "ohne Umschalt steht er");

        // Hacken: Taste halten, vier Scheite, dann ohne Loslassen zum nächsten Stamm
        server.SetBlocks([(P(1, 0, -2), LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ)), (P(2, 0, -2), BlockIds.Air), (P(-1, 0, -2), LaidLogs.Laid(BlockIds.KapokLog, LaidLogs.AlongZ))]);
        await HandTo(s, 0, new ItemStack(ItemIds.StoneAxe, 1));
        await BuildingShot(s, "holz_10_beil_vor_stamm", V(0, 0, -0.4), V(0, 0.6, -2), 0.8);
        await Until(() => s.Player.Target is { } t && t.Block == P(0, 0, -2), 3, "der Stamm ist im Blick");
        double from = Time.GetTicksMsec();
        RightMouse(true);
        for (int left = 9; left > 0; left -= 3)
        {
            int want = left;
            await Until(() => LaidLogs.IsWorked(At(P(0, 0, -2))) && LaidLogs.Left(s.Client.World.ShapeAt(P(0, 0, -2))) == want, 3, $"noch {want} Zwölftel");
            await Seconds(0.05);
            Shot($"holz_11_hacken_{12 - want:00}");
        }
        await Until(() => At(P(0, 0, -2)) == BlockIds.Air, 3, "der Stamm ist zerlegt");
        double took = (Time.GetTicksMsec() - from) / 1000;
        Note($"Ein Eichenstamm mit dem Steinbeil: {took:0.0} s, {Loose(s, ItemIds.Firewood)} Scheite");
        if (took is < 1.5 or > 4) Fail($"ein Stamm dauert {took:0.0} s statt 2 bis 3");
        await Until(() => Loose(s, ItemIds.Firewood) == 4, 2, "vier Scheite");
        Shot("holz_12_vier_scheite");
        // Schwenk zur Birke, die Taste bleibt unten
        LookTo(s, V(1, 0.6, -2));
        await Until(() => LaidLogs.IsWorked(At(P(1, 0, -2))), 3, "der nächste Stamm ohne Loslassen");
        RightMouse(false);
        await Seconds(1);
        if (!LaidLogs.IsWorked(At(P(1, 0, -2)))) Fail("losgelassen: der Rest bleibt liegen");
        Shot("holz_13_rest_bleibt_liegen");
        int rest = LaidLogs.Left(s.Client.World.ShapeAt(P(1, 0, -2))) / 3, before = Loose(s, ItemIds.Firewood);
        s.Client.RequestBreak(P(1, 0, -2));
        await Until(() => At(P(1, 0, -2)) == BlockIds.Air && Loose(s, ItemIds.Firewood) == before + rest, 3, $"abgebaut kommen die {rest} Scheite heraus, die noch darin steckten");

        // Ein kurzer Klick tut nichts, ein stehender Pfosten bleibt heil
        LookTo(s, V(-1, 0.6, -2));
        await Until(() => s.Player.Target is { } t && t.Block == P(-1, 0, -2), 3, "Kapok im Blick");
        await RightClickOnce();
        await Seconds(0.8);
        if (LaidLogs.IsWorked(At(P(-1, 0, -2)))) Fail("ein kurzer Klick hat den Stamm schon angehackt");
        await PutBlocks(s, new() { [P(0, 0, -3)] = BlockIds.LogPlaced, [P(0, 1, -3)] = BlockIds.LogPlaced, [P(-1, 0, -2)] = BlockIds.Air }, "Pfosten steht");
        LookTo(s, V(0, 1.6, -3));
        RightMouse(true);
        await Seconds(1.5);
        RightMouse(false);
        if (At(P(0, 1, -3)) != BlockIds.LogPlaced) Fail("der Pfosten wurde gehackt");
        await BuildingSite(s);
    }

    /// <summary>Am Stamm sägen und schälen: alle Stufen, dann beides mit gehaltener Taste, auch an einem umgestürzten Stamm und mit der Kettensäge.</summary>
    private async Task WorldCraftSaw(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        // Stufen: hinten gesägt (Eiche, Birke, Nussbaum), vorne geschält (Eiche, Akazie), rechts daneben die ganzen
        var shapes = new List<(BlockPos At, ushort Id, byte[] Bits)>();
        ushort[] woods = [BlockIds.Log, BlockIds.BirchLog, BlockIds.WalnutLog];
        for (int w = 0; w < woods.Length; w++)
            for (int k = 0; k < 4; k++)
            {
                int left = 11 - 3 * k;
                shapes.Add((P(-7 + k * 2, 0, -5 - w * 2), LaidLogs.Worked(LaidLogs.Laid(woods[w], LaidLogs.AlongX)), LaidLogs.Rest(LaidLogs.AlongX, left, true, 2)));
                shapes.Add((P(1 + k * 2, 0, -5 - w * 2), LaidLogs.Worked(Trees.Placed(woods[w])), LaidLogs.Rest(LaidLogs.Upright, left, true, 2)));
            }
        foreach (var (p, id, bits) in shapes) server.SetShapedForTest(p, id, bits);
        await Until(() => shapes.All(x => At(x.At) == x.Id), 5, "Reste liegen");
        await HighShot(s, "saege_01_reste_liegend", V(-4, 2.4, -1.5), V(-4, 0, -7), 1.2);
        await HighShot(s, "saege_02_reste_aufrecht", V(4, 2.4, -1.5), V(4, 0, -7), 1.2);

        feet = await BuildingSite(s);
        shapes.Clear();
        var b = new Dictionary<BlockPos, ushort>();
        ushort[] barked = [BlockIds.Log, BlockIds.AcaciaLog];
        for (int w = 0; w < barked.Length; w++)
            foreach (int axis in (int[])[LaidLogs.Upright, LaidLogs.AlongX, LaidLogs.AlongZ])
            {
                int z = -3 - w * 5 - axis * 3 / 2;
                byte[]? shape = null;
                for (int k = 1; k < LaidLogs.PeelStrokes; k++)
                {
                    shape = LaidLogs.NextPeel(shape, axis, -1, 1);
                    if (k % 2 == 1) shapes.Add((P(-5 + k, 0, z), LaidLogs.Worked(LaidLogs.Laid(barked[w], axis)), shape!));
                }
                b[P(-6, 0, z)] = LaidLogs.Laid(barked[w], axis);
                b[P(2, 0, z)] = LaidLogs.Laid(LaidLogs.Peeled(barked[w]), axis);
            }
        for (int i = 0; i < 4; i++) b[P(5 + i % 2, i / 2, -4)] = LaidLogs.Laid(LaidLogs.Peeled(barked[i % 2]), LaidLogs.AlongZ);
        await PutBlocks(s, b, "ganze und geschälte Stämme");
        foreach (var (p, id, bits) in shapes) server.SetShapedForTest(p, id, bits);
        await Until(() => shapes.All(x => At(x.At) == x.Id), 5, "angeschälte Stämme");
        await HighShot(s, "saege_03_schaelstufen", V(-1.5, 3, 0), V(-1.5, 0, -6), 1.2);
        await BuildingShot(s, "saege_04_schaelstufen_nah", V(-2, 0, 0), V(-2.2, 0.2, -4), 1);
        await BuildingShot(s, "saege_05_geschaelter_stapel", V(5.5, 0, -1), V(5.5, 0.9, -4), 1);

        // Sägen: Taste halten, zwölf Bretter
        feet = await BuildingSite(s);
        ushort board = Boards.OfLog(BlockIds.BirchLog), saw = Boards.SawOf(Metal.Copper);
        await PutBlocks(s, new() { [P(0, 0, -2)] = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ), [P(1, 0, -2)] = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongX) }, "Birken liegen");
        await HandTo(s, 0, new ItemStack(saw, 1));
        await BuildingShot(s, "saege_06_saege_vor_stamm", V(0, 0, -0.4), V(0, 0.6, -2), 0.8);
        await Until(() => s.Player.Target is { } t && t.Block == P(0, 0, -2), 3, "der Stamm ist im Blick");
        double from = Time.GetTicksMsec();
        RightMouse(true);
        foreach (int left in (int[])[11, 7, 3])
        {
            await Until(() => LaidLogs.IsWorked(At(P(0, 0, -2))) && LaidLogs.Left(s.Client.World.ShapeAt(P(0, 0, -2))) <= left, 4, $"noch {left} Bretter");
            await Seconds(0.1);
            Shot($"saege_07_saegen_{12 - left:00}");
        }
        await Until(() => At(P(0, 0, -2)) == BlockIds.Air, 4, "der Stamm ist zersägt");
        double took = (Time.GetTicksMsec() - from) / 1000;
        RightMouse(false);
        await Until(() => Loose(s, board) == Boards.PerLog, 2, "zwölf Bretter");
        Note($"Ein Birkenstamm mit der Kupfersäge: {took:0.0} s, {Loose(s, board)} Bretter, {ItemRegistry.Describe(s.Client.Inventory[0])}");
        if (took is < 3 or > 6.5) Fail($"ein Stamm dauert {took:0.0} s statt 4 bis 5");
        await Seconds(0.3);
        Shot("saege_08_zwoelf_bretter");

        // Kettensäge: bleibt angesetzt
        await HandTo(s, 0, new ItemStack(ItemIds.Chainsaw, 1));
        LookTo(s, V(1, 0.6, -2));
        await Seconds(0.4);
        from = Time.GetTicksMsec();
        RightMouse(true);
        for (int i = 0; i < 3; i++)
        {
            await Seconds(0.35);
            Shot($"saege_09_kettensaege_{i}");
        }
        await Until(() => At(P(1, 0, -2)) == BlockIds.Air, 5, "die Kettensäge zersägt den Stamm");
        took = (Time.GetTicksMsec() - from) / 1000;
        RightMouse(false);
        Note($"Ein Birkenstamm mit der Kettensäge: {took:0.0} s");

        // Vom Rand aus und von oben: Der Stamm schrumpft unter dem Fadenkreuz weg, die Arbeit geht trotzdem zu Ende
        await PutBlocks(s, new() { [P(0, 0, -2)] = LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ), [P(2, 0, -1)] = LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongX) }, "zwei Eichen");
        await HandTo(s, 0, new ItemStack(saw, 1));
        await BuildingShot(s, "saege_09_rand_vorher", V(0, 0, -0.2), V(-0.42, 0.6, -1.5), 0.5);
        RightMouse(true);
        await Until(() => LaidLogs.IsWorked(At(P(0, 0, -2))) && LaidLogs.Left(s.Client.World.ShapeAt(P(0, 0, -2))) <= 6, 5, "vom Rand aus halb zersägt");
        Shot("saege_09_rand_halb");
        await Until(() => At(P(0, 0, -2)) == BlockIds.Air, 5, "vom Rand aus ganz zersägt");
        RightMouse(false);
        await HandTo(s, 0, new ItemStack(ItemIds.StoneAxe, 1));
        await BuildingShot(s, "saege_09_oben_vorher", V(2, 0, 0.1), V(2, 1, -0.75), 0.5);
        RightMouse(true);
        await Until(() => LaidLogs.IsWorked(At(P(2, 0, -1))) && LaidLogs.Left(s.Client.World.ShapeAt(P(2, 0, -1))) <= 6, 5, "von oben halb gehackt");
        Shot("saege_09_oben_halb");
        await Until(() => At(P(2, 0, -1)) == BlockIds.Air, 5, "von oben ganz gehackt");
        RightMouse(false);

        // Schälen: drei Sekunden, der Stamm bleibt liegen; danach ein umgestürzter Stamm aus dem Wald
        server.ClearInventoryForTest("Probe");
        int fallen = Enumerable.Range(0, WildWood.Count).First(i => WildWood.Look(i).Drop == BlockIds.Log);
        await PutBlocks(s, new() { [P(0, 0, -2)] = LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongX), [P(3, 0, -2)] = BlockIds.FallenLogOf(fallen, false, true), [P(4, 0, -2)] = BlockIds.FallenLogOf(fallen, false, true) }, "Eichen liegen");
        await HandTo(s, 0, new ItemStack(ItemIds.FlintKnife, 1));
        await BuildingShot(s, "saege_10_messer_vor_stamm", V(0, 0, -0.4), V(0, 0.6, -2), 0.8);
        from = Time.GetTicksMsec();
        RightMouse(true);
        foreach (int stage in (int[])[1, 3, 5])
        {
            await Until(() => LaidLogs.PeelStage(s.Client.World.ShapeAt(P(0, 0, -2))) >= stage, 3, $"Zug {stage}");
            await Seconds(0.1);
            Shot($"saege_11_schaelen_{stage}");
        }
        await Until(() => LaidLogs.IsPeeled(At(P(0, 0, -2))), 3, "geschält");
        took = (Time.GetTicksMsec() - from) / 1000;
        await Seconds(0.6);
        RightMouse(false);
        Note($"Einen Eichenstamm schälen: {took:0.0} s, {Loose(s, ItemIds.OakBark)} Rinde");
        if (took is < 2.3 or > 4.2) Fail($"schälen dauert {took:0.0} s statt 3");
        if (Loose(s, ItemIds.OakBark) != Tanning.BarkPerLog) Fail($"{Loose(s, ItemIds.OakBark)} Rinde statt {Tanning.BarkPerLog}");
        Shot("saege_12_geschaelt_mit_rinde");
        await BuildingShot(s, "saege_13_umgestuerzt", V(3.5, 0, 0), V(3.5, 0.4, -2.2), 0.6);
        LookTo(s, V(3, 0.5, -2));
        await Seconds(0.3);
        RightMouse(true);
        await Until(() => LaidLogs.IsPeeled(At(P(3, 0, -2))), 5, "auch der umgestürzte Stamm");
        RightMouse(false);
        await Seconds(0.3);
        Shot("saege_14_umgestuerzt_geschaelt");
        await HandTo(s, 0, new ItemStack(LaidLogs.Peeled(BlockIds.Log), 3));
        await BuildingShot(s, "saege_15_geschaelter_stamm_in_der_hand", V(-3, 0, 0), V(-3, 0.6, -3), 0.6);
        await BuildingSite(s);
    }

    /// <summary>Klumpen, Fisch, Brot und Haut am Boden und auf dem Tisch bearbeiten.</summary>
    private async Task WorldCraftGround(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ItemStack[] On(BlockPos p) => s.Client.Displays.TryGetValue(p, out var shown) ? shown : [];
        ItemStack One(ushort id) => new(id, 1);
        async Task Lay(BlockPos p, params ItemStack[] items)
        {
            await PutBlocks(s, new() { [p] = BlockIds.GroundStorage }, "Ablage");
            for (int i = 0; i < items.Length; i++) server.PutInContainerForTest(p, i, items[i]);
            await Until(() => On(p).Count(x => !x.IsEmpty) >= items.Count(x => !x.IsEmpty), 3, "es liegt da");
        }

        // Jede Stufe nebeneinander: links ganz, nach rechts immer weiter
        var floor = new Dictionary<BlockPos, ushort>();
        for (int x = -6; x <= 6; x++)
            for (int z = -9; z <= 1; z++) floor[P(x, -1, z)] = z is -4 or -5 ? BlockIds.Planks : BlockIds.Stone;
        await PutBlocks(s, floor, "Boden");
        ushort malachite = OreLumps.Of(Minerals.Block(OreVariant.Malachite, OreGrade.Rich)), pike = Fishes.ItemOf(FishKind.Pike);
        (ushort Item, int Z)[] rows = [(malachite, -2), (CrystalOres.Of(0, OreGrade.Rich), -3), (pike, -4), (ItemIds.Loaf, -5), (ItemIds.SoakedHide, -6)];
        foreach (var (item, z) in rows)
        {
            var task = GroundWork.For(item)!;
            int need = task.Strokes(ItemRegistry.Tool(task.Tool == ToolKind.Hammer ? ItemIds.WoodMallet : ItemIds.FlintKnife)!);
            int[] stages = need > 5 ? [0, 2, 4, 6] : [.. Enumerable.Range(0, need)];
            for (int i = 0; i < stages.Length; i++)
            {
                var p = P(-3 + i, 0, z);
                await Lay(p, One(item));
                if (stages[i] > 0) server.SetGroundWorkForTest(p, new GroundWork.Progress(0, item, stages[i], need));
            }
        }
        await Seconds(0.6);
        await HighShot(s, "boden_01_alle_stufen", V(-1.5, 2, 0.6), V(-1.6, 0, -4), 1.2);
        foreach (var (item, z) in rows)
            await BuildingShot(s, $"boden_02_{ItemRegistry.Get(item).Key}", V(-2, 0, z + 1.5), V(-2.1, -0.1, z - 0.15), 0.7);

        // Klumpen hinlegen, vier Stück; Klöpfel halten, einer nach dem anderen
        feet = await BuildingSite(s);
        floor = [];
        for (int x = -4; x <= 4; x++)
            for (int z = -5; z <= 1; z++) floor[P(x, -1, z)] = x == 3 ? BlockIds.Dirt : BlockIds.Stone;
        await PutBlocks(s, floor, "Pflaster");
        await HandTo(s, 0, new ItemStack(malachite, 4));
        await BuildingShot(s, "boden_03_klumpen_in_der_hand", V(0, 0, 0), V(0, -0.1, -1.6), 0.5);
        ShiftKey(true);
        await Seconds(0.15);
        for (int i = 0; i < 4; i++)
        {
            await RightClickOnce();
            await Seconds(0.35);
        }
        ShiftKey(false);
        var heap = s.Client.Displays.Keys.FirstOrDefault(p => On(p).Any(x => x.Id == malachite));
        if (On(heap).Where(x => x.Id == malachite).Sum(x => x.Count) != 4) Fail($"vier Klumpen liegen nicht beisammen: {string.Join(", ", On(heap))}");
        await HandTo(s, 0, One(ItemIds.WoodMallet));
        LookTo(s, new Vec3d(heap.X + 0.5, heap.Y, heap.Z + 0.5));
        await Seconds(0.3);
        Shot("boden_04_vier_klumpen");
        double from = Time.GetTicksMsec();
        RightMouse(true);
        await Until(() => GroundWork.Progress.Read(On(heap)) is not null, 2, "der erste Schlag reißt ihn auf");
        Shot("boden_05_erster_schlag");
        await Until(() => On(heap).Take(ContainerRules.GroundSlots).Sum(x => x.Count) == 3, 2, "der erste ist entzwei");
        Shot("boden_06_brocken_springen");
        await Until(() => s.Client.World.GetBlock(heap) == BlockIds.Air, 6, "alle vier, ohne die Taste loszulassen");
        double took = (Time.GetTicksMsec() - from) / 1000;
        RightMouse(false);
        int per = OreLumps.Chunks(malachite).Count;
        await Until(() => Loose(s, ItemIds.MalachiteChunk) == 4 * per, 3, "alle Brocken da");
        Note($"Vier Klumpen mit dem Holzklöpfel: {took:0.0} s, {4 * per} Brocken, {ItemRegistry.Describe(s.Client.Inventory[0])}");
        await Seconds(0.4);
        Shot("boden_07_brocken_liegen");

        // Auf Erde gibt der Boden nach
        await Lay(P(3, 0, -2), One(malachite));
        await BuildingShot(s, "boden_08_auf_erde", V(3, 0, -0.5), V(3, 0, -2.2), 0.5);
        RightMouse(true);
        await Seconds(1.6);
        RightMouse(false);
        if (GroundWork.Progress.Read(On(P(3, 0, -2))) is not null || On(P(3, 0, -2)).Length == 0) Fail("auf Erde darf der Klumpen nicht zerspringen");

        // Fisch auf dem Tisch
        server.ClearInventoryForTest("Probe");
        await PutBlocks(s, new() { [P(-2, 0, -2)] = Furniture.WoodTable, [P(-3, 0, -2)] = Furniture.WoodTable }, "Tisch");
        await HandTo(s, 0, new ItemStack(pike, 1, 0, FishItems.Huge));
        await BuildingShot(s, "boden_09_vor_dem_tisch", V(-2, 0, -0.4), V(-2.2, 1, -2.2), 0.5);
        ShiftKey(true);
        await Seconds(0.15);
        await RightClickOnce();
        await Seconds(0.4);
        ShiftKey(false);
        var table = P(-2, 1, -2);
        await Until(() => On(table).Any(x => x.Id == pike), 3, "der Hecht liegt auf dem Tisch");
        await HandTo(s, 0, One(ItemIds.FlintKnife));
        LookTo(s, new Vec3d(table.X + 0.3, table.Y + 0.05, table.Z + 0.3));
        await Seconds(0.3);
        RightMouse(true);
        await Until(() => GroundWork.Progress.Read(On(table)) is { Done: 2 }, 3, "zwei Schnitte");
        Shot("boden_10_hecht_halb");
        await Until(() => On(table).Any(x => x.Id == ItemIds.RawFillet), 3, "Filets");
        RightMouse(false);
        await Seconds(0.5);
        Shot("boden_11_filets_und_graeten");
        if (!On(table).Any(x => x.Id == ItemIds.FishBones)) Fail("die Gräten fehlen");

        // Haut schaben und Brot schneiden, gehalten und beobachtet
        await Lay(P(0, 0, -3), One(ItemIds.SoakedHide));
        await BuildingShot(s, "boden_12_haut", V(0, 0, -1.6), V(-0.2, 0, -3.2), 0.5);
        RightMouse(true);
        from = Time.GetTicksMsec();
        for (int i = 0; i < 3; i++)
        {
            await Seconds(0.9);
            Shot($"boden_13_schaben_{i}");
        }
        await Until(() => On(P(0, 0, -3)).Any(x => x.Id == ItemIds.ScrapedHide), 4, "geschabt");
        Note($"Eine Haut schaben: {(Time.GetTicksMsec() - from) / 1000:0.0} s");
        RightMouse(false);
        Shot("boden_14_geschabt");
        await Lay(P(1, 0, -3), One(ItemIds.Loaf), One(ItemIds.Loaf));
        await BuildingShot(s, "boden_15_brot", V(1, 0, -1.6), V(0.8, 0, -3.2), 0.5);
        RightMouse(true);
        await Until(() => GroundWork.Progress.Read(On(P(1, 0, -3))) is { Done: 2 }, 3, "zwei Schnitte im Brot");
        Shot("boden_16_brot_halb");
        await Until(() => On(P(1, 0, -3)).Count(x => x.Id == ItemIds.BreadSlice) == 2, 5, "beide Laibe in Scheiben");
        RightMouse(false);
        await Seconds(0.3);
        Shot("boden_17_scheiben");
        await BuildingSite(s);
    }

    /// <summary>Arbeit am Haufen: Vom Stapel Erzklumpen kommt einer nach dem anderen dran, auf dem Stapel Tücher wird das oberste gewrungen.</summary>
    private async Task WorldCraftHeaps(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ItemStack[] On(BlockPos p) => s.Client.Displays.TryGetValue(p, out var shown) ? shown : [];
        var floor = new Dictionary<BlockPos, ushort>();
        for (int x = -4; x <= 4; x++)
            for (int z = -5; z <= 1; z++) floor[P(x, -1, z)] = BlockIds.Stone;
        await PutBlocks(s, floor, "Pflaster");
        ushort malachite = OreLumps.Of(Minerals.Block(OreVariant.Malachite, OreGrade.Rich));
        int full = GroundPiles.PileSize(malachite), linen = GroundPiles.PileSize(ItemIds.Linen);
        BlockPos big = P(-2, 0, -3), small = P(0, 0, -3), cloths = P(2, 0, -3);
        await Lay(s, (big, 0, [new(malachite, full)]), (small, 0, [new(malachite, 5)]), (cloths, 0, [new(ItemIds.Linen, linen / 2)]));
        await BuildingShot(s, "haufen_01_liegt", V(0, 0, -0.6), V(0, 0.2, -3), 1);

        async Task Work(BlockPos at, string name, Func<bool> done, double height)
        {
            await BuildingShot(s, $"haufen_{name}_davor", V(at.X - feet.X, 0, -1.5), V(at.X - feet.X, height, -3), 0.4);
            RightMouse(true);
            await Until(() => GroundWork.Progress.Read(On(at)) is not null, 3, name + ": das oberste Stück ist in Arbeit");
            await Seconds(0.25);
            Shot($"haufen_{name}_arbeit");
            await Until(done, 12, name + ": das erste ist fertig");
            RightMouse(false);
            await Seconds(0.4);
            Shot($"haufen_{name}_danach");
        }
        await HandTo(s, 0, new ItemStack(ItemIds.WoodMallet, 1));
        await Work(big, "02_voll", () => On(big).Take(ContainerRules.GroundSlots).Sum(x => x.Count) < full, 0.15);
        await Work(small, "03_klein", () => On(small).Take(ContainerRules.GroundSlots).Sum(x => x.Count) < 5, 0.15);
        server.SetSatietyForTest("Probe", 300);
        await HandTo(s, 0, new ItemStack(ItemIds.Quark, 8));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Salt, 20));
        await Work(cloths, "04_tuch", () => Loose(s, ItemIds.CheeseYoung) > 0 || s.Client.Inventory.CountOf(ItemIds.CheeseYoung) > 0, 0.4);
        if (On(cloths).Where(x => x.Id == ItemIds.Linen).Sum(x => x.Count) != linen / 2) Fail($"alle Tücher liegen wieder auf dem Stapel: {string.Join(", ", On(cloths))}");
        await BuildingSite(s);
    }

    private static void LookTo(GameSession s, Vec3d to)
    {
        var from = s.Player.WorldPosition;
        double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }

    private async Task WorldCraftPages(GameSession s)
    {
        s.OpenLexicon("guide:herstellen");
        await Seconds(1);
        Shot("holz_20_lexikon_herstellen");
        s.OpenLexicon($"item:{ItemIds.Firewood}");
        await Seconds(1);
        Shot("holz_21_lexikon_feuerholz");
        s.OpenLexicon($"item:{ItemIds.BreadSlice}");
        await Seconds(1);
        Shot("holz_22_lexikon_scheiben");
        s.OpenLexicon($"item:{ItemIds.OakBark}");
        await Seconds(1);
        Shot("holz_23_lexikon_rinde");
        s.OpenLexicon($"item:{BlockIds.BirchLog}");
        await Seconds(1);
        Shot("holz_24_lexikon_birkenstamm");
        s.OpenLexicon($"item:{LaidLogs.Peeled(BlockIds.Log)}");
        await Seconds(1);
        Shot("holz_25_lexikon_geschaelt");
        s.CloseLexicon();
        await Seconds(0.3);
    }
}
