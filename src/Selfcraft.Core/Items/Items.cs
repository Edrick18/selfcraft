using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Kennungen der Gegenstände, die keine Blöcke sind. Blöcke behalten als Gegenstand ihre Blockkennung. Nie umnummerieren.</summary>
public static partial class ItemIds
{
    public const ushort FirstItem = 1000;
    public const ushort RawMeat = 1000;
    public const ushort RawPoultry = 1001;
    public const ushort Berries = 1002;
    public const ushort Hide = 1003;
    public const ushort Feather = 1004;

    // Meilenstein 3: Altsteinzeit
    public const ushort Stick = 1005;
    public const ushort Flint = 1006;
    public const ushort PlantFiber = 1007;
    public const ushort Cordage = 1008;
    public const ushort FlintKnife = 1009;
    public const ushort FlintAxe = 1010;
    public const ushort FlintPickaxe = 1011;
    public const ushort FlintShovel = 1012;
    public const ushort FlintSpear = 1013;

    // Meilenstein 3, Teil 2: Feuer und Ton
    public const ushort CookedMeat = 1014;
    public const ushort CookedPoultry = 1015;
    public const ushort FireDrill = 1016;
    public const ushort ClayBall = 1017;
    public const ushort RawVessel = 1018;

    // Meilenstein 3, Teil 3: Ackerbau, Tierhaltung, Verderben
    public const ushort FlintHoe = 1019;
    public const ushort WheatSeeds = 1020;
    public const ushort Wheat = 1021;
    public const ushort RoastedGrain = 1022;
    public const ushort Carrot = 1023;
    public const ushort Egg = 1024;
    public const ushort CookedEgg = 1025;
    public const ushort Rot = 1026;

    // Nährstoffe im Acker, Kadaver und Knochen
    public const ushort Bone = 1027;
    public const ushort BoneMeal = 1028;
    public const ushort Manure = 1029;
    public const ushort WoodAsh = 1030;
    public const ushort Potash = 1031;
    public const ushort Fertilizer = 1032;

    // Meilenstein 4: Bergbau, Kupfer-, Bronze- und Eisenzeit
    public const ushort Charcoal = 1033;
    public const ushort CopperNugget = 1034;     // Kupferkiesbrocken, die Hauptsorte der Kupferbrocken (Ores.CopperChunks)
    public const ushort Cassiterite = 1035;      // Zinnstein
    public const ushort IronOreChunk = 1036;     // Hämatitbrocken, die Hauptsorte der Eisenerzbrocken (Ores.IronChunks)
    public const ushort Saltpeter = 1037;
    public const ushort Phosphorite = 1038;
    public const ushort Quicklime = 1039;        // Branntkalk
    public const ushort Mortar = 1040;
    public const ushort RawBrick = 1041;
    public const ushort Brick = 1042;
    public const ushort Bloom = 1043;            // Eisenluppe aus dem Rennofen
    public const ushort Tallow = 1044;           // Talg

    /// <summary>Barren 1045–1049 in der Reihenfolge von <see cref="Metal"/>.</summary>
    public const ushort CopperIngot = 1045;

    /// <summary>Ungebrannte Gussformen 1050–1057 und gebrannte 1058–1065 in der Reihenfolge von <see cref="MoldShape"/>.</summary>
    public const ushort RawMold0 = 1050;
    public const ushort Mold0 = 1058;

    /// <summary>Werkzeuge aus Metall 1066–1093: je Werkzeugmetall (Kupfer, Bronze, Eisen, Stahl) die sieben aus <see cref="MetalTool"/>.</summary>
    public const ushort MetalTool0 = 1066;

    /// <summary>Rüstungen 1094–1109: je Werkzeugmetall die vier Teile aus <see cref="ArmorPiece"/>.</summary>
    public const ushort Armor0 = 1094;

    public const ushort Cart = 1110;

    // Meilenstein 5: Mechanik und Industrie
    public const ushort Coal = 1111;          // Steinkohle
    public const ushort Flour = 1112;         // Mehl
    public const ushort Dough = 1113;         // Teig
    public const ushort Bread = 1114;         // Brot
    public const ushort CopperPlate = 1115;   // Kupferblech
    public const ushort IronPlate = 1116;     // Eisenblech
    public const ushort CopperWire = 1117;    // Kupferdraht
    public const ushort Gear = 1118;          // Zahnrad aus Holz

    // Umbau Schritt 1: Anfang ohne Spitzhacke
    public const ushort StoneChunk = 1119;    // Steinbrocken (lose Steine)
    /// <summary>Geklopfte Teile aus Feuerstein 1120–1124 in der Reihenfolge von <see cref="FlintHead"/>.</summary>
    public const ushort FlintHead0 = 1120;
    public const ushort RawWashPan = 1125;    // ungebrannte Waschpfanne
    public const ushort WashPan = 1126;       // Waschpfanne, leer
    public const ushort WashPanSand = 1127;   // Waschpfanne mit Sand
    public const ushort WashPanGravel = 1128; // Waschpfanne mit Kies

    // Umbau Schritt 2: Tiegel
    public const ushort RawCrucible = 1129;   // ungebrannter Tiegel
    public const ushort Crucible = 1130;      // Tiegel, leer
    public const ushort CrucibleMolten = 1131; // Tiegel mit Metall (flüssig oder erstarrt), Data: siehe Casting.Pack

    // Umbau Schritt 3: Würfel-Schmiede
    public const ushort SmithPiece0 = 1132;   // angefangenes Schmiedestück aus Kupfer, Bronze, Eisen, Stahl (1132–1135), Data: siehe Forging.PackPiece
    public const ushort BronzePlate = 1136;   // Bronzeblech
    public const ushort SteelPlate = 1137;    // Stahlblech

    // Vintage-Treue 1: Feuer, Brenngrube und Kochen wie in Vintage Story
    public const ushort DryGrass = 1138;      // Trockengras (hohes Gras mit dem Messer)
    public const ushort Firewood = 1139;      // Feuerholz (Stamm mit dem Beil im Raster)
    public const ushort RawBowl = 1140;
    public const ushort Bowl = 1141;
    public const ushort RawCookingPot = 1142;
    public const ushort CookingPot = 1143;
    public const ushort PotMeal0 = 1144;      // Kochtopf mit Mahlzeit (1144–1147, je Art), Data: siehe Cooking.PackPot
    public const ushort BowlMeal0 = 1148;     // Schüssel mit Mahlzeit (1148–1151, je Art), Data: verdorben ab (Spielminuten)

    // Vintage-Treue 2: Steinzeit-Anfang wie in Vintage Story
    public const ushort FlaxSeeds = 1152;
    public const ushort FlaxFibers = 1153;     // Flachsfasern (4 ergeben Zwirn)
    public const ushort FlaxGrain = 1154;      // Leinsamen zum Essen
    public const ushort OakSeed = 1155;        // Eichensamen (Eichel) aus dem Laub
    public const ushort Daub = 1156;           // roher Lehmputz
    public const ushort FlintKnifeBone = 1157; // Feuersteinmesser mit Knochengriff
    public const ushort FlintAxeBone = 1158;   // Feuersteinbeil mit Knochenstiel
    public const ushort StoneHead0 = 1159;     // geklopfte Teile aus Stein 1159–1163 in der Reihenfolge von FlintHead
    public const ushort StoneKnife = 1164;
    public const ushort StoneAxe = 1165;
    public const ushort StoneShovel = 1166;
    public const ushort StoneHoe = 1167;
    public const ushort StoneSpear = 1168;
    public const ushort StoneKnifeBone = 1169;
    public const ushort StoneAxeBone = 1170;

    // Vintage-Treue 3
    public const ushort CarrotSeeds = 1171;    // Möhrensamen
    public const ushort FertileEgg = 1172;     // befruchtetes Ei (ein Hahn war in der Nähe)

    // Vintage-Treue 4
    public const ushort Linen = 1173;          // Leinen (aus Flachszwirn)
    public const ushort Sail = 1174;           // Segel für den Windrotor aus Holz (4 = ein Segelsatz)
    public const ushort LargeSail = 1175;      // großes Segel für den Windrotor aus Eisen

    // Vintage-Treue 6
    public const ushort Lime = 1176;           // Kalk, gemahlener Kalkstein (Handmühle)
    public const ushort CalcinedFlint = 1177;  // gebrannter Feuerstein (Feuerstelle ab 1000 °C)
    public const ushort FlintPowder = 1178;    // gemahlener gebrannter Feuerstein (Handmühle)
    public const ushort FireClay = 1179;       // Feuerton: 8 Ton + 1 Feuersteinmehl
    public const ushort RawFireBrick = 1180;   // ungebrannter Feuerziegel (aus Feuerton geformt)
    public const ushort FireBrick = 1181;      // Feuerziegel (in der Brenngrube gebrannt)

    // Vintage-Treue 6, Teil 4: Welt und Leben
    public const ushort Onion = 1182;          // Zwiebel
    public const ushort OnionSeeds = 1183;
    public const ushort Turnip = 1184;         // Rübe
    public const ushort TurnipSeeds = 1185;
    public const ushort Rye = 1186;            // Roggenkörner
    public const ushort RyeSeeds = 1187;
    public const ushort Scythe0 = 1188;        // Sensen 1188–1191: Kupfer, Bronze, Eisen, Stahl
    public const ushort FurHat = 1192;         // Kleidung: wärmt, schützt nicht
    public const ushort FurCoat = 1193;
    public const ushort FurLeggings = 1194;
    public const ushort FurBoots = 1195;
    public const ushort LinenShirt = 1196;

    // Vintage-Treue 7, Teil 1: sechs Feldfrüchte (Ernte und Samen)
    public const ushort Cabbage = 1197;        // Kohlkopf
    public const ushort CabbageSeeds = 1198;
    public const ushort Parsnip = 1199;        // Pastinake
    public const ushort ParsnipSeeds = 1200;
    public const ushort Soybean = 1201;        // Sojabohnen (roh nicht essbar)
    public const ushort SoybeanSeeds = 1202;
    public const ushort Peanut = 1203;         // Erdnüsse
    public const ushort PeanutSeeds = 1204;
    public const ushort Amaranth = 1205;       // Amaranthkörner
    public const ushort AmaranthSeeds = 1206;
    public const ushort Sunflower = 1207;      // Sonnenblumenkerne
    public const ushort SunflowerSeeds = 1208;
    // Vintage-Treue 7, Teil 4: Öllampe aus Ton wie in Vintage Story (formen, brennen, mit Talg füllen)
    public const ushort RawOilLamp = 1209;      // ungebrannte Öllampe
    public const ushort OilLampEmpty = 1210;    // leere gebrannte Öllampe
    // Vintage-Treue 7, Teil 4b: Holzeimer (leer, mit Wasser, mit Löschkalk; Liter in Data) und Flüssigkeiten im Fass (Stückzahl = Liter)
    public const ushort Bucket = 1211;
    public const ushort BucketWater = 1212;
    public const ushort BucketSlakedLime = 1213;
    public const ushort WaterLiquid = 1214;     // Wasser im Fass
    public const ushort SlakedLime = 1215;      // Löschkalk im Fass
    // Vintage-Treue 7, Teil 4c: Blasenstahl aus dem Zementationsofen, am Amboss zu Stahl ausgeschmiedet
    public const ushort BlisterSteel = 1216;
    // Amboss-Umbau, Teil B: Zangen (Holz; Kupfer, Bronze, Eisen 1218–1220)
    public const ushort WoodTongs = 1217;
    public const ushort Tongs0 = 1218;
    // Teil D: Gussform für den Amboss (ungebrannt, gebrannt), 900 Einheiten wie in Vintage Story
    public const ushort RawAnvilMold = 1221, AnvilMold = 1222;
    // Hochofen-Weg B, Teil 1: Koks aus dem Koksofen
    public const ushort Coke = 1223;
    // Teil 2: aus dem Hochofen
    public const ushort PigIron = 1224;         // Roheisen (Massel)
    public const ushort Slag = 1225;            // Schlacke
    // Teil 3: Gusseisen
    public const ushort CastIronGear = 1226, CastIronPipe = 1227;
    public const ushort RawPotMold = 1228, PotMold = 1229, RawGearMold = 1230, GearMold = 1231, RawPipeMold = 1232, PipeMold = 1233;

    // Umbau Schritt 7: Meißel 1234–1236 (Kupfer, Bronze, Eisen)
    public const ushort Chisel0 = 1234;

    // Vintage-Treue 8, Teil 1: Bambusstangen (ein Bündel je Rohr, mit dem Beil)
    public const ushort BambooStakes = 1237;
    public const ushort MilkLiquid = 1238;      // Vintage-Treue 8, Teil 2: Milch im Fass (Liter)
    public const ushort BucketMilk = 1239;      // Eimer mit Milch

    // Vintage-Treue 8, Teil 3: Reis, Maniok, Ananas, Kürbis, Fenchel und Süßholz
    public const ushort Rice = 1240, RiceSeeds = 1241;
    public const ushort CassavaRaw = 1242, CassavaSoaked = 1243, Cassava = 1244, CassavaSeeds = 1245; // Cassava: geschält
    public const ushort Pineapple = 1246, PineappleSlice = 1247, PineappleSeeds = 1248;
    public const ushort Pumpkin = 1249, PumpkinSlice = 1250, PumpkinSeeds = 1251;
    public const ushort Fennel = 1252, FennelSeeds = 1253, Licorice = 1254, LicoriceSeeds = 1255;
    // Vintage-Treue 8, Teil 5: roter Ton, Quarz und Gold aus der Pfanne, kristallisiertes Erz (Kupfer, Zinn, Eisen je vier Güten)
    public const ushort Quark = 1271, CheeseYoung = 1272, Cheese = 1273; // Koch-Plan, Schritt 1
    public const ushort Loaf = 1274, BreadSlice = 1275;                  // Koch-Plan, Schritt 2
    public const ushort Sandwich = 1276, OpenBread = 1277;               // Koch-Plan, Schritt 3
    public const ushort RawPie = 1278, Pie = 1279, PieSlice = 1280, RawCake = 1281, Cake = 1282, CakeSlice = 1283; // Schritt 4
    // Getränke, Teil 1: Trauben, Tonbecher und die Säfte (Liter im Fass, Eimer, Becher; Reihenfolge wie in Drinks.All)
    public const ushort Grapes = 1284, RawCup = 1285, Cup = 1286;
    public const ushort GrapeJuiceLiquid = 1287, BerryJuiceLiquid = 1288, PineappleJuiceLiquid = 1289;
    public const ushort BucketGrapeJuice = 1290, BucketBerryJuice = 1291, BucketPineappleJuice = 1292;
    public const ushort CupGrapeJuice = 1293, CupBerryJuice = 1294, CupPineappleJuice = 1295;
    public const ushort GrapeWineLiquid = 1296, BerryWineLiquid = 1297, PineappleWineLiquid = 1298;
    public const ushort BucketGrapeWine = 1299, BucketBerryWine = 1300, BucketPineappleWine = 1301;
    public const ushort CupGrapeWine = 1302, CupBerryWine = 1303, CupPineappleWine = 1304;
    public const ushort SoakedGrain = 1305, Malt = 1306, WortLiquid = 1307, BeerLiquid = 1308;
    public const ushort BucketWort = 1309, BucketBeer = 1310, CupBeer = 1311;
    public const ushort VodkaLiquid = 1312, BucketVodka = 1313, CupVodka = 1314; // Getränke, Teil 4
    public const ushort Honeycomb = 1315, Beeswax = 1316; // Getränke, Teil 5: Bienen
    public const ushort HoneyLiquid = 1317, BucketHoney = 1318, MeadLiquid = 1319, BucketMead = 1320, CupMead = 1321;
    public const ushort FlintArrowhead = 1322, StoneArrowhead = 1323, FlintArrow = 1324, StoneArrow = 1325, SimpleBow = 1326; // Jagd
    // Jagd, Teil 2: je Epoche zwei Bögen oder Armbrüste, Pfeile, Bolzen und Speere je Metall (Kupfer, Bronze, Eisen, Stahl)
    public const ushort FlatBow = 1327, CopperBow = 1328, BoneBow = 1329, CompositeBow = 1330, RiderBow = 1331, LongBow = 1332;
    public const ushort Crossbow = 1333, WinchCrossbow = 1334, RepeatingCrossbow = 1335, CompoundBow = 1336, SteelCrossbow = 1337;
    public const ushort CopperArrowhead = 1338, BronzeArrowhead = 1339, IronArrowhead = 1340, SteelArrowhead = 1341;
    public const ushort CopperArrow = 1342, BronzeArrow = 1343, IronArrow = 1344, SteelArrow = 1345;
    public const ushort CopperBroadhead = 1346, BronzeBroadhead = 1347, IronBroadhead = 1348, SteelBroadhead = 1349;
    public const ushort IronBolt = 1350, SteelBolt = 1351;
    public const ushort CopperSpear = 1352, BronzeSpear = 1353, IronSpear = 1354, SteelSpear = 1355;
    public const ushort CopperJavelin = 1356, BronzeJavelin = 1357, IronJavelin = 1358, SteelJavelin = 1359;
    // Werkzeug-Varianten (siehe ToolForms)
    public const ushort FormTool0 = 1360;    // 1360–1391: je Werkzeugmetall Handbeil, Keilhaue, Breitschaufel, Karst, Hackmesser, Langschwert, Vorschlaghammer, Sichel
    public const ushort HeavyTongs0 = 1392;  // 1392–1395: Kupfer, Bronze, Eisen, Stahl
    public const ushort SteelTongs = 1396;
    public const ushort HeavyChisel0 = 1397; // 1397–1400
    public const ushort SteelChisel = 1401;
    public const ushort WoodClub = 1402, StoneClub = 1403, WoodMallet = 1404, StoneMallet = 1405, FlintSickle = 1406, BoneSickle = 1407, BoneTongs = 1408;
    public const ushort CrankSaw = 1409, BreastDrill = 1410;
    public const ushort WarWeapon0 = 1411;    // 1411–1434: je Werkzeugmetall Streitkolben, Streitaxt, Rabenschnabel, Hellebarde, Zweihandaxt, Pike
    public const ushort Shield0 = 1435;       // 1435–1449: je Werkstoff (Holz, Kupfer, Bronze, Eisen, Stahl) Buckler, Rundschild, Turmschild
    public const ushort BandLink = 1450;       // Förderband als Bahn: der Bandverbinder (zieht ein Band zwischen zwei Rollen, siehe Items/BandLink.cs)
    public const ushort MaterialsFrom = 1451;  // ab hier die Blöcke neuer Werkzeugmaterialien (ToolMaterials)
    // Wismutbronze: die erste Reihe ist voll, darum im Kernbereich der zweiten (24500–24599): ihr Materialblock (38 Plätze) und ihre Werkzeugköpfe (25)
    public const ushort BismuthBronzeFrom = 24500, BismuthBronzeHeads = 24540;
    public const int BismuthBronzeNutRecipe = 24598; // nur eine Schmiederezeptnummer, kein Gegenstand
    public const ushort RedClayBall = 1256, Quartz = 1257, GoldNugget = 1258, CrystalOre0 = 1259; // bis 1270
    // Kleidung zum Herstellen (Gras, Fell, Leinen); Fellmütze, Pelzmantel, Fellhose, Fellstiefel und Leinenhemd haben ältere Kennungen
    public const ushort StrawHat = 2000, LinenHood = 2001, GrassCape = 2002, FurVest = 2003, GrassSkirt = 2004, LinenTrousers = 2005,
        GrassSandals = 2006, LinenShoes = 2007;
    // Rüstungs-Baukasten: 2008–2087 die ersten Teile (ArmorParts.Id), dann die ganzen Stücke, Kettenringe und Nähzeug;
    // 2096–2198 die weiteren Teile (Schuppen, Lamellen, Brigantine, Visier, Helmzier), 2199–2202 Metallplättchen;
    // 2203–2210 Lederteile (Schritt 3), ab 2211 Leder und was zum Gerben gehört (2211–2240 sind dafür reserviert)
    public const ushort ArmorPart0 = 2008, HeadArmor = 2088, BodyArmor = 2089, LegArmor = 2090, ChainRings0 = 2091, SewingKit = 2095;
    public const ushort ArmorPart1 = 2096, Platelets0 = 2199, ArmorPart2 = 2203, Leather = 2211;
    // Gerben im Fass (siehe Tanning): Gerbbrühe (Liter) und der Eimer damit; 2214–2240 bleiben frei
    public const ushort TanLiquid = 2212, BucketTan = 2213;
    // Heilmittel (siehe Healing): 2241–2299. Fest vergeben, damit die Teile unabhängig davon bauen können:
    //   2241 Schafgarbe, 2242 Lavendel (Kräuter), 2243 Kräuterumschlag, 2244 Leinenverband, 2245 Heilkräutertee, 2246 Wundsalbe,
    //   2247 Honigverband, 2248 Kräutertinktur, 2249 Gewachster Verband, 2250 Heiltrank, 2251 Verbandskasten, 2252 Steriler Verband;
    //   frei für Flüssigkeiten, Becher, Tiegel und mehr: 2253–2270 (Tinkturen), 2271–2285 (Verbände, Salben), 2286–2299 (Kräuter, Tee)
    public const ushort HerbYarrow = 2241, HerbLavender = 2242, Poultice = 2243, LinenBandage = 2244, HerbTea = 2245, WoundSalve = 2246,
        HoneyBandage = 2247, Tincture = 2248, WaxedBandage = 2249, HealingDraught = 2250, FirstAidKit = 2251, SterileBandage = 2252;
    public const ushort HealFrom = 2241, HealTo = 2299;
    // Tinkturen im Fass (HealingTinctures): Kräutertinktur, Honigtinktur (Zwischenstufe) und Heiltrank als Liter im Fass und im Eimer
    public const ushort TinctureLiquid = 2253, BucketTincture = 2254, HoneyTinctureLiquid = 2255, BucketHoneyTincture = 2256,
        DraughtLiquid = 2257, BucketDraught = 2258;
    public const ushort HerbTeaPot = 2286; // Kochtopf mit Heilkräutertee (HealingHerbs, Cooking)
}

/// <summary>Teile aus Feuerstein, die man klopft und dann mit Stock (und Schnur) zum Werkzeug zusammensteckt.</summary>
public enum FlintHead : byte
{
    Blade,   // Klinge (Messer)
    Axe,     // Beilkopf
    Shovel,  // Schaufelblatt
    Hoe,     // Hackenblatt
    Spear,   // Speerspitze
}

/// <summary>Nährstoffgruppen wie in Vintage Story. Volle Gruppen erhöhen die Lebenspunkte.</summary>
public enum FoodGroup : byte
{
    Fruit,
    Vegetable,
    Protein,
    Grain,
    Dairy,
}

/// <summary>Nährwert eines Stücks. Sättigung 0: Es zählt als Essen (Gruppe, Futter, Lager), roh isst es aber niemand.</summary>
public sealed record FoodInfo(float Satiety, FoodGroup Group);

public enum ToolKind : byte
{
    None,
    Pickaxe,
    Axe,
    Shovel,
    Knife,
    Spear,
    Hoe,
    FireStarter,
    Sword,
    Hammer,
    Mold,   // Gussform: kein Werkzeug, nutzt sich aber beim Gießen ab
    Pan,    // Waschpfanne: Sand oder Kies im Wasser auswaschen
    Scythe, // Sense: mäht Gras und Feldfrüchte, bis zu sechs auf einmal
    Tongs,  // Zange: in der Haupt- oder Nebenhand hält sie glühendes Metall
    Chisel, // Meißel: mit dem Hammer in der Nebenhand Würfel aus einem Block schlagen (Umbau Schritt 7)
    Bow,    // Bogen: rechte Maustaste halten spannt, loslassen schießt einen Pfeil (Jagd)
    Crossbow, // Armbrust: erst halten zum Laden, dann klicken zum Schießen (Jagd, Teil 2)
    Needle,   // Nähzeug: verbindet die Teile am Rüstungsständer und nutzt sich dabei ab
    GeoHammer, // Geologenhammer: schlägt Gesteinsproben und klopft den Fels ab (Prospecting.Hammer.cs)
    Rammer, // Holzstampfer: macht aus Erde feste Blöcke (Earthen)
    BenchTool, // Löffelbohrer und Feile: nur für die Waffenbank (WeaponBench)
    Saw, // Handsäge: aus Stämmen und Bretterblöcken werden Bretter (Boards)
}

/// <summary>
/// Werkzeug-Varianten: von welcher Ausführung ein Werkzeug ist (siehe <see cref="ToolForms"/>). <see cref="Standard"/> ist die gewohnte.
/// </summary>
public enum ToolForm : byte
{
    Standard,
    Hatchet,     // Handbeil: nur ein Stamm
    Mattock,     // Keilhaue: Gestein und Erde
    BroadShovel, // Breitschaufel: drei Blöcke nebeneinander
    Karst,       // Karst: drei Felder lockern
    Cleaver,     // Hackmesser: mehr beim Ausnehmen
    Longsword,   // Langschwert: weiter und härter, aber langsamer
    Sledge,      // Vorschlaghammer: zerkleinert mit einem Schlag, schlägt schwer zu
    Sickle,      // Sichel: eine Pflanze, mehr Ertrag
    Heavy,       // schwere Zange, schwerer Meißel: halten länger
    Club,        // Keule
    Mallet,      // Klöpfel und Schlägel: kein Schmieden
    Saw,         // Kurbelsäge
    Drill,       // Brustbohrer
    Mace,        // Streitkolben: einhändig, bricht Rüstung
    BattleAxe,   // Streitaxt: einhändig, mehr Schaden
    WarPick,     // Rabenschnabel: einhändig, durchschlägt am meisten
    Halberd,     // Hellebarde: zweihändig, weit und wuchtig
    GreatAxe,    // Zweihandaxt: zweihändig, der härteste Schlag
    Pike,        // Pike: zweihändig, am weitesten
    PowerDrill,  // Bohrhammer: liegt am Bügelgriff in der Faust, bohrt
    Chainsaw,    // Kettensäge: liegt am Bügelgriff in der Faust, sägt
    PowerSpade,  // Akkuspaten: gräbt eine ganze Fläche (Paket Epochs, ebenso die folgenden)
    Brushcutter, // Freischneider: mäht rundum
    HedgeTrimmer, // Heckenschere: nimmt das Laub eines ganzen Würfels
    Grinder,     // Winkelschleifer: trennt Gestein in ganzen Blöcken und altes Metall
    Driver,      // Akkuschrauber: baut Maschinen ab und dreht sie
    CoreDrill,   // Kernbohrer: tief durch jedes Gestein
    StunBaton,   // Elektroschlagstock: betäubt (Content/Late, ebenso die folgenden)
    Machete,     // Machete: schneller Hieb, räumt Gestrüpp
    FoldingSpade, // Klappspaten: Schaufel und Hiebwaffe
    TitanAxe,    // Titanbeil: leicht, mit Dorn
}

/// <summary>
/// Werkzeug oder Waffe: wie schnell es passendes Material abbaut, wie oft es hält und wie fest es trifft.
/// <paramref name="Tier"/> ist die Stufe (Feuerstein 1, Kupfer 2, Bronze 3, Eisen 4, Stahl 5): Erze brauchen eine Mindeststufe.
/// <paramref name="ExtraReach"/>: so viel weiter als mit der Hand zielt man damit auf Tiere und stößt nach Fischen; wie weit ein Hieb im Kampf
/// reicht, steht in <see cref="Blow"/>.
/// </summary>
public sealed record ToolInfo(ToolKind Kind, float Speed, int Durability, float Damage, float ExtraReach = 0, int Tier = 1,
    ToolForm Form = ToolForm.Standard)
{
    /// <summary>Wie man damit zuschlägt; ohne eigenen Wert wie mit der Faust.</summary>
    public Blow Blow { get; init; } = Blow.Fist;

    /// <summary>Tempo an Laub (Beile schneiden Laub langsamer als Holz hacken); 0 = <see cref="Speed"/>.</summary>
    public float LeafSpeed { get; init; }
}

/// <summary>
/// Ein Schlag im Kampf. Ein Klick startet den Schwung, getroffen wird erst nach <paramref name="Hit"/> Sekunden, und was dann im Blick und in
/// Reichweite ist. Die Zahlen stammen aus Vintage Story; was es dort nicht gibt, steht im Verhältnis dazu (von Claude gesetzt).
/// </summary>
/// <param name="Level">Schadensstufe: wie gut der Schlag durch Rüstung kommt (<see cref="Entities.Combat.Through(double, int, Entities.Guard)"/>).</param>
/// <param name="Reach">So weit reicht er, in Blöcken vom Auge bis zum Rand des Ziels.</param>
/// <param name="Seconds">So lange dauert der ganze Schwung; danach kann der nächste folgen.</param>
/// <param name="Hit">So lange nach dem Klick trifft er.</param>
public sealed record Blow(int Level, double Reach, double Seconds, double Hit)
{
    /// <summary>Die leere Hand und alles, was nicht zum Schlagen da ist.</summary>
    public static readonly Blow Fist = new(0, 1.5, 0.56, 0.25);
}

public enum ShieldSize : byte
{
    Buckler,
    Round,
    Tower,
}

/// <summary>
/// Schild für die Nebenhand. <paramref name="Flat"/>: so viel Schaden fängt er von einem Schlag ab, <paramref name="FlatShot"/> von einem
/// Geschoss; <paramref name="Walk"/>: so schnell läuft man beim Blocken (Anteil am Schleichtempo); <paramref name="Metal"/> null heißt Holz.
/// </summary>
public sealed record ShieldInfo(ShieldSize Size, Metal? Metal, float Flat, float FlatShot, int Durability, float Walk);

/// <summary>
/// Rüstungs- oder Kleidungsteil: welches Feld, welcher Anteil des Schadens abgehalten wird, wie viele Treffer es aushält und wie viel
/// Kälte es abhält (<paramref name="Warmth"/> in °C, Vintage Story „warmth“; Rüstung 0).
/// </summary>
public sealed record ArmorInfo(ArmorPiece Piece, float Protection, int Durability, float Warmth = 0, float Cooling = 0);

/// <summary>Beschreibung eines Gegenstands. <c>Charge</c>: Gerät mit Akku, das kein Werkzeug ist (Handterminal, Erzscanner, Stirnlampe): Punkte
/// Ladung, wovon der letzte immer bleibt (<see cref="ElectricItems.FullCharge"/>).</summary>
public sealed record ItemDef(ushort Id, string Key, string Name, int Tile, FoodInfo? Food = null, ToolInfo? Tool = null, ArmorInfo? Armor = null,
    ShieldInfo? Shield = null, ArmorPartInfo? Part = null, HealInfo? Heal = null, int Charge = 0)
{
    // Pilze heißen in jeder Welt anders (World.ShroomLore); alles andere, wie es in der Tabelle steht
    private readonly string _name = Name;
    public string Name { get => World.Mushrooms.Of(Id) is { } shroom ? shroom.Name : _name; init => _name = value; }

    public bool IsHealing => Heal is not null;

    public bool IsBlock => ItemRegistry.IsBlockId(Id);
    /// <summary>Kann man es so essen? Rohes Fleisch nicht (<see cref="FoodInfo"/>).</summary>
    public bool IsFood => Food is { Satiety: > 0 };
    public bool IsTool => Tool is not null;

    /// <summary>Wie viele in ein Feld passen (<see cref="StackSizes"/>). Was sich abnutzt oder geladen wird, stapelt sich nicht: Werkzeug, Rüstung und ihre Teile, Schild.</summary>
    public int MaxStack => Tool is null && Armor is null && Shield is null && Part is null && Heal is not { Uses: > 1 } && Charge == 0 ? StackSizes.Of(Id) : 1;

    /// <summary>Wie oft es hält, falls es sich abnutzt (Werkzeug, Gussform, Rüstung, Schild), sonst 0.</summary>
    public int Durability => Tool?.Durability ?? Armor?.Durability ?? Shield?.Durability ?? Part?.Durability ?? (Heal is { Uses: > 1 } ? Heal.Uses : Charge);
}

/// <summary>Alle Gegenstände: die Blöcke und die übrigen Dinge.</summary>
public static class ItemRegistry
{
    public const int FoodGroupCount = 5;

    /// <summary>Schaden mit der bloßen Hand.</summary>
    public const float FistDamage = 0.5f;

    public static readonly string[] FoodGroupNames = ["Obst", "Gemüse", "Eiweiß", "Getreide", "Milch"];

    private static readonly ItemDef[] Items = ById(
    [
        new(ItemIds.RawMeat, "meat", "Rohes Fleisch", BlockRegistry.TileMeat, new FoodInfo(0, FoodGroup.Protein)),
        new(ItemIds.RawPoultry, "poultry", "Rohes Geflügel", BlockRegistry.TilePoultry, new FoodInfo(0, FoodGroup.Protein)),
        new(ItemIds.Berries, "berries", BerryBushes.Kinds[0].Name, BlockRegistry.TileBerries, new FoodInfo(80, FoodGroup.Fruit)),
        new(ItemIds.Hide, "hide", "Rohfell", BlockRegistry.TileHide),
        new(ItemIds.Feather, "feather", "Feder", BlockRegistry.TileFeather),
        new(ItemIds.Stick, "stick", "Stock", BlockRegistry.TileStick),
        new(ItemIds.Flint, "flint", "Feuerstein", BlockRegistry.TileFlint),
        new(ItemIds.PlantFiber, "fiber", "Pflanzenfaser", BlockRegistry.TileFiber),
        new(ItemIds.Cordage, "cordage", "Flachszwirn", BlockRegistry.TileCordage),
        new(ItemIds.FlintKnife, "flint_knife", "Feuersteinmesser", BlockRegistry.TileKnife, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Knife)),
        new(ItemIds.FlintAxe, "flint_axe", "Feuersteinbeil", BlockRegistry.TileAxe, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Axe)),
        // Die Feuerstein-Spitzhacke gibt es nicht mehr. Die Nummer bleibt (lückenlose Liste, alte Spielstände), siehe Upgrade
        new(ItemIds.FlintPickaxe, "flint_pickaxe", "Feuerstein (alt)", BlockRegistry.TileFlint),
        new(ItemIds.FlintShovel, "flint_shovel", "Feuersteinschaufel", BlockRegistry.TileShovel, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Shovel)),
        new(ItemIds.FlintSpear, "flint_spear", "Feuersteinspeer", BlockRegistry.TileSpear, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Spear)),
        new(ItemIds.CookedMeat, "cooked_meat", "Gebratenes Fleisch", BlockRegistry.TileCookedMeat, new FoodInfo(280, FoodGroup.Protein)),
        new(ItemIds.CookedPoultry, "cooked_poultry", "Gebratenes Geflügel", BlockRegistry.TileCookedPoultry, new FoodInfo(200, FoodGroup.Protein)),
        new(ItemIds.FireDrill, "fire_drill", "Feuerbohrer", BlockRegistry.TileFireDrill, Tool: new(ToolKind.FireStarter, 1f, 20, FistDamage)),
        new(ItemIds.ClayBall, "clay_ball", "Blauer Tonklumpen", BlockRegistry.TileClayBall),
        new(ItemIds.RawVessel, "raw_vessel", "Ungebranntes Vorratsgefäß", BlockRegistry.TileRawVessel),
        new(ItemIds.FlintHoe, "flint_hoe", "Feuersteinhacke", BlockRegistry.TileHoe, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Hoe)),
        new(ItemIds.WheatSeeds, "wheat_seeds", "Dinkelsamen", BlockRegistry.TileWheatSeeds),
        new(ItemIds.Wheat, "wheat", "Dinkelkörner", BlockRegistry.TileWheatItem, new FoodInfo(60, FoodGroup.Grain)),
        new(ItemIds.RoastedGrain, "roasted_grain", "Geröstete Körner", BlockRegistry.TileRoastedGrain, new FoodInfo(150, FoodGroup.Grain)),
        new(ItemIds.Carrot, "carrot", "Möhre", BlockRegistry.TileCarrotItem, new FoodInfo(100, FoodGroup.Vegetable)),
        new(ItemIds.Egg, "egg", "Ei", BlockRegistry.TileEgg),
        new(ItemIds.CookedEgg, "cooked_egg", "Gebratenes Ei", BlockRegistry.TileCookedEgg, new FoodInfo(160, FoodGroup.Protein)),
        new(ItemIds.Rot, "rot", "Verdorbenes", BlockRegistry.TileRot),
        new(ItemIds.Bone, "bone", "Knochen", BlockRegistry.TileBone),
        new(ItemIds.BoneMeal, "bone_meal", "Knochenmehl", BlockRegistry.TileBoneMeal),
        new(ItemIds.Manure, "manure", "Tiermist", BlockRegistry.TileManure),
        new(ItemIds.WoodAsh, "wood_ash", "Holzasche", BlockRegistry.TileWoodAsh),
        new(ItemIds.Potash, "potash", "Pottasche", BlockRegistry.TilePotash),
        new(ItemIds.Fertilizer, "fertilizer", "Dünger", BlockRegistry.TileFertilizer),
        new(ItemIds.Charcoal, "charcoal", "Holzkohle", BlockRegistry.TileCharcoal),
        new(ItemIds.CopperNugget, "copper_nugget", "Kupferkiesbrocken", BlockRegistry.TileCopperNugget),
        new(ItemIds.Cassiterite, "cassiterite", "Zinnstein", BlockRegistry.TileCassiterite),
        new(ItemIds.IronOreChunk, "iron_ore_chunk", "Hämatitbrocken", BlockRegistry.TileIronOreChunk),
        new(ItemIds.Saltpeter, "saltpeter", "Salpeter", BlockRegistry.TileSaltpeter),
        new(ItemIds.Phosphorite, "phosphorite", "Phosphorit", BlockRegistry.TilePhosphorite),
        new(ItemIds.Quicklime, "quicklime", "Branntkalk", BlockRegistry.TileQuicklime),
        new(ItemIds.Mortar, "mortar", "Mörtel", BlockRegistry.TileMortar),
        new(ItemIds.RawBrick, "raw_brick", "Ungebrannter Ziegel", BlockRegistry.TileRawBrick),
        new(ItemIds.Brick, "brick", "Ziegel", BlockRegistry.TileBrick),
        new(ItemIds.Bloom, "bloom", "Eisenluppe", BlockRegistry.TileBloom),
        new(ItemIds.Tallow, "tallow", "Fett", BlockRegistry.TileTallow, new FoodInfo(200, FoodGroup.Protein)),
        .. Metals.Defs(),
        new(ItemIds.Cart, "cart", "Karren", BlockRegistry.TileCart),
        new(ItemIds.Coal, "coal", "Steinkohle", BlockRegistry.TileCoal),
        new(ItemIds.Flour, "flour", "Dinkelmehl", BlockRegistry.TileFlour),
        new(ItemIds.Dough, "dough", "Dinkelteig", BlockRegistry.TileDough),
        new(ItemIds.Bread, "bread", "Verkohltes Dinkelbrot", BlockRegistry.TileBread, new FoodInfo(Breads.CharredSatiety(Breads.Spelt), FoodGroup.Grain)),
        new(ItemIds.CopperPlate, "copper_plate", "Kupferblech", BlockRegistry.TileCopperPlate),
        new(ItemIds.IronPlate, "iron_plate", "Eisenblech", BlockRegistry.TileIronPlate),
        new(ItemIds.CopperWire, "copper_wire", "Kupferdraht", BlockRegistry.TileCopperWire),
        new(ItemIds.Gear, "gear", "Zahnrad", BlockRegistry.TileGear),
        new(ItemIds.StoneChunk, "stone_chunk", "Steinbrocken", BlockRegistry.TileStoneChunk),
        new((ushort)(ItemIds.FlintHead0 + 0), "flint_blade", "Feuersteinklinge", BlockRegistry.TileFlintHead0 + 0),
        new((ushort)(ItemIds.FlintHead0 + 1), "flint_axe_head", "Beilkopf aus Feuerstein", BlockRegistry.TileFlintHead0 + 1),
        new((ushort)(ItemIds.FlintHead0 + 2), "flint_shovel_head", "Schaufelblatt aus Feuerstein", BlockRegistry.TileFlintHead0 + 2),
        new((ushort)(ItemIds.FlintHead0 + 3), "flint_hoe_head", "Hackenblatt aus Feuerstein", BlockRegistry.TileFlintHead0 + 3),
        new((ushort)(ItemIds.FlintHead0 + 4), "flint_spear_head", "Speerspitze aus Feuerstein", BlockRegistry.TileFlintHead0 + 4),
        new(ItemIds.RawWashPan, "raw_wash_pan", "Ungebrannte Waschpfanne", BlockRegistry.TileRawWashPan),
        new(ItemIds.WashPan, "wash_pan", "Waschpfanne", BlockRegistry.TileWashPan, Tool: new(ToolKind.Pan, 1f, Panning.Passes, FistDamage)),
        new(ItemIds.WashPanSand, "wash_pan_sand", "Waschpfanne mit Sand", BlockRegistry.TileWashPanSand, Tool: new(ToolKind.Pan, 1f, Panning.Passes, FistDamage)),
        new(ItemIds.WashPanGravel, "wash_pan_gravel", "Waschpfanne mit Kies", BlockRegistry.TileWashPanGravel, Tool: new(ToolKind.Pan, 1f, Panning.Passes, FistDamage)),
        new(ItemIds.RawCrucible, "raw_crucible", "Ungebrannter Tiegel", BlockRegistry.TileRawCrucible),
        new(ItemIds.Crucible, "crucible", "Tiegel", BlockRegistry.TileCrucible),
        new(ItemIds.CrucibleMolten, "crucible_molten", "Tiegel mit Metall", BlockRegistry.TileCrucibleMolten),
        new(ItemIds.SmithPiece0, "copper_work_piece", "Schmiedestück aus Kupfer", BlockRegistry.TileSmithPiece0),
        new((ushort)(ItemIds.SmithPiece0 + 1), "bronze_work_piece", "Schmiedestück aus Bronze", BlockRegistry.TileSmithPiece0 + 1),
        new((ushort)(ItemIds.SmithPiece0 + 2), "iron_work_piece", "Schmiedestück aus Eisen", BlockRegistry.TileSmithPiece0 + 2),
        new((ushort)(ItemIds.SmithPiece0 + 3), "steel_work_piece", "Schmiedestück aus Stahl", BlockRegistry.TileSmithPiece0 + 3),
        new(ItemIds.BronzePlate, "bronze_plate", "Bronzeblech", BlockRegistry.TileBronzePlate),
        new(ItemIds.SteelPlate, "steel_plate", "Stahlblech", BlockRegistry.TileSteelPlate),
        new(ItemIds.DryGrass, "dry_grass", "Trockengras", BlockRegistry.TileDryGrass),
        new(ItemIds.Firewood, "firewood", "Feuerholz", BlockRegistry.TileFirewood),
        new(ItemIds.RawBowl, "raw_bowl", "Ungebrannte Schüssel", BlockRegistry.TileRawBowl),
        new(ItemIds.Bowl, "bowl", "Schüssel", BlockRegistry.TileBowl),
        new(ItemIds.RawCookingPot, "raw_cooking_pot", "Ungebrannter Kochtopf", BlockRegistry.TileRawPot),
        new(ItemIds.CookingPot, "cooking_pot", "Kochtopf", BlockRegistry.TilePot),
        .. Cooking.MealDefs(),
        new(ItemIds.FlaxSeeds, "flax_seeds", "Flachssamen", BlockRegistry.TileFlaxSeeds),
        new(ItemIds.FlaxFibers, "flax_fibers", "Flachsfasern", BlockRegistry.TileFlaxFibers),
        new(ItemIds.FlaxGrain, "flax_grain", "Leinsamen", BlockRegistry.TileFlaxGrain, new FoodInfo(30, FoodGroup.Grain)),
        new(ItemIds.OakSeed, "oak_seed", "Eichensamen", BlockRegistry.TileOakSeed),
        new(ItemIds.Daub, "daub", "Lehmputz", BlockRegistry.TileDaub),
        new(ItemIds.FlintKnifeBone, "flint_knife_bone", "Feuersteinmesser mit Knochengriff", BlockRegistry.TileBoneHandled0 + 0, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Knife, boneHandle: true)),
        new(ItemIds.FlintAxeBone, "flint_axe_bone", "Feuersteinbeil mit Knochenstiel", BlockRegistry.TileBoneHandled0 + 1, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Flint, StoneAgeForm.Axe, boneHandle: true)),
        new((ushort)(ItemIds.StoneHead0 + 0), "stone_blade", "Steinklinge", BlockRegistry.TileStoneHead0 + 0),
        new((ushort)(ItemIds.StoneHead0 + 1), "stone_axe_head", "Beilkopf aus Stein", BlockRegistry.TileStoneHead0 + 1),
        new((ushort)(ItemIds.StoneHead0 + 2), "stone_shovel_head", "Schaufelblatt aus Stein", BlockRegistry.TileStoneHead0 + 2),
        new((ushort)(ItemIds.StoneHead0 + 3), "stone_hoe_head", "Hackenblatt aus Stein", BlockRegistry.TileStoneHead0 + 3),
        new((ushort)(ItemIds.StoneHead0 + 4), "stone_spear_head", "Speerspitze aus Stein", BlockRegistry.TileStoneHead0 + 4),
        new(ItemIds.StoneKnife, "stone_knife", "Steinmesser", BlockRegistry.TileStoneKnife, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Knife)),
        new(ItemIds.StoneAxe, "stone_axe", "Steinbeil", BlockRegistry.TileStoneAxe, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Axe)),
        new(ItemIds.StoneShovel, "stone_shovel", "Steinschaufel", BlockRegistry.TileStoneShovel, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Shovel)),
        new(ItemIds.StoneHoe, "stone_hoe", "Steinhacke", BlockRegistry.TileStoneHoe, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Hoe)),
        new(ItemIds.StoneSpear, "stone_spear", "Steinspeer", BlockRegistry.TileStoneSpear, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Spear)),
        new(ItemIds.StoneKnifeBone, "stone_knife_bone", "Steinmesser mit Knochengriff", BlockRegistry.TileBoneHandled0 + 2, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Knife, boneHandle: true)),
        new(ItemIds.StoneAxeBone, "stone_axe_bone", "Steinbeil mit Knochenstiel", BlockRegistry.TileBoneHandled0 + 3, Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Stone, StoneAgeForm.Axe, boneHandle: true)),
        new(ItemIds.CarrotSeeds, "carrot_seeds", "Möhrensamen", BlockRegistry.TileCarrotSeeds),
        new(ItemIds.FertileEgg, "fertile_egg", "Befruchtetes Ei", BlockRegistry.TileFertileEgg),
        new(ItemIds.Linen, "linen", "Leinen", BlockRegistry.TileLinen),
        new(ItemIds.Sail, "sail", "Segel", BlockRegistry.TileSailItem),
        new(ItemIds.LargeSail, "large_sail", "Großes Segel", BlockRegistry.TileLargeSailItem),
        new(ItemIds.Lime, "lime", "Kalk", BlockRegistry.TileLime),
        new(ItemIds.CalcinedFlint, "calcined_flint", "Gebrannter Feuerstein", BlockRegistry.TileCalcinedFlint),
        new(ItemIds.FlintPowder, "flint_powder", "Feuersteinmehl", BlockRegistry.TileFlintPowder),
        new(ItemIds.FireClay, "fire_clay", "Feuerton", BlockRegistry.TileFireClay),
        new(ItemIds.RawFireBrick, "raw_fire_brick", "Ungebrannter Feuerziegel", BlockRegistry.TileRawFireBrick),
        new(ItemIds.FireBrick, "fire_brick", "Feuerziegel", BlockRegistry.TileFireBrick),
        new(ItemIds.Onion, "onion", "Zwiebel", BlockRegistry.TileOnionItem, new FoodInfo(100, FoodGroup.Vegetable)),
        new(ItemIds.OnionSeeds, "onion_seeds", "Zwiebelsamen", BlockRegistry.TileOnionSeeds),
        new(ItemIds.Turnip, "turnip", "Rübe", BlockRegistry.TileTurnipItem, new FoodInfo(100, FoodGroup.Vegetable)),
        new(ItemIds.TurnipSeeds, "turnip_seeds", "Rübensamen", BlockRegistry.TileTurnipSeeds),
        new(ItemIds.Rye, "rye", "Roggenkörner", BlockRegistry.TileRyeItem, new FoodInfo(60, FoodGroup.Grain)),
        new(ItemIds.RyeSeeds, "rye_seeds", "Roggensamen", BlockRegistry.TileRyeSeeds),
        .. Metals.ScytheDefs(),
        // Kleidung (Vintage Story: Pelzmantel 3 °C, Fellstiefel 2 °C, Leinentunika 2 °C; Mütze und Hose vorläufig)
        new(ItemIds.FurHat, "fur_hat", "Fellmütze", BlockRegistry.TileFurHat, Armor: new(ArmorPiece.Helmet, 0, 400, Warmth: 5)),
        new(ItemIds.FurCoat, "fur_coat", "Pelzmantel", BlockRegistry.TileFurCoat, Armor: new(ArmorPiece.Chest, 0, 400, Warmth: 16)),
        new(ItemIds.FurLeggings, "fur_leggings", "Fellhose", BlockRegistry.TileFurLeggings, Armor: new(ArmorPiece.Legs, 0, 400, Warmth: 8)),
        new(ItemIds.FurBoots, "fur_boots", "Fellstiefel", BlockRegistry.TileFurBoots, Armor: new(ArmorPiece.Boots, 0, 400, Warmth: 5)),
        new(ItemIds.LinenShirt, "linen_shirt", "Leinenhemd", BlockRegistry.TileLinenShirt, Armor: new(ArmorPiece.Chest, 0, 300, Warmth: 4, Cooling: 2)),
        // je Körperstelle: Gras ist am schwächsten und billigsten, Leinen liegt in der Mitte, Fell wärmt am meisten (vorläufig)
        new(ItemIds.StrawHat, "straw_hat", "Strohhut", BlockRegistry.TileStrawHat, Armor: new(ArmorPiece.Helmet, 0, 100, Warmth: 1, Cooling: 8)),
        new(ItemIds.LinenHood, "linen_hood", "Leinenkapuze", BlockRegistry.TileLinenHood, Armor: new(ArmorPiece.Helmet, 0, 300, Warmth: 2, Cooling: 3)),
        new(ItemIds.GrassCape, "grass_cape", "Grasumhang", BlockRegistry.TileGrassCape, Armor: new(ArmorPiece.Chest, 0, 100, Warmth: 3, Cooling: 1)),
        new(ItemIds.FurVest, "fur_vest", "Fellweste", BlockRegistry.TileFurVest, Armor: new(ArmorPiece.Chest, 0, 400, Warmth: 10)),
        new(ItemIds.GrassSkirt, "grass_skirt", "Grasrock", BlockRegistry.TileGrassSkirt, Armor: new(ArmorPiece.Legs, 0, 100, Warmth: 2, Cooling: 2)),
        new(ItemIds.LinenTrousers, "linen_trousers", "Leinenhose", BlockRegistry.TileLinenTrousers, Armor: new(ArmorPiece.Legs, 0, 300, Warmth: 4, Cooling: 1)),
        new(ItemIds.GrassSandals, "grass_sandals", "Bastsandalen", BlockRegistry.TileGrassSandals, Armor: new(ArmorPiece.Boots, 0, 100, Warmth: 1, Cooling: 1)),
        new(ItemIds.LinenShoes, "linen_shoes", "Leinenschuhe", BlockRegistry.TileLinenShoes, Armor: new(ArmorPiece.Boots, 0, 300, Warmth: 2)),
        // Vintage-Treue 7, Teil 1 (Vintage Story: Kohl 300 Gemüse, Pastinake 100, Sojabohne 150 Eiweiß nur gekocht, Erdnuss 160 Eiweiß,
        // Amaranth und Sonnenblume 60 Getreide)
        new(ItemIds.Cabbage, "cabbage", "Kohlkopf", BlockRegistry.TileCabbageItem, new FoodInfo(300, FoodGroup.Vegetable)),
        new(ItemIds.CabbageSeeds, "cabbage_seeds", "Kohlsamen", BlockRegistry.TileCabbageSeeds),
        new(ItemIds.Parsnip, "parsnip", "Pastinake", BlockRegistry.TileParsnipItem, new FoodInfo(100, FoodGroup.Vegetable)),
        new(ItemIds.ParsnipSeeds, "parsnip_seeds", "Pastinakensamen", BlockRegistry.TileParsnipSeeds),
        new(ItemIds.Soybean, "soybean", "Sojabohnen", BlockRegistry.TileSoybeanItem),
        new(ItemIds.SoybeanSeeds, "soybean_seeds", "Sojasaat", BlockRegistry.TileSoybeanSeeds),
        new(ItemIds.Peanut, "peanut", "Erdnüsse", BlockRegistry.TilePeanutItem, new FoodInfo(160, FoodGroup.Protein)),
        new(ItemIds.PeanutSeeds, "peanut_seeds", "Erdnusssaat", BlockRegistry.TilePeanutSeeds),
        new(ItemIds.Amaranth, "amaranth", "Amaranthkörner", BlockRegistry.TileAmaranthItem, new FoodInfo(60, FoodGroup.Grain)),
        new(ItemIds.AmaranthSeeds, "amaranth_seeds", "Amaranthsamen", BlockRegistry.TileAmaranthSeeds),
        new(ItemIds.Sunflower, "sunflower", "Sonnenblumenkerne", BlockRegistry.TileSunflowerItem, new FoodInfo(60, FoodGroup.Grain)),
        new(ItemIds.SunflowerSeeds, "sunflower_seeds", "Sonnenblumensaat", BlockRegistry.TileSunflowerSeeds),
        new(ItemIds.RawOilLamp, "raw_oil_lamp", "Ungebrannte Öllampe", BlockRegistry.TileRawOilLamp),
        new(ItemIds.OilLampEmpty, "oil_lamp_empty", "Leere Öllampe", BlockRegistry.TileOilLampEmpty),
        new(ItemIds.Bucket, "bucket", "Holzeimer", BlockRegistry.TileBucket),
        new(ItemIds.BucketWater, "bucket_water", "Eimer mit Wasser", BlockRegistry.TileBucketWater),
        new(ItemIds.BucketSlakedLime, "bucket_slaked_lime", "Eimer mit Löschkalk", BlockRegistry.TileBucketLime),
        new(ItemIds.WaterLiquid, "water_liquid", "Wasser (Liter)", BlockRegistry.TileWaterLiquid),
        new(ItemIds.SlakedLime, "slaked_lime", "Löschkalk (Liter)", BlockRegistry.TileSlakedLime),
        new(ItemIds.BlisterSteel, "blister_steel", "Blasenstahl", BlockRegistry.TileBlisterSteel),
        .. Tongs.Defs(),
        new(ItemIds.RawAnvilMold, "raw_mold_anvil", "Ungebrannte Gussform (Amboss)", BlockRegistry.TileRawAnvilMold),
        new(ItemIds.AnvilMold, "mold_anvil", "Gussform (Amboss)", BlockRegistry.TileAnvilMold),
        new(ItemIds.Coke, "coke", "Koks", BlockRegistry.TileCoke),
        new(ItemIds.PigIron, "pig_iron", "Roheisen", BlockRegistry.TilePigIron),
        new(ItemIds.Slag, "slag", "Schlacke", BlockRegistry.TileSlag),
        new(ItemIds.CastIronGear, "cast_iron_gear", "Gusseisenzahnrad", BlockRegistry.TileCastGear),
        new(ItemIds.CastIronPipe, "cast_iron_pipe", "Gusseisenrohr", BlockRegistry.TileCastPipe),
        new(ItemIds.RawPotMold, "raw_mold_pot", "Ungebrannte Gussform (Topf)", BlockRegistry.TileRawPotMold),
        new(ItemIds.PotMold, "mold_pot", "Gussform (Topf)", BlockRegistry.TilePotMold),
        new(ItemIds.RawGearMold, "raw_mold_gear", "Ungebrannte Gussform (Zahnrad)", BlockRegistry.TileRawGearMold),
        new(ItemIds.GearMold, "mold_gear", "Gussform (Zahnrad)", BlockRegistry.TileGearMold),
        new(ItemIds.RawPipeMold, "raw_mold_pipe", "Ungebrannte Gussform (Rohr)", BlockRegistry.TileRawPipeMold),
        new(ItemIds.PipeMold, "mold_pipe", "Gussform (Rohr)", BlockRegistry.TilePipeMold),
        .. Chisels.Defs(),
        new(ItemIds.BambooStakes, "bamboo_stakes", "Bambusstangen", BlockRegistry.TileBambooStakes), // Vintage-Treue 8, Teil 1
        new(ItemIds.MilkLiquid, "milk_liquid", "Milch (Liter)", BlockRegistry.TileMilkLiquid), // Vintage-Treue 8, Teil 2
        new(ItemIds.BucketMilk, "bucket_milk", "Eimer mit Milch", BlockRegistry.TileBucketMilk),
        // Vintage-Treue 8, Teil 3 (Vintage Story 1.22: Reis 75 Getreide, geschälter Maniok 100 Gemüse, Ananasscheibe 80 Obst,
        // Kürbisstück 140 Gemüse, Fenchel 50 Gemüse; roher und eingeweichter Maniok, ganze Ananas, ganzer Kürbis und Süßholz isst man nicht)
        new(ItemIds.Rice, "rice", "Reis", BlockRegistry.TileRiceItem, new FoodInfo(75, FoodGroup.Grain)),
        new(ItemIds.RiceSeeds, "rice_seeds", "Reissaat", BlockRegistry.TileRiceSeeds),
        new(ItemIds.CassavaRaw, "cassava_raw", "Roher Maniok", BlockRegistry.TileCassavaItem),
        new(ItemIds.CassavaSoaked, "cassava_soaked", "Eingeweichter Maniok", BlockRegistry.TileCassavaSoaked),
        new(ItemIds.Cassava, "cassava", "Geschälter Maniok", BlockRegistry.TileCassavaPeeled, new FoodInfo(100, FoodGroup.Vegetable)),
        new(ItemIds.CassavaSeeds, "cassava_seeds", "Maniokstecklinge", BlockRegistry.TileCassavaSeeds),
        new(ItemIds.Pineapple, "pineapple", "Ananas", BlockRegistry.TilePineappleItem),
        new(ItemIds.PineappleSlice, "pineapple_slice", "Ananasscheibe", BlockRegistry.TilePineappleSlice, new FoodInfo(80, FoodGroup.Fruit)),
        new(ItemIds.PineappleSeeds, "pineapple_seeds", "Ananaskrone", BlockRegistry.TilePineappleSeeds),
        new(ItemIds.Pumpkin, "pumpkin", "Kürbis", BlockRegistry.TilePumpkinItem),
        new(ItemIds.PumpkinSlice, "pumpkin_slice", "Kürbisstück", BlockRegistry.TilePumpkinSlice, new FoodInfo(140, FoodGroup.Vegetable)),
        new(ItemIds.PumpkinSeeds, "pumpkin_seeds", "Kürbiskerne", BlockRegistry.TilePumpkinSeeds),
        new(ItemIds.Fennel, "fennel", "Fenchel", BlockRegistry.TileFennelItem, new FoodInfo(50, FoodGroup.Vegetable)),
        new(ItemIds.FennelSeeds, "fennel_seeds", "Fenchelsamen", BlockRegistry.TileFennelSeeds),
        new(ItemIds.Licorice, "licorice", "Süßholz", BlockRegistry.TileLicoriceItem),
        new(ItemIds.LicoriceSeeds, "licorice_seeds", "Süßholzsamen", BlockRegistry.TileLicoriceSeeds),
        new(ItemIds.RedClayBall, "red_clay_ball", "Roter Tonklumpen", BlockRegistry.TileRedClayBall),
        new(ItemIds.Quartz, "quartz", "Quarz", BlockRegistry.TileQuartz),
        new(ItemIds.GoldNugget, "gold_nugget", "Goldnugget", BlockRegistry.TileGoldNugget),
        .. CrystalOres.Defs(),
        // Koch-Plan, Schritt 1
        new(ItemIds.Quark, "quark", "Quark", BlockRegistry.TileQuark, new FoodInfo(Dairy.QuarkSatiety, FoodGroup.Dairy)),
        new(ItemIds.CheeseYoung, "young_cheese", "Frischer Käse", BlockRegistry.TileCheeseYoung),
        new(ItemIds.Cheese, "cheese", "Käse", BlockRegistry.TileCheese, new FoodInfo(Dairy.CheeseSatiety, FoodGroup.Dairy)),
        // Koch-Plan, Schritt 2
        new(ItemIds.Loaf, "loaf", "Dinkelbrot", BlockRegistry.TileLoaf, new FoodInfo(Baking.LoafSatiety, FoodGroup.Grain)),
        new(ItemIds.BreadSlice, "bread_slice", "Brotscheibe", BlockRegistry.TileBreadSlice, new FoodInfo(Baking.SliceSatiety, FoodGroup.Grain)),
        // Koch-Plan, Schritt 3: die Sättigung hier ist nur das Brot, was drauf ist, steht im Stück selbst
        new(ItemIds.Sandwich, "sandwich", "Sandwich", BlockRegistry.TileSandwich, new FoodInfo(2 * Baking.SliceSatiety, FoodGroup.Grain)),
        new(ItemIds.OpenBread, "open_bread", "Belegtes Brot", BlockRegistry.TileOpenBread, new FoodInfo(Baking.SliceSatiety, FoodGroup.Grain)),
        // Koch-Plan, Schritt 4: essbar sind nur die Stücke; was sie bringen, hängt an der Füllung im Stück selbst
        new(ItemIds.RawPie, "raw_pie", "Rohe Pastete", BlockRegistry.TileRawPie),
        new(ItemIds.Pie, "pie", "Pastete", BlockRegistry.TilePie),
        new(ItemIds.PieSlice, "pie_slice", "Stück Pastete", BlockRegistry.TilePieSlice,
            new FoodInfo(Pies.BaseDough * Pies.DoughSatiety / Pies.Pieces, FoodGroup.Grain)),
        new(ItemIds.RawCake, "raw_cake", "Roher Rührkuchen", BlockRegistry.TileRawCake),
        new(ItemIds.Cake, "cake", "Rührkuchen", BlockRegistry.TileCake),
        new(ItemIds.CakeSlice, "cake_slice", "Stück Rührkuchen", BlockRegistry.TileCakeSlice, new FoodInfo(240, FoodGroup.Grain)),
        new(ItemIds.Grapes, "grapes", "Trauben", BlockRegistry.TileGrapes, new FoodInfo(80, FoodGroup.Fruit)),
        new(ItemIds.RawCup, "raw_cup", "Ungebrannter Becher", BlockRegistry.TileRawCup),
        new(ItemIds.Cup, "cup", "Tonbecher", BlockRegistry.TileCup),
        new(ItemIds.GrapeJuiceLiquid, "grape_juice_liquid", "Traubensaft (Liter)", BlockRegistry.TileJuice0),
        new(ItemIds.BerryJuiceLiquid, "berry_juice_liquid", "Beerensaft (Liter)", BlockRegistry.TileJuice0 + 1),
        new(ItemIds.PineappleJuiceLiquid, "pineapple_juice_liquid", "Ananassaft (Liter)", BlockRegistry.TileJuice0 + 2),
        new(ItemIds.BucketGrapeJuice, "bucket_grape_juice", "Eimer mit Traubensaft", BlockRegistry.TileBucketJuice0),
        new(ItemIds.BucketBerryJuice, "bucket_berry_juice", "Eimer mit Beerensaft", BlockRegistry.TileBucketJuice0 + 1),
        new(ItemIds.BucketPineappleJuice, "bucket_pineapple_juice", "Eimer mit Ananassaft", BlockRegistry.TileBucketJuice0 + 2),
        new(ItemIds.CupGrapeJuice, "cup_grape_juice", "Becher Traubensaft", BlockRegistry.TileCupJuice0, new FoodInfo(Drinks.CupSatiety, FoodGroup.Fruit)),
        new(ItemIds.CupBerryJuice, "cup_berry_juice", "Becher Beerensaft", BlockRegistry.TileCupJuice0 + 1, new FoodInfo(Drinks.CupSatiety, FoodGroup.Fruit)),
        new(ItemIds.CupPineappleJuice, "cup_pineapple_juice", "Becher Ananassaft", BlockRegistry.TileCupJuice0 + 2, new FoodInfo(Drinks.CupSatiety, FoodGroup.Fruit)),
        new(ItemIds.GrapeWineLiquid, "grape_wine_liquid", "Traubenwein (Liter)", BlockRegistry.TileWine0),
        new(ItemIds.BerryWineLiquid, "berry_wine_liquid", "Beerenwein (Liter)", BlockRegistry.TileWine0 + 1),
        new(ItemIds.PineappleWineLiquid, "pineapple_wine_liquid", "Ananaswein (Liter)", BlockRegistry.TileWine0 + 2),
        new(ItemIds.BucketGrapeWine, "bucket_grape_wine", "Eimer mit Traubenwein", BlockRegistry.TileBucketWine0),
        new(ItemIds.BucketBerryWine, "bucket_berry_wine", "Eimer mit Beerenwein", BlockRegistry.TileBucketWine0 + 1),
        new(ItemIds.BucketPineappleWine, "bucket_pineapple_wine", "Eimer mit Ananaswein", BlockRegistry.TileBucketWine0 + 2),
        new(ItemIds.CupGrapeWine, "cup_grape_wine", "Becher Traubenwein", BlockRegistry.TileCupWine0, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit)),
        new(ItemIds.CupBerryWine, "cup_berry_wine", "Becher Beerenwein", BlockRegistry.TileCupWine0 + 1, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit)),
        new(ItemIds.CupPineappleWine, "cup_pineapple_wine", "Becher Ananaswein", BlockRegistry.TileCupWine0 + 2, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit)),
        new(ItemIds.SoakedGrain, "soaked_grain", "Keimkorn", BlockRegistry.TileSoakedGrain),
        new(ItemIds.Malt, "malt", "Malz", BlockRegistry.TileMalt),
        new(ItemIds.WortLiquid, "wort_liquid", "Würze (Liter)", BlockRegistry.TileBrew0),
        new(ItemIds.BeerLiquid, "beer_liquid", "Bier (Liter)", BlockRegistry.TileBrew0 + 1),
        new(ItemIds.BucketWort, "bucket_wort", "Eimer mit Würze", BlockRegistry.TileBucketBrew0),
        new(ItemIds.BucketBeer, "bucket_beer", "Eimer mit Bier", BlockRegistry.TileBucketBrew0 + 1),
        new(ItemIds.CupBeer, "cup_beer", "Becher Bier", BlockRegistry.TileCupBeer, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Grain)),
        new(ItemIds.VodkaLiquid, "vodka_liquid", "Wodka (Liter)", BlockRegistry.TileBrew0 + 2),
        new(ItemIds.BucketVodka, "bucket_vodka", "Eimer mit Wodka", BlockRegistry.TileBucketBrew0 + 2),
        new(ItemIds.CupVodka, "cup_vodka", "Becher Wodka", BlockRegistry.TileCupVodka, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Grain)),
        new(ItemIds.Honeycomb, "honeycomb", "Honigwabe", BlockRegistry.TileHoneycomb, new FoodInfo(Honey.CombSatiety, FoodGroup.Fruit)), // Sorten: Honey.cs
        new(ItemIds.Beeswax, "beeswax", "Bienenwachs", BlockRegistry.TileBeeswax),
        new(ItemIds.HoneyLiquid, "honey_liquid", "Honig (Liter)", BlockRegistry.TileBrew0 + 3),
        new(ItemIds.BucketHoney, "bucket_honey", "Eimer mit Honig", BlockRegistry.TileBucketBrew0 + 3),
        new(ItemIds.MeadLiquid, "mead_liquid", "Met (Liter)", BlockRegistry.TileBrew0 + 4),
        new(ItemIds.BucketMead, "bucket_mead", "Eimer mit Met", BlockRegistry.TileBucketBrew0 + 4),
        new(ItemIds.CupMead, "cup_mead", "Becher Met", BlockRegistry.TileCupMead, new FoodInfo(Drinks.FermentedSatiety, FoodGroup.Fruit)),
        // Jagd: Pfeilspitzen (geklopft), Pfeile und der einfache Bogen
        new(ItemIds.FlintArrowhead, "flint_arrowhead", "Pfeilspitze aus Feuerstein", BlockRegistry.TileFlintArrowhead),
        new(ItemIds.StoneArrowhead, "stone_arrowhead", "Pfeilspitze aus Stein", BlockRegistry.TileStoneArrowhead),
        new(ItemIds.FlintArrow, "flint_arrow", "Pfeil mit Feuersteinspitze", BlockRegistry.TileFlintArrow),
        new(ItemIds.StoneArrow, "stone_arrow", "Pfeil mit Steinspitze", BlockRegistry.TileStoneArrow),
        new(ItemIds.SimpleBow, "simple_bow", "Einfacher Bogen", BlockRegistry.TileBow, Tool: new(ToolKind.Bow, 1f, 180, FistDamage)),
        .. Hunting.Defs(),
        .. ToolForms.Defs(),
        .. ToolForms.WarDefs(),
        .. Shields.Defs(),
        new(ItemIds.BandLink, "band_link", "Bandverbinder", BlockRegistry.TileBandLinkIcon),
        .. ToolMaterials.AddedDefs(),
        .. StoneAgeMaterials.AddedDefs(),
        .. ArmorParts.Defs(),
        .. Tanning.Defs(),
        .. Healing.Defs(),
        .. ElectricItems.Defs(),
        .. GlazingItems.Defs(),
        .. ChipsItems.Defs(),
        .. ControlsItems.Defs(),
        .. EstateItems.Defs(),
        .. CellsItems.Defs(),
        .. OutfitItems.Defs(),
        .. BoatItems.Defs(),
        .. AnglingItems.Defs(),
        .. FishItems.Defs(),
        .. HarborItems.Defs(),
        .. WorksItems.Defs(),
        .. ProspectItems.Defs(),
        .. DraftItems.Defs(),
        .. LarderItems.Defs(),
        .. MealItems.Defs(),
        .. MonsterItems.Defs(),
        .. MasonryItems.Defs(),
        .. DyeItems.Defs(),
        .. RoofingItems.Defs(),
        .. DecorItems.Defs(),
        .. FurnitureItems.Defs(),
        .. ShelfItems.Defs(),
        .. RollingItems.Defs(),
        .. SteamItems.Defs(),
        .. RailItems.Defs(),
        .. PeatItems.Defs(),
        .. TreeSeedItems.Defs(),
        .. MineralItems.Defs(),
        .. StainlessItems.Defs(),
        .. IceItems.Defs(),
        .. WaterlifeItems.Defs(),
        .. EarthItems.Defs(),
        .. GunItems.Defs(),
        .. MachiningItems.Defs(),
        .. HiveItems.Defs(),
        .. ApiaryItems.Defs(),
        .. BagItems.Defs(),
        .. Boards.Defs(),
        .. Nails.Defs(),
        .. StuffItems.Defs(),
        .. BerryItems.Defs(),
        .. SpawnItems.Defs(),
    ]);

    /// <summary>Nach Kennung geordnet: die Blöcke der Materialien dürfen zwischen anderen Gegenständen liegen.</summary>
    private static ItemDef[] ById(ItemDef[] items)
    {
        Array.Sort(items, (a, b) => a.Id.CompareTo(b.Id));
        return items;
    }

    /// <summary>
    /// Alte Spielstände: Was es nicht mehr gibt, wird beim Laden umgewandelt. Die Feuerstein-Spitzhacke (seit dem Umbau, Schritt 1)
    /// wird zu einem Feuerstein.
    /// </summary>
    public static ItemStack Upgrade(ItemStack s) =>
        s.Id == ItemIds.FlintPickaxe ? new ItemStack(ItemIds.Flint, s.Count)
        : ArmorRules.IsOldMetalBoots(s.Id) ? ArmorRules.OldBootsRefund(s.Id) // Vintage-Treue 8, Teil 5: keine Metallstiefel mehr
        : s with { Id = World.Stoves.UpgradeItem(s.Id) }; // Kochherde: die Leiter hat nur noch fünf Stufen

    /// <summary>Geklopftes Teil aus Feuerstein.</summary>
    public static ushort Head(FlintHead h) => (ushort)(ItemIds.FlintHead0 + (int)h);

    /// <summary>Geklopftes Teil aus Stein (Vintage-Treue 2: aus Steinbrocken, schwächer als Feuerstein).</summary>
    public static ushort StoneHead(FlintHead h) => (ushort)(ItemIds.StoneHead0 + (int)h);

    /// <summary>
    /// Die Liste an ihrer Kennung (ab <see cref="ItemIds.FirstItem"/>). Die Kennungen folgen lückenlos aufeinander, bis zu den Blöcken neuer
    /// Werkzeugmaterialien (<see cref="ItemIds.MaterialsFrom"/>); von dort an dürfen Nummern ausgelassen werden.
    /// </summary>
    private static readonly ItemDef?[] ByNumber = Number(Items);

    private static ItemDef?[] Number(ItemDef[] items)
    {
        var table = new ItemDef?[items[^1].Id - ItemIds.FirstItem + 1];
        int next = ItemIds.FirstItem;
        foreach (var d in items)
        {
            if (d.Id != next && !(d.Id >= ItemIds.MaterialsFrom && d.Id > next)) // ab den Werkzeugmaterialien dürfen Lücken bleiben
                throw new InvalidOperationException($"Gegenstand {d.Key} hat Kennung {d.Id}, erwartet {next}");
            table[d.Id - ItemIds.FirstItem] = d;
            next = d.Id + 1;
        }
        if (next > BlockIds.ExtraFrom) throw new InvalidOperationException("Gegenstände reichen in die zweite Reihe der Blöcke");
        return table;
    }

    // nach Kennung; in der Lücke vor der zweiten Reihe der Blöcke steht nichts
    private static readonly ItemDef?[] BlockItems = Enumerable.Range(0, BlockRegistry.Count)
        .Select(i => BlockRegistry.Exists((ushort)i) ? BlockRegistry.Get((ushort)i) : null)
        .Select(b => b is null ? null : new ItemDef(b.Id, b.Key, b.Name, b.ItemTile, StuffItems.FoodOf(b.Id)))
        .ToArray();

    // Zweite Gegenstandsreihe (ItemIds.SecondRowFrom): die Gegenstände der Inhaltspakete, nach Kennung; Lücken sind überall erlaubt
    private static ItemDef[] ContentItems = [.. ContentPacks.ItemsOf(ContentPacks.All, TakenKeys()), .. CoreSecondRow()];
    private static ItemDef?[] ContentByNumber = NumberContent(ContentItems);

    private static IEnumerable<string> TakenKeys() => BlockItems.OfType<ItemDef>().Concat(Items).Select(d => d.Key);

    /// <summary>Was der Kern selbst in der zweiten Reihe hat (24300–24599, weitere Baustoffe 25000–25009, Natur 25600–25699, Garderobe 26200–26899, Auflagen 26900–27099, Wiese 27600–27899, Metall 28800–29099, trockenes Holz 29600–29609, Kandare 29610–29649, dazu Content/Late, Beute der Monster 29800–29879).</summary>
    private static IEnumerable<ItemDef> CoreSecondRow() => [.. FieldItems.Defs(), .. FareItems.Defs(), .. Breads.Defs(), .. ToolMaterials.SecondRowDefs(), .. Content.ToolHeads.CoreDefs(), .. MoreBlocks.Items(), .. NatureItems.Defs(), .. Content.Wardrobe.Defs(), .. OverlayItems.Defs(), .. MeadowItems.Defs(), .. MetalItems.Defs(), .. DeadWoodItems.Defs(), .. Content.Riding.Curbs.Defs(), .. Content.LateItems.Defs(), .. MonsterLoot.Defs()];

    private static ItemDef?[] NumberContent(ItemDef[] items)
    {
        var table = new ItemDef?[ItemIds.SecondRowEnd - ItemIds.SecondRowFrom];
        foreach (var d in items) table[d.Id - ItemIds.SecondRowFrom] = d;
        return table;
    }

    /// <summary>
    /// Nur für Tests: setzt in die zweite Reihe vorübergehend die Gegenstände dieser Pakete. Was schon gesammelt ist (Katalog, Stapelgrößen, Lexikon), kennt sie nicht.
    /// </summary>
    public static IDisposable UseContentItemsForTest(params ContentPack[] packs)
    {
        _ = CraftBook.All.Count; // das Rezeptbuch liest die echten Gegenstände: es muss vor dem Tausch gebaut sein
        var (items, numbers) = (ContentItems, ContentByNumber);
        ContentItems = [.. ContentPacks.ItemsOf(packs, TakenKeys()), .. CoreSecondRow()];
        ContentByNumber = NumberContent(ContentItems);
        return new ContentPacks.Undo(() => (ContentItems, ContentByNumber) = (items, numbers));
    }

    /// <summary>Liegt die Kennung in der zweiten Gegenstandsreihe (Inhaltspakete)?</summary>
    public static bool IsSecondRow(ushort id) => id is >= ItemIds.SecondRowFrom and < ItemIds.SecondRowEnd;

    /// <summary>Ist die Kennung die eines Blocks und keine eines Gegenstands? Gegenstände liegen in 1000–3999 und in der zweiten Reihe.</summary>
    public static bool IsBlockId(ushort id) => id < ItemIds.FirstItem || id >= BlockIds.ExtraFrom && !IsSecondRow(id);

    /// <summary>Lässt sich ein gespeicherter Stapel dieser Kennung laden: gibt es sie, oder macht <see cref="Upgrade"/> daraus eine?</summary>
    public static bool Known(ushort id) => Exists(id) || World.Stoves.UpgradeItem(id) != id;

    public static bool Exists(ushort id) =>
        IsBlockId(id) ? BlockRegistry.Exists(id) && id != BlockIds.Air
        : IsSecondRow(id) ? ContentByNumber[id - ItemIds.SecondRowFrom] is not null
        : id - ItemIds.FirstItem < ByNumber.Length && ByNumber[id - ItemIds.FirstItem] is not null;

    public static ItemDef Get(ushort id) =>
        IsBlockId(id) ? BlockItems[BlockRegistry.Exists(id) ? id : BlockIds.Stone]!
        : (IsSecondRow(id) ? ContentByNumber[id - ItemIds.SecondRowFrom] : ByNumber[id - ItemIds.FirstItem])
          ?? throw new ArgumentOutOfRangeException(nameof(id), id, "kein Gegenstand mit dieser Kennung");

    public static int MaxStack(ushort id) => Exists(id) ? Get(id).MaxStack : ItemStack.MaxStack;

    /// <summary>Werkzeugwerte des Gegenstands, oder null (Hand, Block, Essen …).</summary>
    public static ToolInfo? Tool(ushort id) => Exists(id) ? Get(id).Tool : null;

    /// <summary>
    /// Was dieses Stück gerade als Werkzeug taugt, oder null: Ein leeres Elektrowerkzeug ist so gut wie die bloße Hand. Wer mit dem
    /// Stück in der Hand abbaut, schlägt oder herstellt, fragt hier und nicht nach der Kennung.
    /// </summary>
    public static ToolInfo? Tool(ItemStack s) => s.IsEmpty || ElectricItems.IsEmpty(s) || Tool(s.Id) is not { } tool ? null : Sharpening.Adjust(Hardening.Adjust(tool, s), s);

    /// <summary>Wie oft dieses Stück neu hält, 0, wenn es sich nicht abnutzt. Gehärtetes hält länger, Sprödes kürzer (<see cref="Hardening"/>).</summary>
    public static int Durability(ItemStack s) => s.IsEmpty || !Exists(s.Id) ? 0
        : Get(s.Id) is { Tool: { } tool } ? Hardening.Adjust(tool, s).Durability : Get(s.Id).Durability;

    /// <summary>Rüstungswerte des Gegenstands, oder null.</summary>
    public static ArmorInfo? Armor(ushort id) => Exists(id) ? Get(id).Armor : null;

    public static ShieldInfo? Shield(ushort id) => Exists(id) ? Get(id).Shield : null;

    /// <summary>Alles, was man im Inventar haben kann.</summary>
    public static IEnumerable<ItemDef> All =>
        BlockItems.OfType<ItemDef>().Where(d => d.Id != BlockIds.Air && BlockRegistry.Get(d.Id).Render != RenderKind.Invisible).Concat(Items).Concat(ContentItems);

    /// <summary>Sucht nach Kennwort oder Name (auch Anfang des Namens), etwa „fackel“ oder „beeren“, zuletzt nach dem englischen („copper_pickaxe“).</summary>
    public static ItemDef? Find(string name, bool english = false)
    {
        string n = name.ToLowerInvariant();
        var all = All.ToList();
        return all.FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) // vor dem Kennwort: „shiitake“ meint den Pilz, der hier so heißt
               ?? (english ? all.FirstOrDefault(d => Mushrooms.Is(d.Id) && English(d).Equals(n, StringComparison.OrdinalIgnoreCase)) : null) // auf Englisch genauso
               ?? all.FirstOrDefault(d => d.Key == n)
               ?? all.FirstOrDefault(d => d.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) || d.Key.StartsWith(n, StringComparison.Ordinal))
               ?? all.FirstOrDefault(d => English(d).Equals(n, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(d => English(d).StartsWith(n, StringComparison.OrdinalIgnoreCase));

        static string English(ItemDef d) => Language.Phrasebook.English.Say(d.Name).Replace(' ', '_');
    }

    /// <summary>Name mit Zustand, etwa „Feuersteinbeil (41/60)“ oder „Beeren (+80 Sättigung, Obst, noch 2 Tage frisch)“.</summary>
    /// <param name="nowMinutes">Spielzeit in Minuten seit Weltbeginn, für die Frische; null = ohne Frische.</param>
    public static string Describe(ItemStack s, double? nowMinutes = null) => s.IsEmpty || !Exists(s.Id) ? "" : Content.Wardrobe.Named(s, Clays.Named(s, DescribePlain(s, nowMinutes))); // Töpferware mit ihrer Tonfarbe, Leinenkleider gefärbt

    private static string DescribePlain(ItemStack s, double? nowMinutes)
    {
        if (Content.Canning.Describe(s, nowMinutes) is { } canned) return canned; // Paket Preserves: Inhalt, Zustand, Restzeit
        if (Stowage.Describe(s, nowMinutes) is { } kept) return kept; // Paket Chests: Inhalt des Krugs, Schild der Kiste
        if (Content.Bottles.Describe(s, nowMinutes) is { } bottle) return bottle; // Paket Pipeline
        if (WaterCans.Describe(s) is { } can) return can; // Paket Water: was noch in der Gießkanne ist
        if (Content.KilnLines.Describe(s) is { } glass) return glass; // Paket Kiln: Pfeife mit ihrem Stück, farbiges Glas
        if (Bowyer.Describe(s, nowMinutes) is { } traits) return traits; // Holzart und Sehne vorn
        var def = Get(s.Id);
        if (s.Id == ItemIds.CrucibleMolten) return Casting.Describe(s);
        if (World.Larder.IsSeaWater(s)) return "Eimer mit Meerwasser";
        if (s.Id == Content.SteelIds.FullLadle) return $"{def.Name} ({Content.Ladle.Units(s)} Barren, {(Content.Ladle.Frozen(s) ? "erstarrt" : Heat.Text(Heat.Of(s)))})";
        if (Heat.CarriesHeat(s.Id) && !Hardening.HoldsHeat(s.Id) && s.Data > 0) return $"{def.Name} ({Heat.Text(Heat.Of(s))})";
        string fresh = nowMinutes is { } now && Farming.IsPerishable(s.Id) ? Farming.FreshnessText(s, now) : "";
        if (Entities.Combat.Describe(def, s) is { } fighting) return fighting; // Waffen und Geschosse mit Schaden und Durchdringung
        if (def.Tool is null && Hardening.HoldsHeat(s.Id)) // Köpfe und Klingen: Härtung und Hitze
            return Hardening.HeatNote(s) is { Length: > 0 } note ? $"{Hardening.Named(def.Name, s)} ({note[2..]})" : Hardening.Named(def.Name, s);
        if (Hunting.IsCrossbow(s.Id) && def.Tool is { } bow)
        {
            var (bolt, loaded) = Hunting.Loaded(s);
            string ready = loaded > 0 ? $"geladen: {loaded} × {Get(bolt).Name}" : Muzzle.StageText(s) is { Length: > 0 } half ? half : "ungeladen";
            if (GunState.Spent(s) is > 0 and var spent) ready += $", {spent} leere {(spent == 1 ? "Hülse" : "Hülsen")}";
            return $"{def.Name} ({(ElectricItems.IsPowered(s.Id) ? ElectricItems.ChargeText(s) : WearRules.Text(bow.Durability, s.Data))}, {ready})";
        }
        // Frisch steht dabei, wo es verdirbt (Umschlag, Tee, Salbe); Data ist dann der Verfallszeitpunkt, die Anwendungen zählen nur beim Verbandskasten
        if (def.Heal is { } heal) return $"{def.Name} ({Healing.Describe(heal, s.Data)}{(fresh.Length > 0 ? ", " + fresh : "")})";
        if (ElectricItems.IsPowered(s.Id)) return $"{def.Name} ({ElectricItems.ChargeText(s)})";
        if (s.Id == ItemIds.StorageCell) return $"{def.Name} ({Cells.Describe(s)})";
        if (Bags.Is(s.Id)) return $"{def.Name} ({Bags.Describe(s)})";
        if (s.Id == ItemIds.DrillCore) return $"{def.Name} ({DrillCore.LabelText(s.Data)})";
        if (Magazines.Is(s.Id)) return $"{def.Name} ({Magazines.Text(s)})";
        if (GunParts.WornText(s) is { Length: > 0 } worn) return $"{def.Name} ({worn}, {GunParts.MadeText(s.Id)})";
        if (GunParts.Of(s.Id) is { } fitted) return $"{def.Name} ({(GunWood.Kind(GunWood.Of(s)) is { } tree ? World.Trees.Name(tree) + ", " : "")}{GunParts.MadeText(s.Id)})";
        // Die Stufe steht auch beim angeschauten Block: „Mindestens Kupferspitzhacke (Stufe 2)“
        if (def.Tool is { } t)
            return $"{Hardening.Named(def.Name, s)} ({WearRules.Text(Durability(s), s.Data)}{(t.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel ? $", Stufe {t.Tier}" : "")}{Hardening.HeatNote(s)})";
        if (def.Part is { } p) return $"{def.Name} ({WearRules.Text(p.Durability, s.Data)})";
        if (ArmorParts.IsAssembled(s.Id)) return def.Name;
        if (s.Id == ItemIds.GelPad && s.Data > 0) return $"{def.Name} (zu {System.Math.Min(99, s.Data * 100 / (int)(Outfit.GelHours * 60))} % durchgekühlt)";
        if (def.Armor is { Protection: 0, Cooling: > 0 } k)
            return $"{def.Name} ({Garments.ConditionName(s)} {WearRules.Text(k.Durability, s.Data)}, wärmt um {Garments.WarmthOf(s):0.#} °C, gegen Hitze {Garments.HeatOf(s):0.#} °C)";
        if (def.Armor is { Protection: 0, Warmth: > 0 } c)
            return $"{def.Name} ({Garments.ConditionName(s)} {WearRules.Text(c.Durability, s.Data)}, wärmt um {Garments.WarmthOf(s):0.#} °C)";
        if (def.Armor is { } a) return $"{def.Name} ({WearRules.Text(a.Durability, s.Data)}, Schutz {a.Protection * 100:0} %)";
        if (def.Shield is { } sh) return $"{def.Name} ({WearRules.Text(sh.Durability, s.Data)}, fängt {sh.Flat:0.#} Schaden ab)";
        if (Cooking.IsMeal(s.Id)) return Cooking.DescribeMeal(s, fresh);
        if (Sandwiches.IsBreadFood(s.Id)) return Sandwiches.Describe(s, fresh);
        if (Pies.IsBake(s.Id)) return Pies.Describe(s, fresh);
        if (IceCream.Is(s.Id)) return IceCream.Describe(s, fresh);
        if (Melting.Is(s.Id)) return Melting.Describe(s);
        if (SpawnItems.Describe(s, fresh) is { } spawn) return spawn;
        if (s.Id == ItemIds.IceBucket) return World.IceVessels.Describe(s);
        if (Wrapping.Is(s.Id)) return Wrapping.Describe(s, nowMinutes);
        if (BerryItems.Describe(s, fresh) is { } cutting) return cutting;
        if (HiveItems.Describe(s) is { } hive) return hive;
        if (Metalwork.IsCrudeBellows(s.Id) && s.Extra > 0) return $"{def.Name} ({Blowing.Line(s.Id, s.Extra)})";
        if (Honey.Describe(s) is { } honey) return honey;
        if (World.Fishes.OfItem(s.Id) is not null) return FishItems.Describe(s, fresh);
        if (Content.TrophyIds.IsStuffed(s.Id)) return Content.TrophyIds.Describe(s);
        if (s.Id == ItemIds.CheeseYoung && s.Extra > s.Data) return $"{def.Name} (Schimmel {Content.Forage.ForageRules.Mold(s) * 100:0} %)"; // in der Höhle (Content/Forage)
        if (s.Id == ItemIds.CheeseYoung || s.Id == Content.Forage.ForageIds.WaxedRawCheese) return $"{def.Name} (Reife {Dairy.Ripeness(s) * 100:0} %)";
        if (Drinks.ByCup(s.Id) is { Distilled: true }) return $"{def.Name} (+{def.Food!.Satiety:0} Sättigung)"; // Gebranntes nährt nicht
        if (World.Mushrooms.Of(s.Id) is { } shroom && MushroomItems.Warning(shroom) is { Length: > 0 } warning) return $"{def.Name} ({warning}{(fresh.Length > 0 ? ", " + fresh : "")})";
        if (def.Food is { Satiety: 0 }) return $"{def.Name} (erst garen{(fresh.Length > 0 ? ", " + fresh : "")})";
        if (def.Food is { } f) return $"{def.Name} (+{f.Satiety:0} Sättigung, {FoodGroupNames[(int)f.Group]}{(fresh.Length > 0 ? ", " + fresh : "")})";
        string effect = Nutrients.EffectText(s.Id);
        if (effect.Length > 0) return $"{def.Name} (Acker: {effect})";
        if (OreLumps.Content(s.Id) is { Length: > 0 } content) return def.Name.EndsWith(')') ? $"{def.Name[..^1]}, {content})" : $"{def.Name} ({content})";
        return fresh.Length > 0 ? $"{def.Name} ({fresh})" : def.Name;
    }
}
