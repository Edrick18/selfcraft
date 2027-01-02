using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Moderne (Epoche 8): je Gruppe ein fester Bereich, damit die Teile unabhängig voneinander wachsen. Freie Nummern darin gibt es als
    /// Block nicht (<see cref="BlockRegistry.Exists"/>).
    /// </summary>
    public const int ModernGroupSize = 128;
    public const ushort ModernFrom = GatesEnd;
    public const ushort GlassFrom = ModernFrom + 0 * ModernGroupSize; // Glas und Gold (Glas, Fenster, Golderz)
    public const ushort ChipsFrom = ModernFrom + 1 * ModernGroupSize; // Chips und Sonne (Silizium, Platinen, Löten, Solarzelle, Umspanner)
    public const ushort ControlsFrom = ModernFrom + 2 * ModernGroupSize; // Steuerungen (Steuerkasten mit Fühlern, Beregner)
    public const ushort EstateFrom = ModernFrom + 3 * ModernGroupSize; // Hof von allein (Ernte-Portal, Klimagerät, Gewächshaus, Pflanzerde)
    public const ushort CellsFrom = ModernFrom + 4 * ModernGroupSize; // Denkendes Lager (Speicherzellen, Lagerrechner, Fertiger, Handterminal)
    public const ushort OutfitFrom = ModernFrom + 5 * ModernGroupSize; // Ausrüstung (Erzscanner, Stirnlampe, Betten, Fernwaffen und Heilmittel für Strom und Moderne)
    public const ushort BoatsFrom = ModernFrom + 6 * ModernGroupSize; // Boote (alle Epochen)
    public const ushort AnglingFrom = ModernFrom + 7 * ModernGroupSize; // Angeln, Reusen, Netze (alle Epochen)
    public const ushort FishesFrom = ModernFrom + 8 * ModernGroupSize; // Fische und was man daraus macht
    public const ushort HarborFrom = ModernFrom + 9 * ModernGroupSize; // Hafen (Ladesäule, Eisschollen)
    public const ushort WorksFrom = ModernFrom + 10 * ModernGroupSize; // Fabrikbau (Schlackenstein und seine gemeißelte Fassung)
    public const ushort ProspectFrom = ModernFrom + 11 * ModernGroupSize; // Erzsuche (Geologenhammer, Handbohrer, Waschpfanne)
    public const ushort DraftFrom = ModernFrom + 12 * ModernGroupSize; // Zugtier (Göpel, Schöpfrad, Pochwerk)
    public const ushort LarderFrom = ModernFrom + 13 * ModernGroupSize; // Vorrat (Steinsalz, Siedepfanne, Räuchern)
    public const ushort MealsFrom = ModernFrom + 14 * ModernGroupSize; // Mahlzeiten (Steintopf, Suppe, Marmelade), noch ohne Blöcke
    public const ushort CharringFrom = ModernFrom + 15 * ModernGroupSize; // Meiler (Holzkohle in Lagen, Feuer auf dem Stapel)
    // Gruppe 16 (Beute der Monster) hat nur Gegenstände, ihr Bereich bleibt leer
    public const ushort MasonryFrom = ModernFrom + 17 * ModernGroupSize; // Baustoffe (Quader, polierter Stein, Kalkputz, Fachwerk)
    public const ushort DyesFrom = ModernFrom + 18 * ModernGroupSize; // Farben und gefärbtes Leinen, noch ohne Blöcke
    public const ushort RoofingFrom = ModernFrom + 19 * ModernGroupSize; // Deckstoffe der Dächer (Gegenstände und Kacheln); die Dachblöcke stehen in Roofs
    public const ushort DecorFrom = ModernFrom + 20 * ModernGroupSize; // Schmuck (Teppiche, Wandbehänge, Bilder, Blumentöpfe)
    public const ushort FurnitureFrom = ModernFrom + 21 * ModernGroupSize; // Möbel (Hocker, Stühle, Bänke, Tische)
    public const ushort ShelvesFrom = ModernFrom + 22 * ModernGroupSize; // Ablagen (Regal, Vitrine, Werkzeugwand, Schrank, Schild)
    public const ushort RollingFrom = ModernFrom + 23 * ModernGroupSize; // Walzwerk (Industrie)
    public const ushort SteamFrom = ModernFrom + 24 * ModernGroupSize; // Dampf (Kessel, Dampfleitung, Dampfhammer, Heizkörper)
    public const ushort RailsFrom = ModernFrom + 25 * ModernGroupSize; // Lorenbahn (Gleis, Weiche, Haltegleis, Prellbock)
    public const ushort RocksFrom = ModernFrom + 26 * ModernGroupSize; // Gestein (Gneis, Marmor, Andesit, Kreide, Konglomerat, Tonstein, lose Steine je Gestein)
    public const ushort MineralsFrom = ModernFrom + 27 * ModernGroupSize; // Erze (Malachit, Limonit, Magnetit, Zinkblende, Wismutglanz, Braunkohle, Anthrazit, Chromerz, Schwefel, Pyrit, Blei)
    public const ushort StreamsFrom = ModernFrom + 28 * ModernGroupSize; // Flusswasser mit Strömung
    public const ushort StainlessFrom = ModernFrom + 29 * ModernGroupSize; // Edelstahl (Gefriertruhe, Tank, Edelstahlwand)
    public const ushort IceFrom = ModernFrom + 30 * ModernGroupSize; // Kühlen ohne Strom (Eistruhe, Eisschrank, Eimer am Boden)
    public const ushort GunPartsFrom = ModernFrom + 31 * ModernGroupSize; // Fernwaffen: die Waffenbank
    public const ushort GunsFrom = ModernFrom + 32 * ModernGroupSize; // Fernwaffen: der Schnitzbock (die Waffen selbst sind nur Gegenstände)
    // 33 und 36 (Anbauteile) und 37 (Munition) haben nur Gegenstände, ihr Bereich bleibt leer
    // 35 sind die Werkzeugmaschinen (MachiningFrom, World/MachineTools.cs)
    public const ushort WaterlifeFrom = ModernFrom + 34 * ModernGroupSize; // Wasserwelt (Pflanzen, Korallen, Muscheln am Grund)
    public const ushort HivesFrom = ModernFrom + 38 * ModernGroupSize; // Bienenstöcke (Klotzbeute, Magazinbeute, Honigschleuder)
    public const ushort ApiaryFrom = ModernFrom + 39 * ModernGroupSize; // Imkerei (Rauchgerät, Kleidung, Schwarm)
    public const ushort EarthFrom = ModernFrom + 40 * ModernGroupSize; // Bauen mit Erde (verdichtete und gestampfte Erde, Kalkerde)
    public const ushort BagsFrom = ModernFrom + 41 * ModernGroupSize; // Taschen und Rucksäcke, wie sie am Boden stehen
    public const ushort ModernEnd = ModernFrom + 42 * ModernGroupSize;

    /// <summary>Für so viele Gruppen ist Platz, bevor die Bauteile (<see cref="Shapes"/>, <see cref="Roofs"/>) beginnen.</summary>
    public const int ModernGroupLimit = 64;
}

/// <summary>
/// Die sechs Gruppen der Moderne, in der Reihenfolge ihrer Kennungen, Kacheln und Gegenstände. Dahinter Gruppen für alle Epochen, die
/// denselben Aufbau nutzen (Boote, Angeln, Fische, Hafen, Fabrikbau, Erzsuche, Zugtier, Vorrat, Mahlzeiten, Meiler, Monster). Neue nur hinten anfügen.
/// </summary>
public enum ModernGroup : byte
{
    Glazing,
    Chips,
    Controls,
    Estate,
    Cells,
    Outfit,
    Boats,
    Angling,
    Fishes,
    Harbor,
    Works,
    Prospect,
    Draft,
    Larder,
    Meals,
    Charring,
    Monsters, // nur Gegenstände (MonsterItems), keine Blöcke
    Masonry, // ab hier Bauen und Einrichten
    Dyes,
    Roofing,
    Decor,
    Furniture,
    Shelves,
    Rolling, // ab hier Industrie
    Steam,
    Rails,
    Rocks, // ab hier Gestein, Erze und Flüsse
    Minerals,
    Streams,
    Stainless, // Edelstahl (Moderne)
    Ice, // Kühlen ohne Strom: Eis, Schnee und die Möbel dafür
    GunParts = 31, // Fernwaffen: Waffenbank, Rohstoffe und Rohteile
    Guns = 32, // Fernwaffen: die Waffen selbst, Teile für Bogen und Armbrust, der Schnitzbock
    GunFits = 33, // Fernwaffen ab der Industrie: Stahlläufe, Schäfte, Visiere, nur Gegenstände
    Waterlife = 34, // Wasserwelt
    Machining = 35, // Werkzeugmaschinen: Drehbank, Hülsenpresse, Fräsmaschine, Fertigungszentrum (MachineTools)
    GunMods = 36, // Fernwaffen: Läufe, Schäfte und Anbauteile, nur Gegenstände
    GunAmmo = 37, // Fernwaffen: Munition je Kaliber, nur Gegenstände
    Hives = 38, // Bienenstöcke, Rähmchen, Honigschleuder
    Apiary = 39, // Imkerei: was über die Stöcke hinausgeht
    Earthen = 40, // Bauen mit Erde
    Bags = 41, // Taschen und Rucksäcke
    Late = 63, // Zweite Ausführungen: eigene Nummern (Content.LateIds), nur Blöcke, ohne Platz in den Tabellen unten
    Variant = 62, // Weitere Ausführungen: ebenso (Content.VariantIds)
    Pasture = 61, // Weidezaungeräte: ebenso (Content.Animals.PastureIds)
}

/// <summary>
/// Ein Block der Moderne mit allen seinen Kennungen. Reihenfolge: erst „aus“, dann „an“ (<see cref="HasOn"/>), darin die vier Richtungen
/// (<see cref="Faced"/>, vom Spieler weg wie bei den Maschinen). Wer andere Zustände hat, zählt sie mit <see cref="States"/>.
/// </summary>
public sealed record ModernKind(ushort First, string Key, string Name)
{
    public bool Faced { get; init; }
    public bool HasOn { get; init; }

    /// <summary>Zahl der Kennungen; 0 heißt: aus Richtung und Schaltzustand.</summary>
    public int Extra { get; init; }
    public int States => Extra > 0 ? Extra : (Faced ? 4 : 1) * (HasOn ? 2 : 1);

    /// <summary>Name, solange er an ist (sonst <see cref="Name"/>).</summary>
    public string? OnName { get; init; }

    /// <summary>Rolle im Stromnetz; None hat mit Strom nichts zu tun.</summary>
    public ElectricPart Part { get; init; }
    public ContainerKind Container { get; init; }

    /// <summary>Hängt an der Wand, zu der seine Richtung zeigt, und fällt ohne sie herunter.</summary>
    public bool Hangs { get; init; }

    /// <summary>Zustände, die trotz <see cref="Hangs"/> am Boden stehen (Klimagerät), je Zustand.</summary>
    public Func<int, bool>? Stands { get; init; }

    public RenderKind Render { get; init; } = RenderKind.Model;
    public bool Solid { get; init; } = true;
    public float Hardness { get; init; } = 1.5f;
    public BlockMaterial Material { get; init; } = BlockMaterial.Stone;
    public bool Interactable { get; init; } = true;

    /// <summary>Eigenes Licht, solange er an ist.</summary>
    public byte Light { get; init; }

    /// <summary>Kachel seiner Seiten, gezählt ab der ersten Kachel seiner Gruppe.</summary>
    public int Tile { get; init; }

    /// <summary>Kasten je Zustand (Kennung minus <see cref="First"/>); ohne ihn der ganze Block.</summary>
    public Func<int, (byte, byte, byte, byte, byte, byte)>? Box { get; init; }

    /// <summary>Was sonst noch anders ist, je Zustand.</summary>
    public Func<BlockDef, int, BlockDef>? Tune { get; init; }
}

/// <summary>
/// Moderne (Epoche 8, Plan vom Nutzer am 22.12.2026 bestätigt): Der Strom hat die Kraft gebracht, die Moderne lässt den Hof von allein
/// laufen. Hier steht nur, was alle Gruppen gemeinsam haben; Regeln und Zahlen stehen je Gruppe in <see cref="Glazing"/>,
/// <see cref="Chips"/>, <see cref="Controls"/>, <see cref="Estate"/>, <see cref="Cells"/> und <see cref="Outfit"/>.
/// </summary>
public static class Modern
{
    private static readonly ModernKind[][] Groups = [Glazing.Kinds, Chips.Kinds, Controls.Kinds, Estate.Kinds, Cells.Kinds, Outfit.Kinds,
        Boats.Kinds, Angling.Kinds, Fishes.Kinds, Harbor.Kinds, Works.Kinds, Prospecting.Kinds, Draft.Kinds, Larder.Kinds, Meals.Kinds,
        Charring.Kinds, [], Masonry.Kinds, [], [], Decor.Kinds, Furniture.Kinds, Shelves.Kinds, Rolling.Kinds, Steam.Kinds, Rails.Kinds,
        Rocks.Kinds, Minerals.Kinds, Streams.Kinds, Stainless.Kinds, Icebox.Kinds, WeaponBench.Kinds, WeaponBench.HorseKinds, [], Waterlife.Kinds,
        MachineTools.Kinds, [], [], Hives.Kinds, Apiary.Kinds, // 36 und 37 nur Gegenstände
        Earthen.Kinds, BagBlocks.Kinds];

    /// <summary>
    /// Zeigt das Inventar von dieser Gruppe immer den Körper (<see cref="Meshing.BodyIcons"/>)? Dann hat sie keine gemalten Symbole, und
    /// ihre Zahl an Blöcken und Gegenständen ist nicht durch die Kacheln begrenzt.
    /// </summary>
    public static bool ShowsBodies(ModernGroup g) => g >= ModernGroup.Masonry;

    public static readonly int GroupCount = Groups.Length;

    private static readonly ModernKind?[] ByOffset = Number();

    private static ModernKind?[] Number()
    {
        var table = new ModernKind?[BlockIds.ModernEnd - BlockIds.ModernFrom];
        for (int g = 0; g < Groups.Length; g++)
            foreach (var k in Groups[g])
                for (int i = 0; i < k.States; i++)
                {
                    int at = k.First + i - BlockIds.ModernFrom;
                    if (at / BlockIds.ModernGroupSize != g) throw new InvalidOperationException($"{k.Key} liegt nicht im Bereich seiner Gruppe");
                    if (table[at] is { } other) throw new InvalidOperationException($"{k.Key} und {other.Key} haben dieselbe Kennung");
                    table[at] = k;
                }
        return table;
    }

    /// <summary>Alle Blöcke der Moderne.</summary>
    public static IEnumerable<ModernKind> Kinds => Groups.SelectMany(g => g);

    public static ModernKind? KindAt(ushort id) =>
        Content.LateIds.Is(id) ? Content.LateBlocks.KindAt(id) :
        Content.VariantIds.Is(id) ? Content.VariantBlocks.KindAt(id) :
        Content.Animals.PastureIds.IsDevice(id) ? Content.Animals.PastureBlocks.KindAt(id) :
        Clays.Base(WoodVariants.Oak(id)) is var oak && oak >= BlockIds.ModernFrom && oak < BlockIds.ModernEnd ? ByOffset[oak - BlockIds.ModernFrom] : null; // Schrank: jedes Holz, Töpfe: jeder Ton

    public static bool Is(ushort id) => KindAt(id) is not null;

    public static ElectricPart PartOf(ushort id) => KindAt(id)?.Part ?? ElectricPart.None;

    /// <summary>Gruppe eines Blocks oder Gegenstands der Moderne, sonst null.</summary>
    public static ModernGroup? GroupOf(ushort id)
    {
        if (Content.LateIds.Is(id)) return ModernGroup.Late;
        if (Content.VariantIds.Is(id)) return ModernGroup.Variant;
        if (Content.Animals.PastureIds.IsDevice(id)) return ModernGroup.Pasture;
        id = Clays.Base(WoodVariants.Oak(id)); // ein anderes Holz und ein anderer Ton gehören in dieselbe Gruppe
        if (StuffItems.Is(id)) return null; // Stoffe aus der Natur, sie belegen nur freie Nummern hier
        if (id >= BlockIds.ModernFrom && id < BlockIds.ModernEnd) return (ModernGroup)((id - BlockIds.ModernFrom) / BlockIds.ModernGroupSize);
        if (Tanning.Is(id)) return null; // Zwischenstufen der Verarbeitung, sie belegen nur freie Nummern hier
        if (id >= ItemIds.ModernItemsFrom && id < ItemIds.ModernItemsTo)
            return (ModernGroup)((id - ItemIds.ModernItemsFrom) / ItemIds.ModernGroupItems) is not ModernGroup.Streams and var g ? g : ModernGroup.Minerals; // Flusswasser hat keine Gegenstände, seine Nummern gehören den Erzen
        return null;
    }

    /// <summary>Der Gegenstand zum Block: seine erste Kennung.</summary>
    public static ushort ItemOf(ushort id) => KindAt(id) is { } k ? Clays.Like(id, WoodVariants.Like(id, k.First)) : id;

    public static int StateOf(ushort id) => id - ItemOf(id);

    public static bool IsOn(ushort id) => KindAt(id) is { HasOn: true } k && StateOf(id) % ((k.Faced ? 4 : 1) * 2) >= (k.Faced ? 4 : 1);

    /// <summary>Derselbe Block in derselben Richtung, an oder aus.</summary>
    public static ushort With(ushort id, bool on) =>
        KindAt(id) is not { HasOn: true } k || IsOn(id) == on ? id : (ushort)(id + (k.Faced ? 4 : 1) * (on ? 1 : -1));

    /// <summary>Richtung (0–3), bei Blöcken ohne Richtung 0.</summary>
    public static int FacingOf(ushort id) => KindAt(id) is { Faced: true } ? StateOf(id) & 3 : 0;

    /// <summary>Erste Kennung der Vierergruppe (für <see cref="Facings.Base"/>).</summary>
    public static ushort FacingBase(ushort id) => KindAt(id) is { Faced: true } ? (ushort)(id - FacingOf(id)) : id;

    /// <summary>Hängt dieser Zustand an der Wand, zu der seine Richtung zeigt?</summary>
    public static bool Hangs(ushort id) => KindAt(id) is { Hangs: true } k && k.Stands?.Invoke(StateOf(id)) != true;

    /// <summary>Hängt der Block an dieser Stelle noch an seiner Wand?</summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id) =>
        !Hangs(id) || Decor.HeldFromAbove(world, pos, id) || Cables.Carries(world, PowerNet.Step(pos, PowerNet.FacingDir(FacingOf(id))), side: true, PowerNet.FacingDir(FacingOf(id)));

    // ---------------- Kacheln: je Gruppe zuerst die Oberflächen, dahinter die Symbole ----------------

    public const int GroupTiles = 64, GroupSurfaces = 40;

    /// <summary>Gegenstände der Gruppe mit eigenem Symbol: alle ihre Blöcke, dann ihre Gegenstände, in fester Reihenfolge.</summary>
    public static ushort[] IconItems(ModernGroup g) => (int)g < Icons.Length ? Icons[(int)g] : []; // Late führt seine Liste selbst (Content/Late)

    private static readonly ushort[][] Icons = [.. Enumerable.Range(0, Groups.Length).Select(g =>
        Groups[g].Select(k => k.First).Concat(ItemList((ModernGroup)g)).ToArray())];

    private static ushort[] ItemList(ModernGroup g) => g switch
    {
        ModernGroup.Glazing => GlazingItems.Ids,
        ModernGroup.Chips => ChipsItems.Ids,
        ModernGroup.Controls => ControlsItems.Ids,
        ModernGroup.Estate => EstateItems.Ids,
        ModernGroup.Cells => CellsItems.Ids,
        ModernGroup.Outfit => OutfitItems.Ids,
        ModernGroup.Boats => BoatItems.Ids,
        ModernGroup.Angling => AnglingItems.Ids,
        ModernGroup.Fishes => FishItems.Ids,
        ModernGroup.Harbor => HarborItems.Ids,
        ModernGroup.Works => WorksItems.Ids,
        ModernGroup.Prospect => ProspectItems.Ids,
        ModernGroup.Draft => DraftItems.Ids,
        ModernGroup.Larder => LarderItems.Ids,
        ModernGroup.Meals => MealItems.Ids,
        ModernGroup.Monsters => MonsterItems.Ids,
        ModernGroup.Masonry => MasonryItems.Ids,
        ModernGroup.Dyes => DyeItems.Ids,
        ModernGroup.Roofing => RoofingItems.Ids,
        ModernGroup.Decor => DecorItems.Ids,
        ModernGroup.Furniture => FurnitureItems.Ids,
        ModernGroup.Shelves => ShelfItems.Ids,
        ModernGroup.Rolling => RollingItems.Ids,
        ModernGroup.Steam => SteamItems.Ids,
        ModernGroup.Rails => RailItems.Ids,
        ModernGroup.Rocks => [.. PeatItems.Ids, .. TreeSeedItems.Ids], // Torf und Baumsamen: im freien Bereich der Gruppe
        ModernGroup.Minerals => MineralItems.Ids,
        ModernGroup.Stainless => StainlessItems.Ids,
        ModernGroup.Ice => IceItems.Ids,
        ModernGroup.Waterlife => WaterlifeItems.Ids,
        ModernGroup.Earthen => EarthItems.Ids,
        ModernGroup.GunParts => GunItems.PartIds,
        ModernGroup.Guns => GunItems.GunIds,
        ModernGroup.Machining => MachiningItems.Ids,
        ModernGroup.GunMods => GunParts.ModIds,
        ModernGroup.GunFits => GunParts.FitIds,
        ModernGroup.GunAmmo => GunItems.AmmoIds,
        ModernGroup.Hives => HiveItems.Ids,
        ModernGroup.Apiary => ApiaryItems.Ids,
        ModernGroup.Bags => BagItems.Ids,
        _ => [],
    };

    /// <summary>Oberfläche <paramref name="k"/> (0–39) der Gruppe.</summary>
    public static int Tile(ModernGroup g, int k) => BlockRegistry.TileModern0 + (int)g * GroupTiles + k;

    /// <summary>Symbol eines Blocks oder Gegenstands. Es entsteht aus seinem Modell, solange die Gruppe keines malt.</summary>
    public static int IconTile(ushort id)
    {
        ushort item = ItemOf(id);
        var g = GroupOf(item)!.Value;
        if (g == ModernGroup.Late) return Content.LateTiles.Tile(KindAt(item)?.Tile ?? 0);
        if (g == ModernGroup.Pasture) return Content.Animals.PastureArt.First + Content.Animals.PastureArt.Shell;
        if (g == ModernGroup.Variant) return Content.VariantTiles.Tile(KindAt(item)?.Tile ?? 0);
        if (ShowsBodies(g)) return Tile(g, KindAt(item)?.Tile ?? (item == ItemIds.WoodRammer ? World.Earthen.TileRammer : 0)); // steht als Körper im Fach, Werkzeuge mit gezeichnetem Symbol
        int at = System.Array.IndexOf(Icons[(int)g], item);
        if (at < 0 || at >= GroupTiles - GroupSurfaces) throw new InvalidOperationException($"kein Platz für das Symbol von {item}");
        return Tile(g, GroupSurfaces + at);
    }

    // ---------------- Texte ----------------

    /// <summary>Kurztext im Nachschlagewerk, leer für alles andere.</summary>
    public static string Help(ushort id) => GroupOf(id) switch
    {
        ModernGroup.Glazing => GlazingItems.Help(ItemOf(id)),
        ModernGroup.Chips => ChipsItems.Help(ItemOf(id)),
        ModernGroup.Controls => ControlsItems.Help(ItemOf(id)),
        ModernGroup.Estate => EstateItems.Help(ItemOf(id)),
        ModernGroup.Cells => CellsItems.Help(ItemOf(id)),
        ModernGroup.Outfit => OutfitItems.Help(ItemOf(id)),
        ModernGroup.Boats => BoatItems.Help(ItemOf(id)),
        ModernGroup.Angling => AnglingItems.Help(ItemOf(id)),
        ModernGroup.Fishes => FishItems.Help(ItemOf(id)),
        ModernGroup.Harbor => HarborItems.Help(ItemOf(id)),
        ModernGroup.Works => WorksItems.Help(ItemOf(id)),
        ModernGroup.Prospect => ProspectItems.Help(ItemOf(id)),
        ModernGroup.Draft => DraftItems.Help(ItemOf(id)),
        ModernGroup.Larder => LarderItems.Help(ItemOf(id)),
        ModernGroup.Meals => MealItems.Help(ItemOf(id)),
        ModernGroup.Monsters => MonsterItems.Help(ItemOf(id)),
        ModernGroup.Masonry => MasonryItems.Help(ItemOf(id)),
        ModernGroup.Dyes => DyeItems.Help(ItemOf(id)),
        ModernGroup.Roofing => RoofingItems.Help(ItemOf(id)),
        ModernGroup.Decor => DecorItems.Help(ItemOf(id)),
        ModernGroup.Furniture => FurnitureItems.Help(ItemOf(id)),
        ModernGroup.Shelves => ShelfItems.Help(ItemOf(id)),
        ModernGroup.Rolling => RollingItems.Help(ItemOf(id)),
        ModernGroup.Steam => SteamItems.Help(ItemOf(id)),
        ModernGroup.Rails => RailItems.Help(ItemOf(id)),
        ModernGroup.Rocks => ItemRegistry.IsBlockId(id) ? Rocks.Help(ItemOf(id)) : PeatItems.Help(id) + TreeSeedItems.Help(id),
        ModernGroup.Minerals => MineralItems.Help(ItemOf(id)),
        ModernGroup.Stainless => StainlessItems.Help(ItemOf(id)),
        ModernGroup.Ice => IceItems.Help(ItemOf(id)),
        ModernGroup.Waterlife => WaterlifeItems.Help(ItemOf(id)),
        ModernGroup.Earthen => EarthItems.Help(ItemOf(id)),
        ModernGroup.GunParts or ModernGroup.Guns or ModernGroup.GunFits or ModernGroup.GunMods or ModernGroup.GunAmmo => GunItems.Help(ItemOf(id)),
        ModernGroup.Machining => MachiningItems.Help(ItemOf(id)),
        ModernGroup.Hives => HiveItems.Help(ItemOf(id)),
        ModernGroup.Apiary => ApiaryItems.Help(ItemOf(id)),
        ModernGroup.Bags => BagItems.Help(ItemOf(id)),
        ModernGroup.Late => Content.LateItems.Help(ItemOf(id)),
        ModernGroup.Variant => Content.VariantItems.Help(ItemOf(id)),
        ModernGroup.Pasture => Content.Animals.PastureBlocks.Help(ItemOf(id)),
        _ => "",
    };

    /// <summary>Zustand beim Anschauen („Lädt“, „Aus“), leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => GroupOf(id) switch
    {
        ModernGroup.Glazing => Glazing.Info(world, pos, id),
        ModernGroup.Chips => Chips.Info(world, pos, id),
        ModernGroup.Controls => Controls.Info(world, pos, id),
        ModernGroup.Estate => Estate.Info(world, pos, id),
        ModernGroup.Cells => Cells.Info(world, pos, id),
        ModernGroup.Outfit => Outfit.Info(world, pos, id),
        ModernGroup.Boats => Boats.Info(world, pos, id),
        ModernGroup.Angling => Angling.Info(world, pos, id),
        ModernGroup.Fishes => Fishes.Info(world, pos, id),
        ModernGroup.Harbor => Harbor.Info(world, pos, id),
        ModernGroup.Draft => Draft.Info(world, pos, id),
        ModernGroup.Larder => Larder.Info(world, pos, id),
        ModernGroup.Meals => Meals.Info(world, pos, id),
        ModernGroup.Charring => Charring.Info(world, pos, id),
        ModernGroup.Decor => Decor.Info(world, pos, id),
        ModernGroup.Furniture => Furniture.Info(world, pos, id),
        ModernGroup.Shelves => Shelves.Info(world, pos, id),
        ModernGroup.Rolling => Rolling.Info(world, pos, id),
        ModernGroup.Steam => Steam.Info(world, pos, id),
        ModernGroup.Rails => Rails.Info(world, pos, id),
        ModernGroup.Machining => MachineTools.Info(world, pos, id),
        ModernGroup.Late => Content.LateBlocks.Info(id),
        _ => "",
    };
}
