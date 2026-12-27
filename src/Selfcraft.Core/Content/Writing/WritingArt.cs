using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Eigene Bilder des Pakets Writing, 32 × 32.</summary>
public static class WritingArt
{
    public const int Parchment = 0, Pulp = 1, SieveWood = 2, SieveMesh = 3, Clay = 4, Ink = 5, Feather = 6, Edges = 7, Cover0 = 8, Post = Cover0 + 10, Board = Post + 1;

    public const int Count = Board + 1;

    /// <summary>Deckelfarbe: ungefärbtes Leder, sonst der Farbstoff.</summary>
    public static (byte R, byte G, byte B) CoverColor(Dye? dye) => dye is { } d ? Dyes.Rgb(d) : ((byte)122, (byte)82, (byte)50);

    /// <summary>Kachel des Einbands: 0 ungefärbt, dann in der Reihe von <see cref="WritingIds.CoverDyes"/>.</summary>
    public static int Cover(ushort book) => Cover0 + (book - WritingIds.Book);

    private static int Noise(int x, int y, int seed) => (int)((uint)(x * 73856093 ^ y * 19349663 ^ (seed + 7) * 83492791) >> 6) % 15 - 7;

    private static (byte, byte, byte, byte) Tone(int r, int g, int b, int add) =>
        ((byte)System.Math.Clamp(r + add, 0, 255), (byte)System.Math.Clamp(g + add, 0, 255), (byte)System.Math.Clamp(b + add, 0, 255), 255);

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        int n = Noise(x, y, index);
        if (index >= Cover0 && index < Post)
        {
            int cover = index - Cover0;
            var (r, g, b) = CoverColor(cover == 0 ? null : WritingIds.CoverDyes[cover - 1]);
            bool rim = x is 0 or 1 or 30 or 31 || y is 0 or 1 or 30 or 31;
            bool frame = (x is 4 or 27 && y is >= 4 and <= 27) || (y is 4 or 27 && x is >= 4 and <= 27);
            bool corner = x is <= 3 or >= 28 && y is <= 3 or >= 28;
            if (corner) return Tone(178, 146, 78, n);          // Messingecken
            return Tone(r, g, b, n + (rim ? -26 : frame ? -18 : 0) + (Noise(x / 3, y / 3, 3) >> 1));
        }
        switch (index)
        {
            case Parchment:
            {
                int blot = Noise(x / 5, y / 5, 11) * 2 + Noise(x / 2, y / 2, 4);
                bool fibre = Noise(x, y / 4, 19) > 5;
                return Tone(222, 204, 160, blot / 2 + n / 2 + (fibre ? -9 : 0));
            }
            case Pulp:
            {
                bool strand = (x + y * 2 + Noise(x / 3, y / 3, 2)) % 7 == 0;
                return Tone(176, 170, 130, Noise(x / 2, y / 2, 5) * 2 + (strand ? 26 : n / 2));
            }
            case SieveWood:
                return Tone(146, 104, 62, (y % 6 == 0 ? -14 : 0) + n);
            case SieveMesh:
                // Die Löcher sind durchsichtig, tragen aber die Farbe von Leinen im Schatten: Das Symbol im Fach kennt keine Durchsicht
                return x % 4 == 0 || y % 4 == 0 ? Tone(204, 190, 150, n + (x % 4 == 0 && y % 4 == 0 ? -20 : 0)) : ((byte)150, (byte)136, (byte)104, (byte)0);
            case Clay:
                return Tone(150, 90, 62, n + (y is < 3 ? 14 : 0));
            case Ink:
                return Tone(22, 20, 30, n / 2 + (x + y is > 10 and < 16 && x < 14 ? 36 : 0));
            case Feather:
            {
                int off = System.Math.Abs(x - 16);
                if (off <= 1) return Tone(166, 152, 128, n);           // Kiel
                return Tone(226, 224, 218, ((x > 16 ? x + y : y - x) % 4 == 0 ? -34 : 0) + n);
            }
            case Edges:
                return Tone(232, 222, 190, (y % 3 == 0 ? -30 : 0) + n / 2);
            case Post:
                return Tone(120, 88, 54, (x % 5 == 0 ? -18 : 0) + Noise(x, y / 6, 8) * 2);
            default: // Brett des Wegweisers: hell, mit dunklem Rand, damit sich die Schrift abhebt
            {
                bool rim = y is 0 or 1 or 30 or 31;
                return Tone(182, 142, 92, rim ? -48 : (y % 11 == 5 ? -14 : 0) + Noise(x / 7, y, 6) + n / 2);
            }
        }
    }
}
