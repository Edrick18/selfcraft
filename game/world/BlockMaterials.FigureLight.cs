using System;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Helligkeit für alles, was der Shader nicht selbst ausleuchtet (<see cref="FigureMaterial"/>): Spielerfiguren, der eigene Arm und was sie halten.
/// Himmel mal Tageshelligkeit oder Fackellicht, das Hellere zählt; im tiefen Wasser kommt dasselbe Restlicht hinzu wie bei Blöcken und Fischen.
/// </summary>
public static partial class BlockMaterials
{
    private const float WaterFill = 3; // wie water_fill im Shader

    private static bool _under;
    private static float _waterTop;
    private static Vector3 _murk;

    /// <summary>
    /// Licht vom Himmel und von Fackeln (0–15) in der Höhe <paramref name="y"/> der Welt bei dieser Tageshelligkeit; Ergebnis 0..1 für
    /// <see cref="FigureMaterial.SetLight"/>.
    /// </summary>
    public static float FigureLight(int sky, int block, double y, float daylight)
    {
        float b = MathF.Max(Curve(sky / 15f * daylight), Curve(block / 15f) * 0.95f), rest = WaterGlimmer(sky / 15f, y);
        return rest <= 0 ? b : MathF.Pow(MathF.Max(MathF.Pow(b, 2.2f), 0.05f) + rest, 1 / 2.2f); // der Shader rechnet hoch 2,2
    }

    internal static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);

    /// <summary>Wie <c>water_glimmer</c> im Shader, als Helligkeit ohne Farbe.</summary>
    private static float WaterGlimmer(float sky, double y)
    {
        float surface = MathF.Max(_waterTop, Selfcraft.Core.World.WorldConstants.SeaLevel);
        if (!_under || y >= surface) return 0;
        float c = MathF.Pow(sky, 0.24f), falloff = Mathf.Lerp(2.6f, 0.3f, Mathf.SmoothStep(0.62f, 0.92f, c));
        float light = MathF.Max(Curve(c * MathF.Max(Daylight, 0.5f)) * MathF.Pow(c, falloff), 0.015f);
        return _murk.Dot(new Vector3(0.3f, 0.59f, 0.11f)) * WaterFill * (1 - Mathf.SmoothStep(0.1f, 0.6f, light)) * MathF.Exp(((float)y - surface) / 14);
    }
}
