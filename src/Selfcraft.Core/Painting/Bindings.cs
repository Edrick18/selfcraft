namespace Selfcraft.Core.Painting;

/// <summary>Was die Bretter zusammenhält: Lederriemen, Schnur und gehämmertes Eisen.</summary>
public static class Bindings
{
    /// <summary>
    /// Über Kreuz geschnürter Riemen um eine Ecke: drei Lagen in die eine, drei in die andere Richtung, darauf der Knoten mit zwei losen Enden.
    /// (<paramref name="cx"/>, <paramref name="cy"/>) ist die Mitte; der Riemen reicht neun Bildpunkte weit nach jeder Seite.
    /// </summary>
    public static void Cross(Sheet s, int cx, int cy, Dice d, Stuff what = Stuff.Leather)
    {
        const int half = 7;
        int first = d.Chance(50) ? 1 : -1;
        foreach (int way in (ReadOnlySpan<int>)[first, -first])
        {
            // Die Lagen stehen quer zueinander: von Mitte zu Mitte vier Punkte nach der Seite
            for (int strand = -1; strand <= 1; strand++)
            for (int t = -half; t <= half; t++)
            {
                int x = cx + t + strand * 2, y = cy + (t - strand * 2) * way;
                bool edge = System.Math.Abs(t) >= half - 1; // hier biegt der Riemen um das Holz
                int tone = edge ? 3 : d.Chance(14) ? 5 : 6;
                s.Put(x, y - 1, what, tone + (edge ? 1 : 2));
                s.Put(x, y, what, tone);
                s.Put(x, y + 1, what, tone - 2);
                s.Shade(x, y + 2, -3);
            }
        }
        int kx = cx + d.Range(-2, 1), ky = cy + d.Range(-1, 1);
        for (int side = 0; side < 2; side++)
        {
            int x = kx + side * 2 - 1, run = d.Range(5, 8), lean = side == 0 ? -1 : 1;
            for (int k = 0; k < run; k++)
            {
                if (k % 3 == 2 && d.Chance(70)) x += lean;
                s.Put(x, ky + 2 + k, what, 8);
                s.Put(x + 1, ky + 2 + k, what, k == run - 1 ? 3 : 5);
                s.Shade(x + 2, ky + 3 + k, -2);
            }
        }
        for (int y = -1; y <= 2; y++)
        for (int x = -2; x <= 2; x++)
            if (System.Math.Abs(x) < 2 || y is 0 or 1) s.Put(kx + x, ky + y, what, y == -1 ? 9 : y == 2 || x == 2 ? 3 : x == -2 ? 8 : 6 + (x + y) % 2);
    }

    /// <summary>Gehämmertes Eisenband quer über ein Brett, in ganzer Höhe des Bogens: Dellen vom Hammer, abgeplatzte Kanten, etwas Rost, zwei Nägel.</summary>
    public static void Band(Sheet s, int x0, int wide, Dice d)
    {
        int first = 0, last = s.H - 1, middle = x0 + wide / 2;
        while (first < last && !s.Has(middle, first)) first++;
        while (last > first && !s.Has(middle, last)) last--;
        for (int y = first, from = x0, to = x0 + wide, turn = 0; y <= last; y++)
        {
            if (y >= turn) (turn, from, to) = (y + d.Range(3, 7), x0 + d.Range(0, 1), x0 + wide - d.Range(0, 1));
            for (int x = from; x < to; x++) s.Put(x, y, Stuff.Iron, y == first ? 8 : y == last ? 1 : x == from ? 7 : x == to - 1 ? 2 : 4);
            s.Shade(to, y, -3);
            s.Shade(to + 1, y, -1);
        }
        for (int y = first + 2; y < last - 2; y += d.Range(2, 4))
        {
            // eine Delle: oben links dunkel, unten rechts fängt der Rand Licht
            int x = x0 + d.Range(1, wide - 4);
            s.Shade(x, y, -1);
            s.Shade(x + 1, y, -1);
            s.Shade(x, y + 1, -1);
            s.Shade(x + 2, y + 1, 1);
            s.Shade(x + 1, y + 2, 1);
        }
        for (int k = 0; k < 3; k++)
        {
            int x = d.Chance(50) ? x0 + 1 : x0 + wide - 2, y = d.Range(first + 1, last - 2);
            s.Put(x, y, Stuff.RedWood, 4);
            if (d.Chance(60)) s.Put(x, y + 1, Stuff.RedWood, 3);
        }
        foreach (int y in (ReadOnlySpan<int>)[first + 3, last - 5])
        {
            int x = middle - 1;
            for (int c = -1; c <= 2; c++)
            for (int r = -1; r <= 2; r++) s.Shade(x + r, y + c, -1);
            s.Put(x, y, Stuff.Iron, 10);
            s.Put(x + 1, y, Stuff.Iron, 7);
            s.Put(x, y + 1, Stuff.Iron, 7);
            s.Put(x + 1, y + 1, Stuff.Iron, 3);
            s.Shade(x + 2, y + 2, -2);
        }
    }
}
