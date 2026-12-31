using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die drei späten Rüstungen (Paket Epochs). Jede hat ihren eigenen Vorteil statt nur höherer Zahlen:
/// <list type="bullet">
/// <item>Industrie: Splitterschutz aus Manganstahl. Hält Sprengungen und Steinschlag ab und braucht keine Kette, nur ein Polster.</item>
/// <item>Strom: Schweißerschutz aus Spaltleder. Schützt wenig vor Bissen, aber gut vor Feuer, Lava, Glut, kochendem Wasser und Blitz; kommt über die Kleidung.</item>
/// <item>Moderne: Schutzweste mit Keramikplatten. Hält Kugeln auf, bremst kaum und stört beim Zielen nicht; kommt über die Kleidung.</item>
/// </list>
/// Kennungen ab <see cref="EpochIds.Armor"/>: je Rüstung die acht Stellen, dahinter die drei Visiere. Symbole und Körper liegen beim Paket.
/// </summary>
public static partial class ArmorParts
{
    /// <summary>Die späten Bauarten in der Reihenfolge ihrer Kennungen, mit ihrem Werkstoff.</summary>
    public static readonly (ArmorForm Form, ArmorStuff Stuff)[] LateSets =
        [(ArmorForm.Splinter, ArmorStuff.ManganeseSteel), (ArmorForm.Welding, ArmorStuff.SplitLeather), (ArmorForm.Ballistic, ArmorStuff.Ceramic)];

    public static bool IsLate(ArmorStuff stuff) => stuff is ArmorStuff.ManganeseSteel or ArmorStuff.SplitLeather or ArmorStuff.Ceramic || IsSecond(stuff);

    private static IEnumerable<(ushort, ArmorSpot, ArmorForm, ArmorStuff)> LateKinds()
    {
        int id = EpochIds.Armor;
        foreach (var (form, stuff) in LateSets)
            for (int s = 0; s < BodySpots; s++) yield return ((ushort)id++, (ArmorSpot)s, form, stuff);
        foreach (var (_, stuff) in LateSets) yield return ((ushort)id++, ArmorSpot.Visor, ArmorForm.Visor, stuff);
    }

    /// <summary>So viele Teile haben ihr Symbol in der Tabelle des Baukastens; die späten bringen eigene mit.</summary>
    public static int EarlyCount => Kinds.Count(k => !IsLate(k.Stuff));

    /// <summary>Name eines späten Teils, null für alle anderen.</summary>
    private static string? LateName(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => (form, stuff) switch
    {
        (ArmorForm.Visor, ArmorStuff.ManganeseSteel) => "Splitterbrille",
        (ArmorForm.Visor, ArmorStuff.SplitLeather) => "Schweißschild",
        (ArmorForm.Visor, ArmorStuff.Ceramic) => "Klarsichtvisier",
        _ => LateName(spot, form),
    };

    private static string? LateName(ArmorSpot spot, ArmorForm form) => form switch
    {
        ArmorForm.Splinter => spot switch
        {
            ArmorSpot.Helm => "Stahlhelm", ArmorSpot.Chest => "Splitterweste", ArmorSpot.Shoulders => "Splitterschultern", ArmorSpot.UpperArms => "Splitterärmel",
            ArmorSpot.Forearms => "Splitterstulpen", ArmorSpot.Thighs => "Splitterschurz", ArmorSpot.Knees => "Stahlkniekappen", _ => "Grabenschienen",
        },
        ArmorForm.Welding => spot switch
        {
            ArmorSpot.Helm => "Schweißerhaube", ArmorSpot.Chest => "Schweißerschürze", ArmorSpot.Shoulders => "Schweißerkragen", ArmorSpot.UpperArms => "Schweißerärmel",
            ArmorSpot.Forearms => "Schweißerstulpen", ArmorSpot.Thighs => "Schweißerchaps", ArmorSpot.Knees => "Schweißerkniepolster", _ => "Schweißergamaschen",
        },
        ArmorForm.Ballistic => spot switch
        {
            ArmorSpot.Helm => "Gefechtshelm", ArmorSpot.Chest => "Plattenweste", ArmorSpot.Shoulders => "Schulterschutz", ArmorSpot.UpperArms => "Oberarmschutz",
            ArmorSpot.Forearms => "Ellbogenschützer", ArmorSpot.Thighs => "Oberschenkelschutz", ArmorSpot.Knees => "Knieschützer", _ => "Schienbeinschutz",
        },
        _ => SecondName(spot, form),
    };

    /// <summary>Anteil, Abzug und Schutzstufe. Stahl als Vergleich: Platte 0,93 | 1,8 | 4 (<see cref="GuardOf"/>).</summary>
    private static Guard? LateGuard(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.ManganeseSteel => new(0.9, 1.7, 4, Beyond: 0.5),
        ArmorStuff.SplitLeather => new(0.68, 0.8, 2, 0.5, 0.5),
        ArmorStuff.Ceramic => new(0.93, 2, 5, Beyond: 0.5),
        _ => null,
    };

    private static ushort LateRepair(ArmorPartInfo part) => (part.Form, part.Stuff) switch
    {
        (_, ArmorStuff.DiveRubber or ArmorStuff.Titanium) => SecondRepair(part),
        (ArmorForm.Visor, ArmorStuff.SplitLeather) => EpochIds.WelderGlass,
        (ArmorForm.Visor, _) => ItemIds.Glass,
        (_, ArmorStuff.ManganeseSteel) => EpochIds.ManganesePlate,
        (_, ArmorStuff.SplitLeather) => ItemIds.Leather,
        _ => part.Spot is ArmorSpot.Helm or ArmorSpot.Chest ? EpochIds.Ceramic : EpochIds.Aramid,
    };

    private static int LateDurability(ArmorForm form, ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.ManganeseSteel => form == ArmorForm.Visor ? 120 : 420, // wird unter Schlägen härter
        ArmorStuff.SplitLeather => form == ArmorForm.Visor ? 120 : 200,
        ArmorStuff.DiveRubber => 180,
        ArmorStuff.Titanium => 380,
        _ => form == ArmorForm.Visor ? 160 : 320,
    };

    // ---------------- Die eigenen Vorteile ----------------

    /// <summary>Anteil, den ein voller Satz abhält: Splitterschutz gegen Sprengung und Steinschlag, Schweißerschutz gegen Hitze und Strom.</summary>
    public const float SplinterHolds = 0.75f, WeldingHolds = 0.8f;

    /// <summary>Von einer Kugel, die die Schutzweste trifft, kommt höchstens so viel weniger durch (obendrauf zum gewöhnlichen Schutz).</summary>
    public const float CeramicHolds = 0.5f;

    /// <summary>Welche Bauart gegen diese Ursache hilft, und wie viel ein voller Satz abhält.</summary>
    public static (ArmorForm Form, float Holds)? Against(DamageCause cause) => cause switch
    {
        DamageCause.Explosion or DamageCause.FallingSand => (ArmorForm.Splinter, SplinterHolds),
        DamageCause.Fire or DamageCause.Lava or DamageCause.Burn or DamageCause.HotSpring or DamageCause.Lightning => (ArmorForm.Welding, WeldingHolds),
        _ => null,
    };

    /// <summary>So viel des Körpers (0–1) decken heile Teile dieser Bauart.</summary>
    public static float CoverOf(IEnumerable<IReadOnlyList<ItemStack>> pieces, ArmorForm form)
    {
        float sum = 0;
        foreach (var parts in pieces)
            foreach (var p in parts)
                if (Info(p.Id) is { } i && i.Form == form && p.Data < i.Durability) sum += Metals.PieceShare(Zone(i.Spot)) * Coverage(i.Spot);
        return System.Math.Min(1, sum);
    }

    /// <summary>Was dieser Satz von einem Schaden übrig lässt, den gewöhnliche Rüstung nicht aufhält (Hitze, Sprengung, Steinschlag).</summary>
    public static float Special(IReadOnlyList<ItemStack> armor, ArmorBook? book, DamageCause cause, float amount) =>
        Against(cause) is not { } a ? amount : amount * (1 - a.Holds * CoverOf(armor.Select(x => Of(x, book)), a.Form));

    /// <summary>Was von einer Kugel übrig bleibt, wenn der Träger Schutzweste und Helm trägt.</summary>
    public static float Bullet(IReadOnlyList<ItemStack> armor, ArmorBook? book, float amount) =>
        amount * (1 - CeramicHolds * CoverOf(armor.Select(x => Of(x, book)), ArmorForm.Ballistic));

    /// <summary>Der Vorteil einer Bauart in einer Zeile, null ohne.</summary>
    public static string? AdvantageText(ArmorPartInfo part) => part.Stuff switch
    {
        ArmorStuff.ManganeseSteel => $"Ganzer Satz: {SplinterHolds * 100:0} % weniger Schaden durch Sprengung und Steinschlag",
        ArmorStuff.SplitLeather => $"Ganzer Satz: {WeldingHolds * 100:0} % weniger Schaden durch Feuer, Lava, Glut und Blitz",
        ArmorStuff.Ceramic => $"Ganzer Satz: Kugeln richten nur halb so viel aus. Stört beim Zielen nicht",
        ArmorStuff.DiveRubber or ArmorStuff.Titanium => SecondAdvantage(part.Stuff),
        _ => null,
    };
}
