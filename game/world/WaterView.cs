using System;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Wie es mit dem Kopf unter Wasser aussieht: Farbe der Trübung (linear, bei vollem Tag, in Augenhöhe), wie weit man sieht (Blöcke, bis zwei Drittel
/// verschwunden sind) und die Höhe der Wasserfläche über den Augen. Seen und Flüsse sind grün und trüber, das Meer ist blau, warmes Meer am klarsten.
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public readonly record struct WaterView(Vector3 Color, float Sight, float Top)
{
    private static readonly (Vector3 Color, float Sight) Lake = (new(0.054f, 0.120f, 0.084f), 10), River = (new(0.060f, 0.134f, 0.108f), 11.5f),
        CoolSea = (new(0.038f, 0.106f, 0.120f), 13), WarmSea = (new(0.040f, 0.150f, 0.178f), 20);

    /// <summary>So weit über den Augen wird die Wasserfläche höchstens gesucht.</summary>
    private const int Highest = 48;

    /// <summary>Sicht für Augen an dieser Stelle; nur aufrufen, wenn sie unter Wasser sind.</summary>
    public static WaterView At(ChunkMap world, Vec3d eye)
    {
        var pos = eye.ToBlockPos();
        int y = pos.Y;
        while (y < pos.Y + Highest && BlockRegistry.IsLiquid(world.GetBlock(new BlockPos(pos.X, y + 1, pos.Z)))) y++;
        ushort surface = world.GetBlock(new BlockPos(pos.X, y, pos.Z));
        float top = y + BlockRegistry.LiquidHeight(surface);
        var (color, sight) = Streams.Is(surface) ? River : y != WorldConstants.SeaLevel ? Lake : SeaAt(world, pos);
        return new WaterView(color, sight, top);
    }

    private static (Vector3 Color, float Sight) SeaAt(ChunkMap world, BlockPos pos)
    {
        if (world.GetChunk(pos.Chunk)?.Climate is not { Length: ColumnClimate.Size } climate) return CoolSea;
        double mean = ColumnClimate.At(climate, pos.X & WorldConstants.ChunkMask, pos.Z & WorldConstants.ChunkMask).Temperature;
        float warm = (float)Mathf.SmoothStep(TerrainGenerator.CoolSeaBelow, TerrainGenerator.WarmSeaAbove, mean);
        return (CoolSea.Color.Lerp(WarmSea.Color, warm), Mathf.Lerp(CoolSea.Sight, WarmSea.Sight, warm));
    }

    /// <summary>Gleitet von dieser Sicht zur nächsten, damit an der Flussmündung nichts springt.</summary>
    public WaterView Toward(WaterView next, float step) => new(Color.Lerp(next.Color, step), Mathf.Lerp(Sight, next.Sight, step), next.Top);
}
