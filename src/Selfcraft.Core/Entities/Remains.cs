using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Was von erlegten Tieren bleibt, wie in Vintage Story: Ein Tier fällt als Kadaver zu Boden. Mit dem Messer ausgenommen
/// (rechte Maustaste halten) öffnet sich ein Fenster mit der Ausbeute: Fleisch (mehr, je besser das Tier genährt war), Fell
/// und Federn. Ist sie genommen, bleiben die Knochen liegen. Bleibt der Kadaver liegen, verwest er und es bleiben
/// ebenfalls die Knochen. Knochen sammelt man mit Rechtsklick auf; liegen gelassen zerfallen sie irgendwann.
/// Monster hinterlassen nichts davon: Sie zerfallen, und was sie fallen lassen, liegt gleich am Boden (<see cref="CreatureDef.Drops"/>).
/// </summary>
public static class Remains
{
    /// <summary>So viele Spieltage liegt ein Kadaver, bis er zu Knochen verwest ist.</summary>
    public const double CarcassDays = 4;

    /// <summary>So viele Spieltage bleiben Knochen liegen.</summary>
    public const double BonesDays = 5;

    public static bool Is(EntityKind kind) => kind is EntityKind.Carcass or EntityKind.Bones;

    /// <summary>Felder im Ausbeute-Fenster.</summary>
    public const int LootSlots = 6;

    /// <summary>So lange muss man die rechte Maustaste halten, um ein Tier auszunehmen (Vintage Story: 5 Sekunden für jedes Tier).</summary>
    public static double ButcherSeconds(EntityKind species) => 5;

    // ---------------- Ernährungszustand ----------------

    /// <summary>Ernährungszustand 0 bis 1 als Wort: abgemagert, mager, gut genährt, fett.</summary>
    public static string NutritionName(double nutrition) => NutritionClass(nutrition) switch
    {
        0 => "abgemagert",
        1 => "mager",
        2 => "gut genährt",
        _ => "fett",
    };

    /// <summary>Stufe des Ernährungszustands (0 abgemagert bis 3 fett).</summary>
    public static int NutritionClass(double nutrition) => nutrition < 0.25 ? 0 : nutrition < 0.5 ? 1 : nutrition < 0.75 ? 2 : 3;

    /// <summary>
    /// Gewicht des Tiers wie in Vintage Story (0,5 bis 1): Faktor für Fleisch und Fett. Fell und Federn bleiben gleich.
    /// Der Ernährungszustand 0 bis 1 ist hier das Gewicht 0,5 bis 1.
    /// </summary>
    public static double YieldFactor(double nutrition) => 0.5 + 0.5 * System.Math.Clamp(nutrition, 0, 1);

    /// <summary>Gewicht neuer wilder Tiere (Vintage Story).</summary>
    public const double SpawnWeightMin = 0.66, SpawnWeightMax = 0.86;

    public static double NutritionForWeight(double weight) => System.Math.Clamp((weight - 0.5) / 0.5, 0, 1);

    /// <summary>Was an einem Tier dran ist: an einem Jungtier weniger.</summary>
    public static CreatureDrop[] DropsOf(CreatureDef def, byte variant) =>
        Livestock.IsYoungOf(def.Kind, variant) ? Livestock.Of(def.Kind)!.BabyDrops : def.Drops;

    /// <summary>
    /// Was ein ausgenommenes Tier hergibt, nach Art und Ernährungszustand. <paramref name="eaten"/>: Diesen Teil von Fleisch und Fett hat ein
    /// Raubtier schon gefressen.
    /// </summary>
    public static List<ItemStack> RollDrops(CreatureDef def, double nutrition, Random rng, byte variant = 0, double eaten = 0)
    {
        var result = new List<ItemStack>();
        double weight = YieldFactor(nutrition) * (1 - System.Math.Clamp(eaten, 0, 1));
        foreach (var drop in DropsOf(def, variant))
        {
            double f = drop.ByWeight ? weight : 1;
            int n = BlockDrops.Amount(rng, drop.Avg * f, drop.Var * f);
            if (n > 0) result.Add(new ItemStack(drop.Item, n));
        }
        return result;
    }

    /// <summary>Dasselbe für ein bestimmtes Tier: Ein Geweih tragen Hirsch, Rehbock und Elchbulle, beim Rentier auch die Kuh; große Tiere geben Sehnen und Horn (<see cref="Bowyer.Loot"/>).</summary>
    public static List<ItemStack> Loot(CreatureDef def, byte variant, double nutrition, Random rng, double eaten = 0, byte breed = 0, byte antlers = Content.Animals.AntlerGrowth.Full)
    {
        var result = RollDrops(def, nutrition, rng, variant, eaten);
        for (int i = 0; i < result.Count; i++) result[i] = Content.Herdbook.BreedMarks.From(result[i], def.Kind, breed); // dem Fell sieht man die Rasse an
        if (Livestock.IsYoungOf(def.Kind, variant)) return result; // ohne Geweih und Horn, die Sehnen sind noch zu dünn
        if (def.Kind is EntityKind.Deer or EntityKind.Wapiti && !def.Antlerless && (variant == Livestock.Male || def.FemaleAntlers) && antlers == Content.Animals.AntlerGrowth.Full)
            result.Add(new ItemStack(Content.Animals.AntlerGrowth.ItemOf(def.Kind, breed), 1)); // im Bast taugt es noch nicht
        result.AddRange(Bowyer.Loot(def.Kind, variant));
        if (def.Kind == EntityKind.Sheep && Content.Wool.Fleece.Wool(breed, Content.Wool.Fleece.IsWoolly(antlers), Content.Wool.Fleece.FromPelt(breed, nutrition, antlers)) is { IsEmpty: false } wool) result.Add(wool);
        return result;
    }

    // ---------------- Übers Netz ----------------
    // Bei Tieren, Kadavern und Knochen trägt das Feld „Anzahl“ der Nachricht den Ernährungszustand in Prozent,
    // bei Kadavern zusätzlich ein Bit für „schon ausgenommen“ und darüber die Variante (Hirsch oder Hirschkuh, Keiler oder Bache).

    private const int ButcheredBit = 128, VariantShift = 8;

    public static ushort Pack(double nutrition, bool butchered, byte variant = 0) =>
        (ushort)((int)System.Math.Round(System.Math.Clamp(nutrition, 0, 1) * 100) | (butchered ? ButcheredBit : 0) | variant << VariantShift);

    /// <summary>Variante des toten Tiers, damit der Kadaver aussieht wie das Tier vorher.</summary>
    public static byte UnpackVariant(int count) => (byte)(count >> VariantShift);

    public static double UnpackNutrition(int count) => (count & 127) / 100.0;

    public static bool UnpackButchered(int count) => (count & ButcheredBit) != 0;

    /// <summary>Tiere werden zum Kadaver, Monster zerfallen; Krebse, Frösche und Quallen nimmt man ganz mit.</summary>
    public static bool LeavesCarcass(CreatureDef def) => def.Category != CreatureCategory.Monster && !WaterCreatures.DropsWhole(def.Kind);

    /// <summary>Wie viele Knochen eine Art hergibt.</summary>
    public static int BoneCount(EntityKind species) => species switch
    {
        EntityKind.Hare => 1,
        EntityKind.Chicken => 1,
        EntityKind.Duck => 1,
        EntityKind.Deer => 3,
        EntityKind.Wolf => 2,
        EntityKind.Bear => 4,
        EntityKind.Pig or EntityKind.Sheep or EntityKind.Goat => 3,
        EntityKind.Cattle => 5,
        EntityKind.Fox or EntityKind.Raccoon => 1,
        EntityKind.Hyena => 2,
        EntityKind.Gazelle => 3,
        EntityKind.Wapiti => 4,
        _ => 0,
    };

    /// <summary>Gibt es zu dieser Art Kadaver und Knochen?</summary>
    public static bool ValidSpecies(EntityKind species) =>
        Creatures.TryGet(species) is { } def && LeavesCarcass(def);

    /// <summary>Größe zum Anklicken und für die Schwerkraft: ein liegender Kadaver ist flacher und länger als das stehende Tier.</summary>
    public static (double HalfWidth, double Height) Size(EntityKind kind, EntityKind species, byte breed = 0)
    {
        var def = Creatures.TryGet(species) is null ? Creatures.All[0] : Breeds.Def(species, breed);
        return kind == EntityKind.Carcass
            ? (System.Math.Max(def.HalfWidth, def.Height * 0.4), System.Math.Max(0.2, def.HalfWidth * 1.3))
            : (System.Math.Max(0.25, def.HalfWidth), 0.2);
    }

    /// <summary>Name für die Blickziel-Anzeige, etwa „Kadaver (Reh, mager)“.</summary>
    public static string Name(EntityKind kind, EntityKind species, double nutrition, byte breed = 0)
    {
        string animal = Creatures.TryGet(species) is null ? "Tier" : Breeds.Of(species, breed)?.Name ?? Creatures.Get(species).Name;
        return kind == EntityKind.Carcass ? $"Kadaver ({animal}, {NutritionName(nutrition)})" : $"Knochen ({animal})";
    }

    /// <summary>
    /// Zustand unter dem Namen: ausgenommen, oder das Messer fehlt (nur wenn der Aufrufer <paramref name="hasKnife"/> falsch mitgibt). Knochen haben keinen.
    /// </summary>
    public static string ActionText(EntityKind kind, EntityKind species, bool butchered, bool hasKnife = true) => kind switch
    {
        EntityKind.Carcass when butchered => "Ausgenommen",
        EntityKind.Carcass when !hasKnife => "Braucht Messer",
        _ => "",
    };

    /// <summary>Hält der Spieler etwas, womit er einen Kadaver ausnehmen kann?</summary>
    public static bool CanButcher(ushort heldItem) => ItemRegistry.Tool(heldItem)?.Kind == ToolKind.Knife;
}
