using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Sternhimmel (<see cref="Stars"/>): fest, für alle gleich, Norden unter dem Nagel; Sternkarte.</summary>
public static class StarTests
{
    private static GameCalendar At(double days, int month = 9) => new(48, month) { TotalDays = days };

    private static double Angle((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        Math.Acos(Math.Clamp(a.X * b.X + a.Y * b.Y + a.Z * b.Z, -1, 1)) * 180 / Math.PI;

    [Test]
    public static void TheNailNeverMovesAndStandsInTheNorth()
    {
        foreach (double lat in new[] { 0.0, 30, 48, 90 })
        for (double t = 3; t < 120; t += 7.37)
        {
            var p = Stars.ToWorld((Stars.Pole.X, Stars.Pole.Y, Stars.Pole.Z), lat, Stars.Sidereal(At(t)));
            double high = Math.Asin(p.Y) * 180 / Math.PI;
            Assert.True(Math.Abs(high - lat) < 2, $"Breite {lat}: der Nagel steht {high:0.0} Grad hoch");
            if (lat < 80) Assert.True(p.Z < 0 && Math.Abs(p.X) < 0.05, "und im Norden");
        }
    }

    [Test]
    public static void TheSkyTurnsWestAndWandersWithTheSeason()
    {
        var calendar = At(40.9);
        // steht im Süden, wenn ihre Stunde da ist, und ist eine Weile später im Westen (−X)
        double south = Stars.Sidereal(calendar);
        var d = Stars.Direction(south, 0);
        var now = Stars.ToWorld(d, 48, south);
        Assert.True(now.Z > 0 && Math.Abs(now.X) < 1e-9, "im Süden");
        Assert.True(Stars.ToWorld(d, 48, south + 45).X < -0.5, "drei Stunden später im Westen");
        double year = calendar.DaysPerYear;
        double quarter = ((Stars.Sidereal(At(40.9 + year / 4)) - Stars.Sidereal(calendar)) % 360 + 360) % 360;
        Assert.True(Math.Abs(quarter - 90) < 1, $"nach einem Vierteljahr um {quarter:0} Grad weiter");
        // Um Mitternacht steht die Sonne den Sternen im Süden gegenüber
        Assert.True(Math.Abs(((Stars.Sidereal(At(50)) - Stars.SunLongitude(At(50))) % 360 + 360) % 360 - 180) < 1e-6, "Mitternacht");
    }

    [Test]
    public static void FiguresAreWholeAndApart()
    {
        Assert.True(Stars.Figures.Count >= 12 && Stars.Figures.Select(f => f.Name).Distinct().Count() == Stars.Figures.Count, "eigene Namen");
        foreach (var f in Stars.Figures)
        {
            Assert.True(f.Lines.All(l => f.Members.Contains(l.A) && f.Members.Contains(l.B) && l.A != l.B), f.Name);
            Assert.True(f.Members.All(m => f.Lines.Any(l => l.A == m || l.B == m)), f.Name + ": jeder Stern hängt an einer Linie");
            Assert.True(f.Members.All(m => Angle(f.Middle, (Stars.All[m].X, Stars.All[m].Y, Stars.All[m].Z)) < 20), f.Name + ": bleibt beisammen");
            foreach (var g in Stars.Figures)
                if (g != f) Assert.True(Angle(f.Middle, g.Middle) > 18, $"{f.Name} und {g.Name} liegen übereinander");
        }
        Assert.True(Stars.All.Count is > 1200 and < 6000, $"{Stars.All.Count} Sterne");
        int drawn = 0;
        for (int face = 0; face < Stars.Faces; face++)
        for (int v = 0; v < Stars.Cells; v++)
        for (int u = 0; u < Stars.Cells; u++)
        {
            int i = Stars.InCell(face, u, v);
            if (i < 0) continue;
            drawn++;
            var s = Stars.All[i];
            var (of, ou, ov) = Stars.Cell(s.X, s.Y, s.Z);
            Assert.True(of == face && (int)ou == u && (int)ov == v, $"Stern {i} steht in seinem Feld");
        }
        Assert.Equal(Stars.All.Count, drawn, "jeder Stern hat genau ein Feld");
    }

    [Test]
    public static void PlanetsKeepToTheSunsPathAndMeteorsAreShared()
    {
        for (double t = 1; t < 400; t += 3.1)
        {
            var calendar = At(t);
            foreach (var p in Stars.Planets)
            {
                var d = Stars.At(p, calendar);
                Assert.True(Math.Abs(Math.Asin(d.Z) * 180 / Math.PI) < Stars.Obliquity + 3, $"{p.Name} bleibt auf der Bahn");
            }
            var sun = Stars.Planets[0] with { Swing = 0.0001, Tilt = 0 };
            Assert.True(Angle(Stars.At(Stars.Planets[0], calendar), Stars.At(sun, calendar)) < 47, "die Botin bleibt bei der Sonne");
        }
        int seen = 0, slots = 0;
        for (double t = 60.9; t < 61.1; t += 1.0 / 1440) { slots++; if (Stars.MeteorNow(At(t)) is { } m) { seen++; Assert.Equal(m, Stars.MeteorNow(At(t)), "für alle dieselbe"); } }
        Assert.True(seen < slots / 3, $"{seen} von {slots}");
        var calendar2 = At(0);
        double shower = Stars.Showers[0] * calendar2.DaysPerYear;
        Assert.True(Stars.MeteorShare(At(shower)) > 4 * Stars.MeteorShare(At(shower + 10)), "in den Nächten der Funken viel mehr");
    }

    [Test]
    public static void LatitudeFollowsTheClimate()
    {
        var climate = new Climate(4711, new WorldSettings(), WorldConstants.WorldCenter);
        double home = climate.Latitude(WorldConstants.WorldCenter);
        Assert.True(home is > 30 and < 65, $"daheim {home:0}");
        Assert.True(climate.Latitude(WorldConstants.WorldCenter - 3000) > home && climate.Latitude(WorldConstants.WorldCenter + 3000) < home, "nach Norden steigt der Nagel");
        Assert.True(climate.Latitude(0) <= 90 && climate.Latitude(WorldConstants.WorldCenter * 2) >= 0, "nie über den Pol hinaus");
    }

    [Test]
    public static void DrawingNeedsAClearNight() => SmokeTests.In(dir =>
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 2025, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, NaturalWeather = false,
        });
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        var said = new List<string>();
        void Pump() => a.Poll(e => { if (e is ClientEvent.Chat chat) said.Add(chat.Text); });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        server.SetBlocks((feet.Offset(0, 189 - feet.Y, 0), BlockIds.Stone), (feet.Offset(0, 190 - feet.Y, -1), BlockIds.Dirt));
        a.SendChat($"/tp {feet.X + 0.5} 190.1 {feet.Z + 0.5}".Replace(',', '.'));
        server.SetSlotForTest("Anna", 0, new ItemStack(SkyIds.BlankChart, 2));
        Assert.Eventually(() => a.Inventory[0].Id == SkyIds.BlankChart && a.Latitude is > 20 and < 70, Pump, "leere Karte, und die Breite ist da");
        a.SelectSlot(0);
        double day = Math.Floor(a.Calendar.TotalDays) + 1;
        server.SetTotalDaysForTest(day + 0.5);
        a.SendContent(new DrawStarMapMsg());
        Assert.Eventually(() => said.Any(t => t.Contains("Nacht")), Pump, "am Mittag geht es nicht");
        Assert.Equal(2, a.Inventory[0].Count, "nichts verbraucht");
        server.SetTotalDaysForTest(day + 1);
        a.SendContent(new DrawStarMapMsg());
        int Have(ushort id) => Enumerable.Range(0, a.Inventory.Size).Where(i => a.Inventory[i].Id == id).Sum(i => a.Inventory[i].Count);
        Assert.Eventually(() => Have(SkyIds.StarMap) == 1 && Have(SkyIds.BlankChart) == 1, Pump, "um Mitternacht entsteht die Karte");

        // an die Wand, und mit der Wand fällt sie
        var wall = feet.Offset(0, 190 - feet.Y, -1);
        int slot = Enumerable.Range(0, 9).First(i => a.Inventory[i].Id == SkyIds.StarMap);
        a.SelectSlot(slot);
        var spot = wall.Offset(0, 0, 1);
        a.RequestPlace(spot, 4);
        Assert.Eventually(() => server.BlockForTest(spot) == SkyIds.StarMap, Pump, "hängt an der Wand nach Norden");
        a.RequestBreak(wall);
        Assert.Eventually(() => server.BlockForTest(spot) == BlockIds.Air, Pump, "fällt mit ihr");
    });
}
