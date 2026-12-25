namespace Selfcraft.Core.World;

/// <summary>
/// Fernland: Land hinter den geladenen Chunks, nur als Oberfläche und je weiter weg, desto gröber. Eine Kachel hat immer gleich viele Zellen
/// (<see cref="FarLand.Cells"/> je Seite); mit jeder Stufe verdoppelt sich die Kantenlänge einer Zelle.
/// </summary>
/// <param name="Level">Stufe 0 (Zellen von 2 Blöcken) bis <see cref="FarLand.Levels"/> − 1.</param>
/// <param name="X">Nummer der Kachel in ihrer Stufe: Westkante geteilt durch die Seitenlänge.</param>
/// <param name="Z">Ebenso die Nordkante.</param>
public readonly record struct FarKey(byte Level, int X, int Z)
{
    public int Cell => FarLand.CellSize(Level);
    public int Span => FarLand.SpanOf(Level);

    /// <summary>Erste Säule (Westen, Norden).</summary>
    public int MinX => X * Span;
    public int MinZ => Z * Span;

    /// <summary>Eigener Text: Der erzeugte nennt alle Eigenschaften, auch <see cref="Parent"/>, und käme nie ans Ende.</summary>
    public override string ToString() => $"Kachel {Level}/{X}/{Z}";

    public FarKey Parent => new((byte)(Level + 1), X >> 1, Z >> 1);

    /// <summary>Die vier Kacheln der nächstfeineren Stufe auf derselben Fläche.</summary>
    public FarKey Child(int i) => new((byte)(Level - 1), X * 2 + (i & 1), Z * 2 + (i >> 1));

    /// <summary>Abstand der Kachel von einer Säule, waagrecht nach der größeren Achse; 0 darin.</summary>
    public int Away(int x, int z)
    {
        int dx = System.Math.Max(System.Math.Max(MinX - x, x - (MinX + Span - 1)), 0), dz = System.Math.Max(System.Math.Max(MinZ - z, z - (MinZ + Span - 1)), 0);
        return System.Math.Max(dx, dz);
    }
}

public static class FarLand
{
    /// <summary>Zellen je Seite einer Kachel.</summary>
    public const int Cells = 64;

    /// <summary>Eine Zelle Rand ringsum gehört zu jeder Kachel, damit ihre Randseiten den Nachbarn kennen.</summary>
    public const int Side = Cells + 2;

    /// <summary>Stufen; die gröbste hat Zellen von 128 Blöcken.</summary>
    public const int Levels = 7;

    /// <summary>Weiteste Fernsicht in Blöcken und größte Schärfe (<see cref="Around"/>).</summary>
    public const int MaxDistance = 16384, MaxSharpness = 256;

    public static int CellSize(int level) => 2 << level;
    public static int SpanOf(int level) => Cells * CellSize(level);

    /// <summary>Weiter weg als so viele Blöcke braucht auch die größte Schärfe keine Kachel dieser Stufe mehr.</summary>
    public static int NeededUntil(int level) => level == Levels - 1 ? MaxDistance : CellSize(level + 1) * MaxSharpness + SpanOf(level);

    /// <summary>
    /// Welche Kacheln um eine Säule zu sehen sein sollen, nahe zuerst. Sie überdecken die ganze Fläche bis <paramref name="distance"/> genau einmal, auch dort,
    /// wo echte Chunks geladen sind (die blendet der Zeichner aus). Eine Zelle ist höchstens so groß wie ihr Abstand geteilt durch <paramref name="sharpness"/>.
    /// </summary>
    public static List<FarKey> Around(int x, int z, int distance, int sharpness)
    {
        distance = System.Math.Clamp(distance, 0, MaxDistance);
        sharpness = System.Math.Min(sharpness, MaxSharpness);
        var found = new List<FarKey>();
        if (distance == 0) return found;
        const int top = Levels - 1;
        int span = SpanOf(top);
        for (int tz = Floor(z - distance, span); tz <= Floor(z + distance, span); tz++)
        for (int tx = Floor(x - distance, span); tx <= Floor(x + distance, span); tx++) Split(new FarKey(top, tx, tz));
        found.Sort((a, b) => a.Away(x, z).CompareTo(b.Away(x, z)));
        return found;

        void Split(FarKey key)
        {
            int away = key.Away(x, z);
            if (away > distance) return;
            if (key.Level == 0 || (long)key.Cell * sharpness <= away)
            {
                found.Add(key);
                return;
            }
            for (int i = 0; i < 4; i++) Split(key.Child(i));
        }
    }

    private static int Floor(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;
}

/// <summary>
/// Oberfläche einer Kachel, Zeile für Zeile mit einer Zelle Rand (<see cref="FarLand.Side"/>²). Jede Zelle steht für <see cref="FarKey.Cell"/>² Säulen.
/// </summary>
public sealed class FarTile(FarKey key)
{
    private const int N = FarLand.Side * FarLand.Side;

    public FarKey Key { get; } = key;

    /// <summary>Höhe des obersten festen Blocks.</summary>
    public readonly byte[] Ground = new byte[N];

    /// <summary>Höhe des obersten Wasserblocks, 0 ohne Wasser.</summary>
    public readonly byte[] Water = new byte[N];

    /// <summary>So viele Blöcke ragen Baumkronen (oder etwas Gebautes mit eigener Farbe) über den Boden, 0 ohne.</summary>
    public readonly byte[] Crown = new byte[N];

    /// <summary>Jahresmittel und Regen in den Bytes von <see cref="ColumnClimate"/>.</summary>
    public readonly byte[] Temperature = new byte[N], Rain = new byte[N];

    /// <summary>Ab welcher Kälte hier Schnee, Firn oder Eis liegt, 0 wo nie. Zu lesen nur mit <see cref="FarSeasons.Today"/>.</summary>
    public readonly ushort[] Frost = new ushort[N];

    /// <summary>Block, der ohne Schnee oben liegt, der, den man an Stufen von der Seite sieht, und der der Krone (0 ohne).</summary>
    public readonly ushort[] Top = new ushort[N], Flank = new ushort[N], Leaves = new ushort[N];

    /// <summary>Stelle einer Zelle in den Feldern; −1 und <see cref="FarLand.Cells"/> sind der Rand.</summary>
    public static int At(int cx, int cz) => (cz + 1) * FarLand.Side + cx + 1;

    public void Write(BinaryWriter w)
    {
        w.Write(Key.Level); w.Write(Key.X); w.Write(Key.Z);
        using var packed = new MemoryStream();
        using (var z = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true)) // ein Viertel kleiner als schnell gepackt und kostet je Kachel nur eine Millisekunde
        {
            foreach (var bytes in (ReadOnlySpan<byte[]>)[Ground, Water, Crown, Temperature, Rain]) z.Write(bytes);
            var row = new byte[N * 2];
            foreach (var ids in (ReadOnlySpan<ushort[]>)[Top, Flank, Leaves, Frost])
            {
                // erst alle unteren, dann alle oberen Hälften, das packt besser
                for (int i = 0; i < N; i++) (row[i], row[N + i]) = ((byte)ids[i], (byte)(ids[i] >> 8));
                z.Write(row);
            }
        }
        w.Write((int)packed.Length);
        w.Write(packed.GetBuffer(), 0, (int)packed.Length);
    }

    public static FarTile Read(BinaryReader r)
    {
        var tile = new FarTile(new FarKey(r.ReadByte(), r.ReadInt32(), r.ReadInt32()));
        if (tile.Key.Level >= FarLand.Levels) throw new InvalidDataException("Fernland: unbekannte Stufe");
        int size = r.ReadInt32();
        if (size is < 0 or > N * 14) throw new InvalidDataException("Fernland: falsche Länge");
        using var z = new System.IO.Compression.DeflateStream(new MemoryStream(r.ReadBytes(size)), System.IO.Compression.CompressionMode.Decompress);
        foreach (var bytes in (ReadOnlySpan<byte[]>)[tile.Ground, tile.Water, tile.Crown, tile.Temperature, tile.Rain]) z.ReadExactly(bytes);
        var row = new byte[N * 2];
        foreach (var ids in (ReadOnlySpan<ushort[]>)[tile.Top, tile.Flank, tile.Leaves, tile.Frost])
        {
            z.ReadExactly(row);
            for (int i = 0; i < N; i++) ids[i] = (ushort)(row[i] | row[N + i] << 8);
        }
        return tile;
    }
}
