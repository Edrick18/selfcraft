using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Wildlife (2): Fuchs, Waschbär, Hyäne, Gazelle und Wapiti (<see cref="NewAnimals"/>). Die Arten hängen an den gemeinsamen Tabellen (Arten, Nachwuchs,
/// Wesen, Vorkommen, Fallen); hier stehen ihre Artikel im Lexikon und die Pelze von Panda- und Sonnenbär mit ihrer Fellrüstung (Vintage Story: armor-hide.json),
/// dazu die Schmetterlinge (<see cref="Butterflies"/>) und der Kescher.
/// </summary>
public sealed partial class WildlifePack : ContentPack
{
    public override ContentId Id => ContentId.Wildlife;

    private static (ushort Pelt, ushort Piece, ArmorStuff Stuff, string Key, string Name, int Tile)[] Bears =>
    [
        (ItemIds.PandaPelt, ItemIds.PandaPiece, ArmorStuff.PandaBear, "panda_bear", "Pandabär", F.PandaPelt),
        (ItemIds.SunBearPelt, ItemIds.SunBearPiece, ArmorStuff.SunBear, "sun_bear", "Sonnenbär", F.SunPelt),
    ];

    public override IEnumerable<ItemDef> Items()
    {
        foreach (var bear in Bears)
        {
            yield return new ItemDef(bear.Pelt, bear.Key + "_pelt", bear.Name + "enpelz", F.Tile(bear.Tile));
            yield return new ItemDef(bear.Piece, bear.Key + "_piece", bear.Name + "enfellstück", F.Tile(bear.Tile));
        }
        foreach (var def in ArmorParts.PartDefs(i => ArmorParts.IdAt(i) is >= ItemIds.PandaArmor and < ItemIds.PandaArmor + 16)) yield return def;
        yield return new ItemDef(ItemIds.ButterflyNet, "butterfly_net", "Kescher", FirstTile + Butterflies.All.Length + ButterflyTextures.NetIcon,
            Tool: new ToolInfo(ToolKind.None, 1, Butterflies.NetDurability, ItemRegistry.FistDamage));
        for (int i = 0; i < Butterflies.All.Length; i++)
            yield return new ItemDef(Butterflies.ItemOf(i), "butterfly_" + Butterflies.All[i].Key, Butterflies.All[i].Name, FirstTile + i);
    }

    public override int TileCount => ButterflyTextures.Count + MonsterLoot.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) =>
        index < ButterflyTextures.Count ? ButterflyTextures.Texel(index, x, y) : MonsterLootTextures.Texel(index - ButterflyTextures.Count, x, y);

    // die gefangenen Falter als Präparat; der Kescher ist ein Werkzeug und hat seinen Körper bei denen (Models.Tools.cs)
    public override IReadOnlyList<Meshing.ModelBox>? ItemForm(ushort id) => Butterflies.SpeciesOf(id) is { } species ? Meshing.Models.ButterflySpecimen(species, FirstTile)
        : MonsterLoot.IsItem(id) ? Meshing.Models.LootForm(id) : null;

    public override void Tick(GameServer server) => server.TickWildlife();

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(8, [ItemIds.PandaPelt, ItemIds.SunBearPelt]), (16, [MonsterLoot.MudCoat, MonsterLoot.GrowthBrew, MonsterLoot.GillBag, MonsterLoot.LureUrn]),
        (8, [.. MonsterLoot.Kinds.Select(MonsterLoot.TrophyOf)])];

    public override IEnumerable<ushort> WholeStacks() => [ItemIds.PandaPiece, ItemIds.SunBearPiece, .. Butterflies.All.Select((_, i) => Butterflies.ItemOf(i)),
        .. Enumerable.Range(MonsterLoot.Slime, MonsterLoot.Glaze - MonsterLoot.Slime + 1).Select(i => (ushort)i), MonsterLoot.Caltrops, MonsterLoot.BoundSand];

    public override IEnumerable<Recipe> Recipes()
    {
        int n = FirstRecipe;
        foreach (var bear in Bears)
            yield return new Recipe(n++, new ItemStack(bear.Piece, ClothingPack.PiecesPerPelt), [bear.Pelt], ToolKind.Knife) { Shape = "T#" };
        n = FirstRecipe + 10;
        foreach (var bear in Bears)
        {
            foreach (var r in ClothingPack.PeltRecipes(n, bear.Stuff, bear.Piece)) yield return r;
            n += 10;
        }
        // Kescher (Vintage Story: butterflynet.json): Kupfernägel, Stoff und zwei Stöcke schräg
        yield return new Recipe(n, new ItemStack(ItemIds.ButterflyNet, 1), [Nails.Of(Metal.Copper), ItemIds.Linen, ItemIds.Stick, ItemIds.Stick]) { Shape = "_##/_#_/#__" };
    }

    public override string? Source(ushort id) => id switch
    {
        ItemIds.PandaPelt => "Beim Zerlegen eines erlegten Pandabären (mit dem Messer am Kadaver)",
        ItemIds.SunBearPelt => "Beim Zerlegen eines erlegten Sonnenbären (mit dem Messer am Kadaver)",
        ItemIds.PandaPiece or ItemIds.SunBearPiece => "Aus einem Bärenpelz mit dem Messer zugeschnitten; daraus werden Rüstungsteile",
        ItemIds.ButterflyNet => "Fängt Schmetterlinge: mit der linken Maustaste nach einem Falter schlagen",
        _ => Butterflies.SpeciesOf(id) is { } species ? $"Mit dem Kescher gefangen; fliegt tagsüber um Blumen und hohes Gras: {Butterflies.All[species].Home}" : MonsterLoot.Source(id),
    };

    public override bool Explains(ushort id) => id is ItemIds.PandaPiece or ItemIds.SunBearPiece or ItemIds.ButterflyNet || Butterflies.SpeciesOf(id) is not null
        || MonsterLoot.IsItem(id) || MonsterLoot.IsBlock(id);

    public override IEnumerable<Selfcraft.Core.Help.LexiconPage> Pages() => WildlifePages.All();
}
