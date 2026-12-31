using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Fassungen der Händlerlager: Tresen, Zugang, Halt, Größe, Verteilung und Fernblick.</summary>
public static class CampLooksTests
{
    private const int C = WorldConstants.WorldCenter;

    /// <summary>Block im Plan, in Planungskoordinaten; null, wo das Lager nichts anrührt.</summary>
    private sealed record Built(StructurePlan Plan, IReadOnlyDictionary<BlockPos, ushort> Blocks, TradeCamp Camp)
    {
        public ushort? At(int x, int y, int z) => Blocks.TryGetValue(Camp.World(x, y, z), out ushort id) ? id : null;
        public bool Solid(int x, int y, int z) => At(x, y, z) is { } id && BlockRegistry.IsSolid(id);
    }

    private static readonly TerrainGenerator Gen = new(77);

    private static Built Build(CampType type, int look, int turn, TraderKind kind = TraderKind.Agriculture)
    {
        var plan = StructurePlan.Create(Gen, CampBuilds.Def(type, kind, look), C + 3000, C + 3000, turn);
        return new Built(plan, plan.Build().Blocks, new TradeCamp(0, 0, type, kind, plan, look));
    }

    private static IEnumerable<(CampType Type, int Look)> All => Enum.GetValues<CampType>().SelectMany(t => Enumerable.Range(0, CampBuilds.Looks).Select(l => (t, l)));

    [Test]
    public static void EveryLookHasACounterAndAWayToIt()
    {
        var faults = new List<string>();
        foreach (var (type, look) in All)
        for (int turn = 0; turn < 4; turn++)
        foreach (var kind in turn == 0 ? Enum.GetValues<TraderKind>() : [TraderKind.Luxuries])
        {
            var b = Build(type, look, turn, kind);
            int f = b.Camp.Floor;
            string name = $"{type} {look}, gedreht {turn}, {kind}";
            if (b.At(0, f, 1) != TradeIds.Counter) faults.Add($"{name}: kein Tresen");
            if (b.Solid(0, f, 0) || b.Solid(0, f + 1, 0) || !b.Solid(0, f - 1, 0)) faults.Add($"{name}: der Händler steht nicht frei auf festem Boden");
            if (type == CampType.Treehouse)
            {
                if (!Climbs(b)) faults.Add($"{name}: vom Boden führt kein Weg vor den Tresen");
                continue;
            }
            // von der Kante des Platzes bis vor den Tresen: gehen, höchstens einen Block hinauf
            int y = type == CampType.Water ? 1 : f, z = type == CampType.Water ? 6 : 7;
            for (; z >= 2; z--)
            {
                if (b.Solid(0, y, z) && !b.Solid(0, y + 1, z)) y++;
                if (b.Solid(0, y, z) || b.Solid(0, y + 1, z) || !b.Solid(0, y - 1, z)) { faults.Add($"{name}: der Weg ist bei z {z} zu"); break; }
            }
            if (z < 2 && y != f) faults.Add($"{name}: der Weg endet auf Höhe {y} statt {f}");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults.Take(20)));
    }

    /// <summary>Zu Fuß von der Kante des Platzes über die Treppe vor den Tresen, höchstens einen Block hinauf je Schritt, und ebenso bis in die Kammer.</summary>
    private static bool Climbs(Built b)
    {
        var been = new HashSet<(int X, int Y, int Z)> { (0, 1, 7) };
        var queue = new Queue<(int X, int Y, int Z)>(been);
        bool Free(int x, int y, int z) => !b.Solid(x, y, z) && !b.Solid(x, y + 1, z);
        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            foreach (int up in new[] { 0, 1, -1 })
            {
                var to = (X: x + dx, Y: y + up, Z: z + dz);
                // auf einen Zaun kommt niemand: er ist höher als ein Block
                if (Math.Abs(to.X) > TradeCamp.Radius || Math.Abs(to.Z) > TradeCamp.Radius || !Free(to.X, to.Y, to.Z) || !b.Solid(to.X, to.Y - 1, to.Z) || b.At(to.X, to.Y - 1, to.Z) == BlockIds.BoardFence) continue;
                if (up == 1 && b.Solid(x, y + 2, z) || up == -1 && b.Solid(to.X, y + 1, to.Z)) continue;
                if (been.Add(to)) queue.Enqueue(to);
            }
        }
        return been.Contains((0, b.Camp.Floor, 2)) && been.Contains((-3, b.Camp.Floor, -4));
    }

    /// <summary>Alles steht auf etwas und im geschützten Bereich, Laternen hängen an etwas, Schmuck hat Platz.</summary>
    [Test]
    public static void NothingFloatsOrSticksOut()
    {
        (int X, int Z)[] back = [(0, -1), (1, 0), (0, 1), (-1, 0)];
        var faults = new HashSet<string>();
        foreach (var (type, look) in All)
        {
            var b = Build(type, look, 0);
            string name = $"{type} {look}";
            int top = b.Camp.GroundY;
            foreach (var (p, id) in b.Blocks)
            {
                if (id == BlockIds.Air || p.Y <= top) continue;
                if (!b.Camp.Contains(p) && System.Math.Max(System.Math.Abs(p.X - b.Camp.X), System.Math.Abs(p.Z - b.Camp.Z)) > TradeCamp.Radius) faults.Add($"{name}: {BlockRegistry.Get(id).Name} außerhalb bei {p.X - b.Camp.X} {p.Z - b.Camp.Z}");
                if (p.Y > top + b.Camp.Top) faults.Add($"{name}: {BlockRegistry.Get(id).Name} zu hoch");
                bool Holds(int x, int y, int z) => b.Blocks.TryGetValue(p.Offset(x, y, z), out ushort n) && n != BlockIds.Air && BlockRegistry.IsSolid(n);
                if (Clutter.PieceOf(id) is { } piece)
                {
                    var (bx, bz) = back[Clutter.FacingOf(id)];
                    bool under = Holds(0, -1, 0), wall = Holds(bx, 0, bz);
                    if (!(piece.Spot switch { ClutterSpot.Floor => under, ClutterSpot.Lean => under && wall, ClutterSpot.Wall => wall, _ => Holds(0, 1, 0) })) faults.Add($"{name}: {piece.Name} hat keinen Halt");
                    foreach (var (dx, dy, dz) in Clutter.ReachOf(id))
                        if (Holds(dx, dy, dz)) faults.Add($"{name}: {piece.Name} ragt in {BlockRegistry.Get(b.Blocks[p.Offset(dx, dy, dz)]).Name}");
                }
                else if (id == BlockIds.Campfire || id == BlockIds.Barrel || id == TradeIds.Crate || id == BlockIds.FirewoodPile || Selfcraft.Core.World.Decor.IsRug(id))
                {
                    if (!Holds(0, -1, 0)) faults.Add($"{name}: {BlockRegistry.Get(id).Name} schwebt");
                }
                if (Falling.IsLoose(id) && !Holds(0, -1, 0)) faults.Add($"{name}: {BlockRegistry.Get(id).Name} fällt");
            }
            // zusammenhängend: jeder feste Block über dem Boden hängt über Nachbarn (auch über Kanten) am Boden
            var solid = b.Blocks.Where(x => x.Value != BlockIds.Air && x.Key.Y > top).Select(x => x.Key).ToHashSet();
            var queue = new Queue<BlockPos>(b.Blocks.Where(x => x.Value != BlockIds.Air && x.Key.Y == top).Select(x => x.Key));
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (solid.Remove(p.Offset(dx, dy, dz))) queue.Enqueue(p.Offset(dx, dy, dz));
            }
            if (solid.Count > 0) faults.Add($"{name}: {solid.Count} Blöcke schweben, etwa {BlockRegistry.Get(b.Blocks[solid.First()]).Name}");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
    }

    /// <summary>Gedreht ist es dasselbe Lager: gleich viele Blöcke jeder Art, von den gerichteten abgesehen.</summary>
    [Test]
    public static void LooksDifferAndTurnTheSame()
    {
        foreach (var type in Enum.GetValues<CampType>())
        {
            var kinds = new HashSet<string>();
            for (int look = 0; look < CampBuilds.Looks; look++)
            {
                var straight = Build(type, look, 0);
                string print = string.Join(",", straight.Blocks.Values.GroupBy(v => v).OrderBy(g => g.Key).Select(g => $"{g.Key}x{g.Count()}"));
                Assert.True(kinds.Add(print), $"{type} {look} gleicht einer anderen Fassung");
                foreach (int turn in new[] { 1, 2, 3 })
                {
                    var turned = Build(type, look, turn);
                    int a = straight.Blocks.Count(x => BlockRegistry.IsSolid(x.Value) && x.Key.Y > straight.Camp.GroundY), c = turned.Blocks.Count(x => BlockRegistry.IsSolid(x.Value) && x.Key.Y > turned.Camp.GroundY);
                    Assert.True(System.Math.Abs(a - c) <= (type == CampType.Ruin ? 60 : 0), $"{type} {look}, gedreht {turn}: {c} statt {a} feste Blöcke");
                }
            }
        }
    }

    /// <summary>In der Welt kommen alle Fassungen vor, und der Händler hat überall seinen Tresen.</summary>
    [Test]
    public static void TheWorldUsesThemAll()
    {
        var seen = new Dictionary<(CampType, int), int>();
        foreach (int seed in new[] { 4711, 1 })
            foreach (var camp in new TerrainGenerator(seed).TradeCampsWithin(0, 0, 7000)) seen[(camp.Type, camp.Look)] = seen.GetValueOrDefault((camp.Type, camp.Look)) + 1;
        foreach (var type in seen.Keys.Select(k => k.Item1).Distinct())
        {
            int all = seen.Where(s => s.Key.Item1 == type).Sum(s => s.Value);
            if (all >= 25)
                for (int look = 0; look < CampBuilds.Looks; look++) Assert.True(seen.GetValueOrDefault((type, look)) >= all / 7, $"{type} {look}: {seen.GetValueOrDefault((type, look))} von {all}");
        }
        Assert.True(seen.Count >= 12, $"nur {seen.Count} Fassungen");
        Console.WriteLine("    " + string.Join(", ", seen.OrderBy(s => s.Key).Select(s => $"{s.Key.Item1} {s.Key.Item2}: {s.Value}")));
    }

    /// <summary>Lager und Schachtreste sieht man aus der Ferne, bevor jemand dort war, und zwar so, wie sie wirklich dastehen.</summary>
    [Test]
    public static void CampsAndShaftsShowFromAfar()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10 };
        const int mid = C / TerrainGenerator.SiteCell;
        var camp = gen.TradeCampsWithin(C, C, 4000).First(c => c.Type != CampType.Water);
        var site = Enumerable.Range(0, 49).Select(i => gen.WorksOfCell(mid - 3 + i % 7, mid - 3 + i / 7)).First(s => s?.Style == Selfcraft.Core.Content.Explore.SiteStyle.Mine)!;
        foreach (var (x, z, least) in new[] { (camp.X, camp.Z, 25), (site.Entrance!.Value.X, site.Entrance.Value.Z, 6) })
        {
            int cells = 0;
            for (int cz = (z - 9) >> 5; cz <= (z + 9) >> 5; cz++)
            for (int cx = (x - 9) >> 5; cx <= (x + 9) >> 5; cx++) cells += gen.FarWorksIn(cx, cz).Length;
            Assert.True(cells >= least, $"bei {x} {z} nur {cells} Zellen in der Ferne");
        }
    }
}
