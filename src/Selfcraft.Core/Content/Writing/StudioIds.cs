using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Geräte zum Fotografieren und Drucken. Die Reihenfolge ist die von <see cref="StudioIds.Kinds"/>.</summary>
public enum StudioPart : byte { PlateCamera, DarkTable, ScrewPress, RapidPress }

/// <param name="Demand">Kraft, die es an der Welle braucht; 0: Es geht von Hand.</param>
public sealed record StudioKind(StudioPart Part, string Key, string Name, int Wide, int High, int Demand)
{
    public ushort First { get; init; }
    public int Cells => Wide * High;
}

/// <summary>Was eine Kennung sagt: Gerät, Spalte und Reihe des Felds, Richtung (0 bis 3, dorthin zeigt die Rückseite, bei der Kamera das Objektiv).</summary>
public readonly record struct StudioSpot(StudioKind Kind, int Col, int Row, int Facing)
{
    public bool IsMain => Col == 0 && Row == 0;
}

/// <summary>Ein Stück an der Wand: so viele Blöcke breit und hoch, und wie groß darin das Blatt liegt (Pixel über das ganze Stück, von unten links).</summary>
public readonly record struct WallShape(int Wide, int High, float X0, float Y0, float X1, float Y1)
{
    public bool Upright => Y1 - Y0 > X1 - X0;
}

/// <summary>
/// Kennungen fürs Fotografieren und Drucken im Paket Writing: Blöcke 17700 bis 17799, Gegenstände 22700 bis 22799, Rezepte 12700 bis 12799. Sie stecken in
/// Spielständen: nie umnummerieren, neue Stücke nur hinten anfügen.
/// </summary>
public static class StudioIds
{
    public const ushort FirstItem = 22700, EndItem = 22800, First = 17700, End = 17800;
    public const int FirstRecipe = 12700, FirstProbe = 11550;

    // ---------------- Gegenstände ----------------

    public const ushort SilverSalt = FirstItem, Plate = FirstItem + 1, Exposed = FirstItem + 2, Negative = FirstItem + 3, Developer = FirstItem + 4, Fixer = FirstItem + 5,
        PhotoPaper = FirstItem + 6, Photo = FirstItem + 7, InstantCamera = FirstItem + 8, InstantFilm = FirstItem + 9, Album = FirstItem + 10, WoodBlock = FirstItem + 11,
        Woodcut = FirstItem + 12, PrintInk = FirstItem + 13, Type = FirstItem + 14, Print = FirstItem + 15, Leaflet = FirstItem + 16, PosterPaper = FirstItem + 17,
        Poster = FirstItem + 18, TextPoster = FirstItem + 19, Map = FirstItem + 20, Varnish = FirstItem + 21;

    private const ushort LastItem = Varnish;

    public static bool IsItem(ushort id) => id is >= FirstItem and <= LastItem;

    /// <summary>Trägt im <see cref="ItemStack.Extra"/> die Nummer eines Bilds (<see cref="PictureStore"/>).</summary>
    public static bool HasPicture(ushort id) => id is Exposed or Negative or Photo or Woodcut or Print or Poster or Map;

    /// <summary>Trägt die Nummer eines signierten Textes (<see cref="BookStore"/>).</summary>
    public static bool HasText(ushort id) => id is Leaflet or TextPoster;

    /// <summary>Lässt sich ansehen: mit der rechten Taste groß vor Augen.</summary>
    public static bool IsViewable(ushort id) => id is Negative or Photo or Woodcut or Print or Poster or Map;

    /// <summary>Was seine Farbe in <see cref="ItemStack.Hue"/> trägt: 0 Schwarz, sonst der Farbstoff um eins erhöht.</summary>
    public static bool IsColoured(ushort id) => id is PrintInk or Print or Leaflet or Poster or TextPoster;

    /// <summary>Passt ins Album.</summary>
    public static bool FitsAlbum(ushort id) => id is Photo or Print or Map;

    /// <summary>So viele Bilder macht eine Sofortbildkamera mit einer Packung Film.</summary>
    public const int FilmShots = 10;

    /// <summary>Druckfarbe als Farbton.</summary>
    public static (byte R, byte G, byte B) InkColor(byte hue)
    {
        if (hue is 0 or > Dyes.Count || (Dye)(hue - 1) == Dye.Black) return (26, 24, 28);
        var (r, g, b) = Dyes.Rgb((Dye)(hue - 1));
        return ((byte)(r * 0.82f), (byte)(g * 0.82f), (byte)(b * 0.82f)); // satt, damit es auf hellem Papier zu lesen ist
    }

    // ---------------- Geräte ----------------

    public static readonly StudioKind[] Kinds = Number(
    [
        new(StudioPart.PlateCamera, "plate_camera", "Plattenkamera", 1, 2, 0),
        new(StudioPart.DarkTable, "dark_table", "Dunkelkammertisch", 2, 1, 0),
        new(StudioPart.ScrewPress, "screw_press", "Spindelpresse", 1, 2, 0),
        new(StudioPart.RapidPress, "rapid_press", "Schnellpresse", 2, 2, 6),
    ]);

    private static StudioKind[] Number(StudioKind[] all)
    {
        int at = First;
        for (int i = 0; i < all.Length; i++)
        {
            if ((int)all[i].Part != i) throw new InvalidOperationException($"{all[i].Part} steht an Stelle {i}");
            all[i] = all[i] with { First = (ushort)at };
            at += all[i].Cells * 4;
        }
        if (at != Frames) throw new InvalidOperationException($"die Geräte enden bei {at}, die Rahmen beginnen bei {Frames}");
        return all;
    }

    /// <summary>Ein Gerät (jedes seiner Felder).</summary>
    public static bool IsWorks(ushort id) => id is >= First and < Frames;

    public static bool IsWorks(ushort id, StudioPart part) => IsWorks(id) && Of(id).Kind.Part == part;

    public static StudioKind Kind(StudioPart part) => Kinds[(int)part];

    public static ushort Item(StudioPart part) => Kind(part).First;

    public static StudioSpot Of(ushort id)
    {
        int k = Kinds.Length - 1;
        while (id < Kinds[k].First) k--;
        int n = id - Kinds[k].First, cell = n / 4;
        return new(Kinds[k], cell % Kinds[k].Wide, cell / Kinds[k].Wide, n & 3);
    }

    public static ushort Make(StudioKind k, int col, int row, int facing) => (ushort)(k.First + (row * k.Wide + col) * 4 + (facing & 3));

    /// <summary>Um so viel liegt eine Spalte weiter rechts, von vorn gesehen.</summary>
    public static (int X, int Z) Right(int facing) => (facing & 3) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };

    /// <summary>Das Feld unten links eines Geräts.</summary>
    public static BlockPos Main(BlockPos pos, ushort id)
    {
        var s = Of(id);
        var (x, z) = Right(s.Facing);
        return pos.Offset(-x * s.Col, -s.Row, -z * s.Col);
    }

    /// <summary>Alle Felder des Geräts, von dem dieses hier eines ist.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Group(BlockPos pos, ushort id)
    {
        var s = Of(id);
        var main = Main(pos, id);
        var (x, z) = Right(s.Facing);
        for (int row = 0; row < s.Kind.High; row++)
            for (int col = 0; col < s.Kind.Wide; col++)
                yield return (main.Offset(x * col, row, z * col), Make(s.Kind, col, row, s.Facing));
    }

    public static bool IsMain(ushort id) => IsWorks(id) ? Of(id).IsMain : IsWallMain(id);

    // ---------------- An der Wand: Rahmen und angeheftete Blätter ----------------

    public const ushort Frames = First + 40, Sheets = Frames + FrameStyles * FrameSizes * 4, Filler = Sheets + SheetShapes * 4;
    public const int FrameStyles = 3, FrameSizes = 3, SheetShapes = 4;

    /// <summary>Formen der angehefteten Blätter: kleines quer, kleines hoch, Plakat quer, Plakat hoch.</summary>
    public const int SheetWide = 0, SheetTall = 1, PosterWide = 2, PosterTall = 3;

    public static readonly string[] FrameNames = ["Holzrahmen", "Goldrahmen", "Metallrahmen"], FrameKeys = ["wood", "gold", "metal"], SizeNames = ["klein", "mittel", "groß"], SizeKeys = ["small", "medium", "large"];

    private static readonly WallShape[] FrameShapes = [new(1, 1, 0.8f, 2.8f, 15.2f, 13.2f), new(2, 2, 2, 6, 30, 26), new(3, 2, 1, 0.5f, 47, 31.5f)];
    private static readonly WallShape[] PinShapes = [new(1, 1, 2, 4, 14, 12), new(1, 1, 3.5f, 2, 12.5f, 14), new(3, 2, 3, 2, 45, 30), new(2, 3, 3, 3, 29, 45)];

    public static bool IsFrame(ushort id) => id is >= Frames and < Sheets;
    public static bool IsSheet(ushort id) => id is >= Sheets and < Filler;
    public static bool IsFiller(ushort id) => id is >= Filler and < Filler + 4;
    public static bool IsWallMain(ushort id) => id is >= Frames and < Filler;
    public static bool IsWall(ushort id) => id is >= Frames and < Filler + 4;

    /// <summary>Irgendein Block dieses Bereichs.</summary>
    public static bool Is(ushort id) => id is >= First and < Filler + 4;

    public static ushort Frame(int style, int size, int facing = 0) => (ushort)(Frames + (style * FrameSizes + size) * 4 + (facing & 3));
    public static ushort Sheet(int shape, int facing = 0) => (ushort)(Sheets + shape * 4 + (facing & 3));

    public static int FrameStyle(ushort id) => (id - Frames) / 4 / FrameSizes;
    public static int FrameSize(ushort id) => (id - Frames) / 4 % FrameSizes;
    public static int SheetShape(ushort id) => (id - Sheets) / 4;

    public static int Facing(ushort id) => IsWorks(id) ? Of(id).Facing : (id - Frames) & 3;

    public static WallShape ShapeOf(ushort main) => IsFrame(main) ? FrameShapes[FrameSize(main)] : PinShapes[SheetShape(main)];

    /// <summary>Die Felder eines Wandstücks: das erste unten links trägt es, die anderen halten nur den Platz frei.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> WallGroup(BlockPos main, ushort id)
    {
        var shape = ShapeOf(id);
        int facing = Facing(id);
        var (x, z) = Right(facing);
        for (int row = 0; row < shape.High; row++)
            for (int col = 0; col < shape.Wide; col++)
                yield return (main.Offset(x * col, row, z * col), row + col == 0 ? id : (ushort)(Filler + facing));
    }

    /// <summary>Das Feld, das dieses Wandstück trägt, oder null, wenn es (nicht mehr) da ist.</summary>
    public static BlockPos? WallMain(Func<BlockPos, ushort> block, BlockPos pos, ushort id)
    {
        if (IsWallMain(id)) return pos;
        if (!IsFiller(id)) return null;
        int facing = Facing(id);
        var (x, z) = Right(facing);
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                if (row + col == 0) continue;
                var at = pos.Offset(-x * col, -row, -z * col);
                ushort there = block(at);
                if (IsWallMain(there) && Facing(there) == facing && ShapeOf(there) is var s && col < s.Wide && row < s.High) return at;
            }
        return null;
    }

    /// <summary>In welcher Form ein Blatt an die Wand geheftet wird; -1: Es gehört nicht an die Wand.</summary>
    public static int ShapeFor(ushort item) => item switch
    {
        Photo or Print or Map => SheetWide,
        Leaflet => SheetTall,
        Poster => PosterWide,
        TextPoster => PosterTall,
        _ => -1,
    };

    /// <summary>Passt das in einen Rahmen? Plakate nur in den großen.</summary>
    public static bool FitsFrame(ushort frame, ushort item) => item is Photo or Print or Map or Leaflet || item == Poster && FrameSize(frame) == 2;

    // ---------------- Für die Tabellen ----------------

    /// <summary>Der Gegenstand zu einem Block; 0, wo es keinen gibt (angeheftete Blätter geben her, was daran hängt).</summary>
    public static ushort ItemOf(ushort id) => IsWorks(id) ? Of(id).Kind.First : IsFrame(id) ? (ushort)(id - Facing(id)) : (ushort)0;

    /// <summary>Nur in der Welt: Richtungen, weitere Felder, Blätter.</summary>
    public static bool WorldOnly(ushort id) => Is(id) && id != ItemOf(id);

    /// <summary>Für <see cref="Facings.Base"/>: dasselbe Feld in Richtung 0; 0, wenn es keines von hier ist.</summary>
    public static ushort FacingBase(ushort id) => Is(id) ? (ushort)(First + (id - First) / 4 * 4) : (ushort)0;

    /// <summary>Behälterarten: Geräte und Wandstücke, alle ohne Fenster. 238 bis 241 nutzen Stahl und House, darum zwei Zahlen aus dem leeren Bereich von Paket 17.</summary>
    public const ContainerKind WorksKind = (ContainerKind)252, WallKind = (ContainerKind)253;

    public static ContainerKind KindOf(ushort id) => IsWorks(id) ? WorksKind : IsWall(id) ? WallKind : ContainerKind.None;

    public static bool IsKind(ContainerKind kind) => kind is WorksKind or WallKind;

    // ---------------- Welle der Schnellpresse ----------------

    /// <summary>Die Welle geht unten quer durch, sodass mehrere in einer Reihe stehen können.</summary>
    public static bool HasShaft(ushort id) => IsWorks(id) && Of(id) is { Row: 0, Kind.Demand: > 0 };

    public static int Ports(ushort id) => HasShaft(id) ? 1 << PowerNet.FacingDir(Of(id).Facing + 1 & 3) | 1 << PowerNet.FacingDir(Of(id).Facing + 3 & 3) : 0;

    public static int Demand(ushort id) => HasShaft(id) && Of(id) is { IsMain: true } s ? s.Kind.Demand : 0;
}
