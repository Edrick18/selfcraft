namespace Selfcraft.Core.Painting;

/// <summary>Wie ein Brett aussieht.</summary>
/// <param name="Tone">Grundton, Stufe der Farbreihe.</param>
/// <param name="Upright">Die Faser läuft von oben nach unten.</param>
/// <param name="Rough">Wie ungleich die Enden sind, in Bildpunkten.</param>
/// <param name="Grain">Wie viele Fasern man sieht (100: gewöhnlich).</param>
/// <param name="Knots">Astlöcher in Prozent je Brett.</param>
/// <param name="Calm">Astlöcher nur nahe den Enden, in der Mitte steht Schrift.</param>
/// <param name="Quiet">Brett im Hintergrund: Kanten und Fugen nur angedeutet, sonst wird die Wand hinter den Feldern unruhig.</param>
/// <param name="Lean">Um so viele Bildpunkte sitzt das Brett am Ende tiefer als am Anfang.</param>
public readonly record struct Timber(Stuff Wood, int Tone, bool Upright = false, int Rough = 3, int Grain = 100, int Knots = 45, bool Calm = false, bool Quiet = false, int Lean = 0);

/// <summary>
/// Gespaltene Bretter. Ein Brett entsteht wie von Hand: Umriss mit ungleichen Enden, ausgebrochenen Kanten und leichter Neigung, dann Fasern Strich für Strich
/// (sie laufen um die Astlöcher herum), abgewetzte Oberkante, Schatten unten, Risse von den Enden her.
/// </summary>
public static class Boards
{
    private readonly record struct Knot(int Along, int Across, int Size);

    /// <summary>Malt ein Brett: <paramref name="length"/> mit der Faser, <paramref name="thick"/> quer dazu, die Ecke oben links bei (x, y).</summary>
    public static void Plank(Sheet s, int x, int y, int length, int thick, Timber look, Dice d)
    {
        // Was nicht auf den Bogen passt, fällt weg: Winzige Flächen gibt es nur, solange ein Fenster noch aufgebaut wird
        if (length < 2 || thick < 2 || x < 0 || y < 0 || x + (look.Upright ? thick : length) > s.W || y + (look.Upright ? length : thick) > s.H) return;
        int step = look.Upright ? s.W : 1, side = look.Upright ? 1 : s.W, origin = y * s.W + x;
        int[] from = new int[thick], to = new int[thick];
        End(from, look.Rough, d);
        End(to, look.Rough, d);
        var top = new int[length];
        var bottom = new int[length];
        Edge(top, thick, d);
        Edge(bottom, thick, d);

        // Fläche: jede Faserreihe mit eigenem Ton, der zwei-, dreimal wechselt
        for (int c = 0; c < thick; c++)
        {
            int end = length - to[c], turn = 0, tone = look.Tone;
            bool whole = step == 1 && look.Lean == 0 && c > 3 && c < thick - 4; // hier reicht keine ausgebrochene Kante hin, und die Reihe liegt am Stück im Bogen
            for (int a = from[c]; a < end; a++)
            {
                if (a >= turn)
                {
                    turn = a + d.Range(14, 60);
                    tone = look.Tone + (d.Chance(26) ? -1 : d.Chance(24) ? 1 : 0);
                    if (whole)
                    {
                        int run = System.Math.Min(turn, end) - a;
                        Array.Fill(s.What, look.Wood, At(a, c), run);
                        Array.Fill(s.Tone, (sbyte)tone, At(a, c), run);
                        a += run - 1;
                        continue;
                    }
                }
                if (c < top[a] || c >= thick - bottom[a]) continue;
                int i = At(a, c);
                s.What[i] = look.Wood;
                s.Tone[i] = (sbyte)tone;
            }
        }

        // Astlöcher
        Span<Knot> knots = stackalloc Knot[3];
        int many = 0;
        if (thick >= 7)
            for (int k = 0; k < 3; k++)
                if (length > 40 * (k + 1) && d.Chance(look.Knots) || k == 0 && length > 24 && d.Chance(look.Knots / 2))
                    knots[many++] = new(look.Calm ? Outer() : d.Range(length / 8, length - length / 8), d.Range(thick / 3, thick - thick / 3 - 1), thick < 10 ? 1 : d.Range(1, 2));

        // Fasern
        int strokes = length * thick * look.Grain / 2200 + 1;
        for (int k = 0; k < strokes; k++)
        {
            int a = d.Below(length), line = d.Below(thick), run = 4 + (int)(d.Unit() * d.Unit() * 46);
            int by = d.Chance(56) ? -1 : d.Chance(34) && !look.Quiet ? -2 : 1;
            for (int stop = System.Math.Min(length, a + run); a < stop; a++)
            {
                if (d.Below(26) == 0) line += d.Chance(50) ? 1 : -1;
                int c = many == 0 ? line : line + Bend(knots[..many], a, line);
                if (c < 0 || c >= thick || a < from[c] || a >= length - to[c] || c < top[a] || c >= thick - bottom[a]) continue;
                s.Tone[At(a, c)] += (sbyte)by;
            }
        }
        foreach (var k in knots[..many]) Paint(k);

        // Kanten: oben abgewetzt und hell, unten Schatten, beides mit Lücken
        for (int a = 0, light = 0, dark = 0, bright = 2, deep = -2; a < length; a++)
        {
            if (a >= light) (light, bright) = (a + d.Range(3, 22), d.Chance(70) ? 2 : d.Chance(50) ? 1 : 3);
            if (a >= dark) (dark, deep) = (a + d.Range(5, 26), d.Chance(65) ? -2 : -1);
            Tint(a, top[a], look.Quiet ? bright / 2 : bright);
            if (bright > 1 && thick > 6 && !look.Quiet) Tint(a, top[a] + 1, 1);
            Tint(a, thick - 1 - bottom[a], look.Quiet ? -1 : deep - 1);
            if (deep < -1 && thick > 6 && !look.Quiet) Tint(a, thick - 2 - bottom[a], -1);
        }
        for (int c = 0; c < thick; c++)
        {
            Tint(from[c], c, 1);
            Tint(length - 1 - to[c], c, -2);
        }

        // Risse von den Enden her
        if (thick >= 7 && !look.Quiet)
            foreach (bool left in (ReadOnlySpan<bool>)[true, false])
                if (d.Chance(62)) Crack(left);

        int At(int a, int c) => origin + a * step + (c + (look.Lean == 0 ? 0 : a * look.Lean / length)) * side;

        int Outer() => d.Chance(50) ? d.Range(length / 14, length / 6) : length - 1 - d.Range(length / 14, length / 6);

        void Tint(int a, int c, int by)
        {
            if (c < 0 || c >= thick || a < from[c] || a >= length - to[c]) return;
            int i = At(a, c);
            if (s.What[i] == look.Wood) s.Tone[i] += (sbyte)by;
        }

        void Paint(Knot k)
        {
            double wide = k.Size * 1.7 + 0.6, high = k.Size + 0.4;
            for (int c = (int)(k.Across - high - 2); c <= k.Across + high + 2; c++)
            for (int a = (int)(k.Along - wide - 2); a <= k.Along + wide + 2; a++)
            {
                if ((uint)a >= (uint)length || (uint)c >= (uint)thick || a < from[c] || a >= length - to[c]) continue;
                double r = System.Math.Sqrt((a - k.Along) * (a - k.Along) / (wide * wide) + (c - k.Across) * (c - k.Across) / (high * high));
                int i = At(a, c);
                if (s.What[i] != look.Wood || r > 1.45) continue;
                s.Tone[i] = (sbyte)(r < 0.55 ? look.Tone - 4 : r < 1 ? look.Tone - 2 : s.Tone[i] - (d.Chance(70) ? 1 : 0));
            }
        }

        void Crack(bool left)
        {
            int c = d.Range(2, thick - 4), run = d.Range(6, System.Math.Max(8, System.Math.Min(34, length / 5)));
            int a = left ? from[c] : length - 1 - to[c], way = left ? 1 : -1;
            for (int k = 0; k < run; k++, a += way)
            {
                if (d.Below(7) == 0) c = System.Math.Clamp(c + (d.Chance(50) ? 1 : -1), 2, thick - 3);
                Tint(a, c, k < run * 2 / 3 ? -4 : -2);
                if (k < run / 2 && d.Chance(70)) Tint(a, c + 1, 1);
            }
        }
    }

    /// <summary>Ein Ende: in Stufen von ein bis drei Reihen verschieden weit, die Ecken etwas runder.</summary>
    private static void End(int[] cut, int rough, Dice d)
    {
        int at = d.Below(rough + 1), lean = d.Range(-1, 1);
        for (int c = 0; c < cut.Length;)
        {
            int run = d.Range(1, 3);
            for (int k = 0; k < run && c < cut.Length; k++, c++) cut[c] = at;
            at = System.Math.Clamp(at + d.Range(-1, 1) + (d.Chance(35) ? lean : 0), 0, rough);
        }
        if (cut.Length > 4)
        {
            cut[0] += 1;
            cut[^1] += 1;
        }
    }

    /// <summary>Eine lange Kante: lange gerade Stücke, dazwischen ein Versatz, ein paar Kerben.</summary>
    private static void Edge(int[] cut, int thick, Dice d)
    {
        int most = thick >= 9 ? 1 : 0;
        for (int a = 0, at = d.Range(0, most); a < cut.Length;)
        {
            int run = at == 0 ? d.Range(9, 40) : d.Range(5, 24);
            for (int k = 0; k < run && a < cut.Length; k++, a++) cut[a] = at;
            at = at == 0 && d.Chance(70) ? most : 0;
        }
        if (thick < 6) return;
        for (int k = cut.Length / 100 + (d.Chance(cut.Length % 100) ? 1 : 0); k > 0; k--)
        {
            int run = d.Range(2, 7), a = d.Below(System.Math.Max(1, cut.Length - run)), deep = thick >= 12 && d.Chance(40) ? 2 : 1;
            for (int j = 0; j < run && a + j < cut.Length; j++) cut[a + j] += j == 0 || j == run - 1 ? deep - 1 : deep;
        }
    }

    /// <summary>Fasern weichen dem Ast aus.</summary>
    private static int Bend(ReadOnlySpan<Knot> knots, int along, int across)
    {
        foreach (var k in knots)
        {
            int far = System.Math.Abs(along - k.Along), reach = k.Size * 6 + 3;
            if (far >= reach) continue;
            int off = across - k.Across;
            if (System.Math.Abs(off) > k.Size + 3) continue;
            int push = (k.Size + 1) * (reach - far) / reach;
            return off >= 0 ? push : -push;
        }
        return 0;
    }

    /// <summary>Handgeschmiedeter Nagelkopf, zwei mal zwei Punkte, mit einer Spur Rost darunter.</summary>
    public static void Nail(Sheet s, int x, int y, Dice d)
    {
        s.Shade(x + 2, y + 1, -2);
        s.Shade(x + 1, y + 2, -2);
        s.Shade(x + 2, y + 2, -2);
        for (int k = 0, run = d.Range(0, 4); k < run; k++) s.Shade(x + (k > 1 ? 1 : 0), y + 3 + k, -1);
        s.Put(x, y, Stuff.Iron, d.Range(7, 8));
        s.Put(x + 1, y, Stuff.Iron, 5);
        s.Put(x, y + 1, Stuff.Iron, 4);
        s.Put(x + 1, y + 1, Stuff.Iron, 2);
    }
}
