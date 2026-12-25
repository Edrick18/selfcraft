using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.World;

/// <summary>Zahlen aus den Einstellungen, die der Zeichner der Welt je Bild liest.</summary>
public static class RenderTuning
{
    /// <summary>So lange (ms) gibt der Zeichner in jedem Bild fertige Netze an die Grafikkarte.</summary>
    public static double UploadTime => GameSettings.Options[GameOptions.Uploads];

    /// <summary>
    /// Schatten der Sonne: Reichweite in Blöcken, auf wie viele Lagen (Kaskaden) und welche Schattenkarte sie sich verteilen, wie weich ihr Rand ist und wie weit
    /// (in Punkten der Karte) sie sich von der Fläche lösen: Je gröber die Karte, desto mehr, sonst beschattet sich eine Wiese selbst in Streifen.
    /// </summary>
    public readonly record struct SunShadow(int Reach, int Cascades, int MapSize, RenderingServer.ShadowQuality Edge, float Lift = 1.2f);

    /// <summary>Die Schatten, die gerade gelten; Reichweite 0: aus.</summary>
    public static SunShadow Shadow => ShadowAt(GameSettings.Shadows);

    public static SunShadow ShadowAt(int level) => level switch
    {
        <= 0 => default,
        1 => new(40, 2, 1024, RenderingServer.ShadowQuality.Hard, 2.8f),
        2 => new(64, 2, 2048, RenderingServer.ShadowQuality.SoftLow, 2.4f),
        3 => new(96, 4, 2048, RenderingServer.ShadowQuality.SoftLow, 1.7f),
        GameOptions.HighShadows => new(128, 4, 4096, RenderingServer.ShadowQuality.SoftMedium),
        _ => new(192, 4, 8192, RenderingServer.ShadowQuality.SoftHigh),
    };

    /// <summary>So lange (Sekunden) halten Tiere in mittlerer und großer Entfernung eine Haltung, bevor sich ihre Gelenke weiterbewegen.</summary>
    public static (double Middle, double Far) AnimalPause => GameSettings.Options.Int(GameOptions.FarAnimals) switch
    {
        0 => (0.07, 0.2),
        2 => (0, 0.02),
        _ => (0.03, 0.08),
    };
}
