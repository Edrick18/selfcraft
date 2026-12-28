using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Pandabär, Sonnenbär, Polarfuchs, Moschusochse, Goldtakin und Pinselohrschwein.</summary>
public static class TiereTests
{
    private static readonly (EntityKind Kind, byte Breed, string Name)[] Added =
    [
        (EntityKind.Bear, Breeds.Panda, "Pandabär"), (EntityKind.Bear, Breeds.SunBear, "Sonnenbär"), (EntityKind.Fox, Breeds.ArcticFox, "Polarfuchs"),
        (EntityKind.Goat, Breeds.Muskox, "Moschusochse"), (EntityKind.Goat, Breeds.Takin, "Goldtakin"), (EntityKind.Pig, Breeds.RiverHog, "Pinselohrschwein"),
        (EntityKind.Deer, Breeds.Whitetail, "Weißwedelhirsch"), (EntityKind.Deer, Breeds.Brocket, "Roter Spießhirsch"), (EntityKind.Deer, Breeds.Marsh, "Sumpfhirsch"),
        (EntityKind.Deer, Breeds.WaterDeer, "Wasserreh"), (EntityKind.Deer, Breeds.Pudu, "Pudu"), (EntityKind.Deer, Breeds.Taruca, "Taruka"),
        (EntityKind.Deer, Breeds.Chital, "Axishirsch"), (EntityKind.Deer, Breeds.Guemal, "Südandenhirsch"), (EntityKind.Deer, Breeds.Fallow, "Damhirsch"),
        (EntityKind.Hare, Breeds.CapeHare, "Kaphase"),
    ];

    /// <summary>Das Wasserreh trägt kein Geweih, alle anderen Böcke schon; Pudu und Wasserreh fängt man auch ausgewachsen.</summary>
    [Test]
    public static void AntlersAndSmallDeer()
    {
        foreach (var breed in Breeds.Of(EntityKind.Deer))
        {
            var def = Breeds.Def(EntityKind.Deer, breed.Id);
            var drops = Remains.Loot(def, Livestock.Male, 0.6, new Random(1));
            Assert.Equal(breed.Id != Breeds.WaterDeer, drops.Any(d => d.Id == ItemIds.Antler), $"{breed.Name}: Geweih");
        }
        Assert.True(Traps.Chances(EntityKind.Deer, Breeds.Pudu, Livestock.Male, TrapKind.Crate) is { Catch: > 0 }, "der Pudu geht in die Kiste");
        Assert.True(Traps.Chances(EntityKind.Deer, Breeds.WaterDeer, Livestock.Female, TrapKind.Crate) is { Catch: > 0 }, "das Wasserreh geht in die Kiste");
        Assert.True(Traps.Chances(EntityKind.Deer, Breeds.Fallow, Livestock.Female, TrapKind.Crate) is { Catch: 0 }, "ein ausgewachsener Damhirsch nicht");
        Assert.True(Livestock.Of(EntityKind.Deer) is null or { Breeds: false }, "Hirsche vermehren sich nicht");
    }

    /// <summary>Jede neue Rasse hat Namen, Beute, Gemüt und eine eigene Figur, die anders aussieht als die erste Rasse.</summary>
    [Test]
    public static void NewBreedsAreComplete()
    {
        foreach (var (kind, breed, name) in Added)
        {
            var def = Breeds.Of(kind, breed) ?? throw new Exception($"{name}: keine Rasse");
            Assert.True(Breeds.Def(kind, breed).Drops.Length >= 2, $"{name}: Beute");
            Assert.True(Temper.Of(kind, breed) is not null, $"{name}: Gemüt");
            Assert.True(def.Size > 0 && AnimalFigures.Of(kind, Livestock.Male, breed) is { } figure && !figure.Pixels.SequenceEqual(AnimalFigures.Of(kind, Livestock.Male)!.Pixels), $"{name}: Figur");
        }
    }

    /// <summary>
    /// Jede neue Rasse kommt in der Welt vor: Irgendwo zwischen Nordpol und Äquator passen Zone, Klima, Höhe und Wald, sodass die Art dort
    /// erscheint und die Rasse gezogen werden kann.
    /// </summary>
    [Test]
    public static void NewBreedsAppearInTheWorld()
    {
        const int center = WorldConstants.WorldCenter;
        var missing = Added.ToDictionary(a => (a.Kind, a.Breed), a => a.Name);
        foreach (long seed in new long[] { 4711, 99, 1234 })
        {
            var climate = new Climate(seed, new WorldSettings(), center);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            for (int dz = -45000; dz <= 30000 && missing.Count > 0; dz += 750)
            for (int dx = -9000; dx <= 9000 && missing.Count > 0; dx += 600)
            {
                int x = center + dx, z = center + dz, y = gen.SurfaceHeight(x, z) + 1;
                if (y <= WorldConstants.SeaLevel) continue;
                var zone = gen.ZoneAt(x, z);
                double mean = climate.MeanTemperature(x, z), rain = gen.Rain(x, z, y - 1) / 255.0;
                var weights = Wildlife.Weights(Wildlife.Of(zone), mean, rain, y);
                var place = new Place(mean, rain, y, zone, false, gen.Forest01(x, z));
                foreach (var ((kind, breed), _) in missing.ToList())
                {
                    if (!weights.Any(w => w.Kind == kind)) continue;
                    for (double roll = 0; roll < 1; roll += 0.02)
                        if (Breeds.PickAt(kind, place, false, roll) == breed)
                        {
                            Console.WriteLine($"  {Breeds.Name(kind, breed, Livestock.Male)}: Saat {seed}, {dx} / {dz}, {mean:0} °C, Regen {rain:0.00}, Wald {place.Forest:0.00}, Höhe {y}");
                            missing.Remove((kind, breed));
                            break;
                        }
                }
            }
        }
        Assert.True(missing.Count == 0, $"kommt nirgends vor: {string.Join(", ", missing.Values)}");
    }

    /// <summary>Pandabär und Sonnenbär sind Sammler: Sie jagen nicht und kommen einzeln.</summary>
    [Test]
    public static void SouthernBearsForageAlone()
    {
        var rng = new Random(3);
        foreach (byte breed in new[] { Breeds.Panda, Breeds.SunBear })
        {
            Assert.True(Hunger.Gathers(EntityKind.Bear, breed) && !Hunger.Hunts(EntityKind.Bear, Livestock.Male, breed), "jagt nicht");
            for (int i = 0; i < 50; i++)
            {
                var herd = Livestock.Herd(EntityKind.Bear, rng, breed);
                Assert.True(herd.Count == 1 && !Livestock.IsYoung(herd[0]), "allein, ohne Junge");
            }
        }
        Assert.True(Hunger.Hunts(EntityKind.Bear, Livestock.Male, Breeds.Brown), "der Braunbär jagt weiter");
    }

    /// <summary>Aus Panda- und Sonnenbärenfell schneidet man Stücke und näht daraus Pelzrüstung.</summary>
    [Test]
    public static void SouthernBearPeltsBecomeArmor()
    {
        foreach (var (pelt, piece) in new[] { (ItemIds.PandaPelt, ItemIds.PandaPiece), (ItemIds.SunBearPelt, ItemIds.SunBearPiece) })
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == piece), "Fell zerschneiden");
            Assert.True(Models.ItemForm(pelt) is { Count: > 3 } && Models.ItemForm(piece) is { Count: > 2 }, "Formen");
        }
        var parts = Enumerable.Range(0, ArmorParts.Count).Select(ArmorParts.IdAt).Where(id => ArmorParts.SouthernBears.Contains(ArmorParts.Info(id)!.Stuff)).ToList();
        Assert.True(parts.Count > 0 && parts.Count % 2 == 0, $"Teile für beide: {parts.Count}");
        foreach (ushort id in parts)
            Assert.True(Recipes.All.Any(r => r.Output.Id == id) && Models.ItemForm(id) is { Count: > 3 }, $"{ItemRegistry.Get(id).Name}: Rezept und Form");
    }

    /// <summary>Ausgewachsene Moschusochsen und Takine zerlegen eine Falle eher als Ziegen; das Handbuch nennt die neuen Tiere.</summary>
    [Test]
    public static void TrapsAndLexiconKnowThem()
    {
        var goat = Traps.Chances(EntityKind.Goat, 0, Livestock.Male, TrapKind.Basket)!.Value;
        foreach (byte breed in new[] { Breeds.Muskox, Breeds.Takin })
        {
            var big = Traps.Chances(EntityKind.Goat, breed, Livestock.Male, TrapKind.Basket)!.Value;
            Assert.True(big.Catch == 0 && big.Break > goat.Break, "zu groß zum Fangen");
        }
        foreach (string page in new[] { "guide:baeren", "guide:wildschweine", "guide:ziegen", "guide:fuechse" })
            Assert.True(Lexicon.Pages.Any(p => p.Id == page), page);
    }
}
