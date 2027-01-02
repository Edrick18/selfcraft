using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

/// <summary>Kennungen der Blöcke. Werte nie umnummerieren, sie stehen in Spielständen.</summary>
public static partial class BlockIds
{
    public const ushort Air = 0;
    public const ushort Bedrock = 1;   // Grundfels
    public const ushort Stone = 2;
    public const ushort Dirt = 3;
    public const ushort Grass = 4;
    public const ushort Sand = 5;
    public const ushort Gravel = 6;
    public const ushort Water = 7;
    public const ushort Log = 8;
    public const ushort Leaves = 9;
    public const ushort Torch = 10;
    public const ushort BerryBush = 11;      // ohne Beeren
    public const ushort BerryBushRipe = 12;  // mit reifen Beeren
    public const ushort TallGrass = 13;
    public const ushort Sapling = 14;        // Eichensetzling, wächst zum Baum
    public const ushort LooseFlint = 15;     // loser Feuerstein am Boden

    // Meilenstein 3, Teil 2: Feuer, Ton, Lehmbau
    public const ushort Clay = 16;           // Ton, am Ufer und im flachen Wasser
    public const ushort Campfire = 17;       // Feuerstelle, aus
    public const ushort CampfireLit = 18;    // Feuerstelle, brennt
    public const ushort PitKiln = 19;        // Brenngrube, bereit
    public const ushort PitKilnLit = 20;     // Brenngrube, brennt
    public const ushort Vessel = 21;         // Vorratsgefäß (gebrannter Ton)
    public const ushort MudBrick = 22;       // Lehmziegel (luftgetrocknet)
    public const ushort WattleDaub = 23;     // Lehmflechtwerk

    // Meilenstein 3, Teil 3: Ackerbau
    public const ushort Farmland = 24;       // Ackerboden (mit der Hacke aus Erde oder Gras)
    public const ushort Wheat0 = 25;         // Weizen, Stufen 25–28 (28 = reif)
    public const ushort Carrot0 = 29;        // Möhren, Stufen 29–32 (32 = reif)

    // Fließendes Wasser, Stufe 1 (nah an der Quelle, hoch) bis 7 (dünn auslaufend): 33–39
    public const ushort WaterFlow1 = 33;
    public const int WaterFlowLevels = 7;

    // Böden mit anderer Fruchtbarkeit (Erde 3, Grasboden 4 und Ackerboden 24 sind die Stufe 50 %).
    // Je Bodenart die Stufen 0 %, 25 %, 75 %, 100 %: Erde 40–43, Grasboden 44–47, Ackerboden 48–51.
    public const ushort DirtTier0 = 40;
    public const ushort GrassTier0 = 44;
    public const ushort FarmlandTier0 = 48;

    // Meilenstein 4: Bergbau
    public const ushort CopperOre = 52;      // gediegenes Kupfer im Stein
    public const ushort TinOre = 53;         // Zinnstein, selten und nur weit vom Start
    public const ushort IronOre = 54;        // Eisenerz, tiefer im Stein
    public const ushort SaltpeterOre = 55;   // Salpeter, Krusten an Höhlenwänden
    public const ushort PhosphoriteOre = 56; // Phosphorit, dünne Lagen im Schichtgestein
    public const ushort Limestone = 57;      // Kalkstein in Schichten

    // Metall verarbeiten
    public const ushort Smelter = 58;        // Schmelzofen aus Lehm
    public const ushort SmelterLit = 59;

    // Lager
    public const ushort Planks = 60;
    public const ushort Chest = 61;
    public const ushort StoragePipe = 62;    // Lagerleitung aus Holz
    public const ushort Terminal1 = 63;      // Lagerbrett (Kupferzeit)
    public const ushort Terminal2 = 64;      // Lagerbuch (Bronzezeit)
    public const ushort Terminal3 = 65;      // Lagerkontor (Eisenzeit)
    public const ushort InputChest = 66;     // Annahmetruhe: lagert alles ein
    public const ushort OutputChest = 67;    // Ausgabetruhe: hält einen Vorrat

    // Bronze- und Eisenzeit
    public const ushort Bellows = 68;        // Blasebalg
    public const ushort BrickWall = 69;      // Ziegelmauer
    public const ushort Bloomery = 70;       // Rennofen
    public const ushort BloomeryLit = 71;
    public const ushort Forge = 72;          // Esse
    public const ushort ForgeLit = 73;
    public const ushort Anvil = 74;
    public const ushort OilLamp = 75;

    /// <summary>Türen: je 16 Zustände (siehe <see cref="Doors"/>), Holztür 76–91, Eisentür 92–107.</summary>
    public const ushort WoodDoor = 76;
    public const ushort IronDoor = 92;

    // Meilenstein 5: Mechanik (Wasserrad, Windrad, Achsen, Maschinen, Rutschen und Trichter, Hebel)
    public const ushort Axle = 108;           // Achse: leitet Kraft
    public const ushort WaterWheel = 109;     // Wasserrad
    public const ushort Windmill = 110;       // Windrad
    public const ushort Millstone = 111;      // Mühle
    public const ushort Sawmill = 112;        // Sägewerk
    public const ushort TripHammer = 113;     // Hammerwerk
    public const ushort BlastFurnace = 114;   // seit Hochofen-Weg B, Teil 2: Gebläse des Hochofens (vorher der Hochofen als ein Block)
    public const ushort BlastFurnaceLit = 115; // nur noch in alten Welten: wie das Gebläse
    public const ushort Hopper = 116;         // Trichter: nimmt von oben, gibt nach unten
    public const ushort Chute = 117;          // Rutsche, 117–120 je Richtung (siehe Facings)
    public const ushort Lever = 121;          // Hebel, aus
    public const ushort LeverOn = 122;

    // Meilenstein 5: Industrie (Kohle, Dampfmaschine, Rohre, Draht, Förderbänder, Greifer, Bewässerung)
    public const ushort CoalOre = 123;        // Steinkohle im Gestein
    public const ushort SteamEngine = 124;    // Dampfmaschine
    public const ushort SteamEngineLit = 125;
    public const ushort Pump = 126;           // Pumpe
    public const ushort WaterPipe = 127;      // Wasserrohr
    public const ushort Irrigator = 128;      // Rieselrohr, trocken
    public const ushort IrrigatorWet = 129;   // Rieselrohr mit Wasser
    public const ushort WireDrawer = 130;     // Drahtzieherei
    public const ushort Conveyor = 131;       // Förderband, 131–134 je Richtung
    public const ushort Grabber = 135;        // Greifer, 135–138 je Richtung

    // Meilenstein 5: Lager Stufe 4
    public const ushort Terminal4 = 139;      // Lagerhaus
    public const ushort StoragePort = 140;    // Lagerzugang: für Trichter, Greifer, Förderbänder und Maschinen
    public const ushort StorageAlarm = 141;   // Lagermelder
    public const ushort StorageAlarmOn = 142;

    // Umbau Schritt 1: Gestein, lose Steine und Erzbrocken
    public const ushort Granite = 143;        // Granit
    public const ushort Sandstone = 144;      // Sandstein
    public const ushort Slate = 145;          // Schiefer
    public const ushort Basalt = 146;         // Basalt
    public const ushort LooseStones = 147;    // lose Steine am Boden
    public const ushort LooseCopper = 148;    // loser Kupferbrocken über einer Kupferlagerstätte
    public const ushort LooseTin = 149;       // loser Zinnstein
    public const ushort LooseIron = 150;      // loser Eisenerzbrocken
    public const ushort OldBogIron = 151;     // früher Raseneisenerz (entfernt, Vintage Story hat keines); nur noch Erde in alten Welten
    public const ushort DryStoneWall = 152;   // Trockenmauer aus Steinbrocken

    // Umbau Schritt 2: Gießen
    public const ushort CastingMold = 153;    // Gussform am Boden
    public const ushort CastingMoldHot = 154; // Gussform am Boden mit glühendem Metall

    // Klopfen und Formen am Boden: das Werkstück liegt als eigener Block auf festem Grund
    public const ushort WorkSpot = 155;

    // Umbau Schritt 4: Öfen aus mehreren Blöcken
    public const ushort BloomeryChimney = 156;        // Kaminteil auf dem Rennofen (zwei übereinander)
    public const ushort CementationFurnace = 157;     // Zementierkiste, Kern des Zementationsofens
    public const ushort CementationFurnaceLit = 158;
    public const ushort FurnaceHatch = 159;           // Ofenklappe in der Feuerziegelwand: öffnet die Zementierkiste dahinter

    // Vintage-Treue 1: Feuer und Ton wie in Vintage Story
    public const ushort FirepitBuild = 160;           // Feuerstelle im Bau: Trockengras, dann vier Feuerholz
    public const ushort CampfireEmbers = 161;         // ausgegangene Feuerstelle mit Glut: neuer Brennstoff fängt von selbst Feuer
    public const ushort GroundStorage = 162;          // am Boden abgestellte Dinge (Töpferware, Kochtopf …), bis zu vier
    public const ushort KilnGrass = 163;              // Brenngrube im Bau: mit Trockengras abgedeckt
    public const ushort KilnSticks = 164;             // Brenngrube im Bau: Stöcke darauf (danach Brennstoff, dann PitKiln)
    public const ushort FirewoodPile = 165;           // Feuerholzstapel (bis 32 Feuerholz)
    public const ushort CharcoalPitLit = 166;         // glimmender Holzkohlemeiler (abgedeckter Feuerholzstapel)
    public const ushort CharcoalPile = 167;           // verkohlte Reste in alten Bauten; bis Protokoll 61 auch der fertige Meiler (jetzt CharcoalLayer)

    // Vintage-Treue 2: Steinzeit-Anfang wie in Vintage Story
    public const ushort TallGrassCut = 168;           // geschnittenes hohes Gras (Stummel), wächst nach 200 Spielstunden nach
    public const ushort BranchyLeaves = 169;          // verzweigtes Laub (gibt Stöcke)
    public const ushort LogPlaced = 170;              // gesetzter Stamm (wird beim Fällen nicht mitgenommen)
    public const ushort LooseSticks = 171;            // lose Stöcke unter Bäumen
    public const ushort TreeSeedling = 172;           // gepflanzter Baumsamen, keimt zum Setzling
    public const ushort TorchUnlit = 173;             // unangezündete Fackel
    public const ushort TorchBurnedOut = 174;         // abgebrannte Fackel
    public const ushort Flax0 = 175;                  // Flachs, Stufen 175–178 (178 = reif)
    public const ushort WattleFence = 179;            // Flechtzaun
    public const ushort DaubWattleRaw = 180;          // Flechtwerk mit frischem Lehmputz (6 Putz)
    public const ushort DaubWattleCracked = 181;      // Flechtwerk mit rissigem Lehmputz (7 Putz); mit dem 8. wird es WattleDaub
    public const ushort Cob = 182;                    // Stampflehm
    public const ushort MudBrickDark = 183;           // dunkle Lehmziegel
    public const ushort FlintVein = 184;              // Feuersteinader im Schichtgestein

    // Vintage-Treue 3: Acker, Vorrat und Hühner
    public const ushort DeadCrop = 185;               // abgestorbene Feldfrucht (Kälte- oder Hitzeschaden)
    public const ushort Henbox = 186;                 // Legenest
    public const ushort Trough = 187;                 // kleiner Futtertrog

    // Vintage-Treue 4: Räder und Rotoren mit Achsrichtung und Ausbaustufe (siehe Rotors), Feuerstelle im Bau mit 1–3 Feuerholz
    public const ushort RotorFirst = 188;             // 188–209: Varianten von Wasserrad und Windrad
    public const ushort WindmillLarge = 200;          // großer Windrotor aus Eisen (Gegenstand), Achse X
    public const ushort RotorLast = 209;
    public const ushort WheelBuildFirst = 18100, WheelBuildLast = 18109; // kleines Wasserrad im Bau (liefert Paket Schutz, in dessen Bereich die Nummern liegen)
    public const ushort SailFirst = 18400, SailLast = 18417; // Windrotoren mit mehr Segelsätzen (liefert die Hülle Classes, in deren Bereich die Nummern liegen)
    public const ushort FirepitBuild1 = 210;          // Feuerstelle im Bau mit 1, 2, 3 Feuerholz (210–212)

    // Vintage-Treue 5: Kraftweg mit gerichteten Achsen und Winkelgetrieben (siehe PowerNet)
    public const ushort AxleY = 213;                  // senkrechte Achse (Axle = Achse entlang X)
    public const ushort AxleZ = 214;                  // Achse entlang Z
    public const ushort AngledGear = 215;             // Winkelgetriebe, 215–226 je Paar von Seiten im rechten Winkel

    // Vintage-Treue 6: Feuerholzstapel wächst mit der Menge (siehe Piles)
    public const ushort FirewoodPile1 = 227;          // Feuerholzstapel mit 1–7 Lagen (227–233), voll ist FirewoodPile

    // Vintage-Treue 6, Teil 2: Kraft vertiefen (siehe PowerNet)
    public const ushort LargeGear = 234;              // großes Zahnrad, waagerecht: Welle oben und unten, Rand an den Seiten
    public const ushort Brake = 235;                  // Bremse 235–238: Achse X, Z; gelöst, angezogen
    public const ushort Transmission = 239;           // Übertragung 239–242: Achse X, Z; getrennt, verbunden
    public const ushort Clutch = 243;                 // Kupplung, ausgerückt
    public const ushort ClutchEngaged = 244;          // Kupplung, eingerückt

    // Vintage-Treue 6, Teil 4: Birke und Kiefer (Stamm, gesetzter Stamm, Laub), Zwiebel, Rübe, Roggen (je vier Stufen)
    public const ushort BirchLog = 245;
    public const ushort BirchLogPlaced = 246;
    public const ushort BirchLeaves = 247;
    public const ushort PineLog = 248;
    public const ushort PineLogPlaced = 249;
    public const ushort PineLeaves = 250;
    public const ushort Onion0 = 251;                 // Zwiebeln, Stufen 251–254
    public const ushort Turnip0 = 255;                // Rüben, Stufen 255–258
    public const ushort Rye0 = 259;                   // Roggen, Stufen 259–262

    // Vintage-Treue 7, Teil 1: Ahorn, Lärche, Walnuss, Akazie (Stamm, gesetzter Stamm, Laub), sechs Feldfrüchte (je vier Stufen)
    public const ushort MapleLog = 263;
    public const ushort MapleLogPlaced = 264;
    public const ushort MapleLeaves = 265;
    public const ushort LarchLog = 266;
    public const ushort LarchLogPlaced = 267;
    public const ushort LarchLeaves = 268;
    public const ushort WalnutLog = 269;
    public const ushort WalnutLogPlaced = 270;
    public const ushort WalnutLeaves = 271;
    public const ushort AcaciaLog = 272;
    public const ushort AcaciaLogPlaced = 273;
    public const ushort AcaciaLeaves = 274;
    public const ushort Cabbage0 = 275;               // Kohl, Stufen 275–278
    public const ushort Parsnip0 = 279;               // Pastinaken, Stufen 279–282
    public const ushort Soybean0 = 283;               // Sojabohnen, Stufen 283–286
    public const ushort Peanut0 = 287;                // Erdnüsse, Stufen 287–290
    public const ushort Amaranth0 = 291;              // Amaranth, Stufen 291–294
    public const ushort Sunflower0 = 295;             // Sonnenblumen, Stufen 295–298
    // Vintage-Treue 7, Teil 2: Erz in Güten (mittel = die alten Kennungen 52–54), je Erz arm, reich, ergiebig
    public const ushort PoorCopperOre = 299, RichCopperOre = 300, BountifulCopperOre = 301;
    public const ushort PoorTinOre = 302, RichTinOre = 303, BountifulTinOre = 304;
    public const ushort PoorIronOre = 305, RichIronOre = 306, BountifulIronOre = 307;
    // Vintage-Treue 7, Teil 4: einfache Tür aus Stöcken und Stämmen (crude door), Zustände 308–323
    public const ushort CrudeDoor = 308;
    // Vintage-Treue 7, Teil 4b: Fass
    public const ushort Barrel = 324;
    // Amboss-Umbau, Teil A: der Amboss in den drei übrigen Richtungen (74 zeigt nach Norden)
    public const ushort AnvilEast = 325, AnvilSouth = 326, AnvilWest = 327;
    // Teil D: Kupfer- und Bronzeamboss je in vier Richtungen (Norden, Osten, Süden, Westen); 74 und 325–327 sind der Eisenamboss
    public const ushort CopperAnvil = 328, BronzeAnvil = 332, LastAnvil = 335;
    // Alles bewegt sich, Teil 3: Verteilergetriebe (nach den Maschinen-Richtungen 336–353)
    public const ushort Distributor = 354;
    // Hochofen-Weg B, Teil 1: Koks aus dem Koksofen (nach den Blasebalg-Richtungen 358–360)
    public const ushort FireBrickWall = 361;          // Feuerziegelmauer
    public const ushort CokeOvenDoor = 362;           // Koksofentür: Behälter des Koksofens (hohler Würfel aus Feuerziegelmauer)
    public const ushort CokeOvenDoorLit = 363;        // Koksofentür, während der Ofen arbeitet
    // Hochofen-Weg B, Teil 2: der Hochofen als Bauwerk aus Feuerziegelmauer
    public const ushort BlastHearth = 364;            // Hochofen-Herd: Behälter in der Mitte unten
    public const ushort BlastHearthLit = 365;
    public const ushort TapHole = 366;                // Abstich: Loch in der Wand neben dem Herd, öffnet ihn
    // Hochofen-Weg B, Teil 3: Frischherd (Roheisen zu Stahl oder Schmiedeeisen, mit einem Gebläse daneben)
    public const ushort FineryForge = 367;
    public const ushort FineryForgeLit = 368;
    // Schritt 6, Teil 4: die Pumpe nach Osten, Süden, Westen (369–371, MachineFacings.PumpFirst)
    // Lagerbrett an der Leitung: Leitung mit Platte, vier Stufen je sechs Seiten (372–395, StorageParts)
    // Umbau Schritt 7: gemeißelte Blöcke 414–431 (Chiseled, erster Bereich)

    // Vintage-Treue 8, Teil 1 (Blocks.Woods.cs): sieben Baumarten und Bambus (Stamm, gesetzter Stamm, Laub; die Mittelmeerzypresse
    // ohne gesetzten Stamm, der Crimson-King-Ahorn mit Ahornholz, Bambus mit Rohr statt Stamm), danach Bretter je Holzart
    public const ushort BaldCypressLog = 432;
    public const ushort BaldCypressLogPlaced = 433;
    public const ushort BaldCypressLeaves = 434;
    public const ushort MedCypressLog = 435;
    public const ushort MedCypressLeaves = 436;
    public const ushort RedwoodLog = 437;
    public const ushort RedwoodLogPlaced = 438;
    public const ushort RedwoodLeaves = 439;
    public const ushort KapokLog = 440;
    public const ushort KapokLogPlaced = 441;
    public const ushort KapokLeaves = 442;
    public const ushort EbonyLog = 443;
    public const ushort EbonyLogPlaced = 444;
    public const ushort EbonyLeaves = 445;
    public const ushort PurpleheartLog = 446;
    public const ushort PurpleheartLogPlaced = 447;
    public const ushort PurpleheartLeaves = 448;
    public const ushort CrimsonKingLeaves = 449;
    public const ushort GreenBamboo = 450;            // Bambusrohr (grün), gibt Bambusstangen
    public const ushort GreenBambooLeaves = 451;
    public const ushort BrownBamboo = 452;
    public const ushort BrownBambooLeaves = 453;
    public const ushort BirchPlanks = 454;            // Bretter je Holzart (die Eichenbretter sind Planks)
    public const ushort PinePlanks = 455;
    public const ushort MaplePlanks = 456;
    public const ushort LarchPlanks = 457;
    public const ushort WalnutPlanks = 458;
    public const ushort AcaciaPlanks = 459;
    public const ushort BaldCypressPlanks = 460;
    public const ushort RedwoodPlanks = 461;
    public const ushort KapokPlanks = 462;
    public const ushort EbonyPlanks = 463;
    public const ushort PurpleheartPlanks = 464;
    public const ushort StackedBamboo = 465;          // gestapelter Bambus: die Bretter aus Bambusstangen

    // Vintage-Treue 8, Teil 3 (ab 482, hinter den gemeißelten Hölzern): sechs Feldfrüchte mit der Stufenzahl aus dem Wiki,
    // dazu die Ranken und Früchte des Kürbisses
    public const ushort Rice0 = 482;                  // Reis, 10 Stufen (482–491)
    public const ushort Cassava0 = 492;               // Maniok, 9 Stufen (492–500)
    public const ushort Pineapple0 = 501;             // Ananas, 16 Stufen (501–516)
    public const ushort Pumpkin0 = 517;               // Kürbis-Mutterpflanze, 8 Stufen (517–524)
    public const ushort Fennel0 = 525;                // Fenchel, 9 Stufen (525–533)
    public const ushort Licorice0 = 534;              // Süßholz, 9 Stufen (534–542)
    public const ushort PumpkinVine0 = 543;           // Kürbisranke: jung, wachsend, ausgewachsen, blühend, verwelkt (543–547)
    public const ushort PumpkinFruit0 = 548;          // Kürbis am Boden in vier Größen (548–551)
    public const ushort RedClay = 552;                // Vintage-Treue 8, Teil 5: roter Ton in der Erde (der alte Ton ist der blaue)
    public const ushort SnowLayer = 553;              // Grafik-Plan, Teil 9: liegender Schnee, eine dünne Schicht
    public const ushort Fern = 554;                   // Grafik-Plan, Teil 11: Farn im Wald
    public const ushort Shrub = 555;                  // Grafik-Plan, Teil 11: Gebüsch ohne Beeren
    public const ushort Flower0 = 556;                // Grafik-Plan, Teil 11: Mohn, Kornblume, Margerite, Hahnenfuß (556–559); Teil 27: Lavendel, Schafgarbe (560, 561)
    public const int FlowerKinds = 6;
    public const ushort Mushroom0 = 562;              // Grafik-Plan, Teil 29: Steinpilz (562) und Fliegenpilz (563) auf dem Waldboden
    public const int MushroomKinds = 2;
    public static bool IsMushroom(ushort id) => Mushrooms.Is(id); // alle Arten, auch die am Stamm (World/Mushrooms.cs)
    public const ushort BigLeaf = 564;                // Grafik-Plan, Teil 31: Großblatt (Staude mit großen Herzblättern) im Regenwald
    public const ushort Bromeliad = 565;              // Grafik-Plan, Teil 31: Bromelie
    public const ushort Vine = 566;                   // Grafik-Plan, Teil 31: Liane, hängt unter dem Laub der Bäume im Regenwald
    public const ushort Quartz = 567, QuartzHanging = 568, Amethyst = 569, AmethystHanging = 570; // Grafik-Plan, Teil 33: Kristalle in Höhlen
    public const ushort ClayOven = 571;               // Koch-Plan, Schritt 2: Lehmbackofen (571–574, je Richtung)
    public const ushort BreadBoard = 583;             // Koch-Plan, Schritt 3: Brotbrett (583–586, je Richtung)
    public const ushort GrapeVine = 587, GrapeVineRipe = 588; // Getränke, Teil 1: Weinrebe am Pfahl
    public const ushort FruitPress = 589;             // Obstpresse, Spindel oben (589–592, je Richtung)
    public const ushort FruitPressHalf = 593;         // halb zugedreht (593–596)
    public const ushort FruitPressDown = 597;         // unten (597–600)
    public const ushort Still = 601;                  // Getränke, Teil 4: Destille auf der Feuerstelle (601–604)
    public const ushort StillBoiling = 605;           // sie brennt gerade (605–608)
    // Getränke, Teil 5: der wilde Bienenstock am Stamm und der Bienenkorb (leer, mit Volk, voll), je in vier Richtungen
    public const ushort WildHive = 609;               // 609–612, Richtung = wo der Stamm ist
    public const ushort Skep = 613;                   // 613–616
    public const ushort SkepBees = 617;               // 617–620
    public const ushort SkepFull = 621;               // 621–624
    // Schlafen: Schlafsäcke (Teil 1) je in vier Richtungen, das Kopfende zeigt in die Richtung
    public const ushort StrawBag = 625;               // Strohsack 625–628, geht nach einer Nacht kaputt
    public const ushort FurBag = 629;                 // Fellschlafsack 629–632
    public const ushort DownBag = 633;                // Daunenschlafsack 633–636
    public const ushort StrawBed = 637;               // Strohbett 637–640 (Teil 2: feste Betten mit Wiedereinstieg)
    public const ushort FeatherBed = 641;             // Federbett 641–644, das Fußteil (der Gegenstand)
    public const ushort StrawBedHead = 645;           // das Kopfteil des Strohbetts 645–648 (Betten sind zwei Blöcke lang)
    public const ushort FeatherBedHead = 649;         // das Kopfteil des Federbetts 649–652
    public const ushort StrawBagHead = 653;           // die Kopfteile der Schlafsäcke 653–664 (auch Schlafsäcke sind zwei Blöcke lang)
    public const ushort FurBagHead = 657;
    public const ushort DownBagHead = 661;
    public const ushort BeltRoller = 665;             // Förderband als Bahn: Bandrolle (Holzrolle), 665–668 je Richtung; sie allein nimmt Kraft an
    public const ushort ConveyorUp = 669;             // Förderband als Schräge, steigt um 45° in Laufrichtung, 669–672 je Richtung (Stufe 2; setzt der Bandverbinder)
    public const ushort ConveyorDown = 673;           // dasselbe, fällt in Laufrichtung, 673–676 je Richtung
    // Leitern (siehe World/Ladders.cs), je vier Richtungen zur Wand: 677–692
    public const ushort StickLadder = 677;            // Stockleiter 677–680
    public const ushort WoodLadder = 681;             // Holzleiter 681–684
    public const ushort RopeLadder = 685;             // Seilleiter 685–688
    public const ushort IronLadder = 689;             // Eisenleiter 689–692
    public const ushort SleepFrom = 693;              // Betten je Epoche: 20 Fußteile in Vierern 693–772 (siehe Sleeping.Spots)
    public const ushort SleepHeadFrom = 773;          // ihre Kopfteile 773–852
    public const ushort SleepUpper = 853;             // obere Liegen der zwei Stockbetten: Fußteile 853–860, Kopfteile 861–868
    public const ushort SleepEnd = 869;

    // Lampen je Epoche: erst die Wandfackel (brennend, unangezündet, abgebrannt, je vier Richtungen), dann die Lampen (Lamps.Kinds)
    public const ushort TorchWall = 869, LampFrom = 881, LampEnd = 914;
    public const ushort ChandelierLitFrom = 18110, ChandelierLitLast = 18117; // Radleuchter mit 1 bis 8 Kerzen (Paket Schutz liefert sie, wie das Wasserrad im Bau)
    // Kochherde je Epoche (Stoves.Kinds): je Herd kalt und brennend, mit Richtung je vier
    public const ushort StoveFrom = 914, StoveEnd = 954;
    // Zweite Reihe der Blöcke: 999 ist die letzte Nummer vor den Gegenständen, darum geht es weit dahinter weiter.
    // Die Nummern dazwischen sind keine Blöcke (954–999 bleiben frei, 954–969 gehörten früheren Herden).
    public const ushort ArmorStand = 970;             // Rüstungsständer, zwei Blöcke hoch: 970–977 (siehe ArmorStands)
    public const ushort ExtraFrom = 4000;
    public const ushort HolderFrom = ExtraFrom;       // Fackelhalter (TorchHolders), je Art 12
    public const ushort RuinChestFrom = 4072;         // Alte Truhen in Bauwerken (RuinChests): je Epoche eine gewöhnliche und eine reiche (4072–4083)
    public const ushort ClayOvenLit = 575;            // brennt (575–578)
    public const ushort ClayOvenHot = 579;            // Nachhitze, hier wird gebacken (579–582)

    /// <summary>Grafik-Plan, Teil 33: Kristallgruppe (Quarz oder Amethyst, stehend oder hängend).</summary>
    public static bool IsCrystal(ushort id) => id is >= Quartz and <= AmethystHanging || Content.GlazeIds.IsCrystal(id) || MoreCrystals.Is(id);
    // gemeißelte Blöcke der neuen Hölzer ab 466 (Chiseled, zweiter Bereich)
}

/// <summary>
/// Blöcke mit Richtung (Rutsche, Förderband, Greifer): je Richtung eine eigene Kennung, erste Kennung + Richtung
/// (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X). Als Gegenstand gilt die erste Kennung.
/// </summary>
/// <summary>
/// Amboss-Umbau, Teil A: Der Amboss ist ein Modell aus Quadern (Fuß, Taille, Körper, Bahn, Horn) und liegt quer zum Blick dessen,
/// der ihn setzt; das Horn zeigt nach rechts. Richtung 0 (Blick nach Norden) ist die alte Kennung 74 (zugleich der Gegenstand),
/// 1–3 sind 325–327. Das Werkstück liegt auf der Bahn in einem 16 × 16-Raster, dessen x entlang des Ambosses zum Horn läuft.
/// </summary>
public static class Anvils
{
    /// <summary>Oberkante der Bahn in Pixeln (dort liegt das Werkstück).</summary>
    public const int Top = 10;

    /// <summary>Amboss-Umbau, Teil D: Stufen. Die alte Kennung 74 (und 325–327) ist der Eisenamboss, damit alte Welten nichts verlieren.</summary>
    public const int Copper = 0, Bronze = 1, Iron = 2;

    /// <summary>
    /// Eine Ambossart. Die Stufe sagt, was er schmiedet; <paramref name="First"/> ist der Block mit Blick nach Norden (zugleich der Gegenstand),
    /// Osten, Süden und Westen folgen. Nur beim Eisenamboss liegen diese drei woanders (325–327).
    /// </summary>
    public sealed record Kind(Items.Metal Metal, int Tier, string Key, string Name, ushort First);

    /// <summary>
    /// Die Ambosse von Vintage Story: Kupfer und die drei Bronzen werden gegossen, Eisen, Meteoreisen und Stahl aus zwei Teilen geschmiedet.
    /// Meteoreisen und Stahl schmieden dasselbe wie der Eisenamboss, mehr verlangt kein Metall. Nie umsortieren, nur anhängen.
    /// </summary>
    public static readonly Kind[] Kinds =
    [
        new(Items.Metal.Copper, Copper, "copper_anvil", "Kupferamboss", BlockIds.CopperAnvil),
        new(Items.Metal.Bronze, Bronze, "bronze_anvil", "Bronzeamboss", BlockIds.BronzeAnvil),
        new(Items.Metal.Iron, Iron, "anvil", "Eisenamboss", BlockIds.Anvil),
        new(Items.Metal.BismuthBronze, Bronze, "bismuthbronze_anvil", "Amboss aus Wismutbronze", Content.OreIds.BismuthAnvil),
        new(Items.Metal.BlackBronze, Bronze, "blackbronze_anvil", "Amboss aus Schwarzbronze", Content.OreIds.BlackAnvil),
        new(Items.Metal.MeteoricIron, Iron, "meteoriciron_anvil", "Amboss aus Meteoreisen", Content.OreIds.MeteorAnvil),
        new(Items.Metal.Steel, Iron, "steel_anvil", "Stahlamboss", Content.OreIds.SteelAnvil),
    ];

    /// <summary>So viele Arten stehen im Kern; die Blöcke der übrigen meldet das Paket Erze.</summary>
    public const int CoreKinds = 3;

    private static int Index(ushort id) => id switch
    {
        BlockIds.Anvil or >= BlockIds.AnvilEast and <= BlockIds.AnvilWest => Iron,
        >= BlockIds.CopperAnvil and <= BlockIds.LastAnvil => (id - BlockIds.CopperAnvil) / 4,
        >= Content.OreIds.BismuthAnvil and <= Content.OreIds.SteelAnvil + 3 => CoreKinds + (id - Content.OreIds.BismuthAnvil) / 4,
        _ => -1,
    };

    public static bool Is(ushort id) => Index(id) >= 0;

    /// <summary>Die Art dieses Ambosses (nur für Ambosse).</summary>
    public static Kind Of(ushort id) => Kinds[Index(id)];

    /// <summary>Stufe des Ambosses: 0 Kupfer, 1 Bronze, 2 Eisen.</summary>
    public static int Tier(ushort id) => Of(id).Tier;

    public static int Facing(ushort id) => id is >= BlockIds.AnvilEast and <= BlockIds.AnvilWest ? id - BlockIds.AnvilEast + 1 : id - Of(id).First;

    private static ushort In(Kind kind, int facing) => (facing & 3) == 0 ? kind.First
        : (ushort)((kind.First == BlockIds.Anvil ? BlockIds.AnvilEast - 1 : kind.First) + (facing & 3));

    /// <summary>Eisenamboss in dieser Richtung.</summary>
    public static ushort Make(int facing) => In(Kinds[Iron], facing);

    /// <summary>Kupfer-, Bronze- oder Eisenamboss (die Stufe) in dieser Richtung.</summary>
    public static ushort Make(int tier, int facing) => In(Kinds[tier], facing);

    /// <summary>Derselbe Amboss in einer anderen Richtung.</summary>
    public static ushort Rotated(ushort id, int facing) => In(Of(id), facing);

    /// <summary>Der Amboss als Gegenstand (nach Norden).</summary>
    public static ushort Base(ushort id) => Of(id).First;

    /// <summary>
    /// Was ein Amboss dieser Stufe schmieden kann (wie vom Nutzer bestätigt): Kupfer und Bronze jeder, Eisen ab Bronze, Stahl und
    /// Blasenstahl nur der Eisenamboss.
    /// </summary>
    public static bool CanWork(int tier, Metal m) => tier >= Needed(m);

    private static int Needed(Metal m) => Items.ToolMaterials.Find(m)?.AnvilTier ?? Iron;

    /// <summary>Welcher Amboss für dieses Metall nötig ist, für Hinweise.</summary>
    public static string NeededFor(Metal m) => Needed(m) == Bronze ? "einen Bronze- oder Eisenamboss" : "einen Eisenamboss";

    /// <summary>Kacheln von Bahn, Körper und Inventarbild.</summary>
    public static (int Top, int Side, int Item) Tiles(ushort id)
    {
        int kind = Index(id);
        if (kind == Iron) return (BlockRegistry.TileAnvilTop, BlockRegistry.TileAnvilSide, BlockRegistry.TileAnvilItem);
        int first = kind == Copper ? BlockRegistry.TileCopperAnvilTop : kind == Bronze ? BlockRegistry.TileBronzeAnvilTop
            : Content.ContentPacks.Of(Content.ContentId.Ores).FirstTile + Content.OreTiles.Anvil0 + (kind - CoreKinds) * 3;
        return (first, first + 1, first + 2);
    }

    /// <summary>
    /// Punkt (x, z) in Pixeln eines nach Norden gesetzten Ambosses (Horn nach +X) in den Block mit dieser Richtung drehen:
    /// Osten Horn nach +Z, Süden nach −X, Westen nach −Z.
    /// </summary>
    public static (float X, float Z) Turn(int facing, float x, float z) => (facing & 3) switch
    {
        0 => (x, z),
        1 => (16 - z, x),
        2 => (16 - x, 16 - z),
        _ => (z, 16 - x),
    };

    /// <summary>Rechteck (x0, z0, x1, z1) gedreht, wieder mit kleinerem Wert vorn.</summary>
    public static (float X0, float Z0, float X1, float Z1) TurnRect(int facing, float x0, float z0, float x1, float z1)
    {
        var (ax, az) = Turn(facing, x0, z0);
        var (bx, bz) = Turn(facing, x1, z1);
        return (System.Math.Min(ax, bx), System.Math.Min(az, bz), System.Math.Max(ax, bx), System.Math.Max(az, bz));
    }

    internal static BlockDef Def(ushort id, int facing)
    {
        var kind = Of(id);
        var (top, side, item) = Tiles(id);
        var (x0, z0, x1, z1) = TurnRect(facing, 0, 3, 16, 13);
        return new BlockDef(id, facing == 0 ? kind.Key : kind.Key + "_" + facing, kind.Name, RenderKind.Model, true, 4.0f, kind.First, top, side, side)
            {
                Interactable = true, Material = BlockMaterial.Stone, ItemTile = item,
                Box = ((byte)x0, 0, (byte)z0, (byte)x1, Top, (byte)z1),
            };
    }
}

public static class Facings
{
    public static bool Has(ushort id) => Base(id) != id || Content.GameIds.FacingBase(id) != 0 || Content.DyeingIds.FacingBase(id) != 0 || Content.RelicIds.FacingBase(id) != 0 || Content.Animals.PetIds.FacingBase(id) != 0 || Content.SkyIds.FacingBase(id) != 0 || Content.FloraIds.FacingBase(id) != 0 || Content.HomeIds.FacingBase(id) != 0 || Content.HandIds.FacingBase(id) != 0 || Content.HouseIds.FacingBase(id) != 0 || Content.GardenIds.FacingBase(id) != 0 || Content.Wool.WoolIds.Is(id) || Content.StudioIds.Is(id) || Content.EpochIds.FacingBase(id) != 0 || Content.SteelIds.FacingBase(id) != 0 || Content.SpanIds.FacingBase(id) != 0 || Content.LeisureIds.FacingBase(id) != 0 || Content.KilnIds.FacingBase(id) != 0 || Content.HearthIds.FacingBase(id) != 0 || Content.MusicIds.FacingBase(id) != 0 || Content.PantryIds.FacingBase(id) != 0 || Content.PreserveIds.FacingBase(id) != 0 || Content.PipeIds.FacingBase(id) != 0 || Nature.IsCarcass(id) || Stowage.Is(id) || Content.DecoShelf.Is(id) || Content.JoineryIds.IsFaced(id) || Content.TrophyIds.IsMount(id) || Content.FurnishIds.FacingBase(id) != 0 || Content.Thrown.ScrewLift.IsPorted(id) || id is BlockIds.Chute or BlockIds.Conveyor or BlockIds.BeltRoller or BlockIds.ConveyorUp or BlockIds.ConveyorDown or BlockIds.Grabber
        or BlockIds.ClayOven or BlockIds.ClayOvenLit or BlockIds.ClayOvenHot or BlockIds.BreadBoard
        or BlockIds.FruitPress or BlockIds.FruitPressHalf or BlockIds.FruitPressDown or BlockIds.Still or BlockIds.StillBoiling
        or BlockIds.WildHive or BlockIds.Skep or BlockIds.SkepBees or BlockIds.SkepFull || Sleeping.Is(id) && Sleeping.Base(id) == id || MachineFacings.IsBase(id) || Ladders.Is(id)
        || Stoves.Of(id) is { Faced: true } || Electrics.IsFaced(id) || Modern.KindAt(id) is { Faced: true } || Clutter.Is(id) || Metalwork.FacingBase(id) != 0 || FieldMachines.FacingBase(id) != 0 || Graves.FacingBase(id) != 0;

    /// <summary>Erste Kennung (zugleich der Gegenstand), bei anderen Blöcken der Block selbst.</summary>
    public static ushort Base(ushort id) => id switch
    {
        >= BlockIds.Chute and < BlockIds.Chute + 4 => BlockIds.Chute,
        >= BlockIds.Conveyor and < BlockIds.Conveyor + 4 => BlockIds.Conveyor,
        >= BlockIds.BeltRoller and < BlockIds.BeltRoller + 4 => BlockIds.BeltRoller,
        >= BlockIds.ConveyorUp and < BlockIds.ConveyorUp + 4 => BlockIds.ConveyorUp,
        >= BlockIds.ConveyorDown and < BlockIds.ConveyorDown + 4 => BlockIds.ConveyorDown,
        >= BlockIds.Grabber and < BlockIds.Grabber + 4 => BlockIds.Grabber,
        >= BlockIds.ClayOven and < BlockIds.ClayOven + 4 => BlockIds.ClayOven,
        >= BlockIds.ClayOvenLit and < BlockIds.ClayOvenLit + 4 => BlockIds.ClayOvenLit,
        >= BlockIds.ClayOvenHot and < BlockIds.ClayOvenHot + 4 => BlockIds.ClayOvenHot,
        >= BlockIds.BreadBoard and < BlockIds.BreadBoard + 4 => BlockIds.BreadBoard,
        >= BlockIds.FruitPress and < BlockIds.FruitPress + 4 => BlockIds.FruitPress,
        >= BlockIds.FruitPressHalf and < BlockIds.FruitPressHalf + 4 => BlockIds.FruitPressHalf,
        >= BlockIds.FruitPressDown and < BlockIds.FruitPressDown + 4 => BlockIds.FruitPressDown,
        >= BlockIds.Still and < BlockIds.Still + 4 => BlockIds.Still,
        >= BlockIds.StillBoiling and < BlockIds.StillBoiling + 4 => BlockIds.StillBoiling,
        >= BlockIds.WildHive and < BlockIds.WildHive + 4 => BlockIds.WildHive,
        >= BlockIds.Skep and < BlockIds.Skep + 4 => BlockIds.Skep,
        >= BlockIds.SkepBees and < BlockIds.SkepBees + 4 => BlockIds.SkepBees,
        >= BlockIds.SkepFull and < BlockIds.SkepFull + 4 => BlockIds.SkepFull,
        _ when Content.DecoShelf.Is(id) => Content.DecoShelf.BaseOf(id), // Paket Deco
        _ when Content.JoineryIds.IsFaced(id) => Content.JoineryIds.FacedBase(id), // Paket Joinery
        _ when Content.FloraIds.FacingBase(id) is var flora and not 0 => flora, // Paket Flora
        _ when Content.FurnishIds.FacingBase(id) is var furnish and not 0 => furnish, // Paket Furnish
        _ when Content.HomeIds.FacingBase(id) is var home and not 0 => home, // Paket Homeware
        _ when Content.HandIds.FacingBase(id) is var hand and not 0 => hand, // Paket Handcraft
        _ when Content.HouseIds.FacingBase(id) is var house and not 0 => house, // Paket House
        _ when Content.GardenIds.FacingBase(id) is var garden and not 0 => garden, // Paket Garden
        _ when Content.StudioIds.FacingBase(id) is var studio and not 0 => studio, // Paket Writing
        _ when Content.Wool.WoolIds.FacingBase(id) is var wool and not 0 => wool, // Paket Wool
        _ when Content.EpochIds.FacingBase(id) is var late and not 0 => late, // Paket Epochs
        _ when Content.SteelIds.FacingBase(id) is var works and not 0 => works, // Paket Steel
        _ when Content.SpanIds.FacingBase(id) is var span and not 0 => span, // Paket Spans
        _ when Content.LeisureIds.FacingBase(id) is var fun and not 0 => fun, // Paket Leisure
        _ when Content.KilnIds.FacingBase(id) is var kiln and not 0 => kiln, // Paket Kiln
        _ when Content.HearthIds.FacingBase(id) is var hearth and not 0 => hearth, // Paket Hearth
        _ when Content.MusicIds.FacingBase(id) is var music and not 0 => music, // Paket Music
        _ when Content.PantryIds.FacingBase(id) is var pantry and not 0 => pantry, // Paket Pantry
        _ when Content.DyeingIds.FacingBase(id) is var dyer and not 0 => dyer, // Paket Dyeing
        _ when Content.PreserveIds.FacingBase(id) is var kept and not 0 => kept, // Paket Preserves
        _ when Content.PipeIds.FacingBase(id) is var post and not 0 => post, // Paket Pipeline
        _ when Content.GameIds.FacingBase(id) is var game and not 0 => game, // Paket Games
        _ when Content.RelicIds.FacingBase(id) is var relic and not 0 => relic, // Paket Relics
        _ when Content.Animals.PetIds.FacingBase(id) is var pet and not 0 => pet, // Paket Animals
        _ when Content.SkyIds.FacingBase(id) is var sky and not 0 => sky, // Paket Weather: Fernrohr, Sternkarte
        _ when Nature.FacingBase(id) is var beast and not 0 => beast, // trockene Kadaver
        _ when Stowage.Is(id) => Stowage.FacingBase(id), // Paket Chests
        _ when Content.Thrown.ScrewLift.IsPorted(id) => Content.Thrown.ScrewLift.Ported,
        _ when Content.TrophyIds.IsMount(id) => Content.TrophyIds.MountFacingBase(id), // Paket Deko
        _ when Metalwork.FacingBase(id) is var metalwork and not 0 => metalwork, // Gruppe Metall: Blasebälge
        _ when FieldMachines.FacingBase(id) is var field and not 0 => field, // Feldmaschinen
        _ when Graves.FacingBase(id) is var grave and not 0 => grave, // Grabsteine, Kreuze, Bänke
        _ when Clutter.Is(id) => Clutter.Base(id), // Ruinen-Zierat: morsch und wiederhergestellt je ihre erste Richtung
        _ when Sleeping.Is(id) => Sleeping.Base(id),
        _ when Ladders.Is(id) => Ladders.ItemOf(id),
        // Kochherde: kalt und brennend haben je ihre eigene erste Kennung, damit angezündet die Richtung bleibt
        _ when Stoves.Of(id) is { Faced: true } stove => Stoves.Make(stove, Stoves.IsLit(id)),
        _ when Modern.KindAt(id) is { Faced: true } => Modern.FacingBase(id),
        _ when Electrics.IsFaced(id) => Electrics.FacingBase(id), // Strom: „aus“ und „an“ haben je ihre eigene erste Kennung
        _ => MachineFacings.Base(id), // Teil 3: Maschinen mit Rückseiten-Anschluss
    };

    public static int Of(ushort id) => MachineFacings.Is(id) ? MachineFacings.Facing(id) : id - Base(id);

    public static ushort Make(ushort baseId, int facing) =>
        MachineFacings.IsBase(baseId) ? MachineFacings.Make(baseId, facing) : (ushort)(baseId + (facing & 3));

    /// <summary>Schritt in Richtung <paramref name="facing"/>.</summary>
    public static (int X, int Z) Dir(int facing) => (facing & 3) switch
    {
        0 => (0, -1),
        1 => (1, 0),
        2 => (0, 1),
        _ => (-1, 0),
    };

    public static string Name(int facing) => (facing & 3) switch { 0 => "Norden", 1 => "Osten", 2 => "Süden", _ => "Westen" };
}

/// <summary>
/// Rüstungsständer: zwei Blöcke übereinander. Kennung = erste + oben × 4 + Richtung (wohin seine Vorderseite zeigt, wie bei Türen:
/// 0 = Norden −Z, 1 = Osten, 2 = Süden, 3 = Westen). Der Inhalt liegt beim unteren Block.
/// </summary>
public static class ArmorStands
{
    public const int States = 8;

    public static bool Is(ushort id) => id >= BlockIds.ArmorStand && id < BlockIds.ArmorStand + States;
    public static bool IsUpper(ushort id) => ((id - BlockIds.ArmorStand) & 4) != 0;
    public static int Facing(ushort id) => (id - BlockIds.ArmorStand) & 3;
    public static ushort Make(int facing, bool upper) => (ushort)(BlockIds.ArmorStand + (upper ? 4 : 0) + (facing & 3));
}

/// <summary>
/// Türen bestehen aus zwei Blöcken (unten und oben). Jeder Zustand ist ein eigener Block:
/// Kennung = erste Kennung + oben × 8 + offen × 4 + Richtung (0 = Blick nach Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X).
/// Als Gegenstand gilt die erste Kennung (unten, zu, Norden).
/// </summary>
public static class Doors
{
    public const int States = 16;

    public static bool IsDoor(ushort id) => IsOakDoor(WoodVariants.Oak(id));

    private static bool IsOakDoor(ushort id) =>
        id >= BlockIds.WoodDoor && id < BlockIds.IronDoor + States || id >= BlockIds.CrudeDoor && id < BlockIds.CrudeDoor + States || BeehiveKiln.IsDoor(id) || Content.JoineryIds.IsBarDoor(id)
        || Content.FurnishIds.IsWindowDoor(id) || Content.HandIds.IsPaneDoor(id) || Content.GardenIds.IsDoor(id);

    /// <summary>Erste Kennung der Tür (zugleich der Gegenstand).</summary>
    public static ushort Base(ushort id) => WoodVariants.Like(id, OakBase(WoodVariants.Oak(id)));

    private static ushort OakBase(ushort id) => Content.HandIds.IsPaneDoor(id) ? Content.HandIds.ItemOf(id) : Content.GardenIds.IsDoor(id) ? Content.GardenIds.DoorBase(id) : Content.FurnishIds.IsWindowDoor(id) ? Content.FurnishIds.WindowDoor : Content.JoineryIds.IsBarDoor(id) ? Content.JoineryIds.BarDoor : BeehiveKiln.IsDoor(id) ? Content.OreIds.KilnDoor
        : id >= BlockIds.CrudeDoor ? BlockIds.CrudeDoor : id >= BlockIds.IronDoor ? BlockIds.IronDoor : BlockIds.WoodDoor;

    /// <summary>Vintage Story: die einfache Tür fällt bei jedem Öffnen oder Schließen mit 8 % Wahrscheinlichkeit aus den Angeln.</summary>
    public const double CrudeFallChance = 0.08;

    public static int Facing(ushort id) => (id - Base(id)) & 3;
    public static bool IsOpen(ushort id) => ((id - Base(id)) & 4) != 0;
    public static bool IsUpper(ushort id) => ((id - Base(id)) & 8) != 0;

    public static ushort Make(ushort baseId, int facing, bool open, bool upper) =>
        (ushort)(baseId + (upper ? 8 : 0) + (open ? 4 : 0) + (facing & 3));

    /// <summary>Der andere Teil derselben Tür liegt darüber oder darunter.</summary>
    public static int PartnerOffset(ushort id) => IsUpper(id) ? -1 : 1;

    /// <summary>Richtung aus dem Blickwinkel des Spielers (Yaw in Bogenmaß, 0 = Blick nach −Z).</summary>
    public static int FacingFromYaw(double yaw)
    {
        double a = yaw % (System.Math.PI * 2);
        if (a < 0) a += System.Math.PI * 2;
        int quarter = (int)System.Math.Round(a / (System.Math.PI / 2)) % 4;
        // Yaw dreht gegen den Uhrzeigersinn: 0 = Norden, π/2 = Westen, π = Süden, 3π/2 = Osten.
        return quarter switch { 0 => 0, 1 => 3, 2 => 2, _ => 1 };
    }

    /// <summary>
    /// Maße des Türblatts in Pixeln. Wie in Vintage Story steht es zu auf der Seite, von der man beim Setzen schaute, hängt links und schwingt
    /// von einem weg in den Block hinein. Das Blatt ist zwei Pixel dick und liegt bündig am Blockrand.
    /// </summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) Box(int facing, bool open) => (facing, open) switch
    {
        (0, false) or (3, true) => (0, 0, 14, 16, 16, 16),
        (1, false) or (0, true) => (0, 0, 0, 2, 16, 16),
        (2, false) or (1, true) => (0, 0, 0, 16, 16, 2),
        _ => (14, 0, 0, 16, 16, 16),
    };

    /// <summary>An welcher Ecke (Pixel) das Blatt hängt: vom Setzenden aus links, zu und offen dieselbe.</summary>
    public static (int X, int Z) Hinge(int facing) => facing switch { 0 => (0, 16), 1 => (0, 0), 2 => (16, 0), _ => (16, 16) };

    /// <summary>Das Türblatt: Nur daran stößt man, und nur wer es ansieht, meint die Tür, ob sie zu ist oder offen steht.</summary>
    public static GateBox Leaf(ushort id)
    {
        if (Content.GardenIds.IsSlider(id)) return Content.GardenShapes.SliderBox(id); // Paket Garden: gleitet zur Seite
        var b = Box(Facing(id), IsOpen(id));
        return new(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1);
    }

    /// <summary>Trifft ein Strahl (Ursprung im Block gemessen) das Türblatt? Wie <see cref="Gates.Hit"/>.</summary>
    public static (int Nx, int Ny, int Nz, double T)? Hit(ushort id, Vec3d origin, Vec3d dir) => Gates.Enter(Leaf(id), origin, dir);

    /// <summary>Stünde ein Spieler mit den Füßen an <paramref name="feet"/> im Blatt dieser Türhälfte?</summary>
    public static bool LeafTouches(ushort id, BlockPos p, Vec3d feet) => Gates.Touches(Leaf(id), p.X, p.Y, p.Z,
        feet.X - Physics.PlayerBody.HalfWidth, feet.Y, feet.Z - Physics.PlayerBody.HalfWidth,
        feet.X + Physics.PlayerBody.HalfWidth, feet.Y + Physics.PlayerBody.Height, feet.Z + Physics.PlayerBody.HalfWidth);
}

/// <summary>
/// Fruchtbarkeit des Bodens in fünf Stufen: 0 %, 25 %, 50 %, 75 %, 100 %. Erde, Grasboden und Ackerboden gibt es je Stufe
/// als eigenen Block, damit die Fruchtbarkeit beim Abbauen, Tragen und Hacken mitgeht.
/// Dazu kommt mit der Moderne die Pflanzerde (<see cref="MadeTier"/>): In der Welt gibt es sie nicht, sie wird gemischt.
/// </summary>
public static class Soil
{
    public const int Tiers = 5;

    /// <summary>Die bisherige Erde ist die mittlere Stufe.</summary>
    public const int DefaultTier = 2;

    /// <summary>Pflanzerde: Stufe über den gewachsenen Böden, Fruchtbarkeit in Prozent. Grasboden gibt es davon nicht.</summary>
    public const int MadeTier = Tiers, MadePercent = 150;

    private static readonly ushort[] DirtIds =
        [BlockIds.DirtTier0, BlockIds.DirtTier0 + 1, BlockIds.Dirt, BlockIds.DirtTier0 + 2, BlockIds.DirtTier0 + 3, BlockIds.PlantingSoil];
    private static readonly ushort[] GrassIds =
        [BlockIds.GrassTier0, BlockIds.GrassTier0 + 1, BlockIds.Grass, BlockIds.GrassTier0 + 2, BlockIds.GrassTier0 + 3];
    private static readonly ushort[] FarmlandIds =
        [BlockIds.FarmlandTier0, BlockIds.FarmlandTier0 + 1, BlockIds.Farmland, BlockIds.FarmlandTier0 + 2, BlockIds.FarmlandTier0 + 3, BlockIds.PlantingField];

    /// <summary>Fruchtbarkeit in Prozent wie die Böden in Vintage Story: sehr arm 5, arm 25, mittel 50, Kompost 65, reich 80.</summary>
    public static int Percent(int tier) => PercentTable[System.Math.Clamp(tier, 0, MadeTier)];

    private static readonly int[] PercentTable = [5, 25, 50, 65, 80, MadePercent];

    /// <summary>Kennwort-Zusatz einer Stufe (bleibt wie vor Vintage-Treue 3: 0, 25, 75, 100).</summary>
    public static int KeyPercent(int tier) => tier * 25;

    public static ushort Dirt(int tier) => DirtIds[System.Math.Clamp(tier, 0, MadeTier)];
    public static ushort Grass(int tier) => GrassIds[System.Math.Clamp(tier, 0, Tiers - 1)];
    public static ushort Farmland(int tier) => FarmlandIds[System.Math.Clamp(tier, 0, MadeTier)];

    public static bool IsDirt(ushort id) => Array.IndexOf(DirtIds, id) >= 0;
    public static bool IsGrass(ushort id) => Array.IndexOf(GrassIds, id) >= 0;
    public static bool IsFarmland(ushort id) => Array.IndexOf(FarmlandIds, id) >= 0;
    public static bool IsSoil(ushort id) => Tier(id) >= 0;

    /// <summary>Stufe 0–4 eines Bodens (5: Pflanzerde), −1 wenn es keiner ist.</summary>
    public static int Tier(ushort id)
    {
        int i = Array.IndexOf(DirtIds, id);
        if (i < 0) i = Array.IndexOf(GrassIds, id);
        if (i < 0) i = Array.IndexOf(FarmlandIds, id);
        return i;
    }

    /// <summary>
    /// Stufe 0–4 eines Bodens, in dem etwas wächst: wie <see cref="Tier"/>, dazu die Böden der Klimazonen
    /// (<see cref="BlockIds.ClimateTier"/>). Danach richten sich Hacke, Eichensamen, Blickziel und die Erde beim Abbauen. <see cref="Tier"/> und
    /// <see cref="IsGrass"/> meinen weiter nur gewöhnliche Erde und Gras, denn daran hängen Erzeugung und Zeichnung der Welt.
    /// </summary>
    public static int GroundTier(ushort id) => Tier(id) is var t and >= 0 ? t : BlockIds.IsPeat(id) ? Peat.Tier : BlockIds.ClimateTier(id);

    /// <summary>Kann hier etwas wurzeln (Erde, Gras, Acker, Torf und die Böden der Klimazonen außer Sand und Firn)?</summary>
    public static bool CanPlant(ushort id) => GroundTier(id) >= 0;

    /// <summary>Lässt sich der Boden mit der Hacke zu Acker lockern? Wie <see cref="CanPlant"/>, nur kein fertiger Acker und kein Torf (wie in Vintage Story).</summary>
    public static bool CanTill(ushort id) => CanPlant(id) && !IsFarmland(id) && !BlockIds.IsPeat(id);

    /// <summary>Fruchtbarkeit als Anteil (0–0,8, Pflanzerde 1,5), −1 wenn es kein Boden ist.</summary>
    public static double Fertility(ushort id) => Tier(id) is var t and >= 0 ? Percent(t) / 100.0 : -1;
}

/// <summary>Woraus ein Block besteht: bestimmt, welches Werkzeug hilft.</summary>
public enum BlockMaterial : byte
{
    None,
    Soil,    // Schaufel
    Wood,    // Beil
    Stone,   // Spitzhacke
    Plant,   // Messer
    Leaves,  // Messer
}

public enum RenderKind : byte
{
    Invisible,
    Opaque,   // voller Würfel, verdeckt Nachbarn
    Liquid,
    Plant,    // zwei gekreuzte Flächen (Gras, Sträucher)
    Torch,    // schmaler Stab
    Pebble,   // flacher Stein am Boden
    Box,      // Quader kleiner als ein Block (Brenngrube, Gefäß), siehe BlockDef.Box
    Pipe,     // Lagerleitung: dünner Stab, verbindet sich mit Nachbarn
    Workpiece, // Werkstück am Boden: zeichnet das Spiel selbst aus Würfeln (nicht im Chunk-Netz)
    Model,    // festes 3D-Modell aus Quadern (Meshing.Models), im Chunk-Netz
    Rotor,    // drehendes Modell (Wasserrad, Windrad): zeichnet das Spiel selbst, nicht im Chunk-Netz
    Chiseled, // gemeißelter Block: Würfel nach der Form im Chunk (Umbau Schritt 7), im Chunk-Netz
    Lava,     // Lava: zäh fließend, Höhe je Fließstufe, leuchtet (Content/Modes), im Chunk-Netz
}

/// <summary>Beschreibung eines Blocktyps.</summary>
public sealed record BlockDef(
    ushort Id,
    string Key,
    string Name,
    RenderKind Render,
    bool Solid,
    float Hardness,       // Sekunden zum Abbauen mit der Hand, negativ = unzerstörbar
    ushort Drop,          // Gegenstand beim Abbauen, Air = nichts
    int TileTop,
    int TileSide,
    int TileBottom)
{
    // Pilze heißen in jeder Welt anders (ShroomLore); alles andere, wie es in der Tabelle steht
    private readonly string _name = Name;
    public string Name { get => Mushrooms.Of(Id) is { } shroom ? shroom.Name : _name; init => _name = value; }

    /// <summary>Der Name aus der Tabelle, um Blöcke zu vergleichen, nie zum Zeigen.</summary>
    internal string TableName => _name;

    /// <summary>Eigenes Licht (0–15), etwa bei Fackeln.</summary>
    public byte LightEmission { get; init; }

    /// <summary>Wie stark Licht beim Durchgang zusätzlich abnimmt (0 = gar nicht, 15 = lässt nichts durch).</summary>
    /// <summary>
    /// So viel Himmelslicht schluckt ein Block Wasser. Vorher waren es zwei Stufen: Ab sieben Blöcken Tiefe war der Grund stockdunkel, auch mittags.
    /// </summary>
    public const byte WaterOpacity = 1;

    public byte LightOpacity { get; init; } = Render == RenderKind.Opaque ? (byte)15 : (byte)0;

    /// <summary>
    /// Grafik-Plan, Teil 17: so stark dämpft Laub das Licht (vorher 2). Mit den größeren Kronen wäre der Waldboden sonst fast schwarz.
    /// </summary>
    public const byte LeafOpacity = 1;

    /// <summary>Färbt sich mit den Jahreszeiten (Gras, Laub, Pflanzen).</summary>
    public bool SeasonTinted { get; init; }

    /// <summary>Wird beim Bauen einfach ersetzt (Luft, Wasser, hohes Gras).</summary>
    public bool Replaceable { get; init; } = Id == BlockIds.Air || Render == RenderKind.Liquid;

    /// <summary>Braucht einen festen Block darunter (Pflanzen, Fackeln) und fällt sonst weg.</summary>
    public bool NeedsSupport { get; init; }

    public BlockMaterial Material { get; init; }

    /// <summary>Gibt nur mit dem passenden Werkzeug etwas her (Stein nur mit Spitzhacke).</summary>
    public bool NeedsTool { get; init; }

    /// <summary>Mindeststufe des Werkzeugs (Feuerstein 1, Kupfer 2, Bronze 3, Eisen 4), etwa für Gestein und Erze.</summary>
    public int MinTier { get; init; } = 1;

    /// <summary>Bild als Gegenstand (Schnellleiste, am Boden). Standard: Seitenfläche.</summary>
    public int ItemTile { get; init; } = TileSide;

    /// <summary>Maße bei <see cref="RenderKind.Box"/> in Pixeln (0–16): x0, y0, z0, x1, y1, z1.</summary>
    public (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) Box { get; init; } = (0, 0, 0, 16, 16, 16);

    /// <summary>Rechtsklick öffnet oder benutzt den Block (Feuerstelle, Brenngrube, Gefäß).</summary>
    public bool Interactable { get; init; }

    public bool Breakable => Hardness >= 0;
    public bool Opaque => Render == RenderKind.Opaque;
}

/// <summary>Alle Blocktypen. Vorerst fest im Code, später aus Daten.</summary>
public static partial class BlockRegistry
{
    // Kachelnummern der Texturen, siehe Meshing.TextureAtlas. Nur hinten anfügen.
    public const int TileBedrock = 0, TileStone = 1, TileDirt = 2, TileGrassTop = 3, TileGrassSide = 4,
        TileSand = 5, TileGravel = 6, TileWater = 7, TileLogSide = 8, TileLogTop = 9, TileLeaves = 10,
        TileTorch = 11, TileBerryBush = 12, TileBerryBushRipe = 13, TileTallGrass = 14;

    // Bilder für Gegenstände, die keine Blöcke sind (nur für Symbole).
    public const int TileMeat = 15, TilePoultry = 16, TileBerries = 17, TileHide = 18, TileFeather = 19;

    public const int TileStick = 20, TileFlint = 21, TileFiber = 22, TileCordage = 23, TileKnife = 24, TileAxe = 25,
        TilePickaxe = 26, TileShovel = 27, TileSpear = 28, TileSapling = 29, TileLooseFlint = 30;

    public const int TileClay = 31, TileClayBall = 32, TileCampfire = 33, TileCampfireLit = 34, TileKilnTop = 35,
        TileKilnSide = 36, TileKilnLit = 37, TileVesselTop = 38, TileVesselSide = 39, TileVesselItem = 40,
        TileRawVessel = 41, TileMudBrick = 42, TileWattleDaub = 43, TileCookedMeat = 44, TileCookedPoultry = 45,
        TileFireDrill = 46;

    public const int TileFarmland = 47, TileWheat0 = 48, TileCarrot0 = 52, TileHoe = 56, TileWheatSeeds = 57, TileWheatItem = 58,
        TileRoastedGrain = 59, TileCarrotItem = 60, TileEgg = 61, TileCookedEgg = 62, TileRot = 63;

    /// <summary>Böden mit anderer Fruchtbarkeit: je Stufe (0, 25, 75, 100 %) Erde, Grasboden-Seite, Acker oben.</summary>
    public const int TileSoil0 = 64;

    public const int TileBone = 76, TileBoneMeal = 77, TileManure = 78, TileWoodAsh = 79, TilePotash = 80, TileFertilizer = 81;

    // Meilenstein 4: Erze (Kupfer, Zinn, Eisen, Salpeter, Phosphorit) und Kalkstein
    public const int TileOre0 = 82, TileLimestone = 87;

    public const int TileCharcoal = 88, TileCopperNugget = 89, TileCassiterite = 90, TileIronOreChunk = 91, TileSaltpeter = 92,
        TilePhosphorite = 93, TileQuicklime = 94, TileMortar = 95, TileRawBrick = 96, TileBrick = 97, TileBloom = 98, TileTallow = 99;

    /// <summary>Barren (5), ungebrannte und gebrannte Gussformen (je 8), Werkzeuge (4 Metalle × 7), Rüstungen (4 × 4).</summary>
    public const int TileIngot0 = 100, TileRawMold0 = 105, TileMold0 = 113, TileMetalTool0 = 121, TileArmor0 = 149, TileCart = 165;

    public const int TilePlanks = 166, TileChestTop = 167, TileChestSide = 168, TilePipe = 169, TileTerminal0 = 170,
        TileInputChest = 176, TileOutputChest = 177, TileBellowsTop = 178, TileBellowsSide = 179, TileBrickWall = 180,
        TileSmelterTop = 181, TileSmelterSide = 182, TileSmelterLit = 183, TileBloomeryTop = 184, TileBloomerySide = 185,
        TileBloomeryLit = 186, TileForgeTop = 187, TileForgeSide = 188, TileForgeLit = 189, TileAnvilTop = 190, TileAnvilSide = 191,
        TileOilLamp = 192, TileWoodDoor = 193, TileIronDoor = 194, TileWoodDoorItem = 195, TileIronDoorItem = 196, TileOilLampItem = 197;

    // Meilenstein 5: Mechanik und Industrie
    public const int TileAxle = 198, TileWaterWheel = 199, TileWindmill = 200, TileWindmillTop = 201, TileMillTop = 202, TileMillSide = 203,
        TileSawTop = 204, TileSawSide = 205, TileHammerTop = 206, TileHammerSide = 207, TileBlastTop = 208, TileBlastSide = 209,
        TileBlastLit = 210, TileHopperTop = 211, TileHopperSide = 212, TileChute0 = 213, TileLever = 217, TileLeverOn = 218,
        TileLeverItem = 219, TileCoalOre = 220, TileSteamTop = 221, TileSteamSide = 222, TileSteamLit = 223, TilePumpTop = 224,
        TilePumpSide = 225, TileWaterPipe = 226, TileIrrigator = 227, TileIrrigatorWet = 228, TileWireTop = 229, TileWireSide = 230,
        TileConveyor0 = 231, TileConveyorSide = 235, TileGrabber0 = 236, TileGrabberSide = 240, TileTerminal4 = 241, TileTerminal4Top = 242,
        TileStoragePort = 243, TileAlarm = 244, TileAlarmOn = 245, TileCoal = 246, TileFlour = 247, TileDough = 248, TileBread = 249,
        TileCopperPlate = 250, TileIronPlate = 251, TileCopperWire = 252, TileGear = 253, TileWaterWheelItem = 254;

    // Umbau Schritt 1: Gestein, lose Brocken, Feuerstein-Klingen, Waschpfanne
    public const int TileGranite = 255, TileSandstone = 256, TileSlate = 257, TileBasalt = 258, TileLooseStones = 259, TileLooseCopper = 260,
        TileLooseTin = 261, TileLooseIron = 262, TileFree263 = 263, TileDryStoneWall = 264, TileStoneChunk = 265, TileFlintHead0 = 266,
        TileRawWashPan = 271, TileWashPan = 272, TileWashPanSand = 273, TileWashPanGravel = 274;

    // Umbau Schritt 2: Gussform am Boden, Tiegel
    public const int TileCastingMoldTop = 275, TileCastingMoldSide = 276, TileCastingMoldHot = 277, TileRawCrucible = 278, TileCrucible = 279,
        TileCrucibleMolten = 280;

    // Umbau Schritt 3: Schmiedestücke (Kupfer, Bronze, Eisen, Stahl), Bronze- und Stahlblech
    public const int TileSmithPiece0 = 281, TileBronzePlate = 285, TileSteelPlate = 286;

    // Umbau Schritt 4: Rennofen-Kamin, Zementierkiste, Ofenklappe
    public const int TileChimneySide = 287, TileChimneyTop = 288, TileCementTop = 289, TileCementSide = 290, TileCementLit = 291, TileHatch = 292;

    // Vintage-Treue 1: Trockengras, Feuerholz, Schüssel, Kochtopf, Mahlzeiten, Feuerstelle im Bau, Glut, Brenngrube im Bau, Meiler
    public const int TileDryGrass = 293, TileFirewood = 294, TileRawBowl = 295, TileBowl = 296, TileRawPot = 297, TilePot = 298, TilePotMeal = 299,
        TileBowlMeal = 300, TileFirepitBuild = 301, TileEmbers = 302, TileKilnGrass = 303, TileKilnSticks = 304, TileFirewoodSide = 305,
        TileFirewoodTop = 306, TileCharcoalPile = 307, TileCharcoalPitLit = 308;

    // Vintage-Treue 2: Grasstummel, verzweigtes Laub, lose Stöcke, Keimling, Fackeln, Flachs, Flechtwerk, Lehm, Feuersteinader, Steinwerkzeuge
    public const int TileGrassCut = 309, TileBranchyLeaves = 310, TileLooseSticks = 311, TileSeedling = 312, TileTorchUnlit = 313,
        TileTorchBurned = 314, TileFlax0 = 315, TileFlaxSeeds = 319, TileFlaxFibers = 320, TileFlaxGrain = 321, TileOakSeed = 322,
        TileWattleFence = 323, TileDaub = 324, TileDaubWattleRaw = 325, TileDaubWattleCracked = 326, TileCob = 327, TileMudBrickDark = 328,
        TileFlintVein = 329, TileStoneHead0 = 330, TileStoneKnife = 335, TileStoneAxe = 336, TileStoneShovel = 337, TileStoneHoe = 338,
        TileStoneSpear = 339;

    // Vintage-Treue 3
    public const int TileDeadCrop = 340, TileHenboxTop = 341, TileHenboxSide = 342, TileTroughTop = 343, TileTroughSide = 344,
        TileCarrotSeeds = 345, TileFertileEgg = 346;

    // Vintage-Treue 4: Modelle für Räder, Rotoren und Feuerstelle
    public const int TileSailCloth = 347, TileSailItem = 348, TileLargeSailItem = 349, TileLinen = 350, TileRotorIron = 351, TileAsh = 352,
        TileFlame = 353, TileWindmillLargeItem = 354, TileEmberBed = 355, TileCharred = 356,
        TileQuernStone = 357;

    // Vintage-Treue 6: Flächen für Töpferware als Modell (gebrannter Ton, Mahlzeit, Schmelze)
    public const int TileFiredClay = 358, TileMealTop = 359, TileMoltenTop = 360;

    // Vintage-Treue 6, Teil 2: Bilder für großes Zahnrad, Bremse, Kupplung, Übertragung, Kalk
    public const int TileLargeGearItem = 361, TileBrakeItem = 362, TileClutchItem = 363, TileTransmissionItem = 364, TileLime = 365;

    // Vintage-Treue 6, Teil 3: gebrannter Feuerstein, Feuersteinmehl, Feuerton, Feuerziegel roh und gebrannt
    public const int TileCalcinedFlint = 366, TileFlintPowder = 367, TileFireClay = 368, TileRawFireBrick = 369, TileFireBrick = 370,
        TileFireClayFace = 371, TileFireBrickFace = 372; // Flächen für Modelle (roh, gebrannt)

    // Vintage-Treue 6, Teil 4: Birke, Kiefer, drei Feldfrüchte (je vier Stufen, Frucht, Samen), Sensen je Metall, Kleidung
    public const int TileBirchTop = 373, TileBirchSide = 374, TileBirchLeaves = 375, TilePineTop = 376, TilePineSide = 377, TilePineLeaves = 378,
        TileOnion0 = 379, TileTurnip0 = 383, TileRye0 = 387,
        TileOnionItem = 391, TileOnionSeeds = 392, TileTurnipItem = 393, TileTurnipSeeds = 394, TileRyeItem = 395, TileRyeSeeds = 396,
        TileScythe0 = 397, TileFurHat = 401, TileFurCoat = 402, TileFurLeggings = 403, TileFurBoots = 404, TileLinenShirt = 405;

    // Vintage-Treue 7, Teil 1: vier Baumarten (Stirn, Rinde, Laub), sechs Feldfrüchte (je vier Stufen, Frucht, Samen)
    public const int TileMapleTop = 406, TileMapleSide = 407, TileMapleLeaves = 408, TileLarchTop = 409, TileLarchSide = 410, TileLarchLeaves = 411,
        TileWalnutTop = 412, TileWalnutSide = 413, TileWalnutLeaves = 414, TileAcaciaTop = 415, TileAcaciaSide = 416, TileAcaciaLeaves = 417,
        TileCabbage0 = 418, TileParsnip0 = 422, TileSoybean0 = 426, TilePeanut0 = 430, TileAmaranth0 = 434, TileSunflower0 = 438,
        TileCabbageItem = 442, TileCabbageSeeds = 443, TileParsnipItem = 444, TileParsnipSeeds = 445, TileSoybeanItem = 446, TileSoybeanSeeds = 447,
        TilePeanutItem = 448, TilePeanutSeeds = 449, TileAmaranthItem = 450, TileAmaranthSeeds = 451, TileSunflowerItem = 452, TileSunflowerSeeds = 453;

    // Vintage-Treue 7, Teil 2: Erz in Güten, je Erz (Kupfer, Zinn, Eisen) arm, reich, ergiebig
    public const int TileGradedOre0 = 454;

    // Vintage-Treue 7, Teil 4: einfache Tür, Öllampe aus Ton (roh und gebrannt)
    public const int TileCrudeDoor = 463, TileCrudeDoorItem = 464, TileRawOilLamp = 465, TileOilLampEmpty = 466;
    // Teil 4b: Eimer (leer, Wasser, Löschkalk), Flüssigkeiten, Fass
    public const int TileBucket = 467, TileBucketWater = 468, TileBucketLime = 469, TileWaterLiquid = 470, TileSlakedLime = 471,
        TileBarrelSide = 472, TileBarrelTop = 473;
    // Teil 4c: Blasenstahl
    public const int TileBlisterSteel = 474;
    // Amboss-Umbau, Teil A: Bild des Ambosses im Inventar
    public const int TileAnvilItem = 475;
    // Teil B: Zangen (Holz, dann Kupfer, Bronze, Eisen)
    public const int TileWoodTongs = 476, TileTongs0 = 477;
    // Teil D: Kupfer- und Bronzeamboss (je Bahn, Körper, Inventarbild), Ambossform ungebrannt und gebrannt
    public const int TileCopperAnvilTop = 480, TileBronzeAnvilTop = 483, TileRawAnvilMold = 486, TileAnvilMold = 487;

    // Alles bewegt sich, Teil 3: Bild des Verteilergetriebes
    public const int TileDistributorItem = 488;

    // Hochofen-Weg B, Teil 1
    public const int TileFireBrickWall = 489, TileCokeDoor = 490, TileCokeDoorLit = 491, TileCoke = 492;
    // Teil 2
    public const int TileHearthTop = 493, TileHearthTopLit = 494, TileTapHole = 495, TilePigIron = 496, TileSlag = 497;

    // Teil 3: Gusseisen (Zahnrad, Rohr, Formen für Topf, Zahnrad und Rohr)
    public const int TileCastGear = 498, TileCastPipe = 499, TileRawPotMold = 500, TilePotMold = 501, TileRawGearMold = 502, TileGearMold = 503,
        TileRawPipeMold = 504, TilePipeMold = 505, TileFineryTop = 506, TileFineryTopLit = 507, TileFinerySide = 508;

    // Schritt 6: Riemen des Förderbands, Wasserstrahl aus dem Rieselrohr
    public const int TileBelt = 509, TileWaterJet = 510;

    // Umbau Schritt 7: Meißel je Metall (Kupfer, Bronze, Eisen)
    public const int TileChisel0 = 511;

    // Vintage-Treue 8, Teil 1: neue Baumarten (Stirn, Rinde, Laub), Bambus (Stirn, Rohr, Laub), Bambusstangen, Bretter je Holzart
    public const int TileBaldCypressTop = 514, TileBaldCypressSide = 515, TileBaldCypressLeaves = 516, TileMedCypressTop = 517,
        TileMedCypressSide = 518, TileMedCypressLeaves = 519, TileRedwoodTop = 520, TileRedwoodSide = 521, TileRedwoodLeaves = 522,
        TileKapokTop = 523, TileKapokSide = 524, TileKapokLeaves = 525, TileEbonyTop = 526, TileEbonySide = 527, TileEbonyLeaves = 528,
        TilePurpleheartTop = 529, TilePurpleheartSide = 530, TilePurpleheartLeaves = 531, TileCrimsonKingLeaves = 532,
        TileGreenBambooTop = 533, TileGreenBambooSide = 534, TileGreenBambooLeaves = 535, TileBrownBambooTop = 536,
        TileBrownBambooSide = 537, TileBrownBambooLeaves = 538, TileBambooStakes = 539, TilePlanks1 = 540; // Bretter 540–551

    // Vintage-Treue 8, Teil 2: Milch
    public const int TileBucketMilk = 552, TileMilkLiquid = 553;
    // Vintage-Treue 8, Teil 3: je Stufe ein Bild (Reis 554–563, Maniok 564–572, Ananas 573–588, Kürbis 589–596, Fenchel 597–605,
    // Süßholz 606–614), Ranken 615–619, Kürbis 620–621, Gegenstände 622–637
    public const int TileRice0 = 554, TileCassava0 = 564, TilePineapple0 = 573, TilePumpkin0 = 589, TileFennel0 = 597, TileLicorice0 = 606,
        TilePumpkinVine0 = 615, TilePumpkinSide = 620, TilePumpkinTop = 621,
        TileRiceItem = 622, TileRiceSeeds = 623, TileCassavaItem = 624, TileCassavaSoaked = 625, TileCassavaPeeled = 626, TileCassavaSeeds = 627,
        TilePineappleItem = 628, TilePineappleSlice = 629, TilePineappleSeeds = 630, TilePumpkinItem = 631, TilePumpkinSlice = 632,
        TilePumpkinSeeds = 633, TileFennelItem = 634, TileFennelSeeds = 635, TileLicoriceItem = 636, TileLicoriceSeeds = 637;
    // Vintage-Treue 8, Teil 5: roter Ton, Quarz, Gold, kristallisiertes Erz (je Erz eins)
    public const int TileRedClay = 638, TileRedClayBall = 639, TileQuartz = 640, TileGoldNugget = 641, TileCrystalOre0 = 642;

    // Grafik-Plan, Teil 5: je zwei Abwandlungen der Gelände-Kacheln in TextureAtlas.VariedTiles
    public const int TileVariant0 = 645;
    public const int TileVariantEnd = TileVariant0 + 2 * 15;

    // Grafik-Plan, Teil 9: liegender Schnee
    public const int TileSnow = TileVariantEnd;
    public const int TileFern = TileSnow + 1, TileShrub = TileSnow + 2, TileFlower0 = TileSnow + 3; // Grafik-Plan, Teil 11
    public const int TileGrassFringe = TileFlower0 + BlockIds.FlowerKinds; // Grafik-Plan, Teil 15: Halme über der Grasblockkante
    public const int TileGrassBlade = TileGrassFringe + 1; // Grafik-Plan, Teil 24: Farbverlauf einzelner Halme, je Spalte ein Halm
    public const int TileMushroom0 = TileGrassBlade + 1; // Grafik-Plan, Teil 29: Steinpilz, Fliegenpilz
    public const int TileBigLeaf = TileMushroom0 + BlockIds.MushroomKinds, TileBromeliad = TileBigLeaf + 1, TileVine = TileBigLeaf + 2; // Grafik-Plan, Teil 31
    /// <summary>Grafik-Plan, Teil 33: Kristalle leuchten schwach, damit sie im Dunkel der Höhle schimmern (vorläufig von Claude).</summary>
    public const byte CrystalLight = 4;

    public const int TileCrystalQuartz = TileVine + 1, TileCrystalAmethyst = TileVine + 2; // Grafik-Plan, Teil 33

    /// <summary>
    /// Grafik-Plan, Teil 33: Fels mit Rost- und Erzflecken, je eine Kachel für Stein, Granit, Sandstein, Schiefer, Basalt und Kalkstein
    /// (<see cref="StainedRocks"/>); nur Bild, der Block bleibt derselbe.
    /// </summary>
    public const int TileStain0 = TileVine + 3;
    /// <summary>Grafik-Plan, Teil 34: Seite einer einblockhohen Grasstufe, ganz bewachsen (Gras bis zur unteren Kante, wenige Erdflecken).</summary>
    public const int TileGrassBank = TileStain0 + 6;
    /// <summary>
    /// Grafik-Plan, Teil 42: Fels unter freiem Himmel, verwittert (grauer) und teils mit Moos, je eine Kachel für bemooste Seiten (Moos von
    /// der Oberkante her), bemooste Oberseiten und blanken verwitterten Fels, in der Reihenfolge von <see cref="StainedRocks"/>; nur Bild,
    /// der Block bleibt derselbe. Jede Art hat <see cref="MossVariants"/> Abwandlungen mit eigenem Moosbild (neunter Vergleich: das Moos
    /// wiederholte sich als gleiche Zackenform von Block zu Block): Kachel = Anfang der Art + Abwandlung × 6 + Gestein.
    /// </summary>
    public const int MossVariants = 3;
    public const int TileMossSide0 = TileGrassBank + 1, TileMossTop0 = TileMossSide0 + 6 * MossVariants, TileWeathered0 = TileMossTop0 + 6 * MossVariants;
    // Werkzeuge in der Hand: feste Werkstoffkacheln (Holz, Knochen, Schnur, Feuerstein, Stein, dann Kupfer, Bronze, Eisen, Stahl)
    public const int TileToolWood = TileWeathered0 + 6 * MossVariants, TileToolBone = TileToolWood + 1, TileToolCord = TileToolWood + 2,
        TileToolFlint = TileToolWood + 3, TileToolStone = TileToolWood + 4, TileToolMetal0 = TileToolWood + 5;
    // helle Schneiden in der Reihenfolge Feuerstein, Stein, Kupfer, Bronze, Eisen, Stahl, dann Leder für die Griffe
    public const int TileToolEdge0 = TileToolMetal0 + 4, TileToolLeather = TileToolEdge0 + 6;
    /// <summary>Handmühle: heller Läuferstein, Mahlgut im Auge, Mehl.</summary>
    public const int TileQuernRunner = TileToolLeather + 1, TileQuernGrain = TileToolLeather + 2, TileQuernFlour = TileToolLeather + 3;
    public const int TileQuark = TileQuernFlour + 1, TileCheeseYoung = TileQuernFlour + 2, TileCheese = TileQuernFlour + 3;
    public const int TileOvenClay = TileCheese + 1, TileOvenSoot = TileCheese + 2, TileOvenItem = TileCheese + 3,
        TileLoafRaw = TileCheese + 4, TileLoafCrust = TileCheese + 5, TileLoaf = TileCheese + 6, TileBreadSlice = TileCheese + 7;
    // Koch-Plan, Schritt 3: Krume, Symbole und die Beläge in der Reihenfolge von Sandwiches (dahinter das Rührei)
    public const int TileCrumb = TileBreadSlice + 1, TileSandwich = TileBreadSlice + 2, TileOpenBread = TileBreadSlice + 3,
        TileBoardItem = TileBreadSlice + 4, TileTopping0 = TileBreadSlice + 5;
    public const int TileYolk = TileTopping0 + Items.Sandwiches.ToppingCount + 1; // Dotter vom Spiegelei
    // Koch-Plan, Schritt 4: Deckel, Kuchenteig, Krume, rohe Füllungen und Symbole
    public const int TilePieTop = TileYolk + 1, TileBatter = TileYolk + 2, TileCakeCrumb = TileYolk + 3,
        TileRawMeatFill = TileYolk + 4, TileRawPoultryFill = TileYolk + 5, TileRawPie = TileYolk + 6, TilePie = TileYolk + 7,
        TilePieSlice = TileYolk + 8, TileRawCake = TileYolk + 9, TileCake = TileYolk + 10, TileCakeSlice = TileYolk + 11;
    // Getränke, Teil 1: Weinrebe, Trauben, Obstpresse, Tonbecher; je Saft (Reihenfolge wie in Drinks.All) Tropfen, Eimer und Becher
    public const int TileGrapes = TileCakeSlice + 1, TileVineLeaf = TileCakeSlice + 2, TileGrapeSkin = TileCakeSlice + 3, TileVineItem = TileCakeSlice + 4,
        TilePressItem = TileCakeSlice + 5, TileRawCup = TileCakeSlice + 6, TileCup = TileCakeSlice + 7;
    public const int TileJuice0 = TileCup + 1, TileBucketJuice0 = TileJuice0 + 3, TileCupJuice0 = TileBucketJuice0 + 3;
    public const int TileJuiceTop0 = TileCupJuice0 + 3; // Oberfläche im Eimer und Becher
    public const int TileWine0 = TileJuiceTop0 + 3, TileBucketWine0 = TileWine0 + 3, TileCupWine0 = TileBucketWine0 + 3;
    public const int TileWineTop0 = TileCupWine0 + 3;
    public const int TileBrew0 = TileWineTop0 + 3, TileBucketBrew0 = TileBrew0 + 5, TileCupBeer = TileBucketBrew0 + 5; // Würze, Bier, Wodka, Honig, Met
    public const int TileCupVodka = TileCupBeer + 1, TileBrewTop0 = TileCupVodka + 1, TileSoakedGrain = TileBrewTop0 + 5, TileMalt = TileSoakedGrain + 1;
    public const int TileStillItem = TileMalt + 1, TileStillWater = TileStillItem + 1; // Destille
    // Teil 5: Becher Met, Wabenmasse des Stocks, Strohwulst, Flugloch (dunkel, voll: honiggelb), Symbole
    public const int TileCupMead = TileStillWater + 1, TileHive = TileCupMead + 1, TileSkepStraw = TileCupMead + 2, TileSkepHole = TileCupMead + 3,
        TileSkepHoleFull = TileCupMead + 4, TileSkepItem = TileCupMead + 5, TileSkepBeesItem = TileCupMead + 6, TileHoneycomb = TileCupMead + 7,
        TileBeeswax = TileCupMead + 8;
    // Schlafen: Pelz, Steppstoff und die Symbole der drei Schlafsäcke
    public const int TileFurPelt = TileBeeswax + 1, TileQuilt = TileBeeswax + 2, TileStrawBagItem = TileBeeswax + 3, TileFurBagItem = TileBeeswax + 4,
        TileDownBagItem = TileBeeswax + 5;
    public const int TileStrawBedItem = TileDownBagItem + 1, TileFeatherBedItem = TileDownBagItem + 2;
    public const int TileStrawMat = TileFeatherBedItem + 1; // lose Strohhalme für Strohsack und Strohmatratze
    // Jagd: Pfeilspitzen, Pfeile und Bogen
    public const int TileFlintArrowhead = TileStrawMat + 1, TileStoneArrowhead = TileStrawMat + 2, TileFlintArrow = TileStrawMat + 3,
        TileStoneArrow = TileStrawMat + 4, TileBow = TileStrawMat + 5;
    // Jagd, Teil 2: ein Symbol je neuem Gegenstand (Kennungen ab FlatBow), siehe Hunting
    public const int TileHunt0 = TileBow + 1;
    // Werkzeug-Varianten: ein Symbol je neuem Gegenstand (Kennungen ab FormTool0), siehe ToolForms
    public const int TileForms0 = TileHunt0 + Items.Hunting.NewItems;
    // Steinzeitwerkzeuge mit Knochengriff (Feuersteinmesser, -beil, Steinmesser, -beil): eigenes Symbol
    public const int TileBoneHandled0 = TileForms0 + Items.ToolForms.NewItems;
    // Neue Werkzeugmaterialien: je Teil eine Kachel, dazu Fläche und Schneide (siehe ToolMaterials); steht immer ganz hinten
    public const int TileCortex = TileBoneHandled0 + 4, TileWoodEnd = TileBoneHandled0 + 5;
    // Lagerblöcke (gemalt in TextureAtlas.Storage.cs): Beschläge, Holz, Messing, Flechtwerk, Stroh, Seil, Lagerbuch, Zifferblatt,
    // Öffnung des Lagerzugangs, je Stufe eine Schrankfront, dann die Symbole der Lagerblöcke (Vorratsgefäß: TileVesselItem)
    public const int TileStoreIron = TileShields0 + 30, TileStoreFrame = TileStoreIron + 1, TileBrass = TileStoreIron + 2,
        TileWickerRim = TileStoreIron + 3, TileStraw = TileStoreIron + 4, TileRope = TileStoreIron + 5, TileLedger = TileStoreIron + 6,
        TileGauge = TileStoreIron + 7, TilePortMouth = TileStoreIron + 8, TileCupboard0 = TileStoreIron + 9,
        TileStoreIcon0 = TileCupboard0 + 4, TileChestIcon = TileStoreIcon0, TileInputChestIcon = TileStoreIcon0 + 1,
        TileOutputChestIcon = TileStoreIcon0 + 2, TileBarrelIcon = TileStoreIcon0 + 3, TileHenboxIcon = TileStoreIcon0 + 4,
        TileTroughIcon = TileStoreIcon0 + 5, TileTerminalIcon0 = TileStoreIcon0 + 6, TileStoragePortIcon = TileStoreIcon0 + 10,
        TileAlarmIcon = TileStoreIcon0 + 11, TileStoragePipeIcon = TileStoreIcon0 + 12, TileStoreEnd = TileStoreIcon0 + 13;
    // Kriegswaffen (ab ItemIds.WarWeapon0) und Schilde (ab ItemIds.Shield0): ein Symbol je Gegenstand
    public const int TileWar0 = TileBoneHandled0 + 6, TileShields0 = TileWar0 + 24;
    // Wasserräder, Lagerböcke und Windrotoren (TextureAtlas.Rotors.cs): Eichenholz mit Maserung quer oder hochkant zur Kachel (sie
    // läuft so immer längs durch das Bauteil), Hirnholz, nasses Holz, Schmiedeeisen, behauener Stein
    public const int TileRotorTimber = TileStoreEnd, TileRotorTimberUp = TileRotorTimber + 1, TileRotorTimberEnd = TileRotorTimber + 2,
        TileRotorWet = TileRotorTimber + 3, TileRotorWetUp = TileRotorTimber + 4, TileRotorWrought = TileRotorTimber + 5,
        TileRotorFooting = TileRotorTimber + 6;
    // Öfen (siehe TextureAtlas.Ovens): Baustoffe und Glut, dahinter je Ofen ein Symbol, gezeichnet aus seinem Modell
    public const int TileOvFoot = TileRotorFooting + 1, TileOvClay = TileOvFoot + 1, TileOvClaySoot = TileOvFoot + 2, TileOvFire = TileOvFoot + 3,
        TileOvFireSoot = TileOvFoot + 4, TileOvBrick = TileOvFoot + 5, TileOvStone = TileOvFoot + 6, TileOvIron = TileOvFoot + 7,
        TileOvPlate = TileOvFoot + 8, TileOvSoot = TileOvFoot + 9, TileOvGlow = TileOvFoot + 10, TileOvMolten = TileOvFoot + 11,
        TileOvCoal = TileOvFoot + 12, TileOvCopper = TileOvFoot + 13, TileOvCopperDark = TileOvFoot + 14, TileOvPebble = TileOvFoot + 15,
        TileOvPebbleBrown = TileOvFoot + 16, TileOvTerra = TileOvFoot + 17, TileOvSlag = TileOvFoot + 18, TileOvSand = TileOvFoot + 19, TileOvArch = TileOvFoot + 20, TileOvStreak = TileOvFoot + 21;
    // Symbole in der Reihenfolge von TextureAtlas.OvenIcons
    public const int TileOvIcon0 = TileOvFoot + 22;
    /// <summary>Hinter den Ofenkacheln (die Ofen-Symbole sind die letzten 13).</summary>
    public const int TileOvEnd = TileOvIcon0 + 13;
    // Rutsche, Trichter und Greifer (gemalt in TextureAtlas.Hand.cs): Hölzer, Rinnenboden, Dauben, Eisen, Gussgehäuse, dahinter je Maschine
    // ein Symbol aus dem Modell
    public const int TileHand0 = TileOvEnd, TileHandBeam = TileHand0, TileHandBeamUp = TileHand0 + 1, TileHandPine = TileHand0 + 2,
        TileHandFloor = TileHand0 + 3, TileHandFloorX = TileHand0 + 4, TileHandStaves = TileHand0 + 5, TileHandFunnelIn = TileHand0 + 6,
        TileHandIron = TileHand0 + 7, TileHandCast = TileHand0 + 8, TileHandIcon0 = TileHand0 + 9, TileHandEnd = TileHand0 + 12;
    // Verarbeiter (siehe TextureAtlas.Proc): Mühlstein, Sägeblatt, Kupferdraht, frisches Holz, Sägemehl, dazu die Symbole von Mühle, Sägewerk und Drahtzieherei
    public const int TileProc0 = TileHandEnd;
    public const int TileProcRunnerTop = TileProc0, TileProcStoneEdge = TileProc0 + 1, TileProcSteel = TileProc0 + 2, TileProcWire = TileProc0 + 3,
        TileProcFresh = TileProc0 + 4, TileProcSawdust = TileProc0 + 5, TileProcMillIcon = TileProc0 + 6, TileProcSawIcon = TileProc0 + 7,
        TileProcWireIcon = TileProc0 + 8, TileProcEnd = TileProc0 + 9;
    // Kraftübertragung (TextureAtlas.Trans.cs): gedrechselte Welle (Maserung längs, nach x oder y) mit Hirnholz-Kappe, Schmiedeeisen,
    // Messing, Eichenholz (Maserung nach x oder y, Hirnholz), Hartholz für Zähne und Leder; dahinter das Symbol der Achse (die der
    // anderen Kraftteile liegen auf ihren alten Kacheln)
    public const int TileTrans0 = TileProcEnd;
    public const int TileTransShaft = TileTrans0, TileTransShaftUp = TileTrans0 + 1, TileTransCap = TileTrans0 + 2, TileTransIron = TileTrans0 + 3,
        TileTransBrass = TileTrans0 + 4, TileTransOak = TileTrans0 + 5, TileTransOakUp = TileTrans0 + 6, TileTransOakEnd = TileTrans0 + 7,
        TileTransHard = TileTrans0 + 8, TileTransLeather = TileTrans0 + 9, TileTransAxleItem = TileTrans0 + 10;
    public const int TileTransEnd = TileTrans0 + 11;
    // Dampfmaschine, Pumpe, Blasebalg, Wasserrohre und Rieselrohr (TextureAtlas.Steam.cs): Kesselblech, Messing, Guss, Ruß, Flansch, Dichtung,
    // Leder, Zifferblatt, Brause trocken und nass, danach je Maschine ein Symbol (Dampfmaschine, Pumpe, Blasebalg, Rohr, Rieselrohr)
    public const int TileSteam0 = TileTransEnd, TileSteamPlate = TileSteam0, TileSteamBrass = TileSteam0 + 1, TileSteamCast = TileSteam0 + 2,
        TileSteamSoot = TileSteam0 + 3, TileSteamFlange = TileSteam0 + 4, TileSteamGasket = TileSteam0 + 5, TileSteamLeather = TileSteam0 + 6,
        TileSteamDial = TileSteam0 + 7, TileSteamRose = TileSteam0 + 8, TileSteamRoseWet = TileSteam0 + 9, TileSteamBrassWet = TileSteam0 + 10,
        TileSteamIcon0 = TileSteam0 + 11, TileSteamEnd = TileSteamIcon0 + 5;
    // Förderband als Bahn (siehe TextureAtlas.Band): Riemen oben (Maserung längs v, längs u), Lederkante, helle Querleiste, Scheibe der Rolle, Innenseite
    // der Schlaufe, Rand der Scheiben, Symbol der Rolle, Symbol des Bandverbinders, Riemen der Schräge (Maserung längs v, längs u)
    public const int TileBandBelt = TileSteamEnd, TileBandBeltX = TileBandBelt + 1, TileBandEdge = TileBandBelt + 2, TileBandCleat = TileBandBelt + 3,
        TileBandHub = TileBandBelt + 4, TileBandInner = TileBandBelt + 5, TileBandWrap = TileBandBelt + 6, TileBandRollerIcon = TileBandBelt + 7,
        TileBandLinkIcon = TileBandBelt + 8, TileBandSlope = TileBandBelt + 9, TileBandSlopeX = TileBandBelt + 10;
    // Symbole der vier Leitern (gezeichnet aus ihren Modellen, TextureAtlas.Ladder.cs)
    public const int TileLadderIcon0 = TileBandSlopeX + 1;
    // Betten je Epoche: Stoffe, dann je neuem Schlafplatz ein Symbol
    public const int TileClothLinen = TileLadderIcon0 + Ladders.Kinds, TileClothLeather = TileClothLinen + 1, TileClothDrab = TileClothLinen + 2,
        TileClothRed = TileClothLinen + 3, TileClothWax = TileClothLinen + 4, TileClothGreen = TileClothLinen + 5, TileClothTicking = TileClothLinen + 6;
    public const int TileSleepIcon0 = TileClothTicking + 1;
    public const int TileWax = TileSleepIcon0 + Sleeping.NewSpots, TileLampIcon0 = TileWax + 1, LampIcons = 11;
    public const int TileLampFlame = TileLampIcon0 + LampIcons;
    // Kochherde (TextureAtlas.Stoves.cs): je Herd ein Symbol aus dem Modell, dahinter freie Werkstoffkacheln für die Modelle
    public const int TileStoveIcon0 = TileLampFlame + 1, StoveIcons = 5; // so viele wie Stoves.Kinds
    public const int TileStove0 = TileStoveIcon0 + StoveIcons, StoveTiles = 24;
    // Fackelhalter: sechs Symbole, blankes Zinn, Rost, Kupfer-, Bronze- und Eisenblech (TorchHolders)
    public const int TileHolder0 = TileStove0 + StoveTiles, HolderTiles = 11;
    // Fackel: Ast, Strohbündel, Schnur, Glut, Asche, drei Symbole und die Flamme am Gegenstand
    public const int TileTorchStick = TileHolder0 + HolderTiles, TileTorchStraw = TileTorchStick + 1, TileTorchCord = TileTorchStick + 2,
        TileTorchEmber = TileTorchStick + 3, TileTorchAsh = TileTorchStick + 4, TileTorchIcon = TileTorchStick + 5,
        TileTorchUnlitIcon = TileTorchStick + 6, TileTorchBurnedIcon = TileTorchStick + 7, TileTorchFlame = TileTorchStick + 8, TorchTiles = 9;
    // Kleidung aus Gras, Leinen und Fell: je Teil ein Symbol (TextureAtlas.Clothing.cs), in der Reihenfolge der Kennungen ab StrawHat
    public const int TileClothing0 = TileTorchStick + TorchTiles, ClothingTiles = 8;
    public const int TileStrawHat = TileClothing0, TileLinenHood = TileClothing0 + 1, TileGrassCape = TileClothing0 + 2,
        TileFurVest = TileClothing0 + 3, TileGrassSkirt = TileClothing0 + 4, TileLinenTrousers = TileClothing0 + 5,
        TileGrassSandals = TileClothing0 + 6, TileLinenShoes = TileClothing0 + 7;
    public const int TileMaterials0 = TileClothing0 + ClothingTiles;
    // dahinter die neuen Werkstoffe der Steinzeit (siehe StoneAgeMaterials)
    public static readonly int TileStoneAge0 = TileMaterials0 + Items.ToolMaterials.AddedTiles;
    // Rüstungs-Baukasten: je Teil ein Symbol (80), die drei ganzen Stücke, Kettenringe je Metall, Nähzeug, der Ständer
    public static readonly int TileArmorPart0 = TileStoneAge0 + Items.StoneAgeMaterials.AddedTiles;
    public static readonly int TileArmorPiece0 = TileArmorPart0 + Items.ArmorParts.EarlyCount, TileChainRings0 = TileArmorPiece0 + 3,
        TileSewingKit = TileChainRings0 + Items.ArmorParts.AllMetals.Length, TileArmorStandItem = TileSewingKit + 1;
    public static readonly int TilePlatelets0 = TileArmorStandItem + 1; // je Metall eines
    // Gerben (Schritt 3): das Leder, die Gerbbrühe im Fass und der Eimer damit
    public static readonly int TileLeather = TilePlatelets0 + Items.ArmorParts.PlateletMetals.Length, TileTanLiquid = TileLeather + 1, TileBucketTan = TileLeather + 2;
    // Alte Truhen in Bauwerken (RuinChests, TextureAtlas.RuinChests.cs): je Epoche vier Kacheln, dahinter ein Symbol je Block
    public static readonly int TileRuin0 = TileBucketTan + 1, TileRuinIcon0 = TileRuin0 + RuinChests.EpochCount * RuinChests.TilesPerEpoch;
    // Heilmittel (Items/Healing*.cs, Meshing/TextureAtlas.Healing*.cs): 40 Kacheln, Kräuter 0–9, Verbände 10–24, Tinkturen 25–39 (je ein Teil malt seine)
    public static readonly int TileHeal0 = TileRuinIcon0 + RuinChests.Count;
    public const int HealTiles = 40, HealHerbTiles = 10, HealBandageTiles = 15, HealTinctureTiles = 15;
    // dahinter die Kacheln für die Körper der Heilmittel (Stoffe, Wachs, Honig, Blech, Pflanzen, Bilder großer Flächen; Meshing/TextureAtlas.HealingParts.cs, HealingParts)
    public static readonly int TileHealPart0 = TileHeal0 + HealTiles;
    public const int HealPartTiles = 29;
    // Formen der übrigen Gegenstände (Meshing/Models.Forms*.cs, TextureAtlas.Forms*.cs): je Gruppe ein Bereich Kacheln für die Oberflächen ihrer Quader
    public static readonly int TileForm0 = TileHealPart0 + HealPartTiles;
    public const int FormFoodTiles = 96, FormVesselTiles = 96, FormMaterialTiles = 128, FormArmorTiles = 160, FormPlantTiles = 48,
        FormTiles = FormFoodTiles + FormVesselTiles + FormMaterialTiles + FormArmorTiles + FormPlantTiles;
    public static readonly int TileFormFood0 = TileForm0, TileFormVessel0 = TileFormFood0 + FormFoodTiles, TileFormMaterial0 = TileFormVessel0 + FormVesselTiles,
        TileFormArmor0 = TileFormMaterial0 + FormMaterialTiles, TileFormPlant0 = TileFormArmor0 + FormArmorTiles;
    // Wildnis: Kacheln der neuen Landschaftsblöcke, je Gruppe ein Bereich (Blocks.Wilds*.cs, TextureAtlas.Wilds*.cs)
    public static readonly int TileCave0 = TileForm0 + FormTiles, TileClimate0 = TileCave0 + CaveTiles, TileShore0 = TileClimate0 + ClimateTiles,
        TileDetail0 = TileShore0 + ShoreTiles;
    // Strom (TextureAtlas.Electric.cs, Zuordnung in Electrics)
    public static readonly int TileElectric0 = TileDetail0 + DetailTiles;
    // Falltüren und Tore (Blocks.Gates.cs, TextureAtlas.Gates.cs)
    public static readonly int TileGate0 = TileElectric0 + ElectricTiles;
    // Moderne (TextureAtlas.Modern.cs), je Gruppe 64
    public static readonly int TileModern0 = TileGate0 + GateTiles;
    // Bemooste und verwitterte Seiten der neuen Gesteine (Rocks), in derselben Ordnung wie ab TileMossSide0
    public static readonly int TileRockMoss0 = TileModern0 + Modern.GroupCount * Modern.GroupTiles;
    public static readonly int TileRockMossEnd = TileRockMoss0 + 3 * 6 * MossVariants;
    // Heißes und gehärtetes Metall (TextureAtlas.Quench.cs, Models.Quench.cs): je für Eisen und Stahl harte Fläche, harte Schneide, angelassene Schneide und
    // Saum dahinter, dann fünf Glutstufen
    public static readonly int TileQuench0 = TileRockMossEnd;
    public const int QuenchGlow0 = 8, QuenchTiles = QuenchGlow0 + 5;
    // Handsägen (Items/Boards.cs): die Symbole malt ihr Körper, je Metall eine Kachel
    public static readonly int TileHandSaw0 = TileQuench0 + QuenchTiles;
    public const int HandSawTiles = 9;
    // Standkorb (World/ReedBaskets.cs): das Symbol zeichnet TextureAtlas.Storage.cs aus dem Modell
    public static readonly int TileReedBasket = TileHandSaw0 + HandSawTiles;

    // Frisch gespaltenes und gesägtes Holz je Holzart der liegenden Stämme (LaidLogs, TextureAtlas.Split.cs)
    public static readonly int TileSplit0 = TileReedBasket + 1;
    public const int SplitTiles = LaidLogs.WoodCount + LaidLogs.PeeledTiles;
    // Torf (TextureAtlas.Peat.cs, World/Peat.cs)
    public static readonly int TilePeat0 = TileSplit0 + SplitTiles;
    // Samen und Setzlinge der Baumarten (TextureAtlas.TreeSeeds.cs, World/TreeSeeds.cs)
    public static readonly int TileTreeSprout0 = TilePeat0 + Peat.TileCount;
    // Pilze (TextureAtlas.Mushrooms.cs, World/ShroomParts.cs)
    public static readonly int TileShroom0 = TileTreeSprout0 + TreeSeeds.TileCount;
    // Beerensträucher (TextureAtlas.Berries.cs, World/BerryTiles.cs)
    public static readonly int TileBushes0 = TileShroom0 + ShroomParts.TileCount;
    // Pilzzucht (TextureAtlas.ShroomFarm.cs)
    public static readonly int TileShroomFarm0 = TileBushes0 + BerryTiles.Count;
    // Büschel hohen Grases (TextureAtlas.Tufts.cs, World/GrassTufts.cs)
    public static readonly int TileTuft0 = TileShroomFarm0 + ShroomTiles.Count;
    // Trümmer in den Ruinen (TextureAtlas.Wrecks.cs, World/Wrecks.cs)
    public static readonly int TileWreck0 = TileTuft0 + GrassTufts.TileCount;
    // Zierat der Ruinen (TextureAtlas.Clutter.cs, World/Clutter.cs)
    public static readonly int TileClutter0 = TileWreck0 + Wrecks.TileCount;
    public static readonly int TileContent0 = TileClutter0 + Clutter.TileCount; // Inhaltspakete: je so viele, wie sie nennen (ContentPacks)
    public static readonly int TileWood0 = TileContent0 + ContentPacks.TileCount; // Möbel in den anderen Hölzern (WoodVariants)
    public static readonly int TileBigGate0 = TileWood0 + WoodVariants.ExtraTiles; // Symbole der großen Holztore (BigGates)
    public static readonly int TileBuild0 = TileBigGate0 + BigGates.IconTiles; // Baublöcke (World/BuildBlocks.cs)
    public static readonly int TileMore0 = TileBuild0 + BuildBlocks.TileCount; // weitere Baustoffe (World/MoreBlocks.cs)
    public static readonly int TileFurnish0 = TileMore0 + MoreBlocks.TileCount; // Möbel und Metall (Content/Furnish)
    public static readonly int TileNature0 = TileFurnish0 + FurnishPack.AllTiles; // Natur (World/Nature.Blocks.cs)
    public static readonly int TileWares0 = TileNature0 + Nature.TileCount; // Bretterdächer, farbige Keramik, Laternen (World/WareTiles.cs)
    public static readonly int TileOverlay0 = TileWares0 + WareTiles.Count; // Auflagen auf Blockflächen, Schnitzereien (World/Overlays.cs)
    public static readonly int TileHome0 = TileOverlay0 + Overlays.TileCount; // Textilien und Einrichtung (Content/Homeware)
    public static readonly int TileMeadow0 = TileHome0 + HomePack.AllTiles; // Kräuter, Waldboden, Butterfass, Aufzug (World/Meadow.cs)
    public static readonly int TileFinds0 = TileMeadow0 + Meadow.TileCount; // weiterer Zierat: Knochen, Wracks, Tanks, Kleider (World/Clutter.Finds.cs)
    public static readonly int TileWork0 = TileFinds0 + Clutter.FindTiles; // Bauen und Handwerk (Content/Handcraft)
    public static readonly int TileHouse0 = TileWork0 + HandcraftPack.AllTiles; // Küche, Bad, Wohnen, Lampen (Content/House)
    public static readonly int TileGarden0 = TileHouse0 + HousePack.AllTiles; // Beton, Asphalt und Garten (Content/Garden)
    public static readonly int TileEpoch0 = TileGarden0 + GardenPack.AllTiles; // späte Epochen (Content/Epochs)
    public static readonly int TileLand0 = TileEpoch0 + EpochTiles.Count; // abgestorbene Bäume (World/DeadWood.cs)
    public static readonly int TileWool0 = TileLand0 + DeadWood.TileCount; // Wolle, Tuch und Spinnmaschinen (Content/Wool)
    public static readonly int TileLate0 = TileWool0 + Content.Wool.WoolTiles.Count; // zweite Ausführungen (Content/Late)
    public static readonly int TileSteel0 = TileLate0 + LateTiles.Count; // Puddelofen, Konverter, Supraleiterkabel (Content/Steel)
    public static readonly int TileLeisure0 = TileSteel0 + SteelTiles.Count; // Springbrunnen, Feuerwerk, Schnee (Content/Leisure)
    public static readonly int TileVariants0 = TileLeisure0 + LeisureTiles.Count; // weitere Ausführungen (Content/Variants)
    public static readonly int TileTurf0 = TileVariants0 + VariantTiles.Count; // Rand der Wiese (World/TurfEdges.cs)
    public static readonly int TilePanels0 = TileTurf0 + TurfEdges.TileCount; // große Bilder für Wände und Böden (Meshing/WallPanels.cs)
    public static readonly int TileKilnware0 = TilePanels0 + Meshing.WallPanels.Count; // Glas, Glut und nasser Ton (Content/Kiln)
    public static readonly int TileHearth0 = TileKilnware0 + GlassworksTiles.Count; // Muster des Parketts (Content/Hearth)
    public static readonly int TileCount = TileHearth0 + HearthTiles.Count;

    /// <summary>Grafik-Plan, Teil 33: Gesteine mit fleckiger, verwitterter und bemooster Kachel (<see cref="StainTile"/>). Nur hinten anfügen.</summary>
    public static readonly ushort[] StainedRocks = [BlockIds.Stone, BlockIds.Granite, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Basalt, BlockIds.Limestone,
        Rocks.Gneiss, Rocks.Marble, Rocks.Andesite, Rocks.Chalk, Rocks.Conglomerate, Rocks.Claystone, StoneRocks.Travertine, StoneRocks.Tuff, .. MoreRocks.All];
    public static readonly int[] StainedRockTiles = [TileStone, TileGranite, TileSandstone, TileSlate, TileBasalt, TileLimestone,
        .. Enumerable.Range(Rocks.TileRock0, Rocks.Grouped - Rocks.Old).Select(Rocks.Tile), .. Enumerable.Range(0, StoneRocks.Count).Select(StoneRocks.RawTile), .. Enumerable.Range(0, MoreRocks.Count).Select(MoreRocks.RawTile)];

    private static readonly BlockDef[] Defs = WithMachineFacings(
    [
        new(BlockIds.Air, "air", "Luft", RenderKind.Invisible, false, -1, BlockIds.Air, 0, 0, 0),
        new(BlockIds.Bedrock, "bedrock", "Grundfels", RenderKind.Opaque, true, -1, BlockIds.Air, TileBedrock, TileBedrock, TileBedrock),
        Rock(BlockIds.Stone, "stone", "Stein", TileStone, 2.0f),
        DirtDef(BlockIds.Dirt, Soil.DefaultTier),
        GrassDef(BlockIds.Grass, Soil.DefaultTier),
        new(BlockIds.Sand, "sand", "Sand", RenderKind.Opaque, true, 0.5f, BlockIds.Sand, TileSand, TileSand, TileSand)
            { Material = BlockMaterial.Soil },
        new(BlockIds.Gravel, "gravel", "Kies", RenderKind.Opaque, true, 0.7f, BlockIds.Gravel, TileGravel, TileGravel, TileGravel)
            { Material = BlockMaterial.Soil },
        new(BlockIds.Water, "water", "Wasser", RenderKind.Liquid, false, -1, BlockIds.Air, TileWater, TileWater, TileWater)
            { LightOpacity = BlockDef.WaterOpacity },
        new(BlockIds.Log, "log", "Eichenstamm", RenderKind.Opaque, true, 1.5f, BlockIds.Log, TileLogTop, TileLogSide, TileLogTop)
            { Material = BlockMaterial.Wood, NeedsTool = true },
        new(BlockIds.Leaves, "leaves", "Eichenlaub", RenderKind.Opaque, true, 0.3f, BlockIds.Air, TileLeaves, TileLeaves, TileLeaves)
            { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = true, Material = BlockMaterial.Leaves },
        new(BlockIds.Torch, "torch", "Fackel", RenderKind.Torch, false, 0.05f, BlockIds.Torch, TileTorchStick, TileTorchStick, TileTorchStick)
            { ItemTile = TileTorchIcon, LightEmission = 14, NeedsSupport = true },
        new(BlockIds.BerryBush, "berrybush", "Beerenstrauch", RenderKind.Plant, false, 0.4f, BlockIds.Air, TileBerryBush, TileBerryBush, TileBerryBush)
            { NeedsSupport = true, SeasonTinted = true, Material = BlockMaterial.Plant },
        new(BlockIds.BerryBushRipe, "berrybush_ripe", "Beerenstrauch mit Beeren", RenderKind.Plant, false, 0.4f, BlockIds.Air, TileBerryBushRipe, TileBerryBushRipe, TileBerryBushRipe)
            { NeedsSupport = true, SeasonTinted = true, Material = BlockMaterial.Plant },
        new(BlockIds.TallGrass, "tallgrass", "Hohes Gras", RenderKind.Plant, false, 0.25f, BlockIds.Air, TileTallGrass, TileTallGrass, TileTallGrass)
            { NeedsSupport = true, SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant },
        new(BlockIds.Sapling, "sapling", "Eichensetzling", RenderKind.Plant, false, 0.05f, BlockIds.Sapling, TileSapling, TileSapling, TileSapling)
            { NeedsSupport = true, SeasonTinted = true, Material = BlockMaterial.Plant },
        new(BlockIds.LooseFlint, "loose_flint", "Loser Feuerstein", RenderKind.Pebble, false, 0.05f, ItemIds.Flint, TileLooseFlint, TileLooseFlint, TileLooseFlint)
            { NeedsSupport = true, ItemTile = TileFlint },
        new(BlockIds.Clay, "clay", "Blauer Ton", RenderKind.Opaque, true, 0.8f, BlockIds.Clay, TileClay, TileClay, TileClay)
            { Material = BlockMaterial.Soil },
        new(BlockIds.Campfire, "campfire", "Feuerstelle", RenderKind.Model, false, 0.4f, BlockIds.Air, TileCampfire, TileCampfire, TileCampfire)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileOvIcon0 },
        new(BlockIds.CampfireLit, "campfire_lit", "Brennende Feuerstelle", RenderKind.Model, false, 0.4f, BlockIds.Air, TileCampfireLit, TileCampfireLit, TileCampfireLit)
            { LightEmission = 15, NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileOvIcon0 },
        new(BlockIds.PitKiln, "pit_kiln", "Brenngrube", RenderKind.Model, false, 0.4f, BlockIds.Air, TileKilnTop, TileKilnSide, TileKilnSide)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 6, 16) },
        new(BlockIds.PitKilnLit, "pit_kiln_lit", "Brennende Brenngrube", RenderKind.Model, false, 0.4f, BlockIds.Air, TileKilnLit, TileKilnSide, TileKilnSide)
            { LightEmission = 12, NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 6, 16), ItemTile = TileKilnTop },
        new(BlockIds.Vessel, "vessel", "Vorratsgefäß", RenderKind.Model, false, 0.6f, BlockIds.Vessel, TileVesselTop, TileVesselSide, TileVesselTop)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 16, 14), ItemTile = TileVesselItem },
        new(BlockIds.MudBrick, "mudbrick", "Lehmziegel", RenderKind.Opaque, true, 1.2f, BlockIds.MudBrick, TileMudBrick, TileMudBrick, TileMudBrick)
            { Material = BlockMaterial.Stone },
        new(BlockIds.WattleDaub, "wattle_daub", "Lehmflechtwerk", RenderKind.Opaque, true, 1.0f, BlockIds.WattleDaub, TileWattleDaub, TileWattleDaub, TileWattleDaub)
            { Material = BlockMaterial.Wood },
        FarmlandDef(BlockIds.Farmland, Soil.DefaultTier),
        .. CropStages(BlockIds.Wheat0, "wheat", "Dinkel", TileWheat0, ItemIds.WheatSeeds),
        .. CropStages(BlockIds.Carrot0, "carrot", "Möhrenpflanze", TileCarrot0, ItemIds.CarrotSeeds),
        .. Enumerable.Range(1, BlockIds.WaterFlowLevels).Select(level => new BlockDef((ushort)(BlockIds.WaterFlow1 + level - 1), $"water_flow_{level}",
            "Fließendes Wasser", RenderKind.Liquid, false, -1, BlockIds.Air, TileWater, TileWater, TileWater) { LightOpacity = BlockDef.WaterOpacity }),
        .. OtherTiers.Select((t, i) => DirtDef((ushort)(BlockIds.DirtTier0 + i), t)),
        .. OtherTiers.Select((t, i) => GrassDef((ushort)(BlockIds.GrassTier0 + i), t)),
        .. OtherTiers.Select((t, i) => FarmlandDef((ushort)(BlockIds.FarmlandTier0 + i), t)),
        Ore(BlockIds.CopperOre, "copper_ore", "Kupferkies", 0, 3.0f, 2),
        Ore(BlockIds.TinOre, "tin_ore", "Zinnerz", 1, 3.5f, 2),
        Ore(BlockIds.IronOre, "iron_ore", "Hämatit", 2, 4.0f, 3),
        Ore(BlockIds.SaltpeterOre, "saltpeter_ore", "Salpetergestein", 3, 2.5f, 2),
        Ore(BlockIds.PhosphoriteOre, "phosphorite_ore", "Phosphoritgestein", 4, 3.0f, 2),
        Rock(BlockIds.Limestone, "limestone", "Kalkstein", TileLimestone, 1.8f),
        new(BlockIds.Smelter, "smelter", "Schmelzofen", RenderKind.Model, true, 1.5f, BlockIds.Smelter, TileOvClay, TileOvClay, TileOvClay)
            { Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 15, 15), ItemTile = TileOvIcon0 + 2 },
        new(BlockIds.SmelterLit, "smelter_lit", "Brennender Schmelzofen", RenderKind.Model, true, 1.5f, BlockIds.Smelter, TileOvClay, TileOvClay, TileOvClay)
            { LightEmission = 13, Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 15, 15), ItemTile = TileOvIcon0 + 2 },
        new(BlockIds.Planks, "planks", "Eichenbretter", RenderKind.Opaque, true, 1.2f, BlockIds.Planks, TilePlanks, TilePlanks, TilePlanks)
            { Material = BlockMaterial.Wood },
        new(BlockIds.Chest, "chest", "Truhe", RenderKind.Model, true, 1.2f, BlockIds.Chest, TileChestTop, TileChestSide, TileChestTop)
            { Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 14, 15), ItemTile = TileChestIcon },
        new(BlockIds.StoragePipe, "storage_pipe", "Lagerleitung", RenderKind.Pipe, false, 0.3f, BlockIds.StoragePipe, TilePipe, TilePipe, TilePipe)
            { Material = BlockMaterial.Wood, ItemTile = TileStoragePipeIcon },
        new(BlockIds.Terminal1, "storage_board", "Lagerbrett", RenderKind.Model, true, 1.2f, BlockIds.Terminal1, TileTerminal0, TileTerminal0 + 1, TilePlanks)
            { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileTerminalIcon0 },
        new(BlockIds.Terminal2, "storage_book", "Lagerbuch", RenderKind.Model, true, 1.2f, BlockIds.Terminal2, TileTerminal0 + 2, TileTerminal0 + 3, TilePlanks)
            { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileTerminalIcon0 + 1 },
        new(BlockIds.Terminal3, "storage_office", "Lagerkontor", RenderKind.Model, true, 1.5f, BlockIds.Terminal3, TileTerminal0 + 4, TileTerminal0 + 5, TilePlanks)
            { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileTerminalIcon0 + 2 },
        new(BlockIds.InputChest, "input_chest", "Annahmetruhe", RenderKind.Model, true, 1.2f, BlockIds.InputChest, TileChestTop, TileInputChest, TileChestTop)
            { Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 14, 15), ItemTile = TileInputChestIcon },
        new(BlockIds.OutputChest, "output_chest", "Ausgabetruhe", RenderKind.Model, true, 1.2f, BlockIds.OutputChest, TileChestTop, TileOutputChest, TileChestTop)
            { Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 14, 15), ItemTile = TileOutputChestIcon },
        new(BlockIds.Bellows, "bellows", "Einfacher Blasebalg", RenderKind.Model, true, 0.8f, BlockIds.Bellows, TileBellowsTop, TileBellowsSide, TileBellowsTop)
            { Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 2, 15, 8, 14), ItemTile = TileSteamIcon0 + 2 },
        new(BlockIds.BrickWall, "brick_wall", "Ziegelmauer", RenderKind.Opaque, true, 2.2f, BlockIds.BrickWall, TileBrickWall, TileBrickWall, TileBrickWall)
            { Material = BlockMaterial.Stone },
        new(BlockIds.Bloomery, "bloomery", "Rennofen", RenderKind.Model, true, 2.0f, BlockIds.Bloomery, TileOvFire, TileOvFire, TileOvFire)
            { Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 16, 15), ItemTile = TileOvIcon0 + 3 },
        new(BlockIds.BloomeryLit, "bloomery_lit", "Brennender Rennofen", RenderKind.Model, true, 2.0f, BlockIds.Bloomery, TileOvFire, TileOvFire, TileOvFire)
            { LightEmission = 12, Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 16, 15), ItemTile = TileOvIcon0 + 3 },
        new(BlockIds.Forge, "forge", "Esse", RenderKind.Model, true, 2.0f, BlockIds.Forge, TileForgeTop, TileOvBrick, TileForgeTop)
            { Interactable = true, Material = BlockMaterial.Stone, Box = (0, 0, 0, 16, 12, 16), ItemTile = TileOvIcon0 + 6 },
        new(BlockIds.ForgeLit, "forge_lit", "Brennende Esse", RenderKind.Model, true, 2.0f, BlockIds.Forge, TileForgeLit, TileOvBrick, TileForgeTop)
            { LightEmission = 13, Interactable = true, Material = BlockMaterial.Stone, Box = (0, 0, 0, 16, 12, 16), ItemTile = TileOvIcon0 + 6 },
        Anvils.Def(BlockIds.Anvil, 0),
        new(BlockIds.OilLamp, "oil_lamp", "Öllampe", RenderKind.Model, false, 0.2f, BlockIds.OilLamp, TileOilLamp, TileOilLamp, TileOilLamp)
            { LightEmission = 11, NeedsSupport = true, Box = (5, 0, 5, 11, 4, 11), ItemTile = TileOilLampItem }, // Vintage Story: Lichtstärke 11
        .. DoorStates(BlockIds.WoodDoor, "wood_door", "Holztür", TileWoodDoor, TileWoodDoorItem, BlockMaterial.Wood, 1.5f),
        .. DoorStates(BlockIds.IronDoor, "iron_door", "Eisentür", TileIronDoor, TileIronDoorItem, BlockMaterial.Stone, 12f),
        .. MechanicBlocks(),
        .. RealismBlocks(),
        .. ModelBlocks(),
        .. PowerBlocks(),
        .. PileBlocks(),
        .. PowerPartBlocks(),
        .. LifeBlocks(),
        .. GradedOres(), // Vintage-Treue 7, Teil 2 (299–307)
        .. DoorStates(BlockIds.CrudeDoor, "crude_door", "Einfache Tür", TileCrudeDoor, TileCrudeDoorItem, BlockMaterial.Wood, 1.2f), // Teil 4 (308–323)
        new(BlockIds.Barrel, "barrel", "Fass", RenderKind.Model, true, 1.2f, BlockIds.Barrel, TileBarrelTop, TileBarrelSide, TileBarrelTop) // Teil 4b (324)
            { Interactable = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 15, 16), ItemTile = TileBarrelIcon }, // Vintage Story: volle Breite
        Anvils.Def(BlockIds.AnvilEast, 1), Anvils.Def(BlockIds.AnvilSouth, 2), Anvils.Def(BlockIds.AnvilWest, 3), // Amboss-Umbau, Teil A (325–327)
        Anvils.Def(328, 0), Anvils.Def(329, 1), Anvils.Def(330, 2), Anvils.Def(331, 3), // Teil D: Kupferamboss (328–331)
        Anvils.Def(332, 0), Anvils.Def(333, 1), Anvils.Def(334, 2), Anvils.Def(335, 3), // Bronzeamboss (332–335)
    ]);

    /// <summary>Alles bewegt sich, Teil 3: die drei weiteren Richtungen der Maschinen mit Rückseiten-Anschluss (336–353).</summary>
    private static BlockDef[] WithMachineFacings(BlockDef[] defs)
    {
        if (defs.Length != MachineFacings.First) throw new InvalidOperationException($"Maschinen-Richtungen erwartet ab {defs.Length}");
        BlockDef[] all = [.. defs, .. MachineFacings.Defs(defs, 0), .. MotionBlocks(), .. MachineFacings.Defs(defs, 1), .. MachineFacings.Defs(defs, 2),
            .. IndustryBlocks(), .. MachineFacings.Defs(defs, 3), // Schritt 6, Teil 4: Pumpe nach Osten, Süden, Westen (369–371)
            .. StorageParts.Defs(defs[BlockIds.StoragePipe], defs)]; // Teile an der Lagerleitung (372–413)
        all = [.. all, .. Chiseled.Defs(all, 0)]; // Umbau Schritt 7: gemeißelte Blöcke (414–431), aus allen Materialien davor
        all = [.. all, .. WoodBlocks()]; // Vintage-Treue 8, Teil 1: neue Baumarten und Bretter (432–465)
        all = [.. all, .. Chiseled.Defs(all, 1)]; // und gemeißelt (ab 466)
        all = [.. all, .. CropBlocks()]; // Vintage-Treue 8, Teil 3: sechs Feldfrüchte, Kürbisranken und -früchte (482–551)
        all = [.. all, new BlockDef(BlockIds.RedClay, "red_clay", "Roter Ton", RenderKind.Opaque, true, 0.8f, BlockIds.RedClay, TileRedClay, TileRedClay, TileRedClay)
            { Material = BlockMaterial.Soil }]; // Vintage-Treue 8, Teil 5 (552)
        // Grafik-Plan, Teil 9: Schneeschicht (553), zwei Pixel hoch, begehbar, beim Bauen ersetzt
        all = [.. all, new BlockDef(BlockIds.SnowLayer, "snow_layer", "Schneedecke", RenderKind.Model, false, 0.1f, BlockIds.Air, TileSnow, TileSnow, TileSnow)
            { Material = BlockMaterial.Soil, Box = (0, 0, 0, 16, 2, 16), Replaceable = true, NeedsSupport = true }];
        all = [.. all, .. UndergrowthBlocks()]; // Grafik-Plan, Teil 11: Farn, Gebüsch, Blumen (554–559), Teil 27: zwei Blumen mehr (560, 561)
        all = [.. all, .. OvenBlocks()]; // Koch-Plan, Schritt 2: Lehmbackofen (571–582)
        all = [.. all, .. BoardBlocks()]; // Koch-Plan, Schritt 3: Brotbrett (583–586)
        all = [.. all, .. DrinkBlocks()]; // Getränke, Teil 1: Weinrebe und Obstpresse (587–600)
        all = [.. all, .. BandBlocks()]; // Förderband als Bahn: die Bandrolle (665–668) und die Schrägen (669–676)
        all = [.. all, .. LadderBlocks()]; // Leitern (677–692)
        all = [.. all, .. EpochBedBlocks()]; // Betten je Epoche (693–868)
        all = [.. all, .. LampBlocks()]; // Wandfackel und Lampen (869–913)
        all = [.. all, .. StoveBlocks()]; // Kochherde je Epoche (914–953)
        if (all[^1].Id != all.Length - 1) throw new InvalidOperationException("Kennungen nach den Maschinen-Richtungen passen nicht");
        // Lücke bis zur zweiten Reihe: kein Block (Exists), Get gibt dort Stein wie bisher
        var gap = all[BlockIds.Stone];
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ArmorStand - all.Length), .. ArmorStandBlocks()]; // Rüstungsständer (970–977)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ExtraFrom - all.Length), .. HolderBlocks()];
        if (all.Length != BlockIds.RuinChestFrom) throw new InvalidOperationException($"Alte Truhen sollen bei {BlockIds.RuinChestFrom} beginnen, nicht bei {all.Length}");
        all = [.. all, .. RuinChestBlocks()];
        all = [.. all, .. CaveBlocks(), .. ClimateBlocks(), .. ShoreBlocks(), .. DetailBlocks()]; // Wildnis (ab BlockIds.CaveFrom, Blocks.Wilds*.cs)
        all = [.. all, .. ElectricBlocks(), ConstructBlock()]; // Strom (ab BlockIds.ElectricFrom, Blocks.Electric.cs), dahinter der Konstruktionsblock
        all = [.. all, .. OverheadBlocks()]; // Freileitung: Strommast und Isolator (Blocks.Overheads.cs)
        all = [.. all, .. GateBlocks()]; // Falltüren, Flechtzauntor und Hubtore (Blocks.Gates.cs)
        all = [.. all, .. ModernBlocks(gap)]; // Moderne (Blocks.Modern.cs), mit Lücken
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.PeatFrom - all.Length), .. PeatBlocks()]; // Torf (12000–12049, World/Peat.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.GroundGoodsFrom - all.Length), .. GroundPiles.Blocks(all[BlockIds.GroundStorage])]; // Haufen am Boden (12050–12249, World/GroundPiles.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.StuffBlocksFrom - all.Length), .. StuffBlocks()]; // Stoffe aus der Natur (12400–12449, WildStuffs.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.TreeSproutFrom - all.Length), .. TreeSproutBlocks()]; // Setzlinge aller Baumarten (12450–12499, World/TreeSeeds.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ShroomFrom - all.Length), .. ShroomBlocks(gap)]; // Pilze (12500–12599, World/Mushrooms.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ShapesFrom - all.Length)]; // Platz für weitere Gruppen
        foreach (var log in LaidLogs.Defs(all)) all[log.Id] = log; // liegende, angefangene und geschälte Stämme (12250–12345)
        all[BlockIds.ReedBasket] = ReedBasketBlock(); // Standkorb (World/ReedBaskets.cs), in diesem Platz
        all = [.. all, .. Shapes.Defs(all, ContentPacks.All.SelectMany(p => p.Blocks()), gap), .. Roofs.Defs(gap)]; // Bauteile: Treppen, Halbblöcke, Dächer
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ShroomFarmFrom - all.Length), .. ShroomFarmBlocks(gap, all)]; // Pilzzucht (14000–14099, World/ShroomBeds.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.BerryBushFrom - all.Length), .. BerryBushBlocks()]; // Beerensträucher (14100–14299, World/BerryBushes.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.WreckFrom - all.Length), .. WreckBlocks(gap)]; // Trümmer in den Ruinen (14300–14399, World/Wrecks.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.FencesFrom - all.Length), .. FenceBlocks(all, gap)]; // Zäune und Zauntore (14400–14823, Blocks.Fences.cs)
        all = [.. all, .. Enumerable.Repeat(gap, MachineFacings.StorageFirst - all.Length), .. MachineFacings.Defs(all, 4)]; // gedrehte Truhen und Tröge (14900–14911)
        if (all.Length != Lamps.OilWall) throw new InvalidOperationException($"Öllampen an Wand und Decke sollen bei {Lamps.OilWall} beginnen, nicht bei {all.Length}");
        all = [.. all, .. OilLampBlocks()]; // Öllampe an Wand und Decke (14912–14916)
        if (all.Length > BlockIds.ContentFrom) throw new InvalidOperationException("Blöcke reichen in den Bereich der Inhaltspakete");
        foreach (var own in ContentPacks.BlocksOf(ContentPacks.All.Where(p => p.Id is not (ContentId.Furnish or ContentId.Homeware or ContentId.Handcraft or ContentId.House or ContentId.Garden or ContentId.Epochs or ContentId.Wool or ContentId.Steel or ContentId.Spans or ContentId.Leisure or ContentId.Kiln or ContentId.Hearth or ContentId.Dyeing or ContentId.Preserves or ContentId.Pipeline or ContentId.Relics or ContentId.Animals or ContentId.Pantry or ContentId.Music or ContentId.Games)), all.Select(x => x.Key))) // Inhaltspakete (15000–19999, docs/BEREICHE.md)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = WoodVariants.Append(all, gap); // Möbel je Holzsorte (30000–32767, World/WoodVariants.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BigGates.First - all.Length), .. BigGateBlocks()]; // große Holztore (31000–33495, Blocks.BigGates.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ClutterFrom - all.Length), .. ClutterBlocks(0, Clutter.FirstCount)]; // Ruinen-Zierat (34000–35999, World/Clutter.cs)
        // zweiter Formenbereich (36000–37535) vor den Baublöcken (ab 37600), deren Schindeln er schon als Baustoff braucht
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.Shapes2From - all.Length),
            .. Shapes.MoreDefs(all, BuildBlocks.Defs().Concat(MoreBlocks.Defs()).Concat(ContentPacks.All.SelectMany(p => p.Blocks())), gap)];
        all = BuildBlocks.Append(all, gap);
        all = MoreBlocks.Append(all, gap); // weitere Baustoffe aus Stein, Erde und Holz (40000–41999, World/MoreBlocks.cs)
        all = [.. WoodVariants.AppendOld(all, gap), .. WeatherPack.AgedPaths()]; // Türen, Leitern, Regale und Holzweg aus alten Brettern (40800–40969)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Furnish)], all.Select(x => x.Key))) // Möbel und Metall (42000–43999, Content/Furnish)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = Nature.Append(all, gap); // Natur (44000–45999, World/Nature.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.Roofs2From - all.Length), .. Roofs.MoreDefs(gap)]; // zweiter Dachbereich (46000–46511)
        all = Clays.Append(all, gap); // farbige Keramik (46512–46719, World/Clays.cs)
        all = [.. all, .. Lanterns.Defs(), .. Gratings.Defs()]; // Laternen aus allen Metallen, mit Futter (46720–47025, World/Lanterns.cs), Schamotteroste (47026–47028, World/Gratings.cs)
        all = [.. all, .. Enumerable.Repeat(gap, Lanterns.SmallFirst - all.Length), .. Lanterns.SmallDefs()]; // kleine Laternen (47040–47351)
        all = CarvedLogs.Append(all, gap); // geschnitzte Stämme (48000–48575, World/CarvedLogs.cs)
        all = DeadWood.Append(all, gap); // abgestorbene Bäume (48700–49199, World/DeadWood.cs)
        all = Graves.Append(all, gap); // Grabsteine, Friedhofszaun, Steinbänke (49200–49599, World/Graves.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ClutterDepthFrom - all.Length), .. ClutterBlocks(Clutter.DepthFirst, Clutter.Count)]; // Zierat unter Tage (49600–49999, World/Clutter.Depths.cs)
        all = [.. all, .. Enumerable.Repeat(gap, BlockIds.ClutterMoreFrom - all.Length), .. ClutterBlocks(Clutter.FirstCount, Clutter.DepthFirst)]; // weiterer Zierat (50000–50999, World/Clutter.Finds.cs)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Wool)], all.Select(x => x.Key))) // Spinnräder, Webstühle, Walkmühle (51000–51199, Content/Wool)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = FieldMachines.Append(all, gap); // Dreschmaschine, Feldwinde, Umlenkrolle (51200–51299, World/FieldMachines.cs)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Steel)], all.Select(x => x.Key))) // Puddelofen, Konverter, Supraleiterkabel (51300–51499, Content/Steel)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = LateBlocks.Append(all, gap); // zweite Ausführungen für Strom und Moderne (51500–51699, Content/Late)
        all = MonsterLoot.Append(all, gap); // aus der Beute der Monster (51700–51799, Content/Wildlife/MonsterLoot.cs)
        all = SinkPlants.Append(all, gap); // Pflanzen der Einsturztrichter (51800–51999, World/SinkPlants.cs)
        var home = Enumerable.Repeat(gap, HomeIds.First - all.Length).ToList(); // Textilien und Einrichtung (52000–53551, Content/Homeware)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Homeware)], all.Select(x => x.Key)))
        {
            home.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - home.Count));
            home.Add(own);
        }
        all = [.. all, .. home];
        var hearth = Enumerable.Repeat(gap, HearthIds.First - all.Length).ToList(); // Kachelofen, Parkett (53552–53999, Content/Hearth)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Hearth)], all.Select(x => x.Key)))
        {
            hearth.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - hearth.Count));
            hearth.Add(own);
        }
        all = [.. all, .. hearth];
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Spans)], all.Select(x => x.Key))) // Brücken und Seilbahnen (54000–54999, Content/Spans)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        var kiln = Enumerable.Repeat(gap, KilnIds.First - all.Length).ToList(); // Töpferscheiben, Glashütte, Ton- und Glasware (54500–54999, Content/Kiln)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Kiln)], all.Select(x => x.Key)))
        {
            kiln.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - kiln.Count));
            kiln.Add(own);
        }
        all = [.. all, .. kiln];
        all = Meadow.Append(all, gap); // Kräuter, Waldboden, Butterfass, Aufzug (55000–55499, World/Meadow.cs)
        var dyeing = Enumerable.Repeat(gap, DyeingIds.First - all.Length).ToList(); // Färberei, Seide, Seife (55500–55999, Content/Dyeing)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Dyeing)], all.Select(x => x.Key)))
        {
            dyeing.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - dyeing.Count));
            dyeing.Add(own);
        }
        all = [.. all, .. dyeing];
        var leisure = Enumerable.Repeat(gap, LeisureIds.First - all.Length).ToList(); // Springbrunnen, Glasbecken, Schneemann, Feuerwerk (56000–56499, Content/Leisure)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Leisure)], all.Select(x => x.Key)))
        {
            leisure.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - leisure.Count));
            leisure.Add(own);
        }
        all = [.. all, .. leisure];
        var pantry = Enumerable.Repeat(gap, PantryIds.First - all.Length).ToList(); // Kaffee, Kakao, Zucker, Essig (56500–56749, Content/Pantry)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Pantry)], all.Select(x => x.Key)))
        {
            pantry.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - pantry.Count));
            pantry.Add(own);
        }
        all = [.. all, .. pantry];
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Preserves)], all.Select(x => x.Key))) // Einmachgläser und Konserven (56750–56999, Content/Preserves)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = HousePack.Append(all, gap); // Küche, Bad, Wohnen, Lampen (57000–58999, Content/House)
        var garden = Enumerable.Repeat(gap, GardenIds.First - all.Length).ToList(); // Beton, Asphalt und Garten (59000–60699, Content/Garden), vorn der dritte Formenbereich
        garden.AddRange(Shapes.ThirdDefs(all, ContentPacks.Of(ContentId.Garden).Blocks(), gap));
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Garden)], all.Concat(garden).Select(x => x.Key)))
        {
            garden.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - garden.Count));
            garden.Add(own);
        }
        all = [.. all, .. garden];
        var relics = Enumerable.Repeat(gap, RelicIds.First - all.Length).ToList(); // Wracks und Fossilien (60700–60999, Content/Relics)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Relics)], all.Select(x => x.Key)))
        {
            relics.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - relics.Count));
            relics.Add(own);
        }
        all = [.. all, .. relics];
        var late = ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Epochs)], all.Select(x => x.Key)); // späte Epochen (61000–61499, Content/Epochs), ohne Lücken dazwischen
        foreach (var own in late) all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = VariantBlocks.Append(all, gap); // weitere Ausführungen (61100–61195, Content/Variants)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Games)], all.Select(x => x.Key))) // Brettspiele, Kegelbahn, Zielscheiben (61196–61349, Content/Games)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Music)], all.Select(x => x.Key))) // Instrumente, Plattenspieler, Glocke (61350–61499, Content/Music)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = Metalwork.Append(all, gap); // Blasebälge (61500–61507, World/Metalwork.cs)
        var post = Enumerable.Repeat(gap, PipeIds.First - all.Length).ToList(); // Anschlüsse am Lager und Rohrpost (61508–61999, Content/Pipeline)
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Pipeline)], all.Select(x => x.Key)))
        {
            post.AddRange(Enumerable.Repeat(gap, own.Id - all.Length - post.Count));
            post.Add(own);
        }
        all = [.. all, .. post];
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Animals)], all.Select(x => x.Key))) // Haustiere, Draht- und Weidezäune (62000–62499, Content/Animals)
            all = [.. all, .. Enumerable.Repeat(gap, own.Id - all.Length), own];
        all = MoreCuts.Append(all, gap); // gemeißelte Fassungen weiterer Baustoffe, Bauen und Handwerk (62600–64999, Content/Handcraft)
        for (int i = BlockIds.ExtraFrom; i < all.Length; i++)
            if (all[i].Id != i && !ReferenceEquals(all[i], gap)) throw new InvalidOperationException($"Block {all[i].Key} hat Kennung {all[i].Id}, erwartet {i}");
        return all;
    }

    private static IEnumerable<BlockDef> OilLampBlocks() => Enumerable.Range(Lamps.OilWall, Lamps.OilHung - Lamps.OilWall + 1).Select(i =>
    {
        ushort id = (ushort)i;
        var (mount, facing) = Lamps.OilPlacement(id);
        return new BlockDef(id, mount == Mount.Ceiling ? "oil_lamp_hung" : $"oil_lamp_wall_{facing}", "Öllampe", RenderKind.Model, false, 0.2f, BlockIds.OilLamp,
                TileOilLamp, TileOilLamp, TileOilLamp) { LightEmission = 11, Box = Lamps.OilBox(mount, facing), ItemTile = TileOilLampItem };
    });

    /// <summary>
    /// Alte Truhen in Bauwerken, zwölf Blöcke (je Epoche eine gewöhnliche und eine reiche). Verwittert, je Epoche aus anderem Stoff
    /// (Kacheln siehe <see cref="RuinChests"/>, Modell in Models.Storage.cs). Abgebaut geben sie eine gewöhnliche Truhe; die Beute fällt
    /// dazu heraus (GameServer.Structures.cs).
    /// </summary>
    private static IEnumerable<BlockDef> RuinChestBlocks() =>
        Enumerable.Range(0, RuinChests.Count).Select(i =>
        {
            ushort id = (ushort)(BlockIds.RuinChestFrom + i);
            var epoch = RuinChests.EpochOf(id);
            return new BlockDef(id, $"ruin_chest_{i / 2}_{(i % 2 == 1 ? "rich" : "plain")}",
                "Alte Truhe", RenderKind.Model, true, 1.2f, BlockIds.Chest, RuinChests.LidTile(epoch), RuinChests.WallTile(epoch), RuinChests.LidTile(epoch))
            { Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 14, 15), ItemTile = RuinChests.IconTile(id) };
        });

    /// <summary>Rüstungsständer: unten (mit Inhalt) und oben, je in vier Richtungen. Abgebaut wird immer das ganze Gestell.</summary>
    private static IEnumerable<BlockDef> ArmorStandBlocks() =>
        Enumerable.Range(0, ArmorStands.States).Select(i =>
        {
            ushort id = (ushort)(BlockIds.ArmorStand + i);
            bool upper = ArmorStands.IsUpper(id);
            return new BlockDef(id, i == 0 ? "armor_stand" : $"armor_stand_{i}", "Rüstungsständer", RenderKind.Model, true, 1.0f,
                upper ? BlockIds.Air : BlockIds.ArmorStand, TilePlanks, TilePlanks, TilePlanks)
            {
                Interactable = true, Material = BlockMaterial.Wood, NeedsSupport = !upper,
                Box = upper ? ((byte)3, (byte)0, (byte)3, (byte)13, (byte)14, (byte)13) : ((byte)2, (byte)0, (byte)2, (byte)14, (byte)16, (byte)14),
                ItemTile = TileArmorStandItem,
            };
        });

    /// <summary>Koch-Plan, Schritt 2: Lehmbackofen kalt, brennend und in der Nachhitze, je in vier Richtungen.</summary>
    private static IEnumerable<BlockDef> OvenBlocks()
    {
        (ushort First, string Key, string Name, byte Light)[] states =
            [(BlockIds.ClayOven, "clay_oven", "Lehmbackofen", 0), (BlockIds.ClayOvenLit, "clay_oven_lit", "Brennender Lehmbackofen", 11),
             (BlockIds.ClayOvenHot, "clay_oven_hot", "Heißer Lehmbackofen", 5)];
        foreach (var (first, key, name, light) in states)
            for (int f = 0; f < 4; f++)
                yield return new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, true, 1.6f, BlockIds.ClayOven,
                    TileOvClay, TileOvClay, TileOvClay)
                    { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 1, LightEmission = light };
    }

    /// <summary>
    /// Förderband als Bahn: die Bandrolle (Holzrolle) in vier Richtungen. Sie liegt in der Bahn (meist am Ende), trägt wie das Band selbst alles,
    /// was darauf liegt, und ist der einzige Teil der Bahn mit Wellenanschluss (quer zur Laufrichtung). Band und Rolle sind eine Schlaufe auf Wellenhöhe
    /// (<see cref="Belt.SurfacePx"/> Pixel hoch): Kollision, Auswahlrahmen und Standhöhe folgen dem Riemen, nicht dem Block (<see cref="Chiseled.SolidIn"/>).
    /// </summary>
    private static IEnumerable<BlockDef> BandBlocks()
    {
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(BlockIds.BeltRoller + f), f == 0 ? "belt_roller" : $"belt_roller_{f}", BeltKind.Wood.RollerName, RenderKind.Model, true, 1.0f,
                BlockIds.BeltRoller, TileBandBelt, TileBandEdge, TileBandEdge)
                { Material = BlockMaterial.Wood, ItemTile = TileBandRollerIcon, Box = (0, 0, 0, 16, (byte)Belt.SurfacePx, 16) };
        // Stufe 2: die Schrägen, steigend und fallend in Laufrichtung. Sie geben beim Abbauen das einfache Förderband; gesetzt werden sie vom
        // Bandverbinder. Der Kasten ist der ganze Block (Auswahl, Blickstrahl); wo die Fläche des Riemens liegt, sagt <see cref="Belt.SurfaceAt"/>.
        foreach (var (first, key, name) in new[] { (BlockIds.ConveyorUp, "conveyor_up", "Förderband (steigend)"), (BlockIds.ConveyorDown, "conveyor_down", "Förderband (fallend)") })
            for (int f = 0; f < 4; f++)
                yield return new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, true, 1.0f,
                    BlockIds.Conveyor, TileConveyor0, TileConveyorSide, TileConveyorSide)
                    { Material = BlockMaterial.Wood, ItemTile = TileConveyor0 };
    }

    /// <summary>
    /// Die Leitern (<see cref="Ladders"/>): nicht fest (man geht hindurch und klettert darin), in vier Richtungen zur Wand, mit schmalem Kasten an der Wandseite.
    /// </summary>
    private static IEnumerable<BlockDef> LadderBlocks()
    {
        (LadderKind Kind, string Key, string Name, float Hardness, BlockMaterial Material, int Tile)[] kinds =
        [
            (LadderKind.Stick, "stick_ladder", "Stockleiter", 0.4f, BlockMaterial.Wood, TileLogSide),
            (LadderKind.Wood, "wood_ladder", "Holzleiter", 0.8f, BlockMaterial.Wood, TilePlanks),
            (LadderKind.Rope, "rope_ladder", "Seilleiter", 0.3f, BlockMaterial.Plant, TileRope),
            (LadderKind.Iron, "iron_ladder", "Eisenleiter", 1.5f, BlockMaterial.Stone, TileRotorWrought),
        ];
        foreach (var (kind, key, name, hardness, material, tile) in kinds)
            for (int f = 0; f < 4; f++)
                yield return new BlockDef(Ladders.Make(kind, f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, false, hardness,
                    Ladders.ItemOf(kind), tile, tile, tile)
                    { Material = material, ItemTile = TileLadderIcon0 + (int)kind, Box = Ladders.Box(f) };
    }

    /// <summary>Wandfackel und Lampen je Epoche.</summary>
    private static IEnumerable<BlockDef> LampBlocks()
    {
        (string Key, string Name, ushort Drop, int Tile, int Icon, byte Light)[] torches =
        [
            ("torch_wall", "Fackel", BlockIds.Torch, TileTorchStick, TileTorchIcon, 14),
            ("torch_wall_unlit", "Unangezündete Fackel", BlockIds.TorchUnlit, TileTorchStick, TileTorchUnlitIcon, 0),
            ("torch_wall_burned_out", "Abgebrannte Fackel", BlockIds.TorchUnlit, TileTorchAsh, TileTorchBurnedIcon, 0),
        ];
        for (int t = 0; t < torches.Length; t++)
            for (int f = 0; f < 4; f++)
            {
                var torch = torches[t];
                yield return new BlockDef((ushort)(BlockIds.TorchWall + t * 4 + f), $"{torch.Key}_{f}", torch.Name, RenderKind.Torch, false, 0.05f, torch.Drop,
                    torch.Tile, torch.Tile, torch.Tile)
                    { LightEmission = torch.Light, Interactable = t == 1, Box = Lamps.WallTorchBox(f), ItemTile = torch.Icon };
            }

        for (int i = 0; i < Lamps.Kinds.Length; i++)
        {
            var kind = Lamps.Kinds[i];
            int surface = Lamps.TileOf(kind);
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                var (mount, facing, top) = Lamps.Placement(id);
                bool post = kind.Tall && !top;
                yield return new BlockDef(id, n == 0 ? kind.Key : $"{kind.Key}_{n}", kind.Name, RenderKind.Model, false, kind.Key == "candle" ? 0.05f : 0.3f,
                    kind.First, surface, surface, surface)
                {
                    LightEmission = post || kind.Key == "chandelier" ? (byte)0 : kind.Light, // der Radleuchter ist leer: Kerzen steckt man von Hand ein
                    Interactable = kind.Key == "chandelier",
                    NeedsSupport = mount == Mount.Floor && !top,
                    ItemTile = TileLampIcon0 + i,
                    Box = kind.Tall ? Lamps.PostBox : Lamps.Box(mount, facing),
                };
            }
        }
    }

    /// <summary>Der Radleuchter mit eingesteckten Kerzen (wie in Vintage Story heller mit jeder); geben den leeren Leuchter, die Kerzen kommen zurück.</summary>
    internal static IEnumerable<BlockDef> ChandelierBlocks()
    {
        var kind = Lamps.ByKey("chandelier");
        int surface = Lamps.TileOf(kind);
        for (int n = 1; n <= Lamps.MaxCandles; n++)
            yield return new BlockDef(Lamps.WithCandles(n), $"chandelier_c{n}", kind.Name, RenderKind.Model, false, 0.3f, kind.First, surface, surface, surface)
            {
                LightEmission = Lamps.LightWith(n), Interactable = true, ItemTile = TileLampIcon0 + Array.IndexOf(Lamps.Kinds, kind), Box = Lamps.Box(Mount.Ceiling, 0),
            };
    }

    /// <summary>Fackelhalter: je Art leer, mit brennender und mit erloschener Fackel, in vier Wandrichtungen. Alle geben den Halter (und die Fackel).</summary>
    private static IEnumerable<BlockDef> HolderBlocks() => TorchHolders.Kinds.SelectMany(HolderBlocks);

    internal static IEnumerable<BlockDef> HolderBlocks(HolderKind kind)
    {
        int surface = TorchHolders.TileOf(kind);
        for (int n = 0; n < TorchHolders.Variants; n++)
        {
            ushort id = (ushort)(kind.First + n);
            var state = TorchHolders.StateOf(id);
            string name = state switch
            {
                HolderState.Lit => $"{kind.Name} mit Fackel",
                HolderState.Unlit => $"{kind.Name} mit erloschener Fackel",
                _ => kind.Name,
            };
            yield return new BlockDef(id, n == 0 ? kind.Key : $"{kind.Key}_{n}", name, RenderKind.Model, false, 0.3f, kind.First, surface, surface, surface)
            {
                LightEmission = state == HolderState.Lit ? TorchHolders.Light : (byte)0,
                Interactable = true,
                ItemTile = TorchHolders.IconTile(kind),
                Box = TorchHolders.Box(TorchHolders.FacingOf(id)),
            };
        }
    }

    /// <summary>Kochherde je Epoche: kalt und brennend (<see cref="Stoves"/>). Abgebaut geben beide den Herd.</summary>
    private static IEnumerable<BlockDef> StoveBlocks()
    {
        foreach (var kind in Stoves.Kinds.Where(k => !k.Electric)) // der Elektroherd steht in der zweiten Reihe (ElectricBlocks)
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                bool lit = n >= kind.Variants / 2;
                int facing = n % (kind.Variants / 2);
                string key = (lit ? kind.Key + "_lit" : kind.Key) + (facing == 0 ? "" : $"_{facing}");
                int tile = TileStove0 + kind.Index;
                yield return new BlockDef(id, key, lit ? $"{kind.Name} ({(kind.Steam ? "unter Dampf" : "brennt")})" : kind.Name, RenderKind.Model, true, 1.6f, kind.First,
                    tile, tile, tile)
                {
                    NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileStoveIcon0 + kind.Index,
                    // offene Feuer leuchten weiter als die hinter einer Luke; der Dampfherd hat kein Feuer
                    LightEmission = lit && !kind.Steam ? (byte)(kind.Closed ? 11 : 14) : (byte)0,
                };
            }
    }

    /// <summary>Koch-Plan, Schritt 3: Brotbrett, in vier Richtungen.</summary>
    private static IEnumerable<BlockDef> BoardBlocks()
    {
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(BlockIds.BreadBoard + f), f == 0 ? "bread_board" : $"bread_board_{f}", "Brotbrett", RenderKind.Model, false, 0.4f,
                BlockIds.BreadBoard, TilePlanks, TilePlanks, TilePlanks)
                { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileBoardItem, Box = (2, 0, 2, 14, 7, 14) };
    }

    /// <summary>Getränke, Teil 1: die Weinrebe am Pfahl (leer und mit Trauben) und die Obstpresse in drei Stellungen der Spindel.</summary>
    private static IEnumerable<BlockDef> DrinkBlocks()
    {
        (ushort Id, string Key, string Name)[] vines = [(BlockIds.GrapeVine, "grape_vine", "Weinrebe"), (BlockIds.GrapeVineRipe, "grape_vine_ripe", "Weinrebe mit Trauben")];
        foreach (var (id, key, name) in vines)
            yield return new BlockDef(id, key, name, RenderKind.Model, false, 0.4f, BlockIds.GrapeVine, TileVineLeaf, TileVineLeaf, TileVineLeaf)
                { NeedsSupport = true, Material = BlockMaterial.Plant, ItemTile = TileVineItem, Box = (3, 0, 3, 13, 16, 13) };
        (ushort First, string Key)[] states = [(BlockIds.FruitPress, "fruit_press"), (BlockIds.FruitPressHalf, "fruit_press_half"), (BlockIds.FruitPressDown, "fruit_press_down")];
        foreach (var (first, key) in states)
            for (int f = 0; f < 4; f++)
                yield return new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", "Obstpresse", RenderKind.Model, false, 2f,
                    BlockIds.FruitPress, TilePlanks, TilePlanks, TilePlanks)
                    { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, ItemTile = TilePressItem, Box = (1, 0, 1, 15, 16, 15) };
        // Teil 4: die Destille steht nur auf einer Feuerstelle; beim Brennen ein eigener Zustand, damit sie dampft
        (ushort First, string Key)[] stills = [(BlockIds.Still, "still"), (BlockIds.StillBoiling, "still_boiling")];
        foreach (var (first, key) in stills)
            for (int f = 0; f < 4; f++)
                yield return new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", "Destille", RenderKind.Model, false, 2f,
                    BlockIds.Still, TileOvCopper, TileOvCopper, TileOvCopper)
                    { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 12, Box = (1, 0, 1, 15, 13, 15) };
        // Teil 5: der wilde Stock hängt am Stamm (die Box liegt auf dessen Seite), der Korb steht auf festem Grund
        (byte, byte, byte, byte, byte, byte)[] hiveBoxes = [(3, 2, 0, 13, 15, 10), (6, 2, 3, 16, 15, 13), (3, 2, 6, 13, 15, 16), (0, 2, 3, 10, 15, 13)];
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(BlockIds.WildHive + f), f == 0 ? "wild_hive" : $"wild_hive_{f}", "Wilder Bienenstock", RenderKind.Model, false, 0.8f,
                BlockIds.WildHive, TileHive, TileHive, TileHive) { Material = BlockMaterial.Wood, Box = hiveBoxes[f] };
        (ushort First, string Key, string Name, int Item)[] skeps =
            [(BlockIds.Skep, "skep", "Bienenkorb", TileSkepItem), (BlockIds.SkepBees, "skep_bees", "Bienenkorb mit Volk", TileSkepBeesItem),
             (BlockIds.SkepFull, "skep_full", "Voller Bienenkorb", TileSkepBeesItem)];
        foreach (var (first, key, name, item) in skeps)
            for (int f = 0; f < 4; f++)
                yield return new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, false, 0.8f,
                    first, TileSkepStraw, TileSkepStraw, TileSkepStraw)
                    { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, ItemTile = item, Box = (4, 0, 4, 12, 9, 12) };
        // Schlafsäcke und Betten sind nicht fest (wie der Bienenkorb), halten aber auf (Bulk); der Rechtsklick legt einen hin
        for (int i = 0; i < SteinzeitSleep; i++)
            for (int f = 0; f < 4; f++)
                yield return SleepDef(i, f, false);
        // die Kopfteile (alle Schlafplätze sind zwei Blöcke lang): die Kennungen müssen hier in aufsteigender Reihenfolge folgen, die Tabelle
        // hat aber erst die Schlafsäcke, dann die Betten, deren Kopfteile weiter vorn stehen
        foreach (int i in Enumerable.Range(0, SteinzeitSleep).OrderBy(i => Sleeping.Spots[i].HeadFirst))
            for (int f = 0; f < 4; f++)
                yield return SleepDef(i, f, true);
    }

    /// <summary>So viele Schlafplätze gab es vor den Epochen: drei Säcke, zwei Betten.</summary>
    private const int SteinzeitSleep = 5;

    /// <summary>Ein Teil eines Schlafplatzes: Fußteil (zugleich der Gegenstand) oder Kopfteil, das beim Abbauen denselben Gegenstand gibt.</summary>
    private static BlockDef SleepDef(int i, int f, bool head)
    {
        var spot = Sleeping.Spots[i];
        bool bed = spot.SetsSpawn, old = i < SteinzeitSleep, hanging = spot.Hanging;
        string key = head ? spot.Key + "_head" : spot.Key;
        int[] tops = [TileStrawMat, TileFurPelt, TileQuilt, TileStrawMat, TileQuilt];
        int[] items = [TileStrawBagItem, TileFurBagItem, TileDownBagItem, TileStrawBedItem, TileFeatherBedItem];
        // die neuen je Epoche: Stoff und Symbol aus ihrem eigenen Bereich; die oberen Liegen zeigen das Bett
        int top = old ? tops[i] : SleepClothTile(spot);
        int item = old ? items[i] : TileSleepIcon0 + Array.FindIndex(Sleeping.Spots, x => x.First == spot.Item) - SteinzeitSleep;
        // Das Klappbett ist schnell wieder eingepackt
        float hardness = spot.Key == "folding_bed" ? 0.2f : bed ? 1.0f : 0.4f;
        byte height = (byte)System.Math.Clamp((int)System.Math.Ceiling(spot.Surface), 5, 14);
        return new BlockDef((ushort)((head ? spot.HeadFirst : spot.First) + f), f == 0 ? key : $"{key}_{f}", spot.Name, RenderKind.Model, false, hardness,
            spot.Item, top, top, top)
            {
                // Hängematten hängen (der Server prüft die Wände), die obere Liege steht auf der unteren
                NeedsSupport = !hanging && !spot.Upper, Interactable = true, Material = bed ? BlockMaterial.Wood : BlockMaterial.Plant, ItemTile = item,
                Box = hanging ? ((byte)2, (byte)3, (byte)0, (byte)14, (byte)9, (byte)16)
                    : bed ? ((byte)0, (byte)0, (byte)0, (byte)16, old ? (byte)10 : height, (byte)16)
                    : ((byte)1, (byte)0, (byte)1, (byte)15, old ? (byte)(i == 2 ? 6 : 5) : height, (byte)15),
            };
    }

    /// <summary>Betten je Epoche: die Blöcke ab <see cref="BlockIds.SleepFrom"/>, in der Reihenfolge ihrer Kennungen.</summary>
    private static IEnumerable<BlockDef> EpochBedBlocks()
    {
        var all = new List<(ushort Id, int Spot, int Facing, bool Head)>();
        for (int i = SteinzeitSleep; i < Sleeping.Spots.Length - Sleeping.ModernSpots; i++) // die letzten sind Blöcke der Moderne
            for (int f = 0; f < 4; f++)
            {
                all.Add(((ushort)(Sleeping.Spots[i].First + f), i, f, false));
                all.Add(((ushort)(Sleeping.Spots[i].HeadFirst + f), i, f, true));
            }
        foreach (var x in all.OrderBy(x => x.Id)) yield return SleepDef(x.Spot, x.Facing, x.Head);
    }

    /// <summary>Der Stoff eines Schlafplatzes je Epoche (auch die Farbe der Bruchstücke beim Abbauen).</summary>
    public static int SleepClothTile(SleepSpot spot) => spot.Key switch
    {
        "linen_bag" or "box_bed" or "bronze_couch" or "folding_bed" or "linen_hammock" => TileClothLinen,
        "hide_bag" or "strap_bed" or "travel_roll" => TileClothLeather,
        "pelt_bag" => TileFurPelt,
        "soldier_bag" or "bivouac_bag" or "bunk_bed" or "bunk_bed_upper" => TileClothDrab,
        "canopy_bed" or "chest_bed" => TileClothRed,
        "rope_hammock" => TileRope,
        "wax_bag" => TileClothWax,
        "padded_bag" => TileClothGreen,
        "spring_bed" or "iron_bunk" or "iron_bunk_upper" => TileClothTicking,
        _ => TileQuilt,
    };

    /// <summary>Grafik-Plan, Teil 11: Unterwuchs aus der Welterzeugung; nur in der Welt, ohne Ausbeute.</summary>
    private static IEnumerable<BlockDef> UndergrowthBlocks()
    {
        string[] names = ["Mohn", "Kornblume", "Margerite", "Hahnenfuß", "Lavendel", "Schafgarbe"]; // hier, nicht als Feld: läuft im statischen Aufbau
        yield return new BlockDef(BlockIds.Fern, "fern", "Adlerfarn", RenderKind.Plant, false, 0.05f, BlockIds.Fern, TileFern, TileFern, TileFern)
            { NeedsSupport = true, SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant };
        yield return new BlockDef(BlockIds.Shrub, "shrub", "Gebüsch", RenderKind.Plant, false, 0.3f, BlockIds.Air, TileShrub, TileShrub, TileShrub)
            { NeedsSupport = true, SeasonTinted = true, Material = BlockMaterial.Plant };
        string[] keys = ["poppy", "cornflower", "daisy", "buttercup", "lavender", "yarrow"];
        for (int i = 0; i < BlockIds.FlowerKinds; i++)
            yield return new BlockDef((ushort)(BlockIds.Flower0 + i), keys[i], names[i], RenderKind.Plant, false, 0.05f, BlockIds.Air,
                TileFlower0 + i, TileFlower0 + i, TileFlower0 + i) { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        // Grafik-Plan, Teil 29: Pilze auf dem Waldboden (Vintage Story: Steinpilz, Fliegenpilz u. a.); vorerst nur Zierde wie der Farn
        string[] shroomKeys = ["bolete", "fly_agaric"];
        for (int i = 0; i < BlockIds.MushroomKinds; i++)
            yield return new BlockDef((ushort)(BlockIds.Mushroom0 + i), shroomKeys[i], ShroomLore.Nobody, RenderKind.Plant, false, 0.05f, BlockIds.Air,
                TileMushroom0 + i, TileMushroom0 + i, TileMushroom0 + i) { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        // Grafik-Plan, Teil 31: Pflanzen der warmen, feuchten Gegenden (Vintage Story: Bromelien, große Blattpflanzen, Lianen im Dschungel); Zierde
        yield return new BlockDef(BlockIds.BigLeaf, "big_leaf", "Großblatt", RenderKind.Plant, false, 0.1f, BlockIds.BigLeaf, TileBigLeaf, TileBigLeaf, TileBigLeaf)
            { NeedsSupport = true, SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant };
        yield return new BlockDef(BlockIds.Bromeliad, "bromeliad", "Bromelie", RenderKind.Plant, false, 0.1f, BlockIds.Bromeliad, TileBromeliad, TileBromeliad, TileBromeliad)
            { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        yield return new BlockDef(BlockIds.Vine, "vine", "Liane", RenderKind.Plant, false, 0.05f, BlockIds.Air, TileVine, TileVine, TileVine)
            { SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant };
        // Grafik-Plan, Teil 33: Kristallgruppen in Höhlen (Vintage Story: Quarzkristalle), Zierde aus Säulen mit Spitze
        yield return new BlockDef(BlockIds.Quartz, "quartz_cluster", "Quarzkristalle", RenderKind.Model, false, 0.6f, BlockIds.Air, TileCrystalQuartz, TileCrystalQuartz, TileCrystalQuartz)
            { Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 12, 14), LightEmission = CrystalLight };
        yield return new BlockDef(BlockIds.QuartzHanging, "quartz_cluster_hanging", "Quarzkristalle", RenderKind.Model, false, 0.6f, BlockIds.Air, TileCrystalQuartz, TileCrystalQuartz, TileCrystalQuartz)
            { Material = BlockMaterial.Stone, Box = (2, 4, 2, 14, 16, 14), LightEmission = CrystalLight };
        yield return new BlockDef(BlockIds.Amethyst, "amethyst_cluster", "Amethystkristalle", RenderKind.Model, false, 0.6f, BlockIds.Air, TileCrystalAmethyst, TileCrystalAmethyst, TileCrystalAmethyst)
            { Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 12, 14), LightEmission = CrystalLight };
        yield return new BlockDef(BlockIds.AmethystHanging, "amethyst_cluster_hanging", "Amethystkristalle", RenderKind.Model, false, 0.6f, BlockIds.Air, TileCrystalAmethyst, TileCrystalAmethyst, TileCrystalAmethyst)
            { Material = BlockMaterial.Stone, Box = (2, 4, 2, 14, 16, 14), LightEmission = CrystalLight };
    }

    /// <summary>Hochofen-Weg B: Blöcke der Industriezeit, lückenlos ab Kennung 361.</summary>
    private static IEnumerable<BlockDef> IndustryBlocks()
    {
        // Teil 1: Feuerziegelmauer und Koksofentür; der Koksofen ist ein hohler Würfel aus Feuerziegelmauer mit der Tür in einer Seite
        yield return new(BlockIds.FireBrickWall, "fire_brick_wall", "Feuerziegelmauer", RenderKind.Opaque, true, 2.4f, BlockIds.FireBrickWall,
            TileOvFire, TileOvFire, TileOvFire) { Material = BlockMaterial.Stone };
        yield return new(BlockIds.CokeOvenDoor, "coke_oven_door", "Koksofentür", RenderKind.Opaque, true, 2.4f, BlockIds.CokeOvenDoor,
            TileOvFire, TileOvFire, TileOvFire) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 7 };
        yield return new(BlockIds.CokeOvenDoorLit, "coke_oven_door_lit", "Glühende Koksofentür", RenderKind.Opaque, true, 2.4f, BlockIds.CokeOvenDoor,
            TileOvFire, TileOvFire, TileOvFire)
            { LightEmission = 8, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 7 };

        // Teil 2: Hochofen-Herd (Behälter, ganz von Mauern umschlossen) und Abstich (öffnet den Herd daneben)
        yield return new(BlockIds.BlastHearth, "blast_hearth", "Hochofen-Herd", RenderKind.Opaque, true, 3f, BlockIds.BlastHearth,
            TileOvFire, TileOvFire, TileOvFire) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 8 };
        yield return new(BlockIds.BlastHearthLit, "blast_hearth_lit", "Glühender Hochofen-Herd", RenderKind.Opaque, true, 3f, BlockIds.BlastHearth,
            TileOvFire, TileOvFire, TileOvFire)
            { LightEmission = 13, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 8 };
        yield return new(BlockIds.TapHole, "tap_hole", "Abstich", RenderKind.Opaque, true, 2.4f, BlockIds.TapHole,
            TileOvFire, TileOvFire, TileOvFire) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 9 };

        // Teil 3: Frischherd, ein offener Herd aus Feuerziegeln mit eisernem Rand; das Gebläse daneben bläst hinein
        yield return new(BlockIds.FineryForge, "finery_forge", "Frischherd", RenderKind.Opaque, true, 3f, BlockIds.FineryForge,
            TileOvFire, TileOvFire, TileOvFire) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 10 };
        yield return new(BlockIds.FineryForgeLit, "finery_forge_lit", "Brennender Frischherd", RenderKind.Opaque, true, 3f, BlockIds.FineryForge,
            TileOvFire, TileOvFire, TileOvFire)
            { LightEmission = 12, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 10 };
    }

    /// <summary>Kleinste Spitzhacke für Gestein: Kupfer. Ohne Spitzhacke gibt es nur lose Steine vom Boden.</summary>
    public const int RockTier = 2;

    /// <summary>Gestein: nur mit einer Spitzhacke ab Kupfer abbaubar, gibt sich selbst.</summary>
    private static BlockDef Rock(ushort id, string key, string name, int tile, float hardness) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = RockTier };

    /// <summary>Ist der Block Gestein (alle in <see cref="Rocks.All"/> und <see cref="MoreRocks.All"/>, dazu Obsidian)?</summary>
    public static bool IsRock(ushort id) => id is BlockIds.Stone or BlockIds.Limestone or BlockIds.Granite or BlockIds.Sandstone
        or BlockIds.Slate or BlockIds.Basalt || Rocks.Is(id) || Content.OreIds.IsRock(id) || MoreRocks.Is(id);

    /// <summary>Lose Brocken am Boden: mit der Hand aufzuheben.</summary>
    public static bool IsLoose(ushort id) => id is BlockIds.LooseFlint or BlockIds.LooseStones or BlockIds.LooseCopper
        or BlockIds.LooseTin or BlockIds.LooseIron or BlockIds.LooseSticks || Minerals.IsLoose(id) || Rocks.IsLoose(id) || id == Content.OreIds.LooseObsidian || Content.Chemistry.ChemistryBlocks.IsLoose(id);

    /// <summary>Blöcke aus dem Umbau, Schritt 1, lückenlos ab Kennung 143.</summary>
    private static IEnumerable<BlockDef> RealismBlocks()
    {
        BlockDef Loose(ushort id, string key, string name, int tile, ushort drop, int itemTile) =>
            new(id, key, name, RenderKind.Pebble, false, 0.05f, drop, tile, tile, tile) { NeedsSupport = true, ItemTile = itemTile };

        yield return Rock(BlockIds.Granite, "granite", "Granit", TileGranite, 2.4f);
        yield return Rock(BlockIds.Sandstone, "sandstone", "Sandstein", TileSandstone, 1.6f);
        yield return Rock(BlockIds.Slate, "slate", "Schiefer", TileSlate, 1.8f);
        yield return Rock(BlockIds.Basalt, "basalt", "Basalt", TileBasalt, 2.6f);
        yield return Loose(BlockIds.LooseStones, "loose_stones", "Lose Steine", TileLooseStones, ItemIds.StoneChunk, TileStoneChunk);
        yield return Loose(BlockIds.LooseCopper, "loose_copper", "Loser Kupferkiesbrocken", TileLooseCopper, ItemIds.CopperNugget, TileCopperNugget);
        yield return Loose(BlockIds.LooseTin, "loose_tin", "Loser Zinnstein", TileLooseTin, ItemIds.Cassiterite, TileCassiterite);
        yield return Loose(BlockIds.LooseIron, "loose_iron", "Loser Hämatitbrocken", TileLooseIron, ItemIds.IronOreChunk, TileIronOreChunk);
        yield return DirtDef(BlockIds.OldBogIron, Soil.DefaultTier) with { Key = "bog_iron", Drop = BlockIds.Dirt };
        yield return new(BlockIds.DryStoneWall, "dry_stone_wall", "Trockenmauer", RenderKind.Opaque, true, 2.0f, BlockIds.DryStoneWall,
            TileDryStoneWall, TileDryStoneWall, TileDryStoneWall) { Material = BlockMaterial.Stone };

        // Umbau Schritt 2: Gussform am Boden (die Form selbst liegt als Gegenstand im Inhalt und fällt beim Abbauen heraus)
        yield return new(BlockIds.CastingMold, "casting_mold", "Gussform", RenderKind.Model, false, 0.3f, BlockIds.Air,
            TileCastingMoldTop, TileCastingMoldSide, TileCastingMoldSide)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 3, 15), ItemTile = TileMold0 };
        yield return new(BlockIds.CastingMoldHot, "casting_mold_hot", "Gussform mit glühendem Metall", RenderKind.Model, false, 0.3f, BlockIds.Air,
            TileCastingMoldHot, TileCastingMoldSide, TileCastingMoldSide)
            { LightEmission = 9, NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 3, 15), ItemTile = TileMold0 };

        // Werkstück am Boden (Feuerstein klopfen, Ton formen); die Würfel stehen beim Server, abbauen nur mit Umschalt
        yield return new(BlockIds.WorkSpot, "work_spot", "Werkstück", RenderKind.Workpiece, false, 0.2f, BlockIds.Air, TileFlint, TileFlint, TileFlint)
            { NeedsSupport = true, Material = BlockMaterial.Stone, ItemTile = TileFlint };

        // Umbau Schritt 4: Rennofen mit Kamin, Zementationsofen aus Ziegelmauern um eine Zementierkiste
        yield return new(BlockIds.BloomeryChimney, "bloomery_chimney", "Rennofen-Kamin", RenderKind.Model, true, 1.5f, BlockIds.BloomeryChimney,
            TileOvFire, TileOvFire, TileOvFire) { Material = BlockMaterial.Stone, Box = (3, 0, 3, 13, 16, 13), ItemTile = TileOvIcon0 + 4 };
        yield return new(BlockIds.CementationFurnace, "cementation_furnace", "Zementierkiste", RenderKind.Model, true, 2.5f, BlockIds.CementationFurnace,
            TileOvStone, TileOvStone, TileOvStone) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 5 };
        yield return new(BlockIds.CementationFurnaceLit, "cementation_furnace_lit", "Glühende Zementierkiste", RenderKind.Model, true, 2.5f,
            BlockIds.CementationFurnace, TileOvStone, TileOvStone, TileOvStone)
            { LightEmission = 10, Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 5 };
        yield return new(BlockIds.FurnaceHatch, "furnace_hatch", "Ofenklappe", RenderKind.Opaque, true, 2.2f, BlockIds.FurnaceHatch,
            TileFireBrickWall, TileFireBrickWall, TileFireBrickWall) { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileOvIcon0 + 11 };

        // Vintage-Treue 1: Feuerstelle im Bau und Glut, Abgestelltes, Brenngrube im Bau, Feuerholzstapel und Holzkohlemeiler.
        // Was darin liegt, steht im Behälter und fällt beim Abbauen heraus; die Blöcke selbst geben nichts.
        yield return new(BlockIds.FirepitBuild, "firepit_build", "Feuerstelle im Bau", RenderKind.Model, false, 0.3f, BlockIds.Air,
            TileFirepitBuild, TileFirepitBuild, TileFirepitBuild) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood };
        yield return new(BlockIds.CampfireEmbers, "campfire_embers", "Glut", RenderKind.Model, false, 0.4f, BlockIds.Air,
            TileEmbers, TileEmbers, TileEmbers) { LightEmission = 7, NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood };
        // Die Stücke selbst zeichnet das Spiel nach dem, was der Server meldet (Vintage-Treue 6); der Block hat kein eigenes Modell
        yield return new(BlockIds.GroundStorage, "ground_storage", "Abgestelltes", RenderKind.Model, false, 0.1f, BlockIds.Air,
            TileRawPot, TileRawPot, TileRawPot) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 7, 14) };
        yield return new(BlockIds.KilnGrass, "kiln_grass", "Brenngrube mit Trockengras", RenderKind.Model, false, 0.3f, BlockIds.Air,
            TileKilnGrass, TileKilnGrass, TileKilnGrass) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Plant, Box = (0, 0, 0, 16, 4, 16) };
        yield return new(BlockIds.KilnSticks, "kiln_sticks", "Brenngrube mit Stöcken", RenderKind.Model, false, 0.3f, BlockIds.Air,
            TileKilnSticks, TileKilnGrass, TileKilnGrass) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 5, 16) };
        yield return new(BlockIds.FirewoodPile, "firewood_pile", "Feuerholzstapel", RenderKind.Model, true, 1.0f, BlockIds.Air,
            TileFirewoodTop, TileFirewoodSide, TileFirewoodTop) { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileFirewood };
        yield return new(BlockIds.CharcoalPitLit, "charcoal_pit_lit", "Glimmender Meiler", RenderKind.Opaque, true, 1.0f, BlockIds.Air,
            TileCharcoalPitLit, TileFirewoodSide, TileFirewoodTop) { Material = BlockMaterial.Wood, ItemTile = TileFirewood };
        yield return new(BlockIds.CharcoalPile, "charcoal_pile", "Verkohlte Reste", RenderKind.Opaque, true, 0.8f, BlockIds.Air,
            TileCharcoalPile, TileCharcoalPile, TileCharcoalPile) { Material = BlockMaterial.Soil, ItemTile = TileCharcoalPile };

        // Vintage-Treue 2: Steinzeit-Anfang
        yield return new(BlockIds.TallGrassCut, "tallgrass_cut", "Geschnittenes Gras", RenderKind.Plant, false, 0.25f, BlockIds.Air,
            TileGrassCut, TileGrassCut, TileGrassCut) { NeedsSupport = true, SeasonTinted = true, Replaceable = true, Material = BlockMaterial.Plant };
        yield return new(BlockIds.BranchyLeaves, "leaves_branchy", "Verzweigtes Eichenlaub", RenderKind.Opaque, true, 0.56f, BlockIds.Air,
            TileBranchyLeaves, TileBranchyLeaves, TileBranchyLeaves) { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = true, Material = BlockMaterial.Leaves };
        yield return new(BlockIds.LogPlaced, "log_placed", "Eichenstamm (gesetzt)", RenderKind.Opaque, true, 1.5f, BlockIds.Log,
            TileLogTop, TileLogSide, TileLogTop) { Material = BlockMaterial.Wood, NeedsTool = true };
        yield return new(BlockIds.LooseSticks, "loose_sticks", "Lose Stöcke", RenderKind.Pebble, false, 0.05f, ItemIds.Stick,
            TileLooseSticks, TileLooseSticks, TileLooseSticks) { NeedsSupport = true, ItemTile = TileStick };
        yield return new(BlockIds.TreeSeedling, "tree_seedling", "Gepflanzter Eichensamen", RenderKind.Plant, false, 0.05f, ItemIds.OakSeed,
            TileSeedling, TileSeedling, TileSeedling) { NeedsSupport = true, Material = BlockMaterial.Plant, ItemTile = TileOakSeed };
        yield return new(BlockIds.TorchUnlit, "torch_unlit", "Unangezündete Fackel", RenderKind.Torch, false, 0.05f, BlockIds.TorchUnlit,
            TileTorchStick, TileTorchStick, TileTorchStick) { NeedsSupport = true, Interactable = true, ItemTile = TileTorchUnlitIcon };
        yield return new(BlockIds.TorchBurnedOut, "torch_burned_out", "Abgebrannte Fackel", RenderKind.Torch, false, 0.05f, BlockIds.TorchUnlit,
            TileTorchAsh, TileTorchAsh, TileTorchAsh) { NeedsSupport = true, ItemTile = TileTorchBurnedIcon };
        foreach (var d in CropStages(BlockIds.Flax0, "flax", "Flachs", TileFlax0, ItemIds.FlaxSeeds)) yield return d;
        // Flechtzaun: Pfosten mit geflochtenen Feldern zu Nachbarzäunen, Mauern und Türen (Alles bewegt sich, Teil 8: Models.Connected)
        yield return new(BlockIds.WattleFence, "wattle_fence", "Flechtzaun", RenderKind.Pipe, true, 0.8f, BlockIds.WattleFence,
            TileWattleFence, TileWattleFence, TileWattleFence) { Material = BlockMaterial.Wood, Interactable = true, Box = (1, 0, 1, 15, 16, 15) };
        yield return new(BlockIds.DaubWattleRaw, "daub_wattle_raw", "Flechtwerk mit frischem Lehmputz", RenderKind.Opaque, true, 1.0f,
            BlockIds.DaubWattleRaw, TileDaubWattleRaw, TileDaubWattleRaw, TileDaubWattleRaw) { Material = BlockMaterial.Soil, Interactable = true };
        yield return new(BlockIds.DaubWattleCracked, "daub_wattle_cracked", "Flechtwerk mit rissigem Lehmputz", RenderKind.Opaque, true, 1.0f,
            BlockIds.DaubWattleCracked, TileDaubWattleCracked, TileDaubWattleCracked, TileDaubWattleCracked) { Material = BlockMaterial.Soil, Interactable = true };
        yield return new(BlockIds.Cob, "cob", "Stampflehm", RenderKind.Opaque, true, 1.4f, BlockIds.Cob, TileCob, TileCob, TileCob)
            { Material = BlockMaterial.Soil };
        yield return new(BlockIds.MudBrickDark, "mudbrick_dark", "Dunkle Lehmziegel", RenderKind.Opaque, true, 1.2f, BlockIds.MudBrickDark,
            TileMudBrickDark, TileMudBrickDark, TileMudBrickDark) { Material = BlockMaterial.Soil };
        // Feuersteinader: mit der Hand abbaubar (Vintage Story: Stufe 0), gibt im Mittel 1,5 Feuerstein
        yield return new(BlockIds.FlintVein, "flint_vein", "Feuersteinader", RenderKind.Opaque, true, 2.0f, BlockIds.Air,
            TileFlintVein, TileFlintVein, TileFlintVein) { Material = BlockMaterial.Stone };

        // Vintage-Treue 3
        yield return new(BlockIds.DeadCrop, "dead_crop", "Abgestorbene Pflanze", RenderKind.Plant, false, 0.05f, BlockIds.Air,
            TileDeadCrop, TileDeadCrop, TileDeadCrop) { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        yield return new(BlockIds.Henbox, "henbox", "Legenest", RenderKind.Model, false, 0.8f, BlockIds.Henbox,
            TileHenboxTop, TileHenboxSide, TileHenboxTop) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (3, 0, 3, 13, 4, 13), ItemTile = TileHenboxIcon };
        yield return new(BlockIds.Trough, "trough", "Futtertrog", RenderKind.Model, false, 0.8f, BlockIds.Trough,
            TileTroughTop, TileTroughSide, TileTroughTop) { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (1, 0, 4, 15, 5, 12), ItemTile = TileTroughIcon };
    }

    /// <summary>Blöcke aus Meilenstein 5 (Mechanik, Industrie, Lager Stufe 4), lückenlos ab Kennung 108.</summary>
    private static IEnumerable<BlockDef> MechanicBlocks()
    {
        BlockDef Machine(ushort id, string key, string name, int top, int side, BlockMaterial material = BlockMaterial.Wood, float hardness = 2.0f,
            ushort? drop = null) =>
            new(id, key, name, RenderKind.Box, true, hardness, drop ?? id, top, side, top) { Interactable = true, Material = material };

        yield return new(BlockIds.Axle, "axle", "Achse", RenderKind.Rotor, false, 0.8f, BlockIds.Axle, TileAxle, TileAxle, TileAxle)
            { Material = BlockMaterial.Wood, Box = (0, 6, 6, 16, 10, 10), ItemTile = TileTransAxleItem };
        yield return Machine(BlockIds.WaterWheel, "water_wheel", "Wasserradnabe", TilePlanks, TileWaterWheel) with { Render = RenderKind.Rotor, ItemTile = TileWaterWheelItem };
        yield return Machine(BlockIds.Windmill, "windmill", "Windrotor", TileWindmillTop, TileWindmill) with { Render = RenderKind.Rotor };
        yield return Machine(BlockIds.Millstone, "millstone", "Handmühle", TileMillTop, TileMillSide, BlockMaterial.Stone) with { Render = RenderKind.Model, Box = (1, 0, 1, 15, 13, 15), ItemTile = TileProcMillIcon };
        yield return Machine(BlockIds.Sawmill, "sawmill", "Sägewerk", TileSawTop, TileSawSide) with { Render = RenderKind.Model, ItemTile = TileProcSawIcon };
        // Amboss-Umbau, Teil E: Gestell mit Hammer, steht über dem Amboss; als Modell, damit man das Stück darunter sieht
        yield return Machine(BlockIds.TripHammer, "trip_hammer", "Hammerwerk", TileHammerTop, TileHammerSide, BlockMaterial.Stone)
            with { Render = RenderKind.Model, ItemTile = TileHammerSide };
        // Hochofen-Weg B, Teil 2: der alte Hochofen aus einem Block ist jetzt das Gebläse (Kraft hinten, Düse vorn zum Herd)
        yield return Machine(BlockIds.BlastFurnace, "blower", "Gebläse", TileBlastTop, TileBlastSide, BlockMaterial.Stone, 3f)
            with { Render = RenderKind.Model, Interactable = false };
        yield return Machine(BlockIds.BlastFurnaceLit, "blower_lit", "Gebläse", TileBlastTop, TileBlastSide, BlockMaterial.Stone, 3f, BlockIds.BlastFurnace)
            with { ItemTile = TileBlastSide, Render = RenderKind.Model, Interactable = false };
        yield return Machine(BlockIds.Hopper, "hopper", "Trichter", TileHopperTop, TileHopperSide, hardness: 1.2f) with { Box = (1, 2, 1, 15, 16, 15), ItemTile = TileHandIcon0 + 1, Render = RenderKind.Model };
        for (int f = 0; f < 4; f++)
            yield return Machine((ushort)(BlockIds.Chute + f), f == 0 ? "chute" : $"chute_{f}", "Rutsche", TileChute0 + f, TileHopperSide,
                hardness: 1.2f, drop: BlockIds.Chute) with { Box = (1, 0, 1, 15, 13, 15), ItemTile = TileHandIcon0, Render = RenderKind.Model, Interactable = false };
        yield return new(BlockIds.Lever, "lever", "Hebel", RenderKind.Model, false, 0.3f, BlockIds.Lever, TileLever, TileLever, TileLever)
            { Interactable = true, NeedsSupport = true, Material = BlockMaterial.Wood, Box = (5, 0, 4, 11, 10, 12), ItemTile = TileLeverItem };
        yield return new(BlockIds.LeverOn, "lever_on", "Hebel (an)", RenderKind.Model, false, 0.3f, BlockIds.Lever, TileLeverOn, TileLeverOn, TileLeverOn)
            { Interactable = true, NeedsSupport = true, Material = BlockMaterial.Wood, Box = (5, 0, 4, 11, 10, 12), ItemTile = TileLeverItem };
        yield return new(BlockIds.CoalOre, "coal_ore", "Steinkohle", RenderKind.Opaque, true, 2.5f, BlockIds.Air, TileCoalOre, TileCoalOre, TileCoalOre)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = 3 };
        yield return Machine(BlockIds.SteamEngine, "steam_engine", "Dampfmaschine", TileSteamTop, TileSteamSide, BlockMaterial.Stone, 3f) with { Render = RenderKind.Model, ItemTile = TileSteamIcon0 };
        yield return Machine(BlockIds.SteamEngineLit, "steam_engine_lit", "Laufende Dampfmaschine", TileSteamTop, TileSteamLit, BlockMaterial.Stone, 3f, BlockIds.SteamEngine)
            with { LightEmission = 9, ItemTile = TileSteamIcon0, Render = RenderKind.Model };
        yield return Machine(BlockIds.Pump, "pump", "Pumpe", TilePumpTop, TilePumpSide, BlockMaterial.Stone) with { Box = (2, 0, 2, 14, 16, 14), Render = RenderKind.Model, ItemTile = TileSteamIcon0 + 1 };
        yield return new(BlockIds.WaterPipe, "water_pipe", "Wasserrohr", RenderKind.Pipe, false, 1.0f, BlockIds.WaterPipe, TileWaterPipe, TileWaterPipe, TileWaterPipe)
            { Material = BlockMaterial.Stone, ItemTile = TileSteamIcon0 + 3 };
        yield return new(BlockIds.Irrigator, "irrigator", "Rieselrohr", RenderKind.Pipe, false, 0.8f, BlockIds.Irrigator, TileIrrigator, TileIrrigator, TileIrrigator)
            { Material = BlockMaterial.Stone, Box = (4, 0, 4, 12, 5, 12), ItemTile = TileSteamIcon0 + 4 };
        yield return new(BlockIds.IrrigatorWet, "irrigator_wet", "Rieselrohr (mit Wasser)", RenderKind.Pipe, false, 0.8f, BlockIds.Irrigator, TileIrrigatorWet, TileIrrigatorWet, TileIrrigatorWet)
            { Material = BlockMaterial.Stone, Box = (4, 0, 4, 12, 5, 12), ItemTile = TileSteamIcon0 + 4 };
        yield return Machine(BlockIds.WireDrawer, "wire_drawer", "Drahtzieherei", TileWireTop, TileWireSide, BlockMaterial.Stone) with { Render = RenderKind.Model, ItemTile = TileProcWireIcon };
        for (int f = 0; f < 4; f++)
            yield return new BlockDef((ushort)(BlockIds.Conveyor + f), f == 0 ? "conveyor" : $"conveyor_{f}", "Förderband", RenderKind.Model, true, 1.0f,
                BlockIds.Conveyor, TileConveyor0 + f, TileConveyorSide, TileConveyorSide)
                { Material = BlockMaterial.Wood, ItemTile = TileConveyor0, Box = (0, 0, 0, 16, (byte)Belt.SurfacePx, 16) };
        for (int f = 0; f < 4; f++)
            yield return Machine((ushort)(BlockIds.Grabber + f), f == 0 ? "grabber" : $"grabber_{f}", "Greifer", TileGrabber0 + f, TileGrabberSide,
                BlockMaterial.Stone, 1.5f, BlockIds.Grabber) with { Box = (2, 0, 2, 14, 12, 14), ItemTile = TileHandIcon0 + 2, Render = RenderKind.Model };
        yield return new(BlockIds.Terminal4, "storage_house", "Lagerhaus", RenderKind.Model, true, 2.0f, BlockIds.Terminal4, TileTerminal4Top, TileTerminal4, TilePlanks)
            { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileTerminalIcon0 + 3 };
        yield return new(BlockIds.StoragePort, "storage_port", "Lagerzugang", RenderKind.Model, true, 1.5f, BlockIds.StoragePort, TileStoragePort, TileStoragePort, TileStoragePort)
            { Interactable = true, Material = BlockMaterial.Stone, ItemTile = TileStoragePortIcon };
        yield return Machine(BlockIds.StorageAlarm, "storage_alarm", "Lagermelder", TileAlarm, TileAlarm, BlockMaterial.Stone, 1.0f) with { Box = (3, 0, 3, 13, 10, 13), Render = RenderKind.Model, ItemTile = TileAlarmIcon };
        yield return Machine(BlockIds.StorageAlarmOn, "storage_alarm_on", "Lagermelder (meldet)", TileAlarmOn, TileAlarmOn, BlockMaterial.Stone, 1.0f, BlockIds.StorageAlarm)
            with { Box = (3, 0, 3, 13, 10, 13), Render = RenderKind.Model, LightEmission = 10, ItemTile = TileAlarmIcon };
    }

    /// <summary>Erz im Stein: nur mit einer Spitzhacke der Mindeststufe abbaubar.</summary>
    /// <summary>Kupferkies, Zinnerz und Hämatit arm, reich und ergiebig: wie das mittlere, nur mit eigenem Bild und Namen.</summary>
    private static IEnumerable<BlockDef> GradedOres()
    {
        (string Key, string Name, string End, float Hardness, int Tier)[] ores =
            [("copper_ore", "Kupferkies", "er", 3.0f, 2), ("tin_ore", "Zinnerz", "es", 3.5f, 2), ("iron_ore", "Hämatit", "er", 4.0f, 3)];
        OreGrade[] grades = [OreGrade.Poor, OreGrade.Rich, OreGrade.Bountiful];
        string[] keys = ["poor", "rich", "bountiful"], names = ["Arm", "Reich", "Ergiebig"];
        for (int k = 0; k < ores.Length; k++)
        for (int g = 0; g < grades.Length; g++)
        {
            int tile = TileGradedOre0 + k * 3 + g;
            yield return new BlockDef(Ores.Block(k, grades[g]), $"{keys[g]}_{ores[k].Key}", $"{names[g]}{ores[k].End} {ores[k].Name}", RenderKind.Opaque, true,
                ores[k].Hardness, BlockIds.Air, tile, tile, tile) { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = ores[k].Tier };
        }
    }

    private static BlockDef Ore(ushort id, string key, string name, int k, float hardness, int minTier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, BlockIds.Air, TileOre0 + k, TileOre0 + k, TileOre0 + k)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = minTier };

    internal static BlockDef[] DoorStates(ushort first, string key, string name, int tile, int itemTile, BlockMaterial material, float hardness) =>
        Enumerable.Range(0, Doors.States).Select(i =>
        {
            int facing = i & 3;
            bool open = (i & 4) != 0, upper = (i & 8) != 0;
            return new BlockDef((ushort)(first + i), i == 0 ? key : $"{key}_{i}", name, RenderKind.Model, !open, hardness,
                upper ? BlockIds.Air : first, tile, tile, tile)
            {
                Interactable = true, Material = material, NeedsSupport = !upper, Box = Doors.Box(facing, open), ItemTile = itemTile,
            };
        }).ToArray();

    /// <summary>Die Fruchtbarkeitsstufen neben der mittleren (die hat die alten Kennungen).</summary>
    private static int[] OtherTiers => [0, 1, 3, 4];

    private static string TierKey(int tier) => tier == Soil.DefaultTier ? "" : $"_{Soil.KeyPercent(tier)}";

    private static BlockDef DirtDef(ushort id, int tier) =>
        new(id, "dirt" + TierKey(tier), $"Erde ({Soil.Percent(tier)} %)", RenderKind.Opaque, true, 0.6f, id, SoilTile(tier, 0), SoilTile(tier, 0), SoilTile(tier, 0))
            { Material = BlockMaterial.Soil };

    private static BlockDef GrassDef(ushort id, int tier) =>
        new(id, "grass" + TierKey(tier), $"Grasboden ({Soil.Percent(tier)} %)", RenderKind.Opaque, true, 0.7f, Soil.Dirt(tier), TileGrassTop, SoilTile(tier, 1), SoilTile(tier, 0))
            { SeasonTinted = true, Material = BlockMaterial.Soil };

    private static BlockDef FarmlandDef(ushort id, int tier) =>
        new(id, "farmland" + TierKey(tier), $"Ackerboden ({Soil.Percent(tier)} %)", RenderKind.Opaque, true, 0.6f, BlockIds.Air, SoilTile(tier, 2), SoilTile(tier, 0), SoilTile(tier, 0))
            { Material = BlockMaterial.Soil };

    /// <summary>Kachel eines Bodens: <paramref name="kind"/> 0 = Erde, 1 = Grasboden-Seite, 2 = Acker oben.</summary>
    public static int SoilTile(int tier, int kind)
    {
        if (tier == Soil.DefaultTier) return kind switch { 0 => TileDirt, 1 => TileGrassSide, _ => TileFarmland };
        int k = tier < Soil.DefaultTier ? tier : tier - 1;
        return TileSoil0 + k * 3 + kind;
    }

    private static BlockDef[] CropStages(ushort first, string key, string name, int firstTile, ushort item, int stages = 4) =>
        Enumerable.Range(0, stages).Select(i => new BlockDef((ushort)(first + i), $"{key}_plant_{i}", i == stages - 1 ? $"{name} (reif)" : name,
            RenderKind.Plant, false, 0.05f, BlockIds.Air, firstTile + i, firstTile + i, firstTile + i)
            { NeedsSupport = true, Material = BlockMaterial.Plant, ItemTile = firstTile + i }).ToArray();

    // Ein Eintrag ist nur ein Block, wenn er an seiner eigenen Kennung steht (sonst füllt er die Lücke vor der zweiten Reihe)
    private static readonly bool[] OpaqueTable = Defs.Select((d, i) => d.Id == i && d.Opaque).ToArray();
    private static readonly bool[] CutoutTable = Defs.Select((d, i) => d.Id == i && d.Material == BlockMaterial.Leaves && d.Render == RenderKind.Opaque).ToArray();
    private static readonly bool[] SolidTable = Defs.Select((d, i) => d.Id == i && d.Solid).ToArray();
    private static readonly byte[] OpacityTable = Defs.Select((d, i) => d.Id == i ? d.LightOpacity : (byte)15).ToArray();
    private static readonly byte[] EmissionTable = Defs.Select((d, i) => d.Id == i ? d.LightEmission : (byte)0).ToArray();
    private static readonly BlockDef[] Real = Defs.Where((d, i) => d.Id == i).ToArray();

    /// <summary>Höchste Kennung + 1 (die Zahl der Blöcke gibt <see cref="All"/>).</summary>
    public static int Count => Defs.Length;

    public static BlockDef Get(ushort id) => id < Defs.Length ? Defs[id] : Defs[BlockIds.Stone];

    public static bool Exists(ushort id) => id < Defs.Length && Defs[id].Id == id;

    public static bool IsOpaque(ushort id) => id < OpaqueTable.Length && OpaqueTable[id];

    /// <summary>
    /// Grafik-Plan, Teil 6: Laub ist für Licht, Gehen und Eckenschatten weiter ein voller Block, hat aber Lücken im Bild. Flächen zu ihm
    /// hin werden deshalb gezeichnet (auch zwischen zwei Laubblöcken, damit die Krone dicht wirkt).
    /// </summary>
    public static bool IsCutout(ushort id) => id < CutoutTable.Length && CutoutTable[id];

    /// <summary>Ob eine Fläche zum Nachbarn hin verdeckt ist (voller Block ohne Lücken).</summary>
    public static bool Hides(ushort neighbor) => IsOpaque(neighbor) && !IsCutout(neighbor);

    public static bool IsSolid(ushort id) => id < SolidTable.Length && SolidTable[id];

    public static int Opacity(ushort id) => id < OpacityTable.Length ? OpacityTable[id] : 15;

    public static int Emission(ushort id) => id < EmissionTable.Length ? EmissionTable[id] : 0;

    public static bool IsLiquid(ushort id) => IsStillWater(id) || IsFlowingWater(id) || Angling.InWater(id) || IceFloes.Is(id); // die Reuse steht im Wasser, um sie herum ist welches; um Schollen auch

    /// <summary>Leer oder nur von etwas bewachsen, das von selbst weicht (Luft, hohes Gras), und nicht im Wasser.</summary>
    public static bool IsFreeOnLand(ushort id) => Get(id).Replaceable && !IsLiquid(id) && !Content.Modes.ModeBlocks.IsLava(id);

    /// <summary>
    /// Ob ein Block, den ein Spieler setzt, dieses Feld einfach einnimmt. Wie in Vintage Story bleiben Blumen, Farn, Pilze, Rohrkolben,
    /// Schilf, Großblatt, Bromelie und Spinnennetze stehen (Ersetzbarkeit dort 3000, beim Netz 1200): Man baut sie erst ab. Gras, Lianen, Schnee
    /// und Ähnliches gehen unter.
    /// </summary>
    public static bool GivesWay(ushort id) => Get(id).Replaceable && !(Content.JoineryIds.IsFern(id) || id is Content.JoineryIds.Cobweb or BlockIds.BigLeaf or BlockIds.Bromeliad || BlockIds.IsReed(id)
        || id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds || Content.WildFlowers.Is(id) || SinkPlants.Is(id)
        || id >= BlockIds.Mushroom0 && id < BlockIds.Mushroom0 + BlockIds.MushroomKinds || Mushrooms.Of(id) is not null);

    /// <summary>Quellwasser: Meer, See, Teich und Fluss (<see cref="Streams"/>), auch wo etwas darin wächst (<see cref="Waterlife"/>); ohne Reuse und Schollen.</summary>
    public static bool IsStillWater(ushort id) => id == BlockIds.Water || Streams.Is(id) || Waterlife.Is(id) || Content.Modes.ModeBlocks.IsHotWater(id);

    public static bool IsFlowingWater(ushort id) => id >= BlockIds.WaterFlow1 && id < BlockIds.WaterFlow1 + BlockIds.WaterFlowLevels;

    /// <summary>Stufe des fließenden Wassers: 0 = Quelle (stehendes Wasser), 1–7 = fließend, −1 = kein Wasser.</summary>
    public static int FlowLevel(ushort id) => IsStillWater(id) || Angling.InWater(id) || IceFloes.Is(id) ? 0 : IsFlowingWater(id) ? id - BlockIds.WaterFlow1 + 1 : -1;

    public static ushort WaterOfLevel(int level) => level <= 0 ? BlockIds.Water : (ushort)(BlockIds.WaterFlow1 + level - 1);

    /// <summary>Höhe der Wasserfläche im Block (0–1): Quellen fast voll, fließendes Wasser je Stufe flacher.</summary>
    public static float LiquidHeight(ushort id)
    {
        int level = FlowLevel(id);
        return level < 0 ? 0 : 0.88f - level * 0.1f;
    }

    /// <summary>Gehört der Block zum Lager: Leitung, Truhe, Gefäß, Lagerbrett und Co.? Leitungen verbinden sich damit.</summary>
    public static bool IsStorageNode(ushort id) => Electrics.PartOf(id) == ElectricPart.RadioBoard || MachineFacings.Base(Clays.Base(id)) is BlockIds.StoragePipe or BlockIds.Chest or BlockIds.Vessel or BlockIds.ReedBasket
        or BlockIds.Terminal1 or BlockIds.Terminal2 or BlockIds.Terminal3 or BlockIds.InputChest or BlockIds.OutputChest
        or BlockIds.Terminal4 or BlockIds.StoragePort or BlockIds.StorageAlarm or BlockIds.StorageAlarmOn || StorageParts.Is(id) || Content.PipeIds.IsStation(id)
        || Electrics.PartOf(id) == ElectricPart.Fridge || Cells.IsDrive(id) || Cells.IsCrafter(id) || Shelves.IsCupboard(id) || Stainless.IsFreezer(id) || Icebox.Is(id)
        || ContainerRules.IsVariant(VariantBlocks.KindAt(id)?.Container ?? ContainerKind.None);

    /// <summary>Stufe eines Lagerbretts (1–4), 0 wenn es keines ist. Das Funkbrett kann so viel wie das Lagerhaus, auch ohne Strom öffnet es sich.</summary>
    public static int TerminalTier(ushort id) => id switch
    {
        BlockIds.Terminal1 => 1,
        BlockIds.Terminal2 => 2,
        BlockIds.Terminal3 => 3,
        BlockIds.Terminal4 => 4,
        _ when Electrics.PartOf(id) == ElectricPart.RadioBoard => 4,
        _ => StorageParts.Tier(id), // Lagerbrett an der Leitung
    };

    /// <summary>
    /// Womit sich eine Leitung (Lagerleitung, Achse, Wasserrohr, Rieselrohr), ein Zaun, ein Zauntor oder ein Hubtor im Bild verbindet. Schritt 6, Teil 4:
    /// Wasser nur an Anschlüssen (<see cref="WaterNet.Connects"/>), dafür braucht es die Richtung <paramref name="dir"/> zum Nachbarn.
    /// </summary>
    public static bool PipeConnects(ushort pipe, ushort neighbor, int dir = -1) => pipe switch
    {
        BlockIds.WaterPipe or BlockIds.Irrigator or BlockIds.IrrigatorWet => dir >= 0 ? WaterNet.Connects(pipe, dir, neighbor) : Mechanics.IsWaterNode(neighbor),
        _ when Fences.Is(pipe) => Fences.Joins(pipe, neighbor, dir),
        _ when Gates.IsFenceGate(pipe) => Gates.PairsAt(pipe, neighbor, dir), // Zauntor: der zweite Flügel eines Doppeltors
        _ when Gates.IsLift(pipe) => Gates.Continues(pipe, neighbor, dir), // Hubtor: am Rand sitzen die Schienen
        _ when Draft.IsFlume(pipe) => dir >= 0 && WaterNet.Connects(pipe, dir, neighbor), // Holzrinne: offen zur nächsten und zu Rohren
        _ when Controls.IsSprinkler(pipe) => dir >= 0 && WaterNet.Connects(pipe, dir, neighbor), // Beregner: Rohrstücke zu den Seiten
        _ when Steam.IsJoining(pipe) => dir >= 0 && Steam.Connects(pipe, dir, neighbor), // Dampfleitung und Heizkörper
        // Lagerleitung: nicht durch die Seite, an der eine Platte sitzt (weder von ihr aus noch in sie hinein)
        _ => IsStorageNode(neighbor) && !(dir >= 0 && StorageParts.Is(pipe) && StorageParts.Face(pipe) == dir)
             && !(dir >= 0 && StorageParts.Is(neighbor) && StorageParts.Face(neighbor) == (dir ^ 1)),
    };

    /// <summary>Kann ein Block mit <see cref="BlockDef.NeedsSupport"/> auf diesem Block stehen?</summary>
    public static bool CanSupport(ushort below) => IsOpaque(below);

    /// <summary>Alle Blöcke, nach Kennung.</summary>
    public static IReadOnlyList<BlockDef> All => Real;
}
