using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Wilder Kaffee, wildes Zuckerrohr und Kakaobäume (Paket Pantry) in den warmen Gegenden: Kaffee in kleinen Gruppen im lichten Wald, Rohr in dichten Beständen auf
/// offenem, feuchtem Land, Kakao einzeln im Regenwald. Gesetzt wird nur auf Erde und nur dorthin, wo Luft oder Kraut ist; alles andere bleibt Block für Block, wie es war
/// (<see cref="PantryWild"/> aus ergibt dieselbe Welt ohne diese Pflanzen). Häufigkeit vorläufig.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Eine wilde Pflanze: ihre Säule und die Höhe des Bodens darunter.</summary>
    public readonly record struct WildPantryPlant(int X, int Ground, int Z, PantryPlant Plant)
    {
        public BlockPos Root => new(X, Ground + 1, Z);
    }

    /// <summary>Mit Kaffee, Rohr und Kakao; nur Tests stellen das ab, um die Welt ohne sie zu vergleichen.</summary>
    public bool PantryWild { get; init; } = true;

    private const int PantryCell = 32, PantrySalt = 8900;

    /// <summary>
    /// Je Art: wie oft eine Chunk-Säule einen Bestand würfelt (ob er dort wächst, sagt das Land), wie viele Pflanzen er hat, wie weit sie auseinander stehen, Jahresmittel,
    /// Regen und Wald von bis (0–1).
    /// </summary>
    private static readonly (PantryPlant Plant, double Chance, int Min, int Max, int Spread, double MinT, double MaxT, double MinRain, double MinForest, double MaxForest)[] PantryStands =
    [
        (PantryPlant.Coffee, 0.12, 3, 6, 5, 20, 32, 0.5, 0.25, 0.85),
        (PantryPlant.Cane, 0.10, 12, 24, 4, 24, 45, 0.5, 0, 0.5),
        (PantryPlant.Cocoa, 0.16, 1, 2, 9, 26, 45, 0.6, 0.4, 1),
    ];

    private readonly RecentCells<(int, int), WildPantryPlant[]> _pantryWild = new();

    /// <summary>Was in dieser Chunk-Säule wurzelt. Hängt nur von Startzahl und Koordinaten ab.</summary>
    public IReadOnlyList<WildPantryPlant> PantryPlantsIn(int cx, int cz) => _pantryWild.TryGet((cx, cz), out var plants) ? plants : _pantryWild.Keep((cx, cz), PantrySpots(cx, cz));

    private WildPantryPlant[] PantrySpots(int cx, int cz)
    {
        var found = new List<WildPantryPlant>();
        for (int k = 0; k < PantryStands.Length; k++)
        {
            var stand = PantryStands[k];
            double U(int roll) => Hashing.Unit(Seed + PantrySalt + k, cx, roll, cz);
            if (U(0) >= stand.Chance) continue;
            // Die Mitte liegt so weit innen, dass der Bestand in seiner Säule bleibt: So stoßen zwei Nachbarn nie aneinander
            int edge = stand.Plant == PantryPlant.Cocoa ? 3 : stand.Spread + 1, span = PantryCell - 2 * edge;
            int mx = cx * PantryCell + edge + (int)(U(1) * span), mz = cz * PantryCell + edge + (int)(U(2) * span);
            if (!PantryClimate(stand.MinT, stand.MaxT, stand.MinRain, stand.MinForest, stand.MaxForest, mx, mz)) continue;
            int count = stand.Min + (int)(U(3) * (stand.Max - stand.Min + 1));
            for (int i = 0; i < count; i++)
            {
                int x = mx, z = mz;
                if (i > 0)
                {
                    // zur Mitte hin dichter
                    double turn = U(4 + 2 * i) * System.Math.Tau, far = U(5 + 2 * i) * stand.Spread;
                    x += (int)System.Math.Round(System.Math.Cos(turn) * far);
                    z += (int)System.Math.Round(System.Math.Sin(turn) * far);
                }
                if (x < cx * PantryCell + 1 || z < cz * PantryCell + 1 || x >= (cx + 1) * PantryCell - 1 || z >= (cz + 1) * PantryCell - 1) continue;
                int apart = stand.Plant switch { PantryPlant.Cocoa => 6, PantryPlant.Coffee => 2, _ => 1 };
                if (found.Any(f => System.Math.Max(System.Math.Abs(f.X - x), System.Math.Abs(f.Z - z)) < System.Math.Max(apart, f.Plant == PantryPlant.Cocoa ? 4 : 1))) continue;
                if (PantrySite(x, z, stand.Plant) is { } plant) found.Add(plant);
            }
        }
        return [.. found];
    }

    private bool PantryClimate(double minT, double maxT, double minRain, double minForest, double maxForest, int x, int z)
    {
        int h = GroundAt(x, z).Height;
        double forest = Forest01(x, z), mean = MeanAt(x, z, h);
        return mean >= minT && mean <= maxT && forest >= minForest && forest <= maxForest && Rain(x, z, h) / 255 >= minRain;
    }

    /// <summary>Trockene Erde ohne Abhang, nicht an Bauwerken, Höhlen und großen Stämmen.</summary>
    private WildPantryPlant? PantrySite(int x, int z, PantryPlant plant)
    {
        var g = GroundAt(x, z);
        int h = g.Height;
        if (h < Sea + 1 || g.Flooded || g.Water > h || NearStart(x, z, StartClear)) return null;
        int drop = DropAt(x, z, h);
        if (drop > 1 || IsBareRock(x, z, h, drop) || IsCaveMouth(x, z)) return null;
        var finished = FinishedGroundAt(x, z);
        if (finished.Height != h) return null;
        var (kind, top, _, _) = SurfaceOf(x, z, finished, drop);
        if (!Soil.CanPlant(top) || IsRedClay(x, z, finished, kind, top)) return null;
        if (_structures.PlansNear(x, z, 4).Count > 0 || TradeCampNear(x, z, 4) is not null || OverhangNear(x, z, 3) || DeadWoodAt(x, z)) return null;
        // Ein Kakaobaum braucht eigenen Platz für die Krone, Sträucher dürfen unter das Dach, nur nicht an den Stamm
        int reach = plant == PantryPlant.Cocoa ? 7 : 3;
        foreach (var (tx, tz, plan) in TreesIn(x - reach, z - reach, x + reach, z + reach))
        {
            double apart = plant == PantryPlant.Cocoa ? System.Math.Max(3, RoomFor(plan) * 0.6) : 2;
            if ((tx - x) * (tx - x) + (tz - z) * (tz - z) <= apart * apart) return null;
        }
        foreach (var tree in FruitTreesIn(FloorDiv(x, OrchardCell), FloorDiv(z, OrchardCell)))
            if (Orchards && System.Math.Abs(tree.X - x) <= 5 && System.Math.Abs(tree.Z - z) <= 5) return null;
        foreach (var form in DetailsIn(x, z, x, z))
            if (form.Covers(x, z)) return null;
        return new WildPantryPlant(x, h, z, plant);
    }

    /// <summary>Setzt, was von den Pflanzen ringsum in diesen Chunk ragt. In welcher Stufe sie gerade sind, weiß der Server (<see cref="PantryPlants.Wild"/>); hier stehen sie reif.</summary>
    private bool ApplyPantryPlants(Chunk chunk)
    {
        if (!PantryWild) return false;
        var o = chunk.Pos.Origin;
        bool placed = false;
        const int reach = 2;
        for (int cz = FloorDiv(o.Z - reach, PantryCell); cz <= FloorDiv(o.Z + S - 1 + reach, PantryCell); cz++)
        for (int cx = FloorDiv(o.X - reach, PantryCell); cx <= FloorDiv(o.X + S - 1 + reach, PantryCell); cx++)
            foreach (var wild in PantryPlantsIn(cx, cz))
            {
                var root = wild.Root;
                if (root.Y + PantryPlants.CocoaTrunks + 2 < o.Y || root.Y >= o.Y + S) continue;
                var ripe = new PlantState(wild.Plant == PantryPlant.Cane ? PantryPlants.CaneRipe : PantryPlants.Ripe, 0);
                for (int up = 0; up < PantryPlants.Tallest(wild.Plant); up++)
                    placed |= Put(root.Offset(0, up, 0), PantryPlants.BlockAt(wild.Plant, ripe, up), root: true);
                if (wild.Plant == PantryPlant.Cocoa)
                    foreach (var leaf in PantryPlants.Crown(root, Seed)) placed |= Put(leaf, PantryIds.CocoaLeaves, root: false);
            }
        return placed;

        // Was wurzelt, verdrängt Kraut an seiner Stelle; Laub braucht freien Platz
        bool Put(BlockPos at, ushort id, bool root)
        {
            int lx = at.X - o.X, ly = at.Y - o.Y, lz = at.Z - o.Z;
            if (id == 0 || (uint)lx >= S || (uint)ly >= S || (uint)lz >= S) return false;
            ushort old = chunk.Get(lx, ly, lz);
            if (old != BlockIds.Air && !(root && !BlockRegistry.IsSolid(old) && !BlockRegistry.IsLiquid(old) && !Trees.IsLeaves(old))) return false;
            chunk.Set(lx, ly, lz, id);
            return true;
        }
    }
}
