using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using MetalData = Selfcraft.Core.Items.Metals;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> FarmPages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static ushort[] Variants(ushort first, int count) => [.. Enumerable.Range(first, count).Select(i => (ushort)i)];

        // ---------------- Ackerbau ----------------
        var cropRows = new List<string> { "Feldfrucht|zehrt von|Tage (bestes Wetter)|Schaden unter / über (°C)" };
        cropRows.AddRange(Farming.Crops.Select(c =>
            $"{c.Name}|{Nutrients.Names[(int)c.Main]}|{c.GrowthMonths * Rules.DaysPerMonth:0}|{Farming.ColdLimit(c):0} / {Farming.HeatLimit(c):0}"));
        var fertilizerRows = new List<string> { "Dünger|füllt auf" };
        fertilizerRows.AddRange(ItemRegistry.All.Where(d => Nutrients.IsFertilizer(d.Id)).Select(d => $"{d.Name}|{Nutrients.EffectText(d.Id)}"));

        var treeRows = new List<string> { "Baum|Samen|steht wild bei (°C im Jahresmittel)|Tage bis zum Baum" };
        treeRows.AddRange(Trees.All.Select(t => Trees.Range(t.Kind) is var (min, max, _) && TreeSeeds.Growth(t.Kind) is var (days, spread)
            ? $"{t.Name}|{TreeSeedItems.SeedName(t.Kind)}|{TreeSeeds.Degrees(min)} bis {TreeSeeds.Degrees(max)}|{days - spread:0} bis {days + spread:0}" : ""));

        yield return new LexiconPage("guide:ackerbau", Farm, "Ackerbau und Nährstoffe",
        [
            P.Heading("Einen Acker anlegen"),
            P.List(
                "Mit der Hacke rechts auf Erde oder Gras klicken, darüber muss Luft sein. Es entsteht Ackerboden, seine Fruchtbarkeit bleibt. Die Hacke nutzt sich ab (der Karst hackt drei Felder nebeneinander).",
                $"Für ein großes Feld gibt es den {NameOf(ItemIds.Plow)}: Ein Tier zieht ihn, ein Rind pflügt {Draft.PlowRows(EntityKind.Cattle)} Felder nebeneinander im Gehen.",
                $"Aus Eisen kommen {NameOf(FieldItems.Drill)} und {NameOf(FieldItems.Reaper)} dazu: Sie säen und mähen {FieldMachines.Rows} Reihen auf einmal.",
                $"Wasser höchstens {Farming.WaterReach} Blöcke entfernt auf gleicher Höhe (auch schräg) hält den Boden feucht: 1 Block 75 %, 2 Blöcke 50 %, 3 Blöcke 25 %. Ein gefülltes Rieselrohr oder eine Holzrinne mit Wasser in der Nähe zählt wie Wasser daneben.",
                "Regen bewässert offene Äcker. Ohne Wasser trocknet der Boden in vier Tagen aus; unter 10 % Feuchte wächst nichts.",
                "Samen in die Hand und rechts auf den Acker klicken. Die Pflanze braucht Licht vom Himmel.",
                "Auf leerem Acker wächst manchmal Unkraut."),
            P.Text("Blickst du auf den Acker, siehst du Feuchte, Nährstoffe und was gerade wächst."),
            P.Heading("Wachsen und ernten"),
            P.List(
                "Bei 10 °C und wärmer wächst alles so schnell wie es kann, darunter langsamer, bei 0 °C gar nicht.",
                $"Zu kalt oder zu heiß (siehe Tabelle) schadet der Pflanze: erst weniger Ernte, nach {Farming.DeadAfterDamageHours:0} Spielstunden Schaden stirbt sie ab. Eine tote Pflanze gibt nichts; neu säen.",
                "Abbauen erntet. Reif gibt die Pflanze Ertrag und meist einen Samen, unreif vor allem Samen.",
                "Mit der Sense mähst du bis zu 6 Felder auf einmal; jedes Feld nutzt sie einen Punkt ab. Die Sichel bringt mehr Ertrag.",
                "Wilde Pflanzen wachsen nur langsam und geben ein Viertel der Ernte (aber ganz normal Samen). An ihnen findest du die ersten Samen."),
            P.Table([.. cropRows]),
            P.Heading("Wild auf dem Acker"),
            P.List(
                "Hasen, Hirsche (auch Rehe, Elche und Rentiere), Ziegen, Wildschweine und Wildschafe fressen junge Feldfrüchte. Die angefressene Pflanze ist weg.",
                "Jung sind die ersten Stufen: bei Sorten mit vier Stufen die ersten zwei, bei Reis, Fenchel und Süßholz die ersten drei, beim Maniok die ersten vier. Zwiebeln, Ananas und Kürbis lassen sie stehen.",
                "Ein Zaun oder ein geschlossenes Zauntor um das Feld hält sie ab."),
            P.Heading("Nährstoffe und Dünger"),
            P.List(
                $"Jede Feldfrucht zehrt vor allem von einem der drei Nährstoffe: {string.Join(", ", Nutrients.Names)}. Je weniger davon da ist, desto langsamer wächst sie.",
                "Der Boden erholt sich langsam bis zu seiner Fruchtbarkeit, auch während etwas darauf wächst (dann beim Hauptnährstoff der Pflanze langsamer). Unter einer reifen Pflanze erholt sich nichts.",
                "Wechsle die Früchte ab.",
                "Dünger: Mittel in die Hand, rechts auf Acker oder Pflanze. Er wandert nach und nach in den Boden; ist genug drin, nimmt der Acker nichts mehr."),
            P.Table([.. fertilizerRows]),
            P.Recipes(ItemIds.Fertilizer, ItemIds.Compost, ItemIds.BoneMeal),
            P.Heading("Besondere Pflanzen"),
            P.List(
                "Kürbis: Die Pflanze treibt Ranken. An freien Stellen auf festem Boden wachsen Kürbisse in vier Größen; erst der große gibt einen Kürbis. Messer im Raster: 4 Scheiben. Ein Kürbis allein im Raster gibt Kerne.",
                "Maniok ist roh giftig: im Fass einen Tag einweichen (1 Liter Wasser je Stück), dann mit dem Messer im Raster schälen.",
                "Ananas: Messer im Raster gibt 12 Scheiben.",
                "Flachs gibt Fasern (für Zwirn und Leinen) und Leinsamen.",
                $"Süßholz isst man nicht: Seine Wurzeln sind ein Heilkraut. {Cooking.TeaHerbsPerCup} davon ziehen im Kochtopf mit Wasser einen Becher Heilkräutertee, auch gemischt mit Schafgarbe und Lavendel."),
            P.Heading("Trauben und Bäume"),
            P.List(
                "Reife Weinreben: Rechtsklick pflückt die Trauben. Abgebaut geben sie die Rebe und ein paar Trauben; die Rebe setzt du auf Erde oder Gras neu. Trauben gibt es von Juni bis Oktober.",
                "Baumsamen fallen selten aus dem Laub, jeder aus dem seiner Art, beim Abbauen und beim Fällen. Mit Umschalt + Rechtsklick auf Erde pflanzen: Nach ein bis zwei Tagen steht ein Setzling, später ein Baum derselben Art.",
                "Beim Bambus fällt gleich der Setzling aus dem Laub; den setzt du wie einen Block auf Erde.",
                $"Gepflanzt wächst jede Art überall, auch weit weg von ihrer Heimat. Es muss nur mindestens {TreeSeeds.Degrees(TreeSeeds.LeastTemperature(TreeKind.Oak))} °C warm sein, für die Lärche {TreeSeeds.Degrees(TreeSeeds.LeastTemperature(TreeKind.Larch))} °C; ist es kälter, warten Samen und Setzling auf wärmeres Wetter."),
            P.Table([.. treeRows]),
            P.See("guide:beeren", "guide:zugtiere", "guide:feldmaschinen", "guide:getraenke", "guide:vorraete", "guide:heilen", "guide:herden", "guide:brenngrube", "guide:wetter", "guide:maschinen"),
        ],
        [
            .. Enumerable.Range(0, Soil.Tiers).Select(Soil.Farmland),
            .. Farming.Crops.SelectMany(c => Variants(c.FirstStage, c.Stages).Prepend(c.Seed)),
            BlockIds.DeadCrop, ItemIds.Wheat, ItemIds.FlaxGrain, ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Rye,
            ItemIds.Cabbage, ItemIds.Parsnip, ItemIds.Soybean, ItemIds.Peanut, ItemIds.Amaranth, ItemIds.Sunflower, ItemIds.Rice,
            ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava, ItemIds.Pineapple, ItemIds.PineappleSlice, ItemIds.Pumpkin,
            ItemIds.PumpkinSlice, ItemIds.Fennel, ItemIds.Licorice, Content.PantryIds.SugarBeet, .. Variants(BlockIds.PumpkinVine0, 5),
            .. Variants(BlockIds.PumpkinFruit0, 4), ItemIds.OakSeed, BlockIds.TreeSeedling, BlockIds.Sapling, .. TreeSeedItems.Ids,
            .. TreeSeeds.Kinds.Select(TreeSeeds.SaplingOf), .. TreeSeeds.Kinds.Select(TreeSeeds.SeedlingOf).Where(id => id != 0),
            ItemIds.BoneMeal, ItemIds.Saltpeter, ItemIds.Phosphorite, ItemIds.Potash,
            ItemIds.Fertilizer, ItemIds.Manure, ItemIds.WoodAsh, ItemIds.ThomasMeal,
        ]);

        // ---------------- Herden ----------------
        var stockRows = new List<string> { "Art|Junge|Tragzeit (Tage)|je Wurf|frisst|Klima (°C)" };
        stockRows.AddRange(Livestock.All.Select(s =>
            $"{s.Female} und {s.Male}|{s.Baby}|{(s.Breeds ? $"{s.PregnancyDays:0}" : "–")}|"
            + $"{(s.Breeds ? (s.LitterMin == s.LitterMax ? $"{s.LitterMin}" : $"{s.LitterMin}–{s.LitterMax}") : "–")}|"
            + $"{string.Join(", ", s.Diet.Select(g => ItemRegistry.FoodGroupNames[(int)g]))}|"
            + (s.Breeds ? $"{s.MinTemperature:0} bis {s.MaxTemperature:0}" : "–")));

        yield return new LexiconPage("guide:herden", Farm, "Herden, Milch und Hühner",
        [
            P.Text("Wildschweine, Schafe, Ziegen, Auerochsen, Rehe und Wölfe leben in Herden. Manche Tiere kannst du halten, füttern und vermehren, auch Hasen und Kaninchen."),
            P.Text("Männchen erkennst du von Weitem: den Hirsch am Geweih (beim Rentier trägt auch die Kuh eines), den Widder an den Schneckenhörnern, den Bock an langen Hörnern und Bart, den Keiler am dunklen Fell mit Hauern und Kamm, den Stier am schwarzbraunen Fell mit hellem Rückenstrich, den Hahn am bunten Gefieder. Frischlinge sind gestreift, Kitze getupft."),
            P.Heading("Halten"),
            P.List(
                "Ein Zaun aus Holz, Stein oder Eisen hält sie zurück: Sie springen nicht darüber, auch nicht von einem Block daneben. Ein Zauntor hält sie genauso auf, solange es zu ist.",
                "Eine Mauer oder ein Graben von nur einem Block hält kein Tier: Es steigt darüber. Ohne Zaun müssen es zwei Blöcke sein, und daneben darf keiner liegen, sonst steigt es von dort hinüber.",
                $"Was so eingesperrt ist, bleibt dort, auch wenn du weit weg gehst und es noch nie gefüttert hast. Der Pferch darf dafür bis {Server.GameServer.PenReach} mal {Server.GameServer.PenReach} Blöcke groß sein.",
                $"Freie wilde Weidetiere ziehen weiter, wenn du sie {Server.GameServer.ForgetSeconds / 60:0} Minuten nicht siehst. Hast du eins angeschossen, findest du es nach jedem Treffer so lange wieder.",
                "Wilde Tiere halten Abstand oder drohen, jede Rasse auf ihre Art (siehe „Wilde Tiere“). Ein Keiler geht bis zur dritten Generation auf jeden los, der ihm zu nahe kommt, auch wenn du ihn fütterst.",
                "Triffst du eins, hört es die ganze Herde. Manche wehren sich, verletzte Tiere fliehen.",
                $"Jede Generation in deiner Obhut wird zahmer. Zahme Tiere lassen ab und zu {NameOf(ItemIds.Manure)} fallen."),
            P.Heading("Füttern und vermehren"),
            P.List(
                "Futter auf den Boden werfen (Q) oder in einen Futtertrog legen. Wölfe fressen nur vom Boden.",
                $"In den Trog kommt mit Rechtsklick ein Stück, mit Strg {HandFed.Many}; alle von einer Sorte. Er fasst {Chickens.TroughPortions} Portionen: je 2 Stück oder 8 Trockengras. Die leere Hand nimmt den Rest wieder heraus.",
                "Schwein, Schaf, Ziege und Rind nehmen aus dem Trog je Mahlzeit eine ganze Portion, Huhn und Hase nur ein Stück. Trockengras fressen Schaf, Ziege und Rind, nur aus dem Trog.",
                "Tiere nehmen zuerst, was auf dem Boden liegt. Kommen sie nicht heran, etwa weil es hinter dem Zaun liegt, gehen sie nach kurzer Zeit zum Trog.",
                "Pastinaken und Reis fressen Schweine, Schafe, Ziegen und Rinder nicht.",
                "Ein Weibchen braucht genug Futter und ein erwachsenes Männchen in der Nähe (10 Blöcke). Dann wird es trächtig; nach der Tragzeit kommen die Jungen.",
                "Rechtsklick auf ein Tier zeigt Art, Generation, Zustand und ob es trächtig ist. Rehe vermehren sich nicht in Gefangenschaft."),
            P.Table([.. stockRows]),
            P.Recipes(BlockIds.Trough, BlockIds.Henbox),
            P.Heading("Vieh im Winter"),
            P.List(
                $"In harten Wintern zehrt die Kälte an zahmen und eingesperrten Tieren, sobald es unter {Fodder.Cold:0} °C hat. Ohne Futter wird aus einem fetten Tier in etwa drei Monaten ein mageres. Verhungern kann keines.",
                $"Eine Portion hält {Fodder.FedHours / 24:0} Tage vor. So lange behält ein Tier auch bei Frost sein Gewicht, in der Wärme nimmt es rasch zu. Im Winter fressen deshalb auch satte Tiere, etwa zweimal die Woche.",
                "Ein voller Trog reicht auch für die Zeit, in der du fort bist: Die Tiere in seiner Nähe fressen daraus weiter.",
                "In einem geheizten Stall friert kein Tier und nimmt auch ohne Futter nicht ab.",
                "Mager heißt: weniger Fleisch, halb so viel Milch, selten ein Ei und kein Nachwuchs. Abgemagert gibt es weder Milch noch Eier. Junge bekommen und brüten nur gut genährte Tiere.",
                "Schau ein Tier an: Dort steht sein Zustand, und ob es gerade abmagert."),
            P.Heading("Melken (Ziegen, Schafe und Kühe)"),
            P.List(
                $"Leeren Holzeimer in die Hand, auf das Weibchen blicken und die rechte Taste {Livestock.MilkSeconds:0} Sekunden halten: {Livestock.MilkLiters:0} Liter.",
                $"Ein mageres Tier gibt nur {Fodder.MilkLiters(0.4):0} Liter, ein abgemagertes nichts.",
                $"Nur Weibchen, die in den letzten {Livestock.LactatingDays:0} Tagen geworfen haben, und nur einmal am Tag.",
                "Wilde Tiere werden unruhig und wehren sich; ab der dritten Generation halten sie still."),
            P.Heading("Schafe scheren"),
            P.List(
                $"Schere in die Hand, auf das Schaf blicken und die rechte Taste {Content.Wool.Fleece.Seconds:0} Sekunden halten: Das gibt Rohwolle, mehr bei schweren Tieren und späteren Generationen.",
                $"Das Vlies wächst in {Content.Wool.Fleece.GrowDays:0} Tagen nach, nach der Hälfte kannst du wieder scheren. Was aus der Wolle wird, steht unter „Vom Schaf zum Tuch“."),
            P.Heading("Hühner"),
            P.List(
                $"Hühner fressen {NameOf(ItemIds.Wheat)}, Leinsamen, Roggen, Amaranth, Sonnenblumenkerne und Reis aus dem Trog oder vom Boden.",
                "Satte Hennen legen ins Legenest in der Nähe (es fasst 3 Eier), sonst manchmal auf den Boden. Magere legen viel seltener, abgemagerte gar nicht.",
                "Rechtsklick auf das Nest nimmt alle Eier heraus. Mit einem Ei in der Hand legst du es hinein, etwa ein befruchtetes zum Brüten.",
                "Ist ein Hahn in der Nähe, ist das Ei befruchtet. Liegt ein befruchtetes Ei im vollen Nest, brütet die Henne einige Tage, dann schlüpfen Küken.",
                $"Küken werden nach {Chickens.GrowHours(Chickens.Chick):0} Stunden zu Junghennen oder -hähnen, diese nach {Chickens.GrowHours(Chickens.HenPoult):0} bzw. {Chickens.GrowHours(Chickens.RoosterPoult):0} Stunden erwachsen.",
                "Rechtsklick auf ein Huhn zeigt Rasse, Generation und ob es satt genug zum Legen ist.",
                "Es gibt fünf Hühnerrassen: für viele Eier, viel Fleisch oder fleißiges Brüten. Der Hahn muss von derselben Rasse sein. Mehr steht unter „Rassen, Eier und Trophäen“."),
            P.Show(ItemIds.Egg, ItemIds.FertileEgg),
            P.Heading("Milch, Quark und Käse"),
            P.List(
                $"Mindestens {Dairy.CurdLiters} Liter Milch ins Fass gießen und ein Stück Eingelegtes hineinlegen. Nach {Dairy.CurdHours:0} Stunden liegen {Dairy.QuarkPerBatch} Quark im Ergebnisfeld, je {Dairy.CurdLiters} Liter und Stück Eingelegtes.",
                $"Im Eimer wird Milch nach etwa {Farming.ShelfLifeDays(ItemIds.BucketMilk):0} Tagen schlecht, und Umfüllen macht sie nicht wieder frisch. Im Edelstahltank altert sie nicht.",
                $"Leg ein Leinen auf den Boden oder einen Tisch, nimm 4 Quark in die Hand und halte die rechte Taste, bis die Molke heraus ist. Mit 10 Salz aus dem Gepäck gibt das 4 Laibe frischen Käse, und das Leinen kannst du wieder nehmen.",
                $"{NameOf(ItemIds.CheeseYoung)} in Truhe oder Gefäß im Keller reift in {Dairy.RipenMinutes / (24 * 60)} Tagen zu Käse."),
            P.Recipes(ItemIds.CheeseYoung),
            P.See("guide:rassen", "guide:zugtiere", "guide:kadaver", "guide:jagd", "guide:vorraete", "guide:getraenke", "guide:bauen", "guide:kochtopf"),
        ],
        [
            BlockIds.Henbox, BlockIds.Trough, ItemIds.Egg, ItemIds.FertileEgg, ItemIds.BucketMilk, ItemIds.Quark, ItemIds.CheeseYoung,
            ItemIds.Cheese,
        ]);

        // ---------------- Kadaver ----------------
        var yieldRows = new List<string> { "Tier|Ausbeute (im Schnitt)|Knochen" };
        yieldRows.AddRange(Creatures.All.Where(c => Remains.LeavesCarcass(c)).Select(c =>
            $"{c.Name}|{string.Join(", ", c.Drops.Select(d => $"{d.Avg:0.#} {NameOf(d.Item)}"))}|{Remains.BoneCount(c.Kind)}"));

        foreach (var page in BeastPages()) yield return page; // Guides.Beasts.cs

        yield return new LexiconPage("guide:kadaver", Farm, "Kadaver ausnehmen",
        [
            P.Heading("So geht es"),
            P.List(
                "Ein erlegtes Tier bleibt als Kadaver liegen. Monster zerfallen: Was sie fallen lassen, liegt gleich am Boden (siehe Kampf, Rüstung und Schilde).",
                $"Messer in die Hand, auf den Kadaver blicken und die rechte Taste {Remains.ButcherSeconds(EntityKind.Deer):0} Sekunden halten. Das Messer nutzt sich ab.",
                "Ein Fenster mit der Ausbeute öffnet sich. Rechtsklick öffnet es wieder, falls noch etwas darin liegt.",
                "Ist alles genommen, bleiben Knochen liegen: Rechtsklick sammelt sie auf.",
                $"Ein liegen gelassener Kadaver ist nach {Remains.CarcassDays:0} Tagen zu Knochen verwest; Knochen verschwinden nach {Remains.BonesDays:0} Tagen."),
            P.Heading("Was man bekommt"),
            P.List(
                "Fleisch und Fett gibt es mehr, je besser das Tier genährt war (abgemagert, mager, gut genährt, fett). Fell und Federn bleiben gleich.",
                "Ein Rohfell ist eine kleine Haut. Je größer das Tier, desto mehr Stücke gibt es.",
                "Wild ist im Herbst fett und im Winter mager. In harten Wintern ist es auch seltener.",
                "Das Hackmesser bringt im Schnitt die Hälfte mehr.",
                "Schleichst du beim Ausnehmen, gibt es von manchen Tieren eine Trophäe: siehe „Rassen, Eier und Trophäen“.",
                $"Zum Schlachten taugt es auch: Zahmes, ausgewachsenes Vieh ab der {Server.GameServer.SlaughterGeneration}. Generation stirbt mit einem Hieb, und die Herde bleibt ruhig stehen. Reittiere, angebundene Tiere, Jungtiere und frühere Generationen trifft es nur wie ein schwaches Messer.",
                "Große Tiere geben auch Sehnen, Auerochse, Ziegenbock und Widder dazu Horn. Beides braucht man zum Bogenbau.",
                "Jungtiere geben eine kleine Ausbeute gleich am Boden, Küken nichts."),
            P.Table([.. yieldRows]),
            P.See("guide:jagd", "guide:kampf", "guide:herden", "guide:vorraete", "guide:feuerstelle", "guide:ackerbau"),
        ],
        [ItemIds.RawMeat, ItemIds.RawBushmeat, ItemIds.RawPoultry, ItemIds.Hide, ItemIds.Feather, ItemIds.Bone, ItemIds.Tallow]);

        // ---------------- Jagd ----------------
        string[] epochs = EpochNames;
        var launcherRows = new List<string> { "Waffe|Epoche|spannt / lädt (s)|Schuss|Haltbarkeit" };
        launcherRows.AddRange(Hunting.Launchers.Select(l =>
            $"{NameOf(l.Item)}|{epochs[(int)l.Epoch]}|{l.Draw:0.##}|{Hunting.ShotText(l)}|{(l.Powered ? "zerbricht nicht" : WearRules.Lasts(l.Durability))}"));

        yield return new LexiconPage("guide:jagd", Farm, "Jagd",
        [
            P.Heading("Wann sich die Jagd lohnt"),
            P.List(
                "Von September bis November hat das Wild sich fett gefressen: Dann gibt es das meiste Fleisch.",
                "In harten Wintern ist, wo es kalt wird, von Dezember bis Februar nur halb so viel Wild unterwegs, im November und März etwas weniger. Es ist mager und gibt wenig Fleisch. Leg vorher einen Vorrat an."),
            P.Heading("Bogen"),
            P.List(
                "Bogen in die Hand, Pfeile ins Gepäck. Rechte Taste halten zum Spannen, loslassen zum Schießen.",
                $"Mindestens {Hunting.BowMinShare * 100:0} % gespannt; je weiter gespannt, desto schneller fliegt der Pfeil. Der Schaden bleibt gleich: der des Bogens und dazu der Zuschlag des Pfeils.",
                $"Beim Zielen geht das Fadenkreuz zusammen, nach gut einer halben Sekunde ist es am kleinsten. Der Schuss geht irgendwo dazwischen hin. Wer geht, schwimmt oder rennt, trifft schlechter, und wer länger als {Aiming.WobbleAfter:0.##} Sekunden wartet, wackelt ein wenig.",
                "Solange das Fadenkreuz blass ist, schießt die Waffe noch nicht. Ist es voll, fliegt der Pfeil.",
                "Pfeile fallen im Flug: auf weite Ziele etwas höher zielen.",
                "Holzart und Sehne ändern Kraft, Tempo und Haltbarkeit ein wenig (siehe Bogenbau)."),
            P.Heading("Armbrust"),
            P.List(
                "Rechte Taste halten, bis sie geladen ist. Der nächste Rechtsklick schießt. Sie bleibt geladen.",
                "Armbrüste brauchen Bolzen (nur aus Eisen oder Stahl).",
                "Die Repetierarmbrust fasst mehrere Bolzen und schießt bei gehaltener Taste weiter."),
            P.Heading("Speere"),
            P.List(
                "Speer in die Hand, rechte Taste zum Ausholen halten, loslassen zum Werfen. Gezielt wird wie mit dem Bogen. Mit der linken Taste stichst du.",
                "Speere nutzen sich ab, Pfeile und Bolzen können beim Treffen brechen."),
            .. OutfitHuntParts(), // Guides.Outfit.cs
            P.Text("Ganz gebliebene Geschosse sammelst du beim Darüberlaufen wieder auf. Was in einem Block steckt, fällt herunter, wenn der Block verschwindet."),
            P.Table([.. launcherRows]),
            P.Recipes(ItemIds.SimpleBow, ItemIds.FlintSpear),
            P.Heading("Munition"),
            P.List(
                "Pfeil: Spitze, Stock und Feder. Jagdpfeil: 2 Spitzen, Stock und Feder (mehr Schaden, bricht leichter).",
                "Wurfspieß: Spitze und 2 Stöcke. 2 Bolzen: Spitze, Stock und Rohfell.",
                $"Feuerstein- und Steinspitzen klopft man; Metallspitzen schmiedet man ({Forging.ArrowheadsPerIngot} je Barren)."),
            P.See("guide:bogenbau", "guide:armbrustbau", "guide:kadaver", "guide:kampf", "guide:ruinen", "guide:klopfen", "guide:amboss", "guide:tiere", "guide:herden", "guide:vorderlader"),
        ],
        [
            .. Hunting.Launchers.Select(l => l.Item)
                .Concat(Hunting.Projectiles.Select(p => p.Item))
                .Concat(ItemRegistry.All
                    .Where(d => d.Tool is { Kind: ToolKind.Spear } t && !ToolForms.WarForms.Contains(t.Form) || d.Key.Contains("arrowhead"))
                    .Select(d => d.Id))
                .Distinct(),
        ]);

        foreach (var page in GunPages()) yield return page; // Guides.Guns.cs

        // ---------------- Kampf ----------------
        static string LootOf(CreatureDef c) => Remains.LeavesCarcass(c) ? "Kadaver" : string.Join(", ", c.Drops.Select(d => $"{NameOf(d.Item)} ({d.Often})"));
        var foeRows = new List<string> { "Gegner|Leben|Schaden|Schadensstufe|Rüstung|Beute" };
        foeRows.AddRange(Creatures.All.Where(c => c.Damage > 0).Select(c => $"{c.Name}|{c.Health:0.#}|{c.Damage:0.#}|{c.Level}|{c.Armor * 100:0} %|{LootOf(c)}"));
        ArmorForm[] worn = [ArmorForm.Chain, .. ArmorParts.OuterForms.OrderBy(ArmorParts.LoadOf)];
        var setRows = new List<string> { "Metall|Schutzstufe|" + string.Join("|", worn.Select(ArmorParts.FormName)) };
        setRows.AddRange(ArmorParts.ShownMetals.Select(m => $"{MetalData.Name(m)}|{ArmorParts.GuardOf(ArmorForm.Chain, ArmorParts.StuffOf(m)).Level}|"
            + string.Join("|", worn.Select(f => $"{ArmorParts.Protection(f, ArmorParts.StuffOf(m)) * 100:0} %"))));
        var shieldRows = new List<string> { "Schild|fängt je Schlag|vom Geschoss|Laufen beim Blocken|hält" };
        shieldRows.AddRange(new Metal?[] { null, Metal.Steel }.SelectMany(m => Shields.Sizes.Select(size => Shields.Of(m, size))).Select(id =>
        {
            var s = ItemRegistry.Shield(id)!;
            return $"{NameOf(id)}|{s.Flat:0.#}|{s.FlatShot:0.#}|{s.Walk * 100:0} %|{WearRules.Lasts(s.Durability)}";
        }));

        foreach (var page in MonsterPages()) yield return page; // Guides.Monsters.cs

        yield return new LexiconPage("guide:kampf", Farm, "Kampf, Rüstung und Schilde",
        [
            P.Heading("Angreifen"),
            P.List(
                "Linksklick schwingt die Waffe, gehalten schlägst du immer weiter. Getroffen wird erst mitten im Schwung, und nur, was dann vor dir und in Reichweite ist. Schwere Waffen brauchen länger, Speere und Stangenwaffen reichen weiter; beides steht auf der Seite der Waffe.",
                $"Die bloße Faust macht {ItemRegistry.FistDamage:0.#} Schaden. Jede Waffe hat eine Schadensstufe: Je höher sie ist, desto weniger hilft dem Gegner seine Rüstung.",
                $"Nach einem Treffer ist das Ziel {Combat.GraceSeconds:0.#} Sekunden lang unverwundbar, du ebenso. Nur Kugeln und Schrot gehen trotzdem durch.",
                "Monster erscheinen nur im Dunkeln: nachts draußen, in Höhlen und in den dunklen Räumen der Ruinen. Wer sie sind und was gegen jedes hilft, steht auf der Seite „Monster“.",
                $"Stehst du im Licht (heller als {Darkness.MaxLight} von {LightRegion.MaxLight}), greifen Monster dich nicht an und folgen dir nicht; sie lauern am dunklen Rand. Eine Fackel oder Lampe in der Hand zählt mit. Triffst du aber eines, folgt es dir auch ins Licht; mehr dazu auf der Seite „Monster“.",
                "Raubtiere kommen in einer neuen Welt erst nach einem halben Tag. Wölfe greifen auch im Licht an, Keiler und andere wehren sich. Ein Bär droht meist erst: Geh langsam zurück, dann passiert nichts; wer rennt, wird verfolgt. Halte dich von Jungen fern.",
                $"Schon ein Biss des Eisbären tötet dich ohne Rüstung: Er macht {Breeds.Def(EntityKind.Bear, Breeds.Polar).Damage:0} Schaden, du hast anfangs {new WorldSettings().PlayerHealth:0} Leben, mit gutem Essen etwas mehr. Vor jedem Angriff droht er; renn dann sofort weg. Ist er satt, reicht es, stehen zu bleiben oder langsam zurückzugehen: Dann beißt er nur den, der ihm noch näher kommt. Er lebt nur im kalten Norden, im ewigen Eis und an der Küste der Tundra.",
                $"Ohne Metall rennst du vor Wölfen und hungrigen Bären weg, sobald es knurrt. Oder stell dich auf eine Säule aus zwei Blöcken: Dort kommen sie nicht heran und ziehen bald ab. Wasser hilft nicht, sie schwimmen dir nach. Holen sie dich nicht ein, geben sie nach spätestens {Hunger.ChaseSeconds:0} Sekunden auf und lassen dich eine Weile in Ruhe, außer du triffst sie.",
                "Jedes Tier holt sichtbar aus. Wölfe, Bären und Huftiere laufen dabei weiter, Wildschweine und die meisten Monster bleiben stehen: Denen weichst du mit ein paar Schritten aus. Bist du beim Schlag außer Reichweite oder hinter einer Mauer, geht er ins Leere; das Tier setzt aber nach.",
                "Beim Schwimmen richtest du wenig aus, am meisten noch mit einem Speer.",
                "Tötest du ein Monster, liegt seine Beute gleich am Boden. Zerfällt es im Tageslicht oder verschwindet es von selbst, bleibt nichts."),
            P.Table([.. foeRows]),
            P.Heading("Kriegswaffen"),
            P.List(
                "Schmiedbar sind Streitkolben, Streitaxt, Rabenschnabel (einhändig) sowie Hellebarde, Zweihandaxt und Pike (zweihändig)."),
            P.List([.. ToolForms.WarForms.Select(f => ToolForms.Note(ToolForms.Of(Metal.Iron, f)))]),
            P.Heading("Rüstung"),
            P.List(
                "Rüstung hat drei Felder im Charakterfenster (~character~): Kopf, Körper, Beine; Umschalt + Klick im Inventar legt sie an. Kleidung hat eigene Felder daneben und wärmt nur.",
                "Rüstung baut man aus einzelnen Teilen am Rüstungsständer: an acht Stellen Polster, Kette und außen Platte, Schuppen, Lamellen oder Brigantine, am Helm dazu Visier und Zier, mit Nähzeug zu einem Stück je Zone verbunden. Metallstiefel gibt es nicht.",
                "Rüstung schützt nur gegen Tiere und Monster. Jeder Treffer geht auf eine Stelle: Nur was dort sitzt, hält ihn auf und nutzt sich ab. Leere Stellen und kaputte Teile schützen nicht.",
                "Je schwerer die Rüstung, desto langsamer gehst und zielst du, desto länger dauert ein Verband und desto schneller wirst du hungrig (siehe Rüstung bauen)."),
            P.Table([.. setRows]),
            P.Heading("Schilde"),
            P.List([
                $"Schild in die Nebenhand (X tauscht mit dem gewählten Feld). Umschalt halten, um von vorn zu blocken: Er fängt dann {Shields.ChanceRaised * 100:0} % der Schläge und jedes Geschoss ab. Hängt er nur am Arm, fängt er jeden fünften Angriff.",
                $"Er deckt {Shields.HalfAngle * 180 / System.Math.PI:0} Grad zu jeder Seite. Kommt etwas von steil oben oder unten, musst du hinsehen.",
                "Was über seinen Wert hinausgeht, trifft auf die Rüstung. Jeder Angriff von vorn nutzt ihn ab.",
                "Mit Zweihandwaffen, Bogen und Armbrust geht das nicht.",
                "Metallschilde halten viel länger und fangen mehr ab als Holz.",
                "Den hölzernen Buckler spaltest du mit dem Beil aus einem Stamm, ohne Säge. Die größeren brauchen Bretter, die aus Metall Blech auf einem Kern aus Brettern.",
                .. Shields.Sizes.Select(size => $"{ItemRegistry.Get(Shields.Of(null, size)).Name}: {Recipes.CostOf(Shields.Of(null, size))}. Aus Kupfer: {Recipes.CostOf(Shields.Of(Metal.Copper, size))}.")]),
            P.Table([.. shieldRows]),
            P.See("guide:monster", "guide:tiere", "guide:ruestung", "guide:jagd", "guide:heilen", "guide:ruinen", "guide:amboss", "guide:werkzeuge", "guide:wetter", "guide:licht", "guide:schlafen"),
        ],
        [
            .. ItemRegistry.All.Where(d => d.Shield is not null).Select(d => d.Id),
            .. ItemRegistry.All.Where(d => d.Tool is { } t && (t.Kind == ToolKind.Sword && t.Form != ToolForm.Club || ToolForms.WarForms.Contains(t.Form)))
                .Select(d => d.Id),
            .. ItemRegistry.All.Where(d => d.Armor is { Protection: > 0 }).Select(d => d.Id),
        ]);
    }
}
