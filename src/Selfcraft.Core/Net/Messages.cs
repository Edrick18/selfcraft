using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Eine Nachricht zwischen Server und Spiel.</summary>
public interface IMessage
{
    MessageType Type { get; }
    void Write(BinaryWriter w);
}

public enum MessageType : byte
{
    // Spiel an Server
    Hello = 1,
    Move = 2,
    BreakBlock = 3,
    PlaceBlock = 4,
    SelectSlot = 5,
    ChatSend = 6,
    UseBlock = 7,
    Eat = 8,
    Respawn = 9,
    DropItem = 10,
    Attack = 11,
    ClickSlot = 12,
    FillRecipe = 13,
    CloseInventory = 14,
    UseEntity = 15,
    SpreadSlots = 16,
    InspectSoil = 17,
    Butcher = 18,
    ContainerSetting = 19,
    AnvilHit = 20,
    TerminalClick = 21,
    TerminalStoreAll = 22,
    TerminalPin = 23,
    Pan = 24,
    WorkAction = 25,
    SmithAction = 26,
    Ignite = 27,
    Grind = 28,
    SwapHands = 29,
    AttachToPipe = 30,
    Chisel = 31,
    WakeUp = 32,
    Shoot = 33,
    HealOther = 34, // Heilmittel an einem anderen Spieler anwenden
    Solder = 35, // Lötplatz: den Lötkolben auf die Platine drücken oder abheben
    ControlEdit = 37, // Steuerkasten: eine Stelle der Regel ändern
    // Moderne, Nummern je Gruppe fest: Chips 35–36, Controls 37–38, Estate 39–40, Cells 41–44, Outfit 45–46
    CraftAction = 41, // Denkendes Lager: Aufträge (Net/CraftMessages.cs)
    HandTerminal = 42,
    Scan = 45, // Erzscanner: ein Ping in Blickrichtung
    Headlamp = 46, // Stirnlampe ein- oder ausschalten
    // Boote 47–48, Angeln 49–50 (Net/BoatMessages.cs, Net/AnglingMessages.cs)
    BoatMove = 47, // der Fahrer meldet Lage und Tempo seines Boots
    BoatAct = 48, // aussteigen, Platz wechseln, Segel, Licht, Netz
    Cast = 49, // die Angel auswerfen
    Reel = 50, // anschlagen, einholen, nachgeben, abbrechen
    // Erzsuche, Nummern je Teil fest: Geologenhammer 51–52, Karte und Marker 53–54, Handbohrer 55–56, Waschpfanne 57
    // Bronzezeit, Nummern je Teil fest: Göpel 52, Pflug 57, Salz 58, Rauch 59, Rind 60, Schöpfrad und Pochwerk 61
    QuickMark = 53, // Taste N: Marker auf das Angeschaute setzen
    EditMark = 54, // Marker auf der Karte setzen, ändern, löschen
    DrillTurn = 55, // am Handbohrer drehen, solange die rechte Maustaste gehalten wird
    DrillAct = 56, // Kern vom Handbohrer mitnehmen, Bohrkern in der Hand ansehen
    HammerStrike = 51, // Geologenhammer: eine Probe abschlagen oder den Fels abklopfen
    // Zusammen spielen 60–66 (Net/TogetherMessages.cs)
    StatusAsk = 60, Pong = 61, PlayerListAsk = 62, Gesture = 63, ShareMark = 64, AnswerMark = 65, EditGroupMark = 66,
    EditSign = 70, // Schild beschriften
    WagonAct = 71, // Lorenbahn: aussteigen, fahren, schieben, Fahrhebel, kuppeln (Net/WagonMessages.cs)

    // Fernwaffen 90–94 (Net/GunMessages.cs)
    GunPart = 90, // ein Teil an einer Schusswaffe wechseln oder abnehmen
    Bench = 91, // Waffenbank: Plan wählen, abräumen, arbeiten
    GunAct = 92, // Schusswaffe: laden, anlegen, abdrücken

    // Server an Spiel
    Welcome = 101,
    Reject = 102,
    ChunkData = 103,
    ChunkUnload = 104,
    BlockChanged = 105,
    PlayerJoined = 106,
    PlayerLeft = 107,
    PlayerMoved = 108,
    InventoryUpdate = 109,
    Teleport = 110,
    Time = 111,
    Chat = 112,
    PlayerStats = 113,
    PlayerHurt = 114,
    Death = 115,
    EntitySpawn = 116,
    EntityMoves = 117,
    EntityRemove = 118,
    EntityHurt = 119,
    Knockback = 120,
    Container = 121,
    SoilInfo = 122,
    Terminal = 123,
    WorkState = 124,
    SmithState = 125,
    Display = 126,
    AnvilState = 127,
    PlayerHeld = 128,
    ChiselShape = 129,
    Weather = 130,
    InventoryClosed = 131,
    Sound = 132,
    Sleep = 133,
    PlayerSleep = 134,
    BandLink = 135,
    PlayerWorn = 136,
    ArmorBuild = 137, // Rüstungs-Baukasten: woraus ein zusammengebautes Stück besteht
    EntityStrike = 139, // ein Tier oder Monster holt zum Schlag aus
    Inlay = 140, // Konstruktionsblock: was in ihm steckt
    Wires = 141, // Freileitungen: neu gespannt oder abgenommen, beim Beitreten alle
    WireStart = 142, // Freileitung: das Ende, von dem der Spieler gerade spannt
    SolderState = 143, // was auf einem Lötplatz oder im Lötautomaten liegt
    Gantry = 147, // Ernte-Portal: Stellung und Ziel
    // Moderne, Nummern je Gruppe fest: Chips 143–144, Controls 145–146, Estate 147–149, Cells 150–153, Outfit 154–156
    CraftState = 150, // Denkendes Lager: Aufträge und Fertiger am offenen Lagerfenster
    Craftable = 151,
    OreScan = 154, // Erzscanner: die groben Leuchtpunkte für den Schirm
    EntityMark = 155, // ein Tier schläft oder hängt an Seil oder Leine
    // Boote 157–159, Angeln 160–161
    BoatState = 157, // Schalter, Bauschritt und wer wo sitzt
    BoatSeat = 158, // du sitzt jetzt auf diesem Platz (oder nicht mehr)
    BoatPush = 159, // Server setzt das Boot des Fahrers zurecht
    FishingState = 160, // Angel eines Spielers: Stand, Schwimmer, Zug an der Schnur
    // Erzsuche: Geologenhammer 162–163, Marker 164–165, Karte 166, Handbohrer 167–168, Waschpfanne 169
    Marks = 164, // alle eigenen Marker
    MarkChanged = 165, // ein Marker ist neu, geändert oder weg
    Samples = 170, // alle eigenen Erzproben auf der Karte
    WorldRules = 166, // alle Regeln der Welt, wenn ein Admin eine ändert (Befehle /regel, /karte, /feuer)
    DrillState = 167, // Handbohrer: Kopf, Stangen, Kern und wie weit er ist
    DrillCore = 168, // was der Bohrkern in der Hand zeigt
    HammerState = 162, // Geologenhammer: die Proben bisher und das Ergebnis
    // Bronzezeit: Göpel 163, Pflug 169, Salz 172, Rauch 173, Rind 174, Schöpfrad und Pochwerk 175, Trocknen 176
    DraftGear = 169, // hinter welchem Tier ein Karren rollt, und ob die Schar des Pflugs im Boden geht
    Harness = 171, // ein Tier im Halfter: wer es führt und was es arbeitet
    WorksRate = 175, // Schöpfrad und Pochwerk: wie schnell sie gerade arbeiten
    SmokeState = 173, // Räuchergestell oder Räucherpfanne: ob es raucht und wie lange noch
    DryState = 176, // Trockengestell: ob es trocknet und wie lange noch
    // Zusammen spielen 180–186 (Net/TogetherMessages.cs)
    Status = 180, Ping = 181, PlayerList = 182, PlayerGesture = 183, MarkOffers = 184, GroupMarks = 185, PrivateChat = 186,
    SignText = 191, // was auf einem Schild steht; an den, der es beschriften darf, mit der Bitte darum
    // Lorenbahn 192–194
    WagonMove = 192, // wo die Fahrzeuge eines Zugs stehen und wie schnell sie sind
    WagonState = 193, // Füllung, Kupplungen, Kessel und wer darin sitzt
    WagonSeat = 194, // du sitzt jetzt in diesem Fahrzeug (oder nicht mehr)
    PlayerHealth = 138, // wie voll das Leben eines anderen Spielers ist (zum Zielen beim Verarzten)
    // Fernwaffen 200–206
    GunBuild = 200, // Umbausystem: welche Teile hinter einer Bauartnummer stehen
    BenchOpen = 201, // Waffenbank: Fenster öffnen
    BenchState = 202, // was auf einer Waffenbank liegt
    GunLit = 203, // das Zündpulver brennt
    GunShot = 204, // Schuss: Blitz, Rauch, Flugbahnen
    BulletHits = 205, // Einschläge
    GunCase = 206, // leere Hülsen fliegen aus einer Waffe
    Sit = 190, // auf einem Möbel sitzen oder aufstehen, in beide Richtungen
    ViewDistance = 207, // Spiel an Server: so weit will der Spieler sehen
    PlayerBags = 210, // welche Taschen ein anderer Spieler trägt (Net/BagMessages.cs)
    OpenBeside = 211, CloseSide = 212, SideWindow = 213, // mehrere Behälter zugleich offen (Net/WindowMessages.cs)
    FarWish = 214, FarTile = 215, FarStale = 216, FarRefuse = 217, // Fernland (Net/FarMessages.cs)
    Handwork = 218, // ein Schlag mit dem Werkzeug auf etwas, das in der Welt liegt
    ClimateMapWish = 221, ClimateMap = 222, // Wetter in der Ferne (Net/ClimateMapMessages.cs)
    TendBush = 219, BushInfo = 220, // Beerensträucher: pflücken und schneiden, Auskunft (Net/BerryMessages.cs)
    Shrooms = 223, // wie die Pilze hier heißen, und was der Spieler von ihnen weiß (Net/ShroomMessages.cs)
    InspectShrooms = 225, ShroomInfo = 226, // Pilzzucht: was in diesem Block wächst
    EntityMood = 230, // Stimmung eines Tiers: aufmerksam, drohend, schleichend, fressend, ruhend (Net/BeastMessages.cs)
    PickBlock = 243, ContainerAction = 244, Sort = 245, ComfortSettings = 246, RepeatRecipe = 247, // Komfort im Inventar (Net/ComfortMessages.cs)
    PasswordAnswer = 240, // Spiel an Server: Antwort auf die Passwortfrage (Net/AccessMessages.cs)
    PasswordChallenge = 241, // Server an Spiel: Diese Welt verlangt ein Passwort
    AskRecord = 58, Record = 146, // die eigene Statistik erfragen und bekommen (Net/RecordMessages.cs)
    Content = 248, // Inhaltspakete: Paketnummer, Unterart, Inhalt (Net/ContentMessages.cs, docs/BEREICHE.md)
}

public static class Protocol
{
    /// <summary>Bei jeder inkompatiblen Änderung erhöhen.</summary>
    public const int Version = 133; // 133: Kachelofen, Flüssiges im Lager, Rohrpost, Ballon, Musik, Brettspiele, Wracks und Fossilien (neue Blöcke, Gegenstände und Nachrichten), freies Einräumen der Regale (UseBlockMsg mit Feinziel, DisplayMsg mit Lagen); 132: Töpferscheibe, Glasbläserei, Färben, Küche und Vorrat (neue Blöcke, Gegenstände und Nachrichten); 131: Fenster je Epoche, Drahtzäune und Weidezaun (neue Blöcke und Gegenstände, Zug und Kälte in den Werten des Spielers); 130: weitere Ausführungen je Epoche (neue Blöcke und Gegenstände, Behälterarten 211–214, Topf im Farbfeld des Stapels); 129: Hängebrücken, Zugbrücken, Seilbahnen und Wurfhaken (Paket Spans), Springbrunnen, Glasbecken, Schneemann und Feuerwerk (Paket Leisure, Arten 57–59), Kamera, Dunkelkammer, Pressen und Bilder (Nachrichten 8–20 des Pakets Writing), Sandsturm, Gezeiten (Anteil je Chunk und Fernkachel) und Sternhimmel mit Sternkarte und Fernrohr (Paket Weather, Weltregeln „sandsturm“ und „gezeiten“); 128: Hunde, Katzen und Mäuse (Arten 52–54, Nachrichten 6–9 des Pakets Animals, Weltregel „maeuse“), Bauwerkzeuge und Schadensprotokoll (Nachrichten 5–9 des Pakets Modes); 127: Tierrassen mit Trophäen, sechs neue Monster samt Beute (UseLootMsg, neue Arten 46–51), Einsturztrichter und Baumhaus-Händler, Weltregeln für Monster und Landschaft (WorldRulesMsg mit neuen Feldern); 126: Wolle (scheren, spinnen, weben, walken), Feldmaschinen und Feldwinde, Puddelofen, Konverter und Supraleiterkabel, zweite Ausführungen für Strom und Moderne (neue Blöcke 51000–51699, Gegenstände, Behälterarten 227–239 und Paketnachrichten); 125: Zusammen spielen (Spielerliste, Privatnachrichten, Gesten, geteilte Marker, Auskunft für die Serverliste), Fotomodus und Statistik, Zaumzeug mit Kandare (neuer Gegenstand); 124: Wetter je Gegend mit Hagel, Nebel und Polarlicht (WeatherMsg mit neuen Feldern), abgestorbene Bäume, Friedhof und Zierat unter Tage (neue Blöcke 48700–49999); 123: Küche, Bad, Garten, Baustoffe, späte Epochen und Handwerk (neue Blöcke 57000–64999), freie Stützbalken, farbige Schilder, neue Behälterarten, Tiere mit Pflege und Geweih, Stellplätze an Bord, Halter am Reittier, Aussehen gefärbter Kleider ab 38800; 122: Garderobe mit Gürtel und Anstecker (PlayerWornMsg mit 16 Feldern), Auflagen auf Blockflächen (Chunk-Format 6), geschnitzte Stämme, Paket Homeware mit Trageseilen, Kräuter, Waldboden, Butterfass und Aufzug, weiterer Zierat (neue Blöcke 48000–56999); 121: Laterne am Mast des Segelboots (BoatLanternMsg); 120: Stücke aus alten Brettern, altes Bretterdach, kleine Laternen, Laterne im Zustand des Reittiers; 119: Farbe des Tons am Stapel (ItemStack.Hue, auch in TerminalClickMsg und TerminalMsg), Baustoffe, Möbel, Natur, Bretterdächer, farbige Keramik und Laternen (neue Blöcke ab 40000); 118: große Holztore, weitere Baublöcke, Ruinen-Zierat (neue Blöcke bis 39999); 117: Möbel je Holzsorte (neue Blöcke ab 30000, World/WoodVariants.cs); 116: Bauen und Deko (Mauern je Gestein, Dächer, Ziegelbauteile, Farbglas, Lehmputz, Holzbau und Wandschmuck, Pflanzen und Funde: neue Blöcke und Gegenstände); 115: fehlende Dinge aus Vintage Story (Bauen und Deko, neue Tiere und Schmetterlinge, Bienenkorbofen, Ambosse, Wismutbronze, Reittier-Zubehör, Stinkköder und Schraube, Fische und Wildblumen); 114: zweiter Teil des Angleichs an Vintage Story (Zementationsofen, Erzgüten, Brot je Getreide, Saftverderb, größere Windräder, Müdigkeit); 113: Angleich an Vintage Story (Lampen an Wand und Decke als eigene Blöcke, Regal mit acht Plätzen, Stapel und Rezepte, Baustand des Segelboots mit zwei Byte); 112: Werkzeugköpfe (eigene Gegenstände und Rezepte), zwei Barrenformen je Block; 111: Figurenklassen wieder ausgebaut (ClassMsg und ChooseClassMsg, Wächterklinge und Wächterschild gibt es nicht mehr); 110: Schutz (Name und Schlüssel, Verstärken, Schloss, Land, Sperre und ihre Nachrichten, Pakete Protection); 109: Paket Chemie (neue Blöcke und Gegenstände, feste Satteltaschen am Reittier); 108: Erkunden (alte Anlagen, Beutekrüge, Versetzer, Schatzkarte, Gleitschirm: neue Blöcke, Gegenstände und Nachrichten) sowie Zuschauen, Welteinstellungen wie in Vintage Story, Lava, heiße Quellen, Blitz und Blitzableiter; 106: Figurenklassen (Wahl beim ersten Beitritt, ChooseClassMsg und Stand der Klasse); 105: Schreiben (Sieb, Pergament, Tinte, Bücher, Wegweiser und ihre Nachrichten); 104: Wetter und Wege (Schneeschichten, Schneeschaufel, Schneeblock, Wege); 103: Temperatur wie in RimWorld (neuer Block Lüftungsklappe, Tod durch Hitzschlag); 102: Fuchs, Waschbär, Hyäne, Gazelle und Wapiti (neue Wesen); 101: Sprengen und Wurfsachen (neue Blöcke, Gegenstände, Wesen, Nachrichten ihrer Pakete), Ausguck am Segelboot; 100: auf dem Boden sitzen (SitMsg vom Spieler mit Sitting und Facing Anywhere); 99: Kreativmodus (Nachrichten des Pakets Modes) und Schmieden nach Vintage Story (AnvilMsg trägt die Drehung der Vorlage); 99: Regen und Schnee in der Ferne (ClimateMapWishMsg, ClimateMapMsg; WeatherMsg nennt erzwungenes und natürliches Wetter); 98: neue Blöcke, Gegenstände und Wesen (Lager, Fallen und Reiten, Händler samt Nachrichten ihrer Pakete); 97: Passwort beim Beitreten (PasswordChallengeMsg, PasswordAnswerMsg); 96: Grundlage für die Inhaltspakete (MessageType.Content, zweite Gegenstandsreihe ab 20000, Blöcke ab 15000); 95: Komfort im Inventar (PickBlockMsg, ContainerActionMsg, SortMsg, ComfortSettingsMsg, RepeatRecipeMsg, FillRecipeMsg mit „so viele wie möglich“, weitere Klicks), Info-Tafel (PlayerStatsMsg trägt Außen- und Innenluft und die Raumart); 94: Pilze und Pilzzucht (ShroomsMsg, InspectShroomsMsg, ShroomInfoMsg), Beerensträucher (TendBushMsg, BushInfoMsg), Zäune, Felderzahl der Behälter, Vorlagennummern ab 32768; 93: Körper für Gefäße, Geräte, Betten und Haufen, das Türblatt steht auf der Seite des Betrachters; 92: Fernland kennt die Unterkante der Kronen, die Stämme, die Laubstreu und die Schichten der Wände (FarTile.Under, Wood, Stem, Litter, LayersAt); 91: Fernland (FarWishMsg, FarTileMsg, FarStaleMsg, FarRefuseMsg; WelcomeMsg nennt, wie weit); 90: Nebenfenster und weitere Klicks im Inventar, Haufen am Boden; 89: Leben im Wasser (Fischarten 9 bis 18, Wesen 37 bis 45); 87: Sichtweite im laufenden Spiel (ViewDistanceMsg; WelcomeMsg nennt die Obergrenze des Servers); 86: Taschen und Rucksäcke (Inventar mit wechselnder Länge und Standnummer); 85: Waffen mit Patronen, Magazine, leere Hülsen; 84: Bienenstöcke, Honigschleuder und Imkerei; 83: Härten (Glut und Zustand in Hand, Nebenhand und am Boden); 80: Bogenbau (Bogenteile, Schnitzbock, Schnitzen am Boden, Holzart an Bögen); 77: Werkzeugmaschinen, Messing, Stahlstange; 76: Fernwaffen; 75: Klangzahlen mit zwei Byte (Platz für mehr als 255 Klänge); 73: Wasserwelt (Blockgruppe 34, Wesen 32 bis 36); 72: Rauch im Raum; 71: Eis und Schnee (Eistruhe, Eisschrank, Fass und Eimer mit Eis); 70: Edelstahl (Gefriertruhe, Speiseeis); 69: Gestein, Erze und Flüsse; 68: Klopfen und Schmieden von selbst; 67: Industrie (Walzwerk, Dampf, Lorenbahn); 66: fallender Sand und Kies, Weltregeln; 65: Bauteile und Möbel (Setzen mit genauem Punkt); 64: Dornspucker, Huscher, Erzrücken; 63: übergreifendes Feuer; 62: Meiler (Feuerstelle obenauf, Holzkohle in Lagen); 61: Mahlzeiten (Suppe, Marmelade, Rest in der Schüssel, Steintopf); 60: Bronzezeit (Rind, Halfter, Göpel, Pflug, Schöpfrad, Pochwerk, Salz, Pökeln, Räuchern) und Trockengestell; 59: Karte mit Markern, Erzsuche (Geologenhammer, Handbohrer); 58: Fabrikbau (Schlackenstein, Thomasmehl); 57: Kessel, Akku, Schleppnetz, Eisbrecher und Echolot der Boote, bessere Angeln; 56: Boote, Angeln, Fische; 55: Moderne (neue Blöcke, Gegenstände, Fenster und Nachrichten); 54: Freileitung (WiresMsg, WireStartMsg), Falltüren und Tore (neue Blöcke); 53: Strom (neue Blöcke, Fenster und Gegenstände), Konstruktionsblock (InlayMsg, Chunk-Format 5); 52: Angriffe der Tiere (EntityStrikeMsg); 51: Landschaften, Höhlen und Klimazonen (neue Blöcke ab 4084); 50: Leben der Mitspieler (PlayerHealthMsg, beim Verarzten anderer); 49: Andere Spieler verarzten (HealOtherMsg); 48: Heilmittel (Regen im Spielerwert, Gegenstände 2241–2299); 47: Strukturen in der Welt (alte Truhen 4072–4083, Bauwerke aus der Startzahl); 46: Rüstungs-Baukasten Schritt 3 (Schadensarten, Lederteile, Leder und Gerben); 45: Rüstungs-Baukasten Schritt 2 (neue Teile und Plättchen, Visier und Helmzier, Flicken); 44: Rüstungs-Baukasten (neue Gegenstände und Blöcke, ArmorBuildMsg, PlayerWornMsg mit Stücknummern); 43: Mitspieler sehen getragene Rüstung und Kleidung (PlayerWornMsg); 42: Aussehen der Spielerfigur (HelloMsg und PlayerJoinedMsg); 41: Fackelhalter (zweite Reihe der Blockkennungen ab 4000); 40: fünf Kochherde ohne Backplätze (Kennungen, 14 Felder, ContainerGauges ohne Backbalken); 39: Kochherde je Epoche (neue Blöcke, Behälter, zweiter Topf und Backbalken); 38: Lampen und Wandfackel(neue Blöcke und Gegenstände; PlaceBlockMsg meldet die angeklickte Seite); 37: Bandverbinder(neuer Gegenstand, BandLinkMsg meldet die gemerkte Rolle); 36: ContainerMsg trägt die Zahlen der Fenster (Temperatur, Schmelze) als Felder statt im Text; 35: Schilde und Kriegswaffen (neue Gegenstände; MoveMsg meldet Umschalt, PlayerHeldMsg das Blocken); 34: Werkzeug-Varianten (neue Gegenstände); 33: Fernwaffen für jede Epoche (Bögen, Armbrüste, Metallpfeile und -speere); 32: Bogen, Pfeile und Speerwurf; 31: Schlafsäcke zwei Blöcke lang, Mitspieler liegen, Schlafklänge; 30: Schlafen (Schlafsäcke, Zeitraffer); 29: Klänge; 28: Bienen (neue Blöcke und Gegenstände); 27: der Rausch steht in den Lebenswerten
    public const int DefaultPort = 42424;
    public const int MaxFrameSize = 4 * 1024 * 1024;

    /// <summary>So groß darf eine Nachricht eines Unbekannten höchstens sein (Anmeldung und Passwort).</summary>
    public const int MaxHandshakeFrame = 512;

    /// <summary>So groß darf eine Nachricht eines angemeldeten Spiels an den Server höchstens sein; alles Große geht in die andere Richtung.</summary>
    public const int MaxClientFrame = 256 * 1024;

    public static IMessage Read(MessageType type, BinaryReader r) => type switch
    {
        MessageType.Hello => HelloMsg.Read(r),
        MessageType.Move => MoveMsg.Read(r),
        MessageType.BreakBlock => BreakBlockMsg.Read(r),
        MessageType.PlaceBlock => PlaceBlockMsg.Read(r),
        MessageType.SelectSlot => SelectSlotMsg.Read(r),
        MessageType.ChatSend => ChatSendMsg.Read(r),
        MessageType.UseBlock => UseBlockMsg.Read(r),
        MessageType.EditSign => EditSignMsg.Read(r),
        MessageType.SignText => SignTextMsg.Read(r),
        MessageType.WagonAct => WagonActMsg.Read(r),
        MessageType.GunPart => GunPartMsg.Read(r),
        MessageType.GunBuild => GunBuildMsg.Read(r),
        MessageType.Bench => BenchMsg.Read(r),
        MessageType.GunAct => GunActMsg.Read(r),
        MessageType.GunLit => GunLitMsg.Read(r),
        MessageType.GunShot => GunShotMsg.Read(r),
        MessageType.GunCase => GunCaseMsg.Read(r),
        MessageType.BulletHits => BulletHitsMsg.Read(r),
        MessageType.BenchOpen => BenchOpenMsg.Read(r),
        MessageType.BenchState => BenchStateMsg.Read(r),
        MessageType.WagonMove => WagonMoveMsg.Read(r),
        MessageType.WagonState => WagonStateMsg.Read(r),
        MessageType.WagonSeat => WagonSeatMsg.Read(r),
        MessageType.Eat => EatMsg.Read(r),
        MessageType.HealOther => HealOtherMsg.Read(r),
        MessageType.Respawn => RespawnMsg.Read(r),
        MessageType.DropItem => DropItemMsg.Read(r),
        MessageType.Attack => AttackMsg.Read(r),
        MessageType.ClickSlot => ClickSlotMsg.Read(r),
        MessageType.FillRecipe => FillRecipeMsg.Read(r),
        MessageType.SpreadSlots => SpreadSlotsMsg.Read(r),
        MessageType.CloseInventory => CloseInventoryMsg.Read(r),
        MessageType.UseEntity => UseEntityMsg.Read(r),
        MessageType.InspectSoil => InspectSoilMsg.Read(r),
        MessageType.InspectShrooms => InspectShroomsMsg.Read(r),
        MessageType.ShroomInfo => ShroomInfoMsg.Read(r),
        MessageType.Butcher => ButcherMsg.Read(r),
        MessageType.Shoot => ShootMsg.Read(r),
        MessageType.ContainerSetting => ContainerSettingMsg.Read(r),
        MessageType.AnvilHit => AnvilHitMsg.Read(r),
        MessageType.ControlEdit => ControlEditMsg.Read(r),
        MessageType.TerminalClick => TerminalClickMsg.Read(r),
        MessageType.TerminalStoreAll => TerminalStoreAllMsg.Read(r),
        MessageType.TerminalPin => TerminalPinMsg.Read(r),
        MessageType.Terminal => TerminalMsg.Read(r),
        MessageType.InventoryClosed => InventoryClosedMsg.Read(r),
        MessageType.Pan => PanMsg.Read(r),
        MessageType.Ignite => IgniteMsg.Read(r),
        MessageType.Grind => GrindMsg.Read(r),
        MessageType.Chisel => ChiselMsg.Read(r),
        MessageType.AttachToPipe => AttachToPipeMsg.Read(r),
        MessageType.SwapHands => SwapHandsMsg.Read(r),
        MessageType.WorkAction => WorkActionMsg.Read(r),
        MessageType.Solder => SolderMsg.Read(r),
        MessageType.SolderState => SolderStateMsg.Read(r),
        MessageType.WorkState => WorkpieceMsg.Read(r),
        MessageType.AnvilState => AnvilMsg.Read(r),
        MessageType.Display => DisplayMsg.Read(r),
        MessageType.SmithAction => SmithActionMsg.Read(r),
        MessageType.SmithState => SmithStateMsg.Read(r),
        MessageType.SoilInfo => SoilInfoMsg.Read(r),
        MessageType.TendBush => TendBushMsg.Read(r),
        MessageType.BushInfo => BushInfoMsg.Read(r),
        MessageType.Welcome => WelcomeMsg.Read(r),
        MessageType.Reject => RejectMsg.Read(r),
        MessageType.ChunkData => ChunkDataMsg.Read(r),
        MessageType.ChunkUnload => ChunkUnloadMsg.Read(r),
        MessageType.BlockChanged => BlockChangedMsg.Read(r),
        MessageType.PlayerJoined => PlayerJoinedMsg.Read(r),
        MessageType.PlayerLeft => PlayerLeftMsg.Read(r),
        MessageType.PlayerWorn => PlayerWornMsg.Read(r),
        MessageType.PlayerHealth => PlayerHealthMsg.Read(r),
        MessageType.ArmorBuild => ArmorBuildMsg.Read(r),
        MessageType.PlayerMoved => PlayerMovedMsg.Read(r),
        MessageType.PlayerHeld => PlayerHeldMsg.Read(r),
        MessageType.ChiselShape => ChiselShapeMsg.Read(r),
        MessageType.Inlay => InlayMsg.Read(r),
        MessageType.Wires => WiresMsg.Read(r),
        MessageType.WireStart => WireStartMsg.Read(r),
        MessageType.Gantry => GantryMsg.Read(r),
        MessageType.Weather => WeatherMsg.Read(r),
        MessageType.Sound => SoundMsg.Read(r),
        MessageType.Sleep => SleepMsg.Read(r),
        MessageType.PlayerSleep => PlayerSleepMsg.Read(r),
        MessageType.WakeUp => WakeUpMsg.Read(r),
        MessageType.InventoryUpdate => InventoryUpdateMsg.Read(r),
        MessageType.Teleport => TeleportMsg.Read(r),
        MessageType.Time => TimeMsg.Read(r),
        MessageType.Chat => ChatMsg.Read(r),
        MessageType.PlayerStats => PlayerStatsMsg.Read(r),
        MessageType.PlayerHurt => PlayerHurtMsg.Read(r),
        MessageType.Death => DeathMsg.Read(r),
        MessageType.EntitySpawn => EntitySpawnMsg.Read(r),
        MessageType.EntityMoves => EntityMovesMsg.Read(r),
        MessageType.EntityRemove => EntityRemoveMsg.Read(r),
        MessageType.EntityHurt => EntityHurtMsg.Read(r),
        MessageType.EntityStrike => EntityStrikeMsg.Read(r),
        MessageType.EntityMood => EntityMoodMsg.Read(r),
        MessageType.PickBlock => PickBlockMsg.Read(r),
        MessageType.ContainerAction => ContainerActionMsg.Read(r),
        MessageType.Sort => SortMsg.Read(r),
        MessageType.ComfortSettings => ComfortSettingsMsg.Read(r),
        MessageType.RepeatRecipe => RepeatRecipeMsg.Read(r),
        MessageType.Scan => ScanMsg.Read(r),
        MessageType.Headlamp => HeadlampMsg.Read(r),
        MessageType.OreScan => OreScanMsg.Read(r),
        MessageType.QuickMark => QuickMarkMsg.Read(r),
        MessageType.EditMark => EditMarkMsg.Read(r),
        MessageType.StatusAsk => StatusAskMsg.Read(r),
        MessageType.Pong => PongMsg.Read(r),
        MessageType.PlayerListAsk => PlayerListAskMsg.Read(r),
        MessageType.Gesture => GestureMsg.Read(r),
        MessageType.ShareMark => ShareMarkMsg.Read(r),
        MessageType.AnswerMark => AnswerMarkMsg.Read(r),
        MessageType.EditGroupMark => EditGroupMarkMsg.Read(r),
        MessageType.Status => StatusMsg.Read(r),
        MessageType.Ping => PingMsg.Read(r),
        MessageType.PlayerList => PlayerListMsg.Read(r),
        MessageType.PlayerGesture => PlayerGestureMsg.Read(r),
        MessageType.MarkOffers => MarkOffersMsg.Read(r),
        MessageType.GroupMarks => GroupMarksMsg.Read(r),
        MessageType.PrivateChat => PrivateChatMsg.Read(r),
        MessageType.Marks => MarksMsg.Read(r),
        MessageType.MarkChanged => MarkChangedMsg.Read(r),
        MessageType.Samples => SamplesMsg.Read(r),
        MessageType.HammerStrike => HammerStrikeMsg.Read(r),
        MessageType.HammerState => HammerStateMsg.Read(r),
        MessageType.EntityMark => EntityMarkMsg.Read(r),
        MessageType.Harness => HarnessMsg.Read(r),
        MessageType.DraftGear => DraftGearMsg.Read(r),
        MessageType.BoatMove => BoatMoveMsg.Read(r),
        MessageType.BoatAct => BoatActMsg.Read(r),
        MessageType.Cast => CastMsg.Read(r),
        MessageType.Reel => ReelMsg.Read(r),
        MessageType.BoatState => BoatStateMsg.Read(r),
        MessageType.BoatSeat => BoatSeatMsg.Read(r),
        MessageType.BoatPush => BoatPushMsg.Read(r),
        MessageType.FishingState => FishingStateMsg.Read(r),
        MessageType.DrillTurn => DrillTurnMsg.Read(r),
        MessageType.DrillAct => DrillActMsg.Read(r),
        MessageType.DrillState => DrillStateMsg.Read(r),
        MessageType.SmokeState => SmokeStateMsg.Read(r),
        MessageType.DryState => DryStateMsg.Read(r),
        MessageType.Sit => SitMsg.Read(r),
        MessageType.DrillCore => DrillCoreMsg.Read(r),
        MessageType.WorksRate => WorksRateMsg.Read(r),
        MessageType.Knockback => KnockbackMsg.Read(r),
        MessageType.Container => ContainerMsg.Read(r),
        MessageType.BandLink => BandLinkMsg.Read(r),
        MessageType.CraftAction => CraftActionMsg.Read(r),
        MessageType.HandTerminal => HandTerminalMsg.Read(r),
        MessageType.CraftState => CraftStateMsg.Read(r),
        MessageType.Craftable => CraftableMsg.Read(r),
        MessageType.WorldRules => WorldRulesMsg.Read(r),
        MessageType.ViewDistance => ViewDistanceMsg.Read(r),
        MessageType.FarWish => FarWishMsg.Read(r),
        MessageType.FarTile => FarTileMsg.Read(r),
        MessageType.FarStale => FarStaleMsg.Read(r),
        MessageType.FarRefuse => FarRefuseMsg.Read(r),
        MessageType.ClimateMapWish => ClimateMapWishMsg.Read(r),
        MessageType.ClimateMap => ClimateMapMsg.Read(r),
        MessageType.PlayerBags => PlayerBagsMsg.Read(r),
        MessageType.OpenBeside => OpenBesideMsg.Read(r),
        MessageType.CloseSide => CloseSideMsg.Read(r),
        MessageType.SideWindow => SideWindowMsg.Read(r),
        MessageType.Handwork => HandworkMsg.Read(r),
        MessageType.Shrooms => ShroomsMsg.Read(r),
        MessageType.Content => ContentPacks.ReadMessage(r),
        MessageType.AskRecord => AskRecordMsg.Read(r),
        MessageType.Record => RecordMsg.Read(r),
        MessageType.PasswordChallenge => PasswordChallengeMsg.Read(r),
        MessageType.PasswordAnswer => PasswordAnswerMsg.Read(r),
        _ => throw new InvalidDataException($"Unbekannte Nachricht {(byte)type}"),
    };

    /// <summary>Nachricht samt Rahmen: Länge (4 Bytes), Art (1 Byte), Inhalt.</summary>
    public static byte[] Encode(IMessage msg)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(0);
        w.Write((byte)msg.Type);
        msg.Write(w);
        w.Flush();
        var bytes = ms.ToArray();
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 4), bytes.Length - 4);
        return bytes;
    }

    /// <summary>Liest eine Nachricht aus dem Inhalt eines Rahmens (ohne Längenfeld).</summary>
    public static IMessage Decode(ReadOnlySpan<byte> frame)
    {
        using var ms = new MemoryStream(frame.ToArray());
        using var r = new BinaryReader(ms);
        var type = (MessageType)r.ReadByte();
        var msg = Read(type, r);
        if (ms.Position != ms.Length) throw new InvalidDataException($"Nachricht {type} hat überzählige Bytes");
        return msg;
    }

    internal static void Write(this BinaryWriter w, Vec3d v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    internal static Vec3d ReadVec3d(this BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
    internal static void Write(this BinaryWriter w, BlockPos p) { w.Write(p.X); w.Write(p.Y); w.Write(p.Z); }
    internal static BlockPos ReadBlockPos(this BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
    internal static void Write(this BinaryWriter w, ItemStack s)
    {
        w.Write(s.IsEmpty ? (ushort)0 : s.Id);
        if (s.IsEmpty) return;
        w.Write((ushort)s.Count);
        w.Write(s.Data);
        w.Write(s.Extra);
        w.Write(s.Hue);
    }

    internal static ItemStack ReadStack(this BinaryReader r)
    {
        ushort id = r.ReadUInt16();
        return id == 0 ? ItemStack.Empty : new ItemStack(id, r.ReadUInt16(), r.ReadInt32(), r.ReadInt32()) { Hue = r.ReadByte() };
    }

    internal static void Write(this BinaryWriter w, ChunkPos p) { w.Write(p.X); w.Write(p.Y); w.Write(p.Z); }
    internal static ChunkPos ReadChunkPos(this BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

    internal static double ReadFinite(this BinaryReader r)
    {
        double d = r.ReadDouble();
        if (!double.IsFinite(d)) throw new InvalidDataException("Ungültige Zahl");
        return d;
    }

    internal static float ReadFiniteSingle(this BinaryReader r)
    {
        float f = r.ReadSingle();
        if (!float.IsFinite(f)) throw new InvalidDataException("Ungültige Zahl");
        return f;
    }
}

// ---------- Spiel an Server ----------

/// <summary><paramref name="Look"/>: das Aussehen der eigenen Figur (<see cref="Players.Appearance"/>).</summary>
public sealed record HelloMsg(int ProtocolVersion, string PlayerName, ulong Look = 0) : IMessage
{
    public MessageType Type => MessageType.Hello;
    public void Write(BinaryWriter w) { w.Write(ProtocolVersion); w.Write(PlayerName); w.Write(Look); }

    public static HelloMsg Read(BinaryReader r)
    {
        // ein älteres Spiel schickt kein Aussehen: die Version wird trotzdem gelesen, damit die Ablehnung verständlich bleibt
        int version = r.ReadInt32();
        string name = r.ReadString();
        return new HelloMsg(version, name, version >= 42 ? r.ReadUInt64() : 0);
    }
}

/// <summary><paramref name="Sneak"/>: Umschalt ist gehalten (damit blockt man mit dem Schild).</summary>
public sealed record MoveMsg(Vec3d Position, float Yaw, float Pitch, bool Sneak = false) : IMessage
{
    public MessageType Type => MessageType.Move;
    public void Write(BinaryWriter w) { w.Write(Position); w.Write(Yaw); w.Write(Pitch); w.Write(Sneak); }
    public static MoveMsg Read(BinaryReader r) =>
        new(new Vec3d(r.ReadFinite(), r.ReadFinite(), r.ReadFinite()), r.ReadFiniteSingle(), r.ReadFiniteSingle(), r.ReadBoolean());
}

/// <summary>So viele Chunks weit will der Spieler sehen. Der Server gewährt es bis zu seiner Obergrenze (<see cref="ViewRange.Grant"/>).</summary>
public sealed record ViewDistanceMsg(int Chunks) : IMessage
{
    public MessageType Type => MessageType.ViewDistance;
    public void Write(BinaryWriter w) => w.Write((byte)System.Math.Clamp(Chunks, 0, 255));
    public static ViewDistanceMsg Read(BinaryReader r) => new(r.ReadByte());
}

public sealed record BreakBlockMsg(BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.BreakBlock;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static BreakBlockMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>
/// Block setzen. <paramref name="Face"/>: die angeklickte Seite (<see cref="World.StorageParts.FaceOf"/>), damit Fackeln und Lampen an der
/// Wand, auf dem Boden oder an der Decke landen; 255 = unbekannt. <paramref name="Spot"/>: wohin genau (<see cref="World.PlaceSpot"/>).
/// </summary>
public sealed record PlaceBlockMsg(BlockPos Pos, byte Slot, byte Face, World.PlaceSpot Spot) : IMessage
{
    public PlaceBlockMsg(BlockPos pos, byte slot, byte face = 255) : this(pos, slot, face, World.PlaceSpot.None) { }
    public MessageType Type => MessageType.PlaceBlock;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Slot); w.Write(Face); w.Write(Spot.Pack()); }
    public static PlaceBlockMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadByte(), World.PlaceSpot.Unpack(r.ReadUInt16()));
}

public sealed record SelectSlotMsg(byte Slot) : IMessage
{
    public MessageType Type => MessageType.SelectSlot;
    public void Write(BinaryWriter w) => w.Write(Slot);
    public static SelectSlotMsg Read(BinaryReader r) => new(r.ReadByte());
}

/// <summary>Eine Zeile im Chat. Beginnt sie mit „/“, ist es ein Befehl.</summary>
public sealed record ChatSendMsg(string Text) : IMessage
{
    public const int MaxLength = 256;
    public MessageType Type => MessageType.ChatSend;
    public void Write(BinaryWriter w) => w.Write(Text);
    public static ChatSendMsg Read(BinaryReader r)
    {
        string text = r.ReadString();
        return new(text.Length > MaxLength ? text[..MaxLength] : text);
    }
}

// ---------- Server an Spiel ----------

/// <summary><paramref name="ViewDistance"/>: So weit lässt der Server höchstens sehen (Chunks); <paramref name="FarDistance"/>: so weit zeigt er Fernland (Blöcke).</summary>
public sealed record WelcomeMsg(int PlayerId, string WorldName, Vec3d Position, float Yaw, float Pitch, int ViewDistance,
    double TotalDays, bool IsAdmin, string MapKey, Server.WorldSettings Rules, int FarDistance = 0) : IMessage
{
    public MessageType Type => MessageType.Welcome;
    public void Write(BinaryWriter w)
    {
        w.Write(PlayerId); w.Write(WorldName); w.Write(Position); w.Write(Yaw); w.Write(Pitch); w.Write(ViewDistance);
        w.Write(TotalDays); w.Write(IsAdmin); w.Write(MapKey); WorldRulesMsg.WriteRules(w, Rules); w.Write(FarDistance);
    }
    public static WelcomeMsg Read(BinaryReader r) =>
        new(r.ReadInt32(), r.ReadString(), r.ReadVec3d(), r.ReadSingle(), r.ReadSingle(), r.ReadInt32(),
            r.ReadDouble(), r.ReadBoolean(), r.ReadString(), WorldRulesMsg.ReadRules(r), r.ReadInt32());
}

public sealed record RejectMsg(string Reason) : IMessage
{
    public MessageType Type => MessageType.Reject;
    public void Write(BinaryWriter w) => w.Write(Reason);
    public static RejectMsg Read(BinaryReader r) => new(r.ReadString());
}

/// <summary>Chunk-Inhalt. Wird schon im Empfangs-Thread entpackt.</summary>
public sealed record ChunkDataMsg(Chunk Chunk) : IMessage
{
    public MessageType Type => MessageType.ChunkData;

    /// <summary>Bereits gepackte Daten, damit der Server einen Chunk nur einmal packt.</summary>
    public byte[]? Packed { get; init; }

    public void Write(BinaryWriter w)
    {
        var data = Packed ?? Chunk.Serialize();
        w.Write(Chunk.Pos);
        w.Write(data.Length);
        w.Write(data);
        w.Write(Chunk.Climate is { Length: ColumnClimate.Size });
        if (Chunk.Climate is { Length: ColumnClimate.Size } climate) w.Write(climate);
    }

    public static ChunkDataMsg Read(BinaryReader r)
    {
        var pos = r.ReadChunkPos();
        int len = r.ReadInt32();
        if (len < 0 || len > Protocol.MaxFrameSize) throw new InvalidDataException("Chunk zu groß");
        var data = r.ReadBytes(len);
        var chunk = Chunk.Deserialize(pos, data);
        chunk.Adopt();
        if (r.ReadBoolean()) chunk.Climate = r.ReadBytes(ColumnClimate.Size);
        return new ChunkDataMsg(chunk);
    }
}

public sealed record ChunkUnloadMsg(ChunkPos Pos) : IMessage
{
    public MessageType Type => MessageType.ChunkUnload;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static ChunkUnloadMsg Read(BinaryReader r) => new(r.ReadChunkPos());
}

public sealed record BlockChangedMsg(BlockPos Pos, ushort Block) : IMessage
{
    public MessageType Type => MessageType.BlockChanged;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Block); }
    public static BlockChangedMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadUInt16());
}

/// <summary>Server an Spiel: an dieser Stelle ist etwas zu hören. Unbekannte Klänge überhört das Spiel.</summary>
public sealed record SoundMsg(Sound Sound, Vec3d Position, float Gain, float Pitch) : IMessage
{
    public MessageType Type => MessageType.Sound;
    public void Write(BinaryWriter w) { w.Write((ushort)Sound); w.Write(Position); w.Write(Gain); w.Write(Pitch); }
    public static SoundMsg Read(BinaryReader r) =>
        new((Sound)r.ReadUInt16(), new Vec3d(r.ReadFinite(), r.ReadFinite(), r.ReadFinite()), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

public sealed record PlayerJoinedMsg(int PlayerId, string Name, Vec3d Position, float Yaw, float Pitch, ulong Look = 0) : IMessage
{
    public MessageType Type => MessageType.PlayerJoined;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Name); w.Write(Position); w.Write(Yaw); w.Write(Pitch); w.Write(Look); }
    public static PlayerJoinedMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadString(), r.ReadVec3d(), r.ReadSingle(), r.ReadSingle(), r.ReadUInt64());
}

public sealed record PlayerLeftMsg(int PlayerId) : IMessage
{
    public MessageType Type => MessageType.PlayerLeft;
    public void Write(BinaryWriter w) => w.Write(PlayerId);
    public static PlayerLeftMsg Read(BinaryReader r) => new(r.ReadInt32());
}

public sealed record PlayerMovedMsg(int PlayerId, Vec3d Position, float Yaw, float Pitch) : IMessage
{
    public MessageType Type => MessageType.PlayerMoved;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Position); w.Write(Yaw); w.Write(Pitch); }
    public static PlayerMovedMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadVec3d(), r.ReadSingle(), r.ReadSingle());
}

/// <summary>
/// Was ein anderer Spieler angezogen hat, je Feld aus <see cref="Items.ArmorRules"/> die Kennung (0 = leer), damit seine Figur es zeigt.
/// </summary>
public sealed record PlayerWornMsg(int PlayerId, ushort[] Worn, int[] Builds) : IMessage
{
    public MessageType Type => MessageType.PlayerWorn;

    public void Write(BinaryWriter w)
    {
        w.Write(PlayerId);
        for (int i = 0; i < Items.ArmorRules.Slots; i++) w.Write(i < Worn.Length ? Worn[i] : (ushort)0);
        for (int i = 0; i < Items.ArmorRules.ArmorSlots; i++) w.Write(i < Builds.Length ? Builds[i] : 0); // Stücknummern der Rüstung
    }

    public static PlayerWornMsg Read(BinaryReader r)
    {
        int id = r.ReadInt32();
        var worn = new ushort[Items.ArmorRules.Slots];
        for (int i = 0; i < worn.Length; i++) worn[i] = r.ReadUInt16();
        var builds = new int[Items.ArmorRules.ArmorSlots];
        for (int i = 0; i < builds.Length; i++) builds[i] = r.ReadInt32();
        return new PlayerWornMsg(id, worn, builds);
    }
}

/// <summary>
/// Wie voll das Leben eines anderen Spielers ist, als Bruchteil seines höchsten Lebens (<see cref="Items.HealingOthers.FractionByte"/>: 0 = tot, 255 = voll),
/// damit beim Zielen mit einem Heilmittel nur der verletzte Mitspieler zum Ziel wird. Der Server meldet es nur bei Änderung, höchstens einmal je Sekunde,
/// und beim Beitritt für alle, die schon da sind.
/// </summary>
public sealed record PlayerHealthMsg(int PlayerId, byte Fraction) : IMessage
{
    public MessageType Type => MessageType.PlayerHealth;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Fraction); }
    public static PlayerHealthMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte());
}

/// <summary>Rüstungs-Baukasten: woraus das zusammengebaute Stück mit dieser Nummer besteht (<see cref="Items.ArmorBook"/>).</summary>
public sealed record ArmorBuildMsg(int Handle, ItemStack[] Parts) : IMessage
{
    public MessageType Type => MessageType.ArmorBuild;

    public void Write(BinaryWriter w)
    {
        w.Write(Handle);
        w.Write((byte)Parts.Length);
        foreach (var p in Parts) w.Write(p);
    }

    public static ArmorBuildMsg Read(BinaryReader r)
    {
        int handle = r.ReadInt32();
        var parts = new ItemStack[r.ReadByte()];
        for (int i = 0; i < parts.Length; i++) parts[i] = r.ReadStack();
        return new ArmorBuildMsg(handle, parts);
    }
}

/// <summary>
/// Was ein anderer Spieler in der Hand hält (Gegenstand oder Block, 0 = nichts), damit seine Figur es zeigt, und ob er gerade
/// mit dem Schild in der Nebenhand blockt. <paramref name="Look"/> und <paramref name="OffLook"/>: was man den Gegenständen darüber hinaus ansieht (<see cref="Items.HeldLook"/>).
/// </summary>
public sealed record PlayerHeldMsg(int PlayerId, ushort Main, ushort Off, bool Blocking = false, int Look = 0, int OffLook = 0) : IMessage
{
    public MessageType Type => MessageType.PlayerHeld;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Main); w.Write(Off); w.Write(Blocking); w.Write(Look); w.Write(OffLook); }
    public static PlayerHeldMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadUInt16(), r.ReadUInt16(), r.ReadBoolean(), r.ReadInt32(), r.ReadInt32());
}

/// <summary>
/// Grafik-Plan, Teil 9: Wetter am Ort des Spielers (Niederschlag und Wolkendecke 0..255, Schnee, Gewitter). Dazu, was das Spiel für das
/// Wetter in der Ferne wissen muss: ob es der Zeit folgt (<paramref name="Natural"/>), was erzwungen ist (/wetter) und wie stark gerade eine Hitzewelle
/// oder ein Kälteeinbruch ist (<paramref name="Spell"/> in Hundertsteln, <see cref="Selfcraft.Core.World.Climate.SpellStrength"/>). Aus der Startzahl
/// der Wetterlagen (<paramref name="Field"/>) rechnet das Spiel, was in der Ferne heranzieht. Hagel, Trübung der Luft, liegende Hagelkörner
/// (<paramref name="Stones"/>), Polarlicht und wehender Sand je 0..255; die Breite (<paramref name="Latitude"/>) in halben Grad für den Sternhimmel.
/// </summary>
public sealed record WeatherMsg(byte Precipitation, byte Overcast, bool Snow, bool Thunder, bool Natural = false,
    Selfcraft.Core.Time.WeatherForce Force = Selfcraft.Core.Time.WeatherForce.None, sbyte Spell = 0,
    byte Hail = 0, byte Haze = 0, byte Stones = 0, byte Aurora = 0, int Field = 0, byte Dust = 0, byte Latitude = 0) : IMessage
{
    public MessageType Type => MessageType.Weather;
    public void Write(BinaryWriter w)
    {
        w.Write(Precipitation); w.Write(Overcast);
        w.Write((byte)((Snow ? 1 : 0) | (Thunder ? 2 : 0) | (Natural ? 4 : 0) | ((byte)Force << 3)));
        w.Write(Spell);
        w.Write(Hail); w.Write(Haze); w.Write(Stones); w.Write(Aurora);
        w.Write(Field); w.Write(Dust); w.Write(Latitude);
    }
    public static WeatherMsg Read(BinaryReader r)
    {
        byte p = r.ReadByte(), o = r.ReadByte(), f = r.ReadByte();
        return new(p, o, (f & 1) != 0, (f & 2) != 0, (f & 4) != 0, (Selfcraft.Core.Time.WeatherForce)((f >> 3) & 7), r.ReadSByte(),
            r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt32(), r.ReadByte(), r.ReadByte());
    }

    public static WeatherMsg From(Selfcraft.Core.Time.WeatherState w, bool natural = false,
        Selfcraft.Core.Time.WeatherForce force = Selfcraft.Core.Time.WeatherForce.None, double spell = 0) =>
        new((byte)System.Math.Round(w.Precipitation * 255), (byte)System.Math.Round(w.Overcast * 255), w.Snow, w.Thunder, natural, force, (sbyte)System.Math.Round(spell * 100),
            (byte)System.Math.Round(w.Hail * 255), (byte)System.Math.Round(w.Haze * 255), Dust: (byte)System.Math.Round(w.Dust * 255));

    public Selfcraft.Core.Time.WeatherState State => new(Precipitation / 255f, Snow, Thunder, Overcast / 255f, Hail / 255f, Haze / 255f, Dust / 255f);
}

/// <summary>Inventar, Herstellraster und was der Spieler gerade am Mauszeiger hält.</summary>
public sealed record InventoryUpdateMsg(ItemStack[] Slots, byte Selected, ItemStack Cursor, ItemStack[] Grid, ItemStack[] Armor,
    ItemStack OffHand = default) : IMessage
{
    /// <summary>Stand der Taschenplätze (<see cref="Inventory.Layout"/>); das Spiel schickt ihn mit jedem Klick zurück.</summary>
    public int Layout { get; init; }

    public MessageType Type => MessageType.InventoryUpdate;

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Slots.Length);
        foreach (var s in Slots) w.Write(s);
        w.Write(Selected);
        w.Write(Cursor);
        w.Write((byte)Grid.Length);
        foreach (var s in Grid) w.Write(s);
        w.Write((byte)Armor.Length);
        foreach (var s in Armor) w.Write(s);
        w.Write(OffHand);
        w.Write(Layout);
    }

    public static InventoryUpdateMsg Read(BinaryReader r)
    {
        var slots = new ItemStack[r.ReadByte()];
        for (int i = 0; i < slots.Length; i++) slots[i] = r.ReadStack();
        byte selected = r.ReadByte();
        var cursor = r.ReadStack();
        var grid = new ItemStack[r.ReadByte()];
        for (int i = 0; i < grid.Length; i++) grid[i] = r.ReadStack();
        var armor = new ItemStack[r.ReadByte()];
        for (int i = 0; i < armor.Length; i++) armor[i] = r.ReadStack();
        return new InventoryUpdateMsg(slots, selected, cursor, grid, armor, r.ReadStack()) { Layout = r.ReadInt32() };
    }

    public bool Equals(InventoryUpdateMsg? o) =>
        o is not null && Slots.SequenceEqual(o.Slots) && Selected == o.Selected && Cursor == o.Cursor && Grid.SequenceEqual(o.Grid)
        && Armor.SequenceEqual(o.Armor) && OffHand == o.OffHand && Layout == o.Layout;

    public override int GetHashCode() => HashCode.Combine(Slots.Length, Selected, Cursor);
}

/// <summary>Bereich eines Klicks im Inventarfenster.</summary>
public enum SlotArea : byte
{
    Inventory = 0,
    Grid = 1,
    Output = 2,
    Container = 3,
    Armor = 4,
    OffHand = 5, // Amboss-Umbau, Teil B
    Outside = 6, // neben allen Fenstern: wegwerfen, was am Mauszeiger hängt
    Side0 = 8,   // 8–11: die Felder der Nebenfenster (SideWindows)
}

/// <summary>
/// Inhalt des geöffneten Blocks (Feuerstelle, Brenngrube, Gefäß) mit Glut und Fortschritt, jeweils 0..1.
/// <see cref="ContainerKind.None"/> heißt: geschlossen.
/// </summary>
/// <summary>
/// Offenes Fenster eines Blocks mit Inhalt, eines Karrens oder der Ausbeute eines Kadavers. <paramref name="Label"/> ergänzt den Titel,
/// <paramref name="Info"/> ist eine Zeile über den Zustand (Schmelze, fehlender Blasebalg …), <paramref name="Setting"/> und
/// <paramref name="Setting2"/> sind die Einstellungen (Schmiedestück, Truhen-Regel, Vorrat der Ausgabetruhe).
/// </summary>
public sealed record ContainerMsg(ContainerKind Kind, BlockPos Pos, ItemStack[] Slots, bool Lit, float Burn, float Progress, string Label = "",
    string Info = "", int Setting = 0, int Setting2 = 0, ContainerGauges Gauges = default) : IMessage
{
    public MessageType Type => MessageType.Container;

    public static ContainerMsg Closed => new(ContainerKind.None, default, [], false, 0, 0);

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Kind);
        w.Write(Pos);
        w.Write((byte)Slots.Length);
        foreach (var s in Slots) w.Write(s);
        w.Write(Lit);
        w.Write(Burn);
        w.Write(Progress);
        w.Write(Label);
        w.Write(Info);
        w.Write(Setting);
        w.Write(Setting2);
        Gauges.Write(w);
    }

    public static ContainerMsg Read(BinaryReader r)
    {
        var kind = (ContainerKind)r.ReadByte();
        var pos = r.ReadBlockPos();
        var slots = new ItemStack[r.ReadByte()];
        for (int i = 0; i < slots.Length; i++) slots[i] = r.ReadStack();
        return new ContainerMsg(kind, pos, slots, r.ReadBoolean(), r.ReadSingle(), r.ReadSingle(), r.ReadString(), r.ReadString(),
            r.ReadInt32(), r.ReadInt32(), ContainerGauges.Read(r));
    }

    public bool Equals(ContainerMsg? o) =>
        o is not null && Kind == o.Kind && Pos == o.Pos && Slots.SequenceEqual(o.Slots) && Lit == o.Lit && Burn == o.Burn && Progress == o.Progress
        && Label == o.Label && Info == o.Info && Setting == o.Setting && Setting2 == o.Setting2 && Gauges == o.Gauges;

    public override int GetHashCode() => HashCode.Combine(Kind, Pos, Slots.Length, Lit);
}

/// <summary>Wie es um das Feuer eines Ofens steht.</summary>
public enum HeatState : byte
{
    /// <summary>Der Block hat keine Hitze zu zeigen (oder es fehlt am Bauwerk, siehe <see cref="ContainerGauges.Incomplete"/>).</summary>
    None = 0,
    Burning = 1,
    /// <summary>Feuerstelle ohne Flamme, die noch Glut hat und neuen Brennstoff selbst entzündet.</summary>
    Embers = 2,
    Out = 3,
}

/// <summary>
/// Die Zahlen hinter der Zustandszeile eines Fensters. Das Fenster liest sie von hier und nicht aus dem Text der Zeile, damit ein
/// geänderter Wortlaut auf dem Server nichts verstellt. <c>default</c> heißt: nichts zu zeigen.
/// </summary>
/// <param name="Heat">Feuerzustand; <see cref="HeatState.None"/>, wenn der Block keine Temperatur zeigt.</param>
/// <param name="Temperature">Temperatur des Ofens in °C.</param>
/// <param name="FireMax">Bis zu welcher Temperatur das brennende Feuer heiß wird (0, wenn unbekannt oder aus).</param>
/// <param name="Incomplete">Am Bauwerk fehlt etwas (Mauer, Abstich, Gebläse …); das Fenster sagt dann „noch nicht betriebsbereit“. Beim Elektroherd: kein Strom.</param>
/// <param name="Melted">Wie weit das Metall im Tiegel geschmolzen ist, 0..1 (1: flüssig).</param>
/// <param name="MeltCopper">Einheiten Kupfer im Schmelzofen.</param>
/// <param name="MeltTin">Einheiten Zinn im Schmelzofen.</param>
/// <param name="MeltBronze">Einheiten Bronze im Schmelzofen.</param>
/// <param name="MeltCapacity">Wie viele Einheiten der Schmelzofen fasst.</param>
/// <param name="MeltCost">Wie viele Einheiten die eingelegte Gussform braucht (0: keine Form).</param>
/// <param name="Progress2">Herd: Fortschritt von Topf B, 0..1 (Topf A steht in <see cref="ContainerMsg.Progress"/>).</param>
public readonly record struct ContainerGauges(HeatState Heat = HeatState.None, float Temperature = 0, float FireMax = 0, bool Incomplete = false,
    float Melted = 0, int MeltCopper = 0, int MeltTin = 0, int MeltBronze = 0, int MeltCapacity = 0, int MeltCost = 0,
    float Progress2 = 0)
{
    public int MeltUnits => MeltCopper + MeltTin + MeltBronze;

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Heat);
        w.Write(Temperature);
        w.Write(FireMax);
        w.Write(Incomplete);
        w.Write(Melted);
        w.Write(MeltCopper);
        w.Write(MeltTin);
        w.Write(MeltBronze);
        w.Write(MeltCapacity);
        w.Write(MeltCost);
        w.Write(Progress2);
    }

    public static ContainerGauges Read(BinaryReader r) => new((HeatState)r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean(),
        r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle());
}

/// <summary>Klick auf ein Feld. Button: 0 links, 1 rechts, 2 Umschalt+links (schnell verschieben).</summary>
/// <param name="Layout">Zu welchem Stand die Nummer des Feldes gehört (<see cref="InventoryUpdateMsg.Layout"/>).</param>
public sealed record ClickSlotMsg(SlotArea Area, byte Slot, byte Button, int Layout = 0) : IMessage
{
    public MessageType Type => MessageType.ClickSlot;
    public void Write(BinaryWriter w) { w.Write((byte)Area); w.Write(Slot); w.Write(Button); w.Write(Layout); }
    public static ClickSlotMsg Read(BinaryReader r) => new((SlotArea)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt32());
}

/// <summary>Legt die Zutaten eines Rezepts aus dem Inventar ins Herstellraster.</summary>
/// <summary>
/// Gegenstände am Mauszeiger über mehrere Felder ziehen und verteilen. Links: gleichmäßig aufteilen, rechts: je eines.
/// </summary>
public sealed record SpreadSlotsMsg(bool OneEach, (SlotArea Area, byte Slot)[] Slots, int Layout = 0) : IMessage
{
    public const int MaxSlots = 64;

    public MessageType Type => MessageType.SpreadSlots;

    public void Write(BinaryWriter w)
    {
        w.Write(OneEach);
        int n = System.Math.Min(Slots.Length, MaxSlots);
        w.Write((byte)n);
        for (int i = 0; i < n; i++) { w.Write((byte)Slots[i].Area); w.Write(Slots[i].Slot); }
        w.Write(Layout);
    }

    public static SpreadSlotsMsg Read(BinaryReader r)
    {
        bool one = r.ReadBoolean();
        int n = System.Math.Min((int)r.ReadByte(), MaxSlots);
        var slots = new (SlotArea, byte)[n];
        for (int i = 0; i < n; i++) slots[i] = ((SlotArea)r.ReadByte(), r.ReadByte());
        return new SpreadSlotsMsg(one, slots, r.ReadInt32());
    }
}

/// <summary>Einstellung im offenen Fenster ändern (siehe <see cref="SettingKey"/>).</summary>
public sealed record ContainerSettingMsg(SettingKey Key, int Value) : IMessage
{
    public MessageType Type => MessageType.ContainerSetting;
    public void Write(BinaryWriter w) { w.Write((byte)Key); w.Write(Value); }
    public static ContainerSettingMsg Read(BinaryReader r) => new((SettingKey)r.ReadByte(), r.ReadInt32());
}

public enum SettingKey : byte
{
    AnvilRecipe = 0,        // Wert: Kennung des Schmiedestücks
    ChestRule = 1,          // Wert: ItemCategory; bei „nur eine Sorte“ gilt, was am Mauszeiger hängt
    OutputItem = 2,         // Sorte der Ausgabetruhe = was am Mauszeiger hängt (leer: keine)
    OutputAmount = 3,       // Wert: Änderung der Vorratsmenge
    FineryTarget = 4,       // Hochofen-Weg B, Teil 3: Frischherd, 0 Schmiedeeisen, 1 Stahl
    ArmorCombine = 5,       // Rüstungsständer: die Teile dieser Zone (ArmorPiece) zu einem Stück verbinden
    ArmorRepair = 6,        // Rüstungsständer: abgenutzte Teile mit Material aus dem Inventar flicken
    ClimateTarget = 70,     // Klimagerät, Wert: Wunschtemperatur in °C
    MachineProgram = 180,   // Fräsmaschine und Fertigungszentrum, Wert: Nummer des Bearbeitungsrezepts (MachiningJob.Id)
}

/// <summary>
/// Eine Stelle der Regel im offenen Steuerkasten ändern. Zahlen kommen als Schritt, nicht als Wert: So geht bei schnellen Klicks keiner
/// verloren. Was nicht passt, weist der Server ab (<see cref="ControlRule.With"/>).
/// </summary>
public sealed record ControlEditMsg(ControlField Field, int Value) : IMessage
{
    public MessageType Type => MessageType.ControlEdit;
    public void Write(BinaryWriter w) { w.Write((byte)Field); w.Write(Value); }
    public static ControlEditMsg Read(BinaryReader r) => new((ControlField)r.ReadByte(), r.ReadInt32());
}

/// <summary>Ein Hammerschlag auf den Amboss (Linksklick mit dem Hammer in der Hand).</summary>
public sealed record AnvilHitMsg(BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.AnvilHit;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static AnvilHitMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>
/// Klick ins Raster des Lagerbretts. Mit leerem Mauszeiger: <paramref name="Button"/> 0 ganzer Stapel an den Zeiger, 1 halber Stapel,
/// 2 (Umschalt) ins Inventar. Hängt etwas am Zeiger, wird es eingelagert (0 alles, 1 eines).
/// </summary>
public sealed record TerminalClickMsg(ushort ItemId, int Data, byte Button, int Extra = 0, byte Hue = 0) : IMessage
{
    public MessageType Type => MessageType.TerminalClick;
    public void Write(BinaryWriter w) { w.Write(ItemId); w.Write(Data); w.Write(Button); w.Write(Extra); w.Write(Hue); }
    public static TerminalClickMsg Read(BinaryReader r) => new(r.ReadUInt16(), r.ReadInt32(), r.ReadByte(), r.ReadInt32(), r.ReadByte());
}

/// <summary>Knopf „Alles einlagern“: der Inhalt der Taschen ohne Schnellleiste kommt ins Lager.</summary>
public sealed record TerminalStoreAllMsg : IMessage
{
    public MessageType Type => MessageType.TerminalStoreAll;
    public void Write(BinaryWriter w) { }
    public static TerminalStoreAllMsg Read(BinaryReader r) => new();
}

/// <summary>Gegenstand im Lagerbuch oben anheften oder lösen.</summary>
public sealed record TerminalPinMsg(ushort ItemId) : IMessage
{
    public MessageType Type => MessageType.TerminalPin;
    public void Write(BinaryWriter w) => w.Write(ItemId);
    public static TerminalPinMsg Read(BinaryReader r) => new(r.ReadUInt16());
}

/// <summary>Ein Eintrag im Lagerbrett: Sorte, Abnutzung (bei Werkzeugen), Gesamtmenge, wann zuletzt eingelagert (Spieltage).</summary>
public readonly record struct TerminalEntry(ushort ItemId, int Data, long Count, double LastStored, int Extra = 0, byte Hue = 0);

/// <summary>
/// Inhalt aller verbundenen Truhen für das offene Lagerbrett. <paramref name="Tier"/>: 1 Lagerbrett, 2 Lagerbuch, 3 Lagerkontor.
/// <see cref="Tier"/> 0 heißt: geschlossen.
/// </summary>
public sealed record TerminalMsg(BlockPos Pos, byte Tier, TerminalEntry[] Entries, ushort[] Pinned, int Chests) : IMessage
{
    public MessageType Type => MessageType.Terminal;

    public static TerminalMsg Closed => new(default, 0, [], [], 0);

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Tier);
        w.Write(Entries.Length);
        foreach (var e in Entries) { w.Write(e.ItemId); w.Write(e.Data); w.Write(e.Count); w.Write(e.LastStored); w.Write(e.Extra); w.Write(e.Hue); }
        w.Write((ushort)Pinned.Length);
        foreach (var p in Pinned) w.Write(p);
        w.Write(Chests);
    }

    public static TerminalMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        byte tier = r.ReadByte();
        int n = r.ReadInt32();
        if (n < 0 || n > 100_000) throw new InvalidDataException("Zu viele Einträge");
        var entries = new TerminalEntry[n];
        for (int i = 0; i < n; i++) entries[i] = new TerminalEntry(r.ReadUInt16(), r.ReadInt32(), r.ReadInt64(), r.ReadDouble(), r.ReadInt32(), r.ReadByte());
        var pinned = new ushort[r.ReadUInt16()];
        for (int i = 0; i < pinned.Length; i++) pinned[i] = r.ReadUInt16();
        return new TerminalMsg(pos, tier, entries, pinned, r.ReadInt32());
    }

    public bool Equals(TerminalMsg? o) =>
        o is not null && Pos == o.Pos && Tier == o.Tier && Entries.SequenceEqual(o.Entries) && Pinned.SequenceEqual(o.Pinned) && Chests == o.Chests;

    public override int GetHashCode() => HashCode.Combine(Pos, Tier, Entries.Length);
}

public sealed record FillRecipeMsg(ushort RecipeId, bool Many = false) : IMessage
{
    public MessageType Type => MessageType.FillRecipe;
    public void Write(BinaryWriter w) { w.Write(RecipeId); w.Write(Many); }
    public static FillRecipeMsg Read(BinaryReader r) => new(r.ReadUInt16(), r.ReadBoolean());
}

/// <summary>
/// Ausnehmen eines Kadavers: beim Drücken der rechten Maustaste <paramref name="Finish"/> = false, nach der nötigen
/// Haltezeit true. Der Server prüft, ob wirklich so lange gehalten wurde.
/// </summary>
public sealed record ButcherMsg(int EntityId, bool Finish) : IMessage
{
    public MessageType Type => MessageType.Butcher;
    public void Write(BinaryWriter w) { w.Write(EntityId); w.Write(Finish); }
    public static ButcherMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean());
}

/// <summary>
/// Jagd: beim Drücken der rechten Maustaste mit Bogen oder Speer <paramref name="Release"/> = false (spannen, ausholen), beim
/// Loslassen true mit der Blickrichtung. Der Server misst die Zeit dazwischen.
/// </summary>
public sealed record ShootMsg(bool Release, float Yaw, float Pitch) : IMessage
{
    public MessageType Type => MessageType.Shoot;
    public void Write(BinaryWriter w) { w.Write(Release); w.Write(Yaw); w.Write(Pitch); }
    public static ShootMsg Read(BinaryReader r) => new(r.ReadBoolean(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>
/// Waschpfanne auswaschen: beim Drücken der rechten Maustaste <paramref name="Finish"/> = false, nach der Haltezeit true.
/// Der Server prüft Zeit, Pfanne und Wasser.
/// </summary>
public sealed record PanMsg(bool Finish) : IMessage
{
    public MessageType Type => MessageType.Pan;
    public void Write(BinaryWriter w) => w.Write(Finish);
    public static PanMsg Read(BinaryReader r) => new(r.ReadBoolean());
}

public enum WorkActionKind : byte
{
    Select = 0,     // A = Vorlage
    Remove = 1,     // A = x, B = y, C = Schicht, D = Pinsel
    Add = 2,        // wie Remove
    CopyLayer = 3,  // C = Schicht: Schicht darunter übertragen
    Auto = 4,       // Klopfen, Schnitzen und Formen von selbst: ein Schlag oder Pinselstrich im Takt, der Server wählt die Würfel (AutoWork)
}

/// <summary>Am Werkstück am Boden arbeiten (Feuerstein klopfen, Ton formen).</summary>
public sealed record WorkActionMsg(WorkActionKind Action, BlockPos Pos, int A = 0, int B = 0, int C = 0, int D = 1) : IMessage
{
    public MessageType Type => MessageType.WorkAction;
    public void Write(BinaryWriter w) { w.Write((byte)Action); w.Write(Pos); w.Write((short)A); w.Write((byte)B); w.Write((byte)C); w.Write((byte)D); }
    public static WorkActionMsg Read(BinaryReader r)
    {
        var action = (WorkActionKind)r.ReadByte();
        var pos = r.ReadBlockPos();
        int a = r.ReadInt16();
        return new(action, pos, action == WorkActionKind.Select ? WorkpieceMsg.Number(a) : a, r.ReadByte(), r.ReadByte(), r.ReadByte());
    }
}

/// <summary>
/// Stand eines Werkstücks am Boden, an alle Spieler. <paramref name="Kind"/> None = weg. <paramref name="Recipe"/> −1 = noch keine Vorlage.
/// <paramref name="Cells"/> sind die Würfel als Bits (siehe <see cref="Workpiece.Pack"/>). <paramref name="Choose"/>: Der Empfänger soll
/// die Vorlagen zur Wahl sehen (gerade hingelegt oder angeklickt).
/// </summary>
public sealed record WorkpieceMsg(BlockPos Pos, WorkKind Kind, int Recipe, byte[] Cells, bool Choose = false) : IMessage
{
    public MessageType Type => MessageType.WorkState;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write((byte)Kind); w.Write((short)Recipe); w.Write((ushort)Cells.Length); w.Write(Cells); w.Write(Choose); }
    public static WorkpieceMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        var kind = (WorkKind)r.ReadByte();
        int recipe = Number(r.ReadInt16());
        int n = r.ReadUInt16();
        var cells = r.ReadBytes(n);
        return new WorkpieceMsg(pos, kind, recipe, cells, r.ReadBoolean());
    }

    /// <summary>Nummer einer Vorlage aus zwei Bytes: Die ab 32768 kommen negativ an, −1 heißt „keine“.</summary>
    internal static int Number(int read) => read < -1 ? (ushort)read : read;
}

/// <summary>
/// Amboss-Umbau, Teil A: was auf einem Amboss liegt, an alle Spieler. <paramref name="Voxels"/> gepackt (<see cref="AnvilWork.Pack"/>),
/// leer = nichts mehr darauf.
/// </summary>
public sealed record AnvilMsg(BlockPos Pos, ItemStack Item, int Recipe, byte[] Voxels, int Turns = 0) : IMessage
{
    public MessageType Type => MessageType.AnvilState;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Item); w.Write((short)Recipe); w.Write((byte)Turns); w.Write((ushort)Voxels.Length); w.Write(Voxels); }
    public static AnvilMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        var item = r.ReadStack();
        int recipe = r.ReadInt16();
        int turns = r.ReadByte();
        int n = r.ReadUInt16();
        return new AnvilMsg(pos, item, recipe, r.ReadBytes(n), turns);
    }
}

/// <summary>
/// Vintage-Treue 6: Was in der Welt auf einem Block zu sehen ist (Töpferware am Boden und in der Brenngrube, Topf oder Tiegel auf der
/// Feuerstelle), an alle Spieler. Leer = nichts mehr zu sehen. Wie die Stücke aussehen, sagt <see cref="Meshing.Models.Shown"/>.
/// </summary>
/// <param name="Spots">Regal und Schrank aus Teilen: je Feld die Lage (<see cref="World.ShelfSpot"/>, gepackt); sonst null.</param>
public sealed record DisplayMsg(BlockPos Pos, ItemStack[] Items, int[]? Spots = null) : IMessage
{
    public MessageType Type => MessageType.Display;
    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write((byte)Items.Length); // das Gomoku-Brett zeigt 225 Felder, hier ist kein Bit frei
        w.Write(Spots is not null);
        foreach (var s in Items) w.Write(s);
        for (int i = 0; Spots is not null && i < Items.Length; i++) if (!Items[i].IsEmpty) w.Write(Spots[i]);
    }

    public static DisplayMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        var items = new ItemStack[r.ReadByte()];
        bool placed = r.ReadBoolean();
        for (int i = 0; i < items.Length; i++) items[i] = r.ReadStack();
        if (!placed) return new DisplayMsg(pos, items);
        var spots = new int[items.Length];
        for (int i = 0; i < items.Length; i++) if (!items[i].IsEmpty) spots[i] = r.ReadInt32();
        return new DisplayMsg(pos, items, spots);
    }
}

/// <summary>Schild beschriften: vier Zeilen, mit <c>\n</c> getrennt. Der Server kürzt und säubert (<see cref="Signs.Clean"/>).</summary>
public sealed record EditSignMsg(BlockPos Pos, string Text) : IMessage
{
    public MessageType Type => MessageType.EditSign;
    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Text);
    }

    public static EditSignMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadString());
}

/// <summary>Text eines Schilds, leer = keiner mehr. <paramref name="Edit"/>: Der Empfänger darf ihn jetzt schreiben, das Fenster geht auf.</summary>
public sealed record SignTextMsg(BlockPos Pos, string Text, bool Edit = false) : IMessage
{
    public MessageType Type => MessageType.SignText;
    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Text);
        w.Write(Edit);
    }

    public static SignTextMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadString(), r.ReadBoolean());
}

public enum SmithActionKind : byte
{
    Select = 0,    // Recipe = Vorlage
    Hammer = 1,    // X, Y = Säule, Layer = getroffener Würfel, Mode = Schlagen/Stauchen/Trennen/Von selbst, Dir = Richtung beim Stauchen
    AddIngot = 2,  // einen heißen Barren aus dem Inventar nachlegen
    TakeOff = 3,   // das Stück vom Amboss nehmen
    Close = 4,     // Vorlagenwahl geschlossen
    Rotate = 5,    // Amboss-Umbau, Teil C: das Stück um 90° drehen
}

/// <summary>Am Amboss schmieden (Umbau Schritt 3; seit dem Amboss-Umbau, Teil C, in der Welt am Amboss <paramref name="Pos"/>).</summary>
public sealed record SmithActionMsg(SmithActionKind Action, BlockPos Pos, int X = 0, int Y = 0, int Layer = -1, SmithMode Mode = SmithMode.Hit,
    int Dir = 0, int Recipe = 0) : IMessage
{
    public MessageType Type => MessageType.SmithAction;
    public void Write(BinaryWriter w)
    {
        w.Write((byte)Action); w.Write(Pos); w.Write((byte)X); w.Write((byte)Y); w.Write((sbyte)Layer); w.Write((byte)Mode); w.Write((byte)Dir);
        w.Write((short)Recipe);
    }
    public static SmithActionMsg Read(BinaryReader r) =>
        new((SmithActionKind)r.ReadByte(), r.ReadBlockPos(), r.ReadByte(), r.ReadByte(), r.ReadSByte(), (SmithMode)r.ReadByte(), r.ReadByte(), r.ReadInt16());
}

/// <summary>
/// Vorlagenwahl am Amboss. <paramref name="Open"/> falsch = Fenster zu. <paramref name="Item"/> ist, was auf dem Amboss liegt (mit Temperatur).
/// <paramref name="Recipe"/> und <paramref name="Heights"/> sind seit dem Amboss-Umbau, Teil C, immer −1 und leer (das Stück zeigt die Welt).
/// </summary>
public sealed record SmithStateMsg(bool Open, BlockPos Anvil, ItemStack Item, int Recipe, byte[] Heights) : IMessage
{
    public MessageType Type => MessageType.SmithState;
    public void Write(BinaryWriter w)
    {
        w.Write(Open); w.Write(Anvil); w.Write(Item); w.Write((short)Recipe);
        w.Write((ushort)Heights.Length); w.Write(Heights);
    }
    public static SmithStateMsg Read(BinaryReader r)
    {
        bool open = r.ReadBoolean();
        var pos = r.ReadBlockPos();
        var item = r.ReadStack();
        int recipe = r.ReadInt16();
        int n = r.ReadUInt16();
        return new SmithStateMsg(open, pos, item, recipe, r.ReadBytes(n));
    }
}

/// <summary>Das Spiel möchte die Nährstoffe des angeschauten Ackers wissen.</summary>
public sealed record InspectSoilMsg(BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.InspectSoil;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static InspectSoilMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Nährstoffe eines Ackers (je 0–100) und sein natürliches Niveau.</summary>
public sealed record SoilInfoMsg(BlockPos Pos, byte N, byte P, byte K, byte Natural, byte Moisture = 0) : IMessage
{
    public MessageType Type => MessageType.SoilInfo;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(N); w.Write(P); w.Write(K); w.Write(Natural); w.Write(Moisture); }
    public static SoilInfoMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
}

/// <summary>Pilzzucht: Was wächst in diesem Block (für das Infofeld)?</summary>
public sealed record InspectShroomsMsg(BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.InspectShrooms;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static InspectShroomsMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Antwort darauf; Art 0: nichts.</summary>
public sealed record ShroomInfoMsg(BlockPos Pos, ShroomInfo Info) : IMessage
{
    public MessageType Type => MessageType.ShroomInfo;
    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Info.Kind);
        w.Write((byte)Info.Stage);
        w.Write(Info.Days);
        w.Write((byte)Info.Stops);
        w.Write(Info.Left);
        w.Write(Info.Fruits);
    }
    public static ShroomInfoMsg Read(BinaryReader r) => new(r.ReadBlockPos(), new(r.ReadUInt16(), (ShroomStage)r.ReadByte(), r.ReadSingle(), (ShroomStop)r.ReadByte(), r.ReadSByte(), r.ReadByte()));
}

/// <summary>Rechtsklick auf ein Tier (füttern), einen Kadaver (ausnehmen) oder Knochen (aufsammeln).</summary>
/// <summary>Rechtsklick auf ein Ding; <paramref name="Shift"/>: mit Umschalt (Karren anspannen).</summary>
public sealed record UseEntityMsg(int EntityId, bool Shift = false) : IMessage
{
    public MessageType Type => MessageType.UseEntity;
    public void Write(BinaryWriter w) { w.Write(EntityId); w.Write(Shift); }
    public static UseEntityMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean());
}

/// <summary>
/// Antwort auf <see cref="CloseInventoryMsg"/>: Ab hier stammt jede Fenstermeldung von danach. Was der Client vorher bekommt, war noch
/// unterwegs und darf das geschlossene Fenster nicht wieder öffnen.
/// </summary>
public sealed record InventoryClosedMsg : IMessage
{
    public MessageType Type => MessageType.InventoryClosed;
    public void Write(BinaryWriter w) { }
    public static InventoryClosedMsg Read(BinaryReader r) => new();
}

/// <summary>Inventarfenster geschlossen: Raster und Mauszeiger zurück ins Inventar.</summary>
public sealed record CloseInventoryMsg : IMessage
{
    public MessageType Type => MessageType.CloseInventory;
    public void Write(BinaryWriter w) { }
    public static CloseInventoryMsg Read(BinaryReader r) => new();
}

public sealed record TeleportMsg(Vec3d Position) : IMessage
{
    public MessageType Type => MessageType.Teleport;
    public void Write(BinaryWriter w) => w.Write(Position);
    public static TeleportMsg Read(BinaryReader r) => new(r.ReadVec3d());
}

/// <summary>Spielzeit in Spieltagen, damit alle Uhren gleich gehen; <paramref name="Rate"/> ist das Tempo (1, im Zeitraffer beim Schlafen mehr).</summary>
public sealed record TimeMsg(double TotalDays, float Rate = 1) : IMessage
{
    public MessageType Type => MessageType.Time;
    public void Write(BinaryWriter w) { w.Write(TotalDays); w.Write(Rate); }
    public static TimeMsg Read(BinaryReader r) => new(r.ReadFinite(), System.Math.Clamp(r.ReadFiniteSingle(), 1, 200));
}

/// <summary>Der Server legt den Spieler schlafen (auf den Schlafplatz bei <paramref name="Pos"/>, Kopfende zu <paramref name="Facing"/>) oder weckt ihn.</summary>
public sealed record SleepMsg(bool Sleeping, BlockPos Pos, byte Facing) : IMessage
{
    public MessageType Type => MessageType.Sleep;
    public void Write(BinaryWriter w) { w.Write(Sleeping); w.Write(Pos); w.Write(Facing); }
    public static SleepMsg Read(BinaryReader r) => new(r.ReadBoolean(), r.ReadBlockPos(), (byte)(r.ReadByte() & 3));
}

/// <summary>Ein anderer Spieler legt sich schlafen (Kopfende zu <paramref name="Facing"/>) oder steht auf: seine Figur liegt dann oder steht wieder.</summary>
public sealed record PlayerSleepMsg(int PlayerId, bool Sleeping, byte Facing) : IMessage
{
    public MessageType Type => MessageType.PlayerSleep;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Sleeping); w.Write(Facing); }
    public static PlayerSleepMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean(), (byte)(r.ReadByte() & 3));
}

/// <summary>Der Spieler will aufstehen (er hat sich bewegt oder geklickt).</summary>
public sealed record WakeUpMsg : IMessage
{
    public MessageType Type => MessageType.WakeUp;
    public void Write(BinaryWriter w) { }
    public static WakeUpMsg Read(BinaryReader r) => new();
}

public enum ChatKind : byte
{
    Player,   // ein Spieler schreibt
    System,   // Meldung des Servers (beigetreten, verlassen)
    Reply,    // Antwort auf einen Befehl, nur für den Absender
    Private,  // Privatnachricht (PrivateChatMsg); nur zum Zeigen, der Server schickt sie nicht als ChatMsg
}

/// <summary>
/// Der Server meldet, welche Bandrolle der Spieler mit dem Bandverbinder als Anfang gemerkt hat (<paramref name="Active"/>), oder dass er sie
/// vergessen hat (die Auswahl ist am Spieler, nicht in der Welt); das Spiel hebt die Rolle mit einem Rahmen hervor.
/// </summary>
public sealed record BandLinkMsg(bool Active, BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.BandLink;
    public void Write(BinaryWriter w) { w.Write(Active); w.Write(Pos); }
    public static BandLinkMsg Read(BinaryReader r) => new(r.ReadBoolean(), r.ReadBlockPos());
}

public sealed record ChatMsg(ChatKind Kind, string Text) : IMessage
{
    public MessageType Type => MessageType.Chat;
    public void Write(BinaryWriter w) { w.Write((byte)Kind); w.Write(Text); }
    public static ChatMsg Read(BinaryReader r) => new((ChatKind)r.ReadByte(), r.ReadString());
}

// ---------- Überleben (Spiel an Server) ----------

/// <summary>
/// Rechtsklick auf einen Block, etwa Beeren pflücken; <paramref name="Sneak"/> = mit Umschalt (abstellen, nachlegen). <paramref name="Spot"/>:
/// welche Stelle des Blocks gemeint ist (<see cref="World.PlaceSpot"/>), danach richtet sich der Platz im Regal. <paramref name="Many"/>: mit Strg, vom
/// Haufen viele auf einmal; <paramref name="Face"/>: die angeklickte Seite (Nummern wie <c>PowerNet.Dirs</c>). Beide stehen in den vier freien Bits der
/// Stelle, so bleibt die Nachricht gleich lang. <paramref name="Fine"/>: im Regal und im Schrank aus Teilen, was genau gemeint ist (<see cref="World.ShelfClick"/>), sonst 0.
/// </summary>
public sealed record UseBlockMsg(BlockPos Pos, bool Sneak, World.PlaceSpot Spot, bool Many = false, byte Face = UseBlockMsg.NoFace, int Fine = 0) : IMessage
{
    /// <summary>Die Seite ist nicht bekannt.</summary>
    public const byte NoFace = 6;

    public UseBlockMsg(BlockPos pos, bool sneak = false) : this(pos, sneak, World.PlaceSpot.None) { }
    public MessageType Type => MessageType.UseBlock;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Sneak); w.Write((ushort)(Spot.Pack() | (Face < NoFace ? Face + 1 : 0) << 12 | (Many ? 1 << 15 : 0))); w.Write(Fine); }

    public static UseBlockMsg Read(BinaryReader r)
    {
        var (pos, sneak, bits) = (r.ReadBlockPos(), r.ReadBoolean(), r.ReadUInt16());
        int face = bits >> 12 & 7;
        return new(pos, sneak, World.PlaceSpot.Unpack(bits), bits >> 15 != 0, face is >= 1 and <= NoFace ? (byte)(face - 1) : NoFace, r.ReadInt32());
    }
}

/// <summary>Lagerbrett aus dem Feld <paramref name="Slot"/> an die Seite <paramref name="Face"/> (PowerNet-Richtung) einer Lagerleitung setzen.</summary>
public sealed record AttachToPipeMsg(BlockPos Pos, byte Face, byte Slot) : IMessage
{
    public MessageType Type => MessageType.AttachToPipe;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Face); w.Write(Slot); }
    public static AttachToPipeMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadByte());
}

/// <summary>
/// Umbau Schritt 7: mit dem Meißel (gewähltes Feld) und dem Hammer (Nebenhand) auf den Würfel (X, Y, Z) des Blocks schlagen; heraus fällt
/// der Würfel der Breite <paramref name="Width"/> (1, 2, 4 oder 8), an ihrem Raster ausgerichtet.
/// </summary>
public sealed record ChiselMsg(BlockPos Pos, byte X, byte Y, byte Z, byte Width) : IMessage
{
    public MessageType Type => MessageType.Chisel;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(X); w.Write(Y); w.Write(Z); w.Write(Width); }
    public static ChiselMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
}

/// <summary>Umbau Schritt 7: neue Form des gemeißelten Blocks an der Stelle (Bits nach Chiseled.Index; leer = keine Form).</summary>
public sealed record ChiselShapeMsg(BlockPos Pos, byte[] Bits, sbyte Water = -1) : IMessage
{
    public MessageType Type => MessageType.ChiselShape;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Bits.Length); w.Write(Bits); w.Write(Water); }

    public static ChiselShapeMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        int n = r.ReadInt32();
        if (n != 0 && n != Chiseled.Bytes) throw new InvalidDataException($"Form mit {n} Bytes");
        var bits = r.ReadBytes(n);
        sbyte water = r.ReadSByte(); // Teil 4: Wasserstufe im Block, −1 = trocken
        if (water < -1 || water > BlockIds.WaterFlowLevels) throw new InvalidDataException($"Wasserstufe {water}");
        return new ChiselShapeMsg(pos, bits, water);
    }
}

/// <summary>Freileitungen, die dazukommen und wegfallen. <paramref name="Reset"/>: alle bisherigen vergessen (beim Beitreten).</summary>
public sealed record WiresMsg(bool Reset, Wire[] Added, Wire[] Removed) : IMessage
{
    public MessageType Type => MessageType.Wires;

    public void Write(BinaryWriter w)
    {
        w.Write(Reset);
        WriteList(w, Added);
        WriteList(w, Removed);
    }

    private static void WriteList(BinaryWriter w, Wire[] wires)
    {
        w.Write(wires.Length);
        foreach (var x in wires) { w.Write(x.A); w.Write(x.FormA); w.Write(x.B); w.Write(x.FormB); }
    }

    public static WiresMsg Read(BinaryReader r) => new(r.ReadBoolean(), ReadList(r), ReadList(r));

    private static Wire[] ReadList(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n is < 0 or > Protocol.MaxFrameSize / 16) throw new InvalidDataException($"{n} Freileitungen");
        var list = new List<Wire>(System.Math.Min(n, 1024));
        for (int i = 0; i < n; i++)
        {
            var a = r.ReadBlockPos();
            ushort formA = r.ReadUInt16();
            var b = r.ReadBlockPos();
            ushort formB = r.ReadUInt16();
            if (!Overheads.IsEnd(formA) || !Overheads.IsEnd(formB)) throw new InvalidDataException($"Freileitung zwischen {formA} und {formB}");
            list.Add(Wire.Of(a, formA, b, formB));
        }
        return list.ToArray();
    }
}

/// <summary>Das Ende, von dem der Spieler gerade eine Freileitung spannt (<paramref name="Active"/>), oder keins mehr.</summary>
public sealed record WireStartMsg(bool Active, BlockPos Pos, ushort Form) : IMessage
{
    public MessageType Type => MessageType.WireStart;
    public void Write(BinaryWriter w) { w.Write(Active); w.Write(Pos); w.Write(Form); }
    public static WireStartMsg Read(BinaryReader r) => new(r.ReadBoolean(), r.ReadBlockPos(), r.ReadUInt16());
}

/// <summary>
/// Ernte-Portal am Schaltkasten <paramref name="Core"/>: wohin das Feld liegt, wie breit es ist (0: das Portal ist weg), wo es steht und wohin es
/// fährt. Dazwischen rechnet das Spiel selbst weiter (<see cref="Estate.Step"/>).
/// </summary>
public sealed record GantryMsg(BlockPos Core, byte Facing, byte Width, GantryPose Pose, GantryPose Target, bool Moving) : IMessage
{
    public MessageType Type => MessageType.Gantry;

    public void Write(BinaryWriter w)
    {
        w.Write(Core);
        w.Write(Facing);
        w.Write(Width);
        WritePose(w, Pose);
        WritePose(w, Target);
        w.Write(Moving);
    }

    private static void WritePose(BinaryWriter w, GantryPose p) { w.Write(p.Along); w.Write(p.Across); w.Write(p.Arm); }

    private static GantryPose ReadPose(BinaryReader r) => new(Finite(r.ReadDouble()), Finite(r.ReadDouble()), Finite(r.ReadDouble()));

    private static double Finite(double x) => double.IsFinite(x) ? x : throw new InvalidDataException("Stellung des Ernte-Portals");

    public static GantryMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (byte)(r.ReadByte() & 3), r.ReadByte(), ReadPose(r), ReadPose(r), r.ReadBoolean());
}

/// <summary>Konstruktionsblock an der Stelle: sein Eintrag mit dem Kabel (<see cref="Constructs"/>), 0 = keiner.</summary>
public sealed record InlayMsg(BlockPos Pos, byte Value) : IMessage
{
    public MessageType Type => MessageType.Inlay;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Value); }

    public static InlayMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        byte value = r.ReadByte();
        return Constructs.IsInlay(value) ? new InlayMsg(pos, value) : throw new InvalidDataException($"Konstruktionsblock mit Eintrag {value}");
    }
}

/// <summary>Handmühle von Hand drehen (Vintage-Treue 5): solange die rechte Maustaste auf dem Läuferstein gehalten wird, wiederholt.</summary>
public sealed record GrindMsg(BlockPos Pos) : IMessage
{
    public MessageType Type => MessageType.Grind;
    public void Write(BinaryWriter w) => w.Write(Pos);
    public static GrindMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>
/// Anzünden durch Halten (Feuerbohrer oder Fackel): beim Drücken der rechten Maustaste <paramref name="Finish"/> = false, nach der
/// Haltezeit true. Der Server prüft Zeit, Werkzeug und Ziel.
/// </summary>
public sealed record IgniteMsg(BlockPos Pos, bool Finish) : IMessage
{
    public MessageType Type => MessageType.Ignite;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Finish); }
    public static IgniteMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBoolean());
}

public sealed record EatMsg(byte Slot) : IMessage
{
    public MessageType Type => MessageType.Eat;
    public void Write(BinaryWriter w) => w.Write(Slot);
    public static EatMsg Read(BinaryReader r) => new(r.ReadByte());
}

/// <summary>
/// Heilmittel an einem anderen Spieler anwenden (Verband, Umschlag, Salbe): das Feld <paramref name="Slot"/> des Anwenders, der andere Spieler
/// <paramref name="PlayerId"/>. Der Server prüft Ziel, Abstand, Leben und Gegenstand (<see cref="Items.HealingOthers"/>).
/// </summary>
public sealed record HealOtherMsg(int PlayerId, byte Slot) : IMessage
{
    public MessageType Type => MessageType.HealOther;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Slot); }
    public static HealOtherMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte());
}

/// <summary>Amboss-Umbau, Teil B: gewähltes Feld der Schnellleiste mit der Nebenhand tauschen (Taste X).</summary>
public sealed record SwapHandsMsg : IMessage
{
    public MessageType Type => MessageType.SwapHands;
    public void Write(BinaryWriter w) { }
    public static SwapHandsMsg Read(BinaryReader r) => new();
}

public sealed record RespawnMsg : IMessage
{
    public MessageType Type => MessageType.Respawn;
    public void Write(BinaryWriter w) { }
    public static RespawnMsg Read(BinaryReader r) => new();
}

/// <summary>Gegenstand aus einem Feld fallen lassen (einen oder den ganzen Stapel).</summary>
public sealed record DropItemMsg(byte Slot, bool WholeStack, int Layout = 0) : IMessage
{
    public MessageType Type => MessageType.DropItem;
    public void Write(BinaryWriter w) { w.Write(Slot); w.Write(WholeStack); w.Write(Layout); }
    public static DropItemMsg Read(BinaryReader r) => new(r.ReadByte(), r.ReadBoolean(), r.ReadInt32());
}

public sealed record AttackMsg(int EntityId) : IMessage
{
    public MessageType Type => MessageType.Attack;
    public void Write(BinaryWriter w) => w.Write(EntityId);
    public static AttackMsg Read(BinaryReader r) => new(r.ReadInt32());
}

// ---------- Überleben (Server an Spiel) ----------

/// <param name="Temperature">Luft, mit der der Körper des Spielers rechnet: draußen die Luft, in einem beheizten oder gekühlten Raum die des Raums.</param>
/// <param name="Smoke">Unterseite des Rauchs in dem Raum, in dem der Spieler steht, als Höhe in der Welt; 0 ohne Rauch.</param>
/// <param name="Outside">Luft ohne Raum an der Stelle des Spielers.</param>
/// <param name="Inside">Luft in seinem Raum, wie der Fühler am Steuerkasten sie misst; ohne Raum wie <paramref name="Outside"/>.</param>
/// <param name="Place">Ob er in einem Raum steht, und in was für einem.</param>
/// <param name="Healing">So schnell heilen Wunden gerade von selbst, 1 = wie im Stehen; 0, wenn gar nicht (leerer Magen).</param>
/// <param name="HungerRate">Womit der Hunger gerade malgenommen wird (Rüstung, Sitzen, Schlafen, Eis, harter Winter), ohne die Bewegung; 1 = gewöhnlich.</param>
/// <param name="Washed">Noch so viele Spielstunden frisch gewaschen, auf ganze aufgerundet.</param>
/// <param name="Loss">Wodurch sein Raum nach draußen am meisten Wärme verliert, mit dem Anteil <paramref name="LossShare"/> (0 bis 1).</param>
public sealed record PlayerStatsMsg(float Health, float MaxHealth, float Satiety, float[] Nutrients, float Air, float MaxAir, float Temperature,
    float BodyTemperature = Server.Vitals.NormalBodyTemperature, float Felt = 0, float Drunk = 0, float Regen = 0, float Refreshed = 0, float Smoke = 0,
    float Outside = 0, float Inside = 0, World.RoomKind Place = World.RoomKind.Outdoors, float Healing = 1, float HungerRate = 1, float Wetness = 0,
    Content.HeatLoss Loss = Content.HeatLoss.None, float LossShare = 0, float Washed = 0) : IMessage
{
    public MessageType Type => MessageType.PlayerStats;

    // Die vier Raumarten brauchen zwei Bit, in den sechs darüber steht die Nässe: So bleibt die Nachricht so lang wie zuvor
    private const int WetSteps = 63, PlaceBits = 2;

    public void Write(BinaryWriter w)
    {
        w.Write(Health); w.Write(MaxHealth); w.Write(Satiety);
        w.Write((byte)Nutrients.Length);
        foreach (float n in Nutrients) w.Write(n);
        w.Write(Air); w.Write(MaxAir); w.Write(Temperature); w.Write(BodyTemperature); w.Write(Felt); w.Write(Drunk); w.Write(Regen); w.Write(Refreshed); w.Write(Smoke);
        w.Write(Outside); w.Write(Inside); w.Write((byte)((int)Place | (int)System.Math.Round(System.Math.Clamp(Wetness, 0, 1) * WetSteps) << PlaceBits));
        w.Write(Healing); w.Write(HungerRate);
        w.Write((byte)Loss); w.Write((byte)System.Math.Round(System.Math.Clamp(LossShare, 0, 1) * 100)); w.Write((byte)System.Math.Ceiling(System.Math.Clamp(Washed, 0, 255)));
    }

    public static PlayerStatsMsg Read(BinaryReader r)
    {
        float health = r.ReadFiniteSingle(), max = r.ReadFiniteSingle(), satiety = r.ReadFiniteSingle();
        var nutrients = new float[r.ReadByte()];
        for (int i = 0; i < nutrients.Length; i++) nutrients[i] = r.ReadFiniteSingle();
        float air = r.ReadFiniteSingle(), maxAir = r.ReadFiniteSingle(), temperature = r.ReadFiniteSingle(), body = r.ReadFiniteSingle(), felt = r.ReadFiniteSingle(), drunk = r.ReadFiniteSingle(),
            regen = r.ReadFiniteSingle(), refreshed = r.ReadFiniteSingle(), smoke = r.ReadFiniteSingle(), outside = r.ReadFiniteSingle(), inside = r.ReadFiniteSingle();
        int place = r.ReadByte();
        return new(health, max, satiety, nutrients, air, maxAir, temperature, body, felt, drunk, regen, refreshed, smoke, outside, inside,
            (World.RoomKind)(place & (1 << PlaceBits) - 1), r.ReadFiniteSingle(), r.ReadFiniteSingle(), (place >> PlaceBits) / (float)WetSteps, (Content.HeatLoss)r.ReadByte(), r.ReadByte() / 100f, r.ReadByte());
    }

    // Felder vergleichen statt Verweise, damit Tests gleiche Inhalte als gleich sehen.
    public bool Equals(PlayerStatsMsg? other) =>
        other is not null && Health == other.Health && MaxHealth == other.MaxHealth && Satiety == other.Satiety &&
        Nutrients.SequenceEqual(other.Nutrients) && Air == other.Air && MaxAir == other.MaxAir && Temperature == other.Temperature &&
        BodyTemperature == other.BodyTemperature && Felt == other.Felt && Regen == other.Regen && Refreshed == other.Refreshed && Smoke == other.Smoke &&
        Outside == other.Outside && Inside == other.Inside && Place == other.Place && Healing == other.Healing && HungerRate == other.HungerRate && Wetness == other.Wetness && Loss == other.Loss && LossShare == other.LossShare && Washed == other.Washed;

    public override int GetHashCode() => HashCode.Combine(Health, Satiety, Temperature);
}

public sealed record PlayerHurtMsg(float Amount, byte Cause) : IMessage
{
    public MessageType Type => MessageType.PlayerHurt;
    public void Write(BinaryWriter w) { w.Write(Amount); w.Write(Cause); }
    public static PlayerHurtMsg Read(BinaryReader r) => new(r.ReadFiniteSingle(), r.ReadByte());
}

/// <summary>
/// Der Spieler ist gestorben; <paramref name="Lives"/> Leben hat er noch (−1: unbegrenzt, 0: Er steht nicht mehr auf). Kommt noch einmal, wenn sich
/// das ändert, solange er tot ist.
/// </summary>
public sealed record DeathMsg(string Text, int Lives = -1) : IMessage
{
    public MessageType Type => MessageType.Death;
    public void Write(BinaryWriter w) { w.Write(Text); w.Write(Lives); }
    public static DeathMsg Read(BinaryReader r) => new(r.ReadString(), r.ReadInt32());
}

/// <param name="Look">Gegenstand am Boden oder im Flug: was man ihm darüber hinaus ansieht (<see cref="Items.HeldLook"/>). Tier, Kadaver und Knochen: Rasse und Stimmung (<see cref="BeastLook"/>).</param>
public sealed record EntitySpawnMsg(int Id, EntityKind Kind, Vec3d Position, float Yaw, ushort ItemId, ushort Count, int Look = 0) : IMessage
{
    public MessageType Type => MessageType.EntitySpawn;
    public void Write(BinaryWriter w) { w.Write(Id); w.Write((byte)Kind); w.Write(Position); w.Write(Yaw); w.Write(ItemId); w.Write(Count); w.Write(Look); }
    public static EntitySpawnMsg Read(BinaryReader r) =>
        new(r.ReadInt32(), (EntityKind)r.ReadByte(), r.ReadVec3d(), r.ReadFiniteSingle(), r.ReadUInt16(), r.ReadUInt16(), r.ReadInt32());
}

public readonly record struct EntityMove(int Id, Vec3d Position, float Yaw);

/// <summary>Neue Positionen vieler Dinge auf einmal.</summary>
public sealed record EntityMovesMsg(EntityMove[] Moves) : IMessage
{
    public MessageType Type => MessageType.EntityMoves;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Moves.Length);
        foreach (var m in Moves) { w.Write(m.Id); w.Write(m.Position); w.Write(m.Yaw); }
    }

    public static EntityMovesMsg Read(BinaryReader r)
    {
        var moves = new EntityMove[r.ReadUInt16()];
        for (int i = 0; i < moves.Length; i++) moves[i] = new EntityMove(r.ReadInt32(), r.ReadVec3d(), r.ReadFiniteSingle());
        return new(moves);
    }

    public bool Equals(EntityMovesMsg? other) => other is not null && Moves.SequenceEqual(other.Moves);
    public override int GetHashCode() => Moves.Length;
}

public sealed record EntityRemoveMsg(int Id) : IMessage
{
    public MessageType Type => MessageType.EntityRemove;
    public void Write(BinaryWriter w) => w.Write(Id);
    public static EntityRemoveMsg Read(BinaryReader r) => new(r.ReadInt32());
}

public sealed record EntityHurtMsg(int Id) : IMessage
{
    public MessageType Type => MessageType.EntityHurt;
    public void Write(BinaryWriter w) => w.Write(Id);
    public static EntityHurtMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Ein Tier oder Monster holt aus; nach der Zeit aus <see cref="Figures.AnimalMotion.TimesOf"/> trifft der Schlag. Nur zum Ansehen.</summary>
public sealed record EntityStrikeMsg(int Id) : IMessage
{
    public MessageType Type => MessageType.EntityStrike;
    public void Write(BinaryWriter w) => w.Write(Id);
    public static EntityStrikeMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>
/// Ein Schlag, Hieb oder Schnitt auf etwas, das in der Welt liegt: Das Werkzeug in der Hand hat gerade getroffen. <paramref name="Slot"/> ist das Stück am Boden,
/// <see cref="Block"/> meint den Block selbst (Stamm). Zeit, Werkzeug und Ziel prüft der Server.
/// </summary>
public sealed record HandworkMsg(BlockPos Pos, byte Slot) : IMessage
{
    public const byte Block = 255;

    /// <summary>Der Block selbst, aber nicht spalten, sägen oder schälen, sondern eine Kerbe für Pilzbrut schneiden (<see cref="ShroomLogs"/>).</summary>
    public const byte Notch = 254;

    public MessageType Type => MessageType.Handwork;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Slot); }
    public static HandworkMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
}

/// <summary>Stoß bei einem Treffer: das Spiel addiert die Geschwindigkeit zum Spieler.</summary>
public sealed record KnockbackMsg(Vec3d Velocity) : IMessage
{
    public MessageType Type => MessageType.Knockback;
    public void Write(BinaryWriter w) => w.Write(Velocity);
    public static KnockbackMsg Read(BinaryReader r) => new(r.ReadVec3d());
}
