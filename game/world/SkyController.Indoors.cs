using Godot;

namespace Selfcraft.Game.World;

/// <summary>Himmel und Licht, Teil Räume: Häuser mit Fenstern und Höhlen bleiben so hell, wie sie bis 0.43 waren.</summary>
public partial class SkyController
{
    /// <summary>Anteil der Sonne, Dämpfung unter Wolken und im Regen bis 0.43; danach richtet sich das Licht in Räumen weiter.</summary>
    private const float SunShareIndoors = 0.76f, CloudDimIndoors = 0.36f;

    /// <summary>
    /// Zuschlag im Regen: Ziegel- und Quaderbilder haben seit 0.44 tiefere Fugen, und im grauen Licht fällt das am meisten auf. Gemessen mit dem Probeschritt RoomLight.
    /// </summary>
    private const float RainTrim = 0.07f;

    /// <summary>
    /// So viel mal mehr Himmelslicht als draußen bekommen Räume (BlockMaterials, indoor_gain): Draußen stehen Sonne und Schatten seit 0.44 härter gegeneinander, und im
    /// Regen wird das Land dunkler. Im Haus soll beides nicht ankommen.
    /// Steht die Kamera im Wald, bleibt es aus: Unter Kronen ist das Himmelslicht so gedämpft wie im Zimmer, und dort gilt das Bild von 0.44.
    /// </summary>
    private float Indoors(float daylight, float lit, float share, float oc, float mist)
    {
        float before = Mathf.Min(1, daylight * (1 - CloudDimIndoors * oc) + Flash * 0.7f) * (1 - 0.12f * mist);
        float light = BlockMaterials.Curve(before * 0.8f) / Mathf.Max(BlockMaterials.Curve(lit * 0.8f), 0.001f);
        float gain = Mathf.Clamp(light * (1 - share * SunShareIndoors / SunShare) / Mathf.Max(1 - share, 0.01f) * (1 + RainTrim * oc), 1, 2);
        return Mathf.Lerp(gain, 1, Mathf.Clamp(ForestCover, 0, 1) * (1 - Mathf.Clamp(Roofed, 0, 1)));
    }
}
