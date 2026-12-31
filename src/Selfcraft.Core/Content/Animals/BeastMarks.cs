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

    public static int Of(int look) => look >> Shift & 0xFF;

    /// <summary>In das Feld der Nachricht, über Rasse und Stimmung.</summary>
    public static int Pack(int marks) => marks << Shift;

    /// <summary>Wie weit das Geweih ist (<see cref="AntlerGrowth"/>); übertragen als „so viel fehlt“, damit 0 das fertige ist.</summary>
    public static byte Antlers(int marks) => (byte)(AntlerGrowth.Full - System.Math.Min(marks & AntlerBits, AntlerGrowth.Full));

    public static int With(byte antlers) => AntlerGrowth.Full - System.Math.Min(antlers, AntlerGrowth.Full);

    /// <summary>Braucht es ein Heilmittel und lässt es einen heran?</summary>
    public static bool Treatable(int marks) => (marks & Hurt) != 0 && (marks & (Tame | Down)) != 0;
}
