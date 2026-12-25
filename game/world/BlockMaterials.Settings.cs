using Godot;

namespace Selfcraft.Game.World;

/// <summary>Blockstoffe, Teil Einstellungen: Werte der Shader, die der Spieler im Einstellungsfenster wählt.</summary>
public static partial class BlockMaterials
{
    /// <summary>Wind, in dem sich das Laub nur zu <paramref name="sway"/> (0 bis 1) bewegt; Rauch, Regen und fallende Blätter treiben weiter wie der Wind.</summary>
    public static void SetWind(float strength, Vector2 direction, float sway)
    {
        SetWind(strength * sway, direction);
        if (sway != 1) WindVelocity = direction.Normalized() * strength * 12f; // wie in SetWind, nur ungebremst
    }

    /// <summary>So viele Schritte sucht das Wasser im Bild nach dem, was sich darin spiegelt; 0: nur der Himmel.</summary>
    public static void SetReflection(int steps)
    {
        foreach (var water in (System.ReadOnlySpan<ShaderMaterial>)[Liquid, LiquidFading]) water.Put("reflect_steps", (float)steps);
    }
}
