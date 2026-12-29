using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Deko, Dach- und Glaswerk: die neuen Deckungen, Treppen, Halbblöcke und Schornsteine aus farbigen Ziegeln, das farbige Glas, der farbige
/// Lehmputz, ein Haus daraus, alles am Boden, in der Hand, im Fach und im Lexikon.
/// </summary>
public partial class Probe
{
    private async Task GlazeworkLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        async Task Build(string what, BlockPos probe)
        {
            var all = new Dictionary<BlockPos, ushort>();
            for (int x = -16; x <= 16; x++)
            for (int z = -16; z <= 12; z++)
            for (int y = 0; y <= 9; y++)
                all[P(x, y, z)] = BlockIds.Air;
            foreach (var p in b) all[p.Key] = p.Value;
            server.SetBlocks([.. all.Select(p => (p.Key, p.Value))]);
            ushort want = b[probe];
            await Until(() => s.Client.World.GetBlock(probe) == want, 10, what);
            await Seconds(1.5);
        }

        // ---------------- Deckungen ----------------
        void Saddle(RoofKind k, int x0, int z0)
        {
            foreach (int x in (int[])[x0, x0 + 2])
            foreach (int z in (int[])[z0, z0 + 4])
                b[P(x, 0, z)] = BlockIds.LogPlaced;
            for (int y = 1, lo = z0, hi = z0 + 4; lo <= hi; lo++, hi--, y++)
            {
                for (int x = x0; x <= x0 + 2; x++)
                    if (lo == hi) b[P(x, y, lo)] = Roofs.Ridge(k, 0);
                    else (b[P(x, y, lo)], b[P(x, y, hi)]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
                for (int z = lo + 1; z < hi; z++) b[P(x0, y, z)] = b[P(x0 + 2, y, z)] = BlockIds.Planks;
            }
        }
        RoofKind[] front = [RoofKind.TileBlack, RoofKind.TileBrown, RoofKind.TileCream, RoofKind.TileFire, RoofKind.TileGray, RoofKind.TileOrange];
        RoofKind[] back = [RoofKind.TileTan, RoofKind.Tile, RoofKind.Bamboo, RoofKind.Thatch, RoofKind.AgedThatch];
        for (int i = 0; i < front.Length; i++) Saddle(front[i], -12 + 4 * i, -2);
        for (int i = 0; i < back.Length; i++) Saddle(back[i], -10 + 4 * i, -11);
        await Build("Dächer stehen", P(-12, 3, 0));
        await HighShot(s, "werk_01_daecher_vorn", V(-1, 6, 10), V(-1, 1.6, 0), 1.5);
        await HighShot(s, "werk_02_daecher_vorn_links", V(-8, 5, 7), V(-8.5, 1.8, 0));
        await HighShot(s, "werk_03_daecher_vorn_rechts", V(5, 5, 7), V(5.5, 1.8, 0));
        await HighShot(s, "werk_04_daecher_hinten_links", V(-6, 7, -2), V(-6.5, 2, -9));
        await HighShot(s, "werk_05_daecher_hinten_rechts", V(2, 7, -2), V(3, 2, -9));
        await BuildingShot(s, "werk_06_bambus_nah", V(0.6, 0, -5.2), V(-0.4, 2.2, -8.4));
        await BuildingShot(s, "werk_07_bambus_innen", V(-1.0, 0, -8), V(-1.0, 3.2, -10.5));
        await BuildingShot(s, "werk_08_altes_stroh_nah", V(8.6, 0, -5.2), V(7.4, 2.2, -8.4));
        await HighShot(s, "werk_09_grau_nah", V(2.6, 4, 4.2), V(4, 2.0, 0.6));

        // ---------------- Ziegelbauteile ----------------
        b.Clear();
        int[] colors = [0, 1, 2, 4, 5, 6];
        for (int i = 0; i < colors.Length; i++)
        {
            ushort wall = OreIds.BrickWall(colors[i]);
            int m = Array.FindIndex(Shapes.Materials, x => x.Block == wall);
            int x0 = -12 + 4 * i;
            for (int x = x0; x <= x0 + 1; x++)
            for (int y = 0; y < 2; y++) b[P(x, y, -4)] = wall;
            b[P(x0, 2, -4)] = Shapes.Chimney(m);
            b[P(x0, 0, -2)] = Shapes.Stair(m, 0);
            b[P(x0 + 1, 0, -2)] = Shapes.Stair(m, 1);
            b[P(x0 + 2, 0, -2)] = Shapes.Slab(m);
            b[P(x0 + 2, 0, -4)] = Shapes.Chimney(m);
        }
        await Build("Ziegelbauteile stehen", P(-12, 0, -4));
        await HighShot(s, "werk_10_ziegel_alle", V(0, 4, 6.5), V(0, 0.5, -3), 1.5);
        await HighShot(s, "werk_11_ziegel_links", V(-6.5, 2.6, 2.4), V(-6.8, 0.5, -3.4));
        await HighShot(s, "werk_12_ziegel_rechts", V(4.5, 2.6, 2.4), V(4.6, 0.5, -3.4));

        // ---------------- Farbiges Glas ----------------
        b.Clear();
        ushort[] glass = GlazeIds.Glasses;
        for (int i = 0; i < glass.Length; i++)
        {
            int x0 = -13 + 3 * i;
            for (int x = x0; x <= x0 + 1; x++)
            for (int y = 0; y < 2; y++)
            {
                b[P(x, y, 0)] = glass[i];
                b[P(x, y, -3)] = y == 0 ? BlockIds.BrickWall : BlockIds.Planks;
            }
        }
        await Build("Glas steht", P(-13, 0, 0));
        await HighShot(s, "werk_20_glas_alle", V(0, 1.6, 12), V(0, 0.8, 0), 1.5);
        await BuildingShot(s, "werk_21_glas_links", V(-8, 0, 5.4), V(-8, 1.1, 0));
        await BuildingShot(s, "werk_22_glas_mitte", V(0, 0, 5.4), V(0, 1.1, 0));
        await BuildingShot(s, "werk_23_glas_rechts", V(8, 0, 5.4), V(8, 1.1, 0));

        // ---------------- Lehmputz ----------------
        b.Clear();
        for (int k = 0; k < DecoDaubIds.Colors; k++)
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                b[P(-11 + 2 * k + x, y, -2)] = DecoDaubIds.All[k];
        await Build("Lehmputz steht", P(-11, 0, -2));
        await HighShot(s, "werk_30_putz_alle", V(0, 1.6, 11), V(0, 0.8, -2), 1.5);
        await BuildingShot(s, "werk_31_putz_links", V(-7, 0, 2.6), V(-7, 1.0, -2));
        await BuildingShot(s, "werk_32_putz_mitte", V(-0.5, 0, 2.6), V(-0.5, 1.0, -2));
        await BuildingShot(s, "werk_33_putz_rechts", V(6.5, 0, 2.6), V(6.5, 1.0, -2));
        await BuildingShot(s, "werk_34_putz_nah", V(-2, 0, -0.2), V(-2, 0.7, -2));

        // ---------------- Ein Haus aus allem ----------------
        b.Clear();
        void House(int x0, int z0, ushort wall, ushort corner, RoofKind k, ushort pane, int brick)
        {
            int x1 = x0 + 6, z1 = z0 + 4;
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                b[P(x, -1, z)] = BlockIds.Planks;
                bool ex = x == x0 || x == x1, ez = z == z0 || z == z1;
                if (ex || ez)
                    for (int y = 0; y < 3; y++) b[P(x, y, z)] = ex && ez ? corner : wall;
            }
            b[P(x0 + 1, 1, z1)] = b[P(x0 + 5, 1, z1)] = pane;
            b[P(x0 + 3, 0, z1)] = b[P(x0 + 3, 1, z1)] = BlockIds.Air;
            for (int y = 3, lo = z0, hi = z1; lo <= hi; lo++, hi--, y++)
            {
                for (int x = x0; x <= x1; x++)
                    if (lo == hi) b[P(x, y, lo)] = Roofs.Ridge(k, 0);
                    else (b[P(x, y, lo)], b[P(x, y, hi)]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
                for (int z = lo + 1; z < hi; z++) b[P(x0, y, z)] = b[P(x1, y, z)] = wall;
            }
            int m = Array.FindIndex(Shapes.Materials, x => x.Block == OreIds.BrickWall(brick));
            b[P(x0 + 5, 5, z0 + 1)] = OreIds.BrickWall(brick);
            b[P(x0 + 5, 6, z0 + 1)] = Shapes.Chimney(m);
            for (int x = x0 + 2; x <= x0 + 4; x++) b[P(x, -1, z1 + 1)] = Soil.Grass(2);
            b[P(x0 + 3, 0, z1 + 1)] = Shapes.Stair(m, 2);
        }
        House(-13, -6, DecoDaubIds.Of(DaubColor.Tan), BlockIds.LogPlaced, RoofKind.TileBlack, GlazeIds.BlueGlass, 4);
        House(-3, -6, DecoDaubIds.Of(DaubColor.Ash), DecoDaubIds.Of(DaubColor.Brown), RoofKind.TileOrange, GlazeIds.YellowGlass, 6);
        House(7, -6, DecoDaubIds.Of(DaubColor.Orange), BlockIds.LogPlaced, RoofKind.Bamboo, GlazeIds.GreenGlass, 0);
        await Build("Häuser stehen", P(-13, 0, -6));
        await HighShot(s, "werk_40_haeuser", V(-0.5, 4, 9), V(-0.5, 2.2, -4), 1.5);
        await BuildingShot(s, "werk_41_haus_links", V(-7.4, 0, 3.6), V(-9.8, 2.3, -4));
        await BuildingShot(s, "werk_42_haus_mitte", V(2.6, 0, 3.6), V(0.2, 2.3, -4));
        await BuildingShot(s, "werk_43_haus_rechts", V(12.6, 0, 3.6), V(10.2, 2.3, -4));

        // ---------------- Am Boden ----------------
        b.Clear();
        b[P(0, -1, 4)] = BlockIds.Planks;
        await Build("Boden", P(0, -1, 4));
        ItemStack One(ushort id, int count) => new(id, count);
        (ushort Id, int Count)[] heaps =
        [
            (DecoRoofIds.RawRed, 24), (DecoRoofIds.RawFire, 24), (DecoRoofIds.Colored[0], 24), (DecoRoofIds.Colored[2], 24), (DecoRoofIds.Colored[4], 16),
            (GlazeIds.Amethyst, 24), (ItemIds.RoofTile, 16),
        ];
        await Lay(s, [.. heaps.Select((h, i) => (P(-3 + i, 0, -1), (ushort)0, new[] { One(h.Id, h.Count) }))]);
        ushort[] drop =
        [
            GlazeIds.Amethyst, DecoRoofIds.RawRed, DecoRoofIds.Colored[0], GlazeIds.VioletGlass, GlazeIds.RedGlass, DecoDaubIds.Of(DaubColor.Blue),
            DecoDaubIds.Of(DaubColor.Yellow),
        ];
        await BuildingShot(s, "werk_50_haufen", V(0, 0, 1.6), V(0, 0.1, -1));
        await BuildingShot(s, "werk_51_haufen_nah", V(-1.6, 0, 0.6), V(-1.6, 0.1, -1));
        await BuildingShot(s, "werk_52_haufen_nah_rechts", V(1.4, 0, 0.6), V(1.4, 0.1, -1));
        s.Player.Teleport(V(0, 0, 4.4)); // weit genug weg, sonst hebt der Spieler alles gleich auf
        await Seconds(0.8);
        for (int i = 0; i < drop.Length; i++) server.DropItemForTest(V(-2.4 + 0.8 * i, 0.5, 1.4), new ItemStack(drop[i], 1));
        await Seconds(1.5);
        await BuildingShot(s, "werk_53_fallengelassen", V(0, 0, 4.4), V(0, 0.2, 1.4));

        // ---------------- In der Hand und im Fach ----------------
        int Brick(int color) => Array.FindIndex(Shapes.Materials, x => x.Block == OreIds.BrickWall(color));
        ushort[] hand =
        [
            GlazeIds.Amethyst, DecoRoofIds.RawRed, DecoRoofIds.Colored[0], DecoRoofIds.Colored[2], Roofs.Slope(RoofKind.TileBlack), Roofs.Ridge(RoofKind.TileCream),
            Roofs.Slope(RoofKind.Bamboo), Roofs.Slope(RoofKind.AgedThatch), Shapes.Stair(Brick(0)), Shapes.Slab(Brick(4)), Shapes.Chimney(Brick(6)), GlazeIds.GreenGlass,
            GlazeIds.VioletGlass, GlazeIds.BrownGlass, DecoDaubIds.Of(DaubColor.Pink), DecoDaubIds.Of(DaubColor.BrownWeathered),
        ];
        s.Player.Teleport(V(0, 0, 8));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.05;
        for (int i = 0; i < hand.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            await HandTo(s, 0, new ItemStack(hand[i], 1));
            Shot($"werk_6{i:00}_hand");
        }

        ushort[] all =
        [
            GlazeIds.Amethyst, .. DecoRoofIds.All,
            .. DecoDaubIds.All,
            .. GlazeIds.Glasses.Skip(3),
            Roofs.Slope(RoofKind.TileBrown), Roofs.Ridge(RoofKind.TileGray), Roofs.Slope(RoofKind.Bamboo), Roofs.Ridge(RoofKind.Bamboo), Roofs.Slope(RoofKind.AgedThatch),
            Roofs.Ridge(RoofKind.AgedThatch), Shapes.Stair(Brick(1)), Shapes.Slab(Brick(2)), Shapes.Chimney(Brick(5)),
        ];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < all.Length && i < 36; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
        await Seconds(0.8);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("werk_70_fach");
        s.InventoryScreen.SetSearch("lehmputz");
        s.InventoryScreen.ShowRecipeOf(DecoDaubIds.Of(DaubColor.BrownGolden));
        await Seconds(0.8);
        Shot("werk_71_rezept_putz");
        s.InventoryScreen.SetSearch("ziegel");
        s.InventoryScreen.ShowRecipeOf(Roofs.Slope(RoofKind.TileCream));
        await Seconds(0.8);
        Shot("werk_72_rezept_dach");
        s.InventoryScreen.SetSearch("");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        foreach (string page in new[] { "guide:fliesen", "guide:farbiger_lehm", "guide:dach" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Artikel {page}");
            await Seconds(0.8);
            Shot("werk_80_" + page[6..]);
            if (s.LexiconScreen.Overflow() is { } wide) Fail($"Lexikon {page}: {wide}");
            foreach (bool down in (bool[])[true, false])
                Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.H, Keycode = Godot.Key.H, Pressed = down });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }
}
