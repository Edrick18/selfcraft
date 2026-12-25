using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Samen und Setzlinge aller Baumarten (<see cref="TreeSeeds"/>): Setzlinge und Keimlinge in Reihen, Samen am Boden, in der Hand und im Topf, eine Birke und ein
/// Kapok von Hand gepflanzt und gewachsen, dann von jeder Art der Baum, der daraus wird, Symbole und Lexikon.
/// </summary>
public partial class Probe
{
    private async Task TreeSeedLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        var kinds = TreeSeeds.Kinds;

        // ---------------- Reihen: Setzlinge, Keimlinge, Töpfe ----------------
        var stage = new List<(BlockPos, ushort)>();
        for (int i = 0; i < 16; i++)
        {
            var kind = i == 15 ? TreeKind.Oak : kinds[i];
            stage.Add((P(-7 + i % 8 * 2, 0, i < 8 ? -8 : -5), TreeSeeds.SaplingOf(kind)));
        }
        for (int i = 0; i < 14; i++) stage.Add((P(-13 + i, 0, 2), TreeSeeds.SeedlingOf(i == 13 ? TreeKind.Oak : kinds[i])));
        var pots = Enumerable.Range(0, 16).Select(i => (At: P(5 + i % 8, i < 8 ? 1 : 0, i < 8 ? 1 : 2), Seed: TreeSeeds.SeedOf(i == 15 ? TreeKind.Oak : kinds[i]))).ToList();
        for (int i = 0; i < 8; i++) stage.Add((P(5 + i, 0, 1), BlockIds.Planks));
        stage.AddRange(pots.Select(p => (p.At, Decor.FlowerPot)));
        await Lawn(s, feet, 20, stage);
        for (int i = 0; i < pots.Count; i++) server.PutInContainerForTest(pots[i].At, 0, new ItemStack(pots[i].Seed, 1));
        s.Hud.Visible = false;
        LookFrom(s, feet, 0, 0.9, -0.6, 0, 0.6, -7);
        await Seconds(1.5);
        Shot("setz_01_setzlinge");
        LookFrom(s, feet, -4, 0, -3.4, -4, 0.7, -8);
        await Seconds(0.8);
        Shot("setz_02_setzlinge_nah_links");
        LookFrom(s, feet, 4, 0, -3.4, 4, 0.7, -8);
        await Seconds(0.8);
        Shot("setz_03_setzlinge_nah_rechts");
        LookFrom(s, feet, -6.5, 0, 5.2, -6.5, 0.2, 2);
        await Seconds(0.8);
        Shot("setz_04_gepflanzte_samen");
        LookFrom(s, feet, 8.5, 0.2, 5.4, 8.5, 0.9, 1.5);
        await Seconds(1.2);
        Shot("setz_05_im_topf");

        // ---------------- Samen am Boden und in der Hand ----------------
        await Lawn(s, feet, 20, []);
        for (int i = 0; i < 15; i++) server.DropItemForTest(new Vec3d(feet.X - 1.5 + i % 5 * 0.9, feet.Y + 0.5, feet.Z - 4.6 + i / 5 * 0.9), new ItemStack(TreeSeeds.SeedOf(kinds[i]), 1));
        LookFrom(s, feet, 0, 0, 0, 0.3, 0, -3.7);
        await Seconds(1.5);
        Shot("setz_06_samen_liegen");
        foreach (var (kind, shot) in new[] { (TreeKind.Pine, "zapfen"), (TreeKind.Walnut, "walnuss"), (TreeKind.Maple, "ahorn"), (TreeKind.GreenBamboo, "bambus") })
        {
            await HandTo(s, 0, new ItemStack(TreeSeeds.SeedOf(kind), 5));
            LookFrom(s, feet, 0, 0, 0, 0, 2.2, -8);
            await Seconds(0.6);
            Shot("setz_07_hand_" + shot);
        }

        // ---------------- Pflanzen von Hand ----------------
        s.Hud.Visible = true;
        double mean = server.Climate.MeanTemperature(feet.X, feet.Z);
        Note($"Jahresmittel {mean:0.0} °C; Kapok steht wild ab {Trees.Range(TreeKind.Kapok).Min:0} °C");
        (BlockPos At, TreeKind Kind)[] planted = [(P(4, 0, -4), TreeKind.Birch), (P(-4, 0, -4), TreeKind.Kapok)];
        foreach (var (at, kind) in planted)
        {
            int x = at.X - feet.X;
            await HandTo(s, 0, new ItemStack(TreeSeeds.SeedOf(kind), 3));
            LookFrom(s, feet, x, 0, -1, x, -0.1, -4);
            await Seconds(0.5);
            s.Client.UseBlock(at.Offset(0, -1, 0), sneak: true);
            await Until(() => Block(at) == TreeSeeds.SeedlingOf(kind), 4, TreeSeedItems.SeedName(kind) + " gepflanzt");
            LookFrom(s, feet, x, 0, -1, x, 0.3, -4);
            await Seconds(0.8);
            Note("Blickziel: " + s.Hud.LookAtText);
            if (!s.Hud.LookAtText.Contains(TreeSeedItems.SeedName(kind))) Fail("im Blick steht nicht der gepflanzte Samen: " + s.Hud.LookAtText);
            Shot("setz_08_gepflanzt_" + kind);
            server.SetBlockTimerForTest(at, 0);
            await Until(() => Block(at) == TreeSeeds.SaplingOf(kind), 6, TreeSeedItems.SeedName(kind) + " gekeimt");
            await Seconds(0.8);
            Shot("setz_09_gekeimt_" + kind);
        }
        LookFrom(s, feet, 0, 0, 6, 0, 4, -4);
        foreach (var (at, kind) in planted)
        {
            server.SetBlockTimerForTest(at, 0);
            await Until(() => Block(at) == Trees.Def(kind).Log, 8, Trees.Name(kind) + " gewachsen");
        }
        await Seconds(1.2);
        s.Hud.Visible = false;
        Shot("setz_10_kapok_links_birke_rechts");

        // ---------------- Von jeder Art der Baum aus dem Setzling ----------------
        for (int round = 0; round < 2; round++)
        {
            await Lawn(s, feet, 26, []);
            var trees = new List<(BlockPos, ushort)>();
            for (int i = 0; i < 8; i++)
            {
                var kind = round * 8 + i == 15 ? TreeKind.Oak : kinds[round * 8 + i];
                var foot = P(-13 + i % 4 * 9, 0, i < 4 ? -19 : -9);
                var tree = Trees.Planted(s.Client.World, foot, Hashing.Hash(2026, (int)kind, 1, 0), kind: kind);
                if (tree is null) { Fail($"{kind} wächst auf der Wiese nicht"); continue; }
                Note($"{Trees.Name(kind)}: {tree.Count(b => Trees.IsLog(b.Id))} Holz, {tree.Count(b => Trees.IsLeaves(b.Id))} Laub, {tree.Max(b => b.Pos.Y) - foot.Y + 1} hoch");
                trees.AddRange(tree);
            }
            server.SetBlocks([.. trees]);
            await Until(() => trees.All(t => Trees.IsLog(Block(t.Item1)) || Trees.IsLeaves(Block(t.Item1))), 10, "acht Bäume stehen");
            server.SetBlocks((P(0, 5, 7), BlockIds.Granite));
            await Seconds(0.5);
            LookFrom(s, feet, 0, 6, 7, 0, 4, -14);
            await Seconds(2);
            Shot($"setz_11_baeume_{round + 1}");
            server.SetBlocks((P(0, 5, 7), BlockIds.Air));
        }

        // ---------------- Symbole und Lexikon ----------------
        s.Hud.Visible = true;
        for (int half = 0; half < 2; half++) // ohne Taschen gibt es nur die Schnellleiste
        {
            server.ClearInventoryForTest("Probe");
            var seeds = Enumerable.Range(half * 8, 8).Select(i => TreeSeeds.SeedOf(i == 15 ? TreeKind.Oak : kinds[i])).ToArray();
            for (int i = 0; i < seeds.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(seeds[i], 1 + i));
            await Until(() => Enumerable.Range(0, seeds.Length).All(i => s.Client.Inventory[i].Id == seeds[i]), 3, "Samen im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"setz_12_symbole_{half + 1}");
            s.SetInventoryOpen(false);
        }
        foreach (string page in new[] { $"item:{ItemIds.Walnut}", $"item:{TreeSeeds.SeedOf(TreeKind.GreenBamboo)}", "guide:ackerbau" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            string name = page.Replace(':', '_');
            Shot("setz_13_lexikon_" + name);
            for (int i = 0; i < 7 && s.LexiconScreen.ScrollForProbe(560); i++)
            {
                await Seconds(0.3);
                if (page.StartsWith("guide", StringComparison.Ordinal)) Shot($"setz_13_lexikon_{name}_{i + 2}");
            }
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
        server.ClearInventoryForTest("Probe");
        await Lawn(s, feet, 26, []);
    }
}
