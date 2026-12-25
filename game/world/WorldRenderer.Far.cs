using System;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Grenze zum Fernland (<see cref="FarRenderer"/>): Solange es eine Säule zeigt, bleiben ihre Netze unsichtbar, und ist der Chunk schon fort, bleiben sie stehen,
/// bis es ihn ablöst.
/// </summary>
public partial class WorldRenderer
{
    /// <summary>Zeigt das Fernland diese Säule? Null: Es ist keines da.</summary>
    public Func<(int X, int Z), bool>? HeldBack { get; set; }

    /// <summary>Zählt hoch, wenn eine Säule fertig geworden sein kann.</summary>
    public int BuiltRound { get; private set; }

    /// <summary>Netze von Säulen, deren Chunks schon fort sind.</summary>
    private readonly Dictionary<(int X, int Z), List<(ChunkPos Pos, Piece Piece)>> _left = new();

    /// <summary>Alle Säulen mit Netzen.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> ColumnsForTest => _meshes.Keys.GroupBy(p => (p.X, p.Z)).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>Ist die ganze Säule gebaut, soweit man sie sieht? Eine, von der es kein einziges Netz gibt, zählt nicht: Sie liegt verdeckt.</summary>
    public bool IsWhole((int X, int Z) column)
    {
        bool any = false;
        for (int y = WorldConstants.ChunkColumnHeight - 1; y >= 0; y--)
        {
            var pos = new ChunkPos(column.X, y, column.Z);
            if (!IsMeshed(pos)) return false;
            any |= _meshes.ContainsKey(pos);
        }
        return any;
    }

    /// <summary>Die Säule wird jetzt anders gezeigt (<see cref="HeldBack"/>).</summary>
    public void Turn((int X, int Z) column)
    {
        for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
        {
            var pos = new ChunkPos(column.X, y, column.Z);
            if (_meshes.TryGetValue(pos, out var piece)) Place(pos, piece);
        }
    }

    private void Leave(ChunkPos pos, Piece piece)
    {
        if (!_left.TryGetValue((pos.X, pos.Z), out var pieces)) _left[(pos.X, pos.Z)] = pieces = [];
        pieces.Add((pos, piece));
    }

    private void MoveLeft()
    {
        foreach (var pieces in _left.Values)
        foreach (var (pos, piece) in pieces) piece.Node.Position = ToLocal(pos.Origin);
    }

    /// <summary>Räumt die Netze einer Säule ab, deren Chunks fort sind.</summary>
    public void Clear((int X, int Z) column)
    {
        if (!_left.Remove(column, out var pieces)) return;
        foreach (var (_, piece) in pieces) piece.Node.QueueFree();
    }
}
