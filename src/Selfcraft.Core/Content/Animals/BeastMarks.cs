namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Was man einem Tier außer Rasse und Stimmung ansieht. Steht in den oberen Bits von <c>EntitySpawnMsg.Look</c> (über <see cref="Net.BeastLook"/>) und kommt
/// einzeln als <see cref="BeastMarksMsg"/>, wenn es sich ändert. 0 ist ein gesundes, wildes Tier mit fertigem Geweih.
/// </summary>
public static class BeastMarks
{
    private const int Shift = 16, AntlerBits = 7;

    /// <summary>Verletzt; lässt sich anfassen (streicheln, verbinden); zusammengebrochen.</summary>
    public const int Hurt = 8, Tame = 16, Down = 32;

    /// <summary>Ein Schaf im dichten Wollkleid (<see cref="Wool.Fleece.Woolly"/>); wie lang es ist, steht an der Stelle des Geweihs.</summary>
    private const int Woolly = 64;

    public static int Of(int look) => look >> Shift & 0xFF;

    /// <summary>In das Feld der Nachricht, über Rasse und Stimmung.</summary>
    public static int Pack(int marks) => marks << Shift;

    /// <summary>Wie weit das Geweih ist (<see cref="AntlerGrowth"/>); übertragen als „so viel fehlt“, damit 0 das fertige ist.</summary>
    public static byte Antlers(int marks) => (byte)(AntlerGrowth.Full - System.Math.Min(marks & AntlerBits, AntlerGrowth.Full) | ((marks & Woolly) != 0 ? Wool.Fleece.Woolly : 0));

    public static int With(byte antlers) => AntlerGrowth.Full - System.Math.Min(antlers & AntlerBits, AntlerGrowth.Full) | ((antlers & Wool.Fleece.Woolly) != 0 ? Woolly : 0);

    /// <summary>Braucht es ein Heilmittel und lässt es einen heran?</summary>
    public static bool Treatable(int marks) => (marks & Hurt) != 0 && (marks & (Tame | Down)) != 0;
}
