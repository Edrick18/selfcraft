using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Stufe 4 des Förderbands: Die Leisten laufen auf der ganzen Schlaufe, auch um die Trommeln, durch die Ausrundungen und auf dem Rücklauf. Hier wird gerechnet, wo jede Leiste bei einem Wellenwinkel
/// liegt (so, wie der Zeichner die Teile bewegt) und ob sie dort auf dem Riemen liegt, nirgends in der Luft, und ob das Muster beim Weiterdrehen ohne Sprung bleibt.
/// </summary>
public static class BandCleatTests
{
    private const int East = 1;

    private static ushort Roller() => Facings.Make(BlockIds.BeltRoller, East);

    /// <summary>Eine Leiste: Mitte (Pixel im Rahmen der Zelle: s in Laufrichtung, h nach oben), Teil, aus dem sie kommt.</summary>
    private readonly record struct Cleat(double S, double H, string Part);

    private static (double Y, double Z) Rot(double y, double z, double deg, double oy, double oz)
    {
        double r = deg * System.Math.PI / 180, c = System.Math.Cos(r), s = System.Math.Sin(r);
        y -= oy;
        z -= oz;
        return (y * c - z * s + oy, y * s + z * c + oz);
    }

    /// <summary>Alle Leisten dieser Zelle bei diesem Wellenwinkel, in der Rechnung des Zeichners: Run verschiebt entlang der Achse, Orbit dreht um den Mittelpunkt des Bogens.</summary>
    private static List<Cleat> CleatsAt(IReadOnlyList<DrivenPart> parts, float angle)
    {
        var list = new List<Cleat>();
        foreach (var p in parts)
        {
            if (p.Kind is not (DriveKind.Run or DriveKind.Orbit)) continue;
            float v = Drive.Value(p, angle);
            foreach (var b in p.Boxes)
            {
                var (y, z) = Rot((b.Y0 + b.Y1) / 2, (b.Z0 + b.Z1) / 2, b.RotX, b.Oy, b.Oz);
                if (p.Kind == DriveKind.Run)
                {
                    double l = System.Math.Sqrt(p.Axis.Y * p.Axis.Y + p.Axis.Z * p.Axis.Z);
                    y += p.Axis.Y / l * v;
                    z += p.Axis.Z / l * v;
                }
                else (y, z) = Rot(y, z, p.Axis.X < 0 ? -v : v, p.Pivot.Y, p.Pivot.Z);
                list.Add(new Cleat(z, y, p.Kind.ToString()));
            }
        }
        return list;
    }

    /// <summary>
    /// Eine Kette von Zellen nach Osten (R Rolle, B Band, U Schräge hinauf, D hinab; die Höhe folgt den Schrägen wie in der Spielwelt): der Umlauf des Riemens als Linienzug in Pixeln (Oberseite von vorn nach hinten
    /// durch alle Zellen, dann die Unterseite zurück) und die Leisten aller Zellen bei einem Wellenwinkel.
    /// </summary>
    private sealed class Lane
    {
        public readonly List<Piece> Loop = [];
        public double Total;
        private readonly List<(double X, double Y, IReadOnlyList<DrivenPart> Parts)> _cells = [];

        public Lane(string pattern)
        {
            var map = new Dictionary<(int, int), ushort>();
            var heights = new int[pattern.Length];
            int y = 0;
            for (int i = 0; i < pattern.Length; i++)
            {
                char c = pattern[i], prev = i > 0 ? pattern[i - 1] : 'R';
                if (i > 0) y += c == 'U' || prev == 'U' ? 1 : c == 'D' || prev == 'D' ? -1 : 0;
                heights[i] = y;
                map[(i, y)] = c switch { 'R' => Roller(), 'U' => Facings.Make(BlockIds.ConveyorUp, East), 'D' => Facings.Make(BlockIds.ConveyorDown, East), _ => Facings.Make(BlockIds.Conveyor, East) };
            }
            var tops = new List<BandSeg>();
            var bottoms = new List<BandSeg>();
            for (int i = 0; i < pattern.Length; i++)
            {
                ushort id = map[(i, heights[i])];
                int mask = Belt.IsRoller(id) ? BandPath.MaskAt((dx, dy, dz) => dz == 0 && map.TryGetValue((i + dx, heights[i] + dy), out var b) ? b : (ushort)0, id) : BandPath.FixedMask(id);
                double ox = 16.0 * i, oy = 16.0 * heights[i];
                tops.AddRange(BandPath.Top(BandPath.Rear(mask), BandPath.Front(mask), true).Select(s => Shift(s, ox, oy)));
                bottoms.InsertRange(0, BandPath.Bottom(BandPath.Rear(mask), BandPath.Front(mask), true).Select(s => Shift(s, ox, oy)));
                _cells.Add((ox, oy, Belt.IsRoller(id) ? Models.Driven(id, mask) : Models.Driven(id)));
            }
            Total = Pieces(tops.Concat(bottoms).ToList(), Loop);
        }

        /// <summary>
        /// Der Umlauf als Stücke: gerade Stücke und Kreisbögen (je zusammenhängende Facetten, um den Kreis durch ihre Ecken gelegt; das ist die Kurve, auf der die Leisten laufen). Stelle auf dem Umlauf = Weg in Pixeln
        /// ab dem Anfang der Oberseite; der Weg am Bogen ist der am Kreis, nicht der an den Facetten.
        /// </summary>
        private static double Pieces(List<BandSeg> all, List<Piece> into)
        {
            int n = all.Count;
            double at = 0;
            int first = 0;
            while (first < n && all[first].Arc) first++;
            if (first == n)
            {
                into.Add(Circle(all));
                return into[0].Len;
            }
            // von einer Geraden an durchlaufen, damit ein Bogen über die Grenze zwischen Oberseite und Unterseite nicht zerreißt
            var order = Enumerable.Range(0, n).Select(i => (i + first) % n).ToList();
            var pieces = new List<Piece>();
            for (int k = 0; k < n;)
            {
                var seg = all[order[k]];
                if (!seg.Arc)
                {
                    pieces.Add(new Piece(0, seg.Length, seg.S0, seg.H0, seg.S1, seg.H1, false, 0, 0, 0, 0, 0));
                    k++;
                    continue;
                }
                var run = new List<BandSeg>();
                while (k < n && all[order[k]].Arc) run.Add(all[order[k++]]);
                pieces.Add(Circle(run));
            }
            // gezählt wird ab der ersten Geraden
            foreach (var pc in pieces)
            {
                into.Add(pc with { From = at });
                at += pc.Len;
            }
            return at;
        }

        private static Piece Circle(List<BandSeg> run)
        {
            var v = new List<(double S, double H)> { (run[0].S0, run[0].H0) };
            foreach (var seg in run) v.Add((seg.S1, seg.H1));
            var (a, b, c) = (v[0], v[v.Count / 2], v[^1]);
            double d = 2 * (a.S * (b.H - c.H) + b.S * (c.H - a.H) + c.S * (a.H - b.H));
            double a2 = a.S * a.S + a.H * a.H, b2 = b.S * b.S + b.H * b.H, c2 = c.S * c.S + c.H * c.H;
            double cs = (a2 * (b.H - c.H) + b2 * (c.H - a.H) + c2 * (a.H - b.H)) / d, ch = (a2 * (c.S - b.S) + b2 * (a.S - c.S) + c2 * (b.S - a.S)) / d;
            if (System.Math.Abs(d) < 1e-9) (cs, ch) = (0, 0);   // volle Runde: der Kreis um die Wellenmitte
            double r = System.Math.Sqrt((a.S - cs) * (a.S - cs) + (a.H - ch) * (a.H - ch));
            double Deg(double s, double h) => System.Math.Atan2(h - ch, s - cs);
            double sweep = 0;
            for (int k = 1; k < v.Count; k++)
            {
                double dd = Deg(v[k].S, v[k].H) - Deg(v[k - 1].S, v[k - 1].H);
                while (dd > System.Math.PI) dd -= 2 * System.Math.PI;
                while (dd < -System.Math.PI) dd += 2 * System.Math.PI;
                sweep += dd;
            }
            return new Piece(0, System.Math.Abs(sweep) * r, 0, 0, 0, 0, true, cs, ch, r, Deg(v[0].S, v[0].H), sweep);
        }

        private static BandSeg Shift(BandSeg s, double ox, double oy) => new(s.S0 + ox, s.H0 + oy, s.S1 + ox, s.H1 + oy, s.Arc);

        /// <summary>Stellen aller Leisten auf dem Umlauf (aufsteigend); eine Leiste, die an der Zellgrenze in beiden Zellen gezeichnet wird, zählt einmal.</summary>
        public List<double> Positions(float angle, List<(double S, double H, double Out, double Dist)>? where = null)
        {
            var us = new List<double>();
            foreach (var (ox, oy, parts) in _cells)
                foreach (var c in CleatsAt(parts, angle))
                {
                    var (u, off, dist) = OnLoop(Loop, c.S + ox, c.H + oy);
                    where?.Add((c.S + ox, c.H + oy, off, dist));
                    us.Add(u);
                }
            us.Sort();
            var merged = new List<double>();
            foreach (double u in us)
                if (merged.Count == 0 || u - merged[^1] > 0.25) merged.Add(u);
            if (merged.Count > 1 && merged[0] + Total - merged[^1] <= 0.25) merged.RemoveAt(merged.Count - 1);
            return merged;
        }
    }

    /// <summary>Ein Stück des Umlaufs: gerade (S0, H0)–(S1, H1) oder Kreisbogen um (Cs, Ch) mit Halbmesser R vom Winkel A0 um Sweep (Bogenmaß).</summary>
    private readonly record struct Piece(double From, double Len, double S0, double H0, double S1, double H1, bool Round, double Cs, double Ch, double R, double A0, double Sweep);

    /// <summary>Stelle auf dem Umlauf (Pixel ab Anfang) und Abstand nach außen (links der Laufrichtung) und insgesamt vom nächsten Stück des Riemens.</summary>
    private static (double U, double Out, double Dist) OnLoop(List<Piece> loop, double s, double h)
    {
        (double U, double Out, double Dist) best = (0, 0, double.MaxValue);
        foreach (var pc in loop)
        {
            if (pc.Len < 1e-9) continue;
            double u, off, dist;
            if (!pc.Round)
            {
                double dx = pc.S1 - pc.S0, dy = pc.H1 - pc.H0, len = pc.Len;
                double t = System.Math.Clamp(((s - pc.S0) * dx + (h - pc.H0) * dy) / (len * len), 0, 1);
                double px = pc.S0 + t * dx, py = pc.H0 + t * dy;
                dist = System.Math.Sqrt((s - px) * (s - px) + (h - py) * (h - py));
                u = pc.From + t * len;
                off = ((s - pc.S0) * -dy + (h - pc.H0) * dx) / len;
            }
            else
            {
                double a = System.Math.Atan2(h - pc.Ch, s - pc.Cs), rho = System.Math.Sqrt((s - pc.Cs) * (s - pc.Cs) + (h - pc.Ch) * (h - pc.Ch)), da = (a - pc.A0) * System.Math.Sign(pc.Sweep);
                da = (da % (2 * System.Math.PI) + 2 * System.Math.PI) % (2 * System.Math.PI);
                double span = System.Math.Abs(pc.Sweep), t = da <= span ? da : da - span < 2 * System.Math.PI - da ? span : 0;
                // außerhalb des Winkelbereichs: der nähere Endpunkt
                double ea = pc.A0 + System.Math.Sign(pc.Sweep) * t, px = pc.Cs + pc.R * System.Math.Cos(ea), py = pc.Ch + pc.R * System.Math.Sin(ea);
                dist = System.Math.Sqrt((s - px) * (s - px) + (h - py) * (h - py));
                u = pc.From + t * pc.R;
                off = pc.Sweep < 0 ? rho - pc.R : pc.R - rho;      // im Uhrzeigersinn liegt außen weiter weg vom Mittelpunkt, gegen ihn zum Mittelpunkt hin
            }
            if (dist < best.Dist) best = (u, off, dist);
        }
        return best;
    }

    private static float Phase(double fraction) => (float)(fraction * 2 * System.Math.PI / Belt.CleatsPerTurn);

    /// <summary>Zu jeder Nachbarschaft einer Rolle liegt jede Leiste auf dem Riemen: nie weiter als zwei Zehntel Pixel vom erwarteten Abstand über der Außenfläche, an keiner Stelle der Schlaufe, in keiner Stellung.</summary>
    [Test]
    public static void EveryCleatSitsOnTheBelt()
    {
        float expect = (0.8f - 0.25f) / 2;
        int count = 0;
        double worst = 0;
        foreach (var pattern in new[] { "R", "RR", "RBBR", "RUUR", "RDDR", "RUURBBRDDR", "RUDR", "RDUR", "RUUDDR", "RDDUUR", "RUUUDDDR" })
        {
            var lane = new Lane(pattern);
            for (int i = 0; i < 24; i++)
            {
                var where = new List<(double S, double H, double Out, double Dist)>();
                lane.Positions(Phase(i / 24.0), where);
                foreach (var w in where)
                {
                    worst = System.Math.Max(worst, System.Math.Abs(w.Out - expect));
                    Assert.True(System.Math.Abs(w.Out - expect) < 0.2 && w.Dist < expect + 0.25, $"{pattern}: Leiste ({w.S:0.00}, {w.H:0.00}) liegt {w.Out:0.00} über dem Riemen (erwartet {expect:0.00})");
                    count++;
                }
            }
        }
        Console.WriteLine($"Leisten auf dem Riemen: {count} Lagen geprüft, größte Abweichung vom Sollabstand {worst:0.000} Pixel");
    }

    /// <summary>
    /// Auf dem Waagerechten laufen die Leisten gleichmäßig um (Rolle allein, Bahn aus Rollen und Bändern): in jeder Stellung gleich viele, im Abstand der Teilung auf dem Umlauf (am Bogen etwas enger, weil dort
    /// der Weg ums Rad kürzer ist), und beim Weiterdrehen wandert jede um den Weg des Riemens, ohne Sprung beim Übergang von der Geraden zum Bogen und zurück.
    /// </summary>
    [Test]
    public static void CleatsRunAroundTheDrumWithoutJumps()
    {
        double worstGap = 0, worstStep = 0;
        string worstAt = "";
        foreach (var pattern in new[] { "R", "RR", "RBR", "RBBBR" })
        {
            var lane = new Lane(pattern);
            int n0 = -1;
            List<double>? prev = null;
            const int steps = 80;
            for (int i = 0; i <= steps * 3; i++)
            {
                var us = lane.Positions(Phase(i / (double)steps));
                if (n0 < 0) n0 = us.Count;
                Assert.True(us.Count == n0, $"{pattern}: Stellung {i}: {us.Count} Leisten statt {n0} (eine ist aufgetaucht oder verschwunden)");
                for (int k = 0; k < us.Count; k++)
                {
                    double gap = (us[(k + 1) % us.Count] - us[k] + lane.Total) % lane.Total;
                    worstGap = System.Math.Max(worstGap, System.Math.Abs(gap - Belt.CleatPitch));
                    Assert.True(gap > 3.8 && gap < 4.2, $"{pattern}: Stellung {i}: Abstand {gap:0.00} auf dem Umlauf (Teilung 4)");
                }
                if (prev != null)
                    for (int k = 0; k < us.Count; k++)
                    {
                        double best = double.MaxValue;
                        foreach (double p in prev)
                        {
                            double d = (us[k] - p + lane.Total) % lane.Total;
                            best = System.Math.Min(best, d > lane.Total / 2 ? lane.Total - d : d);
                        }
                        if (System.Math.Abs(best - Belt.CleatPitch / steps) > worstStep) worstAt = $"{pattern} Stellung {i} Leiste bei u={us[k]:0.000} (Umlauf {lane.Total:0.000}), nächste vorige im Abstand {best:0.0000}";
                        worstStep = System.Math.Max(worstStep, System.Math.Abs(best - Belt.CleatPitch / steps));
                    }
                prev = us;
            }
        }
        Console.WriteLine($"Leisten um die Trommel: größte Abweichung des Abstands von der Teilung {worstGap:0.000} Pixel, größter Fehler eines Schritts {worstStep:0.000} Pixel");
        Assert.True(worstStep < 0.03, $"jede Leiste rückt gleichmäßig weiter (Fehler {worstStep:0.000} Pixel je Schritt, {worstAt})");
    }

    /// <summary>
    /// Mit Schrägen und Ausrundungen sind die Teilungen verschieden (4 Pixel waagerecht, 3,77 auf der Schräge, damit die Zellen nahtlos aneinander passen), aber alle Stücke springen im selben Takt:
    /// die Leisten laufen überall um, es klafft nirgends eine Lücke, und in keiner Stellung taucht eine Leiste auf oder verschwindet (die Zahl bleibt gleich).
    /// </summary>
    [Test]
    public static void CleatsOnSlopesAndFilletsHaveNoGaps()
    {
        foreach (var pattern in new[] { "RUUR", "RDDR", "RUURBBRDDR", "RUDR", "RDUR", "RUUDDR", "RDDUUR", "RUUUDDDR" })
        {
            var lane = new Lane(pattern);
            double worstGap = 0, shortest = 99;
            int min = int.MaxValue, max = 0;
            for (int i = 0; i < 600; i++)
            {
                var us = lane.Positions((float)(i * 0.0173));
                min = System.Math.Min(min, us.Count);
                max = System.Math.Max(max, us.Count);
                for (int k = 0; k < us.Count; k++)
                {
                    double gap = (us[(k + 1) % us.Count] - us[k] + lane.Total) % lane.Total;
                    worstGap = System.Math.Max(worstGap, gap);
                    shortest = System.Math.Min(shortest, gap);
                }
            }
            Console.WriteLine($"{pattern}: Leisten {min} bis {max}, Abstände {shortest:0.00} bis {worstGap:0.00} Pixel");
            Assert.True(worstGap < 4.4 && shortest > 3.0 && max == min, $"{pattern}: Abstände {shortest:0.00} bis {worstGap:0.00} Pixel, Leisten {min} bis {max}");
        }
    }
}
