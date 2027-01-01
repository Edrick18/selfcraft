using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Der Himmel beim Spieler: die Wetterlagen, die über die Welt ziehen, der Wind am eigenen Ort, liegender Hagel und Polarlicht.</summary>
public sealed partial class GameClient
{
    /// <summary>Die Wetterlagen dieser Welt, dieselben wie beim Server; null, bis er ihre Startzahl geschickt hat.</summary>
    public WeatherField? WeatherField
    {
        get
        {
            if (_weatherField is { } lagen) lagen.Dusty = Rules.Sandstorms;
            return _weatherField;
        }
        private set => _weatherField = value;
    }

    private WeatherField? _weatherField;

    /// <summary>Die Breite hier in Grad (0 Äquator bis 90 Pol): So hoch steht der Himmelspol (<see cref="Stars"/>).</summary>
    public double Latitude { get; private set; } = Stars.HomeLatitude;

    /// <summary>Wie dicht hier Hagelkörner liegen und wie hell heute Nacht das Polarlicht steht, je 0 bis 1.</summary>
    public float HailStones { get; private set; }
    public float Aurora { get; private set; }

    /// <summary>Wo der Spieler gerade ist; danach richtet sich sein Wind.</summary>
    private (double X, double Z) WindSpot => (_windSpot ?? (StartPosition.X, StartPosition.Z));
    private (double X, double Z)? _windSpot;

    /// <summary>Wind jetzt am Ort des Spielers; dieselbe Rechnung wie beim Server (<see cref="Winds"/>), vor einer Front frischt er auf.</summary>
    public Wind Wind
    {
        get
        {
            if (_wind is { } known && known.At == Calendar.TotalDays) return known.Wind;
            var (x, z) = WindSpot;
            double storm = System.Math.Max(Weather.Precipitation, BlowAt(x, z));
            var wind = Winds.At(Calendar, storm, WeatherField?.WindShift(x, z) ?? 0);
            _wind = (Calendar.TotalDays, wind);
            return wind;
        }
    }

    private (double At, Wind Wind)? _wind;

    private double BlowAt(double x, double z) => WeatherField is { } field ? Time.Weather.Blow(field, x, z, Calendar.TotalDays, ForcedWeather, NaturalWeather) : 0;

    /// <summary>Die Windlage an einem Windrad, wie beim Server.</summary>
    private double WindForceAt(int x, int z) => Winds.Mill(Calendar.TotalDays + (WeatherField?.WindShift(x, z) ?? 0), BlowAt(x, z));

    private void TakeSky(WeatherMsg msg)
    {
        if (WeatherField?.Seed != msg.Field) WeatherField = new WeatherField(msg.Field);
        (HailStones, Aurora) = (msg.Stones / 255f, msg.Aurora / 255f);
        Latitude = msg.Latitude / 2.0;
    }
}
