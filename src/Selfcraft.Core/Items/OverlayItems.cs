using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Womit man Wände und Böden bemalt und belegt (<see cref="Overlays"/>): Moos, Schimmel, Schmutz, Putzbrocken und so fort, dazu Kreide und der Spurenstempel. Holzkohle und die
/// beiden Ockererze malen ebenfalls. Gegenstände 26900–26999, Rezepte 45000–45499. Texte und Stapel hängen am Paket Holzbau (<c>TimberworkPack.Walls.cs</c>).
/// </summary>
public static class OverlayItems
{
    public const ushort First = 26900, End = 27000;

    public const ushort Moss = First, Lichen = First + 1, Mold = First + 2, DeadFungi = First + 3, Barnacles = First + 4, Grime = First + 5, Soil = First + 6, Pebbles = First + 7,
        Dust = First + 8, Rust = First + 9, PaperScraps = First + 10, ChalkPiece = First + 11, TrackStamp = First + 12, Plaster0 = First + 20;

    /// <summary>So viele Symbole: die einzelnen Stoffe und je Putzfarbe eines.</summary>
    public const int Singles = 13, IconCount = Singles + Dyes.Count;

    public const int FirstRecipe = 45000;

    /// <summary>So viele Moospolster liegen auf einem Moosboden.</summary>
    public const int MossPerBlock = 4;

    /// <summary>So oft geht beim Malen ein Stück drauf (Vintage Story: 0,066).</summary>
    public const double PigmentUse = 0.066;

    private static readonly (string Key, string Name)[] Names =
    [
        ("moss_patch", "Moospolster"), ("lichen_patch", "Flechte"), ("mold_patch", "Schimmel"), ("dead_fungi", "Tote Pilze"), ("barnacle_cluster", "Seepockenkruste"), ("grime_lump", "Schmutz"),
        ("soil_crumbs", "Erdkrümel"), ("pebbles_loose", "Kiesel"), ("dust_heap", "Staub"), ("rust_flakes", "Rostflocken"), ("paper_scraps", "Papierfetzen"), ("chalk_piece", "Kreidestück"),
        ("track_stamp", "Spurenstempel"),
    ];

    public static bool Is(ushort id) => id is >= First and < First + Singles or >= Plaster0 and < Plaster0 + Dyes.Count;

    public static ushort PlasterOf(Dye dye) => (ushort)(Plaster0 + (int)dye);

    public static IEnumerable<ushort> Ids => [.. Enumerable.Range(First, Singles).Select(i => (ushort)i), .. Dyes.All.Select(PlasterOf)];

    /// <summary>Die Kachel mit dem Bild des Gegenstands.</summary>
    public static int IconTile(ushort id) => BlockRegistry.TileOverlay0 + Overlays.IconTiles + (id >= Plaster0 ? Singles + id - Plaster0 : id - First);

    public static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < Singles; i++) yield return new((ushort)(First + i), Names[i].Key, Names[i].Name, IconTile((ushort)(First + i)));
        foreach (var dye in Dyes.All)
            yield return new(PlasterOf(dye), "plaster_lump_" + Dyes.Key(dye), $"Putzbrocken, {Dyes.Adjective(dye).ToLowerInvariant()}", IconTile(PlasterOf(dye)));
    }

    // ---------------- Muster und Farbe ----------------

    /// <summary>Womit man malt, und in welchem Farbton: Kreide, Holzkohle, Hämatit (roter Ocker), Limonit (gelber Ocker); 0 für alles andere.</summary>
    public static int PigmentHue(ushort item) => item switch
    {
        ChalkPiece => Overlays.Chalk,
        ItemIds.Charcoal => Overlays.Charcoal,
        ItemIds.IronOreChunk => Overlays.RedOchre,
        ItemIds.LimoniteChunk => Overlays.YellowOchre,
        _ => 0,
    };

    public static readonly ushort[] Pigments = [ChalkPiece, ItemIds.Charcoal, ItemIds.IronOreChunk, ItemIds.LimoniteChunk];

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, OverlayLook[]> Offered = new();

    /// <summary>Die Muster, die man mit diesem Gegenstand anbringen kann; leer, wenn er dafür nicht taugt. Der Meißel hat die Reliefs.</summary>
    public static IReadOnlyList<OverlayLook> LooksOf(ushort item)
    {
        if (Content.HearthIds.IsStaves(item)) return Content.Parquet.Looks;
        if (PigmentHue(item) > 0) return Offered.GetOrAdd(-1, _ => [.. Overlays.Looks.Where(l => Overlays.IsDrawn(l.Group))]);
        if (ItemRegistry.Tool(item)?.Kind == ToolKind.Chisel) return Offered.GetOrAdd(-2, _ => [.. Overlays.Looks.Where(l => l.Group == OverlayGroup.Relief)]);
        return !Is(item) && item != Content.HandIds.LeatherCover && !Content.GardenIds.IsRoadPaint(item) ? []
            : Offered.GetOrAdd(Content.GardenIds.IsRoadPaint(item) ? Content.GardenIds.WhiteRoadPaint : Is(item) && item >= Plaster0 ? Plaster0 : item, i => [.. Overlays.Looks.Where(l => ItemFor(l) == i)]);
    }

    /// <summary>Der Gegenstand, der dieses Muster anbringt (Putz steht für jede Farbe beim weißen); 0 für Malerei und Reliefs.</summary>
    public static ushort ItemFor(OverlayLook look) => look.Group switch
    {
        OverlayGroup.Plaster => Plaster0,
        OverlayGroup.Paper => PaperScraps,
        OverlayGroup.Rust => Rust,
        OverlayGroup.Tracks => TrackStamp,
        OverlayGroup.Leather => Content.HandIds.LeatherCover,
        OverlayGroup.Road => Content.GardenIds.WhiteRoadPaint, // Paket Garden, gelb ebenso
        OverlayGroup.Growth => look.Key[..4] switch { "moss" => Moss, "lich" => Lichen, "mold" => Mold, "dead" => DeadFungi, _ => Barnacles },
        OverlayGroup.Dirt => look.Key[..4] switch { "grim" => Grime, "soil" => Soil, "pebb" => Pebbles, _ => Dust },
        _ => 0,
    };

    /// <summary>Farbton der Auflage, die dieser Gegenstand mit diesem Muster hinterlässt.</summary>
    public static int HueFor(ushort item, OverlayLook look) =>
        look.Group == OverlayGroup.Parquet ? item - Content.HearthIds.Staves : Overlays.IsDrawn(look.Group) ? PigmentHue(item) : look.Group == OverlayGroup.Plaster ? Overlays.PlasterHue((Dye)(item - Plaster0)) : look.Group == OverlayGroup.Road ? item == Content.GardenIds.YellowRoadPaint ? Overlays.PlasterHue(Dye.Yellow) : Overlays.Chalk : look.Key == "pebbles_wet" ? Overlays.Damp : Overlays.NoHue;

    /// <summary>Wie viele Stück das Anbringen kostet; Malfarbe nur manchmal eines (<see cref="PigmentUse"/>), Stempel und Meißel keines.</summary>
    public static int Cost(OverlayLook look) => Overlays.IsDrawn(look.Group) || look.Group is OverlayGroup.Tracks or OverlayGroup.Relief ? 0 : look.Group == OverlayGroup.Parquet ? StavesPerSide : look.Cells;

    /// <summary>So viele Parkettstäbe deckt eine Blockseite; ebenso viele bekommt man zurück.</summary>
    public const int StavesPerSide = 2;

    // ---------------- Abwischen und abkratzen ----------------

    /// <summary>Reicht das, was man in der Hand hat, um diese Auflage abzubekommen? Schmutz, Spuren und Gemaltes wischt jede Hand ab, alles andere braucht eine Klinge.</summary>
    public static bool Removes(ToolKind? tool, OverlayGroup group) => group switch
    {
        OverlayGroup.Relief => tool == ToolKind.Chisel,
        OverlayGroup.Dirt or OverlayGroup.Tracks or OverlayGroup.Cave or OverlayGroup.Scribble or OverlayGroup.Symbol => tool is null or ToolKind.None or ToolKind.Knife or ToolKind.Chisel,
        _ => tool is ToolKind.Knife or ToolKind.Chisel,
    };

    /// <summary>Was beim Abkratzen übrig bleibt: Bewuchs und Papier lassen sich woanders wieder ansetzen, alles andere zerkrümelt.</summary>
    public static ushort Scraped(ushort entry)
    {
        var look = Overlays.LookOf(entry);
        if (look.Group == OverlayGroup.Parquet) return (ushort)(Content.HearthIds.Staves + Overlays.HueOf(entry));
        return look.Group is OverlayGroup.Growth or OverlayGroup.Paper or OverlayGroup.Leather ? ItemFor(look) : (ushort)0;
    }

    // ---------------- Rezepte ----------------

    public static IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        yield return new(no + 1, new ItemStack(Lichen, 2), [BlockIds.BeardLichen]);
        yield return new(no + 2, new ItemStack(Lichen, 2), [BlockIds.LaceLichen]);
        yield return new(no + 3, new ItemStack(Mold, 4), [ItemIds.Rot, ItemIds.DryGrass, ItemIds.Rot]);
        yield return new(no + 4, new ItemStack(DeadFungi, 4), [ItemIds.Rot, ItemIds.Firewood]);
        yield return new(no + 5, new ItemStack(Barnacles, 4), [ItemIds.RawMussel, ItemIds.StoneChunk]);
        yield return new(no + 6, new ItemStack(Grime, 8), [Items.Recipes.AnySoil, ItemIds.WoodAsh]) { Shape = "#/#" };
        yield return new(no + 7, new ItemStack(Soil, 8), [Items.Recipes.AnySoil]) { Shape = "#" };
        yield return new(no + 8, new ItemStack(Pebbles, 8), [BlockIds.Gravel]) { Shape = "#" };
        yield return new(no + 9, new ItemStack(Dust, 8), [ItemIds.WoodAsh, ItemIds.DryGrass]);
        yield return new(no + 10, new ItemStack(Rust, 6), [ItemIds.LimoniteChunk, ItemIds.WoodAsh], ToolKind.Hammer) { Exact = true };
        yield return new(no + 11, new ItemStack(PaperScraps, 8), [Content.WritingIds.Parchment], ToolKind.Knife);
        yield return new(no + 12, new ItemStack(ChalkPiece, 16), [Rocks.Chalk], ToolKind.Hammer) { Exact = true };
        yield return new(no + 13, new ItemStack(TrackStamp, 1), [Items.Recipes.AnyBoard, ItemIds.Leather, ItemIds.Stick], ToolKind.Knife);
        foreach (var dye in Dyes.All)
            yield return new(no + 20 + (int)dye, new ItemStack(PlasterOf(dye), 8), [Masonry.Plaster(dye)], ToolKind.Hammer) { Exact = true };
    }

    // ---------------- Texte ----------------

    private const string How = " Rechtsklick auf eine Seite eines Blocks bringt es an, F wählt das Muster.";

    public static string? Help(ushort id) => id switch
    {
        Moss => "Mit Messer oder Schaufel von einem Moosboden abgehoben oder in alten Ruinen von den Mauern gekratzt." + How + " Mit dem Messer lässt es sich wieder abnehmen.",
        Lichen => "Aus Bart- oder Spitzenflechte gezupft oder mit dem Messer vom Stein gekratzt." + How + " Graugrün, gelb oder orange.",
        Mold => "Wächst auf Verdorbenem und in feuchten Ruinen." + How,
        DeadFungi => "Vertrocknete Baumpilze auf morschem Holz." + How,
        Barnacles => "Sitzen auf Muscheln und Steinen am Meer." + How,
        Grime => "Erde und Asche, gut verrieben: Ränder und Schlieren an alten Wänden." + How + " Geht mit der bloßen Hand wieder ab.",
        Soil => "Ein paar Hände voll Erde zum Verstreuen." + How + " Geht mit der bloßen Hand wieder ab.",
        Pebbles => "Eine Handvoll kleiner Steine zum Verstreuen, trocken oder feucht." + How + " Geht mit der bloßen Hand wieder ab.",
        Dust => "Asche und Fusseln, als hätte hier lange niemand gewischt." + How + " Geht mit der bloßen Hand wieder ab.",
        Rust => "Zerstoßener Brauneisenstein." + How + " Flächig, tropfend oder als lange Fahne über drei Blöcke.",
        PaperScraps => "Zerschnittenes Pergament." + How,
        ChalkPiece => "Aus einem ganzen Block Kreide geschlagen, den man im Schleichen mit der Spitzhacke herausbricht. Malt weiß: Rechtsklick auf Stein, Holz oder Ziegel, F wählt das Bild. Holzkohle, Hämatit und Limonit malen ebenso.",
        TrackStamp => "Drückt Fußspuren in den Boden: Schuhe, bloße Füße und Tiere. Rechtsklick setzt die Spur in deiner Blickrichtung, F wählt sie. Nutzt sich nicht ab.",
        >= Plaster0 and < Plaster0 + Dyes.Count => "Kalkputz, mit dem Hammer zerschlagen. An der Wand sieht es aus, als wäre der Putz schon halb heruntergekommen: Rechtsklick bringt ihn an, F wählt die Form.",
        _ => null,
    };

    /// <summary>Weitere Verwendung fremder Dinge: womit man malt und schnitzt.</summary>
    public static string? UsesOf(ushort id) => id == ChalkPiece || PigmentHue(id) == 0 ? null
        : $"Malt an Wände ({(PigmentHue(id) switch { Overlays.Charcoal => "schwarz", Overlays.RedOchre => "rostrot, als roter Ocker", _ => "goldgelb, als gelber Ocker" })}): Rechtsklick auf Stein, Holz oder Ziegel, F wählt das Bild";
}
