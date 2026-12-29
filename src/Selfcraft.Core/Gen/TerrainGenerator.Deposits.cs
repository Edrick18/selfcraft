using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Erz im Gestein eines Chunks: Wo die Lager liegen, steht in TerrainGenerator.OreFields.cs, ihre Gestalt in Deposit.cs.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Gebiete dieser Kantenlänge fassen Lager zusammen (nur zum Zählen und Messen, die Erzeugung kennt sie nicht).</summary>
    public const int RegionSize = 256;

    /// <summary>So nah unter der Oberfläche muss Erz liegen, damit darüber lose Brocken im Gras liegen.</summary>
    public const int HintDepth = 12;

    /// <summary>Gestein samt Erz an einer Stelle (für Tests und Werkzeuge; die Chunk-Erzeugung rechnet dasselbe säulenweise).</summary>
    public ushort RockAt(int x, int y, int z, int surface)
    {
        var rocks = new RockColumns(this, x, z, x, z);
        rocks.Enter(x, z, surface);
        return WithRichOre(x, y, z, surface, WithExtraOre(x, y, z, surface, WithDeepOre(x, y, z, surface, RockAt(x, y, z, rocks, DepositsNear(x, z, 0)))));
    }

    private ushort RockAt(int x, int y, int z, RockColumns rocks, IReadOnlyList<Deposit> deposits)
    {
        var column = new List<OreSlice>();
        OreIn(x, z, rocks, deposits, column);
        return RockAt(x, y, z, rocks, column);
    }

    /// <summary>Was die Lager in dieser Säule belegen.</summary>
    private void OreIn(int x, int z, RockColumns rocks, IReadOnlyList<Deposit> deposits, List<OreSlice> column)
    {
        column.Clear();
        for (int i = 0; i < deposits.Count; i++)
        {
            var d = deposits[i];
            if (!d.Overlaps(x, z, x, z)) continue;
            var slice = new OreSlice(_form, Seed, d, x, z, d.Layered ? rocks.Shift(d.Folded) : 0);
            if (slice.To >= slice.From) column.Add(slice);
        }
    }

    private ushort RockAt(int x, int y, int z, RockColumns rocks, List<OreSlice> column) =>
        column.Count == 0 ? rocks.At(y, out _) : LodeAt(x, y, z, rocks, column); // getrennt: Die Schleife unten kostet auch leer Zeit, und sie liefe für jeden Block

    private ushort LodeAt(int x, int y, int z, RockColumns rocks, List<OreSlice> column)
    {
        ushort casing = 0;
        ushort chromite = 0; // das Chromerz in der Güte seiner Lage
        bool late = false; // beides kommt nur an Stelle seines Gesteins, nach allem anderen (PlaceChromite, PlaceLate)
        foreach (var slice in column)
        {
            if (IsLate(slice.Deposit.Kind))
            {
                late = true;
                continue;
            }
            var part = slice.At(y);
            if (part == OreSlice.Part.Ore && slice.Deposit.Kind == DepositKind.Chromite) chromite = slice.Deposit.Ore;
            else if (part == OreSlice.Part.Ore) return OreAt(slice.Deposit, x, y, z);
            if (part == OreSlice.Part.Casing) casing = slice.Deposit.Casing;
        }
        ushort rock = casing != 0 ? casing : rocks.At(y, out _);
        if (chromite != 0 && InChromeRock(rock)) return chromite;
        if (late)
            foreach (var slice in column)
                if (IsLate(slice.Deposit.Kind)) rock = LateAt(slice.Deposit, slice.At(y), rock);
        return rock;
    }

    /// <summary>Erzblock einer Lagerstätte; Kupfer, Zinn und Eisen werden in der Tiefe öfter eine Güte besser.</summary>
    public ushort OreAt(in Deposit d, int x, int y, int z) => d.Kind switch
    {
        DepositKind.Copper or DepositKind.Tin or DepositKind.Iron => Ores.Block(d.Kind == DepositKind.Copper ? 0 : d.Kind == DepositKind.Tin ? 1 : 2,
            Ores.DeepIron(d.Grade, y, Sea, Hashing.Unit(Seed + d.Salt * 13L, x, y, z)), d.Variant),
        _ => d.Ore,
    };

    /// <summary>Die Säule eines Lagers an dieser Stelle: in welchen Höhen es Erz führt.</summary>
    public OreSlice SliceOf(in Deposit d, int x, int z) => new(_form, Seed, d, x, z, d.Layered ? LayerShift(x, z, d.Folded) : 0);

    /// <summary>Liegt hier Erz der Lagerstätte? Für viele Höhen derselben Säule besser <see cref="SliceOf"/>.</summary>
    public bool InDeposit(in Deposit d, int x, int y, int z) => SliceOf(d, x, z).Holds(y);

    // ---------------- Lager suchen ----------------

    /// <summary>Die Lagerstätten, deren Mitte in diesem Gebiet liegt.</summary>
    public IReadOnlyList<Deposit> DepositsInRegion(int rx, int rz)
    {
        int x0 = rx * RegionSize, z0 = rz * RegionSize;
        return [.. DepositsIn(x0, z0, x0 + RegionSize - 1, z0 + RegionSize - 1).Where(d => FloorDiv(d.X, RegionSize) == rx && FloorDiv(d.Z, RegionSize) == rz)];
    }

    /// <summary>Lagerstätten, die bis <paramref name="range"/> Blöcke (je Achse) an (x, z) heranreichen.</summary>
    public IReadOnlyList<Deposit> DepositsNear(int x, int z, int range) => DepositsIn(x - range, z - range, x + range, z + range);

    /// <summary>
    /// Lagerstätten, die das Rechteck berühren, immer in derselben Reihenfolge: erst die Nester, dann Phosphorit, dann die Felder. Blei und Pyrit
    /// stehen mit Feldern und Nestern hinter allen anderen (<see cref="IsLate"/>).
    /// </summary>
    public IReadOnlyList<Deposit> DepositsIn(int x0, int z0, int x1, int z1)
    {
        var result = new List<Deposit>();
        void Add(Deposit[] cell)
        {
            foreach (var d in cell)
                if (d.Overlaps(x0, z0, x1, z1)) result.Add(d);
        }
        void Nests(int plan, int reach)
        {
            var p = NestPlans[plan];
            for (int cz = FloorDiv(z0 - reach - NestCorner(p, 0, 0).Z, p.Cell); cz <= FloorDiv(z1 + reach - NestCorner(p, 0, 0).Z, p.Cell); cz++)
            {
                int row = NestCorner(p, 0, cz).X;
                for (int cx = FloorDiv(x0 - reach - row, p.Cell); cx <= FloorDiv(x1 + reach - row, p.Cell); cx++) Add(NestsAt(plan, cx, cz));
            }
        }
        for (int plan = 0; plan < FirstNests; plan++) Nests(plan, NestReach);
        for (int cz = FloorDiv(z0 - BodyReach, PhosphoriteCell); cz <= FloorDiv(z1 + BodyReach, PhosphoriteCell); cz++)
        for (int cx = FloorDiv(x0 - BodyReach, PhosphoriteCell); cx <= FloorDiv(x1 + BodyReach, PhosphoriteCell); cx++) Add(BedsAt(cx, cz));
        for (int plan = 0; plan < FieldPlans.Length; plan++)
            if (Uses(FieldPlans[plan].Kind))
                foreach (var f in FieldsIn(plan, x0, z0, x1, z1, FieldRadius + BodyReach))
                    if (f.X + f.Radius >= x0 && f.X - f.Radius <= x1 && f.Z + f.Radius >= z0 && f.Z - f.Radius <= z1) Add(f.Deposits);
        for (int plan = FirstNests; plan < NestPlans.Length && LeadAndSulfur; plan++) Nests(plan, NestPlans[plan].Grid == NestPlans[plan].Kind ? NestReach : PyriteNestReach);
        return result;
    }

    /// <summary>Weiter reicht kein Nest von seiner Mitte.</summary>
    private const int NestReach = 12;

    // ---------------- Brocken im Gras ----------------

    /// <summary>Anteil der Säulen über Erz mit einem losen Brocken: gleich unter der Erde und in <see cref="HintDepth"/> Blöcken Tiefe.</summary>
    private const double HintsShallow = 0.16, HintsDeep = 0.03;

    /// <summary>
    /// So viel mal so viele lose Brocken, wie der Plan oben ergibt: Kupfer liegt in Fundstellen von etwa zehn Stück (Entscheidung des Nutzers vom
    /// 26.12.2026, etwa das Dreifache). Den Zuschlag legt <see cref="EnrichHints"/>; 1 heißt nichts dazu.
    /// </summary>
    private static double Richness(ushort hint) => hint is BlockIds.LooseCopper or World.Minerals.LooseMalachite ? CopperRichness : 1;

    private const double CopperRichness = 4.8;

    /// <summary>
    /// Boden, auf dem Brocken liegen bleiben. Auch Torf: Er ersetzt nur Gras, und was erst nach ihm ausgelegt wird, soll genauso dort liegen wie
    /// ohne ihn.
    /// </summary>
    private static bool KeepsHints(ushort top) => Soil.IsGrass(top) || top == BlockIds.Sand || BlockIds.IsClimateGround(top) || BlockIds.IsPeat(top);

    /// <summary>
    /// Loser Erzbrocken auf dieser Säule: nur wo das Erz höchstens <see cref="HintDepth"/> Blöcke tief genau darunter liegt. Über einem Nest
    /// liegt mitten darauf immer einer, wenn die Welt überhaupt Brocken haben soll. Ob das Erz auch steht, prüft <see cref="SettleHints"/>.
    /// </summary>
    private ushort OreHint(int x, int z, int h, IReadOnlyList<Deposit> deposits)
    {
        foreach (var d in deposits)
            if (HintsAt(d, x, z, h)) return d.Hint;
        return BlockIds.Air;
    }

    /// <summary>
    /// Legt dieses Lager nach Plan einen Brocken auf diese Säule? <paramref name="rich"/> nimmt die Anteile mal: dieselben Würfel, also kommen zu
    /// den Säulen ohne Zuschlag nur welche dazu.
    /// </summary>
    private bool HintsAt(in Deposit d, int x, int z, int h, double rich = 1)
    {
        if (d.Hint == BlockIds.Air || d.Y + d.RadiusV < h - HintDepth || !d.Overlaps(x, z, x, z)) return false;
        double much = Options.Loose(d.Hint) * rich, roll = Hashing.Unit(Seed + d.Salt, x, 29, z);
        bool middle = d.Nest && x == d.X && z == d.Z;
        if (roll >= (middle ? 1 : HintsShallow) * much) return false;
        var slice = SliceOf(d, x, z);
        for (int depth = 1; depth <= HintDepth; depth++)
            if (slice.Holds(h - depth))
                return middle || roll < (HintsShallow + (HintsDeep - HintsShallow) * System.Math.Clamp((depth - 4) / (HintDepth - 4.0), 0, 1)) * much;
        return false;
    }
}
