using Selfcraft.Core.Gen;
using Selfcraft.Core.Maps;

namespace Selfcraft.Core.World;

/// <summary>
/// Oberfläche Säule für Säule, Zeile für Zeile mit <paramref name="side"/> Säulen: gewachsen oder aus Chunks gelesen. Daraus werden die Zellen des Fernlands.
/// </summary>
internal readonly ref struct FarGrid(ReadOnlySpan<Ground> ground, ReadOnlySpan<byte> crown, ReadOnlySpan<byte> low, ReadOnlySpan<ushort> leaves, ReadOnlySpan<ushort> wood, int side)
{
    /// <summary>In <see cref="Wood"/>: Der Stamm füllt 2 × 2 Säulen, diese ist die mit dem kleinsten x und z.</summary>
    public const ushort Thick = 0x8000;

    public readonly ReadOnlySpan<Ground> Ground = ground;

    /// <summary>Höhe des obersten und des untersten Blocks der Krone, 0 ohne.</summary>
    public readonly ReadOnlySpan<byte> Crown = crown, Low = low;

    /// <summary>Oberster Block der Krone, und der Block des Stamms, der in dieser Säule steht (0 ohne).</summary>
    public readonly ReadOnlySpan<ushort> Leaves = leaves, Wood = wood;

    public readonly int Side = side;
}

/// <summary>
/// Die Oberfläche einer Chunk-Säule, wie sie wirklich dasteht, Säule für Säule: Boden, Wasser, Krone und Stamm darüber und was man an einer Stufe von der Seite sieht.
/// Schneeschichten, Halme und lose Steine zählen nicht. Der Server liest sie im Takt, verglichen wird sie im Hintergrund
/// (<see cref="TerrainGenerator.FarDiffer"/>).
/// </summary>
public sealed class FarScan(int x, int z)
{
    private const int S = WorldConstants.ChunkSize, N = S * S;

    /// <summary>Als Block: hier liegt, was die Erzeugung hingestellt hat.</summary>
    internal const ushort Natural = ushort.MaxValue;

    public int X { get; } = x;
    public int Z { get; } = z;

    internal readonly Ground[] Ground = new Ground[N];
    internal readonly byte[] Crown = new byte[N], Low = new byte[N]; // Höhe des obersten und des untersten Blocks der Krone, 0 ohne
    internal readonly ushort[] Top = new ushort[N], Leaves = new ushort[N];
    internal readonly ushort[] Wood = new ushort[N]; // Stamm, der hier steht (FarGrid.Wood)
    private readonly bool[] _trunk = new bool[N];
    private readonly ushort[] _log = new ushort[N]; // Holz gleich über dem Boden

    internal FarGrid Grid => new(Ground, Crown, Low, Leaves, Wood, S);

    /// <summary>Was unter dem obersten Block sitzt; 0, wo darunter Luft ist (ein Dachvorsprung, eine Brücke).</summary>
    internal readonly ushort[] Flank = new ushort[N];

    /// <summary>
    /// Hängt das Feste oben in der Luft (ein Felsbogen, eine Brücke, ein Dach), steht hier sein unterster Block (0 sonst), und <see cref="_floor"/> nennt den Boden
    /// darunter. Ob man wirklich hindurchsieht, weiß erst, wer den gewachsenen Boden kennt: Eine Höhle unter dem Gras sieht genauso aus (<see cref="Opened"/>).
    /// </summary>
    private readonly byte[] _hang = new byte[N];
    private readonly (Ground Ground, ushort Top, ushort Flank)[] _floor = new (Ground, ushort, ushort)[N];
    private bool _hangs;

    /// <summary>So viel Luft ist mindestens unter etwas Hängendem, und so dick ist es höchstens: Danach sucht auch der Server in jeder Säule, das darf nichts kosten.</summary>
    private const int LeastAir = 3, MostThick = 14;

    /// <summary>So viel Luft muss unter einer Bühne in einer Baumkrone sein, damit sie als Teil der Krone zählt (ein Baumhaus).</summary>
    private const int UnderDeck = 6;

    /// <summary>Liest acht Chunks, von unten nach oben.</summary>
    public static FarScan Read(int x, int z, ReadOnlySpan<Chunk?> layers)
    {
        var scan = new FarScan(x, z);
        Span<MapColumn> columns = stackalloc MapColumn[N];
        MapGround.Read(layers, columns);
        for (int i = 0; i < N; i++) scan.Descend(i, columns[i].Top, new InChunks(layers, i));
        CrownRun.AroundTrunks(scan.Low, scan._trunk, S);
        for (int i = 0; i < N; i++) if (scan._trunk[i]) scan.Wood[i] = scan.StemAt(i);
        return scan;
    }

    /// <summary>
    /// Der Stamm mit seiner kleinsten Ecke in dieser Säule, 0, wenn sie zu einem dicken gehört, der weiter westlich oder nördlich beginnt. Am Rand sieht man
    /// das an der zweiten Säule desselben Stamms, die ohne Nachbarn weiter innen steht.
    /// </summary>
    private ushort StemAt(int i)
    {
        int x = i & 31, z = i >> 5;
        bool Same(int dx, int dz) => (uint)(x + dx) < S && (uint)(z + dz) < S && _trunk[i + dz * S + dx] && Wood(dx, dz) == Wood(0, 0);
        ushort Wood(int dx, int dz) => _log[i + dz * S + dx];
        if (Same(-1, 0) || Same(0, -1)) return 0;
        bool east = Same(1, 0), south = Same(0, 1);
        if (x == 0 && south && !east || z == 0 && east && !south) return 0;
        return (ushort)(_log[i] | (east || south ? FarGrid.Thick : 0));
    }

    internal interface IColumn
    {
        ushort At(int y);
    }

    private readonly ref struct InChunks(ReadOnlySpan<Chunk?> layers, int i) : IColumn
    {
        private readonly ReadOnlySpan<Chunk?> _layers = layers;
        public ushort At(int y) => _layers[y >> 5]?.Get(i & 31, y & 31, i >> 5) ?? BlockIds.Air;
    }

    /// <summary>Geht eine Säule von <paramref name="from"/> abwärts durch, bis fester Boden kommt.</summary>
    internal void Descend<T>(int i, int from, T column) where T : IColumn, allows ref struct
    {
        int water = 0, y = from, logs = 0;
        ushort log = 0;
        var run = new CrownRun();
        (Crown[i], Leaves[i]) = (0, 0);
        for (; y > 0; y--)
        {
            ushort id = Nature.PlainLeaves(WildStuffs.PlainLog(DeadWood.FarLog(column.At(y)))); // Harz und Zweige sieht man aus der Ferne nicht
            var seen = id == Natural ? MapGround.Seen.Solid : MapGround.SeenAs(id);
            // Eis ist gefrorenes Wasser, wenn darunter Wasser steht oder der Grund; aus Eis Gebautes hat Luft unter sich oder mehr Eis
            if (BlockIds.IsIce(id) && column.At(y - 1) is var below && !BlockIds.IsIce(below) && (below == Natural || MapGround.SeenAs(below) is MapGround.Seen.Liquid or MapGround.Seen.Solid))
                seen = MapGround.Seen.Liquid;
            if (seen == MapGround.Seen.Solid) break;
            if (seen == MapGround.Seen.Liquid && water == 0) water = y;
            bool tree = seen == MapGround.Seen.Tree && water == 0, wood = tree && Trees.IsLog(id);
            if (tree && Crown[i] == 0) (Crown[i], Leaves[i]) = ((byte)y, id);
            if (Crown[i] > 0) run.Next(y, tree && !wood, wood);
            (logs, log) = (!wood ? 0 : id == log ? logs + 1 : 1, wood ? id : (ushort)0);
        }
        Ground[i] = new Ground((short)y, (short)(water > 0 ? water : -1));
        Top[i] = Flank[i] = column.At(y);
        if (Crown[i] <= y + 1) Crown[i] = 0;
        _trunk[i] = Crown[i] > 0 && logs >= Trees.FootHeight; // Wurzeln liegen nie so hoch übereinander
        _log[i] = log;
        Low[i] = Crown[i] > 0 ? (byte)run.Low(_trunk[i], Crown[i]) : (byte)0;
        for (int d = 1; d <= 4 && y - d >= 0; d++)
        {
            ushort id = column.At(y - d);
            if (id == Top[i]) continue;
            Flank[i] = id == Natural || MapGround.SeenAs(id) == MapGround.Seen.Solid ? id : (ushort)0;
            break;
        }
        _hang[i] = 0;
        if (water == 0 && Top[i] != Natural) Beneath(i, y, column);
    }

    /// <summary>Ist unter dem Festen ab <paramref name="top"/> bald wieder Luft und darunter Boden? Dann hängt es.</summary>
    private void Beneath<T>(int i, int top, T column) where T : IColumn, allows ref struct
    {
        int low = top, y = top - 1;
        for (; ; y--)
        {
            if (y <= 0 || top - y > MostThick) return;
            ushort id = column.At(y);
            if (id == Natural) return;
            var seen = MapGround.SeenAs(id);
            if (seen == MapGround.Seen.Solid) low = y;
            else if (seen == MapGround.Seen.Liquid) return;
            else break;
        }
        int water = 0;
        for (; y > 0; y--)
        {
            ushort id = column.At(y);
            var seen = id == Natural ? MapGround.Seen.Solid : MapGround.SeenAs(id);
            if (seen == MapGround.Seen.Solid) break;
            if (seen == MapGround.Seen.Liquid && water == 0) water = y;
        }
        if (low - System.Math.Max(y, water) <= LeastAir) return;
        ushort floor = column.At(y), under = floor;
        for (int d = 1; d <= 4 && under == floor && y - d >= 0; d++) under = column.At(y - d);
        (_hang[i], _hangs) = ((byte)low, true);
        _floor[i] = (new Ground((short)y, (short)(water > 0 ? water : -1)), floor, under == Natural || MapGround.SeenAs(under) == MapGround.Seen.Solid ? under : floor);
    }

    /// <summary>
    /// Dieselbe Säule, nur dass Festes, das hoch genug über dem gewachsenen Boden hängt, eine Krone ist: Darunter liegt der Boden, dazwischen ist Luft. Gezählt wird
    /// in Zellen von 2 Blöcken: Wo eine Wand hineinreicht, bleibt sie zu, sonst fehlte jedem Haus die Mauer. Ohne so etwas kommt dasselbe Feld zurück.
    /// </summary>
    internal FarScan Opened(ReadOnlySpan<Ground> grown, int side)
    {
        if (!_hangs) return this;
        FarScan? open = null;
        for (int cz = 0; cz < S; cz += 2)
        for (int cx = 0; cx < S; cx += 2)
        {
            int hung = 0, walls = 0, lowest = 255;
            for (int k = 0; k < 4; k++)
                if (Hangs(cx + (k & 1), cz + (k >> 1), grown)) (hung, lowest) = (hung + 1, System.Math.Min(lowest, _hang[(cz + (k >> 1)) * S + cx + (k & 1)]));
            if (hung < 2) continue;
            for (int k = 0; k < 4; k++)
                if (!Hangs(cx + (k & 1), cz + (k >> 1), grown) && Ground[(cz + (k >> 1)) * S + cx + (k & 1)].Height >= lowest) walls++;
            if (walls * 2 >= hung) continue;
            open ??= Copy();
            for (int k = 0; k < 4; k++)
                if (Hangs(cx + (k & 1), cz + (k >> 1), grown)) open.Raise((cz + (k >> 1)) * S + cx + (k & 1), this, grown[(cz + (k >> 1) + 1) * side + cx + (k & 1) + 1]);
        }
        return open ?? this;

        bool Hangs(int x, int z, ReadOnlySpan<Ground> grown)
        {
            int i = z * S + x;
            if (_hang[i] == 0 || _hang[i] <= grown[(z + 1) * side + x + 1].Height + 1) return false;
            // Über dem Festen noch eine Baumkrone: Nur ein Baumhaus geht darin auf, sonst bliebe von einer Brücke unter Bäumen nichts
            return Crown[i] == 0 || Trees.IsLeaves(Leaves[i]) && _hang[i] - _floor[i].Ground.Height > UnderDeck && Crown[i] - Low[i] >= Ground[i].Height - _hang[i];
        }
    }

    private FarScan Copy()
    {
        var copy = new FarScan(X, Z) { Sides = new ushort[N] };
        Array.Copy(Ground, copy.Ground, N);
        Array.Copy(Crown, copy.Crown, N);
        Array.Copy(Low, copy.Low, N);
        foreach (var (from, to) in (ReadOnlySpan<(ushort[], ushort[])>)[(Top, copy.Top), (Leaves, copy.Leaves), (Wood, copy.Wood), (Flank, copy.Flank)]) Array.Copy(from, to, N);
        return copy;
    }

    private void Raise(int i, FarScan from, in Ground grown)
    {
        if (Crown[i] == 0) (Crown[i], Leaves[i], Sides![i]) = ((byte)Ground[i].Height, Top[i], from.SideOf(i));
        Low[i] = from._hang[i];
        (Ground[i], Top[i], Flank[i]) = from._floor[i];
        if (Top[i] == Natural && Ground[i].Height == grown.Height) Ground[i] = grown; // samt Wasser
    }

    /// <summary>Was man an etwas Hängendem von der Seite sieht: unter Gras und Erde der Fels.</summary>
    private ushort SideOf(int i) => Flank[i] == 0 ? Top[i] : Flank[i];

    /// <summary>In einem Feld aus <see cref="Opened"/>: der Block an den Seiten des Hängenden, sonst null.</summary>
    internal ushort[]? Sides { get; private init; }
}
