using System;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>Himmel und Dunst im Sandsturm: Der Horizont wird sandfarben, das Blau verschwindet, und die Sicht endet nah.</summary>
public sealed partial class SkyController
{
    /// <summary>Wie dicht hier der Sand weht (0 bis 1), und wie gut eine Brille davor schützt (0 oder 1, weich).</summary>
    public float Dust { get; set; }
    public float Goggles { get; set; }

    /// <summary>So weit (Blöcke) sieht man im vollen Sturm mit bloßem Auge und mit Brille; vorläufig (Claude).</summary>
    public const float SandSight = 40, SandSightGoggles = 64;

    private static readonly Color SandDay = new(0.8f, 0.6f, 0.38f), SandHigh = new(0.66f, 0.5f, 0.34f);

    /// <summary>Farben der Wand aus Staub am Horizont (<see cref="FarRain"/>).</summary>
    public (Color Light, Color Dark) Sand { get; private set; } = (SandDay, SandHigh);

    private float SandHere => Underwater ? 0 : Mathf.Clamp(Dust, 0, 1);
    private float NearSight => Mathf.Lerp(FogSight, Mathf.Lerp(SandSight, SandSightGoggles, Goggles), Math.Min(1, SandHere * 1.5f));

    private void Sandy(ref Color top, ref Color horizon, ref float glow, ref float mist, float day)
    {
        float dim = 0.03f + 0.97f * day, dust = SandHere;
        Sand = (horizon.Lerp(SandDay * dim, 0.72f), SandHigh * (0.62f * dim));
        if (dust <= 0) return;
        float much = Mathf.SmoothStep(0, 0.75f, dust);
        top = top.Lerp(SandHigh * dim * 0.9f, much * 0.9f);
        horizon = horizon.Lerp(SandDay * dim, much * 0.92f);
        glow *= 1 - 0.75f * much;
        mist = Math.Max(mist, dust);
    }
}
