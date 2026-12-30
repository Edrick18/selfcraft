using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Die Gruppe Wiese in der Welt (<see cref="Meadow"/>): Kräuter in kleinen Flecken und Waldboden unter Bäumen. Zahlen vorläufig von Claude.</summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Kräuter ----------------

    public const int HerbCell = 32;

    /// <summary>Anteil der Zellen mit einem Fleck Kräuter, sofern dort eine Art passt.</summary>
    public const double HerbPatchChance = 0.45;

    private const int HerbSalt = 0x3f63, LargestHerbPatch = 8;

    private readonly ConcurrentDictionary<(int, int), WildFlower?> _herbCells = new();

    /// <summary>Welches Kraut in einer Zelle wächst: nach Gewicht unter den passenden, <paramref name="pick"/> 0 bis 1; null, wenn keines passt.</summary>
    public static WildFlower? HerbFor(double temp, double rain, double forest, int height, double pick)
    {
        double sum = Herbs.All.Where(f => FlowerSuits(f, temp, rain, forest, height)).Sum(f => f.Weight), at = pick * sum;
        WildFlower? last = null;
        foreach (var f in Herbs.All)
        {
            if (!FlowerSuits(f, temp, rain, forest, height)) continue;
            last = f;
            if ((at -= f.Weight) < 0) break;
        }
        return last;
    }

    /// <summary>
    /// Das Kraut auf dieser Säule (Boden in Höhe <paramref name="h"/>), sonst Luft. Eine eigene Schicht neben den Wildblumen (<see cref="WildFlowerAt"/>), damit
    /// deren Felder bleiben, wie sie waren.
    /// </summary>
    public ushort HerbAt(int x, int z, int h)
    {
        if (MeanTemperature is not { } climate) return BlockIds.Air;
        double roll = Hashing.Unit(Seed + HerbSalt, x, 0, z);
        if (roll >= DensestFlowers) return BlockIds.Air;
        int cx = FloorDiv(x, HerbCell), cz = FloorDiv(z, HerbCell);
        double U(int k) => Hashing.Unit(Seed + HerbSalt, cx, k, cz);
        if (U(1) >= HerbPatchChance) return BlockIds.Air;
        int room = HerbCell - 2 * LargestHerbPatch + 1, px = cx * HerbCell + LargestHerbPatch + (int)(U(2) * room), pz = cz * HerbCell + LargestHerbPatch + (int)(U(3) * room);
        int far = (x - px) * (x - px) + (z - pz) * (z - pz);
        if (far > LargestHerbPatch * LargestHerbPatch) return BlockIds.Air;
        if (!_herbCells.TryGetValue((cx, cz), out var found))
        {
            int ph = SurfaceHeight(px, pz);
            found = _herbCells.GetOrAdd((cx, cz), HerbFor(climate(px, pz) - Climate.HeightCooling(ph + 1), Rain(px, pz, ph) / 255, Forest01(px, pz), ph - Sea, U(4)));
        }
        if (found is not { } kind) return BlockIds.Air;
        double reach = kind.Radius * (0.8 + 0.4 * Hashing.Unit(Seed + HerbSalt, x, 1, z)); // ausgefranster Rand
        return far > reach * reach || roll >= kind.Density || kind.Mountain && h - Sea < FlowerMountain ? BlockIds.Air : kind.Id;
    }

    // ---------------- Waldboden ----------------

    /// <summary>Ab so viel Streu (<see cref="ForestFloor"/>) liegen einzelne Blätter als Waldboden, je weiterer Stufe die nächste Dichte.</summary>
    public const double FloorFrom = 0.2, FloorStep = 0.19;

    /// <summary>So weit verwischt die Grenze zwischen zwei Dichten.</summary>
    private const double FloorFray = 0.26;

    /// <summary>In Feldern dieser Breite gilt ein Baum für die Streu ringsum.</summary>
    private const int LitterPatch = 4;

    private const int FloorSalt = 0x3f91;

    /// <summary>
    /// Welcher Waldboden an die Stelle von Gras kommt, Luft, wo es Gras bleibt: die Dichte nach der Laubstreu, Laub oder Nadeln nach dem Baum, der hier wächst.
    /// </summary>
    public ushort ForestFloorAt(int x, int z, int h)
    {
        double litter = ForestFloor(x, z) + (Hashing.Unit(Seed + FloorSalt, x, 0, z) - 0.5) * FloorFray;
        if (litter < FloorFrom) return BlockIds.Air;
        // Ränder der Felder gegeneinander versetzt, damit zwischen Laub und Nadeln keine geraden Linien laufen
        int px = x + (int)(Hashing.Unit(Seed + FloorSalt, x, 1, z) * 3) - 1, pz = z + (int)(Hashing.Unit(Seed + FloorSalt, x, 2, z) * 3) - 1;
        px = FloorDiv(px, LitterPatch) * LitterPatch + LitterPatch / 2;
        pz = FloorDiv(pz, LitterPatch) * LitterPatch + LitterPatch / 2;
        return Meadow.Floor(Larder.IsConifer(TreeKindAt(px, pz, h)), (int)((litter - FloorFrom) / FloorStep));
    }

    /// <summary>Legt Waldboden an die Stelle von Gras. Kommt spät, damit alles davor den gewöhnlichen Boden sieht.</summary>
    private void PlaceForestFloor(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (MeanTemperature is null || y0 > ground.Highest || y0 + S <= ground.Lowest) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int h = ground.Height(lx, lz), ly = h - y0;
            if (ly < 0 || ly >= S || !Soil.IsGrass(chunk.Get(lx, ly, lz))) continue;
            if (ForestFloorAt(x0 + lx, z0 + lz, h) is var floor && floor != BlockIds.Air) chunk.Set(lx, ly, lz, floor);
        }
    }
}
