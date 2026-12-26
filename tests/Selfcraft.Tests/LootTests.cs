using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Beute der alten Truhen: gültige Tabellen je Epoche, nützlich, aber keine Abkürzung, deterministische und sinnvoll verteilte Füllung.</summary>
public static class LootTests
{
    private static readonly Epoch[] Epochs = [.. RuinChests.Epochs];

    private static string Name(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : $"?{id}";

    private static bool IsCrest(ushort id) => ArmorParts.Info(id) is { Form: ArmorForm.Crest };

    [Test]
    public static void EveryTableIsValid()
    {
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            string which = $"{epoch} {(rich ? "reich" : "gewöhnlich")}";
            var table = Loot.Table(epoch, rich);
            Assert.True(table.Count >= 15, $"{which}: nur {table.Count} Einträge");
            var (min, max) = Loot.Rolls(epoch, rich);
            Assert.True(min >= 1 && min <= max, $"{which}: Würfe {min}–{max}");
            foreach (var e in table)
            {
                foreach (ushort item in e.Items) Assert.True(ItemRegistry.Exists(item), $"{which}: Gegenstand {item} gibt es nicht");
                string what = $"{which}: {Name(e.Item)}";
                Assert.True(e.Min >= 1 && e.Min <= e.Max, $"{what}: Menge {e.Min}–{e.Max}");
                Assert.True(e.Max <= ItemRegistry.MaxStack(e.Item), $"{what}: Menge {e.Max} über der Stapelgröße");
                Assert.True(e.Weight > 0, $"{what}: Gewicht {e.Weight}");
                Assert.True(e.WearMin >= 0 && e.WearMax <= 1 && e.WearMin <= e.WearMax, $"{what}: Abnutzung {e.WearMin}–{e.WearMax}");
                foreach (ushort item in e.Items)
                {
                    int durability = ItemRegistry.Get(item).Durability;
                    // nur was sich abnutzt, ist abgenutzt; und was sich abnutzt, ist in einer alten Truhe nie neu (die Helmzier nutzt sich nicht ab)
                    if (e.WearMax > 0) Assert.True(durability > 0, $"{what}: {Name(item)} hat keine Haltbarkeit, aber Abnutzung");
                    else Assert.True(durability == 0 || IsCrest(item), $"{what}: {Name(item)} hat Haltbarkeit, aber keine Abnutzung");
                }
            }
        }
    }

    [Test]
    public static void RichChestsRollMoreAndAreLessWorn()
    {
        foreach (var epoch in Epochs)
        {
            var (pMin, pMax) = Loot.Rolls(epoch, false);
            var (rMin, rMax) = Loot.Rolls(epoch, true);
            Assert.True((rMin + rMax) / 2.0 > (pMin + pMax) / 2.0, $"{epoch}: reiche Truhe würfelt nicht öfter");
            double Wear(bool rich)
            {
                var worn = Loot.Table(epoch, rich).Where(e => e.WearMax > 0).ToList();
                return worn.Sum(e => e.Weight * (e.WearMin + e.WearMax) / 2) / worn.Sum(e => e.Weight);
            }
            Assert.True(Wear(true) < Wear(false) - 0.1, $"{epoch}: reich {Wear(true):0.00} gegen gewöhnlich {Wear(false):0.00} Abnutzung");
            // mehr Würfe und mehr Satzteile: im Mittel mehr Gegenstände
            double Stacks(bool rich) => Enumerable.Range(0, 400).Average(i => Loot.Fill(epoch, rich, 77, new BlockPos(i * 13, 70, i * 7)).Count(s => !s.IsEmpty));
            Assert.True(Stacks(true) > Stacks(false) + 1, $"{epoch}: reich {Stacks(true):0.0} Stapel gegen gewöhnlich {Stacks(false):0.0}");
        }
    }

    /// <summary>Das Metall, das ein Fund voraussetzt, oder null (Holz, Fell, Stein, Ton, Kohle …).</summary>
    private static Metal? MetalOf(ushort id)
    {
        if (Ores.IsCopperChunk(id)) return Metal.Copper;
        if (id == ItemIds.Cassiterite) return Metal.Tin;
        if (Ores.IsIronChunk(id)) return Metal.Iron;
        if (id is ItemIds.PigIron or ItemIds.CastIronGear or ItemIds.CastIronPipe or ItemIds.BlisterSteel) return Metal.CastIron; // ab der Mechanik
        if (ToolMaterials.Of(id) is { } made) return made.Metal;
        if (Nails.MetalOf(id) is { } nail) return nail;
        if (Metals.IngotMetal(id) is { } ingot) return ingot;
        if (Metals.MoldOf(id) is not null) return Metal.CastIron;
        if (ArmorParts.Info(id) is { } part) return ArmorParts.MetalOf(part.Stuff);
        foreach (var m in ArmorParts.Metals_)
            if (id == ArmorParts.ChainRings(m) || id == ArmorParts.Platelets(m)) return m;
        if (ItemRegistry.Shield(id) is { } shield) return shield.Metal;
        if (id is ItemIds.Gear || BlockRegistry.Exists(id) && id is BlockIds.Axle or BlockIds.AngledGear or BlockIds.LargeGear or BlockIds.Brake or BlockIds.Clutch
            or BlockIds.Transmission or BlockIds.Lever or BlockIds.Hopper or BlockIds.Grabber or BlockIds.Pump or BlockIds.Chute or BlockIds.Conveyor
            or ItemIds.Coke or ItemIds.CopperWire) return Metal.CastIron; // Maschinenteile: Mechanik und Industrie
        return null;
    }

    /// <summary>Wie viele Stücke, auf die <paramref name="counts"/> passt, eine Truhe im Mittel hergibt.</summary>
    private static double PerChest(Epoch epoch, bool rich, Func<ushort, bool> counts)
    {
        var table = Loot.Table(epoch, rich);
        var (min, max) = Loot.Rolls(epoch, rich);
        double total = table.Sum(e => e.Weight);
        return (min + max) / 2.0 * table.Sum(e => e.Weight / total * e.Items.Count(counts));
    }

    private static bool IsMetalGear(ushort id, Metal metal) => MetalOf(id) == metal && ItemRegistry.Get(id).Durability > 0;

    [Test]
    public static void NoChestSavesYouAnEpoch()
    {
        // Entscheidung des Nutzers: nützliche Sachen wie in Vintage Story, aber kein Sprung aus der Steinzeit ins Spätspiel
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            string which = $"{epoch} {(rich ? "reich" : "gewöhnlich")}";
            foreach (ushort item in Loot.ItemsOf(epoch, rich))
            {
                var metal = MetalOf(item);
                Assert.True(metal is null or Metal.Copper or Metal.Tin or Metal.Bronze, $"{which}: {Name(item)} ({metal}) erspart eine Epoche");
                if (metal is Metal.Bronze) Assert.True(rich && epoch >= Epoch.Bronze && item != Metals.Ingot(Metal.Bronze), $"{which}: {Name(item)}: Bronze nur als Einzelstück in reichen Truhen ab der Bronzezeit");
                Assert.True(item != Metals.Tool(Metal.Bronze, MetalTool.Pickaxe), $"{which}: die Bronzespitzhacke öffnet das Eisenerz");
            }
            double copper = PerChest(epoch, rich, i => IsMetalGear(i, Metal.Copper)), bronze = PerChest(epoch, rich, i => IsMetalGear(i, Metal.Bronze)),
                pick = PerChest(epoch, rich, i => i == Metals.Tool(Metal.Copper, MetalTool.Pickaxe)),
                ingots = Loot.Table(epoch, rich).Where(e => Metals.IngotMetal(e.Item) is not null).Select(e => e.Max).DefaultIfEmpty(0).Max();
            Console.WriteLine($"    {which}: Kupferzeug {copper:0.000}, davon Spitzhacke {pick:0.000}, Bronze {bronze:0.000} je Truhe");
            Assert.True(copper <= (rich ? 0.33 : 0.1), $"{which}: {copper:0.00} Kupferzeug je Truhe");
            Assert.True(pick <= (rich ? 0.03 : 0.01), $"{which}: {pick:0.000} Kupferspitzhacken je Truhe");
            Assert.True(bronze <= 0.13, $"{which}: {bronze:0.00} Bronzezeug je Truhe");
            Assert.True(ingots <= 3, $"{which}: {ingots} Barren auf einmal");
            if (epoch == Epoch.Stone) Assert.True(copper + bronze == 0 && Loot.ItemsOf(epoch, rich).All(i => MetalOf(i) is null), $"{which}: Metall in der Tabelle");
        }
        // jede Epoche zeigt ihr Merkmal
        void Shows(Epoch epoch, params ushort[] items)
        {
            foreach (ushort item in items) Assert.True(Loot.ItemsOf(epoch, false).Contains(item), $"{epoch}: {Name(item)} gehört in die gewöhnliche Truhe");
        }
        Shows(Epoch.Stone, ItemIds.Flint, ItemIds.Hide);
        Shows(Epoch.Copper, ItemIds.ClayBall, ItemIds.CopperNugget);
        Shows(Epoch.Bronze, ItemIds.Leather, ItemIds.Cassiterite);
        Shows(Epoch.Iron, TorchHolders.Old.First, ItemIds.Coal);
        Shows(Epoch.Mechanics, ItemIds.Flour, ItemIds.Tallow);
        Shows(Epoch.Industry, ItemIds.Coal, ItemIds.Brick);
        Assert.True(Loot.ItemsOf(Epoch.Iron, true).Contains(TorchHolders.Old.First), "alte Fackelhalter auch in der reichen Truhe");
        foreach (var epoch in Epochs.Where(e => e != Epoch.Iron))
            Assert.True(!Loot.ItemsOf(epoch, true).Contains(TorchHolders.Old.First), $"{epoch}: Fackelhalter nur aus der Eisenzeit");
    }

    [Test]
    public static void EveryChestHoldsSomethingUseful()
    {
        // Vorrat und Rohstoff für jeden Tag: Das ist der größte Teil jeder Truhe, in jeder Epoche
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            var (min, max) = Loot.Rolls(epoch, rich);
            double plain = PerChest(epoch, rich, i => MetalOf(i) is null) / ((min + max) / 2.0);
            Assert.True(plain >= (rich ? 0.7 : 0.85), $"{epoch} {(rich ? "reich" : "gewöhnlich")}: nur {plain * 100:0} % Alltag");
            Assert.True(Loot.ItemsOf(epoch, rich).Any(i => ItemRegistry.Get(i).Heal is not null), $"{epoch}: nichts zum Verbinden");
        }
    }

    [Test]
    public static void FillIsDeterministicAndSane()
    {
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            string which = $"{epoch} {(rich ? "reich" : "gewöhnlich")}";
            var allowed = Loot.ItemsOf(epoch, rich).ToHashSet();
            // erlaubte Abnutzung je Gegenstand aus allen Einträgen, in denen er steht
            var wear = new Dictionary<ushort, (double Min, double Max)>();
            foreach (var e in Loot.Table(epoch, rich))
                foreach (ushort item in e.Items)
                    wear[item] = wear.TryGetValue(item, out var w) ? (System.Math.Min(w.Min, e.WearMin), System.Math.Max(w.Max, e.WearMax)) : (e.WearMin, e.WearMax);
            var signatures = new HashSet<string>();
            int most = 0;
            for (int i = 0; i < 300; i++)
            {
                var pos = new BlockPos(i * 31 - 4000, 60 + i % 40, 9000 - i * 17);
                var slots = Loot.Fill(epoch, rich, 4711, pos);
                var again = Loot.Fill(epoch, rich, 4711, pos);
                Assert.True(slots.Length == Loot.Slots && slots.SequenceEqual(again), $"{which}: gleiche Stelle, gleiche Truhe");
                int filled = slots.Count(s => !s.IsEmpty);
                most = System.Math.Max(most, filled);
                Assert.True(filled >= 1 && filled <= Loot.Slots, $"{which}: {filled} belegte Felder");
                foreach (var s in slots.Where(s => !s.IsEmpty))
                {
                    Assert.True(allowed.Contains(s.Id), $"{which}: {Name(s.Id)} steht nicht in der Tabelle");
                    Assert.True(s.Count >= 1 && s.Count <= ItemRegistry.MaxStack(s.Id), $"{which}: {Name(s.Id)} Menge {s.Count}");
                    int durability = ItemRegistry.Get(s.Id).Durability;
                    if (durability == 0) Assert.True(s.Data == 0 && s.Extra == 0, $"{which}: {Name(s.Id)} ohne Haltbarkeit, aber Abnutzung {s.Data}");
                    else
                    {
                        Assert.True(s.Data >= 0 && s.Data < durability, $"{which}: {Name(s.Id)} Abnutzung {s.Data} von {durability}");
                        double share = s.Data / (double)durability, slack = 1.0 / durability + 1e-9;
                        Assert.True(share >= wear[s.Id].Min - slack && share <= wear[s.Id].Max + slack, $"{which}: {Name(s.Id)} Abnutzung {share:0.00} außerhalb {wear[s.Id]}");
                        Assert.True(s.Count == 1, $"{which}: {Name(s.Id)} mit Abnutzung stapelt sich nicht");
                    }
                }
                signatures.Add(string.Join(",", slots.Select(s => $"{s.Id}x{s.Count}:{s.Data}")));
            }
            Assert.True(signatures.Count >= 250, $"{which}: nur {signatures.Count} verschiedene Truhen von 300");
            Assert.True(most <= Loot.Slots, $"{which}: mehr Stapel als Felder");
        }
    }

    [Test]
    public static void EveryEntryTurnsUpAndSeedsChangeTheChest()
    {
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            var seen = new HashSet<ushort>();
            int worn = 0, total = 0;
            for (int i = 0; i < 4000; i++)
            {
                foreach (var s in Loot.Fill(epoch, rich, 1234, new BlockPos(i * 7, 64, i * 3 - 900)).Where(s => !s.IsEmpty))
                {
                    seen.Add(s.Id);
                    if (ItemRegistry.Get(s.Id).Durability > 0 && !IsCrest(s.Id)) { total++; worn += s.Data > 0 ? 1 : 0; }
                }
            }
            var missing = Loot.ItemsOf(epoch, rich).Where(i => !seen.Contains(i)).Select(Name).ToList();
            Assert.True(missing.Count == 0, $"{epoch} {(rich ? "reich" : "gewöhnlich")}: nie gefunden in 4000 Truhen: {string.Join(", ", missing)}");
            Assert.True(total > 400 && worn > total * 0.9, $"{epoch} {(rich ? "reich" : "gewöhnlich")}: {worn} von {total} Fundstücken abgenutzt");
        }
        // andere Startzahl, anderer Ort, andere Güte, andere Epoche: eine andere Truhe
        var pos = new BlockPos(100, 70, -200);
        string Sig(ItemStack[] s) => string.Join(",", s.Select(x => $"{x.Id}x{x.Count}:{x.Data}"));
        int differs = 0;
        for (int seed = 1; seed <= 40; seed++)
            if (Sig(Loot.Fill(Epoch.Iron, true, seed, pos)) != Sig(Loot.Fill(Epoch.Iron, true, seed + 1, pos))) differs++;
        Assert.True(differs >= 38, $"{differs} von 40 Startzahlen geben eine andere Truhe");
        Assert.True(Sig(Loot.Fill(Epoch.Iron, true, 5, pos)) != Sig(Loot.Fill(Epoch.Iron, false, 5, pos)) && Sig(Loot.Fill(Epoch.Iron, true, 5, pos)) != Sig(Loot.Fill(Epoch.Bronze, true, 5, pos)),
            "Güte und Epoche zählen");
    }

    [Test]
    public static void SetsComeWithEveryPieceOnceAndNothingOverwritesAnything()
    {
        // ein Satz bringt alle seine Teile mit; die Felder bleiben unverwechselt, auch wenn mehrere Sätze fallen
        var richIron = Loot.Table(Epoch.Iron, true).Where(e => e.Also is not null).ToList();
        Assert.True(richIron.Count >= 1, "die reiche Eisenzeit hat ganze Sätze");
        int checkedSets = 0;
        foreach (var epoch in Epochs)
        foreach (bool rich in new[] { false, true })
        {
            // nur Sätze, deren Hauptstück sonst nirgends in der Tabelle steht (sonst könnte es auch einzeln gefallen sein)
            var table = Loot.Table(epoch, rich);
            var sets = table.Where(e => e.Also is not null && !table.Any(o => !ReferenceEquals(o, e) && o.Items.Contains(e.Item))).ToList();
            if (rich is false) Assert.True(table.All(e => e.Also is null), $"{epoch}: gewöhnliche Truhen haben keine ganzen Sätze");
            for (int i = 0; i < 1500 && sets.Count > 0; i++)
            {
                var slots = Loot.Fill(epoch, rich, 99, new BlockPos(i * 5, 50, i * 11));
                foreach (var e in sets)
                    if (slots.Any(s => !s.IsEmpty && s.Id == e.Item) && slots.Count(s => !s.IsEmpty) < Loot.Slots - 6)
                    {
                        checkedSets++;
                        foreach (ushort part in e.Also!) Assert.True(slots.Any(s => s.Id == part), $"{epoch}: Satzteil {Name(part)} fehlt zu {Name(e.Item)}");
                    }
            }
        }
        Assert.True(checkedSets >= 30, $"nur {checkedSets} Sätze geprüft");
    }
}
