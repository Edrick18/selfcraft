using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Boden einer Säule: Höhe des obersten festen Blocks und des obersten Wasserblocks. Das Wasser steht überall auf Meereshöhe,
/// außer in Seen im Land (<c>TerrainGenerator.Lakes.cs</c>) und in Bächen (<c>TerrainGenerator.Rivers.cs</c>).
/// </summary>
public readonly record struct Ground(short Height, short Water)
{
    /// <summary>Steht hier Wasser über dem Boden (Meer, Fluss, See)?</summary>
    public bool Flooded => Height < Water;
}

/// <summary>
/// Fertige Höhen je Chunk-Säule. Vorher rechnete jeder der acht Chunks einer Säule die Höhen samt Rand neu (14 112 statt 1 024 Säulen);
/// seitdem ist Platz für aufwendigere Landschaften.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>So viele Chunk-Säulen merkt sich der jüngere der beiden Speicher; ist er voll, wird er zum älteren und der ältere vergessen.</summary>
    private const int GroundTiles = 2048;

    private ConcurrentDictionary<(int, int), Ground[]> _young = new(), _old = new();

    /// <summary>
    /// Boden einer Säule; aus dem Speicher, wenn die Chunk-Säule schon gerechnet ist. Noch ohne die einzelnen Stufen, die die Erzeugung in
    /// Gruben ohne Ausweg legt (<c>TerrainGenerator.WaysOut.cs</c>).
    /// </summary>
    public Ground GroundAt(int x, int z)
    {
        var key = (x >> 5, z >> 5);
        return _young.TryGetValue(key, out var tile) || _old.TryGetValue(key, out tile) ? tile[(z & 31) * S + (x & 31)] : Distant ? SingleGround(x, z) : ComputeGround(x, z);
    }

    /// <summary>
    /// Zuletzt einzeln gerechnete Säulen, je Thread: Grobes Fernland fragt dieselbe für die Höhe, die Kante daneben und jede Schicht der Wand, ohne dass sich die ganze Chunk-Säule lohnte.
    /// </summary>
    [ThreadStatic] private static (int Of, int X, int Z, Ground Ground)[]? _single;
    private const int SingleSide = 64;
    private static int _generators;
    private readonly int _number = Interlocked.Increment(ref _generators); // statt des Erzeugers selbst, sonst hielte der Zettel eine verlassene Welt fest

    private Ground SingleGround(int x, int z)
    {
        ref var known = ref (_single ??= new (int, int, int, Ground)[SingleSide * SingleSide])[(z & SingleSide - 1) * SingleSide + (x & SingleSide - 1)];
        if (known.Of != _number || known.X != x || known.Z != z) known = (_number, x, z, ComputeGround(x, z));
        return known.Ground;
    }

    /// <summary>Höhe des obersten festen Blocks einer Säule (unter Wasser der Grund).</summary>
    public int SurfaceHeight(int x, int z) => GroundAt(x, z).Height;

    /// <summary>Höhe des obersten Wasserblocks, wenn die Säule tiefer liegt: Meereshöhe oder der Spiegel eines Sees im Land.</summary>
    public int WaterLevel(int x, int z) => GroundAt(x, z).Water;

    /// <summary>Alle Säulen einer Chunk-Säule (32 × 32, Zeile für Zeile), für die Erzeugung.</summary>
    private Ground[] GroundTile(int cx, int cz)
    {
        var key = (cx, cz);
        if (_young.TryGetValue(key, out var tile)) return tile;
        if (!_old.TryGetValue(key, out tile))
        {
            tile = new Ground[S * S];
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++) tile[z * S + x] = ComputeGround(cx * S + x, cz * S + z);
        }
        if (_young.Count >= GroundTiles)
        {
            _old = _young;
            _young = new();
        }
        _young[key] = tile;
        return tile;
    }

    /// <summary>
    /// Böden um einen Chunk mit <see cref="TreeMargin"/> Säulen Rand auf jeder Seite: was in den Chunk ragt (Kronen, Findlinge), muss auch
    /// die Säulen daneben kennen.
    /// </summary>
    private readonly struct GroundPatch
    {
        public const int Side = S + 2 * TreeMargin;
        private readonly Ground[] _g, _raw; // mit und ohne Stufen in Gruben, meist dasselbe Feld
        private readonly ulong[] _trees = new ulong[Side];

        public GroundPatch(TerrainGenerator gen, ChunkPos pos)
        {
            _g = _raw = new Ground[Side * Side];
            int min = int.MaxValue, max = int.MinValue;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var (tile, raw, trees) = gen.LandAt(pos.X + dx, pos.Z + dz);
                if (tile != raw && _raw == _g) _raw = (Ground[])_g.Clone();
                for (int z = System.Math.Max(-TreeMargin, dz * S); z < System.Math.Min(S + TreeMargin, dz * S + S); z++)
                for (int x = System.Math.Max(-TreeMargin, dx * S); x < System.Math.Min(S + TreeMargin, dx * S + S); x++)
                {
                    var g = tile[(z - dz * S) * S + x - dx * S];
                    _g[(z + TreeMargin) * Side + x + TreeMargin] = g;
                    if (_raw != _g) _raw[(z + TreeMargin) * Side + x + TreeMargin] = raw[(z - dz * S) * S + x - dx * S];
                    min = System.Math.Min(min, g.Height);
                    max = System.Math.Max(max, System.Math.Max(g.Height, g.Water));
                    if ((trees[z - dz * S] >> x - dx * S & 1) != 0) _trees[z + TreeMargin] |= 1ul << x + TreeMargin;
                }
            }
            Lowest = min;
            Highest = max;
        }

        /// <summary>Niedrigster Boden und höchster Boden oder Wasserspiegel samt Rand.</summary>
        public int Lowest { get; }
        public int Highest { get; }

        /// <summary>Säule relativ zum Chunk (−<see cref="TreeMargin"/> bis 31 + <see cref="TreeMargin"/>).</summary>
        public Ground this[int lx, int lz] => _g[(lz + TreeMargin) * Side + lx + TreeMargin];

        public int Height(int lx, int lz) => this[lx, lz].Height;

        /// <summary>Steht hier ein Baum?</summary>
        public bool HasTree(int lx, int lz) => (_trees[lz + TreeMargin] >> lx + TreeMargin & 1) != 0;

        /// <summary>Höchster Boden dieser Säule und ihrer vier Nachbarn.</summary>
        public int HighestAround(int lx, int lz) => System.Math.Max(Height(lx, lz), System.Math.Max(
            System.Math.Max(Height(lx + 1, lz), Height(lx - 1, lz)), System.Math.Max(Height(lx, lz + 1), Height(lx, lz - 1))));

        /// <summary>Wie viele der vier Nachbarn liegen gleich hoch oder nur einen Block höher oder tiefer?</summary>
        public int LevelSides(int lx, int lz)
        {
            int h = Height(lx, lz), n = 0;
            foreach (var (x, z) in (ReadOnlySpan<(int, int)>)[(lx + 1, lz), (lx - 1, lz), (lx, lz + 1), (lx, lz - 1)])
                if (System.Math.Abs(Height(x, z) - h) <= 1) n++;
            return n;
        }

        /// <summary>
        /// Größter Höhenunterschied zu den vier Nachbarn, die tiefer liegen (wie <see cref="DropAt"/>). Eine Stufe in einer Grube zählt
        /// nicht: neben ihr liegt derselbe Fels offen wie sonst.
        /// </summary>
        public int Drop(int lx, int lz)
        {
            int h = Raw(lx, lz);
            return System.Math.Max(System.Math.Max(h - Raw(lx + 1, lz), h - Raw(lx - 1, lz)), System.Math.Max(h - Raw(lx, lz + 1), h - Raw(lx, lz - 1)));
        }

        private int Raw(int lx, int lz) => _raw[(lz + TreeMargin) * Side + lx + TreeMargin].Height;
    }
}
