using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Von der leeren Hand aus muss jeder Gegenstand zu bekommen sein (<see cref="Reach"/>). Schlägt das fehl, dreht sich ein Weg im Kreis (die Säge braucht einen
/// Amboss, der Amboss Bretter) oder ein neuer Gegenstand hat keinen Weg. Entsteht etwas durch einen Handgriff in der Welt, gehört er in <see cref="Reach.Deeds"/>.
/// </summary>
public static class ReachTests
{
    /// <summary>Gibt es nur als Fund in alten Bauwerken und in den Lagern der Händler, herstellen soll man es nicht können.</summary>
    private static readonly ushort[] OnlyFound = [TorchHolders.Old.First, RuinChests.PageItem,
        TradeIds.Counter, TradeIds.Crate, TradeIds.Canvas, TradeIds.CanvasRed, TradeIds.CanvasBlue, TradeIds.CanvasGreen,
        .. Enumerable.Range(0, Corroded.Count).Select(Corroded.Block), // verrostete Metallblöcke stecken in Ruinenmauern
        Selfcraft.Core.Content.JoineryIds.VeryAgedPlanks, // Paket Joinery: die sehr alten Bretter der Ruinen (alte sägt man aus trockenen Stämmen)
        MoreWoods.OldAcacia, MoreWoods.OldEbony, MoreWoods.RottenEbony, .. Enumerable.Range(0, MoreWoods.ColumnCount / 3).Select(k => MoreWoods.Column(k / 2, k % 2 == 1)),
        .. Enumerable.Range(0, MoreEarth.DirtyCount).Select(k => (ushort)(MoreEarth.Dirty(0, 0) + k)), MoreEarth.SludgyGravel, MoreEarth.TrampledEarth, MoreEarth.BonySoil,
        .. Enumerable.Range(0, MoreEarth.SkullRocks.Length).Select(MoreEarth.Skull), // Steine und Böden der Ruinen
        .. Enumerable.Range(Selfcraft.Core.Content.RelicIds.ShipPlanks, 8).Select(i => (ushort)i), // Paket Relics: Baustoffe der Schiffswracks
        // Paket Explore: Fallen, Krüge und Versetzer stehen nur in verschütteten Anlagen
        Selfcraft.Core.Content.Explore.ExploreIds.BrittleFloor, Selfcraft.Core.Content.Explore.ExploreIds.Spikes,
        // (Vorrats-, Werk-, Erz-, Werkzeug- und Bauernkrug verkauft auch der Schatzsucher)
        Selfcraft.Core.Content.Explore.ExploreIds.Jar(Selfcraft.Core.Content.Explore.JarKind.Treasure), Selfcraft.Core.Content.Explore.ExploreIds.Jar(Selfcraft.Core.Content.Explore.JarKind.Tech),
        .. Enumerable.Range(Selfcraft.Core.Content.Explore.ExploreIds.VersetzerFrom, Selfcraft.Core.Content.Explore.ExploreIds.VersetzerEnd - Selfcraft.Core.Content.Explore.ExploreIds.VersetzerFrom).Select(i => (ushort)i)];

    private static readonly Lazy<Reach> Everything = new(() => new Reach());

    /// <summary>Dasselbe, wenn man in den Ruinen schon alles gefunden hat: Aus alten Brettern werden Treppen und Zäune.</summary>
    private static readonly Lazy<Reach> WithFinds = new(() => new Reach(null, null, new Reach.Deed("Fund in einer Ruine", OnlyFound)));

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static string Some(IEnumerable<string> names) => string.Join(", ", names.Take(12));

    [Test]
    public static void EverythingCanBeReachedFromEmptyHands()
    {
        var lost = ItemCatalog.Listed.Where(d => !WithFinds.Value.Has(d.Id) && !Reach.Grows(d.Id) && !ItemCatalog.Source(d.Id).Contains("Nur mit dem Befehl") && !ItemCatalog.Source(d.Id).Contains("Nur im Kreativinventar"))
            .Select(d => $"{d.Id} {d.Name}").ToArray();
        Assert.True(lost.Length == 0, $"{lost.Length} Gegenstände sind auf keinem Weg zu bekommen: {Some(lost)}");
        foreach (ushort id in OnlyFound) Assert.True(!Everything.Value.Has(id), $"{Name(id)} hat jetzt einen Weg und gehört nicht mehr zu den Funden");
    }

    [Test]
    public static void EveryRecipeCanBeUsed()
    {
        // aus alten Metallstiefeln werden Bleche: das hilft nur alten Spielständen
        var idle = Recipes.All.Where(r => !r.Inputs.Any(ArmorRules.IsOldMetalArmor)).Where(r => r.Tool != ToolKind.None && !Reach.Tools(r.Tool).Any(WithFinds.Value.Has) || r.Inputs.Any(i => !Recipes.Variants(i, r.Exact).Any(WithFinds.Value.Has)))
            .Select(r => $"{r.Id} {Name(r.Output.Id)}").ToArray();
        Assert.True(idle.Length == 0, $"{idle.Length} Rezepte brauchen etwas, das es nicht gibt: {Some(idle)}");
    }

    /// <summary>Bretter gibt es erst mit der Säge, die Säge erst vom Amboss. Bis dahin muss man wohnen, schlafen, kochen und lagern können.</summary>
    [Test]
    public static void TheStoneAgeNeedsNeitherSawNorMetal()
    {
        var stone = new Reach(id => Boards.Is(id) || Trees.IsPlanks(id) || id is ItemIds.Crucible or ItemIds.Bloom || Metals.IngotMetal(id) is not null);
        foreach (var (what, id) in new (string, ushort)[]
        {
            ("Beil", ItemIds.FlintAxe), ("Tasche", ItemIds.Basket), ("Behälter", BlockIds.ReedBasket), ("Behälter für Vorräte", BlockIds.Vessel), ("Kochen", ItemIds.CookingPot),
            ("Essen aus der Schüssel", ItemIds.Bowl), ("Backen", BlockIds.ClayOven), ("Dörren", BlockIds.DryRack), ("Licht", BlockIds.Torch), ("Tür", BlockIds.CrudeDoor),
            ("Bett", BlockIds.StrawBed), ("Wand", BlockIds.WattleDaub), ("Dach", Recipes.Get(2210)!.Output.Id), ("Leiter", BlockIds.StickLadder), ("Schild", Shields.Of(null, ShieldSize.Buckler)),
            ("Bogen", ItemIds.SimpleBow), ("Floß", Boats.Get(BoatKind.Raft).Item), ("Blasebalg für die erste Esse", BlockIds.Bellows), ("Esse", BlockIds.Forge),
        })
            Assert.True(stone.Has(id), $"{what}: {Name(id)} geht nicht ohne Säge und Metall");
        Assert.True(!stone.Has(Boards.SawOf(Metal.Copper)) && !stone.Has(BlockIds.Chest), "aber keine Säge und keine Truhe");
    }

    /// <summary>Der Test selbst taugt nur, wenn er den Kreis findet, an dem es einmal hing: Mörtel in der Esse, dafür ein Fass aus Brettern.</summary>
    [Test]
    public static void ADeadEndIsNoticed()
    {
        Reach.Deed sawing = new("Stamm sägen", [.. Boards.All], [BlockIds.Log], [.. Reach.Tools(ToolKind.Saw)]);
        Recipe[] sawn = [.. Recipes.All.Where(r => !Trees.IsPlanks(r.Output.Id) || !r.Inputs.Contains(Recipes.AnyLog))]; // Bretter nur aus der Säge
        var stuck = new Reach(null, [.. sawn.Select(r => r.Output.Id == BlockIds.Forge ? new Recipe(r.Id, r.Output, [ItemIds.StoneChunk, ItemIds.Mortar]) : r)], sawing);
        Assert.True(!stuck.Has(Boards.SawOf(Metal.Copper)) && !stuck.Has(BlockIds.Barrel) && !stuck.Has(ItemIds.Bucket), "Säge, Amboss, Esse, Mörtel, Fass, Bretter: ein Kreis");
        var open = new Reach(null, sawn, sawing);
        Assert.True(open.Has(Boards.SawOf(Metal.Copper)) && open.Has(BlockIds.Barrel) && open.Has(ItemIds.Mortar), "so wie die Rezepte sind, geht es, auch wenn Bretter nur aus der Säge kommen");
    }
}
