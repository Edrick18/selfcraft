using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Erzmengen wie in Vintage Story (Entscheidung des Nutzers vom 26.12.2026): Jedes Lager von Kupfer, Zinn, Eisen, Zink, Wismut, Blei und Chrom, jeder
/// Quarzgang und jedes Salzlager bleibt, wo es ist, und wächst dort. Um seine alte Gestalt, den Kern, kommt eine größere gleicher Art, und wo Vintage Story
/// das Erz an mehr Stellen hat als wir, dazu kleinere Nebenlinsen ein paar Schritte daneben. Alles kommt als
/// Allerletztes in den fertigen Chunk und nimmt nur Gestein, das ihr Erz tragen kann: Kein Erz, Salz oder Quarz geht verloren, und alles andere bleibt Block
/// für Block, wo es war. Die Erzsuche (<see cref="OreTraces"/>) misst weiter am Kern, so führt sie an dieselben Stellen wie zuvor und zeigt nicht fast
/// überall die höchste Stufe. Zahlen an erzeugtem Gelände gegen Vintage Story gemessen (Säule 32×32, Land).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Sind die Lager gewachsen (Tests vergleichen damit)?</summary>
    public bool RichLodes { get; init; } = true;

    /// <summary>So viel höher und tiefer als gerechnet darf ein Zuwachs im gefalteten Schichtgestein reichen.</summary>
    private const int FoldPlay = 6;

    /// <summary>So viele Blöcke weiter als sein Kern reicht kein Zuwachs eines Lagers zur Seite.</summary>
    public const int RichPad = 92;

    /// <summary>
    /// Um so viel wächst ein Lager dieses Erzes: waagrecht (bei Gängen Länge und Höhe) und in der Dicke, und so viele Nebenlinsen bekommt es. (1, 1, 0): gar
    /// nichts.
    /// </summary>
    private static (float Wide, float Thick, int Sides) Growth(DepositKind kind) => kind switch
    {
        DepositKind.Copper => (1.6f, 2.85f, 2),
        DepositKind.Tin => (1.2f, 2.3f, 3),
        DepositKind.Iron => (1.25f, 2f, 3),
        DepositKind.Zinc => (1.36f, 2f, 2),
        DepositKind.Bismuth => (1.42f, 2.25f, 3),
        DepositKind.Lead => (1.2f, 2.2f, 0),
        DepositKind.Chromite => (1.5f, 3.1f, 1),
        _ => (1, 1, 0),
    };

    /// <summary>Eine Nebenlinse ist so viel mal so groß wie der gewachsene Kern und liegt so weit von seiner Mitte, höchstens so viel höher oder tiefer.</summary>
    private const float SideSize = 0.8f;

    private const int SideNear = 20, SideFar = 48, SideRise = 10;

    /// <summary>Wächst dieses Lager? Ersatzvorkommen nicht: Ringsum liegt fremdes Gestein, gewachsen fräßen sie nur ihre eigene Hülle.</summary>
    private static bool Grows(in Deposit d) => Growth(d.Kind) != (1, 1, 0) && d.Casing == 0;

    /// <summary>Das Lager, wie es im Boden steckt: sein Kern, um <see cref="Growth"/> vergrößert. Kohle, Phosphorit und Pyrit bleiben, wie sie sind.</summary>
    public Deposit Grown(in Deposit d)
    {
        var (wide, thick, _) = Growth(d.Kind);
        if (!RichLodes || !Grows(d)) return d;
        int rise = d.Form == DepositForm.Vein
            ? (int)Ceiling(d.Wide * wide)
            // was Schichten und Neigung heben, wächst mit der Länge, der Rest mit der Dicke; Falten heben ein längeres Lager auch mehr als gerechnet
            : (int)Ceiling(Max(0, d.Rise - d.Thick * 1.1f - 1) * wide + d.Thick * thick * 1.1f + 1) + (d.Layered ? FoldPlay : 0);
        return d with { Long = d.Long * wide, Wide = d.Wide * wide, Thick = d.Thick * thick, Rise = rise };
    }

    /// <summary>Die <paramref name="i"/>-te Nebenlinse eines Lagers: aus seinem eigenen Würfel, also ohne die Welt zu fragen.</summary>
    private Deposit SideLens(in Deposit core, in Deposit grown, int i)
    {
        long seed = Seed + 4071 + core.Salt;
        int cx = core.X, cz = core.Z;
        double Roll(int k) => Hashing.Unit(seed, cx, i * 8 + k, cz);
        double turn = Roll(0) * Tau, far = SideNear + Roll(1) * (SideFar - SideNear);
        int up = (int)Round((Roll(2) - 0.5) * 2 * SideRise), rise = grown.Rise + (grown.Layered ? FoldPlay : 0);
        double heading = Roll(3) * PI;
        return grown with
        {
            X = core.X + (int)Round(Cos(turn) * far), Z = core.Z + (int)Round(Sin(turn) * far), Y = core.Y + up,
            Long = grown.Long * SideSize, Wide = grown.Wide * SideSize, Thick = grown.Thick * SideSize, Rise = rise,
            Ux = (float)Cos(heading), Uz = (float)Sin(heading), Layer = core.Layered ? core.Layer + up : float.NaN,
            Salt = (core.Salt * 31 + (i + 1) * 7919) & 0xFFFFFF, Nest = false,
        };
    }

    /// <summary>
    /// Im Schichtgestein liegt die Nebenlinse in der Schicht ihres Kerns (oder knapp darüber oder darunter), auch wo die schräg liegt. Erst hier gerechnet:
    /// Die Höhe der Schicht zu erfragen kostet, und die meisten Linsen berühren das gefragte Rechteck gar nicht.
    /// </summary>
    private Deposit InItsLayer(in Deposit side) => side.Layered ? side with { Y = (int)Round(side.Layer - LayerShift(side.X, side.Z, side.Folded)) } : side;

    /// <summary>Darf der Zuwachs eines Lagers diesen Block nehmen? Nur gewachsenes Gestein, das sein Erz tragen kann.</summary>
    public static bool HostsRich(in Deposit d, ushort rock) => BlockRegistry.IsRock(rock) && d.Kind switch
    {
        DepositKind.Copper => IsLimy(rock) == (d.Variant == OreVariant.Malachite),
        DepositKind.Tin => IsGranitic(rock),
        // wie bei geplanten Lagern: Limonit im Schichtgestein, Magnetit in Lava und Marmor, sonst Hämatit
        DepositKind.Iron => d.Variant == (IsLayered(rock) ? OreVariant.Limonite : IsLava(rock) || rock == Rocks.Marble ? OreVariant.Magnetite : OreVariant.Common),
        DepositKind.Zinc => InZincRock(rock),
        DepositKind.Bismuth => InBismuthRock(rock),
        DepositKind.Lead => d.Variant == OreVariant.Cerussite ? InWeatheredLeadRock(rock) : InLeadRock(rock),
        DepositKind.Chromite => InChromeRock(rock),
        _ => false,
    };

    /// <summary>
    /// Der Zuwachs, der das Rechteck berührt (gewachsene Kerne und Nebenlinsen), immer in derselben Reihenfolge: erst bei den Feldern und Nestern, dann bei den
    /// zusätzlichen Fundstellen, zuletzt bei denen der Tiefe (<c>Deep</c>: für sie gilt weiter <see cref="DeepTop"/>).
    /// </summary>
    public IEnumerable<(Deposit Core, Deposit Grown, bool Deep)> RichLodesIn(int x0, int z0, int x1, int z1)
    {
        if (!RichLodes) yield break;
        int ax = x0 - RichPad, az = z0 - RichPad, bx = x1 + RichPad, bz = z1 + RichPad;
        foreach (var (list, deep) in new[] { (DepositsIn(ax, az, bx, bz), false), (ExtraOresIn(ax, az, bx, bz), false), (DeepOresIn(ax, az, bx, bz), true) })
            foreach (var d in list)
            {
                if (!Grows(d)) continue;
                int sides = Growth(d.Kind).Sides;
                var grown = Grown(d);
                if (grown.Overlaps(x0, z0, x1, z1)) yield return (d, grown, deep);
                for (int i = 0; i < sides; i++)
                    if (SideLens(d, grown, i) is var side && side.Overlaps(x0, z0, x1, z1)) yield return (d, InItsLayer(side), deep);
            }
    }

    /// <summary>So tief darf der Zuwachs eines Lagers der Tiefe auf dieser Säule höchstens reichen (wie <see cref="PlaceDeep"/>).</summary>
    private static int DeepRoof(in GroundPatch ground, int lx, int lz)
    {
        int low = int.MaxValue;
        for (int dz = -DeepWall; dz <= DeepWall; dz++)
        for (int dx = -DeepWall; dx <= DeepWall; dx++) low = Min(low, ground.Height(lx + dx, lz + dz));
        return low - DeepTop - 1;
    }

    /// <summary>
    /// Trägt dieser Block eine Höhlenzier (Kristalle, Glühwürmchen, Tropfstein)? Dann bleibt er Fels, woran sie sitzt. Was er trägt, liegt immer in
    /// demselben Chunk darüber oder darunter (<c>DressCaves</c>).
    /// </summary>
    private static bool Carries(Chunk chunk, int lx, int ly, int lz)
    {
        ushort below = ly > 0 ? chunk.Get(lx, ly - 1, lz) : BlockIds.Air, above = ly < S - 1 ? chunk.Get(lx, ly + 1, lz) : BlockIds.Air;
        return below is BlockIds.GlowThreads or BlockIds.QuartzHanging or BlockIds.AmethystHanging || above is BlockIds.Quartz or BlockIds.Amethyst
            || Content.GlazeIds.IsHangingCrystal(below) || Content.GlazeIds.IsCrystal(above) && !Content.GlazeIds.IsHangingCrystal(above)
            || MoreCrystals.Hangs(below) || MoreCrystals.Is(above) && !MoreCrystals.Hangs(above)
            || BlockIds.IsDripstone(below) || BlockIds.IsDripstone(above);
    }

    /// <summary>Der Zuwachs aller Lager in diesem Chunk. Salz zuerst, dann die Erze, zuletzt der Quarz: Wer zuerst kommt, behält den Block.</summary>
    private void PlaceRich(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, ref RockColumns? rocks)
    {
        if (!RichLodes || y0 >= ground.Highest) return;
        var plans = _structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1);
        PlaceRichSalt(chunk, x0, y0, z0, ground, plans);
        foreach (var (core, d, deep) in RichLodesIn(x0, z0, x0 + S - 1, z0 + S - 1))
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
                    shift = rocks.Shift(d.Folded);
                }
                var slice = new OreSlice(_form, Seed, d, x, z, shift);
                if (slice.To < y0 || slice.From >= y0 + S) continue;
                int to = Min(Min(y0 + S - 1, slice.To), ground.Height(x - x0, z - z0) - 1);
                if (deep) to = Min(to, DeepRoof(ground, x - x0, z - z0));
                if (Max(y0, slice.From) > to || Built(plans, x, z)) continue; // unter Bauwerken bleibt alles, wie es ist
                for (int y = Max(y0, slice.From); y <= to; y++)
                    if (slice.Holds(y) && HostsRich(core, chunk.Get(x - x0, y - y0, z - z0)) && !Carries(chunk, x - x0, y - y0, z - z0))
                        chunk.Set(x - x0, y - y0, z - z0, OreAt(core, x, y, z));
            }
        }
        PlaceRichSeams(chunk, x0, y0, z0, ground, plans);
    }

    /// <summary>Dasselbe für einen einzelnen Block (<see cref="RockAt(int, int, int, int)"/>).</summary>
    private ushort WithRichOre(int x, int y, int z, int surface, ushort rock)
    {
        if (!RichLodes || y >= surface || !BlockRegistry.IsRock(rock)) return rock;
        if (SaltBeds)
            foreach (var bed in SaltBedsNear(x, z, RichSaltReach))
                if (InGrownSalt(bed, x, y, z)) return Larder.RockSalt;
        foreach (var (core, d, deep) in RichLodesIn(x, z, x, z))
        {
            if (!HostsRich(core, rock) || !InDeposit(d, x, y, z)) continue;
            bool open = true;
            for (int dz = -DeepWall; deep && dz <= DeepWall; dz++)
            for (int dx = -DeepWall; dx <= DeepWall; dx++) open &= y < SurfaceHeight(x + dx, z + dz) - DeepTop;
            if (open) return OreAt(core, x, y, z);
        }
        if (Seams)
            foreach (var s in SeamsNear(x, z, RichSeamReach).Concat(ExtraSeamsNear(x, z, RichSeamReach)))
                if (InSeam(Grown(s), x, y, z, out _)) return Glazing.QuartzVein;
        return rock;
    }

    // ---------------- Quarzgänge ----------------

    /// <summary>Quarzgänge wachsen in der Länge und Höhe um das eine, in der Dicke um das andere. Gold kommt keines dazu: Es liegt nur im Kern.</summary>
    private const double SeamLonger = 2, SeamThicker = 3.5;

    /// <summary>Weiter reicht kein gewachsener Gang zur Seite.</summary>
    public const int RichSeamReach = 72;

    public static QuartzSeam Grown(in QuartzSeam s) => s with { HalfLength = s.HalfLength * SeamLonger, HalfHeight = s.HalfHeight * SeamLonger, HalfWidth = s.HalfWidth * SeamThicker };

    private void PlaceRichSeams(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, IReadOnlyList<StructurePlan> plans)
    {
        if (!Seams || y0 > SeamHighest + 32) return; // höher reicht auch kein gewachsener Gang
        int cx = x0 + S / 2, cz = z0 + S / 2;
        foreach (var core in SeamsNear(cx, cz, S / 2 + RichSeamReach).Concat(ExtraSeamsNear(cx, cz, S / 2 + RichSeamReach)))
        {
            var s = Grown(core);
            int reach = s.Reach, high = (int)s.HalfHeight + 1;
            if (s.Y + high < y0 || s.Y - high >= y0 + S) continue;
            for (int z = Max(z0, s.Z - reach); z <= Min(z0 + S - 1, s.Z + reach); z++)
            for (int x = Max(x0, s.X - reach); x <= Min(x0 + S - 1, s.X + reach); x++)
            {
                if (Built(plans, x, z)) continue;
                int top = ground.Height(x - x0, z - z0) - 1;
                for (int y = Max(y0, s.Y - high); y <= Min(Min(y0 + S - 1, s.Y + high), top); y++)
                    if (InSeam(s, x, y, z, out _) && BlockRegistry.IsRock(chunk.Get(x - x0, y - y0, z - z0)) && !Carries(chunk, x - x0, y - y0, z - z0))
                        chunk.Set(x - x0, y - y0, z - z0, Glazing.QuartzVein);
            }
        }
    }

    // ---------------- Salz ----------------

    /// <summary>Salzlager im Gestein wachsen zur Seite um das eine, in der Dicke um das andere. Offene Flächen bleiben die dünne Schicht, die sie sind.</summary>
    public const double SaltWider = 1.48, SaltThicker = 2.4;

    /// <summary>Weiter reicht kein gewachsenes Salzlager zur Seite.</summary>
    public const int RichSaltReach = 40;

    /// <summary>Liegt diese Stelle im Zuwachs des Lagers im Gestein?</summary>
    private bool InGrownSalt(in SaltBed b, int x, int y, int z)
    {
        if (b.Open) return false;
        double r = SaltEdge(b with { RadiusH = b.RadiusH * SaltWider }, x, z);
        return r < 1 && Abs(y - b.Y - _form.At(x, z, 27, 243) * 2) <= b.RadiusV * SaltThicker * Sqrt(1 - r);
    }

    private void PlaceRichSalt(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, IReadOnlyList<StructurePlan> plans)
    {
        if (!SaltBeds) return;
        foreach (var bed in SaltBedsNear(x0 + S / 2, z0 + S / 2, S / 2 + RichSaltReach))
        {
            int high = (int)(bed.RadiusV * SaltThicker) + 3;
            if (bed.Open || bed.Y + high < y0 || bed.Y - high >= y0 + S) continue;
            for (int lz = Max(0, bed.Z - RichSaltReach - z0); lz <= Min(S - 1, bed.Z + RichSaltReach - z0); lz++)
            for (int lx = Max(0, bed.X - RichSaltReach - x0); lx <= Min(S - 1, bed.X + RichSaltReach - x0); lx++)
            {
                if (Built(plans, x0 + lx, z0 + lz)) continue;
                int surface = ground.Height(lx, lz);
                for (int y = Max(y0, bed.Y - high); y <= Min(Min(y0 + S - 1, bed.Y + high), surface - 1); y++)
                    if (BlockRegistry.IsRock(chunk.Get(lx, y - y0, lz)) && !Carries(chunk, lx, y - y0, lz) && InGrownSalt(bed, x0 + lx, y, z0 + lz))
                        chunk.Set(lx, y - y0, lz, Larder.RockSalt);
            }
        }
    }
}
