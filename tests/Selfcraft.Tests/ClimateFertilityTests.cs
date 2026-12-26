using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fruchtbarkeit des Klimas (<see cref="ClimateFertility"/>), Kontrollwerte aus der Bauvorlage.</summary>
public static class ClimateFertilityTests
{
    private static bool Near(double a, double b) => System.Math.Abs(a - b) < 0.005;

    [Test]
    public static void GrowsWithRainAndWarmth()
    {
        foreach (var (temperature, expected) in new[] { (-15.0, 0.54), (10, 0.75), (25, 0.87) })
        {
            Assert.True(Near(ClimateFertility.At(1, temperature, 0), expected), $"bei {temperature} °C und vollem Regen {expected}");
            Assert.True(Near(ClimateFertility.At(0.4, temperature, 0.5), 0.4 * expected), $"bei {temperature} °C und 0,4 Regen entsprechend weniger, bis zur halben Höhe ohne Abzug");
        }
        Assert.Equal(0.5, ClimateFertility.At(1, -40, 0), "Kälte unter −20 °C macht es nicht schlechter");
        Assert.Equal(1.0, ClimateFertility.At(1, 60, 0), "mehr als 1 gibt es nicht");
        Assert.Equal(0.0, ClimateFertility.At(0, 25, 0), "ohne Regen nichts");
    }

    [Test]
    public static void MountainsAreLessFertile()
    {
        double low = ClimateFertility.At(1, 10, 0.5), peak = ClimateFertility.At(1, 10, 1);
        Assert.True(Near(low - peak, 25 / 255.0), "ganz oben fehlen 25 von 255");
        Assert.True(Near(low - ClimateFertility.At(1, 10, 0.75), 12.5 / 255), "auf drei Vierteln die Hälfte davon");

        // Grundwert unter 80 von 255: der Abzug schrumpft mit ihm und macht nie weniger als nichts daraus
        double poor = ClimateFertility.At(0.2, 10, 0), poorPeak = ClimateFertility.At(0.2, 10, 1);
        Assert.True(Near(poor - poorPeak, 25 / 255.0 * poor / (80 / 255.0)), "karger Boden verliert anteilig");
        for (double rain = 0; rain <= 1; rain += 0.05)
            for (double height = 0; height <= 1; height += 0.1)
                Assert.True(ClimateFertility.At(rain, -30, height) is >= 0 and <= 1, $"zwischen 0 und 1 bei Regen {rain:0.00}, Höhe {height:0.0}");
    }

    [Test]
    public static void HeightRunsFromTheSeaToTheTopOfTheWorld()
    {
        Assert.Equal(0.0, ClimateFertility.RelativeHeight(WorldConstants.SeaLevel), "am Meer");
        Assert.Equal(0.0, ClimateFertility.RelativeHeight(0), "darunter ebenso");
        Assert.Equal(1.0, ClimateFertility.RelativeHeight(WorldConstants.WorldHeight), "ganz oben");
        Assert.True(Near(ClimateFertility.RelativeHeight((WorldConstants.SeaLevel + WorldConstants.WorldHeight) / 2), 0.5), "auf halbem Weg die Hälfte");
    }
}
