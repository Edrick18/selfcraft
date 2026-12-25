using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Einrichten: Dächer. Drei Häuser (Lehmhütte mit Walmdach aus Stroh, Holzhaus mit Ziegeldach und Anbau, Steinhaus mit
/// Schieferdach und Gaube) von außen, von oben, von innen und nachts, dazu alle Deckungen in einer Reihe und in der Hand.
/// </summary>
public partial class Probe
{
    private async Task RoofsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();

        void Walls(int x0, int x1, int z0, int z1, int high, ushort wall, ushort corner, ushort floor)
        {
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                b[P(x, -1, z)] = floor;
                bool ex = x == x0 || x == x1, ez = z == z0 || z == z1;
                if (ex || ez)
                    for (int y = 0; y < high; y++) b[P(x, y, z)] = ex && ez ? corner : wall;
            }
        }
        void Saddle(RoofKind k, int x0, int x1, int y, int z0, int z1, ushort gable)
        {
            for (; z0 <= z1; z0++, z1--, y++)
            {
                for (int x = x0; x <= x1; x++)
                    if (z0 == z1) b[P(x, y, z0)] = Roofs.Ridge(k, 0);
                    else (b[P(x, y, z0)], b[P(x, y, z1)]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
                for (int z = z0 + 1; z < z1; z++) b[P(x0, y, z)] = b[P(x1, y, z)] = gable;
            }
        }
        void Hipped(RoofKind k, int x0, int x1, int y, int z0, int z1)
        {
            for (; x0 <= x1 && z0 <= z1; x0++, x1--, z0++, z1--, y++)
            {
                for (int z = z0; z <= z1; z++) (b[P(x0, y, z)], b[P(x1, y, z)]) = (Roofs.Slope(k, 1), Roofs.Slope(k, 3));
                for (int x = x0; x <= x1; x++) (b[P(x, y, z0)], b[P(x, y, z1)]) = z0 == z1 ? (Roofs.Ridge(k), Roofs.Ridge(k)) : (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
            }
        }
        // Anbau nach Süden: vorn Giebel aus dem Stoff der Wand, hinten bis an das Dach des Hauses
        void Wing(RoofKind k, int x0, int x1, int y, int z1, Func<int, int> back, ushort gable)
        {
            for (; x0 <= x1; x0++, x1--, y++)
            {
                for (int z = z1; z > back(y); z--)
                {
                    if (x0 == x1) b[P(x0, y, z)] = Roofs.Ridge(k, 1);
                    else (b[P(x0, y, z)], b[P(x1, y, z)]) = (Roofs.Slope(k, 1), Roofs.Slope(k, 3));
                    if (z == z1) for (int x = x0 + 1; x < x1; x++) b[P(x, y, z)] = gable;
                }
                for (int x = x0 + 1; x < x1; x++) b[P(x, y, back(y))] = BlockIds.Air; // innen offen
            }
        }
        void Hole(int x, int z, params int[] ys) { foreach (int y in ys) b[P(x, y, z)] = BlockIds.Air; }

        // Lehmhütte mit Walmdach
        Walls(-15, -9, -10, -6, 3, BlockIds.Cob, BlockIds.Cob, BlockIds.Dirt);
        Hipped(RoofKind.Thatch, -15, -9, 3, -10, -6);
        Hole(-12, -6, 0, 1);
        Hole(-9, -8, 1);

        // Holzhaus, Satteldach mit First, Anbau nach vorn
        Walls(-5, 4, -12, -6, 3, BlockIds.Planks, BlockIds.LogPlaced, BlockIds.Planks);
        Walls(-4, 0, -6, -2, 3, BlockIds.Planks, BlockIds.LogPlaced, BlockIds.Planks);
        for (int x = -3; x <= -1; x++) Hole(x, -6, 0, 1, 2);
        Saddle(RoofKind.Tile, -5, 4, 3, -12, -6, BlockIds.Planks);
        Wing(RoofKind.Tile, -4, 0, 3, -2, y => -6 - (y - 3), BlockIds.Planks);
        Hole(-2, -2, 0, 1);
        Hole(2, -6, 1);
        b[P(2, 1, -6)] = Glazing.Lattice;
        b[P(-2, 3, -2)] = Glazing.Lattice;
        b[P(4, 1, -9)] = Glazing.Lattice + 1;
        b[P(2, 4, -7)] = b[P(3, 4, -7)] = Glazing.Slope; // Dachfenster

        // Steinhaus, gerade Tiefe, Gaube
        Walls(8, 15, -13, -6, 3, BlockIds.DryStoneWall, BlockIds.DryStoneWall, BlockIds.Planks);
        Saddle(RoofKind.Slate, 8, 15, 3, -13, -6, BlockIds.DryStoneWall);
        for (int x = 10; x <= 12; x++) b[P(x, 4, -7)] = x == 11 ? Glazing.Lattice : BlockIds.DryStoneWall;
        b[P(11, 3, -7)] = BlockIds.Planks; // Fensterbrett
        Wing(RoofKind.Slate, 10, 12, 5, -7, y => y == 5 ? -8 : -9, BlockIds.DryStoneWall);
        Hole(13, -6, 0, 1);
        b[P(10, 1, -6)] = Glazing.Lattice;
        b[P(8, 4, -9)] = b[P(8, 4, -10)] = Glazing.Lattice + 1;

        b[P(-14, 0, -9)] = b[P(-4, 0, -7)] = b[P(3, 0, -11)] = b[P(9, 0, -7)] = b[P(14, 0, -12)] = BlockIds.Torch;

        // Alle Deckungen in einer Reihe, auf vier Pfosten: Darunter kann man stehen und gegen den Himmel hinaufsehen. Die letzte ragt einen Block über den Platz hinaus
        for (int z = 3; z <= 9; z++)
            for (int y = -1; y <= 6; y++) b[P(17, y, z)] = y < 0 ? Soil.Grass(2) : BlockIds.Air;
        foreach (var kind in Enum.GetValues<RoofKind>())
        {
            int x0 = -16 + 5 * (int)kind;
            foreach (int x in (int[])[x0, x0 + 3])
            foreach (int z in (int[])[4, 8])
            for (int y = 0; y < 2; y++)
                b[P(x, y, z)] = BlockIds.LogPlaced;
            Saddle(kind, x0, x0 + 3, 2, 4, 8, BlockIds.Planks);
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => Roofs.Is(s.Client.World.GetBlock(P(0, 6, -9))), 10, "Dächer stehen");
        await Seconds(1.5);

        Task High(string name, Vec3d from, Vec3d to) => HighShot(s, name, from, to);

        await BuildingShot(s, "dach_01_huette", V(-10, 0, 0), V(-12, 2.6, -8), 1.5);
        await High("dach_02_huette_oben", V(-6, 7, -1), V(-12, 3.4, -8));
        await BuildingShot(s, "dach_03_huette_innen", V(-14, 0, -7), V(-10.5, 4.2, -8.6));
        await BuildingShot(s, "dach_04_holzhaus", V(3.6, 0, 1), V(-0.6, 3.2, -7), 1);
        await High("dach_05_holzhaus_oben", V(6, 9, 0), V(-1, 4, -8));
        await High("dach_06_kehle", V(1.5, 5, -3), V(-0.6, 4.4, -7));
        await BuildingShot(s, "dach_07_holzhaus_innen", V(-3, 0, -11), V(0, 4.6, -7.6));
        await BuildingShot(s, "dach_08_steinhaus", V(12.5, 0, 1), V(11.6, 3.6, -8), 1);
        await High("dach_09_steinhaus_oben", V(6, 9, -1), V(12, 5, -8.6));
        await High("dach_10_gaube", V(9, 6, -4), V(11.2, 5.4, -8));
        await BuildingShot(s, "dach_11_steinhaus_innen", V(14, 0, -12), V(10.6, 5, -8));
        await High("dach_12_reihe_links", V(-8, 5, 13), V(-8.4, 2.6, 7));
        await High("dach_13_reihe_rechts", V(7, 5, 13), V(6.6, 2.6, 7));
        foreach (var kind in Enum.GetValues<RoofKind>())
            await BuildingShot(s, $"dach_2{(int)kind}_innen_{Roofs.Kinds[(int)kind].Key}", V(-15.4 + 5 * (int)kind, 0, 7.4), V(-14.2 + 5 * (int)kind, 3.6, 4.6));

        // ---------------- Schnee ----------------
        server.AirTemperatureForTest = -6;
        s.Client.SendChat("/wetter regen");
        await Until(() => s.Client.Weather.Snowing, 6, "es schneit");
        server.SettleSnowForTest(feet, 24);
        await Until(() => s.Client.World.GetBlock(P(0, 7, -9)) == BlockIds.SnowLayer, 6, "Schnee auf dem First");
        s.Client.SendChat("/wetter klar");
        await Seconds(1.5);
        await High("dach_30_schnee", V(6, 9, 0), V(-1, 4, -8));
        await BuildingShot(s, "dach_31_schnee_steinhaus", V(12.5, 0, 1), V(11.6, 3.6, -8), 1);
        await High("dach_32_schnee_reihe_links", V(-8, 5, 13), V(-8.4, 2.6, 7));
        await High("dach_33_schnee_reihe_rechts", V(7, 5, 13), V(6.6, 2.6, 7));
        server.AirTemperatureForTest = 12;
        server.SettleSnowForTest(feet, 24);
        await Until(() => s.Client.World.GetBlock(P(0, 7, -9)) == BlockIds.Air, 6, "der Schnee ist getaut");

        // ---------------- Nacht ----------------
        server.SetBlocks((P(-11, 0, -5), BlockIds.Torch), (P(1, 0, -4), BlockIds.Torch), (P(11, 0, -4), BlockIds.Torch));
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await BuildingShot(s, "dach_40_nacht_holzhaus", V(3.6, 0, 1), V(-0.6, 3.2, -7), 1);
        await BuildingShot(s, "dach_41_nacht_huette_innen", V(-14, 0, -7), V(-10.5, 4.2, -8.6));
        await BuildingShot(s, "dach_42_nacht_holzhaus_innen", V(-3, 0, -11), V(0, 4.6, -7.6));
        await BuildingShot(s, "dach_43_nacht_steinhaus_innen", V(14, 0, -12), V(10.6, 5, -8));
        s.Client.SendChat("/zeit 11");
        await Seconds(1);

        // ---------------- Brenngrube, Hand und Fach ----------------
        server.ClearInventoryForTest("Probe");
        ushort[] items = [.. RoofingItems.Ids, Roofs.Slope(RoofKind.Thatch), Roofs.Slope(RoofKind.Tile), Roofs.Ridge(RoofKind.Tile), Roofs.Slope(RoofKind.Copper), Roofs.Ridge(RoofKind.Slate)];
        ushort[] pack = [Roofs.Slope(RoofKind.Shingle), Roofs.Slope(RoofKind.Slate), Roofs.Slope(RoofKind.Sheet), Roofs.Ridge(RoofKind.Thatch), Roofs.Ridge(RoofKind.Shingle), Roofs.Ridge(RoofKind.Copper), Roofs.Ridge(RoofKind.Sheet)];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 16));
        for (int i = 0; i < pack.Length; i++) server.SetSlotForTest("Probe", 10 + i, new ItemStack(pack[i], 16));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Dächer im Gepäck");
        await BuildingShot(s, "dach_49_vor_dem_haus", V(6, 0, 1), V(6, 1.2, -8));
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.6);
            Shot($"dach_5{i}_hand");
        }
        for (int i = 0; i < pack.Length; i++) // die übrigen Dächer ebenso in die Hand
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(pack[i], 16));
            await Until(() => s.Client.Inventory[0].Id == pack[i], 3, "Dach in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"dach_6{i}_hand");
        }
        server.SetSlotForTest("Probe", 0, new ItemStack(items[0], 16));
        for (int i = 0; i < 4; i++) server.DropItemForTest(V(-1.2 + 0.8 * i, 0.5, -0.5), new ItemStack(items[i], 1));
        // Daneben zwei Stapel wie in der Brenngrube
        server.SetBlocks((P(3, 0, 0), BlockIds.GroundStorage), (P(4, 0, 0), BlockIds.GroundStorage));
        await Until(() => s.Client.World.GetBlock(P(4, 0, 0)) == BlockIds.GroundStorage, 3, "Platz am Boden");
        server.PutInContainerForTest(P(3, 0, 0), 0, new ItemStack(ItemIds.RawRoofTile, 32));
        server.PutInContainerForTest(P(4, 0, 0), 0, new ItemStack(ItemIds.RoofTile, 21));
        await Until(() => s.DisplayView.PartsAt(P(3, 0, 0)) > 0 && s.DisplayView.PartsAt(P(4, 0, 0)) > 0, 3, "Dachziegel gestapelt");
        await BuildingShot(s, "dach_70_am_boden", V(0, 0, 1.4), V(0, 0.2, -0.5));
        await BuildingShot(s, "dach_71_stapel", V(3.5, 0, 2), V(3.5, 0.2, 0));
        s.SetInventoryOpen(true);
        s.InventoryScreen.SetSearch("dach");
        s.InventoryScreen.ShowRecipeOf(Roofs.Slope(RoofKind.Tile));
        await Seconds(0.8);
        Shot("dach_72_fach_schraege");
        s.InventoryScreen.ShowRecipeOf(Roofs.Ridge(RoofKind.Tile));
        await Seconds(0.5);
        Shot("dach_73_fach_first");
        s.InventoryScreen.SetSearch("");
        s.SetInventoryOpen(false);
        s.OpenLexicon("guide:dach");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:dach", 3, "Lexikon: Dächer");
        await Seconds(0.5);
        Shot("dach_74_lexikon");
        if (s.LexiconScreen.Overflow() is { } wide) Fail("Lexikon: " + wide);
        foreach (bool down in (bool[])[true, false])
            Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.H, Keycode = Godot.Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
