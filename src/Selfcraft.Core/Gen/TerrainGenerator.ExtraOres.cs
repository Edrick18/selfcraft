using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Mehr Fundstellen, Richtung Vintage Story (Entscheidung des Nutzers vom 26.12.2026): viele kleine Lager, die nur dazukommen. Nester dicht
/// unter dem Gras mit losen Brocken darüber (Kupfer, Blei) und Linsen und Flöze tiefer unten. Sie würfeln für sich, halten Abstand zu allen
/// anderen Lagern und kommen als Letztes in den fertigen Chunk, nur an Stelle von gewachsenem Gestein: Alles andere bleibt, wo es war.
/// Die Erzsuche (<see cref="OreTraces"/>) zeigt sie wie die alten Lager; die kleinen Linsen merkt sie wie ein Nest erst aus der Nähe.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Liegen in dieser Welt die zusätzlichen Fundstellen (Tests vergleichen damit)?</summary>
    public bool ExtraOres { get; init; } = true;

    /// <summary>Kantenlänge der Maschen, in denen sie gewürfelt werden, und weiter reicht keine waagrecht von ihrer Mitte.</summary>
    public const int ExtraCell = 128, ExtraReach = 24;

    /// <summary>So viele Blöcke Abstand halten sie zu allen anderen Lagern: Jede ist eine eigene Fundstelle.</summary>
    private const int ExtraGap = 3;

    /// <summary>Tiefer als so weit unter dem Boden reicht kein Nest: Darunter braucht niemand nach Nestern zu fragen.</summary>
    private const int NestLowest = 24;

    /// <summary>Linsen bis zu so vielen Blöcken sind so klein, dass die Erzsuche sie erst aus der Nähe merkt (<see cref="Deposit.Faint"/>).</summary>
    private const int FaintMost = 40;

    private sealed record ExtraPlan(DepositKind Kind, double PerKm2, BodyPlan Body);

    // Würfe je km²; wo Gestein, Boden oder Abstand nicht passen, fällt ein Wurf aus. Wie viele Lager übrig bleiben, prüft ein Test.
    // Tiefe der Mitte, Blöcke, halbe Dicke. Die Nester sind wie die bisherigen ihrer Art.
    private static readonly ExtraPlan[] ExtraPlans =
    [
        new(DepositKind.Copper, 20, new(1, 1, 4, 9, 25, 45, 1.2, 1.6, rock => true) { Nest = true }),
        new(DepositKind.Lead, 30, new(1, 1, 4, 9, 20, 45, 1.2, 1.6, rock => InWeatheredLeadRock(rock)) { Nest = true }),
        new(DepositKind.Copper, 125, new(0, 0, 14, 95, 16, 32, 0.5, 0.9, rock => true)),
        new(DepositKind.Lead, 240, new(0, 0, 17, 64, 12, 22, 0.5, 0.8, rock => InLeadRock(rock))),
        new(DepositKind.Zinc, 115, new(0, 0, 14, 95, 16, 32, 0.5, 0.8, rock => InZincRock(rock))),
        new(DepositKind.Bismuth, 45, new(0, 0, 20, 95, 16, 32, 0.5, 0.8, rock => InBismuthRock(rock))),
        new(DepositKind.Coal, 115, new(0, 0, 14, 80, 80, 200, 0.55, 1, rock => IsLayered(rock)) { Seam = true, Ore = BlockIds.CoalOre }),
        new(DepositKind.Tin, 24, new(0, 0, 24, 70, 16, 30, 0.5, 0.8, rock => IsGranitic(rock))),
        new(DepositKind.Phosphorite, 115, new(0, 0, 12, 45, 60, 130, 0.55, 0.8, rock => IsLayered(rock))
            { Seam = true, Ore = BlockIds.PhosphoriteOre, Only = [GeoProvince.Platform, GeoProvince.Basin] }),
        new(DepositKind.Chromite, 48, new(0, 0, ChromiteShallow, ChromiteDeep, 12, 20, 0.55, 0.8, rock => InChromeRock(rock))
            { Seam = true, Ore = Minerals.ChromiteOre }),
    ];

    private readonly RecentCells<(int X, int Z), Deposit[]> _extra = new();

    private Deposit[] ExtraAt(int cx, int cz) => _extra.TryGet((cx, cz), out var cell) ? cell : _extra.Keep((cx, cz), PlanExtra(cx, cz));

    private Deposit[] PlanExtra(int cx, int cz)
    {
        var list = new List<Deposit>();
        for (int plan = 0; plan < ExtraPlans.Length; plan++)
        {
            var p = ExtraPlans[plan];
            if (!Uses(p.Kind)) continue;
            var dice = new Dice(Hashing.Hash(Seed + 4051, cx, plan, cz));
            int count = Rated(p.PerKm2 * ExtraCell * ExtraCell / 1e6, dice);
            for (int i = 0; i < count; i++)
            {
                int x = cx * ExtraCell + dice.Within(0, ExtraCell), z = cz * ExtraCell + dice.Within(0, ExtraCell);
                double deep = dice.Next();
                if (p.Body.Only.Length > 0 && !p.Body.Only.Contains(GeologyAt(x, z).Kind)) continue;
                Deposit d;
                if (p.Body.Nest)
                {
                    // Ein Nest ist eine Fundstelle an der Oberfläche: „nie“ in der Welteinstellung heißt auch keine neue
                    if (NestUnder(p.Kind, p.Body, x, z, deep, dice, 0) is not { } nest || Options.Loose(nest.Hint) <= 0 || UnderSaltFlat(nest)) continue;
                    d = nest;
                }
                else
                {
                    if (PlaceBody(p.Kind, p.Body, x, z, deep, dice, 0, last: false) is not { } body) continue;
                    d = body with
                    {
                        Faint = p.Body.Large <= FaintMost,
                        Hint = BlockIds.Air,
                        Ore = p.Kind == DepositKind.Coal ? DeepCoal(GroundWithoutLakes(x, z).Height - body.Y, GeologyAt(x, z).Kind) : body.Ore,
                    };
                }
                if (!TouchesAny(d, list)) list.Add(d);
            }
        }
        return [.. list];
    }

    /// <summary>
    /// Reicht ein offenes Salzlager über dieses Nest? Dort bliebe kein Brocken liegen. Gefragt wird auch in Welten, die ohne Salz gebaut werden
    /// (Tests), damit das Salz an den Nestern nichts ändert.
    /// </summary>
    private bool UnderSaltFlat(in Deposit d)
    {
        foreach (var bed in SaltBedsNear(d.X, d.Z, SaltReach + Max(d.HalfX, d.HalfZ)))
        {
            if (!bed.Open) continue;
            for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
            for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
                if (SaltEdge(bed, x, z) < 1) return true;
        }
        return false;
    }

    /// <summary>
    /// Berührt dieses Lager irgendein anderes? Gefragt wird nach allen, auch nach Arten, die diese Welt ausschaltet, damit die übrigen neuen
    /// Fundstellen nicht davon abhängen.
    /// </summary>
    private bool TouchesAny(in Deposit d, List<Deposit> own)
    {
        int x0 = d.X - d.HalfX - ExtraGap, x1 = d.X + d.HalfX + ExtraGap, z0 = d.Z - d.HalfZ - ExtraGap, z1 = d.Z + d.HalfZ + ExtraGap, y = d.Y, high = d.RadiusV + ExtraGap;
        bool Touches(IEnumerable<Deposit> others)
        {
            foreach (var o in others)
                if (Abs(o.Y - y) <= o.RadiusV + high && o.Overlaps(x0, z0, x1, z1)) return true;
            return false;
        }
        if (Touches(own)) return true;
        for (int cz = FloorDiv(z0 - DeepReach, DeepCell); cz <= FloorDiv(z1 + DeepReach, DeepCell); cz++)
        for (int cx = FloorDiv(x0 - DeepReach, DeepCell); cx <= FloorDiv(x1 + DeepReach, DeepCell); cx++)
            if (Touches(DeepAt(cx, cz))) return true;
        for (int cz = FloorDiv(z0 - BodyReach, PhosphoriteCell); cz <= FloorDiv(z1 + BodyReach, PhosphoriteCell); cz++)
        for (int cx = FloorDiv(x0 - BodyReach, PhosphoriteCell); cx <= FloorDiv(x1 + BodyReach, PhosphoriteCell); cx++)
            if (Touches(BedsAt(cx, cz))) return true;
        for (int plan = 0; plan < FieldPlans.Length; plan++)
            foreach (var f in FieldsIn(plan, x0, z0, x1, z1, FieldRadius + BodyReach))
                if (Touches(f.Deposits)) return true;
        if (GroundWithoutLakes(d.X, d.Z).Height - y - d.RadiusV > NestLowest) return false;
        for (int plan = 0; plan < NestPlans.Length; plan++)
        {
            var p = NestPlans[plan];
            int reach = p.Grid == p.Kind ? NestReach : PyriteNestReach;
            for (int cz = FloorDiv(z0 - reach - NestCorner(p, 0, 0).Z, p.Cell); cz <= FloorDiv(z1 + reach - NestCorner(p, 0, 0).Z, p.Cell); cz++)
            {
                int row = NestCorner(p, 0, cz).X;
                for (int cx = FloorDiv(x0 - reach - row, p.Cell); cx <= FloorDiv(x1 + reach - row, p.Cell); cx++)
                    if (Touches(NestsAt(plan, cx, cz))) return true;
            }
        }
        return false;
    }

    /// <summary>Die zusätzlichen Fundstellen, die das Rechteck berühren, immer in derselben Reihenfolge.</summary>
    public IReadOnlyList<Deposit> ExtraOresIn(int x0, int z0, int x1, int z1)
    {
        var result = new List<Deposit>();
        if (!ExtraOres) return result;
        for (int cz = FloorDiv(z0 - ExtraReach, ExtraCell); cz <= FloorDiv(z1 + ExtraReach, ExtraCell); cz++)
        for (int cx = FloorDiv(x0 - ExtraReach, ExtraCell); cx <= FloorDiv(x1 + ExtraReach, ExtraCell); cx++)
            foreach (var d in ExtraAt(cx, cz))
                if (d.Overlaps(x0, z0, x1, z1)) result.Add(d);
        return result;
    }

    /// <summary>Darf eine zusätzliche Fundstelle diesen Block ersetzen? Nur gewachsenes Gestein ihrer Art.</summary>
    public static bool HostsExtra(in Deposit d, ushort rock) => BlockRegistry.IsRock(rock) && d.Kind switch
    {
        DepositKind.Copper => IsLimy(rock) == (d.Variant == OreVariant.Malachite),
        DepositKind.Tin => IsGranitic(rock),
        DepositKind.Zinc => InZincRock(rock),
        DepositKind.Bismuth => InBismuthRock(rock),
        DepositKind.Lead => InWeatheredLeadRock(rock),
        DepositKind.Chromite => InChromeRock(rock),
        _ => IsLayered(rock),
    };

    private void PlaceExtras(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, ref RockColumns? rocks)
    {
        if (!ExtraOres || y0 >= ground.Highest) return;
        IReadOnlyList<StructurePlan>? plans = null;
        foreach (var d in ExtraOresIn(x0, z0, x0 + S - 1, z0 + S - 1))
        {
            if (d.Y + d.RadiusV < y0 || d.Y - d.RadiusV >= y0 + S) continue;
            plans ??= _structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1);
            for (int z = Max(z0, d.Z - d.HalfZ); z <= Min(z0 + S - 1, d.Z + d.HalfZ); z++)
            for (int x = Max(x0, d.X - d.HalfX); x <= Min(x0 + S - 1, d.X + d.HalfX); x++)
            {
                double shift = 0;
                if (d.Layered)
                {
                    rocks ??= new RockColumns(this, x0, z0, x0 + S - 1, z0 + S - 1);
                    rocks.Enter(x, z, ground.Height(x - x0, z - z0));
                    shift = rocks.Shift(d.Folded);
                }
                var slice = new OreSlice(_form, Seed, d, x, z, shift);
                int to = Min(Min(y0 + S - 1, slice.To), ground.Height(x - x0, z - z0) - 1);
                if (Max(y0, slice.From) > to || Built(plans, x, z)) continue; // Mauern aus Bruchstein bleiben Mauern
                for (int y = Max(y0, slice.From); y <= to; y++)
                    if (slice.Holds(y) && HostsExtra(d, chunk.Get(x - x0, y - y0, z - z0))) chunk.Set(x - x0, y - y0, z - z0, OreAt(d, x, y, z));
            }
        }
    }

    /// <summary>Dasselbe für einen einzelnen Block (<see cref="RockAt(int, int, int, int)"/>).</summary>
    private ushort WithExtraOre(int x, int y, int z, int surface, ushort rock)
    {
        if (!ExtraOres || y >= surface || !BlockRegistry.IsRock(rock)) return rock;
        foreach (var d in ExtraOresIn(x, z, x, z))
            if (HostsExtra(d, rock) && InDeposit(d, x, y, z)) return OreAt(d, x, y, z);
        return rock;
    }

    /// <summary>
    /// Brocken über den neuen Nestern: nur in Luft und an die Stelle von hohem Gras, so viele wie über den bisherigen ihrer Art
    /// (<see cref="Richness"/>), und wie dort mindestens einer je Nest.
    /// </summary>
    private void ExtraHints(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, ref RockColumns? rocks)
    {
        var o = chunk.Pos.Origin;
        if (!ExtraOres || ground.Highest + 1 < o.Y || ground.Lowest + 1 >= o.Y + S) return;
        CavesBelow? below = null;
        IReadOnlyList<StructurePlan>? plans = null;
        var free = new List<(int Far, int X, int Z)>();
        foreach (var d in ExtraOresIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1))
        {
            if (d.Hint == BlockIds.Air || d.Y + d.RadiusV < ground.Lowest - HintDepth) continue;
            bool mine = FloorDiv(d.X, S) == chunk.Pos.X && FloorDiv(d.Z, S) == chunk.Pos.Z, lies = false;
            free.Clear();
            for (int z = Max(o.Z, d.Z - d.HalfZ); z <= Min(o.Z + S - 1, d.Z + d.HalfZ); z++)
            for (int x = Max(o.X, d.X - d.HalfX); x <= Min(o.X + S - 1, d.X + d.HalfX); x++)
            {
                int lx = x - o.X, lz = z - o.Z, h = ground.Height(lx, lz), ly = h + 1 - o.Y;
                if ((uint)ly >= S) continue;
                ushort here = chunk.Get(lx, ly, lz);
                if (here == d.Hint) lies = true;
                if (here is not (BlockIds.Air or BlockIds.TallGrass) || !MayLie(chunk, ground, x, ly, z, here)) continue;
                plans ??= _structures.PlansIn(o.X, o.Z, o.X + S - 1, o.Z + S - 1);
                if (Built(plans, x, z) || !ExtraUnder(chunk, ground, deposits, d, x, z, ref rocks, ref below)) continue;
                if (HintsAt(d, x, z, h, Richness(d.Hint)))
                {
                    chunk.Set(lx, ly, lz, d.Hint);
                    lies = true;
                }
                else free.Add(((x - d.X) * (x - d.X) + (z - d.Z) * (z - d.Z), x, z));
            }
            // Der Chunk mit der Mitte sorgt allein mit seinen Säulen für den ersten Brocken, sonst hinge er an der Reihenfolge
            if (!mine || lies || free.Count == 0 || Hashing.Unit(Seed + d.Salt, d.X, 29, d.Z) >= Options.Loose(d.Hint)) continue;
            var (_, nx, nz) = free.Min();
            chunk.Set(nx - o.X, ground.Height(nx - o.X, nz - o.Z) + 1 - o.Y, nz - o.Z, d.Hint);
        }
    }

    /// <summary>Steht unter dieser Säule höchstens <see cref="HintDepth"/> Blöcke tief Erz dieses neuen Nests?</summary>
    private bool ExtraUnder(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, in Deposit d, int x, int z, ref RockColumns? rocks, ref CavesBelow? below)
    {
        var o = chunk.Pos.Origin;
        int lx = x - o.X, lz = z - o.Z;
        var g = ground[lx, lz];
        var slice = SliceOf(d, x, z);
        for (int depth = 1; depth <= HintDepth; depth++)
        {
            int y = g.Height - depth;
            if (!slice.Holds(y)) continue;
            if (y >= o.Y)
            {
                if (chunk.Get(lx, y - o.Y, lz) == OreAt(d, x, y, z)) return true;
                continue;
            }
            // Darunter wird gerechnet wie bei den anderen Brocken (OreUnder): kein Boden, keine Höhle, kein anderes Lager
            if (g.Height - y <= SurfaceOf(x, z, g, ground.Drop(lx, lz)).Deep) continue;
            below ??= new CavesBelow(CavesIn(new ChunkPos(chunk.Pos.X, chunk.Pos.Y - 1, chunk.Pos.Z), ground));
            bool hollow = false;
            if (below.Fields is { } caves && y <= CaveTopAt(x, z, g.Water))
                for (int k = y - caves.Bottom; k <= y + 1 - caves.Bottom; k++)
                    hollow |= caves.Kind[CaveFields.At(lx, k, lz)] is Hollow.Air or Hollow.Water or Hollow.Rim;
            if (hollow) continue;
            rocks ??= new RockColumns(this, o.X, o.Z, o.X + S - 1, o.Z + S - 1);
            rocks.Enter(x, z, g.Height);
            if (HostsExtra(d, RockAt(x, y, z, rocks, deposits))) return true;
        }
        return false;
    }
}
