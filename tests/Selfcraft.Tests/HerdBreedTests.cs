using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rassen von Schwein, Schaf, Ziege, Rind und Hase: wo sie leben, wie viele zusammen, wie sie heißen und was sie aushalten.</summary>
public static class HerdBreedTests
{
    private static readonly EntityKind[] Kinds = [EntityKind.Pig, EntityKind.Sheep, EntityKind.Goat, EntityKind.Cattle, EntityKind.Hare];

    private static byte[] At(EntityKind kind, double mean, double rain, int up, ClimateZone zone) =>
        [.. Enumerable.Range(0, 101).Select(i => Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone), false, i / 100.0)).OfType<byte>().Distinct().Order()];

    [Test]
    public static void BreedsLiveWhereTheyBelong()
    {
        Assert.True(At(EntityKind.Pig, 10, 0.6, 5, ClimateZone.Temperate) is [Breeds.Boar, Breeds.ElderBoar] && At(EntityKind.Pig, 26, 0.2, 5, ClimateZone.Savanna) is [Breeds.Warthog], "Wildschwein im Wald, Warzenschwein in der heißen Savanne");
        Assert.True(At(EntityKind.Sheep, 10, 0.5, 10, ClimateZone.Temperate) is [Breeds.Mouflon] && At(EntityKind.Sheep, -8, 0.4, 10, ClimateZone.Tundra) is [Breeds.Mouflon, Breeds.Bighorn]
            && At(EntityKind.Sheep, 8, 0.4, 60, ClimateZone.Temperate) is [Breeds.Mouflon, Breeds.Bighorn], "Mufflon in den Hügeln, Dickhornschaf im kahlen Gebirge und in der Kälte");
        Assert.True(At(EntityKind.Goat, -8, 0.4, 70, ClimateZone.Tundra) is [Breeds.AlpineIbex, ..] && At(EntityKind.Goat, 30, 0.1, 30, ClimateZone.Desert).Contains(Breeds.NubianIbex), "Steinböcke im kalten und im heißen Gebirge");
        Assert.True(At(EntityKind.Goat, -12, 0.75, 80, ClimateZone.Tundra) is [Breeds.SnowGoat] && At(EntityKind.Goat, 14, 0.55, 65, ClimateZone.Temperate).Contains(Breeds.Markhor), "Schneeziege, wo es feucht und eisig ist, Schraubenziege im trockenen Bergland");
        Assert.True(At(EntityKind.Cattle, 6, 0.6, 5, ClimateZone.Temperate) is [Breeds.Aurochs, Breeds.Wisent] && At(EntityKind.Cattle, 12, 0.3, 5, ClimateZone.Temperate) is [Breeds.Aurochs, Breeds.Bison]
            && At(EntityKind.Cattle, 24, 0.3, 5, ClimateZone.Savanna) is [Breeds.Aurochs] && At(EntityKind.Cattle, 10, 0.2, 5, ClimateZone.Heath) is [Breeds.Aurochs, Breeds.Bison], "Wisent im Wald, Bison im Grasland, Auerochse überall dazwischen");
        Assert.True(At(EntityKind.Hare, 12, 0.5, 5, ClimateZone.Temperate) is [Breeds.FieldHare, Breeds.Rabbit] && At(EntityKind.Hare, -10, 0.4, 5, ClimateZone.Tundra) is [Breeds.SnowHare]
            && At(EntityKind.Hare, 30, 0.05, 5, ClimateZone.Desert) is [Breeds.FieldHare], "Schneehase im Norden, Wildkaninchen auf milden Wiesen");
    }

    /// <summary>Wo die Tierwelt einer Zone eine dieser Arten vorsieht, lebt auch eine ihrer Rassen; sonst fehlten dort Tiere.</summary>
    [Test]
    public static void EveryPlaceHasABreed()
    {
        foreach (var zone in Enum.GetValues<ClimateZone>())
        for (double mean = -24; mean <= 34; mean += 1)
        for (double rain = 0; rain <= 1; rain += 0.1)
        foreach (int up in new[] { 0, 20, 44, 59, 75, 100 })
        foreach (var (kind, _) in Wildlife.Weights(Wildlife.Of(zone), mean, rain, WorldConstants.SeaLevel + up).Where(w => Kinds.Contains(w.Kind)))
            Assert.True(Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone), true, 0.5) is not null, $"{zone}, {mean} °C, Regen {rain:0.0}, {up} über dem Meer: {kind} hat dort eine Rasse");
    }

    [Test]
    public static void HerdsDifferByBreed()
    {
        var rng = new Random(11);
        for (int i = 0; i < 300; i++)
        {
            var bison = Livestock.Herd(EntityKind.Cattle, rng, Breeds.Bison);
            Assert.True(bison.Count is >= 5 and <= 7 && bison.Count(v => v == Livestock.Male) == 1 && bison.Any(Livestock.IsYoung), $"{bison.Count} Bisons");
            Assert.True(Livestock.Herd(EntityKind.Cattle, rng, Breeds.Wisent).Count is >= 2 and <= 6, "Wisente wie Auerochsen");
            Assert.True(Livestock.Herd(EntityKind.Hare, rng, Breeds.Rabbit).Count is >= 2 and <= 4 && Livestock.Herd(EntityKind.Hare, rng, Breeds.SnowHare).Count is 1 or 2, "Kaninchen zu mehreren, Hasen allein oder zu zweit");
            Assert.True(Wildlife.HerdOf(EntityKind.Cattle, ClimateZone.Heath, rng, Breeds.Bison).Count >= 5 && Wildlife.HerdOf(EntityKind.Cattle, ClimateZone.Heath, rng).Count == 1, "in der Heide zieht nur der Auerochse allein");
        }
    }

    [Test]
    public static void SnowHaresTurnWhiteInWinter()
    {
        byte Coat(double? year, double mean, byte breed = Breeds.SnowHare) => Breeds.CoatOf(breed, year, mean);
        Assert.True(Coat(0.05, -4) == Livestock.WinterCoat && Coat(0.95, -4) == Livestock.WinterCoat && Coat(0.5, -4) == 0, "im Winter weiß, im Sommer braun");
        Assert.True(Coat(0.5, -15) == Livestock.WinterCoat && Coat(null, -15) == Livestock.WinterCoat && Coat(null, -4) == 0, "im ewigen Eis immer weiß, ohne Jahreszeiten sonst nie");
        Assert.True(Coat(0.05, -15, Breeds.FieldHare) == 0 && Coat(0.05, -15, Breeds.Rabbit) == 0, "nur der Schneehase");
    }

    [Test]
    public static void NamesAndValues()
    {
        foreach (var (kind, breed, variant, name) in new[]
                 {
                     (EntityKind.Pig, Breeds.Boar, Livestock.Male, "Keiler"), (EntityKind.Pig, Breeds.Warthog, Livestock.Male, "Warzenkeiler"), (EntityKind.Sheep, Breeds.Mouflon, Livestock.Female, "Mutterschaf"),
                     (EntityKind.Goat, Breeds.PlainGoat, Livestock.Baby, "Zicklein"), (EntityKind.Goat, Breeds.NubianIbex, Livestock.Male, "Nubischer Steinbock"), (EntityKind.Cattle, Breeds.Aurochs, Livestock.Male, "Stier"),
                     (EntityKind.Cattle, Breeds.Bison, Livestock.BabyFemale, "Bisonkalb"), (EntityKind.Hare, Breeds.Rabbit, Livestock.Female, "Kaninchenhäsin"),
                 })
            Assert.Equal(name, Breeds.Name(kind, breed, variant), "Name");
        byte winterMale = (byte)(Livestock.Male | Livestock.WinterCoat);
        Assert.True(Livestock.IsAdult(winterMale) && Livestock.IsMale(winterMale) && Breeds.Name(EntityKind.Hare, Breeds.SnowHare, winterMale) == "Schneerammler", "das Winterkleid ändert weder Geschlecht noch Alter");
        Assert.True(Livestock.Of(EntityKind.Hare) is { Breeds: true, PregnancyDays: 5, CooldownDaysMin: 2, CooldownDaysMax: 5, PortionsToMultiply: 2, LitterMin: 1, LitterMax: 4 }, "Hasen vermehren sich wie in Vintage Story");
        // Der Befehl /tier findet jede Rasse nach ihrem Namen, deutsch ohne Leerzeichen und englisch mit Bindestrichen
        foreach (var b in Breeds.All.Where(b => Kinds.Contains(b.Kind) && b.Id > 0))
            foreach (string name in new[] { b.Female, b.Male, b.Young, b.Name })
                Assert.True(Breeds.Find(name.Replace(" ", "").ToLowerInvariant()) is { } f && (f.Kind, f.Breed) == (b.Kind, b.Id), $"/tier {name}");
        foreach (var b in Breeds.All.Where(b => b.Id > 0))
            foreach (string name in new[] { b.Female, b.Male, b.Young, b.Name }.Select(n => Phrasebook.English.Say(n).Replace(' ', '-').ToLowerInvariant()))
                Assert.True(Breeds.Find(name) is { } f && (f.Kind, f.Breed) == (b.Kind, b.Id), $"/tier {name}");
        Assert.True(Breeds.Find("bisonbulle") is { Variant: Livestock.Male } && Breeds.Find("bison") is { Variant: Livestock.Female } && Breeds.Find("drache") is null, "Geschlecht und Unbekanntes");

        CreatureDef Def(EntityKind kind, byte breed) => Breeds.Def(kind, breed);
        foreach (var kind in Kinds) Assert.True(ReferenceEquals(Def(kind, 0), Creatures.Get(kind)), $"{kind}: Rasse 0 hat die Werte der Art");
        var (cow, wisent, bison) = (Def(EntityKind.Cattle, 0), Def(EntityKind.Cattle, Breeds.Wisent), Def(EntityKind.Cattle, Breeds.Bison));
        Assert.True(cow.Health < wisent.Health && wisent.Health < bison.Health && bison.Knock < wisent.Knock && bison.RunSpeed > cow.RunSpeed, "der Bison ist der schwerste und der schnellste");
        Assert.True(bison.Drops.First(d => d.Item == ItemIds.RawMeat).Avg > cow.Drops.First(d => d.Item == ItemIds.RawMeat).Avg && Def(EntityKind.Hare, Breeds.Rabbit).Health < Def(EntityKind.Hare, 0).Health, "Beute und das kleine Kaninchen");
        Assert.True(Def(EntityKind.Goat, Breeds.Markhor).Health is > 0 and var markhor && markhor > Def(EntityKind.Goat, 0).Health && Def(EntityKind.Goat, Breeds.NubianIbex).Height < Def(EntityKind.Goat, 0).Height, "Ziegen");
    }
}
