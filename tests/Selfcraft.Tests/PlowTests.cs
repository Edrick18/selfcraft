using System.Diagnostics;
using System.Net;
using System.Numerics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bronzezeit: Hakenpflug hinter dem Tier, und das Tier vor dem Karren.</summary>
public static class PlowTests
{
    private static ItemStack Plow(int worn = 0) => new(ItemIds.Plow, 1, worn);

    /// <summary>Eine Wiese mit Anna am westlichen Rand; vorn ist hier Osten (+X), quer dazu Z.</summary>
    internal sealed class Meadow : IDisposable
    {
        public const float East = -MathF.PI / 2, West = MathF.PI / 2;
        private readonly string _dir, _admin;
        public GameServer Server;
        public GameClient Anna;
        public BlockPos Feet;
        public readonly List<string> Said = [];

        public Meadow(ushort ground = BlockIds.Grass, string admin = "Anna")
        {
            _admin = admin;
            _dir = MechanicsTests.TempDir();
            (Server, Anna) = Open();
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -7; dz <= 7; dz++)
            for (int dx = -9; dx <= 20; dx++)
            {
                blocks.Add((At(dx, -2, dz), BlockIds.Dirt));
                blocks.Add((At(dx, -1, dz), ground));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((At(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => Anna.World.GetBlock(At(20, -1, 7)) == ground && Anna.World.GetBlock(At(20, 0, 7)) == BlockIds.Air, "Wiese");
        }

        private (GameServer, GameClient) Open()
        {
            var server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3, Admins = [_admin], SpawnCreatures = false,
            });
            server.Start();
            return (server, GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)));
        }

        public void Reopen()
        {
            Anna.Dispose();
            Server.Dispose();
            Said.Clear();
            (Server, Anna) = Open();
        }

        public BlockPos At(int dx, int dy, int dz) => Feet.Offset(dx, dy, dz);
        public Vec3d Spot(double dx, double dz) => new(Feet.X + dx, Feet.Y, Feet.Z + dz);

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) Said.Add(c.Text); });
        public void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 15000);

        public void Hand(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Until(() => Assert.Placed(Anna.Inventory[0], stack) && Anna.Inventory.Selected == 0, "in der Hand");
        }

        /// <summary>Ein zahmes Tier im Halfter, geführt von Anna.</summary>
        public int Beast(EntityKind kind, double dx, double dz, byte variant = Livestock.Female)
        {
            int id = Server.SpawnAnimalForTest(kind, variant, Spot(dx, dz), 3);
            Server.HarnessForTest(id);
            Until(() => Anna.Entities.GetValueOrDefault(id)?.Harness is { On: true }, "Tier im Halfter");
            return id;
        }

        public void Stand(double dx, double dz, float yaw)
        {
            Anna.SendMove(Spot(dx, dz), yaw, 0);
            Until(() => Server.PositionForTest("Anna") is { } p && (p - Spot(dx, dz)).Length < 0.01, "Anna steht");
        }

        /// <summary>
        /// Stellt Anna dorthin und wartet, bis davor nichts mehr unterwegs ist: Eine ältere Meldung, die erst bei angehaltenem Server ankommt, stellte sie
        /// mitten in der Fahrt zurück.
        /// </summary>
        private void Arrive(Vec3d to, float yaw)
        {
            var mark = to + new Vec3d(0.0001 * ++_arrivals, 0, 0); // daran ist gerade diese Meldung zu erkennen
            Anna.SendMove(mark, yaw, 0);
            Until(() => Server.PositionForTest("Anna") is { } at && (at - mark).Length < 1e-6, "Anna steht bereit");
        }

        private int _arrivals;

        /// <summary>Geht wie ein Spieler in kleinen Schritten von einer Stelle zur anderen, ebenfalls Takt für Takt.</summary>
        public void Walk(double x0, double z0, double x1, double z1, double speed, float yaw)
        {
            double length = System.Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            Arrive(Spot(x0, z0), yaw);
            Server.HoldForTest(() =>
            {
                for (double t = 0; t < 1;)
                {
                    t = System.Math.Min(1, t + speed / GameServer.TicksPerSecond / length);
                    Server.WalkForTest("Anna", Spot(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t), yaw: yaw);
                    Server.StepForTest();
                }
            });
        }

        /// <summary>
        /// Geht hinter dem Pflug her, bis Anna an dieser Stelle (X) ist. Wie im Spiel gibt das Tier den Schritt vor (<see cref="Draft.PlowmanSpeed"/>).
        /// Gerechnet wird Takt für Takt mit angehaltenem Server: Nach der Uhr gegangen, lief Anna auf einem vollen Rechner dem Gespann davon.
        /// <paramref name="bunch"/>: so viele Takte lang kommt auf einer schlechten Leitung nichts an, dann alles auf einmal (Annas Schritte beim Server,
        /// das Tier auf ihrem Bildschirm).
        /// </summary>
        public void Drive(int animal, double x0, double dz, double x1, bool sneak = false, int bunch = 1)
        {
            float yaw = x1 > x0 ? East : West;
            var kind = Anna.Entities[animal].Kind;
            double x = x0, lead = 0;
            Arrive(Spot(x0, dz), yaw);
            Server.HoldForTest(() =>
            {
                Server.WalkForTest("Anna", Spot(x0, dz), sneak, yaw);
                Vec3d Beast() => Server.DraftForTest(animal)!.Value.At;
                var seen = Beast();
                for (int tick = 1; x != x1; tick++)
                {
                    double step = Draft.PlowmanSpeed(kind, Livestock.Female, seen - Spot(x, dz), yaw) / GameServer.TicksPerSecond;
                    x = x1 > x0 ? System.Math.Min(x1, x + step) : System.Math.Max(x1, x - step);
                    if (x == x1 || tick % bunch == 0) seen = Beast();
                    if (x == x1 || tick % bunch == 0) Server.WalkForTest("Anna", Spot(x, dz), sneak, yaw);
                    Server.StepForTest();
                    Assert.True(tick < 20 * GameServer.TicksPerSecond, $"das Gespann kommt voran (x = {x:0.0})");
                }
                lead = System.Math.Abs(Beast().X - Spot(x1, dz).X);
            });
            // Nach ein paar Blöcken hat das Tier Abstand gewonnen: Der Pflüger geht hinter dem Griff, nicht neben dem Baum
            double grip = Draft.ShareBehind(Creatures.Get(kind).HalfWidth) + Models.PlowGripBehind;
            if (System.Math.Abs(x1 - x0) > 8 && bunch == 1) Assert.True(lead > grip + 0.2 && lead < grip + 1.2, $"der Pflüger geht {lead - grip:0.00} Blöcke hinter dem Griff");
            // Anna sieht das Feld, wie es jetzt am Server ist
            Until(() =>
            {
                bool same = true;
                Server.HoldForTest(() =>
                {
                    for (int dz = -7; dz <= 7; dz++)
                    for (int dx = -9; dx <= 20; dx++)
                        same &= Server.BlockForTest(At(dx, -1, dz)) == Anna.World.GetBlock(At(dx, -1, dz)) && Server.BlockForTest(At(dx, 0, dz)) == Anna.World.GetBlock(At(dx, 0, dz));
                });
                return same;
            }, "Anna sieht das Feld");
        }

        public bool Acre(int dx, int dz) => Soil.IsFarmland(Anna.World.GetBlock(At(dx, -1, dz)));

        /// <summary>Was in diesem Rechteck Acker ist: je Reihe (Z) die gepflügten Spalten.</summary>
        public Dictionary<int, List<int>> Rows()
        {
            var rows = new Dictionary<int, List<int>>();
            for (int dz = -7; dz <= 7; dz++)
            for (int dx = -9; dx <= 20; dx++)
                if (Acre(dx, dz)) (rows.TryGetValue(dz, out var l) ? l : rows[dz] = []).Add(dx);
            return rows;
        }

        public int Owned(ushort id) => Enumerable.Range(0, Anna.Inventory.Size).Where(i => Anna.Inventory[i].Id == id).Sum(i => Anna.Inventory[i].Count);

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void OxPlowsFasterThanTheHoeAndThePlowOutlastsIt()
    {
        double hoe = 1 / 0.22; // so oft wirkt die gedrückte Taste je Sekunde (PlayerController.PlaceRepeat)
        foreach (byte v in new[] { Livestock.Female, Livestock.Male })
            Assert.True(Draft.PlowRows(EntityKind.Cattle) * Draft.PlowSpeed(EntityKind.Cattle, v) > hoe * 1.5, "ein Rind pflügt gut anderthalbmal so schnell, wie man hackt");
        Assert.True(Draft.PlowSpeed(EntityKind.Cattle, Livestock.Male) > Draft.PlowSpeed(EntityKind.Cattle, Livestock.Female), "der Stier zieht schneller");
        foreach (var kind in new[] { EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig }) Assert.Equal(1, Draft.PlowRows(kind), $"{kind}: eine Reihe");
        Assert.True(ItemRegistry.Get(ItemIds.Plow).Durability >= 2 * ItemRegistry.All.First(d => d.Name == "Bronzehacke").Durability, "hält doppelt so lange wie die Bronzehacke");
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.Plow);
        Assert.True(recipe.Inputs.Contains(Metals.Ingot(Metal.Bronze)) && recipe.Inputs.Contains(Recipes.AnyLog), "aus Holz und Bronze");

        // Der Pflug läuft nach: gerade gezogen zeigt er bald wie das Tier, im Stehen dreht er sich nicht
        Assert.True(System.Math.Abs(Draft.WrapAngle(Draft.Trail(0.8, 0, 5))) < 0.02 && System.Math.Abs(Draft.Trail(0.8, 0, 0) - 0.8) < 1e-9, "läuft nach");
        Assert.True(System.Math.Abs(Draft.WrapAngle(Draft.Trail(System.Math.PI - 0.1, -System.Math.PI + 0.1, 0) - (System.Math.PI - 0.1))) < 1e-9, "über Süden hinweg");

        // Untergepflügter Bewuchs düngt etwas, weniger als eine Gabe Mist; nackte Erde nicht
        var turf = Draft.PlowedUnder(BlockIds.Grass, BlockIds.Air);
        var tall = Draft.PlowedUnder(BlockIds.Grass, BlockIds.TallGrass);
        Assert.True(turf.N > 0 && tall.N > turf.N && tall.N < 20 && Draft.PlowedUnder(BlockIds.Dirt, BlockIds.Air) == default, "Grasnarbe und Gras");
    }

    [Test]
    public static void HarnessFitsEveryAnimalThatPulls()
    {
        foreach (var kind in new[] { EntityKind.Cattle, EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig })
        for (byte breed = 0; breed < Breeds.Count(kind); breed++)
        foreach (byte v in new[] { Livestock.Female, Livestock.Male })
        {
            var f = AnimalFigures.Of(kind, v, breed)!;
            var h = Models.DraftHarness(f, yoke: kind == EntityKind.Cattle);
            var body = f.Positions.Where((_, i) => f.Parts[i] == Joint.Body).Select(p => p * f.Scale).ToList();
            float wide = body.Max(p => p.X), top = body.Max(p => p.Y), front = body.Min(p => p.Z), back = body.Max(p => p.Z);
            Assert.True(h.Ring.X > 0.1f && h.Ring.X < wide + 0.25f && h.Ring.Y > 0.2f && h.Ring.Y < top && h.Ring.Z > front && h.Ring.Z < front + (back - front) * 0.6f, $"{kind} {v} Rasse {breed}: Ring gleich hinter der Schulter {h.Ring}");
            Assert.True(h.Boxes.All(b => float.IsFinite(b.X0 + b.Y1 + b.Z0) && b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0), $"{kind} {v} Rasse {breed}: heile Quader");
        }
    }

    /// <summary>
    /// Jeder Riemen liegt auf dem Fell, im Stehen, beim Grasen und in jedem Teil eines Schritts unter Zug, auch wenn die Schulterblätter darunter
    /// gleiten: höchstens zwei Drittel eines Bildpunkts davon weg, und keiner verschwindet darin. Der Gurt sitzt stramm unter dem Bauch: gerade darüber
    /// ist nach höchstens einem Zwanzigstel Fell, auch wenn daneben Zotteln tiefer hängen.
    /// </summary>
    [Test]
    public static void HarnessLiesOnTheCoat()
    {
        const float Loose = 0.04f;
        var pose = new AnimalPose();
        var wrong = new List<string>();
        foreach (var kind in new[] { EntityKind.Cattle, EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig })
        for (byte breed = 0; breed < Breeds.Count(kind); breed++)
        foreach (byte v in new[] { Livestock.Female, Livestock.Male })
        {
            var f = AnimalFigures.Of(kind, v, breed)!;
            var h = Models.DraftHarness(f, yoke: kind == EntityKind.Cattle);
            var mesh = new MeshData();
            Models.Emit(mesh, h.Boxes, 0, 0, 0, 1, 0);
            Vector3 Corner(int i) => new Vector3(mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2]) / f.Scale;
            var trunk = f.Positions.Where((p, i) => f.Parts[i] == Joint.Body && System.Math.Abs(p.Z - h.Ring.Z) < 0.35f).ToList();
            float hang = (trunk.Max(p => p.Y) - trunk.Min(p => p.Y)) / 20;
            double still = 0, graze = 0;
            while (AnimalMotion.GrazeAt(still, 3) > 0) still += 0.05;
            while (AnimalMotion.GrazeAt(graze, 3) < 1) graze += 0.05;
            var poses = new List<(string, double, double, double)> { ("im Stehen", 0, 0, still), ("beim Grasen", 0, 0, graze + 0.5) };
            for (int i = 0; i < 12; i++) poses.Add(($"unter Zug {i}", (i + 0.5) / 12, 3.1, 0));
            foreach (var (name, phase, speed, time) in poses)
            {
                AnimalMotion.Set(pose, f.Gait, phase, speed, time, 3);
                var skin = f.Posed(pose).Positions;
                var body = f.Matrices(pose)[f.IndexOf(Joint.Body)];
                var coat = Enumerable.Range(0, skin.Length / 24).Where(b => f.Parts[b * 24] is Joint.Body or Joint.Neck or Joint.FrontLeft or Joint.FrontRight).Select(b => skin[(b * 24)..(b * 24 + 24)]).ToArray();
                var girth = h.Boxes[0];
                for (int k = 0; k <= 4 && speed == 0; k++)
                {
                    var from = Vector3.Transform(new Vector3(0, girth.Y1, float.Lerp(girth.Z0, girth.Z1, 0.1f + k * 0.2f)) / 16 / f.Scale, body);
                    var up = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, body));
                    int n = 0;
                    while (n < 200 && !coat.Any(c => Away(c, from + up * (n * 0.001f)) == 0)) n++;
                    if (n * 0.001f > hang) wrong.Add($"{kind} {v} Rasse {breed} {name}: der Gurt hängt {n * 0.001f * f.Scale * 16:0.00} Bildpunkte unter dem Bauch");
                }
                var straps = Enumerable.Range(0, h.Straps).Select(b => Enumerable.Range(0, 24).Select(i => Vector3.Transform(Corner(b * 24 + i), body)).ToArray()).ToArray();
                for (int b = 0; b < h.Straps; b++)
                {
                    var at = straps[b];
                    var middle = at.Aggregate(Vector3.Zero, (x, y) => x + y) / 24;
                    float longest = Enumerable.Range(0, 6).Max(s => System.Math.Max((at[s * 4 + 1] - at[s * 4]).Length(), (at[s * 4 + 3] - at[s * 4]).Length()));
                    // die Fläche zum Fell hin liegt ihm am nächsten; gemessen wird entlang ihrer Mitte, außer wo ein anderer Riemen darunter liegt
                    float best = float.MaxValue, seen = 0;
                    for (int side = 0; side < 24; side += 4)
                    {
                        Vector3 u = at[side + 1] - at[side], w = at[side + 3] - at[side], along = u.Length() > w.Length() ? u : w, mid = (at[side] + at[side + 2]) / 2;
                        seen = System.Math.Max(seen, coat.Min(c => Away(c, mid)));
                        if (along.Length() < longest * 0.6f) continue;
                        float far = 0;
                        for (int k = 0; k <= 12; k++)
                        {
                            var p = mid + along * ((k / 12f - 0.5f) * 0.94f);
                            float d = coat.Min(c => Away(c, p));
                            if (d > far && !straps.Any(o => o != at && Away(o, p) == 0)) far = d;
                        }
                        best = System.Math.Min(best, far);
                    }
                    Assert.True(best < 1, $"{kind} {v} Rasse {breed} {name}: Riemen {b} ist gemessen");
                    if (best > Loose) wrong.Add($"{kind} {v} Rasse {breed} {name}: Riemen {b} steht {best * 16:0.00} Bildpunkte ab bei {middle * 16}");
                    if (seen < 0.004f && name == "im Stehen") wrong.Add($"{kind} {v} Rasse {breed} {name}: Riemen {b} steckt im Fell bei {middle * 16}");
                }
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));

        // Abstand eines Punkts zu einem Quader aus sechs Flächen; 0, wenn er darin steckt
        static float Away(Vector3[] box, Vector3 p)
        {
            float sum = 0;
            var middle = (box[0] + box[2] + box[4] + box[6] + box[8] + box[10] + box[12] + box[14] + box[16] + box[18] + box[20] + box[22]) / 12;
            for (int side = 0; side < 24; side += 4)
            {
                var normal = Vector3.Normalize(Vector3.Cross(box[side + 1] - box[side], box[side + 3] - box[side]));
                if (Vector3.Dot(normal, box[side] - middle) < 0) normal = -normal;
                if (Vector3.Dot(p - box[side], normal) is > 0 and var off) sum += off * off;
            }
            return System.MathF.Sqrt(sum);
        }
    }

    [Test]
    public static void OxPlowsTwoRowsWhileThePlowmanWalks()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Server.SetBlocks((m.At(8, 0, 0), BlockIds.TallGrass));
        m.Until(() => m.Anna.World.GetBlock(m.At(8, 0, 0)) == BlockIds.TallGrass, "hohes Gras");
        m.Hand(Plow(100));
        m.Stand(0, 0.2, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Plow } h && h.LedBy == m.Anna.PlayerId && m.Anna.Inventory[0].IsEmpty, "der Pflug hängt am Tier");

        // Er steht: nichts geschieht. Er geht: das Tier läuft voraus, unter der Schar wird Acker
        Thread.Sleep(400);
        m.Pump();
        Assert.True(m.Rows().Count == 0, "im Stehen pflügt es nicht");
        m.Drive(cow, 0, 0.2, 12);
        m.Until(() => m.Acre(12, 0), "bis ans Ende gepflügt");
        var cowAt = m.Server.DraftForTest(cow)!.Value.At;
        Assert.True(cowAt.X - m.Spot(12, 0).X is > 1.5 and < 4.5, $"das Tier läuft voraus ({cowAt.X - m.Spot(12, 0).X:0.0})");
        Thread.Sleep(600); // es rollt noch einen Schritt aus
        m.Pump();
        var rows = m.Rows();
        Assert.True(rows.Count == 2 && rows.ContainsKey(-1) && rows.ContainsKey(0), $"zwei Reihen nebeneinander, links und rechts der Linie ({string.Join(", ", rows.Keys)})");
        Assert.True(rows.Values.All(r => r.Count >= 9 && r[^1] - r[0] == r.Count - 1), $"ohne Lücken ({string.Join(" | ", rows.Select(r => string.Join(",", r.Value)))})");
        Assert.Equal(BlockIds.Air, m.Anna.World.GetBlock(m.At(8, 0, 0)), "das hohe Gras ist untergepflügt");
        int tilled = rows.Values.Sum(r => r.Count);
        Assert.Equal(100 + tilled, m.Server.PlowForTest(cow)!.Value.Plow.Data, "je Feld ein Punkt Abnutzung");

        // Untergepflügtes geht in den Vorrat des Bodens
        Assert.True(m.Server.SoilDetailsAt(m.At(8, -1, 0))!.Value.Pending.N > m.Server.SoilDetailsAt(m.At(9, -1, 0))!.Value.Pending.N
            && m.Server.SoilDetailsAt(m.At(9, -1, 0))!.Value.Pending.N > 0, "Bewuchs düngt den Acker");

        // Angehalten steht das Tier, und geduckt hebt der Pflüger die Schar an
        Thread.Sleep(300);
        var rest = m.Server.DraftForTest(cow)!.Value.At;
        Thread.Sleep(500);
        Assert.True((m.Server.DraftForTest(cow)!.Value.At - rest).Length < 0.05, "steht der Pflüger, steht das Tier");
        m.Drive(cow, 12, 0.2, 16, sneak: true);
        m.Until(() => !m.Anna.Entities[cow].PlowDown, "geduckt ist die Schar angehoben");
        Assert.True(!m.Acre(16, 0), "und reißt nichts auf");
    }

    /// <summary>Hält der Pflüger inne und geht zögernd weiter, wartet das Tier auf ihn. Die Schar bleibt dabei im Boden, sonst hüpfte der Pflug.</summary>
    [Test]
    public static void TheShareStaysInTheSoilWhileThePlowmanHesitates()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(Plow());
        m.Stand(0, 0.2, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Drive(cow, 0, 0.2, 5);
        Assert.True(m.Server.PlowForTest(cow)!.Value.Down, "die Schar geht im Boden");
        m.Server.HoldForTest(() =>
        {
            const double Dt = 1.0 / GameServer.TicksPerSecond;
            double x = 5;
            foreach (double speed in new[] { 0, 0.9, 0, 1.4, 0.7, 0, 3 })
            {
                // zuletzt steht das Tier ein Stück zu weit vorn, und der Pflüger geht los
                if (speed == 3) m.Server.MoveAnimalForTest(cow, m.Server.DraftForTest(cow)!.Value.At + new Vec3d(0.8, 0, 0));
                for (double now = 0; now < 0.7; now += Dt)
                {
                    m.Server.WalkForTest("Anna", m.Spot(x += speed * Dt, 0.2), yaw: Meadow.East);
                    m.Server.StepForTest();
                    Assert.True(m.Server.PlowForTest(cow)!.Value.Down, $"bei {speed:0.0} Blöcken je Sekunde nach {now:0.00} s hebt sie sich nicht");
                }
            }
        });
    }

    [Test]
    public static void TurnedAroundTheTeamTakesTheNextFreshRowsAndThePlowComesOff()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(Plow(100));
        m.Stand(0, 0.2, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Drive(cow, 0, 0.2, 10);
        m.Drive(cow, 10, 0.2, 2); // umgedreht: Das Gespann geht im Bogen herum und nimmt die freie Bahn daneben
        var rows = m.Rows();
        Assert.True(rows.Count == 4 && rows.Keys.Max() - rows.Keys.Min() == 3, $"daneben zwei neue Reihen, keine doppelt ({string.Join(", ", rows.Keys)})");
        // Wann das Rind anzieht, hängt am Takt: Die erste Furche beginnt bei 3 oder 4
        Assert.True(rows.Values.All(r => Enumerable.Range(4, 4).All(r.Contains)), $"über die ganze Mitte ({string.Join("; ", rows.Select(r => $"Reihe {r.Key}: {string.Join(" ", r.Value.Order())}"))})");

        // Der nächste Klick nimmt ihn ab, mit seiner Abnutzung (erst muss das Gespann ausgerollt sein)
        Thread.Sleep(600);
        int worn = m.Server.PlowForTest(cow)!.Value.Plow.Data;
        m.Server.MoveAnimalForTest(cow, m.Spot(3, 0.5));
        m.Until(() => m.Server.DraftForTest(cow)!.Value.At.X < m.Spot(4, 0).X, "in Reichweite");
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.None, On: true } && m.Anna.Inventory[0] == Plow(worn), "der Pflug ist wieder in der Hand");
    }

    /// <summary>
    /// Auf einer schlechten Leitung kommen Annas Schritte beim Server in Schüben an, und sie sieht das Tier verspätet. Die Furche hat trotzdem keine
    /// Lücken, und nach dem Wenden geht das Gespann auf die Bahn daneben.
    /// </summary>
    [Test]
    public static void TheFurrowHasNoGapsOnABadLine()
    {
        foreach (int bunch in new[] { 3, 6, 10 })
        {
            using var m = new Meadow();
            int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
            m.Hand(Plow(100));
            m.Stand(0, 0.2, Meadow.East);
            m.Anna.UseEntity(cow);
            m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
            m.Drive(cow, 0, 0.2, 12, bunch: bunch);
            m.Drive(cow, 12, 0.2, 2, bunch: bunch);
            var rows = m.Rows();
            string All() => string.Join("; ", rows.Select(r => $"Reihe {r.Key}: {string.Join(" ", r.Value.Order())}"));
            Assert.True(rows.Count == 4 && rows.Keys.Max() - rows.Keys.Min() == 3, $"Schübe von {bunch * 50} ms: vier Reihen nebeneinander ({All()})");
            Assert.True(rows.Values.All(r => r.Max() - r.Min() == r.Count - 1 && r.Count >= 6), $"Schübe von {bunch * 50} ms: ohne Lücken ({All()})");
        }
    }

    [Test]
    public static void GoatPlowsOneRowAndSparesThePavement()
    {
        using var m = new Meadow();
        int goat = m.Beast(EntityKind.Goat, 1.5, 0.5);
        // In der Bahn liegt eine Pflasterplatte, zu beiden Seiten steht ein Stück Zaun
        m.Server.SetBlocks((m.At(6, -1, 0), BlockIds.Stone), (m.At(4, 0, 1), BlockIds.WattleFence), (m.At(4, 0, -1), BlockIds.WattleFence));
        m.Until(() => m.Anna.World.GetBlock(m.At(4, 0, -1)) == BlockIds.WattleFence, "Hindernisse");
        m.Hand(Plow());
        m.Stand(0, 0.5, Meadow.East);
        m.Anna.UseEntity(goat);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Drive(goat, 0, 0.5, 11);
        m.Until(() => m.Acre(11, 0), "gepflügt");
        var rows = m.Rows();
        Assert.True(rows.Count == 1 && rows.ContainsKey(0), $"eine Reihe ({string.Join(", ", rows.Keys)})");
        Assert.True(!rows[0].Contains(6) && m.Anna.World.GetBlock(m.At(6, -1, 0)) == BlockIds.Stone, "Pflaster bleibt Pflaster");
        Assert.True(rows[0].Contains(5) && rows[0].Contains(7), "davor und dahinter ist gepflügt");
    }

    [Test]
    public static void PlowStopsAtFencesAndUnderBlocks()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 1);
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -7; dz <= 7; dz++) blocks.Add((m.At(8, 0, dz), BlockIds.WattleFence)); // quer über die ganze Wiese
        blocks.Add((m.At(4, 0, 1), BlockIds.Torch)); // steht auf dem Feld und bleibt stehen
        m.Server.SetBlocks([.. blocks]);
        m.Until(() => m.Anna.World.GetBlock(m.At(4, 0, 1)) == BlockIds.Torch, "Zaun");
        m.Hand(Plow());
        m.Stand(0, 1, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Walk(0, 1, 7.4, 1, 1.2, Meadow.East);
        Thread.Sleep(300);
        m.Pump();
        var at = m.Server.DraftForTest(cow)!.Value.At;
        Assert.True(at.X < m.Spot(8, 0).X && System.Math.Abs(at.Y - m.Feet.Y) < 0.1, "das Tier bleibt vor dem Zaun stehen und hüpft nicht");
        var rows = m.Rows();
        Assert.True(rows.Count > 0 && rows.Values.All(r => r.All(x => x < 8)), $"jenseits des Zauns bleibt Gras ({string.Join("; ", rows.Select(r => $"Reihe {r.Key}: {string.Join(" ", r.Value.Order())}"))})");
        Assert.True(!m.Acre(4, 1) && m.Anna.World.GetBlock(m.At(4, 0, 1)) == BlockIds.Torch, "unter der Fackel bleibt der Boden, wie er ist");
    }

    [Test]
    public static void PlowTurnsNothingBehindAFence()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 1);
        m.Hand(Plow());
        m.Stand(0, 1, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Drive(cow, 0, 1, 3);
        // Das Tier ist schon jenseits des Zauns, die Schar hinter ihm noch davor: wie beim Schwenken um eine Ecke
        var fence = Enumerable.Range(-7, 15).Select(dz => (m.At(8, 0, dz), BlockIds.WattleFence)).ToArray();
        m.Server.SetBlocks(fence);
        m.Server.MoveAnimalForTest(cow, m.Spot(9.7, 1));
        m.Until(() => m.Anna.World.GetBlock(m.At(8, 0, 1)) == BlockIds.WattleFence && m.Anna.Entities[cow].Position.X > m.Spot(9.5, 0).X, "der Zaun steht dazwischen");
        m.Stand(5.9, 1, Meadow.East);
        m.Walk(5.9, 1, 7.4, 1, 1.2, Meadow.East);
        m.Until(() => m.Server.PlowForTest(cow)!.Value.Share.X > m.Spot(7.9, 0).X, "die Schar ist bis an den Zaun gekommen");
        Thread.Sleep(300);
        m.Pump();
        Assert.True(!m.Acre(7, 0) && !m.Acre(7, 1), "vor dem Zaun bleibt Gras");
        // Auf der anderen Seite geht es weiter
        m.Stand(9, 1, Meadow.East);
        m.Drive(cow, 9, 1, 12);
        m.Until(() => m.Acre(12, 0) && m.Acre(12, 1), "jenseits pflügt es wieder");
    }

    [Test]
    public static void PlowWearsOutAndDropsWithTheAnimal()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 1);
        m.Hand(Plow(Draft.PlowUses - 4));
        m.Stand(0, 1, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Drive(cow, 0, 1, 8);
        m.Until(() => m.Said.Any(t => t.Contains("zerbrochen")) && m.Anna.Entities[cow].Harness is { Work: DraftWork.None, LedBy: > 0 }, "zerbrochen, das Tier bleibt am Seil");
        Assert.Equal(4, m.Rows().Values.Sum(r => r.Count), "vier Felder schaffte er noch");
        Assert.Equal(0, m.Owned(ItemIds.Plow), "nichts kommt zurück");

        // Stirbt das Tier, bleibt der Pflug liegen
        int goat = m.Beast(EntityKind.Goat, 9, 1);
        m.Hand(Plow(7));
        m.Anna.UseEntity(goat);
        m.Until(() => m.Anna.Entities[goat].Harness is { Work: DraftWork.Plow }, "an der Ziege");
        m.Hand(new ItemStack(Metals.Tool(Metal.Iron, MetalTool.Sword), 1));
        for (int i = 0; i < 40 && m.Anna.Entities.ContainsKey(goat); i++)
        {
            m.Server.MoveAnimalForTest(goat, m.Spot(9, 1));
            m.Anna.Attack(goat);
            Thread.Sleep(250);
            m.Pump();
        }
        m.Until(() => m.Owned(ItemIds.Plow) == 1 || m.Anna.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Plow), "der Pflug liegt da");
    }

    [Test]
    public static void PlowAndCartStayHitchedAfterLoading()
    {
        using var m = new Meadow();
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(Plow(42));
        m.Stand(0, 0.5, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Plow }, "Pflug am Rind");
        int goat = m.Beast(EntityKind.Goat, 1, 3), cart = PlaceCart(m, 0, 2);
        m.Hand(default);
        m.Anna.UseEntity(goat);
        m.Until(() => m.Anna.Entities[goat].Harness is { LedBy: > 0 }, "die Ziege am Seil");
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Anna.Entities[cart].BehindAnimal == goat, "Karren hinter der Ziege, nicht hinter dem Rind mit dem Pflug");
        Assert.Equal(goat, m.Server.CartAnimalForTest(cart), "am Server");

        m.Reopen();
        ClientEntity? One(EntityKind kind) => m.Anna.Entities.Values.FirstOrDefault(e => e.Kind == kind);
        m.Until(() => One(EntityKind.Cattle) is { Harness: { Work: DraftWork.Plow, LedBy: 0 } } && One(EntityKind.Cart) is { BehindAnimal: > 0 } c && c.BehindAnimal == One(EntityKind.Goat)?.Id, "beides hängt noch");
        var ox = One(EntityKind.Cattle)!;
        Assert.Equal(42, m.Server.PlowForTest(ox.Id)!.Value.Plow.Data, "mit seiner Abnutzung");
        m.Hand(default);
        m.Anna.UseEntity(ox.Id);
        m.Until(() => ox.Harness is { Work: DraftWork.Plow, LedBy: > 0 }, "der erste Klick nimmt das Gespann wieder auf");
        m.Anna.UseEntity(ox.Id);
        m.Until(() => m.Anna.Inventory[0] == Plow(42), "der zweite nimmt den Pflug ab");
    }

    /// <summary>Was schon den Pflug oder den Karren zieht, geht nicht an den Göpel; losgemacht schon.</summary>
    [Test]
    public static void GinTakesNoAnimalThatPullsAlready()
    {
        using var m = new Meadow();
        var gin = m.At(6, 0, 0);
        m.Server.SetBlocks((gin, BlockIds.Gin), (gin.Offset(0, 1, 0), BlockIds.GinTop));
        int cow = m.Beast(EntityKind.Cattle, 3, 1.5), cart = PlaceCart(m, 2, 3);
        m.Hand(Plow());
        m.Stand(2.5, 0.5, Meadow.East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Plow }, "der Pflug hängt am Rind");
        m.Anna.UseBlock(gin);
        m.Until(() => m.Said.Any(t => t.EndsWith("zieht schon den Pflug.")), "mit dem Pflug nicht");
        Assert.Equal(DraftWork.Plow, m.Server.DraftForTest(cow)!.Value.Work, "es bleibt vor dem Pflug");
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.None } && !m.Anna.Inventory[0].IsEmpty, "Pflug ab");
        m.Hand(default);
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Anna.Entities[cart].BehindAnimal == cow, "der Karren hängt am Rind");
        m.Anna.UseBlock(gin);
        m.Until(() => m.Said.Any(t => t.EndsWith("zieht schon den Karren.")), "mit dem Karren auch nicht");
        Assert.Equal(cow, m.Server.CartAnimalForTest(cart), "er bleibt am Rind");
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Anna.Entities[cart].BehindAnimal == 0, "Karren ab");
        m.Anna.UseBlock(gin);
        m.Until(() => m.Server.DraftForTest(cow)!.Value.Work == DraftWork.Gin, "frei geht es an den Göpel");
    }

    private static int PlaceCart(Meadow m, int dx, int dz)
    {
        m.Hand(new ItemStack(ItemIds.Cart, 1));
        m.Anna.UseBlock(m.At(dx, -1, dz));
        m.Until(() => m.Anna.Entities.Values.Any(e => e.Kind == EntityKind.Cart), "Karren steht");
        return m.Anna.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
    }

    [Test]
    public static void CartFollowsTheAnimalAndStillThePlayer()
    {
        using var m = new Meadow();
        m.Stand(0, 0.5, Meadow.East);
        int cart = PlaceCart(m, -1, 1);

        // Ohne Tier wie bisher an den Spieler
        m.Hand(default);
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Said.Any(t => t == "Karren angespannt.") && m.Server.Carts()[0].Pulled, "am Spieler");
        Assert.True(m.Server.CartAnimalForTest(cart) is null, "an keinem Tier");
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Said.Any(t => t == "Karren abgespannt.") && !m.Server.Carts()[0].Pulled, "abgespannt");

        // Mit einem geführten Tier an dieses
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { LedBy: > 0 }, "geführt");
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Anna.Entities[cart].BehindAnimal == cow && m.Said.Any(t => t.Contains("Kuh")), "an der Kuh");
        m.Walk(0, 0.5, 14, 0.5, 3, Meadow.East);
        double behind = Draft.CartBehind(Creatures.Get(EntityKind.Cattle).HalfWidth);
        double Gap()
        {
            Vec3d way = default;
            m.Server.HoldForTest(() => way = m.Server.DraftForTest(cow)!.Value.At - m.Server.Carts()[0].Position); // beide im selben Takt
            return (way with { Y = 0 }).Length;
        }
        double gap = Gap();
        Assert.True(System.Math.Abs(gap - behind) < 0.6, $"der Karren rollt dicht hinter der Kuh ({gap:0.00} statt {behind:0.00})");
        m.Until(() => m.Server.DraftForTest(cow)!.Value.At.X > m.Spot(10, 0).X && System.Math.Abs(Gap() - behind) < 0.25, "und steht mit ihr");
        double before = m.Server.Carts()[0].Position.X;
        Assert.True(before > m.Spot(7, 0).X, "der Karren ist mitgekommen");

        // Ein Tier zieht nicht zweierlei, und der Karren löst sich mit dem nächsten Klick
        m.Hand(Plow());
        m.Anna.UseEntity(cow);
        m.Until(() => m.Said.Any(t => t.Contains("schon den Karren")), "kein Pflug dazu");
        Assert.True(m.Anna.Inventory[0] == Plow(), "der Pflug bleibt in der Hand");
        m.Stand(12, 0.5, Meadow.East);
        m.Anna.UseEntity(cart, shift: true);
        m.Until(() => m.Anna.Entities[cart].BehindAnimal == 0 && !m.Server.Carts()[0].Pulled, "abgespannt");
    }
}
