using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Wo eine Art lebt: Gewässer, Wassertiefe (Blöcke), Jahresmittel (°C), wie viele zusammen erscheinen, wie viele höchstens um einen Spieler leben
/// (<paramref name="Most"/>) und wie oft sie bei der Auswahl dran ist (<paramref name="Weight"/>).
/// </summary>
public sealed record WaterCreatureHome(EntityKind Kind, WaterHabitat Water, int MinDepth, int MaxDepth, double MinTemp, double MaxTemp, int GroupMin, int GroupMax, int Most, double Weight)
{
    /// <summary>Lebt am Ufer statt im Wasser (der Frosch) oder auch dort (die Strandkrabbe).</summary>
    public bool Shore { get; init; }

    /// <summary>So viele Wasserflächen braucht es ringsum (<see cref="FishHabitat.Area"/>); 0: egal.</summary>
    public int MinArea { get; init; }
}

/// <summary>
/// Tiere der Gewässer, die keine Fische sind: Flusskrebs und Strandkrabbe am Grund, der Frosch am Ufer, Enten auf dem See, Quallen und die Großen
/// (Delfin, Robbe, Schildkröte, Rochen, Krake, Hai, Wal) im Meer, Möwe und Reiher darüber und daneben. Wie wilde Landtiere erscheinen sie um die
/// Spieler und werden nicht gespeichert; ihr Verhalten steht in <c>GameServer.WaterCreatures.cs</c>, <c>GameServer.SeaAnimals.cs</c> und
/// <c>GameServer.ShoreBirds.cs</c>, hier stehen Werte und reine Regeln. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class WaterCreatures
{
    /// <summary>Die letzte Art; wer eine anhängt, setzt sie hier ein (und ergänzt <see cref="Defs"/> und <see cref="Homes"/>).</summary>
    public const EntityKind Last = EntityKind.Heron;

    public static bool Is(EntityKind kind) => kind is >= EntityKind.Crayfish and <= Last;

    /// <summary>Die Großen, die im Meer schwimmen (<c>GameServer.SeaAnimals.cs</c>); die Robbe liegt auch am Strand.</summary>
    public static bool Swims(EntityKind kind) => kind is >= EntityKind.Dolphin and <= EntityKind.Whale;

    /// <summary>Vögel am Wasser (<c>GameServer.ShoreBirds.cs</c>).</summary>
    public static bool Flies(EntityKind kind) => kind is EntityKind.Gull or EntityKind.Heron;

    /// <summary>Werte der Arten; sie hängen an <see cref="Creatures.All"/>.</summary>
    internal static readonly CreatureDef[] Defs =
    [
        // Krebse: der Panzer hält Spitzen und Klingen ein wenig ab, unter einem Hammer bricht er
        new(EntityKind.Crayfish, "Flusskrebs", CreatureCategory.Passive, 0.1, 0.16, 1.5f, 0.45, 2.6, 0, 0, [new(ItemIds.RawCrab, 1)], Armor: 0.1f,
            ResistSlash: 1.2f, ResistPierce: 1.2f, ResistBlunt: 0.6f) { Knock = 1.5 },
        new(EntityKind.ShoreCrab, "Strandkrabbe", CreatureCategory.Passive, 0.15, 0.18, 2, 0.8, 2.4, 0, 0, [new(ItemIds.RawCrab, 1)], Armor: 0.1f,
            ResistSlash: 1.2f, ResistPierce: 1.2f, ResistBlunt: 0.6f) { Knock = 1.5 },
        new(EntityKind.Frog, "Frosch", CreatureCategory.Passive, 0.12, 0.2, 1, 1.1, 2.4, 0, 0, [new(ItemIds.FrogLegs, 1)]) { Knock = 2 },
        new(EntityKind.Duck, "Ente", CreatureCategory.Passive, 0.19, 0.5, 3, 0.7, 2.8, 0, 0, [new(ItemIds.RawPoultry, 1.25, 0.25), new(ItemIds.Feather, 8, 3)]) { Knock = 3 },
        // Qualle: Ihre Fäden nesseln, wer hineinschwimmt; sie greift niemanden an
        new(EntityKind.Jellyfish, "Qualle", CreatureCategory.Passive, 0.2, 0.55, 1, 0.25, 0.25, 0.5f, 0.55, [new(ItemIds.Jelly, 1)], Attack: DamageType.Pierce) { Knock = 1, Level = 0 },
        // Delfin: Er flieht, wenn man ihn trifft; unter der Haut sitzt Speck, der Wucht schluckt
        new(EntityKind.Dolphin, "Delfin", CreatureCategory.Passive, 0.4, 0.65, 16, 2.6, 7, 0, 0, [new(ItemIds.RawMeat, 8, 2), new(ItemIds.Tallow, 3, 1), new(ItemIds.Hide, 2)], Armor: 0.1f,
            ResistSlash: 1.1f, ResistPierce: 0.7f, ResistBlunt: 1.2f) { Knock = 1 },
        // Robbe: dichtes Fell und dicker Speck
        new(EntityKind.Seal, "Robbe", CreatureCategory.Passive, 0.4, 0.55, 16, 0.9, 5, 0, 0, [new(ItemIds.RawMeat, 8, 2), new(ItemIds.Tallow, 4, 1), new(ItemIds.Hide, 3)], Armor: 0.15f,
            ResistSlash: 1.2f, ResistPierce: 0.7f, ResistBlunt: 1.1f) { Knock = 1.5 },
        // Meeresschildkröte: Der Panzer hält Klingen und Spitzen ab, ein Hammer bricht ihn
        new(EntityKind.SeaTurtle, "Meeresschildkröte", CreatureCategory.Passive, 0.4, 0.35, 14, 0.9, 2.8, 0, 0, [new(ItemIds.RawMeat, 4, 1), new(ItemIds.Tallow, 1)], Armor: 0.4f,
            ResistSlash: 1.2f, ResistPierce: 1.2f, ResistBlunt: 0.6f) { Knock = 1 },
        new(EntityKind.Ray, "Rochen", CreatureCategory.Passive, 0.45, 0.2, 6, 1, 4.2, 0, 0, [new(ItemIds.RawFillet, 3, 1)]) { Knock = 1.5 },
        new(EntityKind.Octopus, "Krake", CreatureCategory.Passive, 0.22, 0.4, 4, 0.5, 4.4, 0, 0, [new(ItemIds.RawFillet, 2, 0.5)]) { Knock = 2 },
        // Riffhai: Er lässt jeden in Ruhe, der ihn in Ruhe lässt; gereizt beißt er eine Weile zu
        new(EntityKind.ReefShark, "Riffhai", CreatureCategory.Passive, 0.35, 0.5, 14, 1.7, 5.6, 6, 1.3, [new(ItemIds.RawFillet, 5, 1), new(ItemIds.Hide, 1.2)], Armor: 0.15f,
            Attack: DamageType.Pierce, ResistSlash: 1.3f, ResistPierce: 0.9f, ResistBlunt: 0.8f) { Knock = 1, StrikeLead = 0.3, StrikePause = 2.3 },
        new(EntityKind.Whale, "Wal", CreatureCategory.Passive, 1.15, 2.2, 140, 1.5, 3.4, 0, 0, [new(ItemIds.RawMeat, 40, 6), new(ItemIds.Tallow, 30, 6), new(ItemIds.Hide, 12, 2)], Armor: 0.3f,
            ResistSlash: 1.2f, ResistPierce: 0.6f, ResistBlunt: 1.2f) { Knock = 0.2, Stagger = 0 },
        new(EntityKind.Gull, "Möwe", CreatureCategory.Passive, 0.15, 0.36, 2, 0.6, 7, 0, 0, [new(ItemIds.RawPoultry, 0.75), new(ItemIds.Feather, 6, 2)]) { Knock = 3 },
        new(EntityKind.Heron, "Reiher", CreatureCategory.Passive, 0.18, 1.05, 3, 0.5, 5.4, 0, 0, [new(ItemIds.RawPoultry, 1, 0.25), new(ItemIds.Feather, 8, 3)]) { Knock = 3 },
    ];

    public static readonly WaterCreatureHome[] Homes =
    [
        new(EntityKind.Crayfish, WaterHabitat.Lake | WaterHabitat.River, 1, 10, 2, 22, 1, 2, 4, 1.2),
        new(EntityKind.ShoreCrab, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1, 12, 0, 40, 1, 3, 6, 1.4) { Shore = true },
        new(EntityKind.Frog, WaterHabitat.Lake | WaterHabitat.River, 0, 0, 3, 30, 1, 3, 5, 1.4) { Shore = true, MinArea = 8 },
        new(EntityKind.Duck, WaterHabitat.Lake | WaterHabitat.River, 1, 40, -3, 26, 2, 4, 5, 1) { MinArea = 40 },
        new(EntityKind.Jellyfish, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 4, 60, 5, 40, 1, 4, 5, 1.2),
        new(EntityKind.Dolphin, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 7, 200, 2, 40, 2, 4, 5, 0.5),
        new(EntityKind.Seal, WaterHabitat.CoolSea, 2, 12, -15, 12, 1, 3, 4, 0.9) { Shore = true },
        new(EntityKind.SeaTurtle, WaterHabitat.WarmSea, 3, 30, 14, 40, 1, 2, 3, 0.8),
        new(EntityKind.Ray, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 3, 24, 6, 40, 1, 2, 3, 0.7),
        new(EntityKind.Octopus, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 3, 20, 5, 40, 1, 1, 2, 0.6),
        new(EntityKind.ReefShark, WaterHabitat.WarmSea, 5, 60, 14, 40, 1, 2, 2, 0.45),
        new(EntityKind.Whale, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 14, 200, -5, 40, 1, 1, 1, 0.07),
        new(EntityKind.Gull, WaterHabitat.CoolSea | WaterHabitat.WarmSea, 1, 200, -5, 40, 2, 4, 6, 1) { Shore = true },
        new(EntityKind.Heron, WaterHabitat.Lake | WaterHabitat.River, 0, 0, 1, 28, 1, 1, 2, 0.7) { Shore = true, MinArea = 24 },
    ];

    public static WaterCreatureHome Home(EntityKind kind) => Homes[kind - EntityKind.Crayfish];

    /// <summary>So viele leben höchstens um einen Spieler, alle Arten zusammen (sie zählen nicht zu den Landtieren).</summary>
    public const int PerPlayer = 20;

    /// <summary>Unter dieser Lufttemperatur (°C) verkriechen sich die Frösche und quaken nicht mehr.</summary>
    public const double FrogAwake = 5;

    /// <summary>Weibchen und Männchen sehen verschieden aus: der Erpel mit grünem Kopf.</summary>
    public const byte Hen = 0, Drake = 1;

    public static int Variants(EntityKind kind) => kind == EntityKind.Duck ? 2 : 1;

    /// <summary>Fällt als Ganzes ins Gepäck statt als Kadaver zum Ausnehmen liegen zu bleiben; nur die Ente ist dafür groß genug.</summary>
    public static bool DropsWhole(EntityKind kind) => Is(kind) && kind != EntityKind.Duck;

    /// <summary>
    /// Auftrieb im Wasser (Blöcke je Sekunde, positiv nach oben): Krebse sinken und laufen am Grund, alle anderen schwimmen selbst
    /// (<see cref="EntityBody.Swim"/>).
    /// </summary>
    public static double Buoyancy(EntityKind kind) => kind is EntityKind.Crayfish or EntityKind.ShoreCrab or EntityKind.Seal ? -2.4 : EntityBody.Floats;

    /// <summary>So weit weichen die großen Schwärme kleiner Fische (<see cref="Effects.Shoals"/>) vor ihm zurück; 0: gar nicht.</summary>
    public static double Scares(EntityKind kind) => kind switch
    {
        EntityKind.Dolphin or EntityKind.ReefShark => 5,
        EntityKind.Seal => 3.5,
        EntityKind.Whale => 7,
        EntityKind.SeaTurtle or EntityKind.Ray => 1.6,
        _ => 0,
    };

    /// <summary>Wer Fische frisst: Vor ihm stieben sie in diesem Umkreis davon; 0: Sie lassen ihn vorbei.</summary>
    public static double HuntsFish(EntityKind kind) => kind switch
    {
        EntityKind.Dolphin or EntityKind.ReefShark => 2.6,
        EntityKind.Seal => 2,
        _ => 0,
    };

    /// <summary>So lange wehrt es sich, wenn man es trifft (Sekunden); 0: Es flieht.</summary>
    public static double FightSeconds(EntityKind kind) => kind == EntityKind.ReefShark ? 15 : 0;

    /// <summary>So hoch klettern sie ohne zu springen: Krebse steigen über jede Blockkante, die Robbe robbt den Strand hinauf, der Reiher stakst.</summary>
    public static double Climbs(EntityKind kind) => kind is EntityKind.Crayfish or EntityKind.ShoreCrab or EntityKind.Seal or EntityKind.Heron ? 1.01 : 0;

    /// <summary>So weit liegen die Füße der Ente unter der Wasserfläche, so weit der schwimmende Frosch (Blöcke).</summary>
    public const double DuckDraft = 0.2, FrogDraft = 0.13, GullDraft = 0.17;

    /// <summary>So tief unter der Fläche liegt die Unterseite eines Großen, wenn er zum Atmen hochkommt: Rücken, Kopf oder Nase schauen heraus.</summary>
    public static double Draft(EntityKind kind) => kind switch
    {
        EntityKind.Dolphin => 0.46,
        EntityKind.Whale => 1.8,
        EntityKind.Seal => 0.42,
        EntityKind.SeaTurtle => 0.24,
        _ => 0.7, // die anderen bleiben unten
    };

    /// <summary>
    /// Welches Gewässer zu diesem Wasserblock an der Oberfläche gehört; Meer nach dem Jahresmittel kühl oder warm. Höhlenwasser und Becken von
    /// Spielern zählen als See.
    /// </summary>
    public static WaterHabitat HabitatAt(TerrainGenerator gen, IBlockAccess world, int x, int y, int z, double mean) => FishHabitat.WaterAt(gen, world, x, y, z) switch
    {
        FishWater.River => WaterHabitat.River,
        FishWater.Sea => mean < (TerrainGenerator.CoolSeaBelow + TerrainGenerator.WarmSeaAbove) / 2 ? WaterHabitat.CoolSea : WaterHabitat.WarmSea,
        _ => WaterHabitat.Lake,
    };

    /// <summary>Kann die Art in diesem Wasser leben? <paramref name="depth"/> in Blöcken, 0 am Ufer.</summary>
    public static bool Suits(WaterCreatureHome home, WaterHabitat water, int depth, double mean) =>
        (home.Water & water) != 0 && mean >= home.MinTemp && mean <= home.MaxTemp && (depth == 0 ? home.Shore : home.MaxDepth > 0 && depth >= home.MinDepth && depth <= home.MaxDepth);

    /// <summary>Boden, auf dem Frosch, Reiher, Krabbe, Robbe und Möwe am Ufer sitzen: gewachsener Boden, Sand und Kies, nichts Gebautes.</summary>
    public static bool Bank(EntityKind kind, ushort ground) =>
        ground is BlockIds.Sand or BlockIds.Gravel or BlockIds.StonySand || kind is EntityKind.Frog or EntityKind.Heron && (BlockIds.IsTurf(ground) || ground == BlockIds.Dirt);

    /// <summary>
    /// Das Wasser, zu dem ein Frosch an Land gehört, <paramref name="feet"/> sind seine Füße: vom Boden aus gesucht wie beim Erscheinen, und wer über
    /// einen Buckel geraten ist, sucht noch tiefer.
    /// </summary>
    public static BlockPos? FrogHome(IBlockAccess world, BlockPos feet) => WaterNear(world, feet.Offset(0, -1, 0), 7) ?? WaterNear(world, feet.Offset(0, -4, 0), 7);

    /// <summary>Wasser in höchstens <paramref name="reach"/> Blöcken Abstand, auf dieser Höhe oder knapp darunter; die nächste Stelle, sonst null.</summary>
    public static BlockPos? WaterNear(IBlockAccess world, BlockPos at, int reach)
    {
        for (int r = 0; r <= reach; r++)
            for (int dy = 0; dy >= -2; dy--)
                for (int k = -r; k <= r; k++)
                {
                    foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(k, -r), (k, r), (-r, k), (r, k)])
                        if (BlockRegistry.IsStillWater(world.GetBlock(at.X + dx, at.Y + dy, at.Z + dz))) return at.Offset(dx, dy, dz);
                }
        return null;
    }
}
