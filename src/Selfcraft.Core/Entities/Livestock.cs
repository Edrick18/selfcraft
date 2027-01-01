using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Werte einer Art, die sich vermehrt wie in Vintage Story (Vintage-Treue 7, Teil 3; entities/animal/mammal/hooved/pig-*.json,
/// sheep-*.json, BehaviorMultiply, BehaviorGrow): Weibchen fressen Portionen (vom Boden oder aus dem Trog); mit genug Portionen und
/// einem Männchen in der Nähe werden sie trächtig und werfen nach der Tragzeit Junge, eine Generation weiter. Junge wachsen zu
/// Erwachsenen ihres Geschlechts heran. Vintage-Treue 8, Teil 2: Ziege; Wölfe vermehren sich, fressen aber nur vom Boden;
/// Rehe vermehren sich nicht (Vintage Story: kein BehaviorMultiply), ihre Kitze wachsen aber heran. Wehren: Anteil, mit dem sich ein
/// Männchen oder Weibchen nach einem Treffer wehrt (aggressiveondamage), und wie lange.
/// </summary>
public sealed record LivestockDef(
    EntityKind Kind,
    string Female,
    string Male,
    string Baby,
    double PregnancyDays,
    double CooldownDaysMin,
    double CooldownDaysMax,
    double PortionsToMultiply,
    int LitterMin,
    int LitterMax,
    double GrowHours,
    float BabyHealth,
    FoodGroup[] Diet,
    double MinTemperature,
    double MaxTemperature,
    CreatureDrop[] BabyDrops,
    bool Breeds = true,
    bool UsesTrough = true,
    double MaleFightChance = 1,
    double FemaleFightChance = 1,
    double FightSeconds = 30,
    bool Milkable = false);

/// <summary>Nutztiere mit Herde und Nachwuchs. Varianten wie beim Huhn: 0 Weibchen, 1 Männchen, 2 Jungtier (männlich), 3 Jungtier (weiblich).</summary>
public static class Livestock
{
    public const byte Female = 0, Male = 1, Baby = 2, BabyFemale = 3;

    /// <summary>Zusatz zur Variante: Der Schneehase trägt sein Winterkleid. Geschlecht und Alter stecken in <see cref="Sex"/>.</summary>
    public const byte WinterCoat = 8;

    /// <summary>Die Variante ohne Winterkleid: Weibchen, Männchen oder Jungtier.</summary>
    public static byte Sex(byte variant) => (byte)(variant & ~WinterCoat);

    /// <summary>Umkreis, in dem ein Männchen sein muss (Vintage Story: 10 Blöcke).</summary>
    public const double MaleRange = 10;

    /// <summary>Umkreis, in dem die Herde ein getroffenes Tier hört (Vintage Story: NotifyRange 12).</summary>
    public const double AlarmRange = 12;

    /// <summary>Unter diesem Anteil Leben flieht ein Tier (Vintage Story: fleeondamage unter 40 %, Schwein 80 %, Schaf 85 %).</summary>
    public const double FleeHealth = 0.4;

    /// <summary>Wie weit sich ein Tier von seiner Herde entfernt, bevor es zurückgeht (vorläufig).</summary>
    public const double HerdRadius = 7;

    /// <summary>Ab dieser Generation greift ein Keiler nicht mehr von selbst an (Vintage Story: über Generation 2).</summary>
    public const int PeacefulGeneration = 3;

    private static readonly LivestockDef[] Defs =
    [
        // Wildschwein (pig-eurasian): Tragzeit 25 Tage, 2–6 Frischlinge, Pause 6–11 Tage, 10 Portionen, wachsen 168 h;
        // frisst Getreide, Obst, Gemüse und Eiweiß, keine Pastinake; 0 bis 20 °C
        new(EntityKind.Pig, "Bache", "Keiler", "Frischling", 25, 6, 11, 10, 2, 6, 168, 7,
            [FoodGroup.Grain, FoodGroup.Fruit, FoodGroup.Vegetable, FoodGroup.Protein], 0, 20,
            [new(ItemIds.RawMeat, 1.5), new(ItemIds.Hide, 1)], MaleFightChance: 0.9, FemaleFightChance: 0.6, FightSeconds: 20),
        // Wildschaf (sheep-bighorn, sheep-mouflon): Tragzeit 20 Tage, ein Lamm, Pause 4–11 Tage, 10 Portionen, wachsen 336 h;
        // frisst Getreide und Gemüse, keine Pastinake; −10 bis 20 °C
        new(EntityKind.Sheep, "Mutterschaf", "Widder", "Lamm", 20, 4, 11, 10, 1, 1, 336, 10,
            [FoodGroup.Grain, FoodGroup.Vegetable], -10, 20,
            [new(ItemIds.RawMeat, 1.5, 0.5), new(ItemIds.Hide, 1, 0.5)], MaleFightChance: 0.95, FemaleFightChance: 0.75, Milkable: true),
        // Vintage-Treue 8, Teil 2 — Ziege (goat-adult.json, goat-baby.json, EntityBehaviorMilkable): Tragzeit 20 Tage, ein Zicklein,
        // Pause 4–11 Tage, 10 Portionen, wachsen 336 h, Zicklein 10 Leben; frisst Gemüse und Getreide (ohne Reis und Pastinake);
        // ein Bock wehrt sich mit 50 %, eine Ziege nie; melkbar. Klima nach den Rassen (GoatClimates)
        new(EntityKind.Goat, "Ziege", "Bock", "Zicklein", 20, 4, 11, 10, 1, 1, 336, 10,
            [FoodGroup.Grain, FoodGroup.Vegetable], -19, 40,
            [new(ItemIds.RawMeat, 2, 1), new(ItemIds.Hide, 1, 0.5)], MaleFightChance: 0.5, FemaleFightChance: 0, Milkable: true),
        // Auerochse (kein Vorbild in Vintage Story, alles vorläufig von Claude): Tragzeit 30 Tage, ein Kalb, frisst Getreide und Gemüse; melkbar
        new(EntityKind.Cattle, "Kuh", "Stier", "Kalb", 30, 6, 11, 12, 1, 1, 400, 14,
            [FoodGroup.Grain, FoodGroup.Vegetable], -10, 30,
            [new(ItemIds.RawMeat, 5, 1), new(ItemIds.Hide, 1)], MaleFightChance: 0.9, FemaleFightChance: 0.4, Milkable: true),
        // Wolf (wolf-adult.json, wolf-baby.json; fehlende Werte aus den Standardwerten von EntityBehaviorMultiply): Tragzeit 3 Tage,
        // 1–2 Welpen, Pause 6–12 Tage, 3 Portionen Fleisch oder Ei nur vom Boden (kein Trog), wachsen 336 h, Welpe 5 Leben; −15 bis 15 °C
        new(EntityKind.Wolf, "Wölfin", "Wolf", "Welpe", 3, 6, 12, 3, 1, 2, 336, 5,
            [FoodGroup.Protein], -15, 15,
            [new(ItemIds.RawBushmeat, 2, 1), new(ItemIds.Hide, 1)], UsesTrough: false),
        // Reh und die übrigen Hirsche (deer-adult.json, deer-baby.json): vermehren sich nicht; Kitze wachsen in 672 h heran, 6 Leben; kein Klima (vorher
        // auch nicht). Namen und Maße der Rassen stehen in Entities.Breeds, wer sich wehrt, in Temper
        new(EntityKind.Deer, "Reh", "Rehbock", "Kitz", 0, 0, 0, 0, 0, 0, 672, 6,
            [FoodGroup.Grain, FoodGroup.Vegetable], -100, 100,
            [new(ItemIds.RawMeat, 2, 1), new(ItemIds.Hide, 1.3)], Breeds: false, MaleFightChance: 0, FemaleFightChance: 0),
        // Bär (in Vintage Story ohne Junge, Zahlen vorläufig von Claude): vermehrt sich nicht in der Hand des Menschen; Junge wachsen in 1344 h heran.
        // Namen und Maße der Rassen stehen in Entities.Breeds, wann er kämpft, in Temper
        new(EntityKind.Bear, "Bärin", "Bär", "Jungbär", 0, 0, 0, 0, 0, 0, 1344, 10,
            [FoodGroup.Protein], -100, 100,
            [new(ItemIds.RawBushmeat, 4, 1), new(ItemIds.Hide, 1.5, 0.5)], Breeds: false, UsesTrough: false),
        // Hasen (hare-adult.json, hare-baby.json): Tragzeit 5 Tage, 1–4 Junge, Pause 2–5 Tage, 2 Portionen Gemüse, wachsen 168 h
        new(EntityKind.Hare, "Häsin", "Rammler", "Junghase", 5, 2, 5, 2, 1, 4, 168, 2,
            [FoodGroup.Vegetable], -19, 40,
            [new(ItemIds.RawMeat, 1)], MaleFightChance: 0, FemaleFightChance: 0),
        .. Content.NewAnimals.Stock,
        .. Pets.Stock,
    ];

    /// <summary>
    /// Wo Ziegen erscheinen (goat-adult.json, spawnconditions der Rassen): Temperatur in °C, Regen
    /// 0–1 und Höhe wie in Vintage Story (1 = Meeresspiegel, 2 = Weltobergrenze). Eine Ziege erscheint, wenn eine Rasse passt.
    /// </summary>
    public static readonly (string Breed, double MinTemp, double MaxTemp, double MaxRain, double MinRain, double MinY, double MaxY)[] GoatClimates =
    [
        ("Angoraziege", -5, 12, 0.5, 0, 1.4, 1.8),
        ("Alpensteinbock", -15, 5, 0.7, 0, 1.4, 1.9),
        ("Nubischer Steinbock", 20, 40, 0.4, 0, 1.1, 1.4),
        ("Schraubenziege", 0, 15, 0.6, 0, 1.4, 1.9),
        ("Schneeziege", -19, 1, 0.8, 0, 1.5, 1.99),
        ("Nubische Ziege", 19, 30, 0.3, 0, 1.0, 1.4),
        ("Sirohi", 20, 30, 0.6, 0.3, 0.9, 1.3),
        ("Dagestan-Tur", 4, 18, 0.9, 0, 1.4, 1.9),
        ("Walliser Schwarzhals", -5, 10, 0.5, 0, 1.1, 1.5),
        ("Moschusochse", -30, -10, 0.8, 0, 0.9, 1.2),
        ("Goldtakin", 0, 14, 0.7, 0.1, 1.4, 1.8),
    ];

    /// <summary>Höhe wie in Vintage Story: bis zum Meeresspiegel 0–1, darüber 1–2 bis zur Weltobergrenze.</summary>
    public static double RelativeHeight(int y) => y <= World.WorldConstants.SeaLevel
        ? (double)y / World.WorldConstants.SeaLevel
        : 1 + (double)(y - World.WorldConstants.SeaLevel) / (World.WorldConstants.WorldHeight - World.WorldConstants.SeaLevel);

    /// <summary>Passt hier eine Ziegenrasse, oder genau diese (<paramref name="breed"/>)? Regen 0–1.</summary>
    public static bool GoatFits(double temperature, double rain, int y, string? breed = null)
    {
        double rel = RelativeHeight(y);
        return GoatClimates.Any(c => (breed is null || c.Breed == breed) && temperature >= c.MinTemp && temperature <= c.MaxTemp && rain >= c.MinRain && rain <= c.MaxRain
                                     && rel >= c.MinY && rel <= c.MaxY);
    }

    /// <summary>Melken (EntityBehaviorMilkable): 3 Sekunden halten, 10 Liter, einmal am Tag, bis 21 Tage nach dem Wurf.</summary>
    public const double MilkSeconds = 3, MilkLiters = 10, LactatingDays = 21, MilkEveryHours = 24;

    /// <summary>
    /// Wie wahrscheinlich ein Tier beim Melken unruhig wird und sich wehrt (Vintage Story: Generation 0 zu 95 %, danach
    /// 1 − Generation / 3, ab Generation 3 nie).
    /// </summary>
    public static double MilkAggroChance(int generation) => generation <= 0 ? 0.95 : System.Math.Max(0, 1 - generation / 3.0);

    /// <summary>Gibt das Weibchen gerade Milch? Stunden seit dem letzten Wurf und dem letzten Melken.</summary>
    public static bool Lactating(double hoursSinceBirth) => hoursSinceBirth >= 0 && hoursSinceBirth <= LactatingDays * 24;

    public static IReadOnlyList<LivestockDef> All => Defs;

    // Eine Tabelle statt jedes Mal zu suchen: Der Takt fragt das für jedes Tier oft
    private static readonly LivestockDef?[] ByKind = Table();

    private static LivestockDef?[] Table()
    {
        var table = new LivestockDef?[byte.MaxValue + 1];
        foreach (var d in Defs) table[(byte)d.Kind] ??= d;
        return table;
    }

    public static LivestockDef? Of(EntityKind kind) => ByKind[(byte)kind];

    public static bool Is(EntityKind kind) => Of(kind) is not null;

    public static bool IsMale(byte variant) => Sex(variant) is Male or Baby;

    public static bool IsAdult(byte variant) => Sex(variant) is Female or Male;

    public static bool IsYoung(byte variant) => Sex(variant) is Baby or BabyFemale;

    /// <summary>Größe der Figur: Jungtiere halb so groß.</summary>
    public static float Scale(byte variant) => IsYoung(variant) ? 0.55f : 1f;

    /// <summary>Frisst diese Art das? Nach Nahrungsgruppe wie in Vintage Story; Pastinake nie, Reis nicht bei Schwein, Schaf, Ziege und Rind (skipFoodTags).</summary>
    public static bool Eats(EntityKind kind, ushort itemId) =>
        kind is EntityKind.Wolf or EntityKind.Fox or EntityKind.Raccoon or EntityKind.Hyena && itemId is ItemIds.Egg or ItemIds.FertileEgg // Vintage-Treue 8, Teil 2: Wölfe fressen auch Eier
        || Of(kind) is { } def && itemId != ItemIds.Parsnip && ItemRegistry.Exists(itemId)
        && !(itemId == ItemIds.Rice && kind is EntityKind.Pig or EntityKind.Sheep or EntityKind.Goat or EntityKind.Cattle)
        && ItemRegistry.Get(itemId).Food is { } food && def.Diet.Contains(food.Group);

    /// <summary>Frisst diese Art das aus dem Trog? Schaf, Ziege und Rind dazu Trockengras, aber nur dort (Vintage Story: trough-large.json).</summary>
    public static bool EatsFromTrough(EntityKind kind, ushort itemId) =>
        Eats(kind, itemId) || itemId == ItemIds.DryGrass && kind is EntityKind.Sheep or EntityKind.Goat or EntityKind.Cattle;

    /// <summary>Kommt diese Art an den großen Futtertrog heran? Kleine Tiere nicht (Vintage Story: Huhn, Hase, Fuchs, Waschbär).</summary>
    public static bool ReachesLargeTrough(EntityKind kind) => kind is not (EntityKind.Chicken or EntityKind.Hare or EntityKind.Fox or EntityKind.Raccoon or EntityKind.Dog or EntityKind.Cat);

    /// <summary>Name nach Art und Variante, etwa „Keiler“, „Lamm“, „Rehbock“, „Hahn“.</summary>
    public static string Name(EntityKind kind, byte variant)
    {
        if (kind == EntityKind.Chicken) return Chickens.Name(variant);
        if (Of(kind) is not { } def) return Creatures.Get(kind).Name;
        return IsYoung(variant) ? def.Baby : Sex(variant) == Male ? def.Male : def.Female;
    }

    /// <summary>Hat die Art Varianten, die die Spiele sehen müssen (Geschlecht, Jungtier)?</summary>
    public static bool HasVariants(EntityKind kind) => kind is EntityKind.Chicken || Is(kind);

    /// <summary>
    /// Wie wahrscheinlich sich das Tier wehrt, wenn es oder seine Herde angegriffen wird (Vintage Story aggressiveondamage):
    /// Keiler 90 %, Bache 60 %, Widder 95 %, Mutterschaf 75 %, Bock 50 %, Ziege und Reh nie, Jungtiere nie. Bei Tieren mit eigenem Wesen gilt <see cref="Temper"/>.
    /// </summary>
    public static double FightChance(EntityKind kind, byte variant) => Of(kind) is not { } def || !IsAdult(variant) ? 0
        : variant == Male ? def.MaleFightChance : def.FemaleFightChance;

    /// <summary>Kann sich das Tier überhaupt wehren?</summary>
    public static bool FightsBack(EntityKind kind, byte variant) => FightChance(kind, variant) > 0;

    /// <summary>Jungtier einer Art mit Nachwuchs (Welpen jagen nicht und fliehen wie scheue Tiere).</summary>
    public static bool IsYoungOf(EntityKind kind, byte variant) => Is(kind) && IsYoung(variant);

    /// <summary>So oft erscheint ein Bär als Mutter mit Jungen (vorläufig, von Claude).</summary>
    private const double BearFamilies = 0.45;

    /// <summary>So oft erscheint ein Elch als Kuh mit Kalb (vorläufig, von Claude).</summary>
    private const double MooseFamilies = 0.4;

    /// <summary>
    /// Wie sich eine Herde zusammensetzt (Vintage Story: Gruppengröße und Begleiter). Rotte: Keiler, 1–2 Bachen, 0–3 Frischlinge;
    /// Schafe: Widder, 1–3 Mutterschafe, 0–3 Lämmer; Rehe: Bock, 1–3 Rehe, 0–2 Kitze; Rothirsche: Hirsch, 2–3 Kühe, 0–2 Kälber; Elche allein oder eine Kuh mit
    /// 1–2 Kälbern; Rentiere: 4–6 (Vintage Story: höchstens 5), davon höchstens ein Kalb; Ziegen: Bock, 1–2 Ziegen, 0–2 Zicklein;
    /// Rinder: Stier, 1–3 Kühe, 0–2 Kälber, Bisons: Bulle, 3–4 Kühe, 1–2 Kälber; Hühner: Hahn, 2–4 Hennen, 0–2 Küken; Wölfe: Rüde, 1–2 Wölfinnen, 0–2 Welpen, Steppenwölfe zu zweit, selten mit einem Welpen; Hasen 1–2, Wildkaninchen 2–4; Bären allein oder eine Bärin
    /// mit 1–2 Jungen, der Vater ist nie dabei, Panda- und Sonnenbär immer allein. Liefert die Varianten.
    /// </summary>
    public static List<byte> Herd(EntityKind kind, Random rng, byte breed = 0)
    {
        var list = new List<byte>();
        void Add(byte v, int n) { for (int i = 0; i < n; i++) list.Add(v); }
        void Young(int n) { for (int i = 0; i < n; i++) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale); }
        switch (kind)
        {
            case EntityKind.Deer when breed == Entities.Breeds.RedDeer:
                Add(Male, 1); Add(Female, rng.Next(2, 4)); Young(rng.Next(0, 3));
                break;
            case EntityKind.Deer when breed == Entities.Breeds.Moose:
                bool family = rng.NextDouble() < MooseFamilies;
                Add(family || rng.NextDouble() < 0.4 ? Female : Male, 1);
                if (family) Young(rng.Next(1, 3));
                break;
            case EntityKind.Deer when breed == Entities.Breeds.Reindeer:
                Add(Male, 1); Add(Female, rng.Next(3, 5)); Young(rng.Next(0, 2));
                break;
            case EntityKind.Wolf when breed == Entities.Breeds.Steppe:
                Add(Male, 1); Add(Female, 1); Young(rng.NextDouble() < 0.2 ? 1 : 0);
                break;
            case EntityKind.Pig when breed == Entities.Breeds.ElderBoar:
                Add(Male, 1); Add(Female, rng.NextDouble() < 0.5 ? 1 : 0); // pig-adult.json, eurasian-elder: allein oder mit einer alten Bache
                break;
            case EntityKind.Pig:
                Add(Male, 1); Add(Female, rng.Next(1, 3));
                for (int i = rng.Next(0, 4); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Sheep when breed >= Entities.Breeds.Merino:
                Add(Male, 1); Add(Female, breed == Entities.Breeds.Merino ? rng.Next(3, 6) : rng.Next(2, 5)); Young(rng.Next(0, 3)); // Hausschafe in größeren Herden
                break;
            case EntityKind.Sheep:
                Add(Male, 1); Add(Female, rng.Next(1, 4));
                for (int i = rng.Next(0, 4); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Deer when breed is Entities.Breeds.Brocket or Entities.Breeds.WaterDeer or Entities.Breeds.Pudu:
                bool doe = rng.NextDouble() < 0.6; // die kleinen leben allein, die Geiß manchmal mit Kitz
                Add(doe ? Female : Male, 1);
                if (doe && rng.NextDouble() < 0.3) Young(1);
                break;
            case EntityKind.Deer when breed is Entities.Breeds.Marsh or Entities.Breeds.Taruca or Entities.Breeds.Guemal:
                Add(Male, 1); Add(Female, rng.Next(1, 3)); Young(rng.Next(0, 2));
                break;
            case EntityKind.Deer when breed is Entities.Breeds.Chital or Entities.Breeds.Fallow:
                Add(Male, 1); Add(Female, rng.Next(2, 4)); Young(rng.Next(0, 3));
                break;
            case EntityKind.Deer:
                // Vintage-Treue 8, Teil 2: Kitze in der Herde (companions in deer-adult.json)
                Add(Male, 1); Add(Female, rng.Next(1, 4));
                for (int i = rng.Next(0, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Goat:
                Add(Male, 1); Add(Female, rng.Next(1, 3));
                for (int i = rng.Next(0, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Cattle when breed == Entities.Breeds.Bison:
                Add(Male, 1); Add(Female, rng.Next(3, 5)); Young(rng.Next(1, 3));
                break;
            case EntityKind.Cattle:
                Add(Male, 1); Add(Female, rng.Next(1, 4));
                for (int i = rng.Next(0, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Chicken when breed == Entities.Breeds.Leghorn:
                Add(Chickens.Rooster, 1); Add(Chickens.Hen, rng.Next(3, 7)); Add(Chickens.Chick, rng.Next(0, 2));
                break;
            case EntityKind.Chicken when breed == Entities.Breeds.Silkie:
                Add(Chickens.Rooster, 1); Add(Chickens.Hen, rng.Next(1, 4)); Add(Chickens.Chick, rng.Next(1, 5));
                break;
            case EntityKind.Chicken:
                Add(Chickens.Rooster, 1); Add(Chickens.Hen, rng.Next(2, 5)); Add(Chickens.Chick, rng.Next(0, 3));
                break;
            case EntityKind.Wolf:
                // Vintage-Treue 8, Teil 2: Rüde, Wölfinnen und Welpen (companions in wolf-adult.json)
                Add(Male, 1); Add(Female, rng.Next(1, 3));
                for (int i = rng.Next(0, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Bear when breed is Entities.Breeds.Panda or Entities.Breeds.SunBear:
                Add(rng.NextDouble() < 0.5 ? Female : Male, 1); // dort ohne Junge, sie leben allein
                break;
            case EntityKind.Bear:
                double roll = rng.NextDouble();
                Add(roll < BearFamilies || roll > 1 - (1 - BearFamilies) * 0.45 ? Female : Male, 1);
                if (roll < BearFamilies)
                    for (int i = rng.Next(1, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Baby : BabyFemale);
                break;
            case EntityKind.Hare:
                for (int i = breed == Entities.Breeds.Rabbit ? rng.Next(2, 5) : rng.Next(1, 3); i > 0; i--) list.Add(rng.NextDouble() < 0.5 ? Female : Male);
                break;
            case var k when Content.NewAnimals.Is(k):
                Content.NewAnimals.Herd(k, rng, list, breed);
                break;
            case EntityKind.Dog or EntityKind.Cat:
                Add(rng.NextDouble() < 0.5 ? Female : Male, 1); // Streuner sind allein
                break;
            default:
                Add(0, 1);
                break;
        }
        return list;
    }
}
