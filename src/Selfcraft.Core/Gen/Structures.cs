using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Wozu eine Markierung in einem Bauwerk dient. Der Server liest sie (siehe <see cref="StructureBuild.Markers"/>).</summary>
public enum MarkerKind : byte
{
    Spawn,  // hier tauchen Bewohner auf (Monster und Wildtiere, je nach Epoche des Bauwerks)
    Center, // Mitte des Bauwerks (für Karten, Tests und die Anzeige)
}

public readonly record struct StructureMarker(MarkerKind Kind, BlockPos Pos);

/// <summary>Eine Truhe im Bauwerk: ihr Block (<see cref="RuinChests"/>) trägt Epoche und Güte der Beute.</summary>
public readonly record struct StructureChest(BlockPos Pos, ushort Block, bool Rich);

/// <summary>
/// Ein Bauwerk der Welt (Ruine, Lager, Turm …): <paramref name="Radius"/> ist die halbe Kantenlänge des quadratischen Grundrisses
/// (höchstens <see cref="StructureGrid.MaxRadius"/>), <paramref name="Build"/> setzt die Blöcke in Planungskoordinaten (siehe
/// <see cref="StructureContext"/>). Das Bauwerk wird bei jedem Chunk, den es berührt, neu und immer gleich gebaut: es darf nur von der
/// Startzahl, der Lage und dem Gelände abhängen, nie vom Zufall der Reihenfolge.
/// </summary>
public sealed record StructureDef(string Key, string Name, Epoch Epoch, int Radius, Action<StructureContext> Build)
{
    /// <summary>Gewicht unter den Bauwerken der Gegend (1 = gewöhnlich, 0,3 = selten).</summary>
    public double Weight { get; init; } = 1;

    /// <summary>Wie viele Blöcke Höhenunterschied das Gelände im Grundriss haben darf, damit hier gebaut wird.</summary>
    public int MaxSlope { get; init; } = 3;

    /// <summary>Höchster Punkt über dem Boden, tiefster darunter (Keller). Was darüber hinaus gesetzt wird, ginge verloren.</summary>
    public int Up { get; init; } = 14;

    public int Down { get; init; }

    /// <summary>Ein Satz für das Nachschlagewerk: was man hier findet.</summary>
    public string About { get; init; } = "";

    /// <summary>In welchen Klimazonen es steht; null: überall.</summary>
    public Func<ClimateZone, bool>? Where { get; init; }

    /// <summary>Nur Grund (Wege, Felder, Mauerreste eines Dorfs): altert nicht und bekommt keinen Kram, denn es ist kein Haus.</summary>
    public bool Plain { get; init; }

    /// <summary>Teil eines großen Orts: keine Schädel, keine Knochen und keine Metallplatten in den Mauern.</summary>
    public bool Calm { get; init; }

    /// <summary>Kein zurückgelassener Kram (<see cref="RuinClutter"/>): unter Brückenbögen und zwischen Gräbern hat niemand gewohnt.</summary>
    public bool Bare { get; init; }

    /// <summary>In der Wüste: auf den Mauern wächst kein Moos, nur hier und da eine Flechte.</summary>
    public bool Dry { get; init; }
}

/// <summary>Was ein Bauwerk alles gesetzt hat, ohne Beschneiden auf Chunks (für Tests, Vorschau und den Server).</summary>
public sealed record StructureBuild(IReadOnlyDictionary<BlockPos, ushort> Blocks, IReadOnlyList<StructureChest> Chests, IReadOnlyList<StructureMarker> Markers)
{
    /// <summary>Formen der gemeißelten Blöcke darunter (<see cref="StructureContext.Shape"/>) und ob Wasser darin steht.</summary>
    public IReadOnlyDictionary<BlockPos, StructureShape> Shapes { get; init; } = new Dictionary<BlockPos, StructureShape>();
}

/// <summary>Die Würfel eines gemeißelten Blocks in einem Bauwerk, schon in Weltrichtung gedreht; das Feld ist geteilt und wird nie verändert.</summary>
public readonly record struct StructureShape(byte[] Bits, bool Wet);

/// <summary>Ein Bauwerk an einer Stelle der Welt: Art, Mitte, Höhe des Bodens, Drehung.</summary>
public sealed class StructurePlan
{
    private readonly TerrainGenerator _gen;
    private readonly Lazy<int[]> _heights;
    private readonly Lazy<StructureBuild> _build;

    public StructureDef Def { get; }
    public int X { get; }
    public int Z { get; }

    /// <summary>Höhe des Bodens in der Mitte; Planungshöhe 0.</summary>
    public int GroundY { get; }

    /// <summary>Wie oft der Grundriss im Uhrzeigersinn gedreht ist (0–3).</summary>
    public int Rotation { get; }

    public long Seed { get; }

    internal TerrainGenerator Gen => _gen;

    private StructurePlan(TerrainGenerator gen, StructureDef def, int x, int z, int groundY, int rotation, long seed)
    {
        _gen = gen;
        Def = def;
        X = x;
        Z = z;
        GroundY = groundY;
        Rotation = rotation & 3;
        Seed = seed;
        _heights = new Lazy<int[]>(ComputeHeights);
        _build = new Lazy<StructureBuild>(Compute);
        _slices = new Lazy<Dictionary<ChunkPos, List<(short, ushort)>>>(Slice);
        _cuts = new Lazy<Dictionary<ChunkPos, List<(short, byte[], bool)>>>(SliceCuts);
        _walls = new Lazy<Dictionary<BlockPos, ushort[]>>(() => IsRuin
            ? RuinWalls.Of(Seed, Def.Epoch, GroundY, Build().Blocks, Local, p => p.Y > Height(p.X, p.Z), Def.Dry) : []);
    }

    public Epoch Epoch => Def.Epoch;
    public int MinX => X - Def.Radius;
    public int MaxX => X + Def.Radius;
    public int MinZ => Z - Def.Radius;
    public int MaxZ => Z + Def.Radius;
    public int MinY => GroundY - Def.Down;
    public int MaxY => GroundY + Def.Up;

    public bool Overlaps(int x0, int z0, int x1, int z1) => MaxX >= x0 && MinX <= x1 && MaxZ >= z0 && MinZ <= z1;

    private int Side => 2 * Def.Radius + 3;

    private int[] ComputeHeights()
    {
        var h = new int[Side * Side];
        for (int dz = 0; dz < Side; dz++)
        for (int dx = 0; dx < Side; dx++) h[dz * Side + dx] = _gen.SurfaceHeight(MinX - 1 + dx, MinZ - 1 + dz);
        return h;
    }

    /// <summary>Höhe des Geländes (vor dem Bauen) in einer Säule, mit Zwischenspeicher im Grundriss.</summary>
    public int Height(int wx, int wz)
    {
        int dx = wx - (MinX - 1), dz = wz - (MinZ - 1);
        return (uint)dx < (uint)Side && (uint)dz < (uint)Side ? _heights.Value[dz * Side + dx] : _gen.SurfaceHeight(wx, wz);
    }

    /// <summary>Boden des Umlands an dieser Säule auf Planungshöhe (<see cref="TerrainGenerator.PlotGround"/>).</summary>
    public ushort PlotGround(int wx, int wz, ushort usual) => _gen.PlotGround(wx, wz, GroundY, usual);

    /// <summary>Baut das Bauwerk in diesen Chunk (nur, was hineinfällt).</summary>
    public void Apply(Chunk chunk)
    {
        const int s = WorldConstants.ChunkSize;
        var o = chunk.Pos.Origin;
        int x0 = o.X, y0 = o.Y, z0 = o.Z;
        void Sink(int x, int y, int z, ushort id)
        {
            int lx = x - x0, ly = y - y0, lz = z - z0;
            if ((uint)lx >= s || (uint)ly >= s || (uint)lz >= s) return;
            chunk.Set(lx, ly, lz, id);
        }
        if (StructureRegistry.Knows(Def.Key)) // das fertige Bauwerk liegt schon da: nur heraussuchen, was in diesen Chunk fällt
        {
            if (_slices.Value.TryGetValue(chunk.Pos, out var cells))
                foreach (var (at, id) in cells) chunk.Set(at & 31, at >> 10, at >> 5 & 31, id);
            if (_cuts.Value.TryGetValue(chunk.Pos, out var cuts)) chunk.SetShapes(cuts);
            return;
        }
        Def.Build(new StructureContext(this, Sink, [], []));
    }

    /// <summary>Das fertige Bauwerk, nach Chunks sortiert; die Stelle im Chunk ist y · 1024 + z · 32 + x.</summary>
    private readonly Lazy<Dictionary<ChunkPos, List<(short At, ushort Id)>>> _slices;

    private Dictionary<ChunkPos, List<(short At, ushort Id)>> Slice()
    {
        var slices = new Dictionary<ChunkPos, List<(short, ushort)>>();
        foreach (var (p, id) in Build().Blocks)
        {
            var key = new ChunkPos(p.X >> 5, p.Y >> 5, p.Z >> 5);
            if (!slices.TryGetValue(key, out var cells)) slices[key] = cells = [];
            cells.Add(((short)((p.Y & 31) << 10 | (p.Z & 31) << 5 | p.X & 31), id));
        }
        return slices;
    }

    private readonly Lazy<Dictionary<ChunkPos, List<(short At, byte[] Bits, bool Wet)>>> _cuts;

    private Dictionary<ChunkPos, List<(short At, byte[] Bits, bool Wet)>> SliceCuts()
    {
        var slices = new Dictionary<ChunkPos, List<(short, byte[], bool)>>();
        foreach (var (p, shape) in Build().Shapes)
        {
            var key = new ChunkPos(p.X >> 5, p.Y >> 5, p.Z >> 5);
            if (!slices.TryGetValue(key, out var cells)) slices[key] = cells = [];
            cells.Add(((short)((p.Y & 31) << 10 | (p.Z & 31) << 5 | p.X & 31), shape.Bits, shape.Wet));
        }
        return slices;
    }

    private readonly Lazy<Dictionary<BlockPos, ushort[]>> _walls;

    /// <summary>Was an den Wänden wächst und klebt (<see cref="RuinWalls"/>), je Block sechs Einträge.</summary>
    public IReadOnlyDictionary<BlockPos, ushort[]> Walls => _walls.Value;

    /// <summary>Trägt es in diesen Chunk ein, nach <see cref="Apply"/>.</summary>
    public void DressWalls(Chunk chunk) => RuinWalls.Apply(chunk, _walls.Value);

    /// <summary>Weltkoordinaten (x, z) zurück in Planungskoordinaten (Gegenstück zu <see cref="StructureContext.World"/>).</summary>
    internal (int X, int Z) Local(int wx, int wz) => Rotation switch
    {
        0 => (wx - X, wz - Z),
        1 => (wz - Z, X - wx),
        2 => (X - wx, Z - wz),
        _ => (Z - wz, wx - X),
    };

    /// <summary>Die Bauwerke der Welt sind Ruinen, altern (<see cref="RuinDecay"/>) und haben Kram (<see cref="RuinClutter"/>); Händlerlager und Testbauten nicht.</summary>
    private bool IsRuin => !Def.Plain && StructureRegistry.Knows(Def.Key);

    /// <summary>Das ganze Bauwerk auf einmal (einmal gerechnet): alle Blöcke in Weltkoordinaten, Truhen und Markierungen.</summary>
    public StructureBuild Build() => _build.Value;

    /// <summary>So weit über <see cref="MaxY"/> reicht, was <see cref="StructureContext.Pad"/> abräumt (Baumkronen); so weit werden Chunks noch geprüft.</summary>
    public const int ClearAbove = 40;

    /// <summary>Wie <see cref="Build"/>, aber jedes Mal neu gerechnet und nicht aufgehoben: Das Fernland geht einmal durch sehr viele Bauwerke.</summary>
    internal StructureBuild RunFully() => Compute();

    private StructureBuild Compute()
    {
        var blocks = new Dictionary<BlockPos, ushort>();
        var chests = new List<StructureChest>();
        var markers = new List<StructureMarker>();
        var shapes = new Dictionary<BlockPos, StructureShape>();
        Def.Build(new StructureContext(this, (x, y, z, id) => blocks[new BlockPos(x, y, z)] = id, chests, markers, shapes));
        if (IsRuin)
        {
            foreach (var (p, id) in RuinDecay.Of(this, blocks, chests, markers)) blocks[p] = id;
            if (!Def.Bare)
                foreach (var (p, id) in RuinClutter.Of(this, blocks, chests, markers)) blocks[p] = id; // zurückgelassener Kram, erst auf dem gealterten Bau
        }
        // Ranken an Pfeilern hängen bis an das Wasser, nicht hinein: Sie verdrängten die Quelle, und der Bach daneben liefe aus
        foreach (var p in blocks.Where(b => b.Value == BlockIds.Vine).Select(b => b.Key).ToList())
            if (_gen.GroundAt(p.X, p.Z) is { Flooded: true } wet && p.Y <= wet.Water) blocks.Remove(p);
        foreach (var p in shapes.Keys.Where(p => !Chiseled.Is(blocks.GetValueOrDefault(p))).ToList()) shapes.Remove(p); // später überbaut
        return new StructureBuild(blocks, chests, markers) { Shapes = shapes };
    }

    /// <summary>Ein Bauwerk an einer festen Stelle (für Tests, Vorschau und Probelauf): der Boden in der Mitte ist die Mitte der neun Stichproben.</summary>
    public static StructurePlan Create(TerrainGenerator gen, StructureDef def, int x, int z, int rotation = 0)
    {
        var samples = new List<int>();
        for (int i = -2; i <= 2; i++)
        for (int j = -2; j <= 2; j++) samples.Add(gen.SurfaceHeight(x + i * def.Radius / 2, z + j * def.Radius / 2));
        samples.Sort();
        return new StructurePlan(gen, def, x, z, samples[samples.Count / 2], rotation, Hashing.Hash(gen.Seed, x, 4, z).GetHashCode());
    }

    internal static StructurePlan At(TerrainGenerator gen, StructureDef def, int x, int z, int groundY, int rotation, long seed) =>
        new(gen, def, x, z, groundY, rotation, seed);
}

/// <summary>
/// Das Werkzeug eines Bauwerks. Koordinaten sind Planungskoordinaten: (0, 0) ist die Mitte, x wächst nach Osten, z nach Süden (im
/// ungedrehten Plan), y nach oben mit 0 = Höhe des Bodens in der Mitte; der Grundriss reicht von −Radius bis +Radius. Drehung und
/// Beschneiden auf den Chunk übernimmt das Werkzeug. Blickrichtungen (<c>facing</c>): 0 = Norden (−z), 1 = Osten (+x), 2 = Süden (+z),
/// 3 = Westen (−x), ebenfalls im Plan; gedreht wird mit.
/// Zufall gibt es nur ortsgebunden (<see cref="Roll"/>, <see cref="Chance"/>): so baut jeder Chunk dasselbe.
/// </summary>
public sealed class StructureContext
{
    private readonly StructurePlan _plan;
    private readonly Action<int, int, int, ushort> _sink;
    private readonly List<StructureChest> _chests;
    private readonly List<StructureMarker> _markers;

    private readonly Dictionary<BlockPos, StructureShape>? _shapes;

    internal StructureContext(StructurePlan plan, Action<int, int, int, ushort> sink, List<StructureChest> chests, List<StructureMarker> markers,
        Dictionary<BlockPos, StructureShape>? shapes = null)
    {
        _shapes = shapes;
        _plan = plan;
        _sink = sink;
        _chests = chests;
        _markers = markers;
    }

    public int Radius => _plan.Def.Radius;
    public Epoch Epoch => _plan.Def.Epoch;
    public int Rotation => _plan.Rotation;
    public long Seed => _plan.Seed;

    /// <summary>Welthöhe der Planungshöhe 0.</summary>
    internal int GroundY => _plan.GroundY;
    internal TerrainGenerator Gen => _plan.Gen;

    /// <summary>Weltkoordinaten zurück in Planungskoordinaten.</summary>
    internal (int X, int Z) Local(int wx, int wz) => _plan.Local(wx, wz);

    /// <summary>Weltkoordinaten (x, z) zu Planungskoordinaten.</summary>
    public (int X, int Z) World(int x, int z) => _plan.Rotation switch
    {
        0 => (_plan.X + x, _plan.Z + z),
        1 => (_plan.X - z, _plan.Z + x),
        2 => (_plan.X - x, _plan.Z - z),
        _ => (_plan.X + z, _plan.Z - x),
    };

    /// <summary>Blickrichtung im Plan zur Blickrichtung in der Welt.</summary>
    public int WorldFacing(int facing) => (facing + _plan.Rotation) & 3;

    // ---------------- Blöcke ----------------

    public void Set(int x, int y, int z, ushort id)
    {
        var (wx, wz) = World(x, z);
        if (id is BlockIds.Vessel or Decor.FlowerPot or Decor.FlowerBowl) id = Clays.Found(id, Hashing.Unit(_plan.Seed + 46512, _plan.X + x, y, _plan.Z + z)); // alte Töpferware in vielen Farben und Mustern, gleich in jeder Drehung
        _sink(wx, _plan.GroundY + y, wz, id);
    }

    public void Clear(int x, int y, int z) => Set(x, y, z, BlockIds.Air);

    /// <summary>
    /// Ein gemeißelter Block (<paramref name="cut"/>, <see cref="Chiseled.Of"/>) mit der Form <paramref name="bits"/> in Planungsrichtung; gedreht wird hier. Mit
    /// <paramref name="wet"/> steht Quellwasser darin. Das Feld gehört danach dem Bauwerk.
    /// </summary>
    internal void Shape(int x, int y, int z, ushort cut, byte[] bits, bool wet = false)
    {
        Set(x, y, z, cut);
        var (wx, wz) = World(x, z);
        if (_shapes is not null) _shapes[new BlockPos(wx, _plan.GroundY + y, wz)] = new StructureShape(Sculpt.Turned(bits, _plan.Rotation), wet);
    }

    /// <summary>Setzt den Block nur mit dieser Wahrscheinlichkeit (zerfallene Mauern, Lücken, Moos).</summary>
    public void SetChance(double p, int x, int y, int z, ushort id)
    {
        if (Chance(p, x, y, z)) Set(x, y, z, id);
    }

    /// <summary>Ein ganzer Quader von (x0, y0, z0) bis (x1, y1, z1), beide Ecken eingeschlossen.</summary>
    public void Box(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) Set(x, y, z, id);
    }

    /// <summary>Ein Quader, bei dem nur die Hülle gesetzt wird (innen bleibt, was war).</summary>
    public void Shell(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
            if (x == System.Math.Min(x0, x1) || x == System.Math.Max(x0, x1) || z == System.Math.Min(z0, z1) || z == System.Math.Max(z0, z1)
                || y == System.Math.Min(y0, y1) || y == System.Math.Max(y0, y1))
                Set(x, y, z, id);
    }

    /// <summary>Vier Wände (ohne Boden und Decke) um das Rechteck, von y0 bis y1.</summary>
    public void Walls(int x0, int z0, int x1, int z1, int y0, int y1, ushort id)
    {
        int ax = System.Math.Min(x0, x1), bx = System.Math.Max(x0, x1), az = System.Math.Min(z0, z1), bz = System.Math.Max(z0, z1);
        for (int y = y0; y <= y1; y++)
        for (int z = az; z <= bz; z++)
        for (int x = ax; x <= bx; x++)
            if (x == ax || x == bx || z == az || z == bz) Set(x, y, z, id);
    }

    /// <summary>Eine runde Scheibe mit Halbmesser r in der Höhe y.</summary>
    public void Disc(int cx, int cz, int r, int y, ushort id)
    {
        for (int z = -r; z <= r; z++)
        for (int x = -r; x <= r; x++)
            if (x * x + z * z <= r * r + r / 2) Set(cx + x, y, cz + z, id);
    }

    /// <summary>Ein runder Turm: nur der Ring (Wand) von y0 bis y1.</summary>
    public void Ring(int cx, int cz, int r, int y0, int y1, ushort id)
    {
        for (int y = y0; y <= y1; y++)
        for (int z = -r; z <= r; z++)
        for (int x = -r; x <= r; x++)
        {
            int d = x * x + z * z;
            if (d <= r * r + r / 2 && d > (r - 1) * (r - 1) + (r - 1) / 2) Set(cx + x, y, cz + z, id);
        }
    }

    // ---------------- Zufall ----------------

    /// <summary>Ein Wert von 0 bis 1, nur von Bauwerk und Stelle abhängig (<paramref name="salt"/> trennt mehrere Würfe an einer Stelle).</summary>
    public double Roll(int x, int y, int z, int salt = 0) => Hashing.Unit(_plan.Seed + salt * 7919L, x, y, z);

    public bool Chance(double p, int x, int y, int z, int salt = 0) => Roll(x, y, z, salt) < p;

    // ---------------- Gelände ----------------

    /// <summary>Höhe des Geländes in dieser Säule, relativ zur Planungshöhe 0 (vor dem Bauen; negativ: tiefer als die Mitte).</summary>
    public int Ground(int x, int z)
    {
        var (wx, wz) = World(x, z);
        return _plan.Height(wx, wz) - _plan.GroundY;
    }

    /// <summary>
    /// Ebnet das Rechteck: was über dem Boden (y = 0) steht, auch Bäume und Pflanzen, wird abgeräumt, Mulden werden mit Erde gefüllt, und
    /// der Boden (y = 0) wird zu <paramref name="top"/>. Sinnvoll als Erstes im Bauplan.
    /// </summary>
    public void Pad(int x0, int z0, int x1, int z1, ushort top = BlockIds.Grass, int clear = 30)
    {
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
        {
            int h = Ground(x, z);
            for (int y = 1; y <= System.Math.Max(h, 0) + clear; y++) Set(x, y, z, BlockIds.Air);
            for (int y = h + 1; y < 0; y++) Set(x, y, z, BlockIds.Dirt);
            Set(x, 0, z, PlotTop(x, z, top));
        }
    }

    /// <summary>Gras auf dem Platz weicht dem Boden der Klimazone (Sand, Firn …), anderes bleibt wie geplant.</summary>
    public ushort PlotTop(int x, int z, ushort top)
    {
        if (!Soil.IsGrass(top)) return top;
        var (wx, wz) = World(x, z);
        return _plan.PlotGround(wx, wz, top);
    }

    /// <summary>Füllt die Säule von y = −1 abwärts bis zum Gelände (oder höchstens <paramref name="maxDepth"/> Blöcke tief) mit diesem Block.</summary>
    public void Foundation(int x, int z, ushort id, int maxDepth = 12)
    {
        int bottom = System.Math.Max(Ground(x, z), -maxDepth);
        for (int y = -1; y >= bottom; y--) Set(x, y, z, id);
    }

    // ---------------- besondere Blöcke ----------------

    /// <summary>
    /// Eine alte Truhe mit Beute (<see cref="RuinChests"/>): Epoche des Bauwerks, <paramref name="rich"/> für die bessere Beute. Beim
    /// ersten Öffnen wird sie zur gewöhnlichen Truhe und ist gefüllt.
    /// </summary>
    public void Chest(int x, int y, int z, bool rich = false)
    {
        ushort id = RuinChests.Id(Epoch, rich);
        Set(x, y, z, id);
        var (wx, wz) = World(x, z);
        _chests.Add(new StructureChest(new BlockPos(wx, _plan.GroundY + y, wz), id, rich));
    }

    /// <summary>Ein alter Fackelhalter an der Wand; <paramref name="facing"/> zeigt zur Wand, an der er hängt. Brennend oder erloschen.</summary>
    public void Holder(int x, int y, int z, int facing, bool lit = true) =>
        Set(x, y, z, TorchHolders.Make(TorchHolders.Old, lit ? HolderState.Lit : HolderState.Unlit, WorldFacing(facing)));

    /// <summary>Merkt eine Stelle für den Server (Bewohner, Mitte) und legt dort nichts ab.</summary>
    public void Marker(int x, int y, int z, MarkerKind kind)
    {
        var (wx, wz) = World(x, z);
        _markers.Add(new StructureMarker(kind, new BlockPos(wx, _plan.GroundY + y, wz)));
    }
}

/// <summary>
/// Das Raster der Bauwerke: die Welt ist in Zellen von <see cref="CellSize"/> Blöcken geteilt, jede hat mit einer Wahrscheinlichkeit
/// (je nach Abstand zum Start) höchstens ein Bauwerk, dessen Art und Epoche vom Abstand zum Start abhängen: nah die Steinzeit, je 450
/// Blöcke weiter eine Epoche mehr. Alles folgt aus Startzahl und Lage, nichts wird gespeichert. Kein Bauwerk liegt im Wasser, im Sumpf
/// oder an steilem Hang, und ein Bauwerk bleibt in seiner Zelle, überlappt also nie ein anderes. Die Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public sealed class StructureGrid
{
    public const int CellSize = 128, MaxRadius = 40, SpawnClear = 70;
    public const double EpochBand = 450, MaxChance = 0.30;

    private readonly TerrainGenerator _gen;
    private readonly ConcurrentDictionary<(int, int), StructurePlan?> _cells = new();

    /// <summary>Die großen Orte (Dorfruine, Friedhof, Brücke, Aquädukt); null bei einer eigenen Liste von Bauwerken (Tests).</summary>
    public StructureSites? Sites { get; }

    /// <summary>Wracks und Tempel; sie weichen allem anderen hier aus. Null bei einer eigenen Liste von Bauwerken (Tests).</summary>
    public RelicSites? Relics { get; }

    public StructureGrid(TerrainGenerator gen, IReadOnlyList<StructureDef> defs, StructureSites? sites = null)
    {
        Sites = sites;
        _gen = gen;
        Defs = defs;
        if (sites is { Only: null } && defs.Count > 0) Relics = new RelicSites(gen, this);
        foreach (var d in defs)
            if (d.Radius > MaxRadius || d.Radius < 2) throw new ArgumentException($"Bauwerk {d.Key}: Halbmesser {d.Radius} außerhalb von 2 bis {MaxRadius}");
    }

    public IReadOnlyList<StructureDef> Defs { get; }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

    /// <summary>Wie wahrscheinlich eine Zelle in diesem Abstand zum Start ein Bauwerk hat.</summary>
    public static double Chance(double distance) =>
        distance < SpawnClear ? 0 : MaxChance * System.Math.Min(1, (distance - SpawnClear) / 130);

    /// <summary>Welche Epoche in diesem Abstand die Mitte hat: 0 (Steinzeit) bis 5 (Industrie), fließend.</summary>
    public static double EpochPosition(double distance) => distance / EpochBand;

    /// <summary>So viele Epochen haben Bauwerke; hinter der letzten Zone stehen Bauten aus allen Zeiten durcheinander.</summary>
    public const int Epochs = 6;

    /// <summary>Wie <see cref="EpochPosition(double)"/>, aber weit draußen (jenseits der letzten Zone) nach dem Würfel: Früher stand dort gar nichts mehr.</summary>
    internal static double EpochPosition(double distance, double roll) => EpochPosition(distance) is var pos && pos < Epochs ? pos : 0.25 + roll * (Epochs - 0.5);

    public IReadOnlyList<StructurePlan> PlansIn(int x0, int z0, int x1, int z1)
    {
        if (Relics is null) return BuiltIn(x0, z0, x1, z1);
        var plans = new List<StructurePlan>(BuiltIn(x0, z0, x1, z1));
        Relics.PlansIn(x0, z0, x1, z1, plans);
        return plans;
    }

    /// <summary>Wie <see cref="PlansIn"/> ohne Wracks und Tempel.</summary>
    public IReadOnlyList<StructurePlan> BuiltIn(int x0, int z0, int x1, int z1)
    {
        if (Defs.Count == 0 && Sites is null) return [];
        var plans = new List<StructurePlan>();
        Sites?.PartsIn(x0, z0, x1, z1, plans);
        if (Defs.Count == 0) return plans;
        for (int cz = FloorDiv(z0, CellSize); cz <= FloorDiv(z1, CellSize); cz++)
        for (int cx = FloorDiv(x0, CellSize); cx <= FloorDiv(x1, CellSize); cx++)
            if (PlanOfCell(cx, cz) is { } p && p.Overlaps(x0, z0, x1, z1)) plans.Add(p);
        return plans;
    }

    /// <summary>Das Bauwerk, das eine Zelle trägt, oder null.</summary>
    public StructurePlan? PlanOfCell(int cx, int cz) => _cells.GetOrAdd((cx, cz), c => Compute(c.Item1, c.Item2));

    /// <summary>Das Bauwerk, dessen Grundriss diese Säule berührt, oder null.</summary>
    public StructurePlan? PlanAt(int x, int z) => PlansIn(x, z, x, z).FirstOrDefault();

    /// <summary>Bauwerke, deren Grundriss näher als <paramref name="range"/> Blöcke an (x, z) heranreicht.</summary>
    public IReadOnlyList<StructurePlan> PlansNear(int x, int z, int range) => PlansIn(x - range, z - range, x + range, z + range);

    private StructurePlan? Compute(int cx, int cz)
    {
        long salt = _gen.Seed ^ 0x57A0C7;
        double mid = (double)WorldConstants.WorldCenter;
        double cellX = cx * CellSize + CellSize / 2.0 - mid, cellZ = cz * CellSize + CellSize / 2.0 - mid;
        double distance = System.Math.Sqrt(cellX * cellX + cellZ * cellZ);
        if (Hashing.Unit(salt, cx, 1, cz) >= Chance(distance)) return null;

        // die Art: Gewicht nach der Nähe der Epoche zum Abstand
        double pos = EpochPosition(distance, Hashing.Unit(salt, cx, 5, cz)), total = 0;
        ClimateZone? zone = null;
        var weights = new double[Defs.Count];
        for (int i = 0; i < Defs.Count; i++)
        {
            double diff = System.Math.Abs(pos - ((int)Defs[i].Epoch + 0.5));
            weights[i] = Defs[i].Weight * System.Math.Max(0, 1 - diff / 1.5);
            if (weights[i] > 0 && Defs[i].Where is { } where && !where(zone ??= _gen.ZoneAt(cx * CellSize + CellSize / 2, cz * CellSize + CellSize / 2))) weights[i] = 0;
            total += weights[i];
        }
        if (total <= 0) return null;
        double pick = Hashing.Unit(salt, cx, 2, cz) * total;
        int kind = 0;
        while (kind < Defs.Count - 1 && (pick -= weights[kind]) >= 0) kind++;
        var def = Defs[kind];

        int rotation = (int)(Hashing.Unit(salt, cx, 3, cz) * 4);
        int room = CellSize - 2 * def.Radius - 4; // der Grundriss bleibt in der Zelle
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int x = cx * CellSize + def.Radius + 2 + (int)(Hashing.Unit(salt, cx, 10 + attempt, cz) * room);
            int z = cz * CellSize + def.Radius + 2 + (int)(Hashing.Unit(salt, cx, 20 + attempt, cz) * room);
            double dx = x - mid, dz = z - mid;
            if (dx * dx + dz * dz < (double)SpawnClear * SpawnClear || !_gen.InWorld(x, z)) continue;
            if (SiteGround(def, x, z) is { } ground && Sites?.Taken(x - def.Radius - 4, z - def.Radius - 4, x + def.Radius + 4, z + def.Radius + 4) != true) return StructurePlan.At(_gen, def, x, z, ground, rotation, Hashing.Hash(salt, cx, 4, cz).GetHashCode());
        }
        return null;
    }

    /// <summary>Höhe des Bodens, wenn hier gebaut werden darf (trocken, nicht Sumpf, nicht zu steil), sonst null.</summary>
    private int? SiteGround(StructureDef def, int x, int z)
    {
        var heights = new List<int>(25);
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++)
        {
            var g = _gen.GroundWithoutLakes(x + i * def.Radius / 2, z + j * def.Radius / 2); // Seen schließt die letzte Prüfung aus
            if (g.Flooded) return null;
            heights.Add(g.Height);
        }
        heights.Sort();
        if (heights[0] <= WorldConstants.SeaLevel + 1 || heights[^1] - heights[0] > def.MaxSlope) return null;
        if (_gen.RiverAt(x, z).Edge < def.Radius * 3 / 2 + 6 || _gen.IsSwamp(x, z, heights[12])) return null; // kein Bach unter dem geebneten Platz
        if (_gen.NeedlesAt(x, z) || _gen.MarshAt(x, z) > 0.5 || _gen.SinkholeNear(x, z, def.Radius * 3 / 2)) return null; // nicht zwischen Felsnadeln, nicht im großen Sumpf; Überhänge weichen selbst aus
        if (_gen.LakesNear(x, z, def.Radius * 3 / 2).Count > 0) return null; // samt Böschung und bis in die Ecken; teuer, deshalb zuletzt
        return heights[12];
    }
}
