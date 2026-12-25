namespace Selfcraft.Core.Painting;

/// <summary>Zettel und Farbe: ein Brett mit angenageltem Zettel zum Auswählen und Farbkleckse auf Pergament.</summary>
public static class Notices
{
    /// <summary>
    /// Ein Brett zum Anklicken: in den oberen <paramref name="head"/> Bildpunkten blankes Holz für den Namen, darunter ein Zettel für den Kurztext, an den oberen
    /// Ecken angenagelt. Überstand und Zustände wie bei <see cref="Carvings.Button"/>.
    /// </summary>
    public static Sheet Board(int w, int h, int head, Press state, uint seed)
    {
        var s = Carvings.Button(w, h, state, seed, true);
        int o = Carvings.ButtonOver + (state is Press.Down or Press.Chosen ? 1 : 0), wide = w - 10, high = h - head - 6;
        if (wide < 12 || high < 8) return s;
        var slip = Papers.Parchment(wide - 2, high, true, seed);
        int x0 = o + 6 - Papers.Over, y0 = o + head - Papers.Over;
        for (int y = 0; y < slip.H; y++)
        for (int x = 0; x < slip.W; x++)
        {
            if (!s.Has(x0 + x, y0 + y)) continue;
            int i = y * slip.W + x;
            if (slip.Has(x, y)) s.Put(x0 + x, y0 + y, slip.What[i], slip.Tone[i]);
            else if (slip.What[i] == Stuff.Shadow) s.Shade(x0 + x, y0 + y, -slip.Tone[i] / 3);
        }
        var d = new Dice(seed ^ (uint)(w * 71 + h * 29));
        Boards.Nail(s, o + 8 + d.Range(0, 2), o + head + 1 + d.Range(0, 1), d);
        Boards.Nail(s, o + w - 11 - d.Range(0, 2), o + head + 1 + d.Range(0, 1), d);
        return s;
    }

    /// <summary>
    /// Ein Farbklecks, mit dem Finger auf das Pergament gestrichen: ungleicher Rand, an dem die Farbe dunkler steht, innen blasse Streifen. Die Farbe ist frei,
    /// deshalb kommt kein <see cref="Sheet"/> heraus, sondern das fertige Bild (vier Bytes je Bildpunkt).
    /// </summary>
    public static byte[] Dab(int w, int h, int rgb, uint seed)
    {
        var d = new Dice(seed ^ (uint)(w * 61 + h * 7));
        var bytes = new byte[w * h * 4];
        int[] from = new int[h], to = new int[h], by = new int[h];
        for (int y = 0, left = 1, right = 1; y < h; y++)
        {
            int round = y == 0 || y == h - 1 ? 2 : y == 1 || y == h - 2 ? 1 : 0; // Ecken abgerundet
            if (d.Chance(45)) left = System.Math.Clamp(left + d.Range(-1, 1), 0, 2);
            if (d.Chance(45)) right = System.Math.Clamp(right + d.Range(-1, 1), 0, 2);
            (from[y], to[y], by[y]) = (left / 2 + round, w - right / 2 - round, d.Chance(30) ? 9 : d.Chance(30) ? -9 : 0);
        }
        for (int y = 0; y < h; y++)
        for (int x = from[y]; x < to[y]; x++)
        {
            bool rim = x == from[y] || x == to[y] - 1 || y == 0 || y == h - 1 || x < from[y - 1] || x < from[y + 1] || x >= to[y - 1] || x >= to[y + 1];
            int light = by[y] + (d.Chance(12) ? 7 : d.Chance(12) ? -7 : 0);
            for (int c = 0; c < 3; c++)
            {
                int v = rgb >> 16 - 8 * c & 255;
                bytes[(y * w + x) * 4 + c] = (byte)(rim ? v * 45 / 100 : System.Math.Clamp(v + light, 0, 255));
            }
            bytes[(y * w + x) * 4 + 3] = 255;
        }
        return bytes;
    }
}
