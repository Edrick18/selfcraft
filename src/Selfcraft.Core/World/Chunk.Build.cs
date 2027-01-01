using Selfcraft.Core.Content.Modes;

namespace Selfcraft.Core.World;

/// <summary>Viele Stellen auf einmal ändern (Bauwerkzeuge, Content/Modes/BuildTools).</summary>
public sealed partial class Chunk
{
    /// <summary>
    /// Setzt an den Stellen <paramref name="at"/> (<see cref="Index"/>) die Kennungen <paramref name="ids"/> samt Form, Wasser, Verkleidung und Auflagen
    /// aus <paramref name="more"/>. Dasselbe wie lauter einzelne <see cref="Set"/> und <see cref="SetShape"/>, nur werden die Wörterbücher einmal
    /// abgeschrieben statt je Stelle: Bei tausenden gemeißelten Blöcken stünde der Server sonst sekundenlang.
    /// </summary>
    internal void Apply(ReadOnlySpan<ushort> at, ReadOnlySpan<ushort> ids, IReadOnlyDictionary<ushort, CellMore>? more)
    {
        if (at.Length == 0) return;
        if (_blocks is null) Unfold();
        else Own(); // das Spiel im selben Programm liest vielleicht noch darin
        var (shapes, wet, inlays, overlays) = (_shapes, _wet, _inlays, _overlays);
        if (more is { Count: > 0 } || shapes is not null || wet is not null || inlays is not null || overlays is not null)
        {
            shapes = shapes is null ? [] : new(shapes);
            wet = wet is null ? [] : new(wet);
            inlays = inlays is null ? [] : new(inlays);
            overlays = overlays is null ? [] : new(overlays);
        }
        for (int i = 0; i < at.Length; i++)
        {
            (ushort index, ushort id) = (at[i], ids[i]);
            _blocks![index] = id;
            if (shapes is null) continue;
            shapes.Remove(index);
            wet!.Remove(index);
            inlays!.Remove(index);
            overlays!.Remove(index);
            if (more is null || !more.TryGetValue(index, out var m)) continue;
            if (m.Shape is not null && Chiseled.Is(id)) shapes[index] = m.Shape;
            if (m.Water >= 0 && Chiseled.Is(id)) wet[index] = (byte)m.Water;
            if (m.Inlay != 0 && Constructs.Keeps(id)) inlays[index] = m.Inlay;
            if (m.Overlays is { } six && !Array.TrueForAll(six, e => e == 0)) overlays[index] = six;
        }
        if (shapes is not null)
        {
            _shapes = shapes.Count == 0 ? null : shapes;
            _wet = wet!.Count == 0 ? null : wet;
            _inlays = inlays!.Count == 0 ? null : inlays;
            _overlays = overlays!.Count == 0 ? null : overlays;
        }
        _tops = ComputeTops(_blocks!);
        Changes++;
    }
}
