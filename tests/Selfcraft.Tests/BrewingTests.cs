using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Fassrezepte mit Wartezeit: Stand, Anzeige, Pause, Nachlegen und das volle Ergebnisfeld.</summary>
public static class BrewingTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Tub(ItemStack input = default, ItemStack tank = default, ItemStack done = default) => [input, done, tank, ItemStack.Empty];

    [Test]
    public static void TheBarrelTellsWhatComesOutAndWhatIsMissing()
    {
        Assert.Equal((BrewStand.Runs, 8, 0), Barrels.StandOf(Tub(S(ItemIds.CassavaRaw, 8), S(ItemIds.WaterLiquid, 10))), "acht Maniok in zehn Litern");
        Assert.Equal((BrewStand.Runs, 10, 0), Barrels.StandOf(Tub(S(ItemIds.CassavaRaw, 12), S(ItemIds.WaterLiquid, 10))), "das Wasser reicht für zehn");
        Assert.Equal((BrewStand.NeedsItems, 0, 1), Barrels.StandOf(Tub(S(ItemIds.Wheat, 3), S(ItemIds.WaterLiquid, 10))), "vier Körner je Liter");
        Assert.Equal((BrewStand.NeedsItems, 10, 3), Barrels.StandOf(Tub(S(ItemIds.Malt, 7), S(ItemIds.WaterLiquid, 10))), "Malz für die ganze Flüssigkeit");
        Assert.Equal(BrewStand.Blocked, Barrels.StandOf(Tub(S(ItemIds.CassavaRaw, 8), S(ItemIds.WaterLiquid, 10), S(ItemIds.Quark))).Stand, "anderes liegt im Weg");
        Assert.Equal(BrewStand.TooMuch, Barrels.StandOf(Tub(S(ItemIds.HerbYarrow, 60), S(ItemIds.VodkaLiquid, 30))).Stand, "daraus würden 60 l");
        Assert.Equal(BrewStand.None, Barrels.StandOf(Tub(S(ItemIds.Malt, 7), S(ItemIds.MilkLiquid, 5))).Stand, "Malz in Milch gibt nichts");
        Assert.Equal(BrewStand.None, Barrels.StandOf(Tub(default, S(ItemIds.WaterLiquid, 5))).Stand, "ohne Zutat");

        string maniok = ItemRegistry.Get(ItemIds.CassavaSoaked).Name;
        Assert.Equal($"8 {maniok} in 12 Spielstunden.", Barrels.BrewText(Tub(S(ItemIds.CassavaRaw, 8), S(ItemIds.WaterLiquid, 10)), 0.5), "Restzeit");
        Assert.Equal("10 l Würze in 2 Spielstunden.", Barrels.BrewText(Tub(S(ItemIds.Malt, 10), S(ItemIds.WaterLiquid, 10)), 0), "Liter");
        Assert.Equal("Es fehlen 3 Malz für 10 l.", Barrels.BrewText(Tub(S(ItemIds.Malt, 7), S(ItemIds.WaterLiquid, 10)), 0), "was fehlt");
        Assert.Equal("Angehalten: Es fehlen 3 Malz für 10 l.", Barrels.BrewText(Tub(S(ItemIds.Malt, 7), S(ItemIds.WaterLiquid, 10)), 0.4), "mittendrin");
        Assert.Equal("Malz braucht Wasser.", Barrels.BrewText(Tub(S(ItemIds.Malt, 7)), 0), "leeres Fass");
        Assert.Equal("", Barrels.BrewText(Tub(S(ItemIds.Cabbage, 7)), 0), "Kohl gehört zum Einlegen");
        Assert.True(Barrels.All.All(r => Barrels.Note(r) is var note && !note.Contains("…") && !note.Contains("  ") && note.EndsWith('.') && note.Contains(Barrels.After(r.Hours))), "jeder Hinweis nennt Zutat, Ergebnis und Zeit");
        Assert.True(Barrels.All.Select(r => (r.Liquid, r.Item)).Distinct().Count() == Barrels.All.Length, "je Flüssigkeit und Zutat ein Rezept");
        Assert.True(Barrels.All.All(r => r.Hours >= 0 && r.OutLiquid == 0 != (r.OutItem == 0)), "Zeiten und genau ein Ergebnis");
        // beim Anschauen steht dasselbe
        Assert.Equal($"{maniok}, noch 20 Stunden", Larder.ContentText(BlockIds.Barrel, [S(ItemIds.CassavaRaw, 8), default, S(ItemIds.WaterLiquid, 10), default, S(ItemIds.CassavaSoaked, 20)]), "Restzeit beim Anschauen");
        Assert.Equal("Es fehlen 3 Malz für 10 l", Larder.ContentText(BlockIds.Barrel, [S(ItemIds.Malt, 7), default, S(ItemIds.WaterLiquid, 10), default, default]), "was fehlt beim Anschauen");
    }

    /// <summary>Wartet, bis der Ansatz im Fass begonnen hat, und stellt dann den Kalender um seine Dauer vor (auch für andere Tests).</summary>
    public static void Ripen(GameServer server, BlockPos barrel, double hours, Action pump)
    {
        Assert.Eventually(() => server.CuringForTest(barrel) is { Progress: > 0 and < 1 }, pump, "der Ansatz läuft");
        server.PassDaysForTest(hours / 24 + 0.001);
    }

    private static void Wait(Rig rig, double days = 0)
    {
        for (int i = 0; i < 20; i++) { rig.Pump(); Thread.Sleep(10); }
        if (days <= 0) return;
        rig.Server.PassDaysForTest(days);
        Wait(rig);
    }

    [Test]
    public static void ItWaitsPausesAndTakesLaterPiecesIntoAccount()
    {
        using var rig = new Rig();
        BlockPos Barrel(int x, ItemStack input, ItemStack tank, ItemStack done = default)
        {
            var at = rig.At(x);
            rig.Build((at.Offset(0, -1, 0), BlockIds.Stone), (at, BlockIds.Barrel));
            rig.Server.PutInContainerForTest(at, Barrels.LiquidSlot, tank);
            rig.Server.PutInContainerForTest(at, Barrels.OutputSlot, done);
            rig.Server.PutInContainerForTest(at, Barrels.InputSlot, input);
            return at;
        }
        ItemStack[] In(BlockPos at) => rig.Server.ContainerSlotsForTest(at);
        double Progress(BlockPos at) => rig.Server.CuringForTest(at)!.Value.Progress;
        void Is(BlockPos at, double progress, string what) => Assert.True(System.Math.Abs(Progress(at) - progress) < 0.03, $"{what}: {Progress(at):0.00} statt {progress:0.00}");
        const double day = Barrels.SoakHours / 24;

        var plain = Barrel(2, S(ItemIds.CassavaRaw, 6), S(ItemIds.WaterLiquid, 10));
        var more = Barrel(-2, S(ItemIds.CassavaRaw, 4), S(ItemIds.WaterLiquid, 20));
        var wort = Barrel(4, S(ItemIds.Malt, 10), S(ItemIds.WaterLiquid, 10));
        var full = Barrel(-4, S(ItemIds.CassavaRaw, 6), S(ItemIds.WaterLiquid, 10), S(ItemIds.CassavaSoaked, ItemRegistry.MaxStack(ItemIds.CassavaSoaked) - 2));
        Wait(rig, Barrels.MashHours / 48); // die Hälfte der Maischzeit
        Is(wort, 0.5, "Würze zur Hälfte");
        rig.Server.PutInContainerForTest(wort, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 12)); // Wasser nachgegossen
        Wait(rig, 0.5);
        Is(wort, 0.5, "angehalten, nicht gelöscht");
        Assert.Equal(ItemIds.WaterLiquid, In(wort)[Barrels.LiquidSlot].Id, "zu wenig Malz für zwölf Liter");
        rig.Server.PutInContainerForTest(wort, Barrels.InputSlot, S(ItemIds.Malt, 12));
        Wait(rig);
        Is(wort, 0.5 * 10 / 12, "zwei Liter mehr rücken den Beginn nach");
        double half = Progress(more) / 2;
        rig.Server.PutInContainerForTest(more, Barrels.InputSlot, S(ItemIds.CassavaRaw, 8));
        Wait(rig);
        Is(more, half, "vier Stück mehr: halber Fortschritt");
        rig.Server.PutInContainerForTest(more, Barrels.LiquidSlot, S(ItemIds.MilkLiquid, 5));
        Wait(rig);
        rig.Server.PutInContainerForTest(more, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 20));
        Wait(rig);
        Is(more, 0, "eine andere Flüssigkeit fängt von vorn an");

        Wait(rig, day);
        Assert.True(In(plain) is [{ IsEmpty: true }, { Id: ItemIds.CassavaSoaked, Count: 6 }, { Id: ItemIds.WaterLiquid, Count: 4 }, ..], $"sechs Stück, sechs Liter: {string.Join(", ", In(plain))}");
        Assert.True(In(wort) is [{ IsEmpty: true }, { IsEmpty: true }, { Id: ItemIds.WortLiquid, Count: 12 }, ..], $"Würze: {string.Join(", ", In(wort))}");
        Assert.True(In(full) is [{ Id: ItemIds.CassavaRaw, Count: 4 }, _, { Count: 8 }, ..], $"nur für zwei war Platz: {string.Join(", ", In(full))}");
        rig.Server.PutInContainerForTest(full, Barrels.OutputSlot, ItemStack.Empty);
        Wait(rig);
        Assert.True(In(full) is [{ IsEmpty: true }, { Id: ItemIds.CassavaSoaked, Count: 4 }, { Count: 4 }, ..], $"der Rest war schon reif: {string.Join(", ", In(full))}");
    }
}
