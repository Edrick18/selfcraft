using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Classes;

/// <summary>Die sechs Figurenklassen (wie in Vintage Story). Die Zahl steht im Spielstand und in Nachrichten: nie umnummerieren.</summary>
public enum ClassId : byte
{
    Commoner,
    Hunter,
    Malefactor,
    Clockmaker,
    Blackguard,
    Tailor,
}

/// <summary>Eine Eigenschaft, die eine Klasse hat: Zahlen, eigene Rezepte oder beides.</summary>
public enum TraitId : byte
{
    Marksman, Butcher, Fleetfooted, Bowyer, Farsighted, Claustrophobic,
    Forager, Pilferer, Furtive, Improviser, Frail, Nervous,
    Soldier, Hardy, Merciless, Ravenous, Nearsighted, Heavyhanded,
    Clothier, Mender, Civil, Weak, Kind,
}

/// <summary>Ein Wert, den Eigenschaften ändern. Die Zahlen dazu sind Anteile (+0,2 = 20 % mehr), nur <see cref="Health"/> ist in Lebenspunkten.</summary>
public enum ClassStat : byte
{
    Melee,       // Schaden mit der Waffe in der Hand
    Ranged,      // Schaden von Pfeil, Bolzen, Speer, Wurfsachen und Schusswaffen
    Accuracy,    // Zielen
    Draw,        // wie schnell der Pfeil eines Bogens fliegt
    AnimalLoot,  // Ausbeute beim Ausnehmen
    ButcherTime, // wie lange das Ausnehmen dauert
    Walk,        // Lauftempo
    Forage,      // Beeren, Pilze, Kaktusfrüchte
    WildCrop,    // Feldfrüchte, die wild wachsen
    Chest,       // Beute alter Truhen
    Coins,       // Münzen aus Truhen und der Waschpfanne
    SeekRange,   // ab welcher Entfernung Tiere einen bemerken
    Mining,      // Abbautempo an Stein und Erz
    Ore,         // Ausbeute aus Erz
    Health,      // Lebenspunkte
    Hunger,      // Hunger
    ArmorWear,   // Verschleiß der Rüstung bei Treffern
    ArmorWalk,   // wie sehr die Rüstung bremst
}

/// <summary>Name, Zahlen und gegebenenfalls ein Satz über eigene Rezepte; <paramref name="Good"/>: Vorteil (grün) oder Nachteil (rot).</summary>
public sealed record ClassTrait(TraitId Id, string Name, bool Good, (ClassStat Stat, float Value)[] Effects, string? Recipes = null)
{
    /// <summary>Alles, was die Eigenschaft tut, als Zeilen, für Fenster und Lexikon.</summary>
    public IEnumerable<string> Lines
    {
        get
        {
            foreach (var (stat, value) in Effects) yield return CharacterClasses.Line(stat, value);
            if (Recipes is not null) yield return Recipes;
        }
    }
}

public sealed record CharacterClass(ClassId Id, string Name, string Text, ClassTrait[] Traits)
{
    public bool Has(TraitId trait) => Traits.Any(t => t.Id == trait);
}

/// <summary>
/// Klassen und ihre Eigenschaften nach dem Vorbild von Vintage Story (config/traits.json), mit eigenen Namen und Texten. Ohne eigene Wirkung sind nur die
/// Sonderstärken des Uhrmachers (Maschinenwesen und Geschichte gibt es hier nicht), sie fehlen.
/// </summary>
public static class CharacterClasses
{
    private static ClassTrait T(TraitId id, string name, bool good, string? recipes, params (ClassStat, float)[] effects) => new(id, name, good, effects, recipes);

    public static readonly ClassTrait[] Traits =
    [
        T(TraitId.Marksman, "Scharfschütze", true, null, (ClassStat.Ranged, 0.2f), (ClassStat.Accuracy, 0.3f), (ClassStat.Draw, 0.2f)),
        T(TraitId.Butcher, "Ausweider", true, null, (ClassStat.AnimalLoot, 0.1f), (ClassStat.ButcherTime, -0.25f)),
        T(TraitId.Fleetfooted, "Flinke Beine", true, null, (ClassStat.Walk, 0.1f)),
        T(TraitId.Bowyer, "Bogenbauer", true, "Baut einfachen Bogen und Kompositbogen auch im Herstellraster und Steinpfeile ohne Feder."),
        T(TraitId.Farsighted, "Weitsichtig", false, null, (ClassStat.Melee, -0.15f)),
        T(TraitId.Claustrophobic, "Platzangst", false, null, (ClassStat.Ore, -0.15f), (ClassStat.Mining, -0.1f)),

        T(TraitId.Forager, "Sammler", true, null, (ClassStat.Forage, 0.1f), (ClassStat.WildCrop, 0.2f)),
        T(TraitId.Pilferer, "Langfinger", true, null, (ClassStat.Chest, 0.15f), (ClassStat.Coins, 0.1f)),
        T(TraitId.Furtive, "Leisetreter", true, null, (ClassStat.SeekRange, -0.35f)),
        T(TraitId.Improviser, "Bastler", true, "Nur er knüpft Schleudern."),
        T(TraitId.Frail, "Schmächtig", false, null, (ClassStat.Health, -2.5f), (ClassStat.Draw, -0.25f)),
        T(TraitId.Nervous, "Nervös", false, null, (ClassStat.Melee, -0.15f)),

        T(TraitId.Soldier, "Haudegen", true, null, (ClassStat.Melee, 0.3f), (ClassStat.ArmorWear, -0.15f), (ClassStat.ArmorWalk, -0.25f)),
        T(TraitId.Hardy, "Zäh", true, null, (ClassStat.Mining, 0.1f), (ClassStat.Health, 5)),
        T(TraitId.Merciless, "Gnadenlos", true, "Nur er fertigt Wächterklinge und Wächterschild."),
        T(TraitId.Ravenous, "Vielfraß", false, null, (ClassStat.Hunger, 0.3f)),
        T(TraitId.Nearsighted, "Kurzsichtig", false, null, (ClassStat.Ranged, -0.15f)),
        T(TraitId.Heavyhanded, "Grobschlächtig", false, null, (ClassStat.Chest, -0.1f), (ClassStat.Forage, -0.15f), (ClassStat.WildCrop, -0.2f)),

        T(TraitId.Clothier, "Näher", true, "Nur er macht Nähzeug auch ohne Knochennadel, aus Zwirn und einem Stock."),
        T(TraitId.Mender, "Flickkunst", true, null, (ClassStat.ArmorWear, -0.25f)),
        T(TraitId.Civil, "Städter", false, null, (ClassStat.Forage, -0.1f)),
        T(TraitId.Weak, "Schwächlich", false, null, (ClassStat.Health, -2), (ClassStat.Mining, -0.1f)),
        T(TraitId.Kind, "Weichherzig", false, null, (ClassStat.AnimalLoot, -0.1f), (ClassStat.ButcherTime, 0.25f)),
    ];

    private static ClassTrait[] Of(params TraitId[] ids) => [.. ids.Select(id => Traits[(int)id])];

    public static readonly CharacterClass[] All =
    [
        new(ClassId.Commoner, "Bürger", "Keine Vorteile und keine Nachteile.", []),
        new(ClassId.Hunter, "Jäger", "Trifft aus der Ferne, kennt sich mit Beute aus und ist schnell zu Fuß. Im Handgemenge und im Stollen taugt er weniger.",
            Of(TraitId.Marksman, TraitId.Butcher, TraitId.Fleetfooted, TraitId.Bowyer, TraitId.Farsighted, TraitId.Claustrophobic)),
        new(ClassId.Malefactor, "Übeltäter", "Findet mehr als andere und bleibt lange unbemerkt. Dafür hält er wenig aus.",
            Of(TraitId.Forager, TraitId.Pilferer, TraitId.Furtive, TraitId.Improviser, TraitId.Frail, TraitId.Nervous)),
        new(ClassId.Clockmaker, "Uhrmacher", "Schnell zu Fuß, aber zart gebaut und ungeschickt mit Waffen.",
            Of(TraitId.Fleetfooted, TraitId.Frail, TraitId.Nervous)),
        new(ClassId.Blackguard, "Wächter", "Steht im Kampf und trägt die Rüstung leicht. Er isst viel und taugt schlecht zum Sammeln.",
            Of(TraitId.Soldier, TraitId.Hardy, TraitId.Merciless, TraitId.Ravenous, TraitId.Nearsighted, TraitId.Heavyhanded)),
        new(ClassId.Tailor, "Schneider", "Versteht sich aufs Nähen und schont seine Rüstung. Kräftig ist er nicht.",
            Of(TraitId.Clothier, TraitId.Mender, TraitId.Civil, TraitId.Weak, TraitId.Kind)),
    ];

    public static bool Is(ClassId id) => (int)id < All.Length;

    public static CharacterClass Get(ClassId id) => All[Is(id) ? (int)id : 0];

    /// <summary>Die Klasse mit dieser Eigenschaft, die zuerst in der Liste steht.</summary>
    public static CharacterClass First(TraitId trait) => All.First(c => c.Has(trait));

    /// <summary>Eine Zeile „Nahkampfschaden +30 %“; Lebenspunkte als Zahl, alles andere in Prozent.</summary>
    public static string Line(ClassStat stat, float value)
    {
        if (stat == ClassStat.Health) return $"Lebenspunkte {Hunting.Signed(value)}";
        string v = Hunting.Signed(MathF.Round(value * 100));
        return stat switch
        {
            ClassStat.Melee => $"Nahkampfschaden {v} %",
            ClassStat.Ranged => $"Fernschaden {v} %",
            ClassStat.Accuracy => $"Zielgenauigkeit {v} %",
            ClassStat.Draw => $"Pfeiltempo {v} %",
            ClassStat.AnimalLoot => $"Ausbeute beim Ausnehmen {v} %",
            ClassStat.ButcherTime => $"Dauer des Ausnehmens {v} %",
            ClassStat.Walk => $"Lauftempo {v} %",
            ClassStat.Forage => $"Ertrag beim Sammeln {v} %",
            ClassStat.WildCrop => $"Ertrag wilder Feldfrüchte {v} %",
            ClassStat.Chest => $"Beute aus alten Truhen {v} %",
            ClassStat.Coins => $"Münzfunde {v} %",
            ClassStat.SeekRange => $"Tiere bemerken dich aus {v} % Entfernung",
            ClassStat.Mining => $"Abbautempo an Stein und Erz {v} %",
            ClassStat.Ore => $"Ausbeute aus Erz {v} %",
            ClassStat.Hunger => $"Hunger {v} %",
            ClassStat.ArmorWear => $"Verschleiß der Rüstung {v} %",
            ClassStat.ArmorWalk => $"Bremse durch die Rüstung {v} %",
            _ => v,
        };
    }
}

/// <summary>Die Werte einer Klasse, aufsummiert. Ohne Wirkung: <see cref="Commoner"/>.</summary>
public sealed class ClassStats
{
    private static readonly ClassStats[] ByClass = [.. CharacterClasses.All.Select(c => new ClassStats(c))];

    private readonly float[] _sum = new float[System.Enum.GetValues<ClassStat>().Length];

    private ClassStats(CharacterClass of)
    {
        Class = of;
        foreach (var trait in of.Traits)
            foreach (var (stat, value) in trait.Effects) _sum[(int)stat] += value;
    }

    public CharacterClass Class { get; }

    public ClassId Id => Class.Id;

    public static ClassStats Commoner => ByClass[0];

    public static ClassStats Of(ClassId id) => ByClass[CharacterClasses.Is(id) ? (int)id : 0];

    /// <summary>Die Summe der Anteile (bei Lebenspunkten der Punkte), 0 ohne Wirkung.</summary>
    public float Add(ClassStat stat) => _sum[(int)stat];

    /// <summary>Womit der Wert malgenommen wird: 1 ohne Wirkung, nie unter 0.</summary>
    public float Factor(ClassStat stat) => MathF.Max(0, 1 + _sum[(int)stat]);

    /// <summary>
    /// Die Rüstungslast mit der Klasse darin: Zielen und Hunger verschiebt sie auch ohne Rüstung, die Bremse der Rüstung mildert sie. So rechnen Server,
    /// Spiel und das Charakterfenster an einer Stelle.
    /// </summary>
    public Burden Burden(Burden armor) => armor with
    {
        Walk = armor.Walk * Factor(ClassStat.ArmorWalk),
        Aim = armor.Aim - Add(ClassStat.Accuracy),
        Hunger = armor.Hunger + Add(ClassStat.Hunger),
    };
}
