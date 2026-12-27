using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erzsuche der Steinzeit: Die Waschpfanne verrät das Erz der Gegend, aus der ihr Sand stammt.</summary>
public static class PanTraceTests
{
    private static readonly int C = WorldConstants.WorldCenter;

    private static byte[] Levels(int copper = 0, int tin = 0, int iron = 0, int coal = 0, int gold = 0)
    {
        var l = new byte[OreScan.Kinds.Length];
        (l[OreScan.Copper], l[OreScan.Tin], l[OreScan.Iron], l[OreScan.Coal], l[OreScan.Gold]) = ((byte)copper, (byte)tin, (byte)iron, (byte)coal, (byte)gold);
        return l;
    }

    private static double Chance(byte[] levels, ushort item) => Panning.Chances(levels).Where(c => c.Item == item).Sum(c => c.Chance);

    [Test]
    public static void ThePanRemembersWhereItsSandCameFrom()
    {
        var rng = new Random(3);
        for (int i = 0; i < 4000; i++)
        {
            // überall in der Welt, auch am Rand und bei negativen Zahlen; der Spieler steht irgendwo bis 16000 Blöcke daneben
            int x = rng.Next(-20, WorldConstants.DefaultWorldSize), z = rng.Next(-20, WorldConstants.DefaultWorldSize);
            int px = x + rng.Next(-16000, 16001), pz = z + rng.Next(-16000, 16001);
            var pan = Panning.Filled(i % 2 == 0 ? ItemIds.WashPanSand : ItemIds.WashPanGravel, x, z);
            Assert.True(pan.Data == 0 && pan.Extra > 0, "die Abnutzungsanzeige zählt weiter die Durchgänge");
            Assert.Equal((x, z), Panning.OriginOf(pan with { Data = i % Panning.Passes }, px, pz)!.Value, $"gesehen von {px} | {pz}");
        }
        Assert.True(Panning.OriginOf(new ItemStack(ItemIds.WashPanSand, 1, 3), C, C) is null, "eine Pfanne aus einem alten Spielstand weiß es nicht");
        Assert.True(Panning.OriginOf(new ItemStack(ItemIds.WashPan, 1, 0, Panning.Filled(ItemIds.WashPanSand, 1, 1).Extra), C, C) is null, "eine leere Pfanne auch nicht");
    }

    [Test]
    public static void MoreOreNearbyMeansMoreInThePan()
    {
        var heavy = new[] { (ItemIds.CopperNugget, OreScan.Copper), (ItemIds.Cassiterite, OreScan.Tin), (ItemIds.IronOreChunk, OreScan.Iron), (ItemIds.Coal, OreScan.Coal), (ItemIds.GoldNugget, OreScan.Gold),
            (ItemIds.Sphalerite, OreScan.Zinc), (ItemIds.Bismuthinite, OreScan.Bismuth) };
        foreach (var (item, ore) in heavy)
        {
            double last = -1;
            for (int level = 0; level <= OreTraces.MaxLevel; level++)
            {
                var levels = new byte[OreScan.Kinds.Length];
                levels[ore] = (byte)level;
                double c = Chance(levels, item);
                Assert.True(c > last, $"{ItemRegistry.Get(item).Name}: Stufe {level} bringt mehr als {level - 1} ({last:P1} → {c:P1})");
                last = c;
                foreach (var (other, _) in heavy)
                    if (other != item) Assert.Equal(Chance([], other), Chance(levels, other), $"{ItemRegistry.Get(item).Name} ändert nichts an {ItemRegistry.Get(other).Name}");
            }
        }
        var all = Panning.Chances([.. Enumerable.Repeat((byte)5, OreScan.Kinds.Length)]);
        Assert.True(all.Sum(c => c.Chance) < 1, $"auch wo alles liegt, bleibt ein Durchgang mal leer ({all.Sum(c => c.Chance):P0})");
        Assert.True(Panning.Chances([]).SequenceEqual(Panning.Table) && Panning.Chances(Levels()).SequenceEqual(Panning.Table), "ohne Spur gilt die Grundtabelle");
        Assert.True(!Panning.Table.Any(t => t.Item is ItemIds.IronOreChunk or ItemIds.Coal), "Eisenerz und Kohle nur, wo etwas liegt");
        // „kann ich nicht sagen“ (255) ist keine Stufe
        Assert.True(Panning.Chances([255, 255, 255, 255, 255, 255, 255]).SequenceEqual(Panning.Table), "unbekannt zählt wie keine Spur");

        // die Ausbeute selbst, gewürfelt
        var rng = new Random(11);
        var rich = Levels(copper: 5, iron: 3);
        const int n = 40000;
        int copper = 0, iron = 0;
        for (int i = 0; i < n; i++)
        {
            var f = Panning.Roll(rng, rich);
            if (f.Id == ItemIds.CopperNugget) copper++;
            if (f.Id == ItemIds.IronOreChunk) iron++;
        }
        Assert.True(Math.Abs(copper / (double)n - Chance(rich, ItemIds.CopperNugget)) < 0.01, $"Kupfer auf dem Lager {copper / (double)n:P1}");
        Assert.True(Math.Abs(iron / (double)n - Chance(rich, ItemIds.IronOreChunk)) < 0.005, $"Eisenerz {iron / (double)n:P1}");
    }

    /// <summary>Der Einstieg in die Kupferzeit geht überall: Auch wo kein Kupfer liegt, reicht Waschen für den ersten Barren.</summary>
    [Test]
    public static void CopperAgeCanBeReachedEverywhere()
    {
        double Blocks(int level) => Casting.UnitsPerIngot / (double)Casting.UnitsPerNugget / (Chance(Levels(copper: level), ItemIds.CopperNugget) * Panning.Passes);
        for (int level = 0; level <= OreTraces.MaxLevel; level++)
            Console.WriteLine($"    Stufe {level}: {Chance(Levels(copper: level), ItemIds.CopperNugget) * Panning.Passes:0.00} Kupferbrocken je Block, ein Barren aus {Blocks(level):0.0} Blöcken "
                + $"in {Blocks(level) * Panning.Passes * Panning.Seconds / 60:0} min");
        Assert.True(Blocks(0) <= 16.7, $"ohne Spur nicht seltener als früher überall (1/6,67 je Durchgang): ein Barren aus {Blocks(0):0.0} Blöcken Sand");
        Assert.True(Blocks(OreTraces.MaxLevel) < 10, $"auf dem Lager: ein Barren aus {Blocks(OreTraces.MaxLevel):0} Blöcken");

        // Mittel über viele Orte zweier Welten: wer irgendwo wäscht, steht nicht schlechter da als früher
        double sum = 0;
        int places = 0, better = 0;
        foreach (int seed in new[] { 4711, 99 })
        {
            var gen = new TerrainGenerator(seed);
            var rng = new Random(seed);
            for (int i = 0; i < 300; i++, places++)
            {
                double c = Chance(OreTraces.At(gen, C + rng.Next(-1500, 1500), C + rng.Next(-1500, 1500)), ItemIds.CopperNugget);
                sum += c;
                if (c >= 1 / 6.67) better++;
            }
        }
        Console.WriteLine($"    im Mittel {sum / places:P1} je Durchgang (früher überall {1 / 6.67:P1}); an {100 * better / places} % der Orte mindestens so viel wie früher");
        Assert.Equal(places, better, "nirgends weniger Kupfer als früher");
        Assert.True(sum / places < 0.20, $"im Mittel nur etwas mehr als früher ({sum / places:P1})");
    }

    [Test]
    public static void GrainsShowTheThreeStrongestOres()
    {
        static string Text(int extra) => string.Join(", ", Panning.GrainsOf(extra).Select(g => $"{OreScan.Kinds[g.Ore].Name} {g.Amount}").Order());
        Assert.Equal("", Text(Panning.Grains([])), "ohne Herkunft keine Körner");
        Assert.Equal("", Text(Panning.Grains(Levels())), "keine Spur, keine Körner");
        Assert.Equal("Kupfer 1", Text(Panning.Grains(Levels(copper: 1))), "schon Stufe 1 ist zu sehen");
        for (int level = 1; level <= OreTraces.MaxLevel; level++)
            Assert.Equal($"Eisen {(level >= Panning.MuchFrom ? 2 : 1)}", Text(Panning.Grains(Levels(iron: level))), $"Stufe {level}");
        Assert.Equal("Eisen 2, Kohle 2, Zinn 1", Text(Panning.Grains(Levels(copper: 1, tin: 2, iron: 4, coal: 5, gold: 1))), "von fünf Sorten die drei stärksten");
        Assert.Equal("Gold 1, Kupfer 1, Zinn 1", Text(Panning.Grains(Levels(1, 1, 1, 1, 1))), "bei gleicher Stufe die seltenen");
        // Salpeter und Phosphorit schwimmen fort, Salz löst sich
        Assert.Equal("", Text(Panning.Grains([0, 0, 0, 0, 3, 3, 0, 3])), "Salpeter, Phosphorit und Salz geben keine Körner");

        // die Probe sagt genau das, was man sieht
        var sample = Panning.Sample(Levels(copper: 1, tin: 2, iron: 4, coal: 5));
        byte u = OreTraces.Unknown;
        Assert.Equal(string.Join(" ", new byte[] { u, 2, 4, 4, u, u, 0, u, 0, 0, 0, u, 0, u, u }), string.Join(" ", sample), "Kupfer geht als vierte Sorte unter: unbekannt, nicht „nichts“");
        Assert.True(Enumerable.Range(0, 6).SelectMany(l => Panning.Sample(Levels(l, l, l, l, l))).All(l => l is 0 or 2 or 4 or OreTraces.Unknown), "nur nichts, etwas, viel");
    }

    [Test]
    public static void GrainsLieOnThePanFloor()
    {
        int few = Panning.Grains(Levels(copper: 1)), much = Panning.Grains(Levels(copper: 5)), three = Panning.Grains(Levels(tin: 4, coal: 4, gold: 1));
        Assert.Equal(0, Models.PanGrains(0).Count, "blanke Pfanne");
        Assert.True(Models.PanGrains(much).Count >= 2 * Models.PanGrains(few).Count && Models.PanGrains(few).Count >= 3, "höhere Stufe, deutlich mehr Körner");
        Assert.Equal(Models.FewGrains + 2 * Models.ManyGrains, Models.PanGrains(three).Count, "drei Sorten nebeneinander");

        // jede Sorte hat ihre eigene Farbe
        var tones = new List<(double R, double G, double B)>();
        foreach (int ore in Panning.GrainOres)
        {
            var levels = new byte[OreScan.Kinds.Length];
            levels[ore] = 5;
            var tiles = Models.PanGrains(Panning.Grains(levels)).Select(b => b.Tile).Distinct().ToList();
            Assert.Equal(1, tiles.Count, $"{OreScan.Kinds[ore].Name}: eine Kachel");
            var px = Enumerable.Range(0, 256).Select(i => TextureAtlas.PixelHi(tiles[0], i % 16 * 2, i / 16 * 2)).ToList();
            tones.Add((px.Average(p => p.R), px.Average(p => p.G), px.Average(p => p.B)));
        }
        var (gold, tin, copper, iron, coal) = (tones[0], tones[1], tones[2], tones[3], tones[4]);
        Assert.True(copper.G > copper.R + 60 && copper.G > copper.B + 30, $"Kupfer grün {copper}");
        Assert.True(iron.R > iron.G + 60 && iron.R > iron.B + 60, $"Eisen rostrot {iron}");
        Assert.True(gold.R > 200 && gold.G > 150 && gold.B < 110, $"Gold gelb {gold}");
        Assert.True(tin.R < 60 && coal.R < 40, $"Zinnstein {tin} und Kohle {coal} schwarz");

        for (int extra = 0; extra < 1 << (2 * Panning.GrainOres.Length); extra++)
        {
            if (Panning.GrainsOf(extra).Count() > Panning.MaxGrainKinds) continue;
            var grains = Models.PanGrains(extra);
            foreach (var g in grains)
            {
                float dx = (g.X0 + g.X1) / 2 - 8, dz = (g.Z0 + g.Z1) / 2 - 8, reach = MathF.Sqrt(dx * dx + dz * dz) + MathF.Sqrt((g.X1 - g.X0) * (g.X1 - g.X0) + (g.Z1 - g.Z0) * (g.Z1 - g.Z0)) / 2;
                Assert.True(reach < 4.5f && g.Y0 < 8.16f && g.Y1 is > 8.6f and < 9.6f, $"Korn liegt auf dem Boden, nicht in der Wand und nicht über dem Rand (Abstand {reach:0.0}, {g.Y0}–{g.Y1})");
            }
        }
        // drei volle Haufen: nichts flimmert
        var mesh = Models.PanMesh(three);
        var labels = Enumerable.Range(0, mesh.VertexCount / 24).Select(i => $"Quader {i}").ToList();
        var hits = FlickerTests.Pairs(mesh, labels).ToList();
        Assert.True(hits.Count == 0, $"{hits.Count} Flächen übereinander, etwa {hits.FirstOrDefault()}");
    }

    /// <summary>Im Spiel: Die Pfanne wäscht nach der Stelle, wo der Sand lag, nicht nach der, wo man steht; danach zeigt sie die Körner und meldet die Probe.</summary>
    [Test]
    public static void WashingTellsAboutTheSandNotAboutTheWater()
    {
        using var rig = new LampTests.Rig();
        var server = rig.Server;
        server.Info.Settings.FallingBlocks = false; // der Sand hängt hier in der Luft
        var feet = rig.O;
        // eine Stelle in der Nähe mit viel Kupfer oder Eisen, die sich von der Waschstelle unterscheidet
        var here = Panning.Grains(server.TracesForTest(feet.X, feet.Z, pan: true));
        var deposit = server.Generator.DepositsNear(feet.X, feet.Z, 900).First(d => d.Kind == DepositKind.Copper && Panning.Grains(server.TracesForTest(d.X, d.Z)) != here);
        var levels = server.TracesForTest(deposit.X, deposit.Z, pan: true);
        Assert.Equal(OreTraces.MaxLevel, (int)levels[OreScan.Copper], "genau über dem Kupferlager");

        var sand = rig.At(2, -1);
        rig.Build((sand.Offset(0, -1, 0), BlockIds.Stone), (sand, BlockIds.Sand), (sand.Offset(0, 1, 0), BlockIds.Air), (feet.Offset(0, -1, 0), BlockIds.Water));
        rig.Hold(ItemIds.WashPan, 1);
        rig.Client.UseBlock(sand);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.WashPanSand, rig.Pump, "Pfanne gefüllt");
        Assert.Equal((sand.X, sand.Z), Panning.OriginOf(rig.Client.Inventory[0], feet.X, feet.Z)!.Value, "die Pfanne merkt sich den Sandblock");

        void LastPass(ItemStack pan, string what)
        {
            server.SetSlotForTest("Anna", 0, pan with { Data = Panning.Passes - 1 });
            Assert.Eventually(() => rig.Client.Inventory[0].Data == Panning.Passes - 1, rig.Pump, "fast leer");
            rig.Client.Pan(false);
            Assert.Eventually(() => server.FinishPanTimeForTest("Anna"), rig.Pump, "Durchgang begonnen"); // die Haltezeit selbst prüft StartTests.PanSandInWater
            rig.Client.Pan(true);
            Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.WashPan, rig.Pump, what);
        }

        // eine Pfanne aus einem alten Spielstand: weiß nichts, wäscht aber zu Ende, ohne Körner und ohne Probe
        LastPass(new ItemStack(ItemIds.WashPanSand, 1), "alte Pfanne ausgewaschen");
        Assert.True(rig.Client.Inventory[0] is { Data: 0, Extra: 0 } && server.LastSampleForTest("Anna") is null, "alte Pfanne: blank und ohne Probe");

        LastPass(Panning.Filled(ItemIds.WashPanSand, deposit.X, deposit.Z), "Sand vom Lager ausgewaschen");
        Assert.Equal(Panning.Grains(levels), rig.Client.Inventory[0].Extra, "Körner vom Lager, nicht von der Waschstelle");
        Assert.True(Panning.GrainsOf(rig.Client.Inventory[0].Extra).Contains((OreScan.Copper, 2)), "viel Kupfer");
        var sample = server.LastSampleForTest("Anna");
        Assert.True(sample is { Source: SampleSource.Pan } && (sample.X, sample.Z) == (deposit.X, deposit.Z) && sample.Levels.SequenceEqual(Panning.Sample(levels)), "Probe gemeldet, mit der Stelle des Sands");

        // Die Körner bleiben, bis die Pfanne neu gefüllt wird
        rig.Client.SelectSlot(1);
        rig.Client.SelectSlot(0);
        rig.Build((sand, BlockIds.Gravel));
        Assert.Equal(Panning.Grains(levels), rig.Client.Inventory[0].Extra, "Körner noch da");
        rig.Client.UseBlock(sand);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.WashPanGravel, rig.Pump, "neu gefüllt");
        Assert.Equal((sand.X, sand.Z), Panning.OriginOf(rig.Client.Inventory[0], feet.X, feet.Z)!.Value, "neue Herkunft statt der alten Körner");
    }
}
