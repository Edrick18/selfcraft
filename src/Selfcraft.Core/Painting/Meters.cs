namespace Selfcraft.Core.Painting;

/// <summary>Zustand eines Feuers.</summary>
public enum Fire : byte { Out, Embers, Burning }

/// <summary>
/// Was etwas anzeigt: Flamme, Dampf, Hitzeband, Kerben für Balken, Kontrolllampe, dazu die Pinselstriche auf dem Blatt des Steuerkastens und der Grund
/// hinter der Figur. Was sich füllt, wird einmal ganz gemalt; das Fenster zeigt davon nur das Stück, das gerade gilt.
/// </summary>
public static class Meters
{
    // ---------------- Feuer und Dampf ----------------

    /// <summary>
    /// Flamme über dem Brennstoff. Aus ist sie nur mit Kohle umrissen, in der Glut liegen darin ein paar rote Brocken; brennt sie, reicht sie bis
    /// <paramref name="high"/> (0 bis 1) des Umrisses hinauf.
    /// </summary>
    public static Sheet Flame(int w, int h, Fire state, uint seed, double high = 1)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 31 + h * 7));
        double bend = d.Unit() * 1.2, left = 0.56 + d.Unit() * 0.1, right = 0.68 + d.Unit() * 0.1;

        // Drei Zungen über demselben Fuß; kleinere Flammen sind dieselbe Form, zum Fuß hin zusammengezogen, in der Breite nur halb so stark
        bool In(int x, int y, double size, double slim = 0.5)
        {
            double u = ((x + 0.5) / w - 0.5) / (size + (1 - size) * slim), v = (h - y - 0.5) / h / size;
            return v is > 0 and < 1 && (Tongue(u, v, 0.02 + 0.09 * System.Math.Sin(v * 5 + bend), 0.35, 1) || Tongue(u, v, -0.26 - 0.1 * v, 0.2, left) || Tongue(u, v, 0.27 + 0.12 * v * v, 0.19, right));
        }

        static bool Tongue(double u, double v, double middle, double wide, double top)
        {
            double t = v / top;
            if (t >= 1) return false;
            return System.Math.Abs(u - middle) < wide * System.Math.Min(1, 0.55 + t * 3) * System.Math.Pow(1 - t, 0.75);
        }

        void Outline()
        {
            for (int y = 0, gap = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!In(x, y, 1)) continue;
                bool edge = !In(x - 1, y, 1) || !In(x + 1, y, 1) || !In(x, y - 1, 1) || !In(x, y + 1, 1);
                if (!edge || gap-- > 0) { s.Dim(x, y, 2); continue; }
                if (d.Chance(9)) gap = d.Range(1, 2);
                s.Put(x, y, Stuff.Wood, d.Range(1, 3));
            }
        }

        if (state != Fire.Burning || high < 1) Outline();
        if (state == Fire.Burning)
        {
            high = System.Math.Clamp(high, 0.2, 1);
            for (int y = 0; y < h; y++)
            {
                var row = new Dice(seed + (uint)y * 613);
                for (int x = 0, turn = 0, by = 0; x < w; x++)
                {
                    if (x >= turn) (turn, by) = (x + row.Range(2, 5), row.Range(-1, 1));
                    if (!In(x, y, high)) continue;
                    if (In(x, y, high * 0.3, 0.05)) s.Put(x, y, Stuff.Chalk, 10);
                    else if (In(x, y, high * 0.5, 0.1)) s.Put(x, y, Stuff.Ochre, 10 + by);
                    else if (In(x, y, high * 0.75, 0.3)) s.Put(x, y, Stuff.Ochre, 7 + by);
                    else if (!In(x - 1, y, high) || !In(x + 1, y, high) || !In(x, y - 1, high)) s.Put(x, y, Stuff.RedChalk, 4);
                    else s.Put(x, y, Stuff.RedChalk, 6 + by);
                }
            }
        }
        else if (state == Fire.Embers)
            for (int row = 1; row >= 0; row--) // hinten die obere Reihe
            for (int cx = w / 6 + row * w / 10; cx < w - w / 6 - row * w / 10; cx += d.Range(3, 5))
            {
                int r = d.Range(1, 2), cy = h - 2 - row * 3 - d.Below(2);
                for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > r * r + 1) continue;
                    if (y == -r) s.Put(cx + x, cy + y, d.Chance(60) ? Stuff.Ochre : Stuff.RedChalk, 7);
                    else s.Put(cx + x, cy + y, y == r ? Stuff.Wood : Stuff.RedChalk, y == r ? 1 : d.Range(4, 6));
                }
            }
        return s;
    }

    /// <summary>Dampfwolke: mit Kreide gemalt, darunter drei Schwaden. Kommt kein Dampf, ist sie nur umrissen.</summary>
    public static Sheet Steam(int w, int h, bool on, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 37 + h * 3));
        double deep = h * 0.62;
        Span<(double X, double Y, double R)> puff =
        [
            (w * 0.24, deep * 0.66, deep * 0.32), (w * (0.44 + d.Unit() * 0.06), deep * 0.42, deep * 0.41), (w * 0.7, deep * 0.5, deep * 0.35), (w * 0.84, deep * 0.72, deep * 0.25), (w * 0.5, deep * 0.72, deep * 0.27),
        ];
        var inside = new bool[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            foreach (var p in puff)
                if ((x + 0.5 - p.X) * (x + 0.5 - p.X) + (y + 0.5 - p.Y) * (y + 0.5 - p.Y) <= p.R * p.R) inside[y * w + x] = true;
        bool In(int x, int y) => (uint)x < (uint)w && (uint)y < (uint)h && inside[y * w + x];
        for (int y = 0, gap = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (!In(x, y)) continue;
            bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
            if (edge && gap-- <= 0)
            {
                s.Put(x, y, on ? Stuff.Iron : Stuff.Wood, on ? 3 : d.Range(1, 3));
                if (!on && d.Chance(9)) gap = d.Range(1, 2);
            }
            else if (!on) s.Dim(x, y, 2);
            else s.Put(x, y, Stuff.Chalk, (!In(x, y + 3) || !In(x + 2, y + 1) ? 7 : 10) + (d.Chance(12) ? -1 : 0));
        }
        if (on)
            for (int k = 0; k < 3; k++)
            {
                double at = w * (0.27 + k * 0.23), wave = d.Unit() * 6;
                for (int y = (int)deep + 2; y < h; y++)
                {
                    int x = (int)(at + System.Math.Sin(y * 0.9 + wave) * 1.6);
                    s.Put(x, y, Stuff.Iron, 6);
                    s.Put(x + 1, y, Stuff.Chalk, 8);
                }
            }
        return s;
    }

    // ---------------- Balken ----------------

    /// <summary>Wie Metall bei steigender Hitze glüht, als Reihe von Farben: von dunklem Rötel über Ocker bis fast weiß.</summary>
    private static readonly (double From, Stuff What, int Tone)[] Heats =
    [
        (0, Stuff.RedChalk, 4), (420, Stuff.RedChalk, 5), (600, Stuff.RedChalk, 6), (720, Stuff.RedChalk, 7), (830, Stuff.Ochre, 6), (930, Stuff.Ochre, 7), (1040, Stuff.Ochre, 8),
        (1160, Stuff.Ochre, 9), (1290, Stuff.Ochre, 10), (1420, Stuff.Ochre, 11), (1560, Stuff.Chalk, 10), (1720, Stuff.Chalk, 11),
    ];

    /// <summary>Das ganze Hitzeband von 0 bis <paramref name="hottest"/> °C. Eine Farbe geht in die nächste über, indem ihre Tupfer dichter werden, nicht mit einem Verlauf.</summary>
    public static Sheet Glow(int w, int h, double hottest, uint seed)
    {
        var s = new Sheet(w, h);
        for (int y = 0; y < h; y++)
        {
            var d = new Dice(seed + (uint)y * 977);
            for (int x = 0, turn = 0, luck = 0, by = 0; x < w; x++)
            {
                if (x >= turn) (turn, luck, by) = (x + d.Range(1, 5), d.Below(100), d.Chance(25) ? d.Range(-1, 1) : 0);
                double t = (x + 0.5) / w * hottest;
                int k = Heats.Length - 1;
                while (k > 0 && Heats[k].From > t) k--;
                // im letzten Drittel einer Stufe mischt sich die nächste hinein
                if (k + 1 < Heats.Length && (t - Heats[k].From) / (Heats[k + 1].From - Heats[k].From) * 150 - 50 > luck) k++;
                s.Put(x, y, Heats[k].What, Heats[k].Tone + by + (y == 0 ? 1 : y == h - 1 ? -2 : 0));
            }
        }
        return s;
    }

    /// <summary>Kreidestrich quer durch einen Balken: bis hierher muss er reichen. Die dunkle Kante hebt ihn von jeder Farbe ab.</summary>
    public static Sheet Need(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            bool rim = x == 0 || x == w - 1 || y == 0 || y == h - 1;
            if (rim && (x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue;
            s.Put(x, y, rim ? Stuff.Wood : Stuff.Chalk, rim ? 0 : d.Chance(20) ? 8 : 10);
        }
        return s;
    }

    /// <summary>Dunkle Kerbe unten im Feld, in der die Farbe für die Haltbarkeit liegt.</summary>
    public static Sheet Notch(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 3 + h));
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1) && h > 2) continue;
            s.Put(x, y, Stuff.Wood, y == h - 1 && d.Chance(60) ? 3 : 0);
        }
        return s;
    }

    /// <summary>Kontrolllampe: ein Glas in einem geschmiedeten Ring. Leuchtet sie, liegt um sie ein Schein. Das Glas ist Kreide, seine Farbe gibt das Fenster.</summary>
    /// <param name="glass">Nur das Glas oder nur den Ring.</param>
    public static Sheet Lamp(int w, int h, bool glass, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 7 + h));
        double cx = w / 2.0, cy = h / 2.0, r = System.Math.Min(w, h) / 2.0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double a = (x + 0.5 - cx) / r, b = (y + 0.5 - cy) / r, far = a * a + b * b;
            if (far > 1) continue;
            bool rim = far > 0.52;
            if (rim == glass) continue;
            if (rim) s.Put(x, y, Stuff.Iron, (a + b < -0.5 ? 8 : a + b > 0.6 ? 2 : 4) + (d.Chance(25) ? -1 : 0));
            else s.Put(x, y, Stuff.Chalk, (a + b < -0.35 ? 10 : a + b > 0.45 ? 4 : 7) + (d.Chance(15) ? -1 : 0));
        }
        return s;
    }

    // ---------------- Auf dem Blatt ----------------

    /// <summary>
    /// Mit breitem Pinsel über das Papier gestrichenes Ocker, darauf steht ein Wort, das man ändern kann; unten ein Tintenstrich. Je Zug eine Reihe von
    /// zwei bis drei Bildpunkten, die Enden laufen verschieden weit aus.
    /// </summary>
    public static Sheet Swipe(int w, int h, int tone, bool open, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 43 + h * 11));
        int low = h - 2;
        for (int y = 0; y < low;)
        {
            int thick = d.Range(2, 4), from = d.Range(0, 3), to = w - d.Range(0, 3);
            for (int c = 0; c < thick && y < low; c++, y++)
            {
                if (c > 0 && d.Chance(40)) from = System.Math.Max(0, from + d.Range(-1, 1));
                for (int x = from, turn = 0, by = 0; x < to; x++)
                {
                    if (x >= turn) (turn, by) = (x + d.Range(6, 22), d.Chance(35) ? d.Range(-1, 1) : 0);
                    if ((y == 0 || y == low - 1) && d.Chance(12)) continue; // trockene Ränder
                    if (x > to - 5 && d.Chance(35)) continue;
                    s.Put(x, y, Stuff.Ochre, tone + by - (c == thick - 1 ? 1 : 0));
                }
            }
        }
        Ink(s, 1, h - 2, w - 2, open ? 2 : 1, d);
        return s;
    }

    /// <summary>Mit der Feder gezogener Strich quer über das Blatt.</summary>
    public static Sheet Line(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Ink(s, 0, h / 2, w, 1, new Dice(seed ^ (uint)(w * 3)));
        return s;
    }

    private static void Ink(Sheet s, int x, int y, int run, int thick, Dice d)
    {
        for (int a = 0, turn = 0, off = 0, tone = 3; a < run; a++)
        {
            if (a >= turn) (turn, off, tone) = (a + d.Range(9, 34), s.H > 2 && d.Chance(30) ? -1 : 0, d.Range(2, 4));
            if (a > run - 8 && d.Chance(25)) continue;
            for (int k = 0; k < thick; k++) s.Put(x + a, y + k + off, Stuff.Wood, tone);
        }
    }

    // ---------------- Hinter der Figur ----------------

    /// <summary>Eine Nische mit grobem Leinen: mittleres Grau, davor heben sich schwarzes wie weißes Haar ab. In der Mitte ist das Tuch ruhig.</summary>
    public static Sheet Niche(int w, int h, uint seed)
    {
        var s = Carvings.Pit(w, h, seed);
        var d = new Dice(seed ^ (uint)(w * 29 + h * 17));
        const int rim = 2;
        for (int x = rim, turn = d.Range(6, 24), edge = 0; x < w - rim; x++)
        {
            // Falten hängen senkrecht: ein schmaler Schatten, daneben eine helle Kante
            int fold = turn - x is > 0 and <= 3 ? -1 : x == turn ? 1 : 0;
            if (x == turn) turn = x + d.Range(12, 34);
            if (d.Chance(30)) edge = d.Range(0, 1);
            var column = new Dice(seed + (uint)x * 389);
            for (int y = rim; y < h - rim - edge; y++)
            {
                int tone = 7 + fold + (y < rim + 3 ? y - rim - 3 : 0) + (x < rim + 2 ? -1 : 0);
                if (((x ^ y) & 1) == 0 && column.Chance(45)) tone--; // Webmuster, unregelmäßig
                s.Put(x, y, Stuff.Iron, tone);
            }
        }
        return s;
    }

    /// <summary>
    /// Baumscheibe, auf der die Figur steht, aufgeteilt wie die Hülle eines Zylinders: oben die Rinde ringsum, unten links die Schnittfläche mit Jahresringen
    /// (unten rechts die Rückseite).
    /// </summary>
    public static Sheet Slice(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w + h));
        int half = h / 2;
        for (int x = 0; x < w; x++)
        {
            int tone = d.Range(2, 4);
            for (int y = 0; y < half; y++) s.Put(x, y, Stuff.Wood, y == 0 ? tone + 2 : tone);
        }
        double r = System.Math.Max(1, w / 4.0), wob = d.Unit() * 6;
        for (int y = half; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double a = (x < w / 2 ? x + 0.5 : x + 0.5 - w / 2.0) - r, b = y + 0.5 - half - r;
            double angle = System.Math.Atan2(b, a), far = System.Math.Sqrt(a * a + b * b) / r * (1 + 0.05 * System.Math.Sin(angle * 3 + wob) + 0.03 * System.Math.Sin(angle * 5));
            int ring = (int)(far * 7);
            s.Put(x, y, far > 0.93 ? Stuff.Wood : Stuff.RubbedWood, far > 0.93 ? 3 : (ring % 2 == 0 ? 6 : 5) + (d.Chance(15) ? -1 : 0));
        }
        return s;
    }
}
