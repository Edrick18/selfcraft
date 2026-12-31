using System.Diagnostics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Landschaftsformen je Gegend, Startgegend und Gestein (Provinzgrenzen, Schichten, Gänge, Linsen).</summary>
public static class LandformTests
{
    private const int Sea = WorldConstants.SeaLevel, C = WorldConstants.WorldCenter;
    private static readonly long[] Seeds = [1200474843721639755, 4711, 42, 7, 999, 12345];

    /// <summary>Stellen, an denen eine Form im Umkreis von 150 Blöcken ganz gilt, nächste an der Weltmitte zuerst.</summary>
    private static IEnumerable<(int X, int Z)> Places(TerrainGenerator gen, LandformKind kind)
    {
        for (int r = 0; r < 60; r++)
        for (int j = -r; j <= r; j++)
        for (int i = -r; i <= r; i += System.Math.Abs(j) == r ? 1 : System.Math.Max(1, 2 * r))
        {
            int x = C + i * 120, z = C + j * 120;
            bool Full(int dx, int dz) => gen.LandformAt(x + dx, z + dz) is var f && f.Kind == kind && f.Weight > 0.95;
            if (Full(0, 0) && Full(150, 0) && Full(-150, 0) && Full(0, 150) && Full(0, -150)) yield return (x, z);
        }
    }

    [Test]
    public static void LandformsLeaveMostLandOrdinary()
    {
        // Weit verstreute Stellen treffen jedes Mal ein neues Feld der Seen: die Reihen rechnen nebeneinander
        const int step = 240, side = 12000 / step;
        var samples = new (Ground Ground, LandformKind Kind)[Seeds.Length * side * side];
        var gens = Seeds.Select(seed => new TerrainGenerator(seed)).ToArray();
        Parallel.For(0, Seeds.Length * side, row =>
        {
            var gen = gens[row / side];
            for (int i = 0; i < side; i++)
            {
                int x = C - 6000 + i * step, z = C - 6000 + row % side * step;
                var (kind, weight) = gen.LandformAt(x, z);
                samples[row * side + i] = (gen.GroundAt(x, z), weight > 0.5 ? kind : LandformKind.Common);
            }
        });
        var count = new int[Enum.GetValues<LandformKind>().Length];
        int land = 0, wet = 0, lakes = 0, all = samples.Length, highest = 0;
        for (int at = 0; at < all; at++)
        {
            var (g, kind) = samples[at];
            highest = System.Math.Max(highest, g.Height);
            Assert.True(g.Height >= Sea || g.Flooded, "unter dem Meeresspiegel steht Wasser");
            if (g.Flooded && (g.Water == Sea || gens[at / (side * side)].IsRiver(C - 6000 + at % side * step, C - 6000 + at / side % side * step))) { wet++; continue; }
            if (g.Flooded) lakes++;
            land++;
            count[(int)kind]++;
        }
        double water = wet / (double)all, common = count[0] / (double)land;
        Console.WriteLine($"    Meer und Flüsse {water:P1}, Seen im Land {lakes / (double)all:P1}, höchster Boden {highest}, " + string.Join(", ", Enum.GetValues<LandformKind>().Select(k => $"{k} {count[(int)k] / (double)land:P1}")));
        // Auf der ganzen Welt rund 40 %; um die Weltmitte weniger, weil dort immer Festland liegt
        Assert.True(water is > 0.22 and < 0.42, $"Wasseranteil um 31 %, hier {water:P1}");
        Assert.True(common is > 0.55 and < 0.85, $"der größere Teil des Landes bleibt gewöhnlich ({common:P0})");
        for (int k = 1; k < count.Length; k++) // Felsnadeln und große Sümpfe sind seltener
            Assert.True(count[k] > land * ((LandformKind)k is LandformKind.Needles or LandformKind.Marsh ? 0.008 : 0.02), $"{(LandformKind)k} kommt vor");
        Assert.True(highest < WorldConstants.WorldHeight - 24, $"über dem höchsten Boden ({highest}) bleibt Platz");
        Assert.True(highest > Sea + 95, $"es gibt hohe Gipfel ({highest})");
    }

    [Test]
    public static void EachLandformHasItsShape()
    {
        // Gemessen im Umkreis von 150 Blöcken um Stellen, an denen die Form ganz gilt: Höhen, Anteil ebener Flächen und Felswände
        foreach (var kind in Enum.GetValues<LandformKind>().Skip(1))
        {
            var heights = new List<int>();
            int flat = 0, wall = 0, places = 0;
            foreach (long seed in Seeds.Take(3))
            {
                var gen = new TerrainGenerator(seed);
                foreach (var (px, pz) in Places(gen, kind).Take(2))
                {
                    places++;
                    for (int z = pz - 150; z <= pz + 150; z += 6)
                    for (int x = px - 150; x <= px + 150; x += 6)
                    {
                        var g = gen.GroundAt(x, z);
                        if (g.Flooded || gen.IsRiver(x, z)) continue;
                        heights.Add(g.Height - Sea);
                        int near = System.Math.Max(System.Math.Abs(gen.SurfaceHeight(x + 1, z) - g.Height), System.Math.Abs(gen.SurfaceHeight(x, z + 1) - g.Height));
                        int far = System.Math.Max(System.Math.Abs(gen.SurfaceHeight(x + 10, z) - g.Height), System.Math.Abs(gen.SurfaceHeight(x, z + 10) - g.Height));
                        if (near >= 3) wall++;
                        if (far <= 1) flat++;
                    }
                }
            }
            heights.Sort();
            int At(double share) => heights[(int)(share * (heights.Count - 1))];
            double flats = flat / (double)heights.Count, walls = wall / (double)heights.Count;
            Console.WriteLine($"    {kind,-8} {places} Stellen: Höhe 10/50/90/100 % {At(0.1)}/{At(0.5)}/{At(0.9)}/{At(1)}, eben {flats:P0}, Felswand {walls:P1}");
            Assert.True(places >= 4, $"{kind} ist zu finden");
            switch (kind)
            {
                case LandformKind.Mesa: Assert.True(flats > 0.3 && walls > 0.02 && At(0.9) - At(0.1) > 25, "Tafelberge: ebene Flächen, dazwischen Wände"); break;
                case LandformKind.Canyon: Assert.True(walls > 0.02 && At(0.05) < 14 && At(0.7) > 35, "Schluchten: Sohle knapp über dem Meer, Hochebene darüber"); break;
                case LandformKind.Plain: Assert.True(flats > 0.7 && walls < 0.01, "Ebenen sind weit und flach"); break;
                case LandformKind.Karst: Assert.True(walls > 0.03 && At(0.5) < 25 && At(1) > 40, "Karst: Türme über flachem Talboden"); break;
                case LandformKind.Rolling: Assert.True(walls < 0.01 && flats < 0.6 && At(0.9) - At(0.1) is > 8 and < 40, "Rundhügel: bewegt, aber ohne Wände"); break;
                case LandformKind.Needles: Assert.True(walls > 0.02 && flats > 0.15 && At(0.5) < 30 && At(1) > 45, "Felsnadeln: schmale Türme über flachem Land"); break;
                case LandformKind.Marsh: Assert.True(walls < 0.02 && At(0.5) <= 2 && At(0.9) < 8, "großer Sumpf: flach auf Meereshöhe"); break;
                case LandformKind.Alpine: Assert.True(At(1) > 80 && At(0.9) - At(0.1) > 35 && flats < 0.2, "Hochgebirge: hohe Gipfel über tiefen Tälern"); break;
            }
        }
    }

    [Test]
    public static void LandformsFadeWithoutSteps()
    {
        // Das Gewicht ändert sich von Block zu Block kaum, und die Form wechselt nur, wo ihr Gewicht null ist: sonst stünden gerade Kanten im Land
        double most = 0, atChange = 0;
        foreach (long seed in Seeds.Take(3))
        {
            var gen = new TerrainGenerator(seed);
            for (int line = 0; line < 6; line++)
            {
                (LandformKind Kind, double Weight)? last = null;
                for (int i = -6000; i < 6000; i++)
                {
                    int along = C + i, across = C - 3000 + line * 1100;
                    var f = line % 2 == 0 ? gen.LandformAt(along, across) : gen.LandformAt(across, along);
                    if (last is { } l)
                    {
                        if (l.Kind == f.Kind) most = System.Math.Max(most, System.Math.Abs(l.Weight - f.Weight));
                        else atChange = System.Math.Max(atChange, System.Math.Max(l.Weight, f.Weight));
                    }
                    last = f;
                }
            }
        }
        Console.WriteLine($"    größte Änderung je Block {most:0.0000}, größtes Gewicht beim Wechsel {atChange:0.0000}");
        Assert.True(most < 0.03, $"Gewicht ändert sich allmählich ({most:0.000} je Block)");
        Assert.True(atChange < 0.01, $"Formen wechseln nur beim Gewicht null ({atChange:0.000})");
    }

    [Test]
    public static void LandformsHaveNoTrapPits()
    {
        // Wer irgendwo hineinfällt, kommt in Schritten von höchstens einem Block wieder heraus (Karst: höchstens winzige Spalten zwischen Türmen)
        const int n = 420;
        foreach (var kind in Enum.GetValues<LandformKind>().Skip(1))
        {
            int trapped = 0, area = 0;
            foreach (long seed in Seeds.Take(3))
            {
                var gen = new TerrainGenerator(seed);
                var (px, pz) = Places(gen, kind).First();
                var top = new int[n * n];
                Parallel.For(0, n, z =>
                {
                    for (int x = 0; x < n; x++)
                    {
                        var g = gen.GroundAt(px - n / 2 + x, pz - n / 2 + z);
                        top[z * n + x] = System.Math.Max(g.Height, g.Water);
                    }
                });
                // rückwärts vom Rand aus: von welcher Säule kommt man dorthin?
                var free = new bool[n * n];
                var open = new Stack<int>();
                void Mark(int k) { if (!free[k]) { free[k] = true; open.Push(k); } }
                for (int i = 0; i < n; i++) { Mark(i); Mark((n - 1) * n + i); Mark(i * n); Mark(i * n + n - 1); }
                while (open.Count > 0)
                {
                    int k = open.Pop(), x = k % n, z = k / n;
                    void From(int a) { if (top[k] <= top[a] + 1) Mark(a); }
                    if (x > 0) From(k - 1);
                    if (x < n - 1) From(k + 1);
                    if (z > 0) From(k - n);
                    if (z < n - 1) From(k + n);
                }
                area += n * n;
                trapped += free.Count(f => !f);
            }
            Console.WriteLine($"    {kind,-8} ohne Ausweg {trapped} von {area} Säulen");
            Assert.True(trapped < area * 0.0005, $"{kind}: keine Kessel ohne Ausweg ({trapped} Säulen)");
        }
    }

    [Test]
    public static void ContinentsAreWideWithSeasBetween()
    {
        // Wunsch des Nutzers: große Landmassen statt vieler Inseln, dazwischen Meere, zusammen rund 40 % Wasser
        const int cells = 200, step = 200; // 40 mal 40 Kilometer je Startzahl
        const double unit = step * step / 1e6;
        double wide = 0, crumbs = 0, land = 0;
        var gate = new object();
        Parallel.For(0, 10, k =>
        {
            var gen = new TerrainGenerator(100 + k * 6151);
            var sea = new bool[cells * cells];
            for (int i = 0; i < sea.Length; i++) sea[i] = gen.IsSeaCountry(C + (i % cells - cells / 2) * step, C + (i / cells - cells / 2) * step);
            var seen = new bool[sea.Length];
            var open = new Stack<int>();
            double widestSea = 0;
            for (int i = 0; i < sea.Length; i++)
            {
                if (seen[i]) continue;
                int count = 0;
                seen[i] = true;
                open.Push(i);
                while (open.TryPop(out int at))
                {
                    count++;
                    int x = at % cells, z = at / cells;
                    void Next(int nx, int nz)
                    {
                        if (nx < 0 || nz < 0 || nx >= cells || nz >= cells || seen[nz * cells + nx] || sea[nz * cells + nx] != sea[at]) return;
                        seen[nz * cells + nx] = true;
                        open.Push(nz * cells + nx);
                    }
                    Next(x + 1, z); Next(x - 1, z); Next(x, z + 1); Next(x, z - 1);
                }
                double area = count * unit;
                if (sea[i]) widestSea = System.Math.Max(widestSea, area);
                else lock (gate)
                {
                    land += area;
                    if (area >= 60) wide += area;
                    if (area < 3) crumbs += area;
                }
            }
            Assert.True(widestSea >= 40, $"ein richtiges Meer in der Gegend (Startzahl {100 + k * 6151}, größtes {widestSea:0} km²)");
        });
        Assert.True(wide / land > 0.88, $"fast alles Land gehört zu großen Landmassen ({wide / land:P0})");
        Assert.True(crumbs / land < 0.03, $"kleine Inseln sind selten ({crumbs / land:P1} des Landes)");
    }

    [Test]
    public static void AboutTwoFifthsOfTheWorldAreWater()
    {
        long all = 0, wet = 0;
        Parallel.For(0, 40, k =>
        {
            var gen = new TerrainGenerator(1000 + k * 7919);
            var rng = new Random(k + 5);
            int n = 0, w = 0;
            for (int spot = 0; spot < 30; spot++)
            {
                int x0 = rng.Next(2000, 1022000), z0 = rng.Next(2000, 1022000);
                for (int i = 0; i < 16; i++, n++)
                    if (gen.GroundWithoutLakes(x0 + i % 4 * 48, z0 + i / 4 * 48).Flooded) w++;
            }
            Interlocked.Add(ref all, n);
            Interlocked.Add(ref wet, w);
        });
        double share = wet / (double)all; // die Seen im Land kommen noch dazu, gut ein Hundertstel
        Assert.True(share is > 0.34 and < 0.45, $"rund 40 % Wasser ({share:P1})");
    }

    [Test]
    public static void SpawnLiesInGoodLand()
    {
        double longest = 0, total = 0, yardstick = 0;
        const int seeds = 36, range = TerrainGenerator.StartRange;
        for (int k = 0; k < seeds; k++)
        {
            long seed = (long)Hashing.Mix((ulong)k * 7919 + 3);
            var gen = new TerrainGenerator(seed);
            var watch = Stopwatch.StartNew();
            var spawn = gen.FindSpawn(C, C);
            double ms = watch.Elapsed.TotalMilliseconds;
            longest = System.Math.Max(longest, ms);
            total += ms;
            yardstick += Yardstick();
            var g = gen.GroundAt(spawn.X, spawn.Z);
            Assert.True(!g.Flooded && spawn.Y == g.Height + 1 && !gen.HasTree(spawn.X, spawn.Z, g.Height), $"Startpunkt steht frei an Land ({seed})");
            Assert.True(g.Height <= Sea + TerrainGenerator.StartHeight, $"kein Gipfel ({seed}, {g.Height - Sea} über dem Meer)");
            int trees = 0, area = 0;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var open = new Stack<(int X, int Z)>([(0, 0)]);
            bool Inside(int x, int z) => x * x + z * z <= range * range;
            for (int z = -range; z <= range; z++)
            for (int x = -range; x <= range; x++)
            {
                if (!Inside(x, z)) continue;
                area++;
                if (gen.HasTree(spawn.X + x, spawn.Z + z, gen.SurfaceHeight(spawn.X + x, spawn.Z + z))) trees++;
            }
            while (open.TryPop(out var p))
            {
                int h = gen.SurfaceHeight(spawn.X + p.X, spawn.Z + p.Z);
                foreach (var q in new[] { (X: p.X + 1, Z: p.Z), (X: p.X - 1, Z: p.Z), (X: p.X, Z: p.Z + 1), (X: p.X, Z: p.Z - 1) })
                {
                    if (!Inside(q.X, q.Z) || seen.Contains(q)) continue;
                    var to = gen.GroundAt(spawn.X + q.X, spawn.Z + q.Z);
                    if (!to.Flooded && System.Math.Abs(to.Height - h) <= 1 && seen.Add(q)) open.Push(q);
                }
            }
            Assert.True(trees >= TerrainGenerator.StartTrees, $"Bäume in der Nähe ({seed}: {trees})");
            Assert.True(seen.Count >= area * 0.6, $"überwiegend begehbares Land ({seed}: {seen.Count / (double)area:P0})");
        }
        string took = $"{total / seeds:0} ms im Mittel, längste {longest:0} ms, {total / yardstick:0.0} Maß";
        Console.WriteLine("    Suche: " + took);
        double unit = yardstick / seeds; // gemessen: 17 bis 18 im Mittel, längste 55; auf einem freien Rechner ist ein Maß etwa 13 ms
        Assert.True(total / yardstick < 28 && longest / unit < 130, $"die Suche dauert nicht spürbar ({took})");

        // ohne einen einzigen Baum (ewiges Eis) hört die Suche nach einigen Stellen auf und nimmt die beste
        var ice = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -40 };
        var cold = Stopwatch.StartNew();
        var land = ice.FindSpawn(C, C);
        Assert.True(!ice.GroundAt(land.X, land.Z).Flooded && cold.Elapsed.TotalMilliseconds / unit < 230, $"auch ohne Bäume bald ein Startpunkt an Land ({cold.ElapsedMilliseconds} ms)");
    }

    /// <summary>
    /// Wie lange eine feste Rechnung in diesem Augenblick dauert (Millisekunden). Eine Suche daran zu messen statt an der Uhr hält auch dann, wenn
    /// nebenher andere Tests laufen: Beides wird gleich langsamer.
    /// </summary>
    private static double Yardstick()
    {
        var watch = Stopwatch.StartNew();
        ulong x = 1;
        for (int i = 0; i < 4_000_000; i++) x = Hashing.Mix(x + (ulong)i);
        return x == 0 ? 1 : watch.Elapsed.TotalMilliseconds;
    }

    /// <summary>Zu welcher Provinz ein Block sicher gehört (Marmor gibt es in zweien, Erz und Hohlräume zählen nicht).</summary>
    private static Province? ProvinceOf(ushort id) => id switch
    {
        BlockIds.Granite or Rocks.Gneiss => Province.Granite,
        BlockIds.Basalt or Rocks.Andesite => Province.Basalt,
        BlockIds.Sandstone or BlockIds.Slate or BlockIds.Limestone or Rocks.Chalk or Rocks.Claystone or Rocks.Conglomerate => Province.Sediment,
        _ => null,
    };

    [Test]
    public static void RockBordersSlantAndInterlock()
    {
        // Je Säule von oben nach unten: wechselt das Gestein der Provinz? Bei senkrechten Grenzen (wie früher) nie.
        int columns = 0, once = 0, often = 0, thin = 0;
        foreach (long seed in Seeds.Take(3))
        {
            var gen = new TerrainGenerator(seed);
            Parallel.For(0, 48 * 48, i =>
            {
                int x = -4000 + i % 48 * 170, z = -4000 + i / 48 * 170, h = gen.SurfaceHeight(C + x, C + z), changes = 0, run = 0;
                if (h < Sea) return;
                Interlocked.Increment(ref columns);
                Province? last = null;
                bool band = false;
                for (int y = h - 5; y > h - 45; y--)
                {
                    if (ProvinceOf(gen.RockAt(C + x, y, C + z, h)) is not { } p) { run = 0; last = null; continue; }
                    if (last is { } l && l != p)
                    {
                        changes++;
                        if (run is > 0 and < 12) band = true;
                        run = 0;
                    }
                    last = p;
                    run++;
                }
                if (changes > 0) Interlocked.Increment(ref once);
                if (changes > 1) Interlocked.Increment(ref often);
                if (band && changes > 1) Interlocked.Increment(ref thin);
            });
        }
        Console.WriteLine($"    {columns} Säulen: Gesteinswechsel {once / (double)columns:P1}, mehrfach {often / (double)columns:P1}, davon dünne Körper {thin / (double)columns:P1}");
        Assert.True(once > columns * 0.04, $"Grenzen liegen schräg, Säulen schneiden sie ({once} von {columns})");
        Assert.True(often > columns * 0.01, $"Grenzen verzahnen sich, Gänge durchziehen das Gestein ({often} von {columns})");
        // einmal wechselt oft: unter Schichten und Lava folgt das Grundgebirge. Mehrfach nur an Grenzen, Gängen und Linsen
        Assert.True(once < columns * 0.6 && often < columns * 0.25, $"die meisten Säulen folgen der Ordnung ({once} und {often} von {columns})");
    }

    [Test]
    public static void WallsShowTiltedLayers()
    {
        // Tafelberge und Schluchten: an einer 25 Blöcke hohen Wand sieht man mehrere Bänke, und sie liegen nicht waagrecht
        double layers = 0, slant = 0, bedded = 0;
        int columns = 0;
        foreach (var kind in new[] { LandformKind.Mesa, LandformKind.Canyon })
        foreach (long seed in Seeds.Take(3))
        {
            var gen = new TerrainGenerator(seed);
            var (px, pz) = Places(gen, kind).First();
            for (int i = 0; i < 160; i += 8)
            {
                int x = px - 80 + i, top = Sea + 45;
                var here = Enumerable.Range(0, 25).Select(d => gen.RockAt(x, top - d, pz, top)).ToArray();
                var next = Enumerable.Range(0, 25).Select(d => gen.RockAt(x + 40, top - d, pz, top)).ToArray();
                bedded += here.Count(id => ProvinceOf(id) == Province.Sediment) / 25.0;
                layers += 1 + Enumerable.Range(1, 24).Count(d => here[d] != here[d - 1]);
                slant += Enumerable.Range(0, 25).Count(d => here[d] != next[d]) / 25.0;
                columns++;
            }
        }
        layers /= columns;
        slant /= columns;
        bedded /= columns;
        Console.WriteLine($"    {layers:0.0} Bänke auf 25 Blöcke, 40 Blöcke weiter liegt auf {slant:P0} der Höhe anderes Gestein, Schichtgestein {bedded:P0}");
        Assert.True(bedded > 0.85, $"Tafelberge und Schluchten sind aus Schichtgestein ({bedded:P0})");
        Assert.True(layers > 2.5, $"mehrere Bänke in einer Wand ({layers:0.0})");
        Assert.True(slant > 0.25, $"Bänke fallen ein und laufen aus ({slant:P0})");
    }

    [Test]
    public static void ProvincesAreAsFrequentAsPlanned()
    {
        // Mittelwerte (8 Startzahlen, je 784 Gebiete): Anteile der Provinzen gleich unter dem Boden seit den Großräumen
        (Province Kind, double Share)[] provinces = [(Province.Basalt, 10.3), (Province.Granite, 23.7), (Province.Sediment, 57.3), (Province.Fold, 8.7)];
        long[] seeds = [.. Seeds, 2024, 31337];
        var share = new int[Enum.GetValues<Province>().Length];
        int regions = 0, center = C / TerrainGenerator.RegionSize;
        foreach (long seed in seeds)
        {
            var gen = new TerrainGenerator(seed);
            var there = new Province[28 * 28];
            Parallel.For(-14, 14, rz =>
            {
                for (int rx = -14; rx < 14; rx++)
                {
                    int x = (center + rx) * TerrainGenerator.RegionSize + TerrainGenerator.RegionSize / 2, z = (center + rz) * TerrainGenerator.RegionSize + TerrainGenerator.RegionSize / 2;
                    there[(rz + 14) * 28 + rx + 14] = gen.ProvinceAt(x, z, gen.SurfaceHeight(x, z));
                }
            });
            foreach (var province in there) share[(int)province]++;
            regions += there.Length;
        }
        foreach (var (kind, want) in provinces)
        {
            double got = share[(int)kind] * 100.0 / regions;
            Console.WriteLine($"    {kind}: {got:0.0} % der Gebiete (soll {want})");
            Assert.True(System.Math.Abs(got / want - 1) < 0.1, $"{kind} so häufig wie geplant ({got:0.0} statt {want} %)");
        }
    }

    [Test]
    public static void OreIsSpreadAsPlanned()
    {
        // Bauplan „Untergrund, Erze und Flüsse“ (24.12.2026): Erzblöcke je km² Land und Meer, gemittelt über acht Startzahlen (je 9 km²). Die
        // früheren Mengen (Kohle 56.000, Eisen 33.000, Kupfer 17.000) lagen gleichmäßig verstreut; jetzt stecken sie in Nestern und Feldern.
        (DepositKind Kind, double Volume)[] ores =
            [(DepositKind.Copper, 4100), (DepositKind.Tin, 800), (DepositKind.Iron, 7500), (DepositKind.Coal, 4500), (DepositKind.Zinc, 950), (DepositKind.Bismuth, 600), (DepositKind.Phosphorite, 8000)];
        long[] seeds = [.. Seeds, 2024, 31337];
        var volume = new double[Enum.GetValues<DepositKind>().Length];
        object gate = new();
        Parallel.ForEach(seeds, seed =>
        {
            var gen = new TerrainGenerator(seed);
            var found = gen.DepositsIn(C - 1500, C - 1500, C + 1499, C + 1499).Where(d => Math.Abs(d.X - C) < 1500 && Math.Abs(d.Z - C) < 1500).ToList();
            lock (gate)
                foreach (var d in found)
                    volume[(int)d.Kind] += d.Volume;
        });
        foreach (var (kind, want) in ores)
        {
            double got = volume[(int)kind] / (9.0 * seeds.Length);
            Console.WriteLine($"    {kind}: {got:0} Blöcke je km² (geplant {want})");
            Assert.True(System.Math.Abs(got / want - 1) < 0.25, $"{kind} so ergiebig wie geplant ({got:0} statt {want})");
        }
    }

    [Test]
    public static void ChunksMatchInAnyOrder()
    {
        // Zwei Erzeuger, entgegengesetzte Reihenfolge: gleiche Blöcke. Und jeder Block tief im Fels ist der, den RockAt für die Stelle nennt:
        // so passen auch Gänge und Linsen an den Chunk-Grenzen zusammen.
        var one = new TerrainGenerator(4711);
        var two = new TerrainGenerator(4711);
        var chunks = new List<ChunkPos>();
        foreach (var kind in Enum.GetValues<LandformKind>().Skip(1))
        {
            var (px, pz) = Places(one, kind).First();
            for (int i = 0; i < 4; i++)
            for (int cy = 2; cy < 6; cy++) chunks.Add(new ChunkPos((px >> 5) + (i & 1), cy, (pz >> 5) + (i >> 1)));
        }
        var first = chunks.ToDictionary(c => c, one.Generate);
        long rock = 0, same = 0;
        foreach (var pos in Enumerable.Reverse(chunks))
        {
            Chunk a = first[pos], b = two.Generate(pos);
            for (int lz = 0; lz < 32; lz++)
            for (int lx = 0; lx < 32; lx++)
            {
                int x = pos.X * 32 + lx, z = pos.Z * 32 + lz, h = one.SurfaceHeight(x, z);
                for (int ly = 0; ly < 32; ly++)
                {
                    ushort id = a.Get(lx, ly, lz);
                    if (id != b.Get(lx, ly, lz)) throw new Exception($"Reihenfolge ändert den Block bei {x}, {pos.Y * 32 + ly}, {z}");
                    if (pos.Y * 32 + ly > h - 8 || (lx * 7 + ly * 3 + lz) % 5 != 0 || ProvinceOf(id) is null) continue;
                    rock++;
                    int y = pos.Y * 32 + ly;
                    if (one.RockWithVents(x, y, z, one.RockAt(x, y, z, h)) == id) same++;
                }
            }
        }
        Console.WriteLine($"    {chunks.Count} Chunks, {rock} Gesteinsblöcke verglichen, {rock - same} anders");
        Assert.True(rock > 20000 && same >= rock * 0.999, $"RockAt nennt das erzeugte Gestein ({same} von {rock})"); // Rest: Bauwerke im Boden
    }
}
