using System.Collections.Concurrent;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Die Händlerlager in der Welt (Content/Trade): ein eigenes Raster aus Zellen von <see cref="CampCell"/> Blöcken, in jeder höchstens ein Lager, und das nur im
/// Inneren (<see cref="CampMargin"/> vom Rand): So liegen zwei Lager immer mindestens 600 Blöcke auseinander wie in Vintage Story. Die Bauart folgt aus der
/// Gegend (Wald, flaches Wasser, heißes trockenes Land, Kälte, Ebene, manchmal in Ruinen). Kein Lager überschneidet ein Bauwerk, einen Höhleneingang oder das Ufer
/// eines Sees. Wie alles in der Erzeugung folgt es nur aus Startzahl und Gelände; gespeichert wird nichts davon.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Zellen, Abstand des Lagers vom Zellenrand, Versuche je Zelle, und so weit vom Start bleibt der Boden frei.</summary>
    public const int CampCell = 896, CampMargin = 300, CampTries = 48, CampSpawnClear = 96;

    /// <summary>Anteil der Lager, die sich in den Resten alter Mauern eingerichtet haben.</summary>
    private const double RuinShare = 0.12;

    /// <summary>Anteil der Waldlager, die in einem großen Baum sitzen, und ab wie dichtem Wald (<see cref="Woodland"/>).</summary>
    private const double TreehouseShare = 0.4, TreehouseWood = 0.12;

    private readonly ConcurrentDictionary<(int, int), Lazy<TradeCamp?>> _camps = new();

    /// <summary>Das Lager dieser Zelle oder null.</summary>
    public TradeCamp? TradeCampOfCell(int cx, int cz) => _camps.GetOrAdd((cx, cz), c => new Lazy<TradeCamp?>(() => ComputeCamp(c.Item1, c.Item2))).Value;

    /// <summary>Das Lager, dessen Grundfläche näher als <paramref name="range"/> an (x, z) heranreicht, oder null. Der Rand der Zelle liegt immer weiter weg.</summary>
    public TradeCamp? TradeCampNear(int x, int z, int range)
    {
        var camp = TradeCampOfCell(FloorDiv(x, CampCell), FloorDiv(z, CampCell));
        return camp is not null && System.Math.Abs(x - camp.X) <= TradeCamp.Radius + range && System.Math.Abs(z - camp.Z) <= TradeCamp.Radius + range ? camp : null;
    }

    /// <summary>Alle Lager der Zellen um (x, z), höchstens <paramref name="range"/> Blöcke entfernt.</summary>
    public IEnumerable<TradeCamp> TradeCampsWithin(int x, int z, int range)
    {
        for (int cz = FloorDiv(z - range, CampCell); cz <= FloorDiv(z + range, CampCell); cz++)
        for (int cx = FloorDiv(x - range, CampCell); cx <= FloorDiv(x + range, CampCell); cx++)
            if (TradeCampOfCell(cx, cz) is { } camp && (long)(camp.X - x) * (camp.X - x) + (long)(camp.Z - z) * (camp.Z - z) <= (long)range * range)
                yield return camp;
    }

    /// <summary>Baut die Lager, die diesen Chunk berühren. True, wenn eines hineinragt.</summary>
    private bool ApplyTradeCamps(Chunk chunk)
    {
        var o = chunk.Pos.Origin;
        bool placed = false;
        for (int cz = FloorDiv(o.Z, CampCell); cz <= FloorDiv(o.Z + S - 1, CampCell); cz++)
        for (int cx = FloorDiv(o.X, CampCell); cx <= FloorDiv(o.X + S - 1, CampCell); cx++)
        {
            if (TradeCampOfCell(cx, cz) is not { } camp || !camp.Plan.Overlaps(o.X, o.Z, o.X + S - 1, o.Z + S - 1)) continue;
            if (camp.Plan.MaxY + StructurePlan.ClearAbove < o.Y || camp.Plan.MinY >= o.Y + S) continue;
            camp.Plan.Apply(chunk);
            placed = true;
        }
        return placed;
    }

    /// <summary>So weit (Rasterzellen der Bauwerke) sucht eine Schatzskizze, und so nah liegt kein Schatz.</summary>
    private const int TreasureRings = 16, TreasureNearest = 150;

    /// <summary>
    /// Die nächste alte Truhe guter Beute um (x, z), die nicht in <paramref name="known"/> steht, oder null. Gerechnet wird nur aus dem Raster der Bauwerke:
    /// Ob sie schon geleert wurde, weiß die Karte nicht (wie bei einer alten Karte).
    /// </summary>
    public BlockPos? TreasureNear(int x, int z, IReadOnlySet<BlockPos> known)
    {
        int cx = FloorDiv(x, StructureGrid.CellSize), cz = FloorDiv(z, StructureGrid.CellSize);
        (BlockPos At, long Far)? best = null;
        for (int ring = 0; ring <= TreasureRings; ring++)
        {
            // Was weiter außen liegt, kann nicht näher sein als der Ring selbst
            if (best is { } found && found.Far <= (long)(ring - 1) * StructureGrid.CellSize * (ring - 1) * StructureGrid.CellSize) break;
            for (int j = -ring; j <= ring; j++)
            for (int i = -ring; i <= ring; i++)
            {
                if (System.Math.Max(System.Math.Abs(i), System.Math.Abs(j)) != ring || _structures.PlanOfCell(cx + i, cz + j) is not { } plan) continue;
                foreach (var chest in plan.Build().Chests)
                {
                    long dx = chest.Pos.X - x, dz = chest.Pos.Z - z, far = dx * dx + dz * dz;
                    if (!chest.Rich || far < (long)TreasureNearest * TreasureNearest || known.Contains(chest.Pos) || best is { } b && b.Far <= far) continue;
                    best = (chest.Pos, far);
                }
            }
        }
        return best?.At;
    }

    private TradeCamp? ComputeCamp(int cx, int cz)
    {
        if (_structures.Defs.Count == 0) return null; // eine Welt ohne Bauwerke (Tests) hat auch keine Lager
        long salt = Seed ^ 0x74A0E5;
        int room = CampCell - 2 * CampMargin;
        for (int attempt = 0; attempt < CampTries; attempt++)
        {
            int x = cx * CampCell + CampMargin + (int)(Hashing.Unit(salt, cx, 10 + attempt, cz) * room);
            int z = cz * CampCell + CampMargin + (int)(Hashing.Unit(salt, cx, 110 + attempt, cz) * room);
            if (Start is { } s && (long)(x - s.X) * (x - s.X) + (long)(z - s.Z) * (z - s.Z) < (long)CampSpawnClear * CampSpawnClear) continue;
            if (!InWorld(x, z) || CampSite(x, z, salt) is not var (type, ground)) continue;
            int rotation = (int)(Hashing.Unit(salt, cx, 3, cz) * 4);
            var kind = (TraderKind)(int)(Hashing.Unit(salt, cx, 5, cz) * TraderLists.All.Length);
            int look = (int)(Hashing.Unit(salt, cx, 6, cz) * CampBuilds.Looks);
            var plan = StructurePlan.At(this, CampBuilds.Def(type, kind, look), x, z, ground, rotation, Hashing.Hash(salt, cx, 4, cz).GetHashCode());
            return new TradeCamp(cx, cz, type, kind, plan, look);
        }
        return null;
    }

    /// <summary>Bauart und Planungshöhe, wenn hier ein Lager stehen kann, sonst null.</summary>
    private (CampType Type, int Ground)? CampSite(int x, int z, long salt)
    {
        const int r = TradeCamp.Radius;
        var middle = GroundAt(x, z);
        if (middle.Flooded)
        {
            if (middle.Water - middle.Height > 4) return null;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                var g = GroundAt(x + i * r, z + j * r);
                if (!g.Flooded || g.Water != middle.Water || g.Water - g.Height > 5) return null;
            }
            return CampClear(x, z) ? (CampType.Water, middle.Water) : null;
        }
        var heights = new List<int>(25);
        for (int j = -2; j <= 2; j++)
        for (int i = -2; i <= 2; i++)
        {
            var g = GroundAt(x + i * r / 2, z + j * r / 2);
            if (g.Flooded) return null;
            heights.Add(g.Height);
        }
        heights.Sort();
        if (heights[0] <= Sea || heights[^1] - heights[0] > 3) return null;
        int ground = heights[12];
        if (SinkholeNear(x, z, r + 6) || RiverAt(x, z).Edge < r + 8 || IsSwamp(x, z, ground) || NeedlesAt(x, z) || !CampClear(x, z) || LakesNear(x, z, r + 4).Count > 0) return null;
        if (Hashing.Unit(salt, x, 7, z) < RuinShare) return (CampType.Ruin, ground);
        var zone = ZoneAt(x, z);
        if (zone is ClimateZone.Desert or ClimateZone.Savanna) return (CampType.Desert, ground);
        if (zone is ClimateZone.Tundra or ClimateZone.Firn || MeanTemperature is { } t && t(x, z) < -2) return (CampType.Cold, ground);
        double wood = Woodland(x, z);
        if (wood <= 0.05) return (CampType.Plains, ground);
        // ein Baumhaus nur in dichterem Wald, der weder trocken noch kalt ist (Vintage Story: Regen ab 0,3, Temperatur ab -5, jedes dritte)
        bool grand = wood > TreehouseWood && Rain(x, z, ground) >= 0.3 * 255 && (MeanTemperature is not { } mean || mean(x, z) >= -5);
        return (grand && Hashing.Unit(salt, x, 8, z) < TreehouseShare ? CampType.Treehouse : CampType.Forest, ground);
    }

    /// <summary>Kein Bauwerk und kein Höhleneingang im Weg.</summary>
    private bool CampClear(int x, int z) =>
        _structures.PlansIn(x - TradeCamp.Radius - 4, z - TradeCamp.Radius - 4, x + TradeCamp.Radius + 4, z + TradeCamp.Radius + 4).Count == 0
        && EntrancesNear(x, z, TradeCamp.Radius + 6).Count == 0;
}
