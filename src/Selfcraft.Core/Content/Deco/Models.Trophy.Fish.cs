using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Der ausgestopfte Fisch: ein runder Leib aus schmalen Scheiben mit dem Bild seiner Art, gefächerte Flossen mit Strahlen samt gegabeltem
/// Schwanz, Auge, Kiemendeckel und Maul, auf einem eigenen ovalen Brett mit Namensschild. Die Maße kommen aus der Figur der Art
/// (<see cref="FishPaint"/>), damit jeder Fisch seine eigene Gestalt behält.
/// </summary>
public static partial class Models
{
    /// <summary>Eine Scheibe des Leibs, die ihr Bild nach dem Ort trägt.</summary>
    private readonly record struct FishSlice(Vector3 Low, Vector3 High);

    /// <summary>Alles in der Größe des Gegenstands (Kopf bei kleinem x, Mitte bei (8, 8, 8)), bevor es vergrößert und gehängt wird.</summary>
    private sealed record CaughtFish(List<FishSlice> Body, Carving Parts, float Length, float Low, float High, float Back, int Side, int Top);

    private static readonly Dictionary<FishKind, CaughtFish> Catches = [];

    private static CaughtFish CatchOf(FishKind kind)
    {
        lock (Catches) return Catches.TryGetValue(kind, out var known) ? known : Catches[kind] = StuffFish(kind);
    }

    private static CaughtFish StuffFish(FishKind kind)
    {
        var paint = FishPaint.Of(kind);
        var source = paint.Upright();
        var trunk = source.Where(b => b.TopTile >= 0).ToList();
        int side = trunk[0].Tile, topTile = trunk[0].TopTile;
        var core = trunk.Where(b => b.Z1 - b.Z0 > 0.62f).ToList();
        if (core.Count == 0) core = trunk;
        float from = core.Min(b => b.X0), to = core.Max(b => b.X1);

        // Umriss: oben, unten und halbe Breite, leicht geglättet
        const float Fine = 0.25f;
        int n = (int)System.MathF.Ceiling((to - from) / Fine);
        var raw = new (float Top, float Bottom, float Half)[n];
        for (int i = 0; i < n; i++)
        {
            float x = from + (i + 0.5f) * Fine;
            var at = core.Where(b => b.X0 <= x && b.X1 >= x).ToList();
            if (at.Count == 0) at = [core.MinBy(b => System.MathF.Abs((b.X0 + b.X1) / 2 - x))];
            raw[i] = (at.Max(b => b.Y1), at.Min(b => b.Y0), at.Max(b => System.MathF.Max(b.Z1 - 8, 8 - b.Z0)));
        }
        (float Top, float Bottom, float Half) Profile(float x)
        {
            int mid = System.Math.Clamp((int)((x - from) / Fine), 0, n - 1), reach = System.Math.Min(3, System.Math.Min(mid, n - 1 - mid) + 1);
            float top = 0, bottom = 0, half = 0;
            int count = 0;
            for (int i = System.Math.Max(0, mid - reach); i <= System.Math.Min(n - 1, mid + reach); i++, count++)
                (top, bottom, half) = (top + raw[i].Top, bottom + raw[i].Bottom, half + raw[i].Half);
            return (top / count, bottom / count, half / count);
        }

        float length = to - from, tall = raw.Max(r => r.Top - r.Bottom), wide = raw.Max(r => r.Half);
        // Wo die Haut an der Seite in der Höhe y liegt (die Scheiben sind dreistufig gerundet)
        float Skin(float x, float y)
        {
            var (top, bottom, half) = Profile(x);
            float rel = System.MathF.Abs(y - (top + bottom) / 2) / System.MathF.Max(0.1f, (top - bottom) / 2);
            return half * (half < 0.7f || rel <= 0.68f ? 1 : 0.68f);
        }

        // ---- Leib ----
        var body = new List<FishSlice>();
        int slices = (int)System.MathF.Ceiling(length / 0.55f);
        float step = length / slices;
        for (int i = 0; i < slices; i++)
        {
            float x0 = from + i * step, x1 = x0 + step;
            var (top, bottom, half) = Profile(x0 + step / 2);
            if (i == 0) (top, bottom, half) = (top - (top - bottom) * 0.14f, bottom + (top - bottom) * 0.14f, half * 0.75f); // die Nase rund
            // auf wenige Stufen gerundet: Gleiche Scheiben wachsen zu langen, glatten Bahnen zusammen
            (top, bottom, half) = (System.MathF.Round(top / 0.4f) * 0.4f, System.MathF.Round(bottom / 0.4f) * 0.4f, System.MathF.Max(0.3f, System.MathF.Round(half / 0.3f) * 0.3f));
            float c = (top + bottom) / 2, h = (top - bottom) / 2;
            void Add(float z0, float z1, float part) => body.Add(new(new(x0, c - h * part, z0), new(x1, c + h * part, z1)));
            if (half < 0.7f) { Add(8 - half, 8 + half, 1); continue; }
            Add(8 - half * 0.68f, 8 + half * 0.68f, 1);
            Add(8 - half, 8 - half * 0.68f, 0.68f);
            Add(8 + half * 0.68f, 8 + half, 0.68f);
        }

        body = [.. body.GroupBy(b => (b.Low.Y, b.High.Y, b.Low.Z, b.High.Z)).SelectMany(Joined)];

        // ---- Flossen: die Punkte der schrägen Teile der Figur, nach ihrem Platz sortiert, dann als Strahlen neu gezogen ----
        var parts = new Carving();
        List<Vector2> dorsal = [], anal = [], tail = [];
        List<Vector2>[] flank = [[], []];
        float ownLow = from, ownHigh = to, lowest = raw.Min(r => r.Bottom), highest = raw.Max(r => r.Top);
        int finA = DecoPack.TrophyTile(DecoPack.TrophyBlack), finB = finA;
        var fins = source.Where(b => b.TopTile < 0 || b.Z1 - b.Z0 <= 0.62f).ToList();
        // die Farbe mit der größten Fläche ist die Flossenhaut, die andere gibt nur feine Strahlen
        var tiles = fins.Where(b => b.TopTile < 0).GroupBy(b => b.Tile).OrderByDescending(g => g.Sum(b => (b.X1 - b.X0) * (b.Y1 - b.Y0))).Select(g => g.Key).ToList();
        if (tiles.Count > 0) (finA, finB) = (tiles[0], tiles[^1]);
        foreach (var box in fins)
        {
            var points = Samples(box).ToList();
            var center = points.Aggregate(Vector3.Zero, (a, p) => a + p) / points.Count;
            var (top, bottom, half) = Profile(center.X);
            if (System.MathF.Abs(center.Z - 8) > System.MathF.Max(0.55f, half * 0.45f) && center.X < to - length * 0.15f)
            {
                flank[center.Z > 8 ? 1 : 0].AddRange(points.Select(p => new Vector2(p.X, p.Y)));
                continue;
            }
            bool reachesBack = points.Max(p => p.X) > to + 0.3f;
            foreach (var p in points)
                if (reachesBack && p.X > to - 1.1f) tail.Add(new(p.X, p.Y));
                else if (p.X > to + 0.3f) tail.Add(new(p.X, p.Y));
                else (p.Y >= (Profile(p.X).Top + Profile(p.X).Bottom) / 2 ? dorsal : anal).Add(new(p.X, p.Y));
        }
        foreach (var p in dorsal.Concat(anal).Concat(tail))
            (ownLow, ownHigh, lowest, highest) = (System.MathF.Min(ownLow, p.X), System.MathF.Max(ownHigh, p.X), System.MathF.Min(lowest, p.Y), System.MathF.Max(highest, p.Y));

        // Haut aus überlappenden Bahnen verschiedener Dicke (Nachbarn liegen nie in derselben Ebene), darauf jeder dritte Platz ein dünner Strahl
        void Fin(Vector3 root, Vector3 tip, int k)
        {
            parts.Flat(root, tip, 0.66f, k % 2 == 0 ? 0.13f : 0.19f, Vector3.UnitZ, finA);
            if (k % 3 == 0) parts.Flat(root, tip + (tip - root) * 0.02f, 0.13f, 0.3f, Vector3.UnitZ, finB);
        }

        // Rücken- und Afterflosse: je Stelle ein Strahl vom Leib bis zum Rand, nach hinten geneigt, dick und dünn im Wechsel (Haut und Strahl)
        void Median(List<Vector2> points, float way)
        {
            if (points.Count == 0) return;
            float a = points.Min(p => p.X), b = points.Max(p => p.X);
            int k = 0;
            for (float x = a + 0.15f; x <= b; x += 0.42f, k++)
            {
                var near = points.Where(p => System.MathF.Abs(p.X - x) < 0.35f).ToList();
                if (near.Count == 0) continue;
                var (top, bottom, _) = Profile(x);
                float edge = way > 0 ? top : bottom, far = way > 0 ? near.Max(p => p.Y) : near.Min(p => p.Y), rise = (far - edge) * way;
                if (rise < 0.3f) continue;
                var root = new Vector3(x - System.MathF.Min(1.1f, rise * 0.45f), edge - way * (0.3f + k % 3 * 0.19f), 8); // die Enden stecken verschieden tief im Leib
                var tip = new Vector3(x + 0.1f, far, 8);
                Fin(root, tip, k);
            }
        }
        Median(dorsal, 1);
        Median(anal, -1);

        // Schwanzflosse: ein Fächer von der Schwanzwurzel bis an den Umriss, so zeigt sich die Gabel
        if (tail.Count > 0)
        {
            var (top, bottom, _) = Profile(to - 0.6f);
            float waist = (top + bottom) / 2, low = tail.Min(p => p.Y), high = tail.Max(p => p.Y);
            int k = 0;
            for (float y = low + 0.12f; y <= high; y += 0.32f, k++)
            {
                var near = tail.Where(p => System.MathF.Abs(p.Y - y) < 0.4f).ToList();
                float end = near.Count == 0 ? to : near.Max(p => p.X);
                if (end < to + 0.85f) end = to + 0.85f; // zwischen den Lappen spannt sich Schwimmhaut
                var root = new Vector3(to - 0.55f - k % 3 * 0.21f, waist + (y - waist) * 0.55f, 8);
                Fin(root, new(end, y, 8), k);
            }
            foreach (var corner in (Vector2[])[tail.MaxBy(p => p.Y * 2 + p.X), tail.MaxBy(p => -p.Y * 2 + p.X)])
                parts.Flat(new(to - 0.4f, waist + (corner.Y > waist ? 0.3f : -0.3f), 8), new(corner.X, corner.Y, 8), 0.3f, 0.55f, Vector3.UnitZ, finA);
        }

        // Brust- und Bauchflossen: kleine Fächer, leicht abgespreizt
        for (int f = 0; f < 2; f++)
        {
            if (flank[f].Count == 0) continue;
            float s = f == 0 ? -1 : 1;
            // vorn die Brustflosse, weiter hinten die Bauchflosse: an der größten Lücke getrennt
            var sorted = flank[f].OrderBy(p => p.X).ToList();
            int cut = 0;
            float gap = 0.6f;
            for (int i = 1; i < sorted.Count; i++)
                if (sorted[i].X - sorted[i - 1].X > gap) (cut, gap) = (i, sorted[i].X - sorted[i - 1].X);
            foreach (var group in cut == 0 ? [sorted] : (List<List<Vector2>>)[sorted[..cut], sorted[cut..]])
            {
                float a = group.Min(p => p.X), b = group.Max(p => p.X), low = group.Min(p => p.Y), high = group.Max(p => p.Y);
                var front = group.Where(p => p.X < a + 0.5f).ToList();
                var start = new Vector2(a + 0.2f, front.Average(p => p.Y));
                var root = new Vector3(start.X, start.Y, 8 + s * (Skin(start.X, start.Y) + 0.1f));
                // ein kurzer, dicht geschlossener Fächer am Leib anliegend
                for (int k = 0; k < 4; k++)
                {
                    float y = start.Y + (low + (high - low) * k / 3 - start.Y) * 0.55f, x = start.X + (b - (k is 0 or 3 ? 0.35f : 0) - start.X) * 0.78f;
                    var tip = new Vector3(x, y, 8 + s * (Skin(x, y) + 0.3f + k * 0.1f));
                    // die vier Strahlen kommen aus verschiedenen Höhen und sind verschieden dick: Nichts liegt aufeinander
                    parts.Flat(root + new Vector3(0, (k - 1.5f) * 0.22f, (k - 1.5f) * s * 0.07f), tip, 0.64f - k * 0.04f, 0.12f + (k & 1) * 0.04f, Vector3.UnitZ, finA);
                }
            }
        }

        // ---- Auge, Kiemendeckel, Maul ----
        int black = DecoPack.TrophyTile(DecoPack.TrophyBlack), white = DecoPack.TrophyTile(DecoPack.TrophyWhite), amber = DecoPack.TrophyTile(DecoPack.TrophyAmber);
        var spots = paint.EyeSpots.ToList();
        var eye = spots.Count > 0 ? new Vector2(spots.Average(p => p.X), spots.Average(p => p.Y)) : new Vector2(from + length * 0.12f, 8);
        float round = System.Math.Clamp(tall * 0.07f, 0.32f, 0.6f);
        float gill = System.MathF.Min(to - 1, eye.X + System.Math.Clamp(length * 0.1f, 1.0f, 1.9f));
        foreach (float s in (float[])[-1, 1])
        {
            float z = 8 + s * (Skin(eye.X, eye.Y) + 0.04f);
            parts.Box(eye.X, eye.Y, z, round * 2, round * 2, 0.18f, amber);
            parts.Box(eye.X, eye.Y, z + s * 0.02f, round * 1.75f, round * 1.75f, 0.24f, amber, roll: 45);
            parts.Box(eye.X - round * 0.1f, eye.Y, z + s * 0.16f, round * 1.1f, round * 1.1f, 0.16f, black);
            parts.Box(eye.X - round * 0.42f, eye.Y + round * 0.38f, z + s * 0.27f, round * 0.45f, round * 0.45f, 0.1f, white);

            var (top, bottom, _) = Profile(gill);
            float c = (top + bottom) / 2, h = (top - bottom) / 2;
            Vector3 G(float dx, float dy) => new(gill + dx, c + h * dy, 8 + s * (Skin(gill + dx, c + h * dy) + 0.02f));
            Vector3[] arc = [G(-0.55f, 0.72f), G(-0.1f, 0.4f), G(0.08f, 0), G(-0.15f, -0.4f), G(-0.75f, -0.72f)];
            for (int i = 0; i + 1 < arc.Length; i++) parts.Rod(arc[i], arc[i + 1], 0.11f, 0.11f + i * 0.006f, finB); // das Bild der Seite zeigt ihn schon, hier nur die Kante

            var nose = Profile(from + 0.3f);
            float mouth = (nose.Top + nose.Bottom) / 2;
            Vector3 M(float dx, float dy) => new(from + dx, mouth + dy, 8 + s * (Skin(from + dx + 0.1f, mouth + dy) + 0.03f));
            parts.Rod(M(0.05f, -0.05f), M(0.75f, -tall * 0.05f), 0.17f, 0.17f, black);
            parts.Rod(M(0.75f, -tall * 0.05f), M(1.35f, -tall * 0.11f), 0.17f, 0.15f, black);
        }

        // ---- das eigene Brett: oval, mit Randleiste und Messingschild ----
        int board = DecoPack.TrophyTile(DecoPack.TrophyBoard), dark = DecoPack.TrophyTile(DecoPack.TrophyWoodDark), mid = DecoPack.TrophyTile(DecoPack.TrophyWoodMid),
            light = DecoPack.TrophyTile(DecoPack.TrophyWoodLight), brass = DecoPack.TrophyTile(DecoPack.TrophyBrass), iron = DecoPack.TrophyTile(DecoPack.TrophyIron);
        float full = ownHigh - ownLow, cx = (ownLow + ownHigh) / 2, cy = (lowest + highest) / 2;
        float ra = System.MathF.Min(8.4f, full * 0.5f + 0.4f), rb = System.Math.Clamp((highest - lowest) * 0.5f + 0.7f, 3.4f, 7.2f);
        float back = 8 - wide - 1.6f;
        float Oval(float y, float a, float b) => a * System.MathF.Pow(System.MathF.Max(0, 1 - System.MathF.Pow(System.MathF.Abs(y / b), 2.4f)), 1 / 2.4f);
        for (float y = -rb; y < rb - 0.01f; y += 0.5f)
        {
            float next = System.MathF.Min(rb, y + 0.5f), middle = (y + next) / 2, half = Oval(middle, ra, rb);
            parts.Span(cx - half, cy + y, back - 0.7f, cx + half, cy + next + 0.02f, back, board);
            float inner = Oval(middle, ra - 1.25f, rb - 1.05f);
            if (inner > 0.5f) parts.Span(cx - inner, cy + y, back, cx + inner, cy + next + 0.02f, back + 0.22f, dark);
        }
        const int Around = 36;
        Vector3 Rim(int i, float shrink, float z)
        {
            var (s, c) = System.MathF.SinCos(i * 2 * System.MathF.PI / Around);
            static float Fuller(float v) => System.MathF.Sign(v) * System.MathF.Pow(System.MathF.Abs(v), 2 / 2.4f);
            return new(cx + Fuller(c) * (ra - shrink), cy + Fuller(s) * (rb - shrink), z);
        }
        for (int i = 0; i < Around; i++)
        {
            parts.Rod(Rim(i, 0.4f, back + 0.14f), Rim(i + 1, 0.4f, back + 0.14f), 0.7f, 0.6f - (i & 1) * 0.08f, mid, over: 0.1f);
            parts.Rod(Rim(i, 0.4f, back + 0.52f), Rim(i + 1, 0.4f, back + 0.52f), 0.26f, 0.24f - (i & 1) * 0.06f, light, over: 0.04f);
        }
        float plate = cy - rb + 1.05f;
        parts.Box(cx, plate, back + 0.62f, 3.4f, 0.95f, 0.24f, brass);
        parts.Box(cx - 1.35f, plate, back + 0.77f, 0.28f, 0.28f, 0.12f, iron, roll: 45);
        parts.Box(cx + 1.35f, plate, back + 0.77f, 0.28f, 0.28f, 0.12f, iron, roll: 45);
        for (int i = 0; i < 3; i++) parts.Box(cx - 0.6f + i * 0.6f, plate, back + 0.76f, 0.36f, 0.16f, 0.1f, iron);
        foreach (float x in (float[])[from + length * 0.3f, from + length * 0.78f])
        {
            var (top, bottom, half) = Profile(x);
            parts.Rod(new(x, (top + bottom) / 2, back), new(x, (top + bottom) / 2, 8 - half * 0.5f), 0.7f, 0.7f, mid);
        }
        return new(body, parts, full, cy - rb, cy + rb, back - 0.7f, side, topTile);

        static IEnumerable<FishSlice> Joined(IEnumerable<FishSlice> same)
        {
            FishSlice? open = null;
            foreach (var slice in same.OrderBy(s => s.Low.X))
            {
                if (open is { } run && slice.Low.X - run.High.X < 0.01f) open = run with { High = slice.High };
                else
                {
                    if (open is { } done) yield return done;
                    open = slice;
                }
            }
            if (open is { } last) yield return last;
        }

        static IEnumerable<Vector3> Samples(ModelBox b)
        {
            const float Rad = System.MathF.PI / 180;
            var pivot = new Vector3(b.Ox, b.Oy, b.Oz);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, b.RotZ * Rad) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.RotY * Rad)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.RotX * Rad); // erst X, dann Y, dann Z
            for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 8; j++)
            for (int k = 0; k <= 8; k++)
                yield return Vector3.Transform(new Vector3(b.X0 + (b.X1 - b.X0) * i / 8, b.Y0 + (b.Y1 - b.Y0) * j / 8, b.Z0 + (b.Z1 - b.Z0) * k / 8) - pivot, turn) + pivot;
        }
    }

    /// <summary>
    /// Der Fisch samt Brett, um die Blockmitte <paramref name="scale"/>-fach vergrößert, um <paramref name="shift"/> verschoben und in die Richtung
    /// <paramref name="facing"/> gedreht. Die Scheiben des Leibs behalten dabei ihr Bild.
    /// </summary>
    private static void Mounted(List<ModelBox> into, CaughtFish fish, float scale, Vector3 shift, int facing)
    {
        var center = new Vector3(8);
        var t = center - center * scale + shift;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -(facing & 3) * System.MathF.PI / 2);
        fish.Parts.Boxes(into, scale, turn, center + Vector3.Transform(t - center, turn));
        float yaw = -(facing & 3) * 90;
        foreach (var slab in fish.Body)
        {
            Vector3 a = slab.Low * scale + t, b = slab.High * scale + t;
            var box = new ModelBox(a.X, a.Y, a.Z, b.X, b.Y, b.Z, fish.Side, Zoom: 1 / scale, Du: -t.X / (16 * scale), RotY: yaw, Ox: 8, Oy: 8, Oz: 8);
            // Seiten und Deckel getrennt: ihr Bild verschiebt sich verschieden
            into.Add(box with { Hide = 3, Dv = 1 - 1 / scale + t.Y / (16 * scale) });
            into.Add(box with { Tile = fish.Top, Hide = 60, Dv = -t.Z / (16 * scale) });
        }
    }
}
