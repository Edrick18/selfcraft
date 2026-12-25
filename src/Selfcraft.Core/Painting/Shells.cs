namespace Selfcraft.Core.Painting;

/// <summary>
/// Große Flächen aus Brettern: die Hülle eines Fensters und das Schild mit der Überschrift. Sie stehen ringsum über ihr Rechteck hinaus
/// (<see cref="Over"/>), damit der Umriss nicht gerade ist.
/// </summary>
public static class Shells
{
    /// <summary>So weit reicht die Hülle über ihr Rechteck hinaus, in gemalten Bildpunkten.</summary>
    public const int Over = 6;

    /// <summary>Das Schild mit der Überschrift ragt links und rechts so weit hinaus, dass es vor den Pfosten des Fensters liegt.</summary>
    public const int TitleOver = 10;

    /// <summary>
    /// Die Fensterhülle: hinten dunkle Bretter, deren Enden links und rechts verschieden weit herausschauen, davor vier Hölzer, an den Ecken mit Lederriemen
    /// verschnürt. <paramref name="w"/> und <paramref name="h"/> sind die Maße ohne Überstand.
    /// </summary>
    public static Sheet Window(int w, int h, uint seed)
    {
        var s = new Sheet(w + 2 * Over, h + 2 * Over);
        var d = new Dice(seed ^ (uint)(w * 7919 + h));
        Wall(s, 0, 5, s.W - 1, s.H - 11, 3, d);

        int left = 5, right = s.W - 16, top = 4, bottom = s.H - 16;
        Beam(left, d.Range(0, 2), s.H - 2 - d.Range(0, 2), 10, true);
        Beam(right, d.Range(0, 2), s.H - 2 - d.Range(0, 2), 10, true);
        Beam(top, 0, s.W - 1, 11, false);
        Beam(bottom, 0, s.W - 1, 11, false);
        s.Outline();
        foreach (int x in (ReadOnlySpan<int>)[left + 5, right + 5])
        foreach (int y in (ReadOnlySpan<int>)[top + 5, bottom + 5])
            Bindings.Cross(s, x, y, d);
        s.Cast(8, 3);
        return s;

        void Beam(int across, int from, int to, int thick, bool upright)
        {
            // Schatten auf dem, was dahinter liegt
            for (int a = from + 2; a < to; a++)
            for (int k = 0; k < 3; k++)
                if (upright) s.Shade(across + thick + k, a, k == 2 ? -1 : -2);
                else s.Shade(a, across + thick + k, k == 2 ? -1 : -2);
            var look = new Timber(d.Chance(25) ? Stuff.GreyWood : Stuff.Wood, 6, upright, 4, 100, 60, Lean: d.Range(-1, 1));
            if (upright) Boards.Plank(s, across, from, to - from, thick, look, d);
            else Boards.Plank(s, from, across, to - from, thick, look, d);
        }
    }

    /// <summary>Wand aus Brettern verschiedener Breite und Länge, an jedem Stoß ein Nagelpaar. Die Enden bleiben um bis zu <paramref name="ragged"/> zurück.</summary>
    public static void Wall(Sheet s, int x, int y, int w, int h, int tone, Dice d, int ragged = 4)
    {
        for (int row = y; row < y + h;)
        {
            int thick = d.Range(14, 26), rest = y + h - row;
            if (rest - thick < 10) thick = rest;
            int from = x + d.Range(0, ragged), to = x + w - d.Range(0, ragged);
            for (int a = from; a < to;)
            {
                int run = d.Range(110, 300);
                if (to - a - run < 40) run = to - a;
                var wood = d.Chance(12) ? Stuff.GreyWood : d.Chance(8) ? Stuff.RedWood : Stuff.Wood;
                Boards.Plank(s, a, row, run, thick, new Timber(wood, tone, Rough: 1, Grain: 38, Knots: 9, Quiet: true), d);
                if (a > from) Boards.Nail(s, a + d.Range(3, 5), row + d.Range(2, System.Math.Max(2, thick - 5)), d);
                if (a + run < to) Boards.Nail(s, a + run - d.Range(6, 8), row + d.Range(2, System.Math.Max(2, thick - 5)), d);
                a += run;
            }
            row += thick;
        }
        // Wo zwischen den Brettern Luft ist, sieht man ins Dunkle, nicht durch die Hülle hindurch
        var what = s.What;
        for (int b = y + 1; b < y + h - 1; b++)
        for (int i = b * s.W + x + ragged + 2, end = b * s.W + x + w - ragged - 2; i < end; i++)
            if (what[i] <= Stuff.Shadow) (what[i], s.Tone[i]) = (Stuff.Wood, 1);
    }

    /// <summary>
    /// Das Schild mit der Überschrift: ein helles, abgegriffenes Brett, das links und rechts über das Fenster hinausragt, an beiden Enden mit einem
    /// gehämmerten Eisenband gehalten. In der Mitte ruhig, dort ist die Schrift eingebrannt.
    /// </summary>
    public static Sheet Title(int w, int h, uint seed)
    {
        var s = new Sheet(w + 2 * TitleOver, h + 2 * Over);
        var d = new Dice(seed ^ (uint)(w * 31 + h * 17));
        var look = new Timber(Stuff.GreyWood, 9, Rough: 4, Grain: 65, Knots: 60, Calm: true, Lean: d.Chance(50) ? 1 : -1);
        Boards.Plank(s, 0, Over - 1, s.W, h + 2, look, d);
        s.Outline();
        foreach (int x in (ReadOnlySpan<int>)[9 + d.Range(0, 2), s.W - 16 - d.Range(0, 2)]) Bindings.Band(s, x, 7, d);
        s.Cast(9, 3);
        return s;
    }
}
