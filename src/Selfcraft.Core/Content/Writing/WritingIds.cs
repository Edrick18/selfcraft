using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Writing (13): Sieb, Leinenbrei, Pergament, Tinte und Feder, Bücher und Wegweiser. Gegenstände ab 22600, Blöcke ab 17600.
/// </summary>
public static class WritingIds
{
    public const int FirstItem = 22600, FirstBlock = 17600;

    public const ushort Sieve = FirstItem, Pulp = FirstItem + 1, Parchment = FirstItem + 2, InkAndQuill = FirstItem + 3;

    /// <summary>Das Buch aus Leder in seiner natürlichen Farbe; die gefärbten folgen direkt dahinter.</summary>
    public const ushort Book = FirstItem + 4;

    /// <summary>Die gefärbten Einbände (Braun ist das Leder selbst).</summary>
    public static readonly Dye[] CoverDyes = [Dye.White, Dye.Red, Dye.Blue, Dye.Yellow, Dye.Green, Dye.Orange, Dye.Purple, Dye.Black, Dye.Gray];

    public static readonly ushort[] Books = [.. Enumerable.Range(0, CoverDyes.Length + 1).Select(i => (ushort)(Book + i))];

    public static ushort BookOf(Dye dye) => Array.IndexOf(CoverDyes, dye) is >= 0 and var i ? (ushort)(Book + 1 + i) : Book;

    /// <summary>Null beim ungefärbten Buch.</summary>
    public static Dye? CoverOf(ushort id) => id > Book && id <= Book + CoverDyes.Length ? CoverDyes[id - Book - 1] : null;

    public static bool IsBook(ushort id) => id >= Book && id <= Book + CoverDyes.Length;

    /// <summary>Worauf man schreibt: Pergament und Bücher.</summary>
    public static bool IsWritable(ushort id) => id == Parchment || IsBook(id);

    public static int PageLimit(ushort id) => id == Parchment ? WritingText.ParchmentPages : WritingText.BookPages;

    /// <summary>Werkzeugart des Siebs (ToolKinds 112 bis 115).</summary>
    public const ToolKind SieveKind = (ToolKind)112;

    // ---------------- Wegweiser ----------------

    /// <summary>Der Wegweiser als Gegenstand (beim Setzen wird daraus der untere und der obere Teil).</summary>
    public const ushort Signpost = FirstBlock;

    /// <summary>Untere Hälfte, je eine Kennung für jede Kombination der schrägen Bretter (Nordost, Südost, Südwest, Nordwest).</summary>
    public const ushort SignpostFoot = FirstBlock + 1;

    /// <summary>Obere Hälfte, je eine Kennung für jede Kombination der geraden Bretter (Nord, Ost, Süd, West).</summary>
    public const ushort SignpostTop = FirstBlock + 17;

    /// <summary>Acht Richtungen ab Norden im Uhrzeigersinn: gerade Zahlen sind Nord, Ost, Süd, West.</summary>
    public const int Directions = 8;

    public static readonly string[] DirectionNames = ["Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten"];

    public static bool IsSignpost(ushort id) => id >= Signpost && id < SignpostTop + 16;

    public static bool IsFoot(ushort id) => id >= SignpostFoot && id < SignpostTop;

    public static bool IsTop(ushort id) => id >= SignpostTop && id < SignpostTop + 16;

    /// <summary>Maske der schrägen Bretter (Bit 0 Nordost … Bit 3 Nordwest) aus den Texten.</summary>
    public static int DiagonalMask(IReadOnlyList<string> texts) => Mask(texts, 1);

    /// <summary>Maske der geraden Bretter (Bit 0 Nord … Bit 3 West).</summary>
    public static int CardinalMask(IReadOnlyList<string> texts) => Mask(texts, 0);

    private static int Mask(IReadOnlyList<string> texts, int first)
    {
        int mask = 0;
        for (int i = 0; i < 4; i++)
            if (2 * i + first < texts.Count && texts[2 * i + first].Length > 0) mask |= 1 << i;
        return mask;
    }

    // ---------------- Pigmente ----------------

    /// <summary>Nummer der Schriftfarbe: 0 Holzkohle, 1 bis 10 die Farbpulver; −1: kein Pigment.</summary>
    public static int Pigment(ushort id)
    {
        if (id == ItemIds.Charcoal) return 0;
        foreach (var d in Dyes.All)
            if (ItemIds.DyeOf(d) == id) return 1 + (int)d;
        return -1;
    }

    public static bool IsPigment(ushort id) => Pigment(id) >= 0;

    /// <summary>Farbe der Schrift auf einem Brett.</summary>
    public static (byte R, byte G, byte B) PigmentColor(int pigment)
    {
        if (pigment <= 0 || pigment > Dyes.Count) return (25, 24, 22);
        var (r, g, b) = Dyes.Rgb((Dye)(pigment - 1));
        return (Dye)(pigment - 1) == Dye.White ? (r, g, b) : ((byte)(r * 0.7), (byte)(g * 0.7), (byte)(b * 0.7));
    }

    /// <summary>So oft geht ein Stück Pigment beim Beschriften eines Wegweisers verloren.</summary>
    public const double PigmentUsed = 0.15;
}
