using System.Text.Json.Serialization;
using Selfcraft.Core.Language;

namespace Selfcraft.Core.World;

/// <summary>Zeichen eines Markers auf der Karte (steht in Spielständen: neue nur hinten anfügen).</summary>
public enum MarkIcon : byte
{
    Pin,     // Nadel, das gewöhnliche Zeichen
    Home,
    Cave,
    Ore,
    Tree,
    Water,
    Animal,
    Danger,
    Ruin,
    Chest,
    Field,
    Death,   // setzt das Spiel selbst, wo man gestorben ist
    Mushroom,
    Flower,
    Reed,
    Berry,
    Ground,  // Ton und besonders fruchtbarer Boden
    Hive,
    Boat,
}

/// <summary>
/// Ein Marker auf der Karte eines Spielers. <paramref name="Rgb"/> ist seine Farbe; angeheftete Marker (<paramref name="Pinned"/>) zeigt die
/// kleine Karte am Rand auch dann, wenn sie außerhalb ihres Ausschnitts liegen.
/// </summary>
public sealed record MapMark(int Id, int X, int Y, int Z, string Name, int Rgb, MarkIcon Icon, bool Pinned)
{
    public const int MaxName = 40, MaxPerPlayer = 500;

    /// <summary>Der Name, wie er auf der Karte steht: Was das Spiel selbst so genannt hat, liest jeder in seiner Sprache, was ein Spieler getippt hat, bleibt. Nur zum Zeigen, im Spielstand steht allein der Name.</summary>
    [JsonIgnore]
    public string Shown => Lang.Current == GameLanguage.German || !MarkRules.IsGiven(Name) ? Name : Lang.Say(Name);
}
