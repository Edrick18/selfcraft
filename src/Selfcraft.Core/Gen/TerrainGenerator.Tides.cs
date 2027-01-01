using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Wo Ebbe und Flut wirken (<see cref="Tides"/>): am Meer ganz, landeinwärts, an Flüssen und in Sümpfen nicht.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Bis zu diesem Wert des Kontinentrauschens wirken die Gezeiten voll, ab dem zweiten gar nicht: Senken weit im Land bleiben ruhig.</summary>
    private const double TideSea = -0.16, TideLand = -0.06;

    private readonly ConcurrentDictionary<(int, int), byte> _tideCorners = new();

    private const int TideStep = TideCorners.Step;

    /// <summary>Anteil der Gezeiten am Punkt (<paramref name="px"/>, <paramref name="pz"/>) eines Gitters von <see cref="TideCorners.Step"/> Blöcken, 0 bis 255.</summary>
    private byte TideCorner(int px, int pz)
    {
        if (_tideCorners.TryGetValue((px, pz), out byte known)) return known;
        if (_tideCorners.Count > 400_000) _tideCorners.Clear();
        return _tideCorners[(px, pz)] = (byte)System.Math.Round(TideShare(px * TideStep, pz * TideStep) * 255);
    }

    private double TideShare(int x, int z)
    {
        double share = TideCoast(x, z);
        if (share <= 0) return 0;
        // Flusswasser auf Meereshöhe reicht bis an seine Mündung. Alle Punkte um eine Säule mit Fluss müssen ruhig sein, sonst stünde dort eine Kante
        if (Continent(x, z) < RiverSea - 0.08) return share; // hier draußen ist sicher keiner
        for (int dz = -TideStep; dz <= TideStep; dz += 4)
        for (int dx = -TideStep; dx <= TideStep; dx += 4)
            if (RawRiverAt(x + dx, z + dz) is { Edge: < 2.5, Lake: false } && RawHeight(x + dx, z + dz) > Sea - 6) return 0;
        return share;
    }

    /// <summary>Dasselbe ohne die Flüsse, für das Fernland und als erster Schritt: nur nach Küste und Sumpf.</summary>
    private double TideCoast(int x, int z)
    {
        double share = 1 - SmoothStep(TideSea, TideLand, Continent(x, z));
        return share <= 0 ? 0 : share * (1 - SmoothStep(0.25, 0.5, Swampiness(x, z)));
    }

    /// <summary>Gezeiten und Jahresmittel für einen Chunk.</summary>
    public TideCorners TideCornersOf(int cx, int cz)
    {
        const int side = TideCorners.Side, per = side - 1;
        var data = new byte[TideCorners.Size];
        for (int k = 0; k < side * side; k++) data[k] = TideCorner(cx * per + k % side, cz * per + k / side);
        for (int k = 0; k < 4; k++)
        {
            double mean = MeanTemperature?.Invoke((cx + (k & 1)) * S, (cz + (k >> 1)) * S) ?? 10;
            data[side * side + k] = (byte)System.Math.Clamp(System.Math.Round((mean - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) * 255), 0, 255);
        }
        return new TideCorners(data);
    }

    /// <summary>Anteil für eine Zelle Fernland (0 bis 255): in den feinen Stufen wie in den Chunks, in den groben ohne die Flüsse.</summary>
    private byte FarTide(FarKey key, int x, int z)
    {
        if (key.Cell > 8) return (byte)System.Math.Round(TideCoast(x, z) * 255);
        const int step = TideStep;
        int px = (int)System.Math.Floor((double)x / step), pz = (int)System.Math.Floor((double)z / step);
        double tx = (x - px * step + 0.5) / step, tz = (z - pz * step + 0.5) / step;
        double north = TideCorner(px, pz) * (1 - tx) + TideCorner(px + 1, pz) * tx, south = TideCorner(px, pz + 1) * (1 - tx) + TideCorner(px + 1, pz + 1) * tx;
        return (byte)System.Math.Round(north * (1 - tz) + south * tz);
    }
}
