using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Güten für die Erze, die bisher keine hatten (wie in Vintage Story): Zinkblende, Wismutglanz, Chromerz, Quarz mit Silber, silberhaltiger Bleiglanz,
/// Nickel-, Ilmenit- und Rhodochrositerz. Die mittlere Güte bleibt der alte Block, die anderen liegen ab <see cref="OreIds.Graded0"/>, je Erz drei
/// Kennungen (arm, reich, ergiebig). Silberhaltigen Bleiglanz gibt es wie dort nur arm und mittel.
/// </summary>
public static class GradedOres
{
    /// <summary>Die Erze in mittlerer Güte; vorn die drei, die einen Klumpen geben. Nur hinten anfügen.</summary>
    public static readonly ushort[] Medium =
    [
        Minerals.ZincOre, Minerals.BismuthOre, Minerals.ChromiteOre, OreIds.SilverQuartz, OreIds.SilverGalena, OreIds.NickelOre, OreIds.IlmeniteOre,
        OreIds.RhodochrositeOre,
    ];

    /// <summary>Die ersten so vielen in <see cref="Medium"/> geben Klumpen.</summary>
    public const int Lumped = 3;

    private static readonly OreGrade[] Others = [OreGrade.Poor, OreGrade.Rich, OreGrade.Bountiful];

    public const ushort First = OreIds.Graded0;

    /// <summary>Erste Kennung hinter der letzten Güte (acht Erze zu je drei).</summary>
    public const ushort End = First + 8 * 3;

    private static readonly string[][] Names =
    [
        ["Arme Zinkblende (im Gestein)", "Reiche Zinkblende (im Gestein)", "Ergiebige Zinkblende (im Gestein)"],
        ["Armer Wismutglanz (im Gestein)", "Reicher Wismutglanz (im Gestein)", "Ergiebiger Wismutglanz (im Gestein)"],
        ["Armes Chromerz", "Reiches Chromerz", "Ergiebiges Chromerz"],
        ["Armer Quarz mit Silber", "Reicher Quarz mit Silber", "Ergiebiger Quarz mit Silber"],
        ["Armer silberhaltiger Bleiglanz", "", ""],
        ["Armes Nickelerz", "Reiches Nickelerz", "Ergiebiges Nickelerz"],
        ["Armes Ilmeniterz", "Reiches Ilmeniterz", "Ergiebiges Ilmeniterz"],
        ["Armes Rhodochrositgestein", "Reiches Rhodochrositgestein", "Ergiebiges Rhodochrositgestein"],
    ];

    /// <summary>Platz der Güte unter den drei neuen Kennungen eines Erzes.</summary>
    public static int Slot(OreGrade grade) => System.Array.IndexOf(Others, grade);

    public static OreGrade OfSlot(int slot) => Others[slot];

    private static bool Exists(int at, OreGrade grade) => Medium[at] != OreIds.SilverGalena || grade <= OreGrade.Medium;

    /// <summary>Dieses Erz (mittlere Kennung) in der Güte; was es nicht in Güten gibt, bleibt.</summary>
    public static ushort Block(ushort medium, OreGrade grade)
    {
        int at = System.Array.IndexOf(Medium, medium);
        return at < 0 || grade == OreGrade.Medium || !Exists(at, grade) ? medium : (ushort)(First + at * 3 + Slot(grade));
    }

    /// <summary>Welches Erz und welche Güte, oder null.</summary>
    public static (ushort Medium, OreGrade Grade)? Of(ushort block)
    {
        if (block is >= First and < End)
        {
            int at = (block - First) / 3;
            var grade = Others[(block - First) % 3];
            return Exists(at, grade) ? (Medium[at], grade) : null;
        }
        return System.Array.IndexOf(Medium, block) >= 0 ? (block, OreGrade.Medium) : null;
    }

    /// <summary>Der Block in mittlerer Güte; alles andere bleibt, was es ist.</summary>
    public static ushort BaseOf(ushort block) => block is >= First and < End ? Medium[(block - First) / 3] : block;

    /// <summary>Alle neuen Blöcke (ohne die mittleren).</summary>
    public static IEnumerable<ushort> All => Enumerable.Range(First, End - First).Select(i => (ushort)i).Where(i => Of(i) is not null);

    public static string Name(ushort graded) => Names[(graded - First) / 3][(graded - First) % 3];

    /// <summary>Brocken aus einem Erzstück (Vintage Story: 3, 4, 5 oder 7; Silber im Quarz 2 bis 5).</summary>
    public static int Nuggets(ushort medium, OreGrade grade) => medium == OreIds.SilverQuartz
        ? 2 + (int)grade
        : grade switch { OreGrade.Poor => 3, OreGrade.Medium => 4, OreGrade.Rich => 5, _ => 7 };
}
