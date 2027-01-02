using System.IO.Compression;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Würfel aus 32×32×32 Blöcken. Ein Chunk, der nur aus einer Blockart besteht (Luft, Stein),
/// belegt keinen Speicher für die Blöcke, bis er verändert wird.
/// </summary>
public sealed partial class Chunk
{
    private const int S = WorldConstants.ChunkSize;

    private ushort[]? _blocks;
    private ushort _uniform;
    private bool _shared; // _blocks gehört vielleicht noch einem anderen: vor dem Schreiben abschreiben (SharedBlocks)

    // Je Säule: 1 + höchste Stelle eines Blocks, der Licht schluckt (0 = keiner). Gibt es genau dann, wenn _blocks da ist.
    private byte[]? _tops;

    /// <summary>Grafik-Plan, Teil 4: Klima je Säule für die Farben (nur im Netz, nicht gespeichert); siehe <see cref="ColumnClimate"/>.</summary>
    public byte[]? Climate { get; set; }

    /// <summary>Stellen, die mit den Jahreszeiten frieren und tauen (nur auf dem Server, nicht gespeichert); <c>null</c> ohne solche.</summary>
    public SeasonSpots? Season { get; set; }

    // Umbau Schritt 7: Formen der gemeißelten Blöcke je Index (siehe Chiseled). Wird bei jeder Änderung als neues Wörterbuch mit neuen
    // Feldern ersetzt, nie verändert, damit Hintergrund-Threads (Netzbau) ohne Sperre lesen können.
    private Dictionary<int, byte[]>? _shapes;

    /// <summary>Umbau Schritt 7, Teil 4: Wasser in gemeißelten Blöcken (Index → Stufe 0–7 wie <see cref="BlockRegistry.FlowLevel"/>), Kopie beim Schreiben.</summary>
    private Dictionary<int, byte>? _wet;

    /// <summary>Konstruktionsblöcke mit Verkleidung oder Kabel (Index → Eintrag, siehe <see cref="Constructs"/>), Kopie beim Schreiben.</summary>
    private Dictionary<int, byte>? _inlays;

    /// <summary>Auflagen auf Blockflächen (Index → sechs Einträge, siehe <see cref="Overlays"/>), Kopie beim Schreiben; auch die sechs Einträge ändern sich nie.</summary>
    private Dictionary<int, ushort[]>? _overlays;

    public Chunk(ChunkPos pos, ushort fill = BlockIds.Air)
    {
        Pos = pos;
        _uniform = fill;
    }

    public ChunkPos Pos { get; }

    /// <summary>Vom Spieler verändert, wird dauerhaft gespeichert.</summary>
    public bool Modified { get; set; }

    /// <summary>Seit dem letzten Speichern verändert.</summary>
    public bool Dirty { get; set; }

    /// <summary>Zählt jede Änderung an Blöcken und Formen: Wer etwas aus ihnen gerechnet hat (<see cref="LightSpots"/>), sieht daran, ob es noch gilt.</summary>
    public int Changes { get; private set; }

    public bool IsUniform => _blocks is null;

    public ushort UniformBlock => _uniform;

    /// <summary>Alle Blöcke am Stück (Reihenfolge wie <see cref="Index"/>), leer bei einem gleichförmigen Chunk. Nur lesen.</summary>
    internal ReadOnlySpan<ushort> Blocks => _blocks;

    public static int Index(int x, int y, int z) => (y * S + z) * S + x;

    /// <summary>Feld für die Blöcke. Festgehaltene Felder hielten fast doppelt so viel Speicher, ohne belegten Gewinn bei den Bildzeiten.</summary>
    private static ushort[] NewBlocks() => new ushort[WorldConstants.ChunkVolume];

    public ushort Get(int x, int y, int z) => _blocks is null ? _uniform : _blocks[Index(x, y, z)];

    public void Set(int x, int y, int z, ushort id)
    {
        if (_blocks is null)
        {
            if (id == _uniform) return;
            Unfold();
        }
        else Own();
        _blocks![Index(x, y, z)] = id;
        Changes++;
        if (_shapes is not null && !Chiseled.Is(id) && _shapes.ContainsKey(Index(x, y, z))) SetShape(x, y, z, null);
        if (_wet is not null && !Chiseled.Is(id) && _wet.ContainsKey(Index(x, y, z))) SetWater(x, y, z, -1);
        if (_inlays is not null && _inlays.ContainsKey(Index(x, y, z)) && !Constructs.Keeps(id)) SetInlay(x, y, z, 0);
        if (_overlays is not null && _overlays.TryGetValue(Index(x, y, z), out var over)) KeepOverlays(x, y, z, over, id);

        // Säulenhöhe nachführen
        int col = z * S + x;
        int top = _tops![col];
        if (BlockRegistry.Opacity(id) > 0)
        {
            if (y + 1 > top) _tops[col] = (byte)(y + 1);
        }
        else if (y + 1 == top)
        {
            int ny = y - 1;
            while (ny >= 0 && BlockRegistry.Opacity(_blocks[Index(x, ny, z)]) == 0) ny--;
            _tops[col] = (byte)(ny + 1);
        }
    }

    /// <summary>Legt das Feld der Blöcke an.</summary>
    private void Unfold()
    {
        var blocks = NewBlocks();
        Array.Fill(blocks, _uniform);
        _tops = new byte[S * S];
        if (BlockRegistry.Opacity(_uniform) > 0) Array.Fill(_tops, (byte)S);
        _blocks = blocks;
    }

    /// <summary>Form des gemeißelten Blocks an der Stelle (Bits nach <see cref="Chiseled.Index"/>), null = keine (voller Block).</summary>
    public byte[]? ShapeAt(int x, int y, int z) => _shapes?.GetValueOrDefault(Index(x, y, z));

    /// <summary>Alle Formen dieses Chunks (Index nach <see cref="Index"/>), null = keine. Nur lesen.</summary>
    public IReadOnlyDictionary<int, byte[]>? Shapes => _shapes;

    /// <summary>Setzt die Form an der Stelle (null entfernt sie). Das Feld wird übernommen und darf danach nicht mehr verändert werden.</summary>
    public void SetShape(int x, int y, int z, byte[]? bits)
    {
        var shapes = _shapes is null ? new Dictionary<int, byte[]>() : new Dictionary<int, byte[]>(_shapes);
        if (bits is null) shapes.Remove(Index(x, y, z));
        else shapes[Index(x, y, z)] = bits;
        _shapes = shapes.Count == 0 ? null : shapes;
        Changes++;
        if (bits is null && _wet is not null && _wet.ContainsKey(Index(x, y, z))) SetWater(x, y, z, -1);
    }

    /// <summary>
    /// Viele Formen auf einmal, für die Welterzeugung (ein Wrack hat Hunderte): einzeln kopierte jede das ganze Verzeichnis. Wo <c>Wet</c> steht, ist Quellwasser im Block.
    /// Die Blöcke müssen schon gemeißelte sein.
    /// </summary>
    internal void SetShapes(IReadOnlyList<(short At, byte[] Bits, bool Wet)> cells)
    {
        if (cells.Count == 0) return;
        var shapes = _shapes is null ? new Dictionary<int, byte[]>(cells.Count) : new Dictionary<int, byte[]>(_shapes);
        var wet = _wet is null ? new Dictionary<int, byte>() : new Dictionary<int, byte>(_wet);
        foreach (var (at, bits, water) in cells)
        {
            shapes[at] = bits;
            if (water) wet[at] = 0;
            else wet.Remove(at);
        }
        _shapes = shapes;
        _wet = wet.Count == 0 ? null : wet;
        Changes++;
    }

    /// <summary>Teil 4: Wasserstufe im gemeißelten Block an der Stelle (0 = Quelle, 1–7 fließend), −1 = trocken.</summary>
    public int WaterAt(int x, int y, int z) => _wet is not null && _wet.TryGetValue(Index(x, y, z), out byte l) ? l : -1;

    /// <summary>Alles Wasser in gemeißelten Blöcken dieses Chunks, null = keins. Nur lesen.</summary>
    public IReadOnlyDictionary<int, byte>? Wet => _wet;

    /// <summary>Setzt die Wasserstufe im gemeißelten Block (−1 = trocken).</summary>
    public void SetWater(int x, int y, int z, int level)
    {
        var wet = _wet is null ? new Dictionary<int, byte>() : new Dictionary<int, byte>(_wet);
        if (level < 0) wet.Remove(Index(x, y, z));
        else wet[Index(x, y, z)] = (byte)level;
        _wet = wet.Count == 0 ? null : wet;
    }

    /// <summary>Konstruktionsblock an der Stelle: Eintrag mit seinem Kabel (<see cref="Constructs"/>), 0 = keiner.</summary>
    public byte InlayAt(int x, int y, int z) => _inlays is not null && _inlays.TryGetValue(Index(x, y, z), out byte v) ? v : (byte)0;

    /// <summary>Alle Einträge dieses Chunks, null = keine. Nur lesen.</summary>
    public IReadOnlyDictionary<int, byte>? Inlays => _inlays;

    /// <summary>Setzt den Eintrag an der Stelle (0 entfernt ihn).</summary>
    public void SetInlay(int x, int y, int z, byte value)
    {
        var inlays = _inlays is null ? new Dictionary<int, byte>() : new Dictionary<int, byte>(_inlays);
        if (value == 0) inlays.Remove(Index(x, y, z));
        else inlays[Index(x, y, z)] = value;
        _inlays = inlays.Count == 0 ? null : inlays;
    }

    /// <summary>Die sechs Auflagen des Blocks an der Stelle, null = keine. Nur lesen.</summary>
    public ushort[]? OverlaysAt(int x, int y, int z) => _overlays?.GetValueOrDefault(Index(x, y, z));

    /// <summary>Alle Auflagen dieses Chunks (Index nach <see cref="Index"/>), null = keine. Nur lesen.</summary>
    public IReadOnlyDictionary<int, ushort[]>? AllOverlays => _overlays;

    /// <summary>Setzt die sechs Auflagen des Blocks an der Stelle (null entfernt sie). Das Feld wird übernommen und darf danach nicht mehr verändert werden.</summary>
    public void SetOverlays(int x, int y, int z, ushort[]? six)
    {
        bool none = six is null || Array.TrueForAll(six, e => e == 0);
        if (none && _overlays is null) return;
        if (_blocks is null) Unfold(); // ein Chunk mit Auflagen wird nie gleichförmig gespeichert
        var overlays = _overlays is null ? [] : new Dictionary<int, ushort[]>(_overlays);
        if (none) overlays.Remove(Index(x, y, z));
        else overlays[Index(x, y, z)] = six!;
        _overlays = overlays.Count == 0 ? null : overlays;
        Changes++;
    }

    /// <summary>Setzt eine Auflage (0 entfernt sie); die Seite zählt wie in <see cref="Overlays"/>.</summary>
    public void SetOverlay(int x, int y, int z, int face, ushort entry)
    {
        SetOverlays(x, y, z, Content.Mosaics.With(OverlaysAt(x, y, z), face, entry));
    }

    /// <summary>Weltentstehung: alle Auflagen auf einmal, statt je Fläche das Wörterbuch abzuschreiben. Was schon da ist, bleibt.</summary>
    public void AddOverlays(Dictionary<int, ushort[]> more)
    {
        if (more.Count == 0) return;
        if (_blocks is null) Unfold();
        if (_overlays is not null)
            foreach (var (index, six) in _overlays) more[index] = six;
        _overlays = more;
        Changes++;
    }

    /// <summary>Hier steht jetzt ein anderer Block: Es bleibt, was er trägt.</summary>
    private void KeepOverlays(int x, int y, int z, ushort[] six, ushort id)
    {
        if (Array.TrueForAll(six[..Overlays.Faces], e => e == 0 || Overlays.Holds(id, e))) return;
        SetOverlays(x, y, z, Content.Mosaics.Where(six, e => Overlays.Holds(id, e)));
    }

    /// <summary>1 + höchste Stelle (0–31) eines Blocks in der Säule, der Licht schluckt; 0, wenn keiner da ist.</summary>
    public int TopLightBlocker(int x, int z)
    {
        var tops = _tops;
        var blocks = _blocks;
        if (blocks is null || tops is null) return BlockRegistry.Opacity(_uniform) > 0 ? S : 0;
        return tops[z * S + x];
    }

    private static byte[] ComputeTops(ushort[] blocks)
    {
        var tops = new byte[S * S];
        for (int z = 0; z < S; z++)
        for (int x = 0; x < S; x++)
        {
            int y = S - 1;
            while (y >= 0 && BlockRegistry.Opacity(blocks[Index(x, y, z)]) == 0) y--;
            tops[z * S + x] = (byte)(y + 1);
        }
        return tops;
    }

    /// <summary>Kopiert alle Blöcke in ein Feld der Länge <see cref="WorldConstants.ChunkVolume"/>.</summary>
    public void CopyTo(Span<ushort> target)
    {
        if (_blocks is null) target[..WorldConstants.ChunkVolume].Fill(_uniform);
        else _blocks.CopyTo(target);
    }

    /// <summary>Fasst den Chunk wieder zusammen, wenn alle Blöcke gleich sind.</summary>
    public void Compact()
    {
        if (_blocks is null || _shapes is not null || _inlays is not null || _overlays is not null) return;
        ushort first = _blocks[0];
        if (_blocks.AsSpan().IndexOfAnyExcept(first) < 0)
        {
            _uniform = first;
            _blocks = null;
            _tops = null;
            _shared = false;
        }
    }

    /// <summary>Vor jedem Schreiben in <see cref="_blocks"/>: Ein geteiltes Feld wird erst abgeschrieben (<see cref="SharedBlocks"/>).</summary>
    private void Own()
    {
        if (!_shared || _blocks is null) return;
        _blocks = (ushort[])_blocks.Clone();
        _shared = false;
    }

    /// <summary>Legt die Blöcke für das Spiel im selben Programm aus (<see cref="SharedBlocks"/>).</summary>
    internal void Offer()
    {
        if (_blocks is null) return;
        _shared = true; // vor dem Auslegen: Von da an schreibt niemand mehr in dieses Feld
        SharedBlocks.Offer(Pos, _blocks);
    }

    /// <summary>Nimmt das ausgelegte Feld, wenn es dieselben Blöcke enthält wie das eigene, eben ausgepackte.</summary>
    internal void Adopt()
    {
        if (_blocks is null || SharedBlocks.Take(Pos, _blocks) is not { } same) return;
        _shared = true;
        _blocks = same;
    }

    /// <summary>Für Prüfungen und den Probelauf: Liegen beide Chunks auf demselben Feld?</summary>
    public bool SharesWith(Chunk other) => _blocks is not null && ReferenceEquals(_blocks, other._blocks);

    public Chunk Clone()
    {
        var c = new Chunk(Pos, _uniform) { Modified = Modified, _shapes = _shapes, _wet = _wet, _inlays = _inlays, _overlays = _overlays };
        if (_blocks is not null)
        {
            c._blocks = (ushort[])_blocks.Clone();
            c._tops = (byte[])_tops!.Clone();
        }
        return c;
    }

    // ---- Speichern und Übertragen ----

    private const byte FormatUniform = 1;
    private const byte FormatDeflate = 2;
    private const byte FormatDeflateShapes = 3; // Umbau Schritt 7: nach den Blöcken die Formen der gemeißelten Blöcke
    private const byte FormatDeflateShapesWater = 4; // Teil 4: danach das Wasser in ihnen
    private const byte FormatDeflateAll = 5; // danach die Konstruktionsblöcke; Formen und Wasser dürfen dann auch leer sein
    private const byte FormatDeflateOverlays = 6; // danach die Auflagen auf den Blockflächen; alles davor darf leer sein
    private const byte FormatDeflateMosaics = 7; // danach die Bilder der Mosaike, jedes nur einmal

    /// <summary>Schreibt den Inhalt kompakt (gleichförmig oder komprimiert).</summary>
    public byte[] Serialize()
    {
        Compact();
        using var ms = new MemoryStream();
        if (_blocks is null)
        {
            ms.WriteByte(FormatUniform);
            ms.WriteByte((byte)(_uniform & 0xFF));
            ms.WriteByte((byte)(_uniform >> 8));
            return ms.ToArray();
        }

        var shapes = _shapes;
        var wet = _wet;
        var inlays = _inlays;
        var overlays = _overlays;
        ms.WriteByte(HasMosaics(overlays) ? FormatDeflateMosaics : overlays is not null ? FormatDeflateOverlays : inlays is not null ? FormatDeflateAll : shapes is null ? FormatDeflate : wet is null ? FormatDeflateShapes : FormatDeflateShapesWater);
        using (var z = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
        {
            z.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(_blocks.AsSpan()));
            if (shapes is not null || inlays is not null || overlays is not null)
            {
                using var w = new BinaryWriter(z, System.Text.Encoding.UTF8, leaveOpen: true);
                w.Write(shapes?.Count ?? 0);
                foreach (var (index, bits) in shapes ?? [])
                {
                    w.Write(index);
                    w.Write(bits);
                }
                if (wet is not null || inlays is not null || overlays is not null) WriteBytes(w, wet);
                if (inlays is not null || overlays is not null) WriteBytes(w, inlays);
                if (overlays is not null) WriteOverlays(w, overlays);
            }
        }
        return ms.ToArray();
    }

    private static void WriteBytes(BinaryWriter w, Dictionary<int, byte>? values)
    {
        w.Write(values?.Count ?? 0);
        foreach (var (index, value) in values ?? [])
        {
            w.Write(index);
            w.Write(value);
        }
    }

    /// <summary>Je Block die Stelle, welche Seiten belegt sind, und deren Einträge.</summary>
    private static void WriteOverlays(BinaryWriter w, Dictionary<int, ushort[]> overlays)
    {
        w.Write(overlays.Count);
        foreach (var (index, six) in overlays)
        {
            byte sides = 0;
            for (int f = 0; f < Overlays.Faces; f++)
                if (six[f] != 0) sides |= (byte)(1 << f);
            w.Write((ushort)index);
            w.Write(sides);
            foreach (ushort entry in six.AsSpan(0, Overlays.Faces))
                if (entry != 0) w.Write(entry);
        }
        if (HasMosaics(overlays)) WriteMosaics(w, overlays);
    }

    private static bool HasMosaics(Dictionary<int, ushort[]>? overlays)
    {
        foreach (var six in overlays?.Values ?? (IEnumerable<ushort[]>)[])
            if (six.Length > Overlays.Faces) return true;
        return false;
    }

    /// <summary>Alle verschiedenen Bilder, dann je Mosaikseite die Nummer ihres Bilds, in der Reihenfolge der Auflagen. Ein Boden aus lauter gleichen Feldern kostet so fast nichts.</summary>
    private static void WriteMosaics(BinaryWriter w, Dictionary<int, ushort[]> overlays)
    {
        var numbers = new Dictionary<string, int>();
        var pictures = new List<byte[]>();
        var used = new List<int>();
        foreach (var six in overlays.Values)
            for (int f = 0; f < Overlays.Faces; f++)
            {
                if (Content.Mosaics.PictureAt(six, f) is not { } picture) continue;
                string key = Convert.ToBase64String(picture);
                if (!numbers.TryGetValue(key, out int number))
                {
                    numbers[key] = number = pictures.Count;
                    pictures.Add(picture);
                }
                used.Add(number);
            }
        w.Write(pictures.Count);
        foreach (var picture in pictures) w.Write(picture);
        w.Write(used.Count);
        foreach (int number in used) w.Write(number);
    }

    /// <summary>Liest, was <see cref="WriteMosaics"/> schrieb, zu den Mosaikseiten in derselben Reihenfolge.</summary>
    private static byte[]?[] ReadMosaics(BinaryReader r)
    {
        int count = r.ReadInt32();
        if (count is < 0 or > WorldConstants.ChunkVolume * Overlays.Faces) throw new InvalidDataException("Zu viele Mosaike");
        var pictures = new List<byte[]>();
        for (int i = 0; i < count; i++)
        {
            pictures.Add(r.ReadBytes(Content.Mosaics.Cells));
            if (pictures[^1].Length != Content.Mosaics.Cells) throw new InvalidDataException("Ein Mosaik bricht ab");
        }
        int sides = r.ReadInt32();
        if (sides is < 0 or > WorldConstants.ChunkVolume * Overlays.Faces) throw new InvalidDataException("Zu viele Mosaike");
        var used = new byte[]?[sides];
        for (int i = 0; i < sides; i++)
            used[i] = r.ReadInt32() is var number && number >= 0 && number < pictures.Count && Content.Mosaics.Valid(pictures[number]) ? pictures[number] : null;
        return used;
    }

    private static Dictionary<int, ushort[]>? ReadOverlays(BinaryReader r, ushort[] blocks, bool mosaics)
    {
        int count = r.ReadInt32();
        var overlays = new Dictionary<int, ushort[]>();
        var laid = new List<(int Index, int Face, ushort Entry)>();
        for (int i = 0; i < count; i++)
        {
            int index = r.ReadUInt16(), sides = r.ReadByte();
            var six = new ushort[Overlays.Faces];
            bool any = false;
            for (int f = 0; f < six.Length; f++)
            {
                if ((sides >> f & 1) == 0) continue;
                ushort entry = r.ReadUInt16();
                if (Content.Mosaics.Is(entry))
                {
                    laid.Add((index, f, entry)); // ihre Bilder folgen am Ende
                    continue;
                }
                if (index >= blocks.Length || !Overlays.IsEntry(entry) || !Overlays.Holds(blocks[index], entry)) continue;
                six[f] = entry;
                any = true;
            }
            if (any) overlays[index] = six;
        }
        var pictures = mosaics ? ReadMosaics(r) : [];
        for (int i = 0; i < laid.Count && i < pictures.Length; i++)
        {
            var (index, face, entry) = laid[i];
            if (pictures[i] is { } picture && index < blocks.Length && Overlays.Holds(blocks[index], entry))
                overlays[index] = Content.Mosaics.With(overlays.GetValueOrDefault(index), face, entry, picture);
        }
        return overlays.Count == 0 ? null : overlays;
    }

    /// <summary>Liest, was <see cref="WriteBytes"/> schrieb, und behält nur Gültiges; null, wenn nichts bleibt.</summary>
    private static Dictionary<int, byte>? ReadBytes(BinaryReader r, Func<int, byte, bool> valid)
    {
        int count = r.ReadInt32();
        var values = new Dictionary<int, byte>();
        for (int i = 0; i < count; i++)
        {
            int index = r.ReadInt32();
            byte value = r.ReadByte();
            if (index >= 0 && index < WorldConstants.ChunkVolume && valid(index, value)) values[index] = value;
        }
        return values.Count == 0 ? null : values;
    }

    public static Chunk Deserialize(ChunkPos pos, ReadOnlySpan<byte> data)
    {
        if (data.Length < 1) throw new InvalidDataException("Chunk-Daten leer");
        switch (data[0])
        {
            case FormatUniform:
                if (data.Length < 3) throw new InvalidDataException("Chunk-Daten zu kurz");
                return new Chunk(pos, (ushort)(data[1] | data[2] << 8));

            case FormatDeflate:
            case FormatDeflateShapes:
            case FormatDeflateShapesWater:
            case FormatDeflateAll:
            case FormatDeflateOverlays:
            case FormatDeflateMosaics:
            {
                var blocks = NewBlocks();
                var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(blocks.AsSpan());
                using var ms = new MemoryStream(data[1..].ToArray());
                using var z = new ZLibStream(ms, CompressionMode.Decompress);
                z.ReadExactly(bytes);
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (!BlockRegistry.Exists(blocks[i])) blocks[i] = Stoves.Retired(blocks[i]) ?? BlockIds.Stone; // alte Herde bleiben Herde
                }
                var c = new Chunk(pos) { _blocks = blocks, _tops = ComputeTops(blocks) };
                if (data[0] is FormatDeflateShapes or FormatDeflateShapesWater or FormatDeflateAll or FormatDeflateOverlays or FormatDeflateMosaics)
                {
                    using var r = new BinaryReader(z, System.Text.Encoding.UTF8, leaveOpen: true);
                    int count = r.ReadInt32();
                    var shapes = new Dictionary<int, byte[]>(count);
                    for (int i = 0; i < count; i++)
                    {
                        int index = r.ReadInt32();
                        var bits = r.ReadBytes(Chiseled.Bytes);
                        // Nur zu einem gemeißelten Block an derselben Stelle (sonst verworfen)
                        if (bits.Length == Chiseled.Bytes && index >= 0 && index < blocks.Length && Chiseled.Is(blocks[index])) shapes[index] = bits;
                    }
                    if (shapes.Count > 0) c._shapes = shapes;
                    if (data[0] != FormatDeflateShapes) c._wet = ReadBytes(r, (index, level) => shapes.ContainsKey(index) && level <= BlockIds.WaterFlowLevels);
                    if (data[0] is FormatDeflateAll or FormatDeflateOverlays or FormatDeflateMosaics) c._inlays = ReadBytes(r, (index, inlay) => Constructs.IsInlay(inlay) && Constructs.Keeps(blocks[index]));
                    if (data[0] is FormatDeflateOverlays or FormatDeflateMosaics) c._overlays = ReadOverlays(r, blocks, mosaics: data[0] == FormatDeflateMosaics);
                }
                // bis zum Ende: Erst dort vergleicht der Entpacker die Prüfsumme und bemerkt gekippte Bits
                Span<byte> rest = stackalloc byte[64];
                while (z.Read(rest) > 0) { }
                return c;
            }

            default:
                throw new InvalidDataException($"Unbekanntes Chunk-Format {data[0]}");
        }
    }
}
