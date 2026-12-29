using System.Collections.Generic;
using System.IO;
using System.Linq;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bauen und Deko (Vintage Story): Baustoffe und Schmuck. Jeder Teil hat seine eigene partial-Datei (<c>DecoPack.Stone.cs</c> und so fort),
/// diese Datei sammelt sie nur ein.
/// </summary>
public sealed partial class DecoPack : ContentPack
{
    public override ContentId Id => ContentId.Deco;

    public override int TileCount => StoneTileCount + GlazeTileCount + TrophyTileCount + ShelfTileCount + RoofTileCount + DaubTileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index < StoneTileCount) return StoneTexel(index, x, y);
        index -= StoneTileCount;
        if (index < GlazeTileCount) return GlazeTexel(index, x, y);
        index -= GlazeTileCount;
        if (index < TrophyTileCount) return TrophyTexel(index, x, y);
        index -= TrophyTileCount;
        if (index < ShelfTileCount) return ShelfTexel(index, x, y);
        index -= ShelfTileCount;
        if (index < RoofTileCount) return TextureAtlas.DecoRoofTexel(index, x, y);
        index -= RoofTileCount;
        if (index < DaubTileCount) return TextureAtlas.DecoDaubTexel(index, x, y);
        return default;
    }

    public override IEnumerable<ItemDef> Items() => [.. StoneItems(), .. GlazeItems(), .. TrophyItems(), .. ShelfItems(), .. RoofItems()];

    public override IEnumerable<BlockDef> Blocks() => [.. StoneBlocks(), .. GlazeBlocks(), .. TrophyBlocks(), .. TrophyHayBlocks(), .. TrophyFigureBlocks(), .. ShelfBlocks(), .. DaubBlocks()];

    public override IEnumerable<Recipe> Recipes() => [.. StoneRecipes(), .. GlazeRecipes(), .. TrophyRecipes(), .. ShelfRecipes(), .. BrickRecipes(), .. DaubRecipes()];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [.. StoneStackRows(), .. GlazeStackRows(), .. TrophyStackRows(), .. ShelfStackRows()];

    public override IEnumerable<ushort> WholeStacks() => [.. GlazeWholeStacks(), .. TrophyWholeStacks(), .. ShelfWholeStacks(), .. DecoRoofIds.All];

    public override void Tick(GameServer server) => server.TrophyTick();

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => TrophyReadMessage(kind, r);

    public override void Apply(GameClient client, ContentMsg msg) => TrophyApply(client, msg);

    public override IEnumerable<LexiconPage> Pages() => [.. StonePages(), .. GlazePages(), .. TrophyPages(), .. ShelfPages(), .. DaubPages()];

    public override string? Source(ushort id) => StoneSource(id) ?? GlazeSource(id) ?? TrophySource(id) ?? ShelfSource(id) ?? RoofSource(id) ?? DaubSource(id);

    public override string? Uses(ushort id) => StoneUses(id) ?? GlazeUses(id) ?? TrophyUses(id) ?? ShelfUses(id);

    /// <summary>Was nur Händler, alte Gefäße und der Waschsand bringen: Die Texte sind ganze Sätze und stehen ohne „Fundort:“.</summary>
    public override bool Explains(ushort id) =>
        GlazeIds.IsTileItem(id) && !GlazeIds.IsRawTile(id) || id is GlazeIds.TileCentre or GlazeIds.TileCircle || GlazeIds.TraderGlasses.Contains(id) || DecoJewels.Is(id) || DecoBlankets.Is(id) || DecoRoofIds.IsItem(id) || id == DecoDaubIds.Of(DaubColor.Blue) || id == DecoDaubIds.Of(DaubColor.Pink);

    public override IEnumerable<ProcessRecipe> Processes() => [.. GlazeProcesses(), .. RoofProcesses()];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => StoneItemForm(id) ?? GlazeItemForm(id) ?? TrophyItemForm(id) ?? ShelfItemForm(id) ?? RoofItemForm(id);

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => StoneBlockModel(id) ?? GlazeBlockModel(id) ?? TrophyBlockModel(id) ?? ShelfBlockModel(id);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) =>
        StoneUseBlock(server, player, pos, block, sneak) || GlazeUseBlock(server, player, pos, block, sneak) || TrophyUseBlock(server, player, pos, block, sneak) || ShelfUseBlock(server, player, pos, block, sneak);
}
