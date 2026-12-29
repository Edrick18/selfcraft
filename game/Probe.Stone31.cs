using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schaustücke der weiteren Baustoffe (<see cref="MoreBlocks"/>): Gesteine mit Quadern und Platten, Sand und Kies je Gestein, Fliesen, alte Böden,
/// Schädelbruchstein, Kristalle, alte Bretter, Säulen und dünne Stämme, dazu im Fach, in der Hand und an echten Stränden.
/// </summary>
public partial class Probe
{
    private async Task Stone31Look(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        var b = new Dictionary<BlockPos, ushort>();
        void Put(int x, int y, int z, ushort id) => b[P(x, y, z)] = id;

        // freie, ebene Fläche
        server.SetBlocks([.. from x in Enumerable.Range(-26, 53) from z in Enumerable.Range(-26, 45) from up in Enumerable.Range(-1, 9)
            select (P(x, up, z), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 14.5);
        s.Player.Body.Yaw = 0;
        await Seconds(1.0);
        s.Hud.Visible = false;

        async Task Show(Vec3d from, Vec3d to, string name, float fov = 55) =>
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X, feet.Y, feet.Z) + from), s.Renderer.ToLocal(new Vec3d(feet.X, feet.Y, feet.Z) + to)), name, fov, 0.6);

        async Task Build(string what)
        {
            server.SetBlocks([.. b.OrderBy(e => e.Key.Y).Select(e => (e.Key, e.Value))]);
            await Until(() => b.All(e => s.Client.World.GetBlock(e.Key) == e.Value), 8, what);
            await Seconds(1.2);
        }

        void Clear()
        {
            server.SetBlocks([.. b.Keys.OrderByDescending(p => p.Y).Select(p => (p, BlockIds.Air))]);
            b.Clear();
        }

        int Shape(ushort block) => Array.FindIndex(Shapes.Materials, m => m.Block == block);

        // ---- Gesteine: roh, Findling mit Moos, Quader, Platte, davor Treppe, Halbblock, Geröll und lose Steine
        for (int i = 0; i < MoreRocks.Count; i++)
        {
            int x = i * 4 - 18;
            for (int d = 0; d < 3; d++)
            for (int y = 0; y < 2; y++) Put(x + d, y, 0, MoreRocks.All[i]);
            Put(x + 2, 1, 0, MoreRocks.Erratic(i, true));
            for (int d = 0; d < 3; d++)
            {
                if (i < MoreRocks.Ashlars) { Put(x + d, 2, 0, MoreRocks.Ashlar(i)); Put(x + d, 3, 0, MoreRocks.Ashlar(i)); }
                if (i < MoreRocks.Polishes) { Put(x + d, 4, 0, MoreRocks.Polished(i)); Put(x + d, 5, 0, MoreRocks.Polished(i)); }
            }
            Put(x, 0, 2, MoreRocks.Rubble(i));
            Put(x + 1, 0, 2, MoreRocks.Loose(i));
            if (i < MoreRocks.Polishes && Shape(MoreRocks.Polished(i)) is var p and >= 0)
            {
                Put(x + 2, 0, 1, Shapes.HasStairs(MoreRocks.Polished(i)) ? Shapes.Stair(p, 0) : Shapes.Slab(p));
                Put(x + 2, 0, 2, Shapes.Slab(p));
            }
        }
        await Build("Gesteine");
        await Show(new Vec3d(-11, 4, 11), new Vec3d(-11, 2.4, 0), "01_gesteine_links", 60);
        await Show(new Vec3d(9, 4, 11), new Vec3d(9, 2.4, 0), "02_gesteine_rechts", 60);
        await Show(new Vec3d(3.5, 2.6, 4.6), new Vec3d(3.5, 1.2, 0), "03_schieferton_nah", 50);
        await Show(new Vec3d(19.5, 1.9, 4.2), new Vec3d(19.5, 0.8, 0), "04_schlacke_nah", 50);
        await Show(new Vec3d(-11, 2.6, 5), new Vec3d(-11, 0, 2), "05_lose_steine", 60);
        Clear();

        // ---- Schieferton in allen Mauerarten
        int shale = Array.IndexOf(StoneWalls.Kinds, MoreRocks.Shale);
        if (shale < 0) Fail("Schieferton fehlt in den Mauerarten");
        ushort[] walls = [MoreRocks.Shale, StoneWalls.Dry(shale), StoneWalls.Cobble(shale), StoneWalls.Fan(shale), MoreRocks.Ashlar(MoreRocks.ShaleAt), MoreRocks.Polished(MoreRocks.ShaleAt)];
        for (int i = 0; i < walls.Length; i++)
            for (int d = 0; d < 3; d++)
            for (int y = 0; y < 3; y++) Put(i * 3 - 9 + d, y, 0, walls[i]);
        for (int x = -9; x < 9; x++) Put(x, 0, 3, StoneWalls.Fence(shale));
        await Build("Schiefertonmauern");
        await Show(new Vec3d(0, 3, 9), new Vec3d(0, 1.2, 0), "06_schieferton_mauern", 65);
        Clear();

        // ---- alte, rissige Quader und alte Platten neben den neuen
        for (int r = 0; r < 6; r++)
            for (int d = 0; d < 3; d++)
            {
                int k = StoneWalls.KindOf(r * 3 % StoneWalls.Worked), w = r * 3 % StoneWalls.Worked, x = r * 3 - 9 + d;
                Put(x, 0, 0, StoneWalls.Aged(w));
                Put(x, 1, 0, StoneWalls.Aged(w));
                Put(x, 2, 0, StoneWalls.Cracked(w));
                Put(x, 3, 0, StoneWalls.Cracked(w));
                Put(x, 4, 0, StoneWalls.AgedPolished(w));
                Put(x, 5, 0, StoneWalls.AgedPolished(w));
            }
        await Build("alte Quader");
        await Show(new Vec3d(0, 3.5, 9.5), new Vec3d(0, 2.8, 0), "07_alte_quader", 62);
        Clear();

        // ---- Sand und Kies je Gestein, hinten Sand, vorn Kies, je drei breit, dazwischen die gewöhnlichen
        for (int k = 0; k < MoreSands.Count; k++)
        {
            int x = (k % 8) * 3 - 12, z = k < 8 ? 0 : -9;
            for (int d = 0; d < 3; d++)
            {
                for (int y = 0; y < 2; y++) Put(x + d, y, z - 1, MoreSands.Sand(k));
                Put(x + d, 0, z, MoreSands.Sand(k));
                Put(x + d, 0, z + 1, MoreSands.Gravel(k));
                Put(x + d, 0, z + 2, MoreSands.Gravel(k));
            }
        }
        for (int x = -13; x <= 12; x++)
            foreach (int z in new[] { 0, -9 })
                for (int y = 0; y < 2; y++) // hinten und an den Enden gehalten, sonst rutscht der Sand weg
                {
                    Put(x, y, z - 2, BlockIds.Granite);
                    if (x is -13 or 12) Put(x, y, z - 1, BlockIds.Granite);
                }
        await Build("Sand und Kies");
        await Show(new Vec3d(-6, 4.5, 7.5), new Vec3d(-6, 0.6, 0), "08_sand_a", 62);
        await Show(new Vec3d(6, 4.5, 7.5), new Vec3d(6, 0.6, 0), "09_sand_b", 62);
        await Show(new Vec3d(-6, 4.5, -1.6), new Vec3d(-6, 0.6, -9), "10_sand_c", 62);
        await Show(new Vec3d(6, 4.5, -1.6), new Vec3d(6, 0.6, -9), "11_sand_d", 62);
        await Show(new Vec3d(-10.5, 2.6, 4.2), new Vec3d(-10.5, 0.6, 0.6), "12_sand_nah", 50);
        Clear();

        // ---- alte Böden, Streu und Schädelbruchstein
        ushort[] grounds = [.. Enumerable.Range(0, MoreEarth.DirtyCount).Select(k => (ushort)(MoreEarth.Dirty(0, 0) + k)), MoreEarth.MuddyGravel, MoreEarth.SludgyGravel,
            MoreEarth.StrawBedding, MoreEarth.TrampledEarth, MoreEarth.BonySoil, MoreEarth.FireClay];
        for (int i = 0; i < grounds.Length; i++)
            for (int dx = 0; dx < 3; dx++)
            for (int dz = 0; dz < 3; dz++) Put(i % 8 * 3 - 12 + dx, 0, (i < 8 ? 0 : -6) + dz, grounds[i]);
        for (int k = 0; k < MoreEarth.SkullRocks.Length; k++)
            for (int d = 0; d < 3; d++)
            for (int y = 0; y < 3; y++) Put(k * 3 - 9 + d, y, -14, MoreEarth.Skull(k));
        await Build("Böden");
        await Show(new Vec3d(0, 6, 8.5), new Vec3d(0, 0, 0.5), "13_boeden_a", 66);
        await Show(new Vec3d(0, 6, 1.5), new Vec3d(0, 0, -5.5), "14_boeden_b", 66);
        await Show(new Vec3d(5, 2.8, -2), new Vec3d(5, 0.6, -5.4), "15_streu_knochen_nah", 55);
        await Show(new Vec3d(0, 2.4, -6.5), new Vec3d(0, 1.4, -14), "16_schaedel", 62);
        await Show(new Vec3d(-6, 1.8, -10.6), new Vec3d(-6, 1.5, -14), "17_schaedel_nah", 50);
        Clear();

        // ---- Fliesen: je Sorte eine Wandfläche mit Halbblock davor
        for (int k = 0; k < MoreTiles.Blocks.Length; k++)
            for (int d = 0; d < 2; d++)
            {
                for (int y = 0; y < 3; y++) Put(k * 2 - 13 + d, y, 0, MoreTiles.Blocks[k]);
                Put(k * 2 - 13 + d, 0, 1, Shapes.Slab(Shape(MoreTiles.Blocks[k])));
            }
        await Build("Fliesen");
        await Show(new Vec3d(0, 3.4, 9), new Vec3d(0, 1.2, 0), "18_fliesen", 72);
        await Show(new Vec3d(6, 2.4, 5), new Vec3d(6, 1.2, 0), "19_fliesen_nah", 60);
        Clear();

        // ---- Kristalle: je Art die Formen stehend, darüber hängend
        for (int t = 0; t < MoreCrystals.Types; t++)
            for (int f = 0; f < MoreCrystals.Forms; f++)
            {
                ushort id = MoreCrystals.Id(t, f, false);
                if (!BlockRegistry.Exists(id) || !MoreCrystals.Is(id)) continue;
                int x = t * 4 - 10 + f;
                Put(x, 0, 0, id);
                Put(x, 4, 0, BlockIds.Basalt);
                Put(x, 3, 0, MoreCrystals.Id(t, f, true));
            }
        await Build("Kristalle");
        await Show(new Vec3d(-4.5, 2.4, 6.5), new Vec3d(-4.5, 1.8, 0), "20_kristalle_links", 62);
        await Show(new Vec3d(5, 2.4, 6.5), new Vec3d(5, 1.8, 0), "21_kristalle_rechts", 62);
        await Show(new Vec3d(8, 1.6, 2.8), new Vec3d(8, 0.4, 0), "22_olivin_nah", 50);
        Clear();

        // ---- alte Bretter: Wand, Treppe, Halbblock; davor Zaun und Tor
        for (int k = 0; k < MoreWoods.OldPlanks.Length; k++)
        {
            int x = k * 3 - 13, m = Shape(MoreWoods.OldPlanks[k].Block);
            for (int d = 0; d < 3; d++)
            for (int y = 0; y < 3; y++) Put(x + d, y, 0, MoreWoods.OldPlanks[k].Block);
            Put(x, 0, 1, Shapes.Stair(m, 0));
            Put(x + 1, 0, 1, Shapes.Stair(m, 0));
            Put(x + 2, 0, 1, Shapes.Slab(m));
        }
        for (int age = 0; age < MoreWoods.FenceKinds; age++)
            for (int d = 0; d < 7; d++)
                if (d != 3) Put(age * 9 - 9 + d, 0, 4, MoreWoods.Fence(age));
                else Put(age * 9 - 9 + d, 0, 4, MoreWoods.Gate(age));
        await Build("alte Bretter");
        await Show(new Vec3d(-6.5, 3, 7.4), new Vec3d(-6.5, 1.3, 0), "23_alte_bretter_links", 66);
        await Show(new Vec3d(6.5, 3, 7.4), new Vec3d(6.5, 1.3, 0), "24_alte_bretter_rechts", 66);
        await Show(new Vec3d(11, 2.2, 4), new Vec3d(11, 1.4, 0), "25_ebenholz_nah", 62);
        await Show(new Vec3d(-5, 1.8, 8), new Vec3d(-5, 0.5, 4), "26_zaun_alt", 58);
        Clear();

        // ---- Maserung: je Holz längs, quer, stehend
        for (int w = 0; w < 12; w++)
        {
            ushort plank = Trees.AllPlanks.ElementAt(w);
            int x = w % 6 * 4 - 12, z = w < 6 ? 0 : -8;
            for (int g = 0; g < 3; g++)
            for (int y = 0; y < 2; y++) Put(x + g, y, z, MoreWoods.WithGrain(plank, g));
        }
        await Build("Maserung");
        await Show(new Vec3d(0, 4.4, 7.4), new Vec3d(0, 0.8, 0), "27_maserung", 72);
        await Show(new Vec3d(-10.5, 3.4, 3.4), new Vec3d(-10.5, 1, 0), "28_maserung_nah", 55);
        Clear();

        // ---- Säulen, Harz und dünne Stämme
        for (int i = 0; i < 6; i++)
        {
            bool fancy = i % 2 == 1;
            Put(i * 2 - 9, 0, 0, MoreWoods.Column(MoreWoods.Foot, fancy));
            for (int y = 1; y < 4; y++) Put(i * 2 - 9, y, 0, MoreWoods.Column(MoreWoods.Shaft, i < 2 ? fancy : (y + i) % 2 == 0));
            Put(i * 2 - 9, 4, 0, MoreWoods.Column(MoreWoods.Head, fancy));
        }
        for (int d = 0; d < 3; d++) Put(-9 + d, 0, 3, MoreWoods.Column(d, true, LaidLogs.AlongX));
        for (int y = 0; y < 4; y++) Put(4, y, 0, y == 1 ? MoreWoods.AcaciaResin : y == 2 ? MoreWoods.AcaciaResinPicked : BlockIds.AcaciaLog);
        for (int y = 0; y < 3; y++) Put(7, y, 0, MoreWoods.ThinCypress);
        for (int d = 0; d < 3; d++)
        {
            Put(9 + d, 0, 0, MoreWoods.Placed(MoreWoods.ThinCypress, LaidLogs.AlongX));
            Put(9 + d, 1, 0, MoreWoods.Placed(MoreWoods.ThinCypress, LaidLogs.AlongX));
            Put(13, 0, d - 1, MoreWoods.Placed(MoreWoods.ThinCypress, LaidLogs.AlongZ));
        }
        await Build("Säulen");
        await Show(new Vec3d(-4, 3, 8), new Vec3d(-4, 2, 0), "29_saeulen", 60);
        await Show(new Vec3d(-7.5, 1.7, 3.6), new Vec3d(-7.8, 1.2, 0), "30_saeulen_fuss_nah", 50);
        await Show(new Vec3d(-7.5, 4.4, 3.6), new Vec3d(-7.8, 3.8, 0), "31_saeulen_kopf_nah", 50);
        await Show(new Vec3d(6.5, 2.6, 5.6), new Vec3d(8.8, 0.9, 0), "32_harz_zypresse", 66);
        Clear();

        // ---- dieselben Dinge im Fach
        s.Hud.Visible = true;
        ushort[] things =
        [
            MoreRocks.Shale, MoreRocks.Scoria, MoreRocks.Ashlar(0), MoreRocks.Polished(6), MoreRocks.Polished(7), StoneWalls.Aged(0), StoneWalls.Cracked(1), StoneWalls.AgedPolished(2),
            MoreSands.Sand(1), MoreSands.Gravel(1), MoreSands.Sand(5), MoreSands.Gravel(5), MoreSands.Sand(12), MoreEarth.Dirty(1, 2), MoreEarth.MuddyGravel, MoreEarth.StrawBedding,
            MoreEarth.TrampledEarth, MoreEarth.BonySoil, MoreEarth.Skull(1), .. Enumerable.Range(0, MoreTiles.Count).Select(MoreTiles.Item), MoreTiles.Block(2), MoreTiles.Block(6),
            Shapes.Slab(Shape(MoreTiles.Block(0))), MoreCrystals.Id(0, 1, false), MoreCrystals.Id(1, 2, false), MoreCrystals.Id(3, 3, false), MoreCrystals.Id(4, 0, false),
            MoreWoods.OldAcacia, MoreWoods.OldEbony, MoreWoods.RottenEbony, Shapes.Stair(Shape(MoreWoods.OldAcacia)), MoreWoods.Fence(0), MoreWoods.Gate(1),
            MoreWoods.Column(0, false), MoreWoods.Column(1, true), MoreWoods.Column(2, true), MoreWoods.ThinCypress, ItemIds.WashPanBones,
        ];
        int page = 0;
        foreach (var part in things.Chunk(20))
        {
            server.ClearInventoryForTest("Probe");
            int slot = 0;
            foreach (ushort id in part)
            {
                server.SetSlotForTest("Probe", slot++, new ItemStack(id, 1));
                if (slot == Inventory.HotbarSize) slot = Inventory.FirstContent;
            }
            await Seconds(0.8);
            s.SetInventoryOpen(true);
            await Seconds(1.0);
            Shot($"33_fach_{page++}");
            s.SetInventoryOpen(false);
        }

        // ---- und in der Hand
        ushort[] held =
        [
            MoreRocks.Shale, MoreSands.Gravel(1), MoreTiles.Travertine, MoreTiles.Black, MoreCrystals.Id(3, 1, false), MoreCrystals.Id(4, 0, false), MoreWoods.Column(2, true), MoreWoods.ThinCypress,
            MoreWoods.Fence(0), MoreWoods.Gate(0), ItemIds.WashPanBones, MoreEarth.StrawBedding,
        ];
        s.Player.Body.Pitch = -0.1;
        for (int i = 0; i < held.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(held[i], 1));
            await Until(() => s.Client.Inventory[0].Id == held[i], 3, $"in der Hand: {ItemRegistry.Get(held[i]).Name}");
            s.Client.SelectSlot(0);
            await Seconds(0.8);
            Shot($"34_hand_{i:00}");
        }
        server.ClearInventoryForTest("Probe");
        s.Hud.Visible = false;

        // ---- echte Strände, je Gestein einer
        var beaches = await Task.Run(() => Beaches(server.Generator, feet, 5));
        if (beaches.Count < 3) Fail($"nur {beaches.Count} Strände gefunden");
        foreach (var (kind, at, yaw) in beaches)
        {
            s.Client.SendChat($"/tp {at.X + 0.5} {at.Y + 1.2} {at.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos() is var p && Math.Abs(p.X - at.X) <= 1 && Math.Abs(p.Z - at.Z) <= 1, 10, "am Strand");
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = -0.35;
            await Seconds(6);
            Shot($"35_strand_{BlockRegistry.Get(MoreSands.Sand(kind)).Key}");
        }
    }

    /// <summary>Alte Quader, Schädel, alte Bretter und Böden in einigen Bauwerken, dazu die geschnitzten Säulen in der Kammer der nächsten Anlage (40_kammer).</summary>
    private async Task Stone31Ruins(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var feet = s.Player.WorldPosition.ToBlockPos();
        string[] keys = ["castle_ruin", "chapel", "bronze_barrow", "homestead"];
        await RuinsLook(s, [.. StructureRegistry.All.Where(d => keys.Contains(d.Key))]);

        var site = await Task.Run(() =>
        {
            int cx = feet.X / TerrainGenerator.SiteCell, cz = feet.Z / TerrainGenerator.SiteCell;
            return (from r in Enumerable.Range(0, 6) from dz in Enumerable.Range(-r, 2 * r + 1) from dx in Enumerable.Range(-r, 2 * r + 1)
                    where Math.Max(Math.Abs(dx), Math.Abs(dz)) == r
                    let found = gen.SiteOfCell(cx + dx, cz + dz) where found is not null && found.Blocks.Any(MoreWoods.IsColumn) select found).FirstOrDefault();
        });
        if (site is null) { Fail("keine Anlage mit Säulen"); return; }
        int at = Array.FindIndex(site.Blocks, MoreWoods.IsColumn);
        var foot = new BlockPos(site.X0 + at % site.SizeX, site.Y0 + at / site.SizeX / site.SizeZ, site.Z0 + at / site.SizeX % site.SizeZ);
        var eye = foot.Offset(2, 0, 6);
        while (eye.Z > foot.Z + 1 && (site.At(eye.X, eye.Y, eye.Z) != BlockIds.Air || site.At(eye.X, eye.Y + 1, eye.Z) != BlockIds.Air)) eye = eye.Offset(0, 0, -1);
        s.Client.SendChat($"/tp {eye.X + 0.5} {eye.Y + 0.1} {eye.Z + 0.5}".Replace(',', '.'));
        await Until(() => s.Player.WorldPosition.ToBlockPos() is var p && Math.Abs(p.X - eye.X) <= 1 && Math.Abs(p.Z - eye.Z) <= 1, 10, "in der Kammer");
        await Seconds(5);
        server.SetBlocks([.. new[] { foot.Offset(1, 0, 1), foot.Offset(3, 0, 1), foot.Offset(2, 0, 3) }.Where(p => site.At(p.X, p.Y, p.Z) == BlockIds.Air).Select(p => (p, BlockIds.Torch))]);
        s.Hud.Visible = false;
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Seconds(3);
        Shot("40_kammer");
        Note($"Kammer bei {foot}, Auge {eye}");
    }

    /// <summary>Trockene Sandplätze am Wasser, je Sorte Sand der nächste; der Blick geht am Ufer entlang schräg zum Wasser.</summary>
    private static List<(int Kind, BlockPos At, double Yaw)> Beaches(TerrainGenerator land, BlockPos from, int want)
    {
        const int sea = WorldConstants.SeaLevel;
        var found = new List<(int, BlockPos, double)>();
        for (int r = 1; r < 130 && found.Count < want; r++)
        for (int dz = -r; dz <= r && found.Count < want; dz++)
        for (int dx = -r; dx <= r && found.Count < want; dx += Math.Abs(dz) == r ? 1 : 2 * r)
        {
            int x = from.X + dx * 40, z = from.Z + dz * 40;
            if (land.GroundAt(x, z) is not { Flooded: false } g || g.Height < sea || g.Height > sea + 3) continue;
            int kind = land.SandKindAt(x, z);
            if (kind < 0 || found.Any(f => f.Item1 == kind)) continue;
            (int X, int Z)[] sides = [(0, -1), (-1, 0), (0, 1), (1, 0)]; // Blick 0 geht nach Norden, dann nach links herum
            int side = Array.FindIndex(sides, d => land.GroundAt(x + d.X * 12, z + d.Z * 12).Flooded);
            if (side < 0) continue;
            var pos = new BlockPos(x, g.Height, z);
            if (land.Generate(pos.Chunk).Get(x & 31, g.Height & 31, z & 31) != MoreSands.Sand(kind)) continue;
            found.Add((kind, pos.Offset(0, 1, 0), side * Math.PI / 2));
        }
        return found;
    }
}
