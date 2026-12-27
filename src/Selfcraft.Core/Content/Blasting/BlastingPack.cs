using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Sprengen (Vintage Story): Sprengpulver, Erz-, Gesteins- und Schrottbombe.</summary>
public sealed class BlastingPack : ContentPack
{
    public override ContentId Id => ContentId.Blasting;

    public override int TileCount => BombForms.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => BombForms.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items()
    {
        yield return new ItemDef(Bombs.Powder, "blasting_powder", "Sprengpulver", FirstTile + BombForms.PowderIcon);
        yield return new ItemDef(Bombs.IronOxide, "iron_oxide", "Eisenoxidpulver", FirstTile + BombForms.OxideIcon);
    }

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) =>
        id == Bombs.Powder ? BombForms.Heap(FirstTile + BombForms.PowderIcon) : id == Bombs.IronOxide ? BombForms.Heap(FirstTile + BombForms.OxideIcon) : null;

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var kind in Bombs.All)
        {
            int tile = FirstTile + BombForms.ClothOre + (int)kind;
            var box = ((byte)4, (byte)0, (byte)4, (byte)12, (byte)12, (byte)12);
            yield return new BlockDef(Bombs.Block(kind), Bombs.Key(kind), Bombs.Name(kind), RenderKind.Model, false, 0.4f, Bombs.Block(kind), tile, tile, tile)
            { NeedsSupport = true, Box = box };
            // die brennende steht nur in der Welt: unzerstörbar, sie knallt von selbst
            yield return new BlockDef(Bombs.Lit(kind), Bombs.Key(kind) + "_lit", Bombs.Name(kind) + " (brennt)", RenderKind.Model, false, -1, BlockIds.Air, tile, tile, tile)
            { Box = box, LightEmission = 7 };
        }
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) =>
        Bombs.Of(id) is { } kind ? BombForms.Bomb(kind, Bombs.IsLit(id), FirstTile) : null;

    public override IEnumerable<Recipe> Recipes()
    {
        ushort powder = Bombs.Powder, oxide = Bombs.IronOxide;
        const ushort cord = ItemIds.Cordage, linen = ItemIds.Linen;
        yield return new Recipe(FirstRecipe, new ItemStack(powder, 6), [ItemIds.Saltpeter, ItemIds.Sulfur, ItemIds.Coal]) { Shape = "###", Amounts = [4, 2, 1] };
        yield return new Recipe(FirstRecipe + 1, new ItemStack(Bombs.Block(BombKind.Ore), 8), [cord, powder, linen]) { Shape = "#/#/#", Amounts = [1, 4, 1] };
        yield return new Recipe(FirstRecipe + 2, new ItemStack(Bombs.Block(BombKind.Stone), 8), [cord, powder, oxide, linen]) { Shape = "##/##", Amounts = [1, 4, 8, 1] };
        yield return new Recipe(FirstRecipe + 3, new ItemStack(Bombs.Block(BombKind.Scrap), 8), [cord, global::Selfcraft.Core.Items.Recipes.AnyNails, powder, oxide, linen])
        { Shape = "_#_/###/_#_", Amounts = [1, 4, 4, 8, 1] };
    }

    public override IEnumerable<ushort> WholeStacks() =>
        [Bombs.Powder, Bombs.IronOxide, .. Bombs.All.Select(Bombs.Block), .. Bombs.All.Select(Bombs.Lit)];

    public override string? Source(ushort id) =>
        id == Bombs.Powder ? "Aus Salpeter, Schwefel und Steinkohle: der Grundstoff aller Bomben"
        : id == Bombs.IronOxide ? "Eisenerzbrocken in der Mühle oder im Pochwerk mahlen; für Gesteins- und Schrottbomben"
        : Bombs.Unlit(id) switch
        {
            BombKind.Ore => "Hinstellen und mit Fackel oder Feuerbohrer zünden: holt Erz und Kristalle aus dem Fels, lässt das übrige Gestein fast stehen",
            BombKind.Stone => "Hinstellen und mit Fackel oder Feuerbohrer zünden: räumt alles im Umkreis, dabei geht das meiste Erz verloren",
            BombKind.Scrap => "Hinstellen und mit Fackel oder Feuerbohrer zünden: verletzt Lebewesen weit im Umkreis, Blöcke bleiben ganz",
            _ => null,
        };

    public override bool Explains(ushort id) => Bombs.Unlit(id) is not null || id == Bombs.Powder || id == Bombs.IronOxide;

    public override IEnumerable<LexiconPage> Pages() => BlastingPages.All();

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        FuseMsg.Number => FuseMsg.Read(r),
        BoomMsg.Number => BoomMsg.Read(r),
        _ => null,
    };

    public override void Tick(GameServer server) => server.TickBombs();

    public override JsonNode? SaveWorld(GameServer server) => server.SaveBombs();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadBombs(data);
}
