using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Wo es jetzt wie stark regnet oder schneit, gerechnet aus den ziehenden Wetterlagen, der Klimakarte und der Uhr wie beim Server (<see cref="Weather.At"/> mit dem
/// Regen-Klima der Säule und der Luft an ihrem Boden). Zwischen den Punkten der Karte wird gleitend gemischt, am Rand gilt der letzte Punkt.
/// </summary>
public sealed class RainField
{
    private readonly ClimateMap _map;
    private readonly float[] _raw, _temperature, _dust;
    private readonly WeatherForce _force;

    private RainField(ClimateMap map, float[] raw, float[] temperature, float[] dust, WeatherForce force, bool any, bool anyDust) =>
        (_map, _raw, _temperature, _dust, _force, Any, AnyDust) = (map, raw, temperature, dust, force, any, anyDust);

    /// <summary>Fällt irgendwo auf der Karte etwas, oder ziehen Wolken dafür auf?</summary>
    public bool Any { get; }

    /// <summary>Weht irgendwo auf der Karte Sand?</summary>
    public bool AnyDust { get; }

    public static RainField Of(ClimateMap map, WeatherField weather, GameCalendar calendar, bool seasons, bool harshWinters, bool natural, WeatherForce force, double spell = 0)
    {
        var raw = new float[map.Size * map.Size];
        float[] temperature = new float[raw.Length], dust = new float[raw.Length];
        bool anyDust = false, dusty = natural && force == WeatherForce.None && weather.Dusty;
        bool any = force is WeatherForce.Rain or WeatherForce.Storm or WeatherForce.Hail;
        for (int gz = 0; gz < map.Size; gz++)
        for (int gx = 0; gx < map.Size; gx++)
        {
            var (mean, rain, height) = map.At(gx, gz);
            int i = gz * map.Size + gx;
            // Unbeschnitten gemerkt: Gemischt wird so wie das Regen-Klima selbst, beschnitten erst danach (Weather.At)
            float front = natural ? weather.Front(map.OriginX + gx * map.Step, map.OriginZ + gz * map.Step, calendar.TotalDays) : 0;
            raw[i] = (float)((front - Weather.Threshold(rain)) / 0.2);
            double air = Climate.Air(mean, height + 1, calendar, seasons, harshWinters, calendar.HeldMonth);
            if (seasons && spell != 0) air += Climate.SpellShift(mean + SeasonFrost.Offset(mean, SeasonFrost.WaveAt(calendar.YearFraction), harshWinters), spell);
            temperature[i] = (float)air;
            if (dusty) anyDust |= (dust[i] = Weather.DustIn(front, rain, air)) > 0;
            any |= force == WeatherForce.None && raw[i] > -0.25f;
        }
        return new RainField(map, raw, temperature, dust, force, any, anyDust);
    }

    /// <summary>
    /// An einer Weltstelle: <c>Rain</c> Niederschlag 0..1, <c>Snow</c> 0..1 (fällt als Schnee) und <c>Cloud</c>, wie dicht die Regenwolken
    /// darüber sind (sie ziehen kurz vor dem Niederschlag auf).
    /// </summary>
    public (float Rain, float Snow, float Cloud) Sample(double x, double z)
    {
        if (_force is WeatherForce.Clear or WeatherForce.Fog or WeatherForce.Aurora or WeatherForce.Sandstorm) return default;
        var (rain, temperature) = Raw(x, z);
        float snow = System.Math.Clamp((float)Weather.SnowBelow + 0.5f - temperature, 0, 1);
        if (_force == WeatherForce.Rain) return (0.7f, snow, 1);
        if (_force is WeatherForce.Storm or WeatherForce.Hail) return (1, snow, 1);
        return (System.Math.Clamp(rain, 0, 1), snow, System.Math.Clamp(rain * 2 + 0.5f, 0, 1));
    }

    /// <summary>
    /// Wie hoch sich die Wolken hier türmen: 0 keine Regenwolke, 1 bei vollem Regen, bis 1,5 im Kern eines Unwetters; und ob es dort gewittert.
    /// Bei erzwungenem Wetter steht nirgends eine Front.
    /// </summary>
    public (float Tower, bool Thunder) Storm(double x, double z)
    {
        if (_force != WeatherForce.None) return default;
        var (rain, temperature) = Raw(x, z);
        return (System.Math.Clamp(rain, 0, 1.5f), rain >= Weather.ThunderFrom && temperature > Weather.ThunderAbove);
    }

    /// <summary>Zwischen den Punkten der Karte gemischt: Niederschlag ohne Schranken und Lufttemperatur.</summary>
    private (float Rain, float Temperature) Raw(double x, double z)
    {
        int last = _map.Size - 1;
        double fx = System.Math.Clamp((x - _map.OriginX) / _map.Step, 0, last), fz = System.Math.Clamp((z - _map.OriginZ) / _map.Step, 0, last);
        int ix = System.Math.Min((int)fx, last - 1), iz = System.Math.Min((int)fz, last - 1);
        float tx = (float)(fx - ix), tz = (float)(fz - iz);
        int a = iz * _map.Size + ix, b = a + _map.Size;
        float Mix(float[] v) => (v[a] + (v[a + 1] - v[a]) * tx) * (1 - tz) + (v[b] + (v[b + 1] - v[b]) * tx) * tz;
        return (Mix(_raw), Mix(_temperature));
    }

    /// <summary>Wie dicht an dieser Weltstelle der Sand weht (<see cref="Weather.DustIn"/>), zwischen den Punkten der Karte gemischt.</summary>
    public float Dust(double x, double z)
    {
        if (!AnyDust) return 0;
        int last = _map.Size - 1;
        double fx = System.Math.Clamp((x - _map.OriginX) / _map.Step, 0, last), fz = System.Math.Clamp((z - _map.OriginZ) / _map.Step, 0, last);
        int ix = System.Math.Min((int)fx, last - 1), iz = System.Math.Min((int)fz, last - 1), a = iz * _map.Size + ix, b = a + _map.Size;
        float tx = (float)(fx - ix), tz = (float)(fz - iz);
        return (_dust[a] + (_dust[a + 1] - _dust[a]) * tx) * (1 - tz) + (_dust[b] + (_dust[b + 1] - _dust[b]) * tx) * tz;
    }
}
