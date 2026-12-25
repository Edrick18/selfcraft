using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Dinge am Boden: Haufen aller Formen, Angelehntes, Lampen, Türme; mit Tasten und Maus gelegt und genommen; und was ein volles Lager kostet.</summary>
public partial class Probe
{
    private async Task PilesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        await PileKinds(s, feet);
        await PilesByHand(s, feet);
        await PileStore(s, feet);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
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
        ItemStack[] rows =
        [
            new(copper, 5), new(copper, 37), new(Metals.Ingot(Metal.Bronze), 64), new(ItemIds.Brick, 64), new(ItemIds.RoofTile, 40), new(ItemIds.SlatePlate, 64),
            new(ItemIds.Stick, 30), new(ItemIds.Bone, 40), new(ItemIds.BambooStakes, 64), new(ItemIds.ReedStalk, 64), new(ItemIds.BowStave, 13), new(ItemIds.CastIronPipe, 16),
            new(ItemIds.Leather, 20), new(ItemIds.Hide, 12), new(ItemIds.Linen, 32), new(ItemIds.CopperPlate, 24), new(ItemIds.Glass, 32), new(ItemIds.Cordage, 22),
            new(ItemIds.Charcoal, 20), new(ItemIds.StoneChunk, 64), new(ItemIds.CopperNugget, 40), new(ItemIds.ClayBall, 36), new(ItemIds.Flour, 64), new(ItemIds.Screws, 40),
        ];
        var heaps = rows.Select((x, i) => (feet.Offset(-5 + 2 * (i % 6), 0, -3 - 2 * (i / 6)), (ushort)0, new[] { x })).ToArray();
        await Lay(s, heaps);
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 1.2, 2), Spot(feet, 0, 0.2, -5));
        await Seconds(0.7);
        Shot("boden_01_alle");
        for (int row = 0; row < 4; row++)
            for (int half = 0; half < 2; half++)
            {
                var at = heaps[row * 6 + half * 3 + 1].Item1.Center;
                await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.3, 1.9, 3.1)), s.Renderer.ToLocal(at + new Vec3d(0, -0.15, 0))), $"boden_02_reihe_{row + 1}_{half + 1}", 48, 0.3);
            }
        server.SetBlocks([.. heaps.Select(h => (h.Item1, BlockIds.Air))]);
        await Seconds(0.5);

        // halb und voll nebeneinander; Bretter und Torf, sobald es sie gibt
        ushort[] pairs = [.. new ushort[] { ItemIds.Brick, ItemIds.Board0, ItemIds.Bone, ItemIds.ReedStalk, ItemIds.PeatPiece, ItemIds.Flour, ItemIds.Wheat, ItemIds.Stick }.Where(ItemRegistry.Exists)];
        var both = pairs.SelectMany((id, i) => new[] { 1, 2 }.Select(k =>
            (feet.Offset(-5 + 3 * (i % 4) + (k - 1), 0, -3 - 3 * (i / 4)), (ushort)0, new[] { new ItemStack(id, GroundPiles.PileSize(id) * k / 2) }))).ToArray();
        await Lay(s, both);
        for (int i = 0; i < pairs.Length; i++)
        {
            var mid = both[i * 2].Item1.Center + new Vec3d(0.5, 0, 0);
            await Closeup(s, () => (s.Renderer.ToLocal(mid + new Vec3d(0.4, 1.3, 2.3)), s.Renderer.ToLocal(mid + new Vec3d(0, -0.1, 0))), $"boden_02_halb_voll_{ItemRegistry.Get(pairs[i]).Key}", 48, 0.3);
        }
        server.SetBlocks([.. both.Select(h => (h.Item1, BlockIds.Air))]);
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
            .Append((feet.Offset(6, 0, -4), (ushort)0, [new(ItemIds.Brick, 64)])).Append((feet.Offset(6, 1, -4), (ushort)0, [new(copper, 64)])).Append((feet.Offset(6, 2, -4), (ushort)0, [new(ItemIds.Bread, 2), new(lamp, 1)])).ToArray();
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
        await Until(() => s.Client.Inventory[0].Count == 3 && s.Client.World.GetBlock(spot) == GroundPiles.From + 1, 3, "mit Strg acht auf einmal");
        await Seconds(0.3);
        Shot("boden_07_hingelegt");
        await Click(sneak: false);
        await Until(() => s.Client.Inventory[0].Count == 4, 3, "einen genommen");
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
        ushort[] goods = [Metals.Ingot(Metal.Copper), ItemIds.Brick, ItemIds.Stick, ItemIds.Bone, ItemIds.Leather, ItemIds.StoneChunk, ItemIds.Flour, ItemIds.RoofTile, ItemIds.ReedStalk, ItemIds.CopperPlate, ItemIds.ClayBall, ItemIds.Charcoal];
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
            ushort id = goods[i % 16 * 3 / 4 % goods.Length];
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
