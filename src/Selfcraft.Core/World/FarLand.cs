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

/// <summary>Eine Schicht in der Wand einer Zelle: ihr Block und die Höhe des untersten, der noch dazugehört.</summary>
public readonly record struct FarLayer(ushort Block, byte Low);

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

    /// <summary>Wie stark Ebbe und Flut am Wasser dieser Zelle wirken (<see cref="Tides"/>), 0 bis 255; 0 ohne Meer.</summary>
    public readonly byte[] Tide = new byte[N];

    /// <summary>
    /// So viele Blöcke Luft liegen zwischen Boden und Krone: Das Laub füllt <c>Ground + Under + 1</c> bis <c>Ground + Crown</c>, bei 0 bis zum Boden. Wo eine
    /// Krone steht, ist es immer kleiner als <see cref="Crown"/>. Ohne Krone, aber mit Stamm (<see cref="Wood"/>) reicht dieser so hoch. Nur bis zur Stufe
    /// <see cref="UnderUntil"/>, in gröberen 0.
    /// </summary>
    public readonly byte[] Under = new byte[N];

    /// <summary>
    /// Ist diese Krone aus festem Stoff (<see cref="Leaves"/>): ein Felsbogen, eine Brücke, ein Dach? Dann ist <see cref="Flank"/> der Block an ihren Seiten und von unten, und
    /// auf ihr liegt Schnee wie auf dem Boden.
    /// </summary>
    public static bool IsSolid(ushort leaves) => leaves != 0 && Maps.MapGround.SeenAs(leaves) == Maps.MapGround.Seen.Solid;

    /// <summary>
    /// Stamm einer Zelle bis zur Stufe <see cref="WoodUntil"/>, höchstens einer: sein Block (0 ohne) und seine Säule (<see cref="StemOf"/>). Er steht von
    /// <c>Ground + 1</c> bis <c>Ground + Under</c>.
    /// </summary>
    public readonly ushort[] Wood = new ushort[N];
    public readonly byte[] Stem = new byte[N];

    /// <summary>Bis zu diesen Stufen kennt eine Kachel die Unterkante der Kronen und die Stämme; der Zeichner richtet sich danach.</summary>
    public const int UnderUntil = 2, WoodUntil = 1;

    /// <summary>In <see cref="Stem"/>: Der Stamm füllt 2 × 2 Säulen. Er kann einen Block über die Zelle hinausragen.</summary>
    public const byte ThickStem = 64;

    /// <summary>Lage eines Stamms in seiner Zelle: Blöcke ab ihrer Ecke mit dem kleinsten x und z, bei einem dicken die seiner kleinsten Säule.</summary>
    public static byte StemOf(int x, int z, bool thick) => (byte)(x | z << 3 | (thick ? ThickStem : 0));

    /// <summary>
    /// Laubstreu auf dem Boden, 0 bis 31 wie in <see cref="ColumnClimate"/>, 0 unter Wasser. Sie hängt an der Erzeugung und nicht an den Bäumen: Auch auf einer
    /// Rodung liegt sie noch. Nur bis zur Stufe <see cref="LitterUntil"/>, in gröberen 0 (dort schätzt der Zeichner).
    /// </summary>
    public readonly byte[] Litter = new byte[N];

    /// <summary>Bis zu diesen Stufen kennt eine Kachel die Laubstreu und die Schichten der Wände.</summary>
    public const int LitterUntil = 2, LayersUntil = 2;

    /// <summary>Jahresmittel und Regen in den Bytes von <see cref="ColumnClimate"/>.</summary>
    public readonly byte[] Temperature = new byte[N], Rain = new byte[N];

    /// <summary>Ab welcher Kälte hier Schnee, Firn oder Eis liegt, 0 wo nie. Zu lesen nur mit <see cref="FarSeasons.Today"/>.</summary>
    public readonly ushort[] Frost = new ushort[N];

    /// <summary>Block, der ohne Schnee oben liegt, der, den man an Stufen von der Seite sieht, und der der Krone (0 ohne).</summary>
    public readonly ushort[] Top = new ushort[N], Flank = new ushort[N], Leaves = new ushort[N];

    /// <summary>Stelle einer Zelle in den Feldern; −1 und <see cref="FarLand.Cells"/> sind der Rand.</summary>
    public static int At(int cx, int cz) => (cz + 1) * FarLand.Side + cx + 1;

    // Schichten: nur wenige Zellen haben welche, alle stehen hintereinander
    private FarLayer[] _layers = [];
    private int[]? _first;
    private byte[]? _count;
    private int _used;

    /// <summary>So viele Schichten hat eine Zelle höchstens (darunter geht die letzte weiter), und so viele alle Zellen zusammen.</summary>
    public const int LayersPerCell = 24, LayersPerTile = 16384;

    /// <summary>
    /// Was man an der Wand dieser Zelle sieht, von oben nach unten: Die erste Schicht beginnt bei <see cref="Ground"/>, jede weitere gleich unter der vorigen,
    /// die letzte gilt auch noch darunter. Leer, wo keine steile Stufe ist: Dort gilt <see cref="Flank"/>.
    /// </summary>
    public ReadOnlySpan<FarLayer> LayersAt(int i) => _count is null ? default : _layers.AsSpan(_first![i], _count[i]);

    /// <summary>Setzt die Schichten einer Zelle. Ist die Kachel voll, bleibt es für sie bei <see cref="Flank"/>.</summary>
    public void SetLayers(int i, ReadOnlySpan<FarLayer> layers)
    {
        if (layers.Length > LayersPerCell) layers = layers[..LayersPerCell];
        if (_used + layers.Length > LayersPerTile) layers = default;
        if (layers.IsEmpty && _count is null) return;
        (_first, _count) = (_first ?? new int[N], _count ?? new byte[N]);
        if (_used + layers.Length > _layers.Length) Array.Resize(ref _layers, System.Math.Min(LayersPerTile, System.Math.Max(256, (_used + layers.Length) * 2)));
        layers.CopyTo(_layers.AsSpan(_used));
        (_first[i], _count[i]) = (_used, (byte)layers.Length);
        _used += layers.Length;
    }

    public void Write(BinaryWriter w)
    {
        w.Write(Key.Level); w.Write(Key.X); w.Write(Key.Z);
        using var packed = new MemoryStream();
        using (var z = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true)) // ein Viertel kleiner als schnell gepackt und kostet je Kachel nur eine Millisekunde
        {
            foreach (var bytes in (ReadOnlySpan<byte[]>)[Ground, Water, Tide, Crown, Under, Stem, Litter, Temperature, Rain]) z.Write(bytes);
            var row = new byte[N * 2];
            foreach (var ids in (ReadOnlySpan<ushort[]>)[Top, Flank, Leaves, Wood, Frost])
            {
                // erst alle unteren, dann alle oberen Hälften, das packt besser
                for (int i = 0; i < N; i++) (row[i], row[N + i]) = ((byte)ids[i], (byte)(ids[i] >> 8));
                z.Write(row);
            }
            if (Key.Level <= LayersUntil) WriteLayers(z);
        }
        w.Write((int)packed.Length);
        w.Write(packed.GetBuffer(), 0, (int)packed.Length);
    }

    public static FarTile Read(BinaryReader r)
    {
        var tile = new FarTile(new FarKey(r.ReadByte(), r.ReadInt32(), r.ReadInt32()));
        if (tile.Key.Level >= FarLand.Levels) throw new InvalidDataException("Fernland: unbekannte Stufe");
        int size = r.ReadInt32();
        if (size is < 0 or > N * 21 + LayersPerTile * 3) throw new InvalidDataException("Fernland: falsche Länge");
        using var z = new System.IO.Compression.DeflateStream(new MemoryStream(r.ReadBytes(size)), System.IO.Compression.CompressionMode.Decompress);
        foreach (var bytes in (ReadOnlySpan<byte[]>)[tile.Ground, tile.Water, tile.Tide, tile.Crown, tile.Under, tile.Stem, tile.Litter, tile.Temperature, tile.Rain]) z.ReadExactly(bytes);
        var row = new byte[N * 2];
        foreach (var ids in (ReadOnlySpan<ushort[]>)[tile.Top, tile.Flank, tile.Leaves, tile.Wood, tile.Frost])
        {
            z.ReadExactly(row);
            for (int i = 0; i < N; i++) ids[i] = (ushort)(row[i] | row[N + i] << 8);
        }
        if (tile.Key.Level <= LayersUntil) tile.ReadLayers(z);
        return tile;
    }

    /// <summary>Erst wie viele Schichten jede Zelle hat, dann ihre Blöcke, dann ihre Höhen: Nachbarn haben oft dieselben.</summary>
    private void WriteLayers(Stream to)
    {
        to.Write(_count ?? new byte[N]);
        int n = 0;
        var row = new byte[_used * 3];
        for (int k = 0; k < 3; k++)
        for (int i = 0; i < N; i++)
            foreach (var layer in LayersAt(i)) row[n++] = k == 0 ? (byte)layer.Block : k == 1 ? (byte)(layer.Block >> 8) : layer.Low;
        to.Write(row, 0, n);
    }

    private void ReadLayers(Stream from)
    {
        var count = new byte[N];
        from.ReadExactly(count);
        int all = 0;
        foreach (byte c in count) all += c <= LayersPerCell ? c : throw new InvalidDataException("Fernland: zu viele Schichten in einer Zelle");
        if (all == 0) return;
        if (all > LayersPerTile) throw new InvalidDataException("Fernland: zu viele Schichten");
        var row = new byte[all * 3];
        from.ReadExactly(row);
        (_layers, _first, _count, _used) = (new FarLayer[all], new int[N], count, all);
        for (int i = 0; i < all; i++) _layers[i] = new FarLayer((ushort)(row[i] | row[all + i] << 8), row[2 * all + i]);
        for (int i = 0, at = 0; i < N; at += count[i++]) _first[i] = at;
    }
}
