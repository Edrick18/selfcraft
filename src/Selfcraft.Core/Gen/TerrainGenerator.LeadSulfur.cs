using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Schwefel an einer Höhlenwand: eine gelbe Kruste, höchstens <paramref name="Radius"/> Blöcke um eine Stelle in einem Gang. Mit
/// <paramref name="Pocket"/> bringt sie den Basalt oder Andesit mit, aus dem sie austritt.
/// </summary>
public readonly record struct SulfurPatch(int X, int Y, int Z, int Radius, int Salt, bool Pocket);

/// <summary>
/// Blei und Schwefel für Kugeln und Pulver. Bleiglanz liegt tief in Kalkstein und Schiefer; wo ein Lager bis dicht unter das Gras reicht, ist es zu
/// Weißbleierz verwittert, und davon liegen Brocken im Gras. Pyrit begleitet die Kohle: bei jedem Flöz eine Linse im Schiefer darüber oder darunter, neben
/// jedem kleinen Kohlennest eines. Schwefel blüht als Kruste aus Höhlenwänden in Basalt und Andesit. Alles kommt nach dem Chromerz in den Chunk und nur an
/// Stelle von Gestein: Was vorher da war, bleibt Block für Block, wo es war. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Liegen in dieser Welt Blei, Pyrit und Schwefel (Tests vergleichen damit)?</summary>
    public bool LeadAndSulfur { get; init; } = true;

    /// <summary>Gilt das Gitter dieses Erzes in dieser Welt?</summary>
    private bool Uses(DepositKind kind) => kind == DepositKind.Chromite ? ChromiteBeds : !IsLate(kind) || LeadAndSulfur;

    /// <summary>Erze, die erst in den fertigen Chunk kommen, samt ihren Brocken. Sie stehen hinten in <see cref="DepositsIn"/>.</summary>
    internal static bool IsLate(DepositKind kind) => kind is DepositKind.Lead or DepositKind.Pyrite;

    // ---------------- Blei ----------------

    /// <summary>Kantenlänge der Maschen: so oft wie Zinn.</summary>
    public const int LeadCell = TinCell;

    /// <summary>Bis zu dieser Tiefe ist Bleiglanz zu Weißbleierz verwittert.</summary>
    public const int LeadWeathered = 16;

    private static bool InLeadRock(ushort rock) => rock is BlockIds.Limestone or BlockIds.Slate;

    /// <summary>Verwittert findet sich Blei auch in der Kreide und im Sandstein daneben.</summary>
    private static bool InWeatheredLeadRock(ushort rock) => rock is BlockIds.Limestone or BlockIds.Slate or BlockIds.Sandstone or Rocks.Chalk;

    // Vorlieben: Tafel, Schild, Becken, Faltengürtel, Vulkanland
    private static FieldPlan LeadPlan => new(DepositKind.Lead, LeadCell, 110, [1, 0.1, 0.7, 0.9, 0.1],
        [
            new(6, 8, 22, 64, 60, 130, 0.8, 1.2, InLeadRock), new(1, 2, 8, 14, 50, 90, 1, 1.4, InWeatheredLeadRock),
            new(2, 3, 4, 9, 25, 45, 1.2, 1.6, InWeatheredLeadRock) { Nest = true },
        ],
        new(3, 4, 20, 42, 80, 120, 0.9, 1.2, InLeadRock), BlockIds.Limestone);

    private static NestPlan LeadNests => new(DepositKind.Lead, 230, new(1, 1, 4, 9, 20, 45, 1.2, 1.6, InWeatheredLeadRock) { Nest = true }, BlockIds.Limestone);

    // ---------------- Pyrit ----------------

    private static bool InPyriteRock(ushort rock) => rock == BlockIds.Slate;

    /// <summary>Eine Linse bei jedem Flöz.</summary>
    private static BodyPlan PyriteLens => new(1, 1, 8, 90, 35, 80, 0.8, 1.2, InPyriteRock) { Form = DepositForm.Lens };

    // Kein eigenes Gitter: Die Felder liegen, wo die der Kohle liegen (PlanPyrite)
    private static FieldPlan PyritePlan => new(DepositKind.Pyrite, CoalCell, FieldRadius, [0.55, 0.1, 1, 0.6, 0.1], [PyriteLens], PyriteLens, BlockIds.Slate) { Grid = DepositKind.Coal };

    private static NestPlan PyriteNests => new(DepositKind.Pyrite, CoalNestCell, new(1, 1, 4, 8, 18, 35, 1.2, 1.5, InPyriteRock) { Nest = true }, BlockIds.Slate) { Grid = DepositKind.Coal };

    /// <summary>So weit liegt ein Nest Pyrit höchstens neben dem Rand seines Kohlennests, und so weit reicht es damit über dessen Masche hinaus.</summary>
    private const int PyriteBeside = 10, PyriteNestReach = NestReach + PyriteBeside + NestReach;

    /// <summary>Zu jedem Flöz eines Kohlenfelds eine Linse Pyrit wenige Blöcke darüber oder darunter, im Schiefer; steht dort keiner, bringt sie ihn mit.</summary>
    private OreField PlanPyrite(int cx, int cz, FieldSite site)
    {
        var coal = FieldIn(PlanOf(DepositKind.Coal), cx, cz);
        var dice = new Dice(Hashing.Hash(Seed + 4003, cx, (int)DepositKind.Pyrite, cz));
        var list = new List<Deposit>();
        foreach (var seam in coal.Deposits)
        {
            Deposit? spare = null;
            for (int n = 0; n < BodyTries; n++)
            {
                double u = (dice.Next() * 2 - 1) * 0.9 * seam.Long, v = (dice.Next() * 2 - 1) * 0.9 * seam.Wide, off = seam.Thick + 3 + dice.Next() * 4;
                bool above = dice.Next() < 0.5;
                int x = seam.X + (int)Round(u * seam.Ux - v * seam.Uz), z = seam.Z + (int)Round(u * seam.Uz + v * seam.Ux);
                if (Pow(x - site.X, 2) + Pow(z - site.Z, 2) > FieldRadius * FieldRadius) continue;
                int top = GroundWithoutLakes(x, z).Height;
                var rocks = ColumnAt(x, z, top);
                double middle = seam.Layered ? Clamp(seam.Layer - rocks.Shift(seam.Folded), seam.Y - seam.Rise, seam.Y + seam.Rise) : seam.Y + seam.Lean * u;
                int y = (int)Round(middle + (above ? off : -off)), depth = top - y;
                if (top <= Sea || y < 10 || depth < PyriteLens.Shallow) continue;
                bool fits = InPyriteRock(rocks.At(y, out var province));
                if (!fits && spare is not null) continue;
                var d = MakeBody(DepositKind.Pyrite, PyriteLens, x, y, z, depth, BlockIds.Slate, province == Province.Fold, fits ? (ushort)0 : BlockIds.Slate, rocks, dice);
                if (fits && HostShare(d, PyriteLens) < 0.6 || depth < BelowLakes && GroundAt(x, z) is var g && (g.Flooded || Abs(g.Height - top) > 2)) continue;
                spare = d;
                if (fits) break;
            }
            if (spare is { } lens) list.Add(lens);
        }
        double reach = 0;
        foreach (var d in list) reach = Max(reach, Sqrt(Pow(d.X - site.X, 2) + Pow(d.Z - site.Z, 2)) + d.RadiusH);
        return new OreField(DepositKind.Pyrite, site.X, site.Z, (int)Ceiling(reach), coal.Spare, [.. list]);
    }

    /// <summary>Neben jedem Kohlennest der Masche ein kleines Nest Pyrit.</summary>
    private Deposit[] PlanPyriteNests(NestPlan p, int cx, int cz)
    {
        var coal = NestsAt(Array.FindIndex(NestPlans, n => n.Kind == DepositKind.Coal), cx, cz);
        if (coal.Length == 0) return [];
        var dice = new Dice(Hashing.Hash(Seed + 4011, cx, (int)p.Kind, cz));
        var list = new List<Deposit>();
        foreach (var c in coal)
            for (int n = 0; n < NestTries; n++)
            {
                double turn = dice.Next() * Tau, far = c.RadiusH + 4 + dice.Next() * (PyriteBeside - 4), deep = dice.Next();
                if (NestUnder(p.Kind, p.Body, c.X + (int)Round(Cos(turn) * far), c.Z + (int)Round(Sin(turn) * far), deep, dice, p.SpareRock) is not { } d) continue;
                list.Add(d);
                break;
            }
        return [.. list];
    }

    // ---------------- In den fertigen Chunk ----------------

    private static bool HostsLate(in Deposit d, ushort rock) =>
        d.Kind == DepositKind.Pyrite ? InPyriteRock(rock) : d.Variant == OreVariant.Cerussite ? InWeatheredLeadRock(rock) : InLeadRock(rock);

    /// <summary>Was aus diesem Block wird, wenn ein solches Lager hinzukommt: Ersetzt wird nur Gestein, und Erz ohne eigene Hülle steht nur in seinem Wirtsgestein.</summary>
    private static ushort LateAt(in Deposit d, OreSlice.Part part, ushort here)
    {
        if (part == OreSlice.Part.None || !BlockRegistry.IsRock(here)) return here;
        if (part == OreSlice.Part.Casing) return d.Casing;
        return d.Casing != 0 || HostsLate(d, here) ? d.Ore : here;
    }

    private void PlaceLate(Chunk chunk, int x0, int y0, int z0, IReadOnlyList<Deposit> deposits)
    {
        foreach (var d in deposits)
        {
            if (!IsLate(d.Kind) || d.Y + d.RadiusV < y0 || d.Y - d.RadiusV >= y0 + S) continue;
            for (int z = Max(z0, d.Z - d.HalfZ); z <= Min(z0 + S - 1, d.Z + d.HalfZ); z++)
            for (int x = Max(x0, d.X - d.HalfX); x <= Min(x0 + S - 1, d.X + d.HalfX); x++)
            {
                var slice = SliceOf(d, x, z);
                for (int y = Max(y0, slice.From); y <= Min(y0 + S - 1, slice.To); y++)
                {
                    ushort here = chunk.Get(x - x0, y - y0, z - z0), now = LateAt(d, slice.At(y), here);
                    if (now != here) chunk.Set(x - x0, y - y0, z - z0, now);
                }
            }
        }
    }

    /// <summary>
    /// Brocken im Gras über Weißbleierz und Pyrit: dieselben Regeln wie bei allen anderen (<see cref="OreHint"/>, <see cref="SettleHints"/>), aber erst, wenn der
    /// Chunk fertig ist, und nur dort, wo noch nichts liegt.
    /// </summary>
    private void LateHints(Chunk chunk, in GroundPatch ground, IReadOnlyList<Deposit> deposits, ref RockColumns? rocks)
    {
        var o = chunk.Pos.Origin;
        if (ground.Highest + 1 < o.Y || ground.Lowest + 1 >= o.Y + S) return;
        CavesBelow? below = null;
        foreach (var d in deposits)
        {
            if (!IsLate(d.Kind) || d.Hint == BlockIds.Air || d.Y + d.RadiusV < ground.Lowest - HintDepth) continue;
            for (int z = Max(o.Z, d.Z - d.HalfZ); z <= Min(o.Z + S - 1, d.Z + d.HalfZ); z++)
            for (int x = Max(o.X, d.X - d.HalfX); x <= Min(o.X + S - 1, d.X + d.HalfX); x++)
            {
                int h = ground.Height(x - o.X, z - o.Z), ly = h + 1 - o.Y;
                if ((uint)ly >= S || !HintsAt(d, x, z, h) || !MayLie(chunk, ground, x, ly, z, chunk.Get(x - o.X, ly, z - o.Z), late: true)
                    || !OreUnder(chunk, ground, deposits, d.Hint, x, z, ref rocks, ref below)) continue;
                chunk.Set(x - o.X, ly, z - o.Z, d.Hint);
            }
            if (d.Nest && FloorDiv(d.X, S) == chunk.Pos.X && FloorDiv(d.Z, S) == chunk.Pos.Z && Hashing.Unit(Seed + d.Salt, d.X, 29, d.Z) < Options.Loose(d.Hint))
                MarkNest(chunk, ground, deposits, d, ref rocks, ref below);
        }
    }

    // ---------------- Schwefel ----------------

    /// <summary>Kantenlänge der Maschen, von denen jede höchstens einen Fleck hat, und wie weit ein Fleck von seiner Mitte reicht.</summary>
    public const int SulfurCell = 76, SulfurReach = 10;

    private const int SulfurTries = 4;

    private readonly RecentCells<(int X, int Z), SulfurPatch?> _sulfur = new();

    /// <summary>Gestein, aus dem Schwefel austritt.</summary>
    public static bool BearsSulfur(ushort rock) => IsLava(rock);

    private SulfurPatch? SulfurAt(int cx, int cz) => _sulfur.TryGet((cx, cz), out var patch) ? patch : _sulfur.Keep((cx, cz), PlanSulfur(cx, cz));

    /// <summary>
    /// Eine Stelle in einem Gang der Masche, deren Fels aus einem Vulkan stammt. Außerhalb des Vulkanlands ist das selten; dort hat jede zweite Masche, wie die
    /// Felder eines Schachbretts, einen Fleck in einem kleinen Schlot aus Basalt oder Andesit.
    /// </summary>
    private SulfurPatch? PlanSulfur(int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4022, cx, 0, cz));
        bool pocket = (cx + cz & 1) == 0;
        SulfurPatch? other = null;
        for (int n = 0; n < SulfurTries; n++)
        {
            double x = (cx + dice.Next()) * SulfurCell, z = (cz + dice.Next()) * SulfurCell, down = 10 + dice.Next() * 40;
            int height = GroundWithoutLakes((int)Floor(x), (int)Floor(z)).Height, radius = dice.Within(6, SulfurReach + 1), salt = dice.Within(0, 1 << 16);
            if (height <= Sea || height - down < 12) continue;
            // das Billige zuerst: Wo kein Vulkangestein ansteht, lohnt die Suche nach einem Gang höchstens einmal
            if ((!pocket || other is not null) && !BearsSulfur(ColumnAt((int)Floor(x), (int)Floor(z), height).At((int)(height - down), out _))) continue;
            if (NearestTunnel(new CaveSpot(x, height - down, z), 26) is not { } p || p.Y < 10) continue;
            int px = (int)Floor(p.X), py = (int)Floor(p.Y), pz = (int)Floor(p.Z);
            if (!Deep(px, py, pz, TunnelRoof + 2)) continue;
            bool own = !BearsSulfur(ColumnAt(px, pz, height).At(py, out _));
            if (own && (!pocket || other is not null) || SaltpeterNear(px, pz, radius + 2).Any(s => Abs(s.Y - py) <= s.Radius + radius + 2)) continue;
            var patch = new SulfurPatch(px, py, pz, radius, salt, own);
            if (!own) return patch;
            other = patch;
        }
        return other;
    }

    /// <summary>Flecken Schwefel, die bis <paramref name="range"/> Blöcke an (x, z) heranreichen können.</summary>
    public IEnumerable<SulfurPatch> SulfurNear(int x, int z, int range)
    {
        if (!LeadAndSulfur) yield break;
        int far = range + SulfurReach + 26; // so weit liegt der Gang höchstens neben der gewürfelten Stelle
        for (int cz = FloorDiv(z - far, SulfurCell); cz <= FloorDiv(z + far, SulfurCell); cz++)
        for (int cx = FloorDiv(x - far, SulfurCell); cx <= FloorDiv(x + far, SulfurCell); cx++)
            if (SulfurAt(cx, cz) is { } p && Abs(p.X - x) <= range + p.Radius && Abs(p.Z - z) <= range + p.Radius) yield return p;
    }

    private const double VentEdge = 0.9;

    private static ushort VentRock(in SulfurPatch p) => (p.Salt & 1) == 0 ? BlockIds.Basalt : Rocks.Andesite;

    /// <summary>Der Schlot ist nicht kugelrund.</summary>
    private double VentFray(in SulfurPatch p, int x, int z) => 0.16 * _form.At(x, z, 7, p.Salt & 255);

    /// <summary>
    /// Das Gestein, das hier am Ende steht, wenn vorher <paramref name="rock"/> da war: in einem Schlot sein Basalt oder Andesit. Wer vor
    /// <see cref="PlaceSulfur"/> nach dem Gestein fragt (Tropfsteine), sähe sonst das falsche.
    /// </summary>
    public ushort RockWithVents(int x, int y, int z, ushort rock)
    {
        if (BearsSulfur(rock)) return rock;
        foreach (var p in SulfurNear(x, z, 0))
        {
            double dx = x - p.X, dy = y - p.Y, dz = z - p.Z, edge = Sqrt(dx * dx + dz * dz + dy * dy) / p.Radius;
            if (p.Pocket && edge < 1 && edge + VentFray(p, x, z) < VentEdge) return VentRock(p);
        }
        return rock;
    }

    /// <summary>Setzt die Krusten eines Chunks und den Schlot ringsum: nur an Stelle von Gestein, die Kruste nur an Luft und nicht auf dem Boden.</summary>
    private void PlaceSulfur(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, CaveFields caves)
    {
        foreach (var p in SulfurNear(x0 + S / 2, z0 + S / 2, S / 2))
        {
            if (p.Y + p.Radius < y0 || p.Y - p.Radius >= y0 + S) continue;
            ushort vent = VentRock(p);
            for (int lz = Max(0, p.Z - p.Radius - z0); lz <= Min(S - 1, p.Z + p.Radius - z0); lz++)
            for (int lx = Max(0, p.X - p.Radius - x0); lx <= Min(S - 1, p.X + p.Radius - x0); lx++)
            {
                int x = x0 + lx, z = z0 + lz;
                double dx = x - p.X, dz = z - p.Z, flat = dx * dx + dz * dz;
                if (flat >= p.Radius * p.Radius) continue;
                double fray = p.Pocket ? VentFray(p, x, z) : 0;
                for (int ly = Max(0, p.Y - p.Radius - y0); ly <= Min(S - 1, p.Y + p.Radius - y0); ly++)
                {
                    int y = y0 + ly, dy = y - p.Y;
                    double edge = Sqrt(flat + dy * dy) / p.Radius;
                    ushort rock = chunk.Get(lx, ly, lz);
                    if (edge >= 1 || !BlockRegistry.IsRock(rock)) continue;
                    if (p.Pocket && !BearsSulfur(rock))
                    {
                        if (edge + fray >= VentEdge) continue;
                        chunk.Set(lx, ly, lz, rock = vent);
                    }
                    if (BearsSulfur(rock) && Hashing.Unit(Seed + p.Salt, x, y, z) < SaltpeterShare * Min(1, 2.2 * (1 - edge)) && AtAir(ground, caves, lx, ly + CaveFields.Margin, lz))
                        chunk.Set(lx, ly, lz, Minerals.SulfurCrust);
                }
            }
        }
    }
}
