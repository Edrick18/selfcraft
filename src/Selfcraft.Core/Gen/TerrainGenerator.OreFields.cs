using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Erzfeld: die Lager eines Erzes um (X, Z), alle höchstens <see cref="Radius"/> Blöcke entfernt. <see cref="Spare"/>: Der Untergrund der
/// ganzen Masche taugt nicht, es ist nur ein kleines Ersatzvorkommen.
/// </summary>
public sealed record OreField(DepositKind Kind, int X, int Z, int Radius, bool Spare, Deposit[] Deposits);

/// <summary>
/// Wo Erz liegt. Zweierlei: Kleine, flache Nester jedes Erzes liegen überall, wo das Gestein passt, mit Brocken im Gras darüber. Dazu teilt je
/// Erz ein eigenes, verstreutes Gitter die Welt in Maschen, und jede Masche hat genau ein Erzfeld an der Stelle mit dem besten Untergrund
/// (Wirtsgestein in der Zieltiefe, Großraum, kein Meer); dort liegen mehr, größere und tiefe Lager. Der Startpunkt spielt dabei keine Rolle.
/// Alles hängt nur an Startzahl und Ort; eine Masche wird einmal geplant und dann gemerkt. Zahlen vorläufig (Entwurf von Claude); Zielwerte in
/// docs/BAUPLAN.md, „Untergrund, Erze und Flüsse“.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Der Plan je Erz ----------------

    /// <summary>Eine Art von Körpern in einem Feld: wie viele, wie tief ihre Mitte liegt, wie viele Blöcke Erz, wie dick (halbe Dicke) und in welchem Gestein.</summary>
    private sealed record BodyPlan(int Least, int Most, int Shallow, int Deep, int Small, int Large, double Thin, double Fat, Func<ushort, bool> Hosts)
    {
        /// <summary>Kohle, Phosphorit und Chromerz: ganze Schichten.</summary>
        public bool Seam { get; init; }

        /// <summary>Kleiner Körper gleich unter der Erde, immer mit Brocken im Gras; mit <see cref="Seam"/> ein kleines Flöz.</summary>
        public bool Nest { get; init; }

        /// <summary>Der Erzblock, wenn er nicht vom Wirtsgestein abhängt.</summary>
        public ushort Ore { get; init; }

        /// <summary>Gestalt, wenn sie nicht vom Wirtsgestein abhängt.</summary>
        public DepositForm? Form { get; init; }

        /// <summary>Nur in diesen Großräumen (leer: überall).</summary>
        public GeoProvince[] Only { get; init; } = [];
    }

    /// <summary>
    /// Das Gitter eines Erzes: Kantenlänge der Maschen, Halbmesser der Felder, wie gern es in jedem Großraum liegt (Reihenfolge von
    /// <see cref="GeoProvince"/>, 0 bis 1) und seine Körper. <see cref="Spare"/> ist das Ersatzvorkommen samt dem Gestein, das es mitbringt.
    /// </summary>
    private sealed record FieldPlan(DepositKind Kind, int Cell, int Radius, double[] Favour, BodyPlan[] Bodies, BodyPlan Spare, ushort SpareRock)
    {
        /// <summary>Rand der Masche, in dem kein Feld liegt (Anteil je Seite). Breiter heißt: Die Felder liegen gleichmäßiger, und die größten Lücken werden kleiner.</summary>
        public double Margin { get; init; } = FieldMargin;

        /// <summary>Wessen Gitter gilt: gewöhnlich das eigene; Pyrit liegt, wo Kohle liegt.</summary>
        public DepositKind Grid { get; init; } = Kind;
    }

    /// <summary>Kantenlänge der Maschen: Kupfer, Zinn, Eisen, Kohle, Zink, Wismut; daraus folgen die Wege zum nächsten Feld.</summary>
    public const int CopperCell = 900, TinCell = 860, IronCell = 760, CoalCell = 1050, ZincCell = 1050, BismuthCell = 1050;

    /// <summary>Weiter als so viele Blöcke liegt kein Lager von der Mitte seines Felds, und weiter reicht kein Körper von seiner eigenen Mitte.</summary>
    public const int FieldRadius = 130, BodyReach = 34;

    /// <summary>
    /// So viele Stellen je Masche treten gegeneinander an, und so breit ist gewöhnlich ihr Rand, in dem kein Feld liegt (Anteil je Seite). Bei Kupfer ist er
    /// breiter: Sonst lagen bei jeder zweihundertsten Startzahl alle Felder ringsum gerade am fernen Ende ihrer Masche, und der Weg wurde zu weit.
    /// </summary>
    private const int FieldTries = 12;
    private const double FieldMargin = 0.13, CopperMargin = 0.22;

    /// <summary>Unter dieser Eignung (0 bis 1) gibt es nur ein Ersatzvorkommen.</summary>
    private const double LeastFit = 0.2;

    internal static bool IsLayered(ushort rock) => rock is BlockIds.Sandstone or BlockIds.Limestone or BlockIds.Slate or Rocks.Chalk or Rocks.Conglomerate or Rocks.Claystone;

    /// <summary>Kalkiges Gestein: Kupfer wird darin zu Malachit.</summary>
    internal static bool IsLimy(ushort rock) => rock is BlockIds.Limestone or Rocks.Chalk or Rocks.Marble;

    internal static bool IsLava(ushort rock) => rock is BlockIds.Basalt or Rocks.Andesite;

    private static bool IsGranitic(ushort rock) => rock is BlockIds.Granite or Rocks.Gneiss;

    /// <summary>In Granit, Gneis und Marmor steckt Erz in Gängen, sonst in Linsen.</summary>
    private static bool HasVeins(ushort rock) => IsGranitic(rock) || rock == Rocks.Marble;

    private static bool Anywhere(ushort rock) => true;

    private static bool InZincRock(ushort rock) => IsLayered(rock) || rock == Rocks.Marble;

    private static bool InBismuthRock(ushort rock) => IsGranitic(rock) || IsLava(rock);

    // Reihenfolge der Vorlieben: Tafel, Schild, Becken, Faltengürtel, Vulkanland
    private static readonly FieldPlan[] FieldPlans =
    [
        new(DepositKind.Copper, CopperCell, FieldRadius, [0.8, 0.8, 0.4, 1, 1],
            [new(7, 10, 15, 70, 120, 300, 0.9, 1.5, Anywhere), new(2, 3, 4, 9, 25, 45, 1.2, 1.6, Anywhere) { Nest = true }],
            new(3, 4, 15, 45, 120, 180, 0.9, 1.2, Anywhere), 0) { Margin = CopperMargin },
        new(DepositKind.Tin, TinCell, 110, [0.25, 1, 0.1, 0.8, 0.4],
            [new(6, 8, 18, 60, 40, 90, 0.7, 1, IsGranitic), new(3, 4, 4, 9, 25, 45, 1.2, 1.6, IsGranitic) { Nest = true }],
            new(3, 4, 18, 40, 40, 60, 0.7, 0.9, IsGranitic), BlockIds.Granite),
        new(DepositKind.Iron, IronCell, FieldRadius, [0.9, 0.8, 0.8, 0.9, 1],
            [new(3, 5, 8, 28, 200, 500, 1.2, 1.9, IsLayered), new(2, 4, 38, 82, 600, 1200, 1.8, 2.5, r => !IsLayered(r)) { Form = DepositForm.Lens }, new(2, 3, 5, 10, 35, 70, 1.3, 1.7, Anywhere) { Nest = true }],
            new(2, 3, 14, 30, 200, 300, 1.2, 1.6, Anywhere), 0),
        new(DepositKind.Coal, CoalCell, FieldRadius, [0.55, 0.1, 1, 0.6, 0.1],
            [
                new(2, 4, 7, 24, 400, 900, 1, 1.5, IsLayered) { Seam = true, Ore = Minerals.LigniteOre, Only = [GeoProvince.Platform, GeoProvince.Basin] },
                new(2, 3, 24, 48, 700, 1500, 1, 1.5, IsLayered) { Seam = true, Ore = BlockIds.CoalOre },
                new(2, 3, 52, 82, 400, 800, 0.7, 1, IsLayered) { Seam = true, Ore = Minerals.AnthraciteOre, Only = [GeoProvince.Basin, GeoProvince.Fold] },
            ],
            new(2, 2, 22, 36, 700, 800, 1, 1.3, IsLayered) { Seam = true, Ore = BlockIds.CoalOre }, BlockIds.Slate),
        new(DepositKind.Zinc, ZincCell, FieldRadius, [1, 0.2, 0.6, 0.9, 0.1],
            [new(7, 9, 18, 62, 60, 120, 0.8, 1.2, InZincRock), new(2, 3, 4, 9, 20, 45, 1.2, 1.6, InZincRock) { Nest = true }],
            new(3, 4, 18, 40, 60, 80, 0.8, 1, InZincRock), Rocks.Marble),
        new(DepositKind.Bismuth, BismuthCell, FieldRadius, [0.25, 0.9, 0.1, 0.6, 1],
            [new(7, 9, 20, 68, 40, 80, 0.7, 1, InBismuthRock) { Form = DepositForm.Vein }, new(2, 3, 4, 9, 20, 40, 1.2, 1.6, InBismuthRock) { Nest = true }],
            new(3, 4, 20, 42, 40, 60, 0.7, 0.9, InBismuthRock) { Form = DepositForm.Vein }, BlockIds.Granite),
        ChromitePlan, // TerrainGenerator.Chromite.cs
        LeadPlan, PyritePlan, // TerrainGenerator.LeadSulfur.cs
    ];

    // ---------------- Überall: die kleinen Nester ----------------

    /// <summary>
    /// Kleine, flache Vorkommen eines Erzes: Kantenlänge der Maschen, was in jeder liegt, und das Gestein, das ein Nest mitbringt, wo weit und
    /// breit kein passendes ansteht (0: es passt überall). Mitgebrachtes gibt es nur in jeder zweiten Masche, wie die Felder eines Schachbretts.
    /// </summary>
    private sealed record NestPlan(DepositKind Kind, int Cell, BodyPlan Body, ushort SpareRock)
    {
        /// <summary>Wessen Maschen gelten, siehe <see cref="FieldPlan.Grid"/>.</summary>
        public DepositKind Grid { get; init; } = Kind;
    }

    private const int CoalNestCell = 260;

    private static readonly NestPlan[] NestPlans =
    [
        new(DepositKind.Copper, 118, new(1, 1, 4, 9, 25, 45, 1.2, 1.6, Anywhere) { Nest = true }, 0),
        new(DepositKind.Tin, 230, new(1, 1, 4, 9, 20, 45, 1.2, 1.6, IsGranitic) { Nest = true }, BlockIds.Granite),
        new(DepositKind.Iron, 210, new(1, 1, 5, 10, 35, 70, 1.3, 1.7, Anywhere) { Nest = true }, 0),
        new(DepositKind.Coal, CoalNestCell, new(1, 1, 5, 9, 50, 120, 0.9, 1.3, IsLayered) { Nest = true, Seam = true, Ore = Minerals.LigniteOre }, BlockIds.Slate),
        new(DepositKind.Zinc, 280, new(1, 1, 4, 9, 20, 45, 1.2, 1.6, InZincRock) { Nest = true }, Rocks.Marble),
        new(DepositKind.Bismuth, 280, new(1, 1, 4, 9, 20, 40, 1.2, 1.6, InBismuthRock) { Nest = true }, BlockIds.Granite),
        LeadNests, PyriteNests, // TerrainGenerator.LeadSulfur.cs
    ];

    /// <summary>So viele Nester stehen vor den Feldern, die von Blei und Pyrit dahinter (<see cref="DepositsIn"/>).</summary>
    private static readonly int FirstNests = NestPlans.Count(p => !IsLate(p.Kind));

    /// <summary>Ort eines Felds und wie gut er taugt. Er steht fest, bevor jemand die Lager plant: Die braucht nur, wer dem Feld nahe kommt.</summary>
    private readonly record struct FieldSite(int X, int Z, double Fit);

    private readonly ConcurrentDictionary<(int Plan, int X, int Z), FieldSite> _sites = new();
    private readonly ConcurrentDictionary<(int Plan, int X, int Z), OreField> _fields = new();

    /// <summary>Erze, die in Feldern liegen.</summary>
    public static IEnumerable<DepositKind> FieldKinds => FieldPlans.Select(p => p.Kind);

    /// <summary>Kantenlänge der Maschen dieses Erzes.</summary>
    public static int FieldCell(DepositKind kind) => FieldPlans[PlanOf(kind)].Cell;

    /// <summary>Darf dieses Erz in diesem Gestein liegen? Ersatzvorkommen bringen ihr eigenes mit (<see cref="Deposit.Casing"/>).</summary>
    public static bool HostsOre(DepositKind kind, ushort rock) =>
        kind == DepositKind.Phosphorite ? IsLayered(rock) : FieldPlans[PlanOf(kind)].Bodies.Any(b => b.Hosts(rock));

    private static int PlanOf(DepositKind kind) => Array.FindIndex(FieldPlans, p => p.Kind == kind);

    // ---------------- Felder ----------------

    /// <summary>
    /// Das Feld einer Masche. Jede zweite Reihe ist um eine halbe Masche versetzt, und jedes Erz hat sein Gitter woanders, sonst lägen die
    /// Felder in Reih und Glied und alle Erze beieinander.
    /// </summary>
    public OreField FieldAt(DepositKind kind, int cx, int cz) => FieldIn(PlanOf(kind), cx, cz);

    private OreField FieldIn(int plan, int cx, int cz) => _fields.GetOrAdd((plan, cx, cz), key =>
    {
        var site = SiteIn(key.Plan, key.X, key.Z);
        return FieldPlans[key.Plan].Kind == DepositKind.Pyrite ? PlanPyrite(key.X, key.Z, site) : PlanField(FieldPlans[key.Plan], key.X, key.Z, site);
    });

    private FieldSite SiteIn(int plan, int cx, int cz)
    {
        var p = FieldPlans[plan];
        if (p.Grid != p.Kind) return SiteIn(PlanOf(p.Grid), cx, cz);
        return _sites.GetOrAdd((plan, cx, cz), key => FindSite(FieldPlans[key.Plan], key.X, key.Z));
    }

    /// <summary>Linke obere Ecke einer Masche.</summary>
    private (int X, int Z) CellCorner(FieldPlan p, int cx, int cz) =>
        (cx * p.Cell + (cz & 1) * p.Cell / 2 + GridShift(p, 0), cz * p.Cell + GridShift(p, 1));

    private int GridShift(FieldPlan p, int axis) => (int)(Hashing.Unit(Seed + 4001, (int)p.Grid, axis, 0) * p.Cell);

    /// <summary>Alle Felder, deren Mitte höchstens <paramref name="range"/> Blöcke neben diesem Rechteck liegt.</summary>
    private IEnumerable<OreField> FieldsIn(int plan, int x0, int z0, int x1, int z1, int range)
    {
        var p = FieldPlans[plan];
        int sx = GridShift(p, 0), sz = GridShift(p, 1);
        for (int cz = FloorDiv(z0 - range - sz, p.Cell); cz <= FloorDiv(z1 + range - sz, p.Cell); cz++)
        {
            int row = sx + (cz & 1) * p.Cell / 2;
            for (int cx = FloorDiv(x0 - range - row, p.Cell); cx <= FloorDiv(x1 + range - row, p.Cell); cx++)
            {
                var site = SiteIn(plan, cx, cz);
                double dx = Max(0, Max(x0 - site.X, site.X - x1)), dz = Max(0, Max(z0 - site.Z, site.Z - z1));
                if (dx * dx + dz * dz <= (double)range * range) yield return FieldIn(plan, cx, cz);
            }
        }
    }

    /// <summary>Unter mehreren gewürfelten Stellen der Masche gewinnt die mit dem besten Untergrund.</summary>
    private FieldSite FindSite(FieldPlan p, int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4002, cx, (int)p.Kind, cz));
        var (left, top) = CellCorner(p, cx, cz);
        double Within() => (p.Margin + dice.Next() * (1 - 2 * p.Margin)) * p.Cell;
        var best = new FieldSite(0, 0, double.NegativeInfinity);
        for (int i = 0; i < FieldTries; i++)
        {
            int x = left + (int)Within(), z = top + (int)Within();
            double fit = FitOf(p, x, z);
            if (fit > best.Fit) best = new FieldSite(x, z, fit);
        }
        return best;
    }

    private OreField PlanField(FieldPlan p, int cx, int cz, FieldSite site)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4003, cx, (int)p.Kind, cz));
        (int X, int Z) best = (site.X, site.Z);
        var list = new List<Deposit>();
        bool spare = site.Fit < LeastFit;
        int main = 0; // Lager ohne die Nester
        if (!spare)
        {
            // in einem Großraum, den das Erz nur duldet, liegt weniger
            var geo = GeologyAt(best.X, best.Z).Kind;
            double rich = p.Favour[(int)geo] >= 0.5 ? 1 : 0.5;
            foreach (var body in p.Bodies)
                if (body.Only.Length == 0 || body.Only.Contains(geo)) AddBodies(list, p.Kind, body, best, p.Radius, dice.Within(body.Least, body.Most + 1) * rich, dice, 0);
            main = list.Count(d => !d.Nest);
            spare = main < 2;
        }
        if (spare) AddBodies(list, p.Kind, p.Spare, best, p.Radius / 2, dice.Within(p.Spare.Least, p.Spare.Most + 1) - main, dice, p.SpareRock);
        double reach = 0;
        foreach (var d in list) reach = Max(reach, Sqrt((double)(d.X - best.X) * (d.X - best.X) + (double)(d.Z - best.Z) * (d.Z - best.Z)) + d.RadiusH);
        return new OreField(p.Kind, best.X, best.Z, (int)Ceiling(reach), spare, [.. list]);
    }

    /// <summary>Stichproben in einem Feld: die Mitte und vier Stellen auf halbem Weg zum Rand.</summary>
    private static readonly (double X, double Z)[] FieldSpots = [(0, 0), (0.6, 0), (-0.6, 0), (0, 0.6), (0, -0.6)];

    /// <summary>
    /// Wie gut ein Ort für das Erz taugt: welcher Anteil der Stichproben unter Land im passenden Gestein liegt, dazu die Vorliebe für den
    /// Großraum. Gänge mögen Gebirge. Im Meer und wo gar kein passendes Gestein ansteht, liegt der Wert unter null.
    /// </summary>
    private double FitOf(FieldPlan p, int x, int z)
    {
        int land = 0;
        double hosts = 0;
        bool veins = false;
        foreach (var (ox, oz) in FieldSpots)
        {
            int px = x + (int)(ox * p.Radius), pz = z + (int)(oz * p.Radius);
            int height = GroundWithoutLakes(px, pz).Height;
            if (height <= Sea + 1) continue;
            land++;
            var rocks = ColumnAt(px, pz, height);
            foreach (var body in p.Bodies)
                for (int k = 0; k < 3 && !body.Nest; k++)
                {
                    ushort rock = rocks.At(Max(8, height - body.Shallow - (body.Deep - body.Shallow) * (2 * k + 1) / 6), out _);
                    if (!body.Hosts(rock)) continue;
                    hosts += 1.0 / (3 * p.Bodies.Count(b => !b.Nest) * FieldSpots.Length);
                    veins |= HasVeins(rock);
                }
        }
        if (land < 3) return land - 10;
        var (geo, weight, next) = GeologyAt(x, z);
        double favour = p.Favour[(int)geo] * (0.5 + 0.5 * weight) + p.Favour[(int)next] * (0.5 - 0.5 * weight);
        return hosts <= 0 || favour < 0.05 ? favour + hosts - 2 : 0.6 * hosts + 0.4 * favour - 0.08 * (5 - land) + (veins ? 0.08 * MountainRegion(x, z) : 0);
    }

    // ---------------- Lager eines Felds ----------------

    /// <summary>So weit liegen Lager eines Felds auseinander (waagrecht, wenn sie nicht übereinander liegen), und so oft wird je Lager eine Stelle gesucht.</summary>
    private const int BodyGap = 26, BodyTries = 14;

    private void AddBodies(List<Deposit> list, DepositKind kind, BodyPlan body, (int X, int Z) at, int radius, double wanted, Dice dice, ushort casing)
    {
        int count = Rated(wanted, dice);
        for (int i = 0; i < count; i++)
            for (int n = 0; n < BodyTries; n++)
            {
                double turn = dice.Next() * Tau, far = Sqrt(dice.Next()) * radius;
                int x = at.X + (int)(Cos(turn) * far), z = at.Z + (int)(Sin(turn) * far);
                double deep = dice.Next();
                if ((body.Nest ? NestUnder(kind, body, x, z, deep, dice, 0) : PlaceBody(kind, body, x, z, deep, dice, casing, last: n == BodyTries - 1)) is not { } d || TooClose(list, d)) continue;
                list.Add(d);
                break;
            }

        static bool TooClose(List<Deposit> list, in Deposit d)
        {
            foreach (var o in list)
            {
                double dx = o.X - d.X, dz = o.Z - d.Z, gap = Min(BodyGap, o.RadiusH + d.RadiusH + 4);
                if (dx * dx + dz * dz < gap * gap && Abs(o.Y - d.Y) < o.RadiusV + d.RadiusV + 6) return true;
            }
            return false;
        }
    }

    /// <summary>Anzahl nach der Welteinstellung für Erz; der Rest hinter dem Komma entscheidet der Zufall.</summary>
    private int Rated(double count, Dice dice) => (int)Floor(count * Options.OreRate + dice.Next());

    /// <summary>
    /// Ab dieser Tiefe liegt ein Lager auch unter dem tiefsten See noch ganz im Fels. Nur für flachere wird nach Seen gefragt: Einen See zu
    /// suchen kostet mehr als das ganze übrige Lager.
    /// </summary>
    private const int BelowLakes = LakeDeepest + 8;

    /// <summary>
    /// Ein Lager unter dieser Stelle, oder null, wenn dort das Meer oder (bei flachen) ein See steht oder das Gestein nicht passt.
    /// <paramref name="deep"/> (0 bis 1) wählt die Tiefe; passt das Gestein dort nicht, werden andere Tiefen im erlaubten Bereich versucht. Mit
    /// <paramref name="casing"/> bringt das Lager sein Gestein mit.
    /// </summary>
    private Deposit? PlaceBody(DepositKind kind, BodyPlan body, int x, int z, double deep, Dice dice, ushort casing, bool last)
    {
        int top = GroundWithoutLakes(x, z).Height;
        if (top <= Sea) return null;
        var rocks = ColumnAt(x, z, top);
        const int depths = 6;
        for (int k = 0; k < (casing != 0 && last ? 1 : depths); k++)
        {
            double t = (deep + k / (double)depths) % 1;
            int depth = body.Shallow + (int)Round(t * (body.Deep - body.Shallow)), y = Max(10, top - depth);
            ushort rock = rocks.At(y, out var province);
            bool fits = body.Hosts(rock);
            if (!fits && casing == 0) continue;
            var d = MakeBody(kind, body, x, y, z, depth, fits ? rock : casing, province == Province.Fold, fits ? (ushort)0 : casing, rocks, dice);
            if (fits && HostShare(d, body) < 0.6) continue;
            if (depth >= BelowLakes || GroundAt(x, z) is { Flooded: false } g && Abs(g.Height - top) <= 2) return d;
        }
        return null;
    }

    /// <summary>Anteil des Körpers, der im passenden Gestein liegt: fünf Stichproben.</summary>
    private double HostShare(in Deposit d, BodyPlan body)
    {
        int hits = 1; // die Mitte passt
        for (int k = 0; k < 4; k++)
        {
            double a = k switch { 0 => 0.6, 1 => -0.6, _ => 0 }, b = k switch { 2 => 0.6, 3 => -0.6, _ => 0 };
            double u = a * d.Long, v = d.Form == DepositForm.Vein ? b * d.Wide * d.Lean : b * d.Wide;
            int x = d.X + (int)Round(u * d.Ux - v * d.Uz), z = d.Z + (int)Round(u * d.Uz + v * d.Ux);
            int height = GroundWithoutLakes(x, z).Height;
            var rocks = ColumnAt(x, z, height);
            int y = d.Form == DepositForm.Vein ? d.Y + (int)(b * d.Wide) : d.Layered ? (int)Round(d.Layer - rocks.Shift(d.Folded)) : d.Y;
            if (y < height && body.Hosts(rocks.At(y, out _))) hits++;
        }
        return hits / 5.0;
    }

    /// <summary>Güte: 20 % arm, 30 % mittel, 30 % reich, 20 % ergiebig; tief unten mehr reiche, dicht unter dem Gras mehr arme.</summary>
    private static OreGrade GradeAt(double unit, int depth) => Ores.DepositGrade(Clamp(unit + (Min(depth, 80) - 40) * GradePerBlock, 0, 0.999));

    /// <summary>So viel (Anteil aller Lager) verschiebt ein Block Tiefe die Güte nach oben.</summary>
    private const double GradePerBlock = 0.007;

    private Deposit MakeBody(DepositKind kind, BodyPlan body, int x, int y, int z, int depth, ushort host, bool folded, ushort casing, RockColumns rocks, Dice dice)
    {
        var form = body.Seam ? DepositForm.Seam : body.Nest ? DepositForm.Nest : body.Form ?? (HasVeins(host) ? DepositForm.Vein : DepositForm.Lens);
        // Die großen liegen eher unten
        double down = Clamp((depth - body.Shallow) / (double)Max(1, body.Deep - body.Shallow), 0, 1);
        double size = body.Small * Pow(body.Large / (double)body.Small, 0.5 * dice.Next() + 0.5 * down), thick = body.Thin + dice.Next() * (body.Fat - body.Thin);
        double ratio = form == DepositForm.Vein ? 1.7 + dice.Next() * 0.9 : 1.05 + dice.Next() * 0.55, turn = dice.Next() * PI;
        int salt = (int)(dice.Roll() & 0xFFFFFF);
        bool layered = casing == 0 && form is DepositForm.Lens or DepositForm.Seam && IsLayered(host);
        double lean = form == DepositForm.Vein ? (0.3 + dice.Next() * 0.45) * (dice.Next() < 0.5 ? -1 : 1) : layered || form == DepositForm.Nest ? 0 : (dice.Next() - 0.5) * 0.3;
        if (form == DepositForm.Vein && size > 400) (thick, ratio) = (thick * 0.85, ratio * 0.8); // große Gänge werden eher höher als endlos lang
        double wide = Sqrt(size / (Deposit.FillOf(form) * thick * ratio)), along = wide * ratio;
        double slope = 0, shift = 0, rise = 0;
        if (layered)
        {
            // Die Schichten fallen ein: Der Körper liegt so schräg wie sie, seine Dicke zählt quer dazu
            shift = rocks.Shift(folded);
            for (int k = 0; k < 12; k++)
            {
                double a = k * Tau / 12, far = k % 2 == 0 ? 1 : 0.55, u = Cos(a) * along * far, v = Sin(a) * wide * far;
                double off = Abs(LayerShift(x + (int)Round(u * Cos(turn) - v * Sin(turn)), z + (int)Round(u * Sin(turn) + v * Cos(turn)), folded) - shift);
                rise = Max(rise, off);
                slope += off / Sqrt(u * u + v * v) / 12;
            }
            thick *= Sqrt(1 + 2 * slope * slope);
        }
        rise = form == DepositForm.Vein ? wide : rise + Abs(lean) * along + thick * 1.1 + 1;
        ushort ore = body.Ore;
        ushort hint = 0;
        // Die Güte des Lagers; Kohle und Phosphorit haben keine
        var grade = body.Nest ? dice.Next() < 0.6 ? OreGrade.Poor : OreGrade.Medium : GradeAt(dice.Next(), depth);
        if (ore == 0) (ore, hint) = OreFor(kind, host, grade, depth);
        else if (ore == Minerals.LigniteOre) hint = Minerals.LooseLignite;
        else if (ore == Minerals.ChromiteOre) ore = Content.GradedOres.Block(ore, grade);
        return new Deposit(kind, form, body.Nest, x, y, z, (float)along, (float)wide, (float)thick, (float)Cos(turn), (float)Sin(turn), (float)lean,
            layered ? (float)(y + shift) : float.NaN, layered && folded, (int)Ceiling(rise + (casing != 0 ? Deposit.Rim : 0)), ore, hint, casing, grade, salt);
    }

    /// <summary>
    /// Erz und loser Brocken nach dem Wirtsgestein: Kupfer ist in Kalkstein, Kreide und Marmor Malachit, sonst Kupferkies; Eisen ist im
    /// Schichtgestein Limonit, in Andesit, Basalt und (an Berührungsstellen des Faltengürtels) Marmor Magnetit, sonst Hämatit. Blei ist dicht unter
    /// dem Boden Weißbleierz, in der Tiefe Bleiglanz.
    /// </summary>
    private static (ushort Ore, ushort Hint) OreFor(DepositKind kind, ushort host, OreGrade grade, int depth)
    {
        switch (kind)
        {
            case DepositKind.Copper when IsLimy(host): return (Ores.Block(0, grade, OreVariant.Malachite), Minerals.LooseMalachite);
            case DepositKind.Copper: return (Ores.Block(0, grade), BlockIds.LooseCopper);
            case DepositKind.Tin: return (Ores.Block(1, grade), BlockIds.LooseTin);
            case DepositKind.Iron when IsLayered(host): return (Ores.Block(2, grade, OreVariant.Limonite), Minerals.LooseLimonite);
            case DepositKind.Iron when IsLava(host) || host == Rocks.Marble: return (Ores.Block(2, grade, OreVariant.Magnetite), Minerals.LooseMagnetite);
            case DepositKind.Iron: return (Ores.Block(2, grade), BlockIds.LooseIron);
            case DepositKind.Zinc: return (Content.GradedOres.Block(Minerals.ZincOre, grade), Minerals.LooseZinc);
            case DepositKind.Bismuth: return (Content.GradedOres.Block(Minerals.BismuthOre, grade), Minerals.LooseBismuth);
            case DepositKind.Lead when depth <= LeadWeathered: return (Ores.Block(Ores.Lead, grade, OreVariant.Cerussite), Minerals.LooseCerussite);
            case DepositKind.Lead: return (Ores.Block(Ores.Lead, grade), 0);
            case DepositKind.Pyrite: return (Ores.Block(Ores.Pyrite, grade), Minerals.LoosePyrite);
            default: return (BlockIds.PhosphoriteOre, 0);
        }
    }

    /// <summary>Das Gestein einer Säule für die Planung, ohne Gänge und Linsen: Die sind schmaler als ein Lager.</summary>
    private RockColumns ColumnAt(int x, int z, int height)
    {
        var rocks = new RockColumns(this, x, z, x, z, bodies: false);
        rocks.Enter(x, z, height);
        return rocks;
    }

    /// <summary>Um wie viel die Schichten an dieser Säule verschoben sind.</summary>
    private double LayerShift(int x, int z, bool folded) => ColumnAt(x, z, Sea).Shift(folded);

    // ---------------- Nester und Phosphorit ----------------

    /// <summary>Kantenlänge der Maschen für die dünnen Lagen Phosphorit.</summary>
    public const int PhosphoriteCell = 172;

    private static readonly BodyPlan PhosphoriteBed = new(1, 1, 10, 45, 300, 700, 0.55, 0.9, IsLayered)
        { Seam = true, Ore = BlockIds.PhosphoriteOre, Only = [GeoProvince.Platform, GeoProvince.Basin] };

    /// <summary>Kleine Lage in einer Schichtlinse, wo es sonst weit und breit keinen Phosphorit gibt: in jeder vierten Masche.</summary>
    private static readonly BodyPlan PhosphoriteSpare = new(1, 1, 8, 25, 120, 220, 0.55, 0.8, IsLayered) { Seam = true, Ore = BlockIds.PhosphoriteOre };

    private readonly RecentCells<(int Plan, int X, int Z), Deposit[]> _nests = new();
    private readonly RecentCells<(int X, int Z), Deposit[]> _beds = new();

    private Deposit[] NestsAt(int plan, int cx, int cz) => _nests.TryGet((plan, cx, cz), out var cell) ? cell : _nests.Keep((plan, cx, cz),
        NestPlans[plan].Kind == DepositKind.Pyrite ? PlanPyriteNests(NestPlans[plan], cx, cz) : PlanNests(NestPlans[plan], cx, cz));

    private Deposit[] BedsAt(int cx, int cz) => _beds.TryGet((cx, cz), out var cell) ? cell : _beds.Keep((cx, cz), PlanBeds(cx, cz));

    private const int NestTries = 10;

    /// <summary>Linke obere Ecke einer Masche der Nester: jede zweite Reihe versetzt, und die Erze gegeneinander verschoben.</summary>
    private static (int X, int Z) NestCorner(NestPlan p, int cx, int cz) => (cx * p.Cell + (cz & 1) * p.Cell / 2 + (int)p.Grid * 37, cz * p.Cell + (int)p.Grid * 53);

    /// <summary>
    /// Ein Nest je Masche (mal Erzmenge der Welt), an der ersten gewürfelten Stelle mit passendem Gestein und trockenem, ebenem Boden, auf dem
    /// Brocken liegen bleiben. Passt das Gestein nirgends, bringt das Nest in jeder zweiten Masche seines mit.
    /// </summary>
    private Deposit[] PlanNests(NestPlan p, int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4011, cx, (int)p.Kind, cz));
        var (left, top) = NestCorner(p, cx, cz);
        var list = new List<Deposit>();
        int count = Rated(1, dice);
        for (int i = 0; i < count; i++)
        {
            Deposit? spare = null;
            for (int n = 0; n < NestTries; n++)
            {
                int x = left + dice.Within(0, p.Cell), z = top + dice.Within(0, p.Cell);
                double deep = dice.Next();
                if (NestUnder(p.Kind, p.Body, x, z, deep, dice, spare is null && (cx + cz & 1) == 0 ? p.SpareRock : (ushort)0) is not { } d) continue;
                if (d.Casing != 0)
                {
                    spare = d;
                    continue;
                }
                list.Add(d);
                spare = null;
                break;
            }
            if (spare is { } own) list.Add(own);
        }
        return [.. list];
    }

    /// <summary>
    /// Ein Nest dicht unter dem Boden dieser Stelle, oder null, wo keine Brocken liegen könnten oder das Gestein nicht passt und keines
    /// mitgebracht wird (<paramref name="casing"/>).
    /// </summary>
    private Deposit? NestUnder(DepositKind kind, BodyPlan body, int x, int z, double deep, Dice dice, ushort casing)
    {
        // Das Billige zuerst: Meer und falsches Gestein sagen meistens schon ab, bevor jemand nach Seen fragt
        int dry = GroundWithoutLakes(x, z).Height, below = body.Shallow + 1 + (int)(deep * 4);
        if (dry <= Sea + 1) return null;
        var rocks = ColumnAt(x, z, dry);
        if (casing == 0 && !body.Hosts(rocks.At(dry - below, out _))) return null;
        var g = GroundAt(x, z);
        if (g.Flooded || g.Height <= Sea + 1) return null;
        int drop = DropAt(x, z, g.Height);
        var ground = SurfaceOf(x, z, g, drop);
        if (drop > 2 || ground.Kind != SurfaceKind.Land || !KeepsHints(ground.Top) || IsRedClay(x, z, g, ground.Kind, ground.Top) || IsCaveMouth(x, z)) return null;
        // unter der Erde, höchstens so tief, dass die Brocken noch herausschauen
        int depth = Min(body.Deep, Max(ground.Deep + 2, below));
        if (depth < ground.Deep + 1) return null; // zu viel Sand darüber
        int y = g.Height - depth;
        // ein Gang oder eine Halle hätte das Erz ausgehöhlt, und auf einem Bauwerk läge kein Brocken
        if (HollowNear(x, y, z, depth) || _structures.PlansIn(x - 2, z - 2, x + 2, z + 2).Count > 0) return null;
        if (g.Height != dry) rocks = ColumnAt(x, z, g.Height);
        ushort rock = rocks.At(y, out var province);
        bool fits = body.Hosts(rock);
        return fits || casing != 0 ? MakeBody(kind, body, x, y, z, depth, fits ? rock : casing, province == Province.Fold, fits ? (ushort)0 : casing, rocks, dice) : null;
    }

    /// <summary>Liegt diese Stelle <paramref name="depth"/> Blöcke unter dem Boden in einem Gang oder einer Halle? Ungefähr, ohne die Höhlen eines Chunks zu rechnen.</summary>
    private bool HollowNear(int x, int y, int z, int depth)
    {
        if (depth >= TunnelRoof && Abs(FirstTunnelField(x, y, z)) is var a && a < TunnelWide && Abs(SecondTunnelField(x, y, z)) is var b && b < TunnelWide
            && Max(a, b) < WidthOf(TunnelRegion(x, y, z))) return true;
        foreach (var h in HallsIn(x, y, z, x, y, z))
        {
            var (wx, wz) = HallWarp(h, x + 0.5, z + 0.5);
            if (h.Shape(wx, y + 0.5, wz) < 0) return true;
        }
        return false;
    }

    private Deposit[] PlanBeds(int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 4012, cx, 0, cz));
        var list = new List<Deposit>();
        int count = Rated(1, dice);
        for (int i = 0; i < count; i++)
            for (int n = 0; n < 4; n++)
            {
                int x = cx * PhosphoriteCell + dice.Within(0, PhosphoriteCell), z = cz * PhosphoriteCell + dice.Within(0, PhosphoriteCell);
                double deep = dice.Next();
                bool good = PhosphoriteBed.Only.Contains(GeologyAt(x, z).Kind);
                if (!good && ((cx & 1) != 0 || (cz & 1) != 0)) continue;
                if (PlaceBody(DepositKind.Phosphorite, good ? PhosphoriteBed : PhosphoriteSpare, x, z, deep, dice, good ? (ushort)0 : BlockIds.Limestone, true) is not { } d) continue;
                list.Add(d);
                break;
            }
        return [.. list];
    }

    // ---------------- Würfel ----------------

    /// <summary>Folge von Zufallszahlen für eine Masche; dieselbe Masche würfelt immer dasselbe.</summary>
    private sealed class Dice(ulong state)
    {
        private ulong _state = state;

        public ulong Roll() => _state = Hashing.Mix(_state);

        /// <summary>Zwischen 0 (einschließlich) und 1 (ausschließlich).</summary>
        public double Next() => (Roll() >> 11) * (1.0 / (1UL << 53));

        /// <summary>Ganze Zahl ab <paramref name="from"/>, unter <paramref name="to"/>.</summary>
        public int Within(int from, int to) => from + (int)(Next() * (to - from));
    }
}
