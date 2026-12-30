using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Lastkahn (Bronze), Segelboot (Eisen) und Fischkutter (Mechanik).</summary>
public static partial class Models
{
    /// <summary>
    /// Ein Holzrumpf: Außenlinien am Boden (<paramref name="Low"/>) und am Schanzkleid (<paramref name="High"/>), dazwischen Plankengänge von unten
    /// nach oben; T sagt, wie weit ein Gang zwischen den beiden Linien liegt.
    /// </summary>
    private sealed record WoodHull((float Z, float W)[] Low, (float Z, float W)[] High, (float Y0, float Y1, float T, int Tile)[] Strakes, float Plank)
    {
        public (float Z, float W)[] Line(int j, float inset = 0) => LineAt(Low, High, Strakes[j].T, inset);

        /// <summary>So stark, dass der Gang innen über den unteren reicht: sonst bliebe zwischen beiden ein Schlitz.</summary>
        public float Thick(int j) => j == 0 ? Plank : MathF.Max(Plank, Line(j).Zip(Line(j - 1), (a, b) => a.W - b.W).Max() + 0.5f);

        public float Inner(int j, float z) => WidthAt(Line(j), z) - Thick(j);
    }

    /// <summary>Ein Stück der Linie zwischen zwei Stellen.</summary>
    private static (float Z, float W)[] Cut((float Z, float W)[] line, float from, float to)
    {
        from = System.Math.Max(from, line[0].Z);
        to = System.Math.Min(to, line[^1].Z);
        return [(from, WidthAt(line, from)), .. line.Where(s => s.Z > from + 0.2f && s.Z < to - 0.2f), (to, WidthAt(line, to))];
    }

    /// <summary>Arbeiten der Reihe nach auf die Stücke eines Bauschritts verteilen, möglichst für jedes Stück eine.</summary>
    private static void Spread(Shipyard y, int step, List<Action> jobs)
    {
        int count = (y.Def.Steps[step].Count + y.Def.Steps[step].Bundle - 1) / y.Def.Steps[step].Bundle; // der letzte Bund darf kleiner sein
        for (int i = 0; i < jobs.Count; i++)
        {
            y.At(step, i * count / jobs.Count);
            jobs[i]();
        }
    }

    /// <summary>Spanten: quer über den Boden und an beiden Seiten mit den Gängen nach außen.</summary>
    private static List<Action> Ribs(Shipyard y, WoodHull hull, float[] at, float thick = 1.5f, int tile = BoatTiles.Frame) =>
        [.. at.Select(z => (Action)(() =>
        {
            float half = thick / 2;
            float low = hull.Strakes[0].Y0 + 0.7f;
            y.Box(-hull.Inner(0, z), low, z - half, hull.Inner(0, z), low + 1.8f, z + half, tile, grain: 0);
            for (int j = 0; j < hull.Strakes.Length; j++)
            {
                float w = hull.Inner(j, z) + 0.15f;
                if (w > 2) y.Pair(w - 1.6f, j == 0 ? low + 1 : hull.Strakes[j].Y0 + 0.25f, z - half, w, hull.Strakes[j].Y1 - (j == hull.Strakes.Length - 1 ? 0.5f : 0), z + half, tile, grain: 1);
            }
        }))];

    /// <summary>Boden und Gänge, jeder Gang in zwei Längen mit versetztem Stoß, erst rechts, dann links.</summary>
    private static List<Action> Planking(Shipyard y, WoodHull hull, float bottomWidth, int bottom, float low = 0.8f)
    {
        var jobs = new List<Action>
        {
            () => y.Boards(Cut(hull.Line(0, 0.4f), -999, 0), low, low + 1.1f, bottomWidth, bottom),
            () => y.Boards(Cut(hull.Line(0, 0.4f), 0, 999), low, low + 1.1f, bottomWidth, bottom),
        };
        for (int j = 0; j < hull.Strakes.Length; j++)
        {
            int k = j;
            var s = hull.Strakes[j];
            float butt = (j % 3 - 1) * 9 + 1;
            foreach (int side in (int[])[1, -1])
                foreach (bool bow in (bool[])[true, false])
                    jobs.Add(() => y.Strake(Cut(hull.Line(k), bow ? -999 : butt, bow ? butt : 999), side, s.Y0, s.Y1, hull.Thick(k), s.Tile, true, joined: !bow));
        }
        return jobs;
    }

    /// <summary>Spiegel am Heck aus einem Brett je Gang.</summary>
    private static void Transom(Shipyard y, WoodHull hull, float top)
    {
        for (int j = 0; j < hull.Strakes.Length; j++)
        {
            var (z, w) = hull.Line(j)[^1];
            var s = hull.Strakes[j];
            y.Box(-w + 0.5f, s.Y0 + (j == 0 ? 0.1f : -0.1f), z - 1.9f, w - 0.5f, j == hull.Strakes.Length - 1 ? top : s.Y1 - 0.4f, z - 0.3f, s.Tile, grain: 0);
        }
    }

    /// <summary>Pech in den Nähten zwischen den Gängen, in Vierteln: Bug und Heck, rechts und links.</summary>
    private static List<Action> Caulking(Shipyard y, WoodHull hull)
    {
        var jobs = new List<Action>();
        foreach (bool bow in (bool[])[true, false])
            foreach (int side in (int[])[1, -1])
                for (int j = 0; j + 1 < hull.Strakes.Length; j += 2)
                {
                    int k = j;
                    jobs.Add(() =>
                    {
                        for (int i = k; i < System.Math.Min(k + 2, hull.Strakes.Length - 1); i++)
                            y.Strake(Cut(hull.Line(i, -0.3f), bow ? -999 : 0, bow ? 0 : 999), side, hull.Strakes[i + 1].Y0 - 0.45f, hull.Strakes[i + 1].Y0 + 0.25f, 0.8f, BoatTiles.Pitch);
                    });
                }
        return jobs;
    }

    // ---------------- Ladung ----------------

    private static ModelBox Spun(ModelBox b, float yaw, float x, float z) => b with { RotY = yaw, Ox = x, Oz = z };

    /// <summary>Kiste aus Brettern mit Eckleisten und Deckel, um <paramref name="yaw"/> Grad gedreht abgestellt.</summary>
    private static void CrateAt(Shipyard y, float x, float floor, float z, float half, float high, float yaw)
    {
        int board = BoatTiles.Of(BoatTiles.Crate), frame = BoatTiles.Of(BoatTiles.Frame);
        void Add(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain) =>
            y.Add(Spun(new(x + x0, floor + y0, z + z0, x + x1, floor + y1, z + z1, tile, Grain: grain, Du: (x + 40) / 23 % 1), yaw, x, z));
        Add(-half + 0.3f, 0, -half + 0.3f, half - 0.3f, high - 0.3f, half - 0.3f, board, 0);
        foreach (float sx in (float[])[-1, 1])
            foreach (float sz in (float[])[-1, 1])
                Add(System.Math.Min(sx * half, sx * (half - 1.1f)), 0, System.Math.Min(sz * half, sz * (half - 1.1f)), System.Math.Max(sx * half, sx * (half - 1.1f)), high, System.Math.Max(sz * half, sz * (half - 1.1f)), frame, 1);
        foreach (float s in (float[])[-1, 1])
            foreach (float h in (float[])[0, high - 1.1f])
            {
                Add(-half + 1, h, s * half - (s > 0 ? 0.9f : 0), half - 1, h + 1.1f, s * half + (s > 0 ? 0 : 0.9f), frame, 0);
                Add(s * half - (s > 0 ? 0.9f : 0), h, -half + 1, s * half + (s > 0 ? 0 : 0.9f), h + 1.1f, half - 1, frame, 2);
            }
    }

    /// <summary>Fass: bauchig, mit vier Reifen; stehend, sonst längs liegend.</summary>
    private static void BarrelAt(Shipyard y, float x, float floor, float z, float r, float high, bool lying = false)
    {
        int axis = lying ? 2 : 1;
        float p = x, q = lying ? floor + r : z, from = lying ? z - high / 2 : floor;
        // die Reifen zuerst: Was mit ihnen in einer Ebene läge, rückt danach ein, und sie bleiben gleich breit
        foreach (var (at, wide) in ((float, float)[])[(0.4f, r - 0.45f), (high * 0.24f, r), (high * 0.68f, r), (high - 1.2f, r - 0.45f)])
            y.Round(axis, from + at, from + at + 0.8f, p, q, wide + 0.15f, BoatTiles.Riveted);
        y.Round(axis, from, from + high * 0.24f, p, q, r - 0.45f, BoatTiles.Barrel, BoatTiles.Frame);
        y.Round(axis, from + high * 0.76f, from + high, p, q, r - 0.45f, BoatTiles.Barrel, BoatTiles.Frame);
        y.Round(axis, from + high * 0.2f, from + high * 0.8f, p, q, r, BoatTiles.Barrel);
    }

    /// <summary>Sack mit zugebundenem Hals.</summary>
    private static void SackAt(Shipyard y, float x, float floor, float z, float yaw, float size = 1)
    {
        int cloth = BoatTiles.Of(BoatTiles.Canvas), cord = BoatTiles.Of(BoatTiles.Cord);
        void Add(float w, float h0, float h1, float d, int tile) =>
            y.Add(Spun(new(x - w * size, floor + h0 * size, z - d * size, x + w * size, floor + h1 * size, z + d * size, tile, Du: 0.3f), yaw, x, z));
        Add(3.1f, 0, 3.4f, 2.3f, cloth);
        Add(2.6f, 3.2f, 5, 1.9f, cloth);
        Add(1.3f, 4.8f, 5.7f, 1, cord);
        Add(1.7f, 5.6f, 6.7f, 1.3f, cloth);
    }

    // ---------------- Lastkahn ----------------

    private static readonly (float Z, float W)[] BargeLow = [(-33.5f, 8.7f), (-27, 12.8f), (-20, 14.9f), (20, 14.9f), (27, 12.8f), (33.5f, 8.7f)],
        BargeHigh = [(-41.1f, 8.5f), (-33, 12.3f), (-24, 15.5f), (24, 15.5f), (33, 12.3f), (41.1f, 8.5f)];

    /// <summary>Breit und flach wie ein Kasten, vorn und hinten schräg hochgezogen, schwarz geteert; mittschiffs Kisten, Fässer und Säcke unter Seilen.</summary>
    private static void BuildBarge(Shipyard y)
    {
        const int tar = BoatTiles.Tarred;
        var hull = new WoodHull(BargeLow, BargeHigh, [(0.7f, 3.9f, 0.12f, tar), (3.5f, 6.6f, 0.45f, tar), (6.2f, 9.2f, 0.75f, tar), (8.8f, 11, 1, tar)], 1.4f);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16;

        // Kiel: drei Kufen, die vorn und hinten mit hochgehen
        foreach (float x in (float[])[-7, 0, 7])
        {
            y.Box(x - 0.9f, 0, -33.5f, x + 0.9f, 1.3f, 33.5f, BoatTiles.Frame, grain: 2);
            y.Spar(x, 0.8f, -33, x, 9.4f, -40.4f, 1.6f, BoatTiles.Frame, BoatTiles.LogEnd);
            y.Spar(x, 0.8f, 33, x, 9.4f, 40.4f, 1.6f, BoatTiles.Frame, BoatTiles.LogEnd);
        }
        Spread(y, 0, Ribs(y, hull, [-29, -17, -5.5f, 5.5f, 17, 29]));

        var jobs = Planking(y, hull, 3.6f, tar);
        foreach (int end in (int[])[-1, 1]) // die Schrägen vorn und hinten
            jobs.Insert(end < 0 ? 2 : 3, () =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = -8.4f + 1.4f + i * 2.8f;
                    y.Spar(new Vector3(x, 1.3f, end * 33), new Vector3(x, 10.4f, end * 40.5f), 2.75f, 1.3f, tar, BoatTiles.LogEnd);
                }
            });
        jobs.Add(() => // Scheuerleiste und Schanzkleid
        {
            foreach (int side in (int[])[1, -1]) y.Strake(LineAt(BargeLow, BargeHigh, 1, -0.4f), side, 10.6f, 11.6f, 2.2f, BoatTiles.Frame);
        });
        jobs.Add(() =>
        {
            foreach (int end in (int[])[-1, 1])
            {
                foreach (int side in (int[])[1, -1])
                    y.Strake(end < 0 ? Cut(LineAt(BargeLow, BargeHigh, 1, 0.3f), -999, -26) : Cut(LineAt(BargeLow, BargeHigh, 1, 0.3f), 30, 999), side, 11.5f, 12.8f, 1.7f, BoatTiles.Frame, end: BoatTiles.LogEnd);
                y.Box(-8.7f, 9.6f, end < 0 ? -41.5f : 39.2f, 8.7f, 12.8f, end < 0 ? -39.2f : 41.5f, BoatTiles.Frame, BoatTiles.LogEnd, grain: 0);
                foreach (float x in (float[])[-5.5f, 5.5f]) // Eisenbänder und Poller
                {
                    y.Box(x - 0.9f, 9.3f, end < 0 ? -41.6f : 39, x + 0.9f, 12.9f, end < 0 ? -39 : 41.6f, BoatTiles.Riveted);
                }
            }
        });
        var inside = LineAt(BargeLow, BargeHigh, 0.45f, 2.2f);
        jobs.Add(() => y.Boards(Cut(inside, -34, -12), floor - 0.9f, floor, 3.4f, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f));
        jobs.Add(() => y.Boards(Cut(inside, -12, 12), floor - 0.9f, floor, 3.4f, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f));
        jobs.Add(() => y.Boards(Cut(inside, 12, 34), floor - 0.9f, floor, 3.4f, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f));
        jobs.Add(() =>
        {
            // Bänke hinten für den Schiffer, vorn für zwei; Decks über den Schrägen
            foreach (var (z0, z1) in ((float, float)[])[(25, 29.6f), (-29.4f, -24.8f)])
            {
                float w = System.Math.Min(hull.Inner(2, z0), hull.Inner(2, z1)) + 0.2f, mid = (z0 + z1) / 2;
                y.Box(-w, bench - 1.1f, z0, w, bench, mid - 0.12f, BoatTiles.Deck, grain: 0);
                y.Box(-w, bench - 1.1f, mid + 0.12f, w, bench, z1, BoatTiles.Deck, grain: 0);
                foreach (float x in (float[])[-w + 1.6f, 0, w - 1.6f]) y.Box(x - 0.8f, floor - 0.2f, mid - 1.4f, x + 0.8f, bench - 0.9f, mid + 1.4f, BoatTiles.Frame, grain: 1);
            }
            foreach (int end in (int[])[-1, 1]) y.Boards(end < 0 ? Cut(LineAt(BargeLow, BargeHigh, 0.9f, 1.5f), -999, -33.8f) : Cut(LineAt(BargeLow, BargeHigh, 0.9f, 1.5f), 33.8f, 999), 9.7f, 10.7f, 2.9f, BoatTiles.Deck, gap: 0.15f);
            y.Box(-9, floor - 0.2f, 18.6f, 9, floor + 1, 19.8f, BoatTiles.Frame, grain: 0); // Stemmbrett
        });
        Spread(y, 1, jobs);
        // Abdichten: der ganze Boden bekommt bis über die Wasserlinie einen schwarzen Anstrich aus Pech, erst der Bug, dann das Heck
        var pitch = Caulking(y, hull);
        foreach (int end in (int[])[-1, 1])
            foreach (int side in (int[])[1, -1])
                pitch.Insert(end < 0 ? pitch.Count / 2 : pitch.Count, () =>
                {
                    foreach (var (j, y0, y1) in ((int, float, float)[])[(0, 0.8f, 3.6f), (1, 3.4f, 6.3f), (2, 6.1f, 7.6f)])
                        y.Strake(Cut(hull.Line(j, -0.35f), end < 0 ? -999 : 0, end < 0 ? 0 : 999), side, y0, y1, 0.7f, BoatTiles.Pitch);
                    float x = side > 0 ? 0.05f : -8.4f;
                    for (int i = 0; i < 3; i++) y.Spar(new Vector3(x + 1.4f + i * 2.8f, 0.9f, end * 33.5f), new Vector3(x + 1.4f + i * 2.8f, 7.2f, end * 38.7f), 2.8f, 1.3f, BoatTiles.Pitch);
                });
        Spread(y, 2, pitch);

        foreach (int side in (int[])[1, -1])
        {
            y.At(3, side > 0 ? 0 : 1);
            Oar(y, side, new Vector3(side * 15.6f, BoatMotion.OarlockHeight((float)y.Def.Seats[0].Y, OarLever(BoatKind.Barge), 0.2f) * 16,
                (float)(y.Def.Seats[0].Z + BoatMotion.OarlockFore) * 16), OarLever(BoatKind.Barge), 1.3f, BoatTiles.Ash);
            y.Free(); // die Ladung ragt über den Rand
            if (side > 0)
            {
                CrateAt(y, -7.6f, floor, -13.4f, 5, 8.6f, 3);
                CrateAt(y, -6.8f, floor + 8.6f, -13, 3.4f, 5.6f, -14);
                CrateAt(y, -8.2f, floor, -1.8f, 4.2f, 6.6f, -5);
                BarrelAt(y, 4.4f, floor, -15.4f, 3.7f, 10);
                BarrelAt(y, 11, floor, -11.6f, 3.4f, 9.4f);
            }
            else
            {
                BarrelAt(y, 9, floor, 0.4f, 3.6f, 10.4f, lying: true);
                SackAt(y, 2.4f, floor, -5, 12);
                SackAt(y, 1.4f, floor, 1.6f, -8, 0.9f);
                SackAt(y, -8.6f, floor, 7.4f, 20, 1.05f);
                Coil(y, 6.4f, floor, 9.8f, 2.6f, 3);
                // Seile über den Kisten, an der Scheuerleiste belegt
                y.Spar(-15, 11.2f, -14.2f, -10.4f, floor + 14.6f, -13.4f, 0.55f, BoatTiles.Cord);
                y.Spar(-10.6f, floor + 14.4f, -13.4f, -3.2f, floor + 14.4f, -12.8f, 0.55f, BoatTiles.Cord);
                y.Spar(-3.3f, floor + 14.6f, -12.8f, -0.6f, floor, -13.2f, 0.55f, BoatTiles.Cord);
                y.Spar(-14.9f, 11.2f, -1.4f, -12.5f, floor + 6.8f, -1.6f, 0.5f, BoatTiles.Cord);
                y.Spar(-12.6f, floor + 6.8f, -1.6f, -4, floor + 6.8f, -2.2f, 0.5f, BoatTiles.Cord);
                y.Spar(-4.1f, floor + 6.9f, -2.2f, -2.8f, floor, -2.4f, 0.5f, BoatTiles.Cord);
            }
        }
        y.Rim = LineAt(BargeLow, BargeHigh, 0.9f, 1);
        y.Lid = 9.6f;
        y.TightStep = 2;
    }

    // ---------------- Masten und Segel ----------------

    /// <summary>
    /// Gaffelsegel um den Mast: <paramref name="Foot"/> lang am Baum, <paramref name="Head"/> lang an der Gaffel, die vom Mast in Höhe
    /// <paramref name="Throat"/> bis <paramref name="Peak"/> ansteigt (Pixel über dem Baum).
    /// </summary>
    internal readonly record struct GaffSail(float Foot, float Head, float Throat, float Peak)
    {
        /// <summary>Hinterkante des Segels in dieser Höhe.</summary>
        public float Leech(float y) => Foot + (Head - Foot) * y / Peak;

        /// <summary>Oberkante des Segels an dieser Stelle.</summary>
        public float Top(float z) => Throat + (Peak - Throat) * z / Head;
    }

    private const float SailFrom = 1.6f, SailCloth = 1.2f; // Abstand vom Mast und Dicke des Tuchs

    private static GaffSail MainSail(BoatKind kind) => kind == BoatKind.Trawler ? new(37, 25, 34, 46) : new(43.5f, 27, 41, 56);

    /// <summary>Fock: Höhe des Kopfs und Länge des Fußes; das Vorstag steigt vom Bug nach hinten um <paramref name="Rake"/> je Pixel Höhe.</summary>
    internal readonly record struct Foresail(float High, float Foot, float Rake);

    private static Foresail Jib(BoatKind kind) => kind == BoatKind.Trawler ? new(50, 23, 0.589f) : new(56, 21.5f, 0.386f);

    /// <summary>Die gesetzten Segel als Stücke Tuch von 2 × 4 Pixeln; sie schieben sich beim Blähen gegeneinander, wie Blöcke.</summary>
    private static void SailCloths(Shipyard y, GaffSail s, int tile, int stripe)
    {
        const float wide = 2, high = 4;
        for (int row = 0; row * high < s.Peak; row++)
            for (float z = SailFrom; z < s.Foot; z += wide)
            {
                float y0 = 1 + row * high, mid = z + wide / 2, y1 = System.Math.Min(y0 + high, s.Top(mid)), z1 = System.Math.Min(z + wide, s.Leech((y0 + y1) / 2));
                if (y1 - y0 < 0.7f || z1 - z < 0.5f || mid > s.Leech(y0)) continue;
                int t = row is 9 or 10 && stripe >= 0 ? stripe : tile;
                y.Add(new(-SailCloth / 2, y0, z, SailCloth / 2, y1, z1, BoatTiles.Of(t)));
            }
        foreach (int row in (int[])[2, 4]) // Reffbändsel
            for (float z = 5; z < s.Leech(row * high) - 2; z += 5) y.Add(new(-1, row * high + 1.2f, z - 0.25f, 1, row * high + 3.2f, z + 0.25f, BoatTiles.Of(BoatTiles.Cord), Grain: 1));
        // Gaffel, an der Oberkante
        y.Spar(new Vector3(0, s.Throat + 0.6f, -0.6f), new Vector3(0, s.Peak + 1.4f, s.Head + 1.6f), 1.5f, 1.5f, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Box(-1.9f, s.Throat - 0.6f, -3.2f, 1.9f, s.Throat + 1, -1.2f, BoatTiles.Frame, grain: 2); // Klaue am Mast
    }

    /// <summary>
    /// Jeder Ecke des gesetzten Segels ihre Stelle im Tuch mitgeben (Schatten: 0 am Mast bis 1 am Schothorn, Himmelslicht: 0 unten bis 1 oben), für alle
    /// Ecken eines Stücks dieselbe. Danach richtet der Shader Bauch und Schlagen.
    /// </summary>
    public static void MarkSail(BoatKind kind, BoatMover mover, IReadOnlyList<ModelBox> boxes, MeshData sail)
    {
        var main = MainSail(kind);
        var jib = Jib(kind);
        int at = 0;
        foreach (var b in boxes)
        {
            float z = (b.Z0 + b.Z1) / 2, high = (b.Y0 + b.Y1) / 2, u, v;
            if (b.RotX != 0) (u, v) = (0, 1); // Gaffel und Lieken
            else if (mover == BoatMover.Jib) (u, v) = ((z - high * jib.Rake) / System.Math.Max(JibLeech(jib, high) - high * jib.Rake, 1), high / jib.High);
            else if (mover == BoatMover.Pennant) (u, v) = (z / PennantLength, 0.4f);
            else (u, v) = ((z - SailFrom) / (main.Leech(high) - SailFrom), high / main.Peak);
            int faces = 6 - BitOperations.PopCount((uint)b.Hide);
            for (int i = 0; i < faces * 4; i++, at++)
            {
                sail.Shades[at] = System.Math.Clamp(u, 0, 1);
                sail.SkyLight[at] = System.Math.Clamp(v, 0, 1);
            }
        }
    }

    private static float JibLeech(Foresail s, float y) => s.Foot + (s.High * s.Rake + 1.5f - s.Foot) * y / s.High;

    private const float PennantLength = 11;

    /// <summary>
    /// Alles über dem Deck: Mast aus zwei Stücken, Baum, Fock am Vorstag, Wimpel im Topp, die gerefften Rollen; je Bauschritt so verteilt, dass jedes Stück
    /// zu sehen ist.
    /// </summary>
    private static void Rig(Shipyard y, BoatKind kind, float mastZ, float boomY, float top, Vector3 stem, int mastStep, int clothStep, int cloth, int stripe)
    {
        var s = MainSail(kind);
        var jib = Jib(kind);
        var sails = y.Def.Steps[clothStep];
        int masts = y.Def.Steps[mastStep].Count, cloths = (sails.Count + sails.Bundle - 1) / sails.Bundle;
        bool fine = kind == BoatKind.SailBoat; // sechs Maststücke: Ringe und Saling kommen einzeln
        var boom = new Vector3(0, boomY, mastZ + 1.4f);
        void Mast(int piece) { y.On(BoatMover.Hull); y.At(mastStep, System.Math.Min(piece, masts - 1)); y.Free(); }
        Mast(0);
        float step = boomY + 14;
        y.Round(1, 1.8f, step, 0, mastZ, 1.5f, BoatTiles.Ash);
        if (fine) Mast(1);
        foreach (float h in (float[])[boomY - 3.2f, boomY + 2.2f]) y.Round(1, h, h + 0.9f, 0, mastZ, 1.75f, BoatTiles.Riveted);
        Mast(fine ? 2 : 1);
        y.Round(1, step, top, 0, mastZ, 1.15f, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Round(1, step - 1.4f, step + 1.4f, 0, mastZ, 1.7f, BoatTiles.Cord);
        if (fine) Mast(3);
        float yard = fine ? 5.6f : 3.4f; // Saling; am Segelboot stehen darauf die Füße dessen, der im Ausguck sitzt
        y.Box(-yard, top - 13, mastZ - 0.55f, yard, top - 12, mastZ + 0.55f, BoatTiles.Frame, grain: 0);
        y.Round(1, top, top + 1.1f, 0, mastZ, 1.5f, BoatTiles.Frame);
        Mast(fine ? 4 : 2);
        y.On(BoatMover.Boom, boom);
        y.Round(2, 0, s.Foot + 1.2f, 0, -0.6f, 0.85f, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Box(-1.35f, -1.7f, -1.7f, 1.35f, 0.5f, 1.4f, BoatTiles.Riveted);
        float sheet = SheetEnds(kind).Boom.Z;
        y.Box(-1.05f, -1.9f, sheet - 0.8f, 1.05f, -1.2f, sheet + 0.8f, BoatTiles.Frame); // Block der Schot
        Mast(fine ? 5 : 3);
        y.On(BoatMover.Furled, boom); // die Gaffel liegt gerefft auf dem Tuch
        y.Spar(new Vector3(0, 3.5f, -0.8f), new Vector3(0, 3.7f, s.Head + 1.6f), 2.04f, 1.6f, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Box(-1.9f, 2.6f, -3.4f, 1.9f, 4.4f, -1, BoatTiles.Frame, grain: 2);

        // Segel: jede Bahn Tuch eine Rolle mehr am Baum; gesetzt wird es erst, wenn alle dran sind
        for (int i = 0; i < cloths; i++)
        {
            y.On(BoatMover.Furled, boom);
            y.At(clothStep, i);
            y.Free();
            float z0 = 1 + (s.Foot - 2) * i / cloths, z1 = 1 + (s.Foot - 2) * (i + 1) / cloths;
            float r = 1.75f - 0.12f * (i % 2) - 0.35f * i / cloths;
            y.Round(2, z0, z1, 0, 1.6f, r, cloth);
            y.Round(2, (z0 + z1) / 2 - 0.35f, (z0 + z1) / 2 + 0.35f, 0, 0.9f, 2.25f, BoatTiles.Cord); // Zeising
        }
        y.On(BoatMover.Sail, boom);
        SailCloths(y, s, cloth, stripe);
        y.On(BoatMover.Jib, stem);
        for (int row = 0; row * 4 + 4 < jib.High; row++)
            for (float z = 0.4f; z < jib.Foot; z += 2)
            {
                float y0 = 4 + row * 4, y1 = System.Math.Min(y0 + 4, jib.High), mid = (y0 + y1) / 2;
                float a = System.Math.Max(z, mid * jib.Rake + 0.5f), b = System.Math.Min(z + 2, JibLeech(jib, mid));
                if (b - a > 0.4f) y.Add(new(-SailCloth / 2, y0, a, SailCloth / 2, y1, b, BoatTiles.Of(cloth)));
            }
        y.On(BoatMover.JibFurled, stem); // auf Deck geborgen und beigebunden
        y.Spar(new Vector3(0, 1.1f, 3), new Vector3(0, 1.4f, 17), 2.4f, 1.9f, cloth);
        foreach (float z in (float[])[6, 11, 15.4f]) y.Box(-1.4f, 0.1f, z - 0.35f, 1.4f, 2.5f, z + 0.35f, BoatTiles.Cord, grain: 0);

        // Wimpel: zeigt, woher der Wind kommt
        y.On(BoatMover.Pennant, new Vector3(0, top - 1.6f, mastZ));
        for (int i = 0; i < 6; i++) y.Add(new(-0.3f, -1.7f + i * 0.28f, 1.2f + i * (PennantLength - 1.2f) / 6, 0.3f, 1.7f - i * 0.28f, 1.2f + (i + 1) * (PennantLength - 1.2f) / 6, BoatTiles.Of(i % 2 == 0 ? BoatTiles.Orange : BoatTiles.Cream), Du: 0.1f));
        y.On(BoatMover.Hull);
    }

    /// <summary>Wanten mit Webeleinen, Stage und Fallen: zwölf Seile, eins nach dem anderen.</summary>
    private static List<Action> Ropes(Shipyard y, float mastZ, float hound, Vector3 stem, Vector3 stern, float railX, float railY, float boomY)
    {
        const int cord = BoatTiles.Cord;
        const float thin = 0.6f;
        float z0 = mastZ - 1.5f, z1 = mastZ + 6;
        var jobs = new List<Action> { () => y.Spar(stem, new Vector3(0, hound + 4, mastZ - 1), thin, thin, cord) };
        foreach (int side in (int[])[1, -1])
            foreach (float z in (float[])[z0, z1])
                jobs.Add(() =>
                {
                    y.Spar(new Vector3(side * railX, railY, z), new Vector3(side * 1.2f, hound, mastZ), thin, thin, cord);
                    y.Box(side * railX - 0.7f, railY - 2.6f, z - 0.6f, side * railX + 0.7f, railY + 0.9f, z + 0.6f, BoatTiles.Riveted); // Rüsteisen
                    y.Box(side * railX - 0.55f - side * 0.4f, railY + 0.8f, z - 0.75f, side * railX + 0.55f - side * 0.4f, railY + 2.3f, z + 0.75f, BoatTiles.Frame); // Jungfer
                });
        foreach (int side in (int[])[1, -1])
            foreach (bool upper in (bool[])[false, true])
                jobs.Add(() => // Webeleinen
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float t = 0.13f + (upper ? 4 : 0) * 0.1f + i * 0.1f;
                        Vector3 a = Vector3.Lerp(new(side * railX, railY, z0), new(side * 1.2f, hound, mastZ), t), b = Vector3.Lerp(new(side * railX, railY, z1), new(side * 1.2f, hound, mastZ), t);
                        y.Spar(a, b, 0.45f, 0.45f, cord);
                    }
                });
        jobs.Add(() => { foreach (int side in (int[])[1, -1]) y.Spar(stern with { X = side * stern.X }, new Vector3(side * 0.5f, hound + 5, mastZ + 1), thin, thin, cord); }); // Achterstag, geteilt: Ein einzelnes liefe dem Steuermann durchs Gesicht
        jobs.Add(() => { y.Spar(1.5f, boomY - 14, mastZ + 1.4f, 0.7f, hound - 2, mastZ + 1.4f, 0.5f, cord); y.Box(0.2f, boomY - 15.6f, mastZ + 1.2f, 2.6f, boomY - 12.6f, mastZ + 2.4f, cord, grain: 1); }); // Fall, belegt
        jobs.Add(() => { y.Spar(-1.5f, boomY - 14, mastZ + 1.4f, -0.7f, hound - 4, mastZ + 1.4f, 0.5f, cord); y.Box(-2.6f, boomY - 16, mastZ + 1.2f, -0.2f, boomY - 13, mastZ + 2.4f, cord, grain: 1); });
        return jobs;
    }

    /// <summary>Ruderblatt am Heck und die Pinne, die zum Steuermann hin abgeknickt ist; der Griff liegt an <see cref="BoatMotion.TillerGrip"/>.</summary>
    private static void TillerAndRudder(Shipyard y, float low, float height, float chord, int tile, int bottom, float waterline)
    {
        var seat = y.Def.Seats[0];
        var grip = (BoatMotion.TillerGrip - BoatMotion.TillerPivot) * 16;
        var pivot = new Vector3((float)seat.X + BoatMotion.TillerPivot.X, (float)seat.Y + BoatMotion.TillerPivot.Y, (float)seat.Z + BoatMotion.TillerPivot.Z) * 16;
        y.On(BoatMover.Rudder, pivot);
        float d = -pivot.Y;
        y.Box(-0.65f, d + low, -0.6f, 0.65f, d + height, 0.9f, BoatTiles.Frame, grain: 1);                    // Schaft
        y.Box(-0.5f, d + low + 0.2f, 0.7f, 0.5f, d + waterline, chord, bottom, grain: 1);                      // Blatt unter Wasser
        y.Box(-0.5f, d + waterline, 0.7f, 0.5f, d + height - 1.5f, chord - 0.8f, tile, grain: 1);              // und darüber
        foreach (float h in (float[])[low + 2, height - 3.4f]) y.Box(-0.8f, d + h, -0.9f, 0.8f, d + h + 0.9f, chord - 1.2f, BoatTiles.Riveted, grain: 2);
        y.Free();
        y.Box(-0.9f, -0.9f, -1.1f, 0.9f, 0.9f, 1.3f, BoatTiles.Riveted);
        var bend = new Vector3(grip.X * 0.42f, 0.4f, grip.Z * 0.45f);
        y.Box(-0.7f, d + height - 0.2f, -0.6f, 0.7f, 0.2f, 0.8f, BoatTiles.Frame, grain: 1);
        y.Spar(default, bend, 1.3f, 1.2f, BoatTiles.Ash);
        y.Spar(bend, grip * 1.02f, 1.1f, 1.05f, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Spar(Vector3.Lerp(bend, grip, 0.68f), grip * 1.06f, 1.6f, 1.55f, BoatTiles.Leather);
        y.On(BoatMover.Hull);
        y.Free(false);
    }

    // ---------------- Segelboot ----------------

    private static readonly (float Z, float W)[] SailLow = [(-35, 1), (-30, 2.8f), (-22, 5.8f), (-13, 8.4f), (-2, 9.6f), (14, 9.2f), (25, 7.4f), (32, 5), (36.4f, 3)],
        SailHigh = [(-43.4f, 1.1f), (-37, 5.6f), (-28, 10.4f), (-16, 13.8f), (-2, 14.9f), (14, 14.6f), (26, 12.6f), (34, 10.2f), (38.8f, 8.4f)];

    /// <summary>Schlank mit spitzem Bug, weiß über rotem Boden, Mahagoni am Dollbord; Gaffelsegel mit Streifen und Fock.</summary>
    private static void BuildSailBoat(Shipyard y)
    {
        var hull = new WoodHull(SailLow, SailHigh,
            [(0.9f, 3.1f, 0, BoatTiles.Bottom), (2.7f, 5, 0.42f, BoatTiles.Bottom), (4.6f, 6.9f, 0.68f, BoatTiles.Bottom), (6.5f, 8.8f, 0.84f, BoatTiles.Cream),
                (8.4f, 10.7f, 0.94f, BoatTiles.Cream), (10.3f, 12.5f, 1, BoatTiles.Cream)], 1.3f);
        float floor = (float)y.Def.Seats[1].Y * 16, bench = floor + BoatMotion.Bench * 16;
        const float mastZ = -14, boomY = 38, top = 99, hound = 80;

        y.Box(-0.95f, 0, -32, 0.95f, 1.7f, 35.5f, BoatTiles.Frame, grain: 2);
        y.Spar(new Vector3(0, 1, -31.5f), new Vector3(0, 13.6f, -42.4f), 1.9f, 2.6f, BoatTiles.Frame, BoatTiles.LogEnd);
        y.Spar(new Vector3(0, 0.9f, 34.6f), new Vector3(0, 11.6f, 37.4f), 1.7f, 1.8f, BoatTiles.Frame, BoatTiles.LogEnd);
        // neun Stämme: sechs Spanten, darauf drei Längsbalken, die den Boden tragen
        Spread(y, 0, [.. Ribs(y, hull, [-28, -19, -8, 3, 14, 25.5f]),
            .. ((float[])[-5.6f, 1.9f, 5.6f]).Select(x => (Action)(() => y.Box(x - 0.8f, 3.45f, -22, x + 0.8f, floor - 0.95f, 21, BoatTiles.Frame, grain: 2)))]);

        var jobs = Planking(y, hull, 3, BoatTiles.Bottom);
        jobs.Add(() => Transom(y, hull, 12.4f));
        jobs.Add(() =>
        {
            var inside = LineAt(SailLow, SailHigh, 0.6f, 2.4f);
            y.Boards(Cut(inside, -34, 34), floor - 0.9f, floor, 2.6f, BoatTiles.Teak, BoatTiles.LogEnd, gap: 0.2f);
        });
        jobs.Add(() => // Dollbord und Bugverschanzung
        {
            foreach (int side in (int[])[1, -1])
            {
                y.Strake(LineAt(SailLow, SailHigh, 1, 0.5f), side, 12.7f, 14.4f, 1.1f, BoatTiles.Cream);
                y.Strake(LineAt(SailLow, SailHigh, 1, -0.2f), side, 12.3f, 13.3f, 2, BoatTiles.Lagging);
            }
            y.Box(-8.2f, 12.3f, 36.6f, 8.2f, 13.3f, 39, BoatTiles.Lagging, grain: 0);
        });
        jobs.Add(() => // Vordeck
        {
            var deck = LineAt(SailLow, SailHigh, 0.96f, 1.1f);
            y.Boards(Cut(deck, -999, -32.5f), 11.2f, 12.1f, 2.1f, BoatTiles.Teak, gap: 0);
            foreach (var (z, h) in ((float, float)[])[(-33.2f, 12.2f)]) y.Box(-WidthAt(deck, z), h - 1.6f, z, WidthAt(deck, z), h, z + 1.2f, BoatTiles.Lagging, grain: 0);
        });
        jobs.Add(() =>
        {
            void Thwart(float z0, float z1)
            {
                float w = System.Math.Min(hull.Inner(3, z0), hull.Inner(3, z1)) + 0.2f, mid = (z0 + z1) / 2;
                y.Box(-w, bench - 1, z0, w, bench, mid - 0.1f, BoatTiles.Floor, grain: 0);
                y.Box(-w, bench - 1, mid + 0.1f, w, bench, z1, BoatTiles.Floor, grain: 0);
                y.Pair(w - 2.6f, bench - 2.1f, mid - 0.7f, w - 0.4f, bench - 0.9f, mid + 0.7f, BoatTiles.Frame, grain: 0);
            }
            Thwart(-27.8f, -23.4f);
            float inner = hull.Inner(3, 0);
            foreach (float x in (float[])[4.4f, 7.2f, 10]) y.Pair(x, bench - 1, -3, System.Math.Min(x + 2.65f, inner), bench, 17.4f, BoatTiles.Floor, grain: 2); // Seitenbänke
            foreach (float z in (float[])[-1.4f, 14.6f]) y.Pair(5, floor - 0.2f, z, 6.2f, bench - 0.9f, z + 1.2f, BoatTiles.Frame, grain: 1);
            // Achterdeck, eine Stufe höher: Von dort sieht der Steuermann über alle hinweg
            float after = (float)y.Def.Seats[0].Y * 16, helm = after + BoatMotion.Bench * 16;
            y.Boards(Cut(LineAt(SailLow, SailHigh, 0.9f, 2), 19.4f, 36.6f), after - 0.9f, after, 2.6f, BoatTiles.Teak, BoatTiles.LogEnd, gap: 0.2f);
            y.Box(-hull.Inner(3, 19.4f), floor - 0.2f, 18.6f, hull.Inner(3, 19.4f), after - 0.7f, 19.6f, BoatTiles.Cream, grain: 0);
            y.Box(-hull.Inner(4, 19.4f), after - 1.4f, 18.3f, hull.Inner(4, 19.4f), after + 0.15f, 19.9f, BoatTiles.Lagging, grain: 0);
            y.Box(-6.4f, after - 0.1f, 25.9f, 6.4f, helm - 0.8f, 30.1f, BoatTiles.Cream, grain: 0); // Kasten, auf dem er sitzt
            y.Box(-6.9f, helm - 0.9f, 25.4f, 6.9f, helm, 30.6f, BoatTiles.Lagging, grain: 0);
            y.Box(-hull.Inner(3, mastZ), bench - 0.2f, mastZ - 2.8f, hull.Inner(3, mastZ), bench + 1.2f, mastZ + 2.8f, BoatTiles.Frame, grain: 0); // Mastbank
            // Laderaum: Truhe vor der Mastbank
            y.Box(-5, floor, -9.6f, 5, floor + 4.6f, -4, BoatTiles.Crate, grain: 0);
            y.Box(-5.3f, floor + 4.5f, -9.9f, 5.3f, floor + 5.5f, -3.7f, BoatTiles.Lagging, grain: 0);
            foreach (float x in (float[])[-3.6f, 2.8f]) y.Box(x, floor - 0.02f, -10.05f, x + 0.9f, floor + 5.65f, -3.55f, BoatTiles.Brass, grain: 1);
        });
        Spread(y, 1, jobs);
        Spread(y, 2, Caulking(y, hull));

        Rig(y, BoatKind.SailBoat, mastZ, boomY, top, new Vector3(0, 13.4f, -41.6f), 3, 5, BoatTiles.Canvas, BoatTiles.Tanned);
        Spread(y, 4, [.. Ropes(y, mastZ, hound, new(0, 14, -42), new(10, 13.2f, 33.6f), 14.4f, 13.4f, boomY).Select(rope => (Action)(() => { y.Free(); rope(); }))]);

        // Ruder und Pinne kommen mit dem Mast, damit das fertige Tauwerk Halt hat
        y.At(3, y.Def.Steps[3].Count - 1);
        TillerAndRudder(y, 1, 13.8f, 3.1f, BoatTiles.Lagging, BoatTiles.Bottom, 6.6f);
        y.At(4, (y.Def.Steps[4].Count - 1) / y.Def.Steps[4].Bundle);
        y.Free();
        SheetRope(y);
        Coil(y, 5, 10.4f, 33.6f, 1.6f, 2, 0.6f);
        y.Box(-7.4f, 13.3f, 36.9f, 7.4f, 13.9f, 37.8f, BoatTiles.Brass, grain: 0); // Leitwagen: Darauf läuft die Schot von Seite zu Seite
        y.Rim = LineAt(SailLow, SailHigh, 0.94f, 1);
        y.Lid = 11;
        y.TightStep = 2;
    }

    /// <summary>Die Großschot: ein Stück Seil von einem Block Länge längs +Z; das Spiel spannt es zwischen Baum und Deck.</summary>
    private static void SheetRope(Shipyard y)
    {
        y.On(BoatMover.Sheet);
        foreach (float x in (float[])[-0.5f, 0.5f]) y.Add(new(x - 0.28f, -0.28f, 0, x + 0.28f, 0.28f, 16, BoatTiles.Of(BoatTiles.Cord), Grain: 2));
        y.On(BoatMover.Hull);
    }

    /// <summary>
    /// Die Großschot: Stelle am Baum (von seinem Gelenk aus) und am Leitwagen, in Pixeln. Dort läuft sie mit dem Baum bis X zur Seite, damit sie nicht
    /// durch den Steuermann geht; auf dem Kutter fährt sie auf dem Dach des Deckshauses.
    /// </summary>
    public static (Vector3 Boom, Vector3 Deck) SheetEnds(BoatKind kind) =>
        kind == BoatKind.Trawler ? (new(0, -1.9f, 28.6f), new(5.6f, 21.4f, 22.6f)) : (new(0, -1.9f, MainSail(kind).Foot + 0.4f), new(6.4f, 13.9f, 37.4f));

    /// <summary>
    /// Gerefft wird der Baum so weit nach Backbord festgemacht (Bogenmaß), am Achterstag vorbei: Mittschiffs hinge die Schot dem Steuermann des Kutters
    /// vor den Augen und liefe dem des Segelboots durch den Kopf.
    /// </summary>
    public const float BoomStowed = -0.42f;

    /// <summary>Die Großschot bei diesem Ausschlag des Baums, vom Leitwagen zum Baum, in Pixeln im Rahmen des Boots.</summary>
    public static (Vector3 Deck, Vector3 Boom) SheetLine(BoatKind kind, float boom)
    {
        var (onBoom, onDeck) = SheetEnds(kind);
        return (onDeck with { X = onDeck.X * System.Math.Clamp(boom * 3.4f, -1, 1) },
            Boat(kind).Pivot(BoatMover.Boom) + Vector3.Transform(onBoom, Quaternion.CreateFromAxisAngle(Vector3.UnitY, boom)));
    }

    // ---------------- Fischkutter ----------------

    private static readonly (float Z, float W)[] TrawlLow = [(-42, 1.2f), (-36, 3.8f), (-28, 7.8f), (-17, 11.2f), (-3, 12.6f), (16, 12.2f), (29, 10), (38, 7), (44, 4.6f)],
        TrawlHigh = [(-51, 1.3f), (-45, 7.6f), (-36, 13.4f), (-22, 17.4f), (-4, 18.7f), (16, 18.5f), (31, 16.8f), (42, 13.4f), (46.6f, 11.6f)];

    /// <summary>Hochbordig und breit, blau über Rot mit weißem Streifen; Deckshaus, Winde vor dem Mast, Netzgalgen am Heck, lohbraune Segel.</summary>
    private static void BuildTrawler(Shipyard y)
    {
        var hull = new WoodHull(TrawlLow, TrawlHigh,
            [(1, 3.5f, 0, BoatTiles.Bottom), (3.1f, 5.7f, 0.4f, BoatTiles.Bottom), (5.3f, 8.1f, 0.66f, BoatTiles.Bottom), (7.7f, 10.3f, 0.82f, BoatTiles.Blue),
                (9.9f, 12.6f, 0.92f, BoatTiles.Blue), (12.2f, 14.6f, 1, BoatTiles.Blue)], 1.5f);
        float floor = (float)y.Def.Seats[1].Y * 16, bench = floor + BoatMotion.Bench * 16;
        const float mastZ = -8, boomY = 42, top = 101, hound = 82;

        y.Box(-1.2f, 0, -39, 1.2f, 2, 43, BoatTiles.Frame, grain: 2);
        y.Spar(new Vector3(0, 1.2f, -38.6f), new Vector3(0, 16, -49.9f), 2.4f, 3.2f, BoatTiles.Frame, BoatTiles.LogEnd);
        y.Spar(new Vector3(0, 1, 42.4f), new Vector3(0, 13.6f, 45.2f), 2, 2.2f, BoatTiles.Frame, BoatTiles.LogEnd);
        Spread(y, 0, Ribs(y, hull, [-35, -26, -16.5f, -4, 6, 16, 26, 36], 1.7f));

        var jobs = Planking(y, hull, 3.2f, BoatTiles.Bottom);
        jobs.Add(() => Transom(y, hull, 14.5f));
        var inside = LineAt(TrawlLow, TrawlHigh, 0.62f, 2.8f);
        jobs.Add(() => y.Boards(Cut(inside, -44, -4), floor - 1, floor, 3, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f));
        jobs.Add(() => y.Boards(Cut(inside, -4, 43), floor - 1, floor, 3, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f));
        jobs.Add(() =>
        {
            foreach (int side in (int[])[1, -1])
            {
                y.Strake(LineAt(TrawlLow, TrawlHigh, 1, -0.4f), side, 11.6f, 12.5f, 1.2f, BoatTiles.Cream);   // weißer Streifen
                y.Strake(LineAt(TrawlLow, TrawlHigh, 1, -0.3f), side, 14.3f, 15.5f, 2.4f, BoatTiles.Frame);     // Schandeckel
            }
            y.Box(-11.4f, 14.3f, 44.2f, 11.4f, 15.5f, 46.9f, BoatTiles.Frame, grain: 0);
        });
        jobs.Add(() => // höhere Verschanzung am Bug
        {
            foreach (int side in (int[])[1, -1])
            {
                y.Strake(Cut(LineAt(TrawlLow, TrawlHigh, 1, 0.3f), -999, -17), side, 15.3f, 17, 1.2f, BoatTiles.Blue, true);
                y.Strake(Cut(LineAt(TrawlLow, TrawlHigh, 1, -0.1f), -999, -16.4f), side, 16.7f, 17.6f, 2, BoatTiles.Frame, end: BoatTiles.LogEnd);
            }
            var deck = Cut(LineAt(TrawlLow, TrawlHigh, 0.95f, 1.3f), -999, -40);
            y.Boards(deck, 12.6f, 13.6f, 2.4f, BoatTiles.Deck);
        });
        jobs.Add(() =>
        {
            void Thwart(float x0, float x1, float z0, float z1)
            {
                float mid = (z0 + z1) / 2;
                y.Box(x0, bench - 1.1f, z0, x1, bench, mid - 0.1f, BoatTiles.Floor, grain: 0);
                y.Box(x0, bench - 1.1f, mid + 0.1f, x1, bench, z1, BoatTiles.Floor, grain: 0);
                y.Box(x0 + 1, floor - 0.2f, mid - 0.7f, x0 + 2.2f, bench - 1, mid + 0.7f, BoatTiles.Frame, grain: 1);
                y.Box(x1 - 2.2f, floor - 0.2f, mid - 0.7f, x1 - 1, bench - 1, mid + 0.7f, BoatTiles.Frame, grain: 1);
            }
            float side = hull.Inner(3, 2);
            Thwart(-side, -7.4f, -0.7f, 4.2f);
            Thwart(7.4f, side, -0.7f, 4.2f);
            Thwart(-hull.Inner(3, -36), hull.Inner(3, -36), -35.8f, -31.4f);
        });
        jobs.Add(() => // Achterdeck: höher als das Dach des Deckshauses davor
        {
            float after = (float)y.Def.Seats[0].Y * 16, helm = after + BoatMotion.Bench * 16;
            y.Boards(Cut(LineAt(TrawlLow, TrawlHigh, 0.92f, 2), 26, 45), after - 1, after, 3, BoatTiles.Deck, BoatTiles.LogEnd, gap: 0.2f);
            y.Box(-hull.Inner(3, 26), floor - 0.2f, 25.4f, hull.Inner(3, 26), after - 0.8f, 26.4f, BoatTiles.Blue, grain: 0);
            y.Box(-hull.Inner(4, 26), after - 1.5f, 25, hull.Inner(4, 26), after + 0.2f, 26.7f, BoatTiles.Frame, grain: 0);
            y.Box(-6.4f, after - 0.1f, 33, 6.4f, helm - 0.9f, 37.2f, BoatTiles.Cabin, grain: 0);
            y.Box(-6.9f, helm - 1, 32.5f, 6.9f, helm, 37.7f, BoatTiles.Frame, grain: 0);
            foreach (float h in (float[])[floor + 1.6f, floor + 4.2f]) y.Box(8.8f, h, 23.6f, 13.4f, h + 0.9f, 25.6f, BoatTiles.Floor, grain: 0); // Trittstufen
        });
        jobs.Add(() => { y.Free(); Deckhouse(y, floor); });
        jobs.Add(() => // Ladeluke mit Fischkisten
        {
            y.Box(-6, floor - 0.1f, -5, 6, floor + 1.9f, 3, BoatTiles.Frame, grain: 0);
            for (int i = 0; i < 4; i++) y.Box(-5.4f + i * 2.75f, floor + 1.7f, -5.3f, -5.4f + i * 2.75f + 2.55f, floor + 2.5f, 3.3f, BoatTiles.Floor, grain: 2);
            foreach (float z in (float[])[-3.8f, 1.4f]) y.Box(-6.2f, floor + 2.3f, z, 6.2f, floor + 2.8f, z + 0.7f, BoatTiles.Riveted);
            CrateAt(y, -12.2f, floor, -11.8f, 2.6f, 3.4f, 4);
            CrateAt(y, -11.8f, floor + 3.4f, -11.6f, 2.6f, 3.4f, -7);
            BarrelAt(y, 12.4f, floor, -11.4f, 2.7f, 7.4f);
        });
        Spread(y, 1, jobs);
        Spread(y, 2, Caulking(y, hull));

        var stem = new Vector3(0, 17.2f, -48.6f);
        Rig(y, BoatKind.Trawler, mastZ, boomY, top, stem, 3, 4, BoatTiles.Tanned, -1);
        y.At(3, 4);
        TillerAndRudder(y, 1.2f, 16.6f, 3.8f, BoatTiles.Blue, BoatTiles.Bottom, 8);
        y.At(3, 5);
        y.Free();
        foreach (var rope in Ropes(y, mastZ, hound, stem + new Vector3(0, 0.6f, -0.6f), new(12.4f, 15.4f, 39.6f), 18, 15.6f, boomY)) rope();
        SheetRope(y);

        // Winde: Trommel mit aufgewickeltem Seil zwischen zwei Böcken, Zahnrad und Kurbel
        y.At(5, 0);
        const float winchZ = -20;
        float axle = floor + 5.4f;
        y.Pair(5.4f, floor - 0.1f, winchZ - 3.2f, 6.8f, floor + 1.2f, winchZ + 3.2f, BoatTiles.Frame, grain: 2);
        foreach (int s in (int[])[1, -1])
            foreach (int d in (int[])[1, -1]) y.Spar(new Vector3(s * 6.1f, floor + 0.6f, winchZ + d * 2.8f), new Vector3(s * 6.1f, axle + 0.6f, winchZ), 1.2f, 1.2f, BoatTiles.Frame);
        y.Pair(5.3f, axle - 1, winchZ - 1, 6.9f, axle + 1, winchZ + 1, BoatTiles.Riveted);
        y.On(BoatMover.Winch, new Vector3(0, axle, winchZ));
        y.Round(0, -7.4f, 9.2f, 0, 0, 0.6f, BoatTiles.Riveted);
        y.Round(0, -4.6f, 4.6f, 0, 0, 2.2f, BoatTiles.Cord);
        foreach (float x in (float[])[-5.1f, 4.4f]) y.Round(0, x, x + 0.7f, 0, 0, 3.3f, BoatTiles.Frame, BoatTiles.Frame);
        y.At(5, 1);
        for (int i = 0; i < 4; i++) y.Add(new(7 + i * 0.1f, -3, -0.7f, 8 - i * 0.1f, 3, 0.7f, BoatTiles.Of(BoatTiles.Riveted), RotX: i * 45));
        y.Round(0, 6.55f, 8.45f, 0, 0, 1.9f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Box(-8, -0.5f, -0.5f, -7.2f, 3.8f, 0.5f, BoatTiles.Riveted, grain: 1); // Kurbel
        y.Box(-10.2f, 3, -0.5f, -7.4f, 4, 0.5f, BoatTiles.Ash, grain: 0);
        y.On(BoatMover.Hull);
        // Netzgalgen am Heck
        y.Free();
        foreach (int s in (int[])[1, -1])
        {
            y.Box(s * 11.4f - 0.9f, floor, 41.2f, s * 11.4f + 0.9f, 40, 43, BoatTiles.Riveted, grain: 1);
            y.Spar(new Vector3(s * 11.4f, 31, 42.1f), new Vector3(s * 5.4f, 38.6f, 42.1f), 1.2f, 1.2f, BoatTiles.Riveted);
            y.Spar(new Vector3(s * 11.4f, 28, 42), new Vector3(s * 11.4f, 14.8f, 34), 1.1f, 1.1f, BoatTiles.Riveted);
            y.Box(s * 8.4f - 0.7f, 35.2f, 41.4f, s * 8.4f + 0.7f, 38.2f, 42.8f, BoatTiles.Frame, grain: 1); // Blöcke
        }
        y.Box(-13, 38, 41.1f, 13, 40.2f, 43.1f, BoatTiles.Orange, grain: 0);
        // Ausleger über das Heck: Von seinem Block hängt das Ende des Netzes, wenn es eingeholt ist
        y.Box(-0.8f, 38.3f, 43, 0.8f, 39.9f, NetHang.Z + 1.2f, BoatTiles.Riveted, grain: 2);
        y.Box(-0.9f, 33.6f, 41.6f, 0.9f, 38.1f, 42.8f, BoatTiles.Riveted, grain: 1);
        y.Spar(new Vector3(0, 34.3f, 42.3f), new Vector3(0, 38.8f, 50), 0.9f, 0.9f, BoatTiles.Riveted);
        y.Box(-1.1f, NetHang.Y + NetHoist - 0.6f, NetHang.Z - 0.9f, 1.1f, 38.5f, NetHang.Z + 0.9f, BoatTiles.Frame, grain: 1);

        y.At(6, 0);
        y.Free();
        TrawlNets(y, new Vector3(0, 36.4f, 43.4f));
        y.On(BoatMover.Hull);
        foreach (int s in (int[])[1, -1]) y.Spar(s * 3, axle + 1.8f, winchZ, s * 8.4f, 36.6f, 42, 0.5f, BoatTiles.Cord); // Leinen von der Winde

        y.Rim = LineAt(TrawlLow, TrawlHigh, 0.95f, 1.2f);
        y.Lid = 13;
        y.TightStep = 2;
    }

    /// <summary>Niedriges Deckshaus, über das der Steuermann hinwegsieht: Bullaugen, Tür nach vorn, am Rand Ofenrohr und Rettungsring.</summary>
    private static void Deckhouse(Shipyard y, float floor)
    {
        const float x = 7.6f, z0 = 11, z1 = 24, high = 19;
        y.Box(-x, floor - 0.1f, z0, x, high, z1, BoatTiles.Cabin, grain: 1);
        y.Pair(x - 0.7f, floor, z0 - 0.25f, x + 0.25f, high, z0 + 0.9f, BoatTiles.Frame, grain: 1);
        y.Pair(x - 0.7f, floor, z1 - 0.9f, x + 0.25f, high, z1 + 0.25f, BoatTiles.Frame, grain: 1);
        y.Box(-x - 0.3f, floor - 0.1f, z0 - 0.3f, x + 0.3f, floor + 1.3f, z1 + 0.3f, BoatTiles.Blue, grain: 0);
        y.Box(-x - 1.1f, high - 0.1f, z0 - 1.2f, x + 1.1f, high + 1.1f, z1 + 1.2f, BoatTiles.Blue, grain: 2);
        y.Box(-x + 0.4f, high + 1, z0 + 0.3f, x - 0.4f, high + 1.7f, z1 - 0.3f, BoatTiles.Deck, grain: 2);
        // Bullaugen: Messingring, dunkles Glas
        void Port(float cx, float cy, float cz, bool sideways)
        {
            void Disc(float r, float t, int tile)
            {
                foreach (var (a, b) in ((float, float)[])[(r, r * 0.5f), (r * 0.5f, r), (r * 0.8f, r * 0.8f)])
                    if (sideways) y.Box(cx - t, cy - b, cz - a, cx + t, cy + b, cz + a, tile);
                    else y.Box(cx - a, cy - b, cz - t, cx + a, cy + b, cz + t, tile);
            }
            Disc(1.9f, 0.35f, BoatTiles.Brass);
            Disc(1.25f, 0.7f, BoatTiles.LampOff);
        }
        foreach (int s in (int[])[1, -1])
            foreach (float z in (float[])[14.6f, 20.4f]) Port(s * x, 14.8f, z, true);
        y.Box(-2.9f, floor + 0.6f, z0 - 0.5f, 2.9f, 17.6f, z0 + 0.4f, BoatTiles.Lagging, grain: 1); // Tür
        y.Box(1.6f, 12.4f, z0 - 1, 2.4f, 13.2f, z0 - 0.4f, BoatTiles.Brass);
        foreach (float h in (float[])[9.4f, 15.6f]) y.Box(-3, h, z0 - 0.65f, -0.8f, h + 0.7f, z0 - 0.35f, BoatTiles.Riveted);
        y.Round(1, high + 1.4f, high + 4.6f, -6.2f, 13, 0.9f, BoatTiles.Riveted);
        y.Round(1, high + 4.4f, high + 5.1f, -6.2f, 13, 1.5f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Box(-6.6f, high + 1.6f, 22.1f, 6.6f, high + 2.4f, 23.1f, BoatTiles.Brass, grain: 0); // Leitwagen der Schot
        // Rettungsring auf dem Dach
        const float rx = 5, rz = 15.4f, rr = 2.5f;
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI / 4, b = (k + 1.06f) * MathF.PI / 4;
            y.Spar(new Vector3(rx + MathF.Cos(a) * rr, high + 2.3f, rz + MathF.Sin(a) * rr), new Vector3(rx + MathF.Cos(b) * rr, high + 2.3f, rz + MathF.Sin(b) * rr), 1.5f, 1.2f, k % 2 == 0 ? BoatTiles.Orange : BoatTiles.Cream);
        }
    }

    /// <summary>Das Schleppnetz: an Deck hängt es gerafft im Galgen; im Wasser ziehen zwei Leinen es an einer Reihe Korken hinter dem Heck her.</summary>
    private static void TrawlNets(Shipyard y, Vector3 gallows)
    {
        const int net = BoatTiles.Net, cord = BoatTiles.Cord, cork = BoatTiles.Cork;
        y.On(BoatMover.NetAboard, gallows);
        for (int i = 0; i < 7; i++) // Falten, abwechselnd vor und zurück
        {
            float x = -9.1f + i * 2.6f, deep = 19 + i * 5 % 4 * 1.3f;
            y.Add(new(x, -deep, 0.3f + i % 2 * 0.9f, x + 2.6f, -0.4f, 0.8f + i % 2 * 0.9f, BoatTiles.Of(net), Du: i * 0.13f));
            y.Add(new(x + 0.2f, -deep + 0.7f, 1.5f - i % 2 * 0.5f, x + 2.8f, -1.2f, 1.9f - i % 2 * 0.5f, BoatTiles.Of(net), Du: i * 0.31f, Dv: 0.4f));
        }
        y.Box(-9.6f, -1, -0.2f, 9.6f, -0.3f, 0.6f, cord, grain: 0);
        for (int i = 0; i < 6; i++) y.Box(-8.4f + i * 3, -2.3f, -0.5f, -8.4f + i * 3 + 1.7f, -0.6f, 1.2f, cork, grain: 0);
        y.Box(-8.6f, -22.4f, 0, 8.6f, -20.4f, 2.4f, net, grain: 0);

        y.On(BoatMover.NetOut, gallows);
        float water = (float)y.Def.Draft * 16 - gallows.Y;
        const float mouth = NetMouth, tail = NetTail, wide = 15;
        foreach (int s in (int[])[1, -1])
        {
            y.Spar(new Vector3(s * 8.4f, 0, 0), new Vector3(s * wide, water - 0.5f, mouth), 0.55f, 0.55f, cord);
            y.Box(s * wide - 0.8f, water - 17, mouth - 2.6f, s * wide + 0.8f, water - 1, mouth + 2.6f, BoatTiles.Frame, grain: 1); // Scherbrett
            foreach (float h in (float[])[-14.4f, -5.2f]) y.Box(s * wide - 1, water + h, mouth - 2.8f, s * wide + 1, water + h + 1.2f, mouth + 2.8f, BoatTiles.Riveted);
        }
        const int parts = 5;
        (float Z, float W, float Top, float Low) At(int i) // der Trichter: nach hinten schmaler und flacher, bis an den Knoten
        {
            float t = (float)i / parts, fall = MathF.Pow(t, 0.8f);
            return (mouth + (tail - mouth) * t, wide + (1.7f - wide) * fall, -1.4f + (NetKnot + 1.7f + 1.4f) * fall, -19 + (NetKnot - 1.7f + 19) * fall);
        }
        for (int i = 0; i < parts; i++)
        {
            var (a, b) = (At(i), At(i + 1));
            float w = (a.W + b.W) / 2, high = ((a.Top - a.Low) + (b.Top - b.Low)) / 2;
            y.Spar(new Vector3(0, water + a.Top, a.Z), new Vector3(0, water + b.Top, b.Z), w * 2, 0.4f, net);
            y.Spar(new Vector3(0, water + a.Low, a.Z), new Vector3(0, water + b.Low, b.Z), w * 2, 0.4f, net);
            foreach (int s in (int[])[1, -1])
                y.Spar(new Vector3(s * a.W, water + (a.Top + a.Low) / 2, a.Z), new Vector3(s * b.W, water + (b.Top + b.Low) / 2, b.Z), 0.4f, high, net);
            if (i > 0) y.Box(-a.W, water + a.Top - 0.2f, a.Z - 0.3f, a.W, water + a.Top + 0.5f, a.Z + 0.3f, cord, grain: 0); // Stroppen quer darüber
        }
        y.Box(-wide, water - 19.4f, mouth - 0.4f, wide, water - 18.6f, mouth + 0.4f, BoatTiles.Riveted, grain: 0); // Kette am unteren Rand
        y.Box(-wide, water - 0.6f, mouth - 0.3f, wide, water, mouth + 0.3f, cord, grain: 0);
        for (int i = 0; i < 8; i++) y.Box(-wide + 0.8f + i * 3.75f, water - 0.7f, mouth - 1, -wide + 0.8f + i * 3.75f + 2.2f, water + 1.2f, mouth + 1, cork, grain: 0);
        CodEnd(y);
        y.On(BoatMover.Hull);
    }

    /// <summary>
    /// Wo der Trichter im Wasser anfängt und aufhört, vom Galgen aus (Pixel). Dort hinten, so tief unter der Fläche, beginnt der Sack; so weit schiebt
    /// sich sein Hals über das Ende des Trichters.
    /// </summary>
    public const float NetMouth = 38, NetTail = 82, NetKnot = -8.4f, NetLap = 2.5f;

    /// <summary>Hier hängt der Sack, wenn er eingeholt ist (sein Hals), hinter dem Ruder, und so hoch darüber läuft die Leine aus dem Block am Ausleger.</summary>
    private static readonly Vector3 NetHang = new(0, 36, 55.5f);
    public const float NetHoist = 1.4f;

    /// <summary>Umriss des vollen Sacks, vom Hals nach unten (Pixel): eine Birne, oben so schmal wie das Ende des Trichters, unten schwer und rund.</summary>
    public static readonly (float Y, float R)[] CodEndShape =
        [(0, 1.7f), (-3, 2.1f), (-6, 3.1f), (-9, 4.5f), (-12, 5.9f), (-14.8f, 6.9f), (-17.2f, 7.2f), (-19.2f, 6.5f), (-20.7f, 4.9f), (-21.6f, 2.8f), (-22, 0.6f)];

    /// <summary>Der Haufen liegt ab dieser Stelle des Umrisses; jede Lage besteht aus so vielen Quadern, von oben nach unten.</summary>
    public const int HeapFrom = 2, HeapBoxes = 3;

    /// <summary>Was im Sack liegt (die Fische, die man einzeln sieht, legt das Spiel an die Maschen), und die Leine, an der er hängt.</summary>
    private static void CodEnd(Shipyard y)
    {
        int heap = Harbor.TileOf(TextureAtlas.NetHeap);
        var form = CodEndShape;
        y.On(BoatMover.NetHeap, NetHang);
        for (int i = HeapFrom; i + 1 < form.Length; i++)
        {
            var (a, b) = (form[i], form[i + 1]);
            float w = MathF.Min(a.R, b.R) * 0.4f + MathF.Max(a.R, b.R) * 0.2f;
            for (int k = 0; k < HeapBoxes; k++) y.Add(new(-w, b.Y + k * 0.06f, -w, w, a.Y - k * 0.06f, w, heap, RotY: k * 90f / HeapBoxes, Du: i * 0.37f + k * 0.21f, Dv: i * 0.19f));
        }
        y.On(BoatMover.NetLine, NetHang);
        y.Box(-0.28f, -0.28f, 0, 0.28f, 0.28f, 16, BoatTiles.Cord, grain: 2);
    }

    /// <summary>
    /// Der Sack am Ende des Netzes, voll und hängend, der Hals im Ursprung: eine Haut aus demselben Garn wie der Trichter, ohne Nähte. Ringsum sind es
    /// überall gleich viele Maschen, und ihre Fäden sind gleich lang: Am Hals ziehen sie sich lang und schmal zusammen, am Bauch gehen sie auf.
    /// </summary>
    public static MeshData CodEndMesh()
    {
        const int sides = 16, meshes = 9;
        const float thread = 6, diamond = 0.25f; // Diagonale einer Masche (Pixel), und so viel der Kachel nimmt sie ein
        var m = new MeshData();
        int tile = BoatTiles.Of(BoatTiles.Net);
        float v = 1 / 64f;
        for (int i = 0; i + 1 < CodEndShape.Length; i++)
        {
            var (a, b) = (CodEndShape[i], CodEndShape[i + 1]);
            float fall = a.Y - b.Y, len = MathF.Sqrt(fall * fall + (b.R - a.R) * (b.R - a.R)), wide = MathF.Tau * (a.R + b.R) / 2 / meshes;
            float next = v + len / MathF.Sqrt(MathF.Max(thread * thread - wide * wide, 4)) * diamond;
            for (int k = 0; k < sides; k++)
            {
                int start = m.VertexCount;
                foreach (var (side, ring, down) in ((int, (float Y, float R), float)[])[(k, a, v), (k + 1, a, v), (k + 1, b, next), (k, b, next)])
                {
                    float turn = side * MathF.Tau / sides, sin = MathF.Sin(turn), cos = MathF.Cos(turn);
                    var n = (sin * fall / len, (b.R - a.R) / len, cos * fall / len);
                    Vertex(m, sin * ring.R * Px, ring.Y * Px, cos * ring.R * Px, n, (float)side / sides * meshes * diamond + 1 / 64f, down, tile, Shade(n.Item1, n.Item2, n.Item3), 1, 0);
                }
                foreach (int c in (int[])[0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2]) m.Indices.Add(start + c); // von innen wie von außen zu sehen
            }
            v = next;
        }
        return m;
    }
}
