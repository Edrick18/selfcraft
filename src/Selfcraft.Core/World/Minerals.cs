using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// In welcher Gestalt ein Erz im Gestein steckt. Sie folgt aus dem Wirtsgestein oder der Tiefe und ändert Bild, Namen und Brocken, nicht das Metall: Malachit
/// gibt Kupfer, Limonit und Magnetit geben Eisen, Weißbleierz gibt Blei (<see cref="Ores.ChunksLike"/>). <see cref="Common"/> ist Kupferkies, Zinnstein und
/// Hämatit (die alten Blöcke), dazu Bleiglanz und Pyrit.
/// </summary>
public enum OreVariant : byte { Common, Malachite, Limonite, Magnetite, Cerussite }

/// <summary>
/// Gruppe „Erze“: die Erze neben Kupfer, Zinn, Eisen und Steinkohle. Kennungen ab <see cref="BlockIds.MineralsFrom"/>: 0–11 Malachit,
/// Limonit und Magnetit in vier Güten (<see cref="OreGrade"/>), 12–15 Zinkblende, Wismutglanz, Braunkohle, Anthrazit, 16–21 lose Brocken, 22 Chromerz,
/// 23 Schwefelkruste, 24–35 Pyrit, Bleiglanz und Weißbleierz in vier Güten, 36–37 ihre losen Brocken.
/// </summary>
public static class Minerals
{
    public const ushort Malachite0 = BlockIds.MineralsFrom, Limonite0 = BlockIds.MineralsFrom + 4, Magnetite0 = BlockIds.MineralsFrom + 8;
    public const ushort ZincOre = BlockIds.MineralsFrom + 12, BismuthOre = BlockIds.MineralsFrom + 13, LigniteOre = BlockIds.MineralsFrom + 14,
        AnthraciteOre = BlockIds.MineralsFrom + 15;
    public const ushort LooseMalachite = BlockIds.MineralsFrom + 16, LooseLimonite = BlockIds.MineralsFrom + 17, LooseLignite = BlockIds.MineralsFrom + 18,
        LooseZinc = BlockIds.MineralsFrom + 19, LooseBismuth = BlockIds.MineralsFrom + 20, LooseMagnetite = BlockIds.MineralsFrom + 21;

    /// <summary>
    /// Chromerz (Chromit, Entscheidung des Nutzers vom 24.12.2026): das erste Erz, das erst die Stahlspitzhacke bricht. Daraus wird Edelstahl. Lose Brocken
    /// gibt es davon nicht, sonst käme man auch ohne Stahl daran.
    /// </summary>
    public const ushort ChromiteOre = BlockIds.MineralsFrom + 22;

    /// <summary>Stufe und Härte des Chromerzes: Stahl, und zäher als Magnetit und Golderz (vorläufig, Claude).</summary>
    public const int ChromiteTier = 5;
    public const float ChromiteHardness = 4.8f;

    /// <summary>Schwefel: gelbe Krusten an Höhlenwänden, wo Gase aus dem Gestein traten (Basalt und Andesit). Wie Salpeter gibt er seinen Stoff ohne Klumpen.</summary>
    public const ushort SulfurCrust = BlockIds.MineralsFrom + 23;

    /// <summary>
    /// Pyrit liegt im Schiefer bei der Kohle; seine Brocken geben im Feuer Schwefel. Bleiglanz und Weißbleierz geben beide Blei: das eine tief, das andere dort,
    /// wo das Lager bis unter das Gras reicht und verwittert ist. Je vier Güten; Bleiglanz kommt nur aus der Tiefe, darum gibt es keine losen Brocken davon.
    /// </summary>
    public const ushort Pyrite0 = BlockIds.MineralsFrom + 24, Galena0 = BlockIds.MineralsFrom + 28, Cerussite0 = BlockIds.MineralsFrom + 32,
        LoosePyrite = BlockIds.MineralsFrom + 36, LooseCerussite = BlockIds.MineralsFrom + 37;

    /// <summary>So viele Brocken gibt ein Block Zinkblende, Wismutglanz oder Chromerz mittlerer Güte (Vintage Story).</summary>
    public const int ZincLumps = 4, BismuthLumps = 4, ChromiteLumps = 4; // mittlere Güte; die anderen geben 3, 5 oder 7 (GradedOres)

    /// <summary>Magnetit und Limonit geben je Block so viele Brocken weniger als Hämatit derselben Güte (Vintage Story).</summary>
    public const int VariantNuggets = 1;

    // Kacheln der Gruppe: 0–15 und 23 Erz im grauen Stein, 16–22 Bruchflächen der Brocken, 24–54 jedes Erz ohne Gestein (Auflage, siehe Cover), 55–63 weitere
    // Bilder der Kohlen. Damit ist sie voll: Auflagen und Bruchfläche des Chromerzes liegen in freien Kacheln der Erzsuche (Prospecting.ChromiteTiles)
    public const int TileGraded0 = 0, TileZinc = 12, TileBismuth = 13, TileLignite = 14, TileAnthracite = 15;
    public const int TileMalachiteLump = 16, TileLimoniteLump = 17, TileLigniteLump = 18, TileZincLump = 19, TileBismuthLump = 20, TileAnthraciteLump = 21,
        TileMagnetiteLump = 22, TileChromite = 23, TileCover0 = 24;

    /// <summary>Kohlen im Flöz wechseln zwischen so vielen Seitenbildern; ab <see cref="TileSeam0"/> je Kohle die weiteren Seiten, dann die Ober- und Unterseite.</summary>
    public const int SeamSides = 3, TileSeam0 = 55;

    /// <summary>Chromerz liegt in Bändern wie die Kohle im Flöz: so viele Bilder für die Seiten, ebenso viele für oben und unten, dahinter die Bruchfläche der Brocken.</summary>
    public const int ChromiteSides = 3;

    // Zweite Seite Kacheln (Tile2): 0–11 Pyrit, Bleiglanz und Weißbleierz im grauen Stein, 12 Schwefelkruste, 13–15 Bruchflächen, ab 16 die Auflagen dazu,
    // zuletzt das Bleikorn in der Waschpfanne
    public const int Tile2Graded0 = 0, Tile2Sulfur = 12, Tile2PyriteLump = 13, Tile2GalenaLump = 14, Tile2CerussiteLump = 15, Tile2Cover0 = 16, Tile2LeadGrain = 40;

    /// <summary>Zinkblende, Wismutglanz und Chromerz arm, reich und ergiebig im grauen Stein (je drei, Content.GradedOres).</summary>
    public const int Tile2Graded1 = 41, Graded1Count = 9;

    private static readonly (string Key, string Name, float Hardness, int Tier)[] Graded =
        [("malachite", "Malachit", 2.8f, 2), ("limonite", "Limonit", 3.5f, 3), ("magnetite", "Magnetit", 4.2f, 3)];

    /// <summary>Pyrit und Weißbleierz brechen mit der Bronzespitzhacke wie Eisenerz (vorläufig, Claude), Bleiglanz wie in Vintage Story schon mit Kupfer.</summary>
    private static readonly (string Key, string Name, float Hardness, int Tier)[] Graded2 =
        [("pyrite", "Pyrit", 3.6f, 3), ("galena", "Bleiglanz", 2.8f, 2), ("cerussite", "Weißbleierz", 2.6f, 3)];

    private static readonly (string Key, string Name)[] Grades = [("poor", "Armer"), ("medium", ""), ("rich", "Reicher"), ("bountiful", "Ergiebiger")];

    /// <summary>„Armer Pyrit“, „Reiches Weißbleierz“: Güte und Name eines Erzes, das mittlere ohne Güte. Auch für Klumpen („Reicher Pyritklumpen“).</summary>
    internal static string InGrade(OreGrade grade, string name) =>
        (name.EndsWith("erz", StringComparison.Ordinal) && Grades[(int)grade].Name is { Length: > 0 } adjective ? adjective[..^1] + "s" : Grades[(int)grade].Name) + (grade == OreGrade.Medium ? "" : " ") + name;

    public static readonly ModernKind[] Kinds =
    [
        .. Enumerable.Range(0, 12).Select(i => Ore((ushort)(Malachite0 + i), (i % 4 == 1 ? "" : Grades[i % 4].Key + "_") + Graded[i / 4].Key + "_ore",
            (Grades[i % 4].Name + " " + Graded[i / 4].Name).Trim(), Graded[i / 4].Hardness, Graded[i / 4].Tier, TileGraded0 + i)),
        Ore(ZincOre, "zinc_ore", "Zinkblende (im Gestein)", 3.2f, 2, TileZinc),
        Ore(BismuthOre, "bismuth_ore", "Wismutglanz (im Gestein)", 3.0f, 2, TileBismuth),
        Ore(LigniteOre, "lignite_ore", "Braunkohle (im Gestein)", 1.6f, 2, TileLignite),
        Ore(AnthraciteOre, "anthracite_ore", "Anthrazit (im Gestein)", 3.0f, 3, TileAnthracite),
        Loose(LooseMalachite, "loose_malachite", "Loser Malachitbrocken", ItemIds.MalachiteChunk, TileMalachiteLump),
        Loose(LooseLimonite, "loose_limonite", "Loser Limonitbrocken", ItemIds.LimoniteChunk, TileLimoniteLump),
        Loose(LooseLignite, "loose_lignite", "Lose Braunkohle", ItemIds.Lignite, TileLigniteLump),
        Loose(LooseZinc, "loose_zinc", "Lose Zinkblende", ItemIds.Sphalerite, TileZincLump),
        Loose(LooseBismuth, "loose_bismuth", "Loser Wismutglanz", ItemIds.Bismuthinite, TileBismuthLump),
        Loose(LooseMagnetite, "loose_magnetite", "Loser Magnetitbrocken", ItemIds.MagnetiteChunk, TileMagnetiteLump),
        Ore(ChromiteOre, "chromite_ore", "Chromerz", ChromiteHardness, ChromiteTier, TileChromite),
        Ore(SulfurCrust, "sulfur_crust", "Schwefelkruste", 2.5f, 2, SecondTiles + Tile2Sulfur), // so fest wie Salpetergestein
        .. Enumerable.Range(0, 12).Select(i => Ore((ushort)(Pyrite0 + i), (i % 4 == 1 ? "" : Grades[i % 4].Key + "_") + Graded2[i / 4].Key + "_ore",
            InGrade((OreGrade)(i % 4), Graded2[i / 4].Name), Graded2[i / 4].Hardness, Graded2[i / 4].Tier, SecondTiles + Tile2Graded0 + i)),
        Loose(LoosePyrite, "loose_pyrite", "Loser Pyritbrocken", ItemIds.Pyrite, SecondTiles + Tile2PyriteLump),
        Loose(LooseCerussite, "loose_cerussite", "Loses Weißbleierz", ItemIds.Cerussite, SecondTiles + Tile2CerussiteLump),
    ];

    /// <summary>Brocken am Boden: mit der Hand aufzuheben, gibt genau ein Stück.</summary>
    private static ModernKind Loose(ushort first, string key, string name, ushort drop, int tile) => new(first, key, name)
    {
        Render = RenderKind.Pebble, Solid = false, Interactable = false, Hardness = 0.05f, Material = BlockMaterial.None, Tile = tile,
        Tune = (def, _) => def with { NeedsSupport = true, Drop = drop },
    };

    private static ModernKind Ore(ushort first, string key, string name, float hardness, int tier, int tile) => new(first, key, name)
    {
        Render = RenderKind.Opaque, Interactable = false, Hardness = hardness, Material = BlockMaterial.Stone, Tile = tile,
        Tune = (def, _) => def with { NeedsTool = true, MinTier = tier },
    };

    /// <summary>Kupfer, Eisen oder Blei in dieser Gestalt und Güte.</summary>
    public static ushort Block(OreVariant variant, OreGrade grade) =>
        (ushort)((variant == OreVariant.Cerussite ? Cerussite0 : Malachite0 + ((int)variant - 1) * 4) + (int)grade);

    /// <summary>Gestalt eines Erzblocks; auch für die alten Erze (<see cref="OreVariant.Common"/>).</summary>
    public static OreVariant VariantOf(ushort id) => id >= Malachite0 && id < ZincOre ? (OreVariant)((id - Malachite0) / 4 + 1)
        : id >= Cerussite0 && id < Cerussite0 + 4 ? OreVariant.Cerussite : OreVariant.Common;

    /// <summary>Braunkohle, Steinkohle oder Anthrazit im Gestein.</summary>
    public static bool IsCoal(ushort id) => id is BlockIds.CoalOre or LigniteOre or AnthraciteOre;

    /// <summary>Jedes Erz, das im Gestein steckt: mit und ohne Güte, die Kohlen, Salpeter und Phosphorit (Quarz-, Gold- und Salzgänge sind eigenes Gestein).</summary>
    public static bool IsOre(ushort id) => Ores.Of(id) is not null || IsCoal(id) || Content.GradedOres.BaseOf(id) is ZincOre or BismuthOre or ChromiteOre or SulfurCrust or BlockIds.SaltpeterOre or BlockIds.PhosphoriteOre;

    /// <summary>
    /// Alle Erzblöcke in der Reihenfolge ihrer Auflagen: Kupferkies, Zinnerz, Hämatit, Malachit, Limonit, Magnetit in je vier Güten, dann Salpeter,
    /// Phosphorit, Steinkohle, Zinkblende, Wismutglanz, Braunkohle, Anthrazit, Chromerz, danach Pyrit, Bleiglanz und Weißbleierz in vier Güten und die
    /// Schwefelkruste (die liegen auf der zweiten Seite Kacheln). Nur hinten anfügen.
    /// </summary>
    public static readonly ushort[] AllOres =
    [
        .. Enumerable.Range(0, 12).Select(i => Ores.Block(i / 4, (OreGrade)(i % 4))), .. Enumerable.Range(0, 12).Select(i => (ushort)(Malachite0 + i)),
        BlockIds.SaltpeterOre, BlockIds.PhosphoriteOre, BlockIds.CoalOre, ZincOre, BismuthOre, LigniteOre, AnthraciteOre, ChromiteOre,
        .. Enumerable.Range(0, 12).Select(i => (ushort)(Pyrite0 + i)), SulfurCrust,
        .. Enumerable.Range(Content.GradedOres.First, Graded1Count).Select(i => (ushort)i), // Zinkblende, Wismutglanz, Chromerz in anderer Güte
    ];

    /// <summary>So viele Erze in <see cref="AllOres"/> stehen bis einschließlich Chromerz; die Auflagen aller weiteren liegen auf der zweiten Seite.</summary>
    internal const int FirstPage = 32;

    /// <summary>Platz jedes Erzes in <see cref="AllOres"/>, ab 1. Keine Kachelnummern: Die brauchten schon beim Laden dieser Klasse die Blockliste, und die braucht wiederum sie.</summary>
    private static readonly byte[] CoverAt = BuildCovers();

    private static byte[] BuildCovers()
    {
        var all = new byte[ushort.MaxValue + 1];
        for (int i = 0; i < AllOres.Length; i++) all[AllOres[i]] = (byte)(i + 1);
        return all;
    }

    /// <summary>
    /// Auflage eines Erzblocks: das Erz auf durchsichtigem Grund. In der Welt liegt sie auf dem Gestein ringsum (<c>ChunkMesher.Minerals.cs</c>); in der Hand
    /// und im Fach zeigt der Block seine eigene Kachel mit grauem Stein. 0, wenn der Block kein Erz ist.
    /// </summary>
    public static int Cover(ushort id) => CoverAt[id] is not (> 0 and var at) ? 0
        : id == ChromiteOre ? ChromiteCover(false, 0) : at > FirstPage ? Tile2(Tile2Cover0 + at - 1 - FirstPage) : Tile(TileCover0 + at - 1);

    /// <summary>Auflage des Chromerzes: an den Seiten eine von <see cref="ChromiteSides"/> Abwandlungen, oben und unten (<paramref name="flat"/>) ohne Bänder.</summary>
    private static int ChromiteCover(bool flat, int pick) => Prospecting.TileOf(Prospecting.ChromiteTiles + (flat ? ChromiteSides : 0) + pick);

    /// <summary>Bruchfläche von Chromitbrocken und -klumpen.</summary>
    public static int ChromiteLumpTile => Prospecting.TileOf(Prospecting.ChromiteTiles + 2 * ChromiteSides);

    /// <summary>Liegt das Erz in Lagen, die von Block zu Block weiterlaufen (die Kohlen und das Chromerz)? Dann dreht der Flächenbau es nicht.</summary>
    public static bool IsLayered(ushort id) => IsCoal(id) || Content.GradedOres.BaseOf(id) == ChromiteOre;

    /// <summary>Die Kohlen in der Reihenfolge ihrer Flözkacheln.</summary>
    public static readonly ushort[] Coals = [BlockIds.CoalOre, LigniteOre, AnthraciteOre];

    /// <summary>
    /// Auflage eines Erzes in Lagen (<see cref="IsLayered"/>): an den Seiten eine von <see cref="SeamSides"/> Abwandlungen (<paramref name="pick"/>, die erste
    /// ist <see cref="Cover"/>), oben und unten (<paramref name="flat"/>) ein eigenes Bild ohne Zwischenlagen, beim Chromerz auch dort mehrere.
    /// </summary>
    public static int SeamCover(ushort coal, bool flat, int pick)
    {
        if (coal == ChromiteOre) return ChromiteCover(flat, pick);
        if (Content.GradedOres.BaseOf(coal) == ChromiteOre) return Cover(coal); // arm, reich und ergiebig: ein Bild für alle Seiten
        int first = Tile(TileSeam0) + System.Array.IndexOf(Coals, coal) * SeamSides;
        return flat ? first + SeamSides - 1 : pick == 0 ? Cover(coal) : first + pick - 1;
    }

    /// <summary>Ist diese Kachel eine Auflage (<see cref="Cover"/>, <see cref="SeamCover"/>)?</summary>
    public static bool IsCoverTile(int tile) => tile >= Tile(TileCover0) && tile < Tile(TileSeam0) + Coals.Length * SeamSides
        || tile >= ChromiteCover(false, 0) && tile < ChromiteLumpTile || tile >= Tile2(Tile2Cover0) && tile < Tile2(Tile2Cover0) + AllOres.Length - FirstPage
        || StuffParts.IsCover(tile); // Harz auf der Rinde

    /// <summary>Zeigt diese Kachel ein Erz im grauen Stein?</summary>
    public static bool IsOreTile(int tile) => tile >= Tile(TileGraded0) && tile <= Tile(TileAnthracite) || tile == Tile(TileChromite)
        || tile >= Tile2(Tile2Graded0) && tile <= Tile2(Tile2Sulfur) || tile >= Tile2(Tile2Graded1) && tile < Tile2(Tile2Graded1) + Graded1Count;

    /// <summary>Loser Brocken dieser Gruppe am Boden?</summary>
    public static bool IsLoose(ushort id) => id is >= LooseMalachite and <= LooseMagnetite or LoosePyrite or LooseCerussite;

    /// <summary>Der Erzblock, von dem ein loser Brocken stammt (auch die alten); 0, wenn es keiner ist. Marker und Texte nennen das Lager, nicht den Brocken.</summary>
    public static ushort OreOfLoose(ushort id) => id switch
    {
        BlockIds.LooseCopper => BlockIds.CopperOre,
        BlockIds.LooseTin => BlockIds.TinOre,
        BlockIds.LooseIron => BlockIds.IronOre,
        LooseMalachite => Block(OreVariant.Malachite, OreGrade.Medium),
        LooseLimonite => Block(OreVariant.Limonite, OreGrade.Medium),
        LooseMagnetite => Block(OreVariant.Magnetite, OreGrade.Medium),
        LooseLignite => LigniteOre,
        LooseZinc => ZincOre,
        LooseBismuth => BismuthOre,
        LoosePyrite => Ores.Block(Ores.Pyrite, OreGrade.Medium),
        LooseCerussite => Block(OreVariant.Cerussite, OreGrade.Medium),
        _ => 0,
    };

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Minerals, k);

    /// <summary>
    /// Zweite Seite (0–63): die Kacheln der nächsten Gruppe, des Flusswassers. Das zeigt die Wasserkachel und braucht keine eigenen; ebenso gehören seine
    /// Nummern für Gegenstände den Erzen (<see cref="Modern.GroupOf"/>).
    /// </summary>
    internal static int Tile2(int k) => Tile(SecondTiles + k);

    private const int SecondTiles = ((int)ModernGroup.Streams - (int)ModernGroup.Minerals) * Modern.GroupTiles;
}
