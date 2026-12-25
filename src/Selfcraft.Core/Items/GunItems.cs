using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // ---------------- Gruppe Fernwaffen: Rohstoffe, Teile und Munition 3560–3599 (ModernGroup.GunParts) ----------------

    /// <summary>Schwarzpulver: aus drei Rohstoffen mischen, mahlen, trocknen, körnen.</summary>
    public const ushort Sulfur = GunPartsFrom, LeadIngot = GunPartsFrom + 1, PowderMix = GunPartsFrom + 2, DampPowder = GunPartsFrom + 3,
        DryPowder = GunPartsFrom + 4, Gunpowder = GunPartsFrom + 5;

    public const ushort RawBallMold = GunPartsFrom + 6, BallMold = GunPartsFrom + 7;
    public const ushort LeadBall = GunPartsFrom + 8, LeadShot = GunPartsFrom + 9, PaperCartridge = GunPartsFrom + 10;

    /// <summary>Lunte, Löffelbohrer, Feile und die Rohteile der Vorderlader.</summary>
    public const ushort MatchCord = GunPartsFrom + 11, SpoonBit = GunPartsFrom + 12, GunFile = GunPartsFrom + 13, BarrelBlank = GunPartsFrom + 14,
        ShortBarrelBlank = GunPartsFrom + 15, LockParts = GunPartsFrom + 16, LockSpring = GunPartsFrom + 17, Flintlock = GunPartsFrom + 18, MatchMechanism = GunPartsFrom + 19;
    // 3580–3597: Zündhütchen, Geschosse und Bauteile ab der Industrie (GunItems.Later.cs)

    // ---------------- Gruppe Fernwaffen: die Waffen 3600–3619, Teile für Bogen und Armbrust 3620–3639 (ModernGroup.Guns) ----------------

    public const ushort HandCannon = GunsFrom, Musket = GunsFrom + 1, FlintRifle = GunsFrom + 2, FlintPistol = GunsFrom + 3, Matchlock = GunsFrom + 4,
        Blunderbuss = GunsFrom + 5;
    // 3606–3618: Waffen ab der Industrie (GunItems.Later.cs), 3619 frei

    // Bogenbau (Zweig „bogenbau“)
    public const ushort BowStave = GunsFrom + 20, ShapedStave = GunsFrom + 21, SeasonedStave = GunsFrom + 22, FlaxString = GunsFrom + 23, SinewString = GunsFrom + 24,
        HideGlue = GunsFrom + 25, HornPlates = GunsFrom + 26, IronProd = GunsFrom + 27, SteelProd = GunsFrom + 28, BoneNut = GunsFrom + 29, BronzeNut = GunsFrom + 30,
        CrossbowTiller = GunsFrom + 31;
}

/// <summary>Wie eine Schusswaffe geladen wird.</summary>
public enum LoadKind : byte
{
    Muzzle,   // Vorderlader: Pulver, Kugel, Ladestock, jeder Schritt für sich (GunItems.StepsOf)
    Breech,   // Lauf abkippen, leere Hülsen heraus, Patronen in die Läufe
    Single,   // Patronen einzeln nachschieben, jederzeit
    Magazine, // ganzes Magazin wechseln
    Cylinder, // Trommel ausschwenken, leere Hülsen heraus, Patronen einzeln in die Kammern
}

/// <summary>Was die Waffe nach dem Schuss wieder bereit macht. Bei allem von Hand fällt die leere Hülse erst dabei heraus.</summary>
public enum GunAction : byte
{
    Lock,     // Vorderlader: nichts
    Cylinder, // die Trommel dreht sich eine Kammer weiter
    Break,    // nichts; die Hülsen kommen beim Abkippen heraus
    Lever,    // Unterhebel hinunter und wieder hinauf
    Bolt,     // Kammerstängel zurück und wieder vor
    Pump,     // Vorderschaft zurück und wieder vor
    Self,     // lädt sich selbst nach: Der Verschluss wirft die Hülse gleich aus
}

/// <summary>Was beim Laden gerade geschieht.</summary>
public enum LoadStep : byte
{
    Powder,    // Pulver aus dem Horn in den Lauf
    Ball,      // Kugel oder Schrot in die Mündung
    Cartridge, // Papierpatrone aufreißen und einschieben: Pulver und Kugel in einem
    Ram,       // mit dem Ladestock festsetzen
    // Patronenwaffen
    Open,        // Trommel oder Lauf öffnen, die leeren Hülsen fallen heraus
    Round,       // eine Patrone einlegen, auch in ein Magazin
    MagazineOut, // das Magazin abnehmen, es kommt mit seinem Inhalt ins Gepäck
    MagazineIn,  // das vollste passende Magazin einsetzen
}

/// <summary>
/// Der Grundkörper einer Schusswaffe mit seinen Werten in der Grundausstattung (<see cref="Standard"/>). Zeiten in Sekunden, Winkel in Grad,
/// <paramref name="Loud"/> in Blöcken. Was eine Waffe wirklich leistet, rechnet nur <see cref="GunStats"/> aus: mit ihren Teilen und ihrer Munition. Alle
/// Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
/// <param name="Rounds">Schuss je Ladung.</param>
/// <param name="LoadSeconds">So lange dauert das ganze Laden (Vorderlader: alle Schritte mit losem Pulver; einzeln nachladen: alle Patronen; Magazin: Wechsel).</param>
/// <param name="Spread">Streuung: So weit weicht ein Schuss höchstens ab, über Kimme und Korn gezielt nur <see cref="AimedSpread"/> davon.</param>
/// <param name="Speed">Vervielfacht das Tempo des Geschosses.</param>
/// <param name="Power">Vervielfacht den Schaden des Geschosses.</param>
/// <param name="Pierce">Zuschlag auf die Durchdringung des Geschosses.</param>
/// <param name="Kick">Rückstoß: So weit reißt es den Blick nach oben.</param>
/// <param name="Loud">So weit scheucht der Schuss Tiere auf.</param>
/// <param name="Smoke">Pulverdampf: 0 keiner, 1 die Wolke der Muskete.</param>
/// <param name="Raise">So lange dauert das Anlegen, bis man genau zielt.</param>
/// <param name="Cooldown">Kürzeste Zeit zwischen zwei Schüssen.</param>
public sealed record Gun(ushort Item, string Key, string Name, BowKind Kind, Epoch Epoch, LoadKind Load, int Rounds, double LoadSeconds, double Spread, double Speed,
    float Power, float Pierce, double Kick, double Loud, float Smoke, double Raise, int Durability, double Cooldown = 0.5)
{
    /// <summary>So lange brennt das Pulver auf der Pfanne, bevor der Schuss fällt.</summary>
    public double Ignition { get; init; }

    /// <summary>Offenes Zündpulver: Im Regen unter freiem Himmel geht sie nicht los.</summary>
    public bool OpenPan { get; init; }

    /// <summary>Glimmt, solange sie schussbereit ist (Lunte statt Feuerstein).</summary>
    public bool Match { get; init; }

    /// <summary>Blickwinkel beim Zielen, 1 = unverändert (<see cref="GunItems.AimedZoom"/> über Kimme und Korn).</summary>
    public double Zoom { get; init; } = GunItems.AimedZoom;

    /// <summary>Anteil der Streuung, der beim Zielen bleibt.</summary>
    public double AimedSpread { get; init; } = 0.5;

    /// <summary>Anteil davon, der noch bleibt, wenn man beim Zielen schleicht (Stützgabel).</summary>
    public double Rest { get; init; } = 1;

    /// <summary>Vervielfacht bei Schrot die Zahl der Körner und wie weit sie auseinander fliegen (Trichter).</summary>
    public double Pellets { get; init; } = 1;
    public double Scatter { get; init; } = 1;

    /// <summary>Schießt bei gehaltener Taste weiter, wenn man es umschaltet (Sturmgewehr).</summary>
    public bool Automatic { get; init; }

    /// <summary>Was sie nach dem Schuss wieder bereit macht.</summary>
    public GunAction Action { get; init; }

    /// <summary>Behält die leeren Hülsen in Trommel oder Läufen, bis man sie zum Laden öffnet.</summary>
    public bool KeepsCases => Load is LoadKind.Breech or LoadKind.Cylinder;

    /// <summary>Die leere Hülse ihrer Patronen, 0 beim Vorderlader.</summary>
    public ushort Case => Items.Calibers.CaseOf(Calibers[0]);

    /// <summary>Selbstlader: das gewöhnliche Magazin. Die Waffe kommt ohne aus der Bank (<see cref="GunBuild.Equipped"/>).</summary>
    public ushort Magazine { get; init; }

    /// <summary>So knallt sie.</summary>
    public Sound Bang { get; init; } = Sound.GunShot;
    public float BangPitch { get; init; } = 1;

    /// <summary>Hält man in einer Hand.</summary>
    public bool Pistol { get; init; }

    /// <summary>Woraus der Grundkörper ist und wie genau er gearbeitet sein muss.</summary>
    public PartStuff Stuff { get; init; } = PartStuff.Iron;
    public PartGrade Grade { get; init; } = PartGrade.Clean;

    /// <summary>Die Teile ab Werk, je Platz höchstens eines. Ihre Plätze dürfen nie leer sein; auf allen anderen sitzt anfangs nichts.</summary>
    public ushort[] Standard { get; init; } = [];

    /// <summary>Nur diese Kaliber passen hinein.</summary>
    public Caliber[] Calibers { get; init; } = [Caliber.LargeBall];

    /// <summary>Alles, was hineinpasst (<see cref="Items.Calibers.For"/>).</summary>
    public Ammo[] Ammo => _ammo ??= Items.Calibers.For(Calibers);
    private Ammo[]? _ammo;

    public bool Takes(ushort item) => Ammo.Any(a => a.Item == item);
}

/// <summary>
/// Gruppe „Fernwaffen“: Rohstoffe und Rohteile 3560–3599, Waffen 3600–3639, Teile zum Anbauen 3760–3799 (<see cref="GunParts"/>), Munition 3800–3839
/// (<see cref="Calibers"/>), ab der Industrie auch 3640–3679; Rezepte 3100–3199 (Vorderlader und Pulver 3100–3139, Bogenbau 3140–3159, spätere Waffen ab 3160). Jede Waffe steht auch
/// in <see cref="Hunting"/> bei den Bögen und Armbrüsten, jede Kugel bei den Pfeilen. Gebaut wird auf der Waffenbank (<see cref="WeaponBench"/>).
/// </summary>
public static partial class GunItems
{
    /// <summary>Blickwinkel über Kimme und Korn.</summary>
    public const double AimedZoom = 0.72;

    // ---------------- Tabelle der Waffen ----------------

    private const ushort RoughShort = ItemIds.RoughBarrel0, RoughLong = ItemIds.RoughBarrel0 + 2;

    /// <summary>Alle Schusswaffen. Eine neue braucht hier eine Zeile, ihre Teile in <see cref="GunParts.All"/> und ein Modell.</summary>
    public static readonly IReadOnlyList<Gun> All =
    [
        // Eisenzeit
        new(ItemIds.HandCannon, "hand_cannon", "Handrohr", BowKind.HandCannon, Epoch.Iron, LoadKind.Muzzle, 1, 5.4, 4.5, 0.75, 1.40f, 0, 7, 64, 0.8f, 0.45, 220)
            { Bang = Sound.GunShotDeep, Ignition = 0.55, OpenPan = true, Match = true, Zoom = 0.85, AimedSpread = 0.7, Grade = PartGrade.Rough, Standard = [RoughShort, ItemIds.PoleStock] },
        new(ItemIds.Matchlock, "matchlock", "Luntenbüchse", BowKind.Matchlock, Epoch.Iron, LoadKind.Muzzle, 1, 7.4, 3.0, 0.90, 1.90f, 0, 6, 72, 0.9f, 0.75, 320)
            { Ignition = 0.4, OpenPan = true, Match = true, Zoom = 0.78, Rest = 0.5, Grade = PartGrade.Rough, Standard = [RoughLong, ItemIds.RifleStock] },
        // Mechanik
        new(ItemIds.Musket, "musket", "Steinschlossmuskete", BowKind.Musket, Epoch.Mechanics, LoadKind.Muzzle, 1, 6.0, 2.4, 1.00, 2.40f, 0, 5.5, 80, 1f, 0.55, 480)
            { Ignition = 0.12, OpenPan = true, Standard = [ItemIds.SmoothBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.LargeBall, Caliber.LooseShot] },
        new(ItemIds.FlintRifle, "flint_rifle", "Steinschlossbüchse", BowKind.FlintRifle, Epoch.Mechanics, LoadKind.Muzzle, 1, 8.4, 0.5, 1.30, 2.60f, 0.15f, 4.5, 80, 0.8f, 0.6, 420)
            { Ignition = 0.1, OpenPan = true, Zoom = 0.6, AimedSpread = 0.3, Standard = [ItemIds.RifledBarrel0 + 1, ItemIds.RifleStock] },
        new(ItemIds.FlintPistol, "flint_pistol", "Steinschlosspistole", BowKind.FlintPistol, Epoch.Mechanics, LoadKind.Muzzle, 1, 4.2, 3.6, 0.80, 2.10f, 0, 6.5, 64, 0.6f, 0.25, 360)
            { Bang = Sound.GunShotLight, Ignition = 0.1, OpenPan = true, Pistol = true, Zoom = 0.85, AimedSpread = 0.6, Standard = [ItemIds.PistolBarrel0 + 1, ItemIds.PistolStock], Calibers = [Caliber.SmallBall] },
        new(ItemIds.Blunderbuss, "blunderbuss", "Donnerbüchse", BowKind.Blunderbuss, Epoch.Mechanics, LoadKind.Muzzle, 1, 5.2, 2.0, 0.85, 1.80f, 0, 7.5, 72, 1f, 0.4, 400)
            { Bang = Sound.GunShotDeep, Ignition = 0.12, OpenPan = true, Zoom = 0.85, AimedSpread = 0.7, Pellets = 1.5, Scatter = 1.8, Standard = [ItemIds.FunnelBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.LooseShot] },
        .. Later(),
    ];

    private static readonly Dictionary<ushort, Gun> ByItem = All.ToDictionary(g => g.Item);

    public static Gun? Of(ushort item) => ByItem.GetValueOrDefault(item);

    // ---------------- Laden in Schritten ----------------

    /// <summary>
    /// Anteil jedes Schritts an <see cref="GunStats.LoadSeconds"/>. Loses Pulver, Kugel und Ladestock ergeben zusammen 1; mit einer Papierpatrone entfällt das
    /// Abmessen, und das Laden geht um ein Drittel schneller.
    /// </summary>
    public static double StepShare(LoadStep step) => step switch
    {
        LoadStep.Powder => 0.38,
        LoadStep.Ball => 0.24,
        LoadStep.Cartridge => 0.28,
        _ => 0.38,
    };

    // ---------------- Pulver, Kugeln, Zubehör ----------------

    /// <summary>So viele Kugeln gibt eine Kugelform, so viel Pulver ein Pulverkuchen.</summary>
    public const int BallsPerMold = 8, PowderPerCake = 4;

    public const double GrindSeconds = 6, DryHours = 12;

    /// <summary>Blei schmilzt schon über einem Holzfeuer.</summary>
    public const double LeadMelts = 327;

    /// <summary>So viele Striche halten Löffelbohrer und Feile (ein Strich je Sekunde Arbeit).</summary>
    public const int ToolUses = 600;

    /// <summary>Gegenstände der Gruppe <see cref="ModernGroup.GunParts"/>, die es schon gibt. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] PartIds =
    [
        ItemIds.Sulfur, ItemIds.LeadIngot, ItemIds.PowderMix, ItemIds.DampPowder, ItemIds.DryPowder, ItemIds.Gunpowder, ItemIds.RawBallMold, ItemIds.BallMold,
        ItemIds.LeadBall, ItemIds.LeadShot, ItemIds.PaperCartridge, ItemIds.MatchCord, ItemIds.SpoonBit, ItemIds.GunFile, ItemIds.BarrelBlank, ItemIds.ShortBarrelBlank,
        ItemIds.LockParts, ItemIds.LockSpring, ItemIds.Flintlock, ItemIds.MatchMechanism, .. Components!.Select(c => c.Item),
    ];

    /// <summary>Die Waffen und Bogenteile der Gruppe <see cref="ModernGroup.Guns"/>, die es schon gibt.</summary>
    public static readonly ushort[] GunIds = [.. All.Select(g => g.Item), .. Bowyer.Ids];

    /// <summary>Munition der Gruppe <see cref="ModernGroup.GunAmmo"/>.</summary>
    public static readonly ushort[] AmmoIds = [.. Calibers.All.Select(a => a.Item).Where(id => id >= ItemIds.GunAmmoFrom), .. Calibers.Cases.Select(c => c.Item)];

    public static IEnumerable<ItemDef> Defs()
    {
        static ItemDef Plain(ushort id, string key, string name, int stack = 0) => new(id, key, name, Modern.IconTile(id), Stack: stack);
        yield return Plain(ItemIds.Sulfur, "sulfur", "Schwefel");
        yield return Plain(ItemIds.LeadIngot, "lead_ingot", "Bleibarren");
        yield return Plain(ItemIds.PowderMix, "powder_mix", "Pulversatz");
        yield return Plain(ItemIds.DampPowder, "damp_powder", "Feuchter Pulverkuchen");
        yield return Plain(ItemIds.DryPowder, "dry_powder", "Trockener Pulverkuchen");
        yield return Plain(ItemIds.Gunpowder, "gunpowder", "Schwarzpulver");
        yield return Plain(ItemIds.RawBallMold, "raw_mold_ball", "Ungebrannte Gussform (Kugeln)");
        yield return new ItemDef(ItemIds.BallMold, "mold_ball", "Gussform (Kugeln)", Modern.IconTile(ItemIds.BallMold), Tool: new ToolInfo(ToolKind.Mold, 1f, Metals.MoldUses, 0));
        foreach (var a in Calibers.All) yield return Plain(a.Item, a.Key, a.Name);
        yield return Plain(ItemIds.MatchCord, "match_cord", "Lunte");
        yield return new ItemDef(ItemIds.SpoonBit, "spoon_bit", "Löffelbohrer", Modern.IconTile(ItemIds.SpoonBit), Tool: new ToolInfo(ToolKind.BenchTool, 1f, ToolUses, 1));
        yield return new ItemDef(ItemIds.GunFile, "gun_file", "Feile", Modern.IconTile(ItemIds.GunFile), Tool: new ToolInfo(ToolKind.BenchTool, 1f, ToolUses, 1));
        yield return Plain(ItemIds.BarrelBlank, "barrel_blank", "Laufrohling");
        yield return Plain(ItemIds.ShortBarrelBlank, "short_barrel_blank", "Kurzer Laufrohling");
        yield return Plain(ItemIds.LockParts, "lock_parts", "Schlossteile");
        yield return Plain(ItemIds.LockSpring, "lock_spring", "Schlossfeder");
        yield return Plain(ItemIds.Flintlock, "flintlock", "Steinschloss");
        yield return Plain(ItemIds.MatchMechanism, "match_mechanism", "Luntenschloss");
        foreach (var c in Components) yield return Plain(c.Item, c.Key, c.Name);
        foreach (var c in Calibers.Cases) yield return Plain(c.Item, c.Key, c.Name);
        foreach (var p in GunParts.All) yield return Plain(p.Item, p.Key, p.Name, p.Capacity > 0 ? 1 : 0); // ein Magazin merkt sich seinen Inhalt: einzeln
        foreach (var g in All)
            yield return new ItemDef(g.Item, g.Key, g.Name, Modern.IconTile(g.Item), Tool: new ToolInfo(ToolKind.Crossbow, 1f, g.Durability, 1));
        foreach (var bow in Bowyer.Defs()) yield return bow;
    }

    // ---------------- Herstellen ----------------

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const ushort boards = Items.Recipes.AnyBoard, log = Items.Recipes.AnyLog;
        yield return R(3100, ItemIds.PowderMix, 2, "###", (ItemIds.Saltpeter, 1), (ItemIds.Sulfur, 1), (ItemIds.Charcoal, 1));
        // Körnen: der trockene Kuchen wird mit dem Hammer zerstoßen
        yield return new Recipe(3101, new ItemStack(ItemIds.Gunpowder, PowderPerCake), [ItemIds.DryPowder], ToolKind.Hammer);
        yield return new Recipe(3102, new ItemStack(ItemIds.LeadShot, 2), [ItemIds.LeadBall, ItemIds.LeadBall], ToolKind.Knife);
        yield return R(3103, ItemIds.PaperCartridge, 4, "_#_/###", (ItemIds.Tallow, 1), (ItemIds.LeadBall, 4), (ItemIds.Linen, 1), (ItemIds.Gunpowder, 4));
        yield return new Recipe(3107, new ItemStack(ItemIds.SmallBall, 2), [ItemIds.LeadBall], ToolKind.Knife);
        yield return R(3108, ItemIds.SmallCartridge, 4, "_#_/###", (ItemIds.Tallow, 1), (ItemIds.SmallBall, 4), (ItemIds.Linen, 1), (ItemIds.Gunpowder, 4));
        yield return R(3109, ItemIds.MatchMechanism, 1, "##", (ItemIds.LockParts, 1), (ItemIds.MatchCord, 1));
        yield return R(3104, ItemIds.MatchCord, 2, "##", (ItemIds.Cordage, 2), (ItemIds.Saltpeter, 1));
        yield return R(3105, ItemIds.Flintlock, 1, "##/#_", (ItemIds.LockParts, 1), (ItemIds.Flint, 1), (ItemIds.LockSpring, 1));
        // Waffenbank: dicke Platte, Böcke aus Stammholz, Beschläge und Schraubstock aus Bronze
        yield return R(3106, BlockIds.WeaponBench, 1, "###/#_#", (Nails.Of(Metal.Bronze), 2), (boards, 4), (boards, 4), (log, 1), (log, 1));
        // Treibladung für die Patronen ab dem Strom: angerührt hier, gemahlen in der Mühle
        yield return R(3160, ItemIds.PropellantDough, 4, "###", (ItemIds.Gunpowder, 4), (ItemIds.Coke, 1), (ItemIds.Tallow, 1));
        foreach (var bow in Bowyer.GridRecipes()) yield return bow; // 3140–3159
    }

    /// <summary>Mahlen in der Handmühle; das Pochwerk übernimmt es (<see cref="DraftItems.StampRecipes"/>).</summary>
    internal static IEnumerable<MachineRecipe> MillRecipes() => [new(ContainerKind.Mill, ItemIds.PowderMix, ItemIds.DampPowder, 1, GrindSeconds),
        new(ContainerKind.Mill, ItemIds.PropellantDough, ItemIds.Propellant, 1, GrindSeconds)];

    // ---------------- Amboss: Vorlagen aus Eisen (die Feder aus Stahl), ihre Nummern sind die Kennungen der Gegenstände ----------------

    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse)
    {
        SmithRecipe Of(ushort item, string[] shape, int count = 1, Metal metal = Metal.Iron) => new() { Id = item, Metal = metal, Output = new ItemStack(item, count), Heights = parse(shape) };
        yield return Of(ItemIds.SpoonBit, SpoonBitShape);
        yield return Of(ItemIds.GunFile, FileShape);
        yield return Of(ItemIds.BarrelBlank, BarrelShape);
        yield return Of(ItemIds.ShortBarrelBlank, ShortBarrelShape);
        yield return Of(ItemIds.LockParts, LockPartsShape);
        yield return Of(ItemIds.LockSpring, LockSpringShape, 2, Metal.Steel);
        foreach (var bow in Bowyer.Forgings(parse)) yield return bow;
    }

    private static readonly string[] SpoonBitShape = Rows("......22222.....", ".......222......", ".......11.......", ".......11.......", ".......11.......",
        ".......11.......", ".......11.......", ".......11.......", "......1111......", "......1111......", "......111.......");

    private static readonly string[] FileShape = Rows(".......11.......", ".......11.......", ".......11.......", "......1111......", "......1111......", "......1111......",
        "......1111......", "......1111......", "......1111......", "......1111......", "......1111......", "......1111......");

    // ein langer, dicker Stab, am hinteren Ende die Kammer
    private static readonly string[] BarrelShape = Rows("................", "................", "................", "................", "................", "333.............",
        "3332222222222222", "3332222222222222", "333.............");

    private static readonly string[] ShortBarrelShape = Rows("................", "................", "................", "................", "................", "...333..........",
        "...3332222222...", "...3332222222...", "...333..........");

    // Schlossplatte, daneben Hahn und Batterie
    private static readonly string[] LockPartsShape = Rows("................", "................", "................", "..1111111111....", "..11111111111...", "...11111111.....",
        "................", "...11......111..", "...111.....11...", "....11.....11...", "...111.....111..", "................");

    // zwei gebogene Blattfedern
    private static readonly string[] LockSpringShape = Rows("................", "................", "................", "...111111111....", "..11.......11...", "..11............",
        "...11111111.....", "................", "...111111111....", "..11.......11...", "..11............", "...11111111.....");

    private static string[] Rows(params string[] rows) => [.. rows, .. Enumerable.Repeat(new string('.', Forging.Size), Forging.Size - rows.Length)];

    // ---------------- Blei ----------------

    /// <summary>Was ein Stück im Tiegel hergibt, 0 = nicht aus dieser Gruppe. Bleiglanz und Weißbleierz geben je Brocken gleich viel.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        metal = Metal.Lead;
        return id == ItemIds.LeadIngot ? Casting.UnitsPerIngot : Ores.IsLeadChunk(id) ? Casting.UnitsPerNugget : 0;
    }

    /// <summary>Gießen von Blei im Nachschlagewerk.</summary>
    internal static IEnumerable<ProcessRecipe> CastProcesses(MoldShape shape)
    {
        if (shape != MoldShape.Ball) yield break;
        yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.LeadIngot, ItemIds.LeadBall, 1, BallsPerMold, ItemIds.BallMold,
            $"Blei schmilzt schon ab {LeadMelts:0} °C, Feuerholz genügt; nicht mit anderen Metallen mischen. Den heißen Tiegel mit Rechtsklick in die Gussform (Kugeln) gießen.");
    }

    // ---------------- Texte ----------------

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Sulfur => "Gelb und spröde. Mit Salpeter und Holzkohle wird daraus Schwarzpulver",
        ItemIds.LeadIngot => $"Weich und schwer; schmilzt schon ab {LeadMelts:0} °C. In der Gussform (Kugeln) werden daraus {BallsPerMold} Bleikugeln",
        ItemIds.PowderMix => "Salpeter, Schwefel und Holzkohle durcheinander. So brennt es kaum: erst in der Mühle oder im Pochwerk mahlen",
        ItemIds.DampPowder => $"Fein gemahlen und feucht. Auf dem Trockengestell ist er bei gutem Wetter nach {DryHours:0} Spielstunden trocken",
        ItemIds.DryPowder => $"Trocken und hart. Der Hammer zerstößt ihn im Raster zu {PowderPerCake} Schwarzpulver",
        ItemIds.Gunpowder => "Körniges Pulver für Vorderlader und Papierpatronen, eines je Schuss",
        ItemIds.RawBallMold => "Aus Ton geformt, in der Brenngrube wird daraus die Gussform (Kugeln)",
        ItemIds.BallMold => $"Acht runde Mulden mit einer Gießrinne, nur für Blei. Ein Guss gibt {BallsPerMold} Bleikugeln",
        ItemIds.LeadBall or ItemIds.SmallBall => $"Passt nur in: {GunsFor(id)}. Nach dem Schuss ist sie verloren",
        ItemIds.LeadShot => $"Kleingeschnittenes Blei: {Calibers.Of(id)!.Pellets} Körner fliegen auf einmal und streuen weit. Gut auf kurze Entfernung; passt nur in: {GunsFor(id)}",
        ItemIds.PaperCartridge or ItemIds.SmallCartridge => $"Kugel und Pulver, in gefettetes Leinen gewickelt: Das Laden dauert nur {(StepShare(LoadStep.Cartridge) + StepShare(LoadStep.Ram)) * 100:0} % so lang. Passt nur in: {GunsFor(id)}",
        ItemIds.MatchCord => "Schnur, in Salpeter getränkt: glimmt langsam und zündet Handrohr und Luntenbüchse",
        ItemIds.SpoonBit => "Bohrt auf der Waffenbank einen Lauf auf. Am Amboss aus Eisen geschmiedet",
        ItemIds.GunFile => "Zieht auf der Waffenbank Züge in einen Lauf. Am Amboss aus Eisen geschmiedet",
        ItemIds.BarrelBlank => "Eine lange Stange aus Eisen, noch ohne Bohrung. Auf der Waffenbank wird sie zum Lauf",
        ItemIds.ShortBarrelBlank => "Für kurze Läufe und Pistolen; auf der Waffenbank wird er aufgebohrt",
        ItemIds.LockParts => "Platte, Hahn und Batterie. Mit Feder und Feuerstein wird daraus ein Steinschloss",
        ItemIds.LockSpring => "Treibt den Hahn gegen die Batterie",
        ItemIds.Flintlock => "Schlägt mit einem Feuerstein Funken und zündet das Pulver",
        ItemIds.MatchMechanism => "Senkt die glimmende Lunte auf die Pfanne der Luntenbüchse",
        BlockIds.WeaponBench => "Hier baut und repariert man Schusswaffen, Schritt für Schritt. Rechtsklick wählt den Bauplan, legt Teile auf und nimmt die fertige Waffe; mit dem Werkzeug in der Hand die linke Taste halten",
        _ => Of(id) is { } g ? GunHelp(g) : GunParts.Of(id) is { } p ? PartHelp(p) : Bowyer.Help(id) ?? LaterHelp(id),
    };

    private static string GunsFor(ushort ammo) => string.Join(", ", All.Where(g => g.Takes(ammo)).Select(g => g.Name));

    private static string PartHelp(GunPart p) => $"{GunParts.SlotName(p.Slot)} für: {string.Join(", ", p.Fits.Select(g => Of(g)!.Name))}. " + p.Slot switch
    {
        _ when p.Capacity > 0 => $"Fasst {p.Capacity} {Calibers.Names([p.Caliber])} und behält sie, auch am Boden und in der Truhe. In der Hand mit der rechten Maustaste füllen, mit Umschalt leeren",
        PartSlot.Barrel when p.Effect.Raise < 1 => "Kurz: schnell angelegt und geladen, dafür streut er weiter und die Kugel fliegt langsamer",
        PartSlot.Barrel when p.Effect.Raise > 1 => "Lang: Die Kugel fliegt schneller und genauer, dafür dauern Anlegen und Laden länger",
        PartSlot.Barrel => "Von allem etwas",
        PartSlot.Stock when !p.Wooden => StockHelp(p),
        PartSlot.Stock => "Behält die Holzart seines Stamms. Schweres Holz schluckt Rückstoß, leichtes ist schneller angelegt",
        _ when p.Effect.Stab > 0 => $"Zum Zustechen, wenn nicht geladen ist: {ItemRegistry.FistDamage + p.Effect.Stab:0.#} Schaden. Dafür dauern Anlegen und Laden etwas länger",
        _ => FittingHelp(p),
    };

    private static string GunHelp(Gun g) => g.Kind switch
    {
        BowKind.HandCannon => "Ein kurzes Rohr auf einer Stange. Die Lunte braucht einen Augenblick, bis der Schuss fällt; bei Regen geht es nicht los",
        BowKind.Musket => "Stark, aber ungenau, und das Laden dauert. Auf der Waffenbank gebaut",
        BowKind.FlintRifle => "Ihr gezogener Lauf trifft weit und genau, das Laden dauert am längsten",
        BowKind.FlintPistol => "Kurz und schnell geladen, nur auf kurze Entfernung zu gebrauchen",
        BowKind.Matchlock => "Lang und schwer. Wer beim Zielen schleicht, stellt sie auf ihre Stützgabel und trifft viel besser; bei Regen geht sie nicht los",
        BowKind.Blunderbuss => "Ein Trichter voller Schrot: aus der Nähe verheerend, schon ein paar Schritte weiter fliegt das meiste vorbei",
        _ => LaterGunHelp(g),
    };

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.Sulfur => $"Gelbe Krusten an den Wänden von Höhlen in Basalt und Andesit abbauen (Kupferspitzhacke), oder {Casting.PyritePerSulfur} Pyritbrocken im Tiegel auf der Feuerstelle erhitzen",
        ItemIds.LeadIngot => $"{Casting.UnitsPerIngot / Casting.UnitsPerNugget} Bleiglanz- oder Weißbleierzbrocken im Tiegel schmelzen und in die Barrenform gießen; ein Holzfeuer reicht",
        _ => Bowyer.Source(id),
    };
}
