using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Wo es jetzt wie stark regnet oder schneit, gerechnet aus der Klimakarte und der Uhr wie beim Server (<see cref="Weather.At"/> mit dem
/// Regen-Klima der Säule und der Luft an ihrem Boden). Zwischen den Punkten der Karte wird gleitend gemischt, am Rand gilt der letzte Punkt.
/// </summary>
public sealed class RainField
{
    private readonly ClimateMap _map;
    private readonly float[] _raw, _temperature;
    private readonly WeatherForce _force;

    private RainField(ClimateMap map, float[] raw, float[] temperature, WeatherForce force, bool any) =>
        (_map, _raw, _temperature, _force, Any) = (map, raw, temperature, force, any);

    /// <summary>Fällt irgendwo auf der Karte etwas, oder ziehen Wolken dafür auf?</summary>
    public bool Any { get; }

    public static RainField Of(ClimateMap map, GameCalendar calendar, bool seasons, bool harshWinters, bool natural, WeatherForce force, double spell = 0)
    {
        float front = natural ? Weather.Front(calendar.TotalDays) : 0;
        var raw = new float[map.Size * map.Size];
        var temperature = new float[raw.Length];
        bool any = force is WeatherForce.Rain or WeatherForce.Storm;
        for (int gz = 0; gz < map.Size; gz++)
        for (int gx = 0; gx < map.Size; gx++)
        {
            var (mean, rain, height) = map.At(gx, gz);
            int i = gz * map.Size + gx;
            // Unbeschnitten gemerkt: Gemischt wird so wie das Regen-Klima selbst, beschnitten erst danach (Weather.At)
            raw[i] = (float)((front - Weather.Threshold(rain)) / 0.2);
            double air = Climate.Air(mean, height + 1, calendar, seasons, harshWinters, calendar.HeldMonth);
            if (seasons && spell != 0) air += Climate.SpellShift(mean + SeasonFrost.Offset(mean, SeasonFrost.WaveAt(calendar.YearFraction), harshWinters), spell);
            temperature[i] = (float)air;
            any |= force == WeatherForce.None && raw[i] > -0.25f;
        }
        return new RainField(map, raw, temperature, force, any);
    }

    /// <summary>
    /// An einer Weltstelle: <c>Rain</c> Niederschlag 0..1, <c>Snow</c> 0..1 (fällt als Schnee) und <c>Cloud</c>, wie dicht die Regenwolken
    /// darüber sind (sie ziehen kurz vor dem Niederschlag auf).
    /// </summary>
    public (float Rain, float Snow, float Cloud) Sample(double x, double z)
    {
        if (_force == WeatherForce.Clear) return default;
        int last = _map.Size - 1;
        double fx = System.Math.Clamp((x - _map.OriginX) / _map.Step, 0, last), fz = System.Math.Clamp((z - _map.OriginZ) / _map.Step, 0, last);
        int ix = System.Math.Min((int)fx, last - 1), iz = System.Math.Min((int)fz, last - 1);
        float tx = (float)(fx - ix), tz = (float)(fz - iz);
        int a = iz * _map.Size + ix, b = a + _map.Size;
        float Mix(float[] v) => (v[a] + (v[a + 1] - v[a]) * tx) * (1 - tz) + (v[b] + (v[b + 1] - v[b]) * tx) * tz;
        float snow = System.Math.Clamp((float)Weather.SnowBelow + 0.5f - Mix(_temperature), 0, 1);
        if (_force == WeatherForce.Rain) return (0.7f, snow, 1);
        if (_force == WeatherForce.Storm) return (1, snow, 1);
        float raw = Mix(_raw);
        return (System.Math.Clamp(raw, 0, 1), snow, System.Math.Clamp(raw * 2 + 0.5f, 0, 1));
    }
}
