using System.Numerics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Regeln der Beerensträucher (<see cref="BerryBushes"/>): Kennungen, Jahreslauf, Ernte, Boden, jede Beere überall, Aussehen, Weltbau. Am Server: <see cref="BerryBushServerTests"/>.</summary>
public static class BerryBushTests
{
    private const long Seed = 4711;
    private const double Month = 9 * 24;
    private const int C = WorldConstants.WorldCenter;

    private static BlockPos Spot(int i) => new(C + i * 7, 120, C - i * 13);

    private static BushState Fresh(BushStage stage, BlockPos pos, BushTraits traits = BushTraits.None)
    {
        var s = new BushState(BushStage.Empty, 0, BushHealth.Healthy, traits, 0);
        BerryBushes.Enter(ref s, stage, Seed, pos, Month);
        return s;
    }

    /// <summary>Lässt den Strauch bei gleicher Temperatur stehen, bis er die Stufe wechselt, höchstens ein Jahr; gibt die Stunden zurück.</summary>
    private static double Until(BerryKind kind, ref BushState s, double temp, BlockPos pos)
    {
        var from = s.Stage;
        double hours = 0;
        while (s.Stage == from && hours < 12 * Month) { BerryBushes.Step(kind, ref s, temp, Farming.StepHours, Month, Seed, pos); hours += Farming.StepHours; }
        return hours;
    }

    // ---------------- Kennungen ----------------

    [Test]
    public static void EveryKindHasItsOwnNumbers()
    {
        // stehen in Spielständen: nie ändern, Neues nur hinten anfügen
        (string Key, ushort Block, ushort Berry, ushort Cutting)[] fixedIds =
        [
            ("blueberry", 14100, ItemIds.Berries, 1940), ("cranberry", 14116, 1930, 1941), ("strawberry", 14132, 1931, 1942), ("cloudberry", 14148, 1932, 1943),
            ("blackberry", 14164, 1933, 1944), ("raspberry", 14180, 1934, 1945), ("blackcurrant", 14196, 1935, 1946), ("redcurrant", 14212, 1936, 1947),
            ("whitecurrant", 14228, 1937, 1948), ("beautyberry", 14244, 1938, 1949),
        ];
        Assert.True(fixedIds.Select(f => f.Key).SequenceEqual(BerryBushes.Kinds.Select(k => k.Key)), "Arten in ihrer Reihenfolge");
        Assert.Equal((ushort)1950, ItemIds.CactusFig, "Kaktusfeige");
        foreach (var (key, block, berry, cutting) in fixedIds)
        {
            var kind = BerryBushes.Kinds.Single(k => k.Key == key);
            Assert.Equal(block, BerryBushes.BlockOf(kind, BushStage.Young), key + ": erster Block");
            Assert.True(BerryItems.BerryOf(kind) == berry && BerryItems.KindOf(berry) == kind && BerryItems.IsBerry(berry), key + ": Beere");
            Assert.True(BerryItems.CuttingOf(kind, BushTraits.None).Id == cutting && BerryItems.CuttingKind(cutting) == kind && !BerryItems.IsBerry(cutting), key + ": Steckling");
            Assert.True(ItemRegistry.Get(berry).Name == kind.Name && ItemRegistry.Get(cutting).Name == kind.Cutting, key + ": Namen");
        }
        var seen = new HashSet<ushort>();
        foreach (var kind in BerryBushes.Kinds)
            foreach (var stage in Enum.GetValues<BushStage>())
                foreach (var health in Enum.GetValues<BushHealth>())
                {
                    ushort id = BerryBushes.BlockOf(kind, stage, health);
                    seen.Add(id);
                    Assert.True(BlockRegistry.Exists(id) && id < BlockIds.BerryBushEnd && BerryBushes.Is(id), $"{id}: gibt es");
                    var read = BerryBushes.Read(id);
                    Assert.True(read.Kind == kind && read.Stage == stage && (read.Health == health || stage is not (BushStage.Blossom or BushStage.Ripening or BushStage.Ripe)), $"{id}: hin und zurück");
                    var def = BlockRegistry.Get(id);
                    Assert.True(def.Render == RenderKind.Plant && !def.Solid && def.NeedsSupport && def.Name == (stage == BushStage.Cutting ? kind.Cutting : kind.Bush), $"{id}: {def.Name}");
                }
        Assert.Equal(BerryBushes.Count * BerryBushes.Forms, seen.Count, "so viele Blöcke");
        foreach (ushort id in new ushort[] { BlockIds.BerryBush, BlockIds.BerryBushRipe, BlockIds.BerryBushFrom - 1, 14260, BlockIds.BerryBushEnd })
            Assert.True(!BerryBushes.Is(id) && BerryBushes.KindOf(id) is null, $"{id}: keiner der neuen Sträucher");
        Assert.True(BerryBushes.Kinds.SelectMany(k => new[] { k.Name, k.Bush, k.Cutting }).Distinct().Count() == 3 * BerryBushes.Count, "jeder Name einmal");
    }

    /// <summary>Die höchsten Blocknummern im Spiel: Sie überstehen Speichern und Netz.</summary>
    [Test]
    public static void TheHighestBlocksSurviveStorageAndNet()
    {
        var chunk = new Chunk(new ChunkPos(3, 4, 5));
        int n = BerryBushes.Count * BerryBushes.Forms;
        for (int i = 0; i < n; i++) chunk.Set(i % 32, i / 1024, i / 32 % 32, (ushort)(BlockIds.BerryBushFrom + i));
        var stored = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        var sent = ((ChunkDataMsg)Send(new ChunkDataMsg(chunk))).Chunk;
        for (int i = 0; i < n; i++)
            foreach (var back in new[] { stored, sent })
                Assert.Equal((ushort)(BlockIds.BerryBushFrom + i), back.Get(i % 32, i / 1024, i / 32 % 32), "Block im Chunk");

        IMessage[] all =
        [
            new TendBushMsg(new BlockPos(-5, 7, 900000), true), new TendBushMsg(new BlockPos(1, 2, 3), false),
            new BushInfoMsg(new BlockPos(9, 8, -7), 12.5f, BushHealth.Lush, BushTraits.RichYield | BushTraits.Clusters, true, 3.25f, 6),
        ];
        foreach (var msg in all) Assert.Equal(msg, Send(msg), $"{msg.Type}");
        Assert.True((byte)MessageType.TendBush == 219 && (byte)MessageType.BushInfo == 220, "die Nummern sind vergeben");
    }

    private static IMessage Send(IMessage msg)
    {
        var bytes = Protocol.Encode(msg);
        using var r = new BinaryReader(new MemoryStream(bytes, 5, bytes.Length - 5));
        return Protocol.Read((MessageType)bytes[4], r);
    }

    // ---------------- Jahreslauf ----------------

    [Test]
    public static void TheStagesFollowEachOtherAndLastAsLongAsTheyShould()
    {
        var kind = BerryBushes.Kinds[0];
        (BushStage Stage, double Low, double High, BushStage Next)[] course =
        [
            (BushStage.Empty, 0.9, 1.1, BushStage.Blossom), (BushStage.Blossom, 0.4, 0.6, BushStage.Ripening), (BushStage.Ripening, 0.9, 1.1, BushStage.Ripe),
            (BushStage.Ripe, 0.9, 1.1, BushStage.Empty), (BushStage.Young, 2, 4, BushStage.Empty), (BushStage.Cutting, 2, 4, BushStage.Young),
        ];
        double slack = Farming.StepHours / Month;
        foreach (var (stage, low, high, next) in course)
        {
            double least = 99, most = 0;
            for (int i = 0; i < 300; i++)
            {
                var s = Fresh(stage, Spot(i));
                double months = Until(kind, ref s, 15, Spot(i)) / Month;
                Assert.Equal(next, s.Stage, $"nach {stage}");
                (least, most) = (System.Math.Min(least, months), System.Math.Max(most, months));
            }
            Assert.True(least >= low - 1e-6 && most <= high + slack && least < low + (high - low) * 0.1 + slack && most > high - (high - low) * 0.1, $"{stage}: {least:0.00} bis {most:0.00} Monate");
        }
        // Früchte halten je nach Eigenschaft kürzer oder länger
        foreach (var (trait, factor) in new[] { (BushTraits.ShortHold, 0.65), (BushTraits.LongHold, 1.35) })
        {
            BushState plain = Fresh(BushStage.Ripe, Spot(3)), other = Fresh(BushStage.Ripe, Spot(3), trait);
            Assert.True(System.Math.Abs(other.Left - plain.Left * factor) < 1e-6, $"{trait}: {other.Left / plain.Left:0.00}");
        }
    }

    [Test]
    public static void ColdStopsItFrostTakesTheFruitAndWinterRests()
    {
        foreach (var kind in BerryBushes.Kinds)
        {
            var pos = Spot(kind.Index);
            BushState After(BushStage stage, double temp, double hours)
            {
                var s = Fresh(stage, pos);
                for (double h = 0; h < hours; h += Farming.StepHours) BerryBushes.Step(kind, ref s, temp, Farming.StepHours, Month, Seed, pos);
                return s;
            }
            foreach (double temp in new[] { 0, 3.9, 30.1, 37 })
                foreach (var stage in new[] { BushStage.Empty, BushStage.Blossom, BushStage.Ripening, BushStage.Young })
                    Assert.True(After(stage, temp, 6 * Month) is var s && s.Stage == stage && System.Math.Abs(s.Left - Fresh(stage, pos).Left) < 1e-6, $"{kind.Name}: bei {temp} °C steht {stage} still");
            Assert.True(After(BushStage.Ripe, 2, 1.2 * Month).Stage == BushStage.Empty, $"{kind.Name}: reife Früchte fallen auch bei Kälte nach ihrer Zeit");

            // Hitze und Frost nehmen Blüten und Früchte in einem Schritt, der leere und der junge Strauch bleiben
            foreach (var stage in new[] { BushStage.Blossom, BushStage.Ripening, BushStage.Ripe })
            {
                Assert.Equal(BushStage.Empty, After(stage, 39, Farming.StepHours).Stage, $"{kind.Name}: Hitze, {stage}");
                Assert.Equal(kind.RestBelow > -3.5 ? BushStage.Dormant : BushStage.Empty, After(stage, -3.5, Farming.StepHours).Stage, $"{kind.Name}: Frost, {stage}");
            }
            Assert.Equal(BushStage.Dormant, After(BushStage.Empty, kind.RestBelow - 0.1, Farming.StepHours).Stage, $"{kind.Name}: Winterruhe");
            Assert.True(After(BushStage.Empty, kind.RestBelow + 0.1, 2 * Month).Stage == BushStage.Empty, $"{kind.Name}: knapp darüber noch keine");
            Assert.Equal(BushStage.Young, After(BushStage.Young, -20, 6 * Month).Stage, $"{kind.Name}: der junge Strauch hält den Winter aus");
            Assert.True(After(BushStage.Cutting, -20, 4.1 * Month).Stage == BushStage.Young, $"{kind.Name}: der Steckling geht nach dem Kalender");

            // Austrieb
            Assert.Equal(BushStage.Dormant, After(BushStage.Dormant, kind.WakeAbove, 6 * Month).Stage, $"{kind.Name}: noch zu kühl zum Austreiben");
            Assert.Equal(BushStage.Empty, After(BushStage.Dormant, kind.WakeAbove + 0.1, Farming.StepHours).Stage, $"{kind.Name}: treibt aus");
        }
        Assert.True(BerryBushes.Kinds.Where(k => k.RestBelow == -2 && k.WakeAbove == 12).Select(k => k.Key).SequenceEqual(["blackcurrant", "redcurrant", "whitecurrant"]), "nur die Johannisbeeren ruhen früher");
    }

    /// <summary>Nachholen heißt weiterrechnen: Ob einer drei Jahre am Stück oder in Stücken gerechnet wird, er steht gleich da. Und er folgt dem Klima, das der Server rechnet.</summary>
    [Test]
    public static void TheClockGivesTheSameBushInOneGoAndInPieces()
    {
        var calendar = new GameCalendar(48, 9);
        var settings = new WorldSettings();
        var clock = new BushClock(calendar, settings, Seed);
        Assert.True(clock.EpochSteps == (int)(BushClock.EpochYears * calendar.DaysPerYear * 24 / Farming.StepHours) && clock.MonthHours == Month, "Schritte je Abschnitt");
        int year = (int)(calendar.DaysPerYear * 24 / Farming.StepHours);
        foreach (var (kind, mean) in new[] { (BerryBushes.Kinds[0], 9.0), (BerryBushes.Kinds[7], 5), (BerryBushes.Kinds[3], -8), (BerryBushes.Kinds[9], 20) })
        {
            var pos = Spot(40 + kind.Index);
            int[] stops = [0, 40, 41, year / 2, year, 3 * year];
            var s = clock.WildAt(kind, pos, mean, 0);
            Assert.Equal(BerryBushes.WildStart(Seed, pos, 0, Month), s, "am Anfang der Welt");
            for (int k = 1; k < stops.Length; k++)
            {
                for (int step = stops[k - 1] + 1; step <= stops[k]; step++) BerryBushes.Step(kind, ref s, clock.Temperature(mean, pos.Y, step), Farming.StepHours, Month, Seed, pos);
                var whole = clock.WildAt(kind, pos, mean, stops[k]);
                Assert.True(whole with { Left = 0 } == s with { Left = 0 } && System.Math.Abs(whole.Left - s.Left) < 0.05, $"{kind.Name} nach {stops[k]} Schritten: {whole} und {s}");
            }
        }
        // dieselbe Temperatur wie überall im Spiel
        var climate = new Climate(Seed, settings, C);
        double here = climate.MeanTemperature(C, C);
        for (int step = 0; step < year; step += 97)
        {
            calendar.TotalDays = clock.DaysAt(step);
            Assert.True(System.Math.Abs(climate.Temperature(C, 150, C, calendar) - clock.Temperature(here, 150, step)) < 0.02, $"Temperatur nach {step} Schritten");
            Assert.Equal(step, clock.StepAt(calendar.TotalDays), "Schritt und Zeitpunkt");
        }
        // in jedem Abschnitt beginnt die Rechnung neu, auch der vierte ist erreichbar
        Assert.Equal(clock.WildAt(BerryBushes.Kinds[0], Spot(1), 9, clock.EpochSteps), BerryBushes.WildStart(Seed, Spot(1), 1, Month), "neuer Abschnitt");
    }

    [Test]
    public static void WildBushesAreMixedAsInTheOriginal()
    {
        const int n = 20000;
        var all = Enumerable.Range(0, n).Select(i => BerryBushes.WildStart(Seed, new BlockPos(C + i % 200, 118 + i % 5, C + i / 200), 0, Month)).ToList();
        foreach (var stage in new[] { BushStage.Empty, BushStage.Blossom, BushStage.Ripening, BushStage.Ripe })
            Assert.True(all.Count(s => s.Stage == stage) / (double)n is > 0.23 and < 0.27, $"{stage}: ein Viertel");
        Assert.True(all.All(s => s.Health is BushHealth.Healthy or BushHealth.Poor) && all.Count(s => s.Health == BushHealth.Healthy) / (double)n is > 0.48 and < 0.52, "gesund und kümmerlich halb und halb");
        for (int pair = 0; pair < 4; pair++)
        {
            int worse = 1 << pair * 2, better = 2 << pair * 2;
            double low = all.Count(s => ((int)s.Traits & worse) != 0) / (double)n, high = all.Count(s => ((int)s.Traits & better) != 0) / (double)n;
            Assert.True(low is > 0.08 and < 0.10 && high is > 0.052 and < 0.068, $"Paar {pair}: {low:0.000} schlechter, {high:0.000} besser, soll 0,09 und 0,06");
            Assert.True(all.All(s => ((int)s.Traits & (worse | better)) != (worse | better)), "nie beide zugleich");
        }
        foreach (var (trait, name, effect) in BerryBushes.TraitNames) Assert.True(BerryBushes.TraitText(trait) == name && effect.Length > 0, name);
    }

    // ---------------- Ernte und Boden ----------------

    [Test]
    public static void HarvestFollowsKindHealthAndTraits()
    {
        var rng = new Random(5);
        double Mean(ushort id, BushTraits traits, double more = 1)
        {
            int sum = 0;
            for (int i = 0; i < 6000; i++) sum += BerryBushes.Drops(id, traits, more, rng).Sum(s => s.Count);
            return sum / 6000.0;
        }
        foreach (var kind in BerryBushes.Kinds)
        {
            double full = kind.Key is "strawberry" or "cloudberry" ? 2.75 : 5.5;
            foreach (var (health, factor) in new[] { (BushHealth.Barren, 0.0), (BushHealth.Poor, 0.5), (BushHealth.Healthy, 1), (BushHealth.Lush, 1.5) })
            {
                ushort ripe = BerryBushes.BlockOf(kind, BushStage.Ripe, health);
                Assert.True(System.Math.Abs(Mean(ripe, BushTraits.None) - full * factor) < 0.05, $"{kind.Name}, {health}");
                Assert.True(BerryBushes.Drops(ripe, BushTraits.None, 1, rng).All(s => s.Id == BerryItems.BerryOf(kind)), $"{kind.Name}: die eigenen Beeren");
            }
            foreach (var stage in new[] { BushStage.Young, BushStage.Empty, BushStage.Dormant, BushStage.Blossom, BushStage.Ripening })
                Assert.True(BerryBushes.Drops(BerryBushes.BlockOf(kind, stage), BushTraits.None, 1, rng).Count == 0, $"{kind.Name}, {stage}: nichts");
            var back = BerryBushes.Drops(BerryBushes.BlockOf(kind, BushStage.Cutting), BushTraits.RichYield | BushTraits.WeakRoots, 1, rng).Single();
            Assert.True(back == BerryItems.CuttingOf(kind, BushTraits.RichYield | BushTraits.WeakRoots) && BerryItems.TraitsOf(back) == (BushTraits.RichYield | BushTraits.WeakRoots), $"{kind.Name}: der Steckling kommt heil zurück");
        }
        ushort blue = BerryBushes.BlockOf(BerryBushes.Kinds[0], BushStage.Ripe);
        Assert.True(System.Math.Abs(Mean(blue, BushTraits.PoorYield) - 5.5 * 0.85) < 0.05 && System.Math.Abs(Mean(blue, BushTraits.RichYield) - 5.5 * 1.15) < 0.05, "Eigenschaft Ertrag");
        Assert.True(System.Math.Abs(Mean(blue, BushTraits.None, 1.2) - 6.6) < 0.05, "Bienen");
    }

    [Test]
    public static void ThePlantedBushLivesFromTheSoil()
    {
        Assert.True(BerryBushes.HealthOn(new(9, 9, 9)) == BushHealth.Barren && BerryBushes.HealthOn(new(0, 0, 30)) == BushHealth.Poor && BerryBushes.HealthOn(new(29, 29, 31)) == BushHealth.Poor
            && BerryBushes.HealthOn(new(30, 30, 30)) == BushHealth.Healthy && BerryBushes.HealthOn(new(79, 79, 79)) == BushHealth.Healthy && BerryBushes.HealthOn(new(80, 80, 80)) == BushHealth.Lush, "Mittel der drei Nährstoffe");
        BerryKind blue = BerryBushes.Kinds[0], straw = BerryBushes.Kinds[2];
        double[] drains = [1, 4, 7, 10];
        for (int h = 0; h < 4; h++)
        {
            Assert.True(BerryBushes.Drain(blue, (BushHealth)h, BushTraits.None, 0) == drains[h] && BerryBushes.Drain(straw, (BushHealth)h, BushTraits.None, 0) == drains[h] / 2, $"{(BushHealth)h}: zehrt {drains[h]}");
            Assert.True(System.Math.Abs(BerryBushes.Drain(blue, (BushHealth)h, BushTraits.WeakRoots, 0) - drains[h] * 1.3) < 1e-9 && System.Math.Abs(BerryBushes.Drain(blue, (BushHealth)h, BushTraits.StrongRoots, 2.9) - drains[h] * 0.7 * 0.85 * 0.85) < 1e-9, "Wurzeln und Alter");
        }
        Assert.True(BerryBushes.Kinds.Where(k => k.Frugal).Select(k => k.Key).SequenceEqual(["strawberry", "cloudberry"]), "nur Erdbeere und Moltebeere sind genügsam");
        foreach (ushort ground in new[] { Soil.Dirt(0), Soil.Grass(2), Soil.Farmland(3), BlockIds.HeathSoil }) Assert.True(BerryBushes.Roots(ground), BlockRegistry.Get(ground).Name);
        foreach (ushort ground in new[] { BlockIds.Stone, BlockIds.Sand, BlockIds.Air }) Assert.True(!BerryBushes.Roots(ground), BlockRegistry.Get(ground).Name);
    }

    [Test]
    public static void OnlyThornyKindsSlowYouDown()
    {
        foreach (var kind in BerryBushes.Kinds)
        {
            double want = kind.Key switch { "blackberry" => 0.3, "raspberry" => 0.6, _ => 1 };
            foreach (var stage in Enum.GetValues<BushStage>())
                Assert.Equal(stage == BushStage.Cutting ? 1 : want, BerryBushes.PaceAt(new One(BerryBushes.BlockOf(kind, stage)), new Vec3d(0.5, 0, 0.5)), $"{kind.Name}, {stage}");
        }
        Assert.True(BerryBushes.PaceAt(new One(BlockIds.Air), new Vec3d(0.5, 0, 0.5)) == 1, "Luft");
    }

    private sealed class One(ushort id) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => (x, y, z) == (0, 0, 0) ? id : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    // ---------------- Beeren als Gegenstand ----------------

    [Test]
    public static void EveryBerryGoesWhereverBerriesGo()
    {
        Assert.Equal(11, BerryItems.Berries.Distinct().Count(), "zehn Arten und die Kaktusfeige");
        foreach (ushort id in BerryItems.Berries)
        {
            var def = ItemRegistry.Get(id);
            var kind = BerryItems.KindOf(id);
            float raw = kind?.Satiety ?? 80, meal = kind?.InMeal ?? 120;
            Assert.True(def.Food is { Group: FoodGroup.Fruit } food && food.Satiety == raw, $"{def.Name}: roh {raw}");
            foreach (var (where, value) in new[] { ("Kochtopf", Cooking.Value(id)), ("Pastete", Pies.Value(id)), ("Brot", Sandwiches.Value(id)) })
                Assert.True(value is { Group: FoodGroup.Fruit } v && v.Satiety == meal, $"{def.Name}: im {where} {value?.Satiety}, soll {meal}");
            Assert.True(Pies.IsCakeFruit(id) && Drinks.ByFruit(id)?.Name == "Beerensaft" && Wrapping.Seen.Contains(id), $"{def.Name}: Kuchen, Presse, Wachstuch");
            Assert.True(Recipes.Variants(ItemIds.Berries).Contains(id), $"{def.Name}: in jedem Rezept mit Beeren");
            Assert.Equal((kind?.FreshHours ?? 48, 12.0, 0.25), Farming.Perish(id), $"{def.Name}: Haltbarkeit");
            Assert.True(ItemCatalog.Source(id).Length > 0 && Lexicon.Find(Lexicon.ItemPageId(id)) is not null, $"{def.Name}: Herkunft und Seite");
        }
        Assert.True(BerryBushes.Kinds.Where(k => k.InMeal != 120).Select(k => (k.Key, k.Satiety, k.InMeal, k.FreshHours)).SequenceEqual([("cranberry", 60f, 90f, 96.0)]), "nur die Moosbeere ist anders");
        foreach (var recipe in Recipes.All.Where(r => r.Inputs.Contains(ItemIds.Berries)))
            Assert.True(recipe.Exact == false, $"Rezept {recipe.Id} nimmt jede Beere");

        // gemischt in einem Topf: jede bringt ihren Wert, und die Moosbeere steht für sich im Namen
        ushort cloud = BerryItems.BerryOf(BerryBushes.Kinds[3]);
        var pot = Cooking.Evaluate([new(cloud, 2), new(ItemIds.Cranberries, 2), Barrels.Bucket(ItemIds.HoneyLiquid, 5)]);
        Assert.True(pot.Meal == MealKind.Jam, $"Marmelade aus zwei Sorten ({pot.Problem})");
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.Jam), 1, 0, Cooking.Mix([cloud, ItemIds.Cranberries, ItemIds.BucketHoney]));
        Assert.Equal("Marmelade aus Beeren und Moosbeeren", Cooking.DishName(bowl), "Name");
        Assert.True(System.Math.Abs(Cooking.NourishmentOf(bowl).Satiety - (120 + 90 + Cooking.HoneySatiety)) < 0.01, "Sättigung");
    }

    [Test]
    public static void CuttingsWitherToSticksAndTellTheirTraits()
    {
        foreach (var kind in BerryBushes.Kinds)
        {
            var cutting = BerryItems.CuttingOf(kind, BushTraits.RichYield | BushTraits.StrongRoots);
            Assert.Equal((360.0, 0.0, 0.0), Farming.Perish(cutting.Id), $"{kind.Cutting}: 15 Tage");
            Assert.Equal(ItemIds.Stick, Farming.LeftWhenSpoiled(cutting.Id), $"{kind.Cutting}: danach ein Stock");
            Assert.True(Farming.Spoiled(cutting with { Data = 5 }) is { Id: ItemIds.Stick, Count: 1, Extra: 0 }, $"{kind.Cutting}: ohne Eigenschaften im Stock");
            string text = ItemRegistry.Describe(cutting);
            Assert.True(text.StartsWith(kind.Cutting) && text.Contains("trägt reich") && text.Contains("starke Wurzeln"), text);
        }
        var inv = new Inventory();
        inv.Add(BerryItems.CuttingOf(BerryBushes.Kinds[0], BushTraits.RichYield));
        inv.Add(BerryItems.CuttingOf(BerryBushes.Kinds[0], BushTraits.None));
        Assert.Equal(2, inv.Snapshot().Count(s => !s.IsEmpty), "verschiedene Eigenschaften stapeln sich nicht");
    }

    // ---------------- Aussehen ----------------

    private static MeshData Grown(BerryKind kind, BushStage stage, BushHealth health, int place, BushRoom? room = null, bool far = false)
    {
        var m = new MeshData();
        ChunkMesher.Bush(m, BerryBushes.BlockOf(kind, stage, health), 0, 0, 0, 40 + place * 7, 118, 90 - place * 5, 1, 0, room ?? BushRoom.Open, far);
        return m;
    }

    private static IEnumerable<(int Tile, int Drawing, BushCoat Coat)> SheetsOf(BerryKind kind) =>
        from d in Enumerable.Range(0, BerryTiles.Drawings(kind.Size)) from c in Enum.GetValues<BushCoat>() select (BerryTiles.Sheet(kind, d, c), d, c);

    /// <summary>Bildpunkte, die auf dieser Kachel anders sind als auf derselben Zeichnung nur mit Laub: die Blüten oder Früchte.</summary>
    private static int[] Added(BerryKind kind, int drawing, BushCoat coat)
    {
        byte[] leaves = TextureAtlas.BuildTileRgba(BerryTiles.Sheet(kind, drawing, BushCoat.Leaves)), dressed = TextureAtlas.BuildTileRgba(BerryTiles.Sheet(kind, drawing, coat));
        return [.. Enumerable.Range(0, TextureAtlas.TileSize * TextureAtlas.TileSize).Where(i => dressed[i * 4 + 3] > 127
            && (leaves[i * 4 + 3] <= 127 || leaves[i * 4] != dressed[i * 4] || leaves[i * 4 + 1] != dressed[i * 4 + 1] || leaves[i * 4 + 2] != dressed[i * 4 + 2]))];
    }

    [Test]
    public static void KindsAndStagesCanBeToldApart()
    {
        // Farben der reifen Früchte am Strauch und auf der Farbkachel der Gegenstände: Arten mit derselben Fruchtform unterscheiden sich deutlich
        (double R, double G, double B) Mean(int tile, IEnumerable<int> dots)
        {
            var t = TextureAtlas.BuildTileRgba(tile);
            double r = 0, g = 0, b = 0, n = 0;
            foreach (int i in dots) { r += t[i * 4]; g += t[i * 4 + 1]; b += t[i * 4 + 2]; n++; }
            Assert.True(n > 20, $"Kachel {tile}: nur {n} Bildpunkte");
            return (r / n, g / n, b / n);
        }
        (double R, double G, double B) Fruit(BerryKind kind, BushCoat coat) => Mean(BerryTiles.Sheet(kind, 0, coat), Added(kind, 0, coat));
        (double R, double G, double B) Skin(int field) => Mean(BerryTiles.Shared(BerryTiles.Skins), Enumerable.Range(0, 64).Select(i => (field / 4 * 8 + i / 8) * 32 + field % 4 * 8 + i % 8));
        static double Apart((double R, double G, double B) a, (double R, double G, double B) b) => System.Math.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));
        foreach (var a in BerryBushes.Kinds)
        {
            var ripe = Fruit(a, BushCoat.Ripe);
            Assert.True(Apart(ripe, Fruit(a, BushCoat.Unripe)) > 25 && Apart(ripe, Fruit(a, BushCoat.Blossom)) > 25, $"{a.Name}: reif sieht anders aus als unreif und Blüte");
            Assert.True(Fruit(a, BushCoat.Unripe) is var green && green.G > green.R && green.G > green.B, $"{a.Name}: unreif ist grünlich, nicht {green}");
            foreach (var b in BerryBushes.Kinds.Where(b => b.Index > a.Index && BerryLook.Of(b).Fruit == BerryLook.Of(a).Fruit))
            {
                Assert.True(Apart(ripe, Fruit(b, BushCoat.Ripe)) > 30, $"{a.Name} und {b.Name}: am Strauch zu ähnlich");
                Assert.True(Apart(Skin(a.Index), Skin(b.Index)) > 40, $"{a.Name} und {b.Name}: als Gegenstand zu ähnlich");
            }
        }
        // je besser der Zustand, desto mehr hängt daran; jede Stufe sieht anders aus
        foreach (var kind in BerryBushes.Kinds)
        {
            var coats = SheetsOf(kind).ToDictionary(t => t.Tile, t => t.Coat);
            int Wearing(MeshData m, BushCoat coat) => Enumerable.Range(0, m.VertexCount / 4).Count(q => coats.TryGetValue((int)m.Layers[q * 4], out var c) && c == coat);
            foreach (var (stage, coat) in new[] { (BushStage.Blossom, BushCoat.Blossom), (BushStage.Ripening, BushCoat.Unripe), (BushStage.Ripe, BushCoat.Ripe) })
                for (int place = 0; place < 12; place++)
                {
                    var counts = Enum.GetValues<BushHealth>().Select(h => Wearing(Grown(kind, stage, h, place), coat)).ToArray();
                    Assert.True((stage == BushStage.Blossom || counts[0] == 0) && counts[0] < counts[1] && counts[1] < counts[2] && counts[2] < counts[3], $"{kind.Name}, {stage}: {string.Join(", ", counts)}");
                }
            var bare = Grown(kind, BushStage.Dormant, BushHealth.Healthy, 1);
            Assert.True(Wearing(bare, BushCoat.Bare) == bare.VertexCount / 4, $"{kind.Name}: im Winter ohne Laub");
            Assert.True(Wearing(Grown(kind, BushStage.Empty, BushHealth.Healthy, 1), BushCoat.Leaves) is > 10, $"{kind.Name}: im Sommer belaubt");
        }
    }

    /// <summary>Jede Art hat ihren eigenen Wuchs und Laubton, und dunkle Beeren tragen auf jeder Kachel helle, bläuliche Glanzpunkte, sonst gingen sie im Laub unter.</summary>
    [Test]
    public static void EveryKindGrowsInItsOwnWay()
    {
        Assert.Equal(BerryBushes.Kinds.Length, BerryBushes.Kinds.Select(k => ChunkMesher.Growth(k, BushStage.Ripe)).Distinct().Count(), "eigener Wuchs je Art");
        Assert.Equal(BerryBushes.Kinds.Length, BerryBushes.Kinds.Select(k => BerryLook.Of(k).Green).Distinct().Count(), "eigener Laubton je Art");
        Assert.Equal(BerryBushes.Kinds.Length, BerryBushes.Kinds.Select(k => (BerryLook.Of(k).Petal, BerryLook.Of(k).Fruit)).Distinct().Count(), "eigene Blüte je Art");
        static double Light(double r, double g, double b) => r * 0.3 + g * 0.59 + b * 0.11;
        int dark = 0;
        foreach (var kind in BerryBushes.Kinds.Where(k => BerryLook.Of(k).Ripe is var c && Light(c.R, c.G, c.B) < 90 && c.B > c.R)) // die roten leuchten im Laub von selbst
        {
            dark++;
            for (int d = 0; d < BerryTiles.Drawings(kind.Size); d++)
            {
                var t = TextureAtlas.BuildTileRgba(BerryTiles.Sheet(kind, d, BushCoat.Ripe));
                int shiny = Added(kind, d, BushCoat.Ripe).Count(i => Light(t[i * 4], t[i * 4 + 1], t[i * 4 + 2]) > 105 && t[i * 4 + 2] > t[i * 4] && t[i * 4 + 2] > t[i * 4 + 1] + 30);
                Assert.True(shiny >= 6, $"{kind.Name}, Zeichnung {d}: nur {shiny} Glanzpunkte");
            }
        }
        Assert.Equal(3, dark, "Heidelbeere, Brombeere und Schwarze Johannisbeere");
    }

    /// <summary>Wie groß der gemalte Strauch ist: Breite von Rand zu Rand, oberster und unterster Bildpunkt (Blöcke).</summary>
    private static (float Across, float Top, float Low) Painted(MeshData m)
    {
        const int size = TextureAtlas.TileSize;
        Vector3 from = new(9), to = new(-9);
        Vector3 At(int i) => new(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
        for (int q = 0; q < m.VertexCount; q += 4)
        {
            byte[] tile = PaintedTiles.GetOrAdd((int)m.Layers[q], TextureAtlas.BuildTileRgba);
            float u0 = m.Uvs[q * 2], v0 = m.Uvs[q * 2 + 1], across = m.Uvs[(q + 3) * 2] - u0, up = m.Uvs[(q + 1) * 2 + 1] - v0;
            for (int i = 0; i < size * size; i++)
            {
                float s = ((i % size + 0.5f) / size - u0) / across, t = ((i / size + 0.5f) / size - v0) / up;
                if (tile[i * 4 + 3] < 128 || s is < 0 or > 1 || t is < 0 or > 1) continue;
                var p = At(q) + s * (At(q + 3) - At(q)) + t * (At(q + 1) - At(q));
                (from, to) = (Vector3.Min(from, p), Vector3.Max(to, p));
            }
        }
        return (MathF.Max(to.X - from.X, to.Z - from.Z), to.Y, from.Y);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> PaintedTiles = new();

    /// <summary>Jeder Strauch bleibt in seinem Preis und bei seiner Größe, und ein Bildpunkt darauf ist so groß wie auf den Blöcken ringsum.</summary>
    [Test]
    public static void BushesKeepTheirSizeAndPrice()
    {
        static float Edge(MeshData m, int a, int b) => MathF.Sqrt(Enumerable.Range(0, 3).Sum(k => MathF.Pow(m.Positions[a * 3 + k] - m.Positions[b * 3 + k], 2)));
        foreach (var kind in BerryBushes.Kinds)
        {
            // wide gilt im Mittel über die Stellen, einzelne Zweigspitzen dürfen ein Zehntel darüber hinaus
            var (near, distant, wide, high) = kind.Size switch { BushSize.Low => (20, 12, 1.35f, 0.5f), BushSize.Medium => (24, 12, 1.35f, 1.3f), _ => (40, 16, 1.95f, 1.5f) };
            foreach (var stage in Enum.GetValues<BushStage>())
            {
            float sum = 0;
            for (int place = 0; place < 12; place++)
            {
                var m = Grown(kind, stage, BushHealth.Lush, place);
                Assert.True(m.VertexCount / 4 <= near, $"{kind.Name}, {stage}: {m.VertexCount / 4} Flächen");
                Assert.True(Grown(kind, stage, BushHealth.Lush, place, far: true).VertexCount / 4 is var few && few >= 2 && few <= distant, $"{kind.Name}, {stage}: {few} Flächen in der Ferne");
                // Gemessen wird, was gemalt ist: Die Ecken der Flächen sind leer und ragen weiter hinaus
                var (across, top, low) = Painted(m);
                sum += across;
                Assert.True(across < wide * 1.1f && top < high && low > -0.02f, $"{kind.Name}, {stage}, Stelle {place}: {across:0.00} breit, von {low:0.00} bis {top:0.00} hoch");
                for (int q = 0; q < m.VertexCount; q += 4)
                {
                    float w = MathF.Abs(m.Uvs[(q + 3) * 2] - m.Uvs[q * 2]), h = MathF.Abs(m.Uvs[(q + 1) * 2 + 1] - m.Uvs[q * 2 + 1]);
                    Assert.True(MathF.Abs(Edge(m, q, q + 3) - w) < 0.02f && MathF.Abs(Edge(m, q, q + 1) - h) < 0.05f, $"{kind.Name}, {stage}, Stelle {place}: Fläche von {Edge(m, q, q + 3):0.00} mal {Edge(m, q, q + 1):0.00} zeigt {w:0.00} mal {h:0.00} der Kachel");
                }
            }
            Assert.True(sum / 12 < wide, $"{kind.Name}, {stage}: im Mittel {sum / 12:0.00} breit");
            }
        }
    }

    /// <summary>Jede Blüte und jede Frucht berührt auf ihrer Kachel Laub oder Holz, keine schwebt daneben; und unter allen Kleidern stecken dieselben Zweige und Blätter.</summary>
    [Test]
    public static void EveryFruitTouchesATwig()
    {
        const int size = TextureAtlas.TileSize;
        static IEnumerable<int> Around(int i) => from a in Enumerable.Range(-1, 3) from b in Enumerable.Range(-1, 3) where i % size + a is >= 0 and < size && i / size + b is >= 0 and < size select i + b * size + a;
        foreach (var kind in BerryBushes.Kinds)
        for (int drawing = 0; drawing < BerryTiles.Drawings(kind.Size); drawing++)
        {
            byte[] leaves = TextureAtlas.BuildTileRgba(BerryTiles.Sheet(kind, drawing, BushCoat.Leaves));
            foreach (var coat in new[] { BushCoat.Blossom, BushCoat.Unripe, BushCoat.Ripe })
            {
                var open = Added(kind, drawing, coat).ToHashSet();
                Assert.True(open.Count is > 30 and < size * size / 4, $"{kind.Name}, Zeichnung {drawing}, {coat}: {open.Count} Bildpunkte");
                while (open.Count > 0)
                {
                    var one = new List<int> { open.First() };
                    open.Remove(one[0]);
                    for (int i = 0; i < one.Count; i++) foreach (int n in Around(one[i])) if (open.Remove(n)) one.Add(n);
                    Assert.True(one.Any(i => Around(i).Any(n => leaves[n * 4 + 3] > 127)), $"{kind.Name}, Zeichnung {drawing}, {coat}: {one.Count} Bildpunkte bei {one[0] % size}/{one[0] / size} schweben");
                }
            }
            // Laub und Früchte enden nie in einer geraden Kante am Rand ihrer Zeichnung
            foreach (var (tile, d, coat) in SheetsOf(kind).Where(t => t.Drawing == drawing))
            {
                var t = TextureAtlas.BuildTileRgba(tile);
                for (int k = 0; k < size; k++)
                    Assert.True(t[k * 4 + 3] < 128 && t[k * size * 4 + 3] < 128 && t[(k * size + size - 1) * 4 + 3] < 128, $"{kind.Name}, Zeichnung {d}, {coat}: Bildpunkt am Rand");
                // und kein Blatt ist dort abgeschnitten: sonst stünde in der letzten bemalten Spalte eine lange gerade Reihe
                foreach (int column in d == 3 ? new[] { size - 2 } : new[] { 1, size - 2 }) // die Ranke (3) setzt links mitten im Busch an
                    for (int y = 0, run = 0; y < size; y++)
                    {
                        run = t[(y * size + column) * 4 + 3] < 128 ? 0 : run + 1;
                        Assert.True(run <= 5, $"{kind.Name}, Zeichnung {d}, {coat}: {run} Bildpunkte gerade am Rand, Spalte {column}, bis Zeile {y}");
                    }
            }
        }
    }

    /// <summary>Keine zwei Flächen eines Strauchs liegen aufeinander, sonst flimmerten sie: auch nicht, wenn er sich an Wände drückt.</summary>
    [Test]
    public static void NoTwoLeavesLieInOnePlane()
    {
        BushRoom[] rooms = [BushRoom.Open, new(0.48f, 9, 9, 9, 9, 0), new(0.48f, 9, 9, 0.48f, 9, 6), new(0.48f, 0.48f, 9, 9, 0.97f, 15), new(0.48f, 0.48f, 0.48f, 0.48f, 0.97f, 15)];
        int pairs = 0;
        foreach (var kind in BerryBushes.Kinds)
        foreach (var stage in new[] { BushStage.Cutting, BushStage.Young, BushStage.Dormant, BushStage.Ripe })
        foreach (var room in rooms)
            for (int place = 0; place < 20; place++)
            {
                var m = Grown(kind, stage, BushHealth.Lush, place, room);
                Vector3 At(int i) => new(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
                int n = m.VertexCount / 4;
                var plane = Enumerable.Range(0, n).Select(q => Vector3.Normalize(Vector3.Cross(At(q * 4 + 1) - At(q * 4), At(q * 4 + 3) - At(q * 4)))).ToArray();
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        // Gleich gerichtet und so nah, dass die Tiefe sie aus zehn Blöcken nicht mehr trennt
                        if (MathF.Abs(Vector3.Dot(plane[a], plane[b])) < 0.9995f) continue;
                        pairs++;
                        float apart = Enumerable.Range(0, 4).Max(e => MathF.Abs(Vector3.Dot(plane[a], At(b * 4 + e) - At(a * 4))));
                        Assert.True(apart > 0.004f, $"{kind.Name}, {stage}, Stelle {place}: Flächen {a} und {b} liegen {apart:0.0000} auseinander");
                    }
            }
        Assert.True(pairs > 50, $"nur {pairs} gleich gerichtete Paare geprüft");
    }

    /// <summary>Neben Wänden und Stufen und unter einem Vorsprung bleibt der Strauch im Freien.</summary>
    [Test]
    public static void BushesStayOutOfWalls()
    {
        foreach (var kind in BerryBushes.Kinds)
        foreach (var stage in Enum.GetValues<BushStage>())
        for (int place = 0; place < 8; place++)
        {
            void Check(BushRoom room, Func<Vector3, bool> free, string where)
            {
                var m = Grown(kind, stage, BushHealth.Lush, place, room);
                Assert.True(m.VertexCount > 0, $"{kind.Name}, {stage}, {where}: nichts mehr da");
                for (int i = 0; i < m.VertexCount; i++)
                {
                    var p = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
                    Assert.True(free(p), $"{kind.Name}, {stage}, {where}: Ecke bei {p}");
                }
            }
            Check(new(0.48f, 9, 9, 9, 9, 0), p => p.X >= 0, "Wand im Westen");
            Check(new(9, 0.48f, 0.48f, 9, 9, 0), p => p.X <= 1 && p.Z >= 0, "Ecke");
            Check(new(9, 9, 9, 9, 0.97f, 0), p => p.Y < 1, "unter einem Vorsprung");
            Check(new(9, 9, 9, 9, 9, 8), p => p.X <= 1 || p.Z <= 1, "Pfeiler an der Ecke");
        }
    }

    /// <summary>
    /// Die Kachelgruppen am Ende der Liste liegen lückenlos hintereinander: Jede Kachel gehört genau einer Gruppe. Wer eine Gruppe anhängt, trägt sie hier ein; sonst
    /// malten zwei auf dieselbe Kachel, wenn Zweige zusammenkommen.
    /// </summary>
    [Test]
    public static void EveryTileAtTheEndBelongsToOneGroup()
    {
        (string Name, Func<int, bool> Has)[] groups = [("Torf", Peat.IsTile), ("Baumsamen", TreeSeeds.IsTile), ("Pilze", ShroomParts.IsTile), ("Beeren", BerryTiles.IsTile),
            ("Pilzzucht", ShroomTiles.Is), ("Gras", GrassTufts.IsTile), ("Trümmer", Wrecks.IsTile), ("Zierat", Clutter.IsTile),
            ("Inhaltspakete", t => t >= BlockRegistry.TileContent0 && t < BlockRegistry.TileCount)];
        for (int tile = 0; tile < BlockRegistry.TileCount + 1000; tile++)
        {
            var owners = groups.Where(g => g.Has(tile)).Select(g => g.Name).ToArray();
            int right = tile >= BlockRegistry.TilePeat0 && tile < BlockRegistry.TileCount ? 1 : 0;
            Assert.True(owners.Length == right, $"Kachel {tile} (Ende {BlockRegistry.TileCount}) gehört zu: {(owners.Length == 0 ? "niemandem" : string.Join(", ", owners))}");
        }
    }

    // ---------------- Weltbau ----------------

    private static TerrainGenerator Gen(double mean, long seed = Seed) => new(seed) { MeanTemperature = (_, _) => mean };

    private static List<(BlockPos Pos, ushort Id, ushort Ground)> Bushes(TerrainGenerator gen, int cx, int cz)
    {
        var list = new List<(BlockPos, ushort, ushort)>();
        if (!gen.HasBerries(cx, cz)) return list;
        var tower = new Dictionary<int, Chunk>();
        ushort At(int x, int y, int z)
        {
            if (!tower.TryGetValue(y >> 5, out var c)) tower[y >> 5] = c = gen.Generate(new ChunkPos(cx, y >> 5, cz));
            return c.Get(x, y & 31, z);
        }
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
        {
            int y = gen.SurfaceHeight(cx * 32 + x, cz * 32 + z) + 1;
            if (At(x, y, z) is var id && BerryBushes.IsAny(id)) list.Add((new(cx * 32 + x, y, cz * 32 + z), id, At(x, y - 1, z)));
        }
        return list;
    }

    [Test]
    public static void WildBushesGrowOnlyInTheirClimateAndOnSoil()
    {
        var found = new HashSet<BerryKind>();
        foreach (double mean in new[] { -6.0, 3, 9, 16, 21 })
        {
            int samples = mean < 0 ? 2000 : 300; // im Kalten stehen auf tausend Chunks nur etwa ein Dutzend mit Sträuchern
            var gen = Gen(mean);
            int count = 0;
            for (int i = 0; i < samples; i++) // weit verstreut, damit trockene und feuchte, offene und bewaldete Gegenden dabei sind
                foreach (var (pos, id, ground) in Bushes(gen, (C >> 5) + (int)(Hashing.Unit(7, i, 1, 0) * 1200) - 600, (C >> 5) + (int)(Hashing.Unit(7, i, 2, 0) * 1200) - 600))
                {
                    count++;
                    Assert.True(BerryBushes.Read(id) is { Kind: { } kind, Stage: BushStage.Empty or BushStage.Blossom or BushStage.Ripening or BushStage.Ripe }, $"{BlockRegistry.Get(id).Name}: ein neuer Strauch in einer der vier Stufen");
                    kind = BerryBushes.KindOf(id)!;
                    found.Add(kind);
                    Assert.True(Soil.CanPlant(ground), $"{kind.Bush} auf {BlockRegistry.Get(ground).Name}");
                    // gemessen wird in der Mitte des Flecks, der Hang daneben darf etwas kälter sein
                    Assert.True(mean + 0.01 >= kind.Wild.MinT && mean - Climate.HeightCooling(pos.Y) - 3 <= kind.Wild.MaxT, $"{kind.Bush} bei {mean} °C");
                    Assert.Equal(id, BerryBushes.BlockOf(kind, BerryBushes.WildStart(Seed, pos, 0, 24).Stage, BerryBushes.WildStart(Seed, pos, 0, 24).Health), "Stufe folgt aus Stelle und Startzahl");
                }
            Assert.True(count > (mean < 0 ? 3 : 50), $"bei {mean} °C nur {count} Sträucher in {samples} Chunks");
        }
        var missing = BerryBushes.Kinds.Except(found).Select(k => k.Name).ToArray();
        Assert.True(missing.Length == 0, "es fehlen: " + string.Join(", ", missing));
        Assert.True(new TerrainGenerator(Seed) is var plain && Bushes(plain, C >> 5, C >> 5).Count >= 0, "auch ohne Klima baut sich die Welt");
    }

    [Test]
    public static void TheOrderOfTheChunksDoesNotMatter()
    {
        const int from = (C >> 5) + 40;
        var spots = Enumerable.Range(0, 64).Select(i => (X: from + i % 8, Z: from + i / 8)).ToArray();
        TerrainGenerator one = Gen(9), other = Gen(9);
        var first = spots.SelectMany(s => Bushes(one, s.X, s.Z)).ToHashSet();
        var second = spots.Reverse().SelectMany(s => Bushes(other, s.X, s.Z)).ToHashSet();
        Assert.True(first.Count > 0 && first.SetEquals(second), $"{first.Count} und {second.Count} Sträucher");
    }

    // ---------------- Lexikon ----------------

    [Test]
    public static void ThePageHasARowForEveryKind()
    {
        var page = Lexicon.Find("guide:beeren")!;
        var lines = page.Parts.SelectMany(p => p.Lines).ToList();
        foreach (var kind in BerryBushes.Kinds) Assert.True(lines.Any(l => l.StartsWith(kind.Name + "|")), $"{kind.Name}: Zeile in der Tabelle");
        foreach (var (_, name, effect) in BerryBushes.TraitNames) Assert.True(lines.Contains($"{name}|{effect}"), name);
        Assert.True(BerryItems.Berries.Concat(BerryItems.Cuttings).All(page.About.Contains) && BlockRegistry.All.Where(b => BerryBushes.IsAny(b.Id)).All(b => page.About.Contains(b.Id)), "alles führt hierher");
        foreach (var kind in BerryBushes.Kinds)
            Assert.True(ItemCatalog.Source(BerryItems.BerryOf(kind)).Contains(kind.Bush) && ItemCatalog.Source(BerryItems.CuttingOf(kind, BushTraits.None).Id).Contains("Messer"), $"{kind.Name}: Herkunft");
    }
}
