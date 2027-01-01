using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Hunger der Raubtiere: <c>Fed</c> von 0 (verhungert fast) bis 1 (satt). Hungrige jagen, gehen an Kadaver und an Fleisch und Fisch am Boden; satte
/// sind ruhig. Sie verhungern nicht. Pflanzenfresser grasen und haben keinen. Zahlen vorläufig, von Claude.
/// </summary>
public static class Hunger
{
    /// <summary>In zwei Spieltagen wird aus satt hungrig; im Winter zehrt die Kälte.</summary>
    public const double PerDay = 0.375, WinterFactor = 1.5;

    /// <summary>Darunter ist es hungrig, halb verhungert, darüber satt; einmal am Fressen, frisst es bis <see cref="Sated"/>.</summary>
    public const double Hungry = 0.25, Starving = 0.1, Full = 0.8, Sated = 0.97;

    public static double After(double fed, double days, bool winter) => System.Math.Max(0, fed - days * PerDay * (winter ? WinterFactor : 1));

    /// <summary>Beim Erscheinen, <paramref name="roll"/> 0 bis 1: im Winter und im Vorfrühling (<paramref name="lean"/>) eher niedrig.</summary>
    public static double AtStart(bool lean, double roll) => lean ? 0.05 + 0.65 * roll : 0.15 + 0.85 * roll;

    /// <summary>Magere Zeit: Winter und März (<paramref name="month"/> 0 ist der Januar).</summary>
    public static bool IsLean(int month) => month is 11 or 0 or 1 or 2;

    /// <summary>Jagt diese Art? Junge fressen mit, jagen aber nicht.</summary>
    public static bool Hunts(EntityKind kind, byte variant, byte breed = 0) =>
        kind is EntityKind.Wolf or EntityKind.Bear or EntityKind.Fox or EntityKind.Hyena && !Gathers(kind, breed) && Livestock.IsAdult(variant);

    /// <summary>Panda- und Sonnenbär leben von Pflanzen und Früchten: Sie jagen nicht, gehen an kein Fleisch und hungern nicht.</summary>
    public static bool Gathers(EntityKind kind, byte breed) => kind == EntityKind.Bear && breed is Breeds.Panda or Breeds.SunBear;

    /// <summary>Beute von Wolf und Bär: Hase, Huhn, Schaf, Ziege, Hirsch, dazu Frischling und Kalb. Keiler, Bache, Rind und Elch sind zu wehrhaft.</summary>
    public static bool IsPrey(EntityKind kind, byte variant, byte breed = 0) => kind switch
    {
        EntityKind.Hare or EntityKind.Chicken or EntityKind.Sheep or EntityKind.Goat or EntityKind.Gazelle or EntityKind.Wapiti => true,
        EntityKind.Deer => breed != Breeds.Moose || Livestock.IsYoung(variant),
        EntityKind.Pig or EntityKind.Cattle => Livestock.IsYoung(variant),
        _ => false,
    };

    /// <summary>Jagt dieses Raubtier diese Beute? Der kleine Steppenwolf nimmt nur Hasen, Hühner und Junge, der Fuchs nur Hasen und Hühner, die Hyäne Gazellen, Ziegen, Hasen und Junge, die Streifenhyäne nur Hasen, Hühner und Junge.</summary>
    public static bool Takes(EntityKind hunter, byte itsBreed, EntityKind prey, byte variant, byte breed) =>
        IsPrey(prey, variant, breed) && hunter switch
        {
            EntityKind.Fox => prey is EntityKind.Hare or EntityKind.Chicken,
            EntityKind.Hyena when itsBreed == Breeds.Striped => prey is EntityKind.Hare or EntityKind.Chicken || Livestock.IsYoung(variant),
            EntityKind.Hyena => prey is EntityKind.Gazelle or EntityKind.Goat or EntityKind.Hare || Livestock.IsYoung(variant),
            EntityKind.Wolf => itsBreed != Breeds.Steppe || prey is EntityKind.Hare or EntityKind.Chicken || Livestock.IsYoung(variant),
            _ => true,
        };

    /// <summary>So viele Stück Fleisch braucht die Art, um von leer auf satt zu kommen.</summary>
    public static double Need(EntityKind kind) => kind == EntityKind.Bear ? 6 : kind == EntityKind.Fox ? 2 : 3;

    /// <summary>So viel macht diese Menge Fleisch satt.</summary>
    public static double Meal(EntityKind kind, double pieces) => pieces / Need(kind);

    /// <summary>Wie viel Fleisch an einem frischen Kadaver ist.</summary>
    public static double MeatOf(CreatureDef species, byte variant, double nutrition) =>
        Remains.DropsOf(species, variant).Where(d => d.Item is ItemIds.RawMeat or ItemIds.RawPoultry or ItemIds.RawBushmeat).Sum(d => d.Avg) * Remains.YieldFactor(nutrition);

    /// <summary>Geht ein Raubtier an diesen Gegenstand? An alles Fleisch, Fisch und Ei, roh oder zubereitet.</summary>
    public static bool Eats(ushort item) => item is ItemIds.Egg or ItemIds.FertileEgg || Livestock.Eats(EntityKind.Wolf, item) && item is not (ItemIds.Soybean or ItemIds.Peanut);

    /// <summary>Rohes Fleisch oder roher Fisch in der Hand: Das riecht ein hungriges Raubtier.</summary>
    public static bool Smells(ushort item) => item is ItemIds.RawMeat or ItemIds.RawPoultry or ItemIds.RawFillet or ItemIds.RawBushmeat;

    // ---------------- Jagd ----------------

    /// <summary>So weit sieht ein hungriges Raubtier Beute und Kadaver, und so weit um eine Jagd beginnt kein anderes Rudel eine zweite (Blöcke).</summary>
    public const double Sight = 24, OneHunt = 48;

    /// <summary>
    /// Bis auf diese Entfernung schleicht es sich an, dann rennt es los, so viel schneller als sonst. Wie lange der Atem reicht (Sekunden), ist jedes
    /// Mal anders: Die meisten Rehe entkommen, Schafe und Ziegen selten.
    /// </summary>
    public const double Rush = 6, Sprint = 1.35, SprintLeast = 2, SprintMost = 7;

    /// <summary>So lange (Sekunden) sucht ein hungriges Raubtier in der Nähe; findet es nichts, zieht es weiter, immer in eine Richtung.</summary>
    public const double Patience = 240;

    /// <summary>So lange dauert eine Jagd höchstens, und so lange ruht es nach einer erfolglosen (Sekunden).</summary>
    public const double HuntSeconds = 30, HuntRest = 90;

    // ---------------- Menschen ----------------

    /// <summary>
    /// So weit bemerkt ein Wolf einen Menschen, und so weit folgt er ihm; für den hungrigen Bären gilt die Zahl nur beim Folgen. Kälte treibt sie weiter.
    /// Nach Vintage Story: <c>seekingRange</c>, <c>belowTempSeekingRange</c> und <c>belowTempThreshold</c> in wolf-adult.json und bear-adult.json.
    /// </summary>
    public static double PersonRange(EntityKind kind, double temperature) => kind == EntityKind.Bear ? temperature < -10 ? 20 : 16 : temperature < -5 ? 25 : 15;

    /// <summary>
    /// So nah (Blöcke) wittert ein Wolf auch, wen er nicht sieht. Wer schleicht, den bemerkt er erst in diesem Anteil der Entfernung, und wer ihn getroffen
    /// hat, dem folgt er so viel weiter.
    /// </summary>
    public const double Scent = 7, Sneaking = 0.6, Angry = 1.5;

    /// <summary>
    /// So lange (Sekunden) sind Wolf und Bär höchstens hinter einem Menschen her, ohne ihn zu erwischen (dort die Vorgabe für <c>maxFollowTime</c>). Dann
    /// laufen sie davon und lassen ihn eine Weile (<see cref="HuntRest"/>) in Ruhe, außer er trifft sie. Dort versuchen sie es gleich wieder, wenn er noch
    /// nah ist.
    /// </summary>
    public const double ChaseSeconds = 60, LeavesFor = 6;

    /// <summary>
    /// Kommt es so lange (Sekunden) nicht heran, weil der Mensch zu hoch steht oder eine Wand dazwischen ist, läuft es im Bogen um ihn herum und versucht es
    /// neu, so weit von ihm (Blöcke); nach dem dritten Mal gibt es auf (dort <c>TryCircleTarget</c>).
    /// </summary>
    public const double BalkSeconds = 1, CircleNear = 4, CircleFar = 10;
    public const int Circles = 3;

    /// <summary>
    /// So schnell läuft es hinter einem Menschen her: Der Wolf hat dort <c>movespeed</c> 0,045 je Schritt, ein rennender Spieler 0,05, also neun Zehntel seines
    /// Tempos. Hinter Beute rennt er so schnell wie immer.
    /// </summary>
    public static double AfterPeople(CreatureDef def) => def.ChaseSpeed ?? def.RunSpeed;

    // ---------------- Beute ----------------

    /// <summary>So nah lässt Beute ein ruhiges, ein schleichendes und ein rennendes Raubtier heran, bevor sie flieht (Blöcke).</summary>
    public const double FearCalm = 5, FearStalking = 4.5, FearRunning = 12;

    /// <summary>Von so weit (Blöcke) kann ein Beutetier ein schleichendes Raubtier bemerken, mit dieser Aussicht je Blick (alle 0,25 s); eine Herde hat mehr Augen.</summary>
    public const double Wary = 12;
    public static double WaryChance(EntityKind kind) => kind is EntityKind.Deer or EntityKind.Hare or EntityKind.Gazelle or EntityKind.Wapiti ? 0.08 : 0.03;

    /// <summary>So lange frisst es an einem Stück Fleisch, am Kadaver und lose am Boden, und so lange ruht es satt (Sekunden).</summary>
    public const double CarcassSeconds = 4, BiteSeconds = 1.2, RestSeconds = 75;

    /// <summary>
    /// So viele wilde Raubtiere leben höchstens um einen Spieler, Junge mitgezählt. Sie zählen nicht zu den Plätzen der übrigen Tiere: Gefressen werden sie
    /// nicht, und so nähmen sie der Beute mit der Zeit alle weg.
    /// </summary>
    public const int MostHunters = 4;

    /// <summary>
    /// Wo Raubtiere leben, kommt Beute eher nach: um so viele Plätze steigt die Grenze <paramref name="cap"/> der übrigen Tiere, höchstens um gut ein Drittel.
    /// </summary>
    public static int MorePrey(int hunters, int cap) => System.Math.Min(System.Math.Min(hunters, MostHunters), (int)(cap * 0.35));

    /// <summary>
    /// Kommt in Gegenwart von Raubtieren jetzt nur Beute nach? Ausgewachsene Wildschweine, Auerochsen und Elche reißt und vertreibt keines. Nähme jede Art jeden frei
    /// gewordenen Platz ein, sammelten sie sich an: Im kühlen Land wurden es in fünf Tagen mit einem Rudel doppelt so viele, und jedes sechste Beutetier fehlte.
    /// Ohne Raubtiere ist rund jedes fünfte Tier wehrhaft; mehr als jedes vierte werden es deshalb auch mit ihnen nicht.
    /// </summary>
    public static bool OnlyPrey(int hunters, int defiant, int cap) => hunters > 0 && defiant >= cap / 4;
}
