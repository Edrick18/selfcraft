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
/// Erzsuche vor der Moderne im Probelauf: die Körner in der Waschpfanne (viele in der rechten, wenige in der linken Hand), eine Füllung aus der
/// Nähe eines Lagers wirklich ausgewaschen; dann der Geologenhammer mit Maus und Umschalttaste: drei Proben an gewachsenem Fels, der Zettel,
/// Abprallen, Abklopfen und Wegstecken; dann die Seiten im Lexikon und die Lagerstätten selbst (Probe.OreSearch.Lodes.cs).
/// </summary>
public partial class Probe
{
    private async Task OreSearch(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        server.RemoveCreaturesNearForTest(home, 60);
        await Seconds(1);

        string only = OS.GetEnvironment("ERZ_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        if (Part("pfanne")) await PanGrainsLook(s, feet);
        if (Part("hammer")) await GeoHammerLook(s, feet);
        if (Part("lexikon")) await OreSearchPages(s);
        if (Part("lager")) await LodesLook(s, feet);
        server.ClearInventoryForTest("Probe");
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y} {home.Z}"));
        s.Client.SendChat("/zeit 12");
        await Seconds(0.5);
    }

    // ---------------- Waschpfanne ----------------

    private async Task PanGrainsLook(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        byte[] Levels(params (int Ore, int Level)[] parts)
        {
            var l = new byte[OreScan.Kinds.Length];
            foreach (var (ore, level) in parts) l[ore] = (byte)level;
            return l;
        }
        int rich = Panning.Grains(Levels((OreScan.Copper, 5), (OreScan.Iron, 4), (OreScan.Gold, 4)));
        int poor = Panning.Grains(Levels((OreScan.Copper, 1), (OreScan.Coal, 1), (OreScan.Tin, 1)));

        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0.4, -6));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WashPan, 1, 0, poor));
        await HandTo(s, 0, new ItemStack(ItemIds.WashPan, 1, 0, rich));
        await Until(() => s.Player.PanShows(rich), 2, "die Körner liegen in der Pfanne");
        await Seconds(0.6);
        Shot("erz_pfanne_1_reich_und_arm");
        foreach (var (name, levels) in new (string, byte[])[]
                 {
                     ("2_kupfer_viel", Levels((OreScan.Copper, 5))), ("3_zinn_kohle", Levels((OreScan.Tin, 4), (OreScan.Coal, 4))),
                     ("4_eisen_wenig", Levels((OreScan.Iron, 1))), ("5_blank", Levels()),
                 })
        {
            int grains = Panning.Grains(levels);
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.WashPan, 1, 0, grains));
            await Until(() => s.Player.PanShows(grains), 3, $"Pfanne {name}");
            await Seconds(0.3);
            Shot("erz_pfanne_" + name);
        }
        server.SetOffHandForTest("Probe", ItemStack.Empty);

        // wirklich auswaschen: der letzte Durchgang einer Füllung, deren Sand über einem Lager lag
        var deposit = server.Generator.DepositsNear(feet.X, feet.Z, 900).First(d => d.Kind == DepositKind.Copper);
        var expected = Panning.Grains(server.TracesForTest(deposit.X, deposit.Z, pan: true));
        var pool = feet.Offset(0, -1, 0);
        server.SetBlocks((pool, BlockIds.Water));
        await Until(() => s.Client.World.GetBlock(pool) == BlockIds.Water, 3, "Wasser an den Füßen");
        await HandTo(s, 0, Panning.Filled(ItemIds.WashPanSand, deposit.X, deposit.Z) with { Data = Panning.Passes - 1 });
        LookFrom(s, Spot(feet, 0, -0.4, 0), Spot(feet, 0, 0.2, -6));
        RightMouse(true);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.WashPan, Panning.Seconds + 4, "die Pfanne ist ausgewaschen");
        RightMouse(false);
        await Seconds(0.8);
        Shot("erz_pfanne_6_ausgewaschen");
        if (!s.Player.PanShows(expected)) Fail("in der Pfanne liegen nicht die Körner vom Lager");
        Note("ausgewaschen: " + string.Join(", ", Panning.GrainsOf(s.Client.Inventory[0].Extra).Select(g => $"{OreScan.Kinds[g.Ore].Name} {(g.Amount > 1 ? "viel" : "wenig")}")));
        server.SetBlocks((pool, BlockIds.Dirt));
        await Seconds(0.3);
    }

    // ---------------- Geologenhammer ----------------

    /// <summary>Gewachsener Fels dicht unter der Oberfläche, freigelegt; daneben ist Platz zum Stehen.</summary>
    private async Task<BlockPos> Outcrop(GameSession s, BlockPos feet, List<BlockPos> others)
    {
        for (int r = 0; r <= 18; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r || Prospecting.TooClose(others, feet.Offset(dx, 0, dz))) continue;
            for (int y = 5; y > -8; y--)
            {
                var at = feet.Offset(dx, y, dz);
                if (!Prospecting.IsHammerRock(s.Client.World.GetBlock(at)) || !s.Server!.IsGrownRockForTest(at)) continue;
                // eine Mulde mit flachem Boden, nach Süden offen, damit Licht hineinfällt
                var pit = new List<(BlockPos, ushort)>();
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 4; z++)
                {
                    for (int up = 1; up <= 9; up++) pit.Add((at.Offset(x, up, z), BlockIds.Air));
                    if ((x, z) != (0, 0) && !BlockRegistry.IsOpaque(s.Client.World.GetBlock(at.Offset(x, 0, z)))) pit.Add((at.Offset(x, 0, z), BlockIds.Dirt));
                }
                s.Server!.SetBlocks([.. pit]);
                await Until(() => pit.All(p => s.Client.World.GetBlock(p.Item1) == p.Item2), 4, "der Fels liegt frei");
                return at;
            }
        }
        throw new Exception("kein gewachsener Fels in der Nähe");
    }

    private static void ShiftKey(bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = pressed });

    private async Task RightClickOnce()
    {
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
    }

    private async Task GeoHammerLook(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.2, -6));
        foreach (var metal in ProspectItems.HammerMetals)
        {
            await HandTo(s, 0, new ItemStack(ProspectItems.HammerOf(metal), 1));
            await Seconds(0.5);
            Shot($"erz_hammer_hand_{ToolMaterials.Get(metal).Key}");
        }
        foreach (var (metal, i) in ProspectItems.HammerMetals.Select((m, i) => (m, i))) server.SetSlotForTest("Probe", i, new ItemStack(ProspectItems.HammerOf(metal), 1));
        await Until(() => s.Client.Inventory[3].Id == ItemIds.SteelGeoHammer, 3, "alle vier im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.5);
        Shot("erz_hammer_symbole");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await HandTo(s, 0, new ItemStack(ItemIds.CopperGeoHammer, 1));
        if (s.OreNote.Visible) Fail("der Zettel ist da, bevor jemand geklopft hat");

        var rocks = new List<BlockPos>();
        for (int i = 0; i < 3; i++) rocks.Add(await Outcrop(s, feet, rocks));
        Note($"Fels: {string.Join(", ", rocks.Select(p => $"{BlockRegistry.Get(s.Client.World.GetBlock(p)).Name} {p}"))}");
        async Task GoTo(BlockPos rock)
        {
            LookFrom(s, new Vec3d(rock.X + 0.5, rock.Y + 1, rock.Z + 2.4), new Vec3d(rock.X + 0.5, rock.Y + 1, rock.Z + 0.6));
            await Until(() => s.Player.Target is { } t && t.Block == rock, 3, "der Blick liegt auf dem Fels");
            await Seconds(0.5);
        }

        for (int i = 0; i < 3; i++)
        {
            await GoTo(rocks[i]);
            int chips = s.Audio.PlayedCount(Sound.RockChip), dots = i + 1;
            await RightClickOnce();
            if (i == 0)
            {
                await Seconds(0.12);
                Shot("erz_schlag_1_ausholen");
            }
            await Until(() => s.Audio.PlayedCount(Sound.RockChip) > chips, 2, $"Schlag {dots} ist zu hören");
            await Seconds(0.12);
            if (i == 0) Shot("erz_schlag_2_splitter");
            await Until(() => s.OreNote.Dots == dots, 2, $"{dots} Punkte auf dem Zettel");
            await Seconds(0.7);
            Shot($"erz_zettel_{dots}");
            if (i < 2 && s.OreNote.Lines.Count > 0) Fail("ein Ergebnis vor der dritten Probe");
            if (i != 0) continue;
            int bounces = s.Audio.PlayedCount(Sound.RockBounce);
            await RightClickOnce();
            await Until(() => s.Audio.PlayedCount(Sound.RockBounce) > bounces, 2, "an derselben Stelle prallt er ab");
            if (s.OreNote.Dots != 1) Fail("Abprallen zählt als Probe");
        }
        var (mx, mz) = Prospecting.Middle(rocks);
        var levels = server.TracesForTest(mx, mz);
        Note($"Zettel: {string.Join(", ", s.OreNote.Lines)}; Stufen in der Mitte: {string.Join(" ", levels)}");
        if (s.OreNote.Lines.Count != levels.Count(l => l > 0)) Fail("der Zettel zeigt nicht, was der Server gemessen hat");
        if (s.Client.World.GetBlock(rocks[0]) == BlockIds.Air) Fail("der Fels ist weg");

        // die nächste Reihe: das alte Ergebnis steht blass darunter
        await GoTo(rocks[0]);
        await RightClickOnce();
        await Until(() => s.OreNote is { Dots: 1, Stale: true }, 2, "eine neue Reihe beginnt");
        await Seconds(0.5);
        Shot("erz_zettel_4_neue_reihe");
        s.Client.SelectSlot(5);
        await Until(() => !s.OreNote.Visible, 2, "weggesteckt ist der Zettel fort");
        await Seconds(0.3);
        Shot("erz_zettel_5_weggesteckt");
        s.Client.SelectSlot(0);
        await Until(() => s.OreNote is { Dots: 1 } && s.OreNote.Lines.Count == 0, 2, "die angefangene Probe zählt weiter, das alte Ergebnis ist fort");

        // Abklopfen: ohne Erz, dann rückt es näher. Der Fels ringsum wird dafür durch reinen Granit ersetzt
        var tapped = rocks[0];
        int range = Prospecting.TapRange(Metal.Copper);
        var clean = new List<(BlockPos, ushort)>();
        for (int x = -range; x <= range; x++)
        for (int y = -range; y <= 0; y++)
        for (int z = -range; z <= range; z++)
            if (Prospecting.IsHammerRock(s.Client.World.GetBlock(tapped.Offset(x, y, z)))) clean.Add((tapped.Offset(x, y, z), BlockIds.Granite));
        server.SetBlocks([.. clean]);
        await Until(() => clean.All(c => s.Client.World.GetBlock(c.Item1) == c.Item2), 5, "reiner Granit");
        await GoTo(tapped);
        foreach (var (depth, sound) in new[] { (0, Sound.TapDull), (range, Sound.TapFaint), (Prospecting.RingRange, Sound.TapRing), (Prospecting.SingRange, Sound.TapSing) })
        {
            if (depth > 0)
            {
                server.SetBlocks((tapped.Offset(0, -depth, 0), Ores.Block(0, OreGrade.Rich)));
                await Until(() => OreScan.KindOf(s.Client.World.GetBlock(tapped.Offset(0, -depth, 0))) == OreScan.Copper, 3, "Erz im Fels");
            }
            await Seconds(0.8);
            int before = s.Audio.PlayedCount(sound);
            ShiftKey(true);
            await Seconds(0.05);
            await RightClickOnce();
            await Until(() => s.Audio.PlayedCount(sound) > before, 2, depth == 0 ? "dumpf" : $"{sound} bei Erz in {depth} Blöcken");
            ShiftKey(false);
        }
        if (s.OreNote.Lines.Count > 0) Fail("Abklopfen schreibt auf den Zettel");
        Note("Abklopfen: dumpf, Nachhall, Klang und heller Ton in der richtigen Reihenfolge");
    }

    private async Task OreSearchPages(GameSession s)
    {
        foreach (var (page, heads) in new (string, string[])[]
                 {
                     ("guide:geologenhammer", ["", "Den Zettel lesen", "Den Fels abklopfen", "Vier Metalle"]), ("guide:erze", ["Erz finden", "Waschpfanne", "Was die Körner verraten"]),
                 })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, page);
            await Seconds(0.4);
            // zwei Rollfelder: links die Liste der Seiten, rechts die Seite selbst
            var scroll = s.LexiconScreen.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>().MaxBy(c => c.GlobalPosition.X)!;
            foreach (var (head, i) in heads.Select((h, i) => (h, i)))
            {
                scroll.ScrollVertical = 0;
                await Frame();
                if (head.Length > 0)
                {
                    if (scroll.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault(l => l.Text == head) is { } label)
                        scroll.ScrollVertical = (int)(label.GlobalPosition.Y - scroll.GlobalPosition.Y) - 20;
                    else Fail($"die Überschrift „{head}“ fehlt");
                }
                await Seconds(0.3);
                Shot($"erz_lexikon_{page[6..]}_{i + 1}");
            }
            await Tap(Key.H);
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }
}
