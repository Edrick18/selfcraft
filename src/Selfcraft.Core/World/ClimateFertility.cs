namespace Selfcraft.Core.World;

/// <summary>
/// Wie fruchtbar das Klima eines Ortes ist, 0 bis 1: für alles, was die Welt nach Regen und Wärme verteilt (Pilze, Beerensträucher). Nicht zu verwechseln mit der Güte des Bodens
/// (<see cref="Soil.Fertility"/>). Regel nach Vintage Story 1.22.7.
/// </summary>
public static class ClimateFertility
{
    /// <summary>Ab diesem Grundwert zählt der Abzug der Berge voll, darunter anteilig.</summary>
    private const double FullLossFrom = 80.0 / 255;

    /// <param name="rain">Regen, 0 bis 1.</param>
    /// <param name="temperature">Jahresmittel an der Stelle in °C, die Kälte der Höhe schon abgezogen (<see cref="Climate.HeightCooling"/>).</param>
    /// <param name="height">Relative Höhe über dem Meer (<see cref="RelativeHeight"/>).</param>
    public static double At(double rain, double temperature, double height)
    {
        double ground = System.Math.Min(1, System.Math.Clamp(rain, 0, 1) * (0.5 + System.Math.Max(0, (temperature + 20) * 4.25 / 512)));
        double loss = 50 * System.Math.Max(0, height - 0.5) / 255;
        return System.Math.Max(0, ground - loss * System.Math.Min(1, ground / FullLossFrom));
    }

    /// <summary>0 am Meer (und darunter), 1 an der Obergrenze der Welt.</summary>
    public static double RelativeHeight(int y) => System.Math.Clamp((y - WorldConstants.SeaLevel) / (double)(WorldConstants.WorldHeight - WorldConstants.SeaLevel), 0, 1);
}
