using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Parkett: fünf Muster in zwölf Hölzern, als voller Block und als dünner Belag aus Stäben. Der Belag ist eine Auflage (<see cref="Overlays"/>) und liegt darum auch auf Treppen und
/// Halbblöcken desselben Holzes. Die Muster sind große Bilder wie <see cref="Meshing.WallPanels"/>: Welcher Teil auf einem Block liegt, hängt von seinem Ort ab, so laufen die
/// Stäbe über die Blöcke weiter. Gemalt sind sie grau und nehmen die Farbe ihres Holzes an: eine Kachel für alle Hölzer.
/// </summary>
public static class Parquet
{
    /// <summary>Erste Bildnummer in den Auflagen, weit hinter den gemalten (<see cref="Overlays.ImageCount"/>); der Farbton ist das Holz.</summary>
    public const int FirstImage = 1000;

    public static readonly (string Key, string Name, int Size)[] Patterns =
    [
        ("herringbone", "Fischgrät", 2), ("strip", "Schiffsboden", 2), ("cube", "Würfel", 1), ("panel", "Tafeln", 2), ("star", "Dielenstern", 2),
    ];

    /// <summary>Kacheln aller Muster zusammen, und wo die eines Musters anfangen.</summary>
    public static readonly int TileCount = Patterns.Sum(p => p.Size * p.Size);

    public static int FirstTile(ParquetPattern pattern) => Patterns.Take((int)pattern).Sum(p => p.Size * p.Size);

    public static readonly OverlayLook[] Looks = [.. Patterns.Select((p, i) => new OverlayLook(FirstImage + i, "parquet_" + p.Key, p.Name, OverlayGroup.Parquet, FirstImage + i, 1, 1, 1, false))];

    /// <summary>Farbe je Holz, in der Reihenfolge von <see cref="TimberworkPack.Woods"/>: das Mittel seiner Bretter, etwas heller, denn Parkett hat weniger Fugen.</summary>
    public static (byte R, byte G, byte B)[] WoodRgb => Tones.Value;

    private static readonly Lazy<(byte R, byte G, byte B)[]> Tones = new(() =>
        [.. TimberworkPack.Woods.Select(w =>
        {
            var tile = Meshing.TextureAtlas.BuildTileRgba(w.Planks);
            byte Mean(int channel) => (byte)System.Math.Min(255, Enumerable.Range(0, tile.Length / 4).Average(i => tile[i * 4 + channel]) * 1.06);
            return (Mean(0), Mean(1), Mean(2));
        })]);

    public static bool Is(ushort entry) => Overlays.ImageOf(entry) is >= FirstImage and var i && i < FirstImage + HearthIds.Patterns && Overlays.HueOf(entry) < HearthIds.Woods;

    public static ParquetPattern PatternOf(ushort entry) => (ParquetPattern)(Overlays.ImageOf(entry) - FirstImage);

    public static ushort Entry(ParquetPattern pattern, int wood, int turn = 0) => Overlays.Entry(FirstImage + (int)pattern, turn, wood);

    /// <summary>Die Auflagen eines vollen Parkettblocks: dasselbe auf allen Seiten.</summary>
    public static ushort[] Sides(ushort block) => BlockSides[block - HearthIds.Parquet];

    /// <summary>Was auf einem Parkettblock liegt: seine eigenen Auflagen, auf den übrigen Seiten das Parkett.</summary>
    public static ushort[] Under(ushort block, ushort[] own)
    {
        var all = (ushort[])own.Clone();
        for (int f = 0; f < Overlays.Faces; f++) if (all[f] == 0) all[f] = Sides(block)[f];
        return all;
    }

    private static readonly ushort[][] BlockSides =
        [.. Enumerable.Range(0, HearthIds.Woods * HearthIds.Patterns).Select(i => Enumerable.Repeat(Entry((ParquetPattern)(i % HearthIds.Patterns), i / HearthIds.Patterns), Overlays.Faces).ToArray())];

    /// <summary>
    /// Welche Kachel eines Musters auf dieser Seite des Blocks liegt (ab 0, über alle Muster gezählt). Es reicht der Ort im Chunk: Dessen Kante ist ein Vielfaches jedes Bildes.
    /// </summary>
    public static int TileAt(ushort entry, int face, int x, int y, int z)
    {
        var pattern = PatternOf(entry);
        int size = Patterns[(int)pattern].Size, first = FirstTile(pattern);
        if (size == 1) return first;
        var (right, down) = Overlays.Steps(face, Overlays.TurnOf(entry));
        int column = x * right.X + y * right.Y + z * right.Z, row = x * down.X + y * down.Y + z * down.Z;
        return first + ((row % size + size) % size) * size + (column % size + size) % size;
    }

    public static string NameOf(ushort entry) => $"{Patterns[(int)PatternOf(entry)].Name}, {TimberworkPack.Woods[Overlays.HueOf(entry)].Name}";

    public static ushort Board(int wood) => Boards.Of(wood);
}
