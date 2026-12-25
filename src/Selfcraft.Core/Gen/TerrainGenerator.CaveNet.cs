using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Das Netz der Gänge (dort verlaufen sie, wo zwei Rauschfelder null sind) und die Wege, die von Eingängen und Hallen dorthin gegraben
/// werden: Stellen im Netz finden, prüfen, ob ein Gang weit genug trägt, und einen Weg mit begehbarer Neigung legen.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Weite der beiden Rauschfelder (Blöcke) und wie viel flacher als breit die Gänge verlaufen.</summary>
    private const double TunnelWave = 48, TunnelFlat = 1.6;

    /// <summary>Eine Stelle auf einem Weg; <see cref="Y"/> ist die Höhe der Füße.</summary>
    private readonly record struct CaveSpot(double X, double Y, double Z);

    /// <summary>Quader aus ganzen Blöcken, beide Ecken eingeschlossen.</summary>
    private readonly record struct CaveBox(int X0, int Y0, int Z0, int X1, int Y1, int Z1)
    {
        public bool Touches(int x0, int y0, int z0, int x1, int y1, int z1) =>
            X1 >= x0 && X0 <= x1 && Y1 >= y0 && Y0 <= y1 && Z1 >= z0 && Z0 <= z1;

        public bool Holds(int x, int z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
    }

    /// <summary>Werte und Steigungen der beiden Rauschfelder an einer Stelle.</summary>
    private readonly record struct TunnelSlope(double A, double B, double Ax, double Ay, double Az, double Bx, double By, double Bz)
    {
        /// <summary>Kürzester Schritt zur Mitte des Gangs (wo beide Felder null sind), oder null, wenn die Felder hier gleichlaufen.</summary>
        public (double X, double Y, double Z)? ToMiddle()
        {
            double aa = Ax * Ax + Ay * Ay + Az * Az, bb = Bx * Bx + By * By + Bz * Bz, ab = Ax * Bx + Ay * By + Az * Bz;
            double det = aa * bb - ab * ab;
            if (det <= 0.03 * aa * bb || det <= 0) return null;
            double s = (A * bb - B * ab) / det, t = (B * aa - A * ab) / det;
            return (-(s * Ax + t * Bx), -(s * Ay + t * By), -(s * Az + t * Bz));
        }

        /// <summary>Richtung des Gangs (Länge 1).</summary>
        public (double X, double Y, double Z) Along()
        {
            double x = Ay * Bz - Az * By, y = Az * Bx - Ax * Bz, z = Ax * By - Ay * Bx, n = Sqrt(x * x + y * y + z * z);
            return n > 0 ? (x / n, y / n, z / n) : (0, 0, 0);
        }
    }

    private double FirstTunnelField(double x, double y, double z) => _cave1.Noise(x / TunnelWave, y / TunnelWave * TunnelFlat, z / TunnelWave);

    /// <summary>
    /// Das zweite Feld liegt gedreht und verschoben über dem ersten: Rauschen dieser Art ist an seinen Gitterpunkten immer null, und lägen
    /// beide Gitter aufeinander, säße alle 48 Blöcke ein Gang genau an derselben Stelle wie im Karopapier.
    /// </summary>
    private double SecondTunnelField(double x, double y, double z)
    {
        const double cos = 0.8480, sin = 0.5299; // 32°
        return _cave2.Noise((x * cos - z * sin) / TunnelWave + 0.41, y / TunnelWave * TunnelFlat + 0.47, (x * sin + z * cos) / TunnelWave + 0.38);
    }

    private TunnelSlope SlopeAt(in CaveSpot p)
    {
        const double e = 0.5;
        double a = FirstTunnelField(p.X, p.Y, p.Z), b = SecondTunnelField(p.X, p.Y, p.Z);
        return new TunnelSlope(a, b,
            (FirstTunnelField(p.X + e, p.Y, p.Z) - a) / e, (FirstTunnelField(p.X, p.Y + e, p.Z) - a) / e, (FirstTunnelField(p.X, p.Y, p.Z + e) - a) / e,
            (SecondTunnelField(p.X + e, p.Y, p.Z) - b) / e, (SecondTunnelField(p.X, p.Y + e, p.Z) - b) / e, (SecondTunnelField(p.X, p.Y, p.Z + e) - b) / e);
    }

    /// <summary>Von einer Stelle im Gestein zur Mitte des nächsten Gangs, höchstens <paramref name="far"/> Blöcke weit.</summary>
    private CaveSpot? NearestTunnel(CaveSpot from, double far)
    {
        var p = from;
        for (int i = 0; i < 9; i++)
        {
            var s = SlopeAt(p);
            if (Abs(s.A) < 0.004 && Abs(s.B) < 0.004) return Distance(p, from) <= far ? p : null;
            if (s.ToMiddle() is not var (dx, dy, dz)) return null;
            double n = Sqrt(dx * dx + dy * dy + dz * dz), k = n > 8 ? 8 / n : 1;
            p = new CaveSpot(p.X + dx * k, p.Y + dy * k, p.Z + dz * k);
            if (Distance(p, from) > far * 1.4) return null;
        }
        return null;
    }

    private static double Distance(in CaveSpot a, in CaveSpot b) =>
        Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>
    /// Wie weit der Gang durch diese Stelle in beide Richtungen zusammen trägt (Blöcke, höchstens <paramref name="most"/>): er endet am
    /// Grundfels und dicht unter der Oberfläche; ein kleiner Ring zählt nur einmal. Kurze Stücke führen nirgendwohin.
    /// </summary>
    private double TunnelLength(CaveSpot from, double most)
    {
        const double step = 4;
        double total = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            var p = from;
            double hx = 0, hy = 0, hz = 0;
            for (int i = 0; total < most; i++)
            {
                var s = SlopeAt(p);
                if (i > 0 && s.ToMiddle() is var (cx, cy, cz))
                {
                    double n = Sqrt(cx * cx + cy * cy + cz * cz), k = n > 2 ? 2 / n : 1;
                    p = new CaveSpot(p.X + cx * k, p.Y + cy * k, p.Z + cz * k);
                }
                if (p.Y < 9 || !Deep(p.X, p.Y, p.Z, 9)) break;
                if (i > 6 && Distance(p, from) < step) return total;
                var (dx, dy, dz) = s.Along();
                double turn = i == 0 ? side : dx * hx + dy * hy + dz * hz >= 0 ? 1 : -1;
                (hx, hy, hz) = (dx * turn, dy * turn, dz * turn);
                p = new CaveSpot(p.X + hx * step, p.Y + hy * step, p.Z + hz * step);
                total += step;
            }
        }
        return total;
    }

    /// <summary>
    /// Liegen über dieser Höhe mindestens <paramref name="roof"/> Blöcke Boden (unter Wasser drei mehr), und bleibt die Stelle unter dem Fels,
    /// der Bäche und Seen abdichtet (<see cref="CaveTopAt"/>)?
    /// </summary>
    private bool Deep(double x, double y, double z, double roof)
    {
        var g = GroundAt((int)Floor(x), (int)Floor(z));
        if (g.Water > Sea && y >= CaveTopAt((int)Floor(x), (int)Floor(z), g.Water)) return false;
        return y + roof <= (g.Flooded ? g.Height - 3 : g.Height);
    }

    // ---------------- Wege ----------------

    /// <summary>
    /// Ein Stück Weg zwischen zwei Stellen: Boden, halbe Breite und Höhe an beiden Enden. <see cref="Open"/> darf durch die Oberfläche
    /// brechen (Eingang), alles andere bleibt unter Tage.
    /// </summary>
    private readonly record struct RouteBit(CaveSpot From, CaveSpot To, double R0, double R1, double H0, double H1, bool Open)
    {
        /// <summary>
        /// Der freie Teil einer Säule: Boden zum Rand hin ansteigend, Decke gewölbt. <paramref name="wobble"/> (−1 bis 1) macht die Wand
        /// uneben, <paramref name="grow"/> weitet den Querschnitt (für den Felssaum eines Eingangs).
        /// </summary>
        public bool Cut(int x, int z, double wobble, double grow, out int low, out int high)
        {
            double dx = To.X - From.X, dz = To.Z - From.Z, px = x + 0.5 - From.X, pz = z + 0.5 - From.Z;
            double len2 = dx * dx + dz * dz, along = len2 < 1e-6 ? 0 : (px * dx + pz * dz) / len2, t = Clamp(along, 0, 1);
            double ex = px - dx * t, ez = pz - dz * t, r = (R0 + (R1 - R0) * t) * (1 + 0.28 * wobble) + grow, u = (ex * ex + ez * ez) / (r * r);
            low = high = 0;
            if (u >= 1) return false;
            // Boden und Decke laufen an den runden Enden mit derselben Neigung weiter, sonst gäbe es an jeder Fuge eine Stufe
            double len = Sqrt(len2), over = len < 0.5 ? 0 : Clamp(along, -r / len, 1 + r / len);
            double floor = From.Y + (To.Y - From.Y) * over, height = H0 + (H1 - H0) * t;
            low = (int)Round(floor - grow * 0.6 + Max(0, u - 0.45) * 2.2);
            high = (int)Floor(floor + grow * 0.8 + (height + 0.5 * wobble) * (0.45 + 0.55 * Sqrt(1 - u)));
            return high >= low;
        }
    }

    private sealed record CaveRoute(RouteBit[] Bits, CaveBox Box);

    private static CaveRoute MakeRoute(List<RouteBit> bits)
    {
        double x0 = double.MaxValue, y0 = x0, z0 = x0, x1 = double.MinValue, y1 = x1, z1 = x1;
        foreach (var b in bits)
        {
            double r = Max(b.R0, b.R1) * 1.3 + 3, h = Max(b.H0, b.H1) + 3;
            x0 = Min(x0, Min(b.From.X, b.To.X) - r); x1 = Max(x1, Max(b.From.X, b.To.X) + r);
            z0 = Min(z0, Min(b.From.Z, b.To.Z) - r); z1 = Max(z1, Max(b.From.Z, b.To.Z) + r);
            y0 = Min(y0, Min(b.From.Y, b.To.Y) - r); y1 = Max(y1, Max(b.From.Y, b.To.Y) + h + r);
        }
        return new CaveRoute([.. bits], new CaveBox((int)Floor(x0), (int)Floor(y0), (int)Floor(z0), (int)Ceiling(x1), (int)Ceiling(y1), (int)Ceiling(z1)));
    }

    /// <summary>
    /// Ein geschwungener Weg von einer Stelle zur anderen mit höchstens <paramref name="steep"/> Blöcken Höhe je Block Weg. Liegt das Ziel
    /// zu dicht darunter, holt der Weg zur Seite aus; geht auch das nicht, gibt es keinen. <paramref name="headX"/>, <paramref name="headZ"/>
    /// ist die Richtung, in die er losläuft (Länge 1, oder 0 für gleichgültig).
    /// </summary>
    private List<CaveSpot>? Winding(CaveSpot from, double headX, double headZ, CaveSpot to, double steep, long salt)
    {
        double dx = to.X - from.X, dz = to.Z - from.Z, h = Sqrt(dx * dx + dz * dz), need = Abs(to.Y - from.Y) / steep * 1.08;
        if (h < 3 || h < need * 0.5) return null;
        double nx = -dz / h, nz = dx / h, side = Hashing.Unit(Seed + 2201, (int)salt, 0, 1) < 0.5 ? -1 : 1;
        var line = new List<(double X, double Z)> { (from.X, from.Z) };
        if (headX != 0 || headZ != 0)
        {
            // die Seite, zu der der Weg schon losläuft, damit er nicht kehrtmacht
            if (Abs(headX * nx + headZ * nz) > 0.25) side = Sign(headX * nx + headZ * nz);
            line.Add((from.X + headX * Min(6, h * 0.25), from.Z + headZ * Min(6, h * 0.25)));
        }
        if (need > h)
        {
            double off = Sqrt(need * need - h * h) / 2 * side;
            line.Add((from.X + dx * 0.36 + nx * off * 0.86, from.Z + dz * 0.36 + nz * off * 0.86));
            line.Add((from.X + dx * 0.68 + nx * off * 0.8, from.Z + dz * 0.68 + nz * off * 0.8));
        }
        else
        {
            double sway = Min(7, h * 0.16);
            line.Add((from.X + dx * 0.4 + nx * sway * side, from.Z + dz * 0.4 + nz * sway * side));
            line.Add((from.X + dx * 0.72 - nx * sway * side * 0.7, from.Z + dz * 0.72 - nz * sway * side * 0.7));
        }
        line.Add((to.X, to.Z));

        // Catmull-Rom durch die Punkte, etwa alle drei Blöcke eine Stelle
        var path = new List<CaveSpot>();
        var length = new List<double>();
        double total = 0;
        for (int i = 0; i + 1 < line.Count; i++)
        {
            var (p0, p1, p2, p3) = (line[Max(0, i - 1)], line[i], line[i + 1], line[Min(line.Count - 1, i + 2)]);
            int parts = Max(1, (int)(Sqrt((p2.X - p1.X) * (p2.X - p1.X) + (p2.Z - p1.Z) * (p2.Z - p1.Z)) / 3));
            for (int k = i == 0 ? 0 : 1; k <= parts; k++)
            {
                double t = k / (double)parts, t2 = t * t, t3 = t2 * t;
                double C(double a, double b, double c, double d) => 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3);
                var p = new CaveSpot(C(p0.X, p1.X, p2.X, p3.X), 0, C(p0.Z, p1.Z, p2.Z, p3.Z));
                if (path.Count > 0) total += Distance(p, path[^1]);
                path.Add(p);
                length.Add(total);
            }
        }
        if (Abs(to.Y - from.Y) > total * steep * 1.05) return null;
        for (int i = 0; i < path.Count; i++)
        {
            double s = length[i] / total;
            path[i] = path[i] with { Y = from.Y + (to.Y - from.Y) * s };
        }
        return path;
    }

    /// <summary>
    /// Bleibt der Weg überall tief genug unter der Oberfläche, weg von Wasser, Bauwerken und Hallen (sie nähmen dem Weg
    /// den Boden, oder er zapfte ihren See an)?
    /// </summary>
    private bool IsSound(List<CaveSpot> path, double wide, double high, bool freshStart)
    {
        double x0 = path.Min(p => p.X) - wide, x1 = path.Max(p => p.X) + wide, z0 = path.Min(p => p.Z) - wide, z1 = path.Max(p => p.Z) + wide;
        var plans = _structures.PlansIn((int)x0 - StructureGap, (int)z0 - StructureGap, (int)x1 + StructureGap, (int)z1 + StructureGap);
        for (int i = 0; i < path.Count; i++)
        {
            var p = path[i];
            // hinter dem Eingang ist die Decke noch dünner
            double roof = freshStart && i < 3 ? 1.5 : 4;
            if (p.Y < 8 || !Deep(p.X, p.Y + high, p.Z, roof)) return false;
            if (!freshStart || i >= 3)
                if (!Deep(p.X + wide, p.Y + 2, p.Z, 3) || !Deep(p.X - wide, p.Y + 2, p.Z, 3) || !Deep(p.X, p.Y + 2, p.Z + wide, 3) || !Deep(p.X, p.Y + 2, p.Z - wide, 3))
                    return false;
            foreach (var plan in plans)
                if (p.Y + high + StructureGap >= plan.MinY && p.X + wide + StructureGap >= plan.MinX && p.X - wide - StructureGap <= plan.MaxX + 1
                    && p.Z + wide + StructureGap >= plan.MinZ && p.Z - wide - StructureGap <= plan.MaxZ + 1) return false;
            if (NearHall(p, wide + 1)) return false;
        }
        return true;
    }

    /// <summary>
    /// Geht den ausgehöhlten Weg in Gedanken ab: überall zwei Blöcke hoch, und nur Stufen von einem Block, damit man hinein und auch
    /// wieder hinaus kommt. In engen Kehren gräbt sonst der tiefere Arm dem höheren den Boden weg.
    /// </summary>
    private bool IsWalkable(List<RouteBit> bits)
    {
        int lastX = int.MinValue, lastZ = 0, feet = 0, head = 0;
        foreach (var b in bits)
        {
            double dx = b.To.X - b.From.X, dz = b.To.Z - b.From.Z;
            int parts = Max(1, (int)Ceiling(Sqrt(dx * dx + dz * dz) / 0.4));
            for (int i = 0; i <= parts; i++)
            {
                double t = i / (double)parts;
                int x = (int)Floor(b.From.X + dx * t), z = (int)Floor(b.From.Z + dz * t);
                if (x == lastX && z == lastZ) continue;
                if (lastX == int.MinValue)
                {
                    if (!Step(x, z, (int)Round(b.From.Y), int.MaxValue, first: true)) return false;
                }
                else
                {
                    if (x != lastX && z != lastZ && !Step(x, lastZ, feet, head, first: false)) return false; // nicht schräg über die Ecke
                    if (!Step(x, z, feet, head, first: false)) return false;
                }
                (lastX, lastZ) = (x, z);
            }
        }
        return true;

        bool Step(int x, int z, int from, int above, bool first)
        {
            double wobble = CaveWobble(x, z);
            int low = from, high = from + 1; // was mit dem Platz des Gehenden zusammenhängt, gehört zum selben Hohlraum
            bool found = false;
            for (int pass = 0; pass < 2; pass++)
                foreach (var b in bits)
                    if (b.Cut(x, z, wobble, 0, out int l, out int h) && l <= high && h >= low) (low, high, found) = (found ? Min(low, l) : l, found ? Max(high, h) : h, true);
            if (!found || high < low + 1 || (!first && Abs(low - from) > 1)) return false;
            if (low > from ? above < from + 2 : high < from + 1) return false;
            (feet, head) = (low, high);
            return true;
        }
    }

    /// <summary>So weit bleiben Eingänge, Wege und Hallen von Bauwerken weg.</summary>
    public const int StructureGap = 6;

    /// <summary>Aus den Stellen eines Wegs die Stücke mit schwankender Breite und Höhe.</summary>
    private List<RouteBit> Bits(List<CaveSpot> path, double r0, double r1, double h0, double h1)
    {
        var bits = new List<RouteBit>(path.Count);
        (double R, double H) Size(in CaveSpot p)
        {
            double v = Clamp(0.5 + 0.9 * _cave2.Noise(p.X / 13 + 71.3, p.Y / 9, p.Z / 13), 0, 1), w = Clamp(0.5 + 0.9 * _cave1.Noise(p.X / 11 - 33.1, p.Y / 9, p.Z / 11), 0, 1);
            return (r0 + (r1 - r0) * v, h0 + (h1 - h0) * w);
        }
        var last = Size(path[0]);
        for (int i = 1; i < path.Count; i++)
        {
            var next = Size(path[i]);
            bits.Add(new RouteBit(path[i - 1], path[i], last.R, next.R, last.H, next.H, false));
            last = next;
        }
        return bits;
    }
}
