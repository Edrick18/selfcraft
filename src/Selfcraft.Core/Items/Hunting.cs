using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Die acht Epochen. Bauwerke und alte Truhen gibt es nur aus den ersten sechs (<see cref="RuinChests.Epochs"/>).</summary>
public enum Epoch : byte
{
    Stone,
    Copper,
    Bronze,
    Iron,
    Mechanics,
    Industry,
    Electric,
    Modern,
}

/// <summary>Bauarten der Bögen und Armbrüste; das Aussehen richtet sich danach.</summary>
public enum BowKind : byte
{
    Simple,
    Flat,
    Copper,
    Bone,
    Composite,
    Rider,
    Long,
    Crossbow,
    Winch,
    Repeating,
    Compound,
    SteelCrossbow,
    AirHarpoon,
    DartRifle,
    // Schusswaffen (GunItems)
    HandCannon,
    Musket,
    FlintRifle,
    FlintPistol,
    Matchlock,
    Blunderbuss,
    // Industrie
    Revolver,
    HeavyRevolver,
    DoubleShotgun,
    LeverRifle,
    // Strom
    BoltRifle,
    AutoPistol,
    PumpShotgun,
    SelfLoadingRifle,
    Smg,
    // Moderne
    ModernPistol,
    AssaultRifle,
    AutoShotgun,
    PrecisionRifle,
}

/// <summary>
/// Jagd: Bögen, Armbrüste und Speerwurf, ähnlich wie in Vintage Story: rechte Maustaste halten, loslassen. Je Epoche zwei Bögen
/// oder Armbrüste und zum Metall passende Pfeile, Bolzen und Speere. Alle Zahlen sind vorläufig von Claude gesetzt.
/// </summary>
public static class Hunting
{
    /// <summary>
    /// Ein Geschoss: Tempo und Fall in Blöcken je Sekunde (je Sekunde²), Schaden bei voller Spannung, beim Speer die Zeiten zum
    /// Ausholen, und wie oft es an einem Tier bzw. an einem Block zerbricht (0..1). <paramref name="Penetration"/>: dieser Anteil der
    /// Rüstung des Ziels wird übergangen (0 bis 1).
    /// </summary>
    public sealed record ShotInfo(double Speed, double Gravity, float Damage, double MinDraw, double FullDraw, double BreakOnCreature, double BreakOnBlock,
        float Penetration = 0)
    {
        /// <summary>Länge der Leine in Blöcken: Das Geschoss hängt daran und kommt zurück (0 = keine Leine).</summary>
        public double Line { get; init; }

        /// <summary>So lange (Sekunden) schläft ein Tier, das es trifft (0 = gar nicht).</summary>
        public double Sleep { get; init; }

        /// <summary>Kugel oder Schrot: zu schnell zum Ausweichen, bleibt nirgends stecken und ist nach dem Treffer verloren.</summary>
        public bool Bullet { get; init; }

        /// <summary>So viele fliegen aus einer Ladung (Schrot), und so weit (Grad) streuen sie zusätzlich zur Waffe.</summary>
        public int Pellets { get; init; } = 1;
        public double Scatter { get; init; }
    }

    /// <summary>
    /// Ein Bogen oder eine Armbrust. <paramref name="Draw"/>: beim Bogen Sekunden bis ganz gespannt, bei der Armbrust die Ladezeit.
    /// <paramref name="Speed"/> und <paramref name="Power"/> vervielfachen Tempo und Schaden des Geschosses.
    /// <paramref name="Magazine"/>: so viele Bolzen hält eine Armbrust (0 = Bogen).
    /// </summary>
    public sealed record Launcher(ushort Item, BowKind Kind, Epoch Epoch, double Draw, double Speed, float Power, int Durability,
        int Magazine = 0, double Cooldown = 0.5, int ShotCharge = 0)
    {
        /// <summary>Eine Schusswaffe mit ihren eigenen Werten, null bei Bogen, Armbrust und den Geräten.</summary>
        public Gun? Gun { get; init; }

        /// <summary>Wird geladen und bleibt es, statt gespannt zu werden: Armbrust, Harpune, Betäubungsgewehr, Schusswaffe.</summary>
        public bool Crossbow => Magazine > 0;

        /// <summary>Schießt bei gehaltener Taste weiter.</summary>
        public bool Auto => Kind == BowKind.Repeating;

        /// <summary>Hat einen Akku: Jeder Schuss kostet <see cref="ShotCharge"/> Ladung, dafür zerbricht sie nie.</summary>
        public bool Powered => ShotCharge > 0;

        /// <summary>Ab wann man loslassen darf; die Armbrust muss ganz geladen sein.</summary>
        public double MinDraw => Crossbow ? Draw : Draw * BowMinShare;
    }

    /// <summary>Ein Bogen schießt ab diesem Anteil der Spannzeit.</summary>
    public const double BowMinShare = 0.35;

    public const double SpearMinDraw = 0.25, SpearFullDraw = 0.7, JavelinMinDraw = 0.2, JavelinFullDraw = 0.5;

    /// <summary>Die Haltbarkeit folgt Vintage Story (einfacher Bogen 240, Langbogen 750), alles andere im selben Verhältnis dazwischen und darüber.</summary>
    public static readonly IReadOnlyList<Launcher> Launchers =
    [
        new(ItemIds.SimpleBow, BowKind.Simple, Epoch.Stone, 1.0, 1.00, 1.00f, 240),
        new(ItemIds.FlatBow, BowKind.Flat, Epoch.Stone, 1.2, 1.10, 1.20f, 290),
        new(ItemIds.CopperBow, BowKind.Copper, Epoch.Copper, 1.0, 1.18, 1.25f, 400),
        new(ItemIds.BoneBow, BowKind.Bone, Epoch.Copper, 1.3, 1.22, 1.45f, 470),
        new(ItemIds.CompositeBow, BowKind.Composite, Epoch.Bronze, 1.1, 1.35, 1.55f, 630),
        new(ItemIds.RiderBow, BowKind.Rider, Epoch.Bronze, 0.65, 1.18, 1.25f, 580),
        new(ItemIds.LongBow, BowKind.Long, Epoch.Iron, 1.5, 1.45, 2.00f, 750),
        new(ItemIds.Crossbow, BowKind.Crossbow, Epoch.Iron, 2.2, 1.60, 2.00f, 680, Magazine: 1),
        new(ItemIds.WinchCrossbow, BowKind.Winch, Epoch.Mechanics, 4.0, 2.00, 3.00f, 940, Magazine: 1),
        new(ItemIds.RepeatingCrossbow, BowKind.Repeating, Epoch.Mechanics, 3.0, 1.25, 1.25f, 860, Magazine: 5, Cooldown: 0.6),
        new(ItemIds.CompoundBow, BowKind.Compound, Epoch.Industry, 0.6, 1.90, 2.20f, 1600),
        new(ItemIds.SteelCrossbow, BowKind.SteelCrossbow, Epoch.Industry, 2.5, 2.20, 2.80f, 1800, Magazine: 1),
        // Strom und Moderne (Outfit): Die Harpune hängt an einer Leine, der Betäubungspfeil schläfert ein. Beide haben einen Akku
        new(ItemIds.AirHarpoon, BowKind.AirHarpoon, Epoch.Electric, 1.6, 1.00, 1.00f, Outfit.HarpoonCharge, Magazine: 1, Cooldown: 0.8, ShotCharge: Outfit.HarpoonShotCharge),
        new(ItemIds.DartRifle, BowKind.DartRifle, Epoch.Modern, 1.8, 1.00, 1.00f, Outfit.DartCharge, Magazine: 3, Cooldown: 0.8, ShotCharge: Outfit.DartShotCharge),
        // Schusswaffen: alles Weitere steht in ihrer eigenen Tabelle (GunItems.All); mit ihren Teilen und ihrer Munition rechnet nur GunStats
        .. GunItems.All.Select(g => new Launcher(g.Item, g.Kind, g.Epoch, g.LoadSeconds, g.Speed, g.Power, g.Durability, g.Rounds, g.Cooldown) { Gun = g }),
    ];

    /// <summary>Art eines Pfeils, Bolzens oder Speers: Werkstoff der Spitze bestimmt Schaden und Haltbarkeit.</summary>
    public enum AmmoKind : byte
    {
        Arrow,
        Broadhead,
        Bolt,
        Spear,
        Javelin,
        Harpoon,
        Dart,
        Ball, // Kugel aus Blei
        Shot, // Schrot
    }

    public sealed record Projectile(ushort Item, AmmoKind Kind, Epoch Epoch, Metal? Metal, ShotInfo Shot);

    // Durchdringung je Art des Geschosses; bei einer Metallspitze kommt der Zuschlag des Metalls dazu (ToolMaterial.Pierce). Der
    // Eisenpfeil hat einen vierkantigen Dorn (Models.Bows) und geht damit durch Rüstung wie die Bolzen.
    private const float FlintArrowPierce = 0.15f, StoneArrowPierce = 0.1f, ArrowPierce = 0.2f, BodkinPierce = 0.45f, BroadheadPierce = 0.05f,
        BoltPierce = 0.45f, JavelinPierce = 0.3f, SpearPierce = 0.35f, HarpoonPierce = 0.6f, DartPierce = 0.9f;

    private static float Pierced(float shape, Metal? metal) =>
        metal is { } m ? System.Math.Min(0.9f, shape + ToolMaterials.Get(m).Pierce) : shape;

    private static Projectile Arrow(ushort item, Epoch epoch, Metal? metal, float damage, float pierce, double breakCreature, double breakBlock) =>
        new(item, AmmoKind.Arrow, epoch, metal, new(34, 14, damage, 0, 0, breakCreature, breakBlock, Pierced(pierce, metal)));

    // Jagdpfeil: breite Spitze mit Widerhaken, schlägt härter, fliegt etwas kürzer und bricht leichter
    private static Projectile Broad(ushort item, Epoch epoch, Metal metal, float damage, double breakCreature, double breakBlock) =>
        new(item, AmmoKind.Broadhead, epoch, metal, new(30, 14, damage, 0, 0, breakCreature, breakBlock, Pierced(BroadheadPierce, metal)));

    private static Projectile Bolt(ushort item, Epoch epoch, Metal metal, float damage, double breakCreature, double breakBlock) =>
        new(item, AmmoKind.Bolt, epoch, metal, new(36, 14, damage, 0, 0, breakCreature, breakBlock, Pierced(BoltPierce, metal)));

    // Speere nutzen sich ab statt zu brechen
    private static Projectile Spear(ushort item, Epoch epoch, Metal? metal, float damage) =>
        new(item, AmmoKind.Spear, epoch, metal, new(24, 20, damage, SpearMinDraw, SpearFullDraw, 0, 0, Pierced(SpearPierce, metal)));

    private static Projectile Javelin(ushort item, Epoch epoch, Metal metal, float damage) =>
        new(item, AmmoKind.Javelin, epoch, metal, new(31, 18, damage, JavelinMinDraw, JavelinFullDraw, 0, 0, Pierced(JavelinPierce, metal)));

    public static readonly IReadOnlyList<Projectile> Projectiles =
    [
        // Steinzeit: Werte aus der Werkstofftabelle
        .. StoneAgeMaterials.Knapped.Select(m => Arrow(StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Arrow), Epoch.Stone, null, m.ArrowShot,
            m.Stuff == StoneAgeStuff.Flint ? FlintArrowPierce : StoneArrowPierce, m.ArrowBreak.Creature, m.ArrowBreak.Block)),
        // Geschosse aus Werkzeugmaterial: Werte aus der Materialtabelle
        .. Made(MaterialPart.Arrow, (id, m) => Arrow(id, m.Epoch, m.Metal, m.ArrowShot, m.Metal == Metal.Iron ? BodkinPierce : ArrowPierce,
            m.ArrowBreak.Creature, m.ArrowBreak.Block)),
        // Der Dorn des Dornspuckers fliegt ohne Schaft und Feder: ein Pfeil, den man findet statt baut. Er bricht leicht
        Arrow(ItemIds.Thorn, Epoch.Stone, null, MonsterItems.ThornDamage, MonsterItems.ThornPierce, 0.6, 0.25),
        .. Made(MaterialPart.Broadhead, (id, m) => Broad(id, m.Epoch, m.Metal, m.BroadheadShot, m.BroadheadBreak.Creature, m.BroadheadBreak.Block)),
        .. Made(MaterialPart.Bolt, (id, m) => Bolt(id, m.Epoch, m.Metal, m.BoltShot, m.ArrowBreak.Creature, m.ArrowBreak.Block)),
        .. StoneAgeMaterials.Knapped.Select(m => Spear(StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Spear), Epoch.Stone, null, m.SpearShot)),
        .. Made(MaterialPart.Spear, (id, m) => Spear(id, m.Epoch, m.Metal, m.SpearShot)),
        .. Made(MaterialPart.Javelin, (id, m) => Javelin(id, m.Epoch, m.Metal, m.JavelinShot)),
        new(ItemIds.Harpoon, AmmoKind.Harpoon, Epoch.Electric, Metal.Steel, new(42, 9, Outfit.HarpoonDamage, 0, 0, 0, 0, HarpoonPierce) { Line = Outfit.LineLength }),
        new(ItemIds.SleepDart, AmmoKind.Dart, Epoch.Modern, null, new(52, 7, Outfit.DartDamage, 0, 0, 1, 1, DartPierce) { Sleep = Outfit.SleepSeconds }),
        // Kugeln fliegen schnell und flach; Schrot streut weit, jedes Korn schlägt schwach. Die Papierpatrone steckt als Kugel im Lauf (Ammo.Holds)
        .. Calibers.All.Where(a => !a.Paper).Select(a => new Projectile(a.Item, a.Pellets > 1 ? AmmoKind.Shot : AmmoKind.Ball, a.Epoch, null,
            new(a.Speed, a.Gravity, a.Damage, 0, 0, 1, 1, a.Pierce) { Bullet = true, Pellets = a.Pellets, Scatter = a.Scatter })),
    ];

    private static readonly Dictionary<ushort, Launcher> LauncherByItem = Launchers.ToDictionary(l => l.Item);
    private static readonly Dictionary<ushort, Projectile> ProjectileByItem = Projectiles.ToDictionary(p => p.Item);

    /// <summary>Eine Fernwaffe im Vergleich: Schaden eines Schusses mit der besten Munition ihrer Zeit, und wie lange eine Runde (<paramref name="Shots"/> Schuss mit Laden) dauert.</summary>
    public readonly record struct Power(ushort Item, string Name, Epoch Epoch, float Damage, int Shots, double Seconds, bool Gun)
    {
        public double PerSecond => Damage * Shots / Seconds;
    }

    /// <summary>
    /// Bögen, Armbrüste und Schusswaffen nebeneinander, für die Werte im Bauplan. Bei Schusswaffen zählen Laden, Anlegen und Zündung, bei Schrot alle Körner.
    /// </summary>
    public static IEnumerable<Power> PowerTable()
    {
        foreach (var l in Launchers.Where(l => !l.Powered))
        {
            string name = ItemRegistry.Get(l.Item).Name;
            if (l.Gun is { } gun)
            {
                var stats = GunStats.Of(GunBuild.Equipped(gun.Item))!;
                var ammo = gun.Ammo.OrderByDescending(a => stats.Shot(a).Total).ThenByDescending(a => a.Paper).First();
                yield return new(l.Item, name, l.Epoch, stats.Shot(ammo).Total, stats.Rounds,
                    stats.LoadTime(ammo.Paper) + (stats.Rounds - 1) * gun.Cooldown + stats.Raise + gun.Ignition, true);
                continue;
            }
            float best = Projectiles.Where(p => p.Epoch <= l.Epoch && Fits(l, p.Item)).Max(p => Damage(p.Shot, 1, l));
            int shots = System.Math.Max(1, l.Magazine);
            yield return new(l.Item, name, l.Epoch, best, shots, l.Draw + shots * l.Cooldown, false);
        }
    }

    public static Launcher? LauncherOf(ushort id) => LauncherByItem.GetValueOrDefault(id);

    public static Projectile? ProjectileOf(ushort id) => ProjectileByItem.GetValueOrDefault(id);

    /// <summary>Werte des Geschosses (Pfeil, Bolzen oder Speer), oder null.</summary>
    public static ShotInfo? Of(ushort id) => ProjectileOf(id)?.Shot;

    public static bool IsBow(ushort id) => LauncherOf(id) is { Crossbow: false };

    public static bool IsCrossbow(ushort id) => LauncherOf(id) is { Crossbow: true };

    public static bool IsArrow(ushort id) => ProjectileOf(id)?.Kind is AmmoKind.Arrow or AmmoKind.Broadhead;

    public static bool IsBolt(ushort id) => ProjectileOf(id)?.Kind == AmmoKind.Bolt;

    public static bool IsSpear(ushort id) => ProjectileOf(id)?.Kind is AmmoKind.Spear or AmmoKind.Javelin;

    /// <summary>Verschießt dieser Bogen oder diese Armbrust das Geschoss?</summary>
    public static bool Fits(Launcher launcher, ushort ammo) => launcher.Kind switch
    {
        BowKind.AirHarpoon => ammo == ItemIds.Harpoon,
        BowKind.DartRifle => ammo == ItemIds.SleepDart,
        _ when launcher.Gun is { } gun => gun.Takes(ammo),
        _ => launcher.Crossbow ? IsBolt(ammo) : IsArrow(ammo),
    };

    /// <summary>Absage, wenn kein passendes Geschoss im Gepäck ist.</summary>
    public static string NoAmmo(Launcher launcher) => launcher.Kind switch
    {
        BowKind.AirHarpoon => "Du hast keine Harpune.",
        BowKind.DartRifle => "Du hast keine Betäubungspfeile.",
        _ when launcher.Gun is { } gun => $"{gun.Name}: Es fehlen {Calibers.Names(gun.Calibers)}.",
        _ => launcher.Crossbow ? "Du hast keine Bolzen." : "Du hast keine Pfeile.",
    };

    /// <summary>Wird mit gehaltener rechter Maustaste geschossen oder geworfen.</summary>
    public static bool IsRanged(ushort id) => LauncherOf(id) is not null || IsSpear(id);

    // ---------------- Geladene Armbrust: Geschoss (Bit 0–15) und Anzahl (Bit 16–23) stehen in ItemStack.Extra, darüber die Holzart (GunWood) und die Sehne (Bowyer) ----------------

    /// <summary>Was darin liegt und wie viele, auch bei Schusswaffen (die haben ihre eigene Kodierung, <see cref="GunState"/>).</summary>
    public static (ushort Bolt, int Count) Loaded(ItemStack launcher) =>
        GunState.Has(launcher.Id) ? GunState.Loaded(launcher) : ((ushort)(launcher.Extra & 0xFFFF), launcher.Extra >> 16 & 0xFF);

    /// <summary>Wie weit eine Waffe geladen ist, als eine Zahl: jeder fertige Schuss und beim Vorderlader jeder Schritt macht sie größer. 0 ist leer oder keine Waffe zum Laden.</summary>
    public static int LoadSteps(ItemStack s) => s.IsEmpty || !IsCrossbow(s.Id) ? 0 : Loaded(s).Count * 4 + (GunState.Has(s.Id) ? GunState.Stage(s) : 0);

    /// <summary>Dieselbe Waffe mit dieser Ladung; Holzart und Sehne oder Bauart bleiben.</summary>
    public static ItemStack WithLoad(ItemStack launcher, ushort bolt, int count) => GunState.Has(launcher.Id) ? GunState.WithLoad(launcher, bolt, count)
        : launcher with { Extra = launcher.Extra & (GunWood.Bits | Bowyer.SinewBit) | (count > 0 ? bolt | count << 16 : 0) };

    /// <summary>Was die Waffe verschießt, für Tabellen: „Pfeil“, „5 Bolzen“, „große Bleikugeln“.</summary>
    public static string ShotText(Launcher l) => l.Kind switch
    {
        BowKind.AirHarpoon => "Harpune",
        BowKind.DartRifle => $"{l.Magazine} Betäubungspfeile",
        _ when l.Gun is { } gun => Calibers.Names(gun.Calibers),
        _ => l.Crossbow ? $"{l.Magazine} Bolzen" : "Pfeil",
    };

    // ---------------- Schuss ----------------

    /// <summary>Wie weit gespannt ist, 0 bis 1, nach <paramref name="seconds"/> gehaltener Taste.</summary>
    public static double Charge(double seconds, double fullDraw) => System.Math.Clamp(seconds / fullDraw, 0, 1);

    /// <summary>Tempo beim Loslassen: halb so schnell ohne Spannung, voll gespannt ganz; der Bogen vervielfacht.</summary>
    public static double Speed(ShotInfo shot, double charge, Launcher? launcher = null) =>
        shot.Speed * (launcher?.Speed ?? 1) * (0.5 + 0.5 * charge);

    public static float Damage(ShotInfo shot, double charge, Launcher? launcher = null) =>
        (float)(shot.Damage * (launcher?.Power ?? 1) * (0.5 + 0.5 * charge));

    /// <summary>Blickrichtung aus Drehung und Neigung (wie beim Fallenlassen und im Spiel).</summary>
    public static Vec3d Direction(double yaw, double pitch) =>
        new(-System.Math.Sin(yaw) * System.Math.Cos(pitch), System.Math.Sin(pitch), -System.Math.Cos(yaw) * System.Math.Cos(pitch));

    /// <summary>Neigung (−90° bis +90°) als Zahl für die Meldung eines Geschosses (Feld „Anzahl“).</summary>
    public static ushort PackPitch(double pitch) => (ushort)System.Math.Round((System.Math.Clamp(pitch / System.Math.PI, -0.5, 0.5) + 0.5) * ushort.MaxValue);

    public static double UnpackPitch(ushort packed) => (packed / (double)ushort.MaxValue - 0.5) * System.Math.PI;

    // ---------------- Gegenstände ----------------

    /// <summary>Geschmiedete Pfeilspitze aus diesem Metall.</summary>
    public static ushort Arrowhead(Metal m) => ToolMaterials.Id(m, MaterialPart.Arrowhead);

    public static ushort SpearOf(Metal m) => ToolMaterials.Id(m, MaterialPart.Spear);

    public static ushort JavelinOf(Metal m) => ToolMaterials.Id(m, MaterialPart.Javelin);

    public static ushort ArrowOf(Metal m) => ToolMaterials.Id(m, MaterialPart.Arrow);

    public static ushort BroadheadOf(Metal m) => ToolMaterials.Id(m, MaterialPart.Broadhead);

    /// <summary>Ein Eintrag je Material, das diesen Teil hat, in der Reihenfolge der Tabelle.</summary>
    private static IEnumerable<Projectile> Made(MaterialPart part, System.Func<ushort, ToolMaterial, Projectile> make) =>
        ToolMaterials.All.Where(m => ToolMaterials.Id(m.Metal, part) != 0).Select(m => make(ToolMaterials.Id(m.Metal, part), m));

    /// <summary>Kachel des Symbols: ab <see cref="BlockRegistry.TileHunt0"/> in der Reihenfolge der Kennungen.</summary>
    private static int Tile(ushort item) => BlockRegistry.TileHunt0 + (item - ItemIds.FlatBow);

    /// <summary>Die neuen Gegenstände, lückenlos in der Reihenfolge der Kennungen (hinter dem einfachen Bogen).</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        ItemDef Bow(ushort id, string key, string name)
        {
            var l = LauncherOf(id)!;
            return new ItemDef(id, key, name, Tile(id), Tool: new(l.Crossbow ? ToolKind.Crossbow : ToolKind.Bow, 1f, l.Durability, 1));
        }
        ItemDef Plain(ushort id, string key, string name) => new(id, key, name, Tile(id));
        // Speer: auch zum Stoßen (Schaden wie ein Werkzeug), Wurfspieß: leicht, im Nahkampf schwach
        ItemDef Pike(Metal m) => new(SpearOf(m), $"{Metals.Key(m)}_spear", Metals.Prefix(m) + "speer", Tile(SpearOf(m)),
            Tool: ToolMaterials.ToolOf(ToolMaterials.Get(m), MaterialPart.Spear));
        ItemDef Dart(Metal m) => new(JavelinOf(m), $"{Metals.Key(m)}_javelin", Metals.Prefix(m) + "wurfspieß", Tile(JavelinOf(m)),
            Tool: ToolMaterials.ToolOf(ToolMaterials.Get(m), MaterialPart.Javelin));

        yield return Bow(ItemIds.FlatBow, "flat_bow", "Flachbogen");
        yield return Bow(ItemIds.CopperBow, "copper_bow", "Kupferbeschlagener Bogen");
        yield return Bow(ItemIds.BoneBow, "bone_bow", "Knochenbogen");
        yield return Bow(ItemIds.CompositeBow, "composite_bow", "Kompositbogen");
        yield return Bow(ItemIds.RiderBow, "rider_bow", "Reiterbogen");
        yield return Bow(ItemIds.LongBow, "long_bow", "Langbogen");
        yield return Bow(ItemIds.Crossbow, "crossbow", "Armbrust");
        yield return Bow(ItemIds.WinchCrossbow, "winch_crossbow", "Windenarmbrust");
        yield return Bow(ItemIds.RepeatingCrossbow, "repeating_crossbow", "Repetierarmbrust");
        yield return Bow(ItemIds.CompoundBow, "compound_bow", "Flaschenzugbogen");
        yield return Bow(ItemIds.SteelCrossbow, "steel_crossbow", "Stahlarmbrust");
        foreach (var m in ToolMaterials.Classic) yield return Plain(Arrowhead(m), $"{Metals.Key(m)}_arrowhead", Metals.Prefix(m) + "pfeilspitze");
        foreach (var m in ToolMaterials.Classic) yield return Plain(ArrowOf(m), $"{Metals.Key(m)}_arrow", Metals.Prefix(m) + "pfeil");
        foreach (var m in ToolMaterials.Classic) yield return Plain(BroadheadOf(m), $"{Metals.Key(m)}_broadhead", Metals.Prefix(m) + "-Jagdpfeil");
        yield return Plain(ItemIds.IronBolt, "iron_bolt", "Eisenbolzen");
        yield return Plain(ItemIds.SteelBolt, "steel_bolt", "Stahlbolzen");
        foreach (var m in ToolMaterials.Classic) yield return Pike(m);
        foreach (var m in ToolMaterials.Classic) yield return Dart(m);
    }

    /// <summary>So viele neue Gegenstände (und Kacheln) kommen nach dem einfachen Bogen.</summary>
    public const int NewItems = 33;
}
