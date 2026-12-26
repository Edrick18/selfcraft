using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

// Schnitzen (Bogenbau): Bogenholz liegt wie ein Feuerstein am Boden, und mit dem Messer in der Hand nimmt man weg, was nicht zum Stab gehört. Die Holzart
// steckt in der Art des Werkstücks, damit sie ohne ein neues Feld gespeichert und gemeldet wird
public static partial class Workpieces
{
    /// <summary>So viele Späne nutzen das Messer einmal ab.</summary>
    public const int ChipsPerWear = 12;

    public static bool IsCarving(WorkKind k) => k is >= WorkKind.Carving and <= WorkKind.Carving + GunWood.Mask;

    /// <summary>Holzart des Stücks (<see cref="GunWood"/>), 0 = keine gemerkt.</summary>
    public static int WoodOf(WorkKind k) => IsCarving(k) ? k - WorkKind.Carving : 0;

    /// <summary>Wie <see cref="KindFor(ushort)"/>, beim Bogenholz mit seiner Holzart.</summary>
    public static WorkKind KindFor(ItemStack held) => KindFor(held.Id) is var kind && kind == WorkKind.Carving ? kind + (byte)GunWood.Of(held) : kind;

    /// <summary>Was beim Schnitzen herauskommt oder zurückfällt, trägt die Holzart des Stücks; alles andere bleibt, wie es ist.</summary>
    public static ItemStack WithWood(ItemStack made, WorkKind kind) => WoodOf(kind) is > 0 and var wood && GunWood.Carries(made.Id) ? GunWood.With(made, wood) : made;

    /// <summary>Die drei Vorlagen und wie viel Bogenholz sie kosten: Der Langstab braucht zwei Stücke hintereinander.</summary>
    private static readonly (ushort Stave, int Cost)[] Staves = [(ItemIds.ShapedStave, 1), (ItemIds.GreenFlatStave, 1), (ItemIds.GreenLongStave, 2)];

    /// <summary>Gehört der Würfel zum fertigen Stab? Der Bogenstab ist schlank und leicht gebogen, der Breitstab breit, der Langstab liegt schräg im Feld.</summary>
    public static bool StaveCell(ushort stave, int x, int y)
    {
        double t = System.Math.Abs(y - 7.5) / 7.5; // 0 am Griff, 1 an den Enden
        switch (stave)
        {
            case ItemIds.ShapedStave:
                int at = 6 + (int)System.Math.Round(3 * t * t);
                return x == at || x == at + 1 && t < 0.95; // nur der letzte Würfel ist schmal, sonst hinge die Spitze über Eck
            case ItemIds.GreenFlatStave:
                return t < 0.2 ? x is 7 or 8 : t < 0.8 ? x is >= 6 and <= 9 : x is 7 or 8;
            case ItemIds.GreenLongStave:
                int off = x + y - 15;
                return off == 0 || off == 1 && x > 0 && y > 0;
            default:
                return false;
        }
    }

    /// <summary>Das gespaltene Scheit davor: ein kantiges Stück um den Stab.</summary>
    private static bool BlankCell(ushort stave, int x, int y) => stave == ItemIds.GreenLongStave ? x + y is >= 12 and <= 19 : x is >= 4 and <= 11;
}
