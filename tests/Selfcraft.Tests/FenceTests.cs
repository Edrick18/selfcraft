using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Zäune und Zauntore: Kennungen, Verbinden, Hinüberspringen, Zielen, Doppeltore, Rezepte, Suche und Bedienung.</summary>
public static class FenceTests
{
    private const double Dt = 1.0 / 60;
    private const int Top = 2;

    private static readonly MoveInput Leaping = new(1, 0, true, true, false), Idle = new(0, 0, false, false, false);

    private static IEnumerable<ushort> Range(int from, int to) => Enumerable.Range(from, to - from).Select(i => (ushort)i);

    /// <summary>Jeder Zustand jedes Zauntors.</summary>
    private static IEnumerable<ushort> GateIds => [.. Range(BlockIds.FenceGate, BlockIds.Portcullis), .. Range(BlockIds.FenceGateRight, BlockIds.FenceGatesEnd), .. MoreWoods.GateIds.Select(i => (ushort)i), .. Range(Core.Content.Animals.PastureIds.Gates, Core.Content.Animals.PastureIds.GatesEnd)];

    /// <summary>Von jeder Bauart ein Zaun.</summary>
    private static readonly ushort[] Kinds = [BlockIds.WattleFence, BlockIds.BoardFence, BlockIds.RoughFence, BlockIds.BambooFence, BlockIds.StoneFence, BlockIds.IronFence];

    private static int StoneFences => Core.Content.StoneWalls.Fences.Count();

    /// <summary>Zehn Zaunpfeiler, zehn Friedhofszäune und der verrostete.</summary>
    private const int GraveFences = 21;

    /// <summary>Drahtzaun, Maschendraht, Stacheldraht und Weidezaun, mit Holz- und mit Stahlpfosten; zu jedem ein Tor.</summary>
    private const int WireFences = 8;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public void Set(int x, int y, int z, ushort id) => Map[new BlockPos(x, y, z)] = id;
    }

    /// <summary>Boden mit der Oberkante y = 0.</summary>
    private static Blocks Ground()
    {
        var w = new Blocks();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 8; z++)
        for (int y = -2; y <= -1; y++) w.Set(x, y, z, BlockIds.Stone);
        return w;
    }

    private static void Run(Blocks w, PlayerBody body, MoveInput input, double seconds)
    {
        for (int i = 0; i < seconds / Dt; i++) body.Step(w, input, Dt);
    }

    // ---------------- Kennungen ----------------

    [Test]
    public static void EveryFenceHasItsWoodAndItsGate()
    {
        Assert.Equal(25, BlockIds.FencesEnd - BlockIds.FencesFrom, "zwölf Bretterzäune, zehn grobe, Bambus, Stein, Eisen");
        Assert.Equal(26 + StoneFences + MoreWoods.FenceKinds + 1 + GraveFences + WireFences, Fences.All.Distinct().Count(), "dazu der Flechtzaun, die Steinzäune, die aus alten Brettern und der Korallenzaun");
        Assert.Equal(25 + MoreWoods.FenceKinds + WireFences, Fences.AllGates.Distinct().Count(), "zu jedem ein Tor außer zum Steinzaun");
        foreach (ushort id in Fences.All)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.Id == id && def.Drop == id && def.Solid && !def.Opaque && def.Render == RenderKind.Pipe && Fences.Is(id) && !Gates.Is(id), $"{def.Key}: ein Zaun, der sich selbst hergibt");
            Assert.Equal(64, ItemRegistry.MaxStack(id), $"{def.Key}: 64 je Feld");
            ushort gate = Fences.GateOf(id);
            Assert.Equal(Fences.KindOf(id) is FenceKind.Stone or FenceKind.Grave, gate == 0, $"{def.Key}: Tor");
            if (gate != 0) Assert.True(Gates.IsFenceGate(gate) && Gates.ItemOf(gate) == gate && Fences.KindOf(gate) == Fences.KindOf(id) && Fences.WoodOf(gate) == Fences.WoodOf(id), $"{def.Key}: sein Tor ist aus demselben Holz");
        }
        Assert.True(Fences.All.Select(Fences.GateOf).Where(g => g != 0).SequenceEqual(Fences.AllGates), "Zäune und Tore in derselben Reihenfolge");
        ushort ebony = Trees.All.First(t => BlockRegistry.Get(t.Log).Key.Contains("ebony")).Planks, purple = Trees.All.First(t => BlockRegistry.Get(t.Log).Key.Contains("purple")).Planks;
        Assert.True(Trees.AllPlanks.Skip(Fences.RoughWoods).SequenceEqual([ebony, purple]), "aus Ebenholz und Purpurherz gibt es keinen groben Zaun");
        Assert.Equal(51 + StoneFences + 2 * MoreWoods.FenceKinds + 1 + GraveFences + 2 * WireFences, Fences.All.Concat(Fences.AllGates).Select(Name).Distinct().Count(), "jeder heißt anders");
        Assert.True(Name(BlockIds.BoardFence).Contains("Eichenholz") && Name(BlockIds.RoughGate).Contains("Eichenholz"), "Eiche steht vorn");
        foreach (ushort id in new[] { BlockIds.WoodDoor, BlockIds.DryStoneWall, (ushort)(BlockIds.FencesFrom - 1), BlockIds.FencesEnd, BlockIds.FenceGate, BlockIds.Air })
            Assert.True(!Fences.Is(id), $"{id} ist kein Zaun");
    }

    [Test]
    public static void GateStatesGoThereAndBack()
    {
        var seen = new HashSet<ushort>();
        foreach (ushort item in Fences.AllGates)
            for (int facing = 0; facing < 4; facing++)
                foreach (bool open in new[] { false, true })
                    foreach (bool right in new[] { false, true })
                    {
                        ushort id = Gates.FenceGate(facing, open, right, item);
                        var def = BlockRegistry.Get(id);
                        Assert.True(seen.Add(id) && def.Id == id && def.Drop == item && def.Interactable && Gates.IsFenceGate(id) && !Gates.IsHatch(id) && !Gates.IsLift(id), $"{def.Key}: gibt sich selbst her");
                        Assert.True(Gates.ItemOf(id) == item && Gates.Facing(id) == facing && Gates.IsOpen(id) == open && Gates.HangsRight(id) == right, $"{def.Key}: Zustand");
                        Assert.Equal(Gates.FenceGate(facing, !open, right, item), Gates.With(id, !open), $"{def.Key}: umgeschaltet");
                        Assert.Equal(!open, def.Solid, $"{def.Key}: offen hält es niemanden auf");
                        Assert.Equal(open ? 0 : 1, Gates.SolidBoxes(id).Count, $"{def.Key}: Körper");
                        Assert.True((Gates.HingeSide(id) + 2 & 3) == Gates.LatchSide(id) && (Gates.HingeSide(id) + facing & 1) == 1, $"{def.Key}: Angel und Schließseite gegenüber, quer zur Richtung");
                        Assert.Equal(!open, Gates.HoldsAnimals(id), $"{def.Key}: hält Tiere auf");
                    }
        Assert.True(seen.SetEquals(GateIds), "jede Kennung genau einmal");
    }

    // ---------------- Verbinden ----------------

    [Test]
    public static void EveryFenceJoinsTheOthersGatesDoorsAndWalls()
    {
        foreach (ushort fence in Fences.All)
        {
            foreach (int dir in new[] { 0, 1, 4, 5 })
            {
                foreach (ushort other in Fences.All) Assert.True(BlockRegistry.PipeConnects(fence, other, dir), $"{Name(fence)} und {Name(other)}");
                Assert.True(BlockRegistry.PipeConnects(fence, BlockIds.Stone, dir) && BlockRegistry.PipeConnects(fence, BlockIds.WoodDoor, dir) && !BlockRegistry.PipeConnects(fence, BlockIds.Air, dir)
                            && !BlockRegistry.PipeConnects(fence, BlockIds.Torch, dir), $"{Name(fence)}: Mauer und Tür ja, Luft und Fackel nein");
                foreach (ushort gate in Fences.AllGates)
                    for (int facing = 0; facing < 4; facing++)
                        Assert.Equal((facing & 1) == 0 == dir < 2, BlockRegistry.PipeConnects(fence, Gates.FenceGate(facing, false, item: gate), dir), $"{Name(fence)} und {Name(gate)}: nur am Pfosten");
            }
        }
        // Übereinander: Der Steinzaun läuft nur in einen Steinzaun weiter, sonst liegen seine Decksteine obenauf
        Assert.True(BlockRegistry.PipeConnects(BlockIds.StoneFence, BlockIds.StoneFence, 2) && !BlockRegistry.PipeConnects(BlockIds.StoneFence, BlockIds.BoardFence, 2)
                    && !BlockRegistry.PipeConnects(BlockIds.StoneFence, BlockIds.Stone, 2) && !BlockRegistry.PipeConnects(BlockIds.StoneFence, BlockIds.Air, 2), "Steinzaun nach oben");
    }

    [Test]
    public static void EveryShapeStaysInItsBlockAndStandsOnTheGround()
    {
        // Ragt etwas über den Block hinaus? In die Richtung front (wohin ein Tor aufschwingt) zählt es für sich
        (float Low, float High, float Out, float Front) Span(ushort id, int mask, int front = -1)
        {
            var m = new MeshData();
            Models.Emit(m, Models.Connected(id, mask), 0, 0, 0, 1, 0);
            Assert.True(m.VertexCount > 0, $"{BlockRegistry.Get(id).Key}/{mask}: hat eine Form");
            float low = 9, high = -9, off = 0, ahead = 0;
            for (int v = 0; v < m.VertexCount; v++)
            {
                float x = m.Positions[v * 3], y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
                (low, high) = (MathF.Min(low, y), MathF.Max(high, y));
                float[] past = [-z, x - 1, z - 1, -x]; // Norden, Osten, Süden, Westen
                for (int side = 0; side < 4; side++)
                    if (side == front) ahead = MathF.Max(ahead, past[side]);
                    else off = MathF.Max(off, past[side]);
            }
            return (low, high, off, ahead);
        }
        foreach (ushort id in Fences.All.Where(id => id != BlockIds.WattleFence))
            foreach (int look in Fences.LookAt(id, 0, 0, 0) >= 0 && (Fences.KindOf(id) == FenceKind.Stone || id is >= BlockIds.RoughFence and < BlockIds.BambooFence) ? new[] { 0, 1, 2, 3 } : [0])
                for (int mask = 0; mask < 64; mask++)
                {
                    var (low, high, off, _) = Span(id, mask | look << 6);
                    // Die schrägen Stangen des groben Zauns ragen mit einer Ecke bis 0,1 Pixel (0,0061 Blöcke) in den Nachbarn, damit dort kein Spalt bleibt
                    float past = Fences.KindOf(id) == FenceKind.Rough ? 0.0065f : 0.001f;
                    Assert.True(off < past && low is > -0.001f and < 0.001f && high is > 0.85f and < 1.001f, $"{Name(id)} Maske {mask}, Spielart {look}: {low:0.000} bis {high:0.000}, {off:0.000} hinaus");
                }
        foreach (ushort id in GateIds)
            for (int mask = 0; mask < 64; mask++)
            {
                var (low, high, off, ahead) = Span(id, mask, Gates.Facing(id));
                // Runde Pfosten und Seilschlingen stehen bis einen halben Pixel vor; ein offener Flügel ragt nach vorn hinaus, der breitere eines Doppeltors weiter
                Assert.True(off < 0.5f / 16 && ahead < (!Gates.IsOpen(id) ? 0.001f : mask == 0 ? 3 / 16f : 6 / 16f) && low > -0.001f && high < 1.001f,
                    $"{BlockRegistry.Get(id).Key} Maske {mask}: {low:0.000} bis {high:0.000}, {off:0.000} zur Seite und {ahead:0.000} nach vorn hinaus");
            }
        // Steinzäune übereinander: Unter dem nächsten liegt kein Deckstein, die Mauer geht durch
        float Crown(int mask) => Models.Connected(BlockIds.StoneFence, mask).Where(b => b.Tile != BlockRegistry.TileDryStoneWall).Select(b => b.Y1).DefaultIfEmpty(0).Max();
        Assert.True(Crown(0b000011) > 13 && Crown(0b000111) == 0 && Models.Connected(BlockIds.StoneFence, 0b000111).Max(b => b.Y1) == 16, "Decksteine nur obenauf");
    }

    // ---------------- Körper ----------------

    /// <summary>Was quer im Weg steht, jeweils in der Reihe z = 0: jeder Zaun, jedes geschlossene Tor und ein Doppeltor.</summary>
    private static IEnumerable<(string What, Func<int, ushort> At)> Barriers()
    {
        foreach (ushort fence in Kinds)
        {
            yield return (Name(fence), _ => fence);
            if (Fences.GateOf(fence) is var gate && gate == 0) continue;
            yield return ($"{Name(gate)} im Zaun", x => x == 0 ? Gates.FenceGate(0, false, item: gate) : fence);
            yield return ($"{Name(gate)} doppelt", x => x is 0 or 1 ? Gates.FenceGate(0, false, right: x == 1, gate) : fence);
        }
    }

    [Test]
    public static void NobodyLeapsOverAFence()
    {
        foreach (var (what, at) in Barriers())
        {
            var w = Ground();
            for (int x = -8; x <= 8; x++) w.Set(x, 0, 0, at(x));
            foreach (double start in new[] { 0.5, 0.95, 1.4 })
                foreach (double from in new[] { 3.0, 0.5 })
                {
                    double side = from; // einmal mit Anlauf, einmal dicht davor
                    while (PlayerBody.Collides(w, new Vec3d(start, 0, side))) side += 0.01;
                    var body = new PlayerBody { Position = new Vec3d(start, 0, side) }; // Blick nach Norden, zum Zaun
                    double lowest = side, highest = 0;
                    for (int i = 0; i < 5 / Dt; i++)
                    {
                        body.Step(w, Leaping, Dt);
                        (lowest, highest) = (System.Math.Min(lowest, body.Position.Z), System.Math.Max(highest, body.Position.Y));
                    }
                    Assert.True(lowest > 0.5 && highest is > 1 and < 1.5, $"{what}: springt bis {highest:0.00}, kommt bis {lowest:0.00}");
                }
            foreach (var kind in new[] { EntityKind.Sheep, EntityKind.Goat, EntityKind.Pig, EntityKind.Chicken, EntityKind.Wolf, EntityKind.Deer })
            {
                var def = Creatures.Get(kind);
                foreach (double start in new[] { 0.5, 1.0 })
                {
                    var body = new EntityBody(def.HalfWidth, def.Height) { TallFences = true, Position = new Vec3d(start, 0, 3) };
                    for (int i = 0; i < 5 / Dt; i++) body.Step(w, 0, -1, def.RunSpeed, jump: body.Blocked, Dt);
                    Assert.True(body.Position.Z - def.HalfWidth > 0.99, $"{what}: {def.Name} bleibt vor dem Block ({body.Position.Z:0.00})");
                }
            }
        }
    }

    [Test]
    public static void WhoFallsOnAFenceSlidesOff()
    {
        foreach (var (what, at) in Barriers())
            foreach (double x in new[] { 0.5, 1.0, 1.5 })
                foreach (double z in new[] { 0.3, 0.5, 0.62, 0.9 })
                {
                    var w = Ground();
                    for (int k = -8; k <= 8; k++) w.Set(k, 0, 0, at(k));
                    var body = new PlayerBody { Position = new Vec3d(x, 3, z) };
                    Run(w, body, Idle, 1.6);
                    Assert.True(body.Position.Y < 0.02 && body.OnGround && !PlayerBody.Collides(w, body.Position), $"{what} aus ({x}, {z}): steht unten ({body.Position.X:0.00}, {body.Position.Y:0.00}, {body.Position.Z:0.00})");
                }
        // Zwischen Mauern eingeklemmt gibt es keine Seite: dann bleibt man stehen, statt zu hüpfen
        var pit = Ground();
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
            if (x != 0 || z != 0)
                for (int y = 0; y < 4; y++) pit.Set(x, y, z, BlockIds.Stone);
        pit.Set(0, 0, 0, BlockIds.BoardFence);
        var stuck = new PlayerBody { Position = new Vec3d(0.5, 3, 0.5) };
        Run(pit, stuck, Idle, 2);
        Assert.True(System.Math.Abs(stuck.Position.Y - 1) < 0.01 && stuck.OnGround, "im engen Schacht steht man auf dem Pfosten");
        // Liegt ein Block auf dem Zaun, geht man darauf wie sonst
        var bridge = Ground();
        for (int x = -8; x <= 8; x++) { bridge.Set(x, 0, 0, BlockIds.BoardFence); bridge.Set(x, 1, 0, BlockIds.Stone); }
        var up = new PlayerBody { Position = new Vec3d(0.5, 4, 0.5) };
        Run(bridge, up, Idle, 1.5);
        Assert.True(System.Math.Abs(up.Position.Y - 2) < 0.01 && up.OnGround, "auf dem Block darüber steht man");
    }

    [Test]
    public static void TheBodyIsNarrowForPeople()
    {
        // Man kommt bis an die Latten heran und zwischen einem freien Pfosten und der Wand hindurch
        var w = Ground();
        for (int x = -8; x <= 8; x++) w.Set(x, 0, 0, BlockIds.BoardFence);
        var body = new PlayerBody { Position = new Vec3d(1.0, 0, 3) };
        Run(w, body, new(1, 0, false, false, false), 2);
        Assert.True(System.Math.Abs(body.Position.Z - (9 / 16.0 + PlayerBody.HalfWidth)) < 0.02, $"steht an den Latten: {body.Position.Z:0.000}");
        // Offene Tore haben keinen Körper
        foreach (ushort gate in Fences.AllGates)
        {
            for (int facing = 0; facing < 4; facing++)
                foreach (bool right in new[] { false, true })
                {
                    ushort open = Gates.FenceGate(facing, true, right, gate);
                    Assert.True(!Gates.Blocks(open) && !BlockRegistry.IsSolid(open), $"{Name(gate)}: offen kein Körper");
                }
            w.Set(0, 0, 0, Gates.FenceGate(0, true, item: gate));
            var walker = new PlayerBody { Position = new Vec3d(0.5, 0, 3) };
            Run(w, walker, new(1, 0, false, false, false), 2);
            Assert.True(walker.Position.Z < -1, $"{Name(gate)}: offen geht man hindurch");
        }
    }

    [Test]
    public static void PlacingCountsTheNarrowBody()
    {
        var w = Ground();
        var p = new BlockPos(0, 0, 0);
        Assert.True(Fences.WouldTouch(w, p, BlockIds.BoardFence, new Vec3d(0.5, 0, 0.5)), "nicht auf einen Spieler");
        Assert.True(!Fences.WouldTouch(w, p, BlockIds.BoardFence, new Vec3d(0.5, 0, 0.95)), "dicht davor schon");
        w.Set(2, 0, 0, BlockIds.BoardFence);
        // In der Lücke zwischen beiden steht jemand: Der neue Block gäbe dem Zaun daneben ein Feld durch ihn hindurch
        var gap = new Vec3d(1.96, 0, 0.5);
        Assert.True(!PlayerBody.Collides(w, gap) && Fences.WouldTouch(w, new BlockPos(1, 0, 0), BlockIds.BoardFence, gap), "auch nicht mit dem neuen Feld des Nachbarn");
        Assert.True(!Fences.WouldTouch(w, new BlockPos(1, 0, 0), BlockIds.BoardFence, new Vec3d(1.96, 0, 1.2)), "daneben ja");
        foreach (ushort gate in Fences.AllGates) Assert.True(Fences.WouldTouch(w, p, gate, new Vec3d(0.5, 0, 0.5)) && !Fences.WouldTouch(w, p, Gates.With(gate, true), new Vec3d(0.5, 0, 0.5)), $"{Name(gate)}: nur geschlossen");
    }

    [Test]
    public static void TheEyeHitsOnlyTheWood()
    {
        static BlockPos? Look(Blocks w, double x, double y) => VoxelRaycast.Cast(w, new Vec3d(x, y, 3), new Vec3d(0, 0, -1), 10, VoxelRaycast.IsSelectable)?.Block;
        BlockPos fenceAt = new(0, 0, 0), behind = new(0, 0, -4);
        foreach (ushort fence in Kinds)
        {
            var w = Ground();
            w.Set(0, 0, 0, fence);
            w.Set(0, 0, -4, BlockIds.Stone);
            Assert.True(Look(w, 0.5, 0.5) == fenceAt && Look(w, 0.1, 0.5) == behind && Look(w, 0.9, 0.5) == behind, $"{Name(fence)} allein: nur der Pfosten");
            w.Set(1, 0, 0, fence);
            Assert.True(Look(w, 0.9, 0.55) == fenceAt && Look(w, 0.1, 0.5) == behind, $"{Name(fence)}: das Feld zum Nachbarn");
            if (Fences.GateOf(fence) is var gate && gate == 0) continue;
            foreach (bool right in new[] { false, true })
            {
                w.Set(0, 0, 0, Gates.FenceGate(0, false, right, gate));
                Assert.True(Look(w, 0.5, 0.55) == fenceAt, $"{Name(gate)}: der Flügel");
                w.Set(0, 0, 0, Gates.FenceGate(0, true, right, gate));
                Assert.True(Look(w, 0.5, 0.55) == behind && Look(w, 0.1, 0.55) == fenceAt && Look(w, 0.9, 0.55) == fenceAt, $"{Name(gate)} offen: an beiden Seiten der Pfosten, in der Mitte nichts");
            }
        }
        // Zwischen den Stangen des groben Zauns und seines Tors sieht man hindurch, dort hält er trotzdem auf
        var rough = Ground();
        rough.Set(0, 0, 0, BlockIds.RoughFence);
        rough.Set(1, 0, 0, BlockIds.RoughFence);
        rough.Set(0, 0, -4, BlockIds.Stone);
        double rail = 3.5 / 16, slot = 6.0 / 16;
        Assert.True(Look(rough, 0.9, rail) == fenceAt && Look(rough, 0.9, slot) == behind, "Zaun: Stange und Lücke");
        rough.Set(0, 0, 0, BlockIds.RoughGate);
        Assert.True(Look(rough, 0.5, rail) == fenceAt && Look(rough, 0.5, slot) == behind, "Tor: Stange und Lücke");
        Assert.True(PlayerBody.Collides(rough, new Vec3d(0.5, 0.35, 0.5)), "ein Körper kommt nicht hindurch");
    }

    // ---------------- Tore setzen ----------------

    [Test]
    public static void TwoGatesBecomeADoubleGate()
    {
        foreach (ushort item in Fences.AllGates)
            for (int look = 0; look < 4; look++)
                foreach (int side in new[] { 1, 3 }) // rechts und links vom ersten
                {
                    var w = Ground();
                    var p = new BlockPos(0, 0, 0);
                    ushort first = Gates.Place(w, p, item, look, Top);
                    Assert.Equal(Gates.FenceGate(look, false, false, item), first, "allein: quer zum Blick, Angel links");
                    w.Map[p] = first;
                    Assert.True(Gates.PartnerOf(w, p, first) is null, "noch allein");
                    var (dx, dz) = Facings.Dir(look + side & 3);
                    var q = p.Offset(dx, 0, dz);
                    ushort second = Gates.Place(w, q, item, look, Top);
                    if (Gates.Rehung(w, q, second) is { } hung) w.Map[hung.At] = hung.Id;
                    w.Map[q] = second;
                    Assert.True(Gates.PartnerOf(w, p, w.Map[p]) == q && Gates.PartnerOf(w, q, second) == p, $"{Name(item)}, Blick {look}, Seite {side}: ein Doppeltor");
                    Assert.True(Gates.HingeSide(second) == (look + side & 3) && Gates.HingeSide(w.Map[p]) == (look + side + 2 & 3), "die Angeln außen");
                    // Die Flügel stoßen in der Mitte aneinander: Dort trifft der Blick kein Pfostenstück, das vorsteht
                    var frame = Gates.Frame(w, p, w.Map[p]);
                    Assert.True(Gates.HitBoxes(w, p, w.Map[p]).Count < Gates.HitBoxes(new Blocks(), p, w.Map[p]).Count && frame.X1 - frame.X0 + frame.Z1 - frame.Z0 == 20, "ohne Mittelpfosten, bis an den Rand");
                    // Ein drittes daneben ist wieder ein eigenes Tor
                    var r = q.Offset(dx, 0, dz);
                    ushort third = Gates.Place(w, r, item, look, Top);
                    Assert.True(Gates.Rehung(w, r, third) is null, "das Doppeltor bleibt, wie es ist");
                    w.Map[r] = third;
                    Assert.True(Gates.PartnerOf(w, r, third) is null && Gates.PartnerOf(w, q, second) == p, "das dritte steht für sich");
                }
        // Andere Art oder Richtung: kein Paar
        var other = Ground();
        other.Set(0, 0, 0, Gates.FenceGate(0, false, false, BlockIds.BoardGate));
        ushort beside = Gates.Place(other, new BlockPos(1, 0, 0), BlockIds.BambooGate, 0, Top);
        Assert.True(!Gates.Pairs(other.GetBlock(0, 0, 0), beside) && Gates.Rehung(other, new BlockPos(1, 0, 0), beside) is null, "zwei Arten geben kein Doppeltor");
        // Neben einem offenen Tor steht auch das neue offen, damit beide gleich stehen
        other.Set(0, 0, 0, Gates.FenceGate(2, true, false, BlockIds.BoardGate));
        ushort joined = Gates.Place(other, new BlockPos(1, 0, 0), BlockIds.BoardGate, 0, Top);
        Assert.True(Gates.IsOpen(joined) && Gates.Facing(joined) == 2, "gleich weit offen und in dieselbe Richtung");
    }

    [Test]
    public static void TheHingeSitsAtTheFence()
    {
        var p = new BlockPos(0, 0, 0);
        ushort With(int look, params (int X, int Z, ushort Id)[] near)
        {
            var w = Ground();
            foreach (var (x, z, id) in near) w.Set(x, 0, z, id);
            return Gates.Place(w, p, BlockIds.BoardGate, look, Top);
        }
        Assert.Equal(1, Gates.HingeSide(With(0, (1, 0, BlockIds.IronFence))), "Zaun im Osten: dort die Angel");
        Assert.Equal(3, Gates.HingeSide(With(0, (-1, 0, BlockIds.IronFence))), "Zaun im Westen: dort");
        Assert.Equal(1, Gates.HingeSide(With(0, (1, 0, BlockIds.StoneFence), (-1, 0, BlockIds.Stone))), "Zaun geht vor Mauer");
        Assert.Equal(1, Gates.HingeSide(With(0, (1, 0, BlockIds.Stone))), "Mauer im Osten: dort die Angel");
        Assert.Equal(3, Gates.HingeSide(With(0, (1, 0, BlockIds.WattleFence), (-1, 0, BlockIds.BoardFence))), "auf beiden Seiten gleich: links");
        ushort turned = With(1, (1, 0, BlockIds.WattleFence), (-1, 0, BlockIds.BoardFence));
        Assert.True((Gates.Facing(turned) & 1) == 0, "zwischen Zäunen steht es in ihrer Reihe, auch wenn man anders schaut");
    }

    // ---------------- Rezepte, Liste und Lexikon ----------------

    private static ItemStack[] Grid(params (int Slot, ushort Id)[] parts)
    {
        var grid = new ItemStack[Recipes.GridSize];
        foreach (var (slot, id) in parts) grid[slot] = new ItemStack(id, 1);
        return grid;
    }

    private static readonly ushort Axe = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Axe }).Id, Knife = ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Knife }).Id;

    private static ItemStack Made(string rows, params (char Letter, ushort Id)[] legend)
    {
        var flat = rows.Split('/').SelectMany((row, r) => row.Select((c, i) => (Slot: r * 3 + i, c))).Where(x => x.c != '_');
        return Recipes.Match(Grid([.. flat.Select(x => (x.Slot, legend.First(l => l.Letter == x.c).Id))]))?.Output ?? ItemStack.Empty;
    }

    [Test]
    public static void EveryFenceIsMadeOfItsOwnWood()
    {
        const ushort stick = ItemIds.Stick;
        for (int w = 0; w < Fences.BoardWoods; w++)
        {
            ushort board = (ushort)(ItemIds.Board0 + w), fence = (ushort)(BlockIds.BoardFence + w);
            Assert.Equal(new ItemStack(fence, 8), Made("BSB/BSB", ('B', board), ('S', stick)), Name(fence));
            Assert.Equal(new ItemStack(Fences.GateOf(fence), 1), Made("SBS/SBS", ('B', board), ('S', stick)), Name(Fences.GateOf(fence)));
            Assert.Equal(Boards.BlockOf(board), Trees.AllPlanks.ElementAt(Fences.WoodOf(fence)), $"{Name(fence)}: aus {Name(board)}");
            if (w >= Fences.RoughWoods) { Assert.True(Made("AL_/LSL", ('A', Axe), ('L', Fences.LogOf(w)), ('S', stick)).IsEmpty, $"{Name(Fences.LogOf(w))}: kein grober Zaun"); continue; }
            ushort rough = (ushort)(BlockIds.RoughFence + w), log = Fences.LogOf(w);
            Assert.Equal(new ItemStack(rough, 8), Made("AS_/LSL", ('A', Axe), ('L', log), ('S', stick)), Name(rough));
            Assert.Equal(new ItemStack(Fences.GateOf(rough), 2), Made("ALS/LSL/SLS", ('A', Axe), ('L', log), ('S', stick)), Name(Fences.GateOf(rough)));
        }
        Assert.True(!Fences.IsPart(Made("BSC/BSC", ('B', ItemIds.Board0), ('C', (ushort)(ItemIds.Board0 + 1)), ('S', stick)).Id), "ein Zaun ist aus einer Holzart");
        Assert.Equal(new ItemStack(BlockIds.StoragePipe, 4), Made("BBB/BSS", ('B', ItemIds.Board0), ('S', stick)), "dieselben Teile anders gelegt geben weiter Lagerleitungen");
        ushort cane = ItemIds.BambooStakes, iron = ItemIds.IronPlate, nails = Nails.Of(Metal.Iron);
        Assert.Equal(new ItemStack(BlockIds.BambooFence, 8), Made("BBB/BBB", ('B', cane)), "Bambuszaun");
        Assert.Equal(new ItemStack(BlockIds.BambooGate, 1), Made("SBS/SBS", ('B', cane), ('S', stick)), "Bambustor");
        Assert.Equal(new ItemStack(BlockIds.StoneFence, 1), Made("BBB/BBB", ('B', ItemIds.StoneChunk)), "Steinzaun");
        Assert.Equal(new ItemStack(BlockIds.IronFence, 8), Made("BNB/BNB", ('B', iron), ('N', nails)), "Eisenzaun");
        Assert.Equal(new ItemStack(BlockIds.IronGate, 1), Made("NBN/NBN", ('B', iron), ('N', nails)), "Eisentor");
        Assert.Equal(new ItemStack(BlockIds.FenceGate, 1), Made("KS_/SS_", ('K', Knife), ('S', stick)), "Flechtzauntor");
        Assert.Equal(new ItemStack(BlockIds.WattleFence, 5), Made("SKS/SSS", ('K', Knife), ('S', stick)), "Flechtzaun wie bisher");
        // Die Nummern gehören den Zäunen allein, und jeder hat genau ein Rezept
        var mine = Recipes.All.Where(r => r.Id is >= 3930 and < 4000).ToList();
        Assert.True(mine.Count == 49 && mine.All(r => Fences.IsPart(r.Output.Id) && r.Exact) && Recipes.All.Select(r => r.Id).Distinct().Count() == Recipes.All.Count(), "Nummern 3930–3999");
        foreach (ushort id in Fences.All.Concat(Fences.AllGates)) Assert.Equal(1, Recipes.All.Count(r => r.Output.Id == id), $"{Name(id)}: ein Rezept");
    }

    [Test]
    public static void IronCostsAsMuchAsInOtherIronwork()
    {
        double plate = Forging.All.First(r => r.Output.Id == ItemIds.IronPlate).Ingots, nails = 1.0 / Nails.PerIngot;
        double Ingots(ushort made)
        {
            var r = Recipes.All.First(r => r.Output.Id == made);
            return Enumerable.Range(0, r.Inputs.Length).Sum(i => r.Amount(i) * (r.Inputs[i] == ItemIds.IronPlate ? plate : Nails.Is(r.Inputs[i]) ? nails : 0)) / r.Output.Count;
        }
        Assert.True(System.Math.Abs(Ingots(BlockIds.IronFence) - Ingots(BlockIds.Portcullis)) < 0.1, $"ein Zaun kostet {Ingots(BlockIds.IronFence)} Barren, ein Block Fallgatter {Ingots(BlockIds.Portcullis)}");
        Assert.True(Ingots(BlockIds.IronGate) >= Ingots(BlockIds.IronHatch) && Ingots(BlockIds.IronGate) < Ingots(BlockIds.IronDoor) / 2, $"das Tor {Ingots(BlockIds.IronGate)}, die Falltür {Ingots(BlockIds.IronHatch)}, die Tür {Ingots(BlockIds.IronDoor)}");
    }

    [Test]
    public static void TheSearchFindsFencesAndGates()
    {
        ushort[] gates = [BlockIds.FenceGate, BlockIds.BoardGate, BlockIds.RoughGate, BlockIds.BambooGate, BlockIds.IronGate], fences = [BlockIds.WattleFence, BlockIds.BoardFence, BlockIds.RoughFence, BlockIds.BambooFence, BlockIds.StoneFence, BlockIds.IronFence];
        HashSet<ushort> Hits(string words) => [.. ItemCatalog.Find(words).Select(d => d.Id)];
        foreach (string words in new[] { "Zaun", "Tor", "Zauntor", "Gatter", "zauntor", "gatter" }) Assert.True(gates.All(Hits(words).Contains), $"„{words}“ findet alle fünf Zauntore");
        Assert.True(fences.All(Hits("Zaun").Contains), "„Zaun“ findet alle sechs Zäune");
        Assert.True(Hits("Trockenmauer").Contains(BlockIds.StoneFence) && Hits("Tor").Contains(BlockIds.Portcullis) && Hits("Tor").Contains(BlockIds.RollGate), "Steinzaun und Hubtore auch unter dem anderen Wort");
        // Ein Eintrag je Bauart, darunter alle Hölzer
        Assert.Equal(12 + WireFences, ItemCatalog.Listed.Count(d => Fences.IsPart(d.Id)), "sieben Zäune und fünf Tore in der Liste, dazu je vier aus Draht (Holz- und Stahlpfosten zusammen)");
        foreach (ushort id in Fences.All.Concat(Fences.AllGates))
        {
            ushort entry = ItemCatalog.EntryOf(id);
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == entry), $"{Name(id)}: steht in der Liste");
            if (entry != id) Assert.True(ItemCatalog.Family(entry).Contains(id), $"{Name(id)}: bei seinen Geschwistern");
            Assert.True(ItemCatalog.Source(id).Length > 20, $"{Name(id)}: Kurztext");
        }
        foreach (ushort id in GateIds) Assert.Equal(ItemCatalog.EntryOf(Gates.ItemOf(id)), ItemCatalog.EntryOf(id), "jeder Zustand gehört zu seinem Tor");
        Assert.Equal(Fences.BoardWoods + MoreWoods.FenceKinds, ItemCatalog.Family(BlockIds.BoardGate).Count(), "zwölf Hölzer, alte und uralte Bretter");
        Assert.Equal(Fences.RoughWoods, ItemCatalog.Family(BlockIds.RoughFence).Count(), "zehn Hölzer");
        // Im Lexikon genauso
        foreach (string words in new[] { "Zauntor", "Gatter", "Flechtzaun", "Bretterzaun", "Birkenholz Zaun" })
            Assert.True(Lexicon.Search(words).Any(p => p.Id == "guide:bauen" || p.About.Any(Fences.IsPart)), $"Lexikon: „{words}“");
    }

    [Test]
    public static void OnlyWattleTakesDaubAndNothingHangsOnFences()
    {
        ushort hanging = Lamps.Kinds.First(k => k.Ceiling).First;
        foreach (ushort fence in Fences.All)
        {
            var w = new Blocks();
            w.Set(0, 5, 0, fence);
            for (int facing = 0; facing < 4; facing++)
            {
                var (dx, dz) = Facings.Dir(facing);
                Assert.True(!Lamps.Holds(w, new BlockPos(-dx, 5, -dz), Lamps.WallTorch(BlockIds.Torch, facing)), $"{Name(fence)}: keine Wand für eine Fackel");
            }
            Assert.Equal(Lamps.Place(Hanging(BlockIds.WattleFence), new BlockPos(0, 4, 0), hanging, 0, 3, false) is null, Lamps.Place(Hanging(fence), new BlockPos(0, 4, 0), hanging, 0, 3, false) is null, $"{Name(fence)}: Lampe darunter wie beim Flechtzaun");
            Assert.True(Rooms.IsWall(fence), $"{Name(fence)}: schließt Räume wie der Flechtzaun");
        }
        static Blocks Hanging(ushort id)
        {
            var w = new Blocks();
            w.Set(0, 5, 0, id);
            return w;
        }
    }

    /// <summary>In Ruinen stehen nur Flechtzäune: Sie bleiben, wie sie vor den neuen Zäunen waren.</summary>
    [Test]
    public static void RuinsKeepTheirWattle()
    {
        int wattle = 0;
        foreach (var def in StructureRegistry.All)
        {
            var gen = new TerrainGenerator(4711);
            for (int rot = 0; rot < 4; rot++)
                foreach (ushort id in StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 400, WorldConstants.WorldCenter + 300, rot).Build().Blocks.Values)
                {
                    Assert.True(id == BlockIds.WattleFence || !Fences.IsPart(id), $"{def.Key}: {BlockRegistry.Get(id).Name}");
                    if (id == BlockIds.WattleFence) wattle++;
                }
        }
        Assert.True(wattle > 100, "Flechtzäune gibt es dort");
    }

    // ---------------- Im Spiel ----------------

    private static void Move(Rig rig, double x, double y, double z, float yaw = 0) => rig.Client.SendMove(new Vec3d(rig.O.X + x, rig.O.Y + y, rig.O.Z + z), yaw, 0);

    private static void Stays(Rig rig, Func<bool> what, string message, double seconds = 0.6)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            rig.Pump();
            Assert.True(what(), message);
            Thread.Sleep(10);
        }
    }

    [Test]
    public static void ADoubleGateMovesTogether()
    {
        using var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(0, 6) from z in Enumerable.Range(-3, 7) select (rig.At(x, -1, z), BlockIds.Stone)]);
        BlockPos left = rig.At(2, 0, 0), right = rig.At(2, 0, 1);
        const ushort item = BlockIds.BoardGate;
        bool Both(bool open) => Gates.IsFenceGate(rig.Block(left)) && Gates.IsFenceGate(rig.Block(right)) && Gates.IsOpen(rig.Block(left)) == open && Gates.IsOpen(rig.Block(right)) == open;

        // Blick nach Osten: Das erste hängt links (Norden). Das zweite kommt links daneben, darum rückt die Angel des ersten nach rechts
        rig.Hold(item, 5);
        rig.Place(right, Top, Gates.FenceGate(1, false, false, item), "das erste, Angel links");
        rig.Place(left, Top, Gates.FenceGate(1, false, false, item), "das zweite, Angel links außen");
        Assert.Eventually(() => rig.Block(right) == Gates.FenceGate(1, false, true, item), rig.Pump, "das erste hängt jetzt rechts");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 3, rig.Pump, "zwei verbraucht");

        foreach (var clicked in new[] { left, right })
        {
            rig.Client.UseBlock(clicked);
            Assert.Eventually(() => Both(true), rig.Pump, "ein Rechtsklick öffnet beide");
            rig.Client.UseBlock(clicked);
            Assert.Eventually(() => Both(false), rig.Pump, "und schließt beide");
        }

        // In einem Flügel steht jemand: Dann schließt keiner von beiden
        rig.Client.UseBlock(left);
        Assert.Eventually(() => Both(true), rig.Pump, "auf");
        int pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(rig.O.X + 2.5, rig.O.Y, rig.O.Z + 1.5));
        rig.Client.UseBlock(left);
        Stays(rig, () => Both(true), "ein Schwein im rechten Flügel hält beide offen", 0.3);
        rig.Server.RemoveCreatureForTest(pig);
        Move(rig, 2.5, 0, 0.5);
        rig.Client.UseBlock(right);
        Stays(rig, () => Both(true), "ein Spieler im linken auch");
        rig.Stand();

        // Hebel: einmal umlegen schaltet jeden Flügel einmal, gleich ob er einen oder beide berührt
        foreach (var lever in new[] { rig.At(3, 0, 1), rig.At(3, 0, 2) })
        {
            rig.Build((lever, BlockIds.Lever), (left, Gates.With(rig.Block(left), false)), (right, Gates.With(rig.Block(right), false)));
            Move(rig, 1.5, 0, 1.5);
            rig.Client.UseBlock(lever);
            Assert.Eventually(() => Both(true), rig.Pump, "Hebel um: beide offen");
            Stays(rig, () => Both(true), "und bleiben es", 0.3);
            rig.Client.UseBlock(lever);
            Assert.Eventually(() => Both(false), rig.Pump, "zurück: beide zu");
            rig.Build((lever, BlockIds.Air));
        }

        // Ein Flügel weg: Der andere geht für sich weiter
        rig.Client.RequestBreak(left);
        Assert.Eventually(() => rig.Block(left) == BlockIds.Air, rig.Pump, "abgebaut");
        rig.Client.UseBlock(right);
        Assert.Eventually(() => Gates.IsOpen(rig.Block(right)), rig.Pump, "der übrige geht noch");
    }

    [Test]
    public static void TheDriveOpensBothWingsOnce()
    {
        using var rig = new Rig();
        Move(rig, 1, 0, 9);
        BlockPos left = rig.At(0), right = rig.At(1), drive = rig.At(-1, 0, 1), battery = rig.At(-1, 0, 2);
        rig.Build((left, Gates.FenceGate(0, false, false, BlockIds.IronGate)), (right, Gates.FenceGate(0, false, true, BlockIds.IronGate)), (rig.At(-1), BlockIds.IronFence), (rig.At(2), BlockIds.IronFence),
            (rig.At(-2, 0, 1), BlockIds.Stone), (drive, Facings.Make(BlockIds.DoorDrive, 3)), (battery, BlockIds.Battery));
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => Electrics.IsOn(rig.Block(drive)), rig.Pump, "Antrieb hat Strom");
        bool Both(bool open) => Gates.IsOpen(rig.Block(left)) == open && Gates.IsOpen(rig.Block(right)) == open;
        Stays(rig, () => Both(false), "niemand da: zu");
        Move(rig, 1.5, 0, 2.5); // vor dem Flügel, den der Antrieb nicht berührt
        Assert.Eventually(() => Both(true), rig.Pump, "beide auf", 3000);
        Move(rig, 1.5, 0, 0.5);
        Stays(rig, () => Both(true), "wer in einem Flügel steht, hält beide offen", 1.5);
        Move(rig, 1, 0, -7);
        Assert.Eventually(() => Both(false), rig.Pump, "beide zu", 5000);
    }

    [Test]
    public static void PlacingBesideYourselfAndNotOnYourself()
    {
        using var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-1, 6) from z in Enumerable.Range(-2, 5) select (rig.At(x, -1, z), BlockIds.Stone)]);
        rig.Hold(BlockIds.RoughFence, 4);
        Move(rig, 1.05, 0, 0.5, LookEast); // der Körper ragt in den Block daneben, aber nicht in seinen Pfosten
        rig.Place(rig.At(1), Top, BlockIds.RoughFence, "dicht vor den Füßen steht ein Zaun");
        Move(rig, 3.5, 0, 0.5, LookEast);
        rig.Client.RequestPlace(rig.At(3), Top);
        Stays(rig, () => rig.Block(rig.At(3)) == BlockIds.Air, "nicht durch den Spieler hindurch");
        Assert.Equal(3, rig.Client.Inventory[0].Count, "nur einer verbraucht");
        int before = rig.Settled(BlockIds.RoughFence);
        rig.Client.RequestBreak(rig.At(1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(before + 1, rig.Settled(BlockIds.RoughFence), "gibt sich selbst her");
    }

    private const float LookEast = -MathF.PI / 2;
}
