using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Stufe 4 des Förderbands, Aufsteigen und Absteigen: Der Spieler geht mit der echten Körperphysik (<see cref="PlayerBody"/>, 60 Takte je Sekunde) vom Boden auf die Bahn, über sie hinweg
/// und am Ende wieder hinunter; vermessen wird die Höhe der Füße Takt für Takt (Pixel; 16 je Block).
/// </summary>
public static class BandStepTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private const int East = 1;

    /// <summary>Boden (Oberkante y = 0) und darauf die Bahn nach Osten ab x = 0 nach dem Muster (R Rolle, B Band, U hinauf, D hinab; die Höhe folgt den Schrägen); nur als Zellen der Bahn.</summary>
    private static Blocks World(string pattern, out List<(int X, int Y, ushort Id)> cells, int lift = 0)
    {
        var w = new Blocks();
        for (int x = -8; x <= pattern.Length + 8; x++)
        for (int z = -4; z <= 4; z++)
        for (int y = -3; y <= -1; y++)
            w.Map[new BlockPos(x, y, z)] = BlockIds.Stone;
        cells = [];
        int h = lift;
        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i], prev = i > 0 ? pattern[i - 1] : 'R';
            if (i > 0) h += c == 'U' || prev == 'U' ? 1 : c == 'D' || prev == 'D' ? -1 : 0;
            ushort id = Facings.Make(c switch { 'R' => BlockIds.BeltRoller, 'U' => BlockIds.ConveyorUp, 'D' => BlockIds.ConveyorDown, _ => BlockIds.Conveyor }, East);
            w.Map[new BlockPos(i, h, 0)] = id;
            cells.Add((i, h, id));
        }
        return w;
    }

    private static PlayerBody Walker(Blocks w, double x, double y, double z, float spin) =>
        new()
        {
            Position = new Vec3d(x, y, z),
            Yaw = -System.Math.PI / 2,
            Rider = p => Belt.CarryUnder(w, p, _ => spin),
            Ground = p => Belt.CellUnder(w, p) is { } lane ? Belt.Carry(w.GetBlock(lane.X, lane.Y, lane.Z), spin) : (0, 0),
        };

    /// <summary>Ein Gang über die Bahn, Takt für Takt: x der Füße, Höhe in Pixeln, ob am Boden.</summary>
    private sealed record Walk(List<(double X, double Y, bool Ground)> Track)
    {
        /// <summary>Größter Anstieg und größter Abfall der Höhe je Takt (Pixel) bei x zwischen <paramref name="from"/> und <paramref name="to"/>.</summary>
        public (double Rise, double Drop) Between(double from, double to)
        {
            double rise = 0, drop = 0;
            for (int i = 1; i < Track.Count; i++)
            {
                if (Track[i].X < System.Math.Min(from, to) || Track[i].X > System.Math.Max(from, to)) continue;
                double dy = Track[i].Y - Track[i - 1].Y;
                rise = System.Math.Max(rise, dy);
                drop = System.Math.Max(drop, -dy);
            }
            return (rise, drop);
        }

        /// <summary>Takte in der Luft zwischen zwei Stellen.</summary>
        public int Air(double from, double to) => Track.Count(t => t.X > System.Math.Min(from, to) && t.X < System.Math.Max(from, to) && !t.Ground);
    }

    private static Walk Go(Blocks w, PlayerBody body, MoveInput input, double endX, bool backwards, int maxTicks = 60 * 40)
    {
        double dt = 1.0 / 60;
        var track = new List<(double, double, bool)> { (body.Position.X, body.Position.Y * 16, true) };
        for (int i = 0; i < maxTicks && (backwards ? body.Position.X > endX : body.Position.X < endX); i++)
        {
            body.Step(w, input, dt);
            track.Add((body.Position.X, body.Position.Y * 16, body.OnGround));
        }
        return new Walk(track);
    }

    /// <summary>
    /// Vom Boden auf die Bahn, über sie hinweg und am Ende wieder hinunter, mit dem Tempo des Gehens und des Sprintens, mit dem Riemen und gegen ihn: Die Bahn beginnt mit einer Rolle (der Rand der Trommel
    /// liegt einen halben Block über dem Boden), eine waagerechte, oder – bei "RUURBBRDDR" – erst eine Schräge hinauf, dann waagerecht und eine hinab. Die Höhe der Füße steigt und fällt Takt für Takt
    /// um höchstens 2 Pixel, auch an Fuß und Kopf der Schrägen, und auf der Bahn ist er nie in der Luft.
    /// </summary>
    [Test]
    public static void PlayerWalksOntoAndOffTheLaneWithoutJolts()
    {
        float spin = PowerNet.SteamSpin;
        var rows = new List<string>();
        foreach (var (pattern, regions) in new[]
                 {
                     ("RBBR", new[] { ("Anfang", -0.5, 1.2), ("Ende", 2.8, 5.0) }),
                     ("RUURBBRDDR", new[] { ("Anfang (Fuß der Schräge)", -0.5, 1.4), ("Kopf der Schräge", 2.4, 4.6), ("Kopf der Abfahrt", 5.4, 7.6), ("Fuß der Abfahrt und Ende", 8.4, 11.0) }),
                 })
        foreach (var (how, input) in new[]
                 {
                     ("gehen", new MoveInput(1, 0, false, false, false)), ("sprinten", new MoveInput(1, 0, false, true, false)),
                 })
        foreach (bool backwards in new[] { false, true })
        {
            var w = World(pattern, out _);
            var body = Walker(w, backwards ? pattern.Length + 1.5 : -1.5, 0, 0.5, spin);
            if (backwards) body.Yaw = System.Math.PI / 2;
            var walk = Go(w, body, input, backwards ? -2.2 : pattern.Length + 2.2, backwards);
            string dir = backwards ? "gegen den Riemen" : "mit dem Riemen";
            foreach (var (name, a, b) in regions)
            {
                var (rise, drop) = walk.Between(a, b);
                int air = walk.Air(System.Math.Max(a, 0.15), System.Math.Min(b, pattern.Length - 0.2));
                rows.Add($"{pattern} {how} {dir}, {name}: Anstieg {rise:0.00}, Abfall {drop:0.00} Pixel je Takt, Takte in der Luft {air}");
                Assert.True(rise <= 2.0 + 1e-6, $"{pattern} {how} {dir}, {name}: höchstens 2 Pixel Anstieg je Takt ({rise:0.00})");
                Assert.True(drop <= 2.0 + 1e-6, $"{pattern} {how} {dir}, {name}: höchstens 2 Pixel Abfall je Takt ({drop:0.00})");
            }
            double end = backwards ? -2.2 : pattern.Length + 2.2;
            Assert.True(System.Math.Abs(body.Position.X - end) < 0.4 && body.OnGround && body.Position.Y < 0.02, $"{pattern} {how} {dir}: am Ende wieder auf dem Boden (x = {body.Position.X:0.00}, y = {body.Position.Y:0.000})");
        }
        Console.WriteLine("Aufsteigen und Absteigen (echte Körperphysik, 60 Takte je Sekunde):");
        foreach (var r in rows) Console.WriteLine("    " + r);
    }

    /// <summary>
    /// Auf der Bahn bleibt der Spieler am Riemen: mit dem Riemen und gegen ihn gegangen (und gesprintet), über beide Schrägen hinweg und die Rollen dazwischen, kein einziger Takt in der Luft und keine Höhenänderung
    /// von mehr als 2 Pixel je Takt; ohne Eingabe trägt ihn der Riemen von selbst.
    /// </summary>
    [Test]
    public static void PlayerStaysOnTheBeltWhileWalking()
    {
        float spin = PowerNet.SteamSpin;
        const string pattern = "RUURBBRDDR";
        var rows = new List<string>();
        foreach (var (how, input) in new[]
                 {
                     ("mit dem Riemen gegangen", new MoveInput(1, 0, false, false, false)), ("mit dem Riemen gesprintet", new MoveInput(1, 0, false, true, false)),
                     ("stehend", new MoveInput(0, 0, false, false, false)),
                 })
        {
            var w = World(pattern, out _);
            var body = Walker(w, 0.9, Belt.SurfaceAt(w, new BlockPos(0, 0, 0), 0.4) + 1e-3, 0.5, spin);
            var walk = Go(w, body, input, pattern.Length - 0.45, false, 60 * 60);
            var (rise, drop) = walk.Between(0.8, pattern.Length - 0.8);
            int air = walk.Air(0.8, pattern.Length - 0.8);
            rows.Add($"{how}: Anstieg {rise:0.00}, Abfall {drop:0.00} Pixel je Takt, Takte in der Luft {air}");
            Assert.True(rise <= 2.0 + 1e-6 && drop <= 2.0 + 1e-6 && air == 0, $"{how}: Anstieg {rise:0.00}, Abfall {drop:0.00}, Takte in der Luft {air}");
        }
        // schnelles Band (doppelte Drehzahl): mit dem Riemen gesprintet fährt er schneller, als er je Takt zwei Pixel steigen oder fallen dürfte: die Fläche trägt ihn trotzdem (Gefälle 1:1)
        {
            var w = World(pattern, out _);
            var body = Walker(w, 0.9, Belt.SurfaceAt(w, new BlockPos(0, 0, 0), 0.4) + 1e-3, 0.5, spin * 2);
            var walk = Go(w, body, new MoveInput(1, 0, false, true, false), pattern.Length - 0.45, false, 60 * 60);
            var (rise, drop) = walk.Between(0.8, pattern.Length - 0.8);
            int air = walk.Air(0.8, pattern.Length - 0.8);
            rows.Add($"schnelles Band, mit dem Riemen gesprintet: Anstieg {rise:0.00}, Abfall {drop:0.00} Pixel je Takt, Takte in der Luft {air}");
            Assert.True(air == 0 && body.Position.X > pattern.Length - 0.6, $"schnelles Band: bleibt auf dem Riemen (Takte in der Luft {air}, x = {body.Position.X:0.00})");
        }
        // gegen den Riemen: vom Ende der Bahn her auf sie hinauf und über sie hinweg bis zum Anfang
        foreach (var (how, input) in new[] { ("gegen den Riemen gegangen", new MoveInput(1, 0, false, false, false)), ("gegen den Riemen gesprintet", new MoveInput(1, 0, false, true, false)) })
        {
            var w = World(pattern, out _);
            var body = Walker(w, pattern.Length + 1.5, 0, 0.5, spin);
            body.Yaw = System.Math.PI / 2;
            var walk = Go(w, body, input, -0.5, true, 60 * 60);
            Assert.True(body.Position.X < -0.4, $"{how}: kommt bis zum Anfang der Bahn (x = {body.Position.X:0.00})");
            var (rise, drop) = walk.Between(0.8, pattern.Length - 0.8);
            int air = walk.Air(0.8, pattern.Length - 0.8);
            rows.Add($"{how}: Anstieg {rise:0.00}, Abfall {drop:0.00} Pixel je Takt, Takte in der Luft {air}");
            Assert.True(rise <= 2.0 + 1e-6 && drop <= 2.0 + 1e-6 && air == 0, $"{how}: Anstieg {rise:0.00}, Abfall {drop:0.00}, Takte in der Luft {air}");
        }
        Console.WriteLine("Gehen auf der Bahn:");
        foreach (var r in rows) Console.WriteLine("    " + r);
    }

    /// <summary>
    /// Von der Seite her kommt man nicht ohne Sprung auf die Bahn (der Riemen ist 13 Pixel hoch, die Stufe ohne Sprung 8): man bleibt davor stehen, wie vor einer Platte, und läuft daran entlang,
    /// auch am Rand einer Rolle (der Rand der Trommel steigt nur in Richtung der Bahn hinauf, nicht von der Seite).
    /// </summary>
    [Test]
    public static void BeltIsAWallFromTheSide()
    {
        float spin = PowerNet.SteamSpin;
        const string pattern = "RBBBBR";
        foreach (double x in new[] { 0.3, 0.5, 2.5, 4.7, 5.5 })
        {
            var w = World(pattern, out _);
            var body = Walker(w, x, 0, -2.0, spin);
            body.Yaw = 0 + System.Math.PI; // Blick nach +Z
            for (int i = 0; i < 120; i++) body.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            Assert.True(body.Position.Z < -0.2 + 1e-3 && body.Position.Y < 0.01, $"von der Seite bei x = {x:0.0}: bleibt davor stehen (z = {body.Position.Z:0.00}, y = {body.Position.Y * 16:0.0} Pixel)");
        }
    }

    /// <summary>
    /// Kopffreiheit: Wie viele Blöcke über einer Zelle der Bahn müssen frei sein, damit ein stehender Körper (1,8 Blöcke) überall auf der Bahn nirgends mit dem Kopf anstößt?
    /// Gemessen mit der echten Körperphysik: an jeder Stelle jeder Zelle (jeder 4. Teil eines Pixels) steht der Körper auf der Fläche; ein Stein, nacheinander in jede Reihe über der Zelle gesetzt,
    /// wird gezählt, sobald er irgendwo (auch vom Körper der Nachbarzelle her) berührt wird. <see cref="Belt.HeadRows"/> sagt dasselbe vorher: an Schrägen und der Rolle an ihrem Fuß
    /// (Fläche bis 23 Pixel hoch) drei Blöcke, sonst zwei.
    /// </summary>
    [Test]
    public static void HeadroomIsWhatTheBodyNeeds()
    {
        var rows = new List<string>();
        foreach (var (pattern, lift) in new[] { ("RBBR", 0), ("RUUR", 0), ("RDDR", 4), ("RUUUUUR", 0), ("RUURBBRDDR", 0), ("RUURDDR", 0), ("RDDRUUR", 4) })
        {
            var w = World(pattern, out var cells, lift);
            // alle Standorte: auf jeder Zelle in Schritten von 1/4 Pixel; Fußhöhe = Auflage unter dem Kern
            var stands = new List<Vec3d>();
            foreach (var (x, y, id) in cells)
            {
                var cell = new BlockPos(x, y, 0);
                for (double s = -8; s <= 8 + 1e-9; s += 0.25)
                {
                    if (Belt.RestAt(w, cell, s / 16) is not { } rest) continue;
                    var pos = new Vec3d(x + 0.5 + s / 16, y + rest + 1e-4, 0.5);
                    if (PlayerBody.Collides(w, pos)) continue; // außerhalb des Riemens oder in einer Nachbarzelle verdeckt
                    stands.Add(pos);
                }
            }
            Assert.True(stands.Count > 50, $"{pattern}: genug Standorte ({stands.Count})");
            for (int i = 0; i < cells.Count; i++)
            {
                var (x, y, id) = cells[i];
                var cell = new BlockPos(x, y, 0);
                var prof = Belt.ProfileAt(w, cell);
                int needed = 0;
                for (int k = 1; k <= 5; k++)
                {
                    var above = new BlockPos(x, y + k, 0);
                    if (w.GetBlock(above.X, above.Y, above.Z) != BlockIds.Air) continue; // ein anderes Stück der Bahn liegt dort
                    w.Map[above] = BlockIds.Stone;
                    bool hit = stands.Any(p => PlayerBody.Collides(w, p));
                    w.Map.Remove(above);
                    if (hit) needed = k;
                }
                int predicted = Belt.HeadRows(prof);
                bool spill = prof.Top > BandPath.Cell + 1e-9;
                rows.Add($"{pattern} Zelle {i} ({(Belt.IsRoller(id) ? "Rolle" : Belt.IsSlope(id) ? "Schräge" : "Band")}, höchste Fläche {prof.Top:0.0} Pixel): gebraucht {needed}, Vorhersage {predicted}");
                if (spill) Assert.Equal(predicted, needed, $"{pattern} Zelle {i}: Kopffreiheit gemessen und vorhergesagt");
                else Assert.True(needed <= predicted, $"{pattern} Zelle {i}: höchstens {predicted} Blöcke ({needed})");
                if (spill) Assert.True(Belt.HeadroomOwner(w, new BlockPos(x, y + predicted, 0), out int n) == cell && n == predicted && Belt.HeadroomOwner(w, new BlockPos(x, y + predicted + 1, 0), out _) is null, $"{pattern} Zelle {i}: HeadroomOwner schützt genau die gebrauchten Reihen");
                else Assert.True(Belt.HeadroomOwner(w, new BlockPos(x, y + 1, 0), out _) is null, $"{pattern} Zelle {i}: waagerechte Fläche schützt nichts");
            }
        }
        Console.WriteLine("Kopffreiheit (Blöcke frei über der Zelle):");
        foreach (var r in rows) Console.WriteLine("    " + r);
    }

    /// <summary>
    /// Ein Sprung am Rand der Trommel geht weiter (das Klettern verschluckt ihn nicht): mit der Sprungtaste (kurz gedrückt) ist man in weniger als einer Sekunde oben auf der Bahn und steht dort.
    /// </summary>
    [Test]
    public static void JumpingStillWorksAtTheRim()
    {
        foreach (string pattern in new[] { "RBBR", "RUUR" })
        {
            var w = World(pattern, out _);
            var body = Walker(w, -1.0, 0, 0.5, 0);
            for (int i = 0; i < 600 && body.Position.X < 0.14; i++) body.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            double jumpedAt = body.Position.X;
            double top = 0;
            for (int i = 0; i < 60; i++)
            {
                body.Step(w, new MoveInput(1, 0, i < 3, false, false), 1.0 / 60);
                top = System.Math.Max(top, body.Position.Y * 16);
            }
            Assert.True(jumpedAt > 0.1 && jumpedAt < 0.2, $"{pattern}: am Rand der Trommel (x = {jumpedAt:0.00})");
            Assert.True(body.Position.X > 0.6 && body.Position.Y * 16 > 12.5 && body.OnGround, $"{pattern}: nach einer Sekunde mit Sprung oben auf der Bahn (x = {body.Position.X:0.00}, y = {body.Position.Y * 16:0.0} Pixel, am Boden: {body.OnGround})");
        }
    }
}
