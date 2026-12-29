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
/// Schaustücke der Baublöcke: Schindelblöcke mit Treppen und Halbblöcken, Ziegelverbände, Bleiglasfenster, Glashalbblöcke, Viertelstämme mit
/// Ecken, verrostete Metallblöcke und Bruchsteintreppen, dazu dieselben Dinge im Fach und in der Hand.
/// </summary>
public partial class Probe
{
    private async Task BuildBlocksLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        var b = new Dictionary<BlockPos, ushort>();
        void Put(int x, int y, int z, ushort id) => b[P(x, y, z)] = id;

        // freie, ebene Fläche
        server.SetBlocks([.. from x in Enumerable.Range(-22, 45) from z in Enumerable.Range(-30, 45) from up in Enumerable.Range(-1, 9)
            select (P(x, up, z), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 12.5);
        s.Player.Body.Yaw = 0;
        await Seconds(1.0);
        s.Hud.Visible = false;

        async Task Show(Vec3d from, Vec3d to, string name, float fov = 55) =>
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X, feet.Y, feet.Z) + from), s.Renderer.ToLocal(new Vec3d(feet.X, feet.Y, feet.Z) + to)), name, fov, 0.6);

        async Task Build(string what)
        {
            server.SetBlocks([.. b.Select(e => (e.Key, e.Value))]);
            var last = b.Last(e => e.Value != BlockIds.Air);
            await Until(() => s.Client.World.GetBlock(last.Key) == last.Value, 8, what);
            await Seconds(1.2);
        }

        void Clear()
        {
            server.SetBlocks([.. b.Keys.Select(p => (p, BlockIds.Air))]);
            b.Clear();
        }

        // ---- Schindeln: je Sorte eine kleine Dachfläche aus Block, Treppe und Halbblock
        for (int k = 0; k < Shingles.Count; k++)
        {
            int x = (k < 5 ? k : k - 5) * 3 - (k < 5 ? 7 : 6), z = k < 5 ? 0 : -8;
            int m = Shapes.FirstCount + k;
            for (int dx = 0; dx < 2; dx++)
            {
                Put(x + dx, 0, z, Shingles.Block(k));
                Put(x + dx, 1, z, Shapes.Stair(m, 0));
                Put(x + dx, 0, z - 1, Shingles.Block(k));
                Put(x + dx, 1, z - 1, Shingles.Block(k));
                Put(x + dx, 2, z - 1, Shapes.Stair(m, 0));
                Put(x + dx, 0, z + 1, Shapes.Slab(m));
            }
        }
        await Build("Schindeln");
        await Show(new Vec3d(0.5, 3.6, 6.5), new Vec3d(0, 0.6, -0.5), "01_schindeln_a", 62);
        await Show(new Vec3d(-6, 2.2, 3.2), new Vec3d(-6, 0.8, -0.5), "02_schindeln_nah", 45);
        await Show(new Vec3d(0.5, 5.5, -2.5), new Vec3d(-0.5, 0.6, -8.5), "03_schindeln_b", 62);
        await Show(new Vec3d(4, 2.4, -4.2), new Vec3d(4, 0.8, -8.5), "04_schindeln_kupfer_nah", 45);
        Clear();

        // ---- Ziegelverbände: je Farbe eine Säule, unten Läufer, Mitte Grenadier, oben Kopf, links die Mauer
        for (int c = 0; c < BrickCourses.Colours; c++)
        {
            int x = c * 4 - 16;
            for (int y = 0; y < 6; y++)
            for (int dx = 0; dx < 3; dx++)
            {
                int bond = y / 2;
                Put(x + dx, y, 0, BrickCourses.Exists(c, bond) ? BrickCourses.Block(c, bond) : BrickCourses.Wall(c));
            }
        }
        await Build("Verbände");
        await Show(new Vec3d(-8, 3, 11), new Vec3d(-8, 3, 0), "05_verbaende_links", 55);
        await Show(new Vec3d(8, 3, 11), new Vec3d(8, 3, 0), "06_verbaende_rechts", 55);
        await Show(new Vec3d(-13, 3, 4.6), new Vec3d(-13, 3, 0), "07_verbaende_nah", 55);
        Clear();

        // ---- Bleiglasfenster: ein großes aus Eiche und je Holz eines in einer Kalksteinwand, dahinter Farbe
        for (int x = -19; x <= 19; x++)
        for (int y = 0; y < 5; y++) Put(x, y, 0, BlockIds.Limestone);
        for (int w = 0; w < LeadedGlass.Woods; w++)
        {
            int x = w * 3 - 17;
            for (int y = 1; y < 3; y++) Put(x, y, 0, LeadedGlass.Block(w));
            Put(x, 1, -2, BlockIds.BrickWall);
            Put(x, 2, -2, BlockIds.BrickWall);
        }
        await Build("Fenster");
        await Show(new Vec3d(-9, 2.4, 9), new Vec3d(-9, 1.8, 0), "08_bleiglas_links", 58);
        await Show(new Vec3d(9, 2.4, 9), new Vec3d(9, 1.8, 0), "09_bleiglas_rechts", 58);
        await Show(new Vec3d(-15.6, 2.3, 3), new Vec3d(-15.8, 1.9, 0), "10_bleiglas_nah", 48);
        Clear();
        for (int x = -4; x <= 4; x++)
        for (int y = 0; y < 5; y++) Put(x, y, 0, x is >= -2 and <= 2 && y is >= 1 and <= 3 ? LeadedGlass.Block(0) : BlockIds.BrickWall);
        for (int x = -3; x <= 3; x++) { Put(x, 0, -3, BlockIds.Planks); Put(x, 1, -3, BlockIds.BirchLog); Put(x, 2, -3, BlockIds.Planks); }
        await Build("großes Fenster");
        await Show(new Vec3d(1.4, 2.4, 6), new Vec3d(0.4, 2.2, 0), "11_bleiglas_gross", 55);
        Clear();

        // ---- Glashalbblöcke: unten als Platten, aufrecht als Wändchen, davor und dahinter etwas zum Durchsehen
        ushort[] glass = [Glazing.Block, GlazeIds.QuartzGlass, GlazeIds.RoseGlass, GlazeIds.SmokyGlass, GlazeIds.GreenGlass, GlazeIds.VioletGlass, GlazeIds.BlueGlass,
            GlazeIds.RedGlass, GlazeIds.YellowGlass, GlazeIds.BrownGlass];
        for (int i = 0; i < glass.Length; i++)
        {
            int m = Array.FindIndex(Shapes.Materials, e => e.Block == glass[i]), x = i * 2 - 10;
            Put(x, 0, 0, Shapes.Slab(m));
            Put(x + 1, 0, 0, Shapes.Slab(m));
            Put(x, 0, -2, Shapes.Slab(m, 4));
            Put(x + 1, 0, -2, Shapes.Slab(m, 4));
            Put(x, 1, -2, Shapes.Slab(m, 4));
            Put(x, 0, -3, BlockIds.Planks);
            Put(x + 1, 0, -3, BlockIds.BrickWall);
            Put(x, 1, -3, BlockIds.BirchLog);
        }
        await Build("Glas");
        await Show(new Vec3d(-5, 3.2, 5.5), new Vec3d(-5, 0.5, -1), "12_glashalbbloecke_links", 58);
        await Show(new Vec3d(5, 3.2, 5.5), new Vec3d(5, 0.5, -1), "13_glashalbbloecke_rechts", 58);
        Clear();

        // ---- Viertelstämme: je Holz mit und ohne Rinde, stehend und liegend
        for (int w = 0; w < TimberworkPack.Woods.Length; w++)
        {
            int at = Array.IndexOf(TimberworkPack.TimberWoods, w);
            if (at < 0) at = TimberworkPack.TimberWoods.Length + Array.IndexOf(TimberworkPack.MoreTimberWoods, w);
            int x = (w % 6) * 5 - 15, z = w < 6 ? 0 : -7;
            for (int bare = 0; bare < 2; bare++)
            {
                for (int y = 0; y < 2; y++) Put(x + bare * 2, y, z, TimberworkPack.TimberId(at, bare, LaidLogs.Upright));
                Put(x + bare * 2, 0, z + 2, TimberworkPack.TimberId(at, bare, LaidLogs.AlongX));
                Put(x + bare * 2 + 1, 0, z + 2, TimberworkPack.TimberId(at, bare, LaidLogs.AlongX));
            }
        }
        await Build("Viertelstämme");
        await Show(new Vec3d(-7.5, 4, 8), new Vec3d(-7.5, 0.5, 0), "14_viertel_links", 58);
        await Show(new Vec3d(7.5, 4, 8), new Vec3d(7.5, 0.5, 0), "15_viertel_rechts", 58);
        await Show(new Vec3d(0.5, 6, 3), new Vec3d(0, 0, -6), "16_viertel_hinten", 62);
        await Show(new Vec3d(-12.5, 2.4, 5), new Vec3d(-13, 0.8, 1), "17_viertel_nah", 45);
        Clear();

        // ---- Blockhausecken: Eiche mit Rinde, Kiefer ohne, Mammutbaum mit Rinde; Wände aus liegenden Vierteln
        (int Wood, int Bare)[] huts = [(0, 0), (2, 1), (8, 0)];
        for (int i = 0; i < huts.Length; i++)
        {
            var (w, bare) = huts[i];
            int at = Array.IndexOf(TimberworkPack.TimberWoods, w), x = i * 7 - 7;
            for (int y = 0; y < 4; y++)
            {
                Put(x, y, 0, TimberworkPack.CornerId(w, bare, 0));
                for (int d = 1; d <= 3; d++)
                {
                    Put(x, y, -d, TimberworkPack.TimberId(at, bare, LaidLogs.AlongZ));
                    Put(x - d, y, 0, TimberworkPack.TimberId(at, bare, LaidLogs.AlongX));
                }
                Put(x - 4, y, 0, TimberworkPack.CornerId(w, bare, 1));
            }
        }
        await Build("Ecken");
        await Show(new Vec3d(4, 4.5, 8), new Vec3d(-1.5, 1.6, -1), "18_ecken", 60);
        await Show(new Vec3d(-4.6, 3.2, 3.4), new Vec3d(-6.8, 2, 0), "19_ecke_nah", 45);
        Clear();

        // ---- Rost und Bruchstein
        for (int k = 0; k < Corroded.Count; k++)
            for (int y = 0; y < 2; y++)
            {
                Put(k * 3 - 8, y, 0, Corroded.Block(k));
                Put(k * 3 - 7, y, 0, Corroded.Block(k));
            }
        int[] rocks = [0, 1, 2, 7, 9, 20];
        for (int i = 0; i < rocks.Length; i++)
        {
            int m = Array.FindIndex(Shapes.Materials, e => e.Block == StoneWalls.Cobble(rocks[i])), x = i * 3 + 1;
            Put(x, 0, -1, StoneWalls.Cobble(rocks[i]));
            Put(x + 1, 0, -1, StoneWalls.Cobble(rocks[i]));
            Put(x, 1, -1, Shapes.Stair(m, 0));
            Put(x + 1, 1, -1, Shapes.Slab(m));
            Put(x, 0, 0, Shapes.Stair(m, 0));
            Put(x + 1, 0, 0, Shapes.Slab(m));
        }
        await Build("Rost und Bruchstein");
        await Show(new Vec3d(-4.5, 2.6, 5), new Vec3d(-4.5, 0.9, 0), "20_rost", 52);
        await Show(new Vec3d(9, 4, 6.5), new Vec3d(9, 0.6, -0.5), "21_bruchstein", 62);
        Clear();

        // ---- dieselben Dinge im Fach
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
        int slot = 0;
        ushort[] things =
        [
            .. Enumerable.Range(0, Shingles.Count).Select(Shingles.Block),
            BrickCourses.Block(0, 0), BrickCourses.Block(0, 1), BrickCourses.Block(0, 2), BrickCourses.Block(1, 0), BrickCourses.Block(4, 0),
            LeadedGlass.Block(0), LeadedGlass.Block(5),
            Corroded.Block(0), Corroded.Block(1), Corroded.Block(2),
            TimberworkPack.TimberId(6, 0, 0), TimberworkPack.TimberId(11, 1, 0),
            TimberworkPack.CornerId(0, 0, 0), TimberworkPack.CornerId(3, 1, 0),
            Shapes.Slab(Array.FindIndex(Shapes.Materials, e => e.Block == Glazing.Block)), Shapes.Slab(Array.FindIndex(Shapes.Materials, e => e.Block == GlazeIds.BlueGlass)),
            Shapes.Stair(Shapes.FirstCount), Shapes.Slab(Shapes.FirstCount + Shingles.Copper),
            Shapes.Stair(Array.FindIndex(Shapes.Materials, e => e.Block == StoneWalls.Cobble(1))),
            Glazing.Block, GlazeIds.BlueGlass, // die vollen Blöcke zum Vergleich der Symbole
        ];
        // erst die Schnellleiste, dann die Taschen; die vier Plätze für Beutel dazwischen bleiben, wie sie sind
        foreach (ushort id in things)
        {
            server.SetSlotForTest("Probe", slot++, new ItemStack(id, 8));
            if (slot == Inventory.HotbarSize) slot = Inventory.FirstContent;
        }
        await Seconds(0.8);
        s.SetInventoryOpen(true);
        await Seconds(1.0);
        Shot("22_fach");
        s.SetInventoryOpen(false);

        // ---- und in der Hand
        ushort[] held =
        [
            Shingles.Block(Shingles.Copper), BrickCourses.Block(0, 2), LeadedGlass.Block(0), TimberworkPack.CornerId(0, 0, 0),
            Shapes.Slab(Array.FindIndex(Shapes.Materials, e => e.Block == GlazeIds.RedGlass)), Corroded.Block(Corroded.Riveted),
        ];
        s.Player.Body.Pitch = -0.1;
        for (int i = 0; i < held.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(held[i], 1));
            await Until(() => s.Client.Inventory[0].Id == held[i], 3, $"in der Hand: {ItemRegistry.Get(held[i]).Name}");
            s.Client.SelectSlot(0);
            await Seconds(0.8);
            Shot($"23_hand_{i}");
        }
        server.ClearInventoryForTest("Probe");
    }
}
