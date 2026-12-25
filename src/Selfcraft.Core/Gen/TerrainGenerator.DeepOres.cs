using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Die Tiefe ist erzreich (Entscheidung des Nutzers vom 25.12.2026): Unter dem ganzen Land liegen viele kleine, dünne Lager von Kupfer, Zinn, Zink, Wismut
/// und Kohle, im Schichtgestein flache Linsen und Flöze, die mit den Schichten einfallen, in Granit, Gneis und Marmor schmale Gänge. Manche Gegenden sind
/// reich daran, andere leer. Sie kommen als Allerletztes in den fertigen Chunk, nur tiefer als <see cref="DeepTop"/> und nur an Stelle ihres Wirtsgesteins:
/// Alles andere bleibt Block für Block, wo es war. Die Erzsuche von oben (<see cref="OreTraces"/>) kennt sie nicht, sonst führte jede Spur zu einem dieser
/// Lager statt zu einem Feld; Handbohrer, Abklopfen und Erzscanner finden sie, denn die fragen die echten Blöcke. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Liegen in dieser Welt die kleinen Lager der Tiefe (Tests vergleichen damit)?</summary>
    public bool DeepOres { get; init; } = true;

    /// <summary>Bis so viele Blöcke unter der Oberfläche liegt keines von ihnen.</summary>
    public const int DeepTop = 20;

    /// <summary>So viele Säulen ringsum zählen dabei mit: Unter einer Felswand gilt die Tiefe ab ihrem Fuß, sonst stünde ein Lager offen in der Wand.</summary>
    public const int DeepWall = TreeMargin;

    /// <summary>Kantenlänge der Maschen, in denen sie gewürfelt werden, und weiter reicht keines waagrecht von seiner Mitte.</summary>
    public const int DeepCell = 128, DeepReach = 24;

    /// <summary>So groß sind reiche und leere Gegenden ungefähr (Wellenlänge in Blöcken).</summary>
    public const int DeepRegion = 560;

    /// <summary>Unter dem ersten Wert der Gegend (rund −0,8 bis 0,8) liegt gar nichts, ab dem zweiten liegt so viel wie möglich.</summary>
    private const double DeepBarren = -0.05, DeepRich = 0.45;

    /// <summary>So viele Blöcke halten sie Abstand von den Lagern der Felder, damit jedes für sich bleibt.</summary>
    private const int DeepGap = 3;

    /// <summary>Ab dieser Tiefe ist die Kohle Steinkohle statt Braunkohle, ab dieser Anthrazit (wo es sie in den Feldern auch gibt).</summary>
    private const int DeepHardCoal = 30, DeepAnthracite = 42;

    /// <summary>Lager eines Erzes in der Tiefe: ihre Gestalt und wie viele je km² in einer reichen Gegend gewürfelt werden; wo das Gestein nicht passt, fallen sie aus.</summary>
    private sealed record DeepPlan(DepositKind Kind, double PerKm2, BodyPlan Body);

    // Tiefe der Mitte, Blöcke, halbe Dicke
    private static readonly DeepPlan[] DeepPlans =
    [
        new(DepositKind.Copper, 235, new(0, 0, 30, 95, 36, 130, 0.5, 0.9, Anywhere)),
        new(DepositKind.Tin, 225, new(0, 0, 35, 70, 20, 60, 0.5, 0.8, IsGranitic)),
        new(DepositKind.Zinc, 240, new(0, 0, 24, 95, 15, 45, 0.5, 0.8, InZincRock)),
        new(DepositKind.Bismuth, 120, new(0, 0, 24, 95, 15, 45, 0.5, 0.8, InBismuthRock)),
        new(DepositKind.Coal, 240, new(0, 0, 24, 50, 150, 400, 0.55, 1, IsLayered) { Seam = true, Ore = BlockIds.CoalOre }),
    ];

    private readonly RecentCells<(int X, int Z), Deposit[]> _deep = new();

    private Deposit[] DeepAt(int cx, int cz) => _deep.TryGet((cx, cz), out var cell) ? cell : _deep.Keep((cx, cz), PlanDeep(cx, cz));

    /// <summary>Wie reich die Tiefe dieser Gegend an diesem Erz ist: 0 (leer) bis 1.</summary>
    public double DeepRichness(DepositKind kind, int x, int z) => Clamp((_form.At(x, z, DeepRegion, 121 + (int)kind) - DeepBarren) / (DeepRich - DeepBarren), 0, 1);

    private Deposit[] PlanDeep(int cx, int cz)
    {
        var list = new List<Deposit>();
        foreach (var p in DeepPlans)
        {
            var dice = new Dice(Hashing.Hash(Seed + 4031, cx, (int)p.Kind, cz));
            int count = Rated(p.PerKm2 * DeepCell * DeepCell / 1e6, dice);
            for (int i = 0; i < count; i++)
            {
                int x = cx * DeepCell + dice.Within(0, DeepCell), z = cz * DeepCell + dice.Within(0, DeepCell);
                double deep = dice.Next();
                if (dice.Next() >= DeepRichness(p.Kind, x, z) || PlaceBody(p.Kind, p.Body, x, z, deep, dice, 0, last: false) is not { } d) continue;
                int depth = GroundWithoutLakes(x, z).Height - d.Y;
                if (depth - d.RadiusV <= DeepTop || TouchesLode(d)) continue;
                list.Add(d with { Hint = BlockIds.Air, Ore = p.Kind == DepositKind.Coal ? DeepCoal(depth, GeologyAt(x, z).Kind) : d.Ore });
            }
        }
        return [.. list];
    }

    /// <summary>Kohle dieser Tiefe, je tiefer, desto besser; Braunkohle und Anthrazit nur in den Großräumen, in denen auch die Felder sie haben.</summary>
    private static ushort DeepCoal(int depth, GeoProvince geo) => depth < DeepHardCoal && geo is (GeoProvince.Platform or GeoProvince.Basin) ? Minerals.LigniteOre
        : depth >= DeepAnthracite && geo is (GeoProvince.Basin or GeoProvince.Fold) ? Minerals.AnthraciteOre : BlockIds.CoalOre;

    /// <summary>
    /// Berührt dieses Lager eines der Felder oder eine Lage Phosphorit? Sonst gälte ein leergeräumtes Lager noch als voll, solange das neue darin steckt. Die
    /// Nester braucht niemand zu fragen, sie liegen alle flacher als <see cref="DeepTop"/>.
    /// </summary>
    private bool TouchesLode(in Deposit d)
    {
        int x0 = d.X - d.HalfX - DeepGap, x1 = d.X + d.HalfX + DeepGap, z0 = d.Z - d.HalfZ - DeepGap, z1 = d.Z + d.HalfZ + DeepGap, y = d.Y, high = d.RadiusV + DeepGap;
        bool Touches(Deposit[] lodes)
        {
            foreach (var o in lodes)
                if (Abs(o.Y - y) <= o.RadiusV + high && o.Overlaps(x0, z0, x1, z1)) return true;
            return false;
        }
        for (int cz = FloorDiv(z0 - BodyReach, PhosphoriteCell); cz <= FloorDiv(z1 + BodyReach, PhosphoriteCell); cz++)
        for (int cx = FloorDiv(x0 - BodyReach, PhosphoriteCell); cx <= FloorDiv(x1 + BodyReach, PhosphoriteCell); cx++)
            if (Touches(BedsAt(cx, cz))) return true;
        for (int plan = 0; plan < FieldPlans.Length; plan++)
            if (Uses(FieldPlans[plan].Kind))
                foreach (var f in FieldsIn(plan, x0, z0, x1, z1, FieldRadius + BodyReach))
                    if (Touches(f.Deposits)) return true;
        return false;
    }

    /// <summary>Die kleinen Lager der Tiefe, die das Rechteck berühren, immer in derselben Reihenfolge. Die Erzsuche fragt nur <see cref="DepositsIn"/>.</summary>
    public IReadOnlyList<Deposit> DeepOresIn(int x0, int z0, int x1, int z1)
    {
        var result = new List<Deposit>();
        if (!DeepOres) return result;
        for (int cz = FloorDiv(z0 - DeepReach, DeepCell); cz <= FloorDiv(z1 + DeepReach, DeepCell); cz++)
        for (int cx = FloorDiv(x0 - DeepReach, DeepCell); cx <= FloorDiv(x1 + DeepReach, DeepCell); cx++)
            foreach (var d in DeepAt(cx, cz))
                if (d.Overlaps(x0, z0, x1, z1)) result.Add(d);
        return result;
    }

    /// <summary>Darf ein Lager der Tiefe diesen Block ersetzen? Kupferkies bleibt im kalkfreien, Malachit im kalkigen Gestein.</summary>
    public static bool HostsDeep(in Deposit d, ushort rock)
    {
        if (!BlockRegistry.IsRock(rock)) return false;
        if (d.Kind == DepositKind.Copper) return IsLimy(rock) == (d.Variant == OreVariant.Malachite);
        foreach (var p in DeepPlans)
            if (p.Kind == d.Kind) return p.Body.Hosts(rock);
        return false;
    }

    private void PlaceDeep(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, ref RockColumns? rocks)
    {
        if (!DeepOres || y0 >= ground.Highest - DeepTop) return;
        foreach (var d in DeepOresIn(x0, z0, x0 + S - 1, z0 + S - 1))
        {
            if (d.Y + d.RadiusV < y0 || d.Y - d.RadiusV >= y0 + S) continue;
            for (int z = Max(z0, d.Z - d.HalfZ); z <= Min(z0 + S - 1, d.Z + d.HalfZ); z++)
            for (int x = Max(x0, d.X - d.HalfX); x <= Min(x0 + S - 1, d.X + d.HalfX); x++)
            {
                double shift = 0;
                if (d.Layered)
                {
                    rocks ??= new RockColumns(this, x0, z0, x0 + S - 1, z0 + S - 1);
                    rocks.Enter(x, z, ground.Height(x - x0, z - z0));
                    shift = rocks.Shift(d.Folded); // dasselbe wie in SliceOf, aber einmal für den ganzen Chunk vorbereitet
                }
                var slice = new OreSlice(_form, Seed, d, x, z, shift);
                if (slice.To < slice.From) continue;
                int low = int.MaxValue;
                for (int dz = -DeepWall; dz <= DeepWall; dz++)
                for (int dx = -DeepWall; dx <= DeepWall; dx++) low = Min(low, ground.Height(x - x0 + dx, z - z0 + dz));
                int to = Min(Min(y0 + S - 1, slice.To), low - DeepTop - 1);
                for (int y = Max(y0, slice.From); y <= to; y++)
                    if (slice.Holds(y) && HostsDeep(d, chunk.Get(x - x0, y - y0, z - z0))) chunk.Set(x - x0, y - y0, z - z0, OreAt(d, x, y, z));
            }
        }
    }

    /// <summary>Dasselbe für einen einzelnen Block (<see cref="RockAt(int, int, int, int)"/>).</summary>
    private ushort WithDeepOre(int x, int y, int z, int surface, ushort rock)
    {
        if (!DeepOres || y >= surface - DeepTop) return rock;
        foreach (var d in DeepOresIn(x, z, x, z))
        {
            if (!HostsDeep(d, rock) || !InDeposit(d, x, y, z)) continue;
            for (int dz = -DeepWall; dz <= DeepWall; dz++)
            for (int dx = -DeepWall; dx <= DeepWall; dx++)
                if (y >= SurfaceHeight(x + dx, z + dz) - DeepTop) return rock;
            rock = OreAt(d, x, y, z);
        }
        return rock;
    }
}
