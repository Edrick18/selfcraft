using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Essbares, das auch Werkstoff ist: Wo es hingehört, wird es nicht gegessen, und ein Druck, der gearbeitet hat, isst bis zum Loslassen nichts mehr
/// (Fehler aus der Probe 1761: Beim Auswringen aß der Spieler den Quark). Die Liste kommt aus den Daten, neue Dinge sind von selbst dabei.
/// </summary>
public static class HeldPressTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);
    private static string Name(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : BlockRegistry.Get(id).Name;

    /// <summary>Alles, was die gehaltene Taste isst, trinkt oder anwendet.</summary>
    private static ushort[] Edible() => [.. ItemRegistry.All.Where(d => d.IsFood || Wrapping.CanEat(S(d.Id)) || Healing.Of(d.Id) is not null).Select(d => d.Id)];

    private static ushort BlockOf(ContainerKind kind) => BlockRegistry.All.First(b => ContainerRules.KindOf(b.Id) == kind).Id;

    /// <summary>Jede Stelle in der Welt, an der man dieses Stück aus der Hand verarbeitet: Block im Blick und was darin liegt.</summary>
    private static IEnumerable<(ushort Block, ItemStack[]? Shown)> PlacesFor(ushort id)
    {
        foreach (var t in GroundWork.All.Where(t => t.Held == id || t.Added == id)) yield return (BlockIds.GroundStorage, [ItemStack.Empty, S(t.Input)]);
        if (CombPress.Can(S(id, 64), BlockIds.StandingBucket, null)) yield return (BlockIds.StandingBucket, null);
        if (Drinks.ByFruit(id) is not null) yield return (BlockOf(ContainerKind.FruitPress), null);
        if (Sandwiches.IsTopping(id) || id == ItemIds.BreadSlice || Pies.Value(id) is not null) yield return (BlockOf(ContainerKind.BreadBoard), null);
        if (Larder.JobFor(id) is not null) yield return (BlockOf(ContainerKind.SmokeRack), null);
        if (Larder.DryJobFor(id) is not null) yield return (BlockOf(ContainerKind.DryRack), null);
        if (Angling.FitsTrap(id)) yield return (BlockOf(ContainerKind.FishTrap), null);
        if (Farming.PlantedBy(id) is not null) yield return (BlockRegistry.All.First(b => Soil.IsFarmland(b.Id)).Id, null);
        // Ofen, Topf, Mühle, Trog, Fass: ein Feld, das dieses Stück nimmt, aber nicht jedes
        foreach (var station in BlockRegistry.All.Where(b => ContainerRules.KindOf(b.Id) != ContainerKind.None).GroupBy(b => ContainerRules.KindOf(b.Id)))
            if (Enumerable.Range(0, ContainerRules.SlotCount(station.Key)).Any(i => ContainerRules.Accepts(station.Key, i, id) && !ContainerRules.Accepts(station.Key, i, BlockIds.Dirt)))
                yield return (station.First().Id, null);
    }

    [Test]
    public static void WhatIsAlsoAMaterialIsNotEatenWhereItIsWorked()
    {
        ushort grass = BlockIds.Grass;
        var materials = new HashSet<ushort>();
        var wrong = new List<string>();
        foreach (ushort id in Edible())
        {
            foreach (var (block, shown) in PlacesFor(id))
            {
                materials.Add(id);
                if (new HeldPress().MayEat(id, block, shown)) wrong.Add($"{Name(id)} an {Name(block)}{(shown is null ? "" : $" mit {Name(shown[1].Id)}")}");
            }
            // Wer nicht arbeitet, isst: im Freien, auf der Wiese, vor der Truhe und neben fremdem Kram am Boden
            var idle = new HeldPress();
            Assert.True(idle.MayEat(id, BlockIds.Air, null) && idle.MayEat(id, grass, null) && idle.MayEat(id, BlockIds.Chest, null) && idle.MayEat(id, BlockIds.GroundStorage, [S(ItemIds.Stick), S(ItemIds.Bowl)]),
                $"{Name(id)}: ohne Arbeit essbar");
        }
        Assert.True(wrong.Count == 0, $"wird bei der Arbeit gegessen: {string.Join(", ", wrong)}");
        ushort[] known = [ItemIds.Quark, ItemIds.Honeycomb, ItemIds.Grapes, ItemIds.Berries, ItemIds.Wheat, ItemIds.RawMeat, ItemIds.BreadSlice];
        Assert.True(known.Where(id => Edible().Contains(id)).All(materials.Contains) && materials.Count > 40 && materials.Contains(ItemIds.Quark) && materials.Contains(ItemIds.Honeycomb),
            $"{materials.Count} Dinge sind essbar und Werkstoff");
    }

    [Test]
    public static void AWorkingPressEatsNothingUntilItIsReleased()
    {
        foreach (ushort id in Edible().Where(id => PlacesFor(id).Any()))
        {
            var press = new HeldPress();
            press.Take(); // der erste Zug, Druck oder Griff
            // Das Tuch ist fertig, der Eimer voll, der Blick wandert weiter: Der Rest in der Hand bleibt da
            Assert.True(!press.MayEat(id, BlockIds.GroundStorage, [S(ItemIds.CheeseYoung, 4), S(ItemIds.Linen)]) && !press.MayEat(id, BlockIds.StandingBucket, null)
                && !press.MayEat(id, BlockIds.Grass, null) && !press.MayEat(id, BlockIds.Air, null), $"{Name(id)}: gehalten wird nichts gegessen");
            Assert.True(press.MayEat(id, BlockIds.Air, null, other: true), $"{Name(id)}: einen anderen verarzten geht trotzdem");
            press.Release();
            Assert.True(press.MayEat(id, BlockIds.Air, null) && press.MayEat(id, BlockIds.Grass, null), $"{Name(id)}: nach dem Loslassen wieder essbar");
        }
        // Es fehlt noch etwas, die Arbeit beginnt also nicht: gegessen wird dort trotzdem nichts
        Assert.True(!new HeldPress().MayEat(ItemIds.Quark, BlockIds.GroundStorage, [S(ItemIds.Linen)]) && new HeldPress().MayEat(ItemIds.Quark, BlockIds.GroundStorage, [S(ItemIds.Loaf)]), "Quark vor dem Tuch, auch wenn er nicht reicht");
    }
}
