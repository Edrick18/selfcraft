using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Explore: verschüttete Anlagen, Krüge, Schatzkarten, der Versetzer und der Gleitschirm.</summary>
public static class ExploreTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static TerrainGenerator Generator(long seed, bool exploring = true) => new(seed) { MeanTemperature = (_, _) => 10, Exploring = exploring };

    /// <summary>Die ersten Anlagen und Gewölbe um die Mitte der Welt.</summary>
    private static (List<ExploreSite> Sites, List<ExploreSite> Vaults) Around(TerrainGenerator generator, int rings)
    {
        int cx = WorldConstants.WorldCenter / TerrainGenerator.SiteCell, vx = WorldConstants.WorldCenter / TerrainGenerator.VaultCell;
        var sites = new List<ExploreSite>();
        var vaults = new List<ExploreSite>();
        for (int j = -rings; j <= rings; j++)
        for (int i = -rings; i <= rings; i++)
        {
            if (generator.SiteOfCell(cx + i, cx + j) is { } site) sites.Add(site);
            if (generator.VaultOfCell(vx + i, vx + j) is { } vault) vaults.Add(vault);
        }
        return (sites, vaults);
    }

    // ---------------- Weltentstehung ----------------

    [Test]
    public static void TheWorldStaysTheSameBesidesTheSites()
    {
        var with = Generator(4711);
        var without = Generator(4711, exploring: false);
        var (sites, vaults) = Around(with, 1);
        Assert.True(sites.Count >= 4 && vaults.Count >= 2, $"{sites.Count} Anlagen, {vaults.Count} Gewölbe");

        // Bergwerk, Katakomben und Keller der Gegend gehören dazu; eines davon ganz
        const int mid = WorldConstants.WorldCenter / TerrainGenerator.SiteCell;
        var works = Enumerable.Range(0, 25).Select(i => with.WorksOfCell(mid - 2 + i % 5, mid - 2 + i / 5)).OfType<ExploreSite>().ToList();
        var columns = new HashSet<(int, int)>();
        for (int cz = works[0].Z0 >> 5; cz <= (works[0].Z0 + works[0].SizeZ - 1) >> 5; cz++)
        for (int cx = works[0].X0 >> 5; cx <= (works[0].X0 + works[0].SizeX - 1) >> 5; cx++) columns.Add((cx, cz));
        // die Säulen einer Anlage mit Eingang und eines Gewölbes, dazu verstreute ohne Anlage
        var site = sites.FirstOrDefault(s => s.Entrance is not null) ?? sites[0];
        for (int cz = site.Z0 >> 5; cz <= (site.Z0 + site.SizeZ - 1) >> 5; cz++)
        for (int cx = site.X0 >> 5; cx <= (site.X0 + site.SizeX - 1) >> 5; cx++) columns.Add((cx, cz));
        columns.Add((vaults[0].X >> 5, vaults[0].Z >> 5));
        var rng = new Random(5);
        for (int i = 0; i < 10; i++) columns.Add(((WorldConstants.WorldCenter >> 5) + rng.Next(-40, 40), (WorldConstants.WorldCenter >> 5) + rng.Next(-40, 40)));

        int inSites = 0, jars = 0;
        foreach (var (cx, cz) in columns)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            {
                var pos = new ChunkPos(cx, cy, cz);
                var a = with.Generate(pos);
                var b = without.Generate(pos);
                for (int y = 0; y < WorldConstants.ChunkSize; y++)
                for (int z = 0; z < WorldConstants.ChunkSize; z++)
                for (int x = 0; x < WorldConstants.ChunkSize; x++)
                {
                    ushort now = a.Get(x, y, z), was = b.Get(x, y, z);
                    if (now == was) continue;
                    var p = new BlockPos(pos.Origin.X + x, pos.Origin.Y + y, pos.Origin.Z + z);
                    if (sites.Concat(vaults).Any(s => s.At(p.X, p.Y, p.Z) == now)) { inSites++; continue; }
                    if (works.Any(s => s.At(p.X, p.Y, p.Z) is var plan && (plan == now || plan == ExploreSite.Rock))) { inSites++; continue; }
                    Assert.True(ExploreIds.IsJar(now) && was == BlockIds.Air, $"{p}: aus {BlockRegistry.Get(was).Name} wurde {BlockRegistry.Get(now).Name}");
                    jars++;
                }
            }
        Assert.True(inSites > 2000, $"nur {inSites} Blöcke in den Anlagen");
        Console.WriteLine($"  Anlagen-Blöcke {inSites}, Krüge in Höhlen {jars}");
    }

    [Test]
    public static void SitesStayBelowRuinsAndCampsAndShaftsStayClear()
    {
        var generator = Generator(4711);
        var (sites, vaults) = Around(generator, 3);
        int entrances = 0;
        foreach (var site in sites.Concat(vaults))
        {
            int top = site.Y0 + site.SizeY - 1;
            foreach (var plan in generator.BuildingsIn(site.X0, site.Z0, site.X0 + site.SizeX - 1, site.Z0 + site.SizeZ - 1))
                Assert.True(plan.MinY > top, $"Anlage bei {site.X} {site.Z} reicht in ein Bauwerk (Dach {top}, Keller ab {plan.MinY})");
            for (int cz = (site.Z0 - 96) / TerrainGenerator.CampCell; cz <= (site.Z0 + site.SizeZ + 96) / TerrainGenerator.CampCell; cz++)
            for (int cx = (site.X0 - 96) / TerrainGenerator.CampCell; cx <= (site.X0 + site.SizeX + 96) / TerrainGenerator.CampCell; cx++)
                if (generator.TradeCampOfCell(cx, cz) is { } camp && camp.Plan.Overlaps(site.X0, site.Z0, site.X0 + site.SizeX - 1, site.Z0 + site.SizeZ - 1))
                    Assert.True(camp.Plan.MinY > top, "die Anlage reicht in ein Händlerlager");
            if (site.Entrance is not { } way) continue;
            entrances++;
            Assert.True(generator.BuildingsIn(way.X - 3, way.Z - 3, way.X + 3, way.Z + 3).Count == 0 && generator.TradeCampNear(way.X, way.Z, 3) is null, "Schacht neben Bauwerk oder Lager");
        }
        Assert.True(sites.Count > 20 && entrances >= sites.Count / 2, $"{sites.Count} Anlagen, {entrances} Eingänge");
    }

    private static bool Walkable(ExploreSite site, int x, int y, int z)
    {
        ushort b = site.At(x, y, z);
        return b != ExploreSite.Keep && (!BlockRegistry.IsSolid(b) || ExploreIds.IsVersetzer(b) || ExploreIds.IsJar(b) || b == ExploreIds.BrittleFloor);
    }

    [Test]
    public static void ComplexesHaveTheirRoomsAndAWayThrough()
    {
        var (sites, _) = Around(Generator(4711), 2);
        Assert.True(sites.Count > 8, "zu wenige Anlagen");
        foreach (var site in sites)
        {
            var kinds = site.Rooms.Select(r => r.Kind).ToList();
            Assert.True(kinds.Contains(SiteRoomKind.Entrance) && kinds.Contains(SiteRoomKind.Machines) && kinds.Contains(SiteRoomKind.Vault) && kinds.Contains(SiteRoomKind.Storage),
                $"Räume: {string.Join(", ", kinds)}");
            var machines = site.Rooms.First(r => r.Kind == SiteRoomKind.Machines);
            var device = site.Device ?? new BlockPos((machines.X0 + machines.X1) / 2, site.Floor, (machines.Z0 + machines.Z1) / 2);
            Assert.Equal(site.Device is null ? BlockIds.Air : ExploreIds.Versetzer(VersetzerState.Broken), site.At(device.X, device.Y, device.Z), "der Versetzer");
            // vom Eingangsraum aus (ein Block hoch steigen erlaubt) erreicht man Versetzer und Kammer
            var start = site.Rooms.First(r => r.Kind == SiteRoomKind.Entrance);
            var vault = site.Rooms.First(r => r.Kind == SiteRoomKind.Vault);
            var seen = new HashSet<(int, int, int)> { ((start.X0 + start.X1) / 2, site.Floor, (start.Z0 + start.Z1) / 2) };
            var queue = new Queue<(int X, int Y, int Z)>(seen.Select(p => (p.Item1, p.Item2, p.Item3)));
            while (queue.Count > 0)
            {
                var (x, y, z) = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                for (int up = 0; up <= 1; up++)
                {
                    int nx = x + dx, ny = y + up, nz = z + dz;
                    if (!Walkable(site, nx, ny, nz) || up == 1 && !Walkable(site, x, y + 1, z) || !seen.Add((nx, ny, nz))) continue;
                    queue.Enqueue((nx, ny, nz));
                    break;
                }
            }
            Assert.True(seen.Contains((device.X, device.Y, device.Z)), $"Versetzer bei {device} nicht erreichbar");
            Assert.True(seen.Any(p => p.Item1 >= vault.X0 && p.Item1 <= vault.X1 && p.Item3 >= vault.Z0 && p.Item3 <= vault.Z1), "Kammer nicht erreichbar");
            if (site.Entrance is not { } way) continue;
            for (int y = site.Floor; y < way.Y; y++)
                Assert.True(Ladders.Is(site.At(way.X, y, way.Z)), $"Leiter fehlt bei Höhe {y}: {BlockRegistry.Get(site.At(way.X, y, way.Z)).Name}");
            var (fx, fz) = Facings.Dir(Ladders.Facing(site.At(way.X, site.Floor, way.Z)));
            for (int y = site.Floor; y < way.Y; y++)
                Assert.True(BlockRegistry.IsSolid(site.At(way.X + fx, y, way.Z + fz)), $"die Leiter hat bei Höhe {y} keine Wand");
        }
    }

    [Test]
    public static void TheRelocatorIsAFlatPlateOneWalksOnto()
    {
        var world = new ChunkMap();
        var chunk = new Chunk(new ChunkPos(0, 2, 0));
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++) chunk.Set(x, 0, z, BlockIds.Stone);
        var plate = new BlockPos(16, 65, 16);
        chunk.Set(16, 1, 16, ExploreIds.Versetzer(VersetzerState.Ready));
        world.PutChunk(chunk);
        var body = new PlayerBody { Position = new Vec3d(16.5, 65, 18.5) };
        for (int i = 0; i < 90 && body.Position.Z > 16.5; i++) body.Step(world, new MoveInput(1, 0, false, false, false), 1.0 / 60);
        for (int i = 0; i < 30; i++) body.Step(world, default, 1.0 / 60);
        Assert.Equal(plate, body.Position.ToBlockPos(), "zu Fuß in seine Zelle, ohne Sprung");
        Assert.True(System.Math.Abs(body.Position.Y - 65.25) < 0.01, $"steht auf der Platte: {body.Position.Y}");
    }

    [Test]
    public static void RelocatorsAreFarApartAndAlwaysLeadBack()
    {
        var generator = Generator(4711);
        var (sites, _) = Around(generator, 3);
        foreach (var site in sites.Where(s => s.Device is not null))
        {
            var device = site.Device!.Value;
            var partner = generator.PartnerOf(device);
            Assert.True(partner is { } p && p != device, $"kein Gegenstück für {device}");
            var to = partner!.Value;
            double away = System.Math.Sqrt((double)(to.X - device.X) * (to.X - device.X) + (double)(to.Z - device.Z) * (to.Z - device.Z));
            Assert.True(away > 150, $"nur {away:0} Blöcke");
            Assert.Equal(device, generator.PartnerOf(to)!.Value, "der Weg führt zurück");
        }
        // ohne Versetzer bleibt höchstens eine Anlage je Gruppe
        int Group(int v) => (int)System.Math.Floor(v / (double)(TerrainGenerator.SiteCell * TerrainGenerator.PairCells));
        foreach (var group in sites.Where(s => s.Device is null).GroupBy(s => (Group(s.X), Group(s.Z))))
            Assert.True(group.Count() == 1, $"{group.Count()} Anlagen ohne Versetzer in einer Gruppe");
        Assert.True(sites.Count(s => s.Device is not null) > sites.Count * 3 / 4, "zu wenige Versetzer");
        var any = sites.First(s => s.Device is not null).Device!.Value;
        Assert.True(generator.PartnerOf(any.Offset(0, 1, 0)) is null, "nur Versetzer der Anlagen haben ein Gegenstück");
    }

    [Test]
    public static void NoTreeStandsInAShaft()
    {
        var generator = Generator(99);
        var (sites, _) = Around(generator, 3);
        int entrances = 0;
        foreach (var site in sites)
        {
            if (site.Entrance is not { } way) continue;
            entrances++;
            Assert.True(!generator.TreesIn(way.X - 1, way.Z - 1, way.X + 1, way.Z + 1).Any(), $"Baum im Eingang bei {way}");
        }
        Assert.True(entrances > sites.Count / 2, $"{entrances} Eingänge bei {sites.Count} Anlagen");
    }

    // ---------------- Krüge ----------------

    [Test]
    public static void JarsGiveOnlyWhatTheirEpochAllows()
    {
        foreach (var kind in Enum.GetValues<JarKind>())
            for (int e = 0; e <= (int)Epoch.Electric; e++)
            {
                var epoch = (Epoch)e;
                var allowed = ExploreLoot.ItemsOf(kind, epoch).ToHashSet();
                Assert.True(allowed.All(id => !ItemRegistry.Get(id).Name.Contains("Eisen") && !ItemRegistry.Get(id).Name.Contains("Stahl")), $"{kind}: Metall");
                int stacks = 0;
                for (int i = 0; i < 300; i++)
                {
                    var pos = new BlockPos(i * 7, 40, -i * 3);
                    var a = ExploreLoot.Roll(kind, epoch, 4711, pos);
                    var b = ExploreLoot.Roll(kind, epoch, 4711, pos);
                    Assert.True(a.SequenceEqual(b), "gleiche Stelle, gleicher Fund");
                    Assert.True(a.All(s => allowed.Contains(s.Id) && s.Count >= 1 && s.Count <= ItemRegistry.MaxStack(s.Id)), $"{kind} {epoch}: fremder Fund");
                    stacks += a.Count;
                }
                Assert.True(stacks > 300, $"{kind} {epoch}: nur {stacks} Funde");
            }
        Assert.True(ExploreLoot.ItemsOf(JarKind.Tech, Epoch.Stone).Contains(ExploreIds.ResonanceCore), "der Kern liegt in Maschinenkrügen");
    }

    // ---------------- Gleitschirm ----------------

    [Test]
    public static void TheGliderIsBuiltAndThePlanStays()
    {
        var recipe = ContentPacks.Of(ContentId.Explore).Recipes().Single();
        Assert.Equal(ExploreIds.Glider, recipe.Output.Id, "Ergebnis");
        var grid = new ItemStack[9];
        for (int i = 0; i < recipe.Inputs.Length; i++)
        {
            ushort id = recipe.Inputs[i] == Recipes.AnyNails ? ItemIds.Nails0 : recipe.Inputs[i];
            grid[recipe.SlotOf(i)] = S(id, recipe.Amount(i));
        }
        Assert.True(Recipes.Match(grid, out _, out _) is { } found && found.Output.Id == ExploreIds.Glider, "das Raster passt");
        var plan = S(ExploreIds.GliderPlan);
        Assert.Equal(plan, IceCream.Remainder(plan), "der Bauplan bleibt liegen");
        Assert.Equal(Garments.ShoulderSlot, ArmorRules.SlotOf(ExploreIds.Glider), "auf der Schulter getragen");
        Assert.True(!Garments.Is(ExploreIds.Glider), "kein Kleidungsstück, nutzt sich nicht ab");
    }

    [Test]
    public static void GlidingFliesAheadAndSinksSlowly()
    {
        var world = new ChunkMap();
        var body = new PlayerBody { Position = new Vec3d(16, 200, 16), Gliding = true };
        for (int i = 0; i < 40; i++) world.PutChunk(new Chunk(new ChunkPos(0, 5, -i)));
        for (int i = 0; i < 40; i++) world.PutChunk(new Chunk(new ChunkPos(0, 6, -i)));
        for (int i = 0; i < 180; i++) body.Step(world, default, 1.0 / 60);
        Assert.True(body.Velocity.Y > -2.5 && body.Velocity.Y < 0, $"sinkt mit {body.Velocity.Y:0.0}");
        Assert.True(body.Velocity.Z < -8, $"fliegt mit {-body.Velocity.Z:0.0} voraus");
        double high = body.Position.Y;
        body.Pitch = -1.2; // Sturzflug
        for (int i = 0; i < 60; i++) body.Step(world, default, 1.0 / 60);
        Assert.True(body.Velocity.Y < -GliderFlight.SoftSink && high - body.Position.Y > 6, $"Sturzflug {body.Velocity.Y:0.0}");
    }

    [Test]
    public static void TheGliderSoftensTheFall()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.SetHealthForTest("Anna", 15);
        float Health() => g.Server.HealthForTest("Anna");
        var feet = g.Feet;
        var shaft = new List<(BlockPos, ushort)>(); // der Probeaufbau räumt nur fünf Blöcke hoch
        for (int dy = 0; dy <= 24; dy++)
        for (int dx = 2; dx <= 5; dx++)
        for (int dz = -2; dz <= 2; dz++) shaft.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        g.Server.SetBlocks([.. shaft]);
        g.Wait(() => shaft.All(b => g.Block(b.Item1) == BlockIds.Air), "die Säule ist frei");
        void Descend(double from, double speed)
        {
            g.A.SendChat(FormattableString.Invariant($"/tp {feet.X + 3.5} {feet.Y + from} {feet.Z + 0.5}"));
            g.Wait(() => g.Server.PositionForTest("Anna") is { } p && System.Math.Abs(p.Y - (feet.Y + from)) < 0.1, "oben");
            double y = feet.Y + from;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (y > feet.Y + 0.01)
            {
                Thread.Sleep(60);
                g.Pump();
                y = System.Math.Max(feet.Y, feet.Y + from - speed * clock.Elapsed.TotalSeconds);
                g.A.SendMove(new Vec3d(feet.X + 3.5, y, feet.Z + 0.5), 0, 0);
            }
            g.Idle(300);
        }

        g.Server.SetArmorForTest("Anna", Garments.ShoulderSlot, ExploreIds.Glider);
        g.A.SendContent(new GlideMsg(true));
        g.Wait(() => g.Server.IsGliding(g.A.PlayerId), "der Schirm ist offen");
        Descend(20, 5);
        Assert.True(Health() > 14.9f, $"sanft gelandet: {Health()}");

        for (int i = 0; i < 3; i++) // jedes Mal: auch wenn das Aufsetzen mitten in ein Messfenster fällt
        {
            g.Server.SetHealthForTest("Anna", 15);
            Descend(12, 22);
            Assert.True(Health() < 10, $"Sturzflug bis zum Boden tut weh: {Health()}");
        }

        g.Server.SetHealthForTest("Anna", 15);
        g.A.SendContent(new GlideMsg(false));
        g.Wait(() => !g.Server.IsGliding(g.A.PlayerId), "zu");
        Descend(12, 30);
        Assert.True(Health() < 12, $"ohne Schirm tut es weh: {Health()}");
    }

    [Test]
    public static void WhoLeavesInFlightStillFliesOnReturn()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Bert");
        g.Wait(() => g.Server.PositionForTest("Bert") is not null, "Bert ist da");
        g.Server.SetArmorForTest("Bert", Garments.ShoulderSlot, ExploreIds.Glider);
        var high = new Vec3d(g.Feet.X + 0.5, g.Feet.Y + 40, g.Feet.Z + 0.5);
        g.A.SendChat(FormattableString.Invariant($"/tp {high.X} {high.Y} {high.Z} Bert"));
        g.Wait(() => g.Server.PositionForTest("Bert") is { } p && (p - high).Length < 0.1, "oben");
        g.B.SendContent(new GlideMsg(true));
        g.Wait(() => g.Server.IsGliding(g.B.PlayerId), "der Schirm ist offen");

        int before = g.B.PlayerId;
        g.B.Dispose(); // die Verbindung reißt mitten im Flug ab
        g.Wait(() => g.Server.PositionForTest("Bert") is null, "Bert ist fort");
        g.B = g.Join("Bert");
        g.Wait(() => g.B.PlayerId != before && g.Server.IsGliding(g.B.PlayerId), "er kommt fliegend wieder");
        Assert.True((g.Server.PositionForTest("Bert")!.Value - high).Length < 0.5, "an derselben Stelle");

        // gelandet und wieder gegangen: dann bleibt er unten ohne Schirm
        g.B.SendContent(new GlideMsg(false));
        g.Wait(() => !g.Server.IsGliding(g.B.PlayerId), "zu");
        g.B.Dispose();
        g.Wait(() => g.Server.PositionForTest("Bert") is null, "Bert ist fort");
        g.B = g.Join("Bert");
        g.Wait(() => g.Server.PositionForTest("Bert") is not null, "wieder da");
        g.Idle();
        Assert.True(!g.Server.IsGliding(g.B.PlayerId), "ohne Flug kein Schirm");
    }

    // ---------------- Fallen ----------------

    [Test]
    public static void TheRottenSlabBreaksAndTheSpikesHurt()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Server.SetHealthForTest("Anna", 15);
        var feet = g.Feet;
        var pit = feet.Offset(3, 0, 0);
        var cells = new List<(BlockPos, ushort)>();
        for (int dx = 0; dx < 2; dx++)
        {
            cells.Add((pit.Offset(dx, -1, 0), ExploreIds.BrittleFloor));
            for (int dy = -4; dy <= -2; dy++) cells.Add((pit.Offset(dx, dy, 0), BlockIds.Air));
            cells.Add((pit.Offset(dx, -5, 0), ExploreIds.Spikes));
            cells.Add((pit.Offset(dx, -6, 0), BlockIds.Stone));
        }
        g.Server.SetBlocks([.. cells]);
        g.Wait(() => g.Block(pit.Offset(1, -1, 0)) == ExploreIds.BrittleFloor, "die Grube ist gebaut");
        g.A.SendChat(FormattableString.Invariant($"/tp {pit.X + 0.5} {pit.Y} {pit.Z + 0.5}"));
        g.Wait(() => g.Block(pit.Offset(0, -1, 0)) == BlockIds.Air && g.Block(pit.Offset(1, -1, 0)) == BlockIds.Air, "die ganze Platte bricht ein");
        g.A.SendMove(new Vec3d(pit.X + 0.5, pit.Y - 5, pit.Z + 0.5), 0, 0);
        g.Wait(() => g.Server.HealthForTest("Anna") <= 12.5f, "die Spitzen tun weh");
    }

    [Test]
    public static void AfterTheCollapseOneWalksOutOfACorridorPitBothWays()
    {
        var generator = Generator(4711);
        var (sites, _) = Around(generator, 1);
        int walked = 0;
        foreach (var site in sites)
        {
            var vault = site.Rooms.First(r => r.Kind == SiteRoomKind.Vault);
            int floor = site.Floor;
            var slabs = new List<BlockPos>();
            for (int x = site.X0; x < site.X0 + site.SizeX; x++)
            for (int z = site.Z0; z < site.Z0 + site.SizeZ; z++)
                if (site.At(x, floor - 1, z) == ExploreIds.BrittleFloor && !(x >= vault.X0 && x <= vault.X1 && z >= vault.Z0 && z <= vault.Z1))
                    slabs.Add(new BlockPos(x, floor - 1, z));
            if (slabs.Count == 0) continue;
            Assert.Equal(6, slabs.Count, "zwei Reihen morsch, eine bleibt als Steg");
            var ladder = slabs.SelectMany(p => new[] { p.Offset(1, 0, 0), p.Offset(-1, 0, 0), p.Offset(0, 0, 1), p.Offset(0, 0, -1) })
                .First(p => Ladders.Is(site.At(p.X, p.Y, p.Z)));
            var (wx, wz) = Facings.Dir(Ladders.Facing(site.At(ladder.X, ladder.Y, ladder.Z)));
            int px = ladder.X - wx, pz = ladder.Z - wz, ax = wz != 0 ? 1 : 0, az = wz != 0 ? 0 : 1;

            var world = new ChunkMap();
            for (int cx = (px - 8) >> 5; cx <= (px + 8) >> 5; cx++)
            for (int cz = (pz - 8) >> 5; cz <= (pz + 8) >> 5; cz++)
            for (int cy = (floor - 8) >> 5; cy <= (floor + 5) >> 5; cy++) world.PutChunk(generator.Generate(new ChunkPos(cx, cy, cz)));
            foreach (var p in slabs) world.GetChunk(p.Chunk)!.Set(p.X & 31, p.Y & 31, p.Z & 31, BlockIds.Air); // eingebrochen
            foreach (int way in new[] { 1, -1 })
            {
                var body = new PlayerBody { Position = new Vec3d(px + 0.5, floor - 5, pz + 0.5) };
                void Go(double dx, double dz, Func<bool> done)
                {
                    body.Yaw = System.Math.Atan2(-dx, -dz);
                    for (int i = 0; i < 600 && !done(); i++) body.Step(world, new MoveInput(1, 0, false, false, false), 1.0 / 60);
                    Assert.True(done(), $"hängt bei {body.Position} (Grube {px} {floor} {pz}, Richtung {way})");
                }
                Go(wx, wz, () => (body.Position.X - px - 0.5) * wx + (body.Position.Z - pz - 0.5) * wz > 0.95); // zur Leiter
                Go(wx, wz, () => body.Position.Y >= floor); // hinauf
                Go(way * ax, way * az, () => ((body.Position.X - px - 0.5) * ax + (body.Position.Z - pz - 0.5) * az) * way > 2.2);
                for (int i = 0; i < 30; i++) body.Step(world, default, 1.0 / 60);
                Assert.True(System.Math.Abs(body.Position.Y - floor) < 0.05, $"nicht oben geblieben: {body.Position.Y - floor:0.00}");
            }
            walked++;
        }
        Assert.True(walked >= 3, $"nur {walked} Ganggruben geprüft");
    }

    // ---------------- Versetzer und Schatzkarte ----------------

    [Test]
    public static void OneChargeCarriesOnlyOneOfTwoPlayers()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Bert");
        g.Wait(() => g.Server.PositionForTest("Bert") is not null, "Bert ist da");
        var generator = g.Server.Generator;
        var site = Around(generator, 1).Sites.First(s => s.Device is not null);
        var device = site.Device!.Value;
        var partner = generator.PartnerOf(device)!.Value;
        g.Server.SetBlocks((device, ExploreIds.Versetzer(VersetzerState.Ready)));
        g.Server.SetVersetzerChargeForTest(device, 1.0);
        var spot = new Vec3d(device.X + 0.5, device.Y + 0.25, device.Z + 0.5);
        g.A.SendChat(FormattableString.Invariant($"/tp {spot.X} {spot.Y} {spot.Z}"));
        g.A.SendChat(FormattableString.Invariant($"/tp {spot.X} {spot.Y} {spot.Z} Bert"));
        int Gone() => new[] { "Anna", "Bert" }.Count(n => (g.Server.PositionForTest(n)!.Value - spot).Length > 100);
        g.Wait(() => Gone() == 1, "einer ist fort", 30000);
        g.Idle(4500);
        Assert.Equal(1, Gone(), "der andere bleibt: die Ladung ist verbraucht");
        Assert.Equal(0.0, g.Server.VersetzerFill(device), "leer");
        Assert.Equal(1.0, g.Server.VersetzerFill(partner), "das Gegenstück kam instand und voll mit");
    }

    [Test]
    public static void TheRelocatorIsRepairedPoweredAndCarriesToItsPartner()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos partner;
        string first;
        try
        {
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                var generator = g.Server.Generator;
                var (sites, _) = Around(generator, 1);
                var site = sites.First(s => s.Device is not null);
                var device = site.Device!.Value;
                partner = generator.PartnerOf(device)!.Value;
                void Teleport(double dx, double y, double dz) => g.A.SendChat(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"/tp {device.X + dx} {y} {device.Z + dz}"));
                Teleport(-1.5, device.Y, 0.5);
                g.Wait(() => g.A.World.HasChunk(device.Chunk) && g.Block(device) == ExploreIds.Versetzer(VersetzerState.Broken), "die Anlage ist erzeugt", 30000);

                var block = partner.Offset(0, 1, 0);
                g.Server.SetBlocks((block, BlockIds.Stone)); // erst ist das Gegenstück zugebaut
                g.A.SelectSlot(0);
                g.Set(0, S(ItemIds.BronzePlate, 3));
                g.A.UseBlock(device);
                g.Wait(() => g.Block(device) == ExploreIds.Versetzer(VersetzerState.Plates) && g.A.Inventory[0].Count == 1, "Platten ersetzt");
                g.A.UseBlock(device);
                g.Idle();
                Assert.Equal(ExploreIds.Versetzer(VersetzerState.Plates), g.Block(device), "Bleche sind keine Spulen");
                g.Set(0, S(ItemIds.Coil, 2));
                g.A.UseBlock(device);
                g.Wait(() => g.Block(device) == ExploreIds.Versetzer(VersetzerState.Coils), "Spulen");
                g.Set(0, S(ExploreIds.ResonanceCore));
                g.A.UseBlock(device);
                g.Wait(() => g.Block(device) == ExploreIds.Versetzer(VersetzerState.Idle) && g.A.Inventory[0].IsEmpty, "instand");

                var battery = device.Offset(1, 0, 0);
                g.Server.SetBlocks((battery, BlockIds.Battery));
                g.Server.SetBatteryForTest(battery, 1.0);
                g.Server.SetVersetzerChargeForTest(device, 0.995);
                g.Wait(() => g.Block(device) == ExploreIds.Versetzer(VersetzerState.Ready), "geladen aus dem Netz", 20000);

                Teleport(0.5, device.Y + 0.25, 0.5);
                var there = new Vec3d(partner.X + 0.5, partner.Y + 0.25, partner.Z + 0.5);
                g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "Das Gegenstück ist zugebaut."), "in Stein geht es nicht", 30000);
                Assert.True((g.Server.PositionForTest("Anna")!.Value - there).Length > 100, "er bleibt hier");
                Assert.Equal(1.0, g.Server.VersetzerFill(device), "und die Ladung bleibt");
                g.Server.SetBlocks((block, BlockIds.Air));
                Teleport(-1.5, device.Y, 0.5);
                g.Idle();
                Teleport(0.5, device.Y + 0.25, 0.5);
                g.Wait(() => g.Server.PositionForTest("Anna") is { } p && (p - there).Length < 0.1, "am Gegenstück", 30000);
                g.Wait(() => g.A.World.HasChunk(partner.Chunk) && g.Block(partner) == ExploreIds.Versetzer(VersetzerState.Ready), "das Gegenstück ist instand und geladen", 30000);
                Assert.Equal(0.0, g.Server.VersetzerFill(device), "das Ende hier ist leer");
                g.Idle(4500);
                Assert.True((g.Server.PositionForTest("Anna")!.Value - there).Length < 0.1, "er trägt nicht gleich wieder zurück");

                // eine Schatzkarte nennt die nächste Anlage und ist dann verbraucht
                g.Set(0, S(ExploreIds.TreasureMap));
                g.A.SendContent(new ReadMapMsg());
                g.Wait(() => g.A.Inventory[0].IsEmpty && g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.StartsWith("Die Karte weist")), "die Karte weist den Weg");
                first = g.Events.OfType<ClientEvent.Chat>().Last(c => c.Text.StartsWith("Die Karte weist")).Text;
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Assert.Equal(1.0, g.Server.VersetzerFill(partner), "die Ladung ist gespeichert");
                // die schon genannte Anlage ist gemerkt: die nächste Karte weist von derselben Stelle woandershin
                g.A.SelectSlot(0);
                g.Set(0, S(ExploreIds.TreasureMap));
                g.A.SendContent(new ReadMapMsg());
                g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.StartsWith("Die Karte weist")), "die zweite Karte");
                Assert.True(g.Events.OfType<ClientEvent.Chat>().Last(c => c.Text.StartsWith("Die Karte weist")).Text != first, "eine andere Anlage");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
