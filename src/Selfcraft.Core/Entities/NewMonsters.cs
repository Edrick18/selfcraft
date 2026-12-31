using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Die Monster der Gegenden: In Sumpf, Wüste, Schnee, Wald, an tiefen Höhlenseen und in alten Anlagen erscheint manchmal statt eines gewöhnlichen Monsters
/// eines, das nur dort lebt. Jedes greift anders an und hat eine Schwäche, die man ihm ansehen kann (Regeln in <c>GameServer.NewMonsters.cs</c>).
/// Alle Zahlen vorläufig, von Claude; <c>CombatCurveTests</c> und <c>RegionalMonsterTests</c> rechnen nach, dass die Kampfkurve hält.
/// </summary>
public static class NewMonsters
{
    public static readonly CreatureDef[] Defs =
    [
        // Moorschlund: Er liegt als Bülte da und zieht mit der Zunge heran, wer vorbeikommt. Das Moos schluckt Wucht, die Haut darunter ist zäh; mit offenem
        // Maul ist er wehrlos
        new(EntityKind.Bogmaw, "Moorschlund", CreatureCategory.Monster, 0.45, 0.9, 10, 0.9, 2.6, 2.5f, 3.3,
            [new(MonsterLoot.Tongue, 1.5, 0.5), new(MonsterLoot.TrophyOf(EntityKind.Bogmaw), MonsterLoot.TrophyChance)], Armor: 0.3f,
            Attack: DamageType.Blunt, ResistSlash: 0.8f, ResistPierce: 0.7f, ResistBlunt: 1.5f) { Fades = true, Level = 3, StrikeLead = AnimalMotion.LashLead, StrikePause = 3.0, Knock = 2 },
        // Dünenpflug: Sandsteinplatten halten Klinge und Spitze ab, unter einem Hammer springen sie. Nur in losem Sand ist er schnell und geschützt
        new(EntityKind.Duneplow, "Dünenpflug", CreatureCategory.Monster, 0.45, 0.65, 9, 1.6, 4.4, 3.5f, 1.7,
            [new(MonsterLoot.Resin, 1.5, 0.5), new(MonsterLoot.TrophyOf(EntityKind.Duneplow), MonsterLoot.TrophyChance)], Armor: 0.4f,
            Attack: DamageType.Blunt, ResistSlash: 1.3f, ResistPierce: 1.2f, ResistBlunt: 0.5f) { Fades = true, GuardLevel = 2, Level = 3, StrikeLead = AnimalMotion.HeaveLead, StrikePause = 2.8, Knock = 2.5 },
        // Firnstelzer: Der Leib hängt hoch, die Beine sind sprödes Eis. Er sticht hart zu, steckt aber fest, wenn er danebentrifft
        new(EntityKind.Rimestilt, "Firnstelzer", CreatureCategory.Monster, 0.4, 1.95, 8, 1.5, 3.9, 4f, 2.4,
            [new(MonsterLoot.Rime, 1.5, 0.5), new(MonsterLoot.TrophyOf(EntityKind.Rimestilt), MonsterLoot.TrophyChance)], Armor: 0.2f,
            Attack: DamageType.Pierce, ResistSlash: 1.0f, ResistPierce: 1.5f, ResistBlunt: 0.5f) { Fades = true, Level = 3, StrikeLead = AnimalMotion.LanceLead, StrikePause = 2.8 },
        // Borkenwicht: Holz gibt unter einer Klinge nach, Spitzen bleiben darin stecken; am besten hilft die Axt. Wer ihn ansieht, sieht nur einen Stumpf
        new(EntityKind.Stumpling, "Borkenwicht", CreatureCategory.Monster, 0.35, 1.5, 11, 1.1, 4.1, 3f, 1.6,
            [new(MonsterLoot.Heartroot, 1.5, 0.5), new(ItemIds.Stick, 2, 1), new(MonsterLoot.TrophyOf(EntityKind.Stumpling), MonsterLoot.TrophyChance)], Armor: 0.35f,
            Attack: DamageType.Blunt, ResistSlash: 0.5f, ResistPierce: 1.4f, ResistBlunt: 1.1f) { Fades = true, Level = 4, StrikeLead = AnimalMotion.FlailLead, StrikePause = 2.4, Knock = 3 },
        // Blindkiemer: weich und ungeschützt; er sieht nichts, hört aber jeden Schritt
        new(EntityKind.Palegill, "Blindkiemer", CreatureCategory.Monster, 0.35, 0.52, 8, 1.4, 4.0, 3f, 1.5,
            [new(MonsterLoot.Gill, 1.5, 0.5), new(MonsterLoot.TrophyOf(EntityKind.Palegill), MonsterLoot.TrophyChance)], Armor: 0.1f,
            Attack: DamageType.Pierce, ResistSlash: 1.0f, ResistPierce: 0.7f, ResistBlunt: 1.3f) { Level = 4, StrikeLead = AnimalMotion.GulpLead, StrikePause = 2.4 },
        // Urnenkriecher: Der gebrannte Ton hält Klinge und Spitze fast ganz ab. Zwei Schläge mit etwas Stumpfem, und er steht im Freien (Cracked)
        new(EntityKind.Urnback, "Urnenkriecher", CreatureCategory.Monster, 0.35, 0.9, 7, 1.4, 3.6, 2.5f, 1.4,
            [new(MonsterLoot.Glaze, 1.5, 0.5), new(ItemIds.ClayBall, 1.5, 0.5), new(MonsterLoot.TrophyOf(EntityKind.Urnback), MonsterLoot.TrophyChance)], Armor: 0.7f,
            Attack: DamageType.Slash, ResistSlash: 1.2f, ResistPierce: 1.2f, ResistBlunt: 0.6f) { GuardLevel = 3, Level = 4, StrikeLead = AnimalMotion.SnipLead, StrikePause = 2.2 },
    ];

    /// <summary>Der Urnenkriecher, wenn seine Urne zersprungen ist.</summary>
    public static readonly CreatureDef Cracked = Defs[^1] with { Armor = 0.08f, GuardLevel = 0 };

    /// <summary>Der Dünenpflug, solange er im Sand steckt: Man trifft nur den Grat.</summary>
    public static readonly CreatureDef Buried = Defs[1] with { Armor = 0.72f, GuardLevel = 3 };

    /// <summary>So viele Schläge mit etwas Stumpfem hält die Urne aus.</summary>
    public const int UrnBlows = 2;

    /// <summary>So viel mehr Schaden nimmt eines dieser Monster, wenn man seine Schwäche trifft.</summary>
    public const float WeakSpot = 2f;

    /// <summary>So viel tiefer fährt eine Axt in den Borkenwicht als in alles andere: Sie schlägt damit auch ein Schwert.</summary>
    public const float AxeBite = 3f;

    /// <summary>So viel mehr nimmt der Dünenpflug auf festem Boden, wo er sich nicht eingraben kann.</summary>
    public const float OnHardGround = 1.5f;

    public static bool Is(EntityKind kind) => kind is >= EntityKind.Bogmaw and <= EntityKind.Urnback;

    /// <summary>Gibt es sich gerade als Bülte, Sandgrat, Stumpf oder Urne aus? Dann verrät auch das Fadenkreuz nicht, wer da liegt.</summary>
    public static bool Disguised(EntityKind kind, Mood mood) => Is(kind) && mood == Mood.Stalk;

    /// <summary>Die Gegend, in der eine Art lebt, wie sie im Lexikon steht.</summary>
    public static string HomeOf(EntityKind kind) => kind switch
    {
        EntityKind.Bogmaw => "nachts in Sümpfen",
        EntityKind.Duneplow => "nachts in der Wüste",
        EntityKind.Rimestilt => "nachts in Tundra und Firn",
        EntityKind.Stumpling => "nachts in dichten Wäldern",
        EntityKind.Palegill => "an tiefen Höhlenseen",
        _ => "in alten Bauwerken",
    };
}

/// <summary>Gegend, die ihr eigenes Monster hat.</summary>
public enum MonsterLand : byte { None, Marsh, Desert, Snow, Forest, DeepLake, Ruin }

/// <summary>
/// Wann und wo die Monster der Gegenden erscheinen. Sie ersetzen einen Teil dessen, was <see cref="MonsterNights"/> dort erscheinen ließe; es werden also nicht
/// mehr Monster. Die ersten Nächte bleiben, wie sie sind.
/// </summary>
public static class RegionalMonsters
{
    /// <summary>Anteil an dem, was in ihrer Gegend erscheint; in alten Bauwerken ist es etwas mehr.</summary>
    public const double Share = 0.35, RuinShare = 0.4;

    /// <summary>So viele davon leben höchstens im Umkreis von <see cref="Neighbourhood"/> Blöcken.</summary>
    public const int MostTogether = 2;

    public const double Neighbourhood = 48;

    /// <summary>In dieser Höhe und darunter ist ein Höhlensee tief genug für den Blindkiemer.</summary>
    public const int LakeDepth = World.WorldConstants.SeaLevel - 20;

    /// <summary>So nah (Blöcke) am Wasser erscheint er.</summary>
    public const int LakeReach = 5;

    /// <summary>Ab diesem Waldanteil (0 bis 1) ist der Wald dicht genug für den Borkenwicht.</summary>
    public const double DeepForest = 0.62;

    public static EntityKind? KindOf(MonsterLand land) => land switch
    {
        MonsterLand.Marsh => EntityKind.Bogmaw,
        MonsterLand.Desert => EntityKind.Duneplow,
        MonsterLand.Snow => EntityKind.Rimestilt,
        MonsterLand.Forest => EntityKind.Stumpling,
        MonsterLand.DeepLake => EntityKind.Palegill,
        MonsterLand.Ruin => EntityKind.Urnback,
        _ => null,
    };

    /// <summary>So viele Tage nach dem Start (und den Gnadentagen) kommt die erste dieser Art; wie Dornspucker und Huscher nicht in den ersten Nächten.</summary>
    public static int FirstDay(EntityKind kind) => kind switch
    {
        EntityKind.Duneplow or EntityKind.Urnback => 5,
        EntityKind.Bogmaw or EntityKind.Palegill => 6,
        EntityKind.Stumpling => 7,
        _ => 8,
    };

    /// <summary>Welche Gegend das draußen ist: Sumpf vor Wüste vor Schnee vor Wald.</summary>
    public static MonsterLand LandOf(ClimateZone zone, double marsh, bool swamp, double forest) =>
        marsh > 0.5 || swamp ? MonsterLand.Marsh
        : zone == ClimateZone.Desert ? MonsterLand.Desert
        : zone is ClimateZone.Tundra or ClimateZone.Firn ? MonsterLand.Snow
        : zone == ClimateZone.Temperate && forest >= DeepForest ? MonsterLand.Forest
        : MonsterLand.None;

    /// <summary>
    /// Statt <paramref name="usual"/> das Monster der Gegend? <paramref name="near"/>: So viele davon leben schon in der Nähe; <paramref name="roll"/>:
    /// Wurf von 0 bis 1. Der Erzrücken bleibt der Erzrücken.
    /// </summary>
    public static EntityKind Choose(EntityKind usual, MonsterLand land, double days, int near, double roll) =>
        usual != EntityKind.Hulk && KindOf(land) is { } own && days >= FirstDay(own) && near < MostTogether && roll < (land == MonsterLand.Ruin ? RuinShare : Share) ? own : usual;
}
