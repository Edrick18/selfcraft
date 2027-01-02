using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Hearth: <c>HearthStove</c> Kachelöfen in der Stube, Rohr durch die Wand, Feuer, Infozeile, Sitzen und Liegen; <c>HearthParquet</c> Böden, Treppen und Blöcke, Verlegen mit der
/// Maus; <c>HearthMosaic</c> fertige Muster an Boden, Wand und Becken, das Fenster, Legen und Abnehmen, dazu tausende nebeneinander; <c>HearthThings</c> Symbole, Hand, Boden.
/// </summary>
public partial class Probe
{
    private const int HearthUp = 2, HearthSouth = 4;

    private async Task HearthRoom(GameSession s, int cx, int y, int cz, int wide)
    {
        // Rückwand und Seiten aus Putz und Ziegeln, damit sich der Ofen abhebt
        await ClutterSet(s, [.. from x in Enumerable.Range(-wide, wide * 2 + 1) from up in Enumerable.Range(0, 5) select (new BlockPos(cx + x, y + up, cz - 1), up < 1 ? BlockIds.PinePlanks : BlockIds.Limestone)], "Stube");
    }

    private async Task HearthStove(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 5);
        await HearthRoom(s, cx, y, cz, 11);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);

        // drei Öfen: klein mit Rohr und Knie durch die Wand, groß mit Bank, glasiert über Eck
        var put = new List<(BlockPos, ushort)>
        {
            (At(-7), HearthIds.MakeFirebox(3, 0)), (At(-7, 1), HearthIds.MakeTop(3)), (At(-7, 2), HearthIds.Pipe), (At(-7, 3), HearthIds.Elbow), (At(-7, 3, -1), HearthIds.Pipe), (At(-7, 4, -1), HearthIds.Pipe), (At(-7, 5, -1), HearthIds.Pipe),
            (At(0), HearthIds.MakeFirebox(13, 0)), (At(-1), HearthIds.MakeTop(13)), (At(0, 1), HearthIds.MakeTop(13)), (At(-1, 1), HearthIds.MakeTop(13)), (At(0, 2), HearthIds.Pipe), (At(0, 3), HearthIds.Pipe), (At(0, 4), HearthIds.Pipe),
            (At(1), HearthIds.MakeBench(13, 0)), (At(2), HearthIds.MakeBench(13, 0)),
            (At(7), HearthIds.MakeFirebox(15, 0)), (At(7, 1), HearthIds.MakeTop(15)), (At(8), HearthIds.MakeTop(15)), (At(8, 1), HearthIds.MakeTop(15)), (At(7, 2), HearthIds.Pipe), (At(7, 3), HearthIds.Pipe), (At(7, 4), HearthIds.Pipe),
            (At(8, 0, 1), HearthIds.MakeBench(15, 1)), (At(8, 0, 2), HearthIds.MakeBench(15, 1)), (At(6), HearthIds.MakeBench(15, 0)),
        };
        await ClutterSet(s, put, "Öfen");
        await FurnishShot(s, Eye(0.5, 2.4, 9.5), Eye(0.5, 1.2, 0), "oefen", 75);
        foreach (var (x, name) in ((int, string)[])[(-7, "klein"), (0, "gross"), (7, "glasiert")])
        {
            await FurnishShot(s, Eye(x + 2.4, 1.9, 4.2), Eye(x + 0.6, 1.0, 0.5), $"ofen_{name}", 58);
            await FurnishShot(s, Eye(x + 0.5, 0.9, 2.2), Eye(x + 0.5, 0.6, 0.5), $"ofen_{name}_nah", 50);
        }
        var fire = At(0);
        server.SetTileStoveForTest(fire, 78, true);
        server.SetTileStoveForTest(At(7), 60);
        await HouseWaits(() => HearthIds.IsLit(s.Client.World.GetBlock(fire)) && TileStove.View(s.Client.Displays.GetValueOrDefault(fire)) is { Lit: true }, "Der Ofen brennt nicht");
        await FurnishShot(s, Eye(1.6, 1.2, 2.6), Eye(0.5, 0.6, 0.5), "feuer", 50, 1.5);
        server.SetTileStoveForTest(At(-7), 50, true);
        await FurnishShot(s, Eye(-9.5, 2.6, -5), Eye(-6.5, 3.4, -0.5), "rohr_durch_die_wand", 60, 3);
        s.Client.SendChat("/zeit 23");
        await Seconds(1);
        server.SetTileStoveForTest(fire, 78, true); // der Sprung der Uhr hat das Holz verbrannt
        await Seconds(0.5);
        await FurnishShot(s, Eye(2.9, 1.9, 4.8), Eye(0.6, 0.9, 0.5), "feuer_nachts", 60, 1.5);
        s.Client.SendChat("/zeit 11");
        await Seconds(0.6);

        // Infozeile an Feuerraum, Aufsatz und Bank
        await RuinsStand(s, Eye(0.5, 0.01, 2.6));
        s.Hud.Visible = true;
        foreach (var (at, name) in ((Vec3d, string)[])[(Eye(0.5, 0.5, 0.9), "feuerraum"), (Eye(-0.5, 1.5, 0.9), "aufsatz"), (Eye(1.6, 0.4, 0.7), "bank")])
        {
            Face(s, at);
            await Seconds(0.7);
            Shot($"info_{name}");
        }

        // Sitzen und liegen mit der Maus
        Face(s, Eye(1.6, 0.4, 0.7));
        await Seconds(0.3);
        await Click(s);
        await Seconds(1);
        Shot("auf_der_bank");
        if (s.Client.OwnSeat is null) Fail("Auf der Ofenbank sitzt man nicht");
        await RuinsStand(s, Eye(1.5, 0.01, 2.6));
        await Seconds(0.3);
        s.Client.SendChat("/zeit 22");
        await Seconds(0.8);
        server.SetTileStoveForTest(fire, 78, true);
        Face(s, Eye(1.6, 0.4, 0.7));
        await Seconds(0.4);
        server.SetTirednessForTest("Probe", 10);
        ShiftKey(true);
        await Seconds(0.2);
        await Click(s);
        ShiftKey(false);
        await Until(() => s.Player.SleepBlend > 0.99, 4, "liegt auf der Ofenbank");
        Shot("liegt_auf_der_bank");
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        await RuinsStand(s, Eye(0.5, 0.01, 6.5));
        s.Hud.Visible = false;

        // alle Farben nebeneinander
        await ClutterSet(s, [.. from x in Enumerable.Range(-11, 23) from up in Enumerable.Range(0, 5) from z in Enumerable.Range(0, 3) select (At(x, up, z), BlockIds.Air)], "Abgeräumt");
        await ClutterSet(s, [.. from c in Enumerable.Range(0, HearthIds.Colors) from p in Enumerable.Range(0, 2) select (At(-10 + c, p), p == 0 ? HearthIds.MakeFirebox(c, 0) : HearthIds.MakeTop(c))], "Farben");
        await FurnishShot(s, Eye(-5, 1.7, 5.2), Eye(-5, 0.9, 0.5), "farben_keramik", 72);
        await FurnishShot(s, Eye(5, 1.7, 5.2), Eye(5, 0.9, 0.5), "farben_glasur", 72);
    }

    private async Task HearthParquet(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 18);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 14.5));
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, g + up, cz + z);

        // Fünf Muster als Böden aus vollen Blöcken, je 4 × 8, und darüber eine zweite Reihe in anderen Hölzern
        int[] woods = [0, 1, 3, 5, 2, 4, 7, 9, 10, 11];
        await ClutterSet(s, [.. from p in Enumerable.Range(0, 5) from x in Enumerable.Range(0, 4) from z in Enumerable.Range(0, 12)
            select (At(-10 + p * 4 + x, 0, z), HearthIds.MakeParquet(woods[p + (z < 6 ? 0 : 5)], (ParquetPattern)p))], "Böden");
        await WallShot(s, cx, g + 8, cz + 15, cx, g + 0.5, cz + 5, "parkett", 72);
        for (int p = 0; p < 5; p++)
        {
            await WallShot(s, cx - 8 + p * 4, g + 2.7, cz + 13.4, cx - 8 + p * 4, g + 1, cz + 9, $"parkett_{Parquet.Looks[p].Key}", 60);
            await WallShot(s, cx - 8 + p * 4, g + 4.6, cz + 3.2, cx - 8 + p * 4, g + 1, cz + 3, $"parkett_{Parquet.Looks[p].Key}_oben", 50);
        }
        await WallShot(s, cx - 9, g + 2.6, cz + 24, cx + 2, g + 1, cz + 4, "parkett_flach", 50);

        // Dünner Belag auf Brettern, Treppen und Halbblöcken, mit Rand aus einem zweiten Muster
        ushort stair = Shapes.Ids.First(i => Shapes.IsStair(i) && Shapes.MaterialOf(i) == BlockIds.Planks), slab = Shapes.Ids.First(i => Shapes.IsSlab(i) && Shapes.MaterialOf(i) == BlockIds.Planks);
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 20) from z in Enumerable.Range(0, 12) select (At(x, 0, z), BlockIds.Planks),
            .. from x in Enumerable.Range(-3, 5) from k in Enumerable.Range(0, 3) from up in Enumerable.Range(1, k + 1) select (At(x, up, 3 - k), up == k + 1 ? stair : BlockIds.Planks),
            .. from x in Enumerable.Range(3, 3) select (At(x, 1, 2), slab)], "Treppe");
        var laid = new List<(BlockPos At, int Face, string Look, int Hue, int Turn)>();
        for (int x = -10; x < 10; x++) for (int z = 0; z < 12; z++)
            if (x is not (>= -3 and <= 1) || z > 3) if (x is not (>= 3 and <= 5) || z != 2) laid.Add((At(x, 0, z), HearthUp, z == 11 || x is -10 or 9 ? "parquet_strip" : "parquet_herringbone", z == 11 || x is -10 or 9 ? 6 : 0, 0));
        for (int x = -3; x <= 1; x++) for (int k = 0; k < 3; k++) foreach (int face in (int[])[HearthUp, HearthSouth, 5, 0, 1]) laid.Add((At(x, k + 1, 3 - k), face, "parquet_strip", 0, 0));
        for (int x = 3; x <= 5; x++) foreach (int face in (int[])[HearthUp, HearthSouth]) laid.Add((At(x, 1, 2), face, "parquet_cube", 5, 0));
        await WallDress(s, laid);
        await WallShot(s, cx + 1, g + 3.6, cz + 9.5, cx, g + 1.2, cz + 3, "belag", 65);
        await WallShot(s, cx - 1, g + 3.2, cz + 6.2, cx - 1, g + 1.9, cz + 2.4, "belag_treppe", 55);
        await WallShot(s, cx + 4.5, g + 2.6, cz + 4.6, cx + 4.5, g + 1.3, cz + 2.3, "belag_halbblock", 50);

        // Mit der Maus: Muster wählen, verlegen, wieder abnehmen
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 20) from z in Enumerable.Range(0, 12) select (At(x, 0, z), BlockIds.Air)], "abgeräumt");
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 20) from z in Enumerable.Range(0, 12) select (At(x, 0, z), BlockIds.Stone)], "Steinboden");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(HearthIds.Staves, 10));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.FlintKnife, 1));
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 9.5));
        await Until(() => s.Client.Inventory[0].Count == 10, 4, "Stäbe im Fach");
        s.Client.SelectSlot(0);
        s.Hud.Visible = true;
        var target = At(0, 0, 7);
        Face(s, new Vec3d(cx + 0.5, g + 1, cz + 7.5));
        await Seconds(0.6);
        await KeyHit(Key.F);
        await Seconds(0.8);
        if (!s.WallPicker.IsOpen) Fail("F öffnet das Fenster mit dem Parkett nicht");
        Shot("parkett_fenster");
        if (s.WallPicker.IsOpen) s.WallPicker.Choose(Parquet.Looks[(int)ParquetPattern.Star].Number);
        await Seconds(0.8);
        Shot("parkett_vorschau");
        await Click(s);
        await Until(() => Parquet.Is(s.Client.World.OverlayAt(target, HearthUp)), 3, "das Parkett liegt");
        await Until(() => s.Client.Inventory[0].Count == 8, 3, "zwei Stäbe verbraucht");
        await Seconds(0.4);
        Shot("parkett_verlegt");
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        GunMouse(MouseButton.Left, true);
        await Seconds(0.1);
        GunMouse(MouseButton.Left, false);
        await Until(() => s.Client.World.OverlayAt(target, HearthUp) == 0, 3, "das Parkett ist wieder ab");
    }

    private async Task HearthMosaic(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 18);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 14.5));
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, g + up, cz + z);
        byte[] Ready(string key) => MosaicPatterns.Picture(Array.FindIndex(MosaicPatterns.All, p => p.Key == key));

        // Ein Bad: Wand aus Putz, Boden mit Borte, Ecken und Sternen, davor ein Becken mit Fischen und Wellen unter Wasser
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 13) select (At(x, 0, z), BlockIds.Limestone),
            .. from x in Enumerable.Range(-8, 17) from up in Enumerable.Range(1, 4) select (At(x, up, -1), BlockIds.Limestone),
            .. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 13) select (At(x, -1, z), BlockIds.Limestone)], "Grund");
        await ClutterSet(s, [
            .. from x in Enumerable.Range(2, 5) from z in Enumerable.Range(3, 5) select (At(x, 0, z), BlockIds.Water)], "Bad");
        for (int x = -8; x < 1; x++) for (int z = 2; z < 11; z++)
        {
            bool west = x == -8, east = x == 0, north = z == 2, south = z == 10;
            int turn = Overlays.TurnFor(HearthUp, 0);
            // Ecke und Rand liegen außen: die Ecke zeigt ungedreht nach unten links
            var (picture, by) = (west, east, north, south) switch
            {
                (true, _, _, true) => (Ready("corner"), 0), (true, _, true, _) => (Ready("corner"), 1), (_, true, true, _) => (Ready("corner"), 2), (_, true, _, true) => (Ready("corner"), 3),
                (_, _, _, true) => (Ready("border"), 0), (true, _, _, _) => (Ready("border"), 1), (_, _, true, _) => (Ready("border"), 2), (_, true, _, _) => (Ready("border"), 3),
                _ => (Ready(x == -4 && z == 6 ? "sun" : "star"), 0),
            };
            server.SetMosaicForTest(At(x, 0, z), HearthUp, picture, turn + by & 3);
        }
        for (int x = 2; x < 7; x++) for (int z = 3; z < 8; z++) server.SetMosaicForTest(At(x, -1, z), HearthUp, Ready((x + z) % 2 == 0 ? "fish" : "wave"));
        for (int x = -8; x < 9; x++)
        {
            server.SetMosaicForTest(At(x, 1, -1), HearthSouth, Ready("wave"));
            server.SetMosaicForTest(At(x, 2, -1), HearthSouth, Ready(x % 3 == 0 ? "sun" : "fish"));
            server.SetMosaicForTest(At(x, 3, -1), HearthSouth, Ready("border"));
        }
        await Until(() => Mosaics.Is(s.Client.World.OverlayAt(At(8, 3, -1), HearthSouth)), 10, "die Mosaike kommen an");
        await RuinsSettle(s);
        await Seconds(1.5);
        await WallShot(s, cx + 0.5, g + 5.5, cz + 15.5, cx + 0.3, g + 0.6, cz + 4, "mosaik_bad", 70, 1);
        await WallShot(s, cx - 3.5, g + 7.5, cz + 7.6, cx - 3.5, g + 1, cz + 6.4, "mosaik_boden", 68);
        await WallShot(s, cx - 7, g + 2.6, cz + 11.6, cx - 6.5, g + 1, cz + 9.5, "mosaik_ecke", 50);
        await WallShot(s, cx + 1.5, g + 2.7, cz + 2.4, cx + 1.5, g + 2.3, cz, "mosaik_wand_nah", 62);
        await WallShot(s, cx + 0.5, g + 2.55, cz + 0.9, cx + 0.5, g + 2.5, cz, "mosaik_ganz_nah", 50);
        await WallShot(s, cx + 4.5, g + 4.3, cz + 9.6, cx + 4.5, g, cz + 5.5, "mosaik_becken", 55);
        await WallShot(s, cx - 8, g + 2.6, cz + 26, cx - 1, g + 1, cz + 4, "mosaik_fern", 35);
        s.Client.SendChat("/zeit 7.5");
        await Seconds(1);
        await WallShot(s, cx + 7, g + 2.2, cz + 10, cx - 6, g + 1, cz + 5, "mosaik_morgens", 60);
        s.Client.SendChat("/zeit 11");
        await Seconds(1);

        // Das Fenster: fertiges Muster, von Hand ergänzen, legen, umlegen, abnehmen
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 13) select (At(x, 0, z), BlockIds.Air)], "abgeräumt");
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 13) select (At(x, 0, z), BlockIds.Stone)], "Steinboden");
        server.ClearInventoryForTest("Probe");
        int[] colors = [.. Mosaics.Bill(Ready("fish")).Keys];
        for (int i = 0; i < colors.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(HearthIds.StoneItem(colors[i]), 9));
        server.SetSlotForTest("Probe", 9, new ItemStack(ItemIds.FlintKnife, 1));
        await Until(() => s.Client.Inventory[9].Id == ItemIds.FlintKnife, 4, "Steine im Fach");
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 9.5));
        s.Client.SelectSlot(0);
        s.Hud.Visible = true;
        var at = At(0, 0, 7);
        Face(s, new Vec3d(cx + 0.5, g + 1, cz + 7.5));
        await Seconds(0.6);
        await KeyHit(Key.F);
        await Seconds(0.8);
        if (!s.MosaicWindow.IsOpen) { Fail("F öffnet das Mosaikfenster nicht"); return; }
        Shot("mosaik_fenster_leer");
        s.MosaicWindow.Use(Ready("fish"));
        await Seconds(0.5);
        Shot("mosaik_fenster");
        await InAllSizes("mosaik_fenster", () => s.MosaicWindow.Frame);
        var (canvas, picture2, cell) = s.MosaicWindow.ForTest;
        var corner = canvas.GetGlobalTransformWithCanvas().Origin + Vector2.One * (cell * 0.5f);
        byte old = picture2[0];
        await ClickAt(corner);
        await Seconds(0.3);
        Note($"Ein Stein mit der Maus: {old} → {picture2[0]}");
        if (picture2[0] != colors[0]) Fail("Die Maus setzt keinen Stein");
        s.MosaicWindow.RequestClose();
        await Seconds(0.8);
        Shot("mosaik_vorschau");
        await Click(s);
        await Until(() => Mosaics.Is(s.Client.World.OverlayAt(at, HearthUp)), 3, "das Mosaik liegt");
        await Seconds(0.5);
        Shot("mosaik_gelegt");
        int left = colors.Sum(c => s.Client.Inventory.CountOf(HearthIds.StoneItem(c)));
        Note($"Steine im Gepäck: {colors.Length * 9} vorher, {left} nach dem Legen");
        s.Client.SelectSlot(9);
        await Seconds(0.3);
        GunMouse(MouseButton.Left, true);
        await Seconds(0.1);
        GunMouse(MouseButton.Left, false);
        await Until(() => s.Client.World.OverlayAt(at, HearthUp) == 0, 3, "das Mosaik ist wieder ab");

        // Viele nebeneinander: erst glatter Stein, dann 40 × 40 verschiedene Bilder, dann überall dasselbe
        s.Hud.Visible = false;
        await ClutterSet(s, [.. from x in Enumerable.Range(-20, 40) from z in Enumerable.Range(-20, 40) from up in Enumerable.Range(0, 6) select (At(x, up, z), up == 0 ? BlockIds.Stone : BlockIds.Air)], "Platz");
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 17.5));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.35;
        var view = GetViewport().GetViewportRid();
        await Seconds(2);
        var plain = await MeasureLoad(view, 6);
        var rng = new Random(5);
        for (int x = -20; x < 20; x++) for (int z = -20; z < 20; z++)
        {
            var p = MosaicPatterns.Picture(rng.Next(MosaicPatterns.All.Length));
            for (int k = 0; k < 20; k++) p[rng.Next(p.Length)] = (byte)rng.Next(1, Mosaics.Colors + 1);
            server.SetMosaicForTest(At(x, 0, z), HearthUp, p);
        }
        await Until(() => MosaicSheets.Load.Pictures > 1600, 60, "1600 verschiedene Bilder auf der Karte");
        await Seconds(4);
        var many = await MeasureLoad(view, 6);
        Shot("mosaik_viele");
        Note($"Bildzeit: Stein {plain}, 1600 verschiedene Mosaike {many}; {MosaicSheets.Load.Pictures} Bilder auf {MosaicSheets.Load.Sheets} Blättern");
    }

    private async Task ClickAt(Vector2 at)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
        await Seconds(0.05);
        foreach (bool down in (bool[])[true, false])
        {
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at, Pressed = down });
            await Seconds(0.08);
        }
    }

    private async Task HearthThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 4);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = true;
        static int Place(int i) => i < 10 ? i : i + 4;
        var items = ItemRegistry.All.Where(d => HearthIds.IsItem(d.Id) || HearthIds.Is(d.Id) && HearthIds.ItemOf(d.Id) == d.Id).Select(d => d.Id).ToList();
        Note($"{items.Count} Gegenstände des Pakets");
        for (int page = 0; page * 24 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", Place(i), new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[Place(part.Count - 1)].Id == part[^1], 5, "im Rucksack");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] shown = [HearthIds.MakeFirebox(13, 0), HearthIds.MakeBench(13, 0), HearthIds.MakeTop(13), HearthIds.Pipe, HearthIds.Elbow, HearthIds.Parquet, HearthIds.MakeParquet(3, ParquetPattern.Star),
            HearthIds.StoneItem(9), HearthIds.StoneItem(23), HearthIds.Staves, HearthIds.RawTile, HearthIds.Tile + 13];
        foreach (ushort id in shown)
        {
            await KilnHeld(s, new ItemStack(id, 1));
            await Seconds(0.3);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < shown.Length; i++) server.DropItemForTest(Eye(-3 + i % 6, 0.5, 1 + i / 6), new ItemStack(shown[i], 1));
        await Seconds(1.5);
        await FurnishShot(s, Eye(0, 2.2, 4.8), Eye(0, 0, 1.6), "am_boden", 62);
    }
}
