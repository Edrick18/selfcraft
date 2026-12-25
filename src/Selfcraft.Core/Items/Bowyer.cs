using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Bogenbau, zweite Hälfte (die erste steht in GunItems.cs)
    public const ushort RawSinew = GunsFrom + 32, GreenFlatStave = GunsFrom + 33, FlatStave = GunsFrom + 34, GreenLongStave = GunsFrom + 35, LongStave = GunsFrom + 36,
        GluedLimbs = GunsFrom + 37, CuredLimbs = GunsFrom + 38, BowCam = GunsFrom + 39;
}

/// <summary>Was eine Holzart an Bogen oder Armbrust ändert, als Anteil: 0,08 heißt 8 % mehr.</summary>
public readonly record struct WoodTrait(double Power, double Endurance);

/// <summary>
/// Bogenbau: der Weg vom Stamm zum Bogen und zur Armbrust. Bogenholz spalten, am Boden mit dem Messer schnitzen (<see cref="WorkKind.Carving"/>), auf dem
/// Trockengestell trocknen, eine Sehne drehen, Leim kochen und am Schnitzbock oder auf der Waffenbank zusammensetzen (<see cref="WeaponBench"/>). Der
/// einfache Bogen braucht keine Bank. Die Holzart wandert durch alle Schritte mit (<see cref="GunWood"/>) und ändert Kraft und Haltbarkeit; wo keine
/// gemerkt ist, gelten die Werte der Tabelle <see cref="Hunting.Launchers"/> unverändert. Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public static partial class Bowyer
{
    // ---------------- Gegenstände ----------------

    /// <summary>Alle Teile in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly ushort[] Ids =
    [
        ItemIds.BowStave, ItemIds.ShapedStave, ItemIds.SeasonedStave, ItemIds.FlaxString, ItemIds.SinewString, ItemIds.HideGlue, ItemIds.HornPlates, ItemIds.IronProd,
        ItemIds.SteelProd, ItemIds.BoneNut, ItemIds.BronzeNut, ItemIds.CrossbowTiller, ItemIds.RawSinew, ItemIds.GreenFlatStave, ItemIds.FlatStave, ItemIds.GreenLongStave,
        ItemIds.LongStave, ItemIds.GluedLimbs, ItemIds.CuredLimbs, ItemIds.BowCam,
    ];

    internal static IEnumerable<ItemDef> Defs()
    {
        static ItemDef Plain(ushort id, string key, string name, int stack = 0) => new(id, key, name, Modern.IconTile(id), Stack: stack);
        yield return Plain(ItemIds.BowStave, "bow_stave", "Bogenholz", 16);
        yield return Plain(ItemIds.ShapedStave, "shaped_stave", "Frischer Bogenstab", 16);
        yield return Plain(ItemIds.SeasonedStave, "seasoned_stave", "Bogenstab", 16);
        yield return Plain(ItemIds.FlaxString, "flax_string", "Bogensehne (Flachs)");
        yield return Plain(ItemIds.SinewString, "sinew_string", "Bogensehne (Tiersehne)");
        yield return Plain(ItemIds.HideGlue, "hide_glue", "Hautleim");
        yield return Plain(ItemIds.HornPlates, "horn_plates", "Hornplatten");
        yield return Plain(ItemIds.IronProd, "iron_prod", "Armbrustbogen (Eisen)", 16);
        yield return Plain(ItemIds.SteelProd, "steel_prod", "Armbrustbogen (Stahl)", 16);
        yield return Plain(ItemIds.BoneNut, "bone_nut", "Armbrustnuss (Knochen)");
        yield return Plain(ItemIds.BronzeNut, "bronze_nut", "Armbrustnuss (Bronze)");
        yield return Plain(ItemIds.CrossbowTiller, "crossbow_tiller", "Armbrustsäule", 16);
        yield return Plain(ItemIds.RawSinew, "raw_sinew", "Rohsehne");
        yield return Plain(ItemIds.GreenFlatStave, "green_flat_stave", "Frischer Breitstab", 16);
        yield return Plain(ItemIds.FlatStave, "flat_stave", "Breitstab", 16);
        yield return Plain(ItemIds.GreenLongStave, "green_long_stave", "Frischer Langstab", 16);
        yield return Plain(ItemIds.LongStave, "long_stave", "Langstab", 16);
        yield return Plain(ItemIds.GluedLimbs, "glued_limbs", "Frische Kompositarme", 16);
        yield return Plain(ItemIds.CuredLimbs, "cured_limbs", "Kompositarme", 16);
        yield return Plain(ItemIds.BowCam, "bow_cam", "Bogenrolle", 16);
    }

    /// <summary>Kacheln in der Gruppe <see cref="ModernGroup.Guns"/>: Horn, Tiersehne, Flachssehne, Leim, behauenes Holz.</summary>
    public const int TileHorn = 48, TileSinew = 49, TileFlax = 50, TileGlue = 51, TileHewn = 52;

    // ---------------- Zutaten mit Auswahl ----------------

    /// <summary>Jede Sehne geht, wo eine aus Flachs steht, und ein getrockneter Stab, wo ein frischer genügt.</summary>
    public static bool IsGroup(ushort want) => Other(want) != 0;

    public static bool Accepts(ushort want, ushort have) => want != 0 && Other(want) == have && have != 0;

    /// <summary>Was statt dieser Zutat auch geht, 0 = nichts.</summary>
    public static ushort Other(ushort want) => want switch
    {
        ItemIds.FlaxString => ItemIds.SinewString,
        ItemIds.ShapedStave => ItemIds.SeasonedStave,
        _ => 0,
    };

    public static string GroupName(ushort want) => want == ItemIds.FlaxString ? "Bogensehne (beliebig)" : "Bogenstab (frisch oder trocken)";

    // ---------------- Holzart ----------------

    /// <summary>Merkt sich dieser Gegenstand seine Holzart? Alle Stäbe und Säulen und was daraus gebaut ist.</summary>
    public static bool CarriesWood(ushort id) => id is ItemIds.BowStave or ItemIds.ShapedStave or ItemIds.SeasonedStave or ItemIds.CrossbowTiller
        or (>= ItemIds.GreenFlatStave and <= ItemIds.CuredLimbs) || IsStrung(id);

    /// <summary>Bogen oder Armbrust mit einer Sehne; die Geräte mit Akku und die Schusswaffen haben keine.</summary>
    public static bool IsStrung(ushort id) => id is ItemIds.SimpleBow or ItemIds.FlatBow or ItemIds.CopperBow or ItemIds.BoneBow or ItemIds.CompositeBow or ItemIds.RiderBow
        or ItemIds.LongBow or ItemIds.CompoundBow or ItemIds.Crossbow or ItemIds.WinchCrossbow or ItemIds.RepeatingCrossbow or ItemIds.SteelCrossbow;

    /// <summary>
    /// Kraft und Haltbarkeit einer Holzart: Biegsame Hölzer schießen härter, harte halten länger, weiche taugen kaum. Nie mehr als 15 % daneben.
    /// </summary>
    public static WoodTrait Trait(TreeKind? kind) => kind switch
    {
        TreeKind.Oak => new(0, 0.08),
        TreeKind.Birch => new(0.04, -0.04),
        TreeKind.Pine => new(-0.08, -0.08),
        TreeKind.Maple or TreeKind.CrimsonKing => new(0.08, 0),
        TreeKind.Larch => new(-0.03, -0.02),
        TreeKind.Walnut => new(0.05, 0.04),
        TreeKind.Acacia => new(0.03, 0.10),
        TreeKind.BaldCypress => new(-0.06, 0.06),
        TreeKind.Redwood => new(-0.10, -0.05),
        TreeKind.Kapok => new(-0.15, -0.15),
        TreeKind.Ebony => new(-0.04, 0.15),
        TreeKind.Purpleheart => new(0.10, 0.06),
        TreeKind.MedCypress => new(-0.05, 0.03),
        TreeKind.GreenBamboo => new(0.07, -0.08),
        TreeKind.BrownBamboo => new(0.06, -0.05),
        _ => default,
    };

    /// <summary>
    /// Wie sehr die Kraft einer Waffe am Holz hängt: Der Langbogen ist ganz aus einem Stab, beim Flaschenzugbogen tragen Rollen und Stahl die Hälfte, und ein
    /// Armbrustbogen aus Eisen oder Stahl fragt nicht danach.
    /// </summary>
    public static double WoodShare(BowKind kind) => kind switch
    {
        BowKind.Long => 1.3,
        BowKind.Compound => 0.5,
        BowKind.Winch or BowKind.SteelCrossbow => 0,
        _ => 1,
    };

    public const double MostTrait = 0.15;

    /// <summary>So viel mehr oder weniger Kraft hat diese Waffe durch ihr Holz.</summary>
    public static double WoodPower(BowKind kind, int wood) => System.Math.Clamp(Trait(GunWood.Kind(wood)).Power * WoodShare(kind), -MostTrait, MostTrait);

    /// <summary>So viele Schüsse hält dieses Stück, 1 = wie in der Tabelle der Waffen.</summary>
    public static double Endurance(ItemStack s) => IsStrung(s.Id) ? 1 + Trait(GunWood.Kind(GunWood.Of(s))).Endurance : 1;

    // ---------------- Sehne ----------------

    /// <summary>Bit 29 von <see cref="ItemStack.Extra"/>: Die Sehne ist aus Tiersehne statt aus Flachs.</summary>
    public const int SinewBit = 1 << 29;

    /// <summary>Tiersehne schnellt besser zurück als Flachs; im Regen wird sie schlaff.</summary>
    public const double SinewSpeed = 1.06, SinewWetSpeed = 0.85;

    public static bool HasSinew(ItemStack s) => IsStrung(s.Id) && (s.Extra & SinewBit) != 0;

    /// <summary>Dieselbe Waffe mit einer Sehne dieser Art; Holzart und Ladung bleiben.</summary>
    public static ItemStack Strung(ItemStack bow, bool sinew) => !IsStrung(bow.Id) ? bow : bow with { Extra = bow.Extra & ~SinewBit | (sinew ? SinewBit : 0) };

    // ---------------- Schuss ----------------

    /// <summary>
    /// Die Werte dieser einen Waffe mit ihrem Holz und ihrer Sehne; <paramref name="wet"/>: Es regnet darauf. Ohne gemerkte Holzart und mit einer Sehne aus
    /// Flachs ist es genau der Eintrag der Tabelle.
    /// </summary>
    public static Hunting.Launcher? Tuned(ItemStack held, bool wet = false)
    {
        if (Hunting.LauncherOf(held.Id) is not { } bow || !IsStrung(held.Id)) return Hunting.LauncherOf(held.Id);
        double power = WoodPower(bow.Kind, GunWood.Of(held)), speed = 1 + power / 2;
        if (HasSinew(held)) speed *= wet ? SinewWetSpeed : SinewSpeed;
        return power == 0 && speed == 1 ? bow : bow with { Speed = bow.Speed * speed, Power = (float)(bow.Power * (1 + power)) };
    }

    // ---------------- Herstellen im Raster ----------------

    /// <summary>So viel Bogenholz gibt ein Paar Stämme, so viele Platten ein Geweih.</summary>
    public const int StavesPerSplit = 2, PlatesPerAntler = 3;

    internal static IEnumerable<Recipe> GridRecipes()
    {
        const ushort log = Items.Recipes.AnyLog;
        // Bogenholz: Der Länge nach gespalten bleibt die Holzart des oberen Stamms
        yield return new(3140, new ItemStack(ItemIds.BowStave, StavesPerSplit), [log, log], ToolKind.Axe) { Shape = "T/#/#" }; // Beil obenauf
        yield return new(3141, new ItemStack(ItemIds.FlaxString, 1), [ItemIds.Cordage, ItemIds.Cordage]) { Shape = "#/#" };
        yield return new(3142, new ItemStack(ItemIds.SinewString, 1), [ItemIds.RawSinew, ItemIds.RawSinew]) { Shape = "#/#" };
        // Der einfache Bogen: Ein frischer Stab genügt, trocknen muss er nicht
        yield return new(3143, new ItemStack(ItemIds.SimpleBow, 1), [ItemIds.ShapedStave, ItemIds.FlaxString]) { Shape = "##" };
        yield return new(3144, new ItemStack(ItemIds.BoneNut, 1), [ItemIds.Bone, ItemIds.Bone], ToolKind.Knife);
        yield return new(3145, new ItemStack(ItemIds.HornPlates, PlatesPerAntler), [ItemIds.Antler], ToolKind.Knife);
        // Schnitzbock: ein halber Stamm auf gebundenen Ästen, ganz ohne Metall
        yield return new(3146, new ItemStack(BlockIds.CarvingHorse, 1), [log, ItemIds.Cordage, ItemIds.Stick, ItemIds.Stick]) { Shape = "##/##", Amounts = [1, 1, 2, 2] };
    }

    /// <summary>Im Raster bleibt die Holzart erhalten: Bogenholz hat sie vom ersten Stamm, der einfache Bogen von seinem Stab, dazu die Art der Sehne.</summary>
    internal static Recipe? OfParts(Recipe r, ReadOnlySpan<ItemStack> grid)
    {
        if (r.Output.Id is not (ItemIds.BowStave or ItemIds.SimpleBow)) return null;
        int wood = 0;
        bool sinew = false;
        foreach (var s in grid)
        {
            if (s.IsEmpty) continue;
            if (wood == 0) wood = GunWood.In(s);
            sinew |= s.Id == ItemIds.SinewString;
        }
        return r with { Output = Strung(GunWood.With(r.Output, wood), sinew) };
    }

    // ---------------- Trocknen ----------------

    /// <summary>Spielstunden bei gutem Wetter; ein Spieltag sind 24. Bogenholz liegt in Vintage Story sieben Tage, auf dem Gestell geht es schneller.</summary>
    public const double StaveHours = 72, GlueHours = 24;

    internal static IEnumerable<DryJob> DryJobs =>
    [
        new(ItemIds.ShapedStave, ItemIds.SeasonedStave, StaveHours),
        new(ItemIds.GreenFlatStave, ItemIds.FlatStave, StaveHours),
        new(ItemIds.GreenLongStave, ItemIds.LongStave, StaveHours),
        new(ItemIds.GluedLimbs, ItemIds.CuredLimbs, GlueHours),
    ];

    /// <summary>Hängt es als Stab am Trockengestell (und nicht als Fleisch oder Fisch)?</summary>
    public static bool HangsAsStave(ushort id) => id is ItemIds.ShapedStave or ItemIds.GreenFlatStave or ItemIds.GreenLongStave or ItemIds.GluedLimbs;

    // ---------------- Leim ----------------

    /// <summary>Hautleim im Kochtopf: je Rohfell (eine kleine Haut) ein Liter Wasser, daraus ein Leim.</summary>
    public const int GluePerHide = 1;
    public const double GlueSeconds = 40, GlueSecondsPerHide = 8;

    // ---------------- Beute ----------------

    /// <summary>
    /// Was ein ausgewachsenes Tier außer Fleisch und Fell noch hergibt: Sehnen vom großen Wild und Vieh, Horn von Rind, Bock und Widder (das Geweih des
    /// Hirschs steht in <see cref="Entities.Remains"/>).
    /// </summary>
    public static IEnumerable<ItemStack> Loot(Entities.EntityKind animal, byte variant)
    {
        if (Entities.Livestock.IsYoung(variant)) yield break;
        if (SinewOf(animal) is > 0 and var sinew) yield return new ItemStack(ItemIds.RawSinew, sinew);
        if (HornOf(animal, variant) is > 0 and var horn) yield return new ItemStack(ItemIds.HornPlates, horn);
    }

    public static int SinewOf(Entities.EntityKind animal) => animal switch
    {
        Entities.EntityKind.Cattle => 3,
        Entities.EntityKind.Deer or Entities.EntityKind.Bear or Entities.EntityKind.Pig => 2,
        Entities.EntityKind.Wolf or Entities.EntityKind.Sheep or Entities.EntityKind.Goat => 1,
        _ => 0,
    };

    private static int HornOf(Entities.EntityKind animal, byte variant) => animal switch
    {
        Entities.EntityKind.Cattle => 2,
        Entities.EntityKind.Sheep or Entities.EntityKind.Goat when Entities.Livestock.IsMale(variant) => 1,
        _ => 0,
    };

    // ---------------- Amboss ----------------

    internal static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse)
    {
        SmithRecipe Of(ushort item, Metal metal, string[] shape, int count = 1) => new() { Id = item, Metal = metal, Output = new ItemStack(item, count), Heights = parse(shape) };
        yield return Of(ItemIds.IronProd, Metal.Iron, ProdShape);
        yield return Of(ItemIds.SteelProd, Metal.Steel, ProdShape);
        yield return Of(ItemIds.BronzeNut, Metal.Bronze, NutShape, 2);
        yield return Of(ItemIds.BowCam, Metal.Steel, CamShape, 2);
    }

    private static string[] Rows(int above, params string[] rows) =>
        [.. Enumerable.Repeat(new string('.', Forging.Size), above), .. rows, .. Enumerable.Repeat(new string('.', Forging.Size), Forging.Size - above - rows.Length)];

    // flacher Bügel, zu den Enden schmaler und zurückgebogen
    private static readonly string[] ProdShape = Rows(5, "......2222......", "...2222222222...", ".2222......2222.", "222..........222", "11............11");

    // zwei kleine Walzen, jede mit der Kerbe für die Sehne
    private static readonly string[] NutShape = Rows(6, "..33.33..33.33..", "..33333..33333..", "..33333..33333..", "...333....333...");

    // zwei Scheiben, das Loch sitzt neben der Mitte
    private static readonly string[] CamShape = Rows(5, "...111....111...", "..11111..11111..", "..1.111..1.111..", "..11111..11111..", "...111....111...");

    // ---------------- Bank ----------------

    /// <summary>
    /// Die Baupläne: Jede Waffe hat ihren eigenen Weg. Bis zur Kupferzeit reicht der Schnitzbock (<see cref="BenchPlan.OnHorse"/>), danach braucht es die
    /// Waffenbank. Das erste Holz, das aufliegt, gibt die Holzart.
    /// </summary>
    public static IEnumerable<BenchPlan> Plans()
    {
        const BenchTool knife = BenchTool.Knife, hammer = BenchTool.Hammer, drill = BenchTool.Drill;
        static BenchPlan Bow(ushort item, Epoch epoch, params BenchStep[] steps) => new(item, item, epoch, steps) { RepairWith = ItemIds.FlaxString };
        static BenchPlan Part(ushort item, Epoch epoch, params BenchStep[] steps) => new(item, item, epoch, steps) { RepairWith = 0 }; // auch die Geräte: Ihr Akku lädt, nichts nutzt sich ab
        static BenchStep Stringing(double seconds = 3) => new("Bespannen", BenchTool.Knife, seconds, (ItemIds.FlaxString, 1)) { Own = Sound.Bandage };

        // Steinzeit und Kupferzeit
        yield return Bow(ItemIds.FlatBow, Epoch.Stone, new("Kerben schneiden", knife, 4, (ItemIds.FlatStave, 1)), new("Einfetten", knife, 3, (ItemIds.Tallow, 1)) { Own = Sound.Salve }, Stringing());
        yield return Bow(ItemIds.CopperBow, Epoch.Copper, new("Blechstreifen umlegen", hammer, 6, (ItemIds.SeasonedStave, 1), (ItemIds.CopperPlate, 1)),
            new("Griff wickeln", knife, 3, (ItemIds.Cordage, 1)) { Own = Sound.Bandage }, Stringing());
        yield return Bow(ItemIds.BoneBow, Epoch.Copper, new("Knochenplatten schneiden", knife, 6, (ItemIds.Bone, 3)), new("Platten aufleimen", hammer, 5, (ItemIds.SeasonedStave, 1), (ItemIds.HideGlue, 1)) { Own = Sound.Salve },
            new("Griff beziehen", knife, 3, (ItemIds.Hide, 1)) { Own = Sound.Bandage }, Stringing());
        // Bronzezeit: erst die geleimten Arme, die auf dem Gestell ruhen, dann daraus zwei verschiedene Bögen
        yield return Part(ItemIds.GluedLimbs, Epoch.Bronze, new("Holzkern kerben", knife, 4, (ItemIds.SeasonedStave, 1)), new("Horn aufleimen", hammer, 6, (ItemIds.HornPlates, 2), (ItemIds.HideGlue, 1)) { Own = Sound.Salve },
            new("Sehnen auflegen", knife, 6, (ItemIds.RawSinew, 2), (ItemIds.HideGlue, 1)) { Own = Sound.Salve });
        yield return Bow(ItemIds.CompositeBow, Epoch.Bronze, new("Enden ansetzen", knife, 5, (ItemIds.CuredLimbs, 1), (ItemIds.Bone, 1)), new("Griff beziehen", knife, 3, (ItemIds.Leather, 1)) { Own = Sound.Bandage }, Stringing(4));
        yield return Bow(ItemIds.RiderBow, Epoch.Bronze, new("Arme kürzen", knife, 5, (ItemIds.CuredLimbs, 1)), new("Beschläge treiben", hammer, 6, (ItemIds.BronzePlate, 1)),
            new("Griff beziehen", knife, 3, (ItemIds.Leather, 1)) { Own = Sound.Bandage }, Stringing(4));
        // Eisenzeit
        yield return Bow(ItemIds.LongBow, Epoch.Iron, new("Auf Biegung schaben", knife, 10, (ItemIds.LongStave, 1)), new("Hornnocken aufsetzen", knife, 4, (ItemIds.HornPlates, 1)),
            new("Einfetten", knife, 3, (ItemIds.Tallow, 1)) { Own = Sound.Salve }, Stringing(4));
        yield return Part(ItemIds.CrossbowTiller, Epoch.Iron, new("Säule schnitzen", knife, 9, (Items.Recipes.AnyLog, 1)), new("Bolzenrinne ziehen", knife, 5, (ItemIds.Tallow, 1)));
        yield return Bow(ItemIds.Crossbow, Epoch.Iron, new("Bogen einbinden", hammer, 6, (ItemIds.SeasonedStave, 1), (ItemIds.CrossbowTiller, 1), (ItemIds.Cordage, 2)),
            new("Nuss einsetzen", drill, 5, (ItemIds.BoneNut, 1)), new("Abzug einpassen", hammer, 5, (ItemIds.IronPlate, 1)), Stringing(4));
        // Mechanik
        yield return Bow(ItemIds.WinchCrossbow, Epoch.Mechanics, new("Eisenbogen einspannen", hammer, 6, (ItemIds.IronProd, 1), (ItemIds.CrossbowTiller, 1)),
            new("Nuss einsetzen", drill, 5, (ItemIds.BronzeNut, 1)), new("Winde anbauen", hammer, 9, (Items.Recipes.AnyGear, 2), (ItemIds.IronPlate, 1)), Stringing(5));
        yield return Bow(ItemIds.RepeatingCrossbow, Epoch.Mechanics, new("Bogen einbinden", hammer, 6, (ItemIds.SeasonedStave, 1), (ItemIds.CrossbowTiller, 1)),
            new("Nuss einsetzen", drill, 5, (ItemIds.BronzeNut, 1)), new("Magazin bauen", knife, 9, (Items.Recipes.AnyBoard, 2)), new("Ladehebel anbauen", hammer, 6, (ItemIds.IronPlate, 1)), Stringing(4));
        // Industrie
        yield return Bow(ItemIds.CompoundBow, Epoch.Industry, new("Mittelstück treiben", hammer, 8, (ItemIds.SteelPlate, 1)), new("Wurfarme einspannen", hammer, 5, (ItemIds.CuredLimbs, 1)),
            new("Rollen lagern", drill, 8, (ItemIds.BowCam, 2)), new("Kabel einziehen", hammer, 6, (ItemIds.CopperWire, 1)), Stringing(4));
        yield return Bow(ItemIds.SteelCrossbow, Epoch.Industry, new("Stahlbogen einspannen", hammer, 7, (ItemIds.SteelProd, 1), (ItemIds.CrossbowTiller, 1)),
            new("Nuss einsetzen", drill, 5, (ItemIds.BronzeNut, 1)), new("Winde anbauen", hammer, 9, (Items.Recipes.AnyGear, 2), (ItemIds.SteelPlate, 1)), Stringing(5));
        // Strom und Moderne: Geräte aus vorhandenen Maschinenteilen
        yield return Part(ItemIds.AirHarpoon, Epoch.Electric, new("Druckrohr einspannen", hammer, 8, (ItemIds.SteelPlate, 3), (ItemIds.CastIronPipe, 2)),
            new("Ventil einbauen", drill, 8, (ItemIds.Coil, 1)), new("Leine aufspulen", knife, 5, (ItemIds.Cordage, 8)) { Own = Sound.Bandage });
        yield return Part(ItemIds.DartRifle, Epoch.Modern, new("Kammer treiben", hammer, 8, (ItemIds.SteelPlate, 3)), new("Schaft anpassen", knife, 6, (ItemIds.RifleStock, 1)),
            new("Zielglas einsetzen", BenchTool.File, 6, (ItemIds.Glass, 1)), new("Steuerung anschließen", hammer, 6, (ItemIds.ControlBoard, 1)));
    }

    /// <summary>Neu bespannen statt neu bauen: Eine frische Sehne macht den Bogen wieder ganz, auch den einfachen. Null für alles ohne Sehne.</summary>
    internal static BenchPlan? Repair(ushort item) => !IsStrung(item) ? null
        : new BenchPlan(-item, item, Hunting.LauncherOf(item)!.Epoch, [new("Neu bespannen", BenchTool.Knife, WeaponBench.RepairSeconds, (item, 1), (ItemIds.FlaxString, 1)) { Own = Sound.Bandage }]);

    /// <summary>Was fertig von der Bank kommt: mit der Sehne, die auflag.</summary>
    internal static ItemStack Finished(ItemStack made, IReadOnlyList<ItemStack> laid) =>
        laid.Any(s => !s.IsEmpty && s.Id is ItemIds.FlaxString or ItemIds.SinewString) ? Strung(made, laid.Any(s => s.Id == ItemIds.SinewString)) : made;

    // ---------------- Texte ----------------

    /// <summary>„Ahorn, Tiersehne“: was diese eine Waffe von einer gleichen unterscheidet; leer, wenn nichts gemerkt ist.</summary>
    public static string Traits(ItemStack s)
    {
        string wood = CarriesWood(s.Id) && GunWood.Kind(GunWood.Of(s)) is { } kind ? Trees.Name(kind) : "";
        return HasSinew(s) ? wood.Length > 0 ? wood + ", Tiersehne" : "Tiersehne" : wood;
    }

    /// <summary>Name mit Zustand wie <see cref="ItemRegistry.Describe"/>, vorn die Holzart und die Sehne; null, wenn dazu nichts zu sagen ist.</summary>
    internal static string? Describe(ItemStack s, double? nowMinutes)
    {
        if (Traits(s) is not { Length: > 0 } traits) return null;
        string name = ItemRegistry.Get(s.Id).Name, plain = ItemRegistry.Describe(s with { Extra = s.Extra & ~(GunWood.Bits | SinewBit) }, nowMinutes);
        return plain.StartsWith(name + " (", StringComparison.Ordinal) ? $"{name} ({traits}, {plain[(name.Length + 2)..]}" : $"{plain} ({traits})";
    }

    internal static string? Help(ushort id) => id switch
    {
        ItemIds.BowStave => "Ein Stamm, der Länge nach gespalten. Am Boden schnitzt man daraus mit dem Messer Bogenstab, Breitstab oder Langstab; die Holzart bleibt",
        ItemIds.ShapedStave => $"Reicht frisch für den einfachen Bogen. Für alle anderen trocknet er auf dem Trockengestell, bei gutem Wetter {StaveHours:0} Spielstunden",
        ItemIds.SeasonedStave => "Trocken und zäh: der Kern der meisten Bögen und der hölzernen Armbrustbögen",
        ItemIds.FlaxString => "Aus Flachszwirn gedreht. Regen macht ihr nichts aus",
        ItemIds.SinewString => $"Aus Tiersehnen gedreht: Der Pfeil fliegt {(SinewSpeed - 1) * 100:0} % schneller, bei Regen unter freiem Himmel aber {(1 - SinewWetSpeed) * 100:0} % langsamer",
        ItemIds.HideGlue => $"Aus Rohfell und Wasser im Kochtopf gekocht: je Fell ein Liter, das gibt {GluePerHide}",
        ItemIds.HornPlates => "Dünne Platten für Kompositarme und die Nocken des Langbogens",
        ItemIds.IronProd => "Federnder Bügel für die Windenarmbrust. Am Amboss aus Eisen geschmiedet",
        ItemIds.SteelProd => "Federnder Bügel für die Stahlarmbrust. Am Amboss aus Stahl geschmiedet",
        ItemIds.BoneNut => "Dreht sich in der Säule und hält die Sehne, bis der Abzug sie freigibt",
        ItemIds.BronzeNut => "Hält auch die Sehne eines Eisen- oder Stahlbogens. Am Amboss aus Bronze geschmiedet",
        ItemIds.CrossbowTiller => "Der hölzerne Schaft jeder Armbrust, auf der Waffenbank aus einem Stamm geschnitzt; er behält seine Holzart",
        ItemIds.RawSinew => "Zwei davon gibt eine Bogensehne, zwei liegen auf dem Rücken der Kompositarme",
        ItemIds.GreenFlatStave => $"Breit und flach geschnitzt. Trocknet bei gutem Wetter in {StaveHours:0} Spielstunden zum Breitstab",
        ItemIds.FlatStave => "Trocken, für den Flachbogen",
        ItemIds.GreenLongStave => $"Aus zwei Stück Bogenholz, so lang wie der Schütze. Trocknet bei gutem Wetter in {StaveHours:0} Spielstunden zum Langstab",
        ItemIds.LongStave => "Trocken, für den Langbogen: Bei ihm zählt die Holzart am meisten",
        ItemIds.GluedLimbs => $"Horn, Holz und Sehne, frisch verleimt. Muss auf dem Trockengestell {GlueHours:0} Spielstunden ruhen",
        ItemIds.CuredLimbs => "Fest verleimt, für Kompositbogen, Reiterbogen und Flaschenzugbogen",
        ItemIds.BowCam => "Umlenkrolle für den Flaschenzugbogen. Am Amboss aus Stahl geschmiedet",
        BlockIds.CarvingHorse => "Klemmt den Stab fest, während man ihn bearbeitet: hier baut man Flachbogen, kupferbeschlagenen Bogen und Knochenbogen und bespannt alte Bögen neu. Bedient wird er wie die Waffenbank",
        _ => null,
    };

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    internal static string? Source(ushort id) => id switch
    {
        ItemIds.RawSinew => "Kadaver mit dem Messer ausnehmen: Reh und Hirsch, Wildschwein, Auerochse, Bär, Wolf, Schaf und Ziege",
        ItemIds.HornPlates => "Von Auerochse, Ziegenbock und Widder beim Ausnehmen, oder ein Geweih mit dem Messer schneiden",
        ItemIds.HideGlue => $"Rohfell und ein Eimer Wasser im Kochtopf: je Fell ein Liter, das gibt {GluePerHide} Hautleim",
        _ => null,
    };
}
