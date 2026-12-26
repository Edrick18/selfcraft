using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Volle Felder in Truhe und Gepäck; Dinge am Boden: Haufen aller Formen, Angelehntes, Lampen, Türme; mit Tasten und Maus gelegt und genommen; und was ein volles Lager kostet.</summary>
public partial class Probe
{
    private async Task PilesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        await FullStacks(s, feet);
        await PileKinds(s, feet);
        await PilesByHand(s, feet);
        await PileStore(s, feet);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    /// <summary>
    /// Barren, Bleche, Ziegel, Kettenringe und Plättchen in wahrer Größe: einzeln, zu mehreren und so viele, wie auf eine Stelle gehen, bei Ringen und Plättchen dazu
    /// der Haufen aus einer älteren Welt. Danach eine alte Truhe mit reicher Beute, aufgefüllt bis ins letzte Feld und auf einmal ausgeräumt.
    /// </summary>
    private async Task PileSizes(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        ItemStack[] Heap(ushort id, int count) => [new(id, count)];
        ItemStack[] Each(ushort id, int slots) => [.. Enumerable.Repeat(new ItemStack(id, 1), slots)];
        ushort bar = Metals.Ingot(Metal.Copper), rings = ArmorParts.ChainRings(Metal.Iron), plates = ArmorParts.Platelets(Metal.Steel);
        (string Name, ItemStack[][] Row)[] rows =
        [
            ("barren", [Heap(bar, 1), Heap(bar, 12), Heap(bar, GroundPiles.PileSize(bar))]),
            ("bleche", [Heap(ItemIds.CopperPlate, 1), Heap(ItemIds.CopperPlate, 6), Heap(ItemIds.CopperPlate, GroundPiles.PileSize(ItemIds.CopperPlate))]),
            ("ziegel", [Heap(ItemIds.Brick, 1), Heap(ItemIds.Brick, 10), Heap(ItemIds.Brick, GroundPiles.PileSize(ItemIds.Brick))]),
            ("ringe", [Each(rings, 1), Each(rings, 4), Heap(rings, 64)]),
            ("plaettchen", [Each(plates, 1), Each(plates, 4), Heap(plates, 64)]),
        ];
        var places = rows.SelectMany((r, i) => r.Row.Select((items, k) => (At: feet.Offset(-6 + 4 * (i % 3) + k, 0, -3 - 3 * (i / 3)), (ushort)0, items))).ToArray();
        await Lay(s, places);
        s.Hud.Visible = false;
        for (int i = 0; i < rows.Length; i++)
        {
            var at = places[i * 3 + 1].At.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.2, 1.6, 2.4)), s.Renderer.ToLocal(at + new Vec3d(0, -0.2, 0))), $"groesse_{i + 1}_{rows[i].Name}", 52, 0.3);
        }
        s.Hud.Visible = true;
        server.SetBlocks([.. places.Select(p => (p.At, BlockIds.Air))]);

        var chest = feet.Offset(0, 0, -3);
        var found = Loot.ItemsOf(Epoch.Industry, true);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
        server.SetBlocks([(chest, RuinChests.Id(Epoch.Industry, true))]);
        await Until(() => RuinChests.Is(s.Client.World.GetBlock(chest)), 5, "die alte Truhe steht");
        LookFrom(s, Spot(feet, 0, 0, -0.6), Spot(feet, 0, 0.4, -3));
        s.Client.UseBlock(chest);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.Chest } c && c.Slots.Any(x => !x.IsEmpty), 5, "die alte Truhe ist offen");
        await Seconds(0.8);
        Shot("beute_1_gefunden");
        if (s.Client.Container!.Slots.Any(x => !x.IsEmpty && x.Count > ItemRegistry.MaxStack(x.Id))) Fail("In der alten Truhe liegt mehr in einem Feld, als hineinpasst");
        var slots = s.Client.Container.Slots.ToArray();
        s.SetInventoryOpen(false); // aufgefüllt wird sie geschlossen: Was der Server so hineinlegt, zeigt ein offenes Fenster nicht
        await Until(() => s.Client.Container is null, 3, "die alte Truhe ist zu");
        int next = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty) continue;
            ushort id = found[next++ % found.Count];
            server.PutInContainerForTest(chest, i, new ItemStack(id, ItemRegistry.MaxStack(id)));
        }
        s.Client.UseBlock(chest);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Slots.All(x => !x.IsEmpty), 5, "jedes Feld ist voll");
        await Seconds(0.8);
        Shot("beute_2_voll");
        int all = s.Client.Container.Slots.Sum(x => x.Count);
        for (int i = 0; i < s.Client.Container.Slots.Length; i++) s.Client.ClickSlot(SlotArea.Container, i, 2);
        await Until(() => s.Client.Container is { } c && c.Slots.Sum(x => x.Count) + s.Client.Inventory.Snapshot().Where(x => found.Contains(x.Id)).Sum(x => x.Count) == all && c.Slots.Any(x => x.IsEmpty), 5, "ausgeräumt, nichts fehlt");
        await Seconds(0.4);
        Shot("beute_3_ausgeraeumt");
        s.SetInventoryOpen(false);
        server.SetBlocks([(chest, BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
        await Seconds(0.5);
    }

    /// <summary>
    /// So viele Stück an einer Stelle liegen, so viele sieht man: ein Laib, mit dem Messer geschnitten, dann Scheiben, Filets und Käse zu mehreren in einem Feld und
    /// die Haufen mit wenigen und vielen Stück. Nur auf Wunsch (Schritt „AblageLook“).
    /// </summary>
    private async Task AblageLook(GameSession s)
    {
        var feet = await CleanGround(s);
        WearPacks(s);
        var loaf = feet.Offset(0, 0, -3);
        await Lay(s, (loaf, BlockIds.GroundStorage, [new(ItemIds.Loaf, 1)]));
        await HandTo(s, 0, new ItemStack(ItemIds.FlintKnife, 1));
        s.Client.SelectSlot(0);
        LookFrom(s, Spot(feet, 0, 0, -1.6), Spot(feet, -0.25, 0.1, -3.25));
        await Seconds(0.4);
        RightMouse(true);
        await Until(() => s.Client.Displays.TryGetValue(loaf, out var there) && there.Take(ContainerRules.GroundSlots).Any(x => x.Id == ItemIds.BreadSlice && x.Count == 4), 8, "der Laib ist geschnitten");
        RightMouse(false);
        s.Hud.Visible = false;
        await Closeup(s, () => (s.Renderer.ToLocal(loaf.Center + new Vec3d(0, 1.1, 1.0)), s.Renderer.ToLocal(loaf.Center + new Vec3d(-0.1, -0.45, -0.15))), "ablage_0_laib_geschnitten", 45, 0.4);
        s.Server!.SetBlocks([(loaf, BlockIds.Air)]);

        ItemStack[] Of(ushort id, int count) => [new(id, count)];
        (string Name, ItemStack[][] Row)[] rows =
        [
            ("scheiben", [[.. Enumerable.Repeat(new ItemStack(ItemIds.BreadSlice, 1), 4)], Of(ItemIds.BreadSlice, 4), [new(ItemIds.BreadSlice, 4), new(ItemIds.Bread, 1)]]),
            ("filets", [Of(ItemIds.RawFillet, 3), Of(ItemIds.RawFillet, 7), Of(ItemIds.RawFillet, 13)]),
            ("kaese", [Of(ItemIds.CheeseYoung, 4), [new(ItemIds.CheeseYoung, 4), new(ItemIds.Linen, 1)], [new(ItemIds.RawFillet, 13), new(ItemIds.Bread, 1), new(ItemIds.RawFillet, 5)]]),
            ("glas", [Of(ItemIds.Glass, 1), Of(ItemIds.Glass, 4), Of(ItemIds.Glass, 16)]),
            ("flaches", [Of(ItemIds.CopperPlate, 3), Of(ItemIds.Leather, 5), Of(ItemIds.Linen, 18)]),
            ("kohle", [Of(ItemIds.Charcoal, 1), Of(ItemIds.Charcoal, 4), Of(ItemIds.Charcoal, 16)]),
            ("brocken", [Of(ItemIds.StoneChunk, 3), Of(ItemIds.StoneChunk, 12), Of(ItemIds.ClayBall, 12)]),
            ("stangen", [Of(ItemIds.ReedStalk, 5), Of(ItemIds.BambooStakes, 6), Of(ItemIds.Stick, 5)]),
            ("ziegel", [Of(ItemIds.Brick, 5), Of(ItemIds.RoofTile, 11), Of(ItemIds.WoodShingle, 7)]),
            ("barren", [Of(Metals.Ingot(Metal.Copper), 11), Of(ItemIds.PeatPiece, 7), Of(ItemIds.CastIronPipe, 6)]),
            ("rollen", [Of(ItemIds.Cordage, 8), Of(ItemIds.Beeswax, 5), Of(ItemIds.Honeycomb, 3)]),
            ("bretter", [Of(ItemIds.Board0, 7), Of(ItemIds.Gear, 9), Of(ItemIds.CopperNugget, 11)]),
        ];
        var places = rows.SelectMany((r, i) => r.Row.Select((items, k) => (At: feet.Offset((i % 2 == 0 ? -4 : 4) + 2 * (k - 1), 0, -2 - 2 * (i / 2)), (ushort)0, items))).ToArray();
        await Lay(s, places);
        for (int i = 0; i < rows.Length; i++)
        {
            var at = places[i * 3 + 1].At.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0, 2.1, 1.6)), s.Renderer.ToLocal(at + new Vec3d(0, -0.35, 0))), $"ablage_{i + 1}_{rows[i].Name}", 52, 0.3);
        }
        s.Hud.Visible = true;
        s.Server.SetBlocks([.. places.Select(p => (p.At, BlockIds.Air))]);
        await Seconds(0.5);
    }

    /// <summary>
    /// Truhe und Gepäck mit vollen Feldern verschiedener Dinge. Ein Stapel aus einer älteren Welt, größer als heute erlaubt, geht mit der Maus ganz an den Zeiger und ganz
    /// in ein anderes Feld.
    /// </summary>
    private async Task FullStacks(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var ui = s.InventoryScreen;
        WearPacks(s);
        ItemStack Full(ushort id) => new(id, ItemRegistry.MaxStack(id));
        ushort[] carried = [ItemIds.Firewood, BlockIds.Log, BlockIds.Planks, ItemIds.Board0, ItemIds.Stick, Metals.Ingot(Metal.Copper), ItemIds.CopperPlate, ItemIds.Gear, ItemIds.Brick];
        ushort[] stored = [ItemIds.Hide, ItemIds.Leather, ItemIds.Linen, ItemIds.PeatPiece, ItemIds.Bowl, ItemIds.CookingPot, ItemIds.Bucket, ItemIds.Honeycomb, BlockIds.Barrel, BlockIds.Stone, ItemIds.Flour, ItemIds.Bread];
        for (int i = 0; i < carried.Length; i++) server.SetSlotForTest("Probe", i, Full(carried[i]));
        var chest = feet.Offset(0, 0, -3);
        server.SetBlocks([(chest, BlockIds.Chest)]);
        await Until(() => s.Client.World.GetBlock(chest) == BlockIds.Chest, 5, "die Truhe steht");
        for (int i = 0; i < stored.Length; i++) server.PutInContainerForTest(chest, i, Full(stored[i]));
        var old = new ItemStack(ItemIds.Firewood, 64);
        server.PutInContainerForTest(chest, 12, old);
        LookFrom(s, Spot(feet, 0, 0, -0.6), Spot(feet, 0, 0.4, -3));
        s.Client.UseBlock(chest);
        await Until(() => ui.IsOpen && s.Client.Container is { Kind: ContainerKind.Chest } c && c.Slots[12] == old, 5, "die Truhe ist offen");
        await Seconds(0.8);
        Shot("stapel_01_voll");
        s.Client.ClickSlot(SlotArea.Container, 12, 0);
        await Until(() => s.Client.Cursor == old, 3, "der alte Stapel hängt ganz am Mauszeiger");
        await Seconds(0.4);
        Shot("stapel_02_genommen");
        s.Client.ClickSlot(SlotArea.Container, 14, 0);
        await Until(() => s.Client.Cursor.IsEmpty && s.Client.Container!.Slots[14] == old, 3, "und liegt ganz im anderen Feld");
        await Seconds(0.4);
        Shot("stapel_03_abgelegt");
        s.SetInventoryOpen(false);
        server.SetBlocks([(chest, BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
    }

    /// <summary>Alles auf einmal hinstellen: je Stelle der Block (0 = der, der zum Inhalt gehört) und was darin liegt.</summary>
    private async Task Lay(GameSession s, params (BlockPos At, ushort Block, ItemStack[] Items)[] places)
    {
        var server = s.Server!;
        server.SetBlocks([.. places.Select(p => (p.At, p.Block != 0 ? p.Block : GroundPiles.BlockFor(p.Items)))]);
        await Until(() => places.All(p => s.Client.World.GetBlock(p.At) != BlockIds.Air), 8, "alles steht da");
        server.HoldForTest(() => // in einem Takt, sonst dauert jedes Stück einen
        {
            foreach (var (at, _, items) in places)
                for (int k = 0; k < items.Length; k++) server.PutInContainerForTest(at, k, items[k]);
        });
        await Until(() => places.All(p => s.DisplayView.PartsAt(p.At) > 0), 8, "alles ist zu sehen");
        await Seconds(0.3);
    }

    private async Task PileKinds(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        ushort copper = Metals.Ingot(Metal.Copper);
        ItemStack Tool(Metal metal, int kind) => new((ushort)(ItemIds.MetalTool0 + 7 * (int)metal + kind), 1);
        // Jede Zeile der Tabelle, voll und daneben angebrochen; hinten das Feuerholz
        (ushort Id, int Size)[] rows = [.. GroundHeaps.All.Select(h => (Id: h.Items[^1], h.Size)), (ItemIds.Firewood, FireRules.PileMax)];
        var pairs = rows.SelectMany((r, i) => new[] { r.Size, System.Math.Max(1, r.Size * 3 / 8) }.Select((n, k) => (At: feet.Offset(-9 + 3 * (i % 7) + k, 0, -3 - 2 * (i / 7)), Stack: new ItemStack(r.Id, n)))).ToArray();
        var wood = pairs.Where(p => p.Stack.Id == ItemIds.Firewood).ToArray();
        server.SetBlocks([.. wood.Select(p => (p.At, Piles.Block(p.Stack.Count)))]);
        foreach (var p in wood) server.PutInContainerForTest(p.At, 0, p.Stack);
        await Lay(s, [.. pairs.Except(wood).Select(p => (p.At, (ushort)0, new[] { p.Stack }))]);
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 2.6, 2.5), Spot(feet, 0, 0, -5.4));
        await Seconds(0.7);
        Shot("boden_01_alle");
        for (int i = 0; i < rows.Length; i += 2)
        {
            var at = pairs[i * 2].At.Center + new Vec3d(i % 7 == 6 ? 0.5 : 2, 0, 0);
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.3, 2, 2.9)), s.Renderer.ToLocal(at + new Vec3d(0, -0.2, 0))), $"boden_02_paar_{i / 2 + 1:00}", 52, 0.3);
        }
        server.SetBlocks([.. pairs.Select(p => (p.At, BlockIds.Air))]);
        await Seconds(0.5);

        // Was je Viertel oder allein liegt, und Haufen aus älteren Welten, die größer sind als heute
        ushort lump = OreLumps.All.First();
        ItemStack[] Four(ushort id) => [.. Enumerable.Repeat(new ItemStack(id, 1), 4)];
        ItemStack[][] others =
        [
            Four(ItemIds.Flour), Four(ItemIds.Wheat), [new(ItemIds.Hide, 1)], [new(ItemIds.ShapedStave, 1)], [new(ItemIds.Compost, 1)], [new(lump, 4)],
            [new(lump, 64)], [new(ItemIds.Flour, 64)], [new(ItemIds.Brick, 64)], [new(ItemIds.Hide, 16)], [new(ItemIds.Charcoal, 32)], [new(ItemIds.StoneChunk, 7)],
        ];
        var single = others.Select((x, i) => (At: feet.Offset(-5 + 2 * (i % 6), 0, -3 - 2 * (i / 6)), (ushort)0, x)).ToArray();
        await Lay(s, single);
        for (int i = 0; i < single.Length; i += 3)
        {
            var at = single[i + 1].At.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.3, 1.9, 3.1)), s.Renderer.ToLocal(at + new Vec3d(0, -0.15, 0))), $"boden_02_{(i < 6 ? "einzeln" : "aus_alten_welten")}_{i / 3 % 2 + 1}", 50, 0.3);
        }
        server.SetBlocks([.. single.Select(h => (h.At, BlockIds.Air))]);
        await Seconds(0.5);

        // eine Mauer im Norden: Angelehntes davor; daneben zu zweit und zu viert Liegendes, Lampen, ein Turm, ein Haufen auf dem Tisch
        var wall = Enumerable.Range(-6, 13).SelectMany(x => new[] { (feet.Offset(x, 0, -8), BlockIds.BrickWall), (feet.Offset(x, 1, -8), BlockIds.BrickWall) }).ToArray();
        var table = feet.Offset(4, 0, -4);
        server.SetBlocks([.. wall, (table, Furniture.StoneTable)]);
        await Until(() => s.Client.World.GetBlock(table) == Furniture.StoneTable, 5, "Mauer und Tisch");
        ushort lamp = Lamps.ByKey("copper_lamp").First, lantern = Lamps.ByKey("iron_lantern").First;
        ItemStack[][] leaning =
        [
            [new(ItemIds.FlintAxe, 1), new(ItemIds.MetalTool0, 1)], [Tool(Metal.Copper, 5), new(ItemIds.IronSpear, 1)], [new(ItemIds.RiderBow, 1), new(ItemIds.Crossbow, 1)],
            [new(1439, 1), new(1437, 1)], [new(ItemIds.Paddle, 1), new(ItemIds.FlintSpear, 1)],
        ];
        ItemStack[][] flat =
        [
            [new(ItemIds.FlintAxe, 1), new(ItemIds.MetalTool0, 1)], [new(ItemIds.Bread, 1), new(ItemIds.FlintKnife, 1), new(BlockIds.OilLamp, 1), new(ItemIds.Berries, 1)],
            [new(lamp, 1), ItemStack.Empty, ItemStack.Empty, new(ItemIds.LinenShirt, 1)], [new(ItemIds.TrawlNet, 1)], [ItemStack.Empty, ItemStack.Empty, new(lantern, 1), ItemStack.Empty],
        ];
        var things = leaning.Select((x, i) => (feet.Offset(-5 + 2 * i, 0, -7), GroundPiles.Leaning, x))
            .Concat(flat.Select((x, i) => (feet.Offset(-5 + 2 * i, 0, -4), (ushort)0, x)))
            .Append((table.Offset(0, 1, 0), (ushort)0, [new(ItemIds.Stick, 24)]))
            .Append((feet.Offset(6, 0, -4), (ushort)0, [new(ItemIds.Brick, 24)])).Append((feet.Offset(6, 1, -4), (ushort)0, [new(copper, 64)])).Append((feet.Offset(6, 2, -4), (ushort)0, [new(ItemIds.Bread, 2), new(lamp, 1)])).ToArray();
        await Lay(s, things);
        LookFrom(s, Spot(feet, 0, 0.6, 1), Spot(feet, 0, 0.5, -7));
        await Seconds(0.7);
        Shot("boden_03_wand_alle");
        async Task Near(string name, double x, double y, double z, double back) =>
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x + 0.4, y + 1.3, z + back)), s.Renderer.ToLocal(Spot(feet, x, y, z))), name, 48, 0.3);
        await Near("boden_04_lehnt_1", -4, 0.4, -7, 2.6);
        await Near("boden_04_lehnt_2", 0, 0.4, -7, 2.6);
        await Near("boden_04_lehnt_3", 3, 0.4, -7, 2.2);
        await Near("boden_05_liegt_1", -4, 0.1, -4, 2.2);
        await Near("boden_05_liegt_2", 0, 0.1, -4, 2.2);
        await Near("boden_05_tisch_turm", 5, 1, -4, 4);
        s.Client.SendChat("/zeit 23");
        await Seconds(1.2);
        await Near("boden_06_lampen_nachts", -2, 0.2, -4, 3.4);
        await Near("boden_06_laterne_nachts", 3, 0.2, -4, 2.4);
        await Near("boden_06_oellampe_nachts", -3, 0.1, -4, 1.7);
        s.Client.SendChat("/zeit 10");
        s.Hud.Visible = true;
        server.SetBlocks([.. things.Select(t => (t.Item1, BlockIds.Air)), .. wall.Select(w => (w.Item1, BlockIds.Air)), (table, BlockIds.Air)]);
        await Seconds(0.8);
    }

    /// <summary>Mit Tasten und Maus: hinlegen, dazulegen, viele mit Strg, einzeln und auf einmal aufnehmen, an die Wand lehnen.</summary>
    private async Task PilesByHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        ushort copper = Metals.Ingot(Metal.Copper);
        void Hold(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, ShiftPressed = down && key == Key.Shift, CtrlPressed = down && key == Key.Ctrl, Pressed = down });
        async Task Click(bool sneak, bool many = false)
        {
            if (sneak) Hold(Key.Shift, true);
            if (many) Hold(Key.Ctrl, true);
            await Seconds(0.2);
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Seconds(0.15);
            if (many) Hold(Key.Ctrl, false);
            if (sneak) Hold(Key.Shift, false);
            await Seconds(0.1);
        }
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(copper, 14));
        s.Client.SelectSlot(0);
        var spot = feet.Offset(0, 0, -3);
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0, -3));
        await Seconds(0.4);
        for (int i = 0; i < 3; i++) await Click(sneak: true);
        await Until(() => s.Client.Inventory[0].Count == 11 && s.Client.World.GetBlock(spot) == GroundPiles.From, 3, "drei Barren liegen");
        await Click(sneak: true, many: true);
        await Until(() => s.Client.Inventory[0].Count == 7 && s.Client.World.GetBlock(spot) == GroundPiles.From, 3, "mit Strg vier auf einmal");
        await Seconds(0.3);
        Shot("boden_07_hingelegt");
        await Click(sneak: false);
        await Until(() => s.Client.Inventory[0].Count == 8, 3, "einen genommen");
        s.Client.SelectSlot(5);
        await Click(sneak: true);
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.Air && s.Client.Inventory.CountOf(copper) == 14, 3, "der Rest auf einmal");

        // zwei Äxte an die Wand, jede auf die Seite, auf die man zeigt; dann die Wand weg
        var wall = feet.Offset(0, 0, -4);
        server.SetBlocks([(wall, BlockIds.BrickWall)]);
        await Until(() => s.Client.World.GetBlock(wall) == BlockIds.BrickWall, 3, "eine Wand");
        await HandTo(s, 1, new ItemStack(ItemIds.FlintAxe, 1));
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0.3, 0.6, -3.5));
        await Seconds(0.3);
        await Click(sneak: true);
        await Until(() => s.Client.World.GetBlock(spot) == GroundPiles.Leaning && s.Client.Displays.TryGetValue(spot, out var there) && there[1].Id == ItemIds.FlintAxe, 3, "die Axt lehnt rechts");
        await HandTo(s, 1, new ItemStack(ItemIds.MetalTool0, 1));
        await Click(sneak: true);
        await Until(() => s.Client.Displays.TryGetValue(spot, out var there) && there[0].Id == ItemIds.MetalTool0, 3, "die Spitzhacke daneben");
        await Seconds(0.3);
        Shot("boden_08_angelehnt");
        server.SetBlocks([(wall, BlockIds.Air), (spot, BlockIds.Air)]);
        await Seconds(0.4);
    }

    /// <summary>Ein Lager aus 384 Haufen auf einem halben Chunk: wie lange es dauert, bis es zu sehen ist, und was ein Bild dann kostet.</summary>
    private async Task PileStore(GameSession s, BlockPos feet)
    {
        ushort[] goods = [Metals.Ingot(Metal.Copper), ItemIds.Brick, ItemIds.Stick, ItemIds.Bone, ItemIds.Leather, ItemIds.StoneChunk, ItemIds.Lime, ItemIds.RoofTile, ItemIds.ReedStalk, ItemIds.CopperPlate, ItemIds.ClayBall, ItemIds.Charcoal];
        ushort[] even = [.. goods.Where(g => GroundPiles.CarriesMore([new(g, GroundPiles.PileSize(g))]))]; // nur darauf liegt noch etwas
        s.Hud.Visible = false;
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var stand = feet.Offset(0, 1, 3);
        s.Server!.SetBlocks([(stand, BlockIds.Granite)]);
        await Until(() => s.Client.World.GetBlock(stand) == BlockIds.Granite, 3, "ein Sockel zum Daraufstehen");
        LookFrom(s, Spot(feet, 0, 2, 3), Spot(feet, 0, 0.5, -8));
        await Seconds(1);
        var bare = await MeasureLoad(viewport, 2);
        var places = new List<(BlockPos, ushort, ItemStack[])>();
        for (int i = 0; i < 384; i++)
        {
            ushort id = i < 192 ? even[i % 16 % even.Length] : goods[i % 16 * 3 / 4];
            places.Add((feet.Offset(-8 + i % 16, i / 192, -3 - i / 16 % 12), 0, [new(id, GroundPiles.PileSize(id))]));
        }
        ulong from = Time.GetTicksMsec();
        await Lay(s, [.. places]);
        Note($"  384 Haufen: nach {(Time.GetTicksMsec() - from) / 1000.0 - 0.3:0.0} s zu sehen");
        await Seconds(0.5);
        var full = await MeasureLoad(viewport, 2);
        Note($"  leer: {bare}");
        Note($"  384 Haufen: {full}");
        Shot("boden_09_lager");
        if (full.Mean - bare.Mean > 4) Fail($"das Lager kostet {full.Mean - bare.Mean:0.0} ms je Bild");
        await StoreArrives(s, feet, "am Tag", [.. places.Select(p => p.Item1)]);
        // mit Fackeln ringsum ist es an jeder Stelle anders hell, und jeder Haufen braucht sein eigenes Netz
        (BlockPos, ushort)[] torches = [.. Enumerable.Range(0, 5).SelectMany(i => ((int X, int Z)[])[(-8 + i * 4, -2), (-8 + i * 4, -15)]).Select(t => (feet.Offset(t.X, 0, t.Z), BlockIds.Torch))];
        s.Server!.SetBlocks(torches);
        await Seconds(1);
        await StoreArrives(s, feet, "mit Fackeln", [.. places.Select(p => p.Item1)]);
        LookFrom(s, Spot(feet, 0, 2, 3), Spot(feet, 0, 0.5, -8));
        await Seconds(0.5);
        Shot("boden_09_lager_geladen");
        s.Server!.SetBlocks([.. torches.Select(t => (t.Item1, BlockIds.Air))]);
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        s.Server!.SetBlocks([.. places.Select(p => (p.Item1, BlockIds.Air)), (stand, BlockIds.Air)]);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1, -5));
        s.Hud.Visible = true;
        await Seconds(0.8);
    }

    /// <summary>
    /// Nachgestelltes Laden: Die Chunks mit dem Lager und ihre Nachbarn verschwinden beim Client, der Zeichner vergisst alles und erfährt wie beim Anmelden zuerst,
    /// was wo liegt. Dann kommen die Blöcke wieder. Gemessen wird, wie lange nach ihnen der letzte Haufen erscheint.
    /// </summary>
    private async Task StoreArrives(GameSession s, BlockPos feet, string how, BlockPos[] places)
    {
        var world = s.Client.World;
        var own = places.Select(p => p.Chunk).Distinct().ToList();
        var away = own.SelectMany(c => Enumerable.Range(0, 27).Select(i => c.Offset(i % 3 - 1, i / 9 - 1, i / 3 % 3 - 1))).Distinct().Select(world.GetChunk).OfType<Chunk>().ToList();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 40; i++) LightRegion.At(world, places[i * 9].X, places[i * 9].Y, places[i * 9].Z);
        double each = clock.Elapsed.TotalMilliseconds / 40;
        foreach (var c in away)
        {
            world.RemoveChunk(c.Pos);
            s.Renderer.OnChunkUnloaded(c.Pos);
        }
        s.DisplayView.ForgetForProbe();
        await Seconds(1);
        if (places.Any(p => s.DisplayView.PartsAt(p) > 0)) Fail($"Lager {how}: Haufen ohne Blöcke");
        foreach (var c in away)
        {
            world.PutChunk(c);
            s.Renderer.OnChunkLoaded(c.Pos);
        }
        LookFrom(s, Spot(feet, 0, 2, 3), Spot(feet, 0, 0.5, -8));
        clock.Restart();
        double blocks = 0, slowest = 0, last = 0;
        int frames = 0;
        while (places.Any(p => s.DisplayView.PartsAt(p) == 0) || blocks == 0)
        {
            await Frame();
            double now = clock.Elapsed.TotalSeconds;
            if (blocks == 0 && own.All(s.Renderer.IsMeshed)) blocks = now;
            else if (blocks > 0) (slowest, frames) = (Math.Max(slowest, now - last), frames + 1);
            last = now;
            if (now > 30) throw new Exception($"Lager {how}: nach 30 s fehlen {places.Count(p => s.DisplayView.PartsAt(p) == 0)} Haufen");
        }
        double wait = clock.Elapsed.TotalSeconds - blocks;
        Note($"  Lager geladen, {how}: Blöcke nach {blocks:0.00} s, alle {places.Length} Haufen {wait:0.00} s später ({frames} Bilder, langsamstes {slowest * 1000:0} ms); Licht einzeln gerechnet: {each:0.00} ms je Haufen und Runde");
        if (wait > 1) Fail($"Lager {how}: Die Haufen kommen {wait:0.0} s nach den Blöcken");
    }
}
