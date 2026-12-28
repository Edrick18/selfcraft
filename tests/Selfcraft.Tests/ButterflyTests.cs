using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schmetterlinge und Kescher: Arten, Bilder, Vorkommen, Ruhezeiten, Rezept, Lexikon und der Fang am Server.</summary>
public static class ButterflyTests
{
    [Test]
    public static void EverySpeciesHasItsOwnItemAndPicture()
    {
        var pack = ContentPacks.Of(ContentId.Wildlife);
        var pictures = new List<byte[]>();
        Assert.Equal(Butterflies.All.Length, Butterflies.All.Select(s => s.Name).Distinct().Count(), "Namen nur einmal");
        Assert.Equal(Butterflies.All.Length, Butterflies.All.Select(s => s.Key).Distinct().Count(), "Schlüssel nur einmal");
        for (int i = 0; i < Butterflies.All.Length; i++)
        {
            var species = Butterflies.All[i];
            ushort item = Butterflies.ItemOf(i);
            Assert.True(ItemRegistry.Exists(item) && ItemRegistry.Get(item).Name == species.Name && Butterflies.SpeciesOf(item) == i, $"{species.Name}: Gegenstand");
            Assert.True(pack.Source(item) is { } source && source.EndsWith(species.Home), $"{species.Name}: Fundort");
            var picture = new byte[32 * 32 * 4];
            int left = 0, right = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var (r, g, b, a) = pack.Texel(i, x, y);
                (picture[(y * 32 + x) * 4], picture[(y * 32 + x) * 4 + 1], picture[(y * 32 + x) * 4 + 2], picture[(y * 32 + x) * 4 + 3]) = (r, g, b, a);
                if (a > 0 && x < 14) left++;
                if (a > 0 && x >= 18) right++;
            }
            Assert.True(left > 80 && right > 80 && pack.Texel(i, 0, 31).A == 0, $"{species.Name}: zwei Flügel auf durchsichtigem Grund ({left}, {right})");
            Assert.True(pictures.All(p => !p.SequenceEqual(picture)), $"{species.Name}: sieht aus wie ein anderer");
            pictures.Add(picture);
        }
    }

    /// <summary>Jede Art fliegt irgendwo zwischen Nordpol und Äquator: Klima, Wald und Höhe passen zu einer Stelle über dem Meer.</summary>
    [Test]
    public static void EverySpeciesLivesSomewhere()
    {
        const int center = WorldConstants.WorldCenter;
        var missing = Enumerable.Range(0, Butterflies.All.Length).ToHashSet();
        foreach (long seed in new long[] { 4711, 99, 1234 })
        {
            var climate = new Climate(seed, new WorldSettings(), center);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            for (int dz = -45000; dz <= 30000 && missing.Count > 0; dz += 750)
            for (int dx = -9000; dx <= 9000 && missing.Count > 0; dx += 600)
            {
                int x = center + dx, z = center + dz, y = gen.SurfaceHeight(x, z) + 1;
                if (y <= WorldConstants.SeaLevel) continue;
                double mean = climate.MeanTemperature(x, z), rain = gen.Rain(x, z, y - 1) / 255.0, forest = gen.Forest01(x, z);
                missing.RemoveWhere(i => Butterflies.All[i].Lives(mean, rain, forest, y));
            }
        }
        Assert.True(missing.Count == 0, $"fliegen nirgends: {string.Join(", ", missing.Select(i => Butterflies.All[i].Name))}");
    }

    [Test]
    public static void TheyRestAtNightInRainAndCold()
    {
        var brimstone = Butterflies.All[0];
        Assert.True(Butterflies.Awake(brimstone, 18, 1, 0), "warmer, trockener Tag");
        Assert.True(!Butterflies.Awake(brimstone, 18, 0.2, 0), "nicht bei Nacht");
        Assert.True(!Butterflies.Awake(brimstone, 18, 1, 0.4), "nicht im Regen");
        Assert.True(!Butterflies.Awake(brimstone, 2, 1, 0), "nicht in der Kälte");
        var arctic = Butterflies.All.Single(s => s.Key == "arctic_white");
        Assert.True(Butterflies.Awake(arctic, -5, 1, 0), "der Falter der Tundra fliegt auch im Frost");
        Assert.True(Butterflies.Pick(9, 0.4, 0.3, 112, 15, 1, 0, 0) is not null && Butterflies.Pick(9, 0.4, 0.3, 112, 15, 0, 0, 0) is null, "auf der Wiese bei Tag, nicht bei Nacht");
    }

    [Test]
    public static void TheNetIsMadeAndKnownToTheLexicon()
    {
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.ButterflyNet);
        Assert.True(recipe.Inputs.SequenceEqual([Nails.Of(Metal.Copper), ItemIds.Linen, ItemIds.Stick, ItemIds.Stick]), "Nägel, Leinen, zwei Stöcke (Vintage Story)");
        Assert.True(ItemRegistry.Get(ItemIds.ButterflyNet).Tool is { Durability: Butterflies.NetDurability }, "hält 200 Schläge");
        Assert.True(Models.Tool(ItemIds.ButterflyNet) is { Count: >= 8 }, "Form: ein Werkzeug mit Stiel und Netz");
        var page = Lexicon.Pages.Single(p => p.Id == "guide:schmetterlinge");
        var shown = page.Parts.SelectMany(p => p.Ids).ToHashSet();
        Assert.True(Enumerable.Range(0, Butterflies.All.Length).All(i => shown.Contains(Butterflies.ItemOf(i))), "alle Arten auf der Seite");
    }

    [Test]
    public static void TheNetCatchesAButterfly() => HuntTests.Run(f =>
    {
        var stand = new Vec3d(f.Feet.X + 0.5, f.Feet.Y, f.Feet.Z + 0.5);
        const int species = 5;
        ushort caught = Butterflies.ItemOf(species);

        // sucht den Falter, schaut hin und schlägt danach
        bool Strike()
        {
            var fly = f.A.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Butterfly);
            if (fly is null) return false;
            var d = fly.Position + new Vec3d(0, Butterflies.Height / 2, 0) - (stand + new Vec3d(0, 1.62, 0));
            f.A.SendMove(stand, (float)Math.Atan2(-d.X, -d.Z), (float)Math.Asin(d.Y / d.Length));
            f.Wait(0.05);
            f.A.Attack(fly.Id);
            f.Wait(0.4);
            return true;
        }

        f.A.SendMove(stand, 0, 0);
        f.Give(1, ItemIds.Stick);
        f.A.SelectSlot(1);
        f.Server.SpawnButterflyForTest(stand + new Vec3d(1.8, 1.4, 0), species);
        Assert.Eventually(() => f.A.Entities.Values.Any(e => e.Kind == EntityKind.Butterfly && e.Breed == species), f.Pump, "der Falter erscheint mit seiner Art");
        Strike();
        Assert.True(f.Count(caught) == 0 && f.A.Entities.Values.Any(e => e.Kind == EntityKind.Butterfly), "ohne Kescher bleibt er frei");

        f.Give(0, ItemIds.ButterflyNet);
        f.A.SelectSlot(0);
        for (int tries = 0; tries < 20 && f.Count(caught) == 0; tries++)
        {
            if (!Strike())
            {
                f.Server.SpawnButterflyForTest(stand + new Vec3d(1.6, 1.4, 0), species); // er ist davongeflattert
                f.Wait(0.3);
            }
        }
        Assert.Eventually(() => f.Count(caught) == 1, f.Pump, "der Falter liegt im Gepäck");
    });
}
