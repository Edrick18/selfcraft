using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Klumpen: Jeder Erzblock eines Metalls und Pyrit gibt genau einen, je Sorte und Güte einen eigenen Gegenstand (3407–3432, 3434, 3438–3449). Er ist so groß
/// wie das Erz ergiebig und schmilzt nirgends; erst der Hammer auf hartem Boden oder das Pochwerk machen daraus Brocken, und die sind überall gleich viel wert.
/// Reihenfolge der Kennungen: Kupferkies, Zinnstein, Hämatit, Malachit, Limonit, Magnetit in je vier Güten, dann Zinkblende, Wismutglanz und Chromit in
/// mittlerer Güte, dann Pyrit, Bleiglanz und Weißbleierz wieder in je vier; die übrigen Güten von Zinkblende, Wismutglanz und Chromit liegen beim Paket Erze,
/// ebenso die Klumpen seiner Silber-, Nickel-, Ilmenit- und Rhodochrositerze.
/// </summary>
public static class OreLumps
{
    /// <summary>
    /// Sechs Sorten, dahinter Zinkblende, Wismutglanz und Chromit, noch drei und fünf aus dem Paket Erze, und wie viele Sorten und Klumpen
    /// es zusammen gibt.
    /// </summary>
    public const int Sorts = 6, ZincSort = Sorts, BismuthSort = Sorts + 1, ChromiteSort = Sorts + 2, PyriteSort = Sorts + 3, GalenaSort = Sorts + 4, CerussiteSort = Sorts + 5,
        SilverQuartzSort = Sorts + 6, SilverGalenaSort = Sorts + 7, NickelSort = Sorts + 8, IlmeniteSort = Sorts + 9, RhodochrositeSort = Sorts + 10,
        AllSorts = Sorts + 11, Count = Sorts * 4 + 3 + LateRow + GradedRow + MineralRow;

    /// <summary>Je Sorte vier Plätze, der silberhaltige Bleiglanz belegt nur zwei davon.</summary>
    private const int MineralSorts = AllSorts - SilverQuartzSort, MineralRow = MineralSorts * 4 - 2;

    /// <summary>Arme, reiche und ergiebige Klumpen von Zinkblende, Wismutglanz und Chromit liegen beim Paket Erze.</summary>
    private const int GradedRow = GradedOres.Lumped * 3;

    /// <summary>So viele Klumpen liegen ab <see cref="ItemIds.OreLump0"/> und ab <see cref="ItemIds.OreLump1"/> lückenlos hintereinander.</summary>
    private const int Row = Sorts * 4 + 2, LateRow = 3 * 4;

    /// <summary>Rezeptnummer des ersten Klumpens (2700–2726) und des ersten von Pyrit und Blei (3250–3261).</summary>
    private const ushort FirstRecipe = 2700, GradedRecipe = 2727, LateRecipe = 3250;

    /// <summary>Die der Silber-, Nickel-, Ilmenit- und Rhodochrositklumpen (11250–11269, Bereich des Pakets Erze).</summary>
    private const ushort MineralRecipe = 11250;

    /// <summary>Erz (mittlere Güte) und Brocken der fünf Sorten ab <see cref="SilverQuartzSort"/>.</summary>
    private static readonly (ushort Ore, ushort Chunk)[] Mineral =
        [(OreIds.SilverQuartz, OreIds.SilverNugget), (OreIds.SilverGalena, OreIds.SilverNugget), (OreIds.NickelOre, OreIds.NickelNugget),
            (OreIds.IlmeniteOre, OreIds.Ilmenite), (OreIds.RhodochrositeOre, OreIds.Rhodochrosite)];

    private static readonly (string Key, string Name)[] SortNames =
        [("chalcopyrite", "Kupferkies"), ("cassiterite", "Zinnstein"), ("hematite", "Hämatit"), ("malachite", "Malachit"), ("limonite", "Limonit"), ("magnetite", "Magnetit"),
            ("sphalerite", "Zinkblende"), ("bismuthinite", "Wismutglanz"), ("chromite", "Chromit"), ("pyrite", "Pyrit"), ("galena", "Bleiglanz"), ("cerussite", "Weißbleierz"),
            ("quartz_silver", "Silberquarz"), ("galena_silver", "Silberbleiglanz"), ("pentlandite", "Nickelerz"), ("ilmenite", "Ilmenit"), ("rhodochrosite", "Rhodochrosit")];

    public static bool Is(ushort id) => id >= ItemIds.OreLump0 && id < ItemIds.OreLump0 + Row || id == ItemIds.ChromiteLump || IsLate(id) || IsGraded(id) || IsMineral(id);

    private static bool IsMineral(ushort id) => id >= OreIds.MineralLump0 && id < OreIds.MineralLump0 + MineralSorts * 4
        && (SilverQuartzSort + (id - OreIds.MineralLump0) / 4 != SilverGalenaSort || (id - OreIds.MineralLump0) % 4 <= (int)OreGrade.Medium);

    private static bool IsGraded(ushort id) => id >= OreIds.GradedLump0 && id < OreIds.GradedLump0 + GradedRow;

    private static bool IsLate(ushort id) => id >= ItemIds.OreLump1 && id < ItemIds.OreLump1 + LateRow;

    public static IEnumerable<ushort> All => Enumerable.Range(ItemIds.OreLump0, Row).Append(ItemIds.ChromiteLump).Concat(Enumerable.Range(ItemIds.OreLump1, LateRow))
        .Concat(Enumerable.Range(OreIds.GradedLump0, GradedRow)).Concat(Enumerable.Range(OreIds.MineralLump0, MineralSorts * 4).Where(i => IsMineral((ushort)i)))
        .Select(i => (ushort)i);

    /// <summary>Der Klumpen dieser Sorte in dieser Güte.</summary>
    public static ushort Of(int sort, OreGrade grade) => sort switch
    {
        ZincSort or BismuthSort or ChromiteSort when grade != OreGrade.Medium => (ushort)(OreIds.GradedLump0 + (sort - ZincSort) * 3 + GradedOres.Slot(grade)),
        ZincSort => ItemIds.ZincLump,
        BismuthSort => ItemIds.BismuthLump,
        ChromiteSort => ItemIds.ChromiteLump,
        >= SilverQuartzSort => (ushort)(OreIds.MineralLump0 + (sort - SilverQuartzSort) * 4 // silberhaltigen Bleiglanz gibt es nur arm und mittel
            + (int)(sort == SilverGalenaSort && grade > OreGrade.Medium ? OreGrade.Medium : grade)),
        >= PyriteSort => (ushort)(ItemIds.OreLump1 + (sort - PyriteSort) * 4 + (int)grade),
        _ => (ushort)(ItemIds.OreLump0 + sort * 4 + (int)grade),
    };

    /// <summary>Der Klumpen dieses Erzblocks, 0, wenn er keinen gibt (Kohle, Salpeter, Phosphorit, Gestein).</summary>
    public static ushort Of(ushort block) => GradedOres.BaseOf(block) switch
    {
        Minerals.ZincOre => Of(ZincSort, GradedOres.Of(block)!.Value.Grade),
        Minerals.BismuthOre => Of(BismuthSort, GradedOres.Of(block)!.Value.Grade),
        Minerals.ChromiteOre => Of(ChromiteSort, GradedOres.Of(block)!.Value.Grade),
        var ore when Array.FindIndex(Mineral, m => m.Ore == ore) is >= 0 and var at => Of(SilverQuartzSort + at, GradedOres.Of(block)!.Value.Grade),
        _ => Ores.Of(block) is not var (kind, grade) ? (ushort)0
            : Of((kind, Minerals.VariantOf(block)) switch
            {
                (Ores.Pyrite, _) => PyriteSort,
                (Ores.Lead, OreVariant.Common) => GalenaSort,
                (Ores.Lead, _) => CerussiteSort,
                (_, OreVariant.Common) => kind,
                (_, var v) => 2 + (int)v,
            }, grade),
    };

    /// <summary>Sorte in der Reihenfolge der Kennungen: 0–5 mit Güten, 6 Zinkblende, 7 Wismutglanz, 8 Chromit, 9 Pyrit, 10 Bleiglanz und 11 Weißbleierz mit Güten.</summary>
    public static int SortOf(ushort id) => id switch
    {
        ItemIds.ZincLump => ZincSort,
        ItemIds.BismuthLump => BismuthSort,
        ItemIds.ChromiteLump => ChromiteSort,
        _ when IsLate(id) => PyriteSort + (id - ItemIds.OreLump1) / 4,
        _ when IsGraded(id) => ZincSort + (id - OreIds.GradedLump0) / 3,
        _ when IsMineral(id) => SilverQuartzSort + (id - OreIds.MineralLump0) / 4,
        _ => (id - ItemIds.OreLump0) / 4,
    };

    /// <summary>Güte des Klumpens.</summary>
    public static OreGrade GradeOf(ushort id) => IsGraded(id) ? GradedOres.OfSlot((id - OreIds.GradedLump0) % 3)
        : IsMineral(id) ? (OreGrade)((id - OreIds.MineralLump0) % 4)
        : id is ItemIds.ZincLump or ItemIds.BismuthLump or ItemIds.ChromiteLump ? OreGrade.Medium
        : (OreGrade)((id - (IsLate(id) ? ItemIds.OreLump1 : ItemIds.OreLump0)) % 4);

    /// <summary>Derselbe Klumpen in einer anderen Güte.</summary>
    public static ushort InGrade(ushort id, OreGrade grade) => Of(SortOf(id), grade);

    /// <summary>Der Erzblock, aus dem er stammt.</summary>
    public static ushort BlockOf(ushort id) => SortOf(id) switch
    {
        ZincSort => GradedOres.Block(Minerals.ZincOre, GradeOf(id)),
        BismuthSort => GradedOres.Block(Minerals.BismuthOre, GradeOf(id)),
        ChromiteSort => GradedOres.Block(Minerals.ChromiteOre, GradeOf(id)),
        PyriteSort => Ores.Block(Ores.Pyrite, GradeOf(id)),
        GalenaSort => Ores.Block(Ores.Lead, GradeOf(id)),
        CerussiteSort => Minerals.Block(OreVariant.Cerussite, GradeOf(id)),
        var sort and >= SilverQuartzSort => GradedOres.Block(Mineral[sort - SilverQuartzSort].Ore, GradeOf(id)),
        var sort and < 3 => Ores.Block(sort, GradeOf(id)),
        var sort => Minerals.Block((OreVariant)(sort - 2), GradeOf(id)),
    };

    /// <summary>Welcher Brocken daraus wird, und wie viele: gleich viel, ob Hammer oder Pochwerk.</summary>
    public static ItemStack Chunks(ushort id) => SortOf(id) switch
    {
        ZincSort => new(ItemIds.Sphalerite, GradedOres.Nuggets(Minerals.ZincOre, GradeOf(id))),
        BismuthSort => new(ItemIds.Bismuthinite, GradedOres.Nuggets(Minerals.BismuthOre, GradeOf(id))),
        ChromiteSort => new(ItemIds.Chromite, GradedOres.Nuggets(Minerals.ChromiteOre, GradeOf(id))),
        var sort and >= SilverQuartzSort => new(Mineral[sort - SilverQuartzSort].Chunk, GradedOres.Nuggets(Mineral[sort - SilverQuartzSort].Ore, GradeOf(id))),
        _ => new(Ores.Chunk(BlockOf(id)), Ores.Nuggets(BlockOf(id))),
    };

    /// <summary>
    /// Was darin steckt, für die Kurzinfo: „25 Einheiten Kupfer“. Auch für Kristallerz; leer für alles andere. Beim Pyrit steht dort, wie
    /// viel Schwefel er gibt, Ilmenit und Rhodochrosit sagen nichts (aus ihnen wird kein Metall gegossen).
    /// </summary>
    public static string Content(ushort id) => !Is(id) ? CrystalOres.KindOf(id) is var (kind, grade) ? $"{CrystalOres.Units(kind, grade)} Einheiten {kind switch { 0 => "Kupfer", 1 => "Zinn", _ => "Eisen" }}" : ""
        : SortOf(id) == PyriteSort ? $"{Chunks(id).Count / (double)Casting.PyritePerSulfur:0.#} Schwefel" : SortOf(id) is IlmeniteSort or RhodochrositeSort ? ""
        : $"{Chunks(id).Count * Casting.UnitsPerNugget} Einheiten {MetalOf(SortOf(id))}";

    private static string MetalOf(int sort) => sort switch
    {
        0 or 3 => "Kupfer",
        1 => "Zinn",
        ZincSort => "Zink",
        BismuthSort => "Wismut",
        ChromiteSort => "Chrom",
        GalenaSort or CerussiteSort => "Blei",
        SilverQuartzSort or SilverGalenaSort => "Silber",
        NickelSort => "Nickel",
        _ => "Eisen",
    };

    /// <summary>Gehört das Stück zu einer Güte, für die in Listen die mittlere steht (Klumpen und Kristallerz)?</summary>
    public static bool IsOtherGrade(ushort id) => Is(id) && GradeOf(id) != OreGrade.Medium || CrystalOres.KindOf(id) is { Grade: not OreGrade.Medium };

    /// <summary>Name mit Güte, geschrieben wie bei den Erzblöcken: „Reicher Malachitklumpen“.</summary>
    internal static IEnumerable<ItemDef> Defs() => All.Where(id => !IsGraded(id) && !IsMineral(id)).Select(Def);

    /// <summary>Die Klumpen, die das Paket Erze anmeldet (ihre Kennungen liegen in seinem Bereich).</summary>
    internal static IEnumerable<ItemDef> PackDefs() => All.Where(id => IsGraded(id) || IsMineral(id)).Select(Def);

    private static ItemDef Def(ushort id)
    {
        var (sort, grade) = (SortNames[SortOf(id)], GradeOf(id));
        return new ItemDef(id, $"{sort.Key}_lump{(grade == OreGrade.Medium ? "" : "_" + grade.ToString().ToLowerInvariant())}", Minerals.InGrade(grade, sort.Name + "klumpen"),
            Modern.IconTile(IsGraded(id) ? Of(SortOf(id), OreGrade.Medium) : IsMineral(id) ? ItemIds.ZincLump : id)); // das Bild ist der Körper
    }

    /// <summary>
    /// Unter dieser Rezeptnummer zerschlägt ihn ein Fertiger. Der Spieler tut es am Boden mit dem Hammer (<see cref="GroundWork"/>), jeder Schlägel reicht; im
    /// Raster gibt es das Rezept nicht mehr.
    /// </summary>
    public static int RecipeOf(ushort id) => IsMineral(id) ? MineralRecipe + id - OreIds.MineralLump0
        : IsGraded(id) ? GradedRecipe + id - OreIds.GradedLump0 : IsLate(id) ? LateRecipe + id - ItemIds.OreLump1
        : id == ItemIds.ChromiteLump ? FirstRecipe + Row : FirstRecipe + id - ItemIds.OreLump0;

    /// <summary>Das Pochwerk zerstößt sie ohne Zuschlag: so viele Brocken wie unter dem Hammer.</summary>
    internal static IEnumerable<MachineRecipe> StampRecipes() =>
        All.Select(id => new MachineRecipe(ContainerKind.StampMill, id, Chunks(id).Id, Chunks(id).Count, Draft.StampSeconds));
}
