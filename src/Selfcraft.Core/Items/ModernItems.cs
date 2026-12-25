namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Moderne (Epoche 8): je Gruppe 40 Nummern (<see cref="World.ModernGroup"/>).</summary>
    public const int ModernGroupItems = 40;
    public const ushort ModernItemsFrom = 2320, ModernItemsTo = ModernItemsFrom + 42 * ModernGroupItems;
    public const ushort GlazingItemsFrom = ModernItemsFrom + 0 * ModernGroupItems; // 2320–2359: Glas, Fenster, Golderz
    public const ushort ChipsItemsFrom = ModernItemsFrom + 1 * ModernGroupItems; // 2360–2399: Silizium, Platinen, Löten, Solarzelle, Umspanner
    public const ushort ControlsItemsFrom = ModernItemsFrom + 2 * ModernGroupItems; // 2400–2439: Steuerkasten mit Fühlern, Beregner
    public const ushort EstateItemsFrom = ModernItemsFrom + 3 * ModernGroupItems; // 2440–2479: Ernte-Portal, Klimagerät, Gewächshaus, Pflanzerde
    public const ushort CellsItemsFrom = ModernItemsFrom + 4 * ModernGroupItems; // 2480–2481: Speicherzelle, Handterminal; ab 2482 die Stoffe aus der Natur (StuffItems)
    public const ushort OutfitItemsFrom = ModernItemsFrom + 5 * ModernGroupItems; // 2520–2559: Erzscanner, Stirnlampe, Betten, Fernwaffen und Heilmittel für Strom und Moderne
    public const ushort BoatItemsFrom = ModernItemsFrom + 6 * ModernGroupItems; // 2560–2599: Boote und ihre Teile
    public const ushort AnglingItemsFrom = ModernItemsFrom + 7 * ModernGroupItems; // 2600–2639: Angeln, Köder, Netze
    public const ushort FishItemsFrom = ModernItemsFrom + 8 * ModernGroupItems; // 2640–2679: Fische (die ersten nach FishKind) und Filets
    public const ushort HarborItemsFrom = ModernItemsFrom + 9 * ModernGroupItems; // 2680–2719: Hafen und Bootsgeräte (Echolot)
    public const ushort WorksItemsFrom = ModernItemsFrom + 10 * ModernGroupItems; // 2720–2759: Fabrikbau (Thomasmehl)
    public const ushort ProspectItemsFrom = ModernItemsFrom + 11 * ModernGroupItems; // 2760–2799: Erzsuche (ProspectItems)
    public const ushort DraftItemsFrom = ModernItemsFrom + 12 * ModernGroupItems; // 2800–2839: Zugtier (DraftItems)
    public const ushort LarderItemsFrom = ModernItemsFrom + 13 * ModernGroupItems; // 2840–2879: Vorrat (LarderItems)
    public const ushort MealItemsFrom = ModernItemsFrom + 14 * ModernGroupItems; // 2880–2919: Mahlzeiten (MealItems); 2920–2959: Meiler, noch ohne Gegenstände
    public const ushort MonsterItemsFrom = ModernItemsFrom + 16 * ModernGroupItems; // 2960–2999: Beute der Monster (MonsterItems)
    public const ushort MasonryItemsFrom = ModernItemsFrom + 17 * ModernGroupItems; // 3000–3039: Baustoffe (MasonryItems)
    public const ushort DyeItemsFrom = ModernItemsFrom + 18 * ModernGroupItems; // 3040–3079: Farben und gefärbtes Leinen (DyeItems)
    public const ushort RoofingItemsFrom = ModernItemsFrom + 19 * ModernGroupItems; // 3080–3119: Deckstoffe (RoofingItems)
    public const ushort DecorItemsFrom = ModernItemsFrom + 20 * ModernGroupItems; // 3120–3159: Schmuck (DecorItems)
    public const ushort FurnitureItemsFrom = ModernItemsFrom + 21 * ModernGroupItems; // 3160–3199: Möbel (FurnitureItems)
    public const ushort ShelfItemsFrom = ModernItemsFrom + 22 * ModernGroupItems; // 3200–3239: Ablagen (ShelfItems)
    public const ushort RollingItemsFrom = ModernItemsFrom + 23 * ModernGroupItems; // 3240–3279: Walzwerk (RollingItems)
    public const ushort SteamItemsFrom = ModernItemsFrom + 24 * ModernGroupItems; // 3280–3319: Dampf (SteamItems)
    public const ushort RailItemsFrom = ModernItemsFrom + 25 * ModernGroupItems; // 3320–3359: Lorenbahn (RailItems); 3360–3399: im Bereich des Gesteins, 3360–3371 Torf (PeatItems), 3372–3399 Baumsamen (TreeSeedItems)
    public const ushort MineralItemsFrom = ModernItemsFrom + 27 * ModernGroupItems; // 3400–3479: Erze (MineralItems); die Nummern ab 3440 sind die des Flusswassers, das keine Gegenstände hat
    public const ushort StainlessItemsFrom = ModernItemsFrom + 29 * ModernGroupItems; // 3480–3519: Edelstahl (StainlessItems)
    public const ushort IceItemsFrom = ModernItemsFrom + 30 * ModernGroupItems; // 3520–3559: Eis und Schnee (IceItems)
    public const ushort GunPartsFrom = ModernItemsFrom + 31 * ModernGroupItems; // 3560–3599: Rohstoffe und Rohteile der Fernwaffen (GunItems)
    public const ushort GunsFrom = ModernItemsFrom + 32 * ModernGroupItems; // 3600–3639: Fernwaffen, Teile für Bogen und Armbrust (GunItems)
    public const ushort GunFitsFrom = ModernItemsFrom + 33 * ModernGroupItems; // 3640–3679: Stahlläufe, spätere Schäfte, Visiere und Vorderschaftteile (GunParts)
    public const ushort GunModsFrom = ModernItemsFrom + 36 * ModernGroupItems; // 3760–3799: Läufe, Schäfte und Anbauteile der Fernwaffen (GunParts)
    public const ushort GunAmmoFrom = ModernItemsFrom + 37 * ModernGroupItems; // 3800–3839: Munition je Kaliber (GunAmmo)
    public const ushort WaterlifeItemsFrom = ModernItemsFrom + 34 * ModernGroupItems; // 3680–3719: Wasserwelt (WaterlifeItems)
    public const ushort HiveItemsFrom = ModernItemsFrom + 38 * ModernGroupItems; // 3840–3879: Rähmchen, Magazin, Wachsplatte (HiveItems)
    public const ushort ApiaryItemsFrom = ModernItemsFrom + 39 * ModernGroupItems; // 3880–3919: Imkerei (ApiaryItems)
    public const ushort EarthItemsFrom = ModernItemsFrom + 40 * ModernGroupItems; // 3920–3959: Bauen mit Erde (EarthItems)
    public const ushort BagItemsFrom = ModernItemsFrom + 41 * ModernGroupItems; // 3960–3999: Taschen und Rucksäcke (BagItems), die letzte Gruppe vor den Blöcken ab 4000

    // Werkstoffe, die mehrere Gruppen brauchen, stehen fest
    public const ushort Glass = GlazingItemsFrom, GoldIngot = GlazingItemsFrom + 1;
    public const ushort GlassBatch = GlazingItemsFrom + 2, RawPaneMold = GlazingItemsFrom + 3, PaneMold = GlazingItemsFrom + 4, GoldOre = GlazingItemsFrom + 5;
    public const ushort Silicon = ChipsItemsFrom, SiliconWafer = ChipsItemsFrom + 1, GoldWire = ChipsItemsFrom + 2, Chip = ChipsItemsFrom + 3,
        CircuitBoard = ChipsItemsFrom + 4, ControlBoard = ChipsItemsFrom + 5;
    public const ushort RailProfile = RollingItemsFrom, BoilerPlate = RollingItemsFrom + 1, SteelTube = RollingItemsFrom + 2;
    public const ushort Sphalerite = MineralItemsFrom, Bismuthinite = MineralItemsFrom + 1, Lignite = MineralItemsFrom + 2, Anthracite = MineralItemsFrom + 3;
    public const ushort MalachiteChunk = MineralItemsFrom + 4, LimoniteChunk = MineralItemsFrom + 5, MagnetiteChunk = MineralItemsFrom + 6; // gleich viel wert wie CopperNugget und IronOreChunk (Ores.MainChunk)
    public const ushort OreLump0 = MineralItemsFrom + 7, ZincLump = OreLump0 + 24, BismuthLump = ZincLump + 1; // 3407–3432: Klumpen, je Sorte vier Güten (OreLumps)
    public const ushort Chromite = MineralItemsFrom + 33, ChromiteLump = MineralItemsFrom + 34; // Chromitbrocken und sein Klumpen
    public const ushort Pyrite = MineralItemsFrom + 35, Galena = MineralItemsFrom + 36, Cerussite = MineralItemsFrom + 37; // Pyrit-, Bleiglanz- und Weißbleierzbrocken (die beiden letzten gleich viel wert)
    public const ushort OreLump1 = MineralItemsFrom + 38; // 3438–3449: Klumpen von Pyrit, Bleiglanz und Weißbleierz, je Sorte vier Güten (OreLumps)
}
