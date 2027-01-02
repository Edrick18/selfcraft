using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Homeware (docs/BEREICHE.md: Blöcke 52000–53551, Gegenstände 27300–27499, Rezepte 46000–46999) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren. Die Blöcke liegen über 32768 und zählen deshalb nicht auf der Karte und im Fernland.
/// </summary>
public static class HomeIds
{
    public const ushort First = 52000, End = 53552, FirstItem = 27300, EndItem = 27500; // dahinter: Paket Hearth, Paket Spans
    public const int FirstRecipe = 46000, Recipes = 1000, FirstProbe = 9200;

    // ---------------- Blöcke ----------------

    /// <summary>Weitere Wandteppiche (<see cref="Hangings.More"/>); der Abstand zu <see cref="FurnishIds.Hanging"/> ist durch vier teilbar.</summary>
    public const ushort Hanging = First;

    /// <summary>Gewebte Bildteppiche für den Boden (<see cref="Carpets"/>).</summary>
    public const ushort Carpet = First + 400;

    /// <summary>Rautenteppich, je Farbe; wächst mit seinesgleichen zusammen.</summary>
    public const ushort Diamond = First + 600;

    /// <summary>Läufer, je Farbe zwei Lagen: erst längs Z, dann längs X.</summary>
    public const ushort Runner = First + 620;

    /// <summary>Vorhang: Tuch × 8, offen +4, + Richtung, in der die Wand liegt.</summary>
    public const ushort Curtain = First + 650;

    /// <summary>Sitzkissen und Polsterhocker, je Tuch.</summary>
    public const ushort Cushion = First + 750, Pouf = First + 770;

    /// <summary>Geländer: Stoff × 16 + Bits der Blockkanten, an denen es steht (0 gibt es nicht).</summary>
    public const ushort Railing = First + 800;

    /// <summary>Fensterladen: Holz × 24, Teil × 8 (<see cref="ShutterPart"/>), offen +4, + Richtung der Wand.</summary>
    public const ushort Shutter = First + 1100;

    /// <summary>Blumenkasten: Holz × 4 + Richtung der Wand.</summary>
    public const ushort FlowerBox = First + 1500;

    // ---------------- Gegenstände ----------------

    /// <summary>Weitere Satteldecken (<see cref="DecoBlankets.More"/>).</summary>
    public const ushort Blanket = FirstItem;

    /// <summary>Schilde: bemalt nach Holz, Leder oder Wappen, je drei Beschläge (<see cref="HomeShields"/>).</summary>
    public const ushort WoodShield = FirstItem + 20, LeatherShield = FirstItem + 60, PaintedShield = FirstItem + 100;

    /// <summary>Trageseile in drei Dicken.</summary>
    public const ushort Rope = FirstItem + 150;
    public const int Ropes = 3;

    // ---------------- Tücher ----------------

    /// <summary>Die zehn Farben des Leinens und dahinter Rosa.</summary>
    public const int Cloths = 11, Pink = 10;

    public static ushort LinenOf(int cloth) => cloth == Pink ? GlazeIds.PinkLinen : ItemIds.LinenOf((Dye)cloth);

    public static string ClothKey(int cloth) => cloth == Pink ? "pink" : Dyes.Key((Dye)cloth);

    public static (double R, double G, double B) ClothRgb(int cloth) => cloth == Pink ? (198, 126, 134) : Dyes.Rgb((Dye)cloth);

    // ---------------- Hölzer ----------------

    /// <summary>Zwölf Hölzer in der Reihenfolge von <see cref="Trees.AllPlanks"/>, dahinter die alten Bretter aus Ruinen.</summary>
    public const int Woods = 13, OldWood = 12;

    /// <summary>Stoffe der Geländer: die Hölzer, dahinter Eisen.</summary>
    public const int RailingStuffs = Woods + 1, IronRailing = Woods;

    public static ushort PlanksOf(int wood) => wood == OldWood ? JoineryIds.AgedPlanks : wood == 0 ? BlockIds.Planks : (ushort)(BlockIds.BirchPlanks + wood - 1);

    public static string WoodKey(int wood) => wood == OldWood ? "aged" : TimberworkPack.Woods[wood].Key;

    /// <summary>„Eichenholz“, „alten Brettern“: nach „aus“.</summary>
    public static string WoodName(int wood) => wood == OldWood ? "alten Brettern" : TimberworkPack.Woods[wood].Name;

    public static int WoodTile(int wood) => wood == OldWood ? JoineryPack.OldPlanksTile(0) : TimberworkPack.Woods[wood].Planks;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End || IsSilk(id);

    /// <summary>Vorhänge und Kissen aus Seide: Kennungen und Kacheln des Pakets Dyeing, Form und Verhalten von hier. Ihr Tuch zählt hinter <see cref="Cloths"/> weiter.</summary>
    public static bool IsSilk(ushort id) => DyeingIds.IsCurtain(id) || DyeingIds.IsCushion(id);

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsCarpet(ushort id) => id >= Carpet && id < Carpets.End;

    public static bool IsDiamond(ushort id) => id >= Diamond && id < Diamond + Dyes.Count;

    public static bool IsRunner(ushort id) => id >= Runner && id < Runner + 2 * Dyes.Count;

    /// <summary>Liegt als gewebter Teppich am Boden.</summary>
    public static bool IsRug(ushort id) => IsCarpet(id) || IsDiamond(id) || IsRunner(id);

    /// <summary>Farbe von Rautenteppich und Läufer.</summary>
    public static Dye DyeOf(ushort id) => (Dye)(IsRunner(id) ? (id - Runner) / 2 : id - Diamond);

    /// <summary>Liegt der Läufer längs X?</summary>
    public static bool AlongX(ushort id) => (id - Runner & 1) == 1;

    public static bool IsCurtain(ushort id) => id is >= Curtain and < Curtain + Cloths * 8 || DyeingIds.IsCurtain(id);

    public static int CurtainCloth(ushort id) => DyeingIds.IsCurtain(id) ? Cloths + (id - DyeingIds.Curtain) / 8 : (id - Curtain) / 8;

    public static bool IsDrawn(ushort id) => IsCurtain(id) && (Hung(id) & 4) != 0;

    /// <summary>Richtung und Zustand eines Vorhangs, 0 bis 7.</summary>
    private static int Hung(ushort id) => (id - (DyeingIds.IsCurtain(id) ? DyeingIds.Curtain : Curtain)) & 7;

    public static ushort CurtainId(int cloth, int facing = 0, bool open = false) => (ushort)((cloth < Cloths ? Curtain + cloth * 8 : DyeingIds.Curtain + (cloth - Cloths) * 8) + (open ? 4 : 0) + (facing & 3));

    public static bool IsCushion(ushort id) => id is >= Cushion and < Cushion + Cloths || DyeingIds.IsCushion(id);

    public static int CushionCloth(ushort id) => DyeingIds.IsCushion(id) ? Cloths + id - DyeingIds.Cushion : id - Cushion;

    public static bool IsPouf(ushort id) => id is >= Pouf and < Pouf + Cloths;

    public static bool IsSeat(ushort id) => IsCushion(id) || IsPouf(id);

    public static bool IsRailing(ushort id) => id is >= Railing and < Railing + RailingStuffs * 16 && ((id - Railing) & 15) != 0;

    public static int RailingStuff(ushort id) => (id - Railing) / 16;

    /// <summary>An welchen Kanten es steht: Bit je Richtung.</summary>
    public static int RailingSides(ushort id) => (id - Railing) & 15;

    public static ushort RailingId(int stuff, int sides = 1) => (ushort)(Railing + stuff * 16 + sides);

    public static bool IsShutter(ushort id) => id is >= Shutter and < Shutter + Woods * 24;

    public static int ShutterWood(ushort id) => (id - Shutter) / 24;

    public static ShutterPart PartOf(ushort id) => (ShutterPart)((id - Shutter) % 24 / 8);

    public static bool IsShutterOpen(ushort id) => IsShutter(id) && ((id - Shutter) % 24 & 4) != 0;

    public static ushort ShutterId(int wood, int facing = 0, ShutterPart part = ShutterPart.Whole, bool open = false) =>
        (ushort)(Shutter + wood * 24 + (int)part * 8 + (open ? 4 : 0) + (facing & 3));

    public static bool IsFlowerBox(ushort id) => id is >= FlowerBox and < FlowerBox + Woods * 4;

    public static int BoxWood(ushort id) => (id - FlowerBox) / 4;

    public static ushort FlowerBoxId(int wood, int facing = 0) => (ushort)(FlowerBox + wood * 4 + (facing & 3));

    public static bool IsBlanket(ushort id) => id >= Blanket && id < Blanket + DecoBlankets.More.Length;

    public static bool IsRope(ushort id) => id is >= Rope and < Rope + Ropes;

    // ---------------- Richtungen ----------------

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn der Block keine vier Richtungen hat.</summary>
    public static ushort FacingBase(ushort id) => Faced(id) ? (ushort)(id - Facing(id)) : (ushort)0;

    private static bool Faced(ushort id) => MoreHanging(id) || IsCarpet(id) || IsCurtain(id) || IsShutter(id) || IsFlowerBox(id);

    private static bool MoreHanging(ushort id) => id >= Hanging && Hangings.Is(id);

    /// <summary>Wo die Wand ist (bei Teppichen: wo oben ist), 0 bis 3.</summary>
    public static int Facing(ushort id) => MoreHanging(id) ? Hangings.FacingOf(id) : IsCarpet(id) ? id - Carpet & 3 : IsCurtain(id) ? Hung(id) & 3
        : IsShutter(id) ? id - Shutter & 3 : IsFlowerBox(id) ? id - FlowerBox & 3 : 0;

    /// <summary>Sucht sich beim Setzen selbst Platz und Richtung (GameServer.Homeware.cs).</summary>
    public static bool PlacesItself(ushort id) => Is(id) && !IsSeat(id);

    /// <summary>Hängt vor einer Wand oder in einer Öffnung und hält niemanden auf.</summary>
    public static bool OnWall(ushort id) => MoreHanging(id) || IsCurtain(id) || IsShutter(id) || IsFlowerBox(id);

    /// <summary>Steht in der Hand über der Faust, die Vorderseite zum Auge.</summary>
    public static bool IsHeldHigh(ushort id) => MoreHanging(id) || IsCurtain(id) || IsShutter(id) || IsFlowerBox(id);

    /// <summary>Aus Tuch: klingt weich.</summary>
    public static bool IsSoft(ushort id) => MoreHanging(id) || IsRug(id) || IsCurtain(id) || IsSeat(id);

    // ---------------- Gegenstand ----------------

    /// <summary>Der Gegenstand zu einem Block; 0, wenn es keiner von hier ist.</summary>
    public static ushort ItemOf(ushort id) =>
        MoreHanging(id) ? Hangings.ItemOf(id) : IsCarpet(id) ? Carpets.Of(id).First : IsDiamond(id) || IsSeat(id) ? id : IsRunner(id) ? (ushort)(id - (id - Runner) % 2)
        : IsCurtain(id) ? CurtainId(CurtainCloth(id)) : IsRailing(id) ? RailingId(RailingStuff(id)) : IsShutter(id) ? ShutterId(ShutterWood(id))
        : IsFlowerBox(id) ? FlowerBoxId(BoxWood(id)) : (ushort)0;

    public static ContainerKind KindOf(ushort id) => IsFlowerBox(id) ? ContainerKind.Planter : ContainerKind.None;
}

/// <summary>Allein vor dem Fenster (zwei schmale Flügel) oder als linker und rechter Flügel eines Paars.</summary>
public enum ShutterPart : byte { Whole, Left, Right }

/// <summary>Ein gewebter Bildteppich: Wide quer, Deep in Blickrichtung. <see cref="First"/> ist die Zelle vorn links beim Blick nach Norden, zugleich der Gegenstand.</summary>
public sealed record CarpetDef(string Key, string Name, int Wide, int Deep, int Ground, int Figure)
{
    public ushort First { get; init; }
    public int Tile { get; init; }
    public int Cells => Wide * Deep;
}

/// <summary>
/// Teppiche mit einem Bild über das ganze Stück (Vintage Story: smallcarpet, mediumcarpet, largecarpet): kleine Brücken, mittlere zwei Blöcke breit,
/// große drei mal zwei. Die Reihenfolge bestimmt die Kennungen: neue nur hinten. Grund und Muster sind Tücher (<see cref="HomeIds.Cloths"/>).
/// </summary>
public static class Carpets
{
    public static readonly CarpetDef[] All = Number(
    [
        new("carpet_small_black", "Kleiner Teppich „Nachtgarten“", 1, 1, (int)Dye.Black, (int)Dye.White),
        new("carpet_small_blue", "Kleiner Teppich „Brunnen“", 1, 1, (int)Dye.Blue, (int)Dye.White),
        new("carpet_small_brown", "Kleiner Teppich „Bärentatze“", 1, 1, (int)Dye.Brown, (int)Dye.Yellow),
        new("carpet_small_purple", "Kleiner Teppich „Distel“", 1, 1, (int)Dye.Purple, (int)Dye.Yellow),
        new("carpet_small_red", "Kleiner Teppich „Granatapfel“", 1, 1, (int)Dye.Red, (int)Dye.Yellow),
        new("carpet_small_turquoise", "Kleiner Teppich „Welle“", 1, 1, (int)Dye.Green, (int)Dye.Blue),
        new("carpet_small_green", "Kleiner Teppich „Kleeblatt“", 1, 1, (int)Dye.Green, (int)Dye.White),
        new("carpet_small_orange", "Kleiner Teppich „Sonnenrad“", 1, 1, (int)Dye.Orange, (int)Dye.White),
        new("carpet_medium_black", "Teppich „Sternenpaar“", 2, 1, (int)Dye.Black, (int)Dye.Red),
        new("carpet_medium_blue", "Teppich „Zwei Teiche“", 2, 1, (int)Dye.Blue, (int)Dye.Yellow),
        new("carpet_medium_turquoise", "Teppich „Schilfufer“", 2, 1, (int)Dye.Green, (int)Dye.Yellow),
        new("carpet_medium_red", "Teppich „Rautenband“", 2, 1, (int)Dye.Red, (int)Dye.Blue),
        new("carpet_large_red", "Großer Teppich „Medaillon“", 3, 2, (int)Dye.Red, (int)Dye.Yellow),
        new("carpet_large_blue", "Großer Teppich „Königsgarten“", 3, 2, (int)Dye.Blue, (int)Dye.White),
        new("carpet_large_green", "Großer Teppich „Waldlichtung“", 3, 2, (int)Dye.Green, (int)Dye.Orange),
    ]);

    public static readonly ushort End = (ushort)(All[^1].First + All[^1].Cells * 4);

    public static readonly int Tiles = All.Sum(c => c.Cells);

    private static CarpetDef[] Number(CarpetDef[] all)
    {
        ushort at = HomeIds.Carpet;
        int tile = 0;
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = all[i] with { First = at, Tile = tile };
            at += (ushort)(all[i].Cells * 4);
            tile += all[i].Cells;
        }
        return all;
    }

    public static CarpetDef Of(ushort id)
    {
        int i = All.Length - 1;
        while (All[i].First > id) i--;
        return All[i];
    }

    /// <summary>Spalte von links und Zeile von hinten (dem Betrachter fern).</summary>
    public static (int Col, int Row) CellOf(ushort id)
    {
        var def = Of(id);
        int cell = (id - def.First) / 4;
        return (cell % def.Wide, cell / def.Wide);
    }

    public static ushort Make(CarpetDef def, int col, int row, int facing) => (ushort)(def.First + (row * def.Wide + col) * 4 + (facing & 3));

    /// <summary>Alle Blöcke des Teppichs, zu dem die Zelle <paramref name="id"/> an <paramref name="pos"/> gehört, mit ihren Kennungen.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Group(BlockPos pos, ushort id)
    {
        var def = Of(id);
        int facing = HomeIds.Facing(id);
        var (col, row) = CellOf(id);
        var (rx, rz) = Facings.Dir(facing + 1);
        var (bx, bz) = Facings.Dir(facing + 2);
        for (int r = 0; r < def.Deep; r++)
        for (int c = 0; c < def.Wide; c++)
            yield return (pos.Offset(rx * (c - col) + bx * (r - row), 0, rz * (c - col) + bz * (r - row)), Make(def, c, r, facing));
    }
}
