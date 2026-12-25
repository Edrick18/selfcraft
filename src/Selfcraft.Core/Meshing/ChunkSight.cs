using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wo ein Chunk offen ist und wo er die Sicht nimmt, ein Bit je Block; dazu, über welchen Säulen er dicht ist.</summary>
public sealed class ChunkOpening
{
    private const int S = WorldConstants.ChunkSize;

    public static readonly ChunkOpening Empty = new(), Solid = new() { Closed = true };

    /// <summary>Durch und durch dicht.</summary>
    public bool Closed { get; private init; }

    /// <summary>
    /// Offene Blöcke, je Wort eine Reihe entlang X (Platz <c>Y·32 + Z</c>) oder entlang Z (Platz <c>Y·32 + X</c>); null, wenn der Chunk ganz offen oder
    /// ganz dicht ist.
    /// </summary>
    internal uint[]? AlongX { get; private init; }
    internal uint[]? AlongZ { get; private init; }

    /// <summary>Je Reihe Z ein Bit je X: Hier steht irgendwo in der Säule etwas Dichtes.</summary>
    private readonly uint[] _dense = new uint[S];

    private ChunkOpening() { }

    /// <summary>Legt die dichten Säulen dieses Chunks zu denen darüber.</summary>
    public void Cover(Span<uint> rows)
    {
        if (Closed) rows.Fill(uint.MaxValue);
        else
            for (int z = 0; z < S; z++) rows[z] |= _dense[z];
    }

    /// <summary>Sieht man durch diesen Block hindurch?</summary>
    public bool IsOpen(int x, int y, int z) => AlongX is null ? !Closed : (AlongX[y * S + z] >> x & 1) != 0;

    public static ChunkOpening Of(Chunk chunk)
    {
        if (chunk.IsUniform) return BlockRegistry.Hides(chunk.UniformBlock) ? Solid : Empty;
        uint[] alongX = new uint[S * S], alongZ = new uint[S * S];
        var opening = new ChunkOpening { AlongX = alongX, AlongZ = alongZ };
        var blocks = chunk.Blocks;
        uint any = 0, all = uint.MaxValue;
        for (int y = 0, i = 0; y < S; y++)
        for (int z = 0; z < S; z++)
        {
            uint row = 0;
            for (int x = 0; x < S; x++, i++)
            {
                if (BlockRegistry.Hides(blocks[i])) continue;
                row |= 1u << x;
                alongZ[y * S + x] |= 1u << z;
            }
            alongX[y * S + z] = row;
            opening._dense[z] |= ~row;
            any |= row;
            all &= row;
        }
        return any == 0 ? Solid : all == uint.MaxValue ? Empty : opening;
    }
}

/// <summary>
/// Welche Chunks man vom Auge aus überhaupt sehen kann. Das Auge steht irgendwo in seinem Chunk; von dort laufen alle denkbaren Blicke Schicht um
/// Schicht nach außen, und was keiner trifft, muss niemand bauen und zeichnen: Höhlen unter der Wiese, das Land hinter dem Berg. Gerechnet wird
/// großzügig, es bleibt immer mehr übrig, als man wirklich sieht.
/// </summary>
public sealed class ChunkSight
{
    private const int High = WorldConstants.ChunkColumnHeight, S = WorldConstants.ChunkSize;

    /// <summary>So weit (Chunks) wird höchstens gesehen, zur Seite und über die Welt hinaus nach oben und unten.</summary>
    private const int Farthest = 48, Beyond = 8;

    private readonly Dictionary<ChunkPos, ChunkOpening> _openings = new();

    /// <summary>Je Säule: Chunks unterhalb dieser Höhe haben über jeder Stelle etwas Dichtes.</summary>
    private readonly Dictionary<(int X, int Z), int> _covered = new();

    public int Count => _openings.Count;

    public bool Knows(ChunkPos pos) => _openings.ContainsKey(pos);

    public void Set(ChunkPos pos, ChunkOpening opening)
    {
        _openings[pos] = opening;
        Recover(pos);
    }

    public void Remove(ChunkPos pos)
    {
        if (_openings.Remove(pos)) Recover(pos);
    }

    /// <summary>Liegt dieser Chunk ganz unter der Erde? Über jeder seiner Säulen steht dann weiter oben etwas Dichtes.</summary>
    public bool IsCovered(ChunkPos pos) => pos.Y < Roof(pos.X, pos.Z);

    /// <summary>Chunks dieser Säule unterhalb dieser Höhe liegen ganz unter der Erde.</summary>
    public int Roof(int x, int z) => _covered.GetValueOrDefault((x, z));

    private void Recover(ChunkPos pos)
    {
        Span<uint> rows = stackalloc uint[S];
        rows.Clear();
        for (int y = High - 1; y > 0; y--)
        {
            if (!_openings.TryGetValue(new ChunkPos(pos.X, y, pos.Z), out var opening)) continue;
            opening.Cover(rows);
            bool full = true;
            foreach (uint row in rows) full &= row == uint.MaxValue;
            if (!full) continue;
            _covered[(pos.X, pos.Z)] = y;
            return;
        }
        _covered.Remove((pos.X, pos.Z));
    }

    /// <summary>
    /// Sammelt in <paramref name="seen"/>, was von irgendwo in diesem Chunk zu sehen ist. Mit <paramref name="around"/> zählt auch, was man aus den Chunks
    /// ringsum sieht: Das wird gleich gebraucht, wenn das Auge weitergeht.
    /// </summary>
    public void Look(ChunkPos eye, HashSet<ChunkPos> seen, int around = 0) => Look(eye.Offset(-around, -around, -around), eye.Offset(around, around, around), seen);

    /// <summary>Der betrachtete Ausschnitt in Chunks und was darin offen ist (null: unbekannt, gilt als dicht).</summary>
    private int _x0, _y0, _z0, _nx, _ny, _nz;
    private ChunkOpening?[] _grid = [];
    private bool[] _hit = [];
    private uint[] _rays = [], _before = [], _aside = [], _touched = [];

    /// <summary>Dasselbe für ein Auge, das irgendwo in diesen Chunks ist, etwa weil es gerade auf ihre Grenze zugeht.</summary>
    public void Look(ChunkPos low, ChunkPos high, HashSet<ChunkPos> seen)
    {
        seen.Clear();
        int y0 = System.Math.Clamp(low.Y, -Beyond, High - 1 + Beyond), y1 = System.Math.Clamp(high.Y, y0, High - 1 + Beyond);
        int left = low.X, right = high.X, back = low.Z, front = high.Z;
        foreach (var p in _openings.Keys)
        {
            if (p.X < low.X - Farthest || p.X > high.X + Farthest || p.Z < low.Z - Farthest || p.Z > high.Z + Farthest) continue;
            (left, right, back, front) = (System.Math.Min(left, p.X), System.Math.Max(right, p.X), System.Math.Min(back, p.Z), System.Math.Max(front, p.Z));
        }
        (_x0, _y0, _z0) = (left, System.Math.Min(0, y0), back);
        (_nx, _ny, _nz) = (right - left + 1, System.Math.Max(High - 1, y1) - _y0 + 1, front - back + 1);
        int size = _nx * _ny * _nz;
        if (_grid.Length < size) (_grid, _hit) = (new ChunkOpening?[size], new bool[size]);
        Array.Clear(_hit, 0, size);
        for (int y = 0, i = 0; y < _ny; y++)
        for (int z = 0; z < _nz; z++)
        for (int x = 0; x < _nx; x++, i++)
            _grid[i] = y + _y0 is < 0 or >= High ? ChunkOpening.Empty : _openings.GetValueOrDefault(new ChunkPos(x + _x0, y + _y0, z + _z0));

        var east = new Axis('x', _nx, 1, (low.X - _x0, high.X - _x0));
        var north = new Axis('z', _nz, _nx, (low.Z - _z0, high.Z - _z0));
        var sky = new Axis('y', _ny, _nx * _nz, (y0 - _y0, y1 - _y0));
        for (int way = 0; way < 8; way++)
        {
            bool a = (way & 1) != 0, b = (way & 2) != 0, ahead = (way & 4) != 0;
            Sweep(east, north, sky, ahead, a, b);
            Sweep(north, east, sky, ahead, a, b);
            Sweep(sky, east, north, ahead, a, b);
        }
        for (int y = 0, i = 0; y < _ny; y++)
        for (int z = 0; z < _nz; z++)
        for (int x = 0; x < _nx; x++, i++)
            if (_hit[i] && _grid[i] is not null && y + _y0 is >= 0 and < High) seen.Add(new ChunkPos(x + _x0, y + _y0, z + _z0));
    }

    /// <summary>Eine Achse des Ausschnitts: so viele Chunks lang, so weit liegen Nachbarn im Feld auseinander, und dort steht das Auge.</summary>
    private readonly record struct Axis(char Name, int Length, int Stride, (int From, int To) Eye);

    /// <summary>
    /// Alle Blicke, die am schnellsten entlang <paramref name="on"/> vorankommen (vorwärts oder zurück) und dabei zur einen oder anderen Seite driften. Je
    /// Schicht rückt ein solcher Blick um höchstens einen Block in jede der beiden Richtungen: Aus den Stellen, die er in einer Schicht erreicht, folgen
    /// so die der nächsten. Ein Wort trägt 32 Blöcke entlang <paramref name="bits"/>, die Zeilen liegen entlang <paramref name="rows"/>.
    /// </summary>
    private void Sweep(Axis on, Axis bits, Axis rows, bool ahead, bool bitsUp, bool rowsUp)
    {
        int words = bits.Length, height = rows.Length * S, area = words * height, slab = words * rows.Length;
        if (_rays.Length < area) _rays = new uint[area];
        if (_before.Length < words) (_before, _aside) = (new uint[words], new uint[words]);
        if (_touched.Length < slab) _touched = new uint[slab];
        Array.Clear(_rays, 0, area);
        var (rays, before, aside, touched) = (_rays, _before, _aside, _touched);

        bool rowPerLayer = on.Name == 'y'; // entlang Y zählt die Schicht in 32er-Schritten, sonst die Zeile
        int layers = on.Length * S, step = ahead ? 1 : -1;
        int perRow = rowPerLayer ? 1 : S, perLayer = rowPerLayer ? S : 1;
        bool alongZ = bits.Name == 'z';
        // Nur soweit schon Blicke reichen, plus ein Block je Schicht
        int top = rows.Eye.From * S, end = rows.Eye.To * S + S - 1, first = bits.Eye.From, last = bits.Eye.To;
        for (int n = ahead ? on.Eye.From * S : on.Eye.To * S + S - 1; n >= 0 && n < layers; n += step)
        {
            int slice = n / S, inLayer = n % S * perLayer;
            bool atEye = slice >= on.Eye.From && slice <= on.Eye.To;
            int v0 = System.Math.Max(0, rowsUp ? top : top - 1), v1 = System.Math.Min(height - 1, rowsUp ? end + 1 : end);
            int u0 = System.Math.Max(0, bitsUp ? first : first - 1), u1 = System.Math.Min(words - 1, bitsUp ? last + 1 : last);
            Array.Clear(before, u0, u1 - u0 + 1);
            Array.Clear(aside, u0, u1 - u0 + 1);
            (int newTop, int newEnd, int newFirst, int newLast) = (int.MaxValue, -1, int.MaxValue, -1);
            for (int k = v1 - v0, v = rowsUp ? v0 : v1; k >= 0; k--, v += rowsUp ? 1 : -1)
            {
                int cv = v / S, at = v % S * perRow + inLayer, line = v * words, row = on.Stride * slice + rows.Stride * cv, mark = cv * words;
                bool eyeRow = atEye && cv >= rows.Eye.From && cv <= rows.Eye.To;
                uint carry = 0, carryAside = 0, some = 0;
                for (int j = u1 - u0, u = bitsUp ? u0 : u1; j >= 0; j--, u += bitsUp ? 1 : -1)
                {
                    uint come = rays[line + u];
                    if (eyeRow && u >= bits.Eye.From && u <= bits.Eye.To) come = uint.MaxValue;
                    uint over = before[u], both = aside[u];
                    if ((come | over | both | carry | carryAside) == 0) continue;
                    var chunk = _grid[row + u * bits.Stride];
                    uint open = chunk is null ? 0 : (alongZ ? chunk.AlongZ : chunk.AlongX) is { } mask ? mask[at] : chunk.Closed ? 0 : uint.MaxValue;
                    uint here = come & open;
                    uint side = bitsUp ? here << 1 | carry : here >> 1 | carry;
                    uint sideOpen = side & open, overOpen = over & open;
                    uint corner = both | (bitsUp ? overOpen << 1 | carryAside : overOpen >> 1 | carryAside);
                    carry = bitsUp ? here >> 31 : here << 31;
                    carryAside = bitsUp ? overOpen >> 31 : overOpen << 31;
                    touched[mark + u] |= come | side | over | corner;
                    before[u] = here;
                    aside[u] = sideOpen;
                    uint all = here | sideOpen | overOpen | corner & open;
                    rays[line + u] = all;
                    if (all == 0) continue;
                    some |= all;
                    if (u < newFirst) newFirst = u;
                    if (u > newLast) newLast = u;
                }
                if (some == 0) continue;
                if (v < newTop) newTop = v;
                if (v > newEnd) newEnd = v;
            }
            (top, end, first, last) = (newTop, newEnd, newFirst, newLast);
            bool eyeNext = n + step >= 0 && (n + step) / S is var next && next >= on.Eye.From && next <= on.Eye.To;
            if (eyeNext)
            {
                (top, end) = (System.Math.Min(top, rows.Eye.From * S), System.Math.Max(end, rows.Eye.To * S + S - 1));
                (first, last) = (System.Math.Min(first, bits.Eye.From), System.Math.Max(last, bits.Eye.To));
            }
            if (n % S == (ahead ? S - 1 : 0) || end < 0)
            {
                for (int cv = 0, i = 0; cv < rows.Length; cv++)
                for (int u = 0; u < words; u++, i++)
                {
                    if (touched[i] == 0) continue;
                    touched[i] = 0;
                    _hit[on.Stride * slice + rows.Stride * cv + bits.Stride * u] = true;
                }
                if (end < 0) return; // hier kommt kein Blick weiter
            }
        }
    }
}
