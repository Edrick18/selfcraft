using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Die Qualitätsstufen der Grafik. Jede stellt alle Zeilen der Tabelle auf einmal; was nicht darin steht (etwa das Hochrechnen), bleibt Sache des Spielers.
/// Zusammenstellung vorläufig, von Claude gesetzt. „Hoch“ ist die Vorgabe und zugleich <see cref="GameOption.Default"/> jeder Zeile.
/// </summary>
public static class QualityPresets
{
    public static readonly string[] Names = ["Minimum", "Sehr niedrig", "Niedrig", "Mittel", "Hoch", "Sehr hoch", "Maximum"];

    /// <summary>So heißt es, wenn die Einstellungen zu keiner Stufe passen.</summary>
    public const string Own = "Eigene";

    public const int Default = 4;

    /// <summary>Je Einstellung eine Zeile, je Stufe eine Spalte.</summary>
    public static readonly (GameOption Option, double[] Values)[] Table =
    [
        (GameOptions.ViewDistance, [3, 4, 5, 6, ViewRange.Start, 12, ViewRange.Max]),
        (GameOptions.FarLand, [0, 0, 1024, 2048, 4096, 8192, 8192]),
        (GameOptions.FarDetail, [96, 96, 96, 128, 192, 192, 256]),
        (GameOptions.RenderScale, [0.5, 0.67, 0.85, 1, 1, 1, 1]),
        (GameOptions.Antialiasing, [0, 0, 0, 0, 0, GameOptions.Smaa, GameOptions.Msaa4]),
        (GameOptions.Shadows, [0, 1, 2, 3, 4, 4, 5]),
        (GameOptions.CornerShade, [0, 0, 0, 0, 1, 2, 2]),
        (GameOptions.Glow, [0, 0.7, 0.7, 0.7, 0.7, 0.7, 0.7]),
        (GameOptions.FogLight, [0, 0, 0, 1, 2, 2, 3]),
        (GameOptions.SunRays, [0, 0, 1, 1, 2, 2, 3]),
        (GameOptions.Vignette, [0, 2, 2, 2, 2, 2, 2]),
        (GameOptions.MovingLights, [0, 1, 1, 2, 2, 2, 2]),
        (GameOptions.Reflection, [0, 0, 8, 8, 16, 16, 32]),
        (GameOptions.Glint, [0, 1, 1, 1, 1, 1, 1]),
        (GameOptions.Sway, [0, 0.5, 1, 1, 1, 1, 1]),
        (GameOptions.Particles, [0.1, 0.25, 0.5, 0.75, 1, 1, 1]),
        (GameOptions.Clouds, [0, 1, 1, 2, 2, 2, 2]),
        (GameOptions.Uploads, [1, 1, 2.5, 2.5, 2.5, 2.5, 2.5]),
        (GameOptions.FarAnimals, [0, 0, 0, 1, 1, 1, 2]),
    ];

    public static void Apply(int level, OptionValues values)
    {
        foreach (var (option, column) in Table) values[option] = column[level];
    }

    /// <summary>Welche Stufe eingestellt ist; null, wenn keine passt. Zeilen, die gerade nichts bewirken, zählen nicht.</summary>
    public static int? Match(OptionValues values)
    {
        for (int level = 0; level < Names.Length; level++)
            if (Table.All(row => values[row.Option] == row.Values[level] || !row.Option.Applies(values))) return level;
        return null;
    }

    /// <summary>Die Stufe mit den wenigsten Abweichungen, bei gleich vielen die höhere.</summary>
    public static int Nearest(OptionValues values) =>
        Enumerable.Range(0, Names.Length).OrderBy(level => Table.Count(row => values[row.Option] != row.Values[level])).ThenByDescending(level => level).First();

    public static string NameOf(OptionValues values) => Match(values) is { } level ? Names[level] : Own;
}
