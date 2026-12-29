using System.IO.Compression;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Maps;

/// <summary>
/// Eine Kachel der Karte: 256 × 256 Säulen (8 × 8 Chunks), genau eine Datei. Nur der Spiel-Thread schreibt hinein; der Hintergrund liest
/// mit, ohne zu sperren (im schlimmsten Fall sieht er eine Säule halb neu und baut das Bild gleich noch einmal).
/// </summary>
public sealed class MapTile(int x, int z)
{
    public const int Shift = 8, Size = 1 << Shift, Chunks = Size / WorldConstants.ChunkSize;

    /// <summary>Kachel in der Kachelzählung (Weltkoordinate geteilt durch <see cref="Size"/>).</summary>
    public int X { get; } = x;
    public int Z { get; } = z;

    internal readonly ushort[] Blocks = new ushort[Size * Size];
    internal readonly byte[] Tops = new byte[Size * Size], Grounds = new byte[Size * Size];

    /// <summary>1, wo Schnee auf der Säule liegt (<see cref="MapGround.Snowy"/>); eigen, weil die Kennungen alle 16 Bit brauchen.</summary>
    internal readonly byte[] Snow = new byte[Size * Size];

    /// <summary>Die Säule an dieser Stelle der Kachel.</summary>
    internal MapColumn Column(int i) => new(Blocks[i] | (Snow[i] != 0 ? MapGround.Snowy : 0), Tops[i], Grounds[i]);

    /// <summary>Klima je Chunk an seinen vier Ecken: Temperatur und Regen wie in <see cref="ColumnClimate"/>.</summary>
    internal readonly byte[] Climate = new byte[Chunks * Chunks * 8];

    /// <summary>Erkundete Chunks, ein Bit je Chunk (Zeile × 8 + Spalte).</summary>
    public ulong Explored { get; internal set; }

    /// <summary>Seit dem letzten Speichern verändert.</summary>
    public bool Dirty { get; internal set; }

    /// <summary>
    /// Stand des Inhalts. Jede Änderung zieht eine neue Nummer, die keine andere Kachel je hatte: Eine vergessene und neu geladene Kachel kann so nie
    /// zufällig den Stand einer alten Übersicht tragen.
    /// </summary>
    public int Version { get; private set; } = Interlocked.Increment(ref _versions);

    private static int _versions;

    private void Changed() => Version = Interlocked.Increment(ref _versions);

    internal long LastUsed;

    /// <summary>Speicher einer geladenen Kachel in Bytes.</summary>
    public const int Bytes = Size * Size * 5 + Chunks * Chunks * 8;

    public static ulong ChunkBit(int cx, int cz) => 1UL << ((cz & Chunks - 1) * Chunks + (cx & Chunks - 1));

    public bool Knows(int cx, int cz) => (Explored & ChunkBit(cx, cz)) != 0;

    /// <summary>Die Säule an der Weltstelle (sie muss in dieser Kachel liegen), null = nicht erkundet.</summary>
    public MapColumn? At(int wx, int wz)
    {
        if (!Knows(wx >> WorldConstants.ChunkShift, wz >> WorldConstants.ChunkShift)) return null;
        int i = (wz & Size - 1) * Size + (wx & Size - 1);
        return Column(i);
    }

    /// <summary>Trägt einen Chunk ein; wahr, wenn sich dadurch etwas geändert hat.</summary>
    internal bool Put(int cx, int cz, ReadOnlySpan<MapColumn> columns, byte[]? climate)
    {
        const int s = WorldConstants.ChunkSize;
        int lx = cx & Chunks - 1, lz = cz & Chunks - 1;
        bool changed = !Knows(cx, cz);
        for (int z = 0; z < s; z++)
        {
            int row = (lz * s + z) * Size + lx * s;
            for (int x = 0; x < s; x++)
            {
                var c = columns[z * s + x];
                int i = row + x;
                if (Column(i) == c) continue;
                (Blocks[i], Snow[i], Tops[i], Grounds[i]) = ((ushort)c.Block, (byte)((c.Block & MapGround.Snowy) != 0 ? 1 : 0), c.Top, c.Ground);
                changed = true;
            }
        }
        if (climate is { Length: ColumnClimate.Size })
        {
            int at = (lz * Chunks + lx) * 8;
            for (int corner = 0; corner < 4; corner++)
            {
                int i = (corner >> 1) * (s - 1) * s + (corner & 1) * (s - 1);
                (Climate[at + corner * 2], Climate[at + corner * 2 + 1]) = (climate[i], climate[s * s + i]);
            }
        }
        Explored |= ChunkBit(cx, cz);
        if (!changed) return false;
        Changed();
        return Dirty = true;
    }

    /// <summary>Übernimmt aus einer später geladenen Fassung alles, was hier noch fehlt; das hier Gesehene ist neuer und bleibt.</summary>
    internal void FillFrom(MapTile older)
    {
        const int s = WorldConstants.ChunkSize;
        for (int c = 0; c < Chunks * Chunks; c++)
        {
            ulong bit = 1UL << c;
            if ((Explored & bit) != 0 || (older.Explored & bit) == 0) continue;
            int lx = c % Chunks, lz = c / Chunks;
            for (int z = 0; z < s; z++)
            {
                int row = (lz * s + z) * Size + lx * s;
                Array.Copy(older.Blocks, row, Blocks, row, s);
                Array.Copy(older.Snow, row, Snow, row, s);
                Array.Copy(older.Tops, row, Tops, row, s);
                Array.Copy(older.Grounds, row, Grounds, row, s);
            }
            Array.Copy(older.Climate, c * 8, Climate, c * 8, 8);
            Explored |= bit;
            Changed();
        }
    }

    internal MapTile Copy()
    {
        var t = new MapTile(X, Z) { Explored = Explored };
        Blocks.CopyTo(t.Blocks, 0);
        Snow.CopyTo(t.Snow, 0);
        Tops.CopyTo(t.Tops, 0);
        Grounds.CopyTo(t.Grounds, 0);
        Climate.CopyTo(t.Climate, 0);
        return t;
    }

    /// <summary>Klima an der Säule (lokal 0–255) wie in <see cref="ColumnClimate"/>, zwischen den vier Ecken ihres Chunks gemittelt.</summary>
    internal (int Temperature, int Rain) ClimateAt(int x, int z)
    {
        const int s = WorldConstants.ChunkSize;
        int at = (z / s * Chunks + x / s) * 8;
        if (Climate[at] == 0) return (156, 128); // kein Klima gemeldet: gemäßigt
        const int n = s - 1;
        int u = x % s, v = z % s;
        int Lerp(int k) => ((Climate[at + k] * (n - u) + Climate[at + 2 + k] * u) * (n - v) + (Climate[at + 4 + k] * (n - u) + Climate[at + 6 + k] * u) * v
                            + n * n / 2) / (n * n);
        return (Lerp(0), Lerp(1));
    }

    // ---------------- Datei ----------------

    private const uint Magic = 0x324B5343; // „CSK2“

    /// <summary>„CSK1“ (bis 0.29): Der Schnee steckte in Bit 15 der Kennung. Wird weiter gelesen, damit die erkundete Karte bleibt.</summary>
    private const uint OldMagic = 0x314B5343;

    /// <summary>
    /// Datei: Kennung, Länge der Übersicht, Übersicht gepackt (für kleine Maßstäbe reicht sie, der Rest bleibt ungelesen), alles gepackt.
    /// Höhen stehen als Unterschied zur Nachbarsäule, das packt sich auf etwa ein Drittel.
    /// </summary>
    public byte[] Serialize()
    {
        var overview = MapOverview.Of(this);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Magic);
        var head = Pack([BitConverter.GetBytes(Explored), overview.Data]);
        w.Write(head.Length);
        w.Write(head);
        var low = new byte[Size * Size];
        var high = new byte[Size * Size];
        var tops = new byte[Size * Size];
        var under = new byte[Size * Size];
        for (int i = 0; i < low.Length; i++)
        {
            low[i] = (byte)Blocks[i];
            high[i] = (byte)(Blocks[i] >> 8);
            tops[i] = (byte)(Tops[i] - (i % Size == 0 ? 0 : Tops[i - 1]));
            under[i] = (byte)(Tops[i] - Grounds[i]);
        }
        w.Write(Pack([BitConverter.GetBytes(Explored), Climate, low, high, Snow, tops, under]));
        w.Flush();
        return ms.ToArray();
    }

    private static byte[] Pack(byte[][] parts)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            foreach (var part in parts) z.Write(part);
        return ms.ToArray();
    }

    private static void Unpack(Stream packed, byte[][] parts)
    {
        using var z = new ZLibStream(packed, CompressionMode.Decompress, leaveOpen: true);
        foreach (var part in parts) z.ReadExactly(part);
        if (z.ReadByte() >= 0) throw new InvalidDataException("Kartenkachel zu lang"); // liest bis zur Prüfsumme
    }

    /// <summary>Nur die Übersicht am Anfang der Datei. Wirft bei kaputten Daten.</summary>
    internal static MapOverview ReadOverview(Stream file)
    {
        var explored = new byte[8];
        var data = new byte[MapOverview.Bytes];
        Unpack(new MemoryStream(ReadHead(file, out _)), [explored, data]);
        return new MapOverview(data) { Explored = BitConverter.ToUInt64(explored) };
    }

    private static byte[] ReadHead(Stream file, out bool old)
    {
        var start = new byte[8];
        file.ReadExactly(start);
        int length = BitConverter.ToInt32(start, 4);
        uint magic = BitConverter.ToUInt32(start);
        old = magic == OldMagic;
        if (magic != Magic && !old || length is < 1 or > 1 << 20) throw new InvalidDataException("Keine Kartenkachel");
        var head = new byte[length];
        file.ReadExactly(head);
        return head;
    }

    /// <summary>Die ganze Kachel. Wirft bei kaputten Daten.</summary>
    public static MapTile Deserialize(int x, int z, Stream file)
    {
        ReadHead(file, out bool old);
        var t = new MapTile(x, z);
        var explored = new byte[8];
        var low = new byte[Size * Size];
        var high = new byte[Size * Size];
        Unpack(file, old ? [explored, t.Climate, low, high, t.Tops, t.Grounds] : [explored, t.Climate, low, high, t.Snow, t.Tops, t.Grounds]);
        for (int i = 0; i < low.Length; i++)
        {
            ushort block = (ushort)(low[i] | high[i] << 8);
            if (old && (block & 0x8000) != 0) (t.Snow[i], block) = (1, (ushort)(block & 0x7FFF));
            t.Blocks[i] = BlockRegistry.Exists(block) ? block : BlockIds.Air;
            if (i % Size != 0) t.Tops[i] += t.Tops[i - 1];
            t.Grounds[i] = (byte)(t.Tops[i] - t.Grounds[i]);
        }
        t.Explored = BitConverter.ToUInt64(explored);
        return t;
    }
}

/// <summary>
/// Übersicht einer Kachel für kleine Maßstäbe: 64 × 64 Punkte zu je 4 × 4 Säulen mit Farbe, Höhe, Bodenhöhe und Art. Sie bleibt im Speicher,
/// wenn die Kachel selbst längst wieder auf der Platte liegt.
/// </summary>
public sealed class MapOverview(byte[] data)
{
    public const int Step = 4, Side = MapTile.Size / Step, Fields = 6, Bytes = Side * Side * Fields;

    /// <summary>Je Punkt: Rot, Grün, Blau, Höhe, Bodenhöhe, Art.</summary>
    internal readonly byte[] Data = data;

    public ulong Explored { get; internal set; }

    /// <summary>Stand der Kachel, aus dem sie entstand (<see cref="MapTile.Version"/>); −1 = von der Platte.</summary>
    internal int Version = -1;
    internal long LastUsed;

    public static MapOverview Of(MapTile tile)
    {
        var o = new MapOverview(new byte[Bytes]) { Explored = tile.Explored, Version = tile.Version };
        var votes = new int[16];
        for (int oz = 0; oz < Side; oz++)
        for (int ox = 0; ox < Side; ox++)
        {
            if ((o.Explored & MapTile.ChunkBit(ox * Step / WorldConstants.ChunkSize, oz * Step / WorldConstants.ChunkSize)) == 0) continue;
            int r = 0, g = 0, b = 0, top = 0, ground = 0;
            Array.Clear(votes);
            var (temperature, rain) = tile.ClimateAt(ox * Step, oz * Step);
            for (int z = 0; z < Step; z++)
            for (int x = 0; x < Step; x++)
            {
                int lx = ox * Step + x, lz = oz * Step + z, i = lz * MapTile.Size + lx;
                var column = tile.Column(i);
                int rgb = MapPalette.ColorOf(column, temperature, rain, 16);
                r += rgb >> 16; g += rgb >> 8 & 255; b += rgb & 255;
                top += column.Top;
                ground += column.Ground;
                votes[(int)MapGround.KindOf(column.Block)]++;
            }
            const int n = Step * Step;
            int at = (oz * Side + ox) * Fields;
            (o.Data[at], o.Data[at + 1], o.Data[at + 2]) = ((byte)(r / n), (byte)(g / n), (byte)(b / n));
            (o.Data[at + 3], o.Data[at + 4], o.Data[at + 5]) = ((byte)((top + n / 2) / n), (byte)((ground + n / 2) / n), (byte)Winner(votes));
        }
        return o;
    }

    /// <summary>Häufigste Art; Gebautes zählt doppelt, sonst verschwände jedes Haus im Umland.</summary>
    internal static int Winner(Span<int> votes)
    {
        votes[(int)MapKind.Built] *= 2;
        int best = 1;
        for (int k = 2; k < votes.Length; k++)
            if (votes[k] > votes[best]) best = k;
        return votes[best] == 0 ? 0 : best;
    }
}
