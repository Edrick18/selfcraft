using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Wilde Beerensträucher in Flecken je Chunk-Säule, wie in Vintage Story (blockpatches/berrybush.json, Zahlen in <see cref="BerryBushes.Kinds"/>). Sie stehen nur, wo sonst nichts
/// oder hohes Gras wüchse, alles andere in der Welt bleibt, wie es ist.
/// </summary>
public sealed partial class TerrainGenerator
{
    private const int BerryCell = 32, BerrySalt = 8100;

    private readonly RecentCells<(int, int), byte[]> _berries = new();
    private static readonly byte[] NoBerries = [];

    /// <summary>Welcher Strauch auf dieser Säule steht (in der Stufe, die er am Anfang der Welt hätte), sonst Luft.</summary>
    private ushort BerryBushAt(int x, int z, int y)
    {
        int cx = FloorDiv(x, BerryCell), cz = FloorDiv(z, BerryCell);
        var spots = BerriesIn(cx, cz);
        if (spots.Length == 0 || spots[(z - cz * BerryCell) * BerryCell + x - cx * BerryCell] is not (> 0 and var spot)) return BlockIds.Air;
        var start = BerryBushes.WildStart(Seed, new BlockPos(x, y, z), 0, 24);
        return BerryBushes.BlockOf(BerryBushes.Kinds[spot - 1], start.Stage, start.Health);
    }

    private byte[] BerriesIn(int cx, int cz) => _berries.TryGet((cx, cz), out var spots) ? spots : _berries.Keep((cx, cz), BerrySpots(cx, cz));

    /// <summary>Reicht ein Fleck Beerensträucher in diese Chunk-Säule? Ob dort auch einer steht, hängt noch am Boden.</summary>
    public bool HasBerries(int cx, int cz) => BerriesIn(cx, cz).Length > 0;

    /// <summary>Alle Sträucher einer Chunk-Säule: Art + 1 je Block, leer ohne. Kein Strauch steht weiter als 15 Blöcke von der Mitte seines Flecks, darum genügen die Nachbarn.</summary>
    private byte[] BerrySpots(int cx, int cz)
    {
        byte[]? spots = null;
        for (int nz = cz - 1; nz <= cz + 1; nz++)
        for (int nx = cx - 1; nx <= cx + 1; nx++)
            foreach (var kind in BerryBushes.Kinds)
            for (int patch = 0; patch < (kind.Wild.UnderTrees ? 2 : 1); patch++)
            {
                double U(int roll) => Hashing.Unit(Seed + BerrySalt + kind.Index, nx, roll + patch * 1000, nz);
                var wild = kind.Wild;
                if (patch == 0 && U(0) >= wild.Chance * BerryPatch.Tries) continue;
                int mx = nx * BerryCell + (int)(U(1) * BerryCell), mz = nz * BerryCell + (int)(U(2) * BerryCell);
                if (patch == 1 && (U(0) >= 0.5 || U(0) >= wild.TreeChance(Forest01(mx, mz), Fertile(mx, mz, SurfaceHeight(mx, mz))))) continue;
                int count = (int)System.Math.Floor(wild.Amount.At(U(3), U(4), U(5)) + U(6));
                if (count <= 0 || !Suits(wild, mx, mz)) continue;
                for (int i = 0; i < count; i++)
                {
                    int j = 16 + i * 8;
                    int x = mx + (int)System.Math.Round(wild.Spread.At(U(j), U(j + 1), U(j + 2))) - cx * BerryCell;
                    int z = mz + (int)System.Math.Round(wild.Spread.At(U(j + 3), U(j + 4), U(j + 5))) - cz * BerryCell;
                    if ((uint)x >= BerryCell || (uint)z >= BerryCell) continue;
                    ref byte spot = ref (spots ??= new byte[BerryCell * BerryCell])[z * BerryCell + x];
                    if (spot == 0) spot = (byte)(kind.Index + 1);
                }
            }
        return spots ?? NoBerries;
    }

    /// <summary>Passt die Gegend an der Mitte eines Flecks zu dieser Art?</summary>
    private bool Suits(BerryPatch wild, int x, int z)
    {
        double forest = Forest01(x, z);
        if (forest < wild.MinForest || forest > wild.MaxForest) return false;
        int h = SurfaceHeight(x, z);
        double mean = MeanAt(x, z, h);
        if (mean < wild.MinT || mean > wild.MaxT || h + 1 - Sea > wild.MaxHigh * (WorldConstants.WorldHeight - Sea)) return false;
        double rain = Rain(x, z, h) / 255, fertile = Fertile(x, z, h);
        return rain >= wild.MinRain && rain <= wild.MaxRain && fertile >= wild.MinSoil && fertile <= wild.MaxSoil;
    }

    private double MeanAt(int x, int z, int h) => (MeanTemperature?.Invoke(x, z) ?? 12) - Climate.HeightCooling(h + 1);

    /// <summary>Fruchtbarkeit des Klimas auf dieser Säule; danach richten sich die Flecken, nicht nach der Güte des Bodens.</summary>
    private double Fertile(int x, int z, int h) => ClimateFertility.At(Rain(x, z, h) / 255, MeanAt(x, z, h), ClimateFertility.RelativeHeight(h));
}
