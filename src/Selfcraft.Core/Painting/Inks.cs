namespace Selfcraft.Core.Painting;

/// <summary>Was mit Pinsel, Feder und Brenneisen auf Papier und Schilder kommt: Farbstreifen hinter Zeilen, Tintenstriche, das Brett zum Beschriften, der gerundete Bohrkern.</summary>
public static class Inks
{
    /// <summary>
    /// Breiter Pinselzug hinter einer Zeile. Er deckt bis auf ein paar trockene Fasern; oben und unten ist er ungleich, links setzt der Pinsel an, rechts läuft er in Strähnen aus.
    /// </summary>
    public static Sheet Wash(int w, int h, Stuff paint, int tone, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 37 + h * 101));
        int[] top = Shore(w, d), bottom = Shore(w, d);
        for (int y = 0; y < h; y++)
        {
            int from = d.Range(0, 3), to = w - (d.Chance(35) ? d.Range(0, 3) : d.Range(2, 3 + w / 9)), hole = from + d.Range(20, 90), until = 0, by = 0, turn = 0;
            for (int x = from; x < to; x++)
            {
                if (x >= turn) (turn, by) = (x + d.Range(14, 60), d.Chance(14) ? 1 : 0);
                if (x == hole) (until, hole) = (x + d.Range(2, 9), x + d.Range(26, 150));
                if (y < top[x] || y >= h - bottom[x] || x < until) continue;
                s.Put(x, y, paint, tone + by);
            }
        }
        return s;
    }

    /// <summary>Die gewählte Zeile einer Liste: ein blank geriebenes Brett, mit Ocker unterstrichen. Dunkle Fasern hat es keine, sie sähen aus, als wäre die Schrift durchgestrichen.</summary>
    public static Sheet Row(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 61 + h * 7));
        Boards.Plank(s, 0, 0, w, h - 1, new Timber(Stuff.RubbedWood, 8, Rough: 2, Grain: 14, Knots: 0, Quiet: true), d);
        for (int x = 1, turn = 0, low = 0; x < w - 2 && h > 5; x++)
        {
            if (x >= turn) (turn, low) = (x + d.Range(12, 50), d.Chance(30) ? 1 : 0);
            if (s.Has(x, h - 4 + low)) s.Put(x, h - 4 + low, Stuff.Ochre, 7);
            if (s.Has(x, h - 3 + low)) s.Put(x, h - 3 + low, Stuff.Ochre, 5);
        }
        s.Cast(8, 1);
        return s;
    }

    /// <summary>Oberer oder unterer Rand eines Pinselzugs: lange gerade Stücke, dazwischen einen Bildpunkt schmaler.</summary>
    private static int[] Shore(int length, Dice d)
    {
        var cut = new int[length];
        for (int a = 0, at = 0; a < length; at = at == 0 && d.Chance(55) ? 1 : 0)
            for (int run = d.Range(5, 26); run > 0 && a < length; run--, a++) cut[a] = at;
        return cut;
    }

    /// <summary>Waagerechter Federstrich: mal einen, mal zwei Bildpunkte stark, er zittert ein wenig und läuft trocken aus.</summary>
    public static Sheet Line(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 7 + 5));
        for (int x = d.Range(0, 2), y = h / 2, turn = 0, thick = 1, dry = 0, end = w - d.Range(0, 3); x < end; x++)
        {
            if (x >= turn) (turn, y, thick) = (x + d.Range(12, 46), System.Math.Clamp(y + d.Range(-1, 1), 0, System.Math.Max(0, h - 2)), d.Chance(38) ? 2 : 1);
            if (x > end - w / 6 && x >= dry && d.Chance(9)) dry = x + d.Range(2, 5); // zum Ende hin setzt die Feder aus
            if (x < dry) continue;
            s.Put(x, y, Stuff.Wood, 3);
            if (thick > 1) s.Put(x, y + 1, Stuff.Wood, 4);
        }
        return s;
    }

    /// <summary>Kleine Pfeilspitze, freihändig ausgemalt; <paramref name="way"/> 0: nach unten, 1: nach rechts, 2: nach links.</summary>
    public static Sheet Wedge(int way, Stuff paint, int tone)
    {
        const int wide = 7, high = 4;
        var s = way == 0 ? new Sheet(wide + 1, high + 1) : new Sheet(high + 1, wide + 1);
        for (int b = 0; b < high; b++)
        for (int a = b; a < wide - b; a++)
        {
            var (x, y) = way switch { 0 => (a, b), 1 => (b, a), _ => (high - 1 - b, a) };
            s.Put(x, y, paint, tone - (b == 0 || a > wide / 2 + 1 ? 1 : 0));
        }
        s.Cast(8, 1);
        return s;
    }

    /// <summary>Kreuz aus zwei Pinselstrichen: ein Textfeld leeren.</summary>
    public static Sheet Cross()
    {
        const int n = 7;
        var s = new Sheet(n + 1, n + 1);
        for (int k = 0; k < n; k++)
        {
            s.Put(n - 1 - k, k, Stuff.Paper, 8);
            if (k is > 0 and < n - 1) s.Put(n - k, k, Stuff.Paper, 7);
        }
        for (int k = 0; k < n; k++)
        {
            s.Put(k, k, Stuff.Paper, 10);
            if (k is > 0 and < n - 1) s.Put(k - 1, k, Stuff.Paper, 9);
        }
        return s;
    }

    /// <summary>Maßstab: vier Stücke, abwechselnd Tinte und Papier, mit der Feder umrandet, darum ein heller Saum.</summary>
    public static Sheet Ruler(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int edge = System.Math.Min(System.Math.Min(x, w - 1 - x), System.Math.Min(y, h - 1 - y)), part = (x - 1) * 4 / System.Math.Max(1, w - 2);
            if (edge == 0) s.Put(x, y, Stuff.Paper, 11);
            else if (edge == 1 || part % 2 == 0) s.Put(x, y, Stuff.Wood, 2);
            else s.Put(x, y, Stuff.Paper, y == 2 ? 11 : 10);
        }
        var d = new Dice(seed ^ (uint)w);
        for (int k = 0; k < 3; k++) s.Put(d.Range(2, System.Math.Max(2, w - 3)), h - 2, Stuff.Wood, 4);
        return s;
    }

    // ---------------- Schild ----------------

    /// <summary>So weit reicht das Brett eines Schilds über sein Rechteck hinaus.</summary>
    public const int BoardOver = 4;

    /// <summary>Ein Schild zum Beschriften wie das in der Welt: zwei helle Dielen, nicht ganz gleich lang, mit eingebranntem Rand und vier Nägeln.</summary>
    public static Sheet Board(int w, int h, uint seed)
    {
        const int o = BoardOver;
        var s = new Sheet(w + 2 * o, h + 2 * o);
        var d = new Dice(seed ^ (uint)(w * 31 + h * 17));
        int upper = h / 2 + d.Range(0, 3), shift = d.Range(1, 3);
        var look = new Timber(Stuff.GreyWood, 10, Rough: 4, Grain: 34, Knots: 45, Calm: true);
        Boards.Plank(s, 0, 1, s.W - 4 + shift, upper + 2, look, d);
        Boards.Plank(s, shift, upper + 3, s.W - shift - 1, h - upper + 3, look, d);
        s.Outline();
        if (w > 30 && h > 20)
        {
            Scorch(s, o + 5, o + 4, w - 10, h - 8, d);
            foreach (int x in (ReadOnlySpan<int>)[o + 1, o + w - 3])
            foreach (int y in (ReadOnlySpan<int>)[o + h / 5, o + h - h / 5]) Boards.Nail(s, x, y, d);
        }
        s.Cast(9, 3);
        return s;
    }

    /// <summary>Mit dem Brenneisen um ein Rechteck gezogen; daneben ist das Holz angesengt.</summary>
    private static void Scorch(Sheet s, int x, int y, int w, int h, Dice d)
    {
        for (int side = 0; side < 4; side++)
        {
            bool flat = side < 2;
            for (int a = 0, turn = 0, off = 0, run = flat ? w : h; a < run; a++)
            {
                if (a >= turn) (turn, off) = (a + d.Range(9, 40), d.Chance(35) ? 1 : 0);
                int c = side % 2 == 0 ? off : (flat ? h : w) - 1 - off, px = x + (flat ? a : c), py = y + (flat ? c : a);
                if (!s.Has(px, py)) continue;
                s.Put(px, py, Stuff.Wood, d.Chance(20) ? 3 : 2);
                s.Shade(px + (flat ? 0 : 1), py + (flat ? 1 : 0), d.Chance(55) ? -3 : -2);
                s.Shade(px - (flat ? 0 : 1), py - (flat ? 1 : 0), -1);
            }
        }
    }

    /// <summary>Zeile auf dem Schild: ein angerissener Strich am unteren Rand, unter der, in der man gerade schreibt, ein Strich mit Ocker.</summary>
    public static Sheet Rule(int w, int h, bool chosen, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 11 + h));
        for (int x = d.Range(0, 3), y = h - 2, turn = 0, end = w - d.Range(0, 4); x < end; x++)
        {
            if (x >= turn) (turn, y) = (x + d.Range(10, 40), h - 2 - d.Range(0, 1));
            if (chosen)
            {
                s.Put(x, y - 1, Stuff.Ochre, 7);
                s.Put(x, y, Stuff.Ochre, 5);
                if (d.Chance(80)) s.Put(x, y + 1, Stuff.Ochre, 4);
            }
            else if (!d.Chance(12)) s.Put(x, y, Stuff.GreyWood, 5);
        }
        return s;
    }

    // ---------------- Bohrkern ----------------

    /// <summary>
    /// Rundung eines Bohrkerns, durchsichtig über die Kacheln zu legen: zu den Rändern in Stufen dunkler, jede Reihe ein wenig anders, dazu die Riefen des Bohrers.
    /// </summary>
    public static Sheet Round(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 13 + h * 7));
        for (int y = 0, off = 0; y < h; y++)
        {
            if (d.Chance(30)) off = d.Range(-1, 1);
            int groove = d.Chance(16) ? 1 : 0;
            for (int x = 0; x < w; x++)
            {
                double u = (x + off + 0.5) / w * 2 - 1, dark = System.Math.Pow(System.Math.Abs(u + 0.12), 2.4) * 11;
                s.Dim(x, y, System.Math.Min(12, (int)dark + groove + (y == h - 1 ? 6 : 0))); // unten die Bruchkante
            }
        }
        return s;
    }
}
