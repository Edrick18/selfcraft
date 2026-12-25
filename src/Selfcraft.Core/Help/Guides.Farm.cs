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
            $"{c.Name}|{Nutrients.Names[(int)c.Main]}|{c.GrowthMonths * Rules.DaysPerMonth:0}|{c.ColdDamageBelow:0} / {c.HeatDamageAbove:0}"));
        var fertilizerRows = new List<string> { "Mittel|füllt auf" };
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
            P.Heading("Beeren, Trauben und Bäume"),
            P.List(
                "Reife Beerensträucher pflückst du mit Rechtsklick; sie tragen wieder. Abbauen gibt weniger.",
                "Reife Weinreben: Rechtsklick pflückt die Trauben. Abgebaut geben sie die Rebe und ein paar Trauben; die Rebe setzt du auf Erde oder Gras neu. Trauben gibt es von Juni bis Oktober.",
                "Baumsamen fallen selten aus dem Laub, jeder aus dem seiner Art, beim Abbauen und beim Fällen. Mit Umschalt + Rechtsklick auf Erde pflanzen: Nach ein bis zwei Tagen steht ein Setzling, später ein Baum derselben Art.",
                "Beim Bambus fällt gleich der Setzling aus dem Laub; den setzt du wie einen Block auf Erde.",
                $"Gepflanzt wächst jede Art überall, auch weit weg von ihrer Heimat. Es muss nur mindestens {TreeSeeds.Degrees(TreeSeeds.LeastTemperature(TreeKind.Oak))} °C warm sein, für die Lärche {TreeSeeds.Degrees(TreeSeeds.LeastTemperature(TreeKind.Larch))} °C; ist es kälter, warten Samen und Setzling auf wärmeres Wetter."),
            P.Table([.. treeRows]),
            P.See("guide:zugtiere", "guide:getraenke", "guide:vorraete", "guide:heilen", "guide:herden", "guide:brenngrube", "guide:wetter", "guide:maschinen"),
        ],
        [
            .. Enumerable.Range(0, Soil.Tiers).Select(Soil.Farmland),
            .. Farming.Crops.SelectMany(c => Variants(c.FirstStage, c.Stages).Prepend(c.Seed)),
            BlockIds.DeadCrop, ItemIds.Wheat, ItemIds.FlaxGrain, ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Rye,
            ItemIds.Cabbage, ItemIds.Parsnip, ItemIds.Soybean, ItemIds.Peanut, ItemIds.Amaranth, ItemIds.Sunflower, ItemIds.Rice,
            ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava, ItemIds.Pineapple, ItemIds.PineappleSlice, ItemIds.Pumpkin,
            ItemIds.PumpkinSlice, ItemIds.Fennel, ItemIds.Licorice, .. Variants(BlockIds.PumpkinVine0, 5),
            .. Variants(BlockIds.PumpkinFruit0, 4), ItemIds.OakSeed, BlockIds.TreeSeedling, BlockIds.Sapling, .. TreeSeedItems.Ids,
            .. TreeSeeds.Kinds.Select(TreeSeeds.SaplingOf), .. TreeSeeds.Kinds.Select(TreeSeeds.SeedlingOf).Where(id => id != 0), BlockIds.BerryBush,
            BlockIds.BerryBushRipe, ItemIds.Berries, ItemIds.BoneMeal, ItemIds.Saltpeter, ItemIds.Phosphorite, ItemIds.Potash,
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
            P.Text("Wildschweine, Schafe, Ziegen, Auerochsen, Rehe und Wölfe leben in Herden. Manche Tiere kannst du halten, füttern und vermehren."),
            P.Text("Männchen erkennst du von Weitem: den Hirsch am Geweih, den Widder an den Schneckenhörnern, den Bock an langen Hörnern und Bart, den Keiler am dunklen Fell mit Hauern und Kamm, den Stier am schwarzbraunen Fell mit hellem Rückenstrich, den Hahn am bunten Gefieder. Frischlinge sind gestreift, Kitze getupft."),
            P.Heading("Halten"),
            P.List(
                "Ein Flechtzaun hält sie zurück, sie springen nicht darüber.",
                "Ein wilder Keiler geht von selbst auf Spieler los, die ihm zu nahe kommen (bis zur dritten Generation). Scheue Tiere fliehen, wenn du rennst.",
                "Triffst du eins, hört es die ganze Herde. Manche wehren sich, verletzte Tiere fliehen.",
                $"Jede Generation in deiner Obhut wird zahmer. Zahme Tiere lassen ab und zu {NameOf(ItemIds.Manure)} fallen."),
            P.Heading("Füttern und vermehren"),
            P.List(
                "Futter auf den Boden werfen (Q) oder in einen Futtertrog legen (Rechtsklick öffnet ihn; 8 Portionen). Wölfe fressen nur vom Boden.",
                "Tiere nehmen zuerst, was auf dem Boden liegt. Kommen sie nicht heran, etwa weil es hinter dem Zaun liegt, gehen sie nach kurzer Zeit zum Trog.",
                "Pastinaken fressen Schweine, Schafe, Ziegen und Rinder nicht, Ziegen auch keinen Reis.",
                "Ein Weibchen braucht genug Futter und ein erwachsenes Männchen in der Nähe (10 Blöcke). Dann wird es trächtig; nach der Tragzeit kommen die Jungen.",
                "Rechtsklick auf ein Tier zeigt Art, Generation, Zustand und ob es trächtig ist. Rehe vermehren sich nicht in Gefangenschaft."),
            P.Table([.. stockRows]),
            P.Recipes(BlockIds.Trough, BlockIds.Henbox),
            P.Heading("Melken (Ziegen und Kühe)"),
            P.List(
                $"Leeren Holzeimer in die Hand, auf das Weibchen blicken und die rechte Taste {Livestock.MilkSeconds:0} Sekunden halten: {Livestock.MilkLiters:0} Liter.",
                $"Nur Weibchen, die in den letzten {Livestock.LactatingDays:0} Tagen geworfen haben, und nur einmal am Tag.",
                "Wilde Tiere werden unruhig und wehren sich; ab der dritten Generation halten sie still."),
            P.Heading("Hühner"),
            P.List(
                $"Hühner fressen {NameOf(ItemIds.Wheat)}, Leinsamen, Roggen, Amaranth, Sonnenblumenkerne und Reis aus dem Trog oder vom Boden.",
                "Satte Hennen legen ins Legenest in der Nähe (es fasst 3 Eier), sonst manchmal auf den Boden.",
                "Ist ein Hahn in der Nähe, ist das Ei befruchtet. Liegt ein befruchtetes Ei im vollen Nest, brütet die Henne einige Tage, dann schlüpfen Küken.",
                $"Küken werden nach {Chickens.GrowHours(Chickens.Chick):0} Stunden zu Junghennen oder -hähnen, diese nach {Chickens.GrowHours(Chickens.HenPoult):0} bzw. {Chickens.GrowHours(Chickens.RoosterPoult):0} Stunden erwachsen.",
                "Rechtsklick auf ein Huhn zeigt Art, Generation und ob es satt genug zum Legen ist."),
            P.Show(ItemIds.Egg, ItemIds.FertileEgg),
            P.Heading("Milch, Quark und Käse"),
            P.List(
                $"Milch ins Fass gießen. Nach {Dairy.CurdHours:0} Stunden liegt Quark im Ergebnisfeld ({Dairy.LitersPerQuark} Liter je Stück).",
                $"Im Eimer wird Milch nach etwa {Farming.ShelfLifeDays(ItemIds.BucketMilk):0} Tagen schlecht, und Umfüllen macht sie nicht wieder frisch. Im Edelstahltank altert sie nicht.",
                $"Leg ein Leinen auf den Boden oder einen Tisch, nimm 4 Quark in die Hand und halte die rechte Taste, bis die Molke heraus ist. Mit 2 Salz aus dem Gepäck gibt das 4 Laibe frischen Käse, und das Leinen kannst du wieder nehmen.",
                $"{NameOf(ItemIds.CheeseYoung)} in Truhe oder Gefäß im Keller reift in {Dairy.RipenMinutes / (24 * 60)} Tagen zu Käse."),
            P.Recipes(ItemIds.CheeseYoung),
            P.See("guide:zugtiere", "guide:kadaver", "guide:jagd", "guide:vorraete", "guide:getraenke", "guide:bauen", "guide:kochtopf"),
        ],
        [
            BlockIds.Henbox, BlockIds.Trough, ItemIds.Egg, ItemIds.FertileEgg, ItemIds.BucketMilk, ItemIds.Quark, ItemIds.CheeseYoung,
            ItemIds.Cheese,
        ]);

        // ---------------- Kadaver ----------------
        var yieldRows = new List<string> { "Tier|Ausbeute (im Schnitt)|Knochen" };
        yieldRows.AddRange(Creatures.All.Where(c => Remains.LeavesCarcass(c)).Select(c =>
            $"{c.Name}|{string.Join(", ", c.Drops.Select(d => $"{d.Avg:0.#} {NameOf(d.Item)}"))}|{Remains.BoneCount(c.Kind)}"));

        yield return new LexiconPage("guide:kadaver", Farm, "Kadaver ausnehmen",
        [
            P.Heading("So geht es"),
            P.List(
                "Ein erlegtes Tier bleibt als Kadaver liegen. Monster zerfallen: Was sie fallen lassen, liegt gleich am Boden (siehe Kampf, Rüstung und Schilde).",
                $"Messer in die Hand, auf den Kadaver blicken und die rechte Taste {Remains.ButcherSeconds(EntityKind.Deer):0} Sekunden halten. Das Messer nutzt sich ab.",
                "Ein Fenster mit der Ausbeute öffnet sich. Rechtsklick öffnet es wieder, falls noch etwas darin liegt.",
                "Ist alles genommen, bleiben Knochen liegen: Rechtsklick sammelt sie auf.",
                $"Ein liegen gelassener Kadaver ist nach {Remains.CarcassDays:0} Tag zu Knochen verwest; Knochen verschwinden nach {Remains.BonesDays:0} Tagen."),
            P.Heading("Was man bekommt"),
            P.List(
                "Fleisch und Fett gibt es mehr, je besser das Tier genährt war (abgemagert, mager, gut genährt, fett). Fell und Federn bleiben gleich.",
                "Ein Rohfell ist eine kleine Haut. Je größer das Tier, desto mehr Stücke gibt es.",
                "Das Hackmesser bringt im Schnitt die Hälfte mehr.",
                "Große Tiere geben auch Sehnen, Auerochse, Ziegenbock und Widder dazu Horn. Beides braucht man zum Bogenbau.",
                "Jungtiere geben eine kleine Ausbeute gleich am Boden, Küken nichts."),
            P.Table([.. yieldRows]),
            P.See("guide:jagd", "guide:kampf", "guide:herden", "guide:vorraete", "guide:feuerstelle", "guide:ackerbau"),
        ],
        [ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.Hide, ItemIds.Feather, ItemIds.Bone, ItemIds.Tallow]);

        // ---------------- Jagd ----------------
        string[] epochs = EpochNames;
        var launcherRows = new List<string> { "Waffe|Epoche|spannt / lädt (s)|Schuss|Haltbarkeit" };
        launcherRows.AddRange(Hunting.Launchers.Select(l =>
            $"{NameOf(l.Item)}|{epochs[(int)l.Epoch]}|{l.Draw:0.##}|{Hunting.ShotText(l)}|{(l.Powered ? "zerbricht nicht" : WearRules.Lasts(l.Durability))}"));

        yield return new LexiconPage("guide:jagd", Farm, "Jagd",
        [
            P.Heading("Bogen"),
            P.List(
                "Bogen in die Hand, Pfeile ins Gepäck. Rechte Taste halten zum Spannen, loslassen zum Schießen.",
                $"Mindestens {Hunting.BowMinShare * 100:0} % gespannt; je weiter gespannt, desto schneller und stärker der Pfeil.",
                "Pfeile fallen im Flug: auf weite Ziele etwas höher zielen.",
                "Holzart und Sehne ändern Kraft, Tempo und Haltbarkeit ein wenig (siehe Bogenbau)."),
            P.Heading("Armbrust"),
            P.List(
                "Rechte Taste halten, bis sie geladen ist. Der nächste Rechtsklick schießt. Sie bleibt geladen.",
                "Armbrüste brauchen Bolzen (nur aus Eisen oder Stahl).",
                "Die Repetierarmbrust fasst mehrere Bolzen und schießt bei gehaltener Taste weiter."),
            P.Heading("Speere"),
            P.List(
                "Speer in die Hand, rechte Taste zum Ausholen halten, loslassen zum Werfen. Mit der linken Taste stichst du.",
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
            P.See("guide:bogenbau", "guide:armbrustbau", "guide:kadaver", "guide:kampf", "guide:ruinen", "guide:klopfen", "guide:amboss", "guide:herden", "guide:vorderlader"),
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
        var foeRows = new List<string> { "Gegner|Leben|Schaden|Rüstung|Beute" };
        foeRows.AddRange(Creatures.All.Where(c => c.Damage > 0).Select(c => $"{c.Name}|{c.Health:0.#}|{c.Damage:0.#}|{c.Armor * 100:0} %|{LootOf(c)}"));
        var setRows = new List<string> { "Metall|nur Kette|nur Platte|voller Satz mit Leinenpolster" };
        setRows.AddRange(ArmorParts.Metals_.Select(m =>
        {
            float chain = ArmorParts.Protection(ArmorForm.Chain, ArmorParts.StuffOf(m)), plate = ArmorParts.Protection(ArmorForm.Plate, ArmorParts.StuffOf(m));
            float full = System.Math.Min(ArmorRules.MaxProtection, ArmorParts.Protection(ArmorForm.Padding, ArmorStuff.Linen) + chain + plate);
            return $"{MetalData.Name(m)}|{chain * 100:0} %|{plate * 100:0} %|{full * 100:0} %";
        }));
        var shieldRows = new List<string> { "Schild aus Holz|blockt|Laufen beim Blocken|hält" };
        shieldRows.AddRange(Shields.Sizes.Select(size =>
        {
            var s = ItemRegistry.Shield(Shields.Of(null, size))!;
            return $"{NameOf(Shields.Of(null, size))}|{s.Block * 100:0} %|{s.Walk * 100:0} %|{WearRules.Lasts(s.Durability)}";
        }));

        foreach (var page in MonsterPages()) yield return page; // Guides.Monsters.cs

        yield return new LexiconPage("guide:kampf", Farm, "Kampf, Rüstung und Schilde",
        [
            P.Heading("Angreifen"),
            P.List(
                "Linksklick auf das Ziel. Nach jedem Schlag dauert es einen Moment, bis du wieder zuschlagen kannst; schwere Waffen brauchen länger.",
                $"Die bloße Faust macht {ItemRegistry.FistDamage:0.#} Schaden. Eine Waffe mit Durchschlag übergeht einen Teil der Rüstung des Gegners.",
                "Monster erscheinen nur im Dunkeln: nachts draußen, in Höhlen und in den dunklen Räumen der Ruinen. Wer sie sind und was gegen jedes hilft, steht auf der Seite „Monster“.",
                $"Stehst du im Licht (heller als {Darkness.MaxLight} von {LightRegion.MaxLight}), greifen Monster dich nicht an und folgen dir nicht; sie lauern am dunklen Rand. Eine Fackel oder Lampe in der Hand zählt mit. Triffst du ein Monster aus dem Licht heraus, flieht es erst einmal. Im Dunkeln jagen sie dich wieder.",
                "Wölfe und Bären greifen auch im Licht an, Keiler und andere wehren sich. Jedes Tier holt kurz sichtbar aus. Bist du beim Schlag außer Reichweite, geht er ins Leere; das Tier setzt aber nach.",
                "Tötest du ein Monster, liegt seine Beute gleich am Boden. Zerfällt es im Tageslicht oder verschwindet es von selbst, bleibt nichts."),
            P.Table([.. foeRows]),
            P.Heading("Kriegswaffen"),
            P.List(
                "Schmiedbar sind Streitkolben, Streitaxt, Rabenschnabel (einhändig) sowie Hellebarde, Großaxt und Pike (zweihändig)."),
            P.List([.. ToolForms.WarForms.Select(f => ToolForms.Note(ToolForms.Of(Metal.Iron, f)))]),
            P.Heading("Rüstung"),
            P.List(
                "Rüstung hat drei Felder im Inventar (Kopf, Körper, Beine); Umschalt + Klick legt sie an. Kleidung hat eigene Felder darunter und wärmt nur.",
                "Rüstung baut man aus einzelnen Teilen am Rüstungsständer: an acht Stellen Polster, Kette und außen Platte, Schuppen, Lamellen oder Brigantine, am Helm dazu Visier und Zier, mit Nähzeug zu einem Stück je Zone verbunden. Metallstiefel gibt es nicht.",
                $"Rüstung schützt nur gegen Tiere und Monster, höchstens {ArmorRules.MaxProtection * 100:0} %. Jeder Treffer nutzt die Teile an der getroffenen Stelle ab; kaputte Teile schützen nicht mehr."),
            P.Table([.. setRows]),
            P.Heading("Schilde"),
            P.List([
                "Schild in die Nebenhand (X tauscht mit dem gewählten Feld). Umschalt halten, um von vorn zu blocken.",
                "Mit Zweihandwaffen, Bogen und Armbrust geht das nicht.",
                "Metallschilde halten viel länger und blocken mehr als Holz.",
                "Den hölzernen Buckler spaltest du mit dem Beil aus einem Stamm, ohne Säge. Die größeren brauchen Bretter, die aus Metall Blech auf einem Kern aus Brettern.",
                .. Shields.Sizes.Select(size => $"{ItemRegistry.Get(Shields.Of(null, size)).Name}: {Recipes.CostOf(Shields.Of(null, size))}. Aus Kupfer: {Recipes.CostOf(Shields.Of(Metal.Copper, size))}.")]),
            P.Table([.. shieldRows]),
            P.See("guide:monster", "guide:ruestung", "guide:jagd", "guide:heilen", "guide:ruinen", "guide:amboss", "guide:werkzeuge", "guide:wetter", "guide:licht", "guide:schlafen"),
        ],
        [
            .. ItemRegistry.All.Where(d => d.Shield is not null).Select(d => d.Id),
            .. ItemRegistry.All.Where(d => d.Tool is { } t && (t.Kind == ToolKind.Sword && t.Form != ToolForm.Club || ToolForms.WarForms.Contains(t.Form)))
                .Select(d => d.Id),
            .. ItemRegistry.All.Where(d => d.Armor is { Protection: > 0 }).Select(d => d.Id),
        ]);
    }
}
