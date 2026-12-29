using System.Diagnostics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die großen und jungen Bauwerke: Burgruine (Eisen), Mühlenruine und Windmühlen-Ruine (Mechanik), Fabrikruine und Wasserturm (Industrie).
/// Geprüft wird ohne Spiel: gleicher Bau bei gleichem Ort, Truhen, Marken und Mitte, Weg zu Fuß von außen zu jeder Truhe und jeder Marke
/// (Schritthöhe 1, Kopffreiheit 2, Leitern zum Steigen), nichts schwebt, Leitern und Halter haben Halt, Drehungen drehen nur, die Zahlen
/// bleiben in der Spanne, und die Maschinen darin bleiben tot.
/// </summary>
public static class CastleMechanicsIndustryStructureTests
{
    /// <summary>Was ein Bauwerk mindestens und höchstens haben soll (Zahlen der Aufgabe, vorläufig).</summary>
    private sealed record Case(string Key, int Chests, int Rich, int Spawns, int MinBlocks, int MaxBlocks, int MaxEntries, int MaxMs);

    private static readonly Case[] Cases =
    [
        new("castle_ruin", 6, 1, 6, 6000, 40000, 150_000, 250),
        new("mill_ruin", 1, 0, 1, 250, 5000, 30_000, 80),
        new("windmill_ruin", 2, 1, 1, 250, 5000, 30_000, 80),
        new("factory_ruin", 4, 1, 2, 1500, 16000, 80_000, 150),
        new("water_tower", 1, 0, 1, 150, 3000, 20_000, 60),
    ];

    private static IEnumerable<Case> Active => Environment.GetEnvironmentVariable("ONLY_KEY") is { } only ? Cases.Where(c => c.Key == only) : Cases;

    private static readonly int X0 = WorldConstants.WorldCenter + 900, Z0 = WorldConstants.WorldCenter - 700;

    private sealed class Site : IBlockAccess
    {
        public readonly TerrainGenerator Gen;
        public readonly StructurePlan Plan;
        public readonly StructureBuild Build;

        public Site(string key, int rotation, int seed = 1234, int x = 0, int z = 0)
        {
            var def = StructureRegistry.Find(key) ?? throw new Exception($"Bauwerk {key} fehlt in der Liste");
            Gen = new TerrainGenerator(seed) { StructureDefs = [def] };
            Plan = StructurePlan.Create(Gen, def, x == 0 ? X0 : x, z == 0 ? Z0 : z, rotation);
            Build = Plan.Build();
        }

        public ushort GetBlock(int x, int y, int z) =>
            Build.Blocks.TryGetValue(new BlockPos(x, y, z), out var id) ? id : y <= Gen.SurfaceHeight(x, z) ? BlockIds.Stone : BlockIds.Air;

        public bool IsLoaded(int x, int y, int z) => true;

        public ushort At(BlockPos p) => GetBlock(p.X, p.Y, p.Z);
        public bool Solid(int x, int y, int z) => BlockRegistry.IsSolid(GetBlock(x, y, z));
        public bool Free(int x, int y, int z) => !Solid(x, y, z) && (!Bulk.InWay(GetBlock(x, y, z)) || Ladders.Is(GetBlock(x, y, z))) && !BlockRegistry.IsLiquid(GetBlock(x, y, z));
        public bool Climbs(int x, int y, int z) => Ladders.Is(GetBlock(x, y, z));

        /// <summary>Kann ein Mensch hier stehen (Füße in dieser Zelle): zwei Zellen frei, darunter fest oder die Zelle ist eine Leiter.</summary>
        public bool Standable(int x, int y, int z) => Free(x, y, z) && Free(x, y + 1, z) && (Solid(x, y - 1, z) || Climbs(x, y, z));
    }

    // ---------------- Erreichbarkeit zu Fuß ----------------

    private static HashSet<BlockPos> Reach(Site s)
    {
        var plan = s.Plan;
        int r = plan.Def.Radius - 1;
        var seen = new HashSet<BlockPos>();
        var queue = new Queue<BlockPos>();
        void Push(BlockPos p)
        {
            if (seen.Add(p)) queue.Enqueue(p);
        }
        // Start: der Boden dicht innerhalb des Grundrisses, ringsum (der Weg von draußen bis dorthin ist das Gelände)
        for (int d = -r; d <= r; d++)
            foreach (var (x, z) in new[] { (plan.X + d, plan.Z - r), (plan.X + d, plan.Z + r), (plan.X - r, plan.Z + d), (plan.X + r, plan.Z + d) })
            {
                int y = plan.GroundY + 1;
                if (s.Standable(x, y, z)) Push(new BlockPos(x, y, z));
            }
        int minX = plan.MinX - 1, maxX = plan.MaxX + 1, minZ = plan.MinZ - 1, maxZ = plan.MaxZ + 1, minY = plan.MinY - 1, maxY = plan.MaxY + 30;
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int x = p.X + dx, z = p.Z + dz;
                if (x < minX || x > maxX || z < minZ || z > maxZ) continue;
                for (int dy = 1; dy >= -3; dy--)
                {
                    int y = p.Y + dy;
                    if (y < minY || y > maxY || !s.Standable(x, y, z)) continue;
                    if (dy == 1 && !s.Free(p.X, p.Y + 2, p.Z)) continue; // zum Hochspringen muss über dem Kopf Platz sein
                    bool clear = true;
                    for (int yy = System.Math.Max(y, p.Y) + 1; yy >= y && dy < 0; yy--) clear &= s.Free(x, yy, z); // beim Fallen ist die Säule frei
                    if (!clear) continue;
                    Push(new BlockPos(x, y, z));
                    break;
                }
            }
            // Leiter: an einer Sprosse hoch und hinunter
            if (s.Climbs(p.X, p.Y, p.Z))
            {
                if (s.Climbs(p.X, p.Y + 1, p.Z)) Push(p.Offset(0, 1, 0));
                if (s.Climbs(p.X, p.Y - 1, p.Z)) Push(p.Offset(0, -1, 0));
            }
        }
        return seen;
    }

    private static bool Touches(HashSet<BlockPos> reach, BlockPos target) =>
        reach.Contains(target) || reach.Contains(target.Offset(0, 1, 0))
        || new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(d => reach.Contains(target.Offset(d.Item1, 0, d.Item2)) || reach.Contains(target.Offset(d.Item1, 1, d.Item2)) || reach.Contains(target.Offset(d.Item1, -1, d.Item2)));

    // ---------------- Tests ----------------

    [Test]
    public static void BuildsAreTheSameEveryTime()
    {
        foreach (var k in Active)
        {
            var a = new Site(k.Key, 1, 99);
            var b = new Site(k.Key, 1, 99);
            Assert.Equal(a.Build.Blocks.Count, b.Build.Blocks.Count, $"{k.Key}: gleiche Blöcke bei gleichem Ort");
            foreach (var (pos, id) in a.Build.Blocks) Assert.Equal(id, b.Build.Blocks[pos], $"{k.Key}: Block {pos}");
            Assert.Equal(a.Build.Chests.Count, b.Build.Chests.Count, $"{k.Key}: Truhen");
            Assert.True(a.Build.Markers.SequenceEqual(b.Build.Markers), $"{k.Key}: Marken");
        }
    }

    [Test]
    public static void EveryStructureHasChestsSpawnMarkersAndACenter()
    {
        foreach (var k in Active)
        {
            var s = new Site(k.Key, 0);
            var def = s.Plan.Def;
            Assert.True(def.About.Length > 20, $"{k.Key}: Satz fürs Lexikon");
            Assert.True(s.Build.Chests.Count >= k.Chests, $"{k.Key}: mindestens {k.Chests} Truhen, hat {s.Build.Chests.Count}");
            Assert.True(s.Build.Chests.Count(c => c.Rich) >= k.Rich, $"{k.Key}: mindestens {k.Rich} reiche Truhe");
            Assert.True(s.Build.Chests.All(c => RuinChests.EpochOf(c.Block) == def.Epoch), $"{k.Key}: Truhen der Epoche des Bauwerks");
            Assert.True(s.Build.Markers.Count(m => m.Kind == MarkerKind.Spawn) >= k.Spawns, $"{k.Key}: mindestens {k.Spawns} Marken für Bewohner");
            Assert.Equal(1, s.Build.Markers.Count(m => m.Kind == MarkerKind.Center), $"{k.Key}: genau eine Mitte");
            var center = s.Build.Markers.First(m => m.Kind == MarkerKind.Center).Pos;
            Assert.True(System.Math.Abs(center.X - s.Plan.X) <= 3 && System.Math.Abs(center.Z - s.Plan.Z) <= 3, $"{k.Key}: Mitte nahe der Mitte des Bauwerks");
            Assert.True(def.Radius >= 2 && def.Radius <= StructureGrid.MaxRadius, $"{k.Key}: Halbmesser");
        }
    }

    [Test]
    public static void EveryChestAndEverySpawnCanBeReachedOnFootWithoutDigging()
    {
        foreach (var k in Active)
        foreach (int rot in new[] { 0, 1, 2, 3 })
        foreach (int seed in new[] { 1234, 77 })
        {
            var s = new Site(k.Key, rot, seed);
            var reach = Reach(s);
            Assert.True(reach.Count > 20, $"{k.Key} (Drehung {rot}, Seed {seed}): von außen kommt man nicht hinein ({reach.Count} Zellen)");
            foreach (var c in s.Build.Chests)
                Assert.True(Touches(reach, c.Pos), $"{k.Key} (Drehung {rot}, Seed {seed}): Truhe bei {c.Pos} ist nicht zu Fuß erreichbar");
            foreach (var m in s.Build.Markers.Where(m => m.Kind == MarkerKind.Spawn))
            {
                Assert.True(s.Standable(m.Pos.X, m.Pos.Y, m.Pos.Z), $"{k.Key}: Spawn-Marke bei {m.Pos} steht nicht auf festem Grund mit Kopffreiheit");
                Assert.True(reach.Contains(m.Pos), $"{k.Key} (Drehung {rot}, Seed {seed}): Spawn-Marke bei {m.Pos} ist nicht zu Fuß erreichbar");
            }
        }
    }

    [Test]
    public static void NothingFloatsAndHangingPartsHaveSupport()
    {
        foreach (var k in Active)
        foreach (int rot in new[] { 0, 3 })
        {
            var s = new Site(k.Key, rot);
            var blocks = s.Build.Blocks;
            // Blöcke im Boden oder auf dem Boden halten; sonst muss ein Nachbar (sechs Seiten) halten
            int Ground(int x, int z) => System.Math.Max(s.Plan.GroundY, s.Gen.SurfaceHeight(x, z));
            var held = new HashSet<BlockPos>();
            var queue = new Queue<BlockPos>();
            foreach (var (pos, id) in blocks)
                if (id != BlockIds.Air && pos.Y <= Ground(pos.X, pos.Z) + 1 && held.Add(pos)) queue.Enqueue(pos);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in new (int, int, int)[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                {
                    var n = p.Offset(d.Item1, d.Item2, d.Item3);
                    if (blocks.TryGetValue(n, out var id) && id != BlockIds.Air && held.Add(n)) queue.Enqueue(n);
                }
            }
            var loose = blocks.Where(b => b.Value != BlockIds.Air && !held.Contains(b.Key)).Select(b => b.Key).ToList();
            string first = string.Join("; ", loose.Take(6).Select(p => $"{BlockRegistry.Get(blocks[p]).Name} bei Plan ({p.X - s.Plan.X}, {p.Y - s.Plan.GroundY}, {p.Z - s.Plan.Z})"));
            Assert.True(loose.Count == 0, $"{k.Key} (Drehung {rot}): {loose.Count} schwebende Blöcke: {first}");

            foreach (var (pos, id) in blocks)
            {
                if (TorchHolders.Is(id))
                {
                    var (dx, dz) = Facings.Dir(TorchHolders.FacingOf(id));
                    Assert.True(s.Solid(pos.X + dx, pos.Y, pos.Z + dz), $"{k.Key}: Fackelhalter bei {pos} hängt an keiner Wand");
                }
                else if (Ladders.Is(id))
                {
                    var (dx, dz) = Facings.Dir(Ladders.Facing(id));
                    bool wall = s.Solid(pos.X + dx, pos.Y, pos.Z + dz);
                    bool below = s.GetBlock(pos.X, pos.Y - 1, pos.Z) is var b && Ladders.Is(b) && Ladders.Facing(b) == Ladders.Facing(id);
                    Assert.True(wall || below, $"{k.Key}: Leitersprosse bei {pos} hat keinen Halt");
                }
            }
        }
    }

    [Test]
    public static void RotationsOnlyTurnTheBuild()
    {
        foreach (var k in Active)
        {
            var baseSite = new Site(k.Key, 0);
            var baseBlocks = Plan(baseSite);
            for (int rot = 1; rot <= 3; rot++)
            {
                var s = new Site(k.Key, rot);
                Assert.Equal(baseSite.Plan.GroundY, s.Plan.GroundY, $"{k.Key}: gleiche Höhe des Bodens");
                var turned = Plan(s);
                Assert.Equal(baseBlocks.Count, turned.Count, $"{k.Key} (Drehung {rot}): gleich viele Blöcke über dem Boden");
                foreach (var (p, id) in baseBlocks)
                {
                    Assert.True(turned.TryGetValue(p, out var other), $"{k.Key} (Drehung {rot}): Block bei Plan {p} fehlt");
                    if (!Faced(id) && !Faced(other)) Assert.Equal(id, other, $"{k.Key} (Drehung {rot}): Block bei Plan {p}");
                    else CheckFacing(k.Key, rot, p, id, other);
                }
                Assert.Equal(baseSite.Build.Chests.Count, s.Build.Chests.Count, $"{k.Key}: gleich viele Truhen");
                Assert.Equal(baseSite.Build.Markers.Count, s.Build.Markers.Count, $"{k.Key}: gleich viele Marken");
                // die Kantenlängen des Grundrisses vertauschen sich oder bleiben, der Umfang bleibt
                int w0 = Extent(baseBlocks, 0), d0 = Extent(baseBlocks, 2), w1 = Extent(turned, 0), d1 = Extent(turned, 2);
                Assert.True(w0 == w1 && d0 == d1, $"{k.Key}: Maße des Plans bleiben");
            }
        }
    }

    private static int Extent(Dictionary<BlockPos, ushort> plan, int axis) =>
        plan.Keys.Max(p => axis == 0 ? p.X : p.Z) - plan.Keys.Min(p => axis == 0 ? p.X : p.Z);

    /// <summary>Alle Blöcke über dem Boden (ohne Luft) in Planungskoordinaten (Mitte 0, Boden 0), unabhängig von der Drehung.</summary>
    private static Dictionary<BlockPos, ushort> Plan(Site s)
    {
        var map = new Dictionary<BlockPos, ushort>();
        foreach (var (p, id) in s.Build.Blocks)
        {
            int py = p.Y - s.Plan.GroundY;
            if (py < 1 || id == BlockIds.Air) continue;
            int wx = p.X - s.Plan.X, wz = p.Z - s.Plan.Z;
            var (px, pz) = s.Plan.Rotation switch { 0 => (wx, wz), 1 => (wz, -wx), 2 => (-wx, -wz), _ => (-wz, wx) };
            map[new BlockPos(px, py, pz)] = id;
        }
        return map;
    }

    private static bool Faced(ushort id) =>
        Ladders.Is(id) || TorchHolders.Is(id) || Rotors.Is(id) || PowerNet.IsAxle(id) || PowerNet.IsGear(id) || Anvils.Is(id) || Facings.Has(id) || Wrecks.Is(id) || Hay(id);

    /// <summary>Alter Heuballen, stehend oder liegend: Seine Achse dreht sich mit.</summary>
    private static bool Hay(ushort id) => id is >= BlockIds.OldHay and < BlockIds.OldHay + 3;

    /// <summary>Zu welcher Seite das Wellenende festhängt (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
    private static int Held(int axis, int look) => axis == 0 ? (look == 2 ? 3 : 1) : look == 2 ? 0 : 2;

    private static void CheckFacing(string key, int rot, BlockPos p, ushort id0, ushort id)
    {
        string where = $"{key} (Drehung {rot}): Block bei Plan {p}";
        if (Hay(id0))
        {
            ushort x = Nature.HayPlaced(BlockIds.OldHay, 4), z = Nature.HayPlaced(BlockIds.OldHay, 0);
            Assert.Equal((rot & 1) == 0 ? id0 : id0 == x ? z : id0 == z ? x : id0, id, where);
            return;
        }
        if (Wrecks.EntryOf(id0) is { } e)
        {
            Assert.True(Wrecks.Is(id, e.Kind), $"{where}: {e.Name} bleibt {e.Name}");
            int a = Wrecks.TurnOf(id0), b = Wrecks.TurnOf(id), look = Wrecks.LookOf(id0);
            bool turned = e.Turns switch { 4 => b == ((a + rot) & 3), 3 => b == (a == 1 || (rot & 1) == 0 ? a : 2 - a), 2 => b == (a ^ (rot & 1)), _ => b == a };
            Assert.True(turned, $"{where}: {e.Name} dreht mit");
            // ein abgebrochenes Wellenende hängt nach dem Drehen noch an derselben Seite des Plans
            if (e.Kind == WreckKind.Axle && a != 1 && look >= 2) Assert.Equal((Held(a, look) + rot) & 3, Held(b, Wrecks.LookOf(id)), $"{where}: Wellenende");
            else Assert.Equal(look, Wrecks.LookOf(id), $"{where}: gleiche Fassung");
        }
        else if (Ladders.Is(id0)) Assert.True(Ladders.Is(id) && Ladders.Facing(id) == ((Ladders.Facing(id0) + rot) & 3) && Ladders.KindOf(id) == Ladders.KindOf(id0), $"{where}: Leiter dreht mit");
        else if (TorchHolders.Is(id0))
            Assert.True(TorchHolders.Is(id) && TorchHolders.FacingOf(id) == ((TorchHolders.FacingOf(id0) + rot) & 3) && TorchHolders.StateOf(id) == TorchHolders.StateOf(id0), $"{where}: Halter dreht mit");
        else if (Rotors.Is(id0))
        {
            var a = Rotors.State(id0);
            var b = Rotors.State(id);
            Assert.True(a.Kind == b.Kind && a.Level == b.Level && b.Axis == (a.Axis ^ (rot & 1)), $"{where}: Rad oder Rotor dreht mit der Achse");
        }
        else if (PowerNet.IsAxle(id0))
        {
            int a = PowerNet.AxleAxis(id0), b = PowerNet.AxleAxis(id);
            Assert.True(PowerNet.IsAxle(id) && (a == 1 ? b == 1 : (rot & 1) == 0 ? b == a : b == 2 - a), $"{where}: Achse dreht mit");
        }
        else if (PowerNet.IsGear(id0))
        {
            Assert.True(PowerNet.IsGear(id), $"{where}: Getriebe bleibt Getriebe");
            var (a1, a2) = PowerNet.GearDirs(id0);
            var (b1, b2) = PowerNet.GearDirs(id);
            Assert.True(new[] { Turn(a1, rot), Turn(a2, rot) }.OrderBy(v => v).SequenceEqual(new[] { b1, b2 }.OrderBy(v => v)), $"{where}: Getriebe dreht mit");
        }
        else if (Anvils.Is(id0)) Assert.True(Anvils.Is(id) && Anvils.Facing(id) == ((Anvils.Facing(id0) + rot) & 3), $"{where}: Amboss dreht mit");
        else Assert.True(Facings.Has(id) && Facings.Base(id) == Facings.Base(id0) && Facings.Of(id) == ((Facings.Of(id0) + rot) & 3), $"{where}: Maschine dreht mit");
    }

    /// <summary>Richtung im Kraftnetz (0 +X, 1 −X, 2 oben, 3 unten, 4 +Z, 5 −Z) nach einer Drehung um <paramref name="rot"/> Vierteln im Uhrzeigersinn.</summary>
    private static int Turn(int dir, int rot)
    {
        if (dir is 2 or 3) return dir;
        int facing = dir switch { 5 => 0, 0 => 1, 4 => 2, _ => 3 };
        return ((facing + rot) & 3) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };
    }

    [Test]
    public static void BlockCountsAndBuildTimeStayInBounds()
    {
        foreach (var k in Active)
        {
            new Site(k.Key, 0).Build.Blocks.Count.ToString(); // einmal warmlaufen
            var times = new List<long>();
            Site s = null!;
            for (int i = 0; i < 3; i++)
            {
                var sw = Stopwatch.StartNew();
                s = new Site(k.Key, i);
                times.Add(sw.ElapsedMilliseconds);
            }
            times.Sort();
            int solid = s.Build.Blocks.Count(b => b.Value != BlockIds.Air);
            Assert.True(solid >= k.MinBlocks && solid <= k.MaxBlocks, $"{k.Key}: {solid} Blöcke, erwartet {k.MinBlocks} bis {k.MaxBlocks}");
            Assert.True(s.Build.Blocks.Count <= k.MaxEntries, $"{k.Key}: {s.Build.Blocks.Count} gesetzte Stellen (mit Luft), erlaubt {k.MaxEntries}");
            Assert.True(times[1] <= k.MaxMs, $"{k.Key}: Bauzeit {times[1]} ms (mittlerer von drei), erlaubt {k.MaxMs} ms");
            Console.WriteLine($"    {k.Key}: {solid} Blöcke, {s.Build.Blocks.Count} Stellen mit Luft, {s.Build.Chests.Count} Truhen, Bauzeit {times[1]} ms");
        }
    }

    [Test]
    public static void HeightsAndSlopeAreHonest()
    {
        foreach (var k in Active)
        foreach (int rot in new[] { 0, 2 })
        {
            // Fundamente reichen bis zum Boden, das passt nur an einem Platz, an dem das Bauwerk auch in der Welt stünde
            var def = StructureRegistry.Find(k.Key)!;
            var (x, z) = StructureTests.LevelPlace(new TerrainGenerator(1234), def);
            var s = new Site(k.Key, rot, x: x, z: z);
            var ys = s.Build.Blocks.Where(b => b.Value != BlockIds.Air).Select(b => b.Key.Y - s.Plan.GroundY).ToList();
            Assert.True(ys.Max() <= def.Up, $"{k.Key}: höchster Block {ys.Max()} über dem Boden, Up ist {def.Up}");
            Assert.True(ys.Min() >= -def.Down, $"{k.Key}: tiefster Block {ys.Min()}, Down ist {def.Down}");
            Assert.True(def.MaxSlope >= 2 && def.MaxSlope <= 5, $"{k.Key}: Hang");
            Assert.True(def.Up - ys.Max() <= 8, $"{k.Key}: Up ({def.Up}) liegt weit über dem höchsten Block ({ys.Max()}), also nicht ehrlich");
        }
    }

    /// <summary>Alle Maschinen, Räder und Achsen in den Bauwerken sind totes Dekor: keine Quelle gibt Kraft, kein Rotor hat Segel, keine Dampfmaschine brennt.</summary>
    [Test]
    public static void MachinesInTheRuinsGiveNoPower()
    {
        foreach (var k in Active)
        foreach (int rot in new[] { 0, 1, 2, 3 })
        {
            var s = new Site(k.Key, rot);
            foreach (var (pos, id) in s.Build.Blocks)
            {
                if (id == BlockIds.Air) continue;
                if (Rotors.Is(id))
                {
                    var st = Rotors.State(id);
                    Assert.True(Rotors.Power(s, pos, id) == 0, $"{k.Key}: Rad oder Rotor bei {pos} gäbe Kraft");
                    Assert.True(!(st.IsWind && st.Level > 0) && !(st.Kind == RotorKind.WaterLarge && st.Level >= Rotors.LargeWheelStages),
                        $"{k.Key}: Rotor bei {pos} ist fertig gebaut ({Rotors.Describe(st)})");
                }
                Assert.True(id is not (BlockIds.SteamEngineLit or BlockIds.BlastFurnaceLit or BlockIds.ForgeLit or BlockIds.SmelterLit or BlockIds.Pump
                    or BlockIds.Hopper or BlockIds.Grabber or BlockIds.TripHammer or BlockIds.BeltRoller or BlockIds.Lever or BlockIds.LeverOn or BlockIds.Irrigator
                    or BlockIds.CampfireLit), $"{k.Key}: Block {BlockRegistry.Get(id).Name} bei {pos} ist kein totes Dekor");
                Assert.True(!Mechanics.IsSource(id) || Rotors.Is(id) || Facings.Base(id) == BlockIds.SteamEngine, $"{k.Key}: Quelle bei {pos}");
            }
        }
    }

    [Test]
    public static void EveryBlockExistsAndNoneSitsOutsideTheFootprint()
    {
        foreach (var k in Active)
        {
            var s = new Site(k.Key, 3);
            foreach (var (pos, id) in s.Build.Blocks)
            {
                Assert.True(BlockRegistry.Exists(id), $"{k.Key}: Block {id} bei {pos} gibt es nicht");
                Assert.True(pos.X >= s.Plan.MinX && pos.X <= s.Plan.MaxX && pos.Z >= s.Plan.MinZ && pos.Z <= s.Plan.MaxZ, $"{k.Key}: Block {pos} außerhalb des Grundrisses");
            }
        }
    }
}
