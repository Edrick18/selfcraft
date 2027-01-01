namespace Selfcraft.Core.Content.Animals;

/// <summary>Haltung eines Haustiers, vom Server bestimmt (geht übers Netz, neue nur hinten anfügen). Gehen und Rennen kommen aus der Bewegung selbst.</summary>
public enum PetPose : byte
{
    None, Sit, Lie, Sleep,
    Stretch, // streckt sich nach dem Schlafen und gähnt
    Groom,   // die Katze putzt sich
    Beg,     // sitzt und sieht hoch: Es will etwas
    Point,   // steht vor: ein Vorderlauf hoch, die Nase zum Wild
    Crouch,  // duckt sich zum Anpirschen
    Bark, Growl,
    Scratch, // kratzt sich mit dem Hinterlauf am Ohr
    Eat,
    Bow,     // Vorderkörper tief: eine Aufforderung zum Spiel
}

/// <summary>Was man einem Haustier sonst noch ansieht.</summary>
[Flags]
public enum PetMarks : byte
{
    None = 0,
    Happy = 1,  // der Hund wedelt, die Katze trägt den Schwanz hoch
    Collar = 2,
    Old = 4,    // graue Schnauze
    Owned = 8,  // gehört jemandem
    Purrs = 16,
}
