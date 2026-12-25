namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Flusswasser: acht Richtungen, dazu ruhig oder schnell (<see cref="Streams.Make"/>).</summary>
    public const ushort RiverWater = StreamsFrom, RiverWaterEnd = RiverWater + 2 * Streams.Directions;
}

/// <summary>
/// Gruppe „Flusswasser“: stehendes Quellwasser mit Strömung. Es gilt überall als Quelle (<see cref="BlockRegistry.FlowLevel"/> 0), darum fließt
/// und rechnet der Server hier nichts; wohin es zieht, steht schon in der Kennung, die auch das Spiel kennt. Die Welterzeugung setzt es in
/// Flüsse und Bäche (<c>TerrainGenerator.StandingWater</c>). Was die Strömung mitnimmt, fragt <see cref="Waters.CurrentAt"/>. Kennungen ab
/// <see cref="BlockIds.StreamsFrom"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Streams
{
    public const int Directions = 8;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.RiverWater, "river_water", "Flusswasser")
        {
            Extra = 2 * Directions, Render = RenderKind.Liquid, Solid = false, Hardness = -1, Interactable = false,
            // sonst in allem wie Wasser: Fläche, Licht, Eimer
            Tune = (d, _) => d with { Drop = BlockIds.Air, TileTop = BlockRegistry.TileWater, TileBottom = BlockRegistry.TileWater, TileSide = BlockRegistry.TileWater, LightOpacity = BlockDef.WaterOpacity },
        },
    ];

    // Flusswasser zeigt die Wasserkachel: Die eigenen Kacheln und die Nummern für Gegenstände der Gruppe gehören den Erzen (Minerals.Tile2, Modern.GroupOf)

    /// <summary>So schnell zieht das Wasser im ruhigen Unterlauf und in Bach und Schnelle (Blöcke je Sekunde). Beides schwächer als ein Schwimmer.</summary>
    public const double CalmPace = 0.45, FastPace = 1.3;

    /// <summary>Flusswasser, auch das, in dem etwas wächst (<see cref="Waterlife.StreamOf"/>).</summary>
    public static bool Is(ushort id) => IndexOf(id) >= 0;

    /// <summary>Welches Flusswasser hier zieht: Richtung (0–7), dazu 8 für schnelles; −1 für alles andere.</summary>
    public static int IndexOf(ushort id) => id >= BlockIds.RiverWater && id < BlockIds.RiverWaterEnd ? id - BlockIds.RiverWater : Waterlife.StreamOf(id);

    /// <summary>Flusswasser, das in Richtung (<paramref name="dx"/>, <paramref name="dz"/>) zieht.</summary>
    public static ushort Make(double dx, double dz, bool fast)
    {
        int dir = (int)System.Math.Round(System.Math.Atan2(dz, dx) / System.Math.Tau * Directions) & Directions - 1;
        return (ushort)(BlockIds.RiverWater + (fast ? Directions : 0) + dir);
    }

    public static bool IsFast(ushort id) => IndexOf(id) >= Directions;

    public static double PaceOf(ushort id) => !Is(id) ? 0 : IsFast(id) ? FastPace : CalmPace;

    /// <summary>Wohin es zieht: Länge 1, null für alles andere.</summary>
    public static (double X, double Z) DirectionOf(ushort id) => IndexOf(id) is >= 0 and var n ? Turn[n & Directions - 1] : (0, 0);

    private static readonly (double X, double Z)[] Turn = [.. Enumerable.Range(0, Directions).Select(k => (System.Math.Cos(k * System.Math.Tau / Directions), System.Math.Sin(k * System.Math.Tau / Directions)))];
}
