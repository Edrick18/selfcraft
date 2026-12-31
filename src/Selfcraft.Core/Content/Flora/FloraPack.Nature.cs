using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Die Gruppe Natur (World/Nature.cs, Items/NatureItems.cs) gehört zu diesem Paket: Texte, Stapel, Formen. Ihre Nummern liegen außerhalb der Paketbereiche.
public sealed partial class FloraPack
{
    /// <summary>Was wie ein ganzer Block stapelt: alles, was man mitnehmen und wieder hinsetzen kann.</summary>
    private static IEnumerable<ushort> NatureStacks() =>
        [.. BlockRegistry.All.Where(d => Nature.Is(d.Id) && !Nature.WorldOnly(d.Id)).Select(d => d.Id), .. NatureItems.Defs().Where(d => d.Id != NatureItems.Bracelet).Select(d => d.Id)];

    /// <summary>Schmuck stapelt nicht.</summary>
    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(1, [NatureItems.Bracelet]), .. MeadowRows(), (16, [DeadWood.DryLog]), (32, [DeadWoodItems.DryFirewood])]; // trockenes Holz wie in Vintage Story: Stamm 16, Scheit 32

    /// <summary>Die Texte der Gruppe Natur stehen für sich, ohne „Fundort:“.</summary>
    public override bool Explains(ushort id) => NatureItems.Help(id) is not null || MeadowItems.Help(id) is not null || DeadWoodItems.Help(id) is not null;

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => id == NatureItems.Bracelet ? Models.JewelForm(DecoJewels.Coral) : NatureItems.Is(id) ? Models.NatureItemForm(id) : Models.SinkPlantForm(id) ?? Models.MeadowItemForm(id);
}
