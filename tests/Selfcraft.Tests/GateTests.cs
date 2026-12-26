using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Falltüren, Gatter und Hubtore: Kennungen, Setzen, Zusammenstöße, Bewegung des Hubtors, Hand, Hebel und Türantrieb.</summary>
public static class GateTests
{
    // angeklickte Seiten des Nachbarn (PowerNet.Dirs)
    private const int EastSide = 0, WestSide = 1, Top = 2, Under = 3, SouthSide = 4, NorthSide = 5, NoFace = -1;

    private const double Dt = 1.0 / 60;

    private static readonly ushort[] Hatches = [BlockIds.WoodHatch, BlockIds.IronHatch];
    private static readonly ushort[] Lifts = [BlockIds.Portcullis, BlockIds.RollGate];

    private static IEnumerable<ushort> AllIds => Enumerable.Range(BlockIds.GatesFrom, BlockIds.GatesEnd - BlockIds.GatesFrom).Select(i => (ushort)i);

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

    /// <summary>Hubtor, <paramref name="width"/> breit ab x = 0 in der Ebene z = 0 (Achse X).</summary>
    private static (BlockPos, ushort)[] Lift(BlockPos o, ushort item, int width, int height, int openRows = 0) =>
    [
        .. from y in Enumerable.Range(0, height)
           from x in Enumerable.Range(0, width)
           select (o.Offset(x, y, 0), Gates.Lift(item, 0, y < openRows, y == height - 1)),
    ];

    private static void Run(Blocks w, PlayerBody body, MoveInput input, double seconds)
    {
        for (int i = 0; i < seconds / Dt; i++) body.Step(w, input, Dt);
    }

    private static readonly MoveInput Forward = new(1, 0, false, false, false), Idle = new(0, 0, false, false, false), Sneaking = new(0, 0, false, false, true);

    // ---------------- Regeln ----------------

    [Test]
    public static void IdsGoThereAndBack()
    {
        Assert.Equal(BlockIds.OverheadEnd, BlockIds.GatesFrom, "gleich hinter der Freileitung");
        Assert.Equal(56, BlockIds.GatesEnd - BlockIds.GatesFrom, "zwei Falltüren, das Flechtzauntor mit der Angel links, zwei Hubtore");
        var seen = new HashSet<ushort>();
        foreach (ushort hatch in Hatches)
            for (int facing = 0; facing < 4; facing++)
                foreach (bool open in new[] { false, true })
                    foreach (bool high in new[] { false, true })
                    {
                        ushort id = Gates.Hatch(hatch, facing, open, high);
                        Assert.True(seen.Add(id) && Gates.IsHatch(id) && Gates.ItemOf(id) == hatch && Gates.Facing(id) == facing && Gates.IsOpen(id) == open && Gates.IsHigh(id) == high
                                    && Gates.With(id, !open) == Gates.Hatch(hatch, facing, !open, high), $"Falltür {id}");
                    }
        for (int facing = 0; facing < 4; facing++)
            foreach (bool open in new[] { false, true })
            {
                ushort id = Gates.FenceGate(facing, open);
                Assert.True(seen.Add(id) && Gates.IsFenceGate(id) && Gates.ItemOf(id) == BlockIds.FenceGate && Gates.Facing(id) == facing && Gates.IsOpen(id) == open
                            && Gates.With(id, !open) == Gates.FenceGate(facing, !open), $"Gatter {id}");
            }
        foreach (ushort lift in Lifts)
            for (int axis = 0; axis < 2; axis++)
                foreach (bool open in new[] { false, true })
                    foreach (bool top in new[] { false, true })
                    {
                        ushort id = Gates.Lift(lift, axis, open, top);
                        Assert.True(seen.Add(id) && Gates.IsLift(id) && Gates.ItemOf(id) == lift && Gates.Axis(id) == axis && Gates.IsOpen(id) == open && Gates.IsTop(id) == top
                                    && Gates.With(id, !open) == Gates.Lift(lift, axis, !open, top), $"Hubtor {id}");
                    }
        Assert.True(seen.SetEquals(AllIds), "jede Kennung genau einmal");
        foreach (ushort id in AllIds)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.Id == id && def.Drop == Gates.ItemOf(id) && def.Interactable && !def.NeedsSupport && !def.Opaque, $"{def.Key}: gibt sich selbst her, braucht keinen Halt");
            Assert.Equal(Gates.SolidBoxes(id).Count > 0, def.Solid, $"{def.Key}: fest, wenn etwas im Weg ist");
            Assert.Equal(!Gates.IsOpen(id) || Gates.IsTop(id), def.Solid, $"{def.Key}: offen ist nur der Kasten fest");
        }
        Assert.True(!Gates.Is(BlockIds.WoodDoor) && !Gates.Is(BlockIds.WattleFence) && !Gates.Is(BlockIds.OverheadEnd - 1) && !Gates.IsOpen(BlockIds.Stone), "andere Blöcke nicht");
    }

    [Test]
    public static void PlacingFollowsTheClickedFace()
    {
        var w = Ground();
        var p = new BlockPos(0, 2, 0);
        foreach (ushort item in Hatches)
        {
            // an der Wand: Angel dort, oben im Block
            Assert.Equal(Gates.Hatch(item, 0, false, true), Gates.Place(w, p, item, 1, SouthSide), "Wand im Norden");
            Assert.Equal(Gates.Hatch(item, 2, false, true), Gates.Place(w, p, item, 1, NorthSide), "Wand im Süden");
            Assert.Equal(Gates.Hatch(item, 3, false, true), Gates.Place(w, p, item, 1, EastSide), "Wand im Westen");
            Assert.Equal(Gates.Hatch(item, 1, false, true), Gates.Place(w, p, item, 0, WestSide), "Wand im Osten");
            for (int look = 0; look < 4; look++)
            {
                Assert.Equal(Gates.Hatch(item, look, false, false), Gates.Place(w, p, item, look, Top), "auf einem Block: unten, Angel in Blickrichtung");
                Assert.Equal(Gates.Hatch(item, look, false, true), Gates.Place(w, p, item, look, Under), "unter einem Block: oben");
                Assert.Equal(Gates.Hatch(item, look, false, false), Gates.Place(w, p, item, look, NoFace), "ohne angeklickte Seite: unten");
            }
        }
        for (int look = 0; look < 4; look++) Assert.Equal(Gates.FenceGate(look, false), Gates.Place(w, p, BlockIds.FenceGate, look, Top), "Gatter vom Spieler weg");
        // zwischen Zäunen richtet es sich nach ihnen, und der Zaun schließt nur an den Pfosten an
        w.Set(1, 2, 0, BlockIds.WattleFence);
        for (int look = 0; look < 4; look++)
        {
            ushort gate = Gates.Place(w, p, BlockIds.FenceGate, look, Top);
            Assert.True((Gates.Facing(gate) & 1) == 0, "Zaun im Osten: das Gatter steht in seiner Reihe");
            Assert.True(BlockRegistry.PipeConnects(BlockIds.WattleFence, gate, 1) && !BlockRegistry.PipeConnects(BlockIds.WattleFence, gate, 5), "Zaun hängt am Pfosten, nicht am Flügel");
        }

        // Hubtor: quer zum Blick; neben oder über einem Block gehört es dazu
        foreach (ushort item in Lifts)
        {
            for (int look = 0; look < 4; look++) Assert.Equal(Gates.Lift(item, look & 1, false, true), Gates.Place(w, new BlockPos(0, 5, 0), item, look, Top), "allein: quer zum Blick, oberste Reihe");
            w.Map.Clear();
            w.Set(0, 0, 0, Gates.Lift(item, 0, true, true));
            Assert.Equal(Gates.Lift(item, 0, true, true), Gates.Place(w, new BlockPos(1, 0, 0), item, 1, EastSide), "daneben: Achse und offen wie der Nachbar");
            Assert.Equal(Gates.Lift(item, 0, true, true), Gates.Place(w, new BlockPos(0, 1, 0), item, 1, Top), "darüber ebenso");
            Assert.Equal(Gates.Lift(item, 0, true, false), Gates.Place(w, new BlockPos(0, -1, 0), item, 1, Under), "darunter: nicht die oberste Reihe");
            Assert.Equal(Gates.Lift(item, 1, false, true), Gates.Place(w, new BlockPos(0, 0, 1), item, 1, SouthSide), "davor: ein neues Tor");
        }
    }

    [Test]
    public static void ThePlateIsThinAndTheOpenGateIsFree()
    {
        foreach (ushort item in Hatches)
            foreach (bool high in new[] { false, true })
            {
                var w = Ground();
                w.Set(0, 0, 0, Gates.Hatch(item, 0, false, high));
                double top = high ? 1 : Gates.Plate / 16.0;
                var body = new PlayerBody { Position = new Vec3d(0.5, 3, 0.5) };
                Run(w, body, Idle, 2);
                Assert.True(System.Math.Abs(body.Position.Y - top) < 0.01 && body.OnGround, $"man steht auf der Platte: {body.Position.Y}");
                var thing = new EntityBody(0.1, 0.2) { Position = new Vec3d(0.5, 3, 0.5) };
                for (int i = 0; i < 120; i++) thing.Step(w, 0, 0, 0, false, Dt);
                Assert.True(System.Math.Abs(thing.Position.Y - top) < 0.01, "ein Gegenstand bleibt liegen");
                w.Set(0, 0, 0, Gates.Hatch(item, 0, true, high));
                Run(w, body, Idle, 1);
                for (int i = 0; i < 60; i++) thing.Step(w, 0, 0, 0, false, Dt);
                Assert.True(body.Position.Y < 0.01 && thing.Position.Y < 0.01, "offen fällt beides hindurch");
            }

        // Hubtor: zu eine Wand in der Blockmitte, offen kommt man auch durch zwei Blöcke Höhe
        foreach (ushort item in Lifts)
        {
            var w = Ground();
            foreach (var (p, id) in Lift(new BlockPos(-1, 0, 0), item, 3, 2)) w.Map[p] = id;
            var body = new PlayerBody { Position = new Vec3d(0.5, 0, 3) }; // Blick nach Norden
            Run(w, body, Forward, 2);
            Assert.True(System.Math.Abs(body.Position.Z - (10 / 16.0 + PlayerBody.HalfWidth)) < 0.01, $"steht an der Platte: {body.Position.Z}");
            foreach (var (p, id) in Lift(new BlockPos(-1, 0, 0), item, 3, 2, 2)) w.Map[p] = id;
            Run(w, body, Forward, 1);
            Assert.True(body.Position.Z < -1, "offen geht man hindurch");
            Assert.True(!PlayerBody.Collides(w, new Vec3d(0.5, 0, 0.5)) && PlayerBody.Collides(w, new Vec3d(0.5, 0.1, 0.5)), "oben hängt nur der Kasten");
        }
    }

    [Test]
    public static void TheEyeLooksThroughAnOpenGate()
    {
        foreach (ushort item in Lifts)
        {
            var w = Ground();
            foreach (var (p, id) in Lift(new BlockPos(0, 0, 0), item, 3, 3)) w.Map[p] = id;
            w.Set(1, 1, -4, BlockIds.Stone);
            RayHit? Look(double x, double y) => VoxelRaycast.Cast(w, new Vec3d(x, y, 4), new Vec3d(0, 0, -1), 10, VoxelRaycast.IsSelectable);
            Assert.True(Look(1.5, 1.5) is { } hit && hit.Block == new BlockPos(1, 1, 0) && hit.NormalZ == 1 && System.Math.Abs(hit.Distance - (4 - 10 / 16.0)) < 1e-6, "zu: die Platte in der Mitte");
            foreach (var (p, id) in Lift(new BlockPos(0, 0, 0), item, 3, 3, 3)) w.Map[p] = id;
            Assert.True(Look(1.5, 1.5) is { } behind && behind.Block == new BlockPos(1, 1, -4), "offen: der Stein dahinter");
            Assert.True(Look(0.05, 1.5) is { } left && left.Block == new BlockPos(0, 1, 0) && Look(2.95, 0.5) is { } right && right.Block == new BlockPos(2, 0, 0), "an den Rändern die Schienen");
            Assert.True(Look(1.05, 1.5) is { } seam && seam.Block != new BlockPos(1, 1, 0), "zwischen zwei Blöcken keine");
            Assert.True(Look(1.5, 2.9) is { } box && box.Block == new BlockPos(1, 2, 0), "oben der Kasten");
        }
        var h = Ground();
        h.Set(0, 0, 0, Gates.Hatch(BlockIds.WoodHatch, 0, false, false));
        Assert.True(VoxelRaycast.Cast(h, new Vec3d(0.5, 0.5, 3), new Vec3d(0, 0, -1), 10, VoxelRaycast.IsSelectable) is null, "über die liegende Falltür hinweg");
        Assert.True(VoxelRaycast.Cast(h, new Vec3d(0.5, 3, 0.5), new Vec3d(0, -1, 0), 10, VoxelRaycast.IsSelectable) is { NormalY: 1 } down && down.Block == new BlockPos(0, 0, 0), "von oben trifft man sie");
    }

    /// <summary>Schacht mit Leiter im Osten: Boden oben bei y = 4, darin die Falltür.</summary>
    private static Blocks Shaft(LadderKind kind, ushort hatch)
    {
        var w = Ground();
        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 4; z++) w.Set(x, 3, z, BlockIds.Stone);
        for (int y = 0; y < 3; y++) { w.Set(1, y, 0, BlockIds.Stone); w.Set(0, y, 0, Ladders.Make(kind, 1)); }
        w.Set(0, 3, 0, hatch);
        return w;
    }

    [Test]
    public static void TheLadderLeadsThroughTheOpenHatch()
    {
        foreach (var kind in new[] { LadderKind.Stick, LadderKind.Wood, LadderKind.Rope, LadderKind.Iron })
            for (int hinge = 0; hinge < 4; hinge++)
            {
                var w = Shaft(kind, Gates.Hatch(BlockIds.WoodHatch, hinge, false, true));
                var body = new PlayerBody { Position = new Vec3d(0.3, 0, 0.5), Yaw = -System.Math.PI / 2 }; // Blick nach Osten, zur Leiter
                Run(w, body, Forward, 4);
                Assert.True(body.Position.Y + PlayerBody.Height <= 3 + 13 / 16.0 + 0.01, "geschlossen stößt man mit dem Kopf an");
                w.Set(0, 3, 0, Gates.Hatch(BlockIds.WoodHatch, hinge, true, true));
                for (int i = 0; i < 4 / Dt && body.Position.X < 1.5; i++) body.Step(w, Forward, Dt);
                Assert.True(body.Position.Y > 3.99 && body.Position.X >= 1.5, $"{kind}, Angel {hinge}: hinauf und über den Rand ({body.Position.X:0.00}, {body.Position.Y:0.00})");

                // und wieder hinab: schleichend rückwärts über den Rand, dann an der Leiter hinunter
                body.Position = new Vec3d(0.9, 4, 0.5);
                body.Velocity = Vec3d.Zero;
                Run(w, body, new MoveInput(-1, 0, false, false, true), 0.6);
                Assert.True(body.Position.X < 0.75, "kommt über den Rand");
                double before = body.Position.Y;
                Run(w, body, Sneaking, 0.3);
                Assert.True(body.Position.Y > before - 0.3 * Ladders.Speed(kind) - 0.1, "fällt nicht, sondern klettert");
                Run(w, body, Sneaking, 3);
                Assert.True(body.Position.Y < 0.05, $"{kind}, Angel {hinge}: hinab ({body.Position.Y:0.00})");
            }

        // Eine Falltür unten im Block liegt schon auf dem Boden: Man steigt neben ihr heraus, ohne höher zu klettern
        var low = Shaft(LadderKind.Wood, BlockIds.Stone);
        low.Set(0, 3, 0, Ladders.Make(LadderKind.Wood, 1));
        low.Set(0, 4, 0, Gates.Hatch(BlockIds.WoodHatch, 0, true, false));
        var up = new PlayerBody { Position = new Vec3d(0.3, 0, 0.5), Yaw = -System.Math.PI / 2 };
        double highest = 0;
        for (int i = 0; i < 6 / Dt && up.Position.X < 1.5; i++)
        {
            up.Step(low, Forward, Dt);
            highest = System.Math.Max(highest, up.Position.Y);
        }
        Assert.True(up.Position.Y > 3.99 && highest < 4.6 && up.Position.X >= 1.5, $"neben der liegenden Falltür heraus ({up.Position.X:0.00}, {up.Position.Y:0.00})");
    }

    [Test]
    public static void NothingHangsOnGatesButARopeLadder()
    {
        var w = new Blocks();
        var p = new BlockPos(0, 5, 0);
        ushort hanging = Lamps.Kinds.First(k => k.Ceiling).First;
        w.Set(0, 5, 0, BlockIds.Stone);
        Assert.True(Lamps.Place(w, new BlockPos(0, 4, 0), hanging, 0, Under, false) is not null, "am Stein hängt sie");
        foreach (ushort id in AllIds)
        {
            w.Set(0, 5, 0, id);
            Assert.True(Lamps.Place(w, new BlockPos(0, 4, 0), hanging, 0, Under, false) is null && !Cables.Carries(w, p, side: true) && !Cables.Carries(w, p, side: false), $"{BlockRegistry.Get(id).Key} trägt keine Lampe und kein Kabel");
            for (int facing = 0; facing < 4; facing++)
            {
                var (dx, dz) = Facings.Dir(facing);
                var beside = new BlockPos(-dx, 5, -dz);
                Assert.True(!Ladders.Holds(w, beside, LadderKind.Wood, facing) && !Lamps.Holds(w, beside, Lamps.WallTorch(BlockIds.Torch, facing)), "keine Wand für Leiter oder Fackel");
            }
            Assert.True(!Ladders.Holds(w, new BlockPos(0, 6, 0), LadderKind.Iron, 0), "und kein Boden");
            Assert.Equal(Gates.IsHatch(id), Ladders.Holds(w, new BlockPos(0, 4, 0), LadderKind.Rope, 0), $"{BlockRegistry.Get(id).Key}: unter einer Falltür hängt die Seilleiter");
        }
    }

    [Test]
    public static void TheClosedFenceGateHoldsAnimalsLikeTheFence()
    {
        foreach (int facing in new[] { 0, 1 })
            foreach (bool open in new[] { false, true })
            {
                var w = Ground();
                for (int a = -8; a <= 8; a++)
                    if (facing == 0) w.Set(a, 0, 0, a == 0 ? Gates.FenceGate(facing, open) : BlockIds.WattleFence);
                    else w.Set(0, 0, a, a == 0 ? Gates.FenceGate(facing, open) : BlockIds.WattleFence);
                foreach (var kind in new[] { EntityKind.Sheep, EntityKind.Goat, EntityKind.Pig, EntityKind.Chicken })
                {
                    var def = Creatures.Get(kind);
                    var body = new EntityBody(def.HalfWidth, def.Height) { TallFences = true, Position = facing == 0 ? new Vec3d(0.5, 0, 3) : new Vec3d(3, 0, 0.5) };
                    for (int i = 0; i < 6 / Dt; i++) body.Step(w, facing == 0 ? 0 : -1, facing == 0 ? -1 : 0, def.RunSpeed, jump: body.Blocked, Dt);
                    double at = facing == 0 ? body.Position.Z : body.Position.X;
                    Assert.True(open == at < 0, $"{def.Name}, Gatter {(open ? "offen" : "zu")}: {at:0.00}");
                }
            }
        // Auch Spieler springen über keins von beiden (mehr dazu in FenceTests)
        foreach (ushort id in new[] { BlockIds.WattleFence, Gates.FenceGate(0, false) })
        {
            var w = Ground();
            for (int x = -8; x <= 8; x++) w.Set(x, 0, 0, id);
            var body = new PlayerBody { Position = new Vec3d(0.5, 0, 3) };
            Run(w, body, Forward, 1.5);
            Assert.True(body.Position.Z > 0.8, "hält im Gehen auf");
            Run(w, body, new MoveInput(1, 0, true, false, false), 2);
            Assert.True(body.Position.Z > 0.8, "im Sprung kommt der Spieler nicht hinüber");
        }
    }

    [Test]
    public static void HatchAndRollGateCloseARoom()
    {
        var inside = new BlockPos(0, 100, 0);
        RoomInfo Room(BlockPos hole, ushort id)
        {
            var w = new Blocks();
            for (int x = -2; x <= 2; x++)
            for (int y = 98; y <= 102; y++)
            for (int z = -2; z <= 2; z++)
                if (System.Math.Max(System.Math.Abs(x), System.Math.Max(System.Math.Abs(y - 100), System.Math.Abs(z))) == 2) w.Set(x, y, z, BlockIds.Stone);
            w.Map[hole] = id;
            return Rooms.Find(w, inside);
        }
        BlockPos roof = new(0, 102, 0), wall = new(0, 99, -2);
        foreach (ushort item in Hatches)
            foreach (bool high in new[] { false, true })
            {
                var shut = Room(roof, Gates.Hatch(item, 0, false, high));
                Assert.True(shut.IsCellar && shut.SkylightShare == 0, "Keller mit geschlossener Falltür: dicht und dunkel");
                Assert.True(!Room(roof, Gates.Hatch(item, 0, true, high)).IsRoom, "offen ist er es nicht, wie bei einer offenen Tür");
            }
        Assert.True(Room(wall, Doors.Make(BlockIds.WoodDoor, 0, false, false)).IsCellar && !Room(wall, Doors.Make(BlockIds.WoodDoor, 0, true, false)).IsRoom, "so gelten auch Türen");
        Assert.True(Room(wall, Gates.Lift(BlockIds.RollGate, 0, false, true)).IsCellar && !Room(wall, Gates.Lift(BlockIds.RollGate, 0, true, true)).IsRoom, "Rolltor wie eine Tür");
        Assert.True(!Room(wall, Gates.Lift(BlockIds.Portcullis, 0, false, true)).IsRoom && !Room(wall, Gates.FenceGate(0, false)).IsRoom, "Fallgatter und Gatter schließen nichts ab");
    }

    [Test]
    public static void TheGroupKnowsItsSize()
    {
        var w = new Blocks();
        foreach (var (p, id) in Lift(new BlockPos(2, 0, 0), BlockIds.RollGate, 4, 3)) w.Map[p] = id;
        w.Set(6, 0, 0, Gates.Lift(BlockIds.Portcullis, 0, false, true)); // andere Art
        w.Set(2, 0, 1, Gates.Lift(BlockIds.RollGate, 0, false, true)); // andere Ebene
        w.Set(1, 0, 0, Gates.Lift(BlockIds.RollGate, 1, false, true)); // andere Achse
        foreach (var p in new[] { new BlockPos(2, 0, 0), new BlockPos(5, 2, 0), new BlockPos(3, 1, 0) })
        {
            var g = Gates.GroupAt(w, p)!;
            Assert.True(g.Cells.Count == 12 && g.Width == 4 && g.Height == 3 && g.Anchor == new BlockPos(2, 0, 0) && g.Item == BlockIds.RollGate, $"von {p} aus dasselbe Tor");
        }
        Assert.True(Gates.GroupAt(w, new BlockPos(6, 0, 0)) is { Cells.Count: 1 } && Gates.GroupAt(w, new BlockPos(0, 0, 0)) is null, "das andere für sich, daneben keins");
        Assert.Equal("Zu · 4 × 3 Blöcke", BlockInfo.StateText(w, new BlockPos(3, 1, 0), w.GetBlock(3, 1, 0)), "Anzeige");
        Assert.Equal("Offen", BlockInfo.StateText(w, default, Gates.Hatch(BlockIds.WoodHatch, 0, true, true)), "Anzeige der Falltür");
    }

    [Test]
    public static void ItemsRecipesAndHelp()
    {
        foreach (ushort item in BlockRegistry.GateItemIds)
        {
            string name = BlockRegistry.Get(item).Name;
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == item) && ItemCatalog.Source(item).Length > 20 && ItemCatalog.Explains(item), $"{name}: im Katalog, mit Text");
            var recipe = Recipes.All.Single(r => r.Output.Id == item);
            Assert.True(recipe.Id is >= 1230 and <= 1239 && recipe.Cells.Length == recipe.Inputs.Length + (recipe.Tool == ToolKind.None ? 0 : 1), $"{name}: Rezept {recipe.Id}");
            Assert.True(!Models.Item(item).IsEmpty, $"{name}: Form in der Hand");
            var icon = TextureAtlas.BuildGridRgba(BlockRegistry.Get(item).ItemTile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) is > 60 and < 250, $"{name}: Symbol aus dem Modell");
            Assert.True(Lexicon.HelpFor(item).StartsWith("guide:"), $"{name}: ein Artikel erklärt es");
        }
        Assert.True(AllIds.All(id => Lexicon.ItemFor(id) == Gates.ItemOf(id)), "jeder Zustand führt zu seinem Gegenstand");
        Assert.True(Sounds.Ground(BlockIds.WoodHatch) == SoundGround.Wood && Sounds.Ground(BlockIds.IronHatch) == SoundGround.Metal && Sounds.Ground(BlockIds.RollGate) == SoundGround.Metal, "Klang nach Stoff");
    }

    [Test]
    public static void EveryTileIsDrawnAndDifferent()
    {
        var seen = new HashSet<string>();
        for (int tile = BlockRegistry.TileGate0; tile < BlockRegistry.TileGate0 + BlockRegistry.GateTiles; tile++)
        {
            var rgba = TextureAtlas.BuildTileRgba(tile);
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {tile - BlockRegistry.TileGate0}: zwei gleiche Bilder");
            int solid = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(tile < BlockRegistry.TileGateIcon0 ? solid == rgba.Length / 4 : solid > 200, $"Kachel {tile - BlockRegistry.TileGate0}: Oberfläche deckend, Symbol nicht leer ({solid})");
        }
        Assert.Equal(BlockRegistry.TileGateIcon0 + BlockRegistry.GateItemIds.Length, BlockRegistry.TileGate0 + BlockRegistry.GateTiles, "genau so viele Kacheln, wie gezeichnet sind");
    }

    // ---------------- Auf dem Server ----------------

    private static void Move(Rig rig, double x, double y, double z, float yaw = 0) => rig.Client.SendMove(new Vec3d(rig.O.X + x, rig.O.Y + y, rig.O.Z + z), yaw, 0);

    private static void Stays(Rig rig, Func<bool> what, string message, double seconds = 1.5)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            rig.Pump();
            Assert.True(what(), message);
            Thread.Sleep(10);
        }
    }

    private static bool AllOpen(Rig rig, IEnumerable<BlockPos> cells) => cells.All(c => Gates.IsLift(rig.Block(c)) && Gates.IsOpen(rig.Block(c)));

    private static bool AllShut(Rig rig, IEnumerable<BlockPos> cells) => cells.All(c => Gates.IsLift(rig.Block(c)) && !Gates.IsOpen(rig.Block(c)));

    [Test]
    public static void HatchAndFenceGateByHandAndLever()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(2, 0, 1), BlockIds.Stone), (rig.At(1, -1, 1), BlockIds.Stone), (rig.At(1, -1, -1), BlockIds.Stone));
        rig.Hold(BlockIds.WoodHatch, 5);
        rig.Place(rig.At(1), Top, Gates.Hatch(BlockIds.WoodHatch, 1, false, false), "auf dem Boden: unten, Angel in Blickrichtung (Osten)");
        rig.Place(rig.At(2), WestSide, Gates.Hatch(BlockIds.WoodHatch, 1, false, true), "an der Wand im Osten: oben");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 3, rig.Pump, "zwei verbraucht");
        rig.Client.UseBlock(rig.At(1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == Gates.Hatch(BlockIds.WoodHatch, 1, true, false), rig.Pump, "Rechtsklick öffnet");
        rig.Client.UseBlock(rig.At(1));
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(rig.At(1))), rig.Pump, "und schließt");
        // nicht auf jemanden, der darin steckt
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => Gates.IsOpen(rig.Block(rig.At(2))), rig.Pump, "auf");
        Move(rig, 2.5, 0.4, 0.5);
        rig.Client.UseBlock(rig.At(2));
        Stays(rig, () => Gates.IsOpen(rig.Block(rig.At(2))), "schließt nicht durch den Spieler", 0.6);
        Move(rig, 2.5, -2.2, 0.5);
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(rig.At(2))), rig.Pump, "wer ganz darunter hängt, ist nicht im Weg");
        rig.Stand();
        int before = rig.Settled(BlockIds.WoodHatch);
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(before + 1, rig.Settled(BlockIds.WoodHatch), "gibt sich selbst her");

        // Gatter
        rig.Hold(BlockIds.FenceGate, 1);
        rig.Place(rig.At(1, 0, 1), Top, Gates.FenceGate(1, false), "Gatter");
        rig.Client.UseBlock(rig.At(1, 0, 1));
        Assert.Eventually(() => rig.Block(rig.At(1, 0, 1)) == Gates.FenceGate(1, true), rig.Pump, "offen");
        int pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 1.5));
        rig.Client.UseBlock(rig.At(1, 0, 1));
        Stays(rig, () => Gates.IsOpen(rig.Block(rig.At(1, 0, 1))), "nicht auf dem Schwein", 0.3);
        rig.Server.RemoveCreatureForTest(pig);
        rig.Client.UseBlock(rig.At(1, 0, 1));
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(rig.At(1, 0, 1))), rig.Pump, "zu");

        // Hebel: alles im Würfel um ihn, auch wenn schon etwas davon offen steht
        var lever = rig.At(2, 1);
        rig.Build((lever, BlockIds.Lever));
        rig.Client.UseBlock(rig.At(1));
        Assert.Eventually(() => Gates.IsOpen(rig.Block(rig.At(1))), rig.Pump, "Falltür schon offen");
        rig.Client.UseBlock(lever);
        Assert.Eventually(() => Gates.IsOpen(rig.Block(rig.At(1))) && Gates.IsOpen(rig.Block(rig.At(1, 0, 1))), rig.Pump, "Hebel um: beide offen");
        rig.Client.UseBlock(lever);
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(rig.At(1))) && !Gates.IsOpen(rig.Block(rig.At(1, 0, 1))), rig.Pump, "zurück: beide zu");
    }

    [Test]
    public static void TheLiftGateMovesRowByRow()
    {
        foreach (ushort item in Lifts)
        {
            using var rig = new Rig();
            var parts = Lift(rig.At(2), item, 3, 4);
            rig.Build(parts);
            var cells = parts.Select(p => p.Item1).ToArray();
            Move(rig, 3.5, 0, 3);
            // Reihen, wie der Spieler sie nacheinander sieht: von unten nach oben auf, von oben nach unten zu
            string Rows() => string.Concat(Enumerable.Range(0, 4).Select(y => cells.Where(c => c.Y == rig.O.Y + y).Select(c => Gates.IsOpen(rig.Block(c))).Distinct().ToArray() is [var one] ? one ? "o" : "x" : "?"));
            List<string> Watch(string end)
            {
                // nach jeder einzelnen Blockänderung: Unter Last kommen auch einmal zwei Reihen in einem Rutsch an
                var seen = new List<string> { Rows() };
                void Look(ClientEvent e)
                {
                    if (e is ClientEvent.BlockChanged && Rows() is var r && r != seen[^1]) seen.Add(r);
                }
                Assert.Eventually(() => seen[^1] == end, () => rig.Client.Poll(Look), $"Tor kommt bei {end} an", 5000);
                return seen;
            }
            // nur ganze Reihen zählen: die Blöcke einer Reihe kommen einzeln an
            string Whole(List<string> seen) => string.Join(" ", seen.Where(r => !r.Contains('?')));
            long tick = rig.Server.TickForTest;
            rig.Client.UseBlock(cells[0]);
            Assert.Equal("xxxx oxxx ooxx ooox oooo", Whole(Watch("oooo")), "auf");
            Assert.True(rig.Server.TickForTest - tick >= 3 * GameServer.LiftRowTicks, "eine Reihe nach der anderen");
            rig.Client.UseBlock(cells[^1]);
            Assert.Equal("oooo ooox ooxx oxxx xxxx", Whole(Watch("xxxx")), "zu");

            // unterwegs umkehren
            rig.Client.UseBlock(cells[0]);
            Assert.Eventually(() => Rows() == "ooxx", rig.Pump, "halb offen");
            rig.Client.UseBlock(cells[^1]);
            Assert.Eventually(() => AllShut(rig, cells), rig.Pump, "kehrt um");
            Stays(rig, () => AllShut(rig, cells), "und bleibt zu", 0.8);
        }
    }

    [Test]
    public static void TheLiftGateNeverPinchesAnyone()
    {
        using var rig = new Rig();
        var parts = Lift(rig.At(2), BlockIds.RollGate, 3, 4, 4);
        rig.Build(parts);
        var cells = parts.Select(p => p.Item1).ToArray();
        Move(rig, 3.5, 0, 0.5); // in der Öffnung
        rig.Client.UseBlock(cells[^1]);
        Stays(rig, () => AllOpen(rig, cells), "steht jemand darin, bleibt es offen", 0.8);
        Move(rig, 3.5, 0, 0.5 + 2 / 16.0 + PlayerBody.HalfWidth); // dicht davor zählt nicht
        rig.Client.UseBlock(cells[^1]);
        Assert.Eventually(() => cells.Where(c => c.Y == rig.O.Y + 3).All(c => !Gates.IsOpen(rig.Block(c))), rig.Pump, "geht zu");
        Move(rig, 3.5, 0, 0.5);
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "jemand kommt dazwischen: wieder auf");
        Move(rig, 3.5, 0, 3);
        Stays(rig, () => AllOpen(rig, cells), "und bleibt so", 1);

        // auch bei einem Tier
        int sheep = rig.Server.SpawnAnimalForTest(EntityKind.Sheep, 0, new Vec3d(rig.O.X + 2.5, rig.O.Y, rig.O.Z + 0.5));
        rig.Client.UseBlock(cells[^1]);
        Stays(rig, () => { rig.Server.MoveAnimalForTest(sheep, new Vec3d(rig.O.X + 2.5, rig.O.Y, rig.O.Z + 0.5)); return AllOpen(rig, cells); }, "Schaf in der Öffnung", 0.8);
        rig.Server.RemoveCreatureForTest(sheep);
        rig.Client.UseBlock(cells[^1]);
        Assert.Eventually(() => AllShut(rig, cells), rig.Pump, "frei: zu");
        // Der Spieler sah es noch offen und steckt nun darin: gleich wieder auf
        Move(rig, 3.5, 0, 0.5);
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "wer im Zuschlagen hineingerät, wird frei", 3000);
    }

    [Test]
    public static void BuildingKeepsTheTopRowRight()
    {
        using var rig = new Rig();
        rig.Build((rig.At(2, -1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(2, -1, 1), BlockIds.Stone));
        rig.Hold(BlockIds.Portcullis, 50);
        ushort Cell(bool top, bool open = false) => Gates.Lift(BlockIds.Portcullis, 1, open, top); // Anna blickt nach Osten: das Tor geht von Norden nach Süden
        rig.Place(rig.At(2), Top, Cell(true), "erster Block: zugleich die oberste Reihe");
        rig.Place(rig.At(2, 1), Top, Cell(true), "darüber");
        Assert.Eventually(() => rig.Block(rig.At(2)) == Cell(false), rig.Pump, "der untere ist es nicht mehr");
        rig.Client.UseBlock(rig.At(2)); // mit einem Torblock in der Hand: oben darauf
        Assert.Eventually(() => rig.Block(rig.At(2, 2)) == Cell(true) && rig.Block(rig.At(2, 1)) == Cell(false), rig.Pump, "Rechtsklick setzt einen Block oben auf die Spalte");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 47, rig.Pump, "drei verbraucht");
        rig.Client.RequestBreak(rig.At(2, 2));
        Assert.Eventually(() => rig.Block(rig.At(2, 2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == Cell(true), rig.Pump, "abgebaut: die Reihe darunter ist wieder die oberste");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == Cell(true), rig.Pump, "was darüber hängt, bleibt");

        // an ein offenes Tor gebaut: auch offen; ein Block aus der Mitte lässt zwei Tore übrig
        Assert.Eventually(() => rig.Client.Inventory[0].Id == BlockIds.Portcullis, rig.Pump, "in der Hand");
        rig.Build((rig.At(2, 0, -1), Cell(true, true)));
        rig.Client.RequestPlace(rig.At(2), SouthSide);
        Assert.Eventually(() => rig.Block(rig.At(2)) is var id && Gates.IsLift(id) && !Gates.IsTop(id), rig.Pump, "daneben gesetzt");
        Assert.Eventually(() => new[] { rig.At(2), rig.At(2, 1), rig.At(2, 0, -1) }.All(c => Gates.IsOpen(rig.Block(c))), rig.Pump, "ein geschlossener Rest geht mit auf");

        // Größe
        var wide = Enumerable.Range(0, Gates.MaxWidth).Select(k => (rig.At(4, 0, -k), Cell(true))).ToArray();
        rig.Build(wide);
        Move(rig, 3, 0, 1.5, -MathF.PI / 2);
        rig.Client.RequestPlace(rig.At(4, 0, 1), SouthSide);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("höchstens 7")), rig.Pump, "breiter geht es nicht");
        Assert.Equal(BlockIds.Air, rig.Block(rig.At(4, 0, 1)), "und nichts steht dort");
        var tall = Enumerable.Range(0, Gates.MaxHeight).Select(y => (rig.At(4, y, 3), Cell(y == Gates.MaxHeight - 1))).ToArray();
        rig.Build(tall);
        Move(rig, 3, 3, 3.5, -MathF.PI / 2);
        rig.Client.RequestPlace(rig.At(4, Gates.MaxHeight, 3), Top);
        Stays(rig, () => rig.Block(rig.At(4, Gates.MaxHeight, 3)) == BlockIds.Air, "höher auch nicht", 0.6);
    }

    [Test]
    public static void NoGateStaysHalfOpen()
    {
        using var rig = new Rig();
        var parts = Lift(rig.At(2), BlockIds.RollGate, 4, 6);
        var cells = parts.Select(p => p.Item1).ToArray();
        rig.Build(parts);
        Move(rig, 3.5, 0, 3);
        rig.Client.UseBlock(cells[0]);
        Assert.Eventually(() => Gates.IsOpen(rig.Block(cells[0])), rig.Pump, "geht auf");
        rig.Server.Save(); // mitten in der Bewegung
        // Absturz: eine Abschrift des Spielstands von jetzt laden
        string copy = MechanicsTests.TempDir();
        foreach (string file in Directory.GetFiles(rig.Dir, "*", SearchOption.AllDirectories))
        {
            string to = Path.Combine(copy, Path.GetRelativePath(rig.Dir, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            using var from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var into = File.Create(to);
            from.CopyTo(into);
        }
        Check(copy, "nach einem Absturz mitten in der Bewegung geht es ganz auf");
        MechanicsTests.Cleanup(copy);

        // ordentlich beendet: die Bewegung ist zu Ende gebracht
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "offen");
        rig.Client.UseBlock(cells[^1]);
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(cells[^1])), rig.Pump, "geht zu");
        rig.Client.Dispose();
        rig.Server.Dispose();
        Check(rig.Dir, "nach dem Beenden steht es ganz offen oder ganz zu", settled: true);

        void Check(string dir, string what, bool settled = false)
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => client.Poll(_ => { });
            Assert.Eventually(() => cells.All(c => Gates.IsLift(client.World.GetBlock(c))), Pump, "Tor geladen");
            if (settled) Assert.Equal(1, cells.Select(c => Gates.IsOpen(client.World.GetBlock(c))).Distinct().Count(), what);
            else Assert.Eventually(() => cells.All(c => Gates.IsOpen(client.World.GetBlock(c))), Pump, what);
        }
    }

    // ---------------- Türantrieb ----------------

    /// <summary>Boden, ein Antrieb an der Wand <paramref name="wall"/> (Osten davon) und ein voller Akku.</summary>
    private static void Drive(Rig rig, BlockPos drive, int facing, BlockPos battery, double charge = 1)
    {
        var (dx, dz) = Facings.Dir(facing);
        rig.Build((drive.Offset(dx, 0, dz), BlockIds.Stone), (drive, Facings.Make(BlockIds.DoorDrive, facing)), (battery, BlockIds.Battery));
        rig.Server.SetBatteryForTest(battery, charge);
        if (charge > 0) Assert.Eventually(() => Electrics.IsOn(rig.Block(drive)), rig.Pump, "Antrieb hat Strom");
    }

    [Test]
    public static void TheDriveMovesTheWholeLiftGate()
    {
        using var rig = new Rig();
        Move(rig, 1.5, 0, 9);
        var parts = Lift(rig.At(0), BlockIds.RollGate, 5, 3);
        var cells = parts.Select(p => p.Item1).ToArray();
        rig.Build(parts);
        Drive(rig, rig.At(0, 3, 1), 0, rig.At(1, 3, 1)); // über der linken Ecke des Tors
        Stays(rig, () => AllShut(rig, cells), "niemand da: zu", 1);
        Move(rig, 4.5, 0, 5);
        Stays(rig, () => AllShut(rig, cells), "zu weit weg", 0.8);
        Move(rig, 5.5, 0, 3); // am anderen Ende: gemessen wird bis zum nächsten Teil der Öffnung
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "herangekommen: auf", 3000);
        Move(rig, 3.5, 0, 0.5);
        Stays(rig, () => AllOpen(rig, cells), "in der Öffnung: bleibt offen", 1.5);
        Move(rig, 3.5, 0, -6);
        Assert.Eventually(() => AllShut(rig, cells), rig.Pump, "hindurch: zu", 5000);
        Move(rig, 3.5, 4, 2);
        Stays(rig, () => AllShut(rig, cells), "ein Stockwerk höher: zu", 1);

        // von Hand geschlossen bleibt es zu, bis man weggeht
        Move(rig, 3.5, 0, 2.5);
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "auf");
        rig.Client.UseBlock(cells[^1]);
        Assert.Eventually(() => AllShut(rig, cells), rig.Pump, "von Hand zu");
        Stays(rig, () => AllShut(rig, cells), "bleibt zu");
        // Hebel geht vor
        Move(rig, 3.5, 0, 9);
        rig.Build((rig.At(5, 0, 1), BlockIds.Lever));
        Move(rig, 5.5, 0, 3.8);
        rig.Client.UseBlock(rig.At(5, 0, 1));
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "Hebel an der anderen Ecke: auf");
        Move(rig, 3.5, 0, 9);
        Stays(rig, () => AllOpen(rig, cells), "umgelegt hält er es offen", 2.5);
    }

    [Test]
    public static void ADriveReopensWhenAnAnimalStepsIn()
    {
        using var rig = new Rig();
        Move(rig, 1.5, 0, 9);
        var parts = Lift(rig.At(0), BlockIds.Portcullis, 3, 4);
        var cells = parts.Select(p => p.Item1).ToArray();
        rig.Build([.. parts, .. from x in Enumerable.Range(-1, 5) from z in Enumerable.Range(-2, 5) select (rig.At(x, -1, z), BlockIds.Stone)]);
        Drive(rig, rig.At(1, 4, 1), 0, rig.At(2, 4, 1));
        Move(rig, 1.5, 0, 2.5);
        Assert.Eventually(() => AllOpen(rig, cells), rig.Pump, "auf");
        var inside = new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 0.5);
        Move(rig, 1.5, 0, 9);
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(cells[^1])), rig.Pump, "geht zu");
        int goat = rig.Server.SpawnAnimalForTest(EntityKind.Goat, 0, inside);
        Assert.Eventually(() => AllOpen(rig, cells), () => { rig.Pump(); rig.Server.MoveAnimalForTest(goat, inside); }, "eine Ziege kommt dazwischen: wieder auf", 3000);
        rig.Server.RemoveCreatureForTest(goat);
        Assert.Eventually(() => AllShut(rig, cells), rig.Pump, "sobald sie weg ist, holt der Antrieb es nach", 5000);
    }

    [Test]
    public static void AHatchNeverOpensUnderSomeone()
    {
        using var rig = new Rig();
        Move(rig, 0.5, 0, 9);
        // Decke bei y = 3 mit zwei Luken nebeneinander, darunter der Antrieb an einem Pfeiler
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -5; x <= 4; x++)
        for (int z = -4; z <= 4; z++)
        {
            parts.Add((rig.At(x, -1, z), BlockIds.Stone));
            if (z != 0 || x is not (0 or -1)) parts.Add((rig.At(x, 3, z), BlockIds.Stone));
        }
        BlockPos hatch = rig.At(0, 3), second = rig.At(-1, 3);
        parts.Add((hatch, Gates.Hatch(BlockIds.WoodHatch, 1, false, true)));
        parts.Add((second, Gates.Hatch(BlockIds.IronHatch, 3, false, true)));
        rig.Build([.. parts]);
        Drive(rig, rig.At(0, 2, 1), 1, rig.At(0, 2, 2));
        bool Open(BlockPos p) => Gates.IsOpen(rig.Block(p));

        Move(rig, 0.5, 4, 0.5);
        Stays(rig, () => !Open(hatch), "wer darauf steht, fällt nicht hinein", 1.5);
        Move(rig, 1.35, 4, 0.5);
        Stays(rig, () => !Open(hatch), "am Rand auch nicht", 1.5);

        // ein zweiter Spieler kommt von unten: sie bleibt zu, solange jemand darauf steht
        using var other = GameClient.Connect("127.0.0.1", rig.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Both() { rig.Pump(); other.Poll(_ => { }); }
        other.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        Move(rig, 0.5, 4, 0.5);
        var until = DateTime.UtcNow.AddSeconds(1.5);
        while (DateTime.UtcNow < until) { Both(); Assert.True(!Open(hatch), "Bert unten, Anna darauf: zu"); Thread.Sleep(10); }
        Move(rig, 0.5, 4, 4);
        Assert.Eventually(() => Open(hatch), Both, "Anna geht: für Bert geht sie auf", 3000);
        Assert.Eventually(() => Open(second), Both, "die zweite auch, Bert steht nah genug");
        other.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 9), 0, 0);
        Assert.Eventually(() => !Open(hatch) && !Open(second), Both, "Bert geht: zu", 5000);

        // von oben: steht man still daneben, geht sie auf; läuft man daran vorbei, nicht
        var walk = DateTime.UtcNow;
        while ((DateTime.UtcNow - walk).TotalSeconds < 1.2)
        {
            double t = (DateTime.UtcNow - walk).TotalSeconds;
            Move(rig, 1.9, 4, 3 - 4 * t);
            Both();
            Assert.True(!Open(hatch), "vor einem Laufenden geht sie nicht auf");
            Thread.Sleep(20);
        }
        Move(rig, 1.9, 4, 0.5);
        Assert.Eventually(() => Open(hatch), Both, "wer oben danebensteht: auf", 3000);
        Assert.True(!Open(second), "jede für sich: zur anderen ist es weiter");
        Move(rig, 0.5, 4, 9);
        Assert.Eventually(() => !Open(hatch), Both, "weg: zu", 5000);

        // selbst öffnen darf man sie, auch wenn man darauf steht
        Move(rig, 0.5, 4, 0.5);
        rig.Client.UseBlock(hatch);
        Assert.Eventually(() => Open(hatch), Both, "von Hand geht sie auf");
    }

    [Test]
    public static void TheDriveMovesFenceGatesAndNeedsPower()
    {
        using var rig = new Rig();
        Move(rig, 0.5, 0, 9);
        var gate = rig.At(0);
        rig.Build((gate, Gates.FenceGate(0, false)), (rig.At(1), BlockIds.WattleFence), (rig.At(-1), BlockIds.WattleFence), (rig.At(1, -1), BlockIds.Stone), (rig.At(0, -1), BlockIds.Stone));
        Drive(rig, rig.At(1, 0, 1), 1, rig.At(1, 0, 2));
        Move(rig, 0.5, 0, 3);
        Assert.Eventually(() => Gates.IsOpen(rig.Block(gate)), rig.Pump, "auf", 3000);
        Move(rig, 0.5, 0, -7);
        Assert.Eventually(() => !Gates.IsOpen(rig.Block(gate)), rig.Pump, "zu", 5000);
        rig.Server.SetBatteryForTest(rig.At(1, 0, 2), 0);
        Assert.Eventually(() => !Electrics.IsOn(rig.Block(rig.At(1, 0, 1))), rig.Pump, "Strom weg");
        Move(rig, 0.5, 0, 3);
        Stays(rig, () => !Gates.IsOpen(rig.Block(gate)), "ohne Strom bleibt es, wie es steht");
        Assert.True(!BlockInfo.StateText(rig.Client.World, rig.At(1, 0, 1), rig.Block(rig.At(1, 0, 1))).Contains("keine Tür"), "die Anzeige kennt das Gatter als Tür");
    }
}
