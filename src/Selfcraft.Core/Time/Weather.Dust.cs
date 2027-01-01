namespace Selfcraft.Core.Time;

/// <summary>
/// Sandsturm (Paket Weather): Der Wind, der einer Wetterlage vorausläuft, findet im trockenen Land keinen Regen, aber Sand. So steht dort, wo es anderswo
/// regnen würde, eine Wand aus Staub, zieht mit den Lagen und ist an ihrer Vorderseite steil. Alles hängt nur an Zeit, Ort und Klima wie das übrige Wetter.
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public static partial class Weather
{
    /// <summary>Ab so viel Staub weht es sichtbar, ab so viel ist es ein Sandsturm.</summary>
    public const float DustFrom = 0.08f, SandstormFrom = 0.35f;

    /// <summary>Regen-Klima (0 bis 1), bis zu dem ein Sandsturm voll weht, und ab dem keiner mehr kommt: Wüste und trockene Steppe.</summary>
    public const double DustyBelow = 0.2, DustyEnd = 0.34;

    /// <summary>Lufttemperatur (°C), ab der er weht, und ab der er voll weht: Im gefrorenen Boden löst sich nichts.</summary>
    public const double DustAbove = 6, DustFull = 13;

    /// <summary>Wetterlage (<see cref="WeatherField.Front"/>), ab der sich Staub hebt, und ab der er steht wie eine Wand.</summary>
    public const double DustFront = 0.765, DustFrontFull = 0.82;

    /// <summary>Wie sehr Land und Luft hier einen Sandsturm zulassen, 0 bis 1.</summary>
    public static double DustyAir(double rain01, double temperature) =>
        System.Math.Clamp((DustyEnd - rain01) / (DustyEnd - DustyBelow), 0, 1) * System.Math.Clamp((temperature - DustAbove) / (DustFull - DustAbove), 0, 1);

    /// <summary>Wie dicht der Sand bei dieser Lage weht, 0 bis 1. Regnet es doch einmal, schlägt er den Staub nieder.</summary>
    public static float DustIn(double front, double rain01, double temperature)
    {
        double rise = (front - DustFront) / (DustFrontFull - DustFront);
        if (rise <= 0) return 0;
        double air = DustyAir(rain01, temperature);
        if (air <= 0) return 0;
        double rain = System.Math.Clamp((front - Threshold(rain01)) / 0.2, 0, 1);
        return (float)(System.Math.Min(1, rise) * air * System.Math.Clamp(1 - rain * 1.6, 0, 1));
    }
}
