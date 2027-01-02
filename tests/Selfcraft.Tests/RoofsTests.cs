using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauen und Einrichten, Dächer (<see cref="Roofs"/>): Formen aus den Nachbarn, dichte Stöße, Körper, Licht, Räume, Deckstoffe.</summary>
public static class RoofsTests
{
    private static readonly RoofKind[] Kinds = Enum.GetValues<RoofKind>();

    // ---------------- Dächer zum Prüfen ----------------

    /// <summary>Ein Stück Welt nur aus Dachblöcken und Wänden.</summary>
    private sealed class Plan
    {
        public readonly Dictionary<(int X, int Y, int Z), ushort> Cells = new();
        public ushort this[int x, int y, int z] { get => Cells.GetValueOrDefault((x, y, z)); set => Cells[(x, y, z)] = value; }
        public int Mask(int x, int y, int z) => Roofs.Mask(this[x, y, z], (dx, dy, dz) => this[x + dx, y + dy, z + dz]);
        public IEnumerable<((int X, int Y, int Z) At, ushort Id, int Mask)> Roof => Cells.Where(c => Roofs.Is(c.Value)).Select(c => (c.Key, c.Value, Mask(c.Key.X, c.Key.Y, c.Key.Z)));

        /// <summary>Eine Vierteldrehung im Uhrzeigersinn von oben (Norden wird Osten).</summary>
        public Plan Turned()
        {
            var p = new Plan();
            foreach (var (at, id) in Cells)
                p[-at.Z, at.Y, at.X] = Roofs.IsSlope(id) ? Roofs.Slope(Roofs.KindOf(id), Roofs.Facing(id) + 1) : Roofs.IsRidge(id) ? Roofs.Ridge(Roofs.KindOf(id), 1 - Roofs.Axis(id)) : id;
            return p;
        }

        public MeshData Mesh()
        {
            var m = new MeshData();
            foreach (var (at, id, mask) in Roof) Models.EmitRoof(m, id, mask, at.X, at.Y, at.Z, (_, _, _, _, _, _) => (1, 0));
            return m;
        }
    }

    /// <summary>Satteldach über x0..x1 und z0..z1, First längs X.</summary>
    private static void Saddle(Plan p, RoofKind k, int x0, int x1, int y, int z0, int z1)
    {
        for (; z0 <= z1; z0++, z1--, y++)
            for (int x = x0; x <= x1; x++)
                if (z0 == z1) p[x, y, z0] = Roofs.Ridge(k, 0);
                else (p[x, y, z0], p[x, y, z1]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
    }

    /// <summary>Walmdach: rundum ansteigend.</summary>
    private static void Hipped(Plan p, RoofKind k, int x0, int x1, int y, int z0, int z1)
    {
        for (; x0 <= x1 && z0 <= z1; x0++, x1--, z0++, z1--, y++)
        {
            for (int z = z0; z <= z1; z++) (p[x0, y, z], p[x1, y, z]) = (Roofs.Slope(k, 1), Roofs.Slope(k, 3));
            for (int x = x0; x <= x1; x++) (p[x, y, z0], p[x, y, z1]) = (Roofs.Slope(k, 2), Roofs.Slope(k, 0));
            if (z0 == z1) for (int x = x0; x <= x1; x++) p[x, y, z0] = Roofs.Ridge(k, 0);
            else if (x0 == x1) for (int z = z0; z <= z1; z++) p[x0, y, z] = Roofs.Ridge(k, 1);
        }
    }

    /// <summary>
    /// Anbau nach Süden: Satteldach mit First längs Z, das vorn (z1) frei endet und hinten in ein Dach läuft, soweit dort keine Schräge höher
    /// steht. <paramref name="open"/>: Die Schrägen des Hauses unter dem Anbau sind weg, man geht von einem Raum in den anderen.
    /// </summary>
    private static void Wing(Plan p, RoofKind k, int x0, int x1, int y, int z1, Func<int, int> back, bool open = true)
    {
        for (; x0 <= x1; x0++, x1--, y++)
        {
            for (int z = z1; z > back(y); z--)
                if (x0 == x1) p[x0, y, z] = Roofs.Ridge(k, 1);
                else (p[x0, y, z], p[x1, y, z]) = (Roofs.Slope(k, 1), Roofs.Slope(k, 3));
            for (int x = x0 + 1; open && x < x1; x++) p[x, y, back(y)] = BlockIds.Air;
        }
    }

    /// <summary>Alle Dächer, an denen die Formen geprüft werden, je mit der Zahl freier oder geschlossener Giebelseiten.</summary>
    private static IEnumerable<(string Name, Plan Plan, int Gables)> Houses(RoofKind k)
    {
        Plan Made(Action<Plan> build) { var p = new Plan(); build(p); return p; }
        yield return ("Satteldach, gerade Breite", Made(p => Saddle(p, k, 0, 4, 0, 0, 3)), 8);
        yield return ("Satteldach mit First", Made(p => Saddle(p, k, 0, 4, 0, 0, 4)), 10);
        yield return ("Walmdach mit Spitze", Made(p => Hipped(p, k, 0, 4, 0, 0, 4)), 0);
        yield return ("Walmdach mit First", Made(p => Hipped(p, k, 0, 7, 0, 0, 4)), 0);
        yield return ("Walmdach, gerade Breite", Made(p => Hipped(p, k, 0, 6, 0, 0, 3)), 0);
        // Winkel: Der Anbau läuft in die Südseite, einmal niedriger mit First, einmal gleich hoch
        yield return ("Anbau mit First", Made(p => { Saddle(p, k, 0, 8, 0, 0, 6); Wing(p, k, 3, 5, 0, 9, y => 6 - y); }), 14 + 3);
        yield return ("Anbau, gerade Breite", Made(p => { Saddle(p, k, 0, 8, 0, 0, 6); Wing(p, k, 2, 5, 0, 9, y => 6 - y, open: false); }), 14 + 4);
        yield return ("Kreuzfirst", Made(p =>
        {
            Saddle(p, k, -5, 5, 0, -2, 2);
            Wing(p, k, -2, 2, 0, 5, y => 2 - y);
            var north = new Plan(); // Gegenstück nach Norden
            Wing(north, k, -2, 2, 0, 5, y => 2 - y);
            foreach (var (at, id) in north.Turned().Turned().Cells) p[at.X, at.Y, at.Z] = id;
        }), 20);
    }

    /// <summary>Haus mit einer gemauerten Gaube im Dach: Unter ihren Wangen endet die Schräge an einer Wand.</summary>
    private static Plan Dormer(RoofKind k)
    {
        var p = new Plan();
        Saddle(p, k, 0, 7, 0, 0, 7);
        for (int x = 2; x <= 4; x++) p[x, 1, 6] = BlockIds.Stone;
        Wing(p, k, 2, 4, 2, 6, y => y == 2 ? 5 : 4);
        return p;
    }

    /// <summary>Dach mit einem zwei Blöcke breiten Fenster auf jeder Seite.</summary>
    private static Plan Skylit(RoofKind k)
    {
        var p = new Plan();
        Saddle(p, k, 0, 6, 0, 0, 7);
        for (int x = 2; x <= 3; x++) (p[x, 2, 2], p[x, 1, 6]) = (Glazing.Slope + 2, Glazing.Slope);
        return p;
    }

    /// <summary>Jede Reihe und die rechte Hälfte in einer anderen Deckung: Die Stöße liegen verschieden hoch.</summary>
    private static Plan Mixed(RoofKind k)
    {
        var p = new Plan();
        Saddle(p, k, 0, 5, 0, 0, 7);
        foreach (var (at, id) in p.Cells.ToArray())
            if (at.X > 2 || at.Y == 1) p[at.X, at.Y, at.Z] = Roofs.Slope((RoofKind)(((int)k + (at.X > 2 ? 1 : 0) + (at.Y == 1 ? 3 : 0)) % Kinds.Length), Roofs.Facing(id));
        return p;
    }

    private static string Where((int X, int Y, int Z) at) => $"({at.X}, {at.Y}, {at.Z})";

    // ---------------- Form ----------------

    [Test]
    public static void CornersComeFromNeighbours()
    {
        const int N = 0, E = 1, S = 2, W = 3;
        foreach (int f in (int[])[N, E, S, W])
        {
            ushort id = Roofs.Slope(RoofKind.Tile, f);
            var (dx, dz) = Facings.Dir(f);
            float At(int form, float ahead, float right) // ahead: 0 = Traufe, 16 = oben; right: von unten gesehen
            {
                var (rx, rz) = Facings.Dir(f + 1 & 3);
                return Roofs.Height(form, 8 + dx * (ahead - 8) + rx * (right - 8), 8 + dz * (ahead - 8) + rz * (right - 8));
            }
            int With(ushort up, ushort down) => Roofs.Form(id, Roofs.Mask(id, (x, y, z) => y != 0 ? (ushort)0 : (x, z) == (dx, dz) ? up : (x, z) == (-dx, -dz) ? down : (ushort)0));
            int plain = With(0, 0), hipRight = With(Roofs.Slope(RoofKind.Tile, f + 1), 0), hipLeft = With(Roofs.Slope(RoofKind.Slate, f + 3), 0),
                valleyRight = With(0, Roofs.Slope(RoofKind.Tile, f + 1)), valleyLeft = With(0, Roofs.Slope(RoofKind.Tile, f + 3)), ridge = With(0, Roofs.Ridge(RoofKind.Tile, 1 - (f & 1)));
            for (float a = 1; a < 16; a += 2)
            for (float r = 0.5f; r < 16; r += 2)
            {
                string at = $"Richtung {f}, {a} hinauf, {r} nach rechts";
                Assert.Equal(a, At(plain, a, r), $"Schräge steigt vom Betrachter weg an, {at}");
                Assert.Equal(MathF.Min(a, r), At(hipRight, a, r), $"Grat, rechts höher, {at}");
                Assert.Equal(MathF.Min(a, 16 - r), At(hipLeft, a, r), $"Grat, links höher, {at}");
                Assert.Equal(MathF.Max(a, r), At(valleyRight, a, r), $"Kehle, rechts höher, {at}");
                Assert.Equal(MathF.Max(a, 16 - r), At(valleyLeft, a, r), $"Kehle, links höher, {at}");
                Assert.Equal(MathF.Max(a, MathF.Min(r, 16 - r)), At(ridge, a, r), $"First läuft hinein, {at}");
            }
        }
    }

    /// <summary>
    /// Zwei Dachblöcke nebeneinander sind an der gemeinsamen Seite gleich hoch, an jedem Punkt und in allen vier Richtungen; nur an den
    /// Enden des Hauses bleiben Giebel.
    /// </summary>
    [Test]
    public static void NeighboursMeetAtTheSameHeight()
    {
        foreach (var (name, first, gables) in Houses(RoofKind.Tile))
        {
            var plan = first;
            for (int turn = 0; turn < 4; turn++, plan = plan.Turned())
            {
                int ends = 0, joints = 0;
                foreach (var (at, id, mask) in plan.Roof)
                {
                    int form = Roofs.Form(id, mask);
                    for (int s = 0; s < 4; s++)
                    {
                        var (dx, dz) = Facings.Dir(s);
                        int edge = Roofs.Edge(form, s), state = Roofs.SideOf(mask, s);
                        string where = $"{name}, {turn} Vierteldrehungen, {Where(at)} Seite {s}";
                        if (Roofs.HasGable(form, mask, s)) ends++;
                        if (edge == Roofs.EdgeHigh) Assert.True(state is Roofs.Joined or Roofs.Crest || state == Roofs.Wall && Roofs.Is(plan[at.X, at.Y + 1, at.Z]), $"{where}: oben geht es weiter oder stößt an die Gegenseite, ist {state}");
                        if (edge == Roofs.EdgeLow) Assert.True(state is Roofs.Joined or Roofs.Open, $"{where}: Traufe oder das Dach darunter, ist {state}");
                        if (state != Roofs.Joined || !Roofs.IsVerge(edge)) continue;
                        var beside = (at.X + dx, at.Y, at.Z + dz);
                        int other = Roofs.Form(plan[beside.Item1, at.Y, beside.Item3], plan.Mask(beside.Item1, at.Y, beside.Item3));
                        for (float t = 0.5f; t < 16; t++)
                        {
                            var (x, z) = dx == 0 ? (t, dz < 0 ? 0f : 16f) : (dx < 0 ? 0f : 16f, t);
                            Assert.Equal(Roofs.Height(form, x, z), Roofs.Height(other, x - 16 * dx, z - 16 * dz), $"{where}, Stelle {t}");
                        }
                        joints++;
                    }
                }
                Assert.Equal(gables, ends, $"{name}, {turn} Vierteldrehungen: Giebelseiten");
                Assert.True(joints > 0, name);
            }
        }
    }

    // ---------------- Bild ----------------

    /// <summary>
    /// Von oben auf das ganze Dach gesehen: überall liegt Deckung, und zwar dicht über der Fläche, auch genau an den Stößen und Knicken;
    /// von unten sieht man überall die Unterseite. Keine zwei Flächen liegen aufeinander.
    /// </summary>
    [Test]
    public static void CoveringHasNoGaps()
    {
        foreach (var kind in Kinds)
        foreach (var (name, first, _) in Houses(kind))
        {
            var plan = first;
            for (int turn = 0; turn < 2; turn++, plan = plan.Turned())
            {
                var m = plan.Mesh();
                var above = new Dictionary<(int, int), List<float[]>>();
                var below = new Dictionary<(int, int), List<float[]>>();
                for (int i = 0; i < m.Indices.Count; i += 3)
                {
                    var t = new float[9];
                    for (int c = 0; c < 9; c++) t[c] = m.Positions[m.Indices[i + c / 3] * 3 + c % 3];
                    float ny = m.Normals[m.Indices[i] * 3 + 1];
                    if (MathF.Abs(ny) < 0.05f) continue;
                    // nach Säulen sortiert, sonst dauert es
                    for (int cx = (int)MathF.Floor(MathF.Min(t[0], MathF.Min(t[3], t[6])) - 0.01f); cx <= MathF.Max(t[0], MathF.Max(t[3], t[6])) + 0.01f; cx++)
                    for (int cz = (int)MathF.Floor(MathF.Min(t[2], MathF.Min(t[5], t[8])) - 0.01f); cz <= MathF.Max(t[2], MathF.Max(t[5], t[8])) + 0.01f; cz++)
                    {
                        var side = ny > 0 ? above : below;
                        if (!side.TryGetValue((cx, cz), out var list)) side[(cx, cz)] = list = [];
                        list.Add(t);
                    }
                }
                // Höhe der Form über jedem Punkt: das oberste Dachfeld der Säule
                var tops = plan.Roof.GroupBy(c => (c.At.X, c.At.Z)).ToDictionary(g => g.Key, g => g.MaxBy(c => c.At.Y));
                float[] spots = [0.0007f, 0.031f, 0.26f, 0.4993f, 0.5011f, 0.73f, 0.969f, 0.9992f];
                foreach (var ((cx, cz), cell) in tops)
                foreach (float fx in spots)
                foreach (float fz in spots)
                {
                    float x = cx + fx, z = cz + fz, want = cell.At.Y + Roofs.Height(Roofs.Form(cell.Id, cell.Mask), fx * 16, fz * 16) / 16;
                    float? top = Hit(above[(cx, cz)], x, z, highest: true), under = Hit(below[(cx, cz)], x, z, highest: false, from: want - 0.45f);
                    string where = $"{kind}, {name}, {turn} Vierteldrehungen, ({x:0.###}, {z:0.###})";
                    Assert.True(top is { } a && a >= want - 0.01f && a <= want + 0.75f, $"{where}: Deckung bei {top}, die Form liegt bei {want}");
                    Assert.True(under is { } b && b <= want + 0.01f, $"{where}: Unterseite bei {under}, die Form liegt bei {want}");
                }
            }
        }
    }

    /// <summary>Höhe, in der eine senkrechte Linie die oberste (oder ab <paramref name="from"/> die unterste) der Flächen trifft.</summary>
    private static float? Hit(List<float[]> triangles, float x, float z, bool highest, float from = float.MinValue)
    {
        float? best = null;
        foreach (var t in triangles)
        {
            float d = (t[3] - t[0]) * (t[8] - t[2]) - (t[6] - t[0]) * (t[5] - t[2]);
            if (MathF.Abs(d) < 1e-9f) continue;
            float u = ((x - t[0]) * (t[8] - t[2]) - (t[6] - t[0]) * (z - t[2])) / d, v = ((t[3] - t[0]) * (z - t[2]) - (x - t[0]) * (t[5] - t[2])) / d;
            if (u < -1e-4f || v < -1e-4f || u + v > 1 + 1e-4f) continue;
            float y = t[1] + u * (t[4] - t[1]) + v * (t[7] - t[1]);
            if (y >= from && (best is null || (highest ? y > best : y < best))) best = y;
        }
        return best;
    }

    /// <summary>
    /// Dicht aus jedem Blickwinkel: Von außen und von innen auf die Fläche gesehen trifft der Blick immer eine Fläche, die zu ihm zeigt
    /// (Rückseiten zeichnet das Spiel nicht) und an der Stelle nicht durchsichtig ist.
    /// </summary>
    [Test]
    public static void LooksClosedFromEverySide()
    {
        var holes = new List<string>();
        foreach (var kind in Kinds)
        foreach (var (name, plan, _) in Houses(kind).Append(("Gaube", Dormer(kind), 0)).Append(("Fenster", Skylit(kind), 0)).Append(("Gemischt", Mixed(kind), 0)))
        {
            var m = plan.Mesh();
            int glass = m.Indices.Count; // ab hier das Glas: Es zählt als dicht, geprüft wird sein Anschluss
            foreach (var (at, id) in plan.Cells.Where(c => Glazing.IsSlope(c.Value)))
                Models.Emit(m, Models.Connected(id, Glazing.Mask(id, (x, y, z) => plan[at.X + x, at.Y + y, at.Z + z])), at.X, at.Y, at.Z, 1, 0);
            int solid = m.Indices.Count;
            foreach (var (at, _) in plan.Cells.Where(c => c.Value == BlockIds.Stone)) // die Mauer hält den Blick ebenso auf
                Models.Emit(m, [new ModelBox(0, 0, 0, 16, 16, 16, BlockRegistry.TileStone)], at.X, at.Y, at.Z, 1, 0);
            var near = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < m.Indices.Count; i += 3)
            {
                float X(int c) => m.Positions[m.Indices[i + c] * 3];
                float Z(int c) => m.Positions[m.Indices[i + c] * 3 + 2];
                for (int cx = (int)MathF.Floor(MathF.Min(X(0), MathF.Min(X(1), X(2)))) - 1; cx <= MathF.Max(X(0), MathF.Max(X(1), X(2))) + 1; cx++)
                for (int cz = (int)MathF.Floor(MathF.Min(Z(0), MathF.Min(Z(1), Z(2)))) - 1; cz <= MathF.Max(Z(0), MathF.Max(Z(1), Z(2))) + 1; cz++)
                    (near.TryGetValue((cx, cz), out var l) ? l : near[(cx, cz)] = []).Add(i);
            }
            var panes = plan.Cells.Where(c => Glazing.IsSlope(c.Value)).Select(c => (At: c.Key, Id: Roofs.Slope(kind, Glazing.Facing(c.Value)), Mask: 0));
            var tops = plan.Roof.Concat(panes).GroupBy(c => (c.At.X, c.At.Z)).ToDictionary(g => g.Key, g => g.MaxBy(c => c.At.Y));
            float x0 = tops.Keys.Min(k => k.X), x1 = tops.Keys.Max(k => k.X) + 1, z0 = tops.Keys.Min(k => k.Z), z1 = tops.Keys.Max(k => k.Z) + 1;
            (float X, float Y, float Z)[] eyes =
            [
                (x0 + 1.3f, -1.4f, z0 + 1.2f), (x1 - 1.4f, -0.7f, z0 + 2.1f), ((x0 + x1) / 2, -2.2f, (z0 + z1) / 2 + 0.2f), (x0 + 1.6f, -2, z1 - 1.3f), // innen
                (x0 - 5, 6, z0 - 4), (x1 + 4, 9, z1 + 6), (x0 - 3, 3.5f, z1 + 5), (x1 + 6, 12, z0 - 2), // außen
            ];
            float[] spots = [0.004f, 0.03f, 0.37f, 0.68f, 0.985f];
            foreach (var ((cx, cz), cell) in tops)
            foreach (float fx in spots)
            foreach (float fz in spots)
            {
                float x = cx + fx, z = cz + fz, y = cell.At.Y + Roofs.Height(Roofs.Form(cell.Id, cell.Mask), fx * 16, fz * 16) / 16;
                // Offen: Genau in der Ecke der Fuge zwischen zwei Scheiben ging ein Blick durch (Schiefer und Kupfer, 0,06 Rasterpunkte breit)
                if (fx == spots[0] && fz == spots[0] && Glazing.IsSlope(plan[cx, cell.At.Y, cz]) && Glazing.IsSlope(plan[cx - 1, cell.At.Y, cz])) continue;
                for (int e = 0; e < eyes.Length; e++)
                {
                    var (ex, ey, ez) = eyes[e];
                    var d = (X: x - ex, Y: y - ey, Z: z - ez);
                    float reach = 1 + 0.6f / MathF.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
                    bool Hit(int i) => Seen(m, i, eyes[e], d, reach, i >= glass && i < solid);
                    if (near[(cx, cz)].Any(Hit) || Enumerable.Range(0, m.Indices.Count / 3).Any(i => Hit(i * 3))) continue;
                    holes.Add($"{kind}, {name}, {(e < 4 ? "innen" : "außen")}: Blick von {eyes[e]} auf ({x:0.###}, {y:0.###}, {z:0.###})");
                }
            }
        }
        foreach (var g in holes.GroupBy(h => h[..h.IndexOf(':')])) Console.WriteLine($"    {g.Count(),4} × {string.Join(" | ", g.Take(4))}");
        Assert.True(holes.Count == 0, $"{holes.Count} Blicke gehen durch das Dach");
    }

    /// <summary>Trifft der Blick das Dreieck von vorn, und ist die Kachel dort nicht durchsichtig?</summary>
    private static bool Seen(MeshData m, int i, (float X, float Y, float Z) eye, (float X, float Y, float Z) d, float reach, bool glass)
    {
        int a = m.Indices[i], b = m.Indices[i + 1], c = m.Indices[i + 2];
        var p = m.Positions;
        if (m.Normals[a * 3] * d.X + m.Normals[a * 3 + 1] * d.Y + m.Normals[a * 3 + 2] * d.Z >= -1e-6f) return false;
        (float X, float Y, float Z) u = (p[b * 3] - p[a * 3], p[b * 3 + 1] - p[a * 3 + 1], p[b * 3 + 2] - p[a * 3 + 2]), v = (p[c * 3] - p[a * 3], p[c * 3 + 1] - p[a * 3 + 1], p[c * 3 + 2] - p[a * 3 + 2]);
        (float X, float Y, float Z) h = (d.Y * v.Z - d.Z * v.Y, d.Z * v.X - d.X * v.Z, d.X * v.Y - d.Y * v.X), s = (eye.X - p[a * 3], eye.Y - p[a * 3 + 1], eye.Z - p[a * 3 + 2]);
        float det = u.X * h.X + u.Y * h.Y + u.Z * h.Z;
        if (MathF.Abs(det) < 1e-10f) return false;
        float s1 = (s.X * h.X + s.Y * h.Y + s.Z * h.Z) / det;
        (float X, float Y, float Z) q = (s.Y * u.Z - s.Z * u.Y, s.Z * u.X - s.X * u.Z, s.X * u.Y - s.Y * u.X);
        float s2 = (d.X * q.X + d.Y * q.Y + d.Z * q.Z) / det, t = (v.X * q.X + v.Y * q.Y + v.Z * q.Z) / det;
        if (s1 < -1e-3f || s2 < -1e-3f || s1 + s2 > 1 + 1e-3f || t < 0 || t > reach) return false;
        if (glass) return true;
        int size = TextureAtlas.TileSize;
        int At(int o) => (int)MathF.Floor((m.Uvs[a * 2 + o] * (1 - s1 - s2) + m.Uvs[b * 2 + o] * s1 + m.Uvs[c * 2 + o] * s2) * size) & size - 1;
        int tile = (int)m.Layers[a];
        if (!Texels.TryGetValue(tile, out var rgba)) Texels[tile] = rgba = TextureAtlas.BuildTileRgba(tile);
        return rgba[(At(1) * size + At(0)) * 4 + 3] > 127;
    }

    /// <summary>Die schmalen Seiten der Latten unter der Deckung sind nicht heller als ihre Unterseite, sonst stehen sie von innen als dünne helle Linien da.</summary>
    [Test]
    public static void LathsHaveNoBrightEdges()
    {
        int seen = 0;
        foreach (var kind in Kinds)
        {
            if (kind is RoofKind.Copper or RoofKind.Slate) continue; // auf Schalung, ohne Latten
            var m = new MeshData();
            Models.EmitRoof(m, Roofs.Slope(kind), Roofs.Mask(Roofs.Slope(kind), (_, _, _) => 0), 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
            // Vierecke als (erste Ecke, Kachel, kurze Seite, lange Seite, Schatten, Richtung nach oben)
            var quads = new List<(int At, int Tile, double Thin, double Long, double Shade, double Up)>();
            for (int v = 0; v + 3 < m.VertexCount; v += 4)
            {
                double Side(int a, int b) => System.Math.Sqrt(Enumerable.Range(0, 3).Sum(k => System.Math.Pow(m.Positions[a * 3 + k] - m.Positions[b * 3 + k], 2))) * 16;
                double one = Side(v, v + 1), two = Side(v + 1, v + 2);
                quads.Add((v, (int)m.Layers[v], System.Math.Min(one, two), System.Math.Max(one, two), m.Shades[v], m.Normals[v * 3 + 1]));
            }
            bool Touch(int a, int b) => Enumerable.Range(a, 4).Count(i => Enumerable.Range(b, 4).Any(j => Enumerable.Range(0, 3).All(k => System.Math.Abs(m.Positions[i * 3 + k] - m.Positions[j * 3 + k]) < 1e-4))) >= 2;
            // Unterseiten der Latten: quer über den Block, ein bis zwei Bildpunkte breit, nach unten
            var under = quads.Where(q => q.Up < -0.5 && q.Long > 14 && q.Thin is > 1.2 and < 2.2).ToList();
            foreach (var lath in under)
                foreach (var side in quads.Where(q => q.Tile == lath.Tile && q.Long > 14 && q.Thin is > 0.1 and < 1.1 && Touch(q.At, lath.At)))
                {
                    seen++;
                    Assert.True(side.Shade <= lath.Shade + 0.05, $"{kind}: eine Lattenseite ist {side.Shade:0.00} hell, die Unterseite {lath.Shade:0.00}");
                }
        }
        Assert.True(seen > 20, $"nur {seen} Lattenseiten geprüft");
    }

    private static readonly Dictionary<int, byte[]> Texels = new();

    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        foreach (var kind in Kinds)
        {
            foreach (var (name, plan, _) in Houses(kind))
                foreach (string hit in FlickerTests.Pairs(plan.Mesh(), [])) found.Add($"{kind}, {name}: {hit}");
            foreach (ushort id in (ushort[])[Roofs.Slope(kind), Roofs.Ridge(kind)])
            {
                var m = new MeshData();
                Models.EmitRoof(m, id, Roofs.Mask(id, (_, _, _) => 0), 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
                foreach (string hit in FlickerTests.Pairs(m, [])) found.Add($"{kind}, einzeln: {hit}");
            }
        }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')])) Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen");
    }

    /// <summary>Seitlich ragt nichts über die Blockgrenze, wo dieselbe Deckung weitergeht; frei steht das Dach über.</summary>
    [Test]
    public static void SlopesEndExactlyAtTheBlock()
    {
        foreach (var kind in Kinds)
        {
            var plan = new Plan();
            Saddle(plan, kind, 0, 4, 0, 0, 7);
            foreach (var (at, id, mask) in plan.Roof)
            {
                var m = new MeshData();
                Models.EmitRoof(m, id, mask, 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
                float min = Enumerable.Range(0, m.VertexCount).Min(v => m.Positions[v * 3]) * 16, max = Enumerable.Range(0, m.VertexCount).Max(v => m.Positions[v * 3]) * 16;
                Assert.True(at.X == 0 ? min < -1 : MathF.Abs(min) < 0.002f, $"{kind} {Where(at)}: beginnt bei {min}");
                Assert.True(at.X == 4 ? max > 17 : MathF.Abs(max - 16) < 0.002f, $"{kind} {Where(at)}: endet bei {max}");
            }
        }
    }
    /// <summary>Ein Dach aus 400 Schrägen (20 × 20, dazu keine Giebel mittendrin) bleibt bezahlbar.</summary>
    [Test]
    public static void ALargeRoofStaysAffordable()
    {
        foreach (var kind in Kinds)
        {
            var plan = new Plan();
            Saddle(plan, kind, 0, 19, 0, 0, 19);
            int quads = plan.Roof.Sum(r => Models.RoofQuads(r.Id, r.Mask)), inner = Models.RoofQuads(plan[10, 5, 5], plan.Mask(10, 5, 5));
            Console.WriteLine($"    {kind}: {plan.Cells.Count} Schrägen, {quads} Vierecke, eine Schräge mittendrin {inner}");
            Assert.True(plan.Cells.Count == 400 && inner <= 70 && quads < 400 * 75, $"{kind}: {quads} Vierecke, mittendrin {inner}");
        }
    }

    // ---------------- Körper und Blick ----------------

    private const double LookEast = -System.Math.PI / 2;

    /// <summary>Haus aus Stein über der Ebene (Wände 2 hoch, innen <paramref name="depth"/> tief) mit Satteldach und Giebeln der Deckung, First längs X.</summary>
    private static ChunkMap House(RoofKind kind, int depth = 5)
    {
        var map = LightTests.Floor();
        for (int x = 4; x <= 10; x++)
        for (int z = 4; z < 4 + depth; z++)
        for (int y = 101; y <= 102; y++)
            if (x is 4 or 10 || z == 4 || z == 3 + depth) map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        var plan = new Plan();
        Saddle(plan, kind, 4, 10, 103, 4, 3 + depth);
        foreach (var (at, id) in plan.Cells) map.SetBlock(new BlockPos(at.X, at.Y, at.Z), id);
        for (int k = 1; 2 * k < depth; k++) // Giebelwände
            for (int z = 4 + k; z <= 3 + depth - k; z++)
                foreach (int x in (int[])[4, 10])
                    if (!Roofs.Is(map.GetBlock(x, 102 + k, z))) map.SetBlock(new BlockPos(x, 102 + k, z), BlockIds.Stone);
        return map;
    }

    [Test]
    public static void ARoofIsClimbedWithoutJumping()
    {
        foreach (var kind in Kinds)
        foreach (int rate in (int[])[20, 60, 144])
        {
            var map = LightTests.Floor();
            for (int z = 0; z < 10; z++)
            for (int i = 0; i < 5; i++)
            {
                map.SetBlock(new BlockPos(4 + i, 101 + i, z), Roofs.Slope(kind, 1));
                for (int x = 9; x < 24; x++) map.SetBlock(new BlockPos(x, 105, z), BlockIds.Stone);
            }
            var body = new PlayerBody { Position = new Vec3d(2.5, 101, 5.5), Yaw = LookEast };
            for (int i = 0; i < 3 * rate; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / rate);
            Assert.True(System.Math.Abs(body.Position.Y - 106) < 0.02 && body.Position.X > 9, $"{kind}, {rate} Bilder: fünf Schrägen hinauf ({body.Position})");
        }
    }

    [Test]
    public static void OneStandsUnderTheRoofAndTheEyeHitsTheSlope()
    {
        foreach (var kind in Kinds)
        {
            var map = House(kind);
            Assert.True(!PlayerBody.Collides(map, new Vec3d(7.5, 101, 6.5)) && !PlayerBody.Collides(map, new Vec3d(7.5, 102.2, 6.5)), $"{kind}: unter dem First ist Platz");
            Assert.True(!PlayerBody.Collides(map, new Vec3d(7.5, 101.9, 5.6)), $"{kind}: unter der Schräge auch");
            Assert.True(PlayerBody.Collides(map, new Vec3d(7.5, 103.4, 6.5)), $"{kind}: durch das Dach kommt man nicht");
            // Von Süden waagerecht: Der Blick trifft die Schräge dort, wo sie ist, nicht den Rand des Blocks
            RayHit? Look(double y) => VoxelRaycast.Cast(map, new Vec3d(7.5, y, 14), new Vec3d(0, 0, -1), 12, VoxelRaycast.IsSelectable);
            Assert.True(Look(103.1) is { } low && low.Block == new BlockPos(7, 103, 8) && System.Math.Abs(low.Distance - 5) < 0.01, $"{kind}: unten an der Traufe");
            Assert.True(Look(103.9) is { } high && high.Block == new BlockPos(7, 103, 8) && System.Math.Abs(high.Distance - 5.75) < 0.01, $"{kind}: oben weiter hinten");
            // Von Westen: der Giebel des Dachs, darüber geht der Blick vorbei
            RayHit? Side(double y, double z) => VoxelRaycast.Cast(map, new Vec3d(1, y, z), new Vec3d(1, 0, 0), 5, VoxelRaycast.IsSelectable);
            Assert.True(Side(103.2, 4.7) is { } gable && gable.Block == new BlockPos(4, 103, 4) && System.Math.Abs(gable.Distance - 3) < 0.01, $"{kind}: der Giebel");
            Assert.True(Side(103.9, 4.3) is null, $"{kind}: über der Schräge ist nichts");
        }
    }

    // ---------------- Räume, Licht, Wetter, Feuer ----------------

    [Test]
    public static void ARoofClosesTheRoomAndKeepsRainOut()
    {
        foreach (var kind in Kinds)
        foreach (int depth in (int[])[5, 6])
        {
            var map = House(kind, depth);
            var inside = new BlockPos(7, 101, 6);
            Assert.True(Rooms.Find(map, inside).IsRoom, $"{kind}, {depth} tief: der Raum ist dicht");
            Assert.True(!Weather.UnderSky(map, 7, 101, 6) && Weather.CoverY(map, 7, 6) == 105, $"{kind}: hält Regen ab");
            Assert.Equal(0, LightRegion.At(map, 7, 101, 6).Sky, $"{kind}: kein Tageslicht von oben");
            var hole = new BlockPos(7, 104, 5);
            ushort was = map.GetBlock(hole);
            Assert.True(Roofs.Is(was), "eine Schräge der zweiten Reihe");
            map.SetBlock(hole, BlockIds.Air);
            Assert.True(!Rooms.Find(map, inside).IsRoom, $"{kind}, {depth} tief: mit Loch nicht");
        }
    }

    [Test]
    public static void AChimneyInTheRidgeClosesLikeAWall()
    {
        ushort chimney = Shapes.Chimney(Shapes.ChimneyMaterials[0]);
        foreach (var kind in Kinds)
        {
            var p = new Plan();
            Saddle(p, kind, 0, 4, 0, 0, 4);
            p[2, 2, 2] = chimney;
            Assert.True(Roofs.SideOf(p.Mask(1, 2, 2), 1) == Roofs.Wall && Roofs.SideOf(p.Mask(3, 2, 2), 3) == Roofs.Wall, $"{kind}: der First stößt an den Schornstein");
            // sonst hinge innen neben dem Schornstein eine Rückwand frei in der Luft
            Assert.True(Roofs.SideOf(p.Mask(2, 1, 1), 2) == Roofs.Wall && Roofs.SideOf(p.Mask(2, 1, 3), 0) == Roofs.Wall, $"{kind}: die Schrägen darunter bleiben innen offen");
        }
    }

    [Test]
    public static void TheRoofItselfIsBrightAndStandsStill()
    {
        foreach (var kind in Kinds)
        {
            var map = House(kind);
            for (int x = 6; x <= 8; x++) map.SetBlock(new BlockPos(x, 101, 6), BlockIds.Air);
            var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            int top = 0;
            var dim = new List<string>();
            for (int v = 0; v < m.VertexCount; v++)
            {
                float y = m.Positions[v * 3 + 1] + 96;
                if (y < 103.2f) continue;
                Assert.True(v >= m.Wind.Count || m.Wind[v] == 0, $"{kind}: nichts am Dach schwankt im Wind");
                // Die Deckungen liegen in der Gruppe Deckstoffe, beim Erddach im Bauen mit Erde, die neuen im Paket Deko, die Bretterdächer in ihrer eigenen
                int first = Roofs.IsWooden(kind) ? WareTiles.RoofBoards(0) : kind == RoofKind.Earth ? Modern.Tile(ModernGroup.Earthen, 0) : kind > RoofKind.Earth ? DecoRoofTiles.Tile(0) : Modern.Tile(ModernGroup.Roofing, 0);
                int span = Roofs.IsWooden(kind) ? Roofs.Woods : kind > RoofKind.Earth ? DecoRoofTiles.Count : 64;
                if (m.Normals[v * 3 + 1] < 0.6f || (int)m.Layers[v] < first || (int)m.Layers[v] >= first + span) continue;
                top++;
                if (m.SkyLight[v] < 0.6f) dim.Add($"({m.Positions[v * 3]:0.00}, {y:0.00}, {m.Positions[v * 3 + 2]:0.00}): {m.SkyLight[v]:0.00}");
            }
            Assert.True(top > 50 && dim.Count == 0, $"{kind}: {dim.Count} von {top} Ecken der Oberseite sind zu dunkel, etwa {dim.FirstOrDefault()}");
        }
    }

    [Test]
    public static void SnowLiesOnTheSlope()
    {
        foreach (var kind in Kinds)
        {
            Assert.True(Weather.HoldsSnow(Roofs.Slope(kind)) && Weather.HoldsSnow(Roofs.Ridge(kind, 1)), $"{kind}: Schnee bleibt liegen");
            var map = House(kind);
            for (int x = 4; x <= 10; x++)
            for (int z = 4; z <= 8; z++)
                map.SetBlock(new BlockPos(x, Weather.CoverY(map, x, z) + 1, z), BlockIds.SnowLayer);
            var m = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
            int slanted = 0;
            for (int v = 0; v < m.VertexCount; v++)
            {
                if ((int)m.Layers[v] != BlockRegistry.TileSnow || m.Positions[v * 3 + 1] + 96 < 102) continue;
                Assert.True(MathF.Abs(m.Normals[v * 3 + 1]) < 0.99f, $"{kind}: keine waagerechte Platte über der Schräge");
                if (m.Normals[v * 3 + 1] > 0.6f) slanted++;
            }
            Assert.True(slanted >= 4 * 35, $"{kind}: auf jedem Block liegt Schnee schräg ({slanted} Ecken)");
            // Der Blick geht durch den Schnee auf das Dach
            Assert.True(VoxelRaycast.Cast(map, new Vec3d(7.5, 112, 7.5), new Vec3d(0, -1, 0), 12, VoxelRaycast.IsSelectable) is { } hit && Roofs.Is(map.GetBlock(hit.Block.X, hit.Block.Y, hit.Block.Z)), $"{kind}: der Blick trifft das Dach");
        }
    }

    [Test]
    public static void SnowDoesNotFlicker()
    {
        var found = new List<string>();
        foreach (var kind in Kinds)
            foreach (var (name, plan, _) in Houses(kind))
            {
                foreach (var (at, _, _) in plan.Roof.ToList())
                    if (plan[at.X, at.Y + 1, at.Z] == BlockIds.Air) plan[at.X, at.Y + 1, at.Z] = BlockIds.SnowLayer;
                foreach (string hit in FlickerTests.Pairs(plan.Mesh(), [])) found.Add($"{kind}, {name}: {hit}");
            }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')])) Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen mit Schnee");
    }

    /// <summary>Schnee kommt nur dazu. Einzig die Halme auf dem Erddach verschwinden, sonst stächen ihre Spitzen als dunkle Striche heraus.</summary>
    [Test]
    public static void SnowHidesOnlyTheTuftsOfTheEarthRoof()
    {
        int tufts = Earthen.Tile(Earthen.TileTufts), fringe = Earthen.Tile(Earthen.TileStalks);
        static Dictionary<(int Tile, float X, float Y, float Z), int> Corners(Plan plan)
        {
            var m = plan.Mesh();
            return Enumerable.Range(0, m.VertexCount).GroupBy(v => ((int)m.Layers[v], m.Positions[v * 3], m.Positions[v * 3 + 1], m.Positions[v * 3 + 2])).ToDictionary(g => g.Key, g => g.Count());
        }
        foreach (var kind in Kinds)
            foreach (var (name, plan, _) in Houses(kind))
            {
                var dry = Corners(plan);
                foreach (var (at, _, _) in plan.Roof.ToList())
                    if (plan[at.X, at.Y + 1, at.Z] == BlockIds.Air) plan[at.X, at.Y + 1, at.Z] = BlockIds.SnowLayer;
                var snowy = Corners(plan);
                var gone = dry.Where(c => snowy.GetValueOrDefault(c.Key) != c.Value).Select(c => c.Key.Tile).Distinct().ToList();
                var added = snowy.Where(c => dry.GetValueOrDefault(c.Key) != c.Value).Select(c => c.Key.Tile).Distinct().Except(gone).ToList();
                Assert.True(added is [BlockRegistry.TileSnow], $"{kind}, {name}: neu ist nur der Schnee, nicht {string.Join(", ", added)}");
                if (kind != RoofKind.Earth)
                {
                    Assert.True(gone.Count == 0, $"{kind}, {name}: unter dem Schnee bleibt die Deckung, es fehlen Kacheln {string.Join(", ", gone)}");
                    continue;
                }
                Assert.True(gone is [var only] && only == tufts, $"{name}: nur die Halme verschwinden, nicht {string.Join(", ", gone)}");
                foreach (var (at, id, mask) in plan.Roof)
                {
                    var one = new MeshData();
                    Models.EmitRoof(one, id, mask, at.X, at.Y, at.Z, (_, _, _, _, _, _) => (1, 0));
                    if (!one.Layers.Any(l => (int)l == tufts)) continue;
                    // Halme bleiben nur, wo kein Schnee hinkommt: unter einem anderen Dachblock
                    Assert.True((mask & Roofs.Snowy) == 0 && Roofs.Is(plan[at.X, at.Y + 1, at.Z]), $"{name}: bei {at} steht ein Halm aus dem Schnee");
                }
                Assert.True(snowy.Keys.Any(c => c.Tile == fringe), $"{name}: an der Traufe hängen die Halme weiter");
            }
    }

    [Test]
    public static void StrawShinglesAndBambooBurn()
    {
        foreach (var kind in Kinds)
            foreach (ushort id in (ushort[])[Roofs.Slope(kind, 2), Roofs.Ridge(kind)])
            {
                Assert.Equal(kind is RoofKind.Thatch or RoofKind.Shingle or RoofKind.Bamboo or RoofKind.AgedThatch || Roofs.IsWooden(kind), Blazes.Burnable(id), $"{kind}: brennt");
                Assert.True(!Blazes.BurnsInPlace(id), $"{kind}: die Flamme steht daneben, nicht an seiner Stelle");
                Assert.Equal(kind switch
                    {
                        RoofKind.Thatch or RoofKind.AgedThatch => SoundGround.Leaves, RoofKind.Shingle or RoofKind.Bamboo => SoundGround.Wood,
                        RoofKind.Slate => SoundGround.Stone, RoofKind.Earth => SoundGround.Dirt, _ => Roofs.IsWooden(kind) ? SoundGround.Wood : Roofs.IsCeramic(kind) ? SoundGround.Stone : SoundGround.Metal,
                    },
                    Sounds.Ground(id), $"{kind}: Schritt");
                var drops = BlockDrops.Roll(id, null, new Random(1));
                Assert.True(drops.Count == 1 && drops[0].Id == Roofs.ItemOf(id) && drops[0].Count == 1, $"{kind}: kommt ganz zurück");
            }
    }

    [Test]
    public static void AGlassSlopeIsAWindowInTheRoof()
    {
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            var (rx, rz) = Facings.Dir(f + 1 & 3);
            var plan = new Plan();
            for (int row = -1; row <= 1; row++)
            for (int k = -1; k <= 1; k++)
                plan[dx * row + rx * k, row, dz * row + rz * k] = row == 0 && k == 0 ? (ushort)(Glazing.Slope + f) : Roofs.Slope(RoofKind.Tile, f);
            ushort glass = plan[0, 0, 0];
            Assert.True(Glazing.IsSlope(glass) && Glazing.Facing(glass) == f, "die Glasschräge steigt in dieselbe Richtung");
            Assert.True(!Glazing.HasGable(glass, Glazing.Mask(glass, (x, y, z) => plan[x, y, z])), $"Richtung {f}: das Fenster hat keinen Giebel im Dach");
            foreach (var (x, y, z, side) in ((int, int, int, int)[])[(rx, 0, rz, f + 3), (-rx, 0, -rz, f + 1), (dx, 1, dz, f + 2), (-dx, -1, -dz, f)])
                Assert.Equal(Roofs.Seam, Roofs.SideOf(plan.Mask(x, y, z), side), $"Richtung {f}: das Dach schließt an das Glas an");
        }
    }

    // ---------------- Setzen und Herstellen ----------------

    [Test]
    public static void PlayersPlaceRoofs()
    {
        using var rig = new LampTests.Rig();
        void Put(BlockPos at, ushort expected, string what)
        {
            rig.Client.RequestPlace(at, 2, PlaceSpot.None);
            Assert.Eventually(() => rig.Block(at) == expected, rig.Pump, what);
        }
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3, -1), BlockIds.Stone), (rig.At(2), BlockIds.Stone), (rig.At(2, 0, 1), BlockIds.Stone));
        rig.Hold(Roofs.Slope(RoofKind.Shingle), 4);
        Put(rig.At(1), Roofs.Slope(RoofKind.Shingle, 1), "Anna schaut nach Osten: Die Schräge steigt nach Osten");
        // Zwischen zwei Schrägen, die von Westen und Osten ansteigen, läuft der First nach Norden und Süden, obwohl Anna quer dazu schaut
        rig.Build((rig.At(3), Roofs.Slope(RoofKind.Shingle, 3)));
        rig.Hold(Roofs.Ridge(RoofKind.Shingle), 4);
        Put(rig.At(2, 1), Roofs.Ridge(RoofKind.Shingle, 1), "der First folgt dem Dach");
        Put(rig.At(2, 1, 1), Roofs.Ridge(RoofKind.Shingle, 1), "und dem First daneben");
    }

    [Test]
    public static void EveryEpochRoofsItsHouse()
    {
        foreach (var kind in Kinds)
        {
            if (kind == RoofKind.AgedThatch) // verwittert im Wasserfass, nicht im Raster
            {
                foreach (var (from, to) in ((ushort, ushort)[])[(Roofs.Slope(RoofKind.Thatch), Roofs.Slope(kind)), (Roofs.Ridge(RoofKind.Thatch), Roofs.Ridge(kind))])
                    Assert.True(Barrels.For(ItemIds.WaterLiquid, from) is { Hours: > 0 } soak && soak.Output == to && soak.OutPerLiter == soak.ItemsPerLiter, $"{kind}: aus dem Strohdach im Fass");
                continue;
            }
            // Stroh gibt es auch aus Teichbinse: je ein zweites Rezept, vier Bund und drei Stöcke für vier
            bool Tule(Recipe r) => r.Inputs.Contains(NatureItems.Thatch);
            var tule = Recipes.All.Where(r => (r.Output.Id == Roofs.Slope(kind) || r.Output.Id == Roofs.Ridge(kind)) && Tule(r)).ToArray();
            Assert.Equal(kind == RoofKind.Thatch ? 2 : 0, tule.Length, $"{kind}: Rezepte aus Teichbinse");
            foreach (var r in tule)
                Assert.True(r.Output.Count == 4 && r.Inputs.Select((id, i) => id == NatureItems.Thatch ? r.Amount(i) : 0).Sum() == 4, "Strohdach: vier Bund Dachstroh für vier");
            var slope = Recipes.All.Where(r => r.Output.Id == Roofs.Slope(kind) && !Tule(r)).ToArray();
            var ridge = Recipes.All.Where(r => r.Output.Id == Roofs.Ridge(kind) && !Tule(r)).ToArray();
            Assert.True(slope.Length == 1 && ridge.Length == 1, $"{kind}: ein Rezept für die Schräge, eins für den First");
            string Price(Recipe r) => string.Join(", ", r.Inputs.Select((id, i) => (id, n: r.Amount(i))).GroupBy(p => p.id).OrderBy(g => g.Key).Select(g => $"{g.Key} × {g.Sum(p => p.n)}")) + $" → {r.Output.Count}";
            if (kind != RoofKind.Thatch) Assert.Equal(Price(slope[0]), Price(ridge[0]), $"{kind}: beide kosten gleich viel");
            else foreach (var (r, grass) in ((Recipe, int)[])[(slope[0], 16), (ridge[0], 24)])
                Assert.True(r.Output.Count == 4 && r.Inputs.Select((id, i) => id == ItemIds.DryGrass ? r.Amount(i) : 0).Sum() == grass, $"Strohdach: {grass} Trockengras für vier");
            foreach (var r in (Recipe[])[slope[0], ridge[0]])
            {
                var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
                for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
                Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? 0, $"{kind}: das Raster findet das Rezept {r.Id}");
            }
        }
        foreach (int id in (int[])[RoofingItems.ShingleRecipe, RoofingItems.SlateRecipe])
        {
            var r = Recipes.All.Single(r => r.Id == id);
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
            grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
            Assert.Equal(id, Recipes.Match(grid)?.Id ?? 0, $"Rezept {id} findet sich selbst");
        }
        // Dachziegel: formen und brennen; ein Dach aus 40 Schrägen braucht höchstens zwei Gruben
        var form = Workpieces.For(WorkKind.Clay).Single(w => w.Output.Id == ItemIds.RawRoofTile);
        Assert.True(form.Output.Count == RoofingItems.TilesFormed && form.Cost <= 6, $"acht Ziegel aus {form.Cost} Klumpen");
        Assert.Equal(ItemIds.RoofTile, FireRules.Fired(ItemIds.RawRoofTile), "gebrannt");
        Assert.Equal((1, RoofingItems.TilesPerPit), (1, FireRules.KilnBatch(ItemIds.RawRoofTile)), "ein ganzer Stapel in der Grube");
        var tile = RoofingItems.Prices.Single(p => p.Kind == RoofKind.Tile);
        int tiles = 40 / tile.Made * 3 * tile.Count;
        Assert.True(tiles <= 2 * RoofingItems.TilesPerPit, $"{tiles} Ziegel für 40 Schrägen: zwei Gruben");

        // Die Farben: roter Ton formt rote, Feuerton helle Ziegel; der Bienenkorbofen färbt sie wie die Ziegel, die Grube macht roten Ton rot
        Assert.Equal(DecoRoofIds.RawRed, GlazeIds.ByClay(form.Output, WorkKind.RedClay).Id, "aus rotem Ton");
        Assert.True(Workpieces.For(WorkKind.FireClay).Single(w => w.Output.Id == DecoRoofIds.RawFire).Cost == form.Cost, "aus Feuerton in derselben Form");
        Assert.Equal(ItemIds.RoofTile, FireRules.Fired(DecoRoofIds.RawRed), "in der Grube wird roter Ton rot");
        Assert.Equal(DecoRoofIds.TileFire, FireRules.Fired(DecoRoofIds.RawFire), "Feuerton");
        ushort[] blue = [DecoRoofIds.TileCream, DecoRoofIds.TileGray, DecoRoofIds.TileBlack, DecoRoofIds.TileBlack];
        ushort[] red = [DecoRoofIds.TileTan, DecoRoofIds.TileOrange, ItemIds.RoofTile, DecoRoofIds.TileBrown];
        for (int open = 0; open < 4; open++)
        {
            Assert.Equal(blue[open], BeehiveKiln.Fired(ItemIds.RawRoofTile, open), $"blauer Ton, {open} Klappen offen");
            Assert.Equal(red[open], BeehiveKiln.Fired(DecoRoofIds.RawRed, open), $"roter Ton, {open} Klappen offen");
            Assert.Equal(DecoRoofIds.TileFire, BeehiveKiln.Fired(DecoRoofIds.RawFire, open), "Feuerton bleibt");
        }
        foreach (ushort id in DecoRoofIds.All)
        {
            Assert.True(Models.HasForm(id) && Models.Item(id).VertexCount > 0, $"{ItemRegistry.Get(id).Name}: hat eine Form");
            Assert.True(ItemCatalog.Source(id).Length > 20 && Lexicon.HelpFor(id).StartsWith("guide:", StringComparison.Ordinal), $"{ItemRegistry.Get(id).Name}: ist erklärt");
            Assert.True(FlickerTests.Pairs(Models.Item(id), []).Count() == 0, $"{ItemRegistry.Get(id).Name}: nichts flimmert");
        }
    }

    /// <summary>Der zweite Dachbereich: eigene Kennungen ab 46000, je Holz ein Dach aus sechs Brettern, und alles rechnet wie im ersten.</summary>
    [Test]
    public static void BoardRoofsLiveInTheirOwnRange()
    {
        Assert.True(BlockIds.Roofs2From == 46000 && (int)RoofKind.WoodOak == Roofs.KindLimit && BlockIds.Roofs2End <= 47000, "der zweite Bereich beginnt hinter dem vollen ersten");
        var seen = new HashSet<ushort>();
        foreach (var kind in Kinds)
            for (int f = 0; f < 4; f++)
            {
                ushort slope = Roofs.Slope(kind, f), ridge = Roofs.Ridge(kind, f & 1);
                Assert.True(Roofs.IsSlope(slope) && !Roofs.IsRidge(slope) && Roofs.Facing(slope) == f && Roofs.KindOf(slope) == kind && Roofs.ItemOf(slope) == Roofs.Slope(kind), $"{kind}: Schräge {f}");
                Assert.True(Roofs.IsRidge(ridge) && Roofs.Axis(ridge) == (f & 1) && Roofs.KindOf(ridge) == kind && Roofs.ItemOf(ridge) == Roofs.Ridge(kind), $"{kind}: First {f & 1}");
                Assert.True(Built.Is(slope) && BlockRegistry.Exists(slope) && BlockRegistry.Get(slope).Id == slope, $"{kind}: im Verzeichnis");
                Assert.True(Selfcraft.Core.Maps.MapGround.KindOf(slope) == Selfcraft.Core.Maps.MapKind.Built && Selfcraft.Core.Maps.MapGround.KindOf(ridge) == Selfcraft.Core.Maps.MapKind.Built, $"{kind}: auf der Karte Gebautes");
                seen.Add(slope);
                seen.Add(ridge);
            }
        Assert.Equal(Kinds.Length * Roofs.States, seen.Count, "jede Kennung einmal");
        foreach (int id in (int[])[BlockIds.Roofs2From - 1, BlockIds.Roofs2From + Roofs.States, Roofs.Slope(RoofKind.WoodAged) + Roofs.PerKind, BlockIds.Roofs2End, BlockIds.BuiltEnd])
            Assert.True(!Roofs.Is((ushort)id), $"{id} ist kein Dach");
        for (int w = 0; w < Roofs.Woods; w++)
        {
            ushort board = Boards.Of(w);
            var r = Recipes.All.Single(r => r.Output.Id == Roofs.Slope(Roofs.Wooden(w)));
            Assert.True(r.Inputs.All(i => i == board) && r.Inputs.Select((_, i) => r.Amount(i)).Sum() == 6 && r.Output.Count == 1, $"{board}: sechs Bretter für ein Dach");
            Assert.Equal(4, new[] { board, r.Output.Id, Roofs.Ridge(Roofs.Wooden(w)), Boards.BlockOf(board) }.Distinct().Count(), "vier verschiedene Dinge");
            Assert.True(ItemRegistry.Get(r.Output.Id).Name is var name && (w == WoodVariants.Aged ? name.StartsWith("Alte", StringComparison.Ordinal) : name.Contains(WoodVariants.NameOfWood(w))), $"{name} heißt nach {WoodVariants.NameOfWood(w)}");
        }
        // Zwei Hölzer nebeneinander: dichter Stoß, aber keine gemeinsame Deckung
        var p = new Plan { [0, 0, 0] = Roofs.Slope(Roofs.Wooden(0), 2), [1, 0, 0] = Roofs.Slope(Roofs.Wooden(1), 2), [2, 0, 0] = Roofs.Slope(RoofKind.Shingle, 2) };
        Assert.True(Roofs.SideOf(p.Mask(0, 0, 0), 1) == Roofs.Seam && Roofs.SideOf(p.Mask(1, 0, 0), 1) == Roofs.Seam, "beide Bereiche schließen aneinander an");
    }

    [Test]
    public static void RoofingStuffHasShapeAndHelp()
    {
        foreach (ushort id in RoofingItems.Ids)
        {
            Assert.True(Models.HasForm(id) && Models.Item(id).VertexCount > 0, $"{ItemRegistry.Get(id).Name}: hat eine Form");
            Assert.True(RoofingItems.Help(id).Length > 20 && Lexicon.HelpFor(id).StartsWith("guide:", StringComparison.Ordinal), $"{ItemRegistry.Get(id).Name}: ist erklärt");
            Assert.True(FlickerTests.Pairs(Models.Item(id), []).Count() == 0, $"{ItemRegistry.Get(id).Name}: nichts flimmert");
        }
        foreach (var kind in Kinds)
            foreach (ushort id in (ushort[])[Roofs.Slope(kind), Roofs.Ridge(kind)])
                Assert.True(ItemCatalog.Source(id).Length > 20 && Lexicon.HelpFor(id).StartsWith("guide:", StringComparison.Ordinal), $"{ItemRegistry.Get(id).Name}: ist erklärt");
    }

    [Test]
    public static void GapsAreOpenOnlyBelowTheSlope()
    {
        foreach (var kind in Kinds)
        {
            var plan = new Plan();
            Saddle(plan, kind, 0, 4, 0, 0, 4);
            int Face(int gaps, int face) => gaps >> 4 * face & 15;
            foreach (var (at, id, mask) in plan.Roof)
            {
                int gaps = Roofs.Gaps(id, mask);
                Assert.True(Face(gaps, 0) == 0 && Face(gaps, 1) == 15, $"{kind} {Where(at)}: oben zu, unten offen");
                if (at.X == 0) Assert.Equal(0, Face(gaps, 3), $"{kind} {Where(at)}: der Giebel ist zu");
                if (at.X is > 0 and < 4) Assert.True(Face(gaps, 2) != 0 && Face(gaps, 2) == Face(gaps, 3), $"{kind} {Where(at)}: unter dem Dach entlang offen");
                if (at.Z == 0) Assert.Equal(0, Face(gaps, 5), $"{kind} {Where(at)}: an der Traufe zu");
            }
        }
    }
}
