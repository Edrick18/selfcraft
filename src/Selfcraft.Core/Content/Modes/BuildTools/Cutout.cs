using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Was ein Gegenstand in einem Behälter bei sich trägt, obwohl im Spielstand nur eine Nummer an ihm steht: Der Inhalt reist hier mit.</summary>
public sealed class CarriedGoods
{
    /// <summary>Feld im Behälter.</summary>
    public int Slot { get; set; }

    /// <summary>Gefüllte Tasche, Speicherzelle oder Rüstung aus Teilen: was darin steckt.</summary>
    public List<SavedContainer.SavedStack>? Inside { get; set; }

    /// <summary>Umgebaute Schusswaffe: Teile und ihre Beschaffenheit.</summary>
    public List<int[]>? Gun { get; set; }

    /// <summary>Buch oder Pergament.</summary>
    public string? Title { get; set; }
    public List<string>? Pages { get; set; }
    public string? Author { get; set; }
    public string? Transcriber { get; set; }

    /// <summary>Foto, Druck oder Karte: Art (<see cref="PictureKind"/>), Punkte und die Nummer, die das Bild in seiner Welt hat. Titel und Urheber stehen oben.</summary>
    public int Kind { get; set; }
    public byte[]? Picture { get; set; }
    public int Number { get; set; }

    /// <summary>Ein Album: je Seite das Bild, der Gegenstand in <see cref="Inside"/>.</summary>
    public List<CarriedGoods>? Leaves { get; set; }
}

/// <summary>Alles an einer Stelle, was nicht in der Blockkennung steht. Wird nach dem Anlegen nicht mehr verändert.</summary>
public sealed record CellMore
{
    public byte[]? Shape { get; init; }

    /// <summary>Wasser im gemeißelten Block, −1 = trocken.</summary>
    public int Water { get; init; } = -1;

    public byte Inlay { get; init; }
    public ushort[]? Overlays { get; init; }

    /// <summary>Inhalt, Schildtext und Einstellungen; sein Ort zählt nicht.</summary>
    public SavedContainer? Box { get; init; }

    public IReadOnlyList<CarriedGoods> Goods { get; init; } = [];

    /// <summary>Farbe der Schrift auf einem Schild, 0 = Ruß.</summary>
    public byte SignPaint { get; init; }

    /// <summary>Am Fuß eines Wegweisers: acht Texte und ihr Pigment.</summary>
    public string[]? Post { get; init; }
    public int PostPigment { get; init; }

    /// <summary>Farbe der Wolldecke auf dem Fußende eines Betts, −1 = keine.</summary>
    public int Blanket { get; init; } = -1;

    public bool IsNothing => Shape is null && Water < 0 && Inlay == 0 && Overlays is null && Box is null && SignPaint == 0 && Post is null && Blanket < 0;
}

/// <summary>
/// Ein ausgeschnittenes Stück Welt: die Zwischenablage der Bauwerkzeuge und der Inhalt einer Vorlage. Unveränderlich; Drehen und Spiegeln geben ein neues.
/// </summary>
public sealed class Cutout
{
    private readonly ushort[] _blocks;
    private readonly Dictionary<int, CellMore> _more;

    public Cutout(int sizeX, int sizeY, int sizeZ, ushort[] blocks, Dictionary<int, CellMore> more)
    {
        if (blocks.Length != sizeX * sizeY * sizeZ) throw new ArgumentException("Größe und Blöcke passen nicht zusammen", nameof(blocks));
        (SizeX, SizeY, SizeZ, _blocks, _more) = (sizeX, sizeY, sizeZ, blocks, more);
    }

    public int SizeX { get; }
    public int SizeY { get; }
    public int SizeZ { get; }

    public int Volume => _blocks.Length;

    public IReadOnlyList<ushort> Blocks => _blocks;
    public IReadOnlyDictionary<int, CellMore> More => _more;

    /// <summary>Wie viele Stellen nicht leer sind.</summary>
    public int Filled => _blocks.Count(b => b != BlockIds.Air);

    public int Index(int x, int y, int z) => (y * SizeZ + z) * SizeX + x;

    public ushort At(int x, int y, int z) => _blocks[Index(x, y, z)];

    public CellMore? MoreAt(int x, int y, int z) => _more.GetValueOrDefault(Index(x, y, z));

    /// <summary>Eine Kugel oder ein Zylinder aus einem Stoff, zur Vorschau; gebaut wird am Server nach denselben Regeln.</summary>
    public static Cutout Round(bool ball, int radius, int height, bool hollow, ushort block)
    {
        int side = 2 * radius + 1, tall = ball ? side : height;
        var blocks = new ushort[side * tall * side];
        int at = 0;
        for (int y = 0; y < tall; y++)
        for (int z = -radius; z <= radius; z++)
        for (int x = -radius; x <= radius; x++, at++)
        {
            int dy = ball ? y - radius : 0;
            if (BuildRules.InBall(x, dy, z, radius) && !(hollow && BuildRules.InBall(x, dy, z, radius - 1))) blocks[at] = block;
        }
        return new Cutout(side, tall, side, blocks, []);
    }

    /// <summary>In eine eigene leere Welt gestellt, um es zu zeichnen: die untere Nordwestecke steht dort bei <paramref name="min"/>.</summary>
    public ChunkMap Laid(Math.BlockPos min)
    {
        var map = new ChunkMap();
        var at = new List<ushort>();
        var ids = new List<ushort>();
        foreach (var (pos, part) in BuildBox.At(min, SizeX, SizeY, SizeZ).Chunks())
        {
            at.Clear();
            ids.Clear();
            Dictionary<ushort, CellMore>? more = null;
            for (int y = part.Min.Y; y <= part.Max.Y; y++)
            for (int z = part.Min.Z; z <= part.Max.Z; z++)
            for (int x = part.Min.X; x <= part.Max.X; x++)
            {
                int from = Index(x - min.X, y - min.Y, z - min.Z);
                if (_blocks[from] == BlockIds.Air) continue;
                const int m = WorldConstants.ChunkMask;
                ushort index = (ushort)Chunk.Index(x & m, y & m, z & m);
                at.Add(index);
                ids.Add(_blocks[from]);
                if (_more.TryGetValue(from, out var detail)) (more ??= [])[index] = detail;
            }
            var chunk = new Chunk(pos);
            chunk.Apply(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(at), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(ids), more);
            map.PutChunk(chunk);
        }
        return map;
    }

    // ---------------- Drehen und Spiegeln ----------------

    /// <summary>Um <paramref name="quarters"/> Vierteldrehungen im Uhrzeigersinn, von oben gesehen.</summary>
    public Cutout Turned(int quarters)
    {
        var now = this;
        for (int i = quarters & 3; i > 0; i--) now = now.TurnedOnce();
        return now;
    }

    private Cutout TurnedOnce() => Changed(SizeZ, SizeX, (x, z) => (SizeZ - 1 - z, x), Turning.Turn, m => m with
    {
        Shape = m.Shape is null ? null : Turning.TurnShape(m.Shape),
        Overlays = m.Overlays is null ? null : Turning.TurnOverlays(m.Overlays),
        Post = m.Post is null ? null : Turning.TurnEight(m.Post),
    });

    /// <summary>Osten und Westen vertauscht, oder Norden und Süden (<paramref name="northSouth"/>).</summary>
    public Cutout Mirrored(bool northSouth = false)
    {
        var once = Changed(SizeX, SizeZ, (x, z) => (SizeX - 1 - x, z), Turning.Mirror, m => m with
        {
            Shape = m.Shape is null ? null : Turning.MirrorShape(m.Shape),
            Overlays = m.Overlays is null ? null : Turning.MirrorOverlays(m.Overlays),
            Post = m.Post is null ? null : Turning.MirrorEight(m.Post),
        });
        MoveWallPieces(once);
        return northSouth ? once.Turned(2) : once;
    }

    /// <summary>
    /// Rahmen und Blätter an der Wand trägt ihr Feld unten links, die übrigen sind nur Platzhalter. Im Spiegel läge es rechts: Es tauscht den Platz mit dem
    /// anderen Ende der unteren Reihe. Ragt das Stück aus dem Bereich, bleibt es, wie es ist.
    /// </summary>
    private void MoveWallPieces(Cutout mirrored)
    {
        for (int i = 0; i < _blocks.Length; i++)
        {
            ushort id = _blocks[i];
            if (!StudioIds.IsWallMain(id) || StudioIds.ShapeOf(id).Wide < 2) continue;
            int x = i % SizeX, z = i / SizeX % SizeZ, y = i / SizeX / SizeZ, far = StudioIds.ShapeOf(id).Wide - 1;
            var (rx, rz) = StudioIds.Right(StudioIds.Facing(id));
            int ex = x + rx * far, ez = z + rz * far;
            if (ex < 0 || ex >= SizeX || ez < 0 || ez >= SizeZ || !StudioIds.IsFiller(_blocks[(y * SizeZ + ez) * SizeX + ex])) continue;
            int from = (y * SizeZ + z) * SizeX + SizeX - 1 - x, to = (y * SizeZ + ez) * SizeX + SizeX - 1 - ex;
            (mirrored._blocks[from], mirrored._blocks[to]) = (mirrored._blocks[to], mirrored._blocks[from]);
            if (mirrored._more.Remove(from, out var carried)) mirrored._more[to] = carried;
        }
    }

    private Cutout Changed(int sizeX, int sizeZ, Func<int, int, (int X, int Z)> place, Func<ushort, ushort> turn, Func<CellMore, CellMore> detail)
    {
        var ids = new Dictionary<ushort, ushort>();
        var blocks = new ushort[_blocks.Length];
        var more = new Dictionary<int, CellMore>(_more.Count);
        int from = 0;
        for (int y = 0; y < SizeY; y++)
        for (int z = 0; z < SizeZ; z++)
        for (int x = 0; x < SizeX; x++, from++)
        {
            ushort id = _blocks[from];
            if (!ids.TryGetValue(id, out ushort to)) ids[id] = to = turn(id);
            var (nx, nz) = place(x, z);
            int at = (y * sizeZ + nz) * sizeX + nx;
            blocks[at] = to;
            if (_more.Count > 0 && _more.TryGetValue(from, out var m)) more[at] = detail(m);
        }
        return new Cutout(sizeX, SizeY, sizeZ, blocks, more);
    }

    // ---------------- Als Datei und im Netz ----------------

    /// <summary>Kennzeichen am Anfang jeder Vorlage und die Fassung des Formats dahinter.</summary>
    private static ReadOnlySpan<byte> Magic => "SCBAU"u8;
    private const byte Version = 1;

    /// <summary>Gepackt ist eine Vorlage höchstens so groß, ausgepackt höchstens so: Mehr liest niemand, auch wenn die Datei es behauptet.</summary>
    public const int MaxPacked = 12 << 20, MaxPlain = 64 << 20;

    private const int Head = 5 + 1 + 6 + 8; // Kennzeichen, Fassung, Größe, Prüfsumme

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault, MaxDepth = 12 };

    public byte[] ToBytes()
    {
        var plain = new MemoryStream();
        var w = new BinaryWriter(plain);
        foreach (ushort b in _blocks) w.Write(b);
        w.Write(_more.Count);
        foreach (var (at, m) in _more.OrderBy(m => m.Key))
        {
            w.Write(at);
            w.Write((byte)((m.Shape is null ? 0 : 1) | (m.Water < 0 ? 0 : 2) | (m.Inlay == 0 ? 0 : 4) | (m.Overlays is null ? 0 : 8) | (m.Box is null ? 0 : 16)
                           | (m.SignPaint == 0 ? 0 : 32) | (m.Post is null ? 0 : 64) | (m.Blanket < 0 ? 0 : 128)));
            if (m.Shape is not null) w.Write(m.Shape);
            if (m.Water >= 0) w.Write((byte)m.Water);
            if (m.Inlay != 0) w.Write(m.Inlay);
            if (m.Overlays is not null) foreach (ushort o in m.Overlays) w.Write(o);
            if (m.Box is not null)
            {
                Put(w, JsonSerializer.SerializeToUtf8Bytes(m.Box, Json));
                Put(w, JsonSerializer.SerializeToUtf8Bytes(m.Goods, Json));
            }
            if (m.SignPaint != 0) w.Write(m.SignPaint);
            if (m.Post is not null)
            {
                foreach (string line in m.Post) w.Write(line);
                w.Write((byte)m.PostPigment);
            }
            if (m.Blanket >= 0) w.Write((byte)m.Blanket);
        }
        var body = plain.GetBuffer().AsSpan(0, (int)plain.Length);
        var packed = new MemoryStream();
        packed.Write(Magic);
        packed.WriteByte(Version);
        Span<byte> size = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(size, (ushort)SizeX);
        BinaryPrimitives.WriteUInt16LittleEndian(size[2..], (ushort)SizeY);
        BinaryPrimitives.WriteUInt16LittleEndian(size[4..], (ushort)SizeZ);
        packed.Write(size);
        packed.Write(SHA256.HashData(body).AsSpan(0, 8));
        using (var z = new DeflateStream(packed, CompressionLevel.Fastest, leaveOpen: true)) z.Write(body);
        return packed.ToArray();

        static void Put(BinaryWriter w, byte[] data)
        {
            w.Write(data.Length);
            w.Write(data);
        }
    }

    /// <summary>Die Größe aus dem Anfang einer Datei, null, wenn es keine Vorlage ist (oder eine aus einer neueren Fassung).</summary>
    public static (int X, int Y, int Z)? SizeOf(ReadOnlySpan<byte> start)
    {
        if (start.Length < Head || !start[..5].SequenceEqual(Magic) || start[5] != Version) return null;
        int Side(ReadOnlySpan<byte> s, int at) => BinaryPrimitives.ReadUInt16LittleEndian(s[at..]);
        var (x, y, z) = (Side(start, 6), Side(start, 8), Side(start, 10));
        return x is < 1 or > BuildRules.MaxSide || y is < 1 or > BuildRules.MaxSide || z is < 1 or > BuildRules.MaxSide || (long)x * y * z > BuildRules.MaxCells ? null : (x, y, z);
    }

    /// <summary>
    /// Liest eine Vorlage und prüft sie ganz, gleich woher sie kommt: Unbekannte Blöcke und Gegenstände, falsche Längen, eine falsche Prüfsumme und alles, was
    /// über die Grenzen geht, weisen sie ab. Der Satz der Ausnahme ist für den Spieler.
    /// </summary>
    public static Cutout FromBytes(byte[] data)
    {
        if (data.Length > MaxPacked) throw new InvalidDataException("Die Vorlage ist zu groß.");
        if (SizeOf(data) is not { } size) throw new InvalidDataException("Das ist keine Vorlage, oder sie stammt aus einer neueren Fassung.");
        try
        {
            var body = Unpack(data.AsSpan(Head).ToArray());
            if (!SHA256.HashData(body).AsSpan(0, 8).SequenceEqual(data.AsSpan(12, 8))) throw new InvalidDataException("Die Vorlage ist beschädigt.");
            return Read(size, body);
        }
        catch (Exception e) when (e is EndOfStreamException or JsonException or FormatException or ArgumentException or NotSupportedException or OverflowException)
        {
            throw new InvalidDataException("Die Vorlage ist beschädigt.", e);
        }
    }

    private static byte[] Unpack(byte[] packed)
    {
        using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        var plain = new MemoryStream();
        var buffer = new byte[81920];
        for (int n; (n = z.Read(buffer)) > 0;)
        {
            if (plain.Length + n > MaxPlain) throw new InvalidDataException("Die Vorlage ist zu groß.");
            plain.Write(buffer, 0, n);
        }
        return plain.ToArray();
    }

    private static Cutout Read((int X, int Y, int Z) size, byte[] body)
    {
        var r = new BinaryReader(new MemoryStream(body));
        var blocks = new ushort[size.X * size.Y * size.Z];
        for (int i = 0; i < blocks.Length; i++)
        {
            ushort id = blocks[i] = r.ReadUInt16();
            if (id != BlockIds.Air && !BlockRegistry.Exists(id)) throw new InvalidDataException($"Die Vorlage enthält einen unbekannten Block ({id}).");
        }
        int count = r.ReadInt32();
        if (count < 0 || count > blocks.Length) throw new InvalidDataException("Die Vorlage ist beschädigt.");
        var more = new Dictionary<int, CellMore>(count);
        for (int i = 0; i < count; i++)
        {
            int at = r.ReadInt32(), has = r.ReadByte();
            if (at < 0 || at >= blocks.Length) throw new InvalidDataException("Die Vorlage ist beschädigt.");
            ushort id = blocks[at];
            var m = new CellMore
            {
                Shape = (has & 1) != 0 ? Exactly(r, Chiseled.Bytes) : null,
                Water = (has & 2) != 0 ? r.ReadByte() : -1,
                Inlay = (has & 4) != 0 ? r.ReadByte() : (byte)0,
                Overlays = (has & 8) != 0 ? ReadSides(r) : null,
                Box = (has & 16) != 0 ? JsonSerializer.Deserialize<SavedContainer>(Part(r), Json) : null,
                Goods = (has & 16) != 0 ? JsonSerializer.Deserialize<List<CarriedGoods>>(Part(r), Json) ?? [] : [],
                SignPaint = (has & 32) != 0 ? r.ReadByte() : (byte)0,
                Post = (has & 64) != 0 ? [.. Enumerable.Range(0, WritingIds.Directions).Select(_ => r.ReadString())] : null,
                PostPigment = (has & 64) != 0 ? r.ReadByte() : 0,
                Blanket = (has & 128) != 0 ? r.ReadByte() : -1,
            };
            if (CutoutCheck.Wrong(id, m) is { } wrong) throw new InvalidDataException(wrong);
            more[at] = CutoutCheck.Neutral(id, m);
        }
        if (r.BaseStream.Position != body.Length) throw new InvalidDataException("Die Vorlage ist beschädigt.");
        return new Cutout(size.X, size.Y, size.Z, blocks, more);

        static byte[] Part(BinaryReader r)
        {
            int n = r.ReadInt32();
            return n is < 0 or > 1 << 20 ? throw new InvalidDataException("Die Vorlage ist beschädigt.") : Exactly(r, n);
        }

        // die sechs Auflagen und, wo ein Mosaik liegt, seine Steine dahinter
        static ushort[] ReadSides(BinaryReader r)
        {
            var six = new ushort[Overlays.Faces];
            for (int f = 0; f < six.Length; f++) six[f] = r.ReadUInt16();
            int length = Mosaics.LengthOf(six);
            Array.Resize(ref six, length);
            for (int i = Overlays.Faces; i < length; i++) six[i] = r.ReadUInt16();
            return six;
        }
        static byte[] Exactly(BinaryReader r, int n) => r.ReadBytes(n) is var b && b.Length == n ? b : throw new EndOfStreamException();
    }
}
