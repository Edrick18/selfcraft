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
/// Bauen und Deko, Teil „Glaze“: Fliesenblöcke als Boden und Wand, farbiges Quarzglas, die Quarzkristalle, die Haufen der neuen Dinge und
/// alles in der Hand; zuletzt die beiden Lexikonseiten.
/// </summary>
public partial class Probe
{
    private async Task DekoGlazeLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(wait);
            Shot(name);
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);

        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 10; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 9; y++) b[P(x, y, z)] = BlockIds.Air;
        }

        // Sechs Fliesenarten: je ein Stück Boden 2 × 3 und dahinter eine Wand 2 × 2
        for (int k = 0; k < GlazeIds.TileKinds; k++)
        for (int i = 0; i < 2; i++)
        {
            int x = -9 + 3 * k + i;
            for (int z = -5; z <= -3; z++) b[P(x, -1, z)] = GlazeIds.TileBlocks[k];
            for (int y = 0; y < 2; y++) b[P(x, y, -6)] = GlazeIds.TileBlocks[k];
        }

        // Glas: drei Farben und daneben der Glasblock, jeweils 2 × 2, dahinter Ziegel zum Durchsehen
        ushort[] glass = [GlazeIds.QuartzGlass, GlazeIds.RoseGlass, GlazeIds.SmokyGlass, Core.World.Glazing.Block];
        for (int k = 0; k < glass.Length; k++)
        for (int i = 0; i < 2; i++)
        for (int y = 0; y < 2; y++)
        {
            b[P(-7 + 3 * k + i, y, 3)] = glass[k];
            b[P(-7 + 3 * k + i, y, 6)] = y == 0 ? BlockIds.BrickWall : BlockIds.Planks;
        }

        // Kristalle: stehend am Boden, hängend unter einem Balken; daneben die alten aus Quarz und Amethyst zum Vergleich
        ushort[] up = [GlazeIds.RoseCrystal, GlazeIds.SmokyCrystal, BlockIds.Quartz, BlockIds.Amethyst];
        ushort[] down = [GlazeIds.RoseCrystalHanging, GlazeIds.SmokyCrystalHanging, BlockIds.QuartzHanging, BlockIds.AmethystHanging];
        for (int k = 0; k < up.Length; k++)
        {
            int x = -6 + 2 * k;
            b[P(x, -1, -11)] = BlockIds.Granite;
            b[P(x, 0, -11)] = up[k];
            b[P(x, 3, -11)] = BlockIds.Granite;
            b[P(x, 2, -11)] = down[k];
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => s.Client.World.GetBlock(P(-7, 0, 3)) == GlazeIds.QuartzGlass && s.Client.World.GetBlock(P(-6, 0, -11)) == GlazeIds.RoseCrystal, 10, "Deko steht");

        // Haufen: rohe und gebrannte Fliesen, Leinen, Leder, Quarz; daneben Fliesen in einer Brenngrube
        ItemStack One(ushort id, int count) => new(id, count);
        (ushort Id, int Count)[] heaps =
        [
            (GlazeIds.RawTileBlue, 12), (GlazeIds.RawTileRed, 12), (GlazeIds.TileBlue, 16), (GlazeIds.TileOrange, 8), (GlazeIds.TileRed, 8), (GlazeIds.TileCircle, 8),
            (GlazeIds.PinkLinen, 16), (GlazeIds.PinkLeather, 8), (GlazeIds.LeatherOf(Dye.Blue)!.Value, 8), (GlazeIds.RoseQuartz, 32), (GlazeIds.SmokyQuartz, 32),
        ];
        await Lay(s, [.. heaps.Select((h, i) => (P(-5 + i, 0, -1), (ushort)0, new[] { One(h.Id, h.Count) }))]);
        BlockPos pit = P(7, -1, 0);
        server.SetBlocks([(pit, BlockIds.PitKiln)]);
        await Until(() => s.Client.World.GetBlock(pit) == BlockIds.PitKiln, 5, "Grube");
        server.PutInContainerForTest(pit, 0, One(GlazeIds.RawTileBlue, GlazeIds.TilesPerPit));
        await Seconds(1.2);

        await Picture("glaze_01_fliesen", V(-0.5, 1.2, 1.6), V(-0.5, -0.2, -5), 1.5);
        await Picture("glaze_02_fliesen_links", V(-6.5, 0.6, -0.4), V(-6.5, -0.4, -5));
        await Picture("glaze_03_fliesen_mitte", V(-0.5, 0.6, -0.4), V(-0.5, -0.4, -5));
        await Picture("glaze_04_fliesen_rechts", V(5, 0.6, -0.4), V(5.5, -0.4, -5));
        await Picture("glaze_05_glas", V(-1, 0.4, -1.2), V(-1, 0.6, 3), 1.2);
        await Picture("glaze_06_glas_schraeg", V(-9.4, 0.4, 0.4), V(-4, 0.6, 3.4));
        await Picture("glaze_07_kristalle", V(-3, 0.3, -7.6), V(-3, 1.0, -11), 1.2);
        await Picture("glaze_08_haufen_links", V(-3.6, 0.4, 0.8), V(-3.2, -0.2, -1));
        await Picture("glaze_09_haufen_rechts", V(2.4, 0.4, 0.8), V(2.8, -0.2, -1));
        await Picture("glaze_10_grube", V(7, 0.4, 1.7), V(7, -0.7, 0));
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Picture("glaze_11_kristalle_nacht", V(-3, 0.3, -7.6), V(-3, 1.0, -11), 1.2);
        s.Client.SendChat("/zeit 11");

        // In der Hand
        ushort[] items =
        [
            .. GlazeIds.RawTiles, .. GlazeIds.Tiles, GlazeIds.RoseQuartz, GlazeIds.SmokyQuartz, GlazeIds.PinkBath, GlazeIds.PinkBucket, GlazeIds.PinkLinen, .. GlazeIds.Leathers,
            .. GlazeIds.TileBlocks, .. GlazeIds.Glasses, GlazeIds.RoseCrystal, GlazeIds.SmokyCrystal,
        ];
        s.Player.Teleport(V(0, 0, 9));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        for (int from = 0; from < items.Length; from += 8)
        {
            var part = items.Skip(from).Take(8).ToArray();
            server.ClearInventoryForTest("Probe");
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => part.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Deko im Gepäck");
            for (int i = 0; i < part.Length; i++)
            {
                s.Client.SelectSlot(i);
                await Seconds(0.6);
                Shot($"glaze_hand_{from + i + 1:00}");
            }
        }
        server.ClearInventoryForTest("Probe");

        foreach (string page in new[] { "guide:fliesen", "guide:rosa_leder" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Artikel {page}");
            await Seconds(0.8);
            Shot("glaze_40_" + page[6..]);
            for (int part = 2; part <= 5 && s.LexiconScreen.ScrollForProbe(560); part++)
            {
                await Seconds(0.3);
                Shot($"glaze_40_{page[6..]}_{part}");
            }
            if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon, {page}: {overflow}");
            foreach (bool down2 in new[] { true, false })
                Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.Escape, Keycode = Godot.Key.Escape, Pressed = down2 });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");
        }
    }

    /// <summary>Quarz im Rennofen: Rosenquarz von Hand hinein, anzünden, brennend und fertig ansehen, die Blöcke herausnehmen.</summary>
    private async Task DekoQuartzLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var bloomery = feet.Offset(0, 0, -2);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var build = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -4; z <= 1; z++)
        {
            build.Add((feet.Offset(x, -1, z), BlockIds.Granite));
            for (int y = 0; y <= 3; y++) build.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        build.Add((bloomery, BlockIds.Bloomery));
        build.Add((bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        server.SetBlocks([.. build]);
        await Until(() => s.Client.World.GetBlock(bloomery.Offset(0, 1, 0)) == BlockIds.BloomeryChimney, 5, "Rennofen mit Kamin steht");
        server.SetSlotForTest("Probe", 0, new ItemStack(GlazeIds.RoseQuartz, 9));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Charcoal, 6));
        await Until(() => s.Client.Inventory[0].Id == GlazeIds.RoseQuartz && s.Client.Inventory[1].Id == ItemIds.Charcoal, 4, "Quarz und Holzkohle im Gepäck");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.5;
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        for (int i = 0; i < 2; i++)
        {
            s.Client.UseBlock(bloomery, many: true);
            await Seconds(0.3);
        }
        await Until(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.InputSlot].Count == 9, 4, "Rosenquarz im Rennofen");
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        s.Client.UseBlock(bloomery, many: true);
        await Until(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.FuelSlot].Count >= 2, 4, "Holzkohle im Rennofen");
        await HoldIgnite(s, bloomery);
        await Until(() => s.Client.World.GetBlock(bloomery) == BlockIds.BloomeryLit, 5, "Rennofen brennt");
        await Seconds(0.8);
        Note("Rennofen: " + HearthView.BloomeryText(s.Client.Displays.GetValueOrDefault(bloomery)).Replace("\n", " / "));
        Shot("glaze_50_rennofen_brennt");
        server.SetProgressForTest(bloomery, 0.999); // statt zehn Spielstunden zu warten
        await Until(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot].Id == GlazeIds.RoseGlass, 30, "Glas ist fertig");
        await Seconds(0.8);
        Note("Rennofen: " + HearthView.BloomeryText(s.Client.Displays.GetValueOrDefault(bloomery)).Replace("\n", " / "));
        Shot("glaze_51_rennofen_glas");
        s.Client.SelectSlot(5); // leere Hand
        await Seconds(0.3);
        s.Client.UseBlock(bloomery);
        await Until(() => s.Client.Inventory.CountOf(GlazeIds.RoseGlass) == 4, 5, "vier Blöcke aus dem Ofen");
        s.OpenLexicon("guide:fliesen");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:fliesen", 3, "Artikel Fliesen");
        await Seconds(0.8);
        for (int part = 1; part <= 5; part++)
        {
            Shot($"glaze_52_lexikon_{part}");
            if (!s.LexiconScreen.ScrollForProbe(520)) break;
            await Seconds(0.3);
        }
        if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon, guide:fliesen: {overflow}");
    }
}
