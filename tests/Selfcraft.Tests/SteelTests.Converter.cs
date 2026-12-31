using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Konverter, Kokille und Gießpfanne auf dem Server.</summary>
public static partial class SteelTests
{
    /// <summary>Boden, zwei Böcke in Ost-West-Richtung und die Birne dazwischen; vorn (Süden) steht Anna. Zurück kommt die Birne.</summary>
    private static BlockPos Converter(Game g, int molds = 1)
    {
        var v = g.At;
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
            for (int z = -1; z <= 4; z++) parts.Add((v.Offset(x, -1, z), BlockIds.Stone));
        foreach (int s in (int[])[-1, 1]) parts.AddRange([(v.Offset(s, 0, 0), SteelIds.Stand), (v.Offset(s, 1, 0), SteelIds.StandTop)]);
        parts.AddRange([(v, SteelIds.Vessel), (v.Offset(0, 1, 0), SteelIds.VesselTop)]);
        for (int i = 0; i < molds; i++) parts.Add((v.Offset(-i, 0, 1), SteelIds.Mold));
        g.Set([.. parts]);
        g.Stand(v.Offset(0, 0, 3), 0);
        return v;
    }

    /// <summary>Dampfmaschine, sie treibt nach Osten ein Gebläse, das in den westlichen Bock bläst.</summary>
    private static void Blower(Game g, BlockPos v)
    {
        BlockPos blower = v.Offset(-2, 0, 0), at = v.Offset(-3, 0, 0);
        g.Server.SetBlocks((at.Offset(-1, -1, 0), BlockIds.Stone), (at.Offset(1, -1, 0), BlockIds.Stone), (at.Offset(0, -1, -1), BlockIds.Stone), (at.Offset(0, -1, 1), BlockIds.Stone),
            (at.Offset(0, -2, 0), BlockIds.Stone), (at.Offset(0, -1, 0), BlockIds.Water), (at, Facings.Make(BlockIds.SteamEngine, 1)), (blower, Facings.Make(BlockIds.BlastFurnace, 3)));
        g.Wait(() => Facings.Base(g.Block(blower)) == BlockIds.BlastFurnace, "Gebläse steht");
        g.Server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        g.Server.LightForTest(at);
        g.Wait(() => g.Server.PowerAt(blower).Supply == Mechanics.SteamEnginePower, "Kraft am Gebläse");
    }

    private static BlowView? Pear(Game g, BlockPos v) => Converting.View(g.Anna.Displays.GetValueOrDefault(v));

    private static void Tilt(Game g, BlockPos v, bool upright)
    {
        g.Hand(0);
        g.Anna.UseBlock(v.Offset(1, 0, 0)); // am Bock sitzt das Handrad
        g.Wait(() => Pear(g, v)?.Upright == upright, upright ? "aufgerichtet" : "umgelegt");
    }

    [Test]
    public static void AirMakesSteelInMinutes()
    {
        using var g = new Game();
        var v = Converter(g, molds: 2);
        Blower(g, v);
        g.Server.SetSteelForTest(v, 1400, 20);
        Tilt(g, v, true);
        g.Wait(() => Pear(g, v) is { Blowing: true } && SteelIds.IsHot(g.Block(v)) && SteelIds.IsHot(g.Block(v.Offset(0, 1, 0))), "bläst und leuchtet");
        g.Wait(() => g.Server.SteelForTest(v)!.Value.Progress >= Converting.Ready, "die Flamme fällt zusammen", 30);
        Tilt(g, v, false);
        var (steel, _, slag) = Converting.Outcome(20, 1);
        g.Wait(() => g.Count(v.Offset(0, 0, 1), SteelIngot) + g.Count(v.Offset(-1, 0, 1), SteelIngot) == steel, "der Stahl läuft in beide Kokillen und erstarrt", 40);
        Assert.True(g.Count(v, ItemIds.Slag) == slag && g.Server.SteelForTest(v) is { Setting: 0, Setting2: 0 }, "Schlacke bleibt in der Birne, sonst ist sie leer");
        Assert.Equal(Converting.MoldCapacity, g.Count(v.Offset(0, 0, 1), SteelIngot), "die erste ist voll");
        // heiß: nur mit der Zange
        g.Hand(0);
        g.Anna.UseBlock(v.Offset(0, 0, 1));
        g.Wait(() => g.LastChat.Contains("Zange"), "zu heiß für die Hand");
        g.Hand(new ItemStack(ItemRegistry.All.First(d => Tongs.Is(d.Id)).Id, 1));
        g.Anna.UseBlock(v.Offset(0, 0, 1));
        g.Ticks(10);
    }

    [Test]
    public static void SteamBlowsToo()
    {
        using var g = new Game();
        var v = Converter(g);
        // Kessel im Boden westlich, vom Dom läuft die Leitung in den Fuß des Bocks
        BlockPos front = v.Offset(-3, -1, 0);
        g.Server.SetBlocks((front, Steam.Boiler(1, false, false)), (PowerNet.Step(front, PowerNet.FacingDir(1)), Steam.Boiler(1, true, false)),
            (v.Offset(-3, 0, 0), BlockIds.SteamMain), (v.Offset(-2, 0, 0), BlockIds.SteamMain));
        g.Wait(() => g.Block(v.Offset(-2, 0, 0)) == BlockIds.SteamMain, "Leitung liegt");
        g.Server.SetPressureForTest(front, 0.9);
        g.Server.SetSteelForTest(v, 1400, 4);
        g.Ticks(30);
        Assert.True(g.Server.SteamNetForTest(front) is { Wanted: 0 }, "liegend braucht er keinen Dampf");
        Tilt(g, v, true);
        g.Wait(() => Pear(g, v) is { Blowing: true, Blown: > 0.05 }, "der Dampf treibt den Wind");
        Assert.Equal(Converting.WindSteam, g.Server.SteamNetForTest(front)!.Value.Wanted, "ein Bock nimmt den Dampf");
        Assert.True(Steam.IsUser(SteelIds.Stand) && !Steam.IsUser(SteelIds.StandTop), "der Fuß nimmt Dampf");
        for (int f = 0; f < 4; f++)
        {
            var (ax, az) = Converting.Axis(f);
            for (int d = 0; d < 6; d++)
            {
                var p = PowerNet.Step(new BlockPos(0, 0, 0), d);
                Assert.Equal(p.Y == 0 && System.Math.Abs(p.X) == System.Math.Abs(ax) && System.Math.Abs(p.Z) == System.Math.Abs(az), (Steam.Ports((ushort)(SteelIds.Stand + f)) >> d & 1) != 0, $"Anschluss {f}/{d}");
            }
        }
    }

    [Test]
    public static void SolidPigIronMeltsWithCoke()
    {
        using var g = new Game();
        var v = Converter(g);
        Blower(g, v);
        g.Hand(ItemIds.PigIron, 12);
        g.Anna.UseBlock(v);
        g.Wait(() => g.Count(v, ItemIds.PigIron) == 12, "Roheisen liegt darin");
        g.Hand(ItemIds.Coke, 5);
        g.Anna.UseBlock(v.Offset(0, 1, 0));
        g.Wait(() => g.Count(v, ItemIds.Coke) == 5, "Koks auch");
        g.Hand(BlockIds.Torch);
        g.Anna.Ignite(v, false);
        g.Anna.Ignite(v, true);
        g.Wait(() => g.Server.SteelForTest(v) is { Setting: 12 }, "eingeschmolzen", 30);
        Assert.Equal(2, g.Count(v, ItemIds.Coke), $"je Koks {Converting.PigsPerCoke} Roheisen");
        // aufrichten geht auch so, und danach kommt nichts mehr hinein
        Tilt(g, v, true);
        g.Hand(ItemIds.PigIron, 3);
        g.Anna.UseBlock(v);
        g.Wait(() => g.LastChat.Contains("umlegen"), "erst umlegen");
        Assert.Equal(3, g.Held.Count, "nichts genommen");
    }

    /// <summary>Hochofen → Gießpfanne → Konverter, und eine erstarrte Pfanne gibt alles zurück.</summary>
    [Test]
    public static void TheLadleCarriesLiquidIron()
    {
        using var g = new Game(speed: 1);
        var v = Converter(g);
        BlockPos hearth = v.Offset(-2, 0, 3), tap = v.Offset(-1, 0, 3);
        g.Server.SetBlocks((hearth, BlockIds.BlastHearth), (tap, BlockIds.TapHole));
        g.Wait(() => g.Block(tap) == BlockIds.TapHole, "Stichloch");
        g.Put(hearth, ContainerRules.OutputSlot, ItemIds.PigIron, 20);
        g.Hand(SteelIds.EmptyLadle);
        g.Anna.UseBlock(tap);
        g.Wait(() => g.LastChat.Contains("kalt"), "kalt läuft nichts");
        g.Server.SetFurnaceTemperatureForTest(hearth, 1500);
        g.Anna.UseBlock(tap);
        g.Wait(() => g.Held.Id == SteelIds.FullLadle && Ladle.Units(g.Held) == 16 && g.Count(hearth, ItemIds.PigIron) == 4, "16 Roheisen in der Pfanne");
        g.Anna.UseBlock(v);
        g.Wait(() => g.Held.Id == SteelIds.EmptyLadle && g.Server.SteelForTest(v) is { Setting: 16, Temperature: > 1300 }, "ausgegossen");
        // nur noch vier passen hinein
        g.Server.SetSteelForTest(v, 1400, 44);
        g.Hand(Ladle.Full(10, 1400));
        g.Anna.UseBlock(v);
        g.Wait(() => g.Server.SteelForTest(v) is { Setting: 48 } && Ladle.Units(g.Held) == 6, "der Rest bleibt in der Pfanne");
        g.Hand(Ladle.Full(6, 800));
        g.Anna.UseBlock(v);
        g.Wait(() => g.Held.Id == SteelIds.EmptyLadle && g.Have(ItemIds.PigIron) == 6, "erstarrt: sechs Barren zurück");
    }

    [Test]
    public static void ItHangsBetweenTwoStands()
    {
        using var g = new Game();
        var v = g.At;
        for (int x = -2; x <= 2; x++)
            for (int z = -1; z <= 4; z++) g.Server.SetBlocks((v.Offset(x, -1, z), BlockIds.Stone));
        g.Stand(v.Offset(0, 0, 3), 0);
        void Place(BlockPos p, ushort item)
        {
            g.Hand(item, 1);
            g.Anna.RequestPlace(p);
        }
        Place(v, SteelIds.Vessel);
        g.Wait(() => g.LastChat.Contains("Lagerb"), "ohne Böcke hängt sie nicht");
        Assert.True(g.Held.Count == 1 && g.Block(v) == BlockIds.Air, "bleibt in der Hand");
        foreach (int s in (int[])[-1, 1])
        {
            Place(v.Offset(s, 0, 0), SteelIds.Stand);
            g.Wait(() => SteelIds.IsStand(g.Block(v.Offset(s, 0, 0))) && SteelIds.IsTop(g.Block(v.Offset(s, 1, 0))), "Bock steht, zwei hoch");
        }
        Place(v, SteelIds.Vessel);
        g.Wait(() => g.Block(v) == SteelIds.Vessel && g.Block(v.Offset(0, 1, 0)) == SteelIds.VesselTop, "jetzt hängt sie, die Mündung zu Anna");
        // Bock weg: Die Birne fällt, das flüssige Eisen liegt als Barren da
        g.Server.SetSteelForTest(v, 1400, 9, 0);
        g.Hand(ToolItem());
        g.Anna.RequestBreak(v.Offset(1, 1, 0));
        g.Wait(() => g.Block(v) == BlockIds.Air && g.Block(v.Offset(0, 1, 0)) == BlockIds.Air && g.Block(v.Offset(1, 0, 0)) == BlockIds.Air, "alles weg");
        g.Wait(() => g.Have(SteelIds.Vessel) == 1 && g.Have(SteelIds.Stand) == 1 && g.Have(ItemIds.PigIron) == 9, "einmal Birne, einmal Bock, neun Roheisen");
    }

    [Test]
    public static void TooEarlyTooLateAndCold()
    {
        using var g = new Game();
        var v = Converter(g, molds: 0);
        // zu früh: nichts geschehen
        g.Server.SetSteelForTest(v, 1500, 20, progress: 0.2, phase: 1);
        g.Wait(() => Pear(g, v) is { Upright: true }, "steht");
        Tilt(g, v, false);
        Assert.True(g.Server.SteelForTest(v) is { Setting: 20, Setting2: 0 }, "noch Roheisen");
        // etwas zu früh: ein Teil bleibt
        g.Server.SetSteelForTest(v, 1600, 20, progress: 0.75, phase: 1);
        g.Wait(() => Pear(g, v) is { Upright: true }, "steht wieder");
        Tilt(g, v, false);
        var o = Converting.Outcome(20, 0.75);
        Assert.True(o.Pig > 0 && g.Server.SteelForTest(v) is { } s && s.Setting == o.Pig && s.Setting2 == o.Steel, "Stahl und Roheisen");
        // mit Stahl darin lässt sie sich nicht aufrichten
        g.Hand(0);
        g.Anna.UseBlock(v.Offset(1, 0, 0));
        g.Wait(() => g.LastChat.Contains("Kokille"), "erst ausgießen");
        // erstarrt: mit der Hand herausbrechen, nichts geht verloren
        g.Server.SetSteelForTest(v, 300, 0, 13);
        g.Wait(() => Pear(g, v) is { Steel: 13, Temperature: < 400 }, "erstarrt");
        g.Hand(0);
        g.Anna.UseBlock(v);
        g.Wait(() => g.Have(SteelIngot) == 13 && g.Server.SteelForTest(v) is { Setting2: 0 }, "dreizehn Barren herausgebrochen");
    }

    [Test]
    public static void APourSurvivesARestartAndHoppersEmptyMolds()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos v;
            using (var g = new Game(dir))
            {
                v = Converter(g, molds: 0);
                g.Server.SetSteelForTest(v, 1600, 0, 18);
                g.Ticks(5);
            }
            using (var g = new Game(dir, v))
            {
                g.Wait(() => Pear(g, v) is { Steel: 18 }, "der Stahl ist noch in der Birne");
                BlockPos mold = v.Offset(0, 0, 1), hopper = mold.Offset(0, -1, 0), chest = mold.Offset(0, -2, 0);
                g.Server.SetBlocks((chest, BlockIds.Chest), (hopper, BlockIds.Hopper), (mold, SteelIds.Mold));
                g.Wait(() => g.Count(chest, SteelIngot) == 18, "der Trichter leert die Kokille, bis alles in der Truhe ist", 90);
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
