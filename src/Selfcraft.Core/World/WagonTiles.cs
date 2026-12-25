namespace Selfcraft.Core.World;

/// <summary>Kacheln 32–63 der Gruppe „Lorenbahn“: Oberflächen von Lore und Grubenlok (gemalt in TextureAtlas.Wagons.cs).</summary>
internal static class WagonTiles
{
    public const int Sheet = 32,       // Wanne außen: getriebenes Blech mit Rost
        SheetIn = 33,                  // Wanne innen: von der Ladung blank gescheuert
        Rim = 34,                      // Winkeleisen am Rand
        Strip = 35,                    // Laschen und Bänder mit einer Reihe Niete
        Beam = 36, BeamEnd = 37,       // Eichenrahmen
        Wheel = 38, Tread = 39,        // Radstern aus Guss, Lauffläche
        Axle = 40,                     // Achsen und Lager, fettig
        Lagging = 41,                  // Kesselblech, blauschwarz
        Soot = 42,                     // Rauchkammer und Schornstein
        Green = 43, GreenStrip = 44,   // Wasserkästen: grüner Lack, dazu die Kante mit Nieten
        Red = 45,                      // Pufferbohlen
        Brass = 46, Rod = 47,          // Messing; blanke Stangen
        Glow = 48,                     // Glut hinter der Feuertür
        Coal = 49,
        Floor = 50,                    // Bodenbretter im Führerstand
        Dial = 51,                     // Zifferblatt des Druckmessers
        Lens = 52, LensOff = 53,       // Laterne
        Patch = 54,                    // aufgenieteter Flicken
        Rubble = 55,                   // Haufen aus Dingen ohne eigene Oberfläche
        Water = 56, Glass = 57,        // Wasserstandsglas: Wasser, leer
        Needle = 58;

    /// <summary>Kachel im Stapel.</summary>
    public static int Of(int k) => k < 0 ? -1 : Rails.Tile(k);

    /// <summary>Leuchtet selbst: Glut und brennende Laterne.</summary>
    public static bool Glows(int tile) => tile == Rails.Tile(Glow) || tile == Rails.Tile(Lens);
}
