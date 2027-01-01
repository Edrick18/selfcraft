using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Lesender Zugriff auf Blöcke in Weltkoordinaten.</summary>
public interface IBlockAccess
{
    /// <summary>Block an der Stelle. Außerhalb geladener Chunks: <see cref="BlockIds.Air"/>.</summary>
    ushort GetBlock(int x, int y, int z);

    /// <summary>Ist der Chunk an dieser Stelle geladen?</summary>
    bool IsLoaded(int x, int y, int z);
}

/// <summary>Eine Welt, die ihre Uhr kennt und damit den Wind an ihren Windrädern (<see cref="Rotors.Power"/>).</summary>
public interface IWindAccess
{
    /// <summary>Die Windlage jetzt an dieser Säule, 0 (Flaute) bis 1 (Sturm).</summary>
    double MillWind(int x, int z);
}

/// <summary>Eine Welt, die weiß, wie hoch das Meer gerade steht (<see cref="Tides"/>); nur <see cref="Waters"/> fragt danach.</summary>
public interface ITideAccess
{
    /// <summary>Höhe der Meeresfläche an dieser Säule, <see cref="Tides.High"/>, wo nichts sinkt.</summary>
    double SeaAt(int x, int z);
}

/// <summary>Liefert Chunks nach Position (Welt oder eine Auswahl für Hintergrund-Threads).</summary>
public interface IChunkSource
{
    Chunk? GetChunk(ChunkPos pos);
}

/// <summary>Feste Auswahl von Chunks, damit Hintergrund-Threads ohne das Wörterbuch der Welt auskommen.</summary>
public sealed class ChunkSet : IChunkSource, IBlockAccess
{
    private readonly Dictionary<ChunkPos, Chunk> _chunks = new();

    public void Add(Chunk chunk) => _chunks[chunk.Pos] = chunk;

    public Chunk? GetChunk(ChunkPos pos) => _chunks.GetValueOrDefault(pos);

    public ushort GetBlock(int x, int y, int z)
    {
        const int m = WorldConstants.ChunkMask;
        return WorldConstants.IsInsideHeight(y) && GetChunk(new BlockPos(x, y, z).Chunk) is { } c ? c.Get(x & m, y & m, z & m) : BlockIds.Air;
    }

    public bool IsLoaded(int x, int y, int z) => !WorldConstants.IsInsideHeight(y) || _chunks.ContainsKey(new BlockPos(x, y, z).Chunk);

    /// <summary>Alle Chunks der Säulen um (cx, cz) im Umkreis <paramref name="radius"/>, über die ganze Höhe.</summary>
    public static ChunkSet Columns(IChunkSource source, int cx, int cz, int radius)
    {
        var set = new ChunkSet();
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
        {
            var c = source.GetChunk(new ChunkPos(cx + dx, cy, cz + dz));
            if (c is not null) set.Add(c);
        }
        return set;
    }
}

/// <summary>Blöcke in einem Wörterbuch aus Chunks, gemeinsame Grundlage für Server- und Client-Welt.</summary>
/// <summary>Welt mit Formen gemeißelter Blöcke (Umbau Schritt 7): Zusammenstöße und Blickstrahl richten sich nach den Würfeln.</summary>
public interface IShapeAccess
{
    /// <summary>Form des gemeißelten Blocks an der Stelle (siehe <see cref="Chiseled"/>), null = voller Block.</summary>
    byte[]? ShapeAt(BlockPos p);
}

public class ChunkMap : IBlockAccess, IChunkSource, IShapeAccess, IInlayAccess, IWireAccess, IWindAccess, ITideAccess
{
    /// <summary>Woher der Wind kommt: Server und Spiel hängen hier ihren Kalender an; ohne ihn weht der mittlere Wind.</summary>
    public Func<int, int, double>? WindSource { get; set; }

    double IWindAccess.MillWind(int x, int z) => WindSource?.Invoke(x, z) ?? Winds.MeanForce;

    /// <summary>Der Stand des Meeres; Server und Spiel setzen ihn nach ihrem Kalender.</summary>
    public Tide Tide { get; set; } = Tide.None;

    public double SeaAt(int x, int z)
    {
        if (Tide.Drop == 0) return Tides.High;
        var corners = TideCorners.In(GetChunk(new BlockPos(x, WorldConstants.SeaLevel, z).Chunk)?.Climate);
        if (corners.Still) return Tides.High;
        const int m = WorldConstants.ChunkMask;
        var (share, mean) = corners.At((x & m) + 0.5, (z & m) + 0.5);
        return Tide.LevelAt(share, mean);
    }

    /// <summary>Alle Freileitungen, auch dort, wo gerade kein Chunk geladen ist (<see cref="Overheads"/>).</summary>
    public WireMap Wires { get; } = new();

    public IReadOnlyList<Wire> WiresAt(BlockPos p) => Wires.At(p);

    /// <summary>Freie Stützbalken zwischen zwei Punkten (Content/Handcraft).</summary>
    public Content.BeamMap Beams { get; } = new();

    /// <summary>Hängebrücken, Zugbrücken, Tragseile und Wurfhaken (Content/Spans).</summary>
    public Content.SpanMap Spans { get; } = new();

    protected readonly Dictionary<ChunkPos, Chunk> Chunks = new();

    public int Count => Chunks.Count;

    public IEnumerable<Chunk> All => Chunks.Values;

    public Chunk? GetChunk(ChunkPos pos) => Chunks.GetValueOrDefault(pos);

    public bool HasChunk(ChunkPos pos) => Chunks.ContainsKey(pos);

    public void PutChunk(Chunk chunk) => Chunks[chunk.Pos] = chunk;

    public bool RemoveChunk(ChunkPos pos) => Chunks.Remove(pos);

    public ushort GetBlock(int x, int y, int z)
    {
        if (!WorldConstants.IsInsideHeight(y)) return BlockIds.Air;
        var c = GetChunk(new BlockPos(x, y, z).Chunk);
        if (c is null) return BlockIds.Air;
        const int m = WorldConstants.ChunkMask;
        return c.Get(x & m, y & m, z & m);
    }

    public ushort GetBlock(BlockPos p) => GetBlock(p.X, p.Y, p.Z);

    public bool IsLoaded(int x, int y, int z)
    {
        if (!WorldConstants.IsInsideHeight(y)) return true;
        return HasChunk(new BlockPos(x, y, z).Chunk);
    }

    /// <summary>Setzt einen Block. Gibt den alten Block zurück oder null, wenn der Chunk fehlt.</summary>
    public ushort? SetBlock(BlockPos p, ushort id)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return null;
        var c = GetChunk(p.Chunk);
        if (c is null) return null;
        const int m = WorldConstants.ChunkMask;
        ushort old = c.Get(p.X & m, p.Y & m, p.Z & m);
        c.Set(p.X & m, p.Y & m, p.Z & m, id);
        return old;
    }

    /// <summary>Form des gemeißelten Blocks an der Stelle, null = keine oder Chunk fehlt (Umbau Schritt 7).</summary>
    public byte[]? ShapeAt(BlockPos p)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return null;
        const int m = WorldConstants.ChunkMask;
        return GetChunk(p.Chunk)?.ShapeAt(p.X & m, p.Y & m, p.Z & m);
    }

    /// <summary>Setzt die Form an der Stelle (null entfernt sie). Falsch, wenn der Chunk fehlt.</summary>
    public bool SetShape(BlockPos p, byte[]? bits)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return false;
        var c = GetChunk(p.Chunk);
        if (c is null) return false;
        const int m = WorldConstants.ChunkMask;
        c.SetShape(p.X & m, p.Y & m, p.Z & m, bits);
        return true;
    }

    /// <summary>Konstruktionsblock an der Stelle: Eintrag mit seinem Kabel (<see cref="Constructs"/>), 0 = keiner oder Chunk fehlt.</summary>
    public byte InlayAt(BlockPos p)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return 0;
        const int m = WorldConstants.ChunkMask;
        return GetChunk(p.Chunk)?.InlayAt(p.X & m, p.Y & m, p.Z & m) ?? 0;
    }

    /// <summary>Setzt den Eintrag des Konstruktionsblocks (0 entfernt ihn). Falsch, wenn der Chunk fehlt.</summary>
    public bool SetInlay(BlockPos p, byte value)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return false;
        var c = GetChunk(p.Chunk);
        if (c is null) return false;
        const int m = WorldConstants.ChunkMask;
        c.SetInlay(p.X & m, p.Y & m, p.Z & m, value);
        return true;
    }

    /// <summary>Die Auflagen des Blocks an der Stelle (<see cref="Overlays"/>), null = keine oder Chunk fehlt.</summary>
    public ushort[]? OverlaysAt(BlockPos p)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return null;
        const int m = WorldConstants.ChunkMask;
        return GetChunk(p.Chunk)?.OverlaysAt(p.X & m, p.Y & m, p.Z & m);
    }

    /// <summary>Auflage auf einer Seite des Blocks, 0 = keine.</summary>
    public ushort OverlayAt(BlockPos p, int face) => OverlaysAt(p) is { } six ? six[face] : (ushort)0;

    /// <summary>Setzt die sechs Auflagen des Blocks (null entfernt sie). Falsch, wenn der Chunk fehlt.</summary>
    public bool SetOverlays(BlockPos p, ushort[]? six)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return false;
        var c = GetChunk(p.Chunk);
        if (c is null) return false;
        const int m = WorldConstants.ChunkMask;
        c.SetOverlays(p.X & m, p.Y & m, p.Z & m, six);
        return true;
    }

    /// <summary>Umbau Schritt 7, Teil 4: Wasserstufe im gemeißelten Block (−1 = trocken).</summary>
    public int ShapeWaterAt(BlockPos p)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return -1;
        const int m = WorldConstants.ChunkMask;
        return GetChunk(p.Chunk)?.WaterAt(p.X & m, p.Y & m, p.Z & m) ?? -1;
    }

    /// <summary>Setzt die Wasserstufe im gemeißelten Block (−1 = trocken). Falsch, wenn der Chunk fehlt.</summary>
    public bool SetShapeWater(BlockPos p, int level)
    {
        if (!WorldConstants.IsInsideHeight(p.Y)) return false;
        var c = GetChunk(p.Chunk);
        if (c is null) return false;
        const int m = WorldConstants.ChunkMask;
        c.SetWater(p.X & m, p.Y & m, p.Z & m, level);
        return true;
    }
}
