using System;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Bauen und Deko, Teil „Trophy“: Nummern und Regeln für Geweihhalterung, Heuballen, Galionsfigur und ausgestopfte Fische.
/// Blöcke 19130–19159, Gegenstände 24100–24118 und 24000–24046 (ausgestopfte Fische).
/// </summary>
public static class TrophyIds
{
    // ---------------- Geweihhalterung (Vintage Story „antlermount“) ----------------

    /// <summary>Drei Formen (eckig, Raute, Schild) mal vier Richtungen (wie bei Türen: wohin die Wand liegt).</summary>
    public const ushort Mount = 19130, MountEnd = Mount + Shapes * 4;

    public const int Shapes = 3;

    public static bool IsMount(ushort id) => WoodVariants.Oak(id) is >= Mount and < MountEnd; // Halterungen gibt es in jedem Holz

    /// <summary>Die Halterung dieser Form, wie sie im Gepäck liegt (nach Norden).</summary>
    public static ushort MountOf(int shape) => (ushort)(Mount + shape * 4);

    public static ushort MountFacingBase(ushort id) => IsMount(id) ? (ushort)(id - MountFacing(id)) : (ushort)0;

    public static int MountShape(ushort id) => (WoodVariants.Oak(id) - Mount) / 4;

    public static int MountFacing(ushort id) => (WoodVariants.Oak(id) - Mount) % 4;

    // ---------------- Heuballen (Vintage Story „hay“) ----------------

    /// <summary>Aufrecht (der Gegenstand), liegend Nord–Süd und liegend Ost–West.</summary>
    public const ushort Hay = MountEnd, HayNs = Hay + 1, HayWe = Hay + 2;

    public static bool IsLaidHay(ushort id) => id is HayNs or HayWe;

    public static bool IsHay(ushort id) => id is Hay or HayNs or HayWe;

    /// <summary>Beim Setzen: wie ein Stamm in Vintage Story nach der angeklickten Fläche (0/1 = ±X, 4/5 = ±Z), sonst aufrecht.</summary>
    public static ushort HayPlaced(ushort id, int face) => id != Hay ? id : face switch { 0 or 1 => HayWe, 4 or 5 => HayNs, _ => Hay };

    /// <summary>Kachel und Drehung einer Fläche des liegenden Ballens: die Halmenden an den Enden seiner Achse.</summary>
    public static (int Tile, int Turn) HayFace(BlockDef def, int f)
    {
        bool x = def.Id == HayWe;
        return f >= 2 && f < 4 == x ? (def.TileTop, 0) : (def.TileSide, f >= 2 || x ? 1 : 0);
    }

    // ---------------- Galionsfigur (Vintage Story „figurehead“) ----------------

    /// <summary>Bär, Zahnrad, Sirene, Schädel, Wolf. Die übrigen Figuren aus Vintage Story haben dort kein Rezept.</summary>
    public const ushort Figurehead = Hay + 3, FigureheadEnd = Figurehead + 5;

    public static bool IsFigurehead(ushort id) => WoodVariants.Oak(id) is >= Figurehead and < FigureheadEnd; // in jedem Holz

    // ---------------- Ausgestopfte Fische (Vintage Story „taxidermy-fish“) ----------------

    /// <summary>
    /// Gegenstände, je Fischart einer in der Reihenfolge von <see cref="FishKind"/>: die ersten Arten ab 24100, die späteren ab 24000
    /// (ab 24150 liegen Satteldecken und Schmuck, dahinter wäre für alle kein Platz).
    /// </summary>
    public const ushort Stuffed = 24100, StuffedLate = 24000;

    public static ushort StuffedOf(FishKind kind) => (ushort)((int)kind < Fishes.LateFrom ? Stuffed + (int)kind : StuffedLate + (int)kind - Fishes.LateFrom);

    public static bool IsStuffed(ushort id) => FishOf(id) is not null;

    public static FishDef? FishOf(ushort id) =>
        id >= Stuffed && id < Stuffed + Fishes.LateFrom ? Fishes.All[id - Stuffed]
        : id >= StuffedLate && id < StuffedLate + Fishes.LateCount ? Fishes.All[Fishes.LateFrom + id - StuffedLate]
        : null;

    /// <summary>Vintage Story: 18 Stunden in Boraxlösung im Fass, je Fisch ein Liter.</summary>
    public const double TaxidermyHours = 18;

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
        Fishes.All.Select(f => new Barrels.Recipe(Chemistry.ChemistryItems.BoraxLiquid, f.Item, 1, 0, StuffedOf(f.Kind), 1, Hours: TaxidermyHours));

    /// <summary>In der Reihenfolge von <see cref="FishKind"/>; ausgeschrieben, damit jeder Name seine Übersetzung hat.</summary>
    private static readonly string[] StuffedNames =
    [
        "Ausgestopfter Barsch", "Ausgestopfter Karpfen", "Ausgestopfter Hecht", "Ausgestopfte Forelle",
        "Ausgestopfter Lachs", "Ausgestopfter Wels", "Ausgestopfter Hering", "Ausgestopfter Kabeljau",
        "Ausgestopfter Höhlenfisch", "Ausgestopftes Rotauge", "Ausgestopfte Elritze", "Ausgestopfter Aal",
        "Ausgestopfte Makrele", "Ausgestopfte Flunder", "Ausgestopfter Thunfisch", "Ausgestopfter Falterfisch",
        "Ausgestopfter Papageifisch", "Ausgestopfter Doktorfisch", "Ausgestopfter Anemonenfisch",
        // die späteren Arten (Fishes.More.cs)
        "Ausgestopfte Alse", "Ausgestopfter Döbel", "Ausgestopfter Schwarzcrappie", "Ausgestopfter Weißcrappie",
        "Ausgestopfter Gelbbarsch", "Ausgestopfter Schwarzpiranha", "Ausgestopfter Rotbauchpiranha", "Ausgestopfte Regenbogenforelle",
        "Ausgestopfter Forellenbarsch", "Ausgestopfter Schwarzbarsch", "Ausgestopfter Graskarpfen", "Ausgestopfter Blauwels",
        "Ausgestopfter Gabelwels", "Ausgestopfter Kettenhecht", "Ausgestopfter Silberlachs", "Ausgestopfte Niltilapia",
        "Ausgestopfte Rottilapia", "Ausgestopfter Glasaugenbarsch", "Ausgestopfter Arapaima", "Ausgestopfter Riesenarapaima",
        "Ausgestopfter Weißwels", "Ausgestopfte Meerbrasse", "Ausgestopfter Knurrhahn", "Ausgestopfter Schellfisch",
        "Ausgestopfter Seehecht", "Ausgestopfter Seelachs", "Ausgestopfter Rotbarsch", "Ausgestopfter Barrakuda",
        "Ausgestopfter Zackenbarsch", "Ausgestopfter Buckellachs", "Ausgestopfter Rotschnapper", "Ausgestopfter Seewolf",
        "Ausgestopfte Gelbschwanzmakrele", "Ausgestopfte Goldmakrele", "Ausgestopfter Wrackbarsch", "Ausgestopfter Quastenflosser",
        "Ausgestopfter Stör", "Ausgestopfter Zweifarben-Kaiserfisch", "Ausgestopfter Pinzettfisch", "Ausgestopfter Keilfleck-Falterfisch",
        "Ausgestopfter Rußclownfisch", "Ausgestopfter Gelbstreifen-Clownfisch", "Ausgestopfter Igelfisch", "Ausgestopfter Streifen-Doktorfisch",
        "Ausgestopfter Weißkehl-Doktorfisch", "Ausgestopfter Riesendrückerfisch", "Ausgestopfter Kreolen-Lippfisch",
    ];

    /// <summary>„Ausgestopfter Barsch“, „Ausgestopfte Forelle“.</summary>
    public static string StuffedName(FishDef fish) => StuffedNames[(int)fish.Kind];

    /// <summary>Der Name mit der Größe des Fischs, der es einmal war: „Ausgestopfter Hecht (kapital)“.</summary>
    public static string Describe(ItemStack stuffed)
    {
        string name = ItemRegistry.Get(stuffed.Id).Name;
        return stuffed.Extra switch
        {
            FishItems.Small => $"{name} (klein)",
            FishItems.Big => $"{name} (groß)",
            FishItems.Huge => $"{name} (kapital)",
            _ => name,
        };
    }

    /// <summary>Darf das an die Halterung? Wie in Vintage Story: Geweih, Äxte, Klingen, Keulen, Speere, Bögen und Schilde.</summary>
    public static bool Mountable(ushort id) =>
        Animals.AntlerGrowth.Is(id)
        || ItemRegistry.Tool(id) is { Kind: ToolKind.Sword or ToolKind.Spear }
        || ItemRegistry.Tool(id) is { Kind: ToolKind.Axe } && ToolMaterials.Of(id) is not null
        || ItemRegistry.Tool(id) is { Form: ToolForm.Club }
        || Hunting.IsSpear(id) || Hunting.IsBow(id)
        || ItemRegistry.Shield(id) is not null
        || MonsterLoot.TrophyKind(id) is not null
        || IsStuffed(id) || Herdbook.Trophies.Is(id);
}
