using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Sand und Kies in einer echten Wüste: eine untergrabene Säule Bild für Bild, ein Loch im Sand, in das es nachrutscht, ein großer Rutsch mit
/// Bildrate, Kies bei Fackellicht, Sand im Wasser, und ein verschütteter Spieler, der sich freigräbt.
/// </summary>
public partial class Probe
{
    private async Task Falling(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 10" }) s.Client.SendChat(say);
        var home = s.Player.WorldPosition;
        var land = server.Generator;

        // ---------------- Ebene Wüste suchen ----------------
        BlockPos? found = null;
        for (int ring = 1; ring < 80 && found is null; ring++)
        for (int k = -ring; k < ring && found is null; k++)
        foreach (var (dx, dz) in new[] { (k, -ring), (ring, k), (-k, ring), (-ring, -k) })
        {
            int x = (int)home.X + dx * 160, z = (int)home.Z + dz * 160;
            if (land.ZoneAt(x, z) != ClimateZone.Desert || land.GroundAt(x, z) is not { Flooded: false } g) continue;
            var near = (from i in Enumerable.Range(-3, 7) from j in Enumerable.Range(-3, 7) select land.GroundAt(x + i * 5, z + j * 5)).ToList();
            if (near.Any(n => n.Flooded || Math.Abs(n.Height - g.Height) > 3) || land.IsCaveMouth(x, z)) continue;
            if (new[] { -48, 48 }.Any(d => land.ZoneAt(x + d, z) != ClimateZone.Desert || land.ZoneAt(x, z + d) != ClimateZone.Desert)) continue; // mitten in der Wüste
            found = new BlockPos(x, g.Height + 1, z);
            break;
        }
        if (found is not { } feet)
        {
            Fail("keine ebene Wüste im weiten Umkreis");
            return;
        }
        s.Client.SendChat(FormattableString.Invariant($"/tp {feet.X + 0.5:0.0} {feet.Y + 6:0.0} {feet.Z + 0.5:0.0}"));
        await Until(() => (s.Player.WorldPosition - feet.Center).Length < 12, 10, "versetzt in die Wüste");
        await Until(() => new[] { -36, 0, 36 }.All(dx => new[] { -36, 0, 36 }.All(dz => s.Client.World.IsLoaded(feet.X + dx, feet.Y, feet.Z + dz))), 60, "Wüste geladen");
        await Seconds(2);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        List<(BlockPos, ushort)> Box((int X, int Y, int Z) a, (int X, int Y, int Z) b, ushort id) =>
            (from y in Enumerable.Range(a.Y, b.Y - a.Y + 1) from z in Enumerable.Range(a.Z, b.Z - a.Z + 1) from x in Enumerable.Range(a.X, b.X - a.X + 1) select (P(x, y, z), id)).ToList();
        async Task Calm(double seconds, string what)
        {
            await Until(() => server.FallsForTest() == (0, 0) && s.FallingView.Count == 0, seconds, "zur Ruhe gekommen: " + what);
            await Seconds(0.5);
        }
        int Count(ushort id, (int X, int Y, int Z) a, (int X, int Y, int Z) b) => Box(a, b, id).Count(c => At(c.Item1) == id);
        // Alles Lose im weiten Umkreis: Rutscht eine Wand ab, kommt ein Teil über den Rand des Platzes, aber verloren gehen darf nichts
        int Loose() => Box((-24, -10, -30), (27, 12, 24), BlockIds.Air).Count(c => Selfcraft.Core.World.Falling.IsLoose(At(c.Item1)));
        // Bilder dicht hintereinander, verkleinert zu einem Streifen: So sieht man ein Loch oder einen doppelten Block auch für ein einziges Bild
        async Task Strip(string name, int frames, int columns, Rect2I cut, Action start)
        {
            var parts = new List<Image>();
            for (int i = 0; i < frames; i++)
            {
                if (i == 2) start();
                await Frame();
                var img = GetViewport().GetTexture().GetImage().GetRegion(cut);
                img.Convert(Image.Format.Rgb8);
                img.Resize(cut.Size.X / 2, cut.Size.Y / 2, Image.Interpolation.Bilinear);
                parts.Add(img);
            }
            int w = parts[0].GetWidth() + 2, h = parts[0].GetHeight() + 2;
            var sheet = Image.CreateEmpty(w * columns, h * ((frames + columns - 1) / columns), false, Image.Format.Rgb8);
            for (int i = 0; i < parts.Count; i++) sheet.BlitRect(parts[i], new Rect2I(0, 0, w - 2, h - 2), new Vector2I(i % columns * w, i / columns * h));
            string path = System.IO.Path.Combine(_dir, name + ".png");
            sheet.SavePng(path);
            Note($"Streifen {path}");
        }

        server.Info.Settings.FallingBlocks = false;
        // ebener Platz aus Sand mit festem Sandstein darunter
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand), .. Box((-9, -3, -14), (12, -2, 8), BlockIds.Sandstone)]);
        await Seconds(1.5);
        s.Player.Teleport(V(0, 0.02, 3));

        // ---------------- Eine Säule wird untergraben ----------------
        server.SetBlocks([(P(0, 0, -4), BlockIds.Sandstone), .. Box((0, 1, -4), (0, 4, -4), BlockIds.Sand), (P(2, 0, -4), BlockIds.Sandstone), (P(2, 1, -4), BlockIds.Sandstone),
            (P(2, 2, -4), BlockIds.Gravel), (P(2, 3, -4), BlockIds.Gravel), (P(-2, 0, -4), BlockIds.TallGrass), (P(-3, 0, -5), BlockIds.Torch)]);
        LookFrom(s, V(0.4, 0, 1.6), V(0.5, 1.9, -4));
        await Seconds(1.5);
        Shot("sand_01_vorher");
        server.Info.Settings.FallingBlocks = true;
        var screen = GetViewport().GetVisibleRect().Size;
        var middle = new Rect2I((int)(screen.X * 0.32), (int)(screen.Y * 0.08), (int)(screen.X * 0.36), (int)(screen.Y * 0.84));
        await Strip("sand_02_saeule_bild_fuer_bild", 48, 12, middle, () => server.SetBlocks((P(0, 0, -4), BlockIds.Air)));
        await Calm(6, "Säule");
        Shot("sand_03_saeule_danach");
        if (Count(BlockIds.Sand, (-4, 0, -8), (4, 6, 0)) != 4) Fail($"von vier Blöcken Sand stehen {Count(BlockIds.Sand, (-4, 0, -8), (4, 6, 0))}");
        server.SetBlocks((P(2, 1, -4), BlockIds.Air));
        await Seconds(0.33);
        Shot("sand_04_kies_faellt");
        await Calm(6, "Kies");
        Note($"Wechsel ins Netz: {s.FallingView.SwitchesForTest}");

        // ---------------- Am Rand eines Chunks ----------------
        int edge = -(feet.X & 31) + (((feet.X & 31) > 16) ? 32 : 0); // nächste Chunk-Grenze in X
        edge = Math.Clamp(edge, -8, 11);
        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand)]);
        server.SetBlocks([.. Box((edge - 2, 0, -5), (edge + 1, 2, -5), BlockIds.Sandstone), .. Box((edge - 1, 1, -4), (edge, 3, -4), BlockIds.Sand), .. Box((edge - 1, 0, -4), (edge, 0, -4), BlockIds.Sandstone)]);
        LookFrom(s, V(edge - 0.4, 0, 0.6), V(edge - 0.5, 1.7, -4));
        await Seconds(1.5);
        server.Info.Settings.FallingBlocks = true;
        await Strip("sand_05_chunkgrenze", 36, 9, middle, () => server.SetBlocks((P(edge - 1, 0, -4), BlockIds.Air), (P(edge, 0, -4), BlockIds.Air)));
        await Calm(6, "Chunkgrenze");

        // ---------------- Loch im Sand: der Rand rutscht nach ----------------
        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand), .. Box((-8, 0, -13), (10, 5, -3), BlockIds.Sand)]);
        LookFrom(s, V(1, 13, 0), V(1, 4, -7));
        server.SetBlocks((P(1, 12, 0), BlockIds.Sandstone));
        await Seconds(1.5);
        Shot("sand_06_duene_vorher");
        server.Info.Settings.FallingBlocks = true;
        int stood = Loose(), dug = 0;
        for (int i = 0; i < 80 && dug < 26; i++)
        {
            int top = Enumerable.Range(0, 7).Reverse().FirstOrDefault(y => At(P(1, y, -7)) == BlockIds.Sand, -1);
            if (top >= 0)
            {
                server.SetBlocks((P(1, top, -7), BlockIds.Air));
                dug++;
            }
            await Seconds(0.25);
            if (dug == 12 && top >= 0) Shot("sand_07_loch_rutscht");
        }
        await Calm(20, "Trichter");
        Shot("sand_08_trichter");
        if (dug < 14) Fail($"in das Loch rutschte fast nichts nach ({dug - 6} Blöcke)");
        int left = Loose();
        Note($"Trichter: {dug} Blöcke gegraben, {stood - left} fehlen");
        if (stood - left != dug) Fail("im Trichter ist Sand verloren gegangen oder dazugekommen");

        // ---------------- Eine hohe Wand rutscht ab: viele Blöcke auf einmal ----------------
        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand),
            .. Box((-8, 0, -13), (10, 3, -6), BlockIds.Sandstone), .. Box((-8, 4, -13), (10, 9, -6), BlockIds.Sand)]);
        LookFrom(s, V(1, 0, 7), V(1, 4, -7));
        await Seconds(2);
        await MeasureFps("Wand steht", 2, _ => { });
        Shot("sand_09_wand_vorher");
        server.Info.Settings.FallingBlocks = true;
        int wall = Loose();
        server.SetBlocks([.. Box((-8, 0, -13), (10, 3, -6), BlockIds.Air)]);
        int most = 0;
        await Seconds(1.4);
        Shot("sand_10_wand_faellt");
        await MeasureFps("Wand stürzt ein (912 Blöcke)", 5, _ => most = Math.Max(most, s.FallingView.Count));
        await Calm(40, "Wand");
        Shot("sand_11_wand_danach");
        Note($"Höchstens {most} fallende Blöcke im Bild, Server-Takt {server.AverageTickMs:0.00} ms, Wechsel ins Netz (alle, weite Sprünge, weitester, zu spät) {s.FallingView.SwitchesForTest}");
        if (s.FallingView.SwitchesForTest is var sw && (sw.Late > 0 || sw.Jumped * 100 > sw.All)) Fail("zu viele Blöcke springen beim Landen oder warten zu lange auf das Netz");
        await Seconds(1);
        int after = Loose();
        Note($"Loses im weiten Umkreis: vorher {wall}, nachher {after}");
        if (after != wall) Fail("an der Wand ist Sand verloren gegangen oder dazugekommen");

        // ---------------- Kies bei Fackellicht unter Fels ----------------
        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand),
            .. Box((-4, -1, -10), (4, 7, 5), BlockIds.Sandstone), .. Box((-3, 0, -9), (3, 6, 4), BlockIds.Air),
            (P(0, 2, -5), BlockIds.Sandstone), .. Box((0, 3, -5), (0, 5, -5), BlockIds.Gravel), (P(2, 0, -5), BlockIds.Torch)]);
        LookFrom(s, V(0.2, 0, 1), V(0.4, 2.2, -5));
        await Seconds(2);
        Shot("sand_12_hoehle_vorher");
        server.Info.Settings.FallingBlocks = true;
        await Strip("sand_13_hoehle_bild_fuer_bild", 48, 12, middle, () => server.SetBlocks((P(0, 2, -5), BlockIds.Air)));
        await Calm(6, "Höhle");
        Shot("sand_14_hoehle_danach");

        // ---------------- Im Wasser ----------------
        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand),
            .. Box((-3, 0, -8), (3, 3, -3), Glazing.Block), .. Box((-2, 0, -7), (2, 3, -4), BlockIds.Water), (P(0, 5, -5), BlockIds.Sandstone), .. Box((0, 6, -5), (0, 7, -5), BlockIds.Sand)]);
        LookFrom(s, V(0.3, 0, 2.6), V(0.3, 2.4, -5));
        await Seconds(2);
        server.Info.Settings.FallingBlocks = true;
        server.SetBlocks((P(0, 5, -5), BlockIds.Air));
        await Seconds(1.15);
        Shot("sand_15_wasser");
        await Calm(8, "Wasser");
        Shot("sand_16_wasser_danach");

        // ---------------- Verschüttet: erst bis zu den Beinen, dann ganz, dann freigraben ----------------
        server.SetBlocks([.. Box((-9, 0, -14), (12, 12, 8), BlockIds.Air), .. Box((-9, -1, -14), (12, -1, 8), BlockIds.Sand)]);
        s.Client.SendChat("/heilen");
        s.Player.Teleport(V(0, 0.02, 0));
        await Seconds(0.8);
        server.SetBlocks((P(0, 3, 0), BlockIds.Sand));
        await Calm(5, "ein Block auf den Kopf");
        double height = s.Player.WorldPosition.Y - feet.Y;
        Note($"Ein Block auf den Kopf: Der Spieler steht jetzt {height:0.00} Blöcke höher");
        if (height is < 0.9 or > 1.2) Fail("der Spieler kommt nicht obenauf");

        server.Info.Settings.FallingBlocks = false;
        server.SetBlocks([.. Box((-1, 0, -1), (1, 3, 1), BlockIds.Sandstone), .. Box((0, 0, 0), (0, 3, 0), BlockIds.Air), .. Box((0, 5, 0), (0, 8, 0), BlockIds.Sand)]);
        s.Player.Teleport(V(0, 0.02, 0));
        LookFrom(s, V(0, 0.02, 0), V(0, 6, 0.02));
        await Seconds(1);
        Shot("sand_17_schacht");
        server.Info.Settings.FallingBlocks = true;
        server.SetBlocks((P(1, 5, 0), BlockIds.Sandstone)); // eine Änderung daneben stößt den Sand an
        await Seconds(0.55);
        Shot("sand_18_sand_kommt");
        await Until(() => s.Hud.BuriedForTest > 0.9f, 5, "Sand vor den Augen");
        await Seconds(2.5);
        Shot("sand_19_verschuettet");
        float air = s.Client.Stats!.Air;
        Note($"Verschüttet: Luft {air:0.0} von {s.Client.Stats.MaxAir:0.0}, Füße {s.Player.WorldPosition.Y - feet.Y:0.00} über dem Boden");
        if (air > s.Client.Stats.MaxAir - 1) Fail("verschüttet geht die Luft nicht aus");
        LeftButton(true);
        try { await Until(() => s.Hud.BuriedForTest < 0.05f && s.Client.Stats!.Air > air, 25, "freigegraben"); }
        finally { LeftButton(false); }
        await Calm(5, "freigegraben");
        Shot("sand_20_frei");
        Note($"Frei: Luft {s.Client.Stats!.Air:0.0}, Leben {s.Client.Stats.Health:0.0}, Füße {s.Player.WorldPosition.Y - feet.Y:0.00}");
        Note("Klänge: " + string.Join(", ", new[] { Sound.SandSlide, Sound.SandLand, Sound.GravelSlide, Sound.GravelLand }.Select(x => $"{x} {s.Audio.PlayedCount(x)}")));

        // ---------------- Lexikon ----------------
        s.OpenLexicon("guide:sand");
        await Seconds(0.9);
        Shot("sand_21_lexikon");
        if (s.LexiconScreen.ScrollForProbe(620))
        {
            await Seconds(0.3);
            Shot("sand_22_lexikon_unten");
        }
        s.CloseLexicon();
        MouseCapture.Capture();
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X:0.0} {home.Y + 0.1:0.0} {home.Z:0.0}"));
        await Until(() => (s.Player.WorldPosition - home).Length < 6, 10, "wieder zu Hause");
        await Until(() => s.Renderer.IsMeshed(s.Player.WorldPosition.ToBlockPos().Chunk), 60, "zu Hause geladen");
    }
}
