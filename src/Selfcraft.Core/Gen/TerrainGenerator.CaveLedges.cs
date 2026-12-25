using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Felsabsätze in Höhlen. Wo das Netz der Gänge steil abwärts führt, stand man früher vor Röhren von bis zu 65 Blöcken Tiefe; jetzt bleibt
/// alle paar Blöcke abwechselnd an der einen und an der anderen Wand ein Sims stehen, wie in den Schächten.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Abstand der Absätze in steilen Gängen. Jeder zweite liegt an derselben Wand: wer abstürzt, fällt höchstens an einem vorbei.</summary>
    public const int TunnelLedge = 5;

    /// <summary>So viel Luft muss über und unter einem Absatz frei sein, und so hoch muss der Hohlraum an dieser Stelle mindestens sein.</summary>
    private const int LedgeRoom = 2, LedgeRun = 10;

    /// <summary>So weit sind die Absätze hier verschoben: über einige Blöcke hinweg wandern sie auf und ab, statt in der ganzen Welt auf denselben Höhen zu liegen.</summary>
    private int LedgeShift(int x, int z) => 40 + (int)Round(9 * _cave2.Noise(x / 37.0 + 5.3, 3.9, z / 37.0 - 8.1));

    /// <summary>
    /// Läge an dieser Stelle eines Gangs ein Absatz? Das erste Rauschfeld ist in der Mitte des Gangs null, also teilt sein Vorzeichen den
    /// Querschnitt in zwei Hälften, die beide an einer Wand hängen; gerade und ungerade Absätze nehmen je eine. Hat der schräge Gang die
    /// Seite gewechselt, seit der vorige Absatz (darüber) an der Reihe war, zählt die Stelle auch, sonst fiele man an beiden vorbei.
    /// </summary>
    private static bool OnLedgeSide(ReadOnlySpan<float> field, int column, float fx, float fz, int k, float wide, int step)
    {
        float past = 0.5f * (wide - TunnelNarrow); // in weiten Gängen reicht der Absatz über die Mitte hinaus
        if ((step & 1) == 0) past = -past;
        float here = AlongColumn(field, column, fx, fz, k);
        if ((step & 1) == 0 ? here >= past : here <= past) return true;
        if (k + TunnelLedge >= CaveFields.Height) return false;
        float above = AlongColumn(field, column, fx, fz, k + TunnelLedge);
        return (step & 1) == 0 ? above > 0 : above < 0;
    }

    /// <summary>Ein Rauschfeld der Gänge in Höhe <paramref name="k"/> zwischen den Stützstellen; <paramref name="column"/>: Ecke der Säule in der untersten Schicht.</summary>
    private static float AlongColumn(ReadOnlySpan<float> field, int column, float fx, float fz, int k)
    {
        const int n = S / CaveStep + 1;
        int low = column + k / CaveStep * n * n;
        float fy = k % CaveStep / (float)CaveStep;
        float v = Layer(field, low, fx, fz);
        return fy == 0 ? v : v + (Layer(field, low + n * n, fx, fz) - v) * fy;

        static float Layer(ReadOnlySpan<float> f, int i, float fx, float fz)
        {
            float near = f[i] + (f[i + 1] - f[i]) * fx, far = f[i + n] + (f[i + n + 1] - f[i + n]) * fx;
            return near + (far - near) * fz;
        }
    }

    /// <summary>
    /// Entscheidet, welche Absätze stehen bleiben: nur wo in der Säule viel Luft übereinander liegt. Dazu reicht der Blick
    /// <see cref="LedgeRun"/> − <see cref="LedgeRoom"/> Blöcke weit, so kommt in zwei Chunks übereinander dasselbe heraus.
    /// </summary>
    private static void KeepLedges(CaveFields caves)
    {
        const int sight = LedgeRun - LedgeRoom, layer = S * S;
        var kind = caves.Kind;
        int kept = 0;
        for (int n = 0; n < caves.Ledges.Count; n++)
        {
            int i = caves.Ledges[n];
            if (kind[i] != Hollow.Ledge) continue; // hier ist eine Halle, ein Schacht oder ein Weg
            int up = 0, down = 0;
            while (up < sight && i + (up + 1) * layer < kind.Length && kind[i + (up + 1) * layer] is Hollow.Air or Hollow.Ledge) up++;
            while (down < sight && i - (down + 1) * layer >= 0 && kind[i - (down + 1) * layer] is Hollow.Air or Hollow.Ledge) down++;
            if (up >= LedgeRoom && down >= LedgeRoom && up + down + 1 >= LedgeRun) caves.Ledges[kept++] = i;
            else kind[i] = Hollow.Air;
        }
        // erst jetzt eintragen, damit jede Stelle den unberührten Hohlraum gesehen hat
        for (int n = 0; n < kept; n++) kind[caves.Ledges[n]] = Hollow.None;
    }

    // ---------------- Hallen ----------------

    /// <summary>Ein Schuttkegel (Mitte und Höhe seiner Spitze), der mit einem Block je Block abfällt: hinauf und hinunter geht man ihn.</summary>
    private readonly record struct HallRubble(double X, double Z, double Top);

    /// <summary>So weit unter einer Öffnung in der Hallendecke liegt die Spitze des Schutts höchstens: tiefer fällt dort niemand.</summary>
    private const int RubbleBelow = 8;

    /// <summary>
    /// Sucht die Stellen, an denen ein Gang, ein Schacht oder eine zweite Halle hoch oben in die Decke einer Halle bricht, und legt Schutt
    /// darunter. Abgesucht wird nur die Decke, die höher liegt als ein erlaubter Sturz; in Seen fällt man weich, dort bleibt alles.
    /// </summary>
    private HallRubble[] RubbleIn(Hall h)
    {
        var found = new List<HallRubble>();
        double least = h.Floor + RubbleBelow - TunnelLedge; // der Boden selbst liegt bis zu drei Blöcke tiefer
        if (h.Lobes.Max(l => l.Y + l.Up) < least) return [];
        var shafts = new List<CaveShaft>();
        var halls = HallsIn(h.Box.X0, h.Box.Y0, h.Box.Z0, h.Box.X1, h.Box.Y1, h.Box.Z1);
        int layer = FloorDiv((int)h.Floor - HallBottom, HallLayer);
        for (int cz = FloorDiv(h.Box.Z0 - 14, HallCell); cz <= FloorDiv(h.Box.Z1 + 14, HallCell); cz++)
        for (int cx = FloorDiv(h.Box.X0 - 14, HallCell); cx <= FloorDiv(h.Box.X1 + 14, HallCell); cx++)
        for (int l = Max(0, layer); l <= layer + 2; l++)
            foreach (var s in LinksAt(cx, l, cz).Shafts)
                if (s.Box.Touches(h.Box.X0, (int)least, h.Box.Z0, h.Box.X1, h.Box.Y1, h.Box.Z1)) shafts.Add(s);

        for (int bz = h.Box.Z0; bz <= h.Box.Z1; bz += 3)
        for (int bx = h.Box.X0; bx <= h.Box.X1; bx += 3)
        {
            double x = bx + 0.5, z = bz + 0.5;
            var (wx, wz) = HallWarp(h, x, z);
            double top = h.Ceiling(wx, wz);
            if (top < least || MouthAt(h, x, top, z, shafts, halls) is not { } foot) continue;
            double floor = HallFloor(h, x, z);
            if (foot - RubbleBelow > floor && floor > h.Water) found.Add(new HallRubble(x, z, foot - RubbleBelow));
        }
        // Dicht beieinander liegende Kegel fast gleicher Höhe ersetzt der höhere
        found.Sort((a, b) => a.Top != b.Top ? b.Top.CompareTo(a.Top) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
        var kept = new List<HallRubble>();
        foreach (var r in found)
            if (!kept.Exists(k => k.Top - Sqrt((k.X - r.X) * (k.X - r.X) + (k.Z - r.Z) * (k.Z - r.Z)) > r.Top - 2.1)) kept.Add(r);
        return [.. kept];
    }

    /// <summary>Oberkante des Schutts in dieser Säule, −∞ wo keiner liegt.</summary>
    private double RubbleAt(Hall h, double x, double z)
    {
        double top = double.NegativeInfinity;
        foreach (var r in h.Rubble ??= RubbleIn(h)) top = Max(top, r.Top - Sqrt((x - r.X) * (x - r.X) + (z - r.Z) * (z - r.Z)));
        return top < h.Floor - 10 ? double.NegativeInfinity : top + 0.7 * _cave1.Noise(x / 4, h.Floor * 0.37, z / 4);
    }

    /// <summary>
    /// Legt vor den Hallen das Gestein ihrer Schuttkegel zurück: wo ein Gang steil durch die ganze Halle führt, läge sonst unter dem Schutt
    /// schon wieder Luft.
    /// </summary>
    private void PaveRubble(CaveFields caves, Hall h, int x0, int y0, int z0)
    {
        if ((h.Rubble ??= RubbleIn(h)).Length == 0) return;
        for (int lz = Max(0, h.Box.Z0 - z0); lz <= Min(S - 1, h.Box.Z1 - z0); lz++)
        for (int lx = Max(0, h.Box.X0 - x0); lx <= Min(S - 1, h.Box.X1 - x0); lx++)
        {
            double x = x0 + lx + 0.5, z = z0 + lz + 0.5, top = RubbleAt(h, x, z);
            if (double.IsInfinity(top)) continue;
            var (wx, wz) = HallWarp(h, x, z);
            double floor = HallFloor(h, x, z);
            if (top <= floor - 4 || floor <= h.Water || h.Shape(wx, h.Floor + 1.5, wz) > HallRough) continue;
            for (int k = Max(0, (int)floor - 3 - y0); k < Min(CaveFields.Height, Ceiling(Max(top, floor)) - y0); k++) caves.Kind[CaveFields.At(lx, k, lz)] = Hollow.None;
        }
    }

    /// <summary>Öffnet sich die Decke der Halle hier in einen anderen Hohlraum? Dann die Höhe, in der man an seinem Rand steht.</summary>
    private double? MouthAt(Hall h, double x, double top, double z, List<CaveShaft> shafts, List<Hall> halls)
    {
        foreach (var s in shafts)
        {
            if (top < s.Bottom || top > s.Top + 2) continue;
            var (mx, mz) = s.Middle((int)top);
            if ((x - mx) * (x - mx) + (z - mz) * (z - mz) < (s.R + 1) * (s.R + 1)) return top;
        }
        foreach (var other in halls)
        {
            if (SameHall(other, h) || top < other.Floor - 2) continue;
            var (wx, wz) = HallWarp(other, x, z);
            if (other.Shape(wx, top + 1, wz) < 1) return top;
        }
        for (int d = 4; d >= -2; d -= 3)
        {
            if (!InTunnel(x, top + d, z)) continue;
            // Der Gang liefe in der Halle weiter: so tief unter der Decke läge dort sein Boden. Führt er steil hinab, steht man oben am Rand
            int down = 0, up = 0;
            while (down < LedgeRun && InTunnel(x, top + d - down - 1, z)) down++;
            while (up < LedgeRun && InTunnel(x, top + d + up + 1, z)) up++;
            return up + down + 1 < LedgeRun - 2 ? Min(top, top + d - down) : top + Clamp(d + up, 0, TunnelLedge);
        }
        return null;
    }

    /// <summary>Dieselbe Halle, auch wenn sie inzwischen neu gerechnet wurde.</summary>
    private static bool SameHall(Hall a, Hall? b) => b is not null && a.X == b.X && a.Z == b.Z && a.Floor == b.Floor;

    /// <summary>Verläuft hier ein Gang (ohne die Rauheit seiner Wände)?</summary>
    private bool InTunnel(double x, double y, double z) =>
        Abs(FirstTunnelField(x, y, z)) is var a && a < TunnelWide * 1.4 && Abs(SecondTunnelField(x, y, z)) is var b && b < TunnelWide * 1.4
        && Max(a, b) < 1.4 * WidthOf(TunnelRegion(x, y, z));

    /// <summary>Liegt diese Säule auf einem der Schuttkegel?</summary>
    private static bool OnRubble(Hall h, int x, int z)
    {
        foreach (var r in h.Rubble ?? [])
        {
            double dx = x + 0.5 - r.X, dz = z + 0.5 - r.Z, reach = r.Top - h.Floor;
            if (dx * dx + dz * dz < reach * reach) return true;
        }
        return false;
    }

    // ---------------- Schächte ----------------

    /// <summary>Mündet hoch über dieser Stelle ein Gang in die Halle? Ein Schacht darunter verlängerte den Sturz.</summary>
    private bool TunnelAbove(in CaveSpot top)
    {
        for (int up = 2; up <= 14; up += 3)
            if (InTunnel(top.X, top.Y + up, top.Z)) return true;
        return false;
    }

    /// <summary>Führt ein Schacht an dieser Stelle durch eine Halle, außer durch die, von der er ausgeht?</summary>
    private bool CrossesHall(in CaveSpot p, Hall? from)
    {
        int x = (int)Floor(p.X), y = (int)Floor(p.Y), z = (int)Floor(p.Z);
        foreach (var h in HallsIn(x - 4, y - 1, z - 4, x + 4, y + 1, z + 4))
        {
            if (SameHall(h, from)) continue;
            var (wx, wz) = HallWarp(h, p.X, p.Z);
            if (h.Shape(wx, p.Y, wz) < 3) return true;
        }
        return false;
    }

    /// <summary>Kreuzen sich zwei Schächte, bleiben die Absätze beider stehen.</summary>
    private static bool LedgeOfAnother(List<CaveShaft> shafts, in CaveShaft own, int x, int y, int z, double wobble)
    {
        foreach (var s in shafts)
            if (y <= s.Top && y >= s.Bottom && s != own && s.At(x, y, z, wobble) == 2) return true;
        return false;
    }
}
