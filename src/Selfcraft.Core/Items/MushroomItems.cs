using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Texte zu den Pilzen (<see cref="Mushrooms"/>) für Beschreibung und Lexikon. Die Wirkung kommt aus <see cref="ShroomLore.Here"/>; solange der Spieler sie nicht kennt, steht überall
/// dasselbe, ob der Pilz harmlos ist oder tötet.
/// </summary>
public static class MushroomItems
{
    /// <summary>Wo eine Art wächst, etwa „unter Laubbäumen“.</summary>
    public static string Where(Mushroom m) => m.Place switch
    {
        ShroomPlace.Meadow => "auf offenen Wiesen",
        ShroomPlace.Trunk => "am Stamm von " + TreesOf(m),
        _ => "unter " + TreesOf(m),
    };

    private static string TreesOf(Mushroom m) => m.Wood switch
    {
        ShroomWood.Leaf => "Laubbäumen",
        ShroomWood.Needle => "Nadelbäumen",
        ShroomWood.Tropical => "Tropenbäumen",
        _ => "Bäumen aller Art",
    };

    public static string Climate(Mushroom m) => $"{m.MinT:0} bis {m.MaxT:0} °C".Replace('-', '−');

    /// <summary>Was hinter dem Namen steht; leer bei einem, von dem man weiß, dass er nur satt macht.</summary>
    public static string Warning(Mushroom m) => ShroomLore.Here.Effect(m) is not { } effect ? "Wirkung unbekannt" : effect.Toxic ? "giftig" : effect.Heady ? "berauscht" : "";

    /// <summary>Wozu man ihn braucht, null für alles andere.</summary>
    public static string? Use(ushort id) => Mushrooms.Of(id) is not { } m ? null
        : ShroomLore.Here.Effect(m) is not { } effect ? "Was er anrichtet, weißt du erst, wenn du ihn gegessen hast; macht roh ein wenig satt, in Suppe und Eintopf mehr"
        : effect.Toxic ? $"Giftig, roh wie gekocht: Er nimmt {effect.Harm:0.#} Leben in {Mushrooms.EffectSeconds:0} Sekunden{(effect.Heady ? " und steigt zu Kopf" : "")}"
        : effect.Heady ? "Macht satt und steigt zu Kopf, roh wie gekocht"
        : "Schmeckt roh, macht in Suppe und Eintopf aber mehr satt";

    /// <summary>Wo man ihn findet, null für alles andere.</summary>
    public static string? Source(ushort id) => Mushrooms.Of(id) is not { } m ? null
        : $"Wächst {Where(m)}, wo das Jahr im Mittel {Climate(m)} hat. Mit bloßer Hand pflücken; "
          + (m.OnTrunk ? "am selben Stamm wachsen nach einer Weile neue, solange der Baum steht" : "an derselben Stelle wachsen nach einer Weile neue, solange niemand dort gräbt");
}
