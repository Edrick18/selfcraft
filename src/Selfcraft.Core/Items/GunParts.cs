using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // ---------------- Gruppe Fernwaffen: Läufe, Schäfte und Anbauteile 3760–3799 (ModernGroup.GunMods) ----------------

    /// <summary>Je Lauf drei Längen hintereinander: kurz, normal, lang.</summary>
    public const ushort RoughBarrel0 = GunModsFrom, SmoothBarrel0 = GunModsFrom + 3, RifledBarrel0 = GunModsFrom + 6, PistolBarrel0 = GunModsFrom + 9,
        FunnelBarrel0 = GunModsFrom + 12;

    public const ushort PoleStock = GunModsFrom + 15, RifleStock = GunModsFrom + 16, PistolStock = GunModsFrom + 17, Bayonet = GunModsFrom + 18;
    // 3779–3797: Magazine und Mündungsgeräte, 3640–3678: Stahlläufe, Schäfte, Visiere, Vorderschaftteile (GunParts.Later.cs)
}

/// <summary>Die Plätze am Grundkörper einer Waffe. Die Reihenfolge steht im Spielstand: neue nur hinten anfügen.</summary>
public enum PartSlot : byte
{
    Barrel,
    Stock,
    Sight,
    Muzzle,
    Magazine,
    Forend,
}

/// <summary>Werkstoff eines Teils.</summary>
public enum PartStuff : byte
{
    Wood,
    Iron,
    Steel,
    Brass,
    Stainless,
    Aluminium,
    Plastic,
}

/// <summary>
/// Fertigungsgüte: womit man ein Teil höchstens so genau bekommt. Grob vom Amboss und mit dem Handbohrer, sauber von der Waffenbank, ab genau nur von
/// den Werkzeugmaschinen (<see cref="GunMachining"/>). Für Teile ab <see cref="Exact"/> gibt es darum keine Vorlage am Amboss und keinen Plan an der Bank.
/// Es ist dieselbe Leiter wie <see cref="MachiningGrade"/>, nur aus der Sicht des Teils.
/// </summary>
public enum PartGrade : byte
{
    Rough = MachiningGrade.Anvil,
    Clean = MachiningGrade.Hand,
    Exact = MachiningGrade.Shaft,
    Fine = MachiningGrade.Mill,
    Hair = MachiningGrade.Center,
}

/// <summary>
/// Was ein Teil an der Waffe ändert, als Faktoren (1 = nichts) und Zuschläge. <paramref name="Raise"/>: Zeit, bis man angelegt hat;
/// <paramref name="Aimed"/>: Anteil der Streuung, der beim Zielen bleibt; <paramref name="Rest"/>: Streuung beim Zielen, während man schleicht.
/// </summary>
public readonly record struct PartEffect(double Spread = 1, double Aimed = 1, double Speed = 1, float Power = 1, double Kick = 1, double Loud = 1, float Smoke = 1,
    double Load = 1, double Raise = 1, double Zoom = 1, double Rest = 1, double Scatter = 1, float Pierce = 0, int Rounds = 0, float Stab = 0, float Reach = 0)
{
    public static readonly PartEffect None = new(1);
}

/// <summary>Ein Teil zum Anbauen. <paramref name="Fits"/>: die Waffen, an die es passt.</summary>
public sealed record GunPart(ushort Item, string Key, string Name, PartSlot Slot, Epoch Epoch, PartStuff Stuff, PartGrade Grade, PartEffect Effect, params ushort[] Fits)
{
    /// <summary>Behält die Holzart seines Stamms (<see cref="GunWood"/>), und sie ändert Rückstoß und Tempo beim Anlegen.</summary>
    public bool Wooden => Stuff == PartStuff.Wood;

    /// <summary>
    /// So viele Zustände merkt sich das Teil (0 bis <see cref="States"/> − 1 in <see cref="ItemStack.Extra"/>), höchstens <see cref="GunParts.MaxStates"/>:
    /// Jede Zusammenstellung bekommt eine eigene Nummer, ein fein gezählter Zustand (jeder Schuss eine neue Zahl) füllte die Liste.
    /// </summary>
    public int States { get; init; } = 1;

    /// <summary>Magazin: So viele Patronen dieses Kalibers fasst es (<see cref="Magazines"/>), 0 bei allem anderen.</summary>
    public int Capacity { get; init; }
    public Caliber Caliber { get; init; }

    /// <summary>Zielfernrohr: Man sieht durch das Glas statt über die Waffe. Der rote Punkt leuchtet nur auf der Scheibe.</summary>
    public bool Scope { get; init; }

    /// <summary>Lampe: leuchtet, wohin die Waffe zeigt.</summary>
    public bool Lamp { get; init; }

    /// <summary>Schalldämpfer: So viele Schuss hält er im Mittel, bis er eine Stufe schlechter wird (<see cref="States"/>); nach der letzten ist er hin.</summary>
    public int WearShots { get; init; }
}

/// <summary>
/// Umbausystem der Fernwaffen: Eine Waffe ist ein Grundkörper (<see cref="Gun"/>) mit Plätzen; auf jedem sitzt höchstens ein Teil, und jedes Teil ist ein
/// eigener Gegenstand. Welche Plätze eine Waffe hat, ergibt sich aus dieser Tabelle: jeder, für den es ein passendes Teil gibt. Neue Teile brauchen hier
/// nur eine Zeile (und ein Modell). Welche Teile an einer Waffe sitzen, steht in <see cref="GunBuild"/>. Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public static partial class GunParts
{
    public const int SlotCount = 6;

    /// <summary>Mehr Stufen kennt kein Teil: neu, benutzt, abgenutzt, fast hin (<see cref="GunPart.States"/>).</summary>
    public const int MaxStates = 4;

    /// <summary>Das Teil, wie es in eine Bauart eingeht: nur mit Holzart oder grobem Zustand, alles andere im Extra fällt weg.</summary>
    public static FittedPart Coarse(FittedPart part)
    {
        if (Of(part.Item) is not { } p) return part;
        if (p.Wooden) return part with { Extra = GunWood.Kind(part.Extra >> GunWood.Shift & GunWood.Mask) is null ? 0 : part.Extra & GunWood.Bits };
        return part with { Extra = System.Math.Clamp(part.Extra, 0, System.Math.Min(p.States, MaxStates) - 1) };
    }

    // ---------------- Teile ----------------

    private static readonly PartEffect ShortBarrel = new(Spread: 1.35, Speed: 0.88, Raise: 0.7, Load: 0.9, Kick: 1.1);
    private static readonly PartEffect LongBarrel = new(Spread: 0.78, Speed: 1.1, Raise: 1.35, Load: 1.12, Kick: 0.95);

    /// <summary>Kurz, normal, lang.</summary>
    private static IEnumerable<GunPart> Barrels(ushort first, string key, string adjective, string noun, Epoch epoch, PartGrade grade, params ushort[] fits) =>
        Barrels(first, key, adjective, noun, epoch, PartStuff.Iron, grade, fits);

    private static IEnumerable<GunPart> Barrels(ushort first, string key, string adjective, string noun, Epoch epoch, PartStuff stuff, PartGrade grade, ushort[] fits)
    {
        string Name(string length) => string.Join(" ", new[] { length, adjective, noun }.Where(w => w.Length > 0)) is var n ? char.ToUpperInvariant(n[0]) + n[1..] : "";
        yield return new(first, key + "_short", Name("kurzer"), PartSlot.Barrel, epoch, stuff, grade, ShortBarrel, fits);
        yield return new((ushort)(first + 1), key, Name(""), PartSlot.Barrel, epoch, stuff, grade, PartEffect.None, fits);
        yield return new((ushort)(first + 2), key + "_long", Name("langer"), PartSlot.Barrel, epoch, stuff, grade, LongBarrel, fits);
    }

    /// <summary>Alle Teile. Die späteren (<see cref="Later"/>) stehen hinten.</summary>
    public static readonly IReadOnlyList<GunPart> All =
    [
        .. Barrels(ItemIds.RoughBarrel0, "rough_barrel", "grober", "Lauf", Epoch.Iron, PartGrade.Rough, ItemIds.HandCannon, ItemIds.Matchlock),
        .. Barrels(ItemIds.SmoothBarrel0, "smooth_barrel", "glatter", "Lauf", Epoch.Mechanics, PartGrade.Clean, ItemIds.Musket),
        .. Barrels(ItemIds.RifledBarrel0, "rifled_barrel", "gezogener", "Lauf", Epoch.Mechanics, PartGrade.Clean, ItemIds.FlintRifle),
        .. Barrels(ItemIds.PistolBarrel0, "pistol_barrel", "", "Pistolenlauf", Epoch.Mechanics, PartGrade.Clean, ItemIds.FlintPistol),
        .. Barrels(ItemIds.FunnelBarrel0, "funnel_barrel", "", "Trichterlauf", Epoch.Mechanics, PartGrade.Clean, ItemIds.Blunderbuss),
        new(ItemIds.PoleStock, "pole_stock", "Stangenschaft", PartSlot.Stock, Epoch.Iron, PartStuff.Wood, PartGrade.Rough, PartEffect.None, ItemIds.HandCannon),
        new(ItemIds.RifleStock, "rifle_stock", "Gewehrschaft", PartSlot.Stock, Epoch.Iron, PartStuff.Wood, PartGrade.Rough, PartEffect.None,
            ItemIds.Matchlock, ItemIds.Musket, ItemIds.FlintRifle, ItemIds.Blunderbuss, ItemIds.DoubleShotgun, ItemIds.LeverRifle, ItemIds.BoltRifle, ItemIds.PumpShotgun,
            ItemIds.SelfLoadingRifle, ItemIds.Smg, ItemIds.AssaultRifle, ItemIds.PrecisionRifle),
        new(ItemIds.PistolStock, "pistol_stock", "Pistolengriff", PartSlot.Stock, Epoch.Mechanics, PartStuff.Wood, PartGrade.Clean, PartEffect.None, ItemIds.FlintPistol),
        new(ItemIds.Bayonet, "bayonet", "Bajonett", PartSlot.Muzzle, Epoch.Mechanics, PartStuff.Iron, PartGrade.Clean,
            new(Spread: 1.1, Raise: 1.15, Load: 1.1, Stab: 6, Reach: 1), ItemIds.Musket, ItemIds.LeverRifle, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle),
        .. Later(),
    ];

    public static readonly ushort[] Ids = [.. All.Select(p => p.Item)];

    /// <summary>Dieselben Kennungen nach ihren beiden Gruppen (<see cref="ModernGroup.GunMods"/>, <see cref="ModernGroup.GunFits"/>).</summary>
    public static readonly ushort[] ModIds = [.. Ids.Where(i => i >= ItemIds.GunModsFrom)], FitIds = [.. Ids.Where(i => i < ItemIds.GunModsFrom)];

    private static readonly Dictionary<ushort, GunPart> ByItem = All.ToDictionary(p => p.Item);

    public static GunPart? Of(ushort item) => ByItem.GetValueOrDefault(item);

    /// <summary>Passt dieses Teil auf diesen Platz dieser Waffe?</summary>
    public static bool Fits(ushort gun, PartSlot slot, ushort item) => Of(item) is { } p && p.Slot == slot && p.Fits.Contains(gun);

    /// <summary>Alle Teile für einen Platz dieser Waffe.</summary>
    public static IEnumerable<GunPart> For(ushort gun, PartSlot slot) => All.Where(p => p.Slot == slot && p.Fits.Contains(gun));

    /// <summary>Die Plätze dieser Waffe: jeder, für den es mindestens ein Teil gibt.</summary>
    public static IEnumerable<PartSlot> SlotsOf(ushort gun) => Slots.Where(s => For(gun, s).Any());

    public static readonly PartSlot[] Slots = Enum.GetValues<PartSlot>();

    /// <summary>Lauf und Schaft wechselt man nur an der Waffenbank, alles andere auch unterwegs.</summary>
    public static bool NeedsBench(PartSlot slot) => slot is PartSlot.Barrel or PartSlot.Stock;

    // ---------------- Holz ----------------

    /// <summary>Wie schwer das Holz ist, von −1 (sehr leicht) bis 1 (sehr schwer); ohne gemerkte Holzart 0.</summary>
    public static double WoodWeight(int wood) => GunWood.Kind(wood) switch
    {
        TreeKind.Oak => 0.3,
        TreeKind.Birch => 0.1,
        TreeKind.Pine => -0.5,
        TreeKind.Maple or TreeKind.CrimsonKing => 0.2,
        TreeKind.Larch => -0.2,
        TreeKind.Walnut => 0,
        TreeKind.Acacia => 0.5,
        TreeKind.BaldCypress or TreeKind.MedCypress => -0.4,
        TreeKind.Redwood => -0.7,
        TreeKind.Kapok => -1,
        TreeKind.Ebony => 1,
        TreeKind.Purpleheart => 0.8,
        _ => 0,
    };

    /// <summary>Die Wirkung eines angebauten Teils samt Holzart: Schweres Holz schluckt Rückstoß, leichtes ist schneller angelegt.</summary>
    public static PartEffect EffectOf(FittedPart fitted)
    {
        if (Of(fitted.Item) is not { } part) return PartEffect.None;
        // ein ausgebrannter Dämpfer lässt mit jeder Stufe mehr vom Knall durch
        if (part.WearShots > 0) return part.Effect with { Loud = 1 - (1 - part.Effect.Loud) * (1 - WornLoss * System.Math.Clamp(fitted.Extra, 0, part.States - 1)) };
        if (!part.Wooden) return part.Effect;
        double w = WoodWeight(GunWood.Of(fitted.Stack));
        return part.Effect with { Kick = part.Effect.Kick * (1 - 0.15 * w), Raise = part.Effect.Raise * (1 + 0.15 * w) };
    }

    // ---------------- Werkstoff und Güte ----------------

    /// <summary>So viel seiner Wirkung verliert ein Schalldämpfer je Stufe Abnutzung.</summary>
    public const double WornLoss = 0.22;

    /// <summary>Woraus ein Teil oder Rohteil ist und wie genau es gearbeitet sein muss; null für alles andere.</summary>
    public static (PartStuff Stuff, PartGrade Grade)? MadeOf(ushort item) => item switch
    {
        ItemIds.BarrelBlank or ItemIds.ShortBarrelBlank or ItemIds.LockParts or ItemIds.MatchMechanism => (PartStuff.Iron, PartGrade.Rough),
        ItemIds.LockSpring => (PartStuff.Steel, PartGrade.Clean),
        ItemIds.Flintlock => (PartStuff.Iron, PartGrade.Clean),
        _ => Of(item) is { } p ? (p.Stuff, p.Grade) : GunItems.Of(item) is { } g ? (g.Stuff, g.Grade) : GunItems.MadeOfLater(item),
    };

    // ---------------- Texte ----------------

    public static string SlotName(PartSlot slot) => slot switch
    {
        PartSlot.Barrel => "Lauf",
        PartSlot.Stock => "Schaft",
        PartSlot.Sight => "Visier",
        PartSlot.Muzzle => "Mündung",
        PartSlot.Magazine => "Magazin",
        _ => "Vorderschaft",
    };

    public static string StuffName(PartStuff stuff) => stuff switch
    {
        PartStuff.Wood => "Holz",
        PartStuff.Iron => "Eisen",
        PartStuff.Steel => "Stahl",
        PartStuff.Brass => "Messing",
        PartStuff.Stainless => "Edelstahl",
        PartStuff.Aluminium => "Aluminium",
        _ => "Kunststoff",
    };

    public static string GradeName(PartGrade grade) => grade switch
    {
        PartGrade.Rough => "grob",
        PartGrade.Clean => "sauber",
        PartGrade.Exact => "genau",
        PartGrade.Fine => "fein",
        _ => "haarfein",
    };

    /// <summary>„Eisen, sauber gearbeitet“, leer für alles, was kein Teil ist.</summary>
    public static string MadeText(ushort item) => MadeOf(item) is var (stuff, grade) ? $"{StuffName(stuff)}, {GradeName(grade)} gearbeitet" : "";
}
