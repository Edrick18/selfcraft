using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Höhlen: welche Blöcke eines Chunks hohl sind. Ein Netz aus Gängen (zwei Rauschfelder), darin Hallen, Seen, Schächte und Kriechgänge
/// (<c>TerrainGenerator.CaveHalls.cs</c>), von oben über Eingänge erreichbar (<c>…CaveEntrances.cs</c>); was darin wächst und liegt,
/// steht in <c>…CaveDress.cs</c>.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Was an einer Stelle ausgehöhlt ist. Treffen sich mehrere Höhlen, gilt der größte Wert; so ist die Reihenfolge gleichgültig.</summary>
    private enum Hollow : byte
    {
        None,
        Ledge, // Gang, aber hier könnte ein Felsabsatz stehen bleiben: entschieden wird das, wenn alles andere ausgehöhlt ist (KeepLedges)
        Air,
        Water,
        Shell, // Felswand um einen unterirdischen See: bleibt fest, auch wo ein Gang hindurch wollte
        Rim,   // Felssaum eines Eingangs: Gestein statt Erde
    }

    /// <summary>
    /// Die Höhlen eines Chunks mit <see cref="Margin"/> Blöcken darüber und darunter: Tropfsteine brauchen Boden und Decke (höchstens
    /// <see cref="Sight"/> Blöcke weit), und ob dort ein Absatz stehen bleibt, zeigt wieder erst die Luft ringsum.
    /// </summary>
    private sealed class CaveFields(int bottom)
    {
        public const int Margin = 12, Sight = 8, Height = S + 2 * Margin;

        public readonly Hollow[] Kind = new Hollow[S * S * Height];

        /// <summary>Säulen (z · 32 + x), in denen überhaupt etwas hohl ist.</summary>
        public readonly bool[] Touched = new bool[S * S];

        /// <summary>Höhe der untersten Schicht in der Welt.</summary>
        public int Bottom { get; } = bottom;

        public required List<Hall> Halls { get; init; }
        public readonly List<CaveShaft> Shafts = [];

        /// <summary>Stellen, an denen ein Gang einen Absatz haben könnte.</summary>
        public readonly List<int> Ledges = [];

        public static int At(int lx, int k, int lz) => (k * S + lz) * S + lx;

        public void Put(int lx, int k, int lz, Hollow kind)
        {
            ref var here = ref Kind[At(lx, k, lz)];
            if (kind <= here) return;
            here = kind;
            if (kind != Hollow.Shell) Touched[lz * S + lx] = true;
        }
    }

    /// <summary>So viele Blöcke bleiben über Gängen und über allem anderen unter Tage stehen; unter Gewässern vier Blöcke Grund.</summary>
    private const int TunnelRoof = 5, CaveRoof = 4, BedRoof = 4;

    /// <summary>Rechnet die Höhlen eines Chunks, oder null, wenn er keine haben kann.</summary>
    private CaveFields? CavesIn(ChunkPos pos, in GroundPatch ground)
    {
        var o = pos.Origin;
        int x0 = o.X, y0 = o.Y - CaveFields.Margin, z0 = o.Z, x1 = x0 + S - 1, y1 = y0 + CaveFields.Height - 1, z1 = z0 + S - 1;
        var entrances = new List<EntrancePlan>();
        for (int cz = FloorDiv(z0 - EntranceReach, EntranceCell); cz <= FloorDiv(z1 + EntranceReach, EntranceCell); cz++)
        for (int cx = FloorDiv(x0 - EntranceReach, EntranceCell); cx <= FloorDiv(x1 + EntranceReach, EntranceCell); cx++)
            if (EntranceAt(cx, cz) is { } e && e.Box.Touches(x0, y0, z0, x1, y1, z1)) entrances.Add(e);
        if (o.Y >= ground.Highest - TunnelRoof && entrances.Count == 0) return null;

        var caves = new CaveFields(y0) { Halls = HallsIn(x0, y0, z0, x1, y1, z1) };
        var routes = new List<CaveRoute>();
        int l0 = Max(0, FloorDiv(y0 - HallBottom, HallLayer) - 1), l1 = FloorDiv(y1 - HallBottom, HallLayer) + 2; // Schächte reichen von oben zwei Schichten herab
        for (int cz = FloorDiv(z0 - LinkReach, HallCell); cz <= FloorDiv(z1 + LinkReach, HallCell); cz++)
        for (int cx = FloorDiv(x0 - LinkReach, HallCell); cx <= FloorDiv(x1 + LinkReach, HallCell); cx++)
        for (int l = l0; l <= l1; l++)
        {
            var links = LinksAt(cx, l, cz);
            foreach (var r in links.Routes)
                if (r.Box.Touches(x0, y0, z0, x1, y1, z1)) routes.Add(r);
            foreach (var s in links.Shafts)
                if (s.Box.Touches(x0, y0, z0, x1, y1, z1)) caves.Shafts.Add(s);
        }
        foreach (var e in entrances) routes.Add(e.Way);

        // Zuerst die Gänge, dann wieder Boden unter die Wege, die über sie hinwegführen, und erst danach alles andere
        var caps = new CaveCaps(ground, y1);
        var wobble = new double[S * S];
        Array.Fill(wobble, double.NaN);
        CarveTunnels(caves, x0, y0, z0, caps, ground.Highest - TunnelRoof);
        foreach (var r in routes) CutRoute(caves, r, x0, y0, z0, caps, ground, wobble, pave: true);
        foreach (var s in caves.Shafts) CutShaft(caves, s, x0, y0, z0, caps, wobble, pave: true);
        foreach (var e in entrances) CutFunnel(caves, e, x0, y0, z0, ground, pave: true);
        foreach (var h in caves.Halls) PaveRubble(caves, h, x0, y0, z0);
        foreach (var h in caves.Halls) CarveHall(caves, h, x0, y0, z0, caps);
        foreach (var s in caves.Shafts) CutShaft(caves, s, x0, y0, z0, caps, wobble, pave: true); // der oberste Absatz liegt im Boden der Halle
        foreach (var s in caves.Shafts) CutShaft(caves, s, x0, y0, z0, caps, wobble, pave: false);
        foreach (var r in routes) CutRoute(caves, r, x0, y0, z0, caps, ground, wobble, pave: false);
        foreach (var e in entrances) CutFunnel(caves, e, x0, y0, z0, ground, pave: false);
        KeepLedges(caves);
        foreach (var e in entrances) AddRim(caves, e, x0, y0, z0, ground, wobble);
        return caves;
    }

    /// <summary>
    /// Hohlraum an dieser Stelle im Boden (<paramref name="y"/> höchstens <c>g.Height</c>)? Dann steht dort der gelieferte Block (Luft,
    /// Wasser; <see cref="BlockIds.Stone"/>: Gestein der Stelle am Saum eines Eingangs), sonst bleibt es Boden oder Gestein.
    /// </summary>
    private static ushort? CaveAt(CaveFields caves, int lx, int ly, int lz) => caves.Kind[CaveFields.At(lx, ly + CaveFields.Margin, lz)] switch
    {
        Hollow.Air => BlockIds.Air,
        Hollow.Water => BlockIds.Water,
        Hollow.Rim => BlockIds.Stone,
        _ => null,
    };

    /// <summary>
    /// Bis zu welcher Höhe je Säule ausgehöhlt werden darf. Neben Gewässern zählt auch deren Grund: ein Gang neben einem See stünde sonst
    /// voll Luft direkt am Wasser, das in der Welterzeugung nicht nachfließt.
    /// </summary>
    private readonly struct CaveCaps
    {
        private const int Around = 2; // so viele Säulen weit
        private readonly short[]? _own, _near, _low;

        public CaveCaps(in GroundPatch ground, int top)
        {
            if (top < ground.Lowest - TunnelRoof) return; // tief unter allem: keine Grenze
            const int side = S + 2 * Around;
            _own = new short[S * S];
            _near = new short[S * S];
            _low = new short[S * S];
            var bed = new short[side * side];
            var height = new short[side * side];
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                var g = ground[x - Around, z - Around];
                height[z * side + x] = g.Height;
                bed[z * side + x] = g.Flooded ? (short)(g.Height - BedRoof) : short.MaxValue;
            }
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                int near = short.MaxValue, low = short.MaxValue;
                for (int j = 0; j <= 2 * Around; j++)
                {
                    int row = (z + j) * side + x;
                    for (int i = 0; i <= 2 * Around; i++)
                    {
                        near = Min(near, bed[row + i]);
                        low = Min(low, height[row + i]);
                    }
                }
                _own[z * S + x] = height[(z + Around) * side + x + Around];
                _near[z * S + x] = (short)near;
                _low[z * S + x] = (short)(low - CaveRoof);
            }
        }

        /// <summary>Höchste Stelle, die hier mit <paramref name="roof"/> Blöcken Boden darüber hohl sein darf.</summary>
        public int Air(int lx, int lz, int roof) => _own is null ? int.MaxValue : Min(_own[lz * S + lx] - roof, _near![lz * S + lx]);

        /// <summary>Höchste Stelle für Wasser: auch die Säulen ringsum müssen darüber noch Boden haben, sonst liefe der See aus dem Hang.</summary>
        public int Water(int lx, int lz) => _low is null ? int.MaxValue : _low[lz * S + lx];
    }

    // ---------------- Gänge ----------------

    /// <summary>
    /// Schwellwert der Rauschfelder: Gänge sind dort, wo beide näher an null sind. Er schwankt von Gegend zu Gegend (etwa 60 Blöcke)
    /// zwischen engen Spalten und weiten Stollen; darunter hinaus wird kein Gang so eng, dass er abreißt.
    /// </summary>
    private const float TunnelNarrow = 0.045f, TunnelWide = 0.098f, TunnelLeast = 0.034f;

    /// <summary>Teil 26: wie stark die Weite der Höhlengänge schwankt (vorläufig von Claude, nach Probebildern).</summary>
    public const float CaveRoughness = 0.6f;

    private double TunnelRegion(double x, double y, double z) => _cave2.Noise(x / 61.0 + 7.7, y / 47.0, z / 61.0 - 3.1);

    private static float WidthOf(double region) => TunnelNarrow + (TunnelWide - TunnelNarrow) * (float)SmoothStep(-0.35, 0.4, region);

    /// <summary>
    /// Höhlt die Gänge aus: wo beide Rauschfelder nahe null sind. Grafik-Plan, Teil 26 (Vergleich mit Vintage Story: dort zerklüftet mit
    /// Nischen, Pfeilern und Überhängen, hier waren Boden und Decke flache, gestufte Platten): die Weite des Gangs schwankt nach einem
    /// feinen Rauschen (etwa 8 Blöcke). Die Felder werden alle vier Blöcke abgetastet; ein Würfel, an dessen Ecken ein Feld überall weit
    /// über oder unter null liegt, enthält keinen Gang und wird übersprungen (gut drei Viertel).
    /// </summary>
    private void CarveTunnels(CaveFields caves, int x0, int y0, int z0, in CaveCaps caps, int highest)
    {
        const int n = S / CaveStep + 1, allLayers = CaveFields.Height / CaveStep + 1;
        Span<float> a = stackalloc float[n * n * allLayers], b = stackalloc float[n * n * allLayers];
        // über dem höchsten Boden braucht es keine Felder, nur noch den Blick zum nächsten Absatz (OnLedgeSide)
        int layers = Min(allLayers, FloorDiv(highest + TunnelLedge - y0, CaveStep) + 2);
        for (int gy = 0, i = 0; gy < layers; gy++)
        for (int gz = 0; gz < n; gz++)
        for (int gx = 0; gx < n; gx++, i++)
        {
            int x = x0 + gx * CaveStep, y = y0 + gy * CaveStep, z = z0 + gz * CaveStep;
            a[i] = (float)FirstTunnelField(x, y, z);
        }
        b.Fill(float.NaN); // das zweite Feld nur dort, wo das erste einen Gang zulässt

        Span<float> ca = stackalloc float[8], cb = stackalloc float[8];
        for (int gy = 0; gy < layers - 1; gy++)
        for (int gz = 0; gz < n - 1; gz++)
        for (int gx = 0; gx < n - 1; gx++)
        {
            int i = (gy * n + gz) * n + gx;
            const float most = TunnelWide * (1 + CaveRoughness);
            if (!Corners(a, i, ca, most)) continue;
            int bx = x0 + gx * CaveStep, by = y0 + gy * CaveStep, bz = z0 + gz * CaveStep;
            for (int c = 0; c < 8; c++)
            {
                int dx = c & 1, dy = c >> 1 & 1, dz = c >> 2;
                ref float v = ref b[i + dx + dy * n * n + dz * n];
                if (float.IsNaN(v)) v = (float)SecondTunnelField(bx + dx * CaveStep, by + dy * CaveStep, bz + dz * CaveStep);
            }
            if (!Corners(b, i, cb, most)) continue;
            double region = TunnelRegion(bx, by, bz);
            float wide = WidthOf(region);
            int shift = LedgeShift(bx, bz);
            for (int y = 0; y < CaveStep; y++)
            {
                int wy = by + y;
                if (wy <= 5) continue; // Grundfels
                float fy = y / (float)CaveStep;
                for (int z = 0; z < CaveStep; z++)
                {
                    float fz = z / (float)CaveStep;
                    float a0 = Mix(ca, 0, fy, fz), a1 = Mix(ca, 1, fy, fz), b0 = Mix(cb, 0, fy, fz), b1 = Mix(cb, 1, fy, fz);
                    for (int x = 0; x < CaveStep; x++)
                    {
                        float fx = x / (float)CaveStep;
                        float v = Max(Abs(a0 + (a1 - a0) * fx), Abs(b0 + (b1 - b0) * fx));
                        if (v >= wide * (1 + CaveRoughness)) continue;
                        int lx = gx * CaveStep + x, lz = gz * CaveStep + z;
                        if (wy > caps.Air(lx, lz, TunnelRoof)) continue;
                        if (v >= TunnelLeast && v >= wide * (1 - CaveRoughness))
                        {
                            float rough = (float)Clamp(_cave1.Noise((bx + x) / 8.0 + 311.7, wy / 6.0, (bz + z) / 8.0 - 97.3) * 1.6, -1, 1);
                            if (v >= Max(TunnelLeast, wide * (1 + CaveRoughness * rough))) continue;
                        }
                        int k = gy * CaveStep + y;
                        if ((wy + shift) % TunnelLedge == 0 && OnLedgeSide(a, i - gy * n * n, fx, fz, k, wide, (wy + shift) / TunnelLedge))
                        {
                            caves.Put(lx, k, lz, Hollow.Ledge);
                            caves.Ledges.Add(CaveFields.At(lx, k, lz));
                        }
                        else caves.Put(lx, k, lz, Hollow.Air);
                    }
                }
            }
        }

        // die acht Ecken eines Würfels (Bit 0 = x, 1 = y, 2 = z); falsch, wenn das Feld darin nirgends nahe null kommt
        static bool Corners(ReadOnlySpan<float> field, int i, Span<float> corner, float most)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int c = 0; c < 8; c++)
            {
                float v = field[i + (c & 1) + (c >> 1 & 1) * n * n + (c >> 2) * n];
                corner[c] = v;
                low = Min(low, v);
                high = Max(high, v);
            }
            return low < most && high > -most;
        }

        static float Mix(ReadOnlySpan<float> c, int x, float fy, float fz)
        {
            float near = c[x] + (c[x + 2] - c[x]) * fy, far = c[x + 4] + (c[x + 6] - c[x + 4]) * fy;
            return near + (far - near) * fz;
        }
    }

    // ---------------- Hallen, Wege, Schächte, Trichter ----------------

    /// <summary>
    /// So hoch über dem Boden einer Halle hat ihre Wand noch Simse und Nischen. Darüber steigt sie in jeder Säule bis zur Decke frei auf:
    /// auf einem Sims dort oben stünde man, vom Rand einer Öffnung her, vor einem tiefen Sturz.
    /// </summary>
    private const int HallLedges = 8;

    private void CarveHall(CaveFields caves, Hall h, int x0, int y0, int z0, in CaveCaps caps)
    {
        int k0 = Max(0, Max(6, h.Box.Y0) - y0), k1 = Min(CaveFields.Height - 1, h.Box.Y1 - y0);
        for (int lz = Max(0, h.Box.Z0 - z0); lz <= Min(S - 1, h.Box.Z1 - z0); lz++)
        for (int lx = Max(0, h.Box.X0 - x0); lx <= Min(S - 1, h.Box.X1 - x0); lx++)
        {
            double x = x0 + lx + 0.5, z = z0 + lz + 0.5, dx = x - h.X, dz = z - h.Z;
            if (dx * dx + dz * dz > (HallReach + 6) * (HallReach + 6)) continue;
            var (wx, wz) = HallWarp(h, x, z);
            if (h.Shape(wx, h.Floor + 1.5, wz) > LakeShell) continue; // weiter innen wird die Halle nirgends breiter als auf Bodenhöhe
            double floor = HallFloor(h, x, z);
            if (floor > h.Water) floor = Max(floor, RubbleAt(h, x, z)); // in einen See fällt man weich
            double pillar = Max(0, _cave1.Noise(x / 6, h.Floor * 0.31, z / 6) - PillarFrom) * PillarGrow;
            int air = caps.Air(lx, lz, CaveRoof), water = caps.Water(lx, lz);
            int plain = (int)h.Floor + HallLedges;
            bool below = true;
            for (int k = Min(k0, plain - y0); k <= k1; k++)
            {
                int y = y0 + k;
                double shape = h.Shape(wx, y + 0.5, wz);
                if (shape > LakeShell && y > plain) break; // nach oben wird die Halle nur noch enger
                shape += pillar;
                bool hollow = y >= floor && shape < HallRough;
                if (hollow && shape > -HallRough) hollow = shape + HallRough * Clamp(_cave2.Noise(x / 6.5, y / 5.0, z / 6.5) * 1.3, -1, 1) < 0;
                if (y > plain && !below) hollow = false;
                below = hollow || y < floor;
                if (k < k0 || shape - pillar > LakeShell) continue;
                if (y <= h.Water) caves.Put(lx, k, lz, hollow && y <= water ? Hollow.Water : Hollow.Shell);
                else if (hollow && y <= air) caves.Put(lx, k, lz, Hollow.Air);
            }
        }
    }

    /// <summary>
    /// Höhlt einen Weg aus, oder legt vorher (<paramref name="pave"/>) den Boden darunter: wo ein Gang ihn von unten kreuzt, stünde man sonst
    /// vor einem Loch. Nur die letzten Meter bleiben offen, dort mündet der Weg ja in einen Gang.
    /// </summary>
    private void CutRoute(CaveFields caves, CaveRoute route, int x0, int y0, int z0, in CaveCaps caps, in GroundPatch ground, double[] wobble, bool pave)
    {
        for (int i = 0; i < route.Bits.Length - (pave ? OpenEnd : 0); i++)
        {
            bool end = i >= route.Bits.Length - OpenEnd; // hier ist kein Boden gelegt, also bleiben die Absätze des Gangs
            var b = route.Bits[i];
            double reach = Max(b.R0, b.R1) * 1.3 + 1;
            int lx0 = Max(0, (int)Floor(Min(b.From.X, b.To.X) - reach) - x0), lx1 = Min(S - 1, (int)Ceiling(Max(b.From.X, b.To.X) + reach) - x0);
            int lz0 = Max(0, (int)Floor(Min(b.From.Z, b.To.Z) - reach) - z0), lz1 = Min(S - 1, (int)Ceiling(Max(b.From.Z, b.To.Z) + reach) - z0);
            for (int lz = lz0; lz <= lz1; lz++)
            for (int lx = lx0; lx <= lx1; lx++)
            {
                if (!b.Cut(x0 + lx, z0 + lz, WobbleAt(wobble, x0, z0, lx, lz), 0, out int low, out int high)) continue;
                if (pave)
                {
                    Pave(caves, lx, lz, low - y0);
                    continue;
                }
                int h = ground.Height(lx, lz);
                if (b.Open) high = high > h - ThinRoof ? h : high;
                else high = Min(high, caps.Air(lx, lz, CaveRoof));
                for (int k = Max(0, Max(6, low) - y0); k <= Min(CaveFields.Height - 1, high - y0); k++)
                    if (!end || caves.Kind[CaveFields.At(lx, k, lz)] != Hollow.Ledge) caves.Put(lx, k, lz, Hollow.Air);
            }
        }
    }

    private double WobbleAt(double[] wobble, int x0, int z0, int lx, int lz)
    {
        ref double w = ref wobble[lz * S + lx];
        if (double.IsNaN(w)) w = CaveWobble(x0 + lx, z0 + lz);
        return w;
    }

    private static void Fill(CaveFields caves, int lx, int lz, int k0, int k1, Hollow kind)
    {
        for (int k = Max(0, k0); k <= Min(CaveFields.Height - 1, k1); k++) caves.Put(lx, k, lz, kind);
    }

    /// <summary>So dick bleibt der Boden unter Wegen; so viele Stücke vor dem Ende eines Wegs (je drei Blöcke) gilt das nicht mehr.</summary>
    private const int PaveThick = 2, OpenEnd = 2;

    private static void Pave(CaveFields caves, int lx, int lz, int k)
    {
        for (int i = Max(0, k - PaveThick); i < Min(CaveFields.Height, k); i++) caves.Kind[CaveFields.At(lx, i, lz)] = Hollow.None;
    }

    /// <summary>Höhlt einen Schacht aus, oder lässt vorher (<paramref name="pave"/>) seine Absätze auch dort stehen, wo ein Gang sie wegnähme.</summary>
    private void CutShaft(CaveFields caves, CaveShaft s, int x0, int y0, int z0, in CaveCaps caps, double[] wobble, bool pave)
    {
        var box = s.Box;
        for (int lz = Max(0, box.Z0 - z0); lz <= Min(S - 1, box.Z1 - z0); lz++)
        for (int lx = Max(0, box.X0 - x0); lx <= Min(S - 1, box.X1 - x0); lx++)
        {
            double w = WobbleAt(wobble, x0, z0, lx, lz);
            for (int k = Max(0, box.Y0 - y0); k <= Min(CaveFields.Height - 1, Min(box.Y1, caps.Air(lx, lz, CaveRoof)) - y0); k++)
            {
                int what = s.At(x0 + lx, y0 + k, z0 + lz, w), i = CaveFields.At(lx, k, lz);
                if (what == 0) continue;
                if (pave)
                {
                    if (what == 1 || caves.Kind[i] is not (Hollow.Air or Hollow.Ledge)) continue;
                    if (what == 3 && caves.Kind[i] == Hollow.Air) caves.Ledges.Add(i);
                    caves.Kind[i] = what == 2 ? Hollow.None : Hollow.Ledge;
                }
                else if (what == 1 && !LedgeOfAnother(caves.Shafts, s, x0 + lx, y0 + k, z0 + lz, w)) caves.Put(lx, k, lz, Hollow.Air);
                else if (what == 3 && y0 + k >= s.Bottom && caves.Kind[i] != Hollow.Ledge) caves.Put(lx, k, lz, Hollow.Air);
            }
        }
    }

    private void CutFunnel(CaveFields caves, EntrancePlan e, int x0, int y0, int z0, in GroundPatch ground, bool pave)
    {
        if (e.Funnel is not { } f) return;
        for (int lz = Max(0, e.Mouth.Z0 - z0); lz <= Min(S - 1, e.Mouth.Z1 - z0); lz++)
        for (int lx = Max(0, e.Mouth.X0 - x0); lx <= Min(S - 1, e.Mouth.X1 - x0); lx++)
        {
            int h = ground.Height(lx, lz), floor = FunnelFloor(f, x0 + lx, z0 + lz, h);
            if (floor > h) continue;
            if (pave) Pave(caves, lx, lz, floor - y0);
            else Fill(caves, lx, lz, floor - y0, h - y0, Hollow.Air);
        }
    }

    /// <summary>
    /// Fels statt Erde rings um die Öffnung eines Eingangs am Hang: so sieht man das dunkle Tor schon von weitem im Grün, und es wirkt nicht
    /// wie in die Erde gestochen.
    /// </summary>
    private void AddRim(CaveFields caves, EntrancePlan e, int x0, int y0, int z0, in GroundPatch ground, double[] wobble)
    {
        if (e.Funnel is not null) return;
        for (int lz = Max(0, e.Mouth.Z0 - z0); lz <= Min(S - 1, e.Mouth.Z1 - z0); lz++)
        for (int lx = Max(0, e.Mouth.X0 - x0); lx <= Min(S - 1, e.Mouth.X1 - x0); lx++)
        {
            int x = x0 + lx, z = z0 + lz, h = ground.Height(lx, lz);
            double w = WobbleAt(wobble, x0, z0, lx, lz), grow = RimWide + 1.1 * _cave2.Noise(x / 4.0, 8.8, z / 4.0);
            // vor dem Eingang läuft der Fels als Zunge im Gras aus statt als runde Platte
            double ahead = (e.Spot.X - x) * e.Spot.InX + (e.Spot.Z - z) * e.Spot.InZ;
            if (ahead > 0) grow -= ahead * (0.55 + 0.5 * _cave1.Noise(x / 3.0, 8.8, z / 3.0));
            foreach (var b in e.Way.Bits)
            {
                if (!b.Open || !b.Cut(x, z, w, grow, out int low, out int high)) continue;
                for (int k = Max(0, low - y0); k <= Min(CaveFields.Height - 1, Min(high, h) - y0); k++)
                {
                    ref var here = ref caves.Kind[CaveFields.At(lx, k, lz)];
                    if (here == Hollow.None) here = Hollow.Rim;
                }
            }
        }
    }

    /// <summary>Breite des Felssaums um einen Eingang am Hang (Blöcke, schwankt um gut einen).</summary>
    private const double RimWide = 1.5;
}
