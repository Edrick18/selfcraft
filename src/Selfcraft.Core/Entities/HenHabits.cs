namespace Selfcraft.Core.Entities;

/// <summary>
/// Was die Hühnerrassen im Stall unterscheidet (<see cref="Breeds"/>). Das Landhuhn hat die bisherigen Werte; alle Zahlen sind von Claude gesetzt und vorläufig, nach dem,
/// was man über die Rassen weiß.
/// </summary>
/// <param name="LayRest">Pause nach dem Legen als Vielfaches der üblichen (<see cref="Chickens.LayCooldownMin"/>): kleiner heißt mehr Eier.</param>
/// <param name="Broody">An so vielen Tagen ist eine Henne in Brutlaune und setzt sich auf ein volles Nest (Anteil); 0: nie.</param>
/// <param name="Hatching">Wie schnell unter ihr die Küken reifen (1: in <see cref="Chickens.IncubationDays"/> Tagen).</param>
/// <param name="Growth">Zeit bis zum ausgewachsenen Huhn als Vielfaches der üblichen.</param>
/// <param name="LaysAbove">Unter dieser Lufttemperatur (°C) legt sie nicht; null: immer.</param>
/// <param name="Frost">So viel wärmer (oder kälter) als dem Landhuhn ist ihm bei Kälte (°C): Danach richtet sich, wie es im Winter abmagert.</param>
/// <param name="Shell">Farbe der Eierschale.</param>
/// <param name="Egg">Farbe des Eis in Worten, für das Lexikon.</param>
public sealed record HenHabits(byte Breed, double LayRest, double Broody, double Hatching, double Growth, double? LaysAbove, double Frost, int Shell, string Egg)
{
    private static readonly HenHabits[] All =
    [
        new(Breeds.Fowl, 1, 1, 1, 1, null, 0, 0xE2C4A0, "hellbraun"),
        new(Breeds.Leghorn, 0.6, 0, 1, 0.9, 6, -5, 0xF7F5EF, "weiß"),
        new(Breeds.Brahma, 1.4, 0.35, 1, 1.5, null, 14, 0x9A5A33, "dunkelbraun"),
        new(Breeds.Silkie, 1.7, 1, 1.4, 1, 8, -3, 0xF2DFC4, "cremefarben"),
        new(Breeds.Araucana, 1.05, 0.6, 1, 1.05, -4, 3, 0x86C6BC, "türkis"),
    ];

    public static HenHabits Of(byte breed) => breed < All.Length ? All[breed] : All[0];

    /// <summary>Spielstunden bis zur nächsten Altersstufe.</summary>
    public double GrowHours(byte variant) => Chickens.GrowHours(variant) * Growth;

    /// <summary>Ist die Henne <paramref name="hen"/> an diesem Spieltag in Brutlaune? Bei jeder an anderen Tagen, am selben Tag immer gleich.</summary>
    public bool WantsToSit(int hen, long day) => Broody >= 1 || Broody > 0 && Gen.Hashing.Unit(7411, hen, 0, (int)day) < Broody;

    /// <summary>Ist ihr zum Legen warm genug?</summary>
    public bool WarmEnough(double air) => LaysAbove is not { } least || air >= least;
}
