using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die übrigen Ziegelverbände (Vintage Story: brickcourse): Neben den drei großen aus <see cref="BrickCourses"/> gibt es sie versetzt und abgetreppt und alle
/// acht noch einmal im halb so hohen Kleinformat, je in den sieben Ziegelfarben. Klinker hat nur den Läuferverband.
/// </summary>
public static class BrickPatterns
{
    /// <summary>Wie die Ziegel liegen. „Off“ ist um einen halben Ziegel versetzt, „Left“ und „Right“ treppen sich je Schicht um einen Viertelziegel ab.</summary>
    public enum Lay : byte { Running, RunningOff, RunningLeft, RunningRight, Soldier, SoldierOff, Header, HeaderOff }

    public const int Lays = 8, Colours = 7, Bonds = 13;

    /// <summary>Farben in der Reihenfolge von <see cref="BrickCourses"/>, ohne den Klinker.</summary>
    private static readonly int[] ColourAt = [0, 1, 2, 3, 5, 6, 7];

    /// <summary>Die Muster in der Reihenfolge der Kennungen: erst fünf große, dann acht kleine.</summary>
    private static readonly (bool Small, Lay Lay)[] Kinds =
    [
        (false, Lay.RunningOff), (false, Lay.RunningLeft), (false, Lay.RunningRight), (false, Lay.SoldierOff), (false, Lay.HeaderOff),
        .. Enumerable.Range(0, Lays).Select(l => (true, (Lay)l)),
    ];

    private static readonly (string Key, string Name)[] LayNames =
    [
        ("running", "Läuferschicht"), ("running_off", "Läuferschicht versetzt"), ("running_left", "Läuferschicht links getreppt"), ("running_right", "Läuferschicht rechts getreppt"),
        ("soldier", "Grenadierschicht"), ("soldier_off", "Grenadierschicht versetzt"), ("header", "Kopfschicht"), ("header_off", "Kopfschicht versetzt"),
    ];

    private static readonly (string Key, string Name, string Stairs)[] ColourNames =
    [
        ("red", "rot", "roten"), ("cream", "cremefarben", "cremefarbenen"), ("gray", "grau", "grauen"), ("black", "schwarz", "schwarzen"), ("tan", "hellbraun", "hellbraunen"),
        ("orange", "orange", "orangen"), ("brown", "braun", "braunen"),
    ];

    public static IEnumerable<ushort> All => Enumerable.Range(HandIds.Course, Bonds * Colours).Select(i => (ushort)i);

    public static bool Is(ushort id) => id is >= HandIds.Course and < HandIds.Course + Bonds * Colours;

    public static int KindOf(ushort id) => (id - HandIds.Course) / Colours;

    public static bool IsSmall(ushort id) => Kinds[KindOf(id)].Small;

    public static Lay LayOf(ushort id) => Kinds[KindOf(id)].Lay;

    /// <summary>Farbe in der Zählung von <see cref="BrickCourses"/>.</summary>
    public static int ColourOf(ushort id) => ColourAt[(id - HandIds.Course) % Colours];

    /// <summary>Der Block zu Größe, Muster und Farbe (0 bis 6); die drei ersten großen stehen in <see cref="BrickCourses"/>.</summary>
    public static ushort Block(bool small, Lay lay, int colour)
    {
        int k = System.Array.IndexOf(Kinds, (small, lay));
        return k >= 0 ? (ushort)(HandIds.Course + k * Colours + colour)
            : BrickCourses.Block(ColourAt[colour], lay == Lay.Running ? BrickCourses.Running : lay == Lay.Soldier ? BrickCourses.Soldier : BrickCourses.Header);
    }

    public static IEnumerable<BlockDef> Blocks()
    {
        foreach (ushort id in All)
        {
            var (small, lay) = Kinds[KindOf(id)];
            var colour = ColourNames[(id - HandIds.Course) % Colours];
            int tile = HandcraftPack.Tile(HandcraftPack.TileCourse + id - HandIds.Course);
            yield return new BlockDef(id, $"brick_course_{(small ? "small_" : "")}{LayNames[(int)lay].Key}_{colour.Key}", $"{(small ? "Kleine " : "")}{LayNames[(int)lay].Name} ({colour.Name})",
                RenderKind.Opaque, true, 2.2f, id, tile, tile, tile) { Material = BlockMaterial.Stone }; // wie die großen (BuildBlocks)
        }
    }

    /// <summary>
    /// Baustoffe für Treppen und Halbblöcke (<see cref="Shapes"/>): je Farbe die große und die kleine Grenadierschicht, wie dort.
    /// </summary>
    public static IEnumerable<(ushort Block, string Name)> ShapeStuffs => Enumerable.Range(0, 2).SelectMany(small => Enumerable.Range(0, Colours)
        .Select(c => (Block(small == 1, Lay.Soldier, c), $"{(small == 1 ? "kleinen " : "")}{ColourNames[c].Stairs} Verblendziegeln")));

    /// <summary>Ziegel der Farbe (0 bis 6).</summary>
    private static ushort BrickOf(int colour) => ColourAt[colour] is 0 ? ItemIds.Brick : OreIds.ColoredBricks[ColourAt[colour] - 1];

    /// <summary>
    /// Wie dort: acht Ziegel um einen Mörtel geben vier große Läuferschichten (Klinker zwei), der Meißel macht mit Mörtel aus einem großen Block einen kleinen
    /// desselben Musters, versetzt wird eins zu eins, und die Verbände lassen sich ineinander umsetzen.
    /// </summary>
    public static IEnumerable<Recipe> Recipes(int no)
    {
        const ushort mortar = ItemIds.Mortar;
        for (int c = 0; c < Colours; c++)
        {
            ushort b = BrickOf(c);
            yield return new(no++, new ItemStack(Block(false, Lay.Running, c), 4), [b, b, b, b, mortar, b, b, b, b]) { Shape = "###/###/###", Exact = true };
            for (int size = 0; size < 2; size++)
            {
                bool small = size == 1;
                ushort Of(Lay lay) => Block(small, lay, c);
                foreach (var (from, to) in ((Lay, Lay)[])[(Lay.Running, Lay.RunningRight), (Lay.RunningRight, Lay.RunningOff), (Lay.RunningOff, Lay.RunningLeft), (Lay.RunningLeft, Lay.Running),
                             (Lay.Soldier, Lay.SoldierOff), (Lay.SoldierOff, Lay.Soldier), (Lay.Header, Lay.HeaderOff), (Lay.HeaderOff, Lay.Header)])
                    yield return new(no++, new ItemStack(Of(to), 1), [Of(from)]) { Shape = "#", Exact = true };
                if (!small) continue; // die großen setzt BuildItems um
                yield return new(no++, new ItemStack(Of(Lay.Soldier), 2), [Of(Lay.Running), Of(Lay.Running)]) { Shape = "#/#", Exact = true };
                foreach (var from in (Lay[])[Lay.Running, Lay.Soldier])
                    yield return new(no++, new ItemStack(Of(Lay.Header), 4), [Of(from), Of(from), Of(from), Of(from)]) { Shape = "##/##", Exact = true };
                foreach (var from in (Lay[])[Lay.Soldier, Lay.Header])
                    yield return new(no++, new ItemStack(Of(Lay.Running), 2), [Of(from), Of(from)]) { Shape = "##", Exact = true };
            }
            for (int lay = 0; lay < Lays; lay++)
                yield return new(no++, new ItemStack(Block(true, (Lay)lay, c), 1), [mortar, Block(false, (Lay)lay, c)], ToolKind.Chisel) { Shape = "T#/_#", Exact = true };
        }
        ushort k = OreIds.ClinkerBrick;
        yield return new(no, new ItemStack(BrickCourses.Block(BrickCourses.Clinker, BrickCourses.Running), 2), [k, k, k, k, mortar, k, k, k, k]) { Shape = "###/###/###", Exact = true };
    }

    /// <summary>Kurztext.</summary>
    public static string Help(ushort id) => (IsSmall(id) ? "Ziegel im Kleinformat, halb so hoch wie die großen: mit Meißel und Mörtel aus dem großen Verband desselben Musters. " : "") + (LayOf(id) switch
    {
        Lay.Running => "Liegende Ziegel, jede Schicht um einen halben Ziegel verschoben.",
        Lay.RunningOff => "Die Gegenstücke zur Läuferschicht: Die Fugen liegen dort, wo sie sonst nicht sind.",
        Lay.RunningLeft or Lay.RunningRight => "Jede Schicht rückt einen Viertelziegel weiter, die Fugen laufen als Treppe über die Wand.",
        Lay.Soldier => "Stehende Ziegel nebeneinander, gut für Sockel, Stürze und Ränder.",
        Lay.SoldierOff => "Stehende Ziegel, die obere Schicht um einen halben Ziegel verschoben.",
        Lay.Header => "Kurze Stirnseiten der Ziegel in geraden Reihen.",
        _ => "Kurze Stirnseiten der Ziegel, jede Reihe um einen halben Kopf verschoben.",
    });
}
