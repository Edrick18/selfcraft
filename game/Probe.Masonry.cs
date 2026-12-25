using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Glas = Selfcraft.Core.World.Glazing;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Einrichten: Baustoffe und Farben. Erst je Baustoff eine Wand, dann ein Hof mit Fachwerkhaus auf gemauertem Sockel und zwei gestrichenen Häusern bei Tag, Nacht und
/// innen, zuletzt die Schälchen, das Leinen und alles in der Hand. Dazwischen wechselt und streicht der Spieler selbst.
/// </summary>
public partial class Probe
{
    private async Task MasonryLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Put(Dictionary<BlockPos, ushort> b, string what)
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => b.All(p => At(p.Key) == p.Value), 12, what);
            await Seconds(1);
        }

        async Task Clear() // der Bauplatz liegt immer um den Spieler
        {
            s.Player.Teleport(V(0, 0, 0));
            await Seconds(0.3);
            await BuildingSite(s);
        }

        // ---------------- Je Baustoff eine Wand ----------------
        var walls = new Dictionary<BlockPos, ushort>();
        for (int rock = 0; rock < Masonry.Rocks.Length; rock++)
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 5; y++) walls[P(-12 + rock * 2 + x, y, -11)] = y < 3 ? Masonry.Ashlar(rock) : Masonry.Polished(rock);
                for (int z = -10; z <= -8; z++) walls[P(-12 + rock * 2 + x, -1, z)] = Masonry.Polished(rock);
            }
        await Put(walls, "Wände stehen");
        await BuildingShot(s, "stoffe_01_quader", V(-6, 0, -4), V(-6, 2.2, -11), 1.2);
        await BuildingShot(s, "stoffe_02_quader", V(6, 0, -4), V(6, 2.2, -11));
        await BuildingShot(s, "stoffe_03_quader_nah", V(-8, 0, -8.4), V(-8.2, 1.7, -11));
        await BuildingShot(s, "stoffe_04_poliert_nah", V(0.2, 0, -8.6), V(0, 3.2, -11));
        walls.Clear();
        foreach (var d in Dyes.All)
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 5; y++) walls[P(-10 + (int)d * 2 + x, y, -10)] = y < 3 ? Masonry.Plaster(d) : Masonry.Timber(d, (TimberPattern)(((int)d + y) % Masonry.Patterns));
        await Put(walls, "Putz steht");
        await BuildingShot(s, "stoffe_05_putz", V(-5, 0, -4), V(-5, 2.2, -10));
        await BuildingShot(s, "stoffe_06_putz", V(5, 0, -4), V(5, 2.2, -10));
        await BuildingShot(s, "stoffe_07_putz_nah", V(-7.2, 0, -8), V(-7.2, 2.4, -10));

        // ---------------- Der Hof ----------------
        await Clear();
        var b = new Dictionary<BlockPos, ushort>();
        void Fill(int x0, int x1, int y0, int y1, int z0, int z1, ushort id)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++) b[P(x, y, z)] = id;
        }
        // Wände eines Hauses: rings um das Rechteck, je Stelle das, was wall sagt (0: frei lassen)
        void House(int x0, int x1, int y0, int y1, int z0, int z1, Func<int, int, int, bool, ushort> wall)
        {
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                if (x != x0 && x != x1 && z != z0 && z != z1) continue;
                for (int y = y0; y <= y1; y++)
                    if (wall(x, y, z, (x == x0 || x == x1) && (z == z0 || z == z1)) is var id and not 0) b[P(x, y, z)] = id;
            }
        }
        static TimberPattern Lean(int at, int from, int to) => at == from ? TimberPattern.BraceLeft : at == to ? TimberPattern.BraceRight : TimberPattern.Frame;

        // Fachwerkhaus: Sockel aus Steinquadern, Erdgeschoss, vorkragendes Obergeschoss, Giebel
        ushort white = Masonry.Timber(Dye.White);
        Fill(-5, 5, -1, -1, -13, -6, Masonry.Ashlar(0));
        Fill(-4, 4, -1, -1, -12, -7, BlockIds.Planks);
        House(-5, 5, 0, 0, -13, -6, (_, _, _, _) => Masonry.Ashlar(0));
        House(-5, 5, 1, 3, -13, -6, (x, y, z, corner) => Masonry.WithPattern(white, corner ? y == 3 ? TimberPattern.Cross : TimberPattern.Frame
            : y == 1 ? z is -13 or -6 ? Lean(x, -4, 4) : Lean(z, -7, -12) : TimberPattern.Frame));
        Fill(-5, 5, 4, 4, -13, -5, BlockIds.WalnutPlanks);
        House(-5, 5, 5, 6, -13, -5, (x, y, z, corner) => Masonry.WithPattern(white, y == 5 && !corner ? x % 2 == 0 && z is -13 or -5 ? TimberPattern.Cross : TimberPattern.Frame : corner ? TimberPattern.Rail : TimberPattern.Frame));
        for (int step = 0; step <= 5; step++)
        {
            foreach (int x in new[] { -6 + step, 6 - step }) Fill(x, x, 7 + step, 7 + step, -14, -4, BlockIds.WalnutPlanks);
            if (step < 5)
                foreach (int z in new[] { -13, -5 })
                    for (int x = -5 + step; x <= 5 - step; x++)
                        b[P(x, 7 + step, z)] = Masonry.WithPattern(white, x == -5 + step ? TimberPattern.BraceRight : x == 5 - step ? TimberPattern.BraceLeft : TimberPattern.Frame);
        }
        Fill(0, 0, 12, 12, -14, -4, BlockIds.WalnutPlanks);
        b[P(0, 0, -6)] = BlockIds.Air;
        b[P(0, 1, -6)] = BlockIds.Air;
        foreach (int x in new[] { -3, -2, 2, 3 }) b[P(x, 2, -6)] = Glas.Lattice;
        foreach (int x in new[] { -3, -1, 1, 3 }) b[P(x, 6, -5)] = Glas.Lattice;
        foreach (int z in new[] { -10, -9 }) b[P(-5, 2, z)] = b[P(5, 2, z)] = Glas.Lattice + 1;

        // Haus links: gelb gestrichen auf Kalksteinsockel; Haus rechts: unten blau, oben Fachwerk mit rotem Gefach
        House(-15, -10, 0, 3, -4, 3, (_, y, _, _) => y == 0 ? Masonry.Ashlar(2) : Masonry.Plaster(Dye.Yellow));
        Fill(-16, -9, 4, 4, -5, 4, BlockIds.WalnutPlanks);
        Fill(-15, -10, 5, 5, -4, 3, BlockIds.WalnutPlanks);
        b[P(-10, 0, 0)] = b[P(-10, 1, 0)] = BlockIds.Air;
        foreach (int z in new[] { -3, -2, 2 }) b[P(-10, 2, z)] = Glas.Lattice + 1;
        House(10, 15, 0, 2, -4, 3, (_, y, _, _) => y == 0 ? Masonry.Ashlar(5) : Masonry.Plaster(Dye.Blue));
        House(10, 15, 3, 4, -4, 3, (x, y, z, corner) => Masonry.Timber(Dye.Red, corner ? TimberPattern.Rail : y == 3 && z % 2 == 0 ? TimberPattern.Cross : TimberPattern.Frame));
        Fill(9, 16, 5, 5, -5, 4, BlockIds.WalnutPlanks);
        Fill(10, 15, 6, 6, -4, 3, BlockIds.WalnutPlanks);
        b[P(10, 0, 0)] = b[P(10, 1, 0)] = BlockIds.Air;
        foreach (int z in new[] { -3, -2, 2 }) b[P(10, 2, z)] = Glas.Lattice + 1;
        foreach (int z in new[] { -2, 1 }) b[P(10, 4, z)] = Glas.Lattice + 1;

        // Weg aus poliertem Schiefer, niedrige Mauer aus Sandsteinquadern, Lehmhütte vorn links als früher Bau
        Fill(-1, 1, -1, -1, -5, 7, Masonry.Polished(4));
        Fill(-9, 9, -1, -1, -1, 1, Masonry.Polished(4));
        foreach (int x in new[] { -4, -3, 3, 4 }) b[P(x, 0, 7)] = Masonry.Ashlar(3);
        foreach (int x in new[] { -2, 2 }) b[P(x, 0, 7)] = b[P(x, 1, 7)] = Masonry.Ashlar(3);
        House(-13, -9, 0, 2, 7, 11, (x, y, z, corner) => Masonry.Timber(null, corner ? TimberPattern.Frame : y == 0 ? (x + z) % 2 == 0 ? TimberPattern.BraceLeft : TimberPattern.BraceRight : TimberPattern.Rail));
        Fill(-14, -8, 3, 3, 6, 12, BlockIds.Planks);
        b[P(-9, 0, 9)] = b[P(-9, 1, 9)] = BlockIds.Air;
        await Put(b, "Hof steht");

        await BuildingShot(s, "stoffe_10_hof", V(0, 0, 11.5), V(0, 4.2, -5), 1.5);
        await BuildingShot(s, "stoffe_11_fachwerkhaus", V(5.5, 0, 3), V(-0.6, 3.6, -6));
        await BuildingShot(s, "stoffe_12_giebel", V(-1.6, 0, -0.4), V(-1, 7, -5));
        await BuildingShot(s, "stoffe_13_ecke", V(7.2, 0, -3.6), V(4.6, 2.2, -7));
        await BuildingShot(s, "stoffe_13_ecke_nah", V(6.6, 0, -4.6), V(5, 2.4, -6));
        await BuildingShot(s, "stoffe_14_fachwerk_nah", V(-3.4, 0, -3.9), V(-3.9, 1.7, -6));
        await BuildingShot(s, "stoffe_15_gelbes_haus", V(-3.5, 0, 4), V(-10, 2, -0.4));
        await BuildingShot(s, "stoffe_16_blaues_haus", V(3.5, 0, 4.4), V(10, 2.4, -0.4));
        await BuildingShot(s, "stoffe_17_lehmhaus", V(-5, 0, 6), V(-10, 1.4, 9));
        await BuildingShot(s, "stoffe_18_innen", V(-3.4, 0, -11.4), V(1.5, 1.8, -6.6));
        await BuildingShot(s, "stoffe_19_quader_tuer", V(1.6, 0, -3.8), V(1.6, 0.9, -6));

        // ---------------- Selbst Hand anlegen: Muster wechseln, streichen, meißeln ----------------
        // mit echten Mausklicks, also durch die Regeln im Spieler und über die Leitung zum Server
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        async Task Aim(BlockPos p) // auf das Gefach von p blicken
        {
            LookFrom(s, new Vec3d(p.X + 0.5, feet.Y, feet.Z - 3.4), new Vec3d(p.X + 0.5, p.Y + 0.5, p.Z + 1));
            await Seconds(0.4);
        }
        async Task Click(BlockPos p, ushort expected, string what, bool sneak = false)
        {
            await RightClickOnce(sneak);
            await Until(() => At(p) == expected, 4, what);
            await Seconds(0.4);
            if (At(p) != expected) throw new InvalidOperationException($"{what}: ein Klick wirkt mehr als einmal ({At(p)} statt {expected})");
        }
        var beam = P(3, 1, -6);
        ushort before = At(beam), second = Masonry.NextPattern(before), third = Masonry.NextPattern(second);
        await Until(() => s.Client.Inventory[0].IsEmpty, 4, "leere Hand");
        await Aim(beam);
        await Click(beam, second, "leere Hand wechselt das Muster");
        await Click(beam, second, "geduckt bleibt das Muster", sneak: true);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id, 1));
        await Until(() => !s.Client.Inventory[0].IsEmpty, 4, "Hammer in der Hand");
        await Click(beam, third, "der Hammer wechselt das Muster");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.DyeOf(Dye.Green), 2));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.DyeOf(Dye.Green), 4, "Farbe in der Hand");
        foreach (var p in new[] { beam, P(2, 1, -6), P(4, 1, -6) })
        {
            await Aim(p);
            await Click(p, Masonry.Painted(At(p), Dye.Green)!.Value, "gestrichen");
        }
        await BuildingShot(s, "stoffe_20_gestrichen", V(3.2, 0, -3.2), V(3, 1.4, -6));
        var stone = P(4, 0, -6);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Chisel }).Id, 1));
        server.SetOffHandForTest("Probe", new ItemStack(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Hammer }).Id, 1));
        await Until(() => !s.Client.OffHand.IsEmpty && Chisels.Is(s.Client.Inventory[0].Id), 4, "Meißel und Hammer");
        foreach (int x in new[] { 0, 4, 8, 12 }) s.Client.Chisel(stone, x, 12, 12, 4);
        s.Client.Chisel(P(3, 0, -6), 8, 8, 12, 4);
        await Until(() => At(stone) == Masonry.Ashlar(0) + 1 && s.Client.World.ShapeAt(stone) is { } bits && Chiseled.Count(bits) == Chiseled.Cells - 4 * 64, 4, "Quader gemeißelt");
        await BuildingShot(s, "stoffe_21_gemeisselt", V(4.4, 0, -4), V(4, 0.6, -6));
        server.ClearInventoryForTest("Probe");
        server.SetOffHandForTest("Probe", ItemStack.Empty);

        // ---------------- Nacht ----------------
        server.SetBlocks((P(-1, 2, -5), Lamps.WallTorch(BlockIds.Torch, 0)), (P(1, 2, -5), Lamps.WallTorch(BlockIds.Torch, 0)), (P(-9, 2, 1), Lamps.WallTorch(BlockIds.Torch, 3)),
            (P(9, 2, 1), Lamps.WallTorch(BlockIds.Torch, 1)), (P(0, 2, -12), Lamps.WallTorch(BlockIds.Torch, 0)), (P(-2, 2, 7), BlockIds.Torch), (P(2, 2, 7), BlockIds.Torch));
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await BuildingShot(s, "stoffe_30_nacht_hof", V(0, 0, 11.5), V(0, 4, -5), 1.5);
        await BuildingShot(s, "stoffe_31_nacht_tuer", V(2.6, 0, -2.4), V(-0.4, 2, -6));
        await BuildingShot(s, "stoffe_32_nacht_innen", V(-3.4, 0, -7.6), V(1.5, 1.8, -12));
        s.Client.SendChat("/zeit 11");

        // ---------------- Schälchen, Leinen, Hand und Fach ----------------
        await Clear();
        var table = new Dictionary<BlockPos, ushort>();
        for (int x = -3; x <= 3; x++)
        for (int z = -4; z <= -3; z++) table[P(x, 0, z)] = Masonry.Polished(2);
        for (int x = -1; x <= 1; x++) table[P(x, 0, -1)] = BlockIds.Planks; // der Spieler schaut von oben auf den Tisch
        await Put(table, "Tisch steht");
        foreach (var d in Dyes.All)
        {
            double x = -2.7 + (int)d * 0.6;
            server.DropItemForTest(V(x, 1.1, -2.9), new ItemStack(ItemIds.DyeOf(d), 1));
            server.DropItemForTest(V(x, 1.1, -3.7), new ItemStack(ItemIds.LinenOf(d), 1));
        }
        await BuildingShot(s, "stoffe_40_farben_leinen", V(0, 1, -1.3), V(0, 1, -3.4), 1.5);
        ushort[] items =
        [
            ItemIds.DyeOf(Dye.Red), ItemIds.LinenOf(Dye.Blue), ItemIds.BucketDyeOf(Dye.Green), Masonry.Timber(Dye.White), Masonry.Ashlar(3), Masonry.Polished(1), Masonry.Plaster(Dye.Orange), DyeItems.Cornflower,
        ];
        server.ClearInventoryForTest("Probe");
        s.Player.Teleport(V(0, 0, 6));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], ItemRegistry.MaxStack(items[i]) > 1 ? 8 : 1, items[i] == ItemIds.BucketDyeOf(Dye.Green) ? 10 : 0));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Baustoffe im Gepäck");
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"stoffe_hand_{i + 1}");
        }
        server.ClearInventoryForTest("Probe");

        // ---------------- Lexikon ----------------
        foreach (string page in new[] { "guide:farben", "guide:quader", "guide:fachwerk", $"item:{Masonry.Timber(Dye.White)}", $"item:{ItemIds.LinenOf(Dye.Blue)}" })
        {
            s.OpenLexicon(page);
            await Seconds(0.6);
            Shot($"stoffe_lexikon_{page.Replace(':', '_')}");
            s.CloseLexicon();
            await Seconds(0.2);
        }
    }
}
