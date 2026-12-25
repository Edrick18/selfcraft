using Selfcraft.Core.World;

namespace Selfcraft.Core.Maps;

/// <summary>Welches Bild: Stufe (ein Bildpunkt sind 2^Level Blöcke) und Nummer des Bilds in dieser Stufe.</summary>
public readonly record struct SheetKey(int Level, int X, int Z)
{
    /// <summary>Kantenlänge in Blöcken.</summary>
    public int Span => MapSheet.Inner << Level;
}

/// <summary>
/// Ein Bild der Karte, wie die Grafikkarte es braucht: 256 × 256 Punkte mit einem Rand von 16 Punkten der Nachbarn, damit Küstenlinien und
/// Schatten über die Kante laufen. Links die Daten (Höhe, geglättete Bodenhöhe, Art und Bruchteil der Bodenhöhe, Abstand zum Unerkundeten),
/// rechts die Farben (Rot, Grün, Blau, schon mit dem Licht auf den Stufen der Blöcke, und Abstand zur Küste: 128 + 8 je Punkt, Land größer).
/// Aus demselben Bild zeichnet der Shader beide Aussehen.
/// </summary>
public sealed class MapSheet(SheetKey key, byte[] pixels, bool empty, int stamp)
{
    public const int Inner = 256, Border = 16, Side = Inner + 2 * Border, Width = 2 * Side;

    /// <summary>Gröbste Stufe: 16 Blöcke je Punkt.</summary>
    public const int MaxLevel = 4;

    public SheetKey Key { get; } = key;
    public byte[] Pixels { get; } = pixels;

    /// <summary>Hier ist noch nichts erkundet.</summary>
    public bool Empty { get; } = empty;

    /// <summary>
    /// Stand der Kacheln (<see cref="MapStore.StampOf"/>), gelesen, bevor das Bauen begann: Der Inhalt ist mindestens so neu. Liegt der Stand der
    /// Karte darüber, ist das Bild veraltet.
    /// </summary>
    public int Stamp { get; } = stamp;

    /// <summary>Stufe für einen Maßstab in Bildpunkten je Block: ein Punkt des Bilds bedeckt ein bis zwei Bildpunkte, ab Maßstab 1 mehr.</summary>
    public static int LevelFor(double scale) => System.Math.Clamp((int)System.Math.Ceiling(-System.Math.Log2(scale) - 1e-9), 0, MaxLevel);

    /// <summary>Punkte beim Zusammensetzen; ein Satz reicht, weil nur ein Thread baut.</summary>
    internal sealed class Work
    {
        public readonly float[] R = new float[Side * Side], G = new float[Side * Side], B = new float[Side * Side];
        public readonly float[] Top = new float[Side * Side], Ground = new float[Side * Side], Swap = new float[Side * Side];
        public readonly byte[] Kind = new byte[Side * Side];
        public readonly float[] Coast = new float[Side * Side], Edge = new float[Side * Side];
    }

    /// <summary>
    /// Baut das Bild. <paramref name="tile"/> liefert ganze Kacheln (Stufe 0 und 1), <paramref name="overview"/> Übersichten (ab Stufe 2);
    /// null = nicht erkundet.
    /// </summary>
    internal static MapSheet Build(SheetKey key, int stamp, Func<int, int, MapTile?> tile, Func<int, int, MapOverview?> overview, Work w)
    {
        Array.Clear(w.Kind);
        bool any = key.Level < 2 ? FromTiles(key, tile, w) : FromOverviews(key, overview, w);
        if (!any) return new MapSheet(key, [], true, stamp);
        // Der Boden der Karte: an Land die Erde, auf dem Wasser der Spiegel
        for (int i = 0; i < w.Kind.Length; i++)
            if (w.Kind[i] == (byte)MapKind.Water) w.Ground[i] = w.Top[i];
        Smooth(w, key.Level switch { 0 => 3, 1 => 2, _ => 1 });
        Distances(w);
        return new MapSheet(key, Encode(w, 1f / (1 << key.Level)), false, stamp);
    }

    private static bool FromTiles(SheetKey key, Func<int, int, MapTile?> tile, Work w)
    {
        int step = 1 << key.Level;
        int x0 = key.X * key.Span - Border * step, z0 = key.Z * key.Span - Border * step;
        bool any = false;
        Span<int> votes = stackalloc int[16], patches = stackalloc int[Side], rows = stackalloc int[Side];
        rows.Clear();
        for (int tz = z0 >> MapTile.Shift; tz <= z0 + Side * step - 1 >> MapTile.Shift; tz++)
        for (int tx = x0 >> MapTile.Shift; tx <= x0 + Side * step - 1 >> MapTile.Shift; tx++)
        {
            if (tile(tx, tz) is not { } t || t.Explored == 0) continue;
            any = true;
            int ox = tx << MapTile.Shift, oz = tz << MapTile.Shift;
            int px0 = System.Math.Max(0, (ox - x0) / step), px1 = System.Math.Min(Side, (ox + MapTile.Size - x0) / step);
            int pz0 = System.Math.Max(0, (oz - z0) / step), pz1 = System.Math.Min(Side, (oz + MapTile.Size - z0) / step);
            for (int pz = pz0; pz < pz1; pz++)
            for (int px = px0; px < px1; px++)
            {
                int lx = x0 + px * step - ox, lz = z0 + pz * step - oz, i = lz * MapTile.Size + lx;
                if ((t.Explored & MapTile.ChunkBit(lx >> WorldConstants.ChunkShift, lz >> WorldConstants.ChunkShift)) == 0) continue;
                var (temperature, rain) = t.ClimateAt(lx, lz);
                // Wiesentöne wechseln langsam: einmal je 2 × 2 Säulen gerechnet und für die nächste Zeile gemerkt
                int cell = px >> 1 - key.Level, row = (pz >> 1 - key.Level) + 1;
                if (rows[cell] != row) (rows[cell], patches[cell]) = (row, ColumnClimate.Patch(ox + lx & ~1, oz + lz & ~1));
                int patch = patches[cell];
                if (step == 1)
                {
                    var column = new MapColumn(t.Blocks[i], t.Tops[i], t.Grounds[i]);
                    int rgb = MapPalette.ColorOf(column, temperature, rain, patch);
                    Set(w, pz * Side + px, rgb >> 16, rgb >> 8 & 255, rgb & 255, column.Top, column.Ground, (int)MapGround.KindOf(column.Block));
                    continue;
                }
                int r = 0, g = 0, b = 0, top = 0, ground = 0, n = step * step;
                votes.Clear();
                for (int k = 0; k < n; k++)
                {
                    int at = i + k / step * MapTile.Size + k % step;
                    var column = new MapColumn(t.Blocks[at], t.Tops[at], t.Grounds[at]);
                    int rgb = MapPalette.ColorOf(column, temperature, rain, patch);
                    r += rgb >> 16; g += rgb >> 8 & 255; b += rgb & 255;
                    top += column.Top; ground += column.Ground;
                    votes[(int)MapGround.KindOf(column.Block)]++;
                }
                Set(w, pz * Side + px, r / (float)n, g / (float)n, b / (float)n, top / (float)n, ground / (float)n, MapOverview.Winner(votes));
            }
        }
        return any;
    }

    private static bool FromOverviews(SheetKey key, Func<int, int, MapOverview?> overview, Work w)
    {
        int step = 1 << key.Level, sub = step / MapOverview.Step; // so viele Punkte der Übersicht je Bildpunkt und Richtung
        int x0 = key.X * key.Span - Border * step, z0 = key.Z * key.Span - Border * step;
        bool any = false;
        Span<int> votes = stackalloc int[16];
        for (int tz = z0 >> MapTile.Shift; tz <= z0 + Side * step - 1 >> MapTile.Shift; tz++)
        for (int tx = x0 >> MapTile.Shift; tx <= x0 + Side * step - 1 >> MapTile.Shift; tx++)
        {
            if (overview(tx, tz) is not { Explored: not 0 } o) continue;
            any = true;
            int ox = tx << MapTile.Shift, oz = tz << MapTile.Shift;
            for (int lz = 0; lz < MapTile.Size; lz += step)
            for (int lx = 0; lx < MapTile.Size; lx += step)
            {
                int px = (ox + lx - x0) / step, pz = (oz + lz - z0) / step;
                if (ox + lx < x0 || oz + lz < z0 || px >= Side || pz >= Side) continue;
                float r = 0, g = 0, b = 0, top = 0, ground = 0;
                int n = 0;
                votes.Clear();
                for (int z = 0; z < sub; z++)
                for (int x = 0; x < sub; x++)
                {
                    int at = ((lz / MapOverview.Step + z) * MapOverview.Side + lx / MapOverview.Step + x) * MapOverview.Fields;
                    int kind = o.Data[at + 5];
                    if (kind == 0) continue;
                    r += o.Data[at]; g += o.Data[at + 1]; b += o.Data[at + 2];
                    top += o.Data[at + 3]; ground += o.Data[at + 4];
                    votes[kind]++;
                    n++;
                }
                if (n > 0) Set(w, pz * Side + px, r / n, g / n, b / n, top / n, ground / n, MapOverview.Winner(votes));
            }
        }
        return any;
    }

    private static void Set(Work w, int i, float r, float g, float b, float top, float ground, int kind) =>
        (w.R[i], w.G[i], w.B[i], w.Top[i], w.Ground[i], w.Kind[i]) = (r, g, b, top, ground, (byte)kind);

    /// <summary>
    /// Glättet die Bodenhöhe zweimal mit einem Kasten von (2r + 1)² Punkten: Aus Blockstufen werden Hänge, an denen Schraffen und Höhenlinien
    /// ruhig laufen. Unerkundetes zählt nicht mit.
    /// </summary>
    private static void Smooth(Work w, int radius)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            Row(w.Ground, w.Swap, w.Kind, radius, 1, Side);
            Row(w.Swap, w.Ground, w.Kind, radius, Side, 1);
        }
    }

    private static void Row(float[] from, float[] to, byte[] kind, int radius, int step, int line)
    {
        for (int l = 0; l < Side; l++)
        {
            int start = l * line;
            float sum = 0;
            int n = 0;
            for (int i = 0; i < radius; i++)
                if (kind[start + i * step] != 0) { sum += from[start + i * step]; n++; }
            for (int i = 0; i < Side; i++)
            {
                int enter = i + radius, leave = i - radius - 1;
                if (enter < Side && kind[start + enter * step] != 0) { sum += from[start + enter * step]; n++; }
                if (leave >= 0 && kind[start + leave * step] != 0) { sum -= from[start + leave * step]; n--; }
                to[start + i * step] = n > 0 ? sum / n : 0;
            }
        }
    }

    private const float Far = 1e6f;

    /// <summary>Abstand zur Küste (an Land zum Wasser, auf dem Wasser zum Land) und zum Unerkundeten, in Punkten.</summary>
    private static void Distances(Work w)
    {
        var toWater = w.Coast;
        var toLand = w.Swap;
        for (int i = 0; i < w.Kind.Length; i++)
        {
            bool water = w.Kind[i] == (byte)MapKind.Water, known = w.Kind[i] != 0;
            toWater[i] = water ? 0 : Far;
            toLand[i] = known && !water ? 0 : Far;
            w.Edge[i] = known ? Far : 0;
        }
        Chamfer(toWater);
        Chamfer(toLand);
        Chamfer(w.Edge);
        for (int i = 0; i < w.Kind.Length; i++)
            w.Coast[i] = w.Kind[i] == (byte)MapKind.Water ? 0.5f - toLand[i] : toWater[i] - 0.5f;
    }

    /// <summary>Abstände in zwei Durchgängen über die acht Nachbarn (Fehler unter einem Zehntel, das sieht man nicht).</summary>
    private static void Chamfer(float[] d)
    {
        const float A = 0.96f, B = 1.36f;
        for (int z = 0; z < Side; z++)
        for (int x = 0; x < Side; x++)
        {
            int i = z * Side + x;
            float v = d[i];
            if (x > 0) v = System.Math.Min(v, d[i - 1] + A);
            if (z > 0)
            {
                v = System.Math.Min(v, d[i - Side] + A);
                if (x > 0) v = System.Math.Min(v, d[i - Side - 1] + B);
                if (x < Side - 1) v = System.Math.Min(v, d[i - Side + 1] + B);
            }
            d[i] = v;
        }
        for (int z = Side - 1; z >= 0; z--)
        for (int x = Side - 1; x >= 0; x--)
        {
            int i = z * Side + x;
            float v = d[i];
            if (x < Side - 1) v = System.Math.Min(v, d[i + 1] + A);
            if (z < Side - 1)
            {
                v = System.Math.Min(v, d[i + Side] + A);
                if (x > 0) v = System.Math.Min(v, d[i + Side - 1] + B);
                if (x < Side - 1) v = System.Math.Min(v, d[i + Side + 1] + B);
            }
            d[i] = v;
        }
    }

    /// <summary>
    /// Licht auf die oberste Fläche eines Punkts, Sonne im Nordwesten: höher als der Nachbar dort ist heller, tiefer liegt im Schatten.
    /// Eine einzelne Blockstufe zählt wenig, sonst wird jeder sanfte Hang zum Punktmuster. <paramref name="fine"/>: Grobe Punkte liegen weiter auseinander, ihre Stufen zählen weniger.
    /// </summary>
    private static float Light(Work w, int x, int z, float fine)
    {
        int i = z * Side + x;
        float step = 0;
        if (x > 0 && w.Kind[i - 1] != 0) step += w.Top[i] - w.Top[i - 1];
        if (z > 0 && w.Kind[i - Side] != 0) step += w.Top[i] - w.Top[i - Side];
        step *= MathF.Abs(step) / (MathF.Abs(step) + 1.5f);
        return 1 + System.Math.Clamp(step * 0.05f * MathF.Sqrt(fine), -0.26f, 0.16f);
    }

    private static byte[] Encode(Work w, float fine)
    {
        var px = new byte[Width * Side * 4];
        for (int z = 0; z < Side; z++)
        for (int x = 0; x < Side; x++)
        {
            int i = z * Side + x;
            if (w.Kind[i] == 0) continue; // unerkundet: alles 0
            int data = (z * Width + x) * 4, color = data + Side * 4;
            int ground = System.Math.Clamp((int)(w.Ground[i] * 16 + 0.5f), 0, 4095);
            px[data] = (byte)System.Math.Clamp((int)(w.Top[i] + 0.5f), 0, 255);
            px[data + 1] = (byte)(ground >> 4);
            px[data + 2] = (byte)(w.Kind[i] << 4 | ground & 15);
            px[data + 3] = (byte)System.Math.Clamp((int)(w.Edge[i] * 16), 1, 255);
            float light = Light(w, x, z, fine);
            px[color] = (byte)System.Math.Min(255, w.R[i] * light);
            px[color + 1] = (byte)System.Math.Min(255, w.G[i] * light);
            px[color + 2] = (byte)System.Math.Min(255, w.B[i] * light);
            px[color + 3] = (byte)System.Math.Clamp((int)(128 + w.Coast[i] * 8), 0, 255);
        }
        return px;
    }
}
