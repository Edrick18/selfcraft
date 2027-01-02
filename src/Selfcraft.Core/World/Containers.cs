using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Blöcke mit Inhalt.</summary>
public enum ContainerKind : byte
{
    None = 0,
    Campfire = 1,   // Brennstoff, Zutat, Ergebnis
    PitKiln = 2,    // vier Felder für ungebrannten Ton
    Vessel = 3,     // Vorratsgefäß, zwölf Felder
    Carcass = 4,    // Ausbeute eines ausgenommenen Kadavers (nur herausnehmen)
    Smelter = 5,    // Schmelzofen: Holzkohle, vier Felder Schmelzgut, Gussform, Ergebnis
    Chest = 6,      // Truhe, 16 Felder
    InputChest = 7, // Annahmetruhe: lagert alles Hineingelegte ins Lager
    OutputChest = 8,// Ausgabetruhe: hält einen Vorrat aus dem Lager
    Bloomery = 9,   // Rennofen: Holzkohle, Eisenerz, Luppe
    Forge = 10,     // Esse: Holzkohle, Erhitzen, Tiegel (Aufkohl-Felder seit Umbau Schritt 4 stillgelegt)
    Anvil = 11,     // Amboss: Werkstück, Ergebnis
    Cart = 12,      // Karren, 16 Felder

    // Meilenstein 5
    PowerSource = 13,  // Wasserrad, Windrad: nur Anzeige
    Mill = 14,         // Mühle: Eingang, Ergebnis
    Sawmill = 15,      // Sägewerk: Eingang, Ergebnis
    TripHammer = 16,   // Hammerwerk: Eingang, Ergebnis
    WireDrawer = 17,   // Drahtzieherei: Eingang, Ergebnis
    BlastFurnace = 18, // Hochofen (seit Hochofen-Weg B, Teil 2 der Herd im Bauwerk): Koks, Erz, Roheisen, Zuschlag, Schlacke
    Hopper = 19,       // Trichter, vier Felder
    SteamEngine = 20,  // Dampfmaschine: Brennstoff
    Pump = 21,         // Pumpe: nur Anzeige
    Grabber = 22,      // Greifer: nur Einstellung (Filter)
    StoragePort = 23,  // Lagerzugang: Einstellung (Sorte, Vorrat)
    StorageAlarm = 24, // Lagermelder: Einstellung (Sorte, Grenze)

    // Umbau Schritt 1: nur für das Nachschlagewerk, kein Block mit Inhalt
    Knapping = 25,     // Feuerstein klopfen
    ClayForming = 26,  // Ton formen

    // Umbau Schritt 2
    CastingMold = 27,  // Gussform am Boden: die Form als Gegenstand, dazu Metall, Menge und Temperatur (kein Fenster)
    Casting = 28,      // nur für das Nachschlagewerk: im Tiegel schmelzen und in die Form gießen

    // Umbau Schritt 4
    Cementation = 29,  // Zementierkiste im Zementationsofen: Brennstoff, Holzkohle zum Einpacken, vier Felder Eisen (wird zu Blasenstahl)
    GroundStorage = 30, // am Boden Abgestelltes: vier Viertel (oder ein großes Stück); daraus wird mit Gras, Stöcken und Brennstoff die Brenngrube
    FirepitBuild = 31,  // Feuerstelle im Bau: Trockengras und bis zu drei Feuerholz
    FirewoodPile = 32,  // Feuerholzstapel, auch glimmend als Meiler
    CharcoalPile = 33,  // Holzkohlehaufen

    // Vintage-Treue 3
    Henbox = 34,        // Legenest: drei Eier
    Trough = 35,        // Futtertrog: Körner für die Hühner

    // Vintage-Treue 7, Teil 4b
    Barrel = 36,        // Fass: Zutat, Ergebnis, Salz und versteckt die Flüssigkeit und das Eis (IceVessels.cs); MeltProgress = Drittel Liter Schneewasser

    // Hochofen-Weg B, Teil 1
    CokeOven = 37,      // Koksofen (die Tür im hohlen Würfel aus Feuerziegelmauer): Steinkohle, Koks

    // Hochofen-Weg B, Teil 3
    Finery = 38,        // Frischherd: Brennstoff, Roheisen, Fertig; Setting = Ziel (0 Schmiedeeisen, 1 Stahl)

    // Koch-Plan, Schritt 2
    Oven = 39,          // Lehmbackofen: Feuerholz und vier Plätze für Teig

    // Koch-Plan, Schritt 3
    BreadBoard = 40,    // Brotbrett: Scheibe, drei Beläge, Deckel; ohne Fenster
    FruitPress = 41,    // Obstpresse: Früchte im Korb, Eimer darunter; ohne Fenster
    Still = 42,         // Destille: Bier, Kühlwasser, Wodka; ohne Fenster
    Skep = 43, // Getränke, Teil 5: Bienenkorb (ohne Fenster)

    // Betten je Epoche
    BedChest = 44,      // Truhenbett: die Truhe am Fußende

    // Kochen je Epoche
    Stove = 45,         // Kochherd: Brennstoff, ein oder zwei Töpfe (Felder siehe Stoves)

    // Rüstungs-Baukasten
    ArmorStand = 46,    // Rüstungsständer: je Stelle und Schicht ein Feld, dazu eines zum Zerlegen (Felder siehe ArmorParts)
    SaddleBags = 202,   // Sattelzeug eines Reittiers: Sattel, Zaumzeug, Taschen und deren Ladung (Content/Riding/Tacks.cs)

    // Strom
    Generator = 47,     // Dynamo und Dampfgenerator: nur Anzeige
    Battery = 48,       // Akku: nur Anzeige, Ladung in Progress (das eine Feld ist versteckt und hält ihn im Spielstand)
    Motor = 49,         // Elektromotor: nur Anzeige
    ElectricFurnace = 50, // Elektroofen: Eingang, Ergebnis, zweite Zutat
    Fridge = 51,        // Kühlschrank: 16 Felder
    Charger = 52,       // Ladestation: zwei Elektrowerkzeuge

    ControlBox = 65,    // Steuerkasten: die Regel in Setting und Setting2 (ControlRule), was er zuletzt an Türen getan hat in Phase
    Gantry = 70,        // Ernte-Portal: Saatgut, Dünger, Ernte (Felder siehe Estate)
    Climate = 71,       // Klimagerät: Wunschtemperatur in Setting, Raumluft in Temperature (das eine Feld ist versteckt und hält sie im Spielstand)
    ScrewLift = 226,    // Archimedische Schraube: ein Feld, ohne Fenster (Content/Thrown)
    SpinningWheel = 227, // Paket Wool (227–229): Spinnrad: Material, Garn; Progress = laufender Gang; ohne Fenster
    Loom = 228,         // Gewichtswebstuhl und Trittwebstuhl: ebenso
    TextileMachine = 229, // Kardier-, Spinn-, Webmaschine und Walkmühle an der Welle: ebenso

    // Moderne, Nummern je Gruppe fest: Chips 60–64, Controls 65–69, Estate 70–74, Cells 75–79, Outfit 80–84, Glazing 85–89
    SolderTable = 60,   // Lötplatz: Platine, Chips, Zinn; ohne Fenster
    SolderRobot = 61,   // Lötautomat: Platinen, Chips, Zinn, Fertiges
    SolarPanel = 62,    // Solarzelle: nur Anzeige
    CellDrive = 75,     // Laufwerk: acht Speicherzellen
    CellStore = 76,     // Inhalt einer Speicherzelle, kein Block (GameServer.Cells.Book.cs)
    Crafter = 77,       // Fertiger: geholte Zutaten und Werkzeug, nur Anzeige
    BoatHold = 90,      // Laderaum eines Boots (Boote 90–94), kein Block: so viele Felder, wie BoatDef.Storage sagt
    FishTrap = 95,      // Reuse: Köder und Fang, ohne Fenster (Felder siehe Angling)
    StampMill = 100,    // Pochwerk: Eingang, Ergebnis
    SmokeRack = 120,    // Räuchergestell: je Haken ein Feld, ohne Fenster (Larder.Smoke.cs)
    SmokePan = 121,     // Räucherpfanne: das Holz darin, ohne Fenster
    SaltPan = 110,      // Siedepfanne: Meerwasser und Salz, ohne Fenster (Larder.Salt.cs)
    Desk = 145,         // Schreibtisch: die Schubladen (Furniture)
    DryRack = 130,      // Trockengestell: je Platz an den Stangen ein Feld, ohne Fenster (Larder.Drying.cs)
    FlowerPot = 146,    // Blumentopf: eine Pflanze, ohne Fenster (Decor.cs)
    Planter = 147,      // Blumenschale und Pflanzkübel: drei Pflanzen, ohne Fenster
    Shelf = 140,        // Regal: je Platz ein Feld, ohne Fenster (Ablagen 140–144, Shelves.cs)
    ToolWall = 141,     // Werkzeugwand, ebenso
    Showcase = 142,     // Vitrine, ebenso
    Cupboard = 143,     // Schrank: Lagerbehälter wie die Truhe
    Sign = 144,         // Schild: trägt nur seinen Text (ein leeres Feld, damit er gespeichert wird)
    RollingMill = 150,  // Walzwerk (150–154): glühende Barren, Fertiges, das noch nicht herauskonnte; Setting = Programm; ohne Fenster (Rolling.cs)
    SteamBoiler = 155,  // Dampfkessel: Brennstoff, dazu der Druck (Timer) (Dampf 155–159, Steam.cs)
    SteamHammer = 156,  // Dampfhammer: arbeitet auf dem Amboss unter ihm, sein Feld bleibt leer
    Radiator = 157,     // Heizkörper, ohne Fenster: merkt sich, um wie viel Grad er seinen Raum erwärmt hat (Timer)
    MineCart = 160,     // Lore: Felder wie eine Truhe, kein Block (Fahrzeuge der Lorenbahn 160–164)
    MineLoco = 161,     // Grubenlok: Brennstoff, kein Block; Wasser und Dampf in den Zahlen des Fensters
    Freezer = 165,      // Gefriertruhe (165–169 Edelstahl, Stainless.cs): 36 Felder, darin Temperature = Kälte
    Tank = 166,         // Edelstahltank: ein Feld mit der Flüssigkeit, die Stückzahl sind Liter; ohne Fenster
    IceChest = 170,     // Eistruhe (170–174 Kühlen ohne Strom, Icebox.cs): 16 Felder, dahinter das Eisfach
    IceCabinet = 171,   // Eisschrank: 36 Felder, dahinter das Eisfach
    Bucket = 173,       // Eimer am Boden: Flüssigkeit, Eisklumpen, Schnee, ohne Fenster; MeltProgress wie beim Fass (172 war der Eisbottich, bleibt frei)
    WeaponBench = 175,  // Waffenbank (175–179 Fernwaffen, WeaponBench.cs): die Teile des Bauplans, je eines ein Feld; Setting = Plan, Setting2 = Schritt; ohne Fenster
    Lathe = 180,        // Drehbank (180–184 Werkzeugmaschinen, MachineTools.cs): Rohling, zwei Zutaten, Fertiges, Späne; Setting = Programm, Setting2 = Rest
    CasePress = 181,    // Hülsenpresse, ebenso
    MillingMachine = 182, // Fräsmaschine: dieselben Felder, mit Fenster
    MachiningCenter = 183, // Fertigungszentrum, ebenso
    LogHive = 185,      // Klotzbeute (185–189 Bienenstöcke, Hives.cs): vier Waben; ohne Fenster. Progress = Bienen, Timer = Spieltag, Setting = Holz
    MagazineHive = 186, // Magazinbeute: acht Rähmchen je Magazin, sonst ebenso
    Extractor = 187,    // Honigschleuder: vier Rähmchen, Honig im Kessel, Eimer; ohne Fenster (Extracting)
    AutoHive = 188,     // Automatikbeute (AutoHives.cs): acht Waben, Honigtank, Eimer am Hahn; ohne Fenster. Sonst wie LogHive, Lit = Strom, Setting2 = angefangener Liter
    Swarm = 189,        // Bienenschwarm am Ast: ohne Fenster und Inhalt. Progress = Bienen, Timer = Spieltag, an dem er weiterzieht (Swarms)
    Bag = 190,          // Tasche oder Rucksack am Boden (Taschen 190–194, Bags.cs); Setting = welche, sie bestimmt die Zahl der Felder
    OreBag = 191,       // ebenso: nur Gestein, Erz, Mineralien, Metall
    Quiver = 192,       // nur Pfeile und Bolzen
    ToolBelt = 193,     // nur Werkzeug
    HerbBag = 194,      // nur Saatgut und Kräuter
    ReedBasket = 195,   // Standkorb aus Schilf (ReedBaskets.cs): acht Felder
    StrawBed = 196,     // Strohbeet (Pilzzucht 196–198, ShroomBeds.cs): Trockengras und Brut; ohne Fenster
    ShroomBox = 197,    // Pilzkasten: Kompost, Tiermist, Brut, Erde; ohne Fenster
    NotchedLog = 198,   // gekerbter Stamm: Brut und Siegel; ohne Fenster
    LargeChest = 232,   // Paket Chests (232–234, Stowage): große Truhe, zwei Blöcke; der Inhalt liegt in der linken Hälfte
    Crate = 233,        // Kiste: nur eine Sorte; Setting2 = Etikett
    MoldRack = 234,     // Formenständer: Gussformen und Schilde; ohne Fenster
    Thresher = 235,     // Dreschmaschine (FieldMachines): Garben, vier Felder Gedroschenes; Progress = die laufende Garbe; ohne Fenster
    FieldWinch = 236,   // Feldwinde: Mähmaschine am Seil, neun Felder Garben; Progress = Weg, Setting = WinchRun; ohne Fenster
    Churn = 246,        // Gruppe Wiese (246–249): Butterfass: Milch, Butter; Progress = gestampft, Timer = seit wann die Milch steht; ohne Fenster
    Bellows = 247,      // Gruppe Metall (247–249): Blasebalg von Hand: Setting = Stöße bisher, Progress = der laufende Stoß; ohne Fenster und Felder

    TrophyMount = 139,  // Paket Deko: Geweihhalterung, ein Stück daran; ohne Fenster
    TrophyFigure = 138, // Paket Deko: Galionsfigur am Boden, ohne Inhalt; Setting = Richtung + 1

    LargeTrough = 78,   // Paket Furnish (78–81): großer Futtertrog; das Futter liegt in der linken Hälfte; ohne Fenster
    TreasureChest = 79, // Gold- und Eulentruhe: vier Felder
    Amphora = 211,      // Content/Variants (211–214): Amphore, beschlagene Truhe, Schubladenschrank, Stahlschrank
    BoundChest = 212,
    DrawerCabinet = 213,
    Locker = 214,
    Dummy = 80,         // Schneiderpuppe: ein Feld je Rüstungsplatz, ohne Fenster
    Gomoku = 81,        // Spielbrett: je Kreuzung ein Stein, ohne Fenster

    // Zementationsofen wie in Vintage Story (CoffinFurnace)
    Coffin = 64,        // Steinsarg: Holzkohle zum Einpacken, vier Felder Eisen; die Kohle zum Heizen liegt als Haufen darunter
    BookShelf = 57,     // Paket Deco: Bücherregal, je Platz ein Buch, ohne Fenster (Content/Deco)
    ScrollRack = 58,    // ebenso: Schriftrollenregal
    BeehiveKiln = 217,  // Bienenkorbofen: die untere Hälfte der Ofentür trägt den Stand; ohne Fenster
    HouseCabinet = 240, // Paket House (240–245): Unterschrank, Schubladenschrank, Kommode
    HouseSmallCabinet = 241, // Hängeschrank, Nachttisch, Spiegelschrank
    WashingMachine = 243, // Waschmaschine: sechs Felder; Progress = Stand des Waschgangs
    HouseDisplay = 244, // Teller, Obstschale, Garderobe: was darauf liegt und daran hängt; ohne Fenster
}

/// <summary>Welche Blöcke Inhalt haben, wie viele Felder, und was in welches Feld darf.</summary>
public static class ContainerRules
{
    public const int FuelSlot = 0, InputSlot = 1, OutputSlot = 2;

    /// <summary>Feuerstelle und Esse: drei Felder wie bisher, dazu der Tiegel und vier Felder für seinen Inhalt (siehe <see cref="Casting"/>).</summary>
    public const int FireSlots = 8;

    /// <summary>Esse, Umbau Schritt 3: neuntes Feld zum Erhitzen von Barren, Luppen und Schmiedestücken für den Amboss.</summary>
    public const int ForgeHeatSlot = 8;

    /// <summary>Felder des Schmelzofens: Holzkohle, vier Felder Schmelzgut, Gussform, Ergebnis.</summary>
    public const int SmelterMeltFirst = 1, SmelterMeltSlots = 4, SmelterMoldSlot = 5, SmelterOutputSlot = 6;

    /// <summary>Felder des Ambosses.</summary>
    public const int AnvilInputSlot = 0, AnvilOutputSlot = 1;

    /// <summary>Truhe wie in Vintage Story; Karren und Lore tragen so viel wie eine Truhe.</summary>
    public const int ChestSlots = 16, CartSlots = ChestSlots;

    /// <summary>Felder der Maschinen (Mühle, Sägewerk, Hammerwerk, Drahtzieherei).</summary>
    public const int MachineInSlot = 0, MachineOutSlot = 1;

    /// <summary>Elektroofen: die zweite Zutat (Koks zum Quarz). Hinten angefügt, damit ältere Spielstände passen.</summary>
    public const int MachineExtraSlot = 2;

    /// <summary>Hochofen-Herd: Koks 0, Erz 1, Roheisen 2, Zuschlag 3 (Kalkstein, Kalk, Branntkalk), Schlacke 4, mehr Erz 5 und 6.</summary>
    public const int BlastFluxSlot = 3, BlastSlagSlot = 4;

    // Drei Erzfelder je Ofen, damit verschiedene Erze in denselben Brand passen; die neuen hinten, damit ältere Spielstände passen
    private static readonly int[] BloomeryIn = [InputSlot, 3, 4], BlastIn = [InputSlot, 5, 6], ElectricIn = [MachineInSlot, 3, 4], MachineIn = [MachineInSlot], OneIn = [InputSlot];

    /// <summary>Felder, in die das kommt, was der Ofen oder die Maschine verarbeitet (<see cref="BlockContainer.InputOf"/>).</summary>
    public static int[] InputSlots(ContainerKind kind) => kind switch
    {
        ContainerKind.Bloomery => BloomeryIn,
        ContainerKind.BlastFurnace => BlastIn,
        ContainerKind.ElectricFurnace => ElectricIn,
        _ => IsMachine(kind) ? MachineIn : OneIn,
    };

    /// <summary>Trichter, wie in Vintage Story.</summary>
    public const int HopperSlots = 4;

    /// <summary>
    /// Brenngrube (Vintage-Treue 1): die vier Viertel des Abgestellten (0–3), dann Trockengras, Stöcke und Brennstoff. Abgestelltes hat
    /// nur die vier Viertel.
    /// </summary>
    public const int GroundSlots = 4, KilnGrassSlot = 4, KilnSticksSlot = 5, KilnFuelSlot = 6;

    /// <summary>Feuerstelle: Feld 3 ist seit Vintage-Treue 1 frei (Tiegel und Kochtopf stehen im Feld „Garen“).</summary>
    public const int OldCrucibleSlot = 3;

    /// <summary>Zementierkiste: Brennstoff 0, Holzkohle zum Einpacken 1, Eisen 2–5.</summary>
    public const int CementPackSlot = 1, CementIronFirst = 2, CementIronSlots = 4; // je Feld ein Viertel der Füllung

    /// <summary>Kühlschrank: so viele Felder wie die Truhe, die so groß ist wie er.</summary>
    public const int FridgeSlots = ChestSlots;

    /// <summary>Koksofen: Steinkohle 0 (zugleich der Brennstoff), Koks 1.</summary>
    public const int CokeSlot = 1;

    /// <summary>Eine Maschine mit Eingang und Ergebnis, die mit Kraft läuft?</summary>
    public static bool IsMachine(ContainerKind kind) => kind is ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.ElectricFurnace or ContainerKind.StampMill;

    public static ContainerKind KindOf(ushort blockId) => (StorageParts.Is(blockId) ? StorageParts.Attached(blockId) : MachineFacings.Base(Clays.Base(blockId))) switch // Teil 3: jede Richtung wie die erste
    {
        BlockIds.Campfire or BlockIds.CampfireLit or BlockIds.CampfireEmbers => ContainerKind.Campfire,
        BlockIds.PitKiln or BlockIds.PitKilnLit or BlockIds.KilnGrass or BlockIds.KilnSticks => ContainerKind.PitKiln,
        BlockIds.GroundStorage => ContainerKind.GroundStorage,
        BlockIds.FirepitBuild or >= BlockIds.FirepitBuild1 and < BlockIds.FirepitBuild1 + 3 => ContainerKind.FirepitBuild,
        BlockIds.FirewoodPile or BlockIds.CharcoalPitLit or >= BlockIds.FirewoodPile1 and < BlockIds.FirewoodPile1 + Piles.Stages - 1 => ContainerKind.FirewoodPile,
        BlockIds.CharcoalPile => ContainerKind.CharcoalPile,
        BlockIds.Vessel => ContainerKind.Vessel,
        BlockIds.ReedBasket => ContainerKind.ReedBasket,
        BlockIds.ShroomBox => ContainerKind.ShroomBox,
        _ when ShroomBeds.IsBed(blockId) => ContainerKind.StrawBed,
        _ when ShroomLogs.Is(blockId) => ContainerKind.NotchedLog,
        _ when Content.DecoShelf.IsBookShelf(blockId) => ContainerKind.BookShelf,
        _ when Content.DecoShelf.IsRack(blockId) => ContainerKind.ScrollRack,
        _ when Content.JoineryIds.IsTallCase(blockId) => ContainerKind.Showcase, // Paket Joinery
        BlockIds.Henbox => ContainerKind.Henbox,
        BlockIds.Trough => ContainerKind.Trough,
        BlockIds.Smelter or BlockIds.SmelterLit => ContainerKind.Smelter,
        BlockIds.Chest => ContainerKind.Chest,
        _ when GroundPiles.IsPlace(blockId) => ContainerKind.GroundStorage,
        _ when Stowage.Is(blockId) => Stowage.KindOf(blockId), // Paket Chests
        _ when Content.FurnishIds.Is(blockId) => Content.FurnishIds.KindOf(blockId), // Paket Furnish
        _ when Content.HomeIds.Is(blockId) => Content.HomeIds.KindOf(blockId), // Paket Homeware
        _ when Content.HandIds.Is(blockId) => Content.Cabinets.Is(blockId) ? ContainerKind.Shelf : Content.Querns.IsNew(blockId) ? ContainerKind.Mill : ContainerKind.None, // Paket Handcraft
        _ when Content.PantryIds.Is(blockId) || Content.PantryIds.IsCupSet(blockId) => Content.PantryIds.KindOf(blockId), // Paket Pantry, auch das Kaffeegedeck aus dem Paket House
        _ when Content.HouseIds.Is(blockId) => Content.HouseIds.KindOf(blockId), // Paket House
        _ when Content.GardenIds.Is(blockId) => Content.GardenIds.KindOf(blockId), // Paket Garden
        _ when Content.Wool.WoolIds.Is(blockId) => Content.Wool.WoolIds.KindOf(blockId), // Paket Wool
        _ when Content.SteelIds.Is(blockId) => Content.SteelIds.KindOf(blockId), // Paket Steel
        _ when Content.LeisureIds.Is(blockId) => Content.LeisureIds.KindOf(blockId), // Paket Leisure
        _ when Content.KilnIds.Is(blockId) => Content.KilnIds.KindOf(blockId), // Paket Kiln
        _ when Content.HearthIds.IsFirebox(blockId) => Content.HearthIds.FireKind, // Paket Hearth: Kachelofen
        _ when Content.MusicIds.Is(blockId) => Content.MusicIds.KindOf(blockId), // Paket Music
        _ when Content.DyeingIds.KindOf(blockId) is { } dyer => dyer, // Paket Dyeing: Kessel, Küpe, Leine, Gestell, Haspel, Form
        _ when Content.PreserveIds.Is(blockId) => Content.PreserveIds.KindOf(blockId), // Paket Preserves
        _ when Content.PipeIds.Is(blockId) => Content.PipeIds.KindOf(blockId), // Paket Pipeline
        _ when Content.GameIds.Is(blockId) => Content.GameIds.KindOf(blockId), // Paket Games
        _ when Content.StudioIds.Is(blockId) => Content.StudioIds.KindOf(blockId), // Paket Writing: Kamera, Presse, Rahmen
        _ when Content.Thrown.ScrewLift.Is(blockId) => ContainerKind.ScrewLift,
        _ when Meadow.IsChurn(blockId) => ContainerKind.Churn, // Gruppe Wiese
        _ when Metalwork.IsHandBellows(blockId) => ContainerKind.Bellows, // Gruppe Metall
        _ when FieldMachines.IsThresher(blockId) => ContainerKind.Thresher,
        _ when FieldMachines.IsWinch(blockId) => ContainerKind.FieldWinch,
        _ when Content.TrophyIds.IsMount(blockId) => ContainerKind.TrophyMount, // Paket Deko
        _ when Content.TrophyIds.IsFigurehead(blockId) => ContainerKind.TrophyFigure,
        _ when RuinChests.Is(blockId) => ContainerKind.Chest,
        _ when Modern.KindAt(blockId) is { } modern => modern.Container,
        _ when Electrics.Is(blockId) => Electrics.KindOf(blockId),
        _ when Sleeping.Of(blockId) is { Storage: > 0 } && Sleeping.IsFoot(blockId) => ContainerKind.BedChest,
        BlockIds.InputChest => ContainerKind.InputChest,
        BlockIds.OutputChest => ContainerKind.OutputChest,
        BlockIds.Bloomery or BlockIds.BloomeryLit => ContainerKind.Bloomery,
        BlockIds.Forge or BlockIds.ForgeLit => ContainerKind.Forge,
        var anvil when Anvils.Is(anvil) => ContainerKind.Anvil,
        BlockIds.WaterWheel or BlockIds.Windmill or >= BlockIds.RotorFirst and <= BlockIds.RotorLast or >= BlockIds.WheelBuildFirst and <= BlockIds.WheelBuildLast
            or >= BlockIds.SailFirst and <= BlockIds.SailLast
            => ContainerKind.PowerSource,
        BlockIds.Millstone => ContainerKind.Mill, // aus anderen Gesteinen: Paket Handcraft unten
        BlockIds.Sawmill => ContainerKind.Sawmill,
        BlockIds.TripHammer => ContainerKind.TripHammer,
        BlockIds.WireDrawer => ContainerKind.WireDrawer,
        BlockIds.BlastHearth or BlockIds.BlastHearthLit => ContainerKind.BlastFurnace, // Teil 2: das Gebläse hat keinen Inhalt mehr
        BlockIds.Hopper => ContainerKind.Hopper, // Schritt 6: die Rutsche ist kein Behälter mehr
        BlockIds.SteamEngine or BlockIds.SteamEngineLit => ContainerKind.SteamEngine,
        BlockIds.Pump => ContainerKind.Pump,
        >= BlockIds.Grabber and < BlockIds.Grabber + 4 => ContainerKind.Grabber,
        BlockIds.StoragePort => ContainerKind.StoragePort,
        BlockIds.StorageAlarm or BlockIds.StorageAlarmOn => ContainerKind.StorageAlarm,
        BlockIds.CastingMold or BlockIds.CastingMoldHot => ContainerKind.CastingMold,
        BlockIds.CementationFurnace or BlockIds.CementationFurnaceLit => ContainerKind.Cementation,
        Content.OreIds.StoneCoffin or Content.OreIds.StoneCoffinLit => ContainerKind.Coffin,
        BlockIds.Barrel => ContainerKind.Barrel,
        BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatch or Content.OreIds.OpenHatchLit => ContainerKind.CokeOven,
        >= Content.OreIds.KilnDoor and < Content.OreIds.KilnDoor + Doors.States / 2 => ContainerKind.BeehiveKiln, // nur die untere Hälfte
        BlockIds.FineryForge or BlockIds.FineryForgeLit => ContainerKind.Finery,
        >= BlockIds.ClayOven and < BlockIds.ClayOvenHot + 4 => ContainerKind.Oven,
        >= BlockIds.BreadBoard and < BlockIds.BreadBoard + 4 => ContainerKind.BreadBoard,
        >= BlockIds.FruitPress and < BlockIds.FruitPressDown + 4 => ContainerKind.FruitPress,
        >= BlockIds.Still and < BlockIds.StillBoiling + 4 => ContainerKind.Still,
        >= BlockIds.Skep and < BlockIds.SkepFull + 4 => ContainerKind.Skep,
        >= BlockIds.StoveFrom and < BlockIds.StoveEnd => ContainerKind.Stove,
        >= BlockIds.ArmorStand and < BlockIds.ArmorStand + 4 => ContainerKind.ArmorStand, // nur der untere Block
        _ => ContainerKind.None,
    };

    public static int SlotCount(ContainerKind kind) => kind switch
    {
        ContainerKind.Campfire => FireSlots,
        ContainerKind.PitKiln => KilnFuelSlot + 1,
        ContainerKind.BeehiveKiln => 1, // unbelegt: Behälter ohne Plätze werden nicht gespeichert
        ContainerKind.GroundStorage => GroundSlots,
        ContainerKind.FirepitBuild => 2,
        ContainerKind.FirewoodPile or ContainerKind.CharcoalPile => 1,
        ContainerKind.Vessel => 12,
        ContainerKind.ReedBasket => ReedBaskets.Slots,
        ContainerKind.Henbox => Entities.Chickens.HenboxSlots,
        ContainerKind.Trough or ContainerKind.LargeTrough => 1,
        ContainerKind.TreasureChest => 4,
        ContainerKind.Amphora => Content.VariantBlocks.AmphoraSlots,
        ContainerKind.BoundChest => Content.VariantBlocks.BoundSlots,
        ContainerKind.DrawerCabinet => Content.VariantBlocks.DrawerSlots,
        ContainerKind.Locker => Content.VariantBlocks.LockerSlots,
        ContainerKind.Dummy => ArmorRules.Slots,
        ContainerKind.Gomoku => Content.Gomoku.Points,
        ContainerKind.Carcass => Entities.Remains.LootSlots,
        ContainerKind.Smelter => 7,
        ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.OutputChest => ChestSlots,
        ContainerKind.BedChest => Sleeping.ByKey("chest_bed").Storage,
        ContainerKind.Desk => Furniture.DeskSlots,
        ContainerKind.Bloomery => 5,
        ContainerKind.Forge => FireSlots + 1,
        ContainerKind.CastingMold => 3, // zwei Formen und der Inhalt der zweiten
        ContainerKind.Anvil => 2,
        ContainerKind.Cart or ContainerKind.MineCart => CartSlots,
        ContainerKind.MineLoco => 1,
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.StampMill => 2,
        ContainerKind.ElectricFurnace => MachineExtraSlot + 3,
        ContainerKind.SolderTable => Soldering.TinSlot + 1,
        ContainerKind.SolderRobot => Soldering.OutSlot + 1,
        ContainerKind.Battery => 1,
        ContainerKind.ControlBox => 1, // versteckt: Behälter ohne Plätze werden nicht gespeichert
        ContainerKind.Fridge => FridgeSlots,
        ContainerKind.Charger => 2,
        ContainerKind.CellDrive => Cells.DriveSlots,
        ContainerKind.CellStore => Cells.CellKinds,
        ContainerKind.Crafter => Cells.CrafterSlots,
        ContainerKind.BlastFurnace => BlastSlagSlot + 3,
        ContainerKind.Hopper => HopperSlots,
        ContainerKind.ScrewLift => 1,
        ContainerKind.SteamEngine => 1,
        ContainerKind.Cementation or ContainerKind.Coffin => CementIronFirst + CementIronSlots, // beim Sarg bleibt Feld 0 leer
        ContainerKind.Barrel => Barrels.Slots,
        ContainerKind.CokeOven => 2,
        ContainerKind.Finery => 3,
        ContainerKind.Oven => Baking.FirstSlot + Baking.Slots,
        ContainerKind.BreadBoard => Sandwiches.Slots,
        ContainerKind.FruitPress => Drinks.Slots,
        ContainerKind.Still => Distilling.Slots,
        ContainerKind.Skep => 1, // unbelegt: Behälter ohne Plätze werden nicht gespeichert
        ContainerKind.Stove => Stoves.SlotCount,
        ContainerKind.ArmorStand => ArmorParts.StandSlots,
        ContainerKind.Gantry => Estate.GantrySlots,
        ContainerKind.Climate => 1,
        ContainerKind.BoatHold => Boats.All.Max(b => b.Storage), // das größte; das Fenster zeigt nur die des Boots
        ContainerKind.FishTrap => Angling.TrapSlots,
        ContainerKind.SmokeRack or ContainerKind.DryRack => Larder.Hooks,
        ContainerKind.SmokePan => 1,
        ContainerKind.SaltPan => Larder.PanSlots,
        ContainerKind.FlowerPot => 1,
        ContainerKind.StrawBed => ShroomBeds.BedSlots,
        ContainerKind.ShroomBox => ShroomBeds.BoxSlots,
        ContainerKind.NotchedLog => ShroomLogs.Slots,
        ContainerKind.BookShelf => Content.DecoShelf.BookPlaces,
        ContainerKind.ScrollRack => Content.DecoShelf.RackPlaces,
        ContainerKind.Planter => 3,
        ContainerKind.Shelf or ContainerKind.ToolWall or ContainerKind.Showcase => Shelves.PlacesOf(kind),
        ContainerKind.Cupboard => Shelves.CupboardSlots,
        ContainerKind.Sign => 1,
        ContainerKind.RollingMill => 2,
        ContainerKind.SteamBoiler or ContainerKind.SteamHammer or ContainerKind.Radiator => 1,
        ContainerKind.Freezer => Stainless.FreezerSlots,
        ContainerKind.LargeChest => Stowage.LargeChestSlots,
        ContainerKind.Crate => Stowage.CrateSlots,
        ContainerKind.MoldRack => Stowage.RackSlots,
        ContainerKind.TrophyMount or ContainerKind.TrophyFigure => 1,
        ContainerKind.Tank => 1,
        ContainerKind.Bucket => IceVessels.BucketSlots,
        ContainerKind.IceChest => Icebox.ChestSlots + 1,
        ContainerKind.IceCabinet => Icebox.CabinetSlots + 1,
        ContainerKind.WeaponBench => WeaponBench.Slots,
        ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter => MachineTools.Slots,
        ContainerKind.LogHive => Hives.LogCombs,
        ContainerKind.MagazineHive => Hives.MagazineSlots,
        ContainerKind.Extractor => Extracting.Slots,
        ContainerKind.Churn => Churning.Slots,
        ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine => Content.Wool.WoolWorks.Slots,
        ContainerKind.Thresher => FieldMachines.ThresherSlots,
        ContainerKind.FieldWinch => FieldMachines.WinchSlots,
        ContainerKind.Bellows => 0,
        ContainerKind.AutoHive => AutoHives.Slots,
        ContainerKind.Swarm => 1, // unbelegt wie beim Korb
        ContainerKind.HouseCabinet => 16, // Paket House
        ContainerKind.HouseSmallCabinet => 8,
        ContainerKind.WashingMachine => Content.Laundry.Slots,
        ContainerKind.HouseDisplay => 4,
        _ when Bags.Is(kind) => Bags.All.Where(b => b.Container == kind).Max(b => b.Slots), // die größte; das Fenster zeigt die Felder der Tasche
        ContainerKind.SaddleBags => Content.Riding.Mounts.Slots,
        Content.GardenIds.GrillKind => Content.GardenRules.GrillSlots,
        Content.SteelIds.PuddlingKind => Content.Puddling.Slots,
        Content.SteelIds.ConverterKind => Content.Converting.Slots,
        Content.SteelIds.MoldKind => 1,
        Content.LeisureIds.TankKind => Content.LeisureRules.TankSlots,
        Content.LeisureIds.SnowmanKind => Content.Snowmen.Slots,
        Content.KilnIds.WheelKind or Content.KilnIds.FurnaceKind or Content.KilnIds.LehrKind or Content.KilnIds.MarverKind => Content.KilnIds.SlotsOf(kind), // Paket Kiln
        Content.HearthIds.FireKind => 1, // Kachelofen: der Brennstoff
        Content.MusicIds.PlayerKind => 1, // Paket Music: die Platte
        Content.PantryIds.Kind => 1,
        _ when Content.DyeingIds.IsKind(kind) => Content.DyeingIds.Slots(kind), // Paket Dyeing
        Content.PreserveIds.KettleKind => Content.Canning.Places,
        Content.PreserveIds.SeamerKind => Content.CanLine.Slots,
        Content.PipeIds.SenderBox => Content.PipeIds.SenderSlots, // Paket Pipeline
        Content.PipeIds.ReceiverBox => Content.PipeIds.ReceiverSlots,
        Content.PipeIds.CapsuleBox => 1,
        _ when Content.GameIds.IsKind(kind) => Content.GameIds.SlotsOf(kind), // Paket Games
        Content.StudioIds.WorksKind => Content.StudioWorks.Slots,
        Content.StudioIds.WallKind => 1,
        Content.GardenIds.MailboxKind => Content.GardenRules.MailSlots,
        Content.GardenIds.RainBarrelKind or Content.GardenIds.WellKind => 1,
        _ => 0,
    };

    public static string Title(ContainerKind kind) => kind switch
    {
        ContainerKind.Campfire => "Feuerstelle",
        ContainerKind.PitKiln => "Brenngrube",
        ContainerKind.Vessel => "Vorratsgefäß",
        ContainerKind.ReedBasket => "Standkorb",
        ContainerKind.Henbox => "Legenest",
        ContainerKind.Trough => "Futtertrog",
        ContainerKind.LargeTrough => "Großer Futtertrog",
        ContainerKind.TreasureChest => "Schatztruhe",
        ContainerKind.Amphora => "Amphore",
        ContainerKind.BoundChest => "Beschlagene Truhe",
        ContainerKind.DrawerCabinet => "Schubladenschrank",
        ContainerKind.Locker => "Stahlschrank",
        ContainerKind.Dummy => "Schneiderpuppe",
        ContainerKind.Gomoku => "Gomoku-Brett",
        ContainerKind.Carcass => "Ausbeute",
        ContainerKind.Smelter => "Schmelzofen",
        ContainerKind.Chest => "Truhe",
        ContainerKind.LargeChest => "Große Truhe",
        ContainerKind.Crate => "Kiste",
        ContainerKind.MoldRack => "Formenständer",
        ContainerKind.TrophyMount => "Geweihhalterung",
        ContainerKind.TrophyFigure => "Galionsfigur",
        ContainerKind.BedChest => "Truhenbett",
        ContainerKind.Desk => "Schreibtisch",
        ContainerKind.InputChest => "Annahmetruhe",
        ContainerKind.OutputChest => "Ausgabetruhe",
        ContainerKind.Bloomery => "Rennofen",
        ContainerKind.Forge => "Esse",
        ContainerKind.Anvil => "Amboss",
        ContainerKind.Cart => "Karren",
        ContainerKind.MineCart => "Lore",
        ContainerKind.MineLoco => "Grubenlok",
        ContainerKind.BoatHold => "Laderaum",
        ContainerKind.PowerSource => "Kraftquelle",
        ContainerKind.Mill => "Mühle",
        ContainerKind.Sawmill => "Sägewerk",
        ContainerKind.TripHammer => "Hammerwerk",
        ContainerKind.WireDrawer => "Drahtzieherei",
        ContainerKind.StampMill => "Pochwerk",
        ContainerKind.BlastFurnace => "Hochofen",
        ContainerKind.Hopper => "Trichter",
        ContainerKind.ScrewLift => "Archimedische Schraube",
        ContainerKind.SteamEngine => "Dampfmaschine",
        ContainerKind.Pump => "Pumpe",
        ContainerKind.Grabber => "Greifer",
        ContainerKind.StoragePort => "Lagerzugang",
        ContainerKind.StorageAlarm => "Lagermelder",
        ContainerKind.Knapping => "Klopfen",
        ContainerKind.ClayForming => "Ton",
        ContainerKind.CastingMold => "Gussform",
        ContainerKind.Casting => "Tiegel und Gussform",
        ContainerKind.Cementation => "Zementationsofen",
        ContainerKind.Coffin => "Steinsarg",
        ContainerKind.GroundStorage => "Abgestelltes",
        ContainerKind.FirepitBuild => "Feuerstelle im Bau",
        ContainerKind.FirewoodPile => "Feuerholzstapel",
        ContainerKind.CharcoalPile => "Holzkohlehaufen",
        ContainerKind.Barrel => "Fass",
        ContainerKind.CokeOven => "Koksofen",
        ContainerKind.BeehiveKiln => "Bienenkorbofen",
        ContainerKind.Finery => "Frischherd",
        ContainerKind.Oven => "Lehmbackofen",
        ContainerKind.BreadBoard => "Brotbrett",
        ContainerKind.FruitPress => "Obstpresse",
        ContainerKind.Still => "Destille",
        ContainerKind.Skep => "Bienenkorb",
        ContainerKind.Stove => "Herd", // das Fenster nimmt den Namen des Herds vom Block (Stoves.Of)
        ContainerKind.ArmorStand => "Rüstungsständer",
        ContainerKind.SaddleBags => "Sattelzeug",
        ContainerKind.Generator => "Stromerzeuger",
        ContainerKind.Battery => "Akku",
        ContainerKind.ControlBox => "Steuerkasten",
        ContainerKind.Motor => "Elektromotor",
        ContainerKind.ElectricFurnace => "Elektroofen",
        ContainerKind.Fridge => "Kühlschrank",
        ContainerKind.Charger => "Ladestation",
        ContainerKind.SolderTable => "Lötplatz",
        ContainerKind.SolderRobot => "Lötautomat",
        ContainerKind.SolarPanel => "Solarzelle",
        ContainerKind.CellDrive => "Laufwerk",
        ContainerKind.Crafter => "Fertiger",
        ContainerKind.Gantry => "Ernte-Portal",
        ContainerKind.Climate => "Klimagerät",
        ContainerKind.FishTrap => "Reuse",
        ContainerKind.SmokeRack => "Räuchergestell",
        ContainerKind.SmokePan => "Räucherpfanne",
        ContainerKind.SaltPan => "Siedepfanne",
        ContainerKind.DryRack => "Trockengestell",
        ContainerKind.FlowerPot => "Blumentopf",
        ContainerKind.StrawBed => "Strohbeet",
        ContainerKind.ShroomBox => "Pilzkasten",
        ContainerKind.NotchedLog => "Stamm mit Kerben",
        ContainerKind.BookShelf => "Bücherregal",
        ContainerKind.ScrollRack => "Schriftrollenregal",
        ContainerKind.Planter => "Pflanzkübel",
        ContainerKind.Shelf => "Regal",
        ContainerKind.ToolWall => "Werkzeugwand",
        ContainerKind.Showcase => "Vitrine",
        ContainerKind.Cupboard => "Schrank",
        ContainerKind.Sign => "Schild",
        ContainerKind.RollingMill => "Walzwerk",
        ContainerKind.SteamBoiler => "Dampfkessel",
        ContainerKind.SteamHammer => "Dampfhammer",
        ContainerKind.Radiator => "Heizkörper",
        ContainerKind.Freezer => "Gefriertruhe",
        ContainerKind.Tank => "Edelstahltank",
        ContainerKind.Bucket => "Holzeimer",
        ContainerKind.IceChest => "Eistruhe",
        ContainerKind.IceCabinet => "Eisschrank",
        ContainerKind.WeaponBench => "Waffenbank",
        _ when MachineTools.ToolOf(kind) is { } tool => Machining.Info(tool).Name,
        ContainerKind.LogHive => "Klotzbeute",
        ContainerKind.MagazineHive => "Magazinbeute",
        ContainerKind.Extractor => "Honigschleuder",
        ContainerKind.Churn => "Butterfass",
        ContainerKind.SpinningWheel => "Spinnrad",
        ContainerKind.Loom => "Webstuhl",
        ContainerKind.TextileMachine => "Spinnerei und Weberei",
        ContainerKind.Bellows => "Blasebalg",
        ContainerKind.Thresher => "Dreschmaschine",
        ContainerKind.FieldWinch => "Feldwinde",
        Content.GardenIds.GrillKind => "Grill",
        Content.SteelIds.PuddlingKind => "Puddelofen",
        Content.SteelIds.ConverterKind => "Konverter",
        Content.SteelIds.MoldKind => "Kokille",
        Content.LeisureIds.TankKind => "Glasbecken",
        Content.LeisureIds.SnowmanKind => "Schneemann",
        Content.MusicIds.PlayerKind => "Plattenspieler",
        Content.KilnIds.WheelKind => "Töpferscheibe",
        Content.KilnIds.FurnaceKind => "Glasmacherofen",
        Content.KilnIds.LehrKind => "Kühlofen",
        Content.KilnIds.MarverKind => "Marmorplatte",
        Content.HearthIds.FireKind => "Kachelofen",
        Content.PantryIds.Kind => "Küchengerät",
        Content.DyeingIds.KettleKind => "Färbekessel",
        Content.DyeingIds.VatKind => "Waidküpe",
        Content.DyeingIds.LineKind => "Wäscheleine",
        Content.DyeingIds.TrayKind => "Raupengestell",
        Content.DyeingIds.ReelKind => "Seidenhaspel",
        Content.DyeingIds.MouldKind => "Seifenform",
        Content.PreserveIds.KettleKind => "Einkochkessel",
        Content.PreserveIds.SeamerKind => "Falzmaschine",
        Content.PipeIds.TapBox => "Anschluss für Flüssigkeiten",
        Content.PipeIds.SenderBox => "Sendestation",
        Content.PipeIds.ReceiverBox => "Empfangsstation",
        Content.PipeIds.CapsuleBox => "Büchse",
        Content.GameIds.BoardKind => "Spielbrett",
        Content.GameIds.BowlingKind => "Kugelkasten",
        Content.GameIds.ScoreKind => "Ergebnistafel",
        Content.GameIds.TargetKind => "Zielscheibe",
        Content.StudioIds.WorksKind => "Kamera und Presse",
        Content.StudioIds.WallKind => "Rahmen",
        Content.GardenIds.MailboxKind => "Briefkasten",
        Content.GardenIds.RainBarrelKind => "Regentonne",
        Content.GardenIds.WellKind => "Brunnen",
        ContainerKind.AutoHive => "Automatikbeute",
        ContainerKind.Swarm => "Bienenschwarm",
        ContainerKind.HouseCabinet => "Schrank", // das Fenster nimmt den Namen vom Block
        ContainerKind.HouseSmallCabinet => "Schränkchen",
        ContainerKind.WashingMachine => "Waschmaschine",
        ContainerKind.Bag => "Tasche", // das Fenster nimmt den Namen vom Block
        ContainerKind.OreBag => "Erztasche",
        ContainerKind.Quiver => "Köcher",
        ContainerKind.ToolBelt => "Werkzeuggürtel",
        ContainerKind.HerbBag => "Saatguttasche",
        _ => "",
    };

    /// <summary>Die vier einfachen Lager aus Content/Variants.</summary>
    public static bool IsVariant(ContainerKind kind) => kind is ContainerKind.Amphora or ContainerKind.BoundChest or ContainerKind.DrawerCabinet or ContainerKind.Locker;

    /// <summary>
    /// Lagert die Art Dinge, die das Lager (Lagerbrett) einsehen kann? Kühlschrank, Gefriertruhe und die Möbel mit Eisfach auch, eingelagert wird dort aber
    /// nur, was verdirbt (sonst füllte das Lager sie mit Steinen).
    /// </summary>
    public static bool IsStorage(ContainerKind kind) => IsVariant(kind) || kind is ContainerKind.Chest or ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Fridge or ContainerKind.Cupboard or ContainerKind.Freezer
        or ContainerKind.IceChest or ContainerKind.IceCabinet or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet;

    /// <summary>
    /// Aus welchen Lagerbehältern ein Herd mit Automatik von daneben nimmt und wohin er legt: die, aus denen ein Greifer alles
    /// nehmen darf (<see cref="OutputSlots"/>).
    /// </summary>
    public static bool IsPantry(ContainerKind kind) => IsVariant(kind) || kind is ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.OutputChest
        or ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Hopper or ContainerKind.Henbox or ContainerKind.Fridge or ContainerKind.Cupboard or ContainerKind.Freezer
        or ContainerKind.IceChest or ContainerKind.IceCabinet or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet;

    /// <summary>
    /// Ein einfacher Behälter: nichts als gleiche Felder, ohne Feuer, Fortschritt und Einstellung, die man zum Umräumen braucht. Nur solche stehen in einem
    /// Nebenfenster (GameServer.Windows.cs).
    /// </summary>
    public static bool IsPlain(ContainerKind kind) => IsVariant(kind) || kind is ContainerKind.Chest or ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Cupboard or ContainerKind.BedChest or ContainerKind.Desk
        or ContainerKind.Fridge or ContainerKind.Freezer or ContainerKind.Cart or ContainerKind.BoatHold or ContainerKind.MineCart
        or ContainerKind.Carcass or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet or Content.GardenIds.MailboxKind || Items.Bags.Is(kind);

    /// <summary>
    /// Ein Lager, das heute weniger Felder hat als in alten Spielständen: Was nicht mehr hineinpasst, wartet darin und rückt nach, sobald ein Feld frei wird
    /// (<see cref="BlockContainer.TakeUpSpill"/>). Taschen werfen es stattdessen aus.
    /// </summary>
    public static bool KeepsSurplus(ContainerKind kind) => IsStore(kind) && !Items.Bags.Is(kind);

    /// <summary>Nichts als gleiche Felder, in die alles darf, was die Art nimmt; auch Truhen und Trichter, die von selbst arbeiten.</summary>
    public static bool IsStore(ContainerKind kind) => IsPlain(kind) || kind is ContainerKind.InputChest or ContainerKind.OutputChest or ContainerKind.Hopper
        or ContainerKind.SaddleBags; // Satteltaschen: „Alles nehmen“ und Sortieren lassen das Sattelzeug dran

    /// <summary>Hat der Block Feuer (Feuerbohrer zündet an)?</summary>
    public static bool HasFire(ContainerKind kind) =>
        kind is ContainerKind.Campfire or ContainerKind.PitKiln or ContainerKind.Smelter or ContainerKind.Bloomery or ContainerKind.Forge
            or ContainerKind.BlastFurnace or ContainerKind.SteamEngine or ContainerKind.Cementation or ContainerKind.CokeOven or ContainerKind.Finery
            or ContainerKind.Oven or ContainerKind.Stove or ContainerKind.SteamBoiler;

    /// <summary>
    /// Felder, die das Fenster nicht zeigt: Seit Umbau Schritt 4 kohlt die Esse nicht mehr auf (Stahl kommt aus dem
    /// Zementationsofen); was in alten Welten noch darin lag, gibt das Öffnen zurück. Am Herd alles, was <paramref name="station"/>
    /// nicht hat (ohne Angabe nur Feld 3).
    /// </summary>
    public static bool SlotHidden(ContainerKind kind, int slot, StoveKind? station = null) =>
        kind == ContainerKind.Stove && (slot == Stoves.UnusedSlot || station is not null && !Stoves.UsesSlot(station, slot))
        || kind == ContainerKind.Forge && slot is InputSlot or OutputSlot || kind == ContainerKind.Campfire && slot == OldCrucibleSlot
        || kind == ContainerKind.Barrel && slot is Barrels.LiquidSlot or Barrels.IceSlot or Barrels.SnowSlot // Flüssigkeit und Eis zeigt der Hinweis, nicht ein Feld
        || kind is ContainerKind.Battery or ContainerKind.Climate
        || kind == ContainerKind.ControlBox
        || kind is ContainerKind.SteamHammer or ContainerKind.Radiator
        || kind == ContainerKind.TripHammer; // das Hammerwerk arbeitet auf dem Amboss, in seine Felder geht nichts

    /// <summary>Beschriftung eines Feldes, leer bei gleichartigen Feldern.</summary>
    public static string SlotLabel(ContainerKind kind, int slot) => kind switch
    {
        ContainerKind.Campfire => slot switch
        {
            FuelSlot => "Brennstoff",
            InputSlot => "Garen",
            OutputSlot => "Fertig",
            OldCrucibleSlot => "",
            _ => "Im Gefäß",
        },
        ContainerKind.Smelter => slot switch
        {
            FuelSlot => "Holzkohle",
            SmelterMoldSlot => "Gussform",
            SmelterOutputSlot => "Fertig",
            _ => "Schmelzgut",
        },
        ContainerKind.Bloomery => slot switch { FuelSlot => "Holzkohle", OutputSlot => "Luppe", _ => "Eisenerz" },
        ContainerKind.Forge => slot switch
        {
            FuelSlot => "Holzkohle",
            InputSlot => "Eisen",
            OutputSlot => "Stahl",
            Casting.CrucibleSlot => "Tiegel",
            ForgeHeatSlot => "Erhitzen",
            _ => "Im Tiegel",
        },
        ContainerKind.Anvil => slot == AnvilInputSlot ? "Werkstück" : "Fertig",
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.ElectricFurnace or ContainerKind.StampMill =>
            slot == MachineOutSlot ? "Fertig" : slot == MachineExtraSlot ? "Zugabe" : "Eingang",
        ContainerKind.SolderRobot => slot switch { Soldering.BoardSlot => "Platine", Soldering.ChipSlot => "Chips", Soldering.TinSlot => "Zinn", _ => "Fertig" },
        ContainerKind.BlastFurnace => slot switch
        {
            FuelSlot => "Brennstoff", OutputSlot => "Roheisen", BlastFluxSlot => "Zuschlag", BlastSlagSlot => "Schlacke", _ => "Eisenerz",
        },
        ContainerKind.SteamEngine or ContainerKind.SteamBoiler or ContainerKind.MineLoco => "Brennstoff",
        ContainerKind.Crafter => slot == Cells.CrafterToolSlot ? "Werkzeug" : "",
        ContainerKind.Cementation => slot switch { FuelSlot => "Brennstoff", CementPackSlot => "Packkohle", _ => "Eisen" },
        ContainerKind.Coffin => slot == CementPackSlot ? "Packkohle" : "Eisen",
        ContainerKind.Barrel => slot switch { Barrels.InputSlot => "Zutat", Barrels.OutputSlot => "Fertig", Larder.BarrelSaltSlot => "Salz", _ => "" },
        ContainerKind.CokeOven => slot == FuelSlot ? "Kohle" : "Koks",
        ContainerKind.Oven => slot == Baking.FuelSlot ? "Feuerholz" : "Backen",
        ContainerKind.Finery => slot switch { FuelSlot => "Brennstoff", InputSlot => "Roheisen", _ => "Fertig" },
        ContainerKind.Stove => slot == Stoves.FuelSlot ? "Brennstoff"
            : Stoves.IsPotInput(slot) ? "Garen"
            : Stoves.IsPotOutput(slot) ? "Fertig"
            : Stoves.IsContent(slot) ? "Im Gefäß" : "",
        ContainerKind.SaddleBags => slot switch { Content.Riding.Mounts.SaddleSlot => "Sattel", Content.Riding.Mounts.BridleSlot => "Zaumzeug", Content.Riding.Mounts.BagsSlot => "Taschen", Content.Riding.Mounts.BlanketSlot => "Satteldecke",
            Content.Riding.Mounts.MedallionSlot => "Medaillon", Content.Riding.Mounts.PillionSlot => "Sozius", Content.Riding.Mounts.LanternSlot => "Laterne",
            Content.Riding.Mounts.RightHolder => "Halter rechts", Content.Riding.Mounts.LeftHolder => "Halter links", _ => "" },
        ContainerKind.ArmorStand => slot == ArmorParts.WholeSlot ? "Zerlegen"
            : ArmorParts.OnHelm(ArmorParts.SpotOfSlot(slot)) ? ArmorParts.SpotName(ArmorParts.SpotOfSlot(slot))
            : ArmorParts.LayerName(ArmorParts.LayerOfSlot(slot)),
        ContainerKind.IceChest or ContainerKind.IceCabinet => slot == Icebox.IceSlot(kind) ? "Eis" : "",
        ContainerKind.Gantry => slot < Estate.SeedSlots ? "Saatgut" : slot < Estate.HarvestFrom ? "Dünger" : "Ernte",
        ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter =>
            slot switch { MachineTools.BlankSlot => "Rohling", MachineTools.OutSlot => "Fertig", MachineTools.SwarfSlot => "Späne", _ => "Zutat" },
        _ => "",
    };

    /// <summary>Darf dieser Gegenstand in das Feld gelegt werden?</summary>
    public static bool Accepts(ContainerKind kind, int slot, ushort itemId) => kind switch
    {
        ContainerKind.SaddleBags => Content.Riding.Tacks.Fits(slot, itemId),
        Content.GardenIds.MailboxKind => true, // Paket Garden
        Content.SteelIds.PuddlingKind => Content.Puddling.Fits(slot, itemId), // Paket Steel
        Content.SteelIds.ConverterKind => Content.Converting.Fits(slot, itemId),
        Content.SteelIds.MoldKind => false,
        Content.LeisureIds.TankKind or Content.LeisureIds.SnowmanKind => false, // nur von außen, mit der Hand
        Content.KilnIds.FurnaceKind => slot == Content.Glassworks.FuelSlot ? Content.Glassworks.Fuels(itemId) : Content.Glassworks.Melts(itemId), // Paket Kiln
        Content.KilnIds.LehrKind => slot == Content.Glassworks.FuelSlot && FireRules.FuelSeconds(itemId) > 0, // Glas kommt nur von der Pfeife
        Content.KilnIds.WheelKind or Content.KilnIds.MarverKind => false,
        Content.HearthIds.FireKind => FireRules.FuelSeconds(itemId) > 0, // Paket Hearth
        Content.MusicIds.PlayerKind => false, // Platten legt man von Hand auf
        Content.PantryIds.Kind => false, // Paket Pantry ebenso
        >= Content.DyeingIds.KettleKind and <= Content.DyeingIds.MouldKind => false, // Paket Dyeing: ebenso
        Content.PreserveIds.KettleKind => Content.PreserveIds.IsFilled(itemId), // Paket Preserves
        Content.PreserveIds.SeamerKind => Content.CanLine.Accepts(slot, itemId),
        Content.PipeIds.SenderBox => true, // Paket Pipeline
        Content.PipeIds.ReceiverBox or Content.PipeIds.TapBox => false, // was ankommt, legt der Server hinein
        _ when Content.GameIds.IsKind(kind) => false, // Paket Games: nur von außen
        Content.StudioIds.WorksKind or Content.StudioIds.WallKind => false, // der Server legt ein, was passt
        Content.GardenIds.GrillKind or Content.GardenIds.RainBarrelKind or Content.GardenIds.WellKind => false, // nur von außen
        ContainerKind.Campfire => slot switch
        {
            FuelSlot => FireRules.FuelSeconds(itemId) > 0,
            InputSlot => FireRules.Cooked(itemId) != 0 && !GrowBags.IsRaw(itemId) || Cooking.IsFireVessel(itemId),
            OutputSlot or OldCrucibleSlot => false,
            _ => Casting.FitsCrucible(itemId) || Cooking.IsIngredient(itemId),
        },
        // Brenngrube und Abgestelltes füllt man von außen (Umschalt + Rechtsklick), nicht über ein Fenster
        ContainerKind.PitKiln or ContainerKind.GroundStorage or ContainerKind.FirepitBuild or ContainerKind.FirewoodPile or ContainerKind.CharcoalPile
            or ContainerKind.BreadBoard or ContainerKind.FruitPress or ContainerKind.Still or ContainerKind.Skep
            or ContainerKind.SmokeRack or ContainerKind.SmokePan or ContainerKind.DryRack or ContainerKind.FlowerPot or ContainerKind.Planter
            or ContainerKind.Shelf or ContainerKind.ToolWall or ContainerKind.Showcase or ContainerKind.Sign or ContainerKind.Tank
            or ContainerKind.LogHive or ContainerKind.MagazineHive or ContainerKind.Extractor or ContainerKind.Churn or ContainerKind.Bellows or ContainerKind.AutoHive or ContainerKind.Swarm
            or ContainerKind.StrawBed or ContainerKind.ShroomBox or ContainerKind.NotchedLog or ContainerKind.BookShelf or ContainerKind.ScrollRack or ContainerKind.TrophyMount or ContainerKind.TrophyFigure
            or ContainerKind.Dummy or ContainerKind.Gomoku or ContainerKind.HouseDisplay or ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine or ContainerKind.Thresher or ContainerKind.FieldWinch => false,
        ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet => true, // Paket House
        ContainerKind.WashingMachine => Content.Laundry.Washable(itemId),
        ContainerKind.Oven => slot == Baking.FuelSlot ? DeadWoodItems.IsFirewood(itemId) : Baking.Fits(itemId),
        ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.OutputChest or ContainerKind.Cart or ContainerKind.BedChest or ContainerKind.Desk
            or ContainerKind.Fridge or ContainerKind.BoatHold or ContainerKind.Cupboard or ContainerKind.MineCart or ContainerKind.Freezer or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest
            or ContainerKind.Amphora or ContainerKind.BoundChest or ContainerKind.DrawerCabinet or ContainerKind.Locker => true,
        ContainerKind.Charger => ElectricItems.IsPowered(itemId),
        ContainerKind.CellDrive => itemId == ItemIds.StorageCell,
        ContainerKind.CellStore => itemId != ItemIds.StorageCell,
        ContainerKind.Gantry => Estate.GantryAccepts(slot, itemId),
        ContainerKind.Henbox => itemId is ItemIds.Egg or ItemIds.FertileEgg,
        ContainerKind.Trough => Farming.IsFeedFor(Entities.EntityKind.Chicken, itemId)
                                || Entities.Livestock.All.Any(l => l.UsesTrough && Entities.Livestock.EatsFromTrough(l.Kind, itemId))
                                   && ItemRegistry.Get(itemId).Food?.Group != FoodGroup.Protein, // Vintage-Treue 7: Schweine und Schafe; Fleisch nur vom Boden
        ContainerKind.LargeTrough => Entities.Livestock.All.Any(l => l.UsesTrough && Entities.Livestock.ReachesLargeTrough(l.Kind) && Entities.Livestock.EatsFromTrough(l.Kind, itemId))
                                     && ItemRegistry.Get(itemId).Food?.Group != FoodGroup.Protein,
        ContainerKind.Smelter => slot switch
        {
            FuelSlot => itemId == ItemIds.Charcoal,
            SmelterMoldSlot => Metals.MoldOf(itemId) is not null,
            SmelterOutputSlot => false,
            _ => Metals.MeltUnits(itemId, out _) > 0,
        },
        ContainerKind.Bloomery => slot switch
        {
            FuelSlot => Smithing.IsBloomeryFuel(itemId),
            OutputSlot => false,
            _ => Ores.IsIronChunk(itemId) || itemId == Content.OreIds.MeteorChunk || MetalItems.BloomeryScrap.Contains(itemId) || Content.GlazeIds.GlassFrom(itemId) != 0, // Meteoreisen; Quarz wird zu Glas
        },
        ContainerKind.Forge => slot switch
        {
            FuelSlot => Smithing.IsForgeFuel(itemId),
            InputSlot or OutputSlot => false, // seit Umbau Schritt 4: Stahl im Zementationsofen
            Casting.CrucibleSlot => itemId is ItemIds.Crucible or ItemIds.CrucibleMolten,
            ForgeHeatSlot => Forging.HeatMetal(itemId) is not null,
            _ => Casting.CanMelt(itemId),
        },
        // Seit Umbau Schritt 3 legt man das Stück mit Rechtsklick auf den Amboss; Fenster legen nichts hinein. Greifer, Band und Trichter
        // beschicken ihn nur vor einem Hammerwerk (GameServer.FeedAnvil).
        ContainerKind.Anvil => false,
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.ElectricFurnace or ContainerKind.StampMill =>
            slot == MachineExtraSlot ? Mechanics.IsExtra(kind, itemId) : slot != MachineOutSlot && Mechanics.RecipeFor(kind, itemId) is not null,
        ContainerKind.SolderRobot => Soldering.Fits(slot, itemId), // den Lötplatz belegt man von Hand
        ContainerKind.BlastFurnace => slot switch
        {
            FuelSlot => FireRules.IsBlastFuel(itemId), // Teil 2: nur Koks und Anthrazit werden heiß genug
            BlastFluxSlot => Mechanics.IsBlastFlux(itemId),
            OutputSlot or BlastSlagSlot => false,
            _ => Ores.IsIronChunk(itemId),
        },
        ContainerKind.Hopper or ContainerKind.ScrewLift => true,
        ContainerKind.IceChest or ContainerKind.IceCabinet => slot == Icebox.IceSlot(kind) == Melting.Is(itemId), // ins Eisfach nur Eis, in die Felder alles andere
        ContainerKind.SteamEngine or ContainerKind.SteamBoiler => FireRules.FuelSeconds(itemId) > 0,
        ContainerKind.MineLoco => BoatEngine.FuelOf(itemId) > 0,
        ContainerKind.Cementation => slot switch
        {
            FuelSlot => FireRules.IsCementFuel(itemId),
            CementPackSlot => Smithing.IsCementPack(itemId),
            _ => itemId == Metals.Ingot(Metal.Iron),
        },
        ContainerKind.Coffin => slot == CementPackSlot ? Smithing.IsCementPack(itemId) : slot >= CementIronFirst && itemId == Metals.Ingot(Metal.Iron),
        ContainerKind.Barrel => slot == Barrels.InputSlot && (Barrels.IsIngredient(itemId) || Larder.CureOf(itemId) is not null || Dairy.IsStarter(itemId))
                                || slot == Larder.BarrelSaltSlot && itemId == ItemIds.Salt || IceVessels.Fits(kind, slot, itemId),
        ContainerKind.Bucket => IceVessels.Fits(kind, slot, itemId),
        ContainerKind.CokeOven => slot == FuelSlot && Smithing.CokePerBatch(itemId) > 0,
        ContainerKind.Finery => slot == FuelSlot ? FireRules.IsFineryFuel(itemId) : slot == InputSlot && itemId == ItemIds.PigIron,
        // Herd: keine Tiegel; was der einzelne Herd nicht hat, weist BlockContainer.AcceptsHere ab
        // Teig, rohe Pastete, roher Kuchen und Keimkorn gehören in den Lehmbackofen, nicht auf den Herd
        ContainerKind.Stove => slot == Stoves.FuelSlot ? FireRules.FuelSeconds(itemId) > 0
            : Stoves.IsPotInput(slot) ? FireRules.Cooked(itemId) != 0 && !Baking.NotForStoves(itemId) || Content.Cookware.IsPot(itemId) || Cooking.IsPotMeal(itemId)
            : Stoves.IsContent(slot) && Cooking.IsIngredient(itemId),
        _ when MachineTools.ToolOf(kind) is { } tool => MachineTools.FitsAny(tool, slot, itemId), // beim gewählten Programm entscheidet BlockContainer.AcceptsHere
        ContainerKind.Bag => true,
        ContainerKind.OreBag => Bags.Fits(BagUse.Ore, itemId),
        ContainerKind.Quiver => Bags.Fits(BagUse.Ammo, itemId),
        ContainerKind.ToolBelt => Bags.Fits(BagUse.Tools, itemId),
        ContainerKind.HerbBag => Bags.Fits(BagUse.Herbs, itemId),
        _ => false,
    };

    /// <summary>
    /// Aus welchen Feldern Trichter, Rutschen und Greifer etwas herausnehmen: bei Öfen und Maschinen nur das Ergebnis,
    /// bei Truhen, Gefäßen, Karren und Trichtern alles.
    /// </summary>
    public static IEnumerable<int> OutputSlots(ContainerKind kind) => kind switch
    {
        ContainerKind.Campfire or ContainerKind.Bloomery or ContainerKind.Forge => [OutputSlot],
        ContainerKind.BlastFurnace => [OutputSlot, BlastSlagSlot],
        ContainerKind.Smelter => [SmelterOutputSlot],
        ContainerKind.Anvil => [AnvilOutputSlot],
        ContainerKind.Barrel => [Barrels.OutputSlot],
        ContainerKind.CokeOven => [CokeSlot],
        ContainerKind.Finery => [OutputSlot],
        ContainerKind.Stove => [Stoves.PotOutputA, Stoves.PotOutputB],
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.TripHammer or ContainerKind.WireDrawer or ContainerKind.ElectricFurnace or ContainerKind.StampMill
            or ContainerKind.RollingMill => [MachineOutSlot],
        ContainerKind.SolderRobot => [Soldering.OutSlot],
        Content.SteelIds.PuddlingKind => [Content.Puddling.BloomSlot, Content.Puddling.SlagSlot], // Paket Steel
        Content.SteelIds.ConverterKind => [Content.Converting.SlagSlot],
        Content.SteelIds.MoldKind => [0],
        Content.PreserveIds.KettleKind => [0, 1, 2, 3], // Paket Preserves
        Content.PreserveIds.SeamerKind => [Content.CanLine.OutSlot, Content.CanLine.OutSlot + 1],
        _ when Content.GameIds.IsKind(kind) => [], // Paket Games
        Content.StudioIds.WorksKind => [Content.StudioWorks.Out],
        Content.StudioIds.WallKind => [],
        Content.KilnIds.WheelKind => [Content.PotteryWheel.OutSlot], // Paket Kiln
        Content.PipeIds.ReceiverBox => Enumerable.Range(0, Content.PipeIds.ReceiverSlots), // Paket Pipeline
        Content.PipeIds.SenderBox or Content.PipeIds.TapBox => [],
        Content.MusicIds.PlayerKind => [], // Paket Music: auch abnehmen nur von Hand
        Content.KilnIds.FurnaceKind or Content.KilnIds.LehrKind or Content.KilnIds.MarverKind => [], // was fertig gekühlt ist, weiß der Server (GameServer.Outlets.cs)
        Content.HearthIds.FireKind => [], // Paket Hearth
        ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet => Enumerable.Range(0, SlotCount(kind)), // Paket House
        ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter => [MachineTools.OutSlot, MachineTools.SwarfSlot],
        ContainerKind.Gantry => Enumerable.Range(Estate.HarvestFrom, Estate.HarvestSlots),
        // Hier liegt auch Unfertiges in denselben Feldern; was davon fertig ist, weiß der Server (GameServer.Outlets.cs)
        ContainerKind.Oven => Enumerable.Range(Baking.FirstSlot, Baking.Slots),
        ContainerKind.Cementation or ContainerKind.Coffin => Enumerable.Range(CementIronFirst, CementIronSlots),
        ContainerKind.WashingMachine or ContainerKind.SmokeRack or ContainerKind.DryRack => Enumerable.Range(0, SlotCount(kind)),
        ContainerKind.FishTrap => Enumerable.Range(Angling.TrapBaitSlot + 1, SlotCount(kind) - Angling.TrapBaitSlot - 1),
        ContainerKind.Churn => [Churning.ButterSlot],
        ContainerKind.FruitPress => [Drinks.BucketSlot],
        ContainerKind.Thresher => Enumerable.Range(FieldMachines.FirstOut, FieldMachines.ThresherSlots - FieldMachines.FirstOut),
        ContainerKind.FieldWinch => Enumerable.Range(FieldMachines.FirstSheaf, FieldMachines.WinchSlots - FieldMachines.FirstSheaf),
        ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.OutputChest or ContainerKind.Cart
            or ContainerKind.Hopper or ContainerKind.Henbox or ContainerKind.Fridge or ContainerKind.Cupboard or ContainerKind.MineCart or ContainerKind.Freezer or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.ScrewLift => Enumerable.Range(0, SlotCount(kind)),
        _ when IsVariant(kind) => Enumerable.Range(0, SlotCount(kind)),
        ContainerKind.IceChest or ContainerKind.IceCabinet => Enumerable.Range(0, Icebox.IceSlot(kind)), // das Eis bleibt darin
        _ => [], // auch die Ladestation: ein Greifer nähme das Werkzeug halb geladen wieder heraus
    };

    /// <summary>Kann ein Spieler etwas hineinlegen (Ausbeute und brennende Brenngrube nicht)?</summary>
    public static bool TakeOnly(ContainerKind kind) => kind == ContainerKind.Carcass;

    /// <summary>
    /// Höchstens so viele Stück je Feld (im Kochtopf 6 je Zutat, wie in Vintage Story; am Herd so viele, wie
    /// <paramref name="station"/> Portionen kocht). Ins Feld „Garen“ passt nur ein leerer Kochtopf.
    /// </summary>
    public static int SlotLimit(ContainerKind kind, ushort itemId, int slot = -1, StoveKind? station = null) =>
        kind == ContainerKind.ArmorStand ? 1
        : kind is ContainerKind.Cementation or ContainerKind.Coffin && slot >= CementIronFirst && slot < CementIronFirst + CementIronSlots ? Smithing.CementCharge / CementIronSlots
        : kind == ContainerKind.CellStore ? Cells.CellPieces
        : kind is ContainerKind.Dummy or ContainerKind.Gomoku ? 1
        : kind is ContainerKind.Trough or ContainerKind.LargeTrough ? Entities.Chickens.TroughRoom(itemId)
        : kind == ContainerKind.Henbox ? 1
        : kind == ContainerKind.Oven ? (slot == Baking.FuelSlot ? Baking.MaxWood : Baking.PerSpot(itemId))
        : kind == ContainerKind.Barrel && slot == Barrels.InputSlot ? Larder.CureOf(itemId) is { } cure ? Larder.CureLimit(cure) : Barrels.InputRoom(itemId)
        : Content.Cookware.IsPot(itemId) && (kind == ContainerKind.Campfire && slot == InputSlot || kind == ContainerKind.Stove && Stoves.IsPotInput(slot)) ? 1
        : itemId == ItemIds.Crucible && Casting.HasCrucible(kind) && slot == VesselSlot(kind) ? 1 // im Feuer steht immer nur ein Tiegel
        : IsCrucibleContent(kind, slot) && Casting.CanMelt(itemId) ? Casting.SlotRoom(itemId)
        : (kind == ContainerKind.Campfire && slot >= Casting.ContentFirst || kind == ContainerKind.Stove && Stoves.IsContent(slot)) && Cooking.IsIngredient(itemId)
            ? (Cooking.IsPotBucket(itemId) || Barrels.IsBucket(itemId) ? 1 // Eimer stapeln sich nie, auch nicht die mit Säure oder Chromsulfat
                : (station?.Servings ?? Cooking.MaxServings) * Content.Chemistry.ChemistryPot.PerServing(itemId))
        : kind is ContainerKind.PitKiln or ContainerKind.GroundStorage && slot is >= 0 and < GroundSlots
            ? System.Math.Max(1, GroundPiles.Layout(itemId).PerSpot)
        : kind == ContainerKind.SaddleBags && Content.Riding.Mounts.IsGear(slot) ? 1
        : ItemRegistry.MaxStack(itemId);

    /// <summary>Ein Feld unter dem Tiegel, in dem liegt, was schmelzen soll.</summary>
    public static bool IsCrucibleContent(ContainerKind kind, int slot) =>
        Casting.HasCrucible(kind) && slot >= Casting.ContentFirst && slot < Casting.ContentFirst + Casting.ContentSlots;

    /// <summary>
    /// Gefäß im Feuer (Tiegel oder Kochtopf), dessen Inhalt in den vier Feldern darunter liegt. Der Herd hat zwei Kochstellen; hier
    /// steht die erste (für beide siehe <see cref="ContentUnder"/>).
    /// </summary>
    public static int VesselSlot(ContainerKind kind) => kind is ContainerKind.Campfire or ContainerKind.Stove ? InputSlot : Casting.CrucibleSlot;

    /// <summary>Erstes Inhaltsfeld unter dem Gefäß im Feld <paramref name="slot"/>, −1, wenn dort kein Gefäß mit Inhalt stehen kann.</summary>
    public static int ContentUnder(ContainerKind kind, int slot) =>
        kind == ContainerKind.Stove ? (Stoves.IsPotInput(slot) ? Stoves.ContentFirst(Stoves.PotOf(slot)) : -1)
        : Casting.HasCrucible(kind) && slot == VesselSlot(kind) ? Casting.ContentFirst
        : -1;
}

/// <summary>
/// Was ein Herd mit Automatik an einer Kochstelle nachlegt: entweder Bratgut (<paramref name="Roast"/>, nicht 0) oder die Zutaten
/// eines Kochtopfs (<paramref name="Recipe"/>: je Inhaltsfeld Sorte und Stückzahl).
/// </summary>
public sealed record StoveMemory(ushort Roast, ItemStack[] Recipe);

/// <summary>Inhalt und Zustand eines Blocks mit Inhalt (nur am Server).</summary>
public sealed class BlockContainer
{
    public BlockContainer(BlockPos pos, ContainerKind kind, ItemStack[]? slots = null)
    {
        Pos = pos;
        Kind = kind;
        Slots = slots ?? Enumerable.Repeat(ItemStack.Empty, ContainerRules.SlotCount(kind)).ToArray();
    }

    /// <summary>Laderaum: So viele Felder, wie das Boot hat.</summary>
    public BlockContainer(BoatDef boat)
    {
        Kind = ContainerKind.BoatHold;
        Slots = Enumerable.Repeat(ItemStack.Empty, boat.Storage).ToArray();
    }

    /// <summary>Abgestellte Tasche: so viele Felder, wie sie hat, mit ihrem Inhalt.</summary>
    public BlockContainer(BlockPos pos, BagDef bag, ItemStack[]? inside = null)
    {
        Pos = pos;
        Kind = bag.Container;
        Setting = bag.Id;
        Slots = inside ?? new ItemStack[bag.Slots];
    }

    public BlockPos Pos { get; internal set; } // nur der Inhalt einer Speicherzelle zieht um
    public ContainerKind Kind { get; }
    public ItemStack[] Slots { get; }

    /// <summary>Regal und Schrank aus Teilen: je Feld, wo das Stück steht (<see cref="ShelfSpot"/>, gepackt); 0 = noch nirgends, dann findet der Server ihm einen Platz.</summary>
    public int[]? Spots { get; set; }

    /// <summary>Am Boden: das Stück, an dem gerade jemand arbeitet, und wie weit es ist. Wird nicht gespeichert, dann fängt man von vorn an.</summary>
    public GroundWork.Progress? Work { get; set; }

    /// <summary>Brennt gerade (Feuerstelle, Brenngrube).</summary>
    public bool Lit { get; set; }

    /// <summary>Restliche und volle Brenndauer des aktuellen Brennstoffs (Feuerstelle).</summary>
    public double BurnLeft { get; set; }
    public double BurnTotal { get; set; }

    /// <summary>Fortschritt beim Braten oder Brennen, 0..1 (am Herd der von Topf A).</summary>
    public double Progress { get; set; }

    /// <summary>Herd: Fortschritt von Topf B, 0..1.</summary>
    public double Progress2 { get; set; }

    /// <summary>Herd mit Automatik: was er je Kochstelle (A, B) von selbst nachlegt; null = nichts gemerkt.</summary>
    public StoveMemory?[] Memory { get; } = new StoveMemory?[2];

    /// <summary>
    /// Inhalt aus Feldern eines alten Spielstands, die es nicht mehr gibt. Beim Herd fällt er im nächsten Takt heraus, bei der Tasche mit ihr zu Boden; in Lagern
    /// wartet er, bis Platz wird (<see cref="TakeUpSpill"/>).
    /// </summary>
    public List<ItemStack>? Spill { get; set; }

    /// <summary>Beim Laden: Was über den Feldern lag, kommt in freie Felder, der Rest wartet.</summary>
    public void Overfill(IEnumerable<ItemStack> more)
    {
        Spill = more.Where(s => !s.IsEmpty).ToList() is { Count: > 0 } rest ? rest : null;
        TakeUpSpill();
    }

    /// <summary>Lager mit mehr Inhalt als Feldern (<see cref="ContainerRules.KeepsSurplus"/>): Was wartet, rückt in die freien Felder nach.</summary>
    public void TakeUpSpill()
    {
        if (Spill is null || !ContainerRules.KeepsSurplus(Kind)) return;
        Spill = [.. Spill.Select(Insert).Where(s => !s.IsEmpty)];
        if (Spill.Count == 0) Spill = null;
    }

    /// <summary>Räuchergestell und Trockengestell: was sie sich zu ihren Haken merken, null bei allem anderen.</summary>
    public SmokeState? Smoke { get; set; }

    /// <summary>Lötplatz: was auf der Platine schon gelötet ist, null, solange nichts.</summary>
    public SolderJob? Solder { get; set; }

    /// <summary>Paket Games: Stand der Partie, der Kegel, der Tafel oder der Scheibe (<see cref="Content.TableMatch.Pack"/> und Verwandte), null, solange nichts war.</summary>
    public byte[]? Game { get; set; }

    /// <summary>Schild: was darauf steht, Zeilen mit <c>\n</c> getrennt (<see cref="Signs.Clean"/>).</summary>
    public string Text { get; set; } = "";

    /// <summary>Herd mit Automatik: worauf er gerade wartet, leer, wenn auf nichts. Wird nicht gespeichert.</summary>
    public string Waiting { get; set; } = "";

    /// <summary>
    /// Elektroherd: Vorratsbehälter in seiner Reichweite, die nächsten zuerst; wann sie gesucht wurden und wann er den nächsten Versuch
    /// macht, wenn etwas fehlte (Sekunden des Servers). Wird nicht gespeichert.
    /// </summary>
    public List<BlockPos> Pantries { get; } = [];
    public double PantriesAt { get; set; } = double.NegativeInfinity;
    public double RetryAt { get; set; }

    /// <summary>
    /// Herd: welcher es ist, nach dem Block an <see cref="Pos"/> (sonst null). Der Server setzt ihn beim Holen des Behälters und vor
    /// jedem Takt; ohne ihn gelten alle Felder außer 3 und die gewöhnlichen Grenzen. Wird nicht gespeichert.
    /// </summary>
    public StoveKind? Station { get; set; }

    public bool IsEmpty => Slots.All(s => s.IsEmpty);

    /// <summary>Angesammelte Bruchteile von Spielminuten, um die Essen im Gefäß langsamer verdirbt.</summary>
    public double SpoilCarry { get; set; }

    /// <summary>Flüssiges Metall im Schmelzofen in Einheiten (ein Erzbrocken = 1, ein Barren = 2).</summary>
    public int MeltCopper { get; set; }
    public int MeltTin { get; set; }
    public int MeltBronze { get; set; }

    /// <summary>Was der Schmelzofen gerade tut (0 nichts, 1 schmelzen, 2 gießen); wechselt es, beginnt der Fortschritt neu.</summary>
    public int Phase { get; set; }

    /// <summary>
    /// Temperatur in Grad Celsius: bei Feuerstelle und Esse die des Feuers, bei der Gussform am Boden die des Metalls darin.
    /// 0 heißt noch nie geheizt (gilt als Umgebungstemperatur).
    /// </summary>
    public double Temperature { get; set; }

    /// <summary>Feuerstelle und Esse: Temperatur des Tiegelinhalts, solange er noch nicht geschmolzen ist.</summary>
    public double ChargeTemperature { get; set; }

    /// <summary>Feuerstelle und Esse: Fortschritt beim Schmelzen im Tiegel, 0..1. Fass und Eimer: Schneewasser, das noch keinen ganzen Liter ergibt.</summary>
    public double MeltProgress { get; set; }

    /// <summary>Welcher Brennstoff gerade brennt (bestimmt, wie heiß das Feuer wird).</summary>
    public ushort BurningFuel { get; set; }

    /// <summary>Restzeit in Sekunden: Glut der Feuerstelle, Frist zum Abdecken des Meilers.</summary>
    public double Timer { get; set; }

    /// <summary>
    /// Darf das hier hinein, auch nach dem, was schon drin ist? Die vier Felder unter dem Gefäß nehmen nur, was zum Gefäß passt
    /// (Erz und Metall in den Tiegel, Zutaten in den Kochtopf).
    /// </summary>
    public bool AcceptsHere(int slot, ushort itemId)
    {
        if (Kind == ContainerKind.ArmorStand)
            return ArmorParts.Info(itemId) is { } part && slot == ArmorParts.Slot(part.Spot, part.Layer)
                   && ArmorParts.CanPlace(Slots, itemId) == ArmorFit.Ok;
        if (MachineTools.ToolOf(Kind) is { } tool) return MachineTools.Fits(MachineTools.JobOf(tool, Setting), slot, itemId); // nur, was das Programm braucht
        if (Kind == ContainerKind.SaddleBags && Content.Riding.Tacks.Locked(this, slot)) return false;
        if (!ContainerRules.Accepts(Kind, slot, itemId)) return false;
        if (Kind == ContainerKind.Crate) return Stowage.CrateTakes(Slots, slot, itemId, null, null); // nur eine Sorte
        if (IceVessels.Fits(Kind, slot, itemId)) return IceVessels.RoomFor(Slots, IceVessels.Of(Kind)!) > 0; // voll Wasser nimmt es kein Eis mehr
        if (Kind == ContainerKind.Stove)
        {
            if (Station is not null && !Stoves.UsesSlot(Station, slot)) return false;
            if (GrowBags.IsRaw(itemId)) return GrowBags.Steams(Station); // Zuchtsäcke brauchen Dampf
            return !Stoves.IsContent(slot) || Content.Cookware.IsPot(Slots[Stoves.PotInput(Stoves.PotOf(slot))].Id);
        }
        if (!Casting.HasCrucible(Kind) || slot < Casting.ContentFirst || slot >= Casting.ContentFirst + Casting.ContentSlots) return true;
        ushort vessel = Slots[ContainerRules.VesselSlot(Kind)].Id;
        return vessel == ItemIds.Crucible && Casting.FitsCrucible(itemId) || Content.Cookware.IsPot(vessel) && Cooking.IsIngredient(itemId);
    }

    /// <summary>
    /// Wie <see cref="AcceptsHere(int, ushort)"/>, auch nach dem Zustand des Stücks: Hartes Werkzeug kommt zum Anlassen (<see cref="Hardening"/>) auf die
    /// Kochstelle oder in den Backofen, anderes Werkzeug nicht.
    /// </summary>
    public bool AcceptsHere(int slot, ItemStack stack) => Kind == ContainerKind.Crate ? Stowage.CrateTakes(Slots, slot, stack.Id, stack.Extra, stack.Hue)
        : AcceptsHere(slot, stack.Id) || Hardening.WantsTemper(stack) && Kind switch
    {
        ContainerKind.Campfire => slot == ContainerRules.InputSlot,
        ContainerKind.Stove => Stoves.IsPotInput(slot) && (Station is null || Stoves.UsesSlot(Station, slot)),
        ContainerKind.Oven => slot >= Baking.FirstSlot && slot < Baking.FirstSlot + Baking.Slots,
        _ => false,
    };

    /// <summary>
    /// Klick auf ein Feld des Rüstungsständers: ein Teil je Feld, nichts darunter herausziehen. Das Zerlegen-Feld behandelt der Server
    /// (dafür braucht er das <see cref="ArmorBook"/>).
    /// </summary>
    private void ClickStand(int slot, ref ItemStack cursor)
    {
        if (slot >= ArmorParts.PartSlots || ArmorParts.Covered(Slots, slot)) return;
        ref var s = ref Slots[slot];
        if (cursor.IsEmpty)
        {
            (cursor, s) = (s, ItemStack.Empty);
            return;
        }
        if (ArmorParts.Info(cursor.Id) is not { } part || ArmorParts.Slot(part.Spot, part.Layer) != slot) return;
        if (s.IsEmpty)
        {
            if (ArmorParts.CanPlace(Slots, cursor.Id) != ArmorFit.Ok) return;
            s = cursor.WithCount(1);
            cursor = cursor.WithCount(cursor.Count - 1);
        }
        else if (cursor.Count == 1)
        {
            // Tauschen nur, wenn das neue Teil auch so passt: Platte und Schuppen brauchen die Kette, Lamellen oder Leder davor brauchten sie nicht
            var old = s;
            s = ItemStack.Empty;
            if (ArmorParts.CanPlace(Slots, cursor.Id) == ArmorFit.Ok) (s, cursor) = (cursor, old);
            else s = old;
        }
    }

    /// <summary>Höchstens so viele Stück davon in diesem Feld (<see cref="ContainerRules.SlotLimit"/> mit dem Herd).</summary>
    public int LimitOf(int slot, ushort itemId) => IceVessels.Fits(Kind, slot, itemId)
        ? (Slots[slot].IsEmpty ? 0 : Slots[slot].Count) + IceVessels.RoomFor(Slots, IceVessels.Of(Kind)!) // Eis und Wasser teilen sich den Platz
        : ContainerRules.SlotLimit(Kind, itemId, slot, Station);

    /// <summary>Liegt noch etwas im Gefäß im Feld <paramref name="vesselSlot"/> (dann bleibt das Gefäß stehen)?</summary>
    public bool VesselHasContent(int vesselSlot) => ContainerRules.ContentUnder(Kind, vesselSlot) is >= 0 and var first
        && Slots.Skip(first).Take(Casting.ContentSlots).Any(s => !s.IsEmpty);

    /// <summary>
    /// Ein Gefäß mit Inhalt bleibt im Feuer stehen, bis der Inhalt heraus ist: Dann gibt sein Feld nichts her. Gilt für jeden Weg,
    /// auf dem ein Spieler das Gefäß nehmen könnte, am Herd für beide Töpfe.
    /// </summary>
    public bool VesselLocked(int slot) => Kind == ContainerKind.SaddleBags ? Content.Riding.Tacks.Locked(this, slot)
        : VesselHasContent(slot) && (Slots[slot].Id == ItemIds.Crucible || Content.Cookware.IsPot(Slots[slot].Id));

    /// <summary>
    /// Einstellung: am Amboss das gewählte Schmiedestück, an Truhen die Einlager-Regel (<see cref="ItemCategory"/>),
    /// an der Ausgabetruhe die Sorte, die vorrätig gehalten wird.
    /// </summary>
    public int Setting { get; set; }

    /// <summary>Zweite Einstellung: Sorte bei der Truhen-Regel „nur eine Sorte“, Menge an der Ausgabetruhe.</summary>
    public int Setting2 { get; set; }

    /// <summary>Wie viele Stück dieser Sorte darin liegen.</summary>
    public int CountOf(ushort id) => Slots.Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    /// <summary>Wie viele davon man herausnehmen kann (<see cref="Take"/>): Was im Eisfach liegt, kühlt und zählt nicht.</summary>
    public int StoredOf(ushort id) => CountOf(id) - (Icebox.IceSlot(Kind) is >= 0 and var ice && !Slots[ice].IsEmpty && Slots[ice].Id == id ? Slots[ice].Count : 0);

    /// <summary>Liegt in keinem Eingangsfeld etwas (<see cref="ContainerRules.InputSlots"/>)?</summary>
    public bool InputEmpty => ContainerRules.InputSlots(Kind).All(i => Slots[i].IsEmpty);

    /// <summary>So viel liegt davon in den Eingangsfeldern. Brocken desselben Metalls zählen zusammen, gleich aus welchem Erz (<see cref="Ores.MainChunk"/>).</summary>
    public int InputOf(ushort id) => ContainerRules.InputSlots(Kind).Where(i => IsInput(i, id)).Sum(i => Slots[i].Count);

    /// <summary>Nimmt so viel davon aus den Eingangsfeldern, die kleinsten Stapel zuerst: So werden Felder für Neues frei.</summary>
    public void TakeInput(ushort id, int count)
    {
        foreach (int i in ContainerRules.InputSlots(Kind).Where(i => IsInput(i, id)).OrderBy(i => Slots[i].Count).ToArray())
        {
            int n = System.Math.Min(count, Slots[i].Count);
            Slots[i] = n < Slots[i].Count ? Slots[i].WithCount(Slots[i].Count - n) : ItemStack.Empty;
            count -= n;
        }
    }

    private bool IsInput(int slot, ushort id) => !Slots[slot].IsEmpty && Ores.MainChunk(Slots[slot].Id) == Ores.MainChunk(id);

    /// <summary>Nimmt bis zu <paramref name="count"/> Stück dieser Sorte heraus (mit passender Abnutzung, wenn angegeben), aus dem Eisfach nichts.</summary>
    public ItemStack Take(ushort id, int count, int? data = null, int? extra = null, byte? hue = null)
    {
        ItemStack taken = ItemStack.Empty;
        for (int i = 0; i < Slots.Length && count > 0; i++)
        {
            var s = Slots[i];
            if (s.IsEmpty || s.Id != id || i == Icebox.IceSlot(Kind) || data is { } d && s.Data != d && !Farming.Blends(id) || extra is { } x && s.Extra != x || hue is { } h && s.Hue != h) continue;
            if (!taken.IsEmpty && !taken.SameKind(s)) continue;
            int n = System.Math.Min(count, s.Count);
            taken = taken.IsEmpty ? s.WithCount(n) : taken.WithCount(taken.Count + n) with { Data = Farming.MergedData(taken, s.WithCount(n)) };
            Slots[i] = s.WithCount(s.Count - n);
            count -= n;
        }
        return taken;
    }

    /// <summary>Ist das nur der Hitze wegen nichts für diese Werkzeugmaschine (<see cref="MachineTools.TooHot"/>)? Gilt auf jedem Weg hinein.</summary>
    public bool TooHot(ItemStack stack) => MachineTools.ToolOf(Kind) is not null && MachineTools.TooHot(stack);

    /// <summary>Passt wenigstens ein Stück davon hinein?</summary>
    public bool CanInsert(ItemStack stack)
    {
        if (stack.IsEmpty || Bags.IsFilled(stack) || TooHot(stack)) return false;
        for (int i = 0; i < Slots.Length; i++)
        {
            if (!AcceptsHere(i, stack)) continue;
            var s = Slots[i];
            if (s.IsEmpty) return true;
            if (s.SameKind(stack) && s.Count < LimitOf(i, stack.Id)) return true;
        }
        return false;
    }

    /// <summary>Am Herd füllt man erst die Töpfe, dann die Felder „Garen“.</summary>
    private static readonly int[] StoveFillOrder = [0, 4, 5, 6, 7, 10, 11, 12, 13, 1, 8, 2, 9, 3];

    /// <summary>
    /// Würde dieser Stapel aus einem kochbaren Topf etwas Unkochbares machen? Am Herd mit zwei Töpfen gehört er dann in den anderen,
    /// sonst stünde der erste still und der zweite bliebe leer.
    /// </summary>
    private bool SpoilsMeal(int slot, ItemStack added)
    {
        if (Kind != ContainerKind.Stove || Station is not { Pots: 2 } station || !Stoves.IsContent(slot)) return false;
        int first = Stoves.ContentFirst(Stoves.PotOf(slot));
        var content = Slots[first..(first + Stoves.ContentSlots)];
        if (!Cooking.Evaluate(content, station.Servings).Cooks) return false;
        content[slot - first] = added;
        return !Cooking.Evaluate(content, station.Servings).Cooks;
    }

    /// <summary>Was in die Felder passt; gibt den Rest zurück (für Umschalt+Klick aus dem Inventar).</summary>
    public ItemStack Insert(ItemStack stack)
    {
        if (Bags.IsFilled(stack)) return stack; // gefüllte Taschen nirgends hinein
        if (Kind == ContainerKind.CellStore) return Cells.Insert(Slots, stack);
        if (TooHot(stack)) return stack;
        for (int pass = 0; pass < 2 && !stack.IsEmpty; pass++)
        for (int n = 0; n < Slots.Length && !stack.IsEmpty; n++)
        {
            int i = Kind == ContainerKind.Stove ? StoveFillOrder[n] : n;
            // Ohne passendes Gefäß bleiben seine Felder frei: Barren für den Amboss landen in der Esse dann im Feld „Erhitzen“
            if (!AcceptsHere(i, stack)) continue;
            var s = Slots[i];
            int limit = LimitOf(i, stack.Id);
            if (pass == 0 ? !s.SameKind(stack) : !s.IsEmpty) continue;
            int have = s.IsEmpty ? 0 : s.Count;
            int put = System.Math.Min(stack.Count, limit - have);
            if (put <= 0 || pass == 1 && SpoilsMeal(i, stack.WithCount(put))) continue;
            Slots[i] = stack.WithCount(have + put) with { Data = s.IsEmpty ? stack.Data : Farming.MergedData(s, stack.WithCount(put)) };
            stack = stack.WithCount(stack.Count - put);
        }
        return stack;
    }

    /// <summary>
    /// Fasst dieses Feld weniger davon als ein gewöhnliches (etwa eine Zutat im Kochtopf)? Sonst darf auch ein Stapel aus alten Welten hinein, der größer ist, als
    /// heute zusammenpasst.
    /// </summary>
    private bool Narrow(int slot, ushort id) => LimitOf(slot, id) < ItemRegistry.MaxStack(id);

    /// <summary>
    /// Klick auf ein Feld mit dem, was am Mauszeiger hängt. Nur erlaubte Dinge dürfen hinein, und höchstens bis zur Feldgrenze;
    /// aus dem Ergebnisfeld kann man nur nehmen.
    /// </summary>
    public void Click(int slot, ref ItemStack cursor, bool right)
    {
        ref var s = ref Slots[slot];
        if (VesselLocked(slot) || Bags.IsFilled(cursor) || TooHot(cursor)) return;
        if (Kind == ContainerKind.ArmorStand)
        {
            ClickStand(slot, ref cursor);
            return;
        }
        if (!cursor.IsEmpty && !AcceptsHere(slot, cursor))
        {
            // Nicht erlaubt: nur gleichartiges dazunehmen (Ergebnis zum Mauszeiger), sonst nichts.
            if (!s.IsEmpty && s.SameKind(cursor) && !right)
            {
                int room = System.Math.Max(0, ItemRegistry.MaxStack(cursor.Id) - cursor.Count);
                int take = System.Math.Min(room, s.Count);
                // Verderbliches mischt sein Verfallsdatum wie beim Ablegen
                cursor = cursor.WithCount(cursor.Count + take) with { Data = Farming.MergedData(cursor, s.WithCount(take)) };
                s = s.WithCount(s.Count - take);
            }
            return;
        }
        bool roomy = Kind == ContainerKind.Barrel && slot == Barrels.InputSlot || ContainerRules.IsCrucibleContent(Kind, slot);
        if (roomy && s.Count > ItemRegistry.MaxStack(s.Id) && (cursor.IsEmpty || !s.SameKind(cursor) || s.Count >= LimitOf(slot, cursor.Id))) // Fass und Tiegel fassen mehr davon als eine Hand
        {
            if (!cursor.IsEmpty) return; // nicht tauschen, sonst käme alles auf einmal in die Hand
            int take = ItemRegistry.MaxStack(s.Id);
            cursor = s.WithCount(right ? (take + 1) / 2 : take);
            s = s.WithCount(s.Count - cursor.Count);
            return;
        }
        // Tauschen geht nur, wenn der ganze Stapel vom Mauszeiger ins Feld passt.
        if (!cursor.IsEmpty && !s.IsEmpty && !s.SameKind(cursor) && Narrow(slot, cursor.Id) && cursor.Count > LimitOf(slot, cursor.Id)) return;
        Inventory.Click(ref s, ref cursor, right, roomy && !cursor.IsEmpty ? LimitOf(slot, cursor.Id) : 0);
        int limit = s.IsEmpty || !Narrow(slot, s.Id) ? int.MaxValue : LimitOf(slot, s.Id);
        if (s.Count > limit)
        {
            int extra = s.Count - limit;
            cursor = cursor.IsEmpty ? s.WithCount(extra) : cursor.WithCount(cursor.Count + extra);
            s = s.WithCount(limit);
        }
    }
}
