using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die neuen Tierarten des Pakets Wildlife: Fuchs, Waschbär, Hyäne, Gazelle und Wapiti. Nach Vintage Story (entities/animal/mammal: fox, raccoon, hyena,
/// gazelle, deer-elk); Zahlen dorther, die Leben mit dem Anteil, den die Rüstung durchlässt. Die gemeinsamen Tabellen (Arten, Nachwuchs, Wesen) holen sie
/// sich von hier.
/// </summary>
public static class NewAnimals
{
    public static bool Is(EntityKind kind) => kind is >= EntityKind.Fox and <= EntityKind.Wapiti;

    // ---------------- Arten ----------------

    public static readonly CreatureDef[] Species =
    [
        // Fuchs: scheu und klein, beißt nur in der Not; jagt Hasen und Hühner
        new(EntityKind.Fox, "Fuchs", CreatureCategory.Passive, 0.22, 0.55, 5, 1.8, 5.8, 4f, 1.1, [new(ItemIds.RawBushmeat, 2, 1), new(ItemIds.Hide, 1), new(ItemIds.Tallow, 0.25)],
            Attack: DamageType.Pierce, ResistSlash: 1.1f, ResistPierce: 0.9f) { StrikeLead = 0.35, StrikePause = 1.6 },
        new(EntityKind.Raccoon, "Waschbär", CreatureCategory.Passive, 0.26, 0.45, 5, 1.2, 4.5, 3f, 1.0, [new(ItemIds.RawBushmeat, 2, 1), new(ItemIds.Hide, 1), new(ItemIds.Tallow, 0.25)],
            Attack: DamageType.Pierce, ResistSlash: 1.1f, ResistPierce: 0.9f) { StrikeLead = 0.35, StrikePause = 1.5 },
        // Hyäne: greift Menschen, Gazellen und Ziegen an, die ihr nahe kommen
        new(EntityKind.Hyena, "Hyäne", CreatureCategory.Predator, 0.38, 0.95, 11, 1.8, 5.2, 6f, 1.3, [new(ItemIds.RawBushmeat, 5, 1), new(ItemIds.Hide, 1), new(ItemIds.Tallow, 0.6)], Armor: 0.1f,
            Attack: DamageType.Pierce, ResistSlash: 1.2f, ResistPierce: 0.8f) { StrikesRunning = true, StrikeLead = 0.5, StrikePause = 2.3, ChaseSpeed = 5.2 },
        // Gazelle: nur Flucht
        new(EntityKind.Gazelle, "Gazelle", CreatureCategory.Passive, 0.26, 1.05, 19, 1.8, 7.9, 0f, 1.0, [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 1.2, 0.2), new(ItemIds.Tallow, 1, 0.3)]),
        // Wapiti: groß wie der Rothirsch, mit dem mächtigen Geweih; das Reittier (Content/Riding)
        new(EntityKind.Wapiti, "Wapiti", CreatureCategory.Passive, 0.45, 1.5, 28.5f, 1.8, 8.25, 12f, 1.7, [new(ItemIds.RawMeat, 20, 5), new(ItemIds.Hide, 6, 1.5), new(ItemIds.Tallow, 2, 0.5)], Armor: 0.05f,
            Attack: DamageType.Pierce, ResistSlash: 1.2f, ResistPierce: 0.7f, ResistBlunt: 1.1f)
            { StrikesRunning = true, StrikeLead = 0.5, StrikePause = 3.2, Knock = 2.5, ChaseSpeed = 6.2, FemaleDamage = 0.75f },
    ];

    // ---------------- Nachwuchs ----------------

    public static readonly LivestockDef[] Stock =
    [
        // Fuchs: Tragzeit 5 Tage, 1–4 Welpen, Pause 2–5 Tage, 2 Portionen Fleisch oder Ei nur vom Boden
        new(EntityKind.Fox, "Füchsin", "Fuchs", "Fuchswelpe", 5, 2, 5, 2, 1, 4, 336, 3,
            [FoodGroup.Protein], -15, 15, [new(ItemIds.RawBushmeat, 1, 0.5), new(ItemIds.Hide, 0.5, 0.5)], UsesTrough: false, MaleFightChance: 0.6, FemaleFightChance: 0.6, FightSeconds: 15),
        // Waschbär: vermehrt sich nicht; Junge wachsen in 336 h heran
        new(EntityKind.Raccoon, "Waschbärin", "Waschbär", "Waschbärjunges", 0, 0, 0, 0, 0, 0, 336, 5,
            [FoodGroup.Fruit, FoodGroup.Protein], -4, 24, [new(ItemIds.RawBushmeat, 1), new(ItemIds.Hide, 0.5, 0.5)], Breeds: false, UsesTrough: false, MaleFightChance: 0.7, FemaleFightChance: 0.7, FightSeconds: 5),
        new(EntityKind.Hyena, "Hyäne", "Hyänenrüde", "Hyänenwelpe", 3, 6, 12, 3, 1, 2, 336, 5,
            [FoodGroup.Protein], 10, 45, [new(ItemIds.RawBushmeat, 2, 1), new(ItemIds.Hide, 0.5, 0.5)], UsesTrough: false, MaleFightChance: 0.8, FemaleFightChance: 0.6, FightSeconds: 20),
        new(EntityKind.Gazelle, "Gazelle", "Gazellenbock", "Gazellenkitz", 0, 0, 0, 0, 0, 0, 336, 5,
            [FoodGroup.Vegetable, FoodGroup.Fruit], -100, 100, [new(ItemIds.RawMeat, 2, 1), new(ItemIds.Hide, 1.3)], Breeds: false, MaleFightChance: 0, FemaleFightChance: 0),
        // Wapiti: vermehrt sich nicht; Kälber wachsen in 672 h heran, 9 Leben
        new(EntityKind.Wapiti, "Wapitikuh", "Wapitihirsch", "Wapitikalb", 0, 0, 0, 0, 0, 0, 672, 9,
            [FoodGroup.Grain, FoodGroup.Vegetable], -100, 100, [new(ItemIds.RawMeat, 2, 1), new(ItemIds.Hide, 1.3)], Breeds: false, MaleFightChance: 0, FemaleFightChance: 0),
    ];

    // ---------------- Wesen ----------------

    private static readonly TemperDef Elk = new(EntityKind.Wapiti, 0)
    {
        Grazer = true, Notice = 24, FleesAt = 20, FleesTo = 32, StareSeconds = 4, FleesWhenHit = 1, BreaksAt = 0.4,
    };

    private static readonly TemperDef Fox = new(EntityKind.Fox, Breeds.RedFox)
    {
        Notice = 18, NoticeWithYoung = 18, Far = Act.Flee, Near = 5, ThreatSeconds = 2, Bluffs = 0.6, YoungRange = 4, Shy = true, FleesWhenHit = 0.4, BreaksAt = 0.5,
    };

    public static readonly TemperDef[] Tempers =
    [
        // Fuchs: flieht schon von weitem; getroffen oder in der Enge beißt er eher, als er rennt
        Fox,
        Fox with { Breed = Breeds.ArcticFox },
        new(EntityKind.Raccoon, 0) { Notice = 16, NoticeWithYoung = 16, Far = Act.Flee, Near = 5, ThreatSeconds = 1.5, Bluffs = 0.5, YoungRange = 4, Shy = true, FleesWhenHit = 0.3, BreaksAt = 0.4 },
        // Hyäne: wer ihr näher als 10 kommt, wird bedroht und angegriffen
        new(EntityKind.Hyena, 0)
        {
            Notice = 16, NoticeWithYoung = 18, Near = 10, ThreatSeconds = 1.5, Bluffs = 0.4, HungryRange = 14, HungryThreatSeconds = 1, YoungRange = 6, FightsForYoung = true,
            FleesWhenHit = 0.6, BreaksAt = 0.4,
        },
        new(EntityKind.Gazelle, 0) { Grazer = true, Notice = 30, FleesAt = 24, FleesTo = 40, StareSeconds = 2, FleesWhenHit = 1, BreaksAt = 0.4, Zigzags = true, Bounds = true, Follows = true },
        // Wapiti: wie der Rothirsch; der Bulle wehrt sich jedes zweite Mal und hält in der Brunft stand
        Elk with
        {
            Bull = Elk with { FleesWhenHit = 0.5 },
            Rutting = Elk with { Near = 9, ChargesAt = 5, ThreatSeconds = 2, FleesWhenHit = 0.1 },
        },
    ];

    // ---------------- Rudel und Herden ----------------

    /// <summary>Wie sich eine Herde dieser Art und Rasse zusammensetzt (Varianten).</summary>
    public static void Herd(EntityKind kind, Random rng, List<byte> list, byte breed = 0)
    {
        void Add(byte variant, int n) { for (int i = 0; i < n; i++) list.Add(variant); }
        void Young(int n) { for (int i = 0; i < n; i++) list.Add(rng.NextDouble() < 0.5 ? Livestock.Baby : Livestock.BabyFemale); }
        double roll = rng.NextDouble();
        switch (kind)
        {
            // Fuchs und Waschbär: eine Mutter mit Jungen, ein Paar oder eines allein
            case EntityKind.Fox or EntityKind.Raccoon:
                if (roll < 0.35) { Add(Livestock.Female, 1); Young(rng.Next(1, 3)); }
                else if (roll < 0.6) { Add(Livestock.Male, 1); Add(Livestock.Female, 1); }
                else Add(roll < 0.8 ? Livestock.Male : Livestock.Female, 1);
                break;
            // Streifenhyäne: allein oder ein Paar, manchmal mit einem Welpen; Schabrackenhyäne: ein Einzelgänger
            case EntityKind.Hyena when breed == Breeds.Striped:
                if (roll < 0.5) { Add(Livestock.Male, 1); Add(Livestock.Female, 1); Young(roll < 0.2 ? 1 : 0); }
                else Add(roll < 0.75 ? Livestock.Male : Livestock.Female, 1);
                break;
            case EntityKind.Hyena when breed == Breeds.BrownHyena:
                Add(roll < 0.5 ? Livestock.Male : Livestock.Female, 1);
                if (roll > 0.8) Young(rng.Next(1, 3));
                break;
            case EntityKind.Hyena:
                Add(Livestock.Male, 1); Add(Livestock.Female, rng.Next(1, 3)); Young(rng.Next(0, 3));
                break;
            case EntityKind.Gazelle when breed == Breeds.Dorcas:
                Add(Livestock.Male, 1); Add(Livestock.Female, rng.Next(1, 3)); Young(rng.Next(0, 2));
                break;
            case EntityKind.Gazelle:
                Add(Livestock.Male, 1); Add(Livestock.Female, rng.Next(2, 5)); Young(rng.Next(0, 3));
                break;
            case EntityKind.Wapiti when breed == Breeds.Tule:
                Add(Livestock.Male, 1); Add(Livestock.Female, rng.Next(3, 6)); Young(rng.Next(0, 3));
                break;
            default:
                Add(Livestock.Male, 1); Add(Livestock.Female, rng.Next(1, 4)); Young(rng.Next(0, 3));
                break;
        }
    }

    // ---------------- Vorkommen ----------------

    /// <summary>So viele Blöcke über dem Meer zählen die Hügel, in denen der Wapiti auch im Gemäßigten lebt.</summary>
    public const int ElkHills = 30;

    /// <summary>
    /// Wo die Art erscheint: Jahresmittel <paramref name="mean"/> in °C, Regen 0–1, Höhe <paramref name="y"/>. Der Wapiti richtet sich wie in Vintage Story
    /// nach der Temperatur in seiner Höhe (dort −14 bis −2 °C im Hochland); bei uns auch in kühlen Gegenden, sonst gäbe es beim gemäßigten Start kein Reittier.
    /// </summary>
    public static bool Fits(EntityKind kind, double mean, double rain, int y)
    {
        double here = mean - Climate.HeightCooling(y);
        return kind switch
        {
            EntityKind.Fox => mean <= 15 && rain >= 0.25, // unter −10 °C der Polarfuchs (Breeds)
            EntityKind.Raccoon => mean is >= -4 and <= 24 && rain >= 0.25 || Breeds.HotAndWet(mean, rain), // dort Krabben- und Cozumel-Waschbär
            EntityKind.Hyena => mean >= 18,
            EntityKind.Gazelle => mean >= 17 && rain <= 0.55,
            EntityKind.Wapiti => rain >= 0.2 && here >= -14 && here <= (y - WorldConstants.SeaLevel >= ElkHills ? 10 : 6)
                || rain is >= 0.2 and <= Breeds.TuleDry && here is >= -2 and <= Breeds.TuleWarm, // der Tule-Wapiti im trockenen, offenen Land
            _ => true,
        };
    }

    /// <summary>Fuchs und Waschbär sind nachts unterwegs.</summary>
    public static bool RestsByDay(EntityKind kind) => kind is EntityKind.Fox or EntityKind.Raccoon;

    // ---------------- Namen für /tier ----------------

    public static (EntityKind Kind, byte Variant)? Named(string name) => name switch
    {
        "fuchs" or "fox" => (EntityKind.Fox, Livestock.Male),
        "füchsin" or "fuechsin" or "vixen" => (EntityKind.Fox, Livestock.Female),
        "fuchswelpe" => (EntityKind.Fox, Livestock.BabyFemale),
        "waschbär" or "waschbaer" or "raccoon" => (EntityKind.Raccoon, Livestock.Male),
        "waschbärin" or "waschbaerin" => (EntityKind.Raccoon, Livestock.Female),
        "waschbärjunges" => (EntityKind.Raccoon, Livestock.BabyFemale),
        "hyäne" or "hyaene" or "hyena" => (EntityKind.Hyena, Livestock.Female),
        "hyänenrüde" => (EntityKind.Hyena, Livestock.Male),
        "hyänenwelpe" => (EntityKind.Hyena, Livestock.BabyFemale),
        "gazelle" => (EntityKind.Gazelle, Livestock.Female),
        "gazellenbock" => (EntityKind.Gazelle, Livestock.Male),
        "gazellenkitz" => (EntityKind.Gazelle, Livestock.BabyFemale),
        "wapiti" => (EntityKind.Wapiti, Livestock.Male),
        "wapitikuh" => (EntityKind.Wapiti, Livestock.Female),
        "wapitikalb" => (EntityKind.Wapiti, Livestock.BabyFemale),
        _ => null,
    };
}
