using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die späteren Fische (<see cref="Fishes.LateFrom"/> an) als Gegenstände des Pakets Water: Zahlen in <see cref="Fishes"/>, Zerlegen und Texte in <see cref="FishItems"/>.</summary>
internal static class WaterFish
{
    private static IEnumerable<FishDef> Late => Fishes.All.Skip(Fishes.LateFrom);

    public static IEnumerable<ItemDef> Items() =>
        Late.Select(f => new ItemDef(f.Item, FishItems.KeyOf(f), f.Name, FishItems.IconOf(f)));

    private static ushort[] Of(params FishKind[] kinds) => [.. kinds.Select(Fishes.ItemOf)];

    /// <summary>Stapelgrößen nach Größe wie bei den ersten Fischen (Vintage Story, fishraw.json); Alse und Döbel bleiben bei 64.</summary>
    public static IEnumerable<(int Size, ushort[] Items)> Stacks() =>
    [
        (4, Of(FishKind.Arapaima, FishKind.GiantArapaima, FishKind.Grouper, FishKind.MahiMahi, FishKind.Coelacanth)),
        (8, Of(FishKind.WhiteSheatfish, FishKind.Barracuda, FishKind.Amberjack, FishKind.Sturgeon)),
        (16, Of(FishKind.LargemouthBass, FishKind.SmallmouthBass, FishKind.GrassCarp, FishKind.BlueCatfish, FishKind.ChannelCatfish, FishKind.ChainPickerel,
            FishKind.CohoSalmon, FishKind.Walleye, FishKind.Bream, FishKind.Gurnard, FishKind.Haddock, FishKind.Hake, FishKind.Pollock, FishKind.PinkSalmon,
            FishKind.RedSnapper, FishKind.Wolffish, FishKind.Wreckfish)),
        (32, Of(FishKind.BlackCrappie, FishKind.WhiteCrappie, FishKind.YellowPerch, FishKind.BlackPiranha, FishKind.RedPiranha, FishKind.RainbowTrout,
            FishKind.NileTilapia, FishKind.RedTilapia, FishKind.Redfish, FishKind.BicolorAngelfish, FishKind.Forcepsfish, FishKind.TeardropButterflyfish,
            FishKind.SootyClownfish, FishKind.YellowStripeClownfish, FishKind.Porcupinefish, FishKind.LinedSurgeonfish, FishKind.WhiteThroatSurgeonfish,
            FishKind.TitanTriggerfish, FishKind.CreoleWrasse)),
    ];

    public static IEnumerable<ushort> Whole() => Of(FishKind.Alewife, FishKind.Chub);

    public static bool Is(ushort id) => Fishes.OfItem(id) is { } fish && (int)fish.Kind >= Fishes.LateFrom;

    public static IReadOnlyList<ModelBox>? Form(ushort id) => Is(id) ? Models.FishForm(id) : null;
}
