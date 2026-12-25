using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Der eigene Körper: Wer mit knapper Luft auftaucht, schnappt nach ihr; wer friert, dem klappern die Zähne; wem der Magen leer ist, dem
/// knurrt er. Nur man selbst hört es. Beim Untertauchen und solange nichts fehlt, bleibt es still.
/// </summary>
public sealed class BodyNoise(System.Random rng)
{
    /// <summary>Ab so wenig Luft (Anteil) schnappt man beim Auftauchen danach.</summary>
    public const float ShortOfAir = 0.6f;

    /// <summary>Unter dieser Körpertemperatur klappern die Zähne, unter <see cref="Vitals.FreezingBodyTemperature"/> oft.</summary>
    public const float Shivers = 35;

    /// <summary>Unter diesem Anteil knurrt der Magen, fast leer öfter.</summary>
    public const float Growls = 0.15f, Empty = 0.03f;

    private float _least = 1;
    private double _cold = 4, _hungry = 12;

    /// <summary>Ein Bild weiter; was jetzt zu hören ist, sonst null.</summary>
    public (Sound Sound, float Gain, float Pitch)? Step(double dt, PlayerStatsMsg stats, bool under)
    {
        if (stats.Health <= 0)
        {
            _least = 1;
            return null;
        }
        float air = stats.MaxAir > 0 ? stats.Air / stats.MaxAir : 1;
        if (under)
        {
            _least = System.Math.Min(_least, air);
            return null;
        }
        if (_least < 1)
        {
            float was = _least;
            _least = 1;
            if (was < ShortOfAir) return (Sound.Gasp, 0.7f + 0.5f * (1 - was / ShortOfAir), 1.04f - 0.1f * (1 - was));
        }

        if (stats.BodyTemperature >= Shivers) _cold = 2 + rng.NextDouble() * 4;
        else if ((_cold -= dt) <= 0)
        {
            bool freezing = stats.BodyTemperature < Vitals.FreezingBodyTemperature;
            _cold = freezing ? 9 + rng.NextDouble() * 8 : 18 + rng.NextDouble() * 16;
            return (Sound.Shiver, freezing ? 1 : 0.7f, 0.94f + (float)rng.NextDouble() * 0.12f);
        }

        float full = stats.Satiety / Vitals.MaxSatiety;
        if (full >= Growls) _hungry = 6 + rng.NextDouble() * 10;
        else if ((_hungry -= dt) <= 0)
        {
            _hungry = full < Empty ? 28 + rng.NextDouble() * 25 : 60 + rng.NextDouble() * 60;
            return (Sound.Stomach, full < Empty ? 1 : 0.75f, 0.9f + (float)rng.NextDouble() * 0.2f);
        }
        return null;
    }
}
