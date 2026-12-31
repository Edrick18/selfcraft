using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bergwerke, Katakomben und Keller (Paket Explore): Räume, Wege, Wasser, Beute und dass nichts aus dem Boden ragt.</summary>
public static class OldWorkingsTests
{
    private const int Mid = WorldConstants.WorldCenter / TerrainGenerator.SiteCell;

    private static TerrainGenerator Generator(long seed) => new(seed) { MeanTemperature = (_, _) => 10 };

    private static List<ExploreSite> Around(TerrainGenerator gen, int rings)
    {
        var all = new List<ExploreSite>();
        for (int j = -rings; j <= rings; j++)
        for (int i = -rings; i <= rings; i++)
            if (gen.WorksOfCell(Mid + i, Mid + j) is { } site) all.Add(site);
        return all;
    }

    private static readonly Lazy<(TerrainGenerator Gen, List<ExploreSite> Sites)> Shared = new(() =>
    {
        var gen = Generator(4711);
        return (gen, Around(gen, 4));
    });

    private static string Of(ExploreSite s) => $"{s.Style} bei {s.X} {s.Z}";

    // ---------------- begehbar ----------------

    /// <summary>Fester Körper, durch den man nicht geht: nicht Leitern, flache Schienen, Netze, morsche Platten, Krüge.</summary>
    private static bool Blocks(ExploreSite site, int x, int y, int z)
    {
        ushort b = site.At(x, y, z);
        if (b >= ExploreSite.Rock) return true;
        return BlockRegistry.IsSolid(b) && !Wrecks.Is(b, WreckKind.Rail) && !Ladders.Is(b);
    }

    /// <summary>Alle Stellen (Füße), die man vom Eingang oben erreicht: zu Fuß, über Treppen, mit einem Sprung, an Leitern und schwimmend.</summary>
    private static HashSet<BlockPos> Reached(ExploreSite site)
    {
        var start = site.Entrance!.Value;
        var seen = new HashSet<BlockPos> { start };
        var queue = new Queue<BlockPos>([start]);
        bool Fits(BlockPos p) => !Blocks(site, p.X, p.Y, p.Z) || Shapes.IsStair(site.At(p.X, p.Y, p.Z)) && !Shapes.UpsideDown(site.At(p.X, p.Y, p.Z));
        bool Head(BlockPos p) => !Blocks(site, p.X, p.Y + 1, p.Z) && (!Shapes.IsStair(site.At(p.X, p.Y, p.Z)) || !Blocks(site, p.X, p.Y + 2, p.Z));
        void Go(BlockPos p)
        {
            if (site.At(p.X, p.Y, p.Z) == ExploreSite.Keep && p != start || !Fits(p) || !Head(p) || !seen.Add(p)) return;
            queue.Enqueue(p);
        }
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            ushort here = site.At(p.X, p.Y, p.Z);
            bool ladder = Ladders.Is(here), swims = here == BlockIds.Water;
            var below = p.Offset(0, -1, 0);
            bool stands = Blocks(site, below.X, below.Y, below.Z) || Shapes.IsStair(here);
            if (ladder || swims || !stands) Go(below); // hinabklettern, tauchen, fallen
            if (ladder || swims) Go(p.Offset(0, 1, 0));
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                Go(p.Offset(dx, 0, dz));
                if (stands || ladder || swims)
                    if (!Blocks(site, p.X, p.Y + 2, p.Z)) Go(p.Offset(dx, 1, dz));
            }
        }
        return seen;
    }

    [Test]
    public static void EveryStyleComesUpAndHasItsRooms()
    {
        var (_, sites) = Shared.Value;
        foreach (var style in new[] { SiteStyle.Mine, SiteStyle.Catacombs, SiteStyle.Cellar })
        {
            var mine = sites.Where(s => s.Style == style).ToList();
            Assert.True(mine.Count >= 5, $"{style}: nur {mine.Count} in {81} Zellen");
            Console.WriteLine($"    {style}: {mine.Count}, Räume {mine.Average(s => s.Rooms.Count):0.0}, Tiefe {mine.Average(s => s.Entrance!.Value.Y - s.Rooms.Min(r => r.Floor)):0}");
        }
        foreach (var site in sites)
        {
            var kinds = site.Rooms.Select(r => r.Kind).ToHashSet();
            SiteRoomKind[] must = site.Style switch
            {
                SiteStyle.Mine => [SiteRoomKind.Entrance, SiteRoomKind.Station, SiteRoomKind.OreStore, SiteRoomKind.Stope, SiteRoomKind.MinersRoom, SiteRoomKind.Forge, SiteRoomKind.Sump],
                SiteStyle.Catacombs => [SiteRoomKind.Entrance, SiteRoomKind.Tomb, SiteRoomKind.Chapel, SiteRoomKind.Ossuary, SiteRoomKind.Pillars],
                _ => [SiteRoomKind.Entrance, SiteRoomKind.Vault, SiteRoomKind.Flooded, SiteRoomKind.WineCellar, SiteRoomKind.Warehouse, SiteRoomKind.Pantry, SiteRoomKind.Kitchen, SiteRoomKind.Library],
            };
            Assert.True(must.All(kinds.Contains), $"{Of(site)}: es fehlt {string.Join(", ", must.Where(k => !kinds.Contains(k)))}");
            Assert.True(site.Rooms.Count >= 9 && site.Rooms.Select(r => r.Floor).Distinct().Count() == 3, $"{Of(site)}: {site.Rooms.Count} Räume auf {site.Rooms.Select(r => r.Floor).Distinct().Count()} Ebenen");
            Assert.True(site.Entrance is not null, $"{Of(site)}: kein Eingang");
        }
        var seen = sites.SelectMany(s => s.Rooms).Select(r => r.Kind).Distinct().Count(k => k > SiteRoomKind.Niche);
        Assert.Equal(16, seen, "neue Raumarten");
    }

    /// <summary>Vom Eingang oben kommt man zu Fuß in jeden Raum, und jede Truhe und jeder Krug ist in Reichweite einer Stelle, an der man steht.</summary>
    [Test]
    public static void EveryRoomAndEveryFindIsReached()
    {
        var (_, sites) = Shared.Value;
        var faults = new List<string>();
        foreach (var site in sites)
        {
            var reached = Reached(site);
            foreach (var r in site.Rooms)
                if (!reached.Contains(new BlockPos((r.X0 + r.X1) / 2, r.Floor, (r.Z0 + r.Z1) / 2)) && !reached.Any(p => p.Y == r.Floor && p.X > r.X0 && p.X < r.X1 && p.Z > r.Z0 && p.Z < r.Z1)) faults.Add($"{Of(site)}: {r.Kind} nicht erreichbar");
            int chests = 0, rich = 0, jars = 0;
            for (int i = 0; i < site.Blocks.Length; i++)
            {
                ushort b = site.Blocks[i];
                if (b >= ExploreSite.Rock || !RuinChests.Is(b) && !ExploreIds.IsJar(b)) continue;
                var p = new BlockPos(site.X0 + i % site.SizeX, site.Y0 + i / site.SizeX / site.SizeZ, site.Z0 + i / site.SizeX % site.SizeZ);
                if (RuinChests.Is(b)) { chests++; if (RuinChests.RichOf(b)) rich++; }
                else jars++;
                if (!reached.Any(q => System.Math.Abs(q.X - p.X) + System.Math.Abs(q.Z - p.Z) <= 3 && System.Math.Abs(q.Y - p.Y) <= 3)) faults.Add($"{Of(site)}: Fund bei {p} zu weit weg");
            }
            // Wasser steht nie neben einem Stück, das den Block nicht füllt: Darum bliebe sonst ein Loch im Wasser
            for (int i = 0; i < site.Blocks.Length; i++)
            {
                if (site.Blocks[i] != BlockIds.Water || i + site.SizeX * site.SizeZ >= site.Blocks.Length || site.Blocks[i + site.SizeX * site.SizeZ] == BlockIds.Water) continue;
                foreach (int near in new[] { i - 1, i + 1, i - site.SizeX, i + site.SizeX })
                    if (Clutter.Is(site.Blocks[near]) || ExploreIds.IsJar(site.Blocks[near])) faults.Add($"{Of(site)}: {BlockRegistry.Get(site.Blocks[near]).Name} steht im Wasser");
            }
            if (rich != 1 || chests < 2 || chests > 7 || jars < 6 || jars > 26) faults.Add($"{Of(site)}: {chests} Truhen ({rich} gute), {jars} Krüge");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults.Take(20)));
    }

    /// <summary>Kein Block des Kastens kommt dem Boden darüber nahe; nur der Schacht führt hinauf. Zu Bauwerken, Lagern, gemauerten Anlagen und Gewölben bleibt Abstand.</summary>
    [Test]
    public static void NothingSticksOutOfTheGround()
    {
        var (gen, sites) = Shared.Value;
        foreach (var site in sites)
        {
            int[] roof = new int[site.SizeX * site.SizeZ];
            for (int i = 0; i < site.Blocks.Length; i++)
                if (site.Blocks[i] != ExploreSite.Keep) roof[i % (site.SizeX * site.SizeZ)] = site.Y0 + i / (site.SizeX * site.SizeZ);
            for (int z = 0; z < site.SizeZ; z++)
            for (int x = 0; x < site.SizeX; x++)
                Assert.True(roof[z * site.SizeX + x] == 0 || roof[z * site.SizeX + x] <= gen.SurfaceHeight(site.X0 + x, site.Z0 + z) - 3, $"{Of(site)}: Dach {roof[z * site.SizeX + x]} unter Boden {gen.SurfaceHeight(site.X0 + x, site.Z0 + z)}");
            int top = site.Y0 + site.SizeY - 1;
            foreach (var plan in gen.BuildingsIn(site.X0, site.Z0, site.X0 + site.SizeX - 1, site.Z0 + site.SizeZ - 1)) Assert.True(plan.MinY > top, $"{Of(site)}: reicht in ein Bauwerk");
            var way = site.Entrance!.Value;
            Assert.True(gen.BuildingsIn(way.X - 3, way.Z - 3, way.X + 3, way.Z + 3).Count == 0 && gen.TradeCampNear(way.X, way.Z, 3) is null, $"{Of(site)}: Schacht neben Bauwerk oder Lager");
            var other = gen.SiteOfCell(site.X / TerrainGenerator.SiteCell, site.Z / TerrainGenerator.SiteCell);
            Assert.True(other is null || site.X0 >= other.X0 + other.SizeX || site.X0 + site.SizeX <= other.X0 || site.Z0 >= other.Z0 + other.SizeZ || site.Z0 + site.SizeZ <= other.Z0, $"{Of(site)}: stößt an die gemauerte Anlage");
            // die Reste oben stehen auf dem Boden, und nichts davon ist hoch
            foreach (var (p, block) in site.Shaft)
            {
                if (block == BlockIds.Air) continue;
                int ground = gen.SurfaceHeight(p.X, p.Z);
                Assert.True(p.Y <= ground + 9, $"{Of(site)}: {BlockRegistry.Get(block).Name} {p.Y - ground} über dem Boden");
            }
        }
    }

    /// <summary>So findet man sie: Die meisten Bergwerke haben ihr Fördergerüst, die meisten Katakomben Gräber, die meisten Keller Grundmauern.</summary>
    [Test]
    public static void MostHaveSomethingToSeeAbove()
    {
        var (_, sites) = Shared.Value;
        foreach (var style in sites.GroupBy(s => s.Style))
        {
            int all = style.Count(), seen = style.Count(s => s.Shaft.Where(b => b.Pos.Y >= s.Entrance!.Value.Y).Select(b => b.Block).ToList() is var up && s.Style switch
            {
                SiteStyle.Mine => up.Any(b => Clutter.PieceOf(b)?.Key == "pulley"),
                SiteStyle.Catacombs => up.Count(b => Clutter.PieceOf(b)?.Key.StartsWith("grave_") == true) >= 3,
                _ => up.Count(b => b == BlockIds.BrickWall) >= 12,
            });
            Console.WriteLine($"    {style.Key}: {seen} von {all} von oben zu erkennen");
            Assert.True(seen * 10 >= all * 7, $"{style.Key}: nur {seen} von {all}");
        }
    }

    /// <summary>In den fertigen Chunks steht genau der Plan: derselbe aus zwei Erzeugern, der Fels eines Bergwerks ohne Löcher, Wasser bleibt in seinen Becken.</summary>
    [Test]
    public static void TheWorldHoldsThePlanAndTheRockIsTight()
    {
        var (gen, sites) = Shared.Value;
        var again = Generator(4711);
        foreach (var style in new[] { SiteStyle.Mine, SiteStyle.Catacombs, SiteStyle.Cellar })
        {
            var site = sites.First(s => s.Style == style);
            var twin = again.WorksOfCell(site.X / TerrainGenerator.SiteCell, site.Z / TerrainGenerator.SiteCell)!;
            Assert.True(twin.Blocks.AsSpan().SequenceEqual(site.Blocks) && twin.Shaft.SequenceEqual(site.Shaft) && twin.Entrance == site.Entrance, $"{Of(site)}: zweimal gerechnet, zweimal dasselbe");
            var chunks = new Dictionary<ChunkPos, Chunk>();
            ushort At(int x, int y, int z)
            {
                var pos = new BlockPos(x, y, z).Chunk;
                if (!chunks.TryGetValue(pos, out var chunk)) chunks[pos] = chunk = gen.Generate(pos);
                return chunk.Get(x - pos.Origin.X, y - pos.Origin.Y, z - pos.Origin.Z);
            }
            int filled = 0;
            for (int y = site.Y0; y < site.Y0 + site.SizeY; y++)
            for (int z = site.Z0; z < site.Z0 + site.SizeZ; z++)
            for (int x = site.X0; x < site.X0 + site.SizeX; x++)
            {
                ushort plan = site.At(x, y, z), there = At(x, y, z);
                if (plan == ExploreSite.Keep) continue;
                if (plan == ExploreSite.Rock)
                {
                    Assert.True(BlockRegistry.IsOpaque(there) && !Falling.IsLoose(there), $"{Of(site)}: {BlockRegistry.Get(there).Name} in der Felswand bei {x} {y} {z}");
                    filled++;
                }
                else Assert.Equal(plan, there, $"{Of(site)} bei {x} {y} {z}");
                if (plan != BlockIds.Water) continue;
                foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0) })
                    Assert.True(site.At(x + dx, y + dy, z + dz) is var n && n != ExploreSite.Keep && n != BlockIds.Air, $"{Of(site)}: Wasser läuft aus bei {x} {y} {z}");
            }
            Assert.True(style != SiteStyle.Mine || filled > 1000, $"nur {filled} Felsblöcke");
        }
    }

    /// <summary>Der Zierat hat Halt, große Stücke haben Platz, und kein loses Gestein hängt über einem Hohlraum.</summary>
    [Test]
    public static void ThingsRestOnSomething()
    {
        (int X, int Z)[] back = [(0, -1), (1, 0), (0, 1), (-1, 0)];
        var faults = new HashSet<string>();
        var found = new HashSet<string>();
        var (_, sites) = Shared.Value;
        foreach (var site in sites)
            for (int i = 0; i < site.Blocks.Length; i++)
            {
                ushort b = site.Blocks[i];
                if (b >= ExploreSite.Rock || b == BlockIds.Air) continue;
                var p = new BlockPos(site.X0 + i % site.SizeX, site.Y0 + i / site.SizeX / site.SizeZ, site.Z0 + i / site.SizeX % site.SizeZ);
                bool Full(int x, int y, int z) => site.At(x, y, z) is var n && (n >= ExploreSite.Rock || BlockRegistry.IsOpaque(n) || Shapes.Is(n));
                if (Falling.IsLoose(b) && !Full(p.X, p.Y - 1, p.Z)) faults.Add($"{site.Style}: {BlockRegistry.Get(b).Name} würde fallen");
                if (Clutter.PieceOf(b) is not { } piece || site.At(p.X, p.Y, p.Z) != b) continue;
                found.Add(piece.Key);
                var (bx, bz) = back[Clutter.FacingOf(b)];
                bool under = Full(p.X, p.Y - 1, p.Z), wall = Full(p.X + bx, p.Y, p.Z + bz);
                if (!(piece.Spot switch { ClutterSpot.Floor => under, ClutterSpot.Lean => under && wall, ClutterSpot.Wall => wall, _ => Full(p.X, p.Y + 1, p.Z) })) faults.Add($"{site.Style}: {piece.Name} hat keinen Halt");
                if (!Clutter.IsBrittle(b)) faults.Add($"{piece.Name} ist nicht morsch");
                foreach (var (dx, dy, dz) in Clutter.ReachOf(b))
                    if (site.At(p.X + dx, p.Y + dy, p.Z + dz) is var n && n != BlockIds.Air && n != BlockIds.Water) faults.Add($"{site.Style}: {piece.Name} ragt in {(n >= ExploreSite.Rock ? "Fels" : BlockRegistry.Get(n).Name)}");
            }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        foreach (var (p, b) in sites.SelectMany(s => s.Shaft)) if (Clutter.PieceOf(b) is { } piece) found.Add(piece.Key);
        var missing = Clutter.All.Where(c => c.In == ClutterPlace.Under && !found.Contains(c.Key)).Select(c => c.Key).Except(["handcart", "rowboat"]).ToList();
        Assert.True(missing.Count == 0, $"nirgends zu finden: {string.Join(", ", missing)}");
        Console.WriteLine($"    {found.Count} verschiedene Stücke Zierat in {sites.Count} Anlagen");
    }

    /// <summary>Ein Mensch geht die Wendeltreppe wirklich hinauf, ohne zu springen.</summary>
    [Test]
    public static void OneWalksUpTheWindingStairs()
    {
        var (gen, sites) = Shared.Value;
        foreach (var site in sites.Where(s => s.Style != SiteStyle.Mine).Take(4))
        {
            var world = new ChunkMap();
            var way = site.Entrance!.Value;
            var start = site.Rooms.First(r => r.Kind == SiteRoomKind.Entrance);
            for (int cy = (start.Floor - 2) >> 5; cy <= (way.Y + 6) >> 5; cy++)
            for (int cz = (start.Z0 - 4) >> 5; cz <= (start.Z1 + 4) >> 5; cz++)
            for (int cx = (start.X0 - 4) >> 5; cx <= (start.X1 + 4) >> 5; cx++) world.PutChunk(gen.Generate(new ChunkPos(cx, cy, cz)));
            // die Stufen, von unten nach oben
            var steps = site.Shaft.Where(s => Shapes.IsStair(s.Block) && !Shapes.UpsideDown(s.Block)).OrderBy(s => s.Pos.Y).Select(s => (s.Pos, s.Block)).ToList();
            Assert.Equal(way.Y - start.Floor, steps.Count, "eine Stufe je Block");
            var (dx, dz) = Facings.Dir(Shapes.Facing(steps[0].Block));
            var body = new PlayerBody { Position = new Vec3d(steps[0].Pos.X + 0.5 - dx, start.Floor, steps[0].Pos.Z + 0.5 - dz) };
            var goals = steps.Select(s => (X: s.Pos.X + 0.5 + Facings.Dir(Shapes.Facing(s.Block)).X * 0.2, Z: s.Pos.Z + 0.5 + Facings.Dir(Shapes.Facing(s.Block)).Z * 0.2)).Append((way.X + 0.5, way.Z + 0.5)).ToList();
            int next = 0;
            for (int i = 0; i < 6000 && next < goals.Count; i++)
            {
                double gx = goals[next].Item1 - body.Position.X, gz = goals[next].Item2 - body.Position.Z;
                if (System.Math.Abs(gx) + System.Math.Abs(gz) < 0.15) { next++; continue; }
                body.Yaw = System.Math.Atan2(-gx, -gz);
                body.Step(world, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            }
            Assert.True(next == goals.Count && System.Math.Abs(body.Position.Y - way.Y) <= 1.01, $"{Of(site)}: bei Stufe {next} von {goals.Count} hängen geblieben, {body.Position.Y:0.0} statt {way.Y}");
        }
    }

    [Test]
    public static void MapsLeadToThemToo()
    {
        var (gen, sites) = Shared.Value;
        var site = sites.First(s => System.Math.Abs(s.X - WorldConstants.WorldCenter) < 2000);
        var known = new HashSet<BlockPos>();
        for (int i = 0; i < 40; i++)
        {
            if (gen.SiteNear(site.X + 200, site.Z, known) is not { } next) break;
            if (next.Style != SiteStyle.Complex) return;
            known.Add(next.Mark);
        }
        Assert.True(false, "vierzig Karten und kein Bergwerk, keine Katakomben, kein Keller");
    }
}
