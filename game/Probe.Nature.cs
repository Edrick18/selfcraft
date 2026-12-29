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
/// Die Gruppe Natur: ein Becken mit allen Wasserpflanzen, Korallen und dem Aufwuchs, davor Flechten, Matten, Ruinenfunde, Teichbinse und verzweigtes Laub,
/// dann ihre Bilder im Fach und in der Hand und zuletzt Riff, Rinnsal, Flechtenwald, heiße Quelle und Ufer in der Welt. Die Umgebungsvariable NATUR_TEIL
/// nennt die Teile (schau, fach, welt), leer heißt alle.
/// </summary>
public partial class Probe
{
    private async Task NatureLook(GameSession s)
    {
        var server = s.Server!;
        string only = Godot.OS.GetEnvironment("NATUR_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var home = s.Player.WorldPosition;
        server.RemoveCreaturesNearForTest(home, 80);
        s.Client.SendChat("/gamemode kreativ");
        var o = home.ToBlockPos().Offset(0, 34, 0);
        if (Part("schau") || Part("fach")) await NatureStage(s, o);
        if (Part("schau")) await NatureViews(s, o);
        if (Part("fach")) await NatureInHand(s, o);
        s.Client.SendChat("/gamemode kreativ");
        if (Part("welt")) await NatureWild(s, home);
    }

    /// <summary>Bühne über den Bäumen: hinten das Becken (z −28 bis −9), vorn der Schauplatz an Land.</summary>
    private async Task NatureStage(GameSession s, BlockPos o)
    {
        var stage = new Dictionary<BlockPos, ushort>();
        void Put(int x, int y, int z, ushort id) => stage[o.Offset(x, y, z)] = id;
        for (int x = -18; x <= 18; x++)
        for (int z = -29; z <= 6; z++)
        {
            bool pool = z <= -8, rim = Math.Abs(x) == 18 || z is -29 or -8;
            Put(x, -2, z, BlockIds.Granite);
            Put(x, -1, z, !pool ? Soil.Grass(2) : rim ? BlockIds.Granite : BlockIds.Sand);
            for (int y = 0; y <= 9; y++) Put(x, y, z, pool && y <= 3 ? rim ? BlockIds.Granite : BlockIds.Water : BlockIds.Air);
        }

        // Korallen lebend, davor die toten
        for (int i = 0; i < Nature.Corals.Length; i++) Put(-15 + i % 12 * 2 + i / 12, 0, -14 - i / 12 * 2, Nature.Coral(i));
        for (int i = 0; i < Nature.DeadForms.Length; i++) Put(-15 + i * 2, 0, -11, Nature.Dead((ReefForm)i, inWater: true));
        // Schwämme und Anemonen
        for (int i = 0; i < 12; i++) Put(-15 + i * 2, 0, -19, (ushort)(BlockIds.MoreSponge0 + i));
        for (int i = 0; i < Nature.Anemones.Length; i++) Put(-15 + i * 2, 0, -21, (ushort)(BlockIds.MoreAnemone0 + i));
        // Aufwuchs an einer Wand aus Korallenfels in sechs Farben
        for (int i = 0; i < 24; i++)
        for (int y = 0; y < 2; y++) Put(-14 + i, y, -27, NatureItems.RockOf(i / 4));
        ushort[] growth = [.. Enumerable.Range(BlockIds.ReefCrust0, BlockIds.GrowthEnd - BlockIds.ReefCrust0).Select(i => (ushort)i)];
        for (int i = 0; i < growth.Length; i++) Put(-14 + i, 1, -26, growth[i]);
        for (int i = 0; i < 6; i++) Put(-14 + i * 3, 2, -27, growth[i * 3]);
        Put(9, 0, -26, BlockIds.FanWorms);
        Put(8, 0, -26, BlockIds.BoneWorms);
        // Wasserpflanzen
        for (int k = 0; k < 3; k++)
        {
            for (int y = 0; y < 2 + k; y++) Put(12 + k, y, -12 - k, BlockIds.SpikedMilfoil);
            for (int y = 0; y < 4 - k; y++) Put(12 + k, y, -16 - k, BlockIds.NorthernMilfoil);
            for (int y = 0; y < 3; y++) Put(12 + k, y, -20 - k, BlockIds.ParrotFeather);
            Put(12 + k, 0, -24 - k, BlockIds.SeaLace);
            Put(16, 0, -12 - k, BlockIds.IrishMoss);
            Put(16, 0, -16 - k, BlockIds.Eelgrass);
            for (int c = 0; c < 3; c++) Put(16, 0, -20 - k - c * 2, (ushort)(BlockIds.ColouredEelgrass + c));
        }

        // Flechten unter einem Ast mit Laub
        for (int x = -17; x <= -11; x++) Put(x, 5, -4, BlockIds.PineLeaves);
        Put(-14, 5, -4, BlockIds.PineLog);
        int[] hang = [1, 2, 3, 0, 1, 2, 3];
        for (int i = 0; i < 7; i++)
        for (int k = 0; k < hang[i]; k++) Put(-17 + i, 4 - k, -4, i < 3 ? BlockIds.BeardLichen : BlockIds.LaceLichen);
        // Matten, Kadaver, Heu
        for (int m = 0; m < 4; m++)
        for (int k = 0; k < 3; k++) Put(-8 + m, -1, -6 + k, Nature.Mat(m));
        for (int k = 0; k < Nature.Carcasses.Length; k++) Put(-2 + k * 2, 0, -5, Nature.Carcass(k, k == 4 ? 0 : 2));
        for (int x = 4; x <= 8; x++)
        for (int y = 0; y < 2; y++) Put(x, y, -7, BlockIds.Granite);
        for (int a = 0; a < 3; a++) Put(-8 + a * 2, 0, -1, (ushort)(BlockIds.OldHay + a));
        // Korallenfels, Bruchstein, Zaun, tote Korallen an Land
        for (int c = 0; c < NatureItems.Colours; c++) Put(-2 + c, 0, -1, NatureItems.RockOf(c));
        Put(5, 0, -1, BlockIds.CoralCobble);
        for (int x = 7; x <= 10; x++) Put(x, 0, -1, BlockIds.CoralFence);
        for (int i = 0; i < Nature.DeadForms.Length; i++) Put(-9 + i * 2, 0, 3, Nature.Dead((ReefForm)i));
        // Teichbinse
        foreach (var (x, z) in new[] { (12, -6), (13, -6), (14, -5), (12, -5) }) Put(x, 0, z, BlockIds.Tule);
        Put(16, 0, -6, BlockIds.TuleCut);
        Put(16, 0, -4, BlockIds.TuleRoot);
        // verzweigtes Laub neben dem gewöhnlichen
        for (int i = 0; i < Nature.BranchyKinds.Length; i++)
        {
            Put(-17 + i * 2, 7, 5, Nature.Branchy(Nature.BranchyKinds[i]));
            Put(-17 + i * 2, 8, 5, Trees.Def(Nature.BranchyKinds[i]).Leaves);
        }

        s.Server!.SetBlocks([.. stage.Select(p => (p.Key, p.Value))]);
        List<KeyValuePair<BlockPos, ushort>> Wrong() => [.. stage.Where(p => s.Client.World.GetBlock(p.Key) != p.Value)];
        for (int i = 0; i < 100 && Wrong().Count > 0; i++) await Seconds(0.2);
        await Seconds(4); // länger als eine Runde des Wassers: nichts darf nachfließen
        if (Wrong() is { Count: > 0 } wrong)
            Fail($"{wrong.Count} Blöcke der Bühne fehlen: " + string.Join(", ", wrong.Take(12).Select(p =>
                $"{p.Key.X - o.X}/{p.Key.Y - o.Y}/{p.Key.Z - o.Z} soll {BlockRegistry.Get(p.Value).Name} ist {BlockRegistry.Get(s.Client.World.GetBlock(p.Key)).Name}")));
        s.Player.Teleport(new Vec3d(o.X + 0.5, o.Y + 0.05, o.Z + 1.5));
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.25);
        await Seconds(2.0);
    }

    private async Task NatureViews(GameSession s, BlockPos o)
    {
        s.Hud.Visible = false;
        async Task View(string name, double ex, double ey, double ez, double tx, double ty, double tz, float fov = 50) =>
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(o.X + ex, o.Y + ey, o.Z + ez)), s.Renderer.ToLocal(new Vec3d(o.X + tx, o.Y + ty, o.Z + tz))), "natur_" + name, fov, 0.5);

        await View("flechten", -13.5, 3.2, 0.5, -13.5, 3.4, -4, 60);
        await View("matten", -6.0, 2.4, -1.5, -6.0, -0.4, -5.2);
        await View("kadaver_1", 0.5, 1.8, -2.2, 0.5, 0.1, -4.8);
        await View("kadaver_2", 6.5, 1.9, -2.0, 6.5, 0.4, -4.8);
        await View("heu", -5.5, 1.8, 2.3, -5.5, 0.4, -0.8);
        await View("korallenfels", 1.5, 2.2, 2.6, 1.5, 0.3, -0.8);
        await View("bruchstein_zaun", 7.5, 1.9, 2.4, 7.5, 0.4, -0.8);
        await View("tot_land_1", -4.5, 2.2, 6.2, -4.5, 0.2, 3.2);
        await View("tot_land_2", 5.5, 2.2, 6.2, 5.5, 0.2, 3.2);
        await View("teichbinse", 14.0, 2.4, -1.2, 14.0, 0.7, -5.6);
        await View("laub_1", -12.0, 8.0, 0.6, -12.0, 8.0, 5.5, 75);
        await View("laub_2", -1.0, 8.0, 0.6, -1.0, 8.0, 5.5, 75);
        await View("laub_3", 9.0, 8.0, 0.6, 9.0, 8.0, 5.5, 75);

        for (int k = 0; k < 4; k++)
        {
            double x = -12.5 + k * 6;
            await View($"becken_korallen_{k + 1}", x, 2.0, -11.8, x, 0.2, -15.5, 62);
            await View($"becken_tot_{k + 1}", x, 1.7, -8.4 - 0.0, x, 0.3, -10.8, 62);
            await View($"becken_schwamm_{k + 1}", x, 1.9, -17.0, x, 0.2, -20.0, 62);
            await View($"becken_aufwuchs_{k + 1}", x, 2.0, -23.0, x, 1.4, -26.5, 62);
        }
        await View("becken_kraut_1", 10.0, 2.4, -12.5, 14.5, 1.6, -13.0, 65);
        await View("becken_kraut_2", 10.0, 2.4, -17.0, 14.5, 1.6, -17.0, 65);
        await View("becken_kraut_3", 10.0, 2.2, -21.0, 14.5, 1.3, -21.0, 65);
        await View("becken_kraut_4", 10.0, 2.4, -25.0, 14.5, 1.6, -25.0, 65);
        await View("becken_seegras", 14.6, 1.8, -21.0, 16.6, 0.2, -22.5, 70);
        s.Hud.Visible = true;
    }

    private async Task NatureInHand(GameSession s, BlockPos o)
    {
        var server = s.Server!;
        s.Client.SendChat("/gamemode überleben");
        await Seconds(0.5);
        ushort[] all = [.. ItemCatalog.Listed.Where(d => Nature.Is(d.Id) || NatureItems.Is(d.Id)).Select(d => d.Id),
            BlockIds.WaterLily, BlockIds.WaterLilyBloom, BlockIds.Pondweed, BlockIds.PricklyPear, BlockIds.OrganCactus, BlockIds.BigLeaf, BlockIds.Bromeliad];
        const int page = 32;
        for (int from = 0; from < all.Length; from += page)
        {
            server.ClearInventoryForTest("Probe");
            var ids = all.Skip(from).Take(page).ToArray();
            for (int i = 0; i < ids.Length; i++) server.SetSlotForTest("Probe", i < Inventory.FirstBag ? i : i + Inventory.BagSlots, new ItemStack(ids[i], 1));
            await Seconds(0.8);
            s.SetInventoryOpen(true);
            await Seconds(1.0);
            Shot($"natur_fach_{from / page + 1}");
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }
        Note($"{all.Length} Dinge im Fach");

        server.ClearInventoryForTest("Probe");
        s.Player.Teleport(new Vec3d(o.X + 0.5, o.Y + 0.05, o.Z + 1.5));
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.2);
        ushort[] held =
        [
            NatureItems.Piece0, NatureItems.DeadPiece, NatureItems.Thatch, NatureItems.Bracelet, BlockIds.SpikedMilfoil, BlockIds.SeaLace, Nature.Coral(0), Nature.Coral(6), Nature.Coral(12), Nature.Sponge(2, 1),
            BlockIds.MoreAnemone0, BlockIds.ReefCrust0, BlockIds.FanWorms, Nature.Dead(ReefForm.Staghorn), Nature.Dead(ReefForm.Fan), BlockIds.CoralCobble, BlockIds.CoralFence, BlockIds.HotMat0,
            BlockIds.BeardLichen, BlockIds.OldHay, Nature.Carcass(2), Nature.Carcass(4), BlockIds.TuleRoot, BlockIds.WaterLilyBloom, BlockIds.OrganCactus, BlockIds.BigLeaf,
        ];
        for (int i = 0; i < held.Length; i++)
        {
            await HandTo(s, 0, new ItemStack(held[i], 1));
            Shot($"natur_hand_{i:00}");
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task NatureWild(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        var gen = server.Generator;
        int hx = (int)home.X, hz = (int)home.Z;

        // das nächste Stück Welt, in dem der Block vorkommt, und die Stelle mit den meisten davon ringsum
        BlockPos? Find(int cz, Func<ushort, bool> fits, int up, int down, int least, int step = 3)
        {
            for (int ring = 0; ring < 14; ring++)
            {
                var hits = new System.Collections.Concurrent.ConcurrentBag<(BlockPos Pos, int Count)>();
                var cells = Enumerable.Range(-ring, 2 * ring + 1).SelectMany(i => Enumerable.Range(-ring, 2 * ring + 1).Where(j => Math.Max(Math.Abs(i), Math.Abs(j)) == ring).Select(j => (i, j)));
                Parallel.ForEach(cells, new ParallelOptions { MaxDegreeOfParallelism = 6 }, c =>
                {
                    int x = hx + c.i * step * 32, z = cz + c.j * step * 32, h = Math.Max(gen.SurfaceHeight(x, z), gen.WaterLevel(x, z));
                    var found = new List<BlockPos>();
                    for (int cy = h - down >> 5; cy <= h + up >> 5; cy++)
                    {
                        var chunk = gen.Generate(new ChunkPos(x >> 5, cy, z >> 5));
                        for (int i = 0; i < 32 * 32 * 32; i++)
                            if (fits(chunk.Get(i & 31, i >> 10, i >> 5 & 31))) found.Add(new BlockPos((x >> 5 << 5) + (i & 31), (cy << 5) + (i >> 10), (z >> 5 << 5) + (i >> 5 & 31)));
                    }
                    if (found.Count < least) return;
                    var best = found.MaxBy(p => found.Count(q => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) + Math.Abs(p.Z - q.Z) < 8));
                    hits.Add((best, found.Count));
                });
                if (!hits.IsEmpty) return hits.MaxBy(h => h.Count).Pos;
            }
            return null;
        }

        int warm = ProbeScenery.Latitude(server.Climate, hx, hz, 26);
        await Dive(s, "Riff", "riff", WaterSite(gen, hx, warm, (x, z, g) => OpenSea(gen, x, z, g) && Corals(gen, x, z, g) >= 60, 6, 12));
        await Dive(s, "See mit Tausendblatt", "tausendblatt", await Task.Run(() => Find(hz, id => id is BlockIds.SpikedMilfoil or BlockIds.NorthernMilfoil or BlockIds.ParrotFeather, 0, 10, 25)) is { } m
            ? new BlockPos(m.X, gen.WaterLevel(m.X, m.Z), m.Z) : null);

        s.Client.SendChat("/zeit 11");
        var spots = new List<(string Name, BlockPos At)>();
        void Add(string name, BlockPos? at)
        {
            if (at is { } p) spots.Add((name, p));
            else Fail($"Natur: {name} nicht gefunden");
        }
        BlockPos? rivulet = await Task.Run<BlockPos?>(() =>
        {
            for (int ring = 0; ring < 60; ring++)
            for (int i = -ring; i <= ring; i++)
            for (int j = -ring; j <= ring; j++)
                if (Math.Max(Math.Abs(i), Math.Abs(j)) == ring && gen.RivuletNear(hx + i * 32, hz + j * 32) is { Count: > 3 } pools)
                    return new BlockPos(pools[pools.Count / 2].X, pools[pools.Count / 2].Y, pools[pools.Count / 2].Z);
            return null;
        });
        Add("rinnsal", rivulet);
        foreach (var (name, fits) in new (string, Func<ushort, bool>)[] { ("riff_nah", Nature.IsCoral), ("riff_aufwuchs", Nature.IsGrowth), ("riff_schwamm", Nature.IsSponge) })
            Add(name, await Task.Run(() => Find(warm, fits, 0, 12, 12)));
        Add("flechten", await Task.Run(() => Find(hz, Nature.IsLichen, 14, 0, 6, 4)));
        Add("teichbinse", await Task.Run(() => Find(hz, id => id == BlockIds.Tule, 2, 2, 4)));
        BlockPos? spring = await Task.Run<BlockPos?>(() =>
        {
            int c0 = hx / TerrainGenerator.HotCell, c1 = hz / TerrainGenerator.HotCell;
            for (int ring = 0; ring < 40; ring++)
            for (int i = -ring; i <= ring; i++)
            for (int j = -ring; j <= ring; j++)
                if (Math.Max(Math.Abs(i), Math.Abs(j)) == ring && gen.SpringsOf(c0 + i, c1 + j) is { Count: > 0 } list) return new BlockPos(list[0].X, list[0].Y, list[0].Z);
            return null;
        });
        if (spring is { } hot) spots.Add(("quelle", hot));
        else Note("Welt ohne heiße Quellen in der Nähe");
        Note($"Fundstellen: {string.Join(", ", spots.Select(p => $"{p.Name} {p.At.X}/{p.At.Y}/{p.At.Z}"))}");

        s.Hud.Visible = false;
        foreach (var (name, at) in spots)
        {
            s.Client.SendChat($"/tp {at.X + 9.5} {at.Y + 14} {at.Z + 0.5}".Replace(',', '.'));
            try { await Until(() => s.Client.World.HasChunk(at.Chunk), 60, $"{name} geladen"); }
            catch (Exception e) { Note(e.Message); continue; }
            await Seconds(9);
            var target = new Vec3d(at.X + 0.5, at.Y + (name == "flechten" ? 0.2 : 0.6), at.Z + 0.5);
            // Flechten sieht man von unten, alles andere von schräg oben
            var eye = name == "flechten" ? target + new Vec3d(2.6, -1.8, 2.2) : name.StartsWith("riff") ? target + (FreeEye(s, target) - target) * 0.62 : FreeEye(s, target);
            await Closeup(s, () => (s.Renderer.ToLocal(eye), s.Renderer.ToLocal(target)), "natur_welt_" + name, 65, 1.5);
            if (name == "flechten" || name.StartsWith("riff")) continue; // weiter weg steht Laub oder die Wasserfläche dazwischen
            var wide = target + (eye - target) * 2.2;
            await Closeup(s, () => (s.Renderer.ToLocal(wide), s.Renderer.ToLocal(target)), $"natur_welt_{name}_weit", 65, 1.0);
        }
        s.Hud.Visible = true;
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(1.0);
    }
}
