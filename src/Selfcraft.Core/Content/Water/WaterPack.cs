using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Water (4): die Gießkanne (Kennungen in <see cref="WaterCans"/>), die späteren Fische (<see cref="WaterFish"/>) und die Wildblumen (<see cref="WildFlowers"/>).
/// </summary>
public sealed partial class WaterPack : ContentPack
{
    public override ContentId Id => ContentId.Water;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(WaterCans.Raw, "raw_watering_can", "Ungebrannte Gießkanne", BlockRegistry.TileClay),
        new(WaterCans.Empty, "watering_can", "Gießkanne", BlockRegistry.TileFiredClay),
        new(WaterCans.Full, "watering_can_full", "Gießkanne mit Wasser", BlockRegistry.TileFiredClay),
        .. WaterFish.Items(),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        for (int i = 0; i < WildFlowers.Count; i++)
        {
            var f = WildFlowers.All[i];
            int tile = FirstTile + WaterArt.FirstFlower + i;
            yield return new BlockDef(f.Id, f.Key, f.Name, RenderKind.Plant, false, 0.05f, f.Drops ? f.Id : BlockIds.Air, tile, tile, tile)
                { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        }
    }

    public override IEnumerable<Recipe> Recipes() => WildFlowerUses.Recipes(FirstRecipe);

    public override int TileCount => WaterArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => WaterArt.Texel(index, x, y);

    public override IReadOnlyList<Meshing.ModelBox>? ItemForm(ushort id) => WildFlowers.Is(id) ? Meshing.Models.WildFlowerForm(id) : IsField(id) ? Meshing.Models.FieldForm(id) : WaterFish.Form(id);

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(1, [WaterCans.Raw, WaterCans.Empty, WaterCans.Full]), .. WaterFish.Stacks(), .. FieldStacks()];

    public override IEnumerable<ushort> WholeStacks() => [.. WaterFish.Whole(), .. WildFlowers.All.Select(f => f.Id)];

    public override string? Source(ushort id) => id switch
    {
        WaterCans.Raw => "Aus Ton geformt; in der Brenngrube wird sie dicht.",
        WaterCans.Empty => "Am Wasser mit Rechtsklick füllen. Eine Füllung reicht 32 Sekunden.",
        WaterCans.Full => "Rechte Taste halten gießt: Das Feld unter dem Blick wird in zwei Sekunden nass, die vier daneben langsamer. Löscht auch Feuer.",
        _ => WaterFish.Is(id) ? FishItems.Help(id) : IsField(id) ? FieldItems.Help(FieldMachines.Is(id) ? Facings.Base(id) : id) : WildFlowerUses.Source(id),
    };

    public override string? Uses(ushort id) => WildFlowerUses.Use(id);

    public override bool Explains(ushort id) => WaterCans.Is(id) || WaterFish.Is(id) || WildFlowers.Is(id) || IsField(id);

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:giesskanne", Lexicon.Farm, "Gießkanne",
            LexiconPart.Text("Sie bringt Wasser aufs Feld, auch weit weg von jedem Graben."),
            LexiconPart.List("Am Süßwasser Rechtsklick füllt sie, am Meer nicht. Eine Füllung reicht 32 Sekunden Gießen.",
                "Die rechte Taste gedrückt halten gießt: Das Feld unter dem Blick (oder unter der Pflanze) wird in zwei Sekunden ganz nass, die vier daneben "
                + "dreimal so langsam.",
                "Auf brennende Feuerstelle, Esse oder Brenngrube gegossen, geht das Feuer aus. Auch Flammen ringsum löscht sie.",
                "Ein abgebrochener Brand in der Grube lässt den Ton roh."),
            LexiconPart.Heading("Welche Kanne was kann"),
            VariantPages.CanTable(),
            LexiconPart.Text("Nur der Drucksprüher macht drei mal drei Felder zugleich ganz nass."),
            LexiconPart.Recipes([WaterCans.Raw, .. VariantPages.CanIds]),
            LexiconPart.Show(WaterCans.Raw, WaterCans.Empty));
        yield return WildFlowerUses.Page(FirstRecipe);
        foreach (var page in FieldPages()) yield return page; // WaterPack.Fields.cs
    }

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseFieldMachine(player, pos, block) || server.WaterUse(player, pos, block, sneak);
}
