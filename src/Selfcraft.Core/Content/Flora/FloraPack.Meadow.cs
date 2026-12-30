using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Die Gruppe Wiese (World/Meadow.cs, Items/MeadowItems.cs) gehört zu diesem Paket: Texte, Stapel, Formen. Ihre Nummern liegen außerhalb der Paketbereiche.
public sealed partial class FloraPack
{
    /// <summary>Kräuter und getrocknete Kräuter stapeln wie Pflanzen, Pemmikan wie in Vintage Story (64).</summary>
    private static IEnumerable<ushort> MeadowStacks() =>
        [.. Herbs.All.Select(h => h.Id), .. Enumerable.Range(MeadowItems.KitchenHerbs, 6).Select(i => (ushort)i), .. Enumerable.Range(MeadowItems.RawPemmican, 4).Select(i => (ushort)i),
            MeadowItems.HerbMeat, MeadowItems.HerbPoultry, MeadowItems.HerbFish, BlockIds.ElevatorRail, BlockIds.ElevatorSwitch];

    private static IEnumerable<(int Size, ushort[] Items)> MeadowRows() =>
    [
        (32, [.. Enumerable.Range(0, HerbBundles.Count).SelectMany(i => new[] { HerbBundles.Fresh(i), HerbBundles.Dried(i) })]), // Vintage Story: Bündel 32
        (32, [MeadowItems.Butter, MeadowItems.SaltButter, MeadowItems.HerbButter]), // Vintage Story: Butter 32
        (1, [BlockIds.Churn, BlockIds.ElevatorWinch, MeadowItems.ElevatorPlatform]), // wie Fass und Maschinen
        (8, [MeadowItems.ChamomileTea, MeadowItems.MintTea, MeadowItems.CoughTea]), // wie Heilkräutertee
    ];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => MeadowItems.Is(id) ? MeadowItems.Perish(id) : null;

    private static IEnumerable<ProcessRecipe> MeadowProcesses()
    {
        yield return new(ContainerKind.Churn, ItemIds.MilkLiquid, MeadowItems.Butter, Churning.Liters, Churning.ButterFrom(Churning.Liters, false),
            Note: $"Mit gehaltener rechter Taste stampfen, {Churning.SecondsFor(Churning.Liters, false):0} Sekunden. Hat die Milch {Churning.CreamHours:0} Spielstunden gestanden, sind es {Churning.ButterFrom(Churning.Liters, true)} Butter in der halben Zeit.");
        foreach (var (herb, cup) in ((ushort, ushort)[])[(Herbs.Chamomile, MeadowItems.ChamomileTea), (MeadowItems.DriedChamomile, MeadowItems.ChamomileTea), (Herbs.Mint, MeadowItems.MintTea),
                     (MeadowItems.DriedMint, MeadowItems.MintTea), (Herbs.Thyme, MeadowItems.CoughTea), (Herbs.Sage, MeadowItems.CoughTea), (Herbs.Coltsfoot, MeadowItems.CoughTea),
                     (Herbs.Horehound, MeadowItems.CoughTea), (MeadowItems.CoughHerbs, MeadowItems.CoughTea)])
            yield return new(ContainerKind.Campfire, herb, cup, Cooking.TeaHerbsPerCup, 1, Needs: ItemIds.Cup,
                Note: "Im Kochtopf mit einem Eimer Wasser, je Becher ein Liter; dann mit dem leeren Tonbecher schöpfen. Verschiedene Sorten gemischt geben Heilkräutertee.");
    }
}
