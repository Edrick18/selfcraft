using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Teile des Kachelofens.</summary>
public enum StovePart : byte { Firebox, Bench, Top, Pipe, Elbow }

/// <summary>Muster des Parketts. Steckt in Kennungen und Auflagen: nur hinten anfügen.</summary>
public enum ParquetPattern : byte { Herringbone, Strip, Cube, Panel, Star }

/// <summary>
/// Kennungen des Pakets Hearth (docs/BEREICHE.md: Blöcke 53552–53999, Gegenstände 25010–25099, Rezepte 56500–56699, Probe 12300–12349) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class HearthIds
{
    public const ushort First = HomeIds.End, End = 54000, FirstItem = 25010, EndItem = 25100;
    public const int FirstRecipe = 56500, Recipes = 200, FirstProbe = 12300;

    // ---------------- Kachelofen ----------------

    /// <summary>Farben der Ofenkacheln: die zehn Töne der Keramik (<see cref="Clays.Colors"/>), dahinter die zehn Glasuren (<see cref="Clays.PotGlazes"/>).</summary>
    public const int Colors = 20;

    /// <summary>Feuerraum: Farbe × 8, brennend +4, + Richtung (dorthin zeigt die Rückseite).</summary>
    public const ushort Firebox = First;

    /// <summary>Ofenbank: Farbe × 4 + Richtung (dort ist die Lehne oder Wand).</summary>
    public const ushort Bench = Firebox + Colors * 8;

    /// <summary>Aufsatz, je Farbe einer; sein Gesims richtet sich nach den Nachbarn.</summary>
    public const ushort Top = Bench + Colors * 4;

    /// <summary>Ofenrohr: senkrecht, dahinter vier Knie, die in ihre Richtung in die Wand führen.</summary>
    public const ushort Pipe = Top + Colors, Elbow = Pipe + 1;

    private const ushort StoveEnd = Elbow + 4;

    public static bool IsFirebox(ushort id) => id is >= Firebox and < Bench;
    public static bool IsBench(ushort id) => id is >= Bench and < Top;
    public static bool IsTop(ushort id) => id is >= Top and < Pipe;
    public static bool IsElbow(ushort id) => id is >= Elbow and < StoveEnd;
    public static bool IsPipe(ushort id) => id is >= Pipe and < StoveEnd;

    /// <summary>Gemauertes, das Wärme speichert: Feuerraum, Aufsatz, Bank.</summary>
    public static bool IsMass(ushort id) => id is >= Firebox and < Pipe;

    public static bool IsStove(ushort id) => id is >= Firebox and < StoveEnd;

    public static bool IsLit(ushort id) => IsFirebox(id) && (id - Firebox & 4) != 0;

    public static ushort Lit(ushort id, bool lit) => (ushort)(Firebox + (id - Firebox & ~4) + (lit ? 4 : 0));

    public static StovePart PartOf(ushort id) => IsFirebox(id) ? StovePart.Firebox : IsBench(id) ? StovePart.Bench : IsTop(id) ? StovePart.Top : id == Pipe ? StovePart.Pipe : StovePart.Elbow;

    public static int ColorOf(ushort id) => IsFirebox(id) ? (id - Firebox) / 8 : IsBench(id) ? (id - Bench) / 4 : IsTop(id) ? id - Top : 0;

    public static ushort MakeFirebox(int color, int facing, bool lit = false) => (ushort)(Firebox + color * 8 + (lit ? 4 : 0) + (facing & 3));
    public static ushort MakeBench(int color, int facing) => (ushort)(Bench + color * 4 + (facing & 3));
    public static ushort MakeTop(int color) => (ushort)(Top + color);

    /// <summary>Name der Farbe, leer für die schlichte.</summary>
    public static string ColorName(int color) => color < Clays.Hues ? Clays.Colors[color].Name : Clays.PotGlazes[color - Clays.Hues].Name;

    public static string ColorKey(int color) => color < Clays.Hues ? Clays.Colors[color].Key : "glaze_" + Clays.PotGlazes[color - Clays.Hues].Key;

    // ---------------- Parkett ----------------

    public const int Patterns = 5, Woods = 12;

    /// <summary>Parkett als voller Block: Holz × 5 + Muster.</summary>
    public const ushort Parquet = First + 270, ParquetEnd = Parquet + Woods * Patterns;

    public static bool IsParquet(ushort id) => id is >= Parquet and < ParquetEnd;
    public static int WoodOf(ushort id) => (id - Parquet) / Patterns;
    public static ParquetPattern PatternOf(ushort id) => (ParquetPattern)((id - Parquet) % Patterns);
    public static ushort MakeParquet(int wood, ParquetPattern pattern) => (ushort)(Parquet + wood * Patterns + (int)pattern);

    // ---------------- Gegenstände ----------------

    /// <summary>Mosaiksteine, je Farbe einer (<see cref="Mosaics.Stones"/>, ab 1).</summary>
    public const ushort Stone = FirstItem;

    /// <summary>Parkettstäbe, je Holz.</summary>
    public const ushort Staves = FirstItem + 40;

    /// <summary>Ungebrannte Ofenkachel, dahinter die gebrannte in allen Farben.</summary>
    public const ushort RawTile = FirstItem + 55, Tile = FirstItem + 60;

    public static bool IsStone(ushort id) => id >= Stone && id < Stone + Mosaics.Colors;
    public static ushort StoneItem(int color) => (ushort)(Stone + color - 1);
    public static int StoneColor(ushort id) => id - Stone + 1;
    public static bool IsStaves(ushort id) => id is >= Staves and < Staves + Woods;
    public static bool IsTile(ushort id) => id is >= Tile and < Tile + Colors;

    // ---------------- Fragen, die an vielen Stellen gestellt werden ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Der Gegenstand zu einem Block: Richtung und Feuer gibt es nur in der Welt.</summary>
    public static ushort ItemOf(ushort id) => IsFirebox(id) ? MakeFirebox(ColorOf(id), 0) : IsBench(id) ? MakeBench(ColorOf(id), 0) : IsElbow(id) ? Elbow : id;

    /// <summary>Für <see cref="Facings.Base"/>: dasselbe in Richtung 0; 0, wenn es keines von hier mit Richtung ist.</summary>
    public static ushort FacingBase(ushort id) => id is >= Firebox and < Top ? (ushort)(Firebox + (id - Firebox & ~3)) : IsElbow(id) ? Elbow : (ushort)0;

    public static int FacingOf(ushort id) => id is >= Firebox and < Top ? id - Firebox & 3 : IsElbow(id) ? id - Elbow : 0;

    /// <summary>Behälterart des Feuerraums: ein Feld für Brennstoff. Temperatur = die der Kacheln, Timer = Glut, Progress2 = Kalendertag des letzten Takts.</summary>
    public const ContainerKind FireKind = (ContainerKind)131;

    public static ContainerKind KindOf(ushort id) => IsFirebox(id) ? FireKind : ContainerKind.None;
}
