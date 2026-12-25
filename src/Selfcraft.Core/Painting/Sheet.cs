using System.Runtime.InteropServices;

namespace Selfcraft.Core.Painting;

/// <summary>Woraus ein Bildpunkt der Oberfläche besteht; jeder Stoff hat seine eigene Farbreihe (<see cref="Sheet.Tones"/>).</summary>
public enum Stuff : byte { None, Shadow, Wood, GreyWood, RedWood, RubbedWood, DullWood, Paper, Leather, Cord, Iron, Ochre, RedChalk, Chalk, Moss, Woad }

/// <summary>
/// Malgrund der Oberfläche: je Bildpunkt ein Stoff und eine Helligkeitsstufe von 0 (dunkel) bis 11 (hell). Gemalt wird in Stufen, die Farbe kommt erst in
/// <see cref="Rgba"/> dazu. So hat jede Fläche von selbst nur wenige Töne, und Licht und Schatten gehen über alle Stoffe gleich.
/// Ein Bildpunkt wird im Spiel zwei Bildschirmpunkte groß.
/// </summary>
public sealed class Sheet
{
    public readonly int W, H;
    public readonly Stuff[] What;
    public readonly sbyte[] Tone;

    public Sheet(int w, int h)
    {
        (W, H) = (System.Math.Max(1, w), System.Math.Max(1, h));
        What = new Stuff[W * H];
        Tone = new sbyte[W * H];
    }

    public bool Has(int x, int y) => (uint)x < (uint)W && (uint)y < (uint)H && What[y * W + x] > Stuff.Shadow;

    public void Put(int x, int y, Stuff what, int tone)
    {
        if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
        int i = y * W + x;
        What[i] = what;
        Tone[i] = (sbyte)tone;
    }

    /// <summary>Heller oder dunkler, aber nur, wo schon etwas liegt.</summary>
    public void Shade(int x, int y, int by)
    {
        if (!Has(x, y)) return;
        int i = y * W + x;
        Tone[i] = (sbyte)(Tone[i] + by);
    }

    /// <summary>Farbe auf den Grund streichen: Der Stoff wechselt, die Helligkeit folgt zur Hälfte dem, was darunter liegt.</summary>
    public void Smear(int x, int y, Stuff what, int tone, int ground)
    {
        if (!Has(x, y)) return;
        int i = y * W + x;
        Tone[i] = (sbyte)(tone + (Tone[i] - ground) / 2);
        What[i] = what;
    }

    /// <summary>Durchsichtiger Schatten, nur wo noch nichts liegt; <paramref name="tone"/> 0 bis 11 ist die Deckkraft.</summary>
    public void Dim(int x, int y, int tone)
    {
        if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
        int i = y * W + x;
        if (What[i] == Stuff.None || What[i] == Stuff.Shadow && Tone[i] < tone) (What[i], Tone[i]) = (Stuff.Shadow, (sbyte)tone);
    }

    /// <summary>Dunkler Umriss unten und rechts, wo die Fläche aufhört.</summary>
    public void Outline()
    {
        foreach (int i in Rim())
        {
            int x = i % W, y = i / W, least = !Has(x, y + 1) ? 1 : !Has(x + 1, y) ? 2 : 11;
            if (Tone[i] > least) Tone[i] = (sbyte)least;
        }
    }

    /// <summary>Schlagschatten nach rechts unten auf das, was hinter der Fläche liegt; er ist durchsichtig.</summary>
    public void Cast(int dark, int far = 2)
    {
        foreach (int i in Rim())
            for (int k = 1; k <= far; k++) Dim(i % W + (k + 1) / 2, i / W + k, k == 1 ? dark : dark * (far - k + 1) / far);
    }

    /// <summary>Alle Bildpunkte, unter, rechts neben oder schräg unter denen die Fläche aufhört.</summary>
    private List<int> Rim()
    {
        var rim = new List<int>(4 * (W + H));
        var what = What;
        for (int y = 0, i = 0; y < H; y++)
        for (int x = 0; x < W; x++, i++)
        {
            if (what[i] <= Stuff.Shadow) continue;
            if (x + 1 < W && y + 1 < H && what[i + 1] > Stuff.Shadow && what[i + W] > Stuff.Shadow && what[i + W + 1] > Stuff.Shadow) continue;
            rim.Add(i);
        }
        return rim;
    }

    // ---------------- Farben ----------------

    /// <summary>Zwölf Stufen je Stoff, von dunkel nach hell. Alles erdig und gedämpft wie die Blöcke; Dunkles ist wärmer, Helles grauer.</summary>
    private static readonly Dictionary<Stuff, string> Tones = new()
    {
        [Stuff.Wood] = "120c07 1c130b 281b10 352516 43301d 513b25 60482e 705639 816646 937856 a68b68 b99e7b",
        [Stuff.GreyWood] = "120d09 1b150f 271d15 34281d 423426 504030 5f4e3a 705d47 826e56 958167 a9957b bda98f",
        [Stuff.RedWood] = "130b06 1d120a 2a190e 382213 462d1a 553721 654328 765032 875f3e 9a704c ae815c c2936c",
        [Stuff.RubbedWood] = "170f08 281b10 392919 4c3825 604930 755b3f 8a6f50 9c8161 ae9473 bea586 ccb599 d8c4aa",
        [Stuff.DullWood] = "0e0c09 16120f 201a15 2b231d 372e25 42382e 4f4438 5d5144 6c6051 7d7061 8e8272 a09383",
        [Stuff.Paper] = "2c1d0e 45301a 5f4628 7a5e39 94774c ab8f60 bfa474 ccb384 d5be91 dbc69b e1cea5 e8d7b2",
        [Stuff.Leather] = "110a06 1b110a 281910 362217 452c1e 553726 65432f 75513a 866147 977256 a88467 ba9779",
        [Stuff.Cord] = "17120a 282013 3b301e 4f422a 645438 786747 8c7a57 a08d68 b29f7a c2b08c d0c09e dccfb2",
        [Stuff.Iron] = "0f0e0d 191816 24221f 302d2a 3c3935 494540 57524c 666059 777068 888178 9a9389 ada69b",
        [Stuff.Ochre] = "2a1b0a 3d280f 523714 69481a 805922 976b2b ab7d36 bb8d43 c89c53 d3ab66 ddba7b e6c992",
        [Stuff.RedChalk] = "1d0a06 2e110a 42190f 571f14 6b281a 7f3422 91422d a1523b b0644c bd785f c98d75 d5a48f",
        [Stuff.Chalk] = "2b2924 413e37 58544b 706b5f 878174 9c9688 b0aa9a c1bbaa cfc9b8 dad5c5 e4dfd0 ece8da",
        [Stuff.Moss] = "0e1008 181c0d 242a13 32391b 414a25 515b30 636d3e 77804f 8c9464 a2a87c b9bd97 cfd1b4",
        [Stuff.Woad] = "0c0f13 151b21 1f2830 2b3741 394855 495a69 5c6e7e 728493 8a9aa7 a2b0ba b9c4cc d0d8dd",
    };

    /// <summary>Farbe als RGBA in einer Zahl, Zeile je Stoff, 16 Spalten: vier Stufen Luft über der hellsten, damit niemand rechnen muss.</summary>
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (int t = 0; t < 12; t++) table[((int)Stuff.Shadow << 4) + t] = (uint)(0x04 | 0x03 << 8 | 0x02 << 16 | System.Math.Min(255, t * 17) << 24);
        foreach (var (what, list) in Tones)
        {
            var hex = list.Split(' ');
            for (int t = 0; t < 12; t++)
            {
                uint rgb = Convert.ToUInt32(hex[t], 16);
                table[((int)what << 4) + t] = rgb >> 16 | rgb & 0xff00 | (rgb & 0xff) << 16 | 0xff000000;
            }
        }
        return table;
    }

    public static (int R, int G, int B) Rgb(Stuff what, int tone)
    {
        uint c = Table[((int)what << 4) + System.Math.Clamp(tone, 0, 11)];
        return ((int)(c & 255), (int)(c >> 8 & 255), (int)(c >> 16 & 255));
    }

    /// <summary>Das fertige Bild, vier Bytes je Bildpunkt; mit <paramref name="twice"/> ist jeder Bildpunkt 2 × 2 groß.</summary>
    public byte[] Rgba(bool twice = false)
    {
        int n = twice ? 2 : 1, wide = W * n;
        var bytes = new byte[wide * H * n * 4];
        var to = MemoryMarshal.Cast<byte, uint>(bytes.AsSpan());
        for (int y = 0; y < H; y++)
        {
            int row = y * W, at = y * n * wide;
            for (int x = 0; x < W; x++)
            {
                int t = Tone[row + x];
                uint c = Table[((int)What[row + x] << 4) + (t < 0 ? 0 : t > 11 ? 11 : t)];
                if (twice) (to[at + 2 * x], to[at + 2 * x + 1]) = (c, c);
                else to[at + x] = c;
            }
            if (twice) to.Slice(at, wide).CopyTo(to[(at + wide)..]);
        }
        return bytes;
    }
}

/// <summary>Fester Zufall: dieselbe Startzahl malt immer dasselbe Bild.</summary>
public sealed class Dice(uint seed)
{
    private uint _state = Start(seed);

    private static uint Start(uint seed)
    {
        uint h = seed * 2654435761u ^ 0x9E3779B9u;
        h = (h ^ h >> 15) * 2246822519u;
        h ^= h >> 13;
        return h == 0 ? 1 : h;
    }

    private uint Next()
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        return _state ^= _state << 5;
    }

    /// <summary>0 bis <paramref name="count"/> − 1.</summary>
    public int Below(int count) => count <= 1 ? 0 : (int)((ulong)Next() * (uint)count >> 32);

    /// <summary>Von <paramref name="low"/> bis <paramref name="high"/>, beide eingeschlossen.</summary>
    public int Range(int low, int high) => low + Below(high - low + 1);

    public bool Chance(int percent) => Below(100) < percent;

    public double Unit() => Next() * (1.0 / 4294967296.0);
}
