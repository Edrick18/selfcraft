using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> LifePages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        string[] epochs = ["Steinzeit", .. EpochNames.Skip(1)];

        // ---------------- Schlafen ----------------
        var spots = Sleeping.Spots.Where(s => !s.Upper).ToArray();
        var spotRows = spots
            .Select(s => $"{s.Name}|{epochs[s.Epoch]}|{s.Warmth:0} °C|{s.Hunger * 100:0} %|{s.Recovery:0.0}|{Sleeping.MostTired * s.Efficiency:0.0} h|{(s.SetsSpawn ? "ja" : "nein")}{(s.Reusable ? "" : ", hält nur eine Nacht")}")
            .Prepend("Schlafplatz|Zeit|wärmt|Hunger|Heilung|Schlaf bis|Wiedereinstieg").ToArray();

        yield return new LexiconPage("guide:schlafen", Life, "Schlafen",
            [
                LexiconPart.Text($"Schlafen geht nur, wenn man müde ist: nach etwa {Sleeping.TiredEnough / Sleeping.TirednessPerHour:0} Stunden auf den Beinen, bei Tag wie bei Nacht. Solange alle lebenden Spieler schlafen, läuft die Zeit {Sleeping.TimeScale:0}-mal so schnell. Öfen und Maschinen laufen dabei mit: Sie kommen so weit voran und brauchen so viel Brennstoff wie in derselben Zeit im Wachen."),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    "Säcke und Betten sind zwei Blöcke lang und liegen in Blickrichtung. Sie brauchen zwei freie Blöcke hintereinander auf festem Grund.",
                    "Stockbetten brauchen darüber ebenfalls Platz und haben zwei Liegen.",
                    "Eine Hängematte hängt zwischen zwei festen Wänden (an Kopf und Fuß), höchstens drei Blöcke über Boden oder Wasser. Ohne Wand fällt sie herunter."),
                LexiconPart.Heading("Schlafen und Aufstehen"),
                LexiconPart.List(
                    "Rechtsklick auf den Schlafplatz legt dich hin.",
                    "Zum Aufstehen eine Bewegungstaste, die Leertaste, Umschalt oder eine Maustaste drücken (erst loslassen, dann drücken).",
                    $"Nicht möglich, solange du nicht müde bist, der Platz besetzt ist, Gefahr in {Sleeping.DangerRange:0} Blöcken Nähe lauert, die Sättigung unter {Sleeping.WakeHungry:0} liegt oder dir zu kalt ist.",
                    "Man wacht auf, wenn man ausgeschlafen ist, je besser der Platz, desto länger (Spalte „Schlaf bis“, bei voller Müdigkeit), außerdem mit leerem Magen, bei großer Kälte, bei Gefahr oder wenn der Schlafplatz weg ist.",
                    "Im Schlaf zehrt man weniger, heilt je nach Schlafplatz schneller, und der Platz wärmt."),
                LexiconPart.Heading("Wiedereinstieg"),
                LexiconPart.Text("Wer in einem Bett mit „ja“ in der Tabelle schläft, steht nach dem Tod dort wieder auf. Ist das Bett weg oder zugebaut, beginnt man am Weltanfang."),
                LexiconPart.Text($"Das Truhenbett hat am Fußende eine Truhe mit {Sleeping.ByKey("chest_bed").Storage} Feldern (Rechtsklick dort). Geschlafen wird mit Rechtsklick auf das Kopfteil."),
                .. OutfitBedParts(), // Guides.Outfit.cs
                .. Content.LatePages.BedParts(),
                LexiconPart.Table(spotRows),
                LexiconPart.Recipes(spots.Select(s => s.First).ToArray()),
                LexiconPart.See("guide:wetter", "guide:licht", "guide:heilen", "guide:steuerung"),
            ],
            [.. spots.Select(s => s.First)]);

        // ---------------- Licht ----------------
        var lampRows = Lamps.Kinds
            .Select(k => $"{k.Name}|{epochs[k.Epoch]}|{k.Light}|{k.SafeRadius}|{string.Join(", ", new[] { k.Floor ? "Boden" : null, k.Wall ? "Wand" : null, k.Ceiling ? "Decke" : null }.Where(x => x is not null))}{(k.Tall ? ", zwei Blöcke hoch" : "")}")
            .Prepend($"{N(BlockIds.OilLamp)}|Steinzeit|{BlockRegistry.Get(BlockIds.OilLamp).LightEmission}|{BlockRegistry.Get(BlockIds.OilLamp).LightEmission - 8}|Boden, Wand, Decke")
            .Prepend("Lampe|Zeit|Licht von 15|hält Monster fern (Blöcke)|wo").ToArray();
        var lampItems = Lamps.Kinds.Select(k => k.First).ToArray();
        var holderItems = TorchHolders.Kinds.Append(TorchHolders.Brass).Select(k => k.First).ToArray();
        var madeHolders = TorchHolders.Kinds.Where(k => k.Metal is not null).Append(TorchHolders.Brass).Select(k => k.First).ToArray();

        yield return new LexiconPage("guide:licht", Life, "Licht",
            [
                LexiconPart.Text($"Monster meiden das Licht. Wo es heller als {Entities.Darkness.MaxLight} von {LightRegion.MaxLight} ist, tauchen sie nicht auf, gehen nicht freiwillig hinein und greifen niemanden an, der dort steht. Licht schützt also dich und dein Lager, solange du sie nicht angreifst. Wölfe und Bären stört es nicht."),
                LexiconPart.Heading("Fackel"),
                LexiconPart.List(
                    "Aus Trockengras und einem Stock wird eine unangezündete Fackel. Statt des Grases geht auch ein Schilfhalm.",
                    $"Anzünden: die unangezündete Fackel in die Hand, die rechte Maustaste {GameServer.LightTorchSeconds:0} Sekunden auf eine brennende Feuerstelle, einen brennenden Herd (nicht Dampfherd) oder eine brennende Fackel halten. Der ganze Stapel brennt dann.",
                    "Eine gesetzte unangezündete Fackel zündet man mit Feuerbohrer oder brennender Fackel an (rechte Maustaste halten). Der Feuerbohrer klappt nur in einem von vier Versuchen.",
                    $"Eine gesetzte Fackel brennt {GameServer.TorchHours:0} Spielstunden, dann ist sie abgebrannt. Man zündet sie wie eine unangezündete wieder an; abgebaut gibt sie eine unangezündete Fackel.",
                    "Fackeln stehen am Boden oder an festen Wänden. Regen löscht sie unter freiem Himmel; wer mit der Fackel in der Hand untertaucht, löscht sie auch.",
                    $"Die brennende Fackel leuchtet auch in der Hand oder Nebenhand (Licht {BlockRegistry.Get(BlockIds.Torch).LightEmission}) und schützt dich dort genauso vor Monstern. Das gilt auch für brennende Lampen, die heller als {Entities.Darkness.MaxLight} sind."),
                LexiconPart.Recipes(BlockIds.TorchUnlit),
                LexiconPart.Heading("Fackelhalter"),
                LexiconPart.List(
                    "Ein Fackelhalter hängt an einer festen Wand. Rechtsklick mit einer Fackel steckt sie hinein, Rechtsklick mit leerer Hand nimmt sie wieder heraus.",
                    "Im Halter brennt die Fackel ewig. Nur Nässe löscht sie: Regen unter freiem Himmel oder Wasser über oder neben dem Halter.",
                    "Eine erloschene Fackel im Halter zündet man mit Feuerbohrer oder brennender Fackel an (rechte Maustaste halten). An einer brennenden zündet man auch die Fackeln in der Hand an.",
                    "Zwei Bleche, schräg zueinander ins Raster gelegt, geben zwei Halter, aus Kupfer, Bronze, Eisen oder Stahl; aus Zinn braucht es vier Barren.",
                    "Den alten Fackelhalter kann man nicht herstellen. Er hängt in den Ruinen und Bauwerken der Welt (Artikel Ruinen und Bauwerke)."),
                LexiconPart.Recipes(madeHolders),
                LexiconPart.Heading("Lampen"),
                LexiconPart.List(
                    "Die leere Öllampe füllst du mit Fett, Bienenwachs oder Leinöl.",
                    "Lampen brennen ewig und brauchen nichts nachzulegen. Um eine stehende Lampe gehst du herum, durch hängende und durch die an der Wand hindurch. Außer Gaslaterne und Radleuchter leuchten sie auch in der Hand.",
                    "Auf die Seite eines Blocks setzen: an die Wand. Unten an einen Block: an die Decke. Sonst auf den Boden, sofern die Lampe das kann.",
                    "Ohne Halt fallen sie als Gegenstand ab. Türen halten nichts.",
                    "Rechtsklick mit leerer Hand löscht eine Lampe, noch einer zündet sie wieder an.",
                    $"Der Radleuchter hängt leer und dunkel. Mit Kerzen in der Hand Rechtsklick steckt eine ein, bis {Lamps.MaxCandles}; eine leuchtet wie eine Kerze ({Lamps.LightWith(1)}), jede weitere eine Stufe heller bis {Lamps.LightWith(Lamps.MaxCandles)}. Abgebaut gibt er die Kerzen zurück. Die Zahlen in der Tabelle gelten für den vollen.",
                    "Elektrische Lampen brauchen ein Kabel, dafür kann man sie ausschalten (siehe Elektrische Lampen und Geräte)."),
                LexiconPart.Table(lampRows),
                LexiconPart.Heading("Laternen aus anderen Metallen"),
                LexiconPart.List(
                    "Laternen gibt es aus Kupfer, Bronze, Wismutbronze, Schwarzbronze, Messing, Eisen, Meteoreisen, Stahl, Silber, Gold, Elektrum, Wismut und Molybdochalkos, alle gleich hell. Gebaut werden sie wie die Eisenlaterne, mit dem Blech und den Nägeln ihres Metalls. Wo es davon kein Blech gibt, braucht es zwei Barren, und wo keine Nägel, irgendwelche.",
                    "Mit Futterblech reicht das Licht einen Block weiter: Rechtsklick mit einem Blech aus Silber oder Gold oder mit zwei Barren Elektrum auf eine gesetzte Laterne legt sie aus. Es geht auch gleich beim Bauen, mit dem Blech unter der Laterne. Das Futter bleibt darin.",
                    $"Die kleine Laterne gibt es in denselben Metallen. Sie braucht zwei Scheiben Glas oder Quarz statt vier und keine Nägel, leuchtet aber zwei Stufen dunkler (Licht {Lanterns.SmallLight}). Auch sie lässt sich auslegen.",
                    "Ein Reittier trägt jede Laterne am Hals: mit der Laterne in der Hand Rechtsklick auf das Tier."),
                LexiconPart.Show(Lanterns.Of(Metal.Copper).First, Lanterns.Of(Metal.Brass).First, Lanterns.Of(Metal.Silver).First, Lanterns.Of(Metal.Iron, Lining.Gold).First,
                    Lanterns.Of(Metal.Copper, small: true).First, Lanterns.Of(Metal.Gold, Lining.Silver, true).First),
                LexiconPart.Recipes([BlockIds.OilLamp, .. lampItems]),
                LexiconPart.See("guide:feuerstelle", "guide:stromgeraete", "guide:stirnlampe", "guide:leitern", "guide:schlafen", "guide:wetter", "guide:ruinen"),
            ],
            [BlockIds.Torch, BlockIds.TorchUnlit, BlockIds.OilLamp, ItemIds.OilLampEmpty, ItemIds.RawOilLamp, .. lampItems, .. holderItems]);

        // ---------------- Leitern ----------------
        var ladderKinds = Enum.GetValues<LadderKind>();
        var ladderItems = ladderKinds.Select(Ladders.ItemOf).ToArray();
        var ladderRows = ladderKinds
            .Select(k => $"{N(Ladders.ItemOf(k))}|{Ladders.Speed(k):0.0}|{(k == LadderKind.Rope ? "hängt" : k == LadderKind.Iron ? "steht oder hängt" : "steht")}")
            .Prepend("Leiter|Blöcke je Sekunde|steht oder hängt").ToArray();

        yield return new LexiconPage("guide:leitern", Life, "Leitern",
            [
                LexiconPart.Text("Leitern führen in Höhen und Tiefen und fangen Stürze ab."),
                LexiconPart.Heading("Klettern"),
                LexiconPart.List(
                    "Gegen die Leiter laufen (vorwärts) oder die Leertaste halten: hinauf. Mit der Leertaste etwas schneller.",
                    "Umschalt halten: hinunter.",
                    "Ohne Taste bleibt man hängen. Oben auf der Leiter steht man wie auf einer Stufe."),
                LexiconPart.Heading("Bauen"),
                LexiconPart.List(
                    "Jede Sprosse braucht Halt: eine Wand dahinter oder die Sprossen daneben, die Halt haben.",
                    "Stock- und Holzleiter stehen auf dem Boden und wachsen nach oben, auch ohne Wand.",
                    "Die Seilleiter hängt unter einer Decke oder an der Sprosse darüber und rollt sich nach unten aus.",
                    "Die Eisenleiter kann beides: stehen und hängen.",
                    "Mit einer Leiter in der Hand Rechtsklick auf eine Leiter: Sie wächst am Ende weiter (Stock-, Holz- und Eisenleiter nach oben, Seilleiter nach unten; ein Klick auf das oberste oder unterste Stück wählt dieses Ende). Mit Umschalt setzt man stattdessen normal.",
                    "Verliert eine Sprosse den Halt, fällt sie als Gegenstand ab."),
                LexiconPart.Table(ladderRows),
                LexiconPart.Recipes(ladderItems),
                LexiconPart.See("guide:licht", "guide:herstellen", "guide:steuerung"),
            ],
            ladderItems);

        // ---------------- Wetter, Kälte und Kleidung ----------------
        // alles für die Kleidungsfelder (alte Metallstiefel haben keines), nach Feld und darin nach Wärme
        var clothes = ItemRegistry.All.Where(d => d.Armor is not null && ArmorRules.SlotOf(d.Id) >= ArmorRules.ClothingFirst && !Content.Wardrobe.Is(d.Id)) // die Garderobe hat ihre eigene Seite
            .OrderBy(d => ArmorRules.SlotOf(d.Id)).ThenBy(d => d.Armor!.Warmth).Select(d => d.Id).ToArray();
        var clothRows = clothes
            .Select(c => $"{N(c)}|{ArmorRules.SlotName(ArmorRules.SlotOf(c))}|{ItemRegistry.Armor(c)!.Warmth:0.#} °C|{ItemRegistry.Armor(c)!.Cooling:0.#} °C|{WearRules.Lasts(ItemRegistry.Armor(c)!.Durability)}|{Recipes.All.First(r => r.Output.Id == c).InputText}")
            .Prepend("Kleidung|Feld|gegen Kälte|gegen Hitze|Haltbarkeit|aus").ToArray();
        static string Outfit(params ushort[] set) =>
            $"{string.Join(", ", set.Select(N))}: zusammen {set.Sum(c => ItemRegistry.Armor(c)!.Warmth):0.#} °C gegen Kälte.";

        yield return new LexiconPage("guide:wetter", Life, "Wetter, Kälte und Kleidung",
            [
                LexiconPart.Text("Die Info-Tafel am Bildschirmrand zeigt Datum, Uhrzeit, Jahreszeit, Wetter, ob du in einem Raum bist, und die Temperaturen. In den Einstellungen, Reiter „Anzeige“, blendest du sie aus oder hängst sie in eine andere Ecke. Nach Süden wird es wärmer, nach Norden kälter. Nachts ist es kühler (am kältesten gegen 5 Uhr), im Winter kälter als im Sommer, hoch im Gebirge kälter."),
                LexiconPart.Heading("Gefühlte Temperatur"),
                LexiconPart.List(
                    $"Ohne Kleidung fühlst du dich zwischen {Vitals.ComfortMinFor(Rules):0;−0} und {Vitals.ComfortMax:0} °C wohl. Kleidung gegen Kälte senkt die untere Grenze, Kleidung gegen Hitze hebt die obere. Dein Wohlfühlbereich steht im Charakterfenster (~character~).",
                    "Draußen zählt die Außenluft, in einem geschlossenen Raum die Luft des Raums (Artikel Räume heizen und kühlen). Kleidung und Rüstungspolster helfen überall.",
                    $"Im Freien wärmt ein Feuer in der Nähe ({GameServer.HeatRange} Blöcke) um {Vitals.HeatBonus:0} °C, höchstens bis {Vitals.FireComfort:0} °C: Feuerstelle, Glut, Öfen, Essen und brennende Herde. Fackeln und Lampen wärmen nicht.",
                    "Der Schlafplatz wärmt wie Kleidung."),
                LexiconPart.Heading("Kälte und Hitze"),
                LexiconPart.List(
                    $"Fühlt es sich mehr als {Vitals.HarmBeyond:0} °C kälter an, als dein Wohlfühlbereich reicht, kühlst du aus. Ebenso viel darüber droht ein Hitzschlag. Je weiter draußen, desto schneller.",
                    "Beides kommt in Stufen. Erst zitterst oder schwitzt du, dann gehst und arbeitest du langsamer, immer mehr. Am Ende steht der Tod.",
                    "Erholen kann sich der Körper erst wieder im Wohlfühlbereich.",
                    $"In harten Wintern wird man unter {Vitals.HungryBelow:0} °C Lufttemperatur schneller hungrig, höchstens um ein Viertel."),
                LexiconPart.Heading("Hitzewellen und Kälteeinbrüche"),
                LexiconPart.List(
                    $"Manchmal wird es für ein bis vier Tage viel heißer oder kälter: im Sommer bis {Climate.HeatWave:0} °C mehr, sonst bis {Climate.ColdSnap:0} °C weniger.",
                    "Eine Hitzewelle trifft nur Gegenden, in denen es ohnehin warm ist, ein Kälteeinbruch nur milde. Im ersten Vierteljahr einer Welt kommt keines von beiden."),
                LexiconPart.Heading("Kleidung"),
                LexiconPart.Text("Man beginnt in Unterwäsche, alle Kleidungsfelder sind leer. Kleidung stellt man selbst her."),
                LexiconPart.Text("Kleidung gehört in die Kleidungsfelder des Charakterfensters (~character~): Kopf, Oberkörper, Beine, Füße, Hände, Mantel, Schulter, Gesicht; im Inventar legt Umschalt + Klick sie an. Von der Rüstung wärmt nur das Polster und das Bärenfell. Kleidung nutzt sich beim Tragen und bei Angriffen ab."),
                LexiconPart.List(
                    "Gras, für den ersten Tag: nur Trockengras (hohes Gras mit dem Messer schneiden), im Raster zwei je Feld, ohne Flachs. " + Outfit(ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals),
                    "Leinen, sobald Flachs wächst: aus Leinen und Flachszwirn. " + Outfit(ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes),
                    "Fell, am wärmsten: aus Rohfell erlegter Tiere und Flachszwirn. " + Outfit(ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots),
                    "Wolle vom Schaf: gestrickt oder genäht fast so warm wie Fell, in jeder Farbe. Nass trocknet sie langsam.",
                    $"Die {N(ItemIds.FurVest)} ist die sparsame Wahl statt des {N(ItemIds.FurCoat)}s."),
                LexiconPart.Table(clothRows),
                LexiconPart.Recipes(clothes),
                LexiconPart.Heading("Regen, Schnee und Gewitter"),
                LexiconPart.List(
                    "Das Wetter zieht mit dem Wind über das Land: Hier regnet es, zwei Kilometer weiter scheint die Sonne. In feuchten Gegenden regnet es öfter.",
                    "Eine Front kündigt sich an: erst steht eine dunkle Wolkenwand am Horizont, dann frischt der Wind auf, dann fällt der Regen. Nachts verrät sie sich durch Wetterleuchten.",
                    "Regen löscht unter freiem Himmel nach und nach Feuerstellen, offene Herde, Essen und Fackeln (bei starkem Regen etwa nach einer Minute). Der Brennstoff bleibt; geschlossene Herde bleiben an.",
                    "Regen gießt Äcker unter freiem Himmel.",
                    $"Unter {Weather.SnowBelow:0} °C fällt Schnee. Er bleibt auf festen Blöcken und Laub liegen, deckt Gras und Blumen zu und taut über {Weather.MeltAbove:0} °C wieder.",
                    $"Bei starkem Regen über {Weather.ThunderAbove:0} °C gewittert es.",
                    $"Selten bringt ein Gewitter über {Weather.HailAbove:0} °C Hagel. Er schadet Feldfrüchten unter freiem Himmel, die Ernte fällt kleiner aus. Dir tut er etwas weh, wenn du nichts auf dem Kopf hast.",
                    "An manchen Tagen liegt Dunst oder Nebel über dem Land, in nassen Gegenden öfter. Er nimmt die Sicht und den Solarzellen das Licht; am Nachmittag wird er dünner.",
                    "In kalten Gegenden steht in vielen klaren Nächten Polarlicht am Himmel."),
                LexiconPart.Heading("Nässe"),
                LexiconPart.List(
                    "Regen unter freiem Himmel macht dich nass, starker schneller. Schnee und Nieselregen machen nicht nass, denn du trocknest schneller, als sie nässen. Wer schwimmt, ist gleich ganz nass; durch flaches Wasser zu waten macht nichts.",
                    $"Nass frierst du eher: Durchnässt fühlt es sich bis zu {WetRules.Chill(1):0.#} °C kälter an, beim Trocknen immer weniger.",
                    $"Du trocknest auch, während es regnet. Ohne neue Nässe bist du nach etwa {WetRules.DryHours:0} Spielstunde trocken, am Feuer doppelt so schnell. In Wolle dauert es länger, ganz in Wolle zweieinhalbmal so lang.",
                    $"Kleidung hält Regen ab, das beste Stück zählt: {string.Join(", ", new[] { Content.Wardrobe.Of("southwester"), ItemIds.Poncho, ItemIds.StrawHat, ItemIds.BeeHat, ItemIds.LinenCape, ItemIds.FurWrap, ItemIds.FurHat, ItemIds.LinenHood, ItemIds.GrassCape }.Select(i => $"{N(i)} {WetRules.RainProtection(i) * 100:0} %"))}.",
                    "Wie nass du bist, steht im Charakterfenster (~character~)."),
                LexiconPart.See("guide:garderobe", "guide:wollkleider", "guide:schlafen", "guide:heilen", "guide:ackerbau", "guide:kochherde", "guide:feuerstelle"),
            ],
            clothes);
    }
}
