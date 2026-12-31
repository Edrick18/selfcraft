using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Fischbestand je Gegend: Er sinkt mit dem Fang, erholt sich mit den Tagen, wird gespeichert und bestimmt, wie viele Fische es gibt.</summary>
public static class FishStockTests
{
    private const int FullWater = FishStock.Size * FishStock.Size;

    [Test]
    public static void ItSinksWithTheCatchAndRecoversInEightDays()
    {
        var stock = new FishStock();
        Assert.Equal(1.0, stock.At(100, -50, 3), "unberührt ist sie voll");
        stock.Take(100, -50, 40, FullWater, 3);
        double after = stock.At(100, -50, 3);
        Assert.True(after is > 0.6 and < 0.9, $"ein volles Netz merkt man ({after:0.00})");
        Assert.True(stock.At(127, -33, 3) == after && stock.At(128, -33, 3) == 1 && stock.At(100, -65, 3) == 1, "nur in dieser Gegend");
        for (int i = 0; i < 20; i++) stock.Take(100, -50, 40, FullWater, 3);
        Assert.Equal(0.0, stock.At(100, -50, 3), "leer ist leer");
        Assert.True(System.Math.Abs(stock.At(100, -50, 7) - 0.5) < 1e-9, "nach vier Tagen halb");
        Assert.True(stock.At(100, -50, 10) < 1 && stock.At(100, -50, 11.01) == 1, "nach acht ganz");
        Assert.Equal(0.0, stock.At(100, -50, 1), "eine zurückgestellte Uhr macht keine Fische");
        // dieselbe Menge macht in wenig Wasser mehr aus, aber auch ein Tümpel ist nicht nach einem Fisch leer
        stock.Take(1000, 0, 5, FullWater, 0);
        stock.Take(2000, 0, 5, 400, 0);
        stock.Take(3000, 0, 5, 20, 0);
        double sea = stock.At(1000, 0, 0), bay = stock.At(2000, 0, 0), pond = stock.At(3000, 0, 0);
        Assert.True(sea > bay && bay > pond && pond > 0.8, $"Meer {sea:0.000}, Bucht {bay:0.000}, Tümpel {pond:0.000}");
    }

    /// <summary>Wer angelt, merkt nichts davon; wer dieselbe Bucht mit dem Kutter abfährt, schon.</summary>
    [Test]
    public static void AnAnglerDoesNotNoticeButATrawlerDoes()
    {
        var stock = new FishStock();
        double angler = 1;
        for (int day = 0; day < 20; day++)
        {
            for (int fish = 0; fish < 10; fish++) stock.Take(0, 0, BoatNet.Weight(Fishes.Get(fish % 3 == 0 ? FishKind.Cod : FishKind.Herring), 1), FullWater, day + fish / 24.0);
            angler = System.Math.Min(angler, stock.At(0, 0, day + 0.5));
        }
        Assert.True(angler > 0.85, $"zehn Fische am Tag, zwanzig Tage lang: {angler:0.00}");
        for (int haul = 0; haul < 5; haul++) stock.Take(500, 0, BoatNet.Capacity, FullWater, 0);
        Assert.True(stock.At(500, 0, 0) < 0.1, $"fünf volle Netze aus einer Gegend: {stock.At(500, 0, 0):0.00}");
    }

    [Test]
    public static void OnlyFishedAreasAreSaved()
    {
        var stock = new FishStock();
        // jeden Tag eine andere Gegend zur Hälfte leer: Nach vier Tagen ist jede wieder voll
        for (int i = 0; i < 6; i++) stock.Take(i * FishStock.Size + 1, -1, FullWater * FishStock.PerColumn / 2, FullWater, i);
        var saved = stock.Save(4.5);
        Assert.Equal(5, saved.Count, "die erste ist schon wieder voll");
        Assert.Equal(5, stock.Count, "und aus der Liste gefallen");
        var again = new FishStock();
        again.Load(saved);
        for (int i = 0; i < 6; i++)
            Assert.True(System.Math.Abs(stock.At(i * FishStock.Size + 1, -1, 5.5) - again.At(i * FishStock.Size + 1, -1, 5.5)) < 1e-9, $"Gegend {i} steht wieder da, wo sie stand");
        Assert.True(stock.Save(40).Count == 0 && stock.Count == 0, "irgendwann ist alles wieder voll");
        again.Load([new SavedFishStock { X = 1, Z = 1, Level = -7, Day = 0 }, new SavedFishStock { X = 2, Z = 1, Level = double.NaN, Day = 0 }]);
        Assert.True(again.At(40, 40, 0) == 0 && again.At(70, 40, 0) == 1, "krumme Werte schaden nicht");
    }

    // ---------------- Am Server ----------------

    [Test]
    public static void EveryCatchCountsAndTheWorldRemembers()
    {
        string dir;
        BlockPosAt at;
        double left;
        using (var g = new BoatNetTests.Game(keep: true))
        {
            dir = g.Dir;
            var spot = g.On(0, -20);
            at = new(spot.X, spot.Z, g.Feet);
            int fish = g.Server.SpawnFishForTest(FishKind.Perch, spot with { Y = g.Surface - 1.5 }, 1);
            Assert.Equal(1.0, g.Server.FishStockForTest(at.X, at.Z), "noch voll");
            g.Server.CatchFishForTest(fish); // wie an der Angel
            double one = g.Server.FishStockForTest(at.X, at.Z);
            Assert.True(one is < 1 and > 0.95, $"ein Fisch macht wenig aus ({one:0.000})");
            // das Netz zählt mit
            int id = g.Spawn();
            g.Board(id);
            g.Switch(id);
            g.Server.TowForTest(id, g.Rounds(0.36, 2000), untilFull: true);
            Assert.True(g.Server.NetForTest(id).Load >= 1, "voll");
            left = new[] { -15.0, 0, 15 }.SelectMany(x => new[] { -40.0, -30, -20, -10 }.Select(z => g.On(x, z))).Min(p => g.Server.FishStockForTest(p.X, p.Z));
            Assert.True(left < one - 0.05, $"ein volles Netz deutlich mehr ({left:0.000})");
            // je leerer, desto weiter muss man fahren
            for (int i = 0; i < 12; i++) foreach (double x in new[] { -15.0, 15 }) foreach (double z in new[] { -40.0, -22, -5 }) g.Server.FishOutForTest(g.On(x, z), 40);
            g.Server.FillNetForTest(id);
            g.Server.TowForTest(id, g.Rounds(0.36, 2000));
            Assert.Equal(0.0, g.Server.NetForTest(id).Load, "wo nichts mehr lebt, bleibt das Netz leer");
            left = g.Server.FishStockForTest(at.X, at.Z);
        }
        using (var g = new BoatNetTests.Game(dir: dir, feet: at.Feet, keep: true))
        {
            Assert.True(File.Exists(Path.Combine(dir, "fish_stock.json")), "der Bestand steht im Spielstand");
            double now = g.Server.FishStockForTest(at.X, at.Z);
            Assert.True(now < 0.2 && now >= left - 1e-9, $"nach dem Neuladen {now:0.000}, vorher {left:0.000}");
            g.Server.PassDaysForTest(9);
            Assert.Equal(1.0, g.Server.FishStockForTest(at.X, at.Z), "neun Tage später ist alles wieder voll");
        }
        // eine Welt von früher hat die Datei nicht, eine beschädigte hält sie nicht auf
        File.Delete(Path.Combine(dir, "fish_stock.json"));
        using (var g = new BoatNetTests.Game(dir: dir, feet: at.Feet, keep: true)) Assert.Equal(1.0, g.Server.FishStockForTest(at.X, at.Z), "alte Welt: überall voll");
        File.WriteAllText(Path.Combine(dir, "fish_stock.json"), "[{\"X\":");
        using (var g = new BoatNetTests.Game(dir: dir, feet: at.Feet)) Assert.Equal(1.0, g.Server.FishStockForTest(at.X, at.Z), "beschädigt: überall voll");
    }

    private readonly record struct BlockPosAt(double X, double Z, Selfcraft.Core.Math.BlockPos Feet);

    [Test]
    public static void FewerFishAppearWhereItIsFishedOut()
    {
        using var g = new BoatNetTests.Game();
        int Come()
        {
            int most = 0;
            for (int i = 0; i < 4; i++)
            {
                g.Server.RemoveFishesForTest();
                g.Server.SpawnFishesForTest(120);
                most += g.Server.FishesForTest().Length;
            }
            return most;
        }
        void FishOut(double weight)
        {
            // so weit, wie um den Spieler Fische erscheinen: Auch neben dem Teich kann von Natur aus Wasser sein
            for (int x = -64; x <= 64; x += 16)
            for (int z = -84; z <= 44; z += 16) g.Server.FishOutForTest(g.On(x, z), weight);
        }
        g.A.SendMove(g.On(0, -20) with { Y = g.Surface - 1 }, 0, 0);
        g.Ticks(4);
        int full = Come();
        FishOut(400);
        Assert.Equal(0, Come(), "leer gefischt: keiner erscheint");
        g.Server.PassDaysForTest(2.4);
        int some = Come();
        Assert.True(full > 20 && some > 0 && some < full * 0.7, $"voll {full}, bei dreißig Prozent {some}");
        g.Server.PassDaysForTest(6);
        Assert.True(Come() > full * 0.7, "später sind sie wieder da");
    }
}
