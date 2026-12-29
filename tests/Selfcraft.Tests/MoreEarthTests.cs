using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Sand und Kies je Gestein, alte Böden, Schädelbruchstein, alte Quader in Ruinen und die weiteren Kristalle.</summary>
public static class MoreEarthTests
{
    private const int S = WorldConstants.ChunkSize;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static BlockDef Def(ushort id) => BlockRegistry.Get(id);

    [Test]
    public static void EveryKindOfSandAndGravelIsASortOfTheSame()
    {
        Assert.Equal(MoreSands.Count, MoreSands.Kinds.Length, "Gesteine");
        for (int k = 0; k < MoreSands.Count; k++)
        {
            ushort sand = MoreSands.Sand(k), gravel = MoreSands.Gravel(k);
            Assert.True(BlockRegistry.IsRock(MoreSands.Kinds[k]) && MoreSands.KindOf(MoreSands.Kinds[k]) == k && MoreSands.RockOf(sand) == MoreSands.Kinds[k] && MoreSands.RockOf(gravel) == MoreSands.Kinds[k], Name(sand));
            Assert.True(MoreSands.IsSand(sand) && !MoreSands.IsGravel(sand) && MoreSands.IsGravel(gravel) && !MoreSands.IsSand(gravel), Name(gravel));
            Assert.True(Falling.IsLoose(sand) && Falling.IsLoose(gravel), "Sand und Kies fallen");
            foreach (var (id, plain, pan) in ((ushort, ushort, ushort)[])[(sand, BlockIds.Sand, ItemIds.WashPanSand), (gravel, BlockIds.Gravel, ItemIds.WashPanGravel)])
            {
                Assert.True(Def(id).Hardness == Def(plain).Hardness && Def(id).Material == Def(plain).Material && !Def(id).NeedsTool, Name(id) + ": Abbau wie gewöhnlicher");
                Assert.Equal(StackSizes.Of(plain), StackSizes.Of(id), Name(id) + ": Stapel");
                Assert.Equal(pan, Panning.FilledWith(id), Name(id) + ": Waschpfanne");
                Assert.True(BlockDrops.Roll(id, null, new Random(1)).Single() == new ItemStack(id, 1), Name(id) + " gibt sich selbst");
                Assert.Equal(plain, ItemCatalog.EntryOf(id), Name(id) + ": Eintrag");
            }
        }
        Assert.Equal(MoreSands.Count + 1, ItemCatalog.Family(BlockIds.Sand).Count(), "Sorten in einem Eintrag");
    }

    /// <summary>Jedes Rezept mit gewöhnlichem Sand oder Kies geht mit jeder Sorte und gibt dasselbe, auch gemischt.</summary>
    [Test]
    public static void RecipesTakeEveryKind()
    {
        var wanted = Recipes.All.Where(r => !r.Exact && r.Inputs.Any(i => i is BlockIds.Sand or BlockIds.Gravel) && r.Inputs.All(i => i is BlockIds.Sand or BlockIds.Gravel || !Recipes.IsGroup(i) || Recipes.Variants(i).Any())).ToList();
        Assert.True(wanted.Count > 8, $"{wanted.Count} Rezepte mit Sand oder Kies");
        int tried = 0;
        foreach (var r in wanted)
        {
            var plain = Grid(r, k: -1);
            if (Recipes.Match(plain) is not { } base_ || base_.Id != r.Id) continue; // Werkzeug nötig oder mehrdeutig: das prüfen die Rezepttests
            tried++;
            for (int k = 0; k < MoreSands.Count; k++) Assert.True(Recipes.Match(Grid(r, k))?.Id == r.Id, $"{Name(r.Output.Id)} mit Sorte {k}");
        }
        Assert.True(tried > 5, $"{tried} Rezepte gelegt");
        Assert.True(Recipes.Accepts(BlockIds.Sand, MoreSands.Sand(4)) && !Recipes.Accepts(BlockIds.Sand, MoreSands.Gravel(4)) && !Recipes.Accepts(BlockIds.Gravel, MoreEarth.MuddyGravel), "Auswahl");
        Assert.Equal("Sand (beliebig)", Recipes.IngredientName(BlockIds.Sand), "Name der Zutat");

        static ItemStack[] Grid(Recipe r, int k)
        {
            var grid = new ItemStack[Recipes.GridSize];
            for (int i = 0; i < r.Inputs.Length; i++)
            {
                ushort id = r.Inputs[i];
                if (k >= 0) id = id == BlockIds.Sand ? MoreSands.Sand((k + i) % MoreSands.Count) : id == BlockIds.Gravel ? MoreSands.Gravel((k + i) % MoreSands.Count) : id;
                grid[r.Shape is null ? i : r.Cells[i]] = new ItemStack(id, System.Math.Max(1, r.Amount(i)));
            }
            return grid;
        }
    }

    [Test]
    public static void MortarBarrelTakesEverySand()
    {
        var mortar = Barrels.All.First(r => r.Item == BlockIds.Sand);
        for (int k = 0; k < MoreSands.Count; k++)
        {
            Assert.True(Barrels.For(mortar.Liquid, MoreSands.Sand(k)) == mortar && Barrels.IsIngredient(MoreSands.Sand(k)), Name(MoreSands.Sand(k)));
        }
        Assert.True(Barrels.For(mortar.Liquid, MoreSands.Gravel(0)) is null, "Kies gibt keinen Mörtel");
    }

    /// <summary>
    /// In der Welt liegt der Sand und Kies des Gesteins: Verglichen mit derselben Welt ohne diese Regel ändert sich nur Sand und Kies, fast nirgends bleibt
    /// gewöhnlicher, und es kommen viele Sorten vor. Das Fernland zeigt oben dieselbe Sorte.
    /// </summary>
    [Test]
    public static void WorldSortsItsSandByRock()
    {
        var kinds = new HashSet<ushort>();
        int sorted = 0, plain = 0, matches = 0, asked = 0;
        for (int seed = 3; seed < 6; seed++)
        {
            var climate = new Climate(seed, new WorldSettings { }, 0);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            var old = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature, RockSands = false };
            for (int i = 0; i < 90; i++)
            {
                int cx = (int)(Hashing.Unit(seed, i, 0, 71) * 400) - 200, cz = (int)(Hashing.Unit(seed, i, 1, 71) * 400) - 200, cy = gen.SurfaceHeight(cx * S + 16, cz * S + 16) >> 5;
                Chunk a = gen.Generate(new ChunkPos(cx, cy, cz)), b = old.Generate(new ChunkPos(cx, cy, cz));
                for (int n = 0; n < S * S * S; n++)
                {
                    int x = n & 31, y = n >> 5 & 31, z = n >> 10;
                    ushort now = a.Get(x, y, z), was = b.Get(x, y, z);
                    if (now != was)
                    {
                        Assert.True(was is BlockIds.Sand or BlockIds.Gravel or BlockIds.StonySand, $"{BlockRegistry.Get(was).Name} wird {BlockRegistry.Get(now).Name}");
                        Assert.True(MoreSands.Is(now) || now is MoreEarth.MuddyGravel or MoreEarth.FireClay, Name(now));
                        if (was == BlockIds.Sand && now != MoreEarth.FireClay) Assert.True(MoreSands.IsSand(now), "Sand bleibt Sand");
                        kinds.Add(now);
                        sorted++;
                    }
                    else if (was is BlockIds.Sand or BlockIds.Gravel) plain++;
                }
                for (int lz = 0; lz < S; lz += 5)
                for (int lx = 0; lx < S; lx += 5)
                {
                    int wx = cx * S + lx, wz = cz * S + lz, h = gen.SurfaceHeight(wx, wz);
                    if (h >> 5 != cy || !MoreSands.Is(a.Get(lx, h & 31, lz))) continue;
                    asked++;
                    if (MoreSands.RockOf(a.Get(lx, h & 31, lz)) == MoreSands.Kinds[System.Math.Max(0, gen.SandKindAt(wx, wz))]) matches++;
                }
            }
        }
        Assert.True(sorted > 3000 && plain < sorted / 20, $"{sorted} sortiert, {plain} gewöhnlich");
        Assert.True(kinds.Count(MoreSands.IsSand) >= 5 && kinds.Count(k => MoreSands.IsGravel(k)) >= 5, string.Join(", ", kinds.Select(k => BlockRegistry.Get(k).Name)));
        Assert.True(asked > 200 && matches == asked, $"{matches} von {asked} an der Oberfläche wie gefragt");
    }

    [Test]
    public static void DirtyGravelFallsButIsNoIngredient()
    {
        ushort[] gravels = [.. Enumerable.Range(0, 3).SelectMany(w => Enumerable.Range(0, 3).Select(t => MoreEarth.Dirty(w, t))), MoreEarth.Dirty(3, 1), MoreEarth.MuddyGravel, MoreEarth.SludgyGravel];
        Assert.Equal(12, gravels.Distinct().Count(), "Sorten");
        foreach (ushort id in gravels) Assert.True(Falling.IsLoose(id) && MoreSands.IsGravel(id) && !MoreSands.IsCleanGravel(id) && Panning.FilledWith(id) == 0, Name(id));
        foreach (ushort id in (ushort[])[MoreEarth.StrawBedding, MoreEarth.TrampledEarth, MoreEarth.BonySoil, MoreEarth.Skull(0)]) Assert.True(!Falling.IsLoose(id), Name(id) + " fällt nicht");
    }

    [Test]
    public static void StrawAndEarthMakeBedding()
    {
        var grid = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < 3; i++) (grid[i], grid[i + 3]) = (new ItemStack(ItemIds.DryGrass, 1), new ItemStack(Soil.Dirt(i), 1));
        Assert.True(Recipes.Match(grid)?.Output == new ItemStack(MoreEarth.StrawBedding, 4), "drei Trockengras über drei Erde jeder Güte");
    }

    [Test]
    public static void BonySoilGivesBonesNotOre()
    {
        Assert.Equal(ItemIds.WashPanBones, Panning.FilledWith(MoreEarth.BonySoil), "Pfanne");
        Assert.True(Panning.IsFilled(ItemIds.WashPanBones) && Panning.IsPan(ItemIds.WashPanBones), "gefüllt");
        var rng = new Random(5);
        int bones = 0, copper = 0, none = 0;
        for (int i = 0; i < 4000; i++)
        {
            var found = Panning.RollFrom(rng, Panning.Bones);
            if (found.IsEmpty) none++;
            if (found.Id == ItemIds.Bone) bones++;
            if (found.Id == ItemIds.CopperNugget) copper++;
        }
        Assert.True(bones is > 1000 and < 1400 && none is > 1100 and < 1700, $"{bones} Knochen, {none} leer");
        Assert.Equal(0, copper, "Kupfer");
    }

    /// <summary>In den Ruinen der Welt stehen alte Quader, alte Platten und rissige Quader, liegen schmutziger Kies, zertrampelte Erde und Knochenerde, und in manchen Mauern sitzen Schädel.</summary>
    [Test]
    public static void RuinsHoldTheOldThings()
    {
        var gen = new TerrainGenerator(11);
        var count = new Dictionary<ushort, int>();
        int stoneAge = 0;
        foreach (var def in StructureRegistry.All)
            for (int i = 0; i < 12; i++)
            {
                var plan = StructurePlan.Create(gen, def, 4000 + i * 300, -2500 + i * 170, i % 4);
                var again = StructurePlan.Create(gen, def, 4000 + i * 300, -2500 + i * 170, i % 4);
                StructureBuild built = plan.Build(), twin = again.Build();
                Assert.Equal(built.Blocks.Count, twin.Blocks.Count, def.Key);
                foreach (var (p, id) in built.Blocks)
                {
                    count[id] = count.GetValueOrDefault(id) + 1;
                    if (def.Epoch < Epoch.Bronze && Enumerable.Range(0, StoneWalls.Worked).Any(r => StoneWalls.Aged(r) == id)) stoneAge++;
                    Assert.Equal(id, twin.Blocks[p], def.Key);
                }
            }
        int Sum(Func<int, ushort> of, int n) => Enumerable.Range(0, n).Sum(k => count.GetValueOrDefault(of(k)));
        string told = string.Join(", ", count.Where(c => c.Key >= BlockIds.MoreFrom).Select(c => $"{BlockRegistry.Get(c.Key).Name} {c.Value}"));
        int aged = Sum(StoneWalls.Aged, StoneWalls.Worked), cracked = Sum(StoneWalls.Cracked, StoneWalls.Worked), polished = Sum(StoneWalls.AgedPolished, StoneWalls.Worked);
        Assert.True(aged > 300 && cracked > 40 && polished > 40 && cracked < aged, $"alt {aged}, rissig {cracked}, Platten {polished}");
        Assert.Equal(0, stoneAge, "Quader vor der Bronzezeit");
        Assert.True(Sum(MoreEarth.Skull, MoreEarth.SkullRocks.Length) > 20, told);
        Assert.True(Enumerable.Range(0, MoreEarth.DirtyCount).Count(k => count.ContainsKey((ushort)(MoreEarth.Dirty(0, 0) + k))) >= 9, told);
        Assert.True(count.ContainsKey(MoreEarth.SludgyGravel) && count.ContainsKey(MoreEarth.TrampledEarth) && count.ContainsKey(MoreEarth.BonySoil), told);
        Assert.True(count.GetValueOrDefault(BlockIds.Stone) > 1000, "gewöhnlicher Stein bleibt zu finden");
    }

    /// <summary>Feuerton liegt nur im Sand und Kies aus Bauxit, höchstens auf einem guten Teil davon, und gibt 4 bis 5 Klumpen.</summary>
    [Test]
    public static void FireClayLiesInBauxiteSand()
    {
        var gen = new TerrainGenerator(11);
        int bauxite = MoreSands.KindOf(OreIds.BauxiteRock), clay = 0, sand = 0;
        for (int cz = -60; cz < 60 && clay < 400; cz++)
        for (int cx = -60; cx < 60 && clay < 400; cx++)
        {
            int x0 = cx * 96, z0 = cz * 96;
            if (gen.SandKindAt(x0 + 16, z0 + 16) != bauxite) continue;
            int cy = gen.SurfaceHeight(x0 + 16, z0 + 16) >> 5;
            var chunk = gen.Generate(new ChunkPos(x0 >> 5, cy, z0 >> 5));
            for (int n = 0; n < S * S * S; n++)
            {
                int x = n & 31, y = n >> 5 & 31, z = n >> 10;
                ushort id = chunk.Get(x, y, z);
                if (id == MoreSands.Sand(bauxite) || id == MoreSands.Gravel(bauxite)) sand++;
                if (id != MoreEarth.FireClay) continue;
                clay++;
                Assert.Equal(bauxite, gen.SandKindAt(x0 + x, z0 + z), "Gestein unter dem Feuerton");
            }
        }
        Assert.True(clay > 40 && sand > clay, $"{clay} Feuerton neben {sand} Bauxitsand und -kies");
        Assert.True(!Falling.IsLoose(MoreEarth.FireClay), "Feuerton fällt nicht");
        var rng = new Random(4);
        for (int i = 0; i < 50; i++)
            Assert.True(BlockDrops.Roll(MoreEarth.FireClay, null, rng).Single() is { Id: ItemIds.FireClay, Count: >= 3 and <= 6 }, "Klumpen Feuerton");
    }

    [Test]
    public static void CrystalsStayWhole()
    {
        ushort[] all = [.. BlockRegistry.All.Where(d => MoreCrystals.Is(d.Id)).Select(d => d.Id)];
        Assert.Equal(32, all.Length, "Kristalle");
        foreach (ushort id in all)
        {
            Assert.True(BlockIds.IsCrystal(id) && BlockDrops.Roll(id, null, new Random(2)).Single() == new ItemStack(MoreCrystals.ItemOf(id), 1), Name(id) + " bleibt ganz");
            Assert.Equal(!MoreCrystals.Hangs(id), ItemCatalog.Listed.Any(d => d.Id == id), Name(id) + " im Verzeichnis");
            Assert.True(MoreCrystals.Hangs(MoreCrystals.Placed(id, ceiling: true)) && !MoreCrystals.Hangs(MoreCrystals.Placed(id, ceiling: false)), Name(id));
            for (int v = 0; v < Core.Meshing.Models.CrystalVariants; v++)
            {
                var b = Core.Meshing.Models.Bounds(Core.Meshing.Models.Crystal(id, v));
                Assert.True(b.X0 > -0.13f && b.Z0 > -0.13f && b.X1 < 1.13f && b.Z1 < 1.13f && b.Y0 > -0.15f && b.Y1 < 1.15f, $"{BlockRegistry.Get(id).Key} {v}: {b}");
            }
        }
    }

    /// <summary>In den Höhlen wachsen die neuen Formen jeder Art, Olivin nur an dunklem Gestein.</summary>
    [Test]
    public static void CavesGrowThem()
    {
        var found = new HashSet<ushort>();
        bool Whole() => Enumerable.Range(0, MoreCrystals.Types).All(t => found.Any(f => MoreCrystals.TypeOf(f) == t))
            && Enumerable.Range(0, MoreCrystals.Forms).All(form => found.Any(f => MoreCrystals.FormOf(f) == form));
        for (int seed = 1; seed <= 4; seed++)
        {
            var gen = new TerrainGenerator(seed);
            for (int i = 0; i < 700 && !Whole(); i++) // bis jede Art und Form einmal da war
            {
                var pos = new ChunkPos((int)(Hashing.Unit(seed, i, 0, 5) * 600) - 300, (int)(Hashing.Unit(seed, i, 1, 5) * 3), (int)(Hashing.Unit(seed, i, 2, 5) * 600) - 300);
                var chunk = gen.Generate(pos);
                for (int n = 0; n < S * S * S; n++)
                {
                    int x = n & 31, y = n >> 5 & 31, z = n >> 10;
                    ushort id = chunk.Get(x, y, z);
                    if (!MoreCrystals.Is(id)) continue;
                    found.Add(id);
                    int at = MoreCrystals.Hangs(id) ? y + 1 : y - 1;
                    if (at is >= 0 and < S) Assert.True(BlockRegistry.Get(chunk.Get(x, at, z)) is { Render: RenderKind.Opaque, Material: BlockMaterial.Stone }, $"{BlockRegistry.Get(id).Name} sitzt am Fels, nicht an {BlockRegistry.Get(chunk.Get(x, at, z)).Name}");
                }
            }
        }
        string told = string.Join(", ", found.Select(f => BlockRegistry.Get(f).Key));
        for (int type = 0; type < MoreCrystals.Types; type++)
            Assert.True(found.Any(f => MoreCrystals.TypeOf(f) == type), $"Art {type} fehlt: {told}");
        for (int form = 0; form < MoreCrystals.Forms; form++)
            Assert.True(found.Any(f => MoreCrystals.FormOf(f) == form), $"Form {form} fehlt: {told}");
    }
}
