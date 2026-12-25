using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Klumpen: Jeder Erzblock eines Metalls und Pyrit gibt genau einen, je Sorte und Güte einen eigenen Gegenstand (3407–3432, 3434, 3438–3449). Er ist so groß
/// wie das Erz ergiebig und schmilzt nirgends; erst der Hammer auf hartem Boden oder das Pochwerk machen daraus Brocken, und die sind überall gleich viel wert.
/// Reihenfolge der Kennungen: Kupferkies, Zinnstein, Hämatit, Malachit, Limonit, Magnetit in je vier Güten, dann Zinkblende, Wismutglanz und Chromit ohne
/// Güten, dann Pyrit, Bleiglanz und Weißbleierz wieder in je vier.
/// </summary>
public static class OreLumps
{
    /// <summary>Die ersten Sorten mit vier Güten, die drei ohne Güten dahinter, noch drei mit Güten, und wie viele Sorten und Klumpen es zusammen gibt.</summary>
    public const int Sorts = 6, ZincSort = Sorts, BismuthSort = Sorts + 1, ChromiteSort = Sorts + 2, PyriteSort = Sorts + 3, GalenaSort = Sorts + 4, CerussiteSort = Sorts + 5,
        AllSorts = Sorts + 6, Count = Sorts * 4 + 3 + LateRow;

    /// <summary>So viele Klumpen liegen ab <see cref="ItemIds.OreLump0"/> und ab <see cref="ItemIds.OreLump1"/> lückenlos hintereinander.</summary>
    private const int Row = Sorts * 4 + 2, LateRow = 3 * 4;

    /// <summary>Rezeptnummer des ersten Klumpens (2700–2726) und des ersten von Pyrit und Blei (3250–3261).</summary>
    private const ushort FirstRecipe = 2700, LateRecipe = 3250;

    private static readonly (string Key, string Name)[] SortNames =
        [("chalcopyrite", "Kupferkies"), ("cassiterite", "Zinnstein"), ("hematite", "Hämatit"), ("malachite", "Malachit"), ("limonite", "Limonit"), ("magnetite", "Magnetit"),
            ("sphalerite", "Zinkblende"), ("bismuthinite", "Wismutglanz"), ("chromite", "Chromit"), ("pyrite", "Pyrit"), ("galena", "Bleiglanz"), ("cerussite", "Weißbleierz")];

    public static bool Is(ushort id) => id >= ItemIds.OreLump0 && id < ItemIds.OreLump0 + Row || id == ItemIds.ChromiteLump || IsLate(id);

    private static bool IsLate(ushort id) => id >= ItemIds.OreLump1 && id < ItemIds.OreLump1 + LateRow;

    public static IEnumerable<ushort> All => Enumerable.Range(ItemIds.OreLump0, Row).Append(ItemIds.ChromiteLump).Concat(Enumerable.Range(ItemIds.OreLump1, LateRow)).Select(i => (ushort)i);

    /// <summary>Gibt es diese Sorte in vier Güten?</summary>
    public static bool HasGrades(int sort) => sort is < Sorts or >= PyriteSort;

    /// <summary>Der Klumpen dieser Sorte in dieser Güte (ohne Güten: der eine).</summary>
    public static ushort Of(int sort, OreGrade grade) => sort switch
    {
        ZincSort => ItemIds.ZincLump,
        BismuthSort => ItemIds.BismuthLump,
        ChromiteSort => ItemIds.ChromiteLump,
        >= PyriteSort => (ushort)(ItemIds.OreLump1 + (sort - PyriteSort) * 4 + (int)grade),
        _ => (ushort)(ItemIds.OreLump0 + sort * 4 + (int)grade),
    };

    /// <summary>Der Klumpen dieses Erzblocks, 0, wenn er keinen gibt (Kohle, Salpeter, Phosphorit, Gestein).</summary>
    public static ushort Of(ushort block) => block switch
    {
        Minerals.ZincOre => ItemIds.ZincLump,
        Minerals.BismuthOre => ItemIds.BismuthLump,
        Minerals.ChromiteOre => ItemIds.ChromiteLump,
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
        _ => (id - ItemIds.OreLump0) / 4,
    };

    /// <summary>Güte des Klumpens; Zinkblende, Wismutglanz und Chromit haben keine und sind mittelgroß.</summary>
    public static OreGrade GradeOf(ushort id) => !HasGrades(SortOf(id)) ? OreGrade.Medium : (OreGrade)((id - (IsLate(id) ? ItemIds.OreLump1 : ItemIds.OreLump0)) % 4);

    /// <summary>Derselbe Klumpen in einer anderen Güte (ohne Güten: er selbst).</summary>
    public static ushort InGrade(ushort id, OreGrade grade) => Of(SortOf(id), grade);

    /// <summary>Der Erzblock, aus dem er stammt.</summary>
    public static ushort BlockOf(ushort id) => SortOf(id) switch
    {
        ZincSort => Minerals.ZincOre,
        BismuthSort => Minerals.BismuthOre,
        ChromiteSort => Minerals.ChromiteOre,
        PyriteSort => Ores.Block(Ores.Pyrite, GradeOf(id)),
        GalenaSort => Ores.Block(Ores.Lead, GradeOf(id)),
        CerussiteSort => Minerals.Block(OreVariant.Cerussite, GradeOf(id)),
        var sort and < 3 => Ores.Block(sort, GradeOf(id)),
        var sort => Minerals.Block((OreVariant)(sort - 2), GradeOf(id)),
    };

    /// <summary>Welcher Brocken daraus wird, und wie viele: gleich viel, ob Hammer oder Pochwerk.</summary>
    public static ItemStack Chunks(ushort id) => id switch
    {
        ItemIds.ZincLump => new(ItemIds.Sphalerite, Minerals.LumpsPerBlock),
        ItemIds.BismuthLump => new(ItemIds.Bismuthinite, Minerals.LumpsPerBlock),
        ItemIds.ChromiteLump => new(ItemIds.Chromite, Minerals.LumpsPerBlock),
        _ => new(Ores.Chunk(BlockOf(id)), Ores.Nuggets(BlockOf(id))),
    };

    /// <summary>
    /// Was darin steckt, für die Kurzinfo: „25 Einheiten Kupfer“. Auch für Kristallerz; leer für alles andere. Beim Pyrit steht dort, wie
    /// viel Schwefel er gibt.
    /// </summary>
    public static string Content(ushort id) => !Is(id) ? CrystalOres.KindOf(id) is var (kind, grade) ? $"{CrystalOres.Units(kind, grade)} Einheiten {kind switch { 0 => "Kupfer", 1 => "Zinn", _ => "Eisen" }}" : ""
        : SortOf(id) == PyriteSort ? $"{Chunks(id).Count / (double)Casting.PyritePerSulfur:0.#} Schwefel" : $"{Chunks(id).Count * Casting.UnitsPerNugget} Einheiten {MetalOf(SortOf(id))}";

    private static string MetalOf(int sort) => sort switch
    {
        0 or 3 => "Kupfer",
        1 => "Zinn",
        ZincSort => "Zink",
        BismuthSort => "Wismut",
        ChromiteSort => "Chrom",
        GalenaSort or CerussiteSort => "Blei",
        _ => "Eisen",
    };

    /// <summary>Gehört das Stück zu einer Güte, für die in Listen die mittlere steht (Klumpen und Kristallerz)?</summary>
    public static bool IsOtherGrade(ushort id) => Is(id) && GradeOf(id) != OreGrade.Medium || CrystalOres.KindOf(id) is { Grade: not OreGrade.Medium };

    /// <summary>Name mit Güte, geschrieben wie bei den Erzblöcken: „Reicher Malachitklumpen“.</summary>
    internal static IEnumerable<ItemDef> Defs() => All.Select(id =>
    {
        var (sort, grade) = (SortNames[SortOf(id)], GradeOf(id));
        return new ItemDef(id, $"{sort.Key}_lump{(grade == OreGrade.Medium ? "" : "_" + grade.ToString().ToLowerInvariant())}", Minerals.InGrade(grade, sort.Name + "klumpen"), Modern.IconTile(id));
    });

    /// <summary>
    /// Unter dieser Rezeptnummer zerschlägt ihn ein Fertiger. Der Spieler tut es am Boden mit dem Hammer (<see cref="GroundWork"/>), jeder Schlägel reicht; im
    /// Raster gibt es das Rezept nicht mehr.
    /// </summary>
    public static int RecipeOf(ushort id) => IsLate(id) ? LateRecipe + id - ItemIds.OreLump1 : id == ItemIds.ChromiteLump ? FirstRecipe + Row : FirstRecipe + id - ItemIds.OreLump0;

    /// <summary>Das Pochwerk zerstößt sie ohne Zuschlag: so viele Brocken wie unter dem Hammer.</summary>
    internal static IEnumerable<MachineRecipe> StampRecipes() =>
        All.Select(id => new MachineRecipe(ContainerKind.StampMill, id, Chunks(id).Id, Chunks(id).Count, Draft.StampSeconds));
}
