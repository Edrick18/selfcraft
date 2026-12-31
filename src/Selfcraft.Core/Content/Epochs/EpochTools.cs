using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die sechs Akkugeräte: Werte und Regeln, die Server und Spiel beide fragen. Jedes hat eine eigene Aufgabe; mit Schleichen nimmt jedes nur, worauf man zielt.
/// Wie Bohrhammer und Kettensäge zerbrechen sie nie, sondern werden leer.
/// </summary>
public static class EpochTools
{
    public const int SpadeCharge = 600, BrushCharge = 600, HedgeCharge = 800, GrinderCharge = 400, DriverCharge = 400, CoreCharge = 500;

    /// <summary>Der Freischneider mäht so weit um den Treffer herum, die Heckenschere nimmt so viele Laubblöcke über den ersten hinaus mit.</summary>
    public const int BrushReach = 2, HedgeExtra = 26;

    /// <summary>So viele Blöcke bohrt der Kernbohrer hinter dem getroffenen weiter.</summary>
    public const int CoreDepth = 5;

    private static readonly (string Key, string Name, ToolInfo Tool)[] Kinds =
    [
        ("cordless_spade", "Akkuspaten", new(ToolKind.Shovel, 17.5f, SpadeCharge, 1.5f, Tier: 5, Form: ToolForm.PowerSpade)),
        ("cordless_brushcutter", "Freischneider", new(ToolKind.Scythe, 17.5f, BrushCharge, 2.4f, Tier: 5, Form: ToolForm.Brushcutter)),
        ("cordless_hedge_trimmer", "Heckenschere", new(ToolItems.ShearsKind, 17.5f, HedgeCharge, 1.5f, Tier: 5, Form: ToolForm.HedgeTrimmer)),
        ("cordless_grinder", "Winkelschleifer", new(ToolKind.Pickaxe, 13, GrinderCharge, 1.5f, Tier: 5, Form: ToolForm.Grinder)),
        ("cordless_driver", "Akkuschrauber", new(ToolItems.WrenchKind, 17.5f, DriverCharge, 1, Tier: 5, Form: ToolForm.Driver)),
        ("cordless_core_drill", "Akku-Kernbohrer", new(ToolKind.Pickaxe, 15, CoreCharge, 1.5f, Tier: 5, Form: ToolForm.CoreDrill)),
    ];

    public static IEnumerable<ItemDef> Defs() =>
        Kinds.Select((k, i) => new ItemDef((ushort)(EpochIds.Spade + i), k.Key, k.Name, EpochTiles.Icon((ushort)(EpochIds.Spade + i)), Tool: k.Tool));

    /// <summary>Die Aufgabe eines Geräts, ein Satzteil für Katalog und Lexikon.</summary>
    public static string Task(ushort id) => id switch
    {
        EpochIds.Spade => "gräbt Erde, Sand, Kies und Schnee, immer eine Fläche von 3 × 3 Blöcken auf einmal. Acker lässt er liegen",
        EpochIds.Brushcutter => $"mäht Gras, Schilf und reife Feldfrüchte {BrushReach} Blöcke weit um den Treffer. Was noch wächst, bleibt stehen",
        EpochIds.HedgeTrimmer => $"schneidet Laub, bis zu {HedgeExtra} Blöcke rundum mit, und bringt es heil herunter",
        EpochIds.Grinder => "trennt mit einer Schleif- oder Trennscheibe im Gepäck ganze Felsblöcke statt Brocken heraus und zerlegt altes Metall aus Ruinen zu Schrott und Teilen",
        EpochIds.Driver => "löst Maschinen, Geräte, Leitungen, Bänder, Möbel und Türen sofort. Mit Schleichen und Rechtsklick dreht er sie an Ort und Stelle",
        _ => $"bohrt mit einer Diamantbohrkrone im Gepäck {CoreDepth} Blöcke weiter geradeaus durch jedes gewachsene Gestein und Erz, auch wenn die Art wechselt",
    };

    public static bool IsLate(ToolForm form) => form is >= ToolForm.PowerSpade and <= ToolForm.CoreDrill;

    /// <summary>
    /// Was der Akkuschrauber löst: alles Verschraubte und Angebaute, also Maschinen, Geräte, Leitungen, Herde, Bänder, Behälter, Achsen, Möbel und Türen.
    /// </summary>
    public static bool Unscrews(ushort id) =>
        ContainerRules.KindOf(id) != ContainerKind.None || MachineFacings.Is(id) || Electrics.Is(id) || Stoves.Is(id) || Modern.Is(id) || Belt.IsLane(id) || StorageParts.Is(id)
        || PowerNet.IsAxle(id) || PowerNet.IsGear(id) || Doors.IsDoor(id) || Facings.Base(id) == BlockIds.Chute;

    /// <summary>
    /// Was er mit Schleichen und Rechtsklick dreht: Maschinen, Truhen, Herde, Bänder und Geräte, die auf eigenen Füßen in einem Block stehen. Wände, an
    /// denen etwas hängt, und Zusammengesetztes aus mehreren Blöcken bleiben, wie sie sind.
    /// </summary>
    public static bool CanSpin(ushort id) =>
        MachineFacings.Is(id) || Stoves.Of(id) is { Faced: true } || Belt.IsLane(id) && !Belt.IsSlope(id)
        || !Modern.Is(id) && Electrics.IsFaced(id) && !Electrics.NeedsHold(id) && Electrics.MountDir(id) < 0;

    public static ushort Spun(ushort id) => Facings.Make(Facings.Base(id), Facings.Of(id) + 1);

    /// <summary>Altes Metall aus Ruinen, das der Winkelschleifer zu Schrott und Teilen zerlegt.</summary>
    public static bool IsScrapMetal(ushort id) => Clutter.Is(id) && !Clutter.IsRepaired(id) && Clutter.All[Clutter.IndexOf(id)].Stuff == ClutterStuff.Metal;

    /// <summary>Was der Freischneider über das Gras hinaus schneidet: Schilf und die niedrigen Büschel der Wildnis, von Feldfrüchten nur die reifen.</summary>
    public static bool Mows(ushort id) =>
        Farming.CropOf(id) is { } crop ? id == crop.RipeStage
        : id is BlockIds.TallGrass or BlockIds.SavannaGrass || BlockIds.IsReed(id) && !WildStuffs.IsCutCattail(id) || BlockDrops.OnlyCut(id);

    /// <summary>Der Akkuspaten gräbt gewachsenen Boden, aber keinen Acker und nichts, was Halt braucht.</summary>
    public static bool Digs(ushort id) =>
        BlockRegistry.Get(id) is { Material: BlockMaterial.Soil, Breakable: true } d && !Soil.IsFarmland(id) && (!d.NeedsSupport || SnowLayers.Is(id));
}
