using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Einrichten: Treppen und Halbblöcke. Erst eine Reihe mit allen Baustoffen, dann ein Haus mit Freitreppe, Gesims, Fensterbänken und
/// Innentreppe bei Tag und Nacht, daneben ein Pavillon mit Treppendach. Dazwischen setzt und läuft der Spieler selbst mit Maus und Tasten.
/// </summary>
public partial class Probe
{
    private async Task ShapesLook(GameSession s)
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
        static int Material(ushort block) => Array.FindIndex(Shapes.Materials, m => m.Block == block);
        void Key(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, ShiftPressed = down && key == Godot.Key.Shift, Pressed = down });

        // ---------------- Alle Baustoffe ----------------
        var row = new Dictionary<BlockPos, ushort>();
        for (int m = 0; m < Shapes.FirstCount; m++) // der zweite Formenbereich steht in Probe.BuildBlocks.cs
        {
            int x = -14 + m % 10 * 3, z = -6 - m / 10 * 3;
            row[P(x, 0, z)] = Shapes.Stair(m);
            row[P(x + 1, 0, z)] = Shapes.Slab(m);
            row[P(x, 1, z - 1)] = row[P(x + 1, 0, z - 1)] = row[P(x, 0, z - 1)] = Shapes.Materials[m].Block;
        }
        await Put(row, "alle Baustoffe stehen");
        await BuildingShot(s, "formen_01_hoelzer", V(-7, 2, -1), V(-7, 0, -7), 1.2);
        await BuildingShot(s, "formen_02_rest", V(8, 2, -1), V(8, 0, -8));
        await BuildingShot(s, "formen_03_nah", V(-9.5, 0, -3.3), V(-9.8, 0.4, -6.2));

        // ---------------- Selbst setzen ----------------
        await Clear();
        int stone = Material(BlockIds.DryStoneWall), oak = 0;
        var wall = new Dictionary<BlockPos, ushort>();
        for (int x = -4; x <= 4; x++)
            for (int y = 0; y <= 3; y++) wall[P(x, y, -3)] = BlockIds.MudBrick;
        await Put(wall, "Wand steht");
        async Task Click(string what, Vec3d from, Vec3d to, BlockPos at, ushort expected, bool shift = false)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            if (shift) Key(Godot.Key.Shift, true);
            await Seconds(0.4);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
            await Seconds(0.1);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
            await Until(() => At(at) == expected, 3, $"{what} (dort ist {BlockRegistry.Get(At(at)).Key})");
            if (shift) Key(Godot.Key.Shift, false);
            await Seconds(0.2);
        }
        async Task Hold(ushort item)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 20));
            s.Client.SelectSlot(0);
            await Until(() => s.Client.Inventory[0].Id == item, 4, "in der Hand");
        }
        await Hold(Shapes.Stair(stone));
        await Click("Treppe auf den Boden", V(-3, 0, 0), V(-3, 0, -1.6), P(-3, 0, -2), Shapes.Stair(stone));
        await Click("Treppe kopfüber an die obere Hälfte", V(-3, 0, 0), V(-3, 2.8, -2.5), P(-3, 2, -2), Shapes.Stair(stone, 0, true));
        await Hold(Shapes.Slab(oak));
        await Click("Halbblock an die untere Hälfte", V(-1, 0, 0), V(-1, 1.2, -2.5), P(-1, 1, -2), Shapes.Slab(oak));
        await Click("Halbblock an die obere Hälfte", V(0, 0, 0), V(0, 1.8, -2.5), P(0, 1, -2), Shapes.Slab(oak, 1));
        await Click("Halbblock aufrecht", V(2, 0, 0), V(2, 1.3, -2.5), P(2, 1, -2), Shapes.Slab(oak, 2), shift: true);
        await Click("zweiter Halbblock auf die Innenfläche", V(-1, 0, -0.9), V(-1, 1.5, -1.8), P(-1, 1, -2), BlockIds.Planks);
        await Click("zweiter aufrechter Halbblock", V(2, 0, 0), V(2, 1.5, -2), P(2, 1, -2), BlockIds.Planks);
        await Click("auf den Boden", V(4, 0, 0), V(4, 0, -1), P(4, 0, -1), Shapes.Slab(oak));
        await BuildingShot(s, "formen_05_selbst_gesetzt", V(0, 0, 2.5), V(0, 1.3, -3));
        server.ClearInventoryForTest("Probe");

        // ---------------- Haus ----------------
        await Clear();
        int brick = Material(BlockIds.BrickWall), walnut = Material(BlockIds.WalnutPlanks), birch = Material(BlockIds.BirchPlanks);
        var b = new Dictionary<BlockPos, ushort>();
        void Fill(int x0, int x1, int y0, int y1, int z0, int z1, ushort id)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++) b[P(x, y, z)] = id;
        }
        void Walls(int x0, int x1, int y0, int y1, int z0, int z1, ushort id)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++) b[P(x, y, z0)] = b[P(x, y, z1)] = id;
                for (int z = z0; z <= z1; z++) b[P(x0, y, z)] = b[P(x1, y, z)] = id;
            }
        }
        // Ein Ring aus Treppen, der nach innen ansteigt (oder kopfüber nach innen trägt); die Ecken bilden sich selbst
        void Ring(int x0, int x1, int y, int z0, int z1, int material, bool upsideDown)
        {
            for (int x = x0; x <= x1; x++) { b[P(x, y, z1)] = Shapes.Stair(material, 0, upsideDown); b[P(x, y, z0)] = Shapes.Stair(material, 2, upsideDown); }
            for (int z = z0 + 1; z < z1; z++) { b[P(x0, y, z)] = Shapes.Stair(material, 1, upsideDown); b[P(x1, y, z)] = Shapes.Stair(material, 3, upsideDown); }
        }

        Fill(-5, 5, 0, 0, -14, -7, BlockIds.DryStoneWall);
        Fill(-4, 4, 0, 0, -13, -8, BlockIds.Planks);
        Walls(-5, 5, 1, 3, -14, -7, BlockIds.BirchPlanks);
        Fill(-5, 5, 4, 4, -14, -7, BlockIds.WalnutPlanks);
        Walls(-5, 5, 5, 7, -14, -7, BlockIds.BirchPlanks);
        foreach (int x in new[] { -5, 5 })
            foreach (int z in new[] { -14, -7 }) { Fill(x, x, 1, 3, z, z, BlockIds.Log); Fill(x, x, 5, 7, z, z, BlockIds.Log); }
        // Freitreppe: ein Podest, an drei Seiten Stufen mit Ecken
        Fill(-1, 1, 0, 0, -6, -6, BlockIds.DryStoneWall);
        for (int x = -2; x <= 2; x++) b[P(x, 0, -5)] = Shapes.Stair(stone, 0);
        b[P(-2, 0, -6)] = Shapes.Stair(stone, 1);
        b[P(2, 0, -6)] = Shapes.Stair(stone, 3);
        Fill(-1, 1, -1, -1, -4, 3, BlockIds.DryStoneWall);
        b[P(0, 1, -7)] = Doors.Make(BlockIds.WoodDoor, 0, false, false);
        b[P(0, 2, -7)] = Doors.Make(BlockIds.WoodDoor, 0, false, true);
        // Vordach auf umgedrehten Treppen, Fenster mit Bänken aus Halbblöcken
        for (int x = -1; x <= 1; x++) b[P(x, 3, -6)] = Shapes.Slab(walnut, 1);
        foreach (int x in new[] { -3, 3 })
        {
            Fill(x - (x < 0 ? 0 : 1), x + (x < 0 ? 1 : 0), 2, 3, -7, -7, Glazing.Lattice);
            for (int k = x - (x < 0 ? 0 : 1); k <= x + (x < 0 ? 1 : 0); k++) b[P(k, 1, -6)] = Shapes.Slab(stone, 1);
            Fill(x, x, 6, 6, -7, -7, Glazing.Lattice);
            b[P(x, 5, -6)] = Shapes.Slab(walnut, 1);
        }
        foreach (int z in new[] { -12, -11, -10 })
            foreach (int y in new[] { 2, 3, 6 }) b[P(5, y, z)] = b[P(-5, y, z)] = Glazing.Lattice + 1;
        Fill(-1, 1, 2, 3, -14, -14, Glazing.Lattice);
        Fill(-2, 2, 6, 6, -14, -14, Glazing.Lattice);
        // Gesims aus umgedrehten Treppen, darauf eine Kante aus Halbblöcken und das flache Dach
        Ring(-6, 6, 8, -15, -6, stone, upsideDown: true);
        Fill(-5, 5, 8, 8, -14, -7, BlockIds.WalnutPlanks);
        Walls(-6, 6, 9, 9, -15, -6, Shapes.Slab(stone));
        // Innentreppe: zwei Stufen nach Norden, Absatz, zwei nach Westen; darüber ist die Decke offen
        b[P(4, 1, -10)] = Shapes.Stair(oak, 0);
        b[P(4, 1, -11)] = BlockIds.Planks;
        b[P(4, 2, -11)] = Shapes.Stair(oak, 0);
        Fill(4, 4, 1, 2, -13, -12, BlockIds.Planks);
        b[P(3, 2, -13)] = b[P(3, 2, -12)] = Shapes.Stair(oak, 1, true);
        b[P(3, 3, -13)] = b[P(3, 3, -12)] = Shapes.Stair(oak, 3);
        b[P(2, 4, -13)] = b[P(2, 4, -12)] = Shapes.Stair(oak, 3);
        b[P(2, 3, -13)] = b[P(2, 3, -12)] = Shapes.Stair(oak, 1, true);
        Fill(3, 4, 4, 4, -13, -10, BlockIds.Air);
        b[P(2, 4, -11)] = b[P(2, 4, -10)] = BlockIds.WalnutPlanks;
        for (int z = -11; z <= -10; z++) b[P(2, 5, z)] = Shapes.Slab(oak, 3); // Geländer: aufrechte Halbblöcke
        for (int x = 3; x <= 4; x++) b[P(x, 5, -9)] = Shapes.Slab(oak, 2);
        // Boden halb: ein Podest aus Halbblöcken mit einer Stufe davor, oben eine Bank
        Fill(-4, -2, 1, 1, -13, -10, Shapes.Slab(birch));
        for (int z = -12; z <= -9; z++) b[P(-4, 5, z)] = Shapes.Stair(walnut, 3);

        // Pavillon mit Treppendach
        foreach (int x in new[] { -14, -10 })
            foreach (int z in new[] { -8, -4 }) { Fill(x, x, 0, 2, z, z, BlockIds.BrickWall); }
        Fill(-14, -10, -1, -1, -8, -4, BlockIds.BrickWall);
        Ring(-15, -9, 3, -9, -3, brick, false);
        Fill(-14, -10, 3, 3, -8, -4, BlockIds.Air);
        Ring(-14, -10, 3, -8, -4, brick, true);
        Ring(-14, -10, 4, -8, -4, brick, false);
        Ring(-13, -11, 5, -7, -5, brick, false);
        b[P(-12, 6, -6)] = Shapes.Slab(brick);
        // Terrassen rechts: Ecken nach außen und innen
        for (int x = 9; x <= 15; x++)
        for (int z = -14; z <= -6; z++)
        {
            int h = Math.Min(x - 9, -6 - z);
            for (int y = 0; y < Math.Min(h, 3); y++) b[P(x, y, z)] = BlockIds.DryStoneWall;
            if (h < 3) b[P(x, h, z)] = Shapes.Stair(stone, x - 9 < -6 - z ? 1 : 0);
        }
        Fill(10, 14, 0, 1, 2, 6, BlockIds.DryStoneWall);
        for (int x = 11; x <= 13; x++)
        for (int z = 3; z <= 5; z++) b[P(x, 1, z)] = BlockIds.Air;
        for (int x = 11; x <= 13; x++) { b[P(x, 1, 3)] = Shapes.Stair(stone, 0); b[P(x, 1, 5)] = Shapes.Stair(stone, 2); }
        b[P(11, 1, 4)] = Shapes.Stair(stone, 3);
        b[P(13, 1, 4)] = Shapes.Stair(stone, 1);
        await Put(b, "Haus steht");

        await BuildingShot(s, "formen_10_haus", V(-1.5, 0, 7), V(-0.5, 3.4, -7), 1.5);
        await BuildingShot(s, "formen_11_freitreppe", V(2.6, 0, -1.6), V(-0.4, 0.8, -6));
        await BuildingShot(s, "formen_12_gesims", V(-6.4, 0, -1.4), V(-4.2, 6.4, -7));
        await BuildingShot(s, "formen_13_fensterbank", V(-4.4, 0, -3.4), V(-2.6, 1.8, -7));
        await BuildingShot(s, "formen_14_pavillon", V(-6.5, 0, 0), V(-12, 3.2, -6));
        await BuildingShot(s, "formen_15_pavillon_innen", V(-13, 0, -5), V(-11.4, 3.6, -7));
        await BuildingShot(s, "formen_16_terrassen", V(7.4, 0, -2.6), V(11.5, 1, -9));
        await BuildingShot(s, "formen_17_mulde", V(12, 2, 6.2), V(12, 1, 3.4));
        await BuildingShot(s, "formen_18_halle", V(-3.6, 1, -8.4), V(3.6, 2, -12.6));
        await BuildingShot(s, "formen_19_innentreppe", V(1.2, 1, -8.6), V(3.8, 2.4, -12.6));
        await BuildingShot(s, "formen_20_podest", V(1.4, 1, -8.4), V(-3.4, 1.2, -12.4));
        await BuildingShot(s, "formen_21_oben", V(-2.4, 5, -8.6), V(3, 5, -12.4));

        // ---------------- Laufen: Freitreppe hinauf, hinein, Innentreppe ----------------
        server.SetBlocks((P(0, 1, -7), Doors.Make(BlockIds.WoodDoor, 0, true, false)), (P(0, 2, -7), Doors.Make(BlockIds.WoodDoor, 0, true, true)));
        async Task Walk(string what, Vec3d from, double yaw, double seconds, double height)
        {
            s.Player.Teleport(from);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = 0;
            await Seconds(0.4);
            var path = new List<(double Feet, double Eye, double Time)>();
            double time = 0;
            void Watch() { time += GetProcessDeltaTime(); path.Add((s.Player.Body.Position.Y, s.Player.Body.Eye.Y, time)); }
            GetTree().ProcessFrame += Watch;
            Key(Godot.Key.W, true);
            await Seconds(seconds);
            Key(Godot.Key.W, false);
            await Seconds(0.3);
            GetTree().ProcessFrame -= Watch;
            double fastest = path.Zip(path.Skip(1)).Where(p => p.Second.Time > p.First.Time).Max(p => Math.Abs(p.Second.Eye - p.First.Eye) / Math.Max(1.0 / 60, p.Second.Time - p.First.Time));
            double at = s.Player.Body.Position.Y - feet.Y;
            Note($"{what}: {path.Count} Bilder, am Ende {at:0.00} hoch bei {s.Player.Body.Position}, Blick höchstens {fastest:0.0} Blöcke je Sekunde");
            if (Math.Abs(at - height) > 0.05) Fail($"{what}: {at:0.00} hoch statt {height:0.00}");
            if (fastest > 12) Fail($"{what}: der Blick springt");
        }
        await Walk("Freitreppe hinauf und durch die Tür", V(0, 0, -2), 0, 1.6, 1);
        await Walk("Innentreppe, erster Lauf", V(4, 1, -8.6), 0, 1.4, 3);
        await Walk("Innentreppe, zweiter Lauf", V(4, 3, -12.5), Math.PI / 2, 1.6, 5);
        await Walk("Innentreppe hinunter", V(0.5, 5, -12.5), -Math.PI / 2, 1.6, 3);

        // ---------------- Nacht ----------------
        server.SetBlocks((P(0, 1, -7), Doors.Make(BlockIds.WoodDoor, 0, false, false)), (P(0, 2, -7), Doors.Make(BlockIds.WoodDoor, 0, false, true)),
            (P(-2, 2, -6), Lamps.WallTorch(BlockIds.Torch, 0)), (P(2, 2, -6), Lamps.WallTorch(BlockIds.Torch, 0)), (P(-3, 2, -13), Lamps.WallTorch(BlockIds.Torch, 0)), (P(-3, 7, -13), Lamps.WallTorch(BlockIds.Torch, 0)),
            (P(-12, 0, -6), BlockIds.Torch), (P(-4, 1, -4), BlockIds.Torch));
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await BuildingShot(s, "formen_30_nacht_haus", V(-1.5, 0, 6), V(-0.5, 3, -7), 1.5);
        await BuildingShot(s, "formen_31_nacht_freitreppe", V(3.2, 0, -2.2), V(-0.4, 0.8, -6));
        await BuildingShot(s, "formen_32_nacht_innen", V(-1, 1, -8.4), V(3.4, 2, -12.6));
        await BuildingShot(s, "formen_33_nacht_oben", V(-3, 5, -8.6), V(3, 5, -12.4));
        await BuildingShot(s, "formen_34_nacht_pavillon", V(-13.2, 0, -4.8), V(-11.4, 2.8, -7));
        s.Client.SendChat("/zeit 11");

        // ---------------- Decke im Vergleich: voll, Halbblock oben und unten, Treppe, Treppe kopfüber ----------------
        await Clear();
        ushort[] ceilings = [BlockIds.BirchPlanks, Shapes.Slab(birch, 1), Shapes.Slab(birch), Shapes.Stair(birch), Shapes.Stair(birch, 0, true)];
        var hall = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 8; x++)
        for (int z = -11; z <= -4; z++)
        {
            hall[P(x, -1, z)] = BlockIds.BirchPlanks;
            if (x is -8 or 8 || z == -11)
                for (int y = 0; y <= 3; y++) hall[P(x, y, z)] = BlockIds.BirchPlanks;
            else hall[P(x, 3, z)] = ceilings[(x + 7) / 3];
        }
        await Put(hall, "Halle steht");
        await BuildingShot(s, "formen_35_decken", V(0, 0, -2), V(0, 2.4, -9), 1.5);
        await BuildingShot(s, "formen_36_decken_links", V(-2.4, 0, -4.4), V(-4.6, 2.9, -9));
        await BuildingShot(s, "formen_37_decken_rechts", V(2.4, 0, -4.4), V(4.6, 2.9, -9));

        // ---------------- Hand und Fach ----------------
        await Clear();
        ushort[] items = [Shapes.Stair(oak), Shapes.Slab(oak), Shapes.Stair(stone), Shapes.Slab(stone), Shapes.Stair(brick), Shapes.Slab(brick), Shapes.Stair(walnut), Shapes.Slab(Material(BlockIds.MudBrick))];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 16));
        server.SetSlotForTest("Probe", 12, new ItemStack(BlockIds.LarchPlanks, 12));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Bauteile im Gepäck");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        for (int i = 0; i < 4; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"formen_40_hand_{i + 1}");
        }
        server.DropItemForTest(V(-0.6, 0.5, -2), new ItemStack(Shapes.Stair(oak), 1));
        server.DropItemForTest(V(0.6, 0.5, -2), new ItemStack(Shapes.Slab(stone), 1));
        await BuildingShot(s, "formen_41_am_boden", V(0, 0, 0), V(0, 0.3, -2));
        s.SetInventoryOpen(true);
        s.InventoryScreen.SetSearch("treppe");
        s.InventoryScreen.ShowRecipeOf(ItemCatalog.Shown(Shapes.Stair(0), s.Client.Inventory));
        await Seconds(0.8);
        Shot("formen_42_rezept");
        s.InventoryScreen.SetSearch("halbblock aus gr");
        s.InventoryScreen.ShowRecipeOf(Shapes.Slab(Material((ushort)(Masonry.Ashlar0 + 2))));
        await Seconds(0.5);
        Shot("formen_43_rezept_granit");
        s.InventoryScreen.SetSearch("");
        s.InventoryScreen.ShowRecipeOf(0);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.OpenLexicon(Selfcraft.Core.Help.Lexicon.HelpFor(Shapes.Stair(5)));
        await Seconds(0.8);
        Shot("formen_44_lexikon");
        s.OpenLexicon(Selfcraft.Core.Help.Lexicon.ItemPageId(Shapes.Stair(0)));
        await Seconds(0.8);
        Shot("formen_45_seite");
        s.CloseLexicon();
        await Seconds(0.3);
        server.ClearInventoryForTest("Probe");
    }
}
