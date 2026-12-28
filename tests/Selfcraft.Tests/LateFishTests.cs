using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die späteren Fische (Punkt 17): Nummern, Paket Water, Lebensraum, Netz. Was für jede Art gilt, prüft <see cref="FishTests"/> mit.</summary>
public static class LateFishTests
{
    private static IEnumerable<FishDef> Late => Fishes.All.Skip(Fishes.LateFrom);

    [Test]
    public static void NumbersStayWhereTheyAre()
    {
        Assert.Equal(Fishes.LateFrom + Fishes.LateCount, Fishes.All.Length, "alle Arten");
        Assert.True(Fishes.All.Select((f, i) => (int)f.Kind == i).All(ok => ok), "Zeilen in der Reihenfolge der Arten");
        Assert.Equal((ushort)20810, Fishes.LateItems, "erster Gegenstand im Paket Water");
        Assert.Equal((ushort)20810, Fishes.ItemOf(FishKind.Alewife), "Alse");
        Assert.Equal((ushort)20856, Fishes.ItemOf(FishKind.CreoleWrasse), "Kreolen-Lippfisch");
        Assert.Equal((ushort)2658, Fishes.ItemOf(FishKind.Anemonefish), "die ersten bleiben, wo sie waren");
        Assert.Equal((ushort)14600, FishItems.CutRecipe(FishKind.Alewife), "Zerlegen im Kernbereich 14600");
        Assert.Equal((ushort)3459, FishItems.CutRecipe(FishKind.Anemonefish), "alte Rezeptnummern bleiben");
        Assert.True(Fishes.OfItem(20809) is null && Fishes.OfItem(20857) is null && Fishes.OfItem(WaterCans.Full) is null, "daneben ist kein Fisch");
    }

    [Test]
    public static void TheyBelongToTheWaterPack()
    {
        foreach (var def in Late)
        {
            var item = ItemRegistry.Get(def.Item);
            Assert.True(ContentPacks.Owner(def.Item) is WaterPack && item.Name == def.Name && item.Key == FishItems.KeyOf(def), $"{def.Name}: im Paket");
            Assert.True(Fishes.OfItem(def.Item) == def && FishItems.All.Contains(def.Item), $"{def.Name}: als Fisch bekannt");
            Assert.True(ItemCatalog.Source(def.Item).Contains("Lebt in") && ItemCatalog.Explains(def.Item), $"{def.Name}: Kurztext");
            Assert.True(def.Way.Length > 20 && def.Way.EndsWith('.') && ItemCatalog.Source(def.Item).Contains(def.Way), $"{def.Name}: woran man ihn erkennt");
            Assert.True(Models.ItemForm(def.Item) is { Count: > 5 } && BodyIcons.Is(def.Item), $"{def.Name}: Körper und Symbol");
        }
        Assert.Equal(4, StackSizes.Of(Fishes.ItemOf(FishKind.Arapaima)), "Arapaima");
        Assert.Equal(8, StackSizes.Of(Fishes.ItemOf(FishKind.Sturgeon)), "Stör");
        Assert.Equal(16, StackSizes.Of(Fishes.ItemOf(FishKind.Walleye)), "Glasaugenbarsch");
        Assert.Equal(32, StackSizes.Of(Fishes.ItemOf(FishKind.CreoleWrasse)), "Lippfisch");
        Assert.Equal(64, StackSizes.Of(Fishes.ItemOf(FishKind.Alewife)), "Alse");
    }

    [Test]
    public static void TheyKeepToTheirWaters()
    {
        static HashSet<FishKind> Found(FishWater water, double temperature, int depth = 12) =>
            [.. Enumerable.Range(0, 4000).Select(i => FishHabitat.Pick(water, temperature, depth, FishHabitat.MostArea, (i + 0.5) / 4000)).Where(f => f is not null).Select(f => f!.Kind)];

        var (mild, hot, cold, sea, warm, shallow) = (Found(FishWater.Lake, 12), Found(FishWater.River, 34), Found(FishWater.River, -12), Found(FishWater.Sea, 8), Found(FishWater.Sea, 26), Found(FishWater.Sea, 8, 3));
        Assert.True(!mild.Contains(FishKind.BlackPiranha) && !mild.Contains(FishKind.Arapaima) && mild.Contains(FishKind.Chub) && mild.Contains(FishKind.LargemouthBass), "gemäßigter See");
        Assert.True(hot.Contains(FishKind.RedPiranha) && hot.Contains(FishKind.GiantArapaima) && hot.Contains(FishKind.NileTilapia) && !hot.Contains(FishKind.Walleye), "heißer Fluss");
        Assert.True(cold.Contains(FishKind.CohoSalmon) && cold.Contains(FishKind.RainbowTrout) && !cold.Contains(FishKind.GrassCarp), "kalter Fluss");
        Assert.True(sea.Contains(FishKind.Sturgeon) && sea.Contains(FishKind.Wreckfish) && sea.Contains(FishKind.Haddock) && !sea.Contains(FishKind.Porcupinefish), "kühles Meer");
        Assert.True(warm.Contains(FishKind.Porcupinefish) && warm.Contains(FishKind.Coelacanth) && warm.Contains(FishKind.Barracuda) && !warm.Contains(FishKind.Haddock), "warmes Meer");
        Assert.True(!shallow.Contains(FishKind.Sturgeon) && !shallow.Contains(FishKind.Wreckfish) && !shallow.Contains(FishKind.Amberjack), "in flacher Küste nur kleine");
        foreach (var def in Late)
        {
            var found = Enumerable.Range(-25, 66).Any(t => Enum.GetValues<FishWater>().Any(w => FishHabitat.Suits(def, w, t, FishHabitat.MinDepth(def), FishHabitat.MinArea(def))));
            Assert.True(found && def.Fillets > 0 && def.Shoal > 0 && def.Share > 0, $"{def.Name}: lebt irgendwo");
        }
    }

    [Test]
    public static void TraitsAndToughnessFollowTheTable()
    {
        Assert.Equal(24f, Fishes.Get(FishKind.Arapaima).Health, "Arapaima");
        Assert.Equal(24f, Fishes.Get(FishKind.Sturgeon).Health, "Stör");
        Assert.Equal(12f, Fishes.Get(FishKind.Coelacanth).Health, "Quastenflosser");
        Assert.True(FishHabitat.Hunts(FishKind.Barracuda) && FishHabitat.Hunts(FishKind.RedPiranha) && !FishHabitat.Hunts(FishKind.Chub), "Räuber");
        Assert.True(FishWays.KeepsHome(FishKind.SootyClownfish) && FishWays.Grazes(FishKind.TitanTriggerfish) && FishWays.Roves(FishKind.MahiMahi) && !FishWays.Roves(FishKind.Chub), "Gewohnheiten");
        Assert.True(FishHabitat.IsBottom(FishKind.Sturgeon) && !FishHabitat.IsBottom(FishKind.MahiMahi), "Grund und Oberfläche");
    }

    [Test]
    public static void EveryKindAndBaitCrossesTheNetwork()
    {
        foreach (var kind in Enum.GetValues<FishKind>())
            foreach (var bait in Enum.GetValues<BaitKind>())
                foreach (double size in (double[])[0.6, 1.0, 1.9])
                {
                    int look = Angling.LookOf(bait, kind, size);
                    Assert.True(Angling.BaitIn(look) == bait && Angling.CatchIn(look) is { } hooked && hooked.Kind == kind && System.Math.Abs(hooked.Size - size) < 0.06, $"{kind} {bait} {size}");
                }
        foreach (var bait in Enum.GetValues<BaitKind>())
            Assert.True(Angling.CatchIn(Angling.LookOf(bait, null, 1)) is null && Angling.BaitIn(Angling.LookOf(bait, null, 1)) == bait, $"{bait} ohne Fisch");
        // die alten Arten kodieren wie vorher, ihr Sprung in die Nachricht bleibt
        Assert.Equal((ushort)(1 | (18 + 1 & 15) << 8 | 1 << 7 | 4 << 12), Angling.LookOf(BaitKind.Worm, FishKind.Anemonefish, 1.0), "wie bisher");
    }
}
