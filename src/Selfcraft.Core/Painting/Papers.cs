namespace Selfcraft.Core.Painting;

/// <summary>Pergament: gerissener Rand, dunkle Ecken, Flecken und Knicke. Zur Mitte hin wird das Blatt ruhig, denn dort steht der Text.</summary>
public static class Papers
{
    /// <summary>So weit reicht das Blatt über sein Rechteck hinaus.</summary>
    public const int Over = 3;

    /// <param name="card">Kleines Blatt, das auf einem anderen liegt: etwas dunkler, ohne Knicke.</param>
    public static Sheet Parchment(int w, int h, bool card, uint seed)
    {
        var s = new Sheet(w + 2 * Over, h + 2 * Over);
        var d = new Dice(seed ^ (uint)(w * 131 + h * 57 + (card ? 1 : 0)));
        int wide = s.W - 2, high = s.H - 2, tone = card ? 8 : 9; // rechts und unten bleibt Platz für den Schatten
        int[] left = Side(high, d), right = Side(high, d), top = Side(wide, d), bottom = Side(wide, d);
        int tears = System.Math.Max(card ? 1 : 2, (wide + high) / 90);
        for (int k = 0; k < tears; k++) Tear(d.Below(4) switch { 0 => left, 1 => right, 2 => top, _ => bottom }, d);
        int[] dirtL = Dirt(high, d), dirtR = Dirt(high, d), dirtT = Dirt(wide, d), dirtB = Dirt(wide, d);
        int fold = !card && System.Math.Min(wide, high) > 40 && d.Chance(60) ? d.Range(6, 10) : 0; // Eselsohr unten rechts

        // Die Mitte ist überall gleich und wird am Stück gefüllt, nur der Rand wird Punkt für Punkt gerechnet
        const int rim = 9;
        int first = top.Max() + rim, last = high - 1 - bottom.Max() - rim;
        for (int y = 0; y < high; y++)
        for (int x = 0; x < wide; x++)
        {
            int until = wide - right[y] - rim;
            if (x == left[y] + rim && y >= first && y <= last && until > x)
            {
                Array.Fill(s.What, Stuff.Paper, y * s.W + x, until - x);
                Array.Fill(s.Tone, (sbyte)tone, y * s.W + x, until - x);
                x = until;
            }
            int l = x - left[y], r = wide - 1 - right[y] - x, t = y - top[x], b = high - 1 - bottom[x] - y;
            int edge = System.Math.Min(System.Math.Min(l, r), System.Math.Min(t, b));
            if (edge < 0 || fold > 0 && wide - 1 - x + (high - 1 - y) < fold + 2) continue;
            int at = tone;
            if (edge < rim)
            {
                int dirt = l == edge ? dirtL[y] : r == edge ? dirtR[y] : t == edge ? dirtT[x] : dirtB[x];
                at = edge == 0 ? tone - 5 : edge == 1 ? tone - 3 : edge < dirt / 2 ? tone - 2 : edge < dirt ? tone - 1 : tone;
            }
            s.Put(x, y, Stuff.Paper, at);
        }

        // Ecken dunkler, mit ausgefranstem Rand
        int reach = System.Math.Min(26, System.Math.Min(wide, high) / 3);
        foreach (int cx in (ReadOnlySpan<int>)[0, wide - 1])
        foreach (int cy in (ReadOnlySpan<int>)[0, high - 1])
            for (int k = 0, n = reach / 3 + 2; k < n; k++)
            {
                int far = d.Below(reach), out1 = d.Below(System.Math.Max(1, reach - far));
                Blot(cx == 0 ? far : cx - far, cy == 0 ? out1 : cy - out1, d.Range(2, 5), tone - 3);
            }

        // Wolken: große, sehr blasse Flecken, auch in der Mitte
        for (int k = wide * high / 3200 + 1; k > 0; k--) Cloud(d.Below(wide), d.Below(high), d.Range(5, 18), d.Chance(70) ? -1 : 1);
        // Wasserflecken am Rand
        for (int k = card ? 1 : 2 + wide * high / 40000; k > 0; k--)
        {
            bool flat = d.Chance(wide * 100 / (wide + high));
            int x = flat ? d.Below(wide) : d.Chance(50) ? d.Range(0, 8) : wide - 1 - d.Range(0, 8), y = flat ? d.Chance(50) ? d.Range(0, 6) : high - 1 - d.Range(0, 6) : d.Below(high);
            Ring(x, y, d.Range(6, 12));
        }
        // Pflanzenfasern
        for (int k = wide * high / 210; k > 0; k--)
        {
            int x = d.Below(wide), y = d.Below(high), run = d.Range(1, 4), by = d.Chance(75) ? -1 : 1;
            for (int j = 0; j < run; j++) Soft(x + j, y + (j > 2 ? 1 : 0), by);
        }
        if (!card)
        {
            if (wide > 60) Crease(false, wide * d.Range(38, 62) / 100);
            if (high > 60) Crease(true, high * d.Range(40, 60) / 100);
        }
        if (fold > 0) Dogear();
        s.Cast(7, 2);
        return s;

        // Nie heller oder dunkler als eine Stufe neben dem Grundton, sonst stört es die Schrift
        void Soft(int x, int y, int by)
        {
            if (!s.Has(x, y)) return;
            int i = y * s.W + x, now = s.Tone[i];
            if (now + by < tone - 1 && now >= tone - 1 || now + by > tone + 1) return;
            s.Tone[i] = (sbyte)(now + by);
        }

        void Blot(int cx, int cy, int r, int least)
        {
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r && s.Has(cx + x, cy + y) && s.Tone[(cy + y) * s.W + cx + x] > least) s.Shade(cx + x, cy + y, -1);
        }

        void Cloud(int cx, int cy, int r, int by)
        {
            // Flecken aus fünf flachen Kreisen mit ausgefranstem Rand; jeder Punkt zählt nur einmal
            Span<(int X, int Y, int R)> part = stackalloc (int, int, int)[5], here = stackalloc (int, int, int)[5];
            for (int k = 0; k < 5; k++) part[k] = (cx + d.Range(-r, r), cy + d.Range(-r / 2, r / 2), d.Range(r / 2, r));
            for (int y = cy - r - 2; y <= cy + r + 2; y++)
            {
                int many = 0, from = cx + 2 * r, to = cx - 2 * r;
                foreach (var p in part)
                {
                    int room = p.R * p.R - (y - p.Y) * (y - p.Y) * 3; // so viel bleibt in dieser Reihe für den Abstand nach links und rechts
                    if (room < 0) continue;
                    here[many++] = (p.X, room, p.R * p.R);
                    (from, to) = (System.Math.Min(from, p.X - p.R), System.Math.Max(to, p.X + p.R));
                }
                for (int x = from; x <= to; x++)
                    for (int k = 0; k < many; k++)
                    {
                        var (px, room, all) = here[k];
                        int left = room - (x - px) * (x - px);
                        if (left >= 0 && left * 100 >= all * d.Range(0, 65)) { Soft(x, y, by); break; }
                    }
            }
        }

        void Ring(int cx, int cy, int r)
        {
            double wob = d.Unit() * 6;
            for (int y = -r - 2; y <= r + 2; y++)
            for (int x = -r - 2; x <= r + 2; x++)
            {
                if (!s.Has(cx + x, cy + y)) continue;
                double a = System.Math.Atan2(y, x), far = System.Math.Sqrt(x * x + y * y), at = r + System.Math.Sin(a * 3 + wob) * 1.4 + System.Math.Sin(a * 5 + wob * 2);
                if (far < at - 1.2) Soft(cx + x, cy + y, -1);
                else if (far < at && System.Math.Sin(a * 2 + wob) > -0.55) s.Shade(cx + x, cy + y, -2);
            }
        }

        void Crease(bool flat, int at)
        {
            int length = flat ? wide : high;
            for (int a = 0, turn = 0, mode = 1; a < length; a++)
            {
                if (a >= turn) (turn, mode) = (a + d.Range(4, 26), d.Chance(72) ? 1 : 0);
                if (d.Below(40) == 0) at += d.Chance(50) ? 1 : -1;
                int near = System.Math.Min(a, length - 1 - a);
                if (mode == 0 && near > 6) continue;
                s.Shade(flat ? a : at, flat ? at : a, near < 10 ? -2 : -1);
                s.Shade(flat ? a : at + 1, flat ? at + 1 : a, 1);
            }
        }

        void Dogear()
        {
            int x1 = wide - 1, y1 = high - 1;
            for (int y = 0; y <= fold; y++)
            for (int x = 0; x <= fold; x++)
            {
                int far = x + y; // Abstand vom Knick nach innen
                int px = x1 - fold + x, py = y1 - fold + y;
                if (far > fold + 1 || !s.Has(px, py)) continue;
                s.Put(px, py, Stuff.Paper, far >= fold ? tone - 1 : x == 0 || y == 0 ? tone - 5 : tone + 1);
            }
            for (int k = 0; k <= fold; k++)
            {
                s.Shade(x1 - fold - 1, y1 - fold + k, -2);
                s.Shade(x1 - fold + k, y1 - fold - 1, -2);
            }
        }
    }

    /// <summary>Gerissene Kante: in kleinen Schritten hin und her.</summary>
    private static int[] Side(int length, Dice d)
    {
        var cut = new int[length];
        int at = d.Range(0, 2), way = d.Chance(50) ? 1 : -1;
        for (int a = 0; a < length;)
        {
            // Ein Riss läuft schräg weiter, statt wie Zinnen hin und her zu springen: kurze Stufen, dazwischen längere Stücke
            int run = d.Chance(50) ? d.Range(1, 3) : d.Range(4, 14);
            for (int k = 0; k < run && a < length; k++, a++) cut[a] = at;
            if (run > 3 && d.Chance(60)) way = -way;
            if (at + way is < 0 or > 3) way = -way;
            at += way;
        }
        return cut;
    }

    /// <summary>Ein Einriss: schräge Kerbe.</summary>
    private static void Tear(int[] cut, Dice d)
    {
        int deep = d.Range(3, 6), wide = d.Range(2, 4), at = d.Range(cut.Length / 8, cut.Length - cut.Length / 8), way = d.Chance(50) ? 1 : -1;
        for (int k = 0; k < wide + deep / 2; k++)
        {
            int a = at + k * way;
            if ((uint)a < (uint)cut.Length) cut[a] = System.Math.Max(cut[a], k == 0 ? deep : deep - 1 - k * deep / (wide + deep / 2));
        }
    }

    /// <summary>Wie breit der schmutzige Saum an jeder Stelle ist.</summary>
    private static int[] Dirt(int length, Dice d)
    {
        var wide = new int[length];
        int at = d.Range(3, 6);
        for (int a = 0; a < length; a++)
        {
            if (d.Below(3) == 0) at = System.Math.Clamp(at + d.Range(-1, 1), 2, 8);
            wide[a] = at;
        }
        return wide;
    }
}
