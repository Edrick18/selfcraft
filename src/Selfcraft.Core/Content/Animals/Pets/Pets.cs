using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>Begabung einer Hunderasse, je 0 bis 1: Vieh treiben, Wild stellen und bringen, wachen, ausdauernd laufen.</summary>
public readonly record struct DogGifts(double Herd, double Hunt, double Guard, double Run);

/// <summary>
/// Hund, Katze und Maus. Vintage Story hat keine zahmen Hunde und Katzen; alles hier richtet sich nach der Wirklichkeit und nach unseren übrigen Tieren, die Zahlen sind
/// vorläufig (von Claude gesetzt). Die gemeinsamen Tabellen (Arten, Nachwuchs, Wesen, Rassen) holen sie sich von hier.
/// </summary>
public static class Pets
{
    /// <summary>Haustier mit eigenem Denken (GameServer.Pets.cs)?</summary>
    public static bool Is(EntityKind kind) => kind is EntityKind.Dog or EntityKind.Cat;

    /// <summary>Auch die Maus.</summary>
    public static bool IsOurs(EntityKind kind) => kind is EntityKind.Dog or EntityKind.Cat or EntityKind.Mouse;

    /// <summary>So groß stehen die Figuren da (sie sind größer gebaut).</summary>
    public const float DogScale = 0.84f, CatScale = 0.52f, MouseScale = 0.21f;

    // ---------------- Arten, Nachwuchs, Wesen ----------------

    public static readonly CreatureDef[] Species =
    [
        new(EntityKind.Dog, "Hund", CreatureCategory.Passive, 0.22, 0.68, 18, 1.7, 6.4, 5f, 1.2, [], Attack: DamageType.Pierce) { StrikeLead = 0.35, StrikePause = 1.3, StrikesRunning = true },
        new(EntityKind.Cat, "Katze", CreatureCategory.Passive, 0.13, 0.36, 8, 1.3, 6.0, 2f, 0.8, [], Attack: DamageType.Slash) { StrikeLead = 0.3, StrikePause = 1.2, StrikesRunning = true },
        new(EntityKind.Mouse, "Maus", CreatureCategory.Passive, 0.07, 0.1, 1, 1.1, 3.8, 0f, 0.3, []),
    ];

    public static readonly LivestockDef[] Stock =
    [
        // Hündin: Tragzeit 9 Tage, 1–3 Welpen, Pause 12–20 Tage; gefressen wird aus dem Napf, aus der Hand oder vom Boden
        new(EntityKind.Dog, "Hündin", "Hund", "Welpe", 9, 12, 20, 3, 1, 3, 336, 7, [FoodGroup.Protein], -100, 100, [], UsesTrough: false),
        new(EntityKind.Cat, "Katze", "Kater", "Kätzchen", 9, 12, 20, 3, 1, 3, 288, 4, [FoodGroup.Protein], -100, 100, [], UsesTrough: false),
    ];

    /// <summary>Gegenüber Menschen hat ein Haustier sein eigenes Denken; hier steht nur, wie weit es sie bemerkt.</summary>
    public static readonly TemperDef[] Tempers =
    [
        .. Enumerable.Range(0, 5).Select(b => new TemperDef(EntityKind.Dog, (byte)b) { Notice = 16, NoticeWithYoung = 16, Far = Act.Watch, FleesWhenHit = 1, BreaksAt = 0.4 }),
        .. Enumerable.Range(0, 5).Select(b => new TemperDef(EntityKind.Cat, (byte)b) { Notice = 14, NoticeWithYoung = 14, Far = Act.Watch, Shy = true, FleesWhenHit = 1, BreaksAt = 0.5 }),
    ];

    public static readonly BreedDef[] Races =
    [
        new(EntityKind.Dog, Breeds.HerdDog, "Hütehündin", "Hütehund", "Hütehundwelpe") { Speed = 1.08 },
        new(EntityKind.Dog, Breeds.HuntDog, "Jagdhündin", "Jagdhund", "Jagdhundwelpe") { Speed = 1.16, Health = 0.95 },
        new(EntityKind.Dog, Breeds.GuardDog, "Hofhündin", "Hofhund", "Hofhundwelpe") { Size = 1.14, Speed = 0.94, Health = 1.45, Damage = 1.5 },
        new(EntityKind.Dog, Breeds.SledDog, "Schlittenhündin", "Schlittenhund", "Schlittenhundwelpe") { Size = 1.04, Speed = 1.12, Health = 1.15, Damage = 1.1 },
        new(EntityKind.Dog, Breeds.Mongrel, "Mischlingshündin", "Mischling", "Mischlingswelpe") { Size = 0.9 },
        new(EntityKind.Cat, Breeds.TabbyCat, "Getigerte Katze", "Getigerter Kater", "Getigertes Kätzchen"),
        new(EntityKind.Cat, Breeds.BlackCat, "Schwarze Katze", "Schwarzer Kater", "Schwarzes Kätzchen"),
        new(EntityKind.Cat, Breeds.RedCat, "Rote Katze", "Roter Kater", "Rotes Kätzchen"),
        new(EntityKind.Cat, Breeds.CalicoCat, "Dreifarbige Katze", "Dreifarbiger Kater", "Dreifarbiges Kätzchen"),
        new(EntityKind.Cat, Breeds.ForestCat, "Waldkatze", "Waldkater", "Waldkätzchen") { Size = 1.18, Health = 1.25 },
    ];

    // ---------------- Hunde ----------------

    public static DogGifts GiftsOf(byte breed) => breed switch
    {
        Breeds.HerdDog => new(1, 0.45, 0.6, 0.7),
        Breeds.HuntDog => new(0.35, 1, 0.5, 0.8),
        Breeds.GuardDog => new(0.35, 0.3, 1, 0.4),
        Breeds.SledDog => new(0.3, 0.6, 0.55, 1),
        _ => new(0.55, 0.6, 0.65, 0.65),
    };

    /// <summary>So schnell folgt ein Hund höchstens; ein ausdauernder hält auch neben einem Reiter mit.</summary>
    public static double ChaseUp(byte breed) => 6.2 + 3 * GiftsOf(breed).Run;

    /// <summary>So weit meldet ein Hund, was sich nähert (Blöcke).</summary>
    public static double WarnRange(byte breed, double skill) => 18 + 14 * GiftsOf(breed).Guard + 6 * skill;

    /// <summary>Gelingt etwas? Ein ungeübtes Tier schafft es nur manchmal, die Begabung hilft.</summary>
    public static double Success(double skill, double gift) => System.Math.Clamp(0.2 + 0.35 * gift + 0.55 * skill, 0, 1);

    // ---------------- Katzen ----------------

    /// <summary>Wie gern (0 bis 1) sie eine Maus jagt, sobald sie eine bemerkt.</summary>
    public static double CatZeal(byte breed, bool night) => breed switch { Breeds.TabbyCat => 1, Breeds.BlackCat => night ? 0.95 : 0.4, Breeds.RedCat => 0.35, Breeds.CalicoCat => 0.65, _ => 0.85 };

    /// <summary>Wie viel (0 bis 1) sie am Tag verschläft.</summary>
    public static double CatSleeps(byte breed) => breed switch { Breeds.RedCat => 0.9, Breeds.BlackCat => 0.7, Breeds.TabbyCat => 0.4, _ => 0.5 };

    // ---------------- Futter und Zutrauen ----------------

    /// <summary>Was ein Hund oder eine Katze frisst: Fleisch, Fisch, Eier, dazu die Leckerli; Insekten nicht.</summary>
    public static bool Eats(ushort item) => item == PetIds.Treat || item is not (Content.Forage.ForageIds.Grubs or Content.Forage.ForageIds.Termites) && ItemRegistry.Exists(item) && ItemRegistry.Get(item).Food is { Group: FoodGroup.Protein };

    /// <summary>So viel satter macht eine Portion, und so lange (Spieltage) hält ein voller Bauch.</summary>
    public const double Meal = 0.5, TreatMeal = 0.12, FullDays = 3;

    /// <summary>Darunter sucht es seinen Napf und bettelt; ab hier geht es ihm so gut, dass es Junge bekommt. Verhungern kann es nie.</summary>
    public const double Hungry = 0.45, WellFed = 0.6;

    /// <summary>Ein Streuner fasst mit jeder Fütterung so viel Zutrauen; dazwischen braucht er eine Pause (echte Sekunden).</summary>
    public const double TrustPerMeal = 0.26, TrustPause = 12;

    // ---------------- Lernen ----------------

    /// <summary>So lange (Sekunden) nach dem, was es getan hat, versteht es noch, wofür es belohnt wird.</summary>
    public const double RewardWindow = 20;

    public const double LearnTreat = 0.14, LearnMeal = 0.1, LearnPraise = 0.05;

    /// <summary>Ein Tier, das selten etwas übt, verlernt es nicht; mehr als 1 geht nicht.</summary>
    public static double Learned(double before, double by, double gift) => System.Math.Min(1, before + by * (0.6 + 0.8 * gift));

    // ---------------- Nachwuchs und Alter ----------------

    /// <summary>So viele Haustiere einer Art leben höchstens im Umkreis, ehe keine Jungen mehr kommen.</summary>
    public const int Crowd = 8;
    public const double CrowdRange = 32;

    /// <summary>Spieltage, ab denen man ihm das Alter ansieht: graue Schnauze, es läuft ruhiger und schläft mehr. Es stirbt nie daran.</summary>
    public const double OldDays = 120;

    /// <summary>Rasse eines Jungen: von der Mutter oder vom Vater; dreifarbige Kater gibt es so gut wie nie, sie werden rot oder schwarz.</summary>
    public static byte Young(EntityKind kind, byte mother, byte father, bool male, double roll)
    {
        byte breed = roll < 0.5 ? mother : father;
        if (kind == EntityKind.Dog && mother != father && roll is > 0.35 and < 0.65) return Breeds.Mongrel;
        if (kind == EntityKind.Cat && breed == Breeds.CalicoCat && male) return roll * 4 % 1 < 0.5 ? Breeds.RedCat : Breeds.BlackCat;
        return breed;
    }

    /// <summary>Ab dieser Generation kommen die Jungen zahmer Wölfe als Hunde zur Welt.</summary>
    public const int DogGeneration = 3;

    // ---------------- Händler ----------------

    public const int DogPrice = 20, CatPrice = 12;

    public static int Price(EntityKind kind) => kind == EntityKind.Dog ? DogPrice : CatPrice;

    public static bool Sells(Content.Trade.TraderKind kind) => kind == Content.Trade.TraderKind.Agriculture;

    // ---------------- Mäuse ----------------

    /// <summary>So weit (Blöcke) hält eine Katze die Mäuse fern, und so sicher.</summary>
    public const double CatRange = 16, CatScares = 0.9;

    /// <summary>So nah an einer gespannten Falle geht eine Maus zuerst an den Köder.</summary>
    public const double TrapRange = 6;

    /// <summary>Mäuse an einem Ort, in einer Nacht, und wie lange (Sekunden) eine an einem Korn frisst. Mehr als <see cref="MiceANight"/> mal zwei Körner fehlen morgens nie.</summary>
    public const int MiceAtOnce = 2, MiceANight = 4, GrainsPerMouse = 2;
    public const double NibbleSeconds = 30;

    // ---------------- Namen für /tier ----------------

    public static (EntityKind Kind, byte Variant)? Named(string name) => name switch
    {
        "hund" or "dog" or "rüde" => (EntityKind.Dog, Livestock.Male),
        "hündin" or "huendin" => (EntityKind.Dog, Livestock.Female),
        "hundewelpe" or "puppy" => (EntityKind.Dog, Livestock.BabyFemale),
        "katze" or "cat" => (EntityKind.Cat, Livestock.Female),
        "kater" => (EntityKind.Cat, Livestock.Male),
        "kätzchen" or "kaetzchen" or "kitten" => (EntityKind.Cat, Livestock.BabyFemale),
        "maus" or "mouse" => (EntityKind.Mouse, 0),
        _ => null,
    };
}
