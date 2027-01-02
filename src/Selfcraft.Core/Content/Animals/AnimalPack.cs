using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Paket Animals (Tiere und Boote): Pflege der Tiere, Geweihe, das Segelboot mit freien Stellplätzen. Kennungen in <see cref="AnimalIds"/>, das Verhalten in den
/// Dateien GameServer.*.cs dieses Ordners.
/// </summary>
public sealed partial class AnimalPack : ContentPack
{
    public override ContentId Id => ContentId.Animals;

    public override ushort FirstItem => AnimalIds.FirstItem;
    public override ushort FirstBlock => AnimalIds.FirstBlock;
    public override int FirstRecipe => AnimalIds.FirstRecipe;
    public override int FirstProbe => AnimalIds.FirstProbe;
    public override int ItemSpan => AnimalIds.EndItem - AnimalIds.FirstItem;
    public override int BlockSpan => AnimalIds.EndBlock - AnimalIds.FirstBlock;
    public override int RecipeSpan => AnimalIds.Recipes;

    public override IEnumerable<ItemDef> Items() =>
    [
        .. PetItems(), // Pets/AnimalPack.Pets.cs
        .. PastureItems(), // Pasture/AnimalPack.Pasture.cs
        .. AntlerGrowth.All.Where(a => a.Item != ItemIds.Antler).Select(a => new ItemDef(a.Item, a.Key, a.Name, Modern.IconTile(ItemIds.Antler))),
        new ItemDef(AnimalIds.BoatSeat, "boat_seat", "Bootsbank", BoatTiles.Of(BoatTiles.Floor)),
        new ItemDef(AnimalIds.TiePost, "boat_tie_post", "Anbindepfosten", BoatTiles.Of(BoatTiles.Frame)),
    ];

    /// <summary>Die Bank braucht fünf Bretter wie in Vintage Story; den Pfosten macht dort der Seilzaun, den es hier nicht gibt: ein Stamm, ein Brett, ein Seil.</summary>
    public override IEnumerable<Recipe> Recipes() =>
    [
        .. PetRecipes(),
        .. PastureRecipes(),
        new(FirstRecipe, new ItemStack(AnimalIds.BoatSeat, 1), [.. Enumerable.Repeat(Core.Items.Recipes.AnyBoard, BoatFittings.SeatBoards)]) { Shape = "###/#_#" },
        new(FirstRecipe + 1, new ItemStack(AnimalIds.TiePost, 1), [ItemIds.Rope, Core.Items.Recipes.AnyLog, Core.Items.Recipes.AnyBoard]) { Shape = "#/#/#" },
    ];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [.. AntlerGrowth.Items.Where(i => i != ItemIds.Antler)]),
        (8, [AnimalIds.BoatSeat, AnimalIds.TiePost]), // die Bank wie in Vintage Story
        .. PetStacks,
        .. PastureStacks,
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => AntlerGrowth.Is(id) ? Models.AntlerForm(id) : PetModels.Item(id, FirstTile) ?? Models.PastureItem(id) ?? Models.BoatFittingItem(id);

    // ---------------- Lexikon ----------------

    public override string? Source(ushort id) => id switch
    {
        AnimalIds.BoatSeat => "Stellst du mit Rechtsklick auf einen freien Stellplatz im Segelboot: ein Platz mehr für Mitfahrer",
        AnimalIds.TiePost => "Stellst du mit Rechtsklick auf einen freien Stellplatz im Segelboot: Dahinter fährt ein Tier mit",
        _ when (PetSource(id) ?? PastureSource(id)) is { } text => text,
        _ when AntlerGrowth.Is(id) => "Werfen Hirsche einmal im Jahr ab: Es liegt dann dort, wo sie waren. Auch beim Ausnehmen, wenn es ausgewachsen ist",
        _ => null,
    };

    public override bool Explains(ushort id) => id is AnimalIds.BoatSeat or AnimalIds.TiePost || PetSource(id) is not null || PastureSource(id) is not null;

    public override IEnumerable<LexiconPage> Pages() => [.. AnimalPages.All(), .. PetPages.All(), .. PasturePages.All()];

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        BeastMarksMsg.Number => BeastMarksMsg.Read(r),
        BeastPetMsg.Number => BeastPetMsg.Read(r),
        BeastTreatMsg.Number => BeastTreatMsg.Read(r),
        MountBuyMsg.Number => MountBuyMsg.Read(r),
        BoatFitMsg.Number => BoatFitMsg.Read(r),
        BoatSlotMsg.Number => BoatSlotMsg.Read(r),
        PetLookMsg.Number => PetLookMsg.Read(r),
        PetNameMsg.Number => PetNameMsg.Read(r),
        PetWhistleMsg.Number => PetWhistleMsg.Read(r),
        PetBuyMsg.Number => PetBuyMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        switch (msg)
        {
            case BeastTreatMsg t: server.TreatBeast(player, t.Entity, t.Slot); break;
            case MountBuyMsg b: server.BuyMount(player, b.CellX, b.CellZ); break;
            case BoatSlotMsg b: server.UseBoatSlot(player, b); break;
            case PetNameMsg n: server.NamePet(player, n.Entity, n.Name); break;
            case PetWhistleMsg w: server.Whistle(player, w.Herd); break;
            case PetBuyMsg b: server.BuyPet(player, b.CellX, b.CellZ, b.Cat); break;
        }
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyAnimals(msg);
}
