using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Stufe 3 des Förderbands: Form der Zellen (Fläche, die um die Trommeln läuft und tangential in die Schräge übergeht), das Modell dazu (gezeichnet = gerechnet)
/// und Fahrgefühl: Der Spieler wird auf einer ganzen Bahn waagerecht – hinauf – waagerecht – hinab mit der echten Körperphysik (<see cref="PlayerBody"/>) Takt für
/// Takt mitgefahren und vermessen: Höhe ohne Sprünge, Füße auf dem Riemen, Tempo entlang der Fläche gleich dem Tempo des Riemens.
/// </summary>
public static class BandRideTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private const int East = 1;

    private static ushort Band(int facing) => Facings.Make(BlockIds.Conveyor, facing);

    private static ushort Roller(int facing) => Facings.Make(BlockIds.BeltRoller, facing);

    private static ushort Up(int facing) => Facings.Make(BlockIds.ConveyorUp, facing);

    private static ushort Down(int facing) => Facings.Make(BlockIds.ConveyorDown, facing);

    private static readonly MoveInput Idle = new(0, 0, false, false, false);

    /// <summary>
    /// Boden (Oberkante bei y = 0) und darauf – bei <paramref name="lift"/> −1 in den Boden eingelassen – die Bahn nach Osten: Rolle, 2 Bänder, Rolle (Fuß), 2 Schrägen hinauf,
    /// Rolle (Kopf, 3 Blöcke höher), 2 Bänder, Rolle, 2 Schrägen hinab, Rolle (wieder unten); die Zellen liegen bei x = 0 bis 12.
    /// </summary>
    private static Blocks LaneWorld(out List<(int X, int Y, ushort Id)> cells, int lift = 0)
    {
        var w = new Blocks();
        for (int x = -6; x <= 20; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = -3; y <= -1; y++)
            w.Map[new BlockPos(x, y, z)] = BlockIds.Stone;
        cells =
        [
            (0, 0, Roller(East)), (1, 0, Band(East)), (2, 0, Band(East)), (3, 0, Roller(East)), (4, 1, Up(East)), (5, 2, Up(East)), (6, 3, Roller(East)),
            (7, 3, Band(East)), (8, 3, Band(East)), (9, 3, Roller(East)), (10, 2, Down(East)), (11, 1, Down(East)), (12, 0, Roller(East)),
        ];
        cells = [.. cells.Select(c => (c.X, c.Y + lift, c.Id))];
        foreach (var (x, y, id) in cells) w.Map[new BlockPos(x, y, 0)] = id;
        return w;
    }

    /// <summary>Höhe der Oberfläche des Riemens in Pixeln (Weltkoordinaten) in der Spalte bei x, z = 0,5, nach den Flächen aller Zellen der Bahn dort; null, wenn dort kein Riemen ist.</summary>
    private static double? PhysicsAt(Blocks w, List<(int X, int Y, ushort Id)> cells, double x)
    {
        double? best = null;
        foreach (var (cx, cy, _) in cells)
        {
            if ((int)System.Math.Floor(x) != cx) continue;
            if (Belt.ProfileAt(w, new BlockPos(cx, cy, 0)).HeightAt((x - cx) * 16) is { } h) best = System.Math.Max(best ?? double.MinValue, cy * 16 + h);
        }
        return best;
    }

    /// <summary>Höhe der Oberfläche, die der Spieler sieht: von oben nach unten durch das gezeichnete Netz aller Zellen der Bahn bei (x, 0,5) bis zur ersten Fläche, die nach oben zeigt (Pixel, Weltkoordinaten).</summary>
    private static double? DrawnAt(MeshData m, double x, double z = 0.5)
    {
        double? best = null;
        int quads = m.VertexCount / 4;
        for (int q = 0; q < quads; q++)
        {
            var p = new (double X, double Y, double Z)[4];
            for (int c = 0; c < 4; c++)
            {
                int v = (q * 4 + c) * 3;
                p[c] = (m.Positions[v], m.Positions[v + 1], m.Positions[v + 2]);
            }
            if (m.Normals[q * 12 + 1] < 0.15f) continue; // nur Flächen, die nach oben zeigen
            foreach (var (a, b, c) in new[] { (0, 1, 2), (0, 2, 3) })
            {
                double det = (p[b].Z - p[c].Z) * (p[a].X - p[c].X) + (p[c].X - p[b].X) * (p[a].Z - p[c].Z);
                if (System.Math.Abs(det) < 1e-12) continue;
                double l1 = ((p[b].Z - p[c].Z) * (x - p[c].X) + (p[c].X - p[b].X) * (z - p[c].Z)) / det;
                double l2 = ((p[c].Z - p[a].Z) * (x - p[c].X) + (p[a].X - p[c].X) * (z - p[c].Z)) / det;
                double l3 = 1 - l1 - l2;
                if (l1 < -1e-9 || l2 < -1e-9 || l3 < -1e-9) continue;
                best = System.Math.Max(best ?? double.MinValue, (l1 * p[a].Y + l2 * p[b].Y + l3 * p[c].Y) * 16);
            }
        }
        return best;
    }

    /// <summary>Das feste Netz aller Zellen der Bahn, so gezeichnet wie im Chunk: jede Rolle nach ihren Nachbarn.</summary>
    private static MeshData DrawLane(Blocks w, List<(int X, int Y, ushort Id)> cells)
    {
        var m = new MeshData();
        foreach (var (x, y, id) in cells)
            Models.Emit(m, Models.BandContext(id, (dx, dy, dz) => w.GetBlock(x + dx, y + dy, dz)), x, y, 0, 1, 0, 4); // feste Modelle liegen in Pixeln von 0 bis 16: die Ecke des Blocks ist der Ursprung
        return m;
    }

    private static BlockPos FeetCell(Vec3d feet) => new((int)System.Math.Floor(feet.X), (int)System.Math.Floor(feet.Y - 0.05), (int)System.Math.Floor(feet.Z));

    private static PlayerBody Rider(Blocks w, Vec3d at, float spin) =>
        new()
        {
            Position = at,
            Yaw = -System.Math.PI / 2,
            Rider = p => Belt.CarryUnder(w, p, _ => spin),
            Ground = p => Belt.CellUnder(w, p) is { } lane ? Belt.Carry(w.GetBlock(lane.X, lane.Y, lane.Z), spin) : (0, 0),
        };

    /// <summary>Winkel zwischen zwei Richtungen in Grad (0 bis 180).</summary>
    private static double Turn(BandSeg a, BandSeg b)
    {
        double d = (System.Math.Atan2(b.H1 - b.H0, b.S1 - b.S0) - System.Math.Atan2(a.H1 - a.H0, a.S1 - a.S0)) * 180 / System.Math.PI;
        while (d > 180) d -= 360;
        while (d < -180) d += 360;
        return d;
    }

    /// <summary>Alle sechzehn Kombinationen der Nachbarn einer Rolle ergeben eine zusammenhängende Fläche mit Facetten bis 22,5° Knick, die an der Zellgrenze die Höhe des Nachbarn trifft.</summary>
    [Test]
    public static void ProfilesAreContinuousAndTangent()
    {
        var ties = new[] { Tie.None, Tie.Flat, Tie.Up, Tie.Down };
        double worstStep = 0;
        foreach (var rear in ties)
        foreach (var front in ties)
        foreach (bool model in new[] { false, true })
        {
            string name = $"Rolle hinten {rear}, vorn {front}{(model ? " (gezeichnet)" : "")}";
            var segs = BandPath.Top(rear, front, model);
            Assert.True(segs.Count >= 1, $"{name}: ein Linienzug");
            for (int k = 1; k < segs.Count; k++)
            {
                Assert.True(System.Math.Abs(segs[k].S0 - segs[k - 1].S1) < 1e-9 && System.Math.Abs(segs[k].H0 - segs[k - 1].H1) < 1e-9, $"{name}: Stück {k} schließt an");
                double turn = Turn(segs[k - 1], segs[k]);
                // Rundungen: Facetten von 22,5° (die erste und letzte nur halb: der Bogen berührt die Gerade tangential), nirgends ein Knick
                Assert.True(System.Math.Abs(turn) <= 22.51, $"{name}: Knick {turn:0.0}° an Stück {k}");
            }
            bool valley = rear != Tie.None && front != Tie.None && BandPath.Angle(front) > BandPath.Angle(rear); // dort ist es die Ausrundung, nicht die Trommel
            foreach (var s in segs.Where(s => s.Arc && !valley))
                Assert.True(System.Math.Abs(System.Math.Sqrt(s.S1 * s.S1 + s.H1 * s.H1) - BandPath.R) < 1e-9, $"{name}: die Ecken der Rundung liegen {BandPath.R} Pixel von der Welle");
            // Gerade Stücke neben einer Rundung berühren ihren Kreis (Tangente): Abstand der Geraden zur Welle = R
            foreach (var s in segs.Where(s => !s.Arc && System.Math.Abs(System.Math.Abs(Turn(s, new BandSeg(0, 0, 1, 0, false))) - 45) < 0.01 || !s.Arc && System.Math.Abs(s.H1 - s.H0) < 1e-9))
            {
                double dist = System.Math.Abs(s.S0 * s.H1 - s.S1 * s.H0) / s.Length;
                Assert.True(System.Math.Abs(dist - BandPath.R) < 1e-9, $"{name}: gerades Stück {BandPath.R} Pixel von der Welle (Tangente), ist {dist:0.0000}");
            }

            var prof = BandPath.Profile(Roller(East), BandPath.Mask(rear, front));
            double prev = prof.HeightAt(prof.First)!.Value;
            for (double s = prof.First; s <= prof.Last + 1e-9; s += 0.05)
            {
                double h = prof.HeightAt(System.Math.Min(s, prof.Last))!.Value;
                worstStep = System.Math.Max(worstStep, System.Math.Abs(h - prev) / 0.05);
                prev = h;
            }
            if (rear == Tie.Flat) Assert.True(System.Math.Abs(prof.HeightAt(0)!.Value - 13) < 1e-9, $"{name}: hinten auf Höhe der Nachbarzelle");
            if (front == Tie.Flat) Assert.True(System.Math.Abs(prof.HeightAt(16)!.Value - 13) < 1e-9, $"{name}: vorn auf Höhe der Nachbarzelle");
            if (rear is Tie.Up or Tie.Down) Assert.True(System.Math.Abs(prof.HeightAt(0)!.Value - (rear == Tie.Up ? 7.07107 : 23.07107)) < 1e-4, $"{name}: hinten auf Höhe der Nachbarschräge");
            if (front is Tie.Up or Tie.Down) Assert.True(System.Math.Abs(prof.HeightAt(16)!.Value - (front == Tie.Up ? 23.07107 : 7.07107)) < 1e-4, $"{name}: vorn auf Höhe der Nachbarschräge");
            Assert.True(rear == Tie.None == (prof.First > 1) && front == Tie.None == (prof.Last < 15), $"{name}: der Riemen endet nur dort, wo die Bahn endet");
        }
        // die erste Facette einer Rundung ist die steilste (78,75°): nirgends steiler als 5 : 1
        Assert.True(worstStep <= 5.1, $"nirgends senkrecht: steilste Stelle {worstStep:0.00} : 1");
    }

    /// <summary>An jeder Zellgrenze der Bahn (flach, Schräge, Rolle) hat die Fläche auf beiden Seiten dieselbe Höhe: keine Stufe, kein Spalt.</summary>
    [Test]
    public static void SurfaceMeetsTheNeighbourAtEveryCellBorder()
    {
        var w = LaneWorld(out var cells);
        double worst = 0;
        for (int i = 1; i < cells.Count; i++)
        {
            var (ax, ay, _) = cells[i - 1];
            var (bx, by, _) = cells[i];
            double a = ay * 16 + Belt.ProfileAt(w, new BlockPos(ax, ay, 0)).HeightAt(16)!.Value;
            double b = by * 16 + Belt.ProfileAt(w, new BlockPos(bx, by, 0)).HeightAt(0)!.Value;
            worst = System.Math.Max(worst, System.Math.Abs(a - b));
            Assert.True(System.Math.Abs(a - b) < 1e-4, $"Grenze zwischen x = {ax} und {bx}: hinten {a:0.000}, vorn {b:0.000} Pixel");
        }
        Console.WriteLine($"Zellgrenzen: größte Stufe {worst:0.0000} Pixel");
    }

    /// <summary>Gezeichnet = gerechnet: die Fläche, die man in der Bahn sieht (Netz aller Zellen), liegt überall auf der Fläche, nach der Spieler, Gegenstände und Kollision rechnen.</summary>
    [Test]
    public static void DrawnSurfaceIsTheCollisionSurface()
    {
        var w = LaneWorld(out var cells);
        var mesh = DrawLane(w, cells);
        double worst = 0, worstAt = 0;
        int compared = 0;
        for (double x = 0.001; x < 13; x += 0.01)
        {
            if (PhysicsAt(w, cells, x) is not { } physics) continue;
            double? drawn = DrawnAt(mesh, x);
            Assert.True(drawn is not null, $"x = {x:0.00}: an der Fläche liegt auch ein gezeichneter Riemen");
            double d = drawn!.Value - physics;
            if (System.Math.Abs(d) > System.Math.Abs(worst)) (worst, worstAt) = (d, x);
            compared++;
        }
        Console.WriteLine($"Gezeichnet gegen gerechnet: {compared} Stellen, größte Abweichung {worst:0.000} Pixel bei x = {worstAt:0.00}");
        Assert.True(compared > 800 && System.Math.Abs(worst) <= 0.3, $"gezeichnete Fläche und Kollisionsfläche weichen höchstens 0,3 Pixel voneinander ab (größte {worst:0.000} bei x = {worstAt:0.00})");
    }

    /// <summary>Alle Formen der Rolle (16 Nachbarschaften) bleiben unter dem Kasten von 60 Quadern, flimmern nicht und tragen Leisten nur auf geraden Stücken; Band und Schrägen auch.</summary>
    [Test]
    public static void ModelsStayInBudgetAndDoNotFlicker()
    {
        var rows = new List<string>();
        int worstStatic = 0, worstMoving = 0;
        var cases = new List<(string Name, ushort Id, int Mask)>
        {
            ("Band", Band(East), -1), ("Schräge hinauf", Up(East), -1), ("Schräge hinab", Down(East), -1),
        };
        foreach (var rear in new[] { Tie.None, Tie.Flat, Tie.Up, Tie.Down })
        foreach (var front in new[] { Tie.None, Tie.Flat, Tie.Up, Tie.Down })
            cases.Add(($"Rolle {rear}/{front}", Roller(East), BandPath.Mask(rear, front)));
        foreach (var (name, id, mask) in cases)
        {
            var body = mask < 0 ? Models.Block(id)! : Models.BandModel(id, mask);
            var driven = mask < 0 ? Models.Driven(id) : Models.Driven(id, mask);
            var spin = Models.Spinning(id);
            var runs = driven.Where(p => p.Kind == DriveKind.Run).ToList();
            var arcs = driven.Where(p => p.Kind == DriveKind.Orbit).ToList();
            var disc = driven.Where(p => p.Kind == DriveKind.Spin).ToList();
            int moving = driven.Sum(p => p.Boxes.Count);
            worstStatic = System.Math.Max(worstStatic, body.Count);
            worstMoving = System.Math.Max(worstMoving, moving);
            Assert.True(body.Count <= 60, $"{name}: höchstens 60 feste Quader ({body.Count})");
            Assert.True(moving <= 60 && runs.All(p => p.Boxes.Count <= 16) && arcs.All(p => p.Boxes.Count <= 8), $"{name}: bewegte Teile klein ({moving} Quader, davon Leisten je Stück {string.Join("+", runs.Select(p => p.Boxes.Count))}, auf Bögen {string.Join("+", arcs.Select(p => p.Boxes.Count))})");
            Assert.True(disc.Count == (id == Roller(East) ? 1 : 0), $"{name}: nur die Rolle hat eine drehende Scheibe");
            // Ruhestellung und mehrere Stellungen der Leisten und Scheiben: nichts flimmert
            foreach (float angle in new[] { 0f, 0.4f, 1.1f, 2.3f })
            {
                var m = new MeshData();
                var labels = new List<string>();
                void Add(IReadOnlyList<ModelBox> boxes, float ox, float oy, float oz, int dir, string what)
                {
                    int before = m.VertexCount / 4;
                    Models.Emit(m, boxes, ox, oy, oz, 1, 0, dir);
                    for (int b = 0; b < boxes.Count; b++)
                    for (int f = 0; f < 6 && labels.Count < m.VertexCount / 4; f++)
                        labels.Add($"{what} #{b}");
                }
                Add(body, 0, 0, 0, 4, "fest");
                foreach (var s in spin) Add(s.Boxes.Select(b => b.Spun(angle * 180 / MathF.PI)).ToList(), 0, 0, 0, s.Dir, "Welle");
                foreach (var p in driven)
                {
                    float v = Drive.Value(p, angle);
                    if (p.Kind == DriveKind.Run)
                    {
                        var (ax, ay, az) = Models.Turn(p.Dir, p.Axis);
                        float k = v / 16f / MathF.Sqrt(ax * ax + ay * ay + az * az);
                        Add(p.Boxes, ax * k, ay * k, az * k, p.Dir, "Leisten");
                    }
                    else
                    {
                        float turn = p.Kind == DriveKind.Orbit && p.Axis.X < 0 ? -v : v;
                        Add(p.Boxes.Select(b => b with { RotX = b.RotX + turn, Ox = p.Pivot.X, Oy = p.Pivot.Y, Oz = p.Pivot.Z }).ToList(), 0, 0, 0, p.Dir, p.Kind == DriveKind.Orbit ? "Leisten (Bogen)" : "Scheibe");
                    }
                }
                // eine Leiste, die am Stoß zweier Stücke vorbeiläuft, liegt für einen Augenblick in der Ebene der Stirnfläche der Lage darunter: das ist kein Zustand, nur im Ruhezustand wird es mitgeprüft
                var hits = FlickerTests.Pairs(m, labels).Where(h => angle == 0 || !(h.Contains("fest") && h.Contains("Leisten"))).ToList();
                Assert.True(hits.Count == 0, $"{name}, Stellung {angle:0.0}: {hits.Count} Paare flimmernder Flächen, z. B. {hits.FirstOrDefault()}");
            }
            rows.Add($"{name}: fest {body.Count}, Leisten {string.Join("+", runs.Select(p => p.Boxes.Count))}, Bogenleisten {string.Join("+", arcs.Select(p => p.Boxes.Count))}, Scheibe {disc.Sum(p => p.Boxes.Count)}, Welle {spin.Sum(p => p.Boxes.Count)}");
        }
        Console.WriteLine($"Quader je Stück (höchstens fest {worstStatic}, bewegt {worstMoving}):");
        foreach (var r in rows) Console.WriteLine("    " + r);
    }

    /// <summary>Die Rolle sieht nach ihren Nachbarn aus: Bahn zu Ende, daneben ein Band, daneben eine Schräge; das Modell im Chunk folgt demselben Schlüssel wie die Fläche.</summary>
    [Test]
    public static void RollerShapeFollowsItsNeighbours()
    {
        Assert.True(Models.HasBandContext(Roller(East)) && !Models.HasBandContext(Band(East)) && !Models.HasBandContext(Up(East)), "nur die Rolle richtet sich nach ihren Nachbarn");
        var seen = new Dictionary<int, IReadOnlyList<ModelBox>>();
        foreach (var rear in new[] { Tie.None, Tie.Flat, Tie.Up, Tie.Down })
        foreach (var front in new[] { Tie.None, Tie.Flat, Tie.Up, Tie.Down })
        {
            var w = new Blocks();
            w.Map[new BlockPos(5, 5, 5)] = Roller(East);
            if (rear != Tie.None) w.Map[new BlockPos(4, 5 + (rear == Tie.Up ? -1 : rear == Tie.Down ? 1 : 0), 5)] = rear == Tie.Flat ? Band(East) : rear == Tie.Up ? Up(East) : Down(East);
            if (front != Tie.None) w.Map[new BlockPos(6, 5 + (front == Tie.Up ? 1 : front == Tie.Down ? -1 : 0), 5)] = front == Tie.Flat ? Band(East) : front == Tie.Up ? Up(East) : Down(East);
            int mask = BandPath.MaskAt(w, 5, 5, 5, Roller(East));
            Assert.Equal(BandPath.Mask(rear, front), mask, $"Nachbarn {rear}/{front}: Maske");
            var model = Models.BandContext(Roller(East), (dx, dy, dz) => w.GetBlock(5 + dx, 5 + dy, 5 + dz));
            Assert.True(ReferenceEquals(model, Models.BandModel(Roller(East), mask)), $"Nachbarn {rear}/{front}: Modell nach der Maske");
            foreach (var (m, other) in seen)
                Assert.True(m == mask || !ReferenceEquals(other, model) && !other.SequenceEqual(model), $"Nachbarn {rear}/{front}: andere Form als Maske {m}");
            seen[mask] = model;
        }
        // eine Rolle zwischen zwei Schrägen ist wie eine Schrägzelle, zwischen zwei Bändern wie ein Band; ohne Nachbarn läuft der Riemen ganz um sie
        var up = BandPath.Profile(Roller(East), BandPath.Mask(Tie.Up, Tie.Up));
        var slope = BandPath.Profile(Up(East), 0);
        var flat = BandPath.Profile(Roller(East), BandPath.FlatThrough);
        for (double s = 0; s <= 16; s += 1)
        {
            Assert.True(System.Math.Abs(up.HeightAt(s)!.Value - slope.HeightAt(s)!.Value) < 1e-9, $"Rolle zwischen zwei Schrägen: gleich einer Schräge bei {s}");
            Assert.True(System.Math.Abs(flat.HeightAt(s)!.Value - Belt.SurfacePx) < 1e-9, $"Rolle zwischen zwei Bändern: so hoch wie ein Band bei {s}");
        }
        var alone = BandPath.Profile(Roller(East), BandPath.Alone);
        Assert.True(alone.First > 2 && alone.Last < 14 && System.Math.Abs(alone.Top - 13) < 1e-9, $"allein: ein Halbkreis um die Welle ({alone.First:0.0} bis {alone.Last:0.0})");
        // der Block im Inventar und im Symbol ist die allein stehende Rolle
        Assert.True(Models.Block(Roller(East))!.SequenceEqual(Models.BandModel(Roller(East), BandPath.Alone)), "als Block ohne Nachbarn: die ganze Trommel");
    }

    /// <summary>
    /// Der Spieler fährt auf der ganzen Bahn waagerecht, hinauf, waagerecht, hinab mit (echte Körperphysik, 60 Takte je Sekunde): die Höhe springt nirgends, die Füße stehen am Riemen,
    /// das Tempo entlang der Fläche ist das Tempo des Riemens, die Fahrt ruckelt nicht (Beschleunigung gleichmäßig, keine Vorzeichenwechsel der Bewegung).
    /// </summary>
    [Test]
    public static void PlayerRidesTheWholeLaneSmoothly()
    {
        var w = LaneWorld(out var cells);
        float spin = PowerNet.SteamSpin;
        double belt = Belt.Speed(spin);
        var body = Rider(w, new Vec3d(0.6, Belt.Surface, 0.5), spin);
        double dt = 1.0 / 60;
        var track = new List<(double T, Vec3d P, bool Ground)>();
        for (int i = 0; i < 60 * 40; i++)
        {
            body.Step(w, Idle, dt);
            track.Add((i * dt, body.Position, body.OnGround));
            if (body.Position.X > 12.78) break; // der Riemen endet am Ende der Trommel (13 Pixel hinter der Mitte der letzten Zelle)
        }
        double maxJump = 0, maxLag = double.MinValue, minLag = double.MaxValue, lagSum = 0, maxKink = 0, lastDy = 0;
        int lagN = 0, flips = 0, air = 0;
        double maxLagAt = 0;
        for (int i = 1; i < track.Count; i++)
        {
            double dy = track[i].P.Y - track[i - 1].P.Y;
            maxJump = System.Math.Max(maxJump, System.Math.Abs(dy));
            if (i > 1 && dy * lastDy < -1e-9 && System.Math.Abs(dy) > 1e-4 && System.Math.Abs(lastDy) > 1e-4) flips++;
            if (i > 1) maxKink = System.Math.Max(maxKink, System.Math.Abs(dy - lastDy));
            lastDy = dy;
            if (!track[i].Ground) air++;
            // die letzten Pixel des Riemens (der Rand der Trommel am Ende ist fast senkrecht) zählen nicht: dort sagt die Höhe an einem Ort nichts mehr
            if (track[i].P.X < 12.7 && PhysicsAt(w, cells, track[i].P.X) is { } s)
            {
                double lag = track[i].P.Y * 16 - s;
                if (lag > maxLag) maxLagAt = track[i].P.X;
                maxLag = System.Math.Max(maxLag, lag);
                minLag = System.Math.Min(minLag, lag);
                lagSum += lag;
                lagN++;
            }
        }
        double total = track[^1].T, maxSpeedErr = 0;
        // Tempo entlang der Fläche über je eine zehntel Sekunde, nur auf den geraden Stücken (nicht um die Rundungen der Trommeln)
        for (int i = 6; i < track.Count; i++)
        {
            var (a, b) = (track[i - 6].P, track[i].P);
            bool straight = (a.X > 0.8 && b.X < 2.4) || (a.X > 4.1 && b.X < 5.9) || (a.X > 7.6 && b.X < 8.9) || (a.X > 10.1 && b.X < 11.9);
            if (!straight) continue;
            double along = System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) / (6 * dt);
            maxSpeedErr = System.Math.Max(maxSpeedErr, System.Math.Abs(along - belt) / belt);
        }
        Console.WriteLine($"Fahrt: {total:0.00} s, größter Sprung je Takt {maxJump * 16:0.000} Pixel (Riemen bewegt sich {belt * dt * 16:0.000} Pixel je Takt), größter Ruck {maxKink * 16:0.000} Pixel, "
            + $"Füße über Riemen {minLag:0.00} bis {maxLag:0.00} Pixel (größter bei x = {maxLagAt:0.00}; Mittel {lagSum / lagN:0.00}), Takte in der Luft {air}, Vorzeichenwechsel {flips}, Tempo entlang der Fläche weicht höchstens {maxSpeedErr * 100:0.0} % ab");
        Assert.True(body.Position.X > 12.78 && body.Position.Y < 0.9 && body.Position.Y > 0.45, $"am Ende der Bahn angekommen, unten um die Trommel (x = {body.Position.X:0.00}, y = {body.Position.Y:0.000})");
        Assert.True(maxJump <= belt * dt * 1.05, $"nirgends schneller auf oder ab als der Riemen selbst läuft ({maxJump * 16:0.000} Pixel je Takt gegen {belt * dt * 16:0.000})");
        Assert.True(minLag >= -0.2 && maxLag <= 0.5 && lagSum / lagN <= 0.3, $"die Füße stehen auf dem Riemen: {minLag:0.00} bis {maxLag:0.00} Pixel darüber (Mittel {lagSum / lagN:0.00})");
        Assert.True(flips == 0, $"die Höhe geht nie rauf und gleich wieder runter ({flips} Vorzeichenwechsel)");
        Assert.True(air <= 3, $"der Spieler bleibt am Riemen ({air} Takte in der Luft)");
        Assert.True(maxKink <= belt * dt * 1.05 / 2, $"die Fahrt ruckelt nicht: die Höhenänderung springt nie um mehr als {belt * dt * 16 / 2:0.00} Pixel von Takt zu Takt ({maxKink * 16:0.000})");
        Assert.True(maxSpeedErr < 0.03, $"auf den geraden Stücken fährt er mit dem Tempo des Riemens (Abweichung {maxSpeedErr * 100:0.0} %)");
        // Weg am Riemen: waagerecht 3 + 3 Zellen und je zwei Schrägen zu 2 · 1,41 Zellen, dazu die Rundungen der Trommeln (zusammen etwa eine Zelle): gut 14 Zellen bei dem Tempo des Riemens
        double lane = total * belt;
        Console.WriteLine($"Weg am Riemen in {total:0.00} s bei {belt:0.000} Blöcken je Sekunde: {lane:0.0} Zellen");
        Assert.True(lane > 12.0 && lane < 16.0, $"die ganze Bahn in der Zeit, die das Tempo des Riemens verlangt: {total:0.00} s, das sind {lane:0.0} Zellen Weg am Riemen");
    }

    /// <summary>
    /// Steht man still auf dem Riemen, trägt er einen auf den Zellgrenzen und um die Trommeln ohne Hüpfer: von Fuß, Kopf und beiden Rollen zwischen den Schrägen aus Takt für Takt nachgemessen.
    /// </summary>
    [Test]
    public static void PlayerCarriedOverEveryJunction()
    {
        var w = LaneWorld(out var cells);
        float spin = PowerNet.SteamSpin;
        double dt = 1.0 / 60;
        // vier Übergänge: Band → Rolle → Schräge (Fuß), Schräge → Rolle → Band (Kopf), Band → Rolle → Schräge hinab, Schräge hinab → Rolle → Band
        foreach (var (name, from, to) in new[] { ("Fuß", 2.2, 4.8), ("Kopf", 5.2, 7.6), ("Beginn der Abfahrt", 8.2, 10.6), ("unten am Ende", 10.6, 12.3) })
        {
            double y0 = PhysicsAt(w, cells, from)! .Value / 16;
            var body = Rider(w, new Vec3d(from, y0, 0.5), spin);
            double maxJump = 0, prevY = body.Position.Y;
            int air = 0;
            // erst eine halbe Sekunde setzen lassen
            for (int i = 0; i < 30; i++) body.Step(w, Idle, dt);
            body.Position = new Vec3d(from, PhysicsAt(w, cells, from)!.Value / 16, 0.5);
            prevY = body.Position.Y;
            for (int i = 0; i < 60 * 12 && body.Position.X < to; i++)
            {
                body.Step(w, Idle, dt);
                if (i > 0) maxJump = System.Math.Max(maxJump, System.Math.Abs(body.Position.Y - prevY)); // der erste Takt nach dem Aufsetzen zählt nicht
                prevY = body.Position.Y;
                if (!body.OnGround) air++;
            }
            Assert.True(body.Position.X >= to - 0.2, $"{name}: kommt hinüber (x = {body.Position.X:0.00})");
            Assert.True(maxJump * 16 < 0.5, $"{name}: höchstens 0,5 Pixel Höhenänderung je Takt ({maxJump * 16:0.000})");
            Assert.True(air <= 2, $"{name}: bleibt am Riemen ({air} Takte in der Luft)");
        }
    }

    /// <summary>
    /// Vom Boden auf die Bahn und am Ende wieder hinunter: der Spieler geht (die Bahn steht auf dem Boden) auf die Rolle am Fuß – der Rand der Trommel liegt dort einen halben Block über dem Boden, genau die Stufe,
    /// die man ohne Sprung nimmt –, fährt über die ganze Bahn mit und steigt am Ende einfach ab. Nach dem Aufsteigen gibt es keine Stufe mehr.
    /// </summary>
    [Test]
    public static void PlayerStepsOntoAndOffTheLane()
    {
        var w = LaneWorld(out _);
        float spin = PowerNet.SteamSpin;
        double dt = 1.0 / 60;
        var body = Rider(w, new Vec3d(-1.6, 0, 0.5), spin);
        double prevY = body.Position.Y, stepOn = 0, onX = double.NaN, maxAfter = 0, maxY = 0;
        int air = 0;
        for (int i = 0; i < 60 * 40 && body.Position.X < 14.2; i++)
        {
            body.Step(w, new MoveInput(0.6, 0, false, false, false), dt);
            double dy = body.Position.Y - prevY;
            if (double.IsNaN(onX) && body.OnGround && body.Position.Y > 0.1) (onX, stepOn) = (body.Position.X, body.Position.Y); // erster Boden auf der Bahn: so hoch über dem Stein
            else if (!double.IsNaN(onX) && body.Position.X < 12.7) maxAfter = System.Math.Max(maxAfter, System.Math.Abs(dy));
            if (!double.IsNaN(onX) && body.Position.X < 12.7 && !body.OnGround) air++;
            maxY = System.Math.Max(maxY, body.Position.Y);
            prevY = body.Position.Y;
        }
        Console.WriteLine($"Auf und ab: aufgestiegen bei x = {onX:0.00} auf {stepOn * 16:0.0} Pixel Höhe, danach größte Höhenänderung je Takt {maxAfter * 16:0.00} Pixel, Takte in der Luft {air}, höchste Höhe {maxY:0.000}");
        Assert.True(!double.IsNaN(onX) && stepOn <= PlayerBody.StepHeight + 1.0 / 16 + 0.01, $"auf die Bahn: die Stufe am Rand der Trommel ist höchstens einen halben Block und ein Pixel ({stepOn * 16:0.0} Pixel bei x = {onX:0.00})");
        Assert.True(maxAfter * 16 <= 2.0, $"nach dem Aufsteigen keine Stufe: die Rundung der Trommel steigt er hinauf, höchstens 2 Pixel je Takt ({maxAfter * 16:0.00})");
        Assert.True(air <= 3, $"auf der Bahn bleibt er am Riemen ({air} Takte in der Luft)");
        Assert.True(body.Position.X >= 14 && body.OnGround && System.Math.Abs(body.Position.Y) < 0.01, $"am Ende wieder auf dem Boden (x = {body.Position.X:0.00}, y = {body.Position.Y:0.000})");
    }
}
