using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Strom: ein Artikel über Erzeugen, Leiten und Speichern, einer über Lampen und Geräte. Alle Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ElectricPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string W(double watts) => $"{watts:0} W";
        // so viel bleibt von 100 W nach so vielen Blöcken Kabel übrig
        static string Left(CableKind k, int blocks) => $"{100 * System.Math.Pow(1 - k.Loss, blocks):0} %";
        static int Wind(int sets, int perSet) => (int)System.Math.Round(sets * perSet * Winds.MeanForce);

        var bulb = ElectricLamps.Kinds[0];
        double steam = Electrics.SteamWattsPerForce * Mechanics.SteamEnginePower;
        string Source(string name, int force) => $"{name}|{force}|{W(Electrics.DynamoWattsPerForce * System.Math.Min(force, Electrics.DynamoMaxForce))}";
        var cables = Cables.Kinds.Select(k => k.First).ToArray();
        var lamps = ElectricLamps.Kinds.Select(k => k.First).ToArray();

        // ---------------- Strom ----------------
        yield return new LexiconPage("guide:strom", Power, "Strom",
            [
                LexiconPart.Text("Strom (Elektrizität) bringt Licht ohne Feuer und treibt Geräte an. Es gibt zwei Wege dorthin: Der Dynamo nutzt Räder, die schon stehen. Das ist wenig, kostet aber nie wieder etwas. Der Dampfgenerator macht ein Mehrfaches, solange Kohle und Wasser reichen. Beide dürfen an dieselbe Leitung."),
                LexiconPart.Heading("Der Einstieg: Dynamo am Rad"),
                LexiconPart.List(
                    "Den Dynamo direkt an ein Wasserrad, einen Windrotor oder eine Achse setzen. Seine Welle dreht sich beim Setzen dorthin.",
                    $"Je Kraft macht er {W(Electrics.DynamoWattsPerForce)}. Er nimmt nur Kraft, die gerade übrig ist: Laufen Maschinen an derselben Achse, gehen sie vor.",
                    "Ein Kabel daneben, eine Lampe ans andere Ende: fertig."),
                LexiconPart.Table(
                    "Quelle|Kraft|Strom",
                    Source("Kleines Wasserrad", Rotors.SmallWaterMax),
                    Source("Großes Wasserrad", Rotors.LargeWaterMax),
                    Source($"{N(BlockIds.Windmill)}, voll besegelt", Wind(Rotors.SmallSailSets, Rotors.SmallPowerPerSet)),
                    Source($"{N(BlockIds.WindmillLarge)}, voll besegelt", Wind(Rotors.LargeSailSets, Rotors.LargePowerPerSet)),
                    $"{N(BlockIds.SteamEngine)} mit Dampfgenerator|{Mechanics.SteamEnginePower}|{W(steam)}"),
                LexiconPart.Heading("Mehr Strom: Dampfgenerator"),
                LexiconPart.List(
                    "Direkt an eine Dampfmaschine setzen, nicht an eine Achse.",
                    $"Je Kraft {W(Electrics.SteamWattsPerForce)}, zusammen bis {W(steam)}: so viel wie {steam / (Electrics.DynamoWattsPerForce * Rotors.SmallWaterMax):0} kleine Wasserräder. Geht das Feuer aus oder fehlt Wasser, kommt nichts mehr."),
                LexiconPart.Heading("Kabel"),
                LexiconPart.List(
                    "Kabel liegen am Boden, an der Wand oder an der Decke. Sie verbinden sich von selbst mit allem Strom daneben, auch um eine Kante herum.",
                    "Unterwegs geht Strom verloren, mit jedem Block ein wenig. Bessere Kabel verlieren weniger und tragen mehr. Kurze Wege sparen, außer beim Supraleiterkabel der Moderne: Es verliert gar nichts.",
                    "Durch eine Mauer führt die Kabeldurchführung. Sie ersetzt einen Mauerblock und verliert nichts.",
                    "Der Stromschalter hängt an der Wand in der Leitung. Rechtsklick trennt, was dahinter liegt, oder schaltet es wieder ein."),
                LexiconPart.Table([
                    "Kabel|trägt höchstens|nach 20 Blöcken kommen an|nach 100 Blöcken",
                    .. Cables.Kinds.Select(k => $"{k.Name}|{W(k.MaxWatts)}|{Left(k, 20)}|{Left(k, 100)}")]),
                LexiconPart.Heading("Weite Strecken: Strommasten und Freileitung"),
                LexiconPart.List(
                    $"Ein Strommast ist {Overheads.PoleHeight} Blöcke hoch und braucht festen Boden. Das Kabel kommt an seinen Fuß. Der Isolator ist das Gegenstück am Haus: Er hängt an Wand oder Decke und gibt den Strom an alles daneben weiter, auch an ein Kabel in der Wand dahinter.",
                    $"Nimm die Freileitung in die Hand und klicke rechts auf einen Mast, dann auf den nächsten. Der Draht spannt sich und läuft vom letzten Mast in deiner Hand weiter, so gehst du die ganze Reihe ab. Zum Aufhören etwas anderes in die Hand nehmen.",
                    $"Zwischen zwei Enden dürfen höchstens {Overheads.MaxSpan} Blöcke liegen, und nichts darf im Weg stehen. Ist es zu weit, wird der Draht in deiner Hand rot. Ein Stück Freileitung reicht für {Overheads.BlocksPerPiece} Blöcke.",
                    $"An einem Ende hängen höchstens {Overheads.MaxWires} Drähte. So zweigt die Leitung ab.",
                    $"Sie trägt bis {W(Overheads.MaxWatts)} und verliert auf 100 Blöcken nur {Overheads.Loss(100) * 100:0} %. Für kurze Wege im Haus bleiben Kabel einfacher.",
                    "Noch einmal auf dieselben zwei Enden geklickt, kommt der Draht wieder herunter. Fällt ein Mast, liegen seine Drähte als Gegenstand am Boden.",
                    "Ein Kraftwerk am anderen Ende läuft weiter, auch wenn du weit weg bist. Bau es nah an den letzten Mast, höchstens etwa 30 Blöcke daneben."),
                LexiconPart.Recipes(ItemIds.OverheadWire, BlockIds.PowerPole, BlockIds.Insulator),
                LexiconPart.Heading("Kabel in der Wand: der Konstruktionsblock"),
                LexiconPart.List(
                    "Ein offener Rahmen, so groß wie ein Block. Rechtsklick mit einem Kabel legt es hinein. Es verbindet sich nach allen sechs Seiten, mit dem Verlust seiner Art.",
                    "Rechtsklick mit einem Block verkleidet ihn: Stein, Erde, Holz, Ziegel und Lehm gehen, Geräte und Behälter nicht. Der Rahmen wird dann zu diesem Block, mit allen Eigenschaften. Eine Kellerwand aus Granit bleibt eine Kellerwand.",
                    "Der Rahmen lässt sich meißeln, vorher oder nachher. Ein Block, den man danach einsetzt, nimmt die Form an. In eine Rille bis zur Mitte schaut das Kabel heraus. Dicht bleibt die Wand, solange kein Loch ganz hindurchgeht.",
                    "Lampen, Geräte und Türantriebe an der Wand holen sich den Strom direkt aus ihr. Ein Stromschalter an der Wand schaltet das Kabel dahinter.",
                    "Abbauen nimmt erst die Verkleidung ab, der Rahmen mit dem Kabel bleibt. Ein Rechtsklick mit leerer Hand holt das Kabel heraus. Mit Umschalt setzt man Blöcke an den Rahmen statt hinein."),
                LexiconPart.Heading("Wer zuerst Strom bekommt"),
                LexiconPart.List(
                    "Zuerst die Geräte und Lampen, die der Quelle am nächsten sind. Reicht der Strom nicht für alle, bekommen die hinteren zu wenig: Sie gehen aus oder werden langsamer.",
                    "Fehlt etwas, springen die Akkus ein.",
                    "Geladen werden Akkus nur mit dem, was danach noch übrig ist."),
                LexiconPart.Heading("Akku"),
                LexiconPart.List(
                    $"Eine Batterie für Nacht und Flaute. Voll versorgt sie zehn Glühlampen {ItemCatalog.BulbMinutes(10):0} Minuten lang.",
                    $"Sie lädt mit höchstens {W(Electrics.BatteryChargeWatts)} (leer bis voll in {Electrics.BatteryCapacity / Electrics.BatteryChargeWatts / 60:0} Minuten) und gibt höchstens {W(Electrics.BatteryGiveWatts)} ab.",
                    "Die vier Lämpchen außen zeigen, wie voll sie ist. Mehrere Akkus an einer Leitung zählen zusammen.",
                    "Beim Abbauen geht die Ladung verloren."),
                LexiconPart.Text("Rechtsklick auf Dynamo, Dampfgenerator, Akku oder Elektromotor zeigt, was im ganzen Netz erzeugt und verbraucht wird, was in die Akkus geht und was in den Kabeln verloren geht."),
                LexiconPart.Heading("Herstellen"),
                LexiconPart.Recipes([ItemIds.Coil, BlockIds.Dynamo, .. cables, BlockIds.PowerSwitch, BlockIds.CableDuct, BlockIds.Construct, BlockIds.Battery, BlockIds.SteamGenerator]),
                LexiconPart.See("guide:stromgeraete", "guide:raeder", "guide:dampf"),
            ],
            [ItemIds.Coil, BlockIds.Dynamo, BlockIds.SteamGenerator, .. cables, BlockIds.CableDuct, BlockIds.Construct, BlockIds.PowerSwitch, BlockIds.Battery,
                BlockIds.PowerPole, BlockIds.Insulator, ItemIds.OverheadWire]);

        // ---------------- Lampen und Geräte ----------------
        yield return new LexiconPage("guide:stromgeraete", Power, "Elektrische Lampen und Geräte",
            [
                LexiconPart.Text("Jedes Gerät braucht selbst ein Kabel an einer Seite: Geräte geben den Strom nicht an das nächste weiter. Bekommt eines zu wenig, geht es aus oder wird langsamer, bis wieder genug da ist."),
                LexiconPart.Table(
                    "Gerät|braucht",
                    $"{N(BlockIds.DoorDrive)}|{W(Electrics.DoorDriveWatts)}",
                    $"{N(BlockIds.Fridge)}|{W(Electrics.FridgeWatts)}",
                    $"{N(BlockIds.Freezer)}|{W(Stainless.FreezerWatts)}",
                    $"{N(BlockIds.RadioBoard)}|{W(Electrics.RadioWatts)}",
                    $"{N(BlockIds.Charger)}|{W(Electrics.ChargerWatts)} beim Laden",
                    $"{N(BlockIds.ElectricStove)}|{W(Electrics.StoveWattsPerPot)} je Topf",
                    $"{N(Content.EpochIds.Induction)}|{W(Stoves.ByKey(Stoves.InductionKey).WattsPerPot)} je Topf",
                    $"{N(BlockIds.ElectricFurnace)}|{W(Electrics.FurnaceWatts)}",
                    $"{N(BlockIds.MillingMachine)}|{W(MachineTools.MillWatts)} beim Fräsen",
                    $"{N(BlockIds.MachiningCenter)}|{W(MachineTools.CenterWatts)}, leer {W(MachineTools.CenterIdleWatts)}",
                    $"{N(BlockIds.ElectricMotor)}|{W(Electrics.MotorWattsPerForce)} je Kraft, leer {W(Electrics.MotorIdleWatts)}"),
                LexiconPart.Heading("Lampen"),
                LexiconPart.Text($"Elektrische Lampen brennen nicht ab, und Regen macht ihnen nichts aus. Ein Stromschalter in der Leitung macht sie aus. Wo es heller als {Entities.Darkness.MaxLight} ist, bleiben Monster weg."),
                LexiconPart.Text("Rechtsklick mit leerer Hand schaltet eine einzelne Lampe aus und wieder an."),
                LexiconPart.Table([
                    "Lampe|Licht von 15|hält Monster fern (Blöcke)|braucht|wo",
                    .. ElectricLamps.Kinds.Select(k => $"{k.Name}|{k.Light}|{k.SafeRadius}|{W(k.Watts)}|"
                        + string.Join(", ", new[] { k.Floor ? "Boden" : null, k.Wall ? "Wand" : null, k.Ceiling ? "Decke" : null }.Where(x => x is not null)) + (k.Tall ? ", zwei Blöcke hoch" : ""))]),
                LexiconPart.Recipes(lamps),
                LexiconPart.Heading("Türantrieb"),
                LexiconPart.List(
                    "Er hängt an einer Wand und bewegt alle Türen, Falltüren, Zauntore und Hubtore direkt um sich herum, auch Doppeltüren. Am besten sitzt er über der Tür oder daneben. Von einem Hubtor muss er nur einen Block berühren.",
                    $"Kommt ein Spieler auf {Electrics.DoorDriveRange:0} Blöcke heran, geht die Tür auf. Ist eine Sekunde lang niemand mehr da, geht sie zu. Steht noch ein Tier oder ein Karren darin, wartet er.",
                    "Beim Hubtor zählt der nächste Teil der Öffnung. Eine Falltür geht auf, wenn jemand dicht darunter oder darüber ist, aber nie unter dir: Wer auf ihr oder an ihrem Rand steht, öffnet sie selbst.",
                    "Monster und Tiere lösen ihn nicht aus. Wer schläft, auch nicht.",
                    "Stellst du die Tür selbst, bleibt sie so, bis du weggehst und wiederkommst.",
                    "Ein Hebel daneben geht vor: Umgelegt hält er die Tür offen, der Antrieb ruht. Zurückgelegt schließt er sie, und der Antrieb arbeitet wieder, sobald jemand neu herankommt.",
                    "Soll die Tür zu bleiben, trenne den Strom mit einem Stromschalter. Ohne Strom bleibt sie, wie sie steht, und lässt sich von Hand öffnen."),
                LexiconPart.Recipes(BlockIds.DoorDrive),
                LexiconPart.Heading("Funkbrett"),
                LexiconPart.List(
                    $"Ein Lagerbrett ohne Leitung: Es findet alle Truhen, Vorratsgefäße, Kühlschränke, Gefriertruhen, Annahme- und Ausgabetruhen, die höchstens {Electrics.RadioRange} Blöcke entfernt sind, in jeder Richtung, auch durch Wände.",
                    "Es kann alles, was das Lagerhaus kann: suchen, sortieren, einlagern, entnehmen und herstellen. Annahme- und Ausgabetruhen, Lagerzugänge und Lagermelder im Umkreis arbeiten mit.",
                    "Hängt eine Lagerleitung daran, zählt dazu, was sie erreicht, auch weiter weg.",
                    "Ungeöffnete alte Truhen in Ruinen findet es nicht.",
                    "Ohne Strom steht im Fenster „Kein Strom“, und das Lager bleibt leer. Verloren geht nichts."),
                LexiconPart.Recipes(BlockIds.RadioBoard),
                LexiconPart.Heading("Elektromotor"),
                LexiconPart.List(
                    $"Er macht aus Strom wieder Kraft, dort, wo kein Rad steht: bis {Electrics.MotorMaxForce} Kraft an der Welle an seiner Rückseite.",
                    "Er gibt nur so viel, wie die Maschinen an der Achse gerade brauchen.",
                    $"Je Kraft braucht er {W(Electrics.MotorWattsPerForce)}, ein Dynamo macht aus derselben Kraft nur {W(Electrics.DynamoWattsPerForce)}. Im Kreis gewinnt man also nichts."),
                LexiconPart.Recipes(BlockIds.ElectricMotor),
                LexiconPart.Heading("Elektroofen, Kühlschrank und Elektroherd"),
                LexiconPart.List(
                    "Der Elektroofen schmilzt ohne Feuer, Tiegel und Gussform: Erz hinein, Barren heraus. Mit zu wenig Strom wird er langsamer. Klumpen, Erzkristalle und Bronze nimmt er nicht. Im Feld „Zugabe“ liegt, was mit eingeschmolzen wird: Koks zu Quarz und Chromit, Ferrochrom zum Stahl.",
                    $"Der Kühlschrank hat {ContainerRules.FridgeSlots} Felder und hält {Farming.FridgeTemperature:0} °C, egal wie warm es draußen ist: Essen verdirbt darin nur mit {Farming.FridgeRate * 100:0} % der Geschwindigkeit wie im Gepäck. Ohne Strom ist er eine gewöhnliche Truhe.",
                    "Hängt der Kühlschrank am Lager (Leitung oder Funkbrett), kommt Verderbliches beim Einlagern zuerst hinein, anderes gar nicht. Noch vor ihm kommt eine kalte Gefriertruhe, nach ihm Eisschrank und Eistruhe mit Eis.",
                    $"Der Elektroherd ist nur zum Kochen da. Er holt sich die Zutaten ohne Leitung aus allen Vorräten bis {Stoves.PantryReach} Blöcke weit; mehr dazu bei den Kochherden."),
                LexiconPart.Table([
                    "Elektroofen: hinein|heraus|Sekunden bei vollem Strom",
                    .. Mechanics.Recipes.Where(r => r.Machine == ContainerKind.ElectricFurnace).Select(r => $"{r.InputCount} × {N(r.Input)}{(r.ExtraCount > 0 ? $" + {r.ExtraCount} × {N(r.Extra)}" : "")}|{r.OutputCount} × {N(r.Output)}|{r.Seconds:0}")]),
                LexiconPart.Recipes(BlockIds.ElectricFurnace, BlockIds.Fridge, BlockIds.ElectricStove),
                LexiconPart.Heading("Elektrowerkzeuge und Ladestation"),
                LexiconPart.List(
                    $"Bohrhammer und Kettensäge arbeiten schneller als jedes Werkzeug von Hand. Voll reicht der Bohrhammer für {ElectricItems.DrillCharge} Schläge, die Kettensäge für {ElectricItems.SawCharge}.",
                    $"Der Bohrhammer treibt sich durch gewachsenen Fels und Erz: Hinter dem getroffenen Block nimmt er bis zu {ElectricItems.DrillDepth} weitere derselben Art mit.",
                    $"Die Kettensäge fällt mit einem Baum bis zu {ElectricItems.SawTrees} Nachbarbäume, die höchstens {ElectricItems.SawReach} Blöcke daneben stehen.",
                    "Jeder Block kostet dabei einen Schlag Ladung. Was gebaut wurde, bleibt stehen. Mit Schleichen nehmen beide nur, worauf du zielst.",
                    "Sie zerbrechen nie. Ist die Ladung leer, taugen sie nur noch so viel wie die bloße Hand: Fels und Stämme geben dann nicht nach.",
                    $"Die Ladestation füllt sie wieder: {ElectricItems.ChargePerSecond:0} Schläge je Sekunde bei vollem Strom. Auch Erzscanner, Stirnlampe, Druckluftharpune und Betäubungsgewehr laden dort."),
                LexiconPart.Recipes(ItemIds.PowerDrill, ItemIds.Chainsaw, BlockIds.Charger),
                LexiconPart.Text("Spaten, Freischneider, Heckenschere, Winkelschleifer, Schrauber und Kernbohrer mit Akku haben ihre eigene Seite."),
                LexiconPart.See("guide:akkugeraete", "guide:strom", "guide:edelstahl", "guide:lager", "guide:kochherde", "guide:licht", "guide:stirnlampe", "guide:erzscanner", "guide:maschinen"),
            ],
            [
                .. lamps, BlockIds.ElectricMotor, BlockIds.DoorDrive, BlockIds.RadioBoard, BlockIds.ElectricFurnace, BlockIds.Fridge, BlockIds.Charger,
                ItemIds.PowerDrill, ItemIds.Chainsaw, // der Elektroherd gehört zu den Kochherden
            ]);
    }
}
