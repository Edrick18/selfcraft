using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>Arten von Dingen, die sich in der Welt bewegen. Nie umnummerieren, sie gehen übers Netz.</summary>
public enum EntityKind : byte
{
    Item = 0,       // liegender Gegenstand
    Hare = 1,
    Chicken = 2,
    Deer = 3,
    Wolf = 4,
    Bear = 5,
    Mudwalker = 6,  // Monster: Schlickgänger, nachts an der Oberfläche
    Crawler = 7,    // Monster: Klüftling, im Dunkeln unter der Erde
    Carcass = 8,    // Kadaver eines erlegten Tiers (die Art steht im Feld für den Gegenstand)
    Bones = 9,      // Knochen nach dem Ausnehmen oder Verwesen
    Cart = 10,      // Karren mit Ladefläche
    Pig = 11,       // Wildschwein (Vintage-Treue 7, Teil 3)
    Sheep = 12,     // Wildschaf (Vintage-Treue 7, Teil 3)
    Goat = 13,      // Ziege (Vintage-Treue 8, Teil 2)
    Projectile = 14, // Jagd: Pfeil oder Speer im Flug oder steckend (der Gegenstand steht im Feld für den Gegenstand)
    Boat = 15,      // Boot (die Art, BoatKind, steht im Feld für den Gegenstand)
    Fish = 16,      // Fisch im Wasser (die Art, FishKind, steht im Feld für den Gegenstand)
    Bobber = 17,    // Schwimmer einer ausgeworfenen Angel
    Cattle = 18,    // Auerochse und Hausrind (Zugtier)
    Spitter = 19,   // Monster: Dornspucker, nachts im Freien, schießt aus dem Dunkeln
    Scurrier = 20,  // Monster: Huscher, kommt zu dritt und springt nach jedem Biss zurück
    Hulk = 21,      // Monster: Erzrücken, tief unter der Erde, stampft
    FallingBlock = 22, // fallender Block (die Blockkennung steht im Feld für den Gegenstand)
    MineCart = 23,  // Lore auf den Gleisen (Wagons.cs)
    MineLoco = 24,  // Grubenlok
    // 25 bis 31 bleiben frei. Wasserwelt (WaterCreatures.cs), Reihenfolge wie WaterCreatures.Homes
    Crayfish = 32,  // Flusskrebs
    ShoreCrab = 33, // Strandkrabbe
    Frog = 34,
    Duck = 35,      // Ente (Variante: Weibchen oder Erpel)
    Jellyfish = 36, // Qualle
    Dolphin = 37,   // Delfin
    Seal = 38,      // Robbe
    SeaTurtle = 39, // Meeresschildkröte
    Ray = 40,       // Rochen
    Octopus = 41,   // Krake
    ReefShark = 42, // Riffhai
    Whale = 43,     // Wal
    Gull = 44,      // Möwe
    Heron = 45,     // Reiher
}

/// <summary>Maße des Karrens.</summary>
public static class CartShape
{
    public const double HalfWidth = 0.45, Height = 0.8;
}

public enum CreatureCategory
{
    Passive,   // flieht
    Predator,  // greift an, wenn man zu nahe kommt
    Monster,   // greift an, erscheint im Dunkeln
}

/// <summary>
/// Ausbeute beim Ausnehmen wie in Vintage Story: im Mittel <paramref name="Avg"/> ± <paramref name="Var"/>, zufällig gerundet.
/// Fleisch und Fett richten sich nach dem Gewicht des Tiers, Fell und Federn nicht. Monster nimmt niemand aus: Was bei ihnen steht, fällt
/// gleich zu Boden, wenn ein Spieler sie tötet.
/// </summary>
public sealed record CreatureDrop(ushort Item, double Avg, double Var = 0)
{
    public bool ByWeight => ItemRegistry.Get(Item).Food is not null;

    /// <summary>Wie viele es sind („2 bis 3“), oder bei weniger als einem im Mittel, wie oft es eins gibt („10 %“).</summary>
    public string Often
    {
        get
        {
            int least = System.Math.Max(0, (int)System.Math.Floor(Avg - Var)), most = (int)System.Math.Ceiling(Avg + Var);
            return most <= 1 ? $"{Avg * 100:0} %" : least < most ? $"{least} bis {most}" : $"{most}";
        }
    }
}

/// <summary>
/// Werte einer Tierart oder eines Monsters. <paramref name="Armor"/>: dieser Anteil des Schadens wird abgehalten (0 bis 1), soweit
/// ihn die Durchdringung der Waffe nicht übergeht (<see cref="Combat.ThroughArmor"/>). Jungtiere haben die Rüstung ihrer Art.
/// <paramref name="Attack"/>: womit das Tier zuschlägt (Geweih und Hauer stechen, Pranken hauen, Hörner und Fäuste stoßen).
/// <paramref name="ResistSlash"/>, <paramref name="ResistPierce"/>, <paramref name="ResistBlunt"/>: Faktoren auf <paramref name="Armor"/>
/// gegen Hieb, Stich und Wucht; ihr Mittel ist 1, damit <paramref name="Armor"/> der Durchschnitt über die drei Arten bleibt (alle Zahlen
/// vorläufig, von Claude gesetzt).
/// </summary>
public sealed record CreatureDef(
    EntityKind Kind,
    string Name,
    CreatureCategory Category,
    double HalfWidth,
    double Height,
    float Health,
    double WalkSpeed,
    double RunSpeed,
    float Damage,
    double AttackRange,
    CreatureDrop[] Drops,
    float Armor = 0,
    DamageType Attack = DamageType.Blunt,
    float ResistSlash = 1,
    float ResistPierce = 1,
    float ResistBlunt = 1)
{
    /// <summary>Faktor auf die Rüstung des Tiers gegen diese Schadensart (Fell fängt Hiebe, Stein hält Stiche, Schlamm schluckt Wucht …).</summary>
    public float Resist(DamageType type) => type switch
    {
        DamageType.Slash => ResistSlash,
        DamageType.Pierce => ResistPierce,
        _ => ResistBlunt,
    };

    /// <summary>Die Rüstung gegen diese Schadensart (höchstens 0,9), mit der <see cref="Combat.ThroughArmor"/> rechnet.</summary>
    public float ArmorAgainst(DamageType type) => System.Math.Min(Armor * Resist(type), 0.9f);

    /// <summary>So schnell (Blöcke je Sekunde) stößt ein Treffer es zurück; schwere Wesen kaum.</summary>
    public double Knock { get; init; } = 5;

    /// <summary>So lange (Sekunden) ist es nach einem Treffer benommen; 0: Ein Treffer hält es nicht auf.</summary>
    public double Stagger { get; init; } = 0.35;

    /// <summary>Vergeht im Tageslicht.</summary>
    public bool Fades { get; init; }
}

public static class Creatures
{
    private static readonly CreatureDef[] Defs =
    [
        // Rohfell zählt in kleinen Häuten: So viel Leder gibt in Vintage Story eine kleine Haut (1), eine mittlere (2), eine große (3), eine riesige (5).
        // Der Hase gibt hier ein ganzes statt jedes zweite Mal eines, damit Fellsachen mit Hasen nicht teurer sind als vorher.
        // Hase und Huhn greifen nicht an (Schaden 0) und tragen keine Rüstung: Angriffsart und Faktoren bleiben auf den Standardwerten
        new(EntityKind.Hare, "Hase", CreatureCategory.Passive, 0.2, 0.45, 3, 1.6, 6.5, 0, 0, [new(ItemIds.RawMeat, 2), new(ItemIds.Hide, 1)]),
        new(EntityKind.Chicken, "Huhn", CreatureCategory.Passive, 0.2, 0.6, 3, 1.3, 4.0, 0, 0, [new(ItemIds.RawPoultry, 1.75, 0.25), new(ItemIds.Feather, 12, 4)]),
        // Vintage-Treue 8, Teil 2: der Hirsch wehrt sich (deer-adult.json: Schaden 8 beim Weißwedelhirsch, hier halbiert wie beim Schwein)
        // Reh: das Geweih sticht; das dünne Fell hält Hiebe leidlich, Stiche dringen leicht ein, Stöße verteilen sich auf den Muskel
        new(EntityKind.Deer, "Reh", CreatureCategory.Passive, 0.35, 1.3, 10, 1.8, 7.5, 4f, 1.3, [new(ItemIds.RawMeat, 5, 2), new(ItemIds.Hide, 3.4, 2)], Armor: 0.05f,
            Attack: DamageType.Pierce, ResistSlash: 1.2f, ResistPierce: 0.7f, ResistBlunt: 1.1f),
        // Wolf: der Biss sticht; das zähe Fell fängt Hiebe, eine Spitze findet zwischen den Haaren Lücken, Stöße gehen ungedämpft durch
        new(EntityKind.Wolf, "Wolf", CreatureCategory.Predator, 0.3, 0.85, 12, 2.0, 6.2, 2.5f, 1.3, [new(ItemIds.RawMeat, 7, 1), new(ItemIds.Hide, 3), new(ItemIds.Tallow, 1.25)], Armor: 0.1f,
            Attack: DamageType.Pierce, ResistSlash: 1.2f, ResistPierce: 0.8f, ResistBlunt: 1.0f),
        // Bär: die Pranken hauen; dichtes Fell mit Speck hält Hiebe gut, Stiche mittel, und Wucht gibt der weiche Speck an die Knochen weiter.
        // Nicht stärker gestuft, damit der Jagdpfeil (haut) am Bären gegenüber dem Dornpfeil (sticht) noch einen kleinen Vorsprung behält
        new(EntityKind.Bear, "Bär", CreatureCategory.Predator, 0.6, 1.4, 30, 1.8, 5.4, 5f, 1.9, [new(ItemIds.RawMeat, 16, 2), new(ItemIds.Hide, 5), new(ItemIds.Tallow, 3, 1)], Armor: 0.4f,
            Attack: DamageType.Slash, ResistSlash: 1.2f, ResistPierce: 1.0f, ResistBlunt: 0.8f) { Knock = 1.5 },
        // Vintage-Treue 7, Teil 3 (pig-adult.json, sheep-adult.json): Leben 15 bzw. 19 (Mutterschaf 17), Ausbeute Fleisch 9 ± 1,5,
        // mittleres Fell 1,5, Fett 2 bzw. Fleisch 13 ± 3, großes Fell 1,2 ± 0,2, Fett 1 ± 0,3; Schaden beim Wehren vorläufig
        // Wildschwein: die Hauer stechen; die dicke Schwarte hält Hiebe gut ab, unter einer Spitze gibt sie aber nach, Stöße nimmt sie so hin
        new(EntityKind.Pig, "Wildschwein", CreatureCategory.Passive, 0.45, 0.8, 15, 1.5, 6.0, 3f, 1.3, [new(ItemIds.RawMeat, 9, 1.5), new(ItemIds.Hide, 3), new(ItemIds.Tallow, 2)], Armor: 0.3f,
            Attack: DamageType.Pierce, ResistSlash: 1.4f, ResistPierce: 0.6f, ResistBlunt: 1.0f),
        // Wildschaf: es rammt mit dem Kopf (Wucht); Wolle fängt Hiebe, dämpft Wucht ein wenig und lässt Stiche zwischen den Fasern durch
        new(EntityKind.Sheep, "Wildschaf", CreatureCategory.Passive, 0.45, 1.3, 19, 1.5, 6.2, 2.5f, 1.3, [new(ItemIds.RawMeat, 13, 3), new(ItemIds.Hide, 3.6, 0.6), new(ItemIds.Tallow, 1, 0.3)], Armor: 0.15f,
            Attack: DamageType.Blunt, ResistSlash: 1.3f, ResistPierce: 0.7f, ResistBlunt: 1.0f),
        // Vintage-Treue 8, Teil 2 (goat-adult.json, Standardwerte): Leben 19 (Ziege 17), Fleisch 12 ± 3, mittleres Fell 1,7, Fett 1,7;
        // Schaden 6, hier halbiert wie beim Schwein
        // Ziege: sie stößt mit den Hörnern (Wucht); das grobe Fell hält Hiebe etwas ab, der sehnige Leib hat wenig Polster gegen Stöße
        new(EntityKind.Goat, "Ziege", CreatureCategory.Passive, 0.4, 0.8, 19, 1.5, 6.2, 3f, 1.3, [new(ItemIds.RawMeat, 12, 3), new(ItemIds.Hide, 3.4), new(ItemIds.Tallow, 1.7)], Armor: 0.1f,
            Attack: DamageType.Blunt, ResistSlash: 1.2f, ResistPierce: 1.0f, ResistBlunt: 0.8f),
        // Auerochse (vorläufig, von Claude gesetzt): groß und stark; er stößt mit den Hörnern, die dicke Haut hält Hiebe ab, Stiche weniger
        new(EntityKind.Cattle, "Auerochse", CreatureCategory.Passive, 0.55, 1.6, 30, 1.4, 5.8, 5f, 1.6, [new(ItemIds.RawMeat, 22, 4), new(ItemIds.Hide, 6), new(ItemIds.Tallow, 4, 1)], Armor: 0.2f,
            Attack: DamageType.Pierce, ResistSlash: 1.3f, ResistPierce: 0.8f, ResistBlunt: 0.9f),
        // Schlickgänger: er schlägt mit schweren Schlammarmen (Wucht); Schlamm lässt sich schneiden und durchstechen, schluckt aber Wucht wie ein Kissen.
        // Beute: der Ton, aus dem er ist, selten ein Limonitbrocken (Mengen vorläufig, von Claude; ein kleiner Lohn, keine Mine)
        new(EntityKind.Mudwalker, "Schlickgänger", CreatureCategory.Monster, 0.32, 1.95, 14, 1.4, 3.7, 3f, 1.5,
            [new(ItemIds.ClayBall, 2.5, 0.5), new(ItemIds.LimoniteChunk, 0.1)], Armor: 0.25f,
            Attack: DamageType.Blunt, ResistSlash: 0.6f, ResistPierce: 0.7f, ResistBlunt: 1.7f) { Fades = true },
        // Klüftling: er hackt mit Steinkrallen (Hieb); der Steinpanzer hält Klinge und Spitze gut ab, zerbricht aber unter einem Hammer.
        // Beute: Splitter seines Panzers, manchmal ein Kristall davon (Mengen vorläufig, von Claude)
        new(EntityKind.Crawler, "Klüftling", CreatureCategory.Monster, 0.45, 0.6, 7, 2.2, 5.2, 1.5f, 1.3,
            [new(ItemIds.Flint, 1.5, 0.5), new(ItemIds.Quartz, 0.2)], Armor: 0.5f,
            Attack: DamageType.Slash, ResistSlash: 1.3f, ResistPierce: 1.3f, ResistBlunt: 0.4f),
        // Dornspucker: ein Gewächs auf Wurzeln; er bleibt auf Abstand und schießt Dornen (Stich). Eine Klinge schneidet ihn um, zwischen den Ranken
        // findet eine Spitze wenig Halt. Reichweite und Schaden gelten für den Dorn (Regeln in GameServer.Monsters; alle Werte vorläufig, von Claude)
        new(EntityKind.Spitter, "Dornspucker", CreatureCategory.Monster, 0.35, 1.3, 10, 1.1, 3.2, 2.5f, 14,
            [new(ItemIds.Thorn, 3, 1)], Armor: 0.15f,
            Attack: DamageType.Pierce, ResistSlash: 0.4f, ResistPierce: 1.4f, ResistBlunt: 1.2f) { Fades = true },
        // Huscher: klein, flink und zerbrechlich, kommt in der Meute; er beißt und ist schon wieder weg. An ihm klebt die Salpeterkruste der Höhlen
        new(EntityKind.Scurrier, "Huscher", CreatureCategory.Monster, 0.24, 0.5, 4, 2.4, 6.6, 1f, 1.1,
            [new(ItemIds.Bone, 0.5), new(ItemIds.Saltpeter, 0.3)], Armor: 0.05f,
            Attack: DamageType.Pierce, ResistSlash: 1.0f, ResistPierce: 0.8f, ResistBlunt: 1.2f) { Fades = true },
        // Erzrücken: ein Brocken aus Fels und Erz tief unter der Erde. Klingen und Spitzen gleiten ab, ein Hammer bricht ihn auf. Er ist zu breit für
        // einen engen Gang, und ein Treffer hält ihn nicht auf. Beute: das Erz von seinem Rücken, nie mehr als ein Block davon
        new(EntityKind.Hulk, "Erzrücken", CreatureCategory.Monster, 0.7, 1.5, 36, 0.9, 2.7, 5f, 3.2,
            [new(ItemIds.IronOreChunk, 2.5, 0.5), new(ItemIds.Coal, 0.9)], Armor: 0.6f,
            Attack: DamageType.Blunt, ResistSlash: 1.35f, ResistPierce: 1.2f, ResistBlunt: 0.45f) { Knock = 0.6, Stagger = 0 },
        .. WaterCreatures.Defs,
    ];

    public static CreatureDef Get(EntityKind kind) => Defs.First(d => d.Kind == kind);

    public static CreatureDef? TryGet(EntityKind kind) => Defs.FirstOrDefault(d => d.Kind == kind);

    /// <summary>Lebendes Tier oder Monster (kein liegender Gegenstand, kein Kadaver, keine Knochen).</summary>
    public static bool IsCreature(EntityKind kind) => kind is not (EntityKind.Item or EntityKind.Carcass or EntityKind.Bones or EntityKind.Cart
        or EntityKind.Boat or EntityKind.Fish or EntityKind.Bobber or EntityKind.FallingBlock or EntityKind.MineCart or EntityKind.MineLoco);

    /// <summary>Fahrzeug der Lorenbahn?</summary>
    public static bool IsWagon(EntityKind kind) => kind is EntityKind.MineCart or EntityKind.MineLoco;

    /// <summary>Sucht eine Art nach Namen oder Anfang des Namens („wolf“, „schlick“).</summary>
    public static CreatureDef? Find(string name) =>
        Defs.FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || d.Kind.ToString().Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? Defs.FirstOrDefault(d => d.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<CreatureDef> All => Defs;
}

/// <summary>
/// Quaderförmiger Körper mit Schwerkraft und Zusammenstößen, für Tiere, Monster und liegende Gegenstände.
/// Position ist die Mitte der Unterseite.
/// </summary>
public sealed class EntityBody(double halfWidth, double height)
{
    public const double Gravity = 28.0;

    public double HalfWidth { get; } = halfWidth;
    public double Height { get; } = height;
    public Vec3d Position { get; set; }
    public Vec3d Velocity { get; set; }
    public bool OnGround { get; private set; }
    public bool InWater { get; private set; }

    /// <summary>Beim letzten Schritt waagerecht gegen etwas gelaufen.</summary>
    public bool Blocked { get; private set; }

    /// <summary>Am Göpel angeschirrt: Dinge, die kein fester Block sind (<see cref="Bulk"/>), halten es nicht auf, sonst bliebe es an der eigenen Welle stehen.</summary>
    public bool Tethered { get; set; }

    /// <summary>Steckt in einem solchen Ding und kommt nach oben nicht heraus: Dann geht es hindurch, bis es frei ist.</summary>
    private bool _through;

    /// <summary>Höhe eines Flechtzauns für Tiere in Blöcken (1 bis 2): ihr Sprung trägt sie bis etwa 1,55, so hält der Zaun sie.</summary>
    public const double FenceHeight = 2.0;

    /// <summary>Für Tiere: Flechtzäune und geschlossene Gatter sind <see cref="FenceHeight"/> hoch, man springt nicht darüber (und steht nicht darauf).</summary>
    public bool TallFences { get; init; }

    /// <summary>Für Tiere und Monster: Stufen bis zu dieser Höhe (Treppen, Halbblöcke) gehen sie hinauf und hinunter, ohne zu springen; 0: keine.</summary>
    public double StepHeight { get; init; }

    /// <summary>So schnell treiben Körper im Wasser gewöhnlich nach oben (Blöcke je Sekunde).</summary>
    public const double Floats = 2.0;

    /// <summary>Auftrieb im Wasser (Blöcke je Sekunde nach oben); negativ: Der Körper sinkt und steht am Grund.</summary>
    public double Buoyancy { get; init; } = Floats;

    /// <summary>Welchen Teil der Strömung (<see cref="Waters.CurrentAt"/>) der Körper im Wasser mitmacht; 0: er hält ihr stand.</summary>
    public double Drift { get; init; }

    /// <summary>Hat der Körper Beine, mit denen er am Grund Halt findet (<see cref="Waters.PushAt"/>) und sich ans Ufer zieht? Lose Dinge haben keine.</summary>
    public bool Stands { get; init; }

    /// <summary>Ist gleich unter den Füßen Wasser? Dann kommt er noch ans Ufer hinauf, wie der Spieler (<see cref="Physics.PlayerBody.ClimbOutSpeed"/>).</summary>
    public bool AtWater { get; private set; }

    /// <summary>Schiebt ihn die Strömung gerade?</summary>
    public bool Swept => _swept != Vec3d.Zero;

    // Womit die Strömung einen Schwimmer gerade schiebt: Wippt er an der Fläche, behält er den Schub
    private Vec3d _swept;

    /// <summary>
    /// Ein Schritt. <paramref name="wishX"/>/<paramref name="wishZ"/> ist die gewünschte Richtung (Länge ≤ 1),
    /// <paramref name="speed"/> das Tempo, <paramref name="friction"/> wie schnell es sich daran angleicht.
    /// </summary>
    public void Step(IBlockAccess world, double wishX, double wishZ, double speed, bool jump, double dt, double friction = 10)
    {
        var p = Position.ToBlockPos();
        if (!world.IsLoaded(p.X, p.Y, p.Z)) return;
        Unstick(world);

        InWater = BlockRegistry.IsLiquid(world.GetBlock(p.X, (int)System.Math.Floor(Position.Y + Height * 0.4), p.Z));
        double t = System.Math.Min(1, (OnGround || InWater ? friction : friction * 0.2) * dt);
        double vx = Velocity.X + (wishX * speed - Velocity.X) * t;
        double vz = Velocity.Z + (wishZ * speed - Velocity.Z) * t;
        double vy = Velocity.Y;
        if (InWater)
        {
            vy += (Buoyancy - vy) * System.Math.Min(1, 3 * dt); // treibt langsam nach oben oder sinkt
            if (jump) vy = System.Math.Max(vy, 2.5);
        }
        else
        {
            vy -= Gravity * dt;
            if (jump && OnGround) vy = 8.6;
            vy = System.Math.Max(vy, -60);
        }
        AtWater = Stands && (InWater || BlockRegistry.IsLiquid(world.GetBlock(p.X, (int)System.Math.Floor(Position.Y - ClimbsAbove), p.Z)));
        if (jump && Blocked && AtWater) vy = System.Math.Max(vy, Physics.PlayerBody.ClimbOutSpeed); // am Ufer hinauf

        MoveAxis(world, 1, vy * dt, out bool hitY);
        OnGround = hitY && vy < 0;
        if (hitY) vy = 0;
        bool walks = OnGround && StepHeight > 0 && (wishX != 0 || wishZ != 0);
        MoveAxis(world, 0, vx * dt, out bool hitX, walks);
        MoveAxis(world, 2, vz * dt, out bool hitZ, walks);
        if (walks) StepDown(world);
        Blocked = hitX || hitZ;
        if (hitX) vx = 0;
        if (hitZ) vz = 0;
        Velocity = new Vec3d(vx, vy, vz);
        DriftAlong(world, dt);
    }

    /// <summary>
    /// Ein Schritt eines Schwimmers, der sich selbst im Wasser hält: <paramref name="wish"/> ist das gewünschte Tempo in alle Richtungen, ohne
    /// Schwerkraft und Auftrieb. Dem Wasser entkommt er so nicht nach oben; dafür sorgt, wer ihn lenkt.
    /// </summary>
    public void Swim(IBlockAccess world, Vec3d wish, double dt, double friction = 4)
    {
        var p = Position.ToBlockPos();
        if (!world.IsLoaded(p.X, p.Y, p.Z)) return;
        Unstick(world);
        InWater = true;
        var v = Velocity + (wish - Velocity) * System.Math.Min(1, friction * dt);
        MoveAxis(world, 1, v.Y * dt, out bool hitY);
        MoveAxis(world, 0, v.X * dt, out bool hitX);
        MoveAxis(world, 2, v.Z * dt, out bool hitZ);
        OnGround = hitY && v.Y < 0;
        Blocked = hitX || hitZ;
        Velocity = new Vec3d(hitX ? 0 : v.X, hitY ? 0 : v.Y, hitZ ? 0 : v.Z);
        DriftAlong(world, dt);
    }

    /// <summary>So weit über dem Wasser zieht er sich noch hinauf: Es reicht für ein Ufer, das einen Block über dem Wasser liegt.</summary>
    private const double ClimbsAbove = 0.75;

    private void DriftAlong(IBlockAccess world, double dt)
    {
        if (InWater && Drift > 0) _swept = Waters.PushAt(world, Position with { Y = Position.Y + Height * 0.4 }, Stands && Wades(world));
        else if (!Stands || OnGround) _swept = Vec3d.Zero;
        if (_swept == Vec3d.Zero) return;
        var flow = _swept * (Drift * dt);
        MoveAxis(world, 0, flow.X, out _);
        MoveAxis(world, 2, flow.Z, out _);
    }

    /// <summary>Reichen die Beine bis zum Grund? Der Auftrieb hebt ein Tier auch in einer Furt an; bis zum Rücken im Wasser steht es trotzdem noch.</summary>
    private bool Wades(IBlockAccess world) => OnGround || Collides(world, Shift(Position, 1, -Height * 0.5));

    /// <summary>
    /// Steckt der Körper in einem Block (etwa an einer Stufe erschienen), nach oben frei schieben, höchstens 1,5 Blöcke.
    /// Vorher blieb er für immer stecken: jede Bewegung stieß sofort an.
    /// </summary>
    private void Unstick(IBlockAccess world)
    {
        _through = false;
        if (!Collides(world, Position)) return;
        for (double up = 0.125; up <= 1.5; up += 0.125)
        {
            var free = Position with { Y = Position.Y + up };
            if (!Collides(world, free)) { Position = free; Velocity = Velocity with { Y = 0 }; return; }
        }
        _through = true; // im Legenest unter niedrigem Dach: hinausgehen statt feststecken
    }

    public bool Collides(IBlockAccess world, Vec3d pos)
    {
        int x0 = (int)System.Math.Floor(pos.X - HalfWidth), x1 = (int)System.Math.Floor(pos.X + HalfWidth - 1e-9);
        int y0 = (int)System.Math.Floor(pos.Y), y1 = (int)System.Math.Floor(pos.Y + Height - 1e-9);
        int z0 = (int)System.Math.Floor(pos.Z - HalfWidth), z1 = (int)System.Math.Floor(pos.Z + HalfWidth - 1e-9);
        // Ein Zaun reicht für Tiere bis FenceHeight über seinen Boden: stehen die Füße noch im Block darüber unterhalb davon,
        // sitzen sie auf dem Zaun fest
        if (TallFences && pos.Y - y0 < FenceHeight - 1 && y0 > 0)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                if (Gates.HoldsAnimals(world.GetBlock(x, y0 - 1, z))) return true;
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (y < 0) return true;
            // Umbau Schritt 7, Teil 2: gemeißelte Blöcke nur mit ihren stehenden Würfeln
            if (Chiseled.SolidIn(world, x, y, z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth, bulk: !Tethered && !_through))
                return true;
        }
        // Stufe 2: der Überstand einer Förderband-Schräge liegt im Block darüber, also in der Reihe unter den Füßen nachsehen
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (y0 > 0 && Chiseled.SlopeSpillIn(world, x, y0 - 1, z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth))
                return true;
        return false;
    }

    /// <summary>Die niedrigste freie Stelle bis <see cref="StepHeight"/> über <paramref name="next"/>, oder null. Auf Förderbänder geht es so nicht.</summary>
    private Vec3d? StepUp(IBlockAccess world, Vec3d next)
    {
        for (int k = 1; k <= StepHeight * 16; k++)
        {
            double h = k / 16.0 + 1e-6;
            if (Collides(world, Shift(Position, 1, h))) return null; // darüber ist kein Platz
            var up = Shift(next, 1, h);
            if (!Collides(world, up)) return OnBelt(world, up) ? null : up;
        }
        return null;
    }

    /// <summary>Ist der Boden vor den Füßen höchstens eine Stufe tiefer, dorthin gehen, statt zu fallen.</summary>
    private void StepDown(IBlockAccess world)
    {
        if (Collides(world, Shift(Position, 1, -0.001)) || !Collides(world, Shift(Position, 1, -StepHeight - 0.01)) || OnBelt(world, Position)) return;
        double lo = 0, hi = StepHeight + 0.01;
        for (int k = 0; k < 10; k++)
        {
            double mid = (lo + hi) / 2;
            if (Collides(world, Shift(Position, 1, -mid))) hi = mid; else lo = mid;
        }
        Position = Shift(Position, 1, -lo);
    }

    private static bool OnBelt(IBlockAccess world, Vec3d at) => Items.Belt.CellUnder(world, Shift(at, 1, -0.05).ToBlockPos()) is not null;

    private void MoveAxis(IBlockAccess world, int axis, double delta, out bool hit, bool step = false)
    {
        hit = false;
        if (delta == 0) return;
        int steps = (int)System.Math.Ceiling(System.Math.Abs(delta) / 0.25);
        double part = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            var next = Shift(Position, axis, part);
            if (Collides(world, next))
            {
                if (step && StepUp(world, next) is { } up)
                {
                    Position = up;
                    continue;
                }
                hit = true;
                double lo = 0, hi = part;
                for (int k = 0; k < 10; k++)
                {
                    double mid = (lo + hi) / 2;
                    if (Collides(world, Shift(Position, axis, mid))) hi = mid; else lo = mid;
                }
                Position = Shift(Position, axis, lo);
                return;
            }
            Position = next;
        }
    }

    private static Vec3d Shift(Vec3d p, int axis, double d) => axis switch
    {
        0 => p with { X = p.X + d },
        1 => p with { Y = p.Y + d },
        _ => p with { Z = p.Z + d },
    };
}
