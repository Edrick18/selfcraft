using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Chemistry (7): Chromleder und Chemie, Borax und Alaun, Häute salzen. Vorbild Vintage Story 1.22.7. Kennungen in <see cref="ChemistryItems"/>
/// und <see cref="ChemistryBlocks"/>; Kochtopf in <see cref="ChemistryPot"/>, Lagerstätten in <c>TerrainGenerator.Chemistry.cs</c>.
/// </summary>
public sealed class ChemistryPack : ContentPack
{
    public override ContentId Id => ContentId.Chemistry;

    public const int SaltRecipe = 11400, OilRecipe = 11401, WhiteRecipe = 11420, SturdySaddlebagRecipe = 11430;

    // ---------------- Kacheln ----------------

    public override int TileCount => ChemistryTiles.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ChemistryTiles.Texel(index, x, y);

    // ---------------- Gegenstände und Blöcke ----------------

    public override IEnumerable<ItemDef> Items() => ChemistryItems.Defs(k => FirstTile + k);

    public override IEnumerable<BlockDef> Blocks()
    {
        yield return Rock(ChemistryBlocks.BoraxOre, "borax_ore", "Boraxgestein", ChemistryTiles.BoraxOre, 3.0f, 3);
        yield return Rock(ChemistryBlocks.AlumOre, "alum_ore", "Alaungestein", ChemistryTiles.AlumOre, 2.5f, 2);
        yield return Pebble(ChemistryBlocks.LooseBorax, "loose_borax", "Loser Boraxbrocken", ChemistryTiles.BoraxLump, ChemistryItems.Borax);
        yield return Pebble(ChemistryBlocks.LooseAlum, "loose_alum", "Loser Alaunbrocken", ChemistryTiles.AlumLump, ChemistryItems.Alum);
    }

    /// <summary>Gestein mit Brocken: nur mit der Spitzhacke der Stufe, was herausfällt, sagt <c>BlockDrops</c>.</summary>
    private BlockDef Rock(ushort id, string key, string name, int tile, float hardness, int tier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, BlockIds.Air, FirstTile + tile, FirstTile + tile, FirstTile + tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = tier };

    /// <summary>Loser Brocken am Boden: mit der Hand aufzuheben, gibt genau ein Stück.</summary>
    private BlockDef Pebble(ushort id, string key, string name, int tile, ushort drop) =>
        new(id, key, name, RenderKind.Pebble, false, 0.05f, drop, FirstTile + tile, FirstTile + tile, FirstTile + tile) { NeedsSupport = true };

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.ChemistryForm(id, FirstTile);

    // ---------------- Rezepte und Stapel ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        yield return new Recipe(SaltRecipe, new ItemStack(ChemistryItems.SaltedHide, 1), [ItemIds.Salt, ItemIds.Hide]) { Exact = true };
        // Ein Fett reicht für bis zu vier Häute; liegt genug da, nimmt das Raster so viele wie möglich
        int number = OilRecipe;
        foreach (ushort hide in (ushort[])[ItemIds.Hide, ChemistryItems.SaltedHide])
            for (int count = 4; count >= 1; count--)
                yield return new Recipe(number++, new ItemStack(ChemistryItems.OiledHide, count), [ItemIds.RenderedFat, hide])
                    { Shape = "##", Amounts = [1, count], Exact = true, ByAmount = true };
        // Weiße Farbe aus Borax (dort färbt Borax weiß)
        yield return new Recipe(WhiteRecipe, new ItemStack(ItemIds.DyeOf(Dye.White), DyeItems.PerPigment),
            [ChemistryItems.BoraxPowder, ChemistryItems.BoraxPowder, global::Selfcraft.Core.Items.Recipes.AnyClay]);
        // Feste Satteltaschen: die Lage der einfachen, mit robustem Leder; Nägel aus jedem Metall (ein Rezept je Metall fände sich nicht selbst)
        ushort l = ChemistryItems.SturdyLeather, n = global::Selfcraft.Core.Items.Recipes.AnyNails;
        yield return new Recipe(SturdySaddlebagRecipe, new ItemStack(ChemistryItems.SturdySaddlebags, 1), [l, n, l, l, l, l, l, n, l])
            { Shape = "###/###/###", Amounts = [2, 2, 2, 5, 5, 5, 2, 2, 2] };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (32, [ChemistryItems.ChromeHide, ChemistryItems.SaltedHide, ChemistryItems.OiledHide, ChemistryItems.Pelt]),
        (1, [ChemistryItems.SturdySaddlebags]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        ChemistryItems.SturdyLeather, ChemistryItems.SulfurPowder, ChemistryItems.CrushedChromite, ChemistryItems.Borax, ChemistryItems.BoraxPowder,
        ChemistryItems.Alum, ChemistryItems.CrushedAlum,
    ];

    /// <summary>Gesalzen hält die Haut wie in Vintage Story; gefettet trocknet sie in zwei Tagen zum Pelz (<c>Farming.LeftWhenSpoiled</c>).</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        ChemistryItems.SaltedHide => (2000, 592, 1),
        ChemistryItems.OiledHide => (48, 0, 0),
        _ => null,
    };

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id) => id switch
    {
        ChemistryItems.SturdyLeather => "Im Kochtopf aus chromgegerbten Häuten und Bienenwachs, je eines zu eins",
        ChemistryItems.ChromeHide => "Geschabte Häute im Kochtopf mit Chromsulfat beizen, je Haut ein Liter",
        ChemistryItems.SaltedHide => "Ein Rohfell mit Salz im Raster. So hält die Haut gut hundert Tage, bis sie verdirbt",
        ChemistryItems.OiledHide => "Rohe oder gesalzene Häute mit ausgelassenem Fett im Raster: ein Stück für bis zu vier. In zwei Tagen trocknet daraus Pelz",
        ChemistryItems.Pelt => "Gefettetes Rohfell zwei Tage liegen lassen, in der Truhe genügt. Ein Pelz verdirbt nie",
        ChemistryItems.SulfurPowder => "Schwefel in der Mühle oder im Pochwerk mahlen, je Stück zwei",
        ChemistryItems.CrushedChromite => "Chromitbrocken im Pochwerk zerstoßen",
        ChemistryItems.Borax => "Boraxgestein abbauen (Bronzespitzhacke): dünne Scheiben in Ton-, Sand-, Kalk- und Schieferschichten, auf Meereshöhe und bis halb so hoch darunter; liegen sie nicht zu tief, zeigen lose Brocken am Boden sie an",
        ChemistryItems.Alum => "Alaungestein abbauen (Kupferspitzhacke): selten, dicht unter der Oberfläche der Wüste und der Savanne, im Schichtgestein; lose Brocken am Boden zeigen es an",
        ChemistryItems.BoraxPowder => "Boraxbrocken in der Mühle oder im Pochwerk mahlen, je Stück zwei",
        ChemistryItems.CrushedAlum => "Alaunbrocken im Pochwerk zerstoßen",
        ChemistryItems.SturdySaddlebags => "Hängt man mit Rechtsklick an einen gesattelten Hirsch: 20 Stapel reisen mit",
        // das Gestein selbst: dieselbe Auskunft wie zum Brocken
        ChemistryBlocks.BoraxOre => Source(ChemistryItems.Borax),
        ChemistryBlocks.AlumOre => Source(ChemistryItems.Alum),
        _ => null,
    };

    public override bool Explains(ushort id) => id is ChemistryItems.SturdySaddlebags or ChemistryItems.Pelt or ChemistryBlocks.BoraxOre or ChemistryBlocks.AlumOre;

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.Hide => "Roh verdirbt es nach sechs Tagen. Mit Salz im Raster hält es, mit ausgelassenem Fett wird es zum Pelz. In Kalkwasser oder Boraxlösung legen (2 l je Haut) zum Gerben",
        ItemIds.Salt => "Mit einem Rohfell im Raster: gesalzen verdirbt die Haut erst nach Monaten",
        ItemIds.RenderedFat => "Fettet rohe und gesalzene Häute ein, daraus wird Pelz",
        ItemIds.Beeswax => "Im Kochtopf mit chromgegerbten Häuten: robustes Leder",
        ItemIds.Sulfur => "Gemahlen ist es Schwefelpulver für Schwefelsäure",
        ItemIds.Saltpeter => "Mit Schwefelpulver und Wasser im Kochtopf: Schwefelsäure",
        ItemIds.Chromite => "Im Pochwerk zerstoßen für Chromsulfat",
        ItemIds.ScrapedHide => "Statt in Brühe auch mit Chromsulfat im Kochtopf: Chromgerbung",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages() => ChemistryPages.All();
}
