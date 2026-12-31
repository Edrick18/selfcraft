using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Items;

/// <summary>
/// Die zweiten Rüstungen für Strom und Moderne (<see cref="LateIds"/>), wieder mit eigenem Können statt höherer Zahlen:
/// <list type="bullet">
/// <item>Strom: Taucheranzug aus Gummituch mit Helm aus Kupfernickel. Darin reicht die Luft unter Wasser fünfmal so lange, und man bleibt trocken.</item>
/// <item>Moderne: Titanrüstung. Schützt nicht besser als Stahl, bremst aber fast nicht, und die Gelenke fangen Stürze ab.</item>
/// </list>
/// </summary>
public static partial class ArmorParts
{
    public static readonly (ArmorForm Form, ArmorStuff Stuff)[] SecondSets = [(ArmorForm.Diving, ArmorStuff.DiveRubber), (ArmorForm.Titan, ArmorStuff.Titanium)];

    public static bool IsSecond(ArmorStuff stuff) => stuff is ArmorStuff.DiveRubber or ArmorStuff.Titanium;

    private static IEnumerable<(ushort, ArmorSpot, ArmorForm, ArmorStuff)> SecondKinds()
    {
        int id = LateIds.DivingSuit;
        foreach (var (form, stuff) in SecondSets)
            for (int s = 0; s < BodySpots; s++) yield return ((ushort)id++, (ArmorSpot)s, form, stuff);
    }

    private static string? SecondName(ArmorSpot spot, ArmorForm form) => form switch
    {
        ArmorForm.Diving => spot switch
        {
            ArmorSpot.Helm => "Taucherhelm", ArmorSpot.Chest => "Taucheranzug", ArmorSpot.Shoulders => "Taucherbrustplatte", ArmorSpot.UpperArms => "Taucherärmel",
            ArmorSpot.Forearms => "Tauchermanschetten", ArmorSpot.Thighs => "Taucherhose", ArmorSpot.Knees => "Taucherkniepolster", _ => "Taucherstiefel",
        },
        ArmorForm.Titan => spot switch
        {
            ArmorSpot.Helm => "Titanhelm", ArmorSpot.Chest => "Titanpanzer", ArmorSpot.Shoulders => "Titanschultern", ArmorSpot.UpperArms => "Titanoberarme",
            ArmorSpot.Forearms => "Titanunterarme", ArmorSpot.Thighs => "Titanschenkel", ArmorSpot.Knees => "Titankniegelenke", _ => "Titanfedern",
        },
        _ => null,
    };

    private static Guard? SecondGuard(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.DiveRubber => new(0.62, 0.7, 2, 0.5, 0.5),
        ArmorStuff.Titanium => new(0.92, 1.8, 4, Beyond: 0.5),
        _ => null,
    };

    private static ushort SecondRepair(ArmorPartInfo part) => part.Stuff == ArmorStuff.Titanium ? LateIds.TitanSheet
        : part.Spot is ArmorSpot.Helm or ArmorSpot.Shoulders ? OreIds.CupronickelIngot : EpochIds.Rubber;

    // ---------------- Die eigenen Vorteile ----------------

    /// <summary>Im ganzen Taucheranzug reicht die Luft so viel länger; einzelne Teile zählen nach ihrem Anteil am Körper.</summary>
    public const double DivingBreath = 5;

    /// <summary>Ein ganzer Satz Titan nimmt einem Sturz so viel seiner Kraft.</summary>
    public const float TitanFall = 0.75f;

    /// <summary>
    /// Wie schnell der Träger unter Wasser Luft verbraucht (1 ohne Anzug). Ohne den Helm nützt der beste Anzug nichts.
    /// </summary>
    public static double BreathUse(IReadOnlyList<ItemStack> armor, ArmorBook? book)
    {
        var pieces = armor.Select(x => Of(x, book)).ToArray();
        if (!pieces.Any(parts => parts.Any(p => Info(p.Id) is { Form: ArmorForm.Diving, Spot: ArmorSpot.Helm } i && p.Data < i.Durability))) return 1;
        return 1 / (1 + (DivingBreath - 1) * CoverOf(pieces, ArmorForm.Diving));
    }

    /// <summary>Hält der Anzug dicht? Dafür müssen Brust, Beine und Helm sitzen.</summary>
    public static bool KeepsDry(IReadOnlyList<ItemStack> armor, ArmorBook? book) => CoverOf(armor.Select(x => Of(x, book)), ArmorForm.Diving) > 0.75f;

    /// <summary>Anteil, der vom Schaden eines Sturzes bleibt.</summary>
    public static float FallShare(IReadOnlyList<ItemStack> armor, ArmorBook? book) => 1 - TitanFall * CoverOf(armor.Select(x => Of(x, book)), ArmorForm.Titan);

    private static string? SecondAdvantage(ArmorStuff stuff) => stuff == ArmorStuff.DiveRubber
        ? $"Ganzer Satz: Die Luft reicht unter Wasser {DivingBreath:0}-mal so lange, und du bleibst trocken. Ohne den Helm wirkt er nicht"
        : $"Ganzer Satz: {TitanFall * 100:0} % weniger Schaden durch Stürze. Bremst fast nicht";

    internal static string SecondHelp(ArmorPartInfo part, string spot) => part.Form == ArmorForm.Diving
        ? $"Taucheranzug für die Stelle „{spot}“: Gummituch und Kupfernickel, kommt ohne Polster über die Kleidung. "
          + $"Im ganzen Satz reicht die Luft unter Wasser {DivingBreath:0}-mal so lange, und du bleibst trocken. Ohne den Helm wirkt er nicht"
        : $"Titanrüstung für die Stelle „{spot}“: braucht darunter nur das Polster und keine Kette. Schützt wie Stahl, wiegt aber kaum etwas. "
          + $"Die gefederten Gelenke nehmen Stürzen im ganzen Satz {TitanFall * 100:0} % ihrer Kraft";
}
