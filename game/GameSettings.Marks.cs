namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil Erzproben auf der Karte.</summary>
public static partial class GameSettings
{
    /// <summary>Zeigen beide Karten die Erzproben (Knopf auf der großen Karte)? Von Anfang an ja: Wer eine nimmt, soll sie auch finden.</summary>
    public static bool MapSamples
    {
        get => (bool)File.GetValue("map", "samples", true);
        set { File.SetValue("map", "samples", value); Save(); }
    }
}
