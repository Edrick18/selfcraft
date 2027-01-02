using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Woraus ein Mosaikstein ist: danach richten sich Glanz und Körnung.</summary>
public enum MosaicStuff : byte { Ceramic, Glaze, Glass, Stone }

/// <summary>Eine Sorte Mosaiksteine.</summary>
public sealed record MosaicStone(string Key, string Name, MosaicStuff Stuff, (byte R, byte G, byte B) Rgb);

/// <summary>
/// Mosaik: Bilder aus 16 × 16 kleinen Steinen auf einer Seite eines Blocks, selbst gelegt. Es ist eine Auflage wie Moos und Malerei (<see cref="Overlays"/>): dieselben Blöcke tragen
/// es, es folgt Treppen und Halbblöcken, und der Block darunter bleibt. Der Eintrag der Seite trägt das Bild <see cref="Image"/>; welcher Stein wo liegt, hängt hinten am Feld
/// der sechs Auflagen: je Mosaikseite <see cref="Words"/> Wörter zu zwei Steinen, zeilenweise von links oben, in der Reihenfolge der Seiten. 0 heißt: hier liegt keiner.
///
/// <para>Gezeichnet wird auf der Fläche, die der Block ohnehin hat (<see cref="Meshing.MosaicShelf"/>): Ein Mosaik macht das Netz nicht größer.</para>
/// </summary>
public static class Mosaics
{
    /// <summary>Bildnummer des Eintrags in <see cref="Overlays"/>: die letzte, die hineinpasst.</summary>
    public const int Image = 1023;

    public const int Side = 16, Cells = Side * Side, Words = Cells / 2;

    /// <summary>So viele Steine einer Farbe gibt ein Gegenstand her; angefangene zählen ganz.</summary>
    public const int StonesPerItem = 64;

    /// <summary>Die zehn Töne, die zehn Glasuren, acht Farben Glas, zehn Gesteine.</summary>
    public const int Glazes = 10, Glasses = 8, Rocks = 10, FirstGlaze = Clays.Hues + 1, FirstGlass = FirstGlaze + Glazes, FirstRock = FirstGlass + Glasses, Colors = FirstRock + Rocks - 1;

    /// <summary>Die Sorten, gezählt ab 1. Die Nummern stecken in Spielständen: nie umstellen.</summary>
    public static readonly MosaicStone[] Stones = Build();

    public static MosaicStone Of(int color) => Stones[color - 1];

    /// <summary>Als Muster der Auflagen, für Namen und Regeln.</summary>
    public static readonly OverlayLook Look = new(Image, "mosaic", "Mosaik", OverlayGroup.Mosaic, Image, 1, 1, 1, false);

    private static MosaicStone[] Build()
    {
        (byte, byte, byte)[] glaze = [(190, 138, 66), (212, 204, 186), (140, 180, 150), (74, 126, 104), (128, 96, 70), (108, 134, 68), (180, 142, 68), (160, 130, 114), (198, 210, 214), (66, 38, 28)];
        (string Key, string Name, byte R, byte G, byte B)[] glass =
        [
            ("white", "weiß", 216, 228, 226), ("red", "rot", 176, 36, 38), ("blue", "blau", 34, 78, 172), ("yellow", "gelb", 232, 184, 44), ("green", "grün", 40, 132, 74),
            ("orange", "orange", 226, 112, 30), ("purple", "violett", 110, 54, 146), ("brown", "braun", 120, 70, 34),
        ];
        (string Key, string Name, byte R, byte G, byte B)[] rock =
        [
            ("marble", "Marmor", 226, 224, 220), ("limestone", "Kalkstein", 200, 190, 164), ("sandstone", "Sandstein", 196, 164, 112), ("granite", "Granit", 158, 130, 120), ("andesite", "Andesit", 128, 128, 130),
            ("slate", "Schiefer", 78, 84, 94), ("basalt", "Basalt", 52, 52, 56), ("claystone", "Tonstein", 150, 104, 80), ("red_marble", "Roter Marmor", 142, 60, 52), ("green_marble", "Grüner Marmor", 70, 108, 84),
        ];
        return
        [
            .. Clays.Colors.Select((c, i) => new MosaicStone("clay_" + c.Key, i == 0 ? "Keramik" : $"Keramik {c.Name}", MosaicStuff.Ceramic, ((byte)c.Rgb.R, (byte)c.Rgb.G, (byte)c.Rgb.B))),
            .. Clays.PotGlazes.Select((c, i) => new MosaicStone("glaze_" + c.Key, $"Glasur {c.Name}", MosaicStuff.Glaze, glaze[i])),
            .. glass.Select(c => new MosaicStone("glass_" + c.Key, $"Glas {c.Name}", MosaicStuff.Glass, (c.R, c.G, c.B))),
            .. rock.Select(c => new MosaicStone("rock_" + c.Key, c.Name, MosaicStuff.Stone, (c.R, c.G, c.B))),
        ];
    }

    // ---------------- Bild ----------------

    public static bool Is(ushort entry) => Overlays.ImageOf(entry) == Image;

    public static ushort Entry(int turn) => Overlays.Entry(Image, turn);

    /// <summary>Liegt wenigstens ein Stein, und gibt es jede Sorte?</summary>
    public static bool Valid(ReadOnlySpan<byte> picture)
    {
        if (picture.Length != Cells) return false;
        bool any = false;
        foreach (byte c in picture)
        {
            if (c > Colors) return false;
            any |= c != 0;
        }
        return any;
    }

    /// <summary>Was ein Bild kostet und beim Abnehmen zurückgibt: je Sorte die Gegenstände.</summary>
    public static SortedDictionary<int, int> Bill(ReadOnlySpan<byte> picture)
    {
        var bill = new SortedDictionary<int, int>();
        foreach (byte c in picture)
            if (c != 0) bill[c] = bill.GetValueOrDefault(c) + 1;
        foreach (int c in bill.Keys.ToList()) bill[c] = (bill[c] + StonesPerItem - 1) / StonesPerItem;
        return bill;
    }

    /// <summary>Eine Vierteldrehung im Uhrzeigersinn.</summary>
    public static byte[] Turned(ReadOnlySpan<byte> picture)
    {
        var to = new byte[Cells];
        for (int y = 0; y < Side; y++)
        for (int x = 0; x < Side; x++)
            to[x * Side + Side - 1 - y] = picture[y * Side + x];
        return to;
    }

    /// <summary>Links und rechts vertauscht.</summary>
    public static byte[] Mirrored(ReadOnlySpan<byte> picture)
    {
        var to = new byte[Cells];
        for (int y = 0; y < Side; y++)
        for (int x = 0; x < Side; x++)
            to[y * Side + Side - 1 - x] = picture[y * Side + x];
        return to;
    }

    // ---------------- Im Feld der sechs Auflagen ----------------

    /// <summary>So lang muss das Feld dieser sechs Auflagen sein.</summary>
    public static int LengthOf(ReadOnlySpan<ushort> sides)
    {
        int n = Overlays.Faces;
        for (int f = 0; f < Overlays.Faces; f++) if (Is(sides[f])) n += Words;
        return n;
    }

    private static int Offset(ReadOnlySpan<ushort> sides, int face)
    {
        int at = Overlays.Faces;
        for (int f = 0; f < face; f++) if (Is(sides[f])) at += Words;
        return at;
    }

    /// <summary>Das Bild dieser Seite; null, wenn dort kein Mosaik liegt.</summary>
    public static byte[]? PictureAt(ReadOnlySpan<ushort> sides, int face)
    {
        if (sides.IsEmpty || !Is(sides[face])) return null; // leer: dort lag noch nie etwas
        int at = Offset(sides, face);
        if (at + Words > sides.Length) return null;
        var picture = new byte[Cells];
        for (int i = 0; i < Words; i++) (picture[i * 2], picture[i * 2 + 1]) = ((byte)sides[at + i], (byte)(sides[at + i] >> 8));
        return picture;
    }

    /// <summary>Setzt je Seite einen Eintrag und, wo es ein Mosaik ist, sein Bild zu einem Feld zusammen.</summary>
    public static ushort[] Join(Func<int, (ushort Entry, byte[]? Picture)> side)
    {
        var parts = Enumerable.Range(0, Overlays.Faces).Select(side).Select(p => Is(p.Entry) && p.Picture is not { Length: Cells } ? default : p).ToArray();
        var all = new ushort[Overlays.Faces + Words * parts.Count(p => Is(p.Entry))];
        int at = Overlays.Faces;
        for (int f = 0; f < parts.Length; f++)
        {
            all[f] = parts[f].Entry;
            if (!Is(parts[f].Entry)) continue;
            var picture = parts[f].Picture!;
            for (int i = 0; i < Words; i++) all[at++] = (ushort)(picture[i * 2] | picture[i * 2 + 1] << 8);
        }
        return all;
    }

    /// <summary>Dasselbe Feld mit einer anderen Auflage auf dieser Seite; null heißt, dort lag noch nichts.</summary>
    public static ushort[] With(ushort[]? sides, int face, ushort entry, byte[]? picture = null) =>
        Join(f => f == face ? (entry, picture) : sides is null ? default : (sides[f], PictureAt(sides, f)));

    /// <summary>Behält nur die Einträge, die <paramref name="keep"/> will, samt ihren Bildern.</summary>
    public static ushort[] Where(ushort[] sides, Func<ushort, bool> keep) => Join(f => sides[f] != 0 && keep(sides[f]) ? (sides[f], PictureAt(sides, f)) : default);

    /// <summary>Stimmt die Länge, gibt es jeden Eintrag, und ist jedes Bild eines? Für alles, was von außen kommt.</summary>
    public static bool Sound(ushort[] sides)
    {
        if (sides.Length < Overlays.Faces || sides.Length != LengthOf(sides)) return false;
        for (int f = 0; f < Overlays.Faces; f++)
            if (sides[f] != 0 && (!Overlays.IsEntry(sides[f]) || Is(sides[f]) && !Valid(PictureAt(sides, f)))) return false;
        return true;
    }
}
