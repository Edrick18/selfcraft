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
/// Paket Handcraft: <c>HandCabinets</c> zeigt Schränke aus Teilen, <c>HandDoors</c> Türen und Falltüren mit Fenster, <c>HandWalls</c> Ziegelverbände, Stampflehm, Lederbezug und
/// farbige Schilder, <c>HandCuts</c> Gemeißeltes aus den weiteren Baustoffen, <c>HandBeams</c> freie Stützbalken, <c>HandItems</c> Symbole, Hand und Boden.
/// </summary>
public partial class Probe
{
    private async Task HandCabinets(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;

        // links ein großer Schrank: drei breit, drei hoch, Glas oben, Holz unten; daneben offen, dann Einzelstücke in anderen Hölzern
        var put = new List<(BlockPos At, ushort Id)>();
        for (int x = 0; x < 3; x++)
        {
            put.Add((At(-7 + x), Cabinets.Make(2, CabinetPart.Bottom, 0, x == 1 ? CabinetDoors.SolidOpen : CabinetDoors.Solid)));
            put.Add((At(-7 + x, 1), Cabinets.Make(2, CabinetPart.Middle, 0, CabinetDoors.Glass)));
            put.Add((At(-7 + x, 2), Cabinets.Make(2, CabinetPart.Top, 0, x == 2 ? CabinetDoors.GlassOpen : CabinetDoors.Glass)));
        }
        put.Add((At(-3), Cabinets.Make(0, CabinetPart.Bottom)));
        put.Add((At(-3, 1), Cabinets.Make(0, CabinetPart.Top)));
        put.Add((At(-1), Cabinets.Make(5, CabinetPart.Whole)));
        put.Add((At(1), Cabinets.Make(7, CabinetPart.Whole, 0, CabinetDoors.Solid)));
        put.Add((At(3), Cabinets.Make(1, CabinetPart.Whole, 0, CabinetDoors.Glass)));
        put.Add((At(5), Cabinets.Make(9, CabinetPart.Bottom, 0, CabinetDoors.SolidOpen)));
        put.Add((At(5, 1), Cabinets.Make(9, CabinetPart.Top, 0, CabinetDoors.GlassOpen)));
        put.Add((At(7), Cabinets.Make(12, CabinetPart.Whole, 0, CabinetDoors.GlassOpen)));
        await RuinsStand(s, Eye(0.5, 0.01, 6.5));
        await ClutterSet(s, put, "Schränke");
        ushort[] goods = [ItemIds.Bread, ItemIds.Cup, BlockIds.OilLamp, ItemIds.BucketMilk, ItemIds.Carrot, WritingIds.BookOf(Dye.Red), ItemIds.CookingPot, GrainBrews.BrewCup(0), ItemIds.Cheese, RoastFishes.Id(1),
            WritingIds.BookOf(Dye.Blue), ItemIds.Honeycomb, HandIds.PapyrusRoot, GrainBrews.SpiritCup(5), ItemIds.CookedMeat, ItemIds.Leather];
        int n = 0;
        foreach (var (at, _) in put)
            for (int slot = 0; slot < Shelves.ShelfPlaces; slot++) if ((n + slot) % 5 != 3) server.PutInContainerForTest(at, slot, new ItemStack(goods[n++ % goods.Length], 1));
        await Seconds(1.5);
        await FurnishShot(s, Eye(0.5, 2.3, 7.6), Eye(0.5, 1.2, 0), "schraenke", 74, 1);
        await FurnishShot(s, Eye(-5.5, 1.9, 4.2), Eye(-5.5, 1.5, 0), "schrank_gross", 58);
        await FurnishShot(s, Eye(-4.2, 2.6, 2), Eye(-5.4, 1.9, 0.3), "schrank_glas_nah", 54);
        await FurnishShot(s, Eye(-3.9, 1.2, 2), Eye(-5.5, 0.5, 0.4), "schrank_unten_nah", 54);
        await FurnishShot(s, Eye(-1.4, 1.7, 2.4), Eye(-2.5, 0.9, 0.3), "schrank_offen", 58);
        await FurnishShot(s, Eye(0.6, 1.3, 2.4), Eye(0.6, 0.5, 0.3), "schraenkchen", 62);
        await FurnishShot(s, Eye(3.6, 1.1, 1.7), Eye(3.5, 0.5, 0.3), "schraenkchen_glas_nah", 54);
        await FurnishShot(s, Eye(6.9, 1.9, 2.6), Eye(5.6, 1, 0.3), "schrank_tueren_offen", 58);
        await FurnishShot(s, Eye(8.6, 1.2, 1.8), Eye(7.5, 0.5, 0.3), "schrank_altholz", 56);

        // von hinten und von der Seite
        await ClutterSet(s, [(At(-1, 0, 3), Cabinets.Make(0, CabinetPart.Bottom, 2, CabinetDoors.Solid)), (At(-1, 1, 3), Cabinets.Make(0, CabinetPart.Top, 2, CabinetDoors.Glass)),
            (At(1, 0, 3), Cabinets.Make(0, CabinetPart.Bottom, 1)), (At(1, 1, 3), Cabinets.Make(0, CabinetPart.Top, 1, CabinetDoors.Solid)), (At(3, 0, 3), Cabinets.Make(0, CabinetPart.Whole, 3, CabinetDoors.Glass))], "Rückseiten");
        await FurnishShot(s, Eye(1.8, 2.2, 6.4), Eye(1.2, 0.9, 3.4), "schrank_rueckseite", 60, 1);
        s.Hud.Visible = true;
    }

    private async Task HandDoors(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 80, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        var put = new List<(BlockPos At, ushort Id)>();
        for (int x = -8; x <= 8; x++) for (int z = -1; z <= 8; z++) put.Add((At(x, -1, z), BlockIds.PinePlanks));
        for (int x = -8; x <= 8; x++) for (int up = 0; up < 3; up++) if (up == 2 || Math.Abs(x) % 2 == 0) put.Add((At(x, up), BlockIds.BirchPlanks));
        int[] woods = [0, 1, 2, 3, 5, 7, 9, 12];
        for (int k = 0; k < woods.Length; k++)
        {
            ushort door = (ushort)(HandIds.PaneDoor + woods[k] * Doors.States + (k % 3 == 2 ? 4 : 0));
            put.Add((At(-7 + k * 2), door));
            put.Add((At(-7 + k * 2, 1), (ushort)(door + 8)));
        }
        await RuinsStand(s, Eye(0.5, 0.01, 7));
        await ClutterSet(s, put, "Türen");
        await FurnishShot(s, Eye(0.5, 1.9, 8.2), Eye(0.5, 1.1, 0), "fenstertueren", 74, 1);
        await FurnishShot(s, Eye(-6.2, 1.7, 2.3), Eye(-6, 1.2, 0.3), "fenstertuer_nah", 60);
        await FurnishShot(s, Eye(-1.4, 1.7, 2.6), Eye(-2.4, 1.1, 0.4), "fenstertuer_offen", 60);

        // Falltüren: im Boden eines Zwischengeschosses, zu und offen, von oben und von unten
        var deck = new List<(BlockPos At, ushort Id)>();
        for (int x = -7; x <= 7; x++) for (int z = 3; z <= 6; z++) if (z is 3 or 6 || Math.Abs(x) % 2 == 0) deck.Add((At(x, 2, z), BlockIds.PinePlanks));
        for (int k = 0; k < 7; k++)
            for (int z = 4; z <= 5; z++)
                deck.Add((At(-6 + k * 2 - 1 + 0, 2, z), (ushort)(HandIds.PaneHatch + k * 16 + (z == 4 ? 0 : 1) + (k == 3 ? 4 : 0) + (k % 2 == 0 ? 8 : 0))));
        await ClutterSet(s, deck, "Falltüren");
        await FurnishShot(s, Eye(0.5, 5.4, 8.2), Eye(0.2, 2.6, 4.6), "fensterfalltueren_oben", 66, 1);
        await FurnishShot(s, Eye(-2.5, 4.1, 6.3), Eye(-3.4, 2.7, 4.8), "fensterfalltuer_nah", 58);
        await FurnishShot(s, Eye(0.5, 0.7, 8.8), Eye(0.2, 2.6, 4.6), "fensterfalltueren_unten", 66);
        s.Hud.Visible = true;
    }

    private async Task HandWalls(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        await RuinsStand(s, Eye(0.5, 0.01, 7));
        async Task Wall(Func<int, int, ushort> of, string name)
        {
            var put = (from x in Enumerable.Range(-9, 19) from up in Enumerable.Range(0, 4) select (At(x, up, 0), of(x + 9, up))).ToList();
            await ClutterSet(s, put, name);
            await FurnishShot(s, Eye(0.5, 2, 8), Eye(0.5, 2, 0), $"{name}_1", 72, 1);
            await FurnishShot(s, Eye(-5.5, 2, 4.4), Eye(-5.5, 2, 0), $"{name}_2", 66);
            await FurnishShot(s, Eye(4.5, 2, 4.4), Eye(4.5, 2, 0), $"{name}_3", 66);
        }
        var bricks = BrickPatterns.All.ToArray();
        // je zwei Felder breit ein Muster, oben und unten eine andere Farbe
        await Wall((x, up) => bricks[Math.Min(x / 2, 8) * BrickPatterns.Colours + (up < 2 ? 0 : 1)], "ziegel_a");
        await Wall((x, up) => bricks[(4 + Math.Min(x / 2, 8)) * BrickPatterns.Colours + (up < 2 ? 2 + x / 2 % 5 : 4)], "ziegel_b");
        await Wall((x, up) => (ushort)((up < 2 ? Earthen.Rammed0 : Earthen.RammedLight0) + Math.Min(x / 2, 6)), "stampflehm");

        // Lederbezug auf Brettern, dazu Schilder in allen Farben
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from up in Enumerable.Range(0, 4) select (At(x, up, 0), up is 1 or 2 || x < -1 ? BlockIds.Planks : BlockIds.BirchPlanks)], "Bretterwand");
        for (int x = -8; x <= -3; x++) for (int up = 0; up < 3; up++) server.SetOverlayForTest(At(x, up), 4, "leather");
        var signs = new List<BlockPos>();
        for (int k = 0; k < 9; k++) signs.Add(At(-1 + k % 3 * 2, 2 - k / 3, 1));
        await ClutterSet(s, [.. signs.Select(p => (p, Shelves.Sign))], "Schilder");
        ushort[] inks = [.. ItemRegistry.All.Select(d => d.Id).Where(i => WritingIds.Pigment(i) > 0)];
        string[] words = ["Schmiede", "Käse & Brot", "Zum Hafen\n3 Meilen", "Vorsicht!", "Mühle", "Honig\nWachs\nMet", "Bäckerei", "Lager", "Willkommen"];
        for (int k = 0; k < signs.Count; k++)
        {
            await RuinsStand(s, new Vec3d(signs[k].X + 0.5, y + 0.01, cz + 3.5));
            ushort ink = k == 0 ? ItemIds.Stick : inks[(k - 1) % inks.Length];
            server.SetSlotForTest("Probe", 0, new ItemStack(ink, 8));
            await Until(() => s.Client.Inventory[0].Id == ink, 3, "Pigment");
            s.Client.SelectSlot(0);
            s.Client.EditSign(signs[k], words[k]);
            var at = signs[k];
            if (!await RuinsWait(() => s.Client.SignTexts.ContainsKey(at) && (k == 0 || s.Client.SignPaints.ContainsKey(at)), 4)) Fail($"Schild {k}: keine Farbe");
        }
        await FurnishShot(s, Eye(1.5, 1.8, 4.6), Eye(1.5, 1.5, 0), "schilder", 60, 1);
        await FurnishShot(s, Eye(-5, 1.8, 4.4), Eye(-5, 1.5, 0), "lederbezug", 62);
        await FurnishShot(s, Eye(-4.2, 1.7, 2.2), Eye(-4.8, 1.4, 1), "lederbezug_nah", 54);
        s.Client.UseBlock(signs[4]);
        await Seconds(0.8);
        s.Hud.Visible = true;
        Shot("schild_fenster");
        s.SignWindow.RequestClose();
        server.ClearInventoryForTest("Probe");
    }

    private async Task HandCuts(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 144, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        await RuinsStand(s, Eye(0.5, 0.01, 8));
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-2, 12) select (At(x, -1, z), BlockIds.PinePlanks)], "Boden");
        // Gemeißelt: eine Säule mit Fuß und Kapitell, ein Bogen, eine Kugel
        static byte[] Shape(Func<int, int, int, bool> on)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int yy = 0; yy < 16; yy++) for (int z = 0; z < 16; z++) for (int x = 0; x < 16; x++)
                if (on(x, yy, z)) bits[Chiseled.Index(x, yy, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, yy, z) & 7));
            return bits;
        }
        static double R(int a, int b) => Math.Sqrt((a - 7.5) * (a - 7.5) + (b - 7.5) * (b - 7.5));
        byte[][] shapes =
        [
            Shape((x, yy, z) => yy < 2 || yy > 13 || R(x, z) < (yy is 2 or 13 ? 7 : yy is 3 or 12 ? 6 : 4.8)),
            Shape((x, yy, z) => (x - 7.5) * (x - 7.5) + (yy - 1) * (yy - 1) > 36),
            Shape((x, yy, z) => R(x, yy) * R(x, yy) + (z - 7.5) * (z - 7.5) < 62),
            Shape((x, yy, z) => yy < 4 || (x + yy) % 16 < 8 && z > 3 && z < 12),
        ];
        ushort red = OreIds.IsColoredWall(16390) ? (ushort)16390 : BlockIds.BrickWall;
        ushort[] stuffs = [Glazing.Block, GlazeIds.Glasses[2], GlazeIds.Glasses[5], FloraIds.GlacierIce, Masonry.Timber(Dye.White, TimberPattern.Cross), Masonry.Timber(null, TimberPattern.BraceRight), Masonry.Timber(Dye.Yellow),
            19187, BlockIds.DryStoneWall, 19260, 19262, red, 16395, BrickPatterns.Block(true, BrickPatterns.Lay.Running, 0), BrickPatterns.Block(false, BrickPatterns.Lay.SoldierOff, 1), 19330, 40610, 37600];
        for (int k = 0; k < stuffs.Length; k++)
        {
            if (Chiseled.Of(stuffs[k]) == 0) Fail($"{BlockRegistry.Get(stuffs[k]).Name}: nicht meißelbar");
            else for (int f = 0; f < 4; f++) server.SetChiseledForTest(At(-8 + k % 9 * 2, 0, k / 9 * 5 + (f < 2 ? 0 : -1 - (f - 2)) + (f == 1 ? 1 : 0)), stuffs[k], shapes[f]);
        }
        await Seconds(2);
        for (int row = 0; row < 2; row++)
        for (int half = 0; half < 2; half++)
            await FurnishShot(s, Eye(-3.5 + half * 8, 2.6, row * 5 + 4.6), Eye(-3.5 + half * 8, 0.6, row * 5), $"gemeisselt_{row}{half}", 66, 0.8);
        await FurnishShot(s, Eye(-6.6, 1.5, 2.8), Eye(-6.6, 0.5, 0.6), "gemeisselt_glas_nah", 54);
        await FurnishShot(s, Eye(1.6, 1.5, 2.8), Eye(1.2, 0.5, 0.6), "gemeisselt_fachwerk_nah", 54);

        // mit den richtigen Schlägen: aus einer Treppe
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-3, 11) select (At(x, 0, z), BlockIds.Air)], "abräumen");
        ushort stair = Shapes.Of(Shapes.Stair(0, 0), BlockIds.BrickWall);
        await ClutterSet(s, [(At(0, 0, 2), stair), (At(2, 0, 2), Shapes.Of(Shapes.Slab(0), BlockIds.BrickWall))], "Treppe");
        server.SetSlotForTest("Probe", 0, new ItemStack(Chisels.Of(Metal.Copper), 1));
        server.SetOffHandForTest("Probe", new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1));
        s.Client.SelectSlot(0);
        await RuinsStand(s, Eye(1.5, 0.01, 5));
        await Seconds(0.5);
        foreach (var at in (BlockPos[])[At(0, 0, 2), At(2, 0, 2)])
            for (int k = 0; k < 4; k++) { s.Client.Chisel(at, k * 4 + 1, 7, 15, 2); await Seconds(0.25); }
        if (!await RuinsWait(() => s.Client.World.ShapeAt(At(0, 0, 2)) is not null && s.Client.World.ShapeAt(At(2, 0, 2)) is not null, 4)) Fail("Treppe und Halbblock: nicht gemeißelt");
        await FurnishShot(s, Eye(1.5, 1.8, 5.2), Eye(1.5, 0.3, 2.5), "gemeisselt_treppe", 58, 0.8);
        s.Hud.Visible = true;
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.ClearInventoryForTest("Probe");
    }

    private async Task HandBeams(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 176, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        // ein offener Dachstuhl: vier Pfosten, Balkenkranz, Sparren und Kopfbänder als freie Balken
        var put = new List<(BlockPos At, ushort Id)>();
        for (int x = -6; x <= 6; x++) for (int z = -5; z <= 7; z++) put.Add((At(x, -1, z), BlockIds.PinePlanks));
        foreach (int x in (int[])[-4, 4]) foreach (int z in (int[])[-3, 3]) for (int up = 0; up < 4; up++) put.Add((At(x, up, z), BlockIds.Log));
        for (int z = -3; z <= 3; z++) put.Add((At(0, 7, z), BlockIds.Planks)); // Firstpfette, an der die Sparren enden
        await RuinsStand(s, Eye(0.5, 0.01, 6));
        await ClutterSet(s, put, "Pfosten");
        async Task Beam(int wood, Vec3d a, BlockPos ablock, Vec3d b, BlockPos bblock)
        {
            ushort item = (ushort)(HandIds.BeamItem + wood);
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 32));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "Balken in der Hand");
            s.Client.SelectSlot(0);
            int before = s.Client.World.Beams.Count;
            foreach (var (p, block) in ((Vec3d, BlockPos)[])[(a, ablock), (b, bblock)])
            {
                await RuinsStand(s, new Vec3d(p.X + (p.X < cx + 0.5 ? 1.4 : -1.4), Math.Max(y + 0.01, p.Y - 3), p.Z + 1.3));
                s.Client.SetBeam(block, p);
                await Seconds(0.25);
            }
            if (!await RuinsWait(() => s.Client.World.Beams.Count == before + 1, 3)) Fail($"freier Balken {before}: steht nicht");
        }
        foreach (int z in (int[])[-3, 3])
        {
            await Beam(0, Eye(-3, 3.5, z + 0.5), At(-4, 3, z), Eye(4, 3.5, z + 0.5), At(4, 3, z)); // Zerrbalken
            await Beam(0, Eye(-3.5, 4, z + 0.5), At(-4, 3, z), Eye(0, 7.5, z + 0.5), At(0, 7, z)); // Sparren
            await Beam(0, Eye(4.5, 4, z + 0.5), At(4, 3, z), Eye(1, 7.5, z + 0.5), At(0, 7, z));
            await Beam(2, Eye(-3, 2.2, z + 0.5), At(-4, 2, z), Eye(-1.7, 3.36, z + 0.5), At(-2, 3, z)); // Kopfbänder an den Zerrbalken
            await Beam(2, Eye(4, 2.2, z + 0.5), At(4, 2, z), Eye(2.7, 3.36, z + 0.5), At(2, 3, z));
        }
        await Beam(7, Eye(-3.5, 3.2, -2), At(-4, 3, -3), Eye(-3.5, 3.2, 3), At(-4, 3, 3)); // Rähm
        await RuinsStand(s, Eye(0.5, 0.01, 8));
        await Seconds(1);
        await FurnishShot(s, Eye(6.5, 4.6, 10.5), Eye(0.3, 3.2, 0), "dachstuhl", 62, 1);
        await FurnishShot(s, Eye(0.5, 1.7, 6.8), Eye(0.2, 4.2, 0), "dachstuhl_unten", 74);
        await FurnishShot(s, Eye(-1.2, 2.4, 5.6), Eye(-2.9, 3, 3.4), "kopfband_nah", 54);
        await FurnishShot(s, Eye(-1.6, 4.9, 5.4), Eye(-3.4, 3.9, 3.4), "sparrenfuss_nah", 54);
        if (s.Player.BeamAim(null) is not null && s.Client.World.Beams.Count == 0) Fail("Balken ohne Welt");
        if (s.BeamView.Drawn.Beams != s.Client.World.Beams.Count) Fail($"{s.BeamView.Drawn.Beams} von {s.Client.World.Beams.Count} Balken gezeichnet");
        Note($"Freie Stützbalken: {s.Client.World.Beams.Count} stehen");

        // die Vorschau: ein Ende sitzt, der Blick zeigt auf den Boden
        server.SetSlotForTest("Probe", 0, new ItemStack(HandIds.BeamItem, 32));
        await RuinsStand(s, Eye(2.4, 0.01, 8.2));
        s.Client.SetBeam(At(4, 1, 3), Eye(4.5, 1.5, 4));
        await Until(() => s.Client.BeamStart is not null, 3, "Ende angesetzt");
        RuinsAim(s, Eye(2.4, 0.01, 8.2), Eye(1.6, 0, 4.5));
        await Seconds(0.6);
        s.Hud.Visible = true;
        if (!s.BeamView.Drawn.Ghost) Fail("Die Vorschau des Balkens fehlt");
        Shot("balken_vorschau");
        s.Client.SetBeam(At(4, 1, 3), Eye(4.5, 1.5, 4));

        // Brechstange: der Hinweis und das Abnehmen
        ushort bar = ItemRegistry.All.First(d => Crowbars.Is(d.Id)).Id;
        server.SetSlotForTest("Probe", 0, new ItemStack(bar, 1));
        var brace = s.Client.World.Beams.All.First(b => b.Wood == 2);
        var middle = brace.A.At + (brace.B.At - brace.A.At) * 0.5;
        var from = new Vec3d(middle.X + 0.8, y + 0.01, middle.Z + 2);
        await RuinsStand(s, from);
        RuinsAim(s, from, middle);
        await Seconds(0.8);
        Shot("balken_brechstange");
        if (s.Player.AimedBeam() != brace.Id) Fail("Der Blick trifft das Kopfband nicht");
        int count = s.Client.World.Beams.Count;
        s.Client.PryBeam(brace.Id);
        if (!await RuinsWait(() => s.Client.World.Beams.Count == count - 1, 4)) Fail("Die Brechstange nimmt den Balken nicht ab");
        server.ClearInventoryForTest("Probe");
    }

    private async Task HandItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 208, 7);
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => HandIds.Is(i) || HandIds.IsItem(i)).ToList();
        items.AddRange(Enumerable.Range(0, 5).SelectMany(k => (ushort[])[GrainBrews.MashBucket(k), GrainBrews.BrewBucket(k)]));
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, Barrels.IsBucket(part[i]) ? Barrels.Bucket(Barrels.LiquidIn(part[i]), 10) : new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [HandIds.BeamItem, HandIds.SolidDoor, HandIds.GlassDoor + 2, HandIds.LeatherCover, HandIds.PapyrusRoot, RoastFishes.Id(0), RoastFishes.Id(1), RoastFishes.Id(2), RoastFishes.Id(3),
            GrainBrews.BrewCup(1), GrainBrews.SpiritCup(5), Cabinets.Make(0, CabinetPart.Bottom), Cabinets.Make(2, CabinetPart.Middle), Cabinets.Make(3, CabinetPart.Top), Cabinets.Make(5, CabinetPart.Whole),
            HandIds.PaneDoor, HandIds.PaneHatch, Querns.Block(0), Querns.Block(2), BrickPatterns.Block(true, BrickPatterns.Lay.Header, 0)];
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
        // am Boden, und die Handmühlen als Block
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 3 + i % 6 * 1.2, g + 1.4, cz + i / 6 * 1.2), new ItemStack(hands[i], 1));
        await ClutterSet(s, [.. Enumerable.Range(0, 4).Select(k => (new BlockPos(cx - 3 + k * 2, g + 1, cz - 3), k == 0 ? BlockIds.Millstone : Querns.Block(k - 1)))], "Handmühlen");
        await Seconds(1.5);
        s.Hud.Visible = false;
        await FurnishShot(s, new Vec3d(cx, g + 3.6, cz + 6), new Vec3d(cx, g + 1, cz + 1.4), "am_boden", 56);
        await FurnishShot(s, new Vec3d(cx + 0.5, g + 2.5, cz + 0.2), new Vec3d(cx + 0.5, g + 1.4, cz - 2.5), "handmuehlen", 62);
        s.Hud.Visible = true;
    }
}
