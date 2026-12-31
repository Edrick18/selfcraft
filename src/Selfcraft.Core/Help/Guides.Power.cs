using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> PowerPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string WindPower(int sets, int perSet) => $"{(int)System.Math.Round(sets * perSet * Winds.MeanForce)} / {sets * perSet}";

        // Was das Hammerwerk schlägt, je Vorlage eine Zeile
        var hammerRows = Forging.All.Where(r => TripHammers.Forges(r)).Select(r => $"{r.Name}|{(r.Ingots > 1 ? r.Ingots + " × " : "")}{N(r.Input)}|{(r.Output.Count > 1 ? r.Output.Count + " × " : "")}{N(r.Output.Id)}")
            .Prepend("Vorlage|auf den Amboss|fertig").ToArray();

        // ---------------- Räder, Achsen und Getriebe ----------------
        var windRows = Enumerable.Range(1, Rotors.LargeSailSets)
            .Select(n => $"{n}|{(n <= Rotors.SmallSailSets ? WindPower(n, Rotors.SmallPowerPerSet) : "–")}|{WindPower(n, Rotors.LargePowerPerSet)}")
            .Prepend("Segelsätze|Windrotor|Großer Windrotor").ToArray();
        var demandRows = new (string Name, ushort Block)[]
            {
                (N(BlockIds.Millstone), BlockIds.Millstone), (N(BlockIds.Sawmill), BlockIds.Sawmill), (N(BlockIds.WireDrawer), BlockIds.WireDrawer),
                (N(BlockIds.TripHammer), BlockIds.TripHammer), (N(BlockIds.BlastFurnace), BlockIds.BlastFurnace), (N(BlockIds.Pump), BlockIds.Pump),
                (N(BlockIds.BeltRoller), BlockIds.BeltRoller), (N(Content.EpochIds.RubberRoller), Content.EpochIds.RubberRoller), (N(BlockIds.Grabber), BlockIds.Grabber),
                (N(BlockIds.ScoopWheel), BlockIds.ScoopWheel), (N(BlockIds.StampMill), BlockIds.StampMill),
                (N(Rolling.Mill), Rolling.Mill),
                (N(BlockIds.Lathe), BlockIds.Lathe), (N(BlockIds.CasePress), BlockIds.CasePress),
            }
            .Select(d => $"{d.Name}|{Mechanics.Demand(d.Block)}").Prepend("Verbraucher|braucht Kraft").Append("Herd mit Bratenwender|2").ToArray();

        yield return new LexiconPage("guide:raeder", Power, "Räder, Achsen und Getriebe",
            [
                LexiconPart.Text("Wasserräder, Windräder, Göpel und Dampfmaschinen erzeugen Kraft. Achsen und Getriebe tragen sie zu den Maschinen. Alles, was sich mit passenden Anschlüssen berührt, bildet ein Netz. Ein Fenster zeigt, wie viel Kraft erzeugt und gebraucht wird."),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    "Ein Rad steht so, dass man beim Setzen an seiner Achse entlang auf das Rad schaut.",
                    "Alle Felder, die es überstreicht, müssen frei sein (Luft, Wasser oder Gras)."),
                LexiconPart.Heading("Wasserrad"),
                LexiconPart.List(
                    $"Zuerst die Nabe setzen, dann das Rad in Stufen darauf bauen: {string.Join(", ", Rotors.SmallStages.Select(x => $"{x.Name} {x.Count} {(x.Item == ItemIds.Nails0 ? "Nägel und Bänder" : "Bretter")}{(x.Resin > 0 ? $" und {x.Resin} Harz" : "")}"))}. Dazu mit Brettern oder Nägeln in der Hand auf die Nabe klicken; Harz kommt aus dem Gepäck.",
                    $"Das kleine Rad ist 3 × 3 groß. Jedes Schaufelfeld in fließendem Wasser gibt {Rotors.WaterPowerPerCell} Kraft, höchstens {Rotors.SmallWaterMax}.",
                    "Stehendes Wasser (Quellen, Seen, Meer) treibt nichts an. Ein Fluss schon: ruhig zieht er mit halber Kraft, in einem schnellen Bach mit voller. Wasser fließt auf festem Boden bis zu 7 Blöcke weit und fällt Stufen hinunter.",
                    $"Großes Rad: Rechtsklick mit Brettern auf das kleine Rad baut es in drei Stufen aus: {string.Join(", ", Enumerable.Range(0, Rotors.LargeWheelStages).Select(i => $"{Rotors.StageNames[i]} {Rotors.StagePlanks[i]} Bretter"))}.",
                    $"Fertig ist es 5 × 5 groß. Wieder gibt jedes Schaufelfeld in fließendem Wasser {Rotors.WaterPowerPerCell} Kraft, höchstens {Rotors.LargeWaterMax}. Unfertig gibt es gar keine.",
                    "Abbauen gibt die Nabe und etwa 80 % der verbauten Bretter, des Harzes und der Nägel zurück (Nägel als Kupfernägel)."),
                LexiconPart.Recipes(BlockIds.WaterWheel),
                LexiconPart.Heading("Windrad"),
                LexiconPart.List(
                    $"Rechtsklick mit Segeln setzt einen Segelsatz an; dafür müssen {Rotors.SailsPerSet} Segel im Inventar liegen. An den kleinen Windrotor passen Segel, an den großen nur große Segel.",
                    $"Der kleine Windrotor fasst {Rotors.SmallSailSets} Sätze (dann {2 * Rotors.SmallSailSets + 1} × {2 * Rotors.SmallSailSets + 1}), der große {Rotors.LargeSailSets} Sätze (dann {2 * Rotors.LargeSailSets + 1} × {2 * Rotors.LargeSailSets + 1}).",
                    "Der Wind wechselt: Alle sechs Stunden zieht eine neue Windlage auf, von der Flaute (das Rad steht) über schwache, mittlere und starke Brise bis zum Sturm. Die Tabelle zeigt die Kraft beim mittleren Wind und bei Sturm.",
                    "Über der Nabe muss freier Himmel sein: nichts Festes darüber.",
                    "Stoßen die Segel an einen Block, reißen alle ab und fallen zu Boden. Beim Abbauen bekommt man die Segel zurück.",
                    "Hoch oben weht mehr Wind: ab 10 Blöcken über dem Meer je Block etwa 1 % mehr, unter dem Meeresspiegel deutlich weniger.",
                    "Steht ein zweiter Rotor mit Segeln zu nah (etwa das Anderthalbfache der Segellänge), halbiert sich die Kraft."),
                LexiconPart.Table(windRows),
                LexiconPart.Recipes(BlockIds.Windmill, BlockIds.WindmillLarge, ItemIds.Sail, ItemIds.LargeSail),
                LexiconPart.Heading("Göpel"),
                LexiconPart.Text($"Wo weder Bach noch Wind ist, dreht ein Tier die Welle: Es läuft im Kreis und gibt bis zu {Draft.Strength(Entities.EntityKind.Cattle, Entities.Livestock.Male)} Kraft, solange es Futter bekommt."),
                LexiconPart.Heading("Achsen und Getriebe"),
                LexiconPart.List(
                    "Achse: leitet nur über ihre beiden Enden. Sie liegt in Blickrichtung; schaut man steil nach oben oder unten, steht sie senkrecht.",
                    "Winkelgetriebe: für Ecken (zwei Anschlüsse im rechten Winkel). Es richtet sich nach den Teilen daneben aus, auch wenn später etwas dazukommt.",
                    "Stirnrad: verbindet Wellen, die nebeneinander laufen. Es sitzt mit seiner Welle an der Seite, an die du es setzt; zwei Stirnräder in einer Ebene greifen ineinander und drehen sich gegenläufig, gleich schnell.",
                    "Großes Zahnrad: die Welle sitzt oben und unten, am Rand kann man an den vier Seiten abgreifen. Der Rand dreht 5,5-mal so schnell; Maschinen dort arbeiten schneller und brauchen entsprechend mehr Kraft.",
                    "Verteilergetriebe: verteilt die Kraft an alle sechs Seiten, ohne die Drehzahl zu ändern.",
                    "Bremse: Rechtsklick zieht sie an oder löst sie. Angezogen steht das ganze Netz.",
                    "Übertragung und Kupplung: Die Übertragung leitet nur, solange eine eingerückte Kupplung direkt neben ihr steht. Rechtsklick auf die Kupplung rückt sie ein oder aus."),
                LexiconPart.Heading("Kraftbedarf"),
                LexiconPart.Text("Maschinen ziehen Kraft nur, während sie arbeiten. Reicht sie nicht für alle, laufen alle im Netz langsamer. Ohne Kraft oder mit angezogener Bremse steht alles. Lange Achsen und Getriebe kosten ein wenig Kraft."),
                LexiconPart.Table(demandRows),
                LexiconPart.Recipes(BlockIds.Axle, BlockIds.AngledGear, Content.FurnishIds.SpurGear, BlockIds.LargeGear, BlockIds.Distributor, BlockIds.Brake, BlockIds.Transmission, BlockIds.Clutch, ItemIds.Gear),
                LexiconPart.Text("Bleibt Kraft übrig, macht ein Dynamo am Rad oder an der Achse Strom daraus (siehe Strom)."),
                LexiconPart.See("guide:goepel", "guide:maschinen", "guide:dampf", "guide:strom", "guide:foerdern", "guide:hochofen"),
            ],
            [
                BlockIds.WaterWheel, BlockIds.Windmill, BlockIds.WindmillLarge, ItemIds.Sail, ItemIds.LargeSail, BlockIds.Axle, BlockIds.AngledGear, Content.FurnishIds.SpurGear,
                BlockIds.LargeGear, BlockIds.Distributor, BlockIds.Brake, BlockIds.Transmission, BlockIds.Clutch, ItemIds.Gear,
            ]);

        foreach (var page in GinPages()) yield return page; // Guides.Draft.Gin.cs

        // ---------------- Maschinen ----------------
        var millRows = Mechanics.Recipes.Where(r => r.Machine == ContainerKind.Mill)
            .Select(r => $"{N(r.Input)}|{(r.OutputCount > 1 ? r.OutputCount + " × " : "")}{N(r.Output)}|{r.Seconds:0} s")
            .Prepend("Hinein|heraus|Zeit").ToArray();

        yield return new LexiconPage("guide:maschinen", Power, "Maschinen",
            [
                LexiconPart.Text("Maschinen arbeiten mit der Kraft aus einer Achse. Im Fenster liegen links das Feld „Eingang“, rechts „Fertig“. Trichter und Greifer können sie beschicken und leeren."),
                LexiconPart.Heading("Antrieb"),
                LexiconPart.Text("Sägewerk und Drahtzieherei nehmen Kraft nur über ihre Rückseite. Beim Setzen dreht sich die Rückseite zu einer Achse, die schon daneben liegt; sonst zeigt sie von dir weg. Wo kein Rad steht, treibt ein Elektromotor die Achse."),
                LexiconPart.Heading("Handmühle"),
                LexiconPart.List(
                    "Von Hand: oben auf dem Läuferstein die rechte Maustaste gedrückt halten.",
                    "Rechtsklick an der Seite öffnet das Fenster.",
                    "Mit einer Achse von oben oder unten mahlt sie allein.",
                    $"Sie braucht Platz: Jeder feste Block an einer der vier Seiten nimmt ein Viertel der Leistung ({Mechanics.MillSideLoss * 100:0} %)."),
                LexiconPart.Table(millRows),
                LexiconPart.Heading("Sägewerk und Drahtzieherei"),
                LexiconPart.List(
                    $"Sägewerk: ein Stamm wird zu {Mechanics.RecipeFor(ContainerKind.Sawmill, BlockIds.Log)!.OutputCount} Brettern ({Mechanics.RecipeFor(ContainerKind.Sawmill, BlockIds.Log)!.Seconds:0} s), doppelt so vielen wie mit der Handsäge. Jede Baumart gibt ihre eigenen. Bretter und Bretterblöcke sägt es weiter zu Stöcken.",
                    "Drahtzieherei: ein Kupferbarren wird zu 3 Kupferdraht (4 s).",
                    "Die Zeiten gelten bei voller Kraft."),
                LexiconPart.Heading("Hammerwerk"),
                LexiconPart.List(
                    "Das Hammerwerk steht neben einem Amboss aus Bronze oder Eisen (der Kupferamboss ist zu weich); der Kopf dreht sich beim Setzen selbst zum Amboss. Die Achse läuft quer durch die Nockenwelle (beide Enden gehen).",
                    "Das Metall legt man glühend auf den Amboss vor dem Kopf.",
                    $"Bei voller Kraft schlägt es {HelveMotion.Cams}-mal je Umdrehung der Welle.",
                    "Luppen werden zu Eisenbarren, Blasenstahl zu Stahlbarren; die Vorlage wählt es selbst. Blech stellt man selbst ein: den ersten glühenden Barren auflegen, „Blech“ wählen und den zweiten nachlegen. Für Kettenringe und Metallplättchen genügt ein Barren mit der passenden Vorlage.",
                    "Alle anderen Vorlagen gehen von Hand oder mit dem Dampfhammer.",
                    "Das fertige Stück bleibt glühend auf dem Amboss liegen. Was fehlt (Amboss, Metall, Hitze), steht da, wenn du das Hammerwerk anschaust."),
                LexiconPart.Table(hammerRows),
                LexiconPart.Heading("Hammerwerk ohne Handgriff"),
                LexiconPart.List(
                    "Greifer, Förderband, Rutsche und Trichter legen glühendes Metall auf den Amboss vor dem Kopf, immer ein Stück. Was zu kalt ist oder nicht passt, nimmt er nicht an. Ein Amboss ohne Hammerwerk nimmt gar nichts an.",
                    "Luppen und Blasenstahl gehen sofort. Für Barren merkt sich der Amboss die letzte Vorlage, die du von Hand gewählt hast: Blech, Kettenringe oder Metallplättchen. Sie steht da, wenn du das Hammerwerk anschaust. Beim Blech kommt der zweite Barren von selbst dazu.",
                    "Ein Greifer am Amboss oder ein Trichter darunter holt das fertige Stück ab.",
                    "Zum Erhitzen gehört eine Esse davor: Ein Greifer oder ein Trichter darunter nimmt dort heraus, was durchgeglüht ist.",
                    "Eisen- und Stahlblech braucht den großen Blasebalg an der Esse, der an derselben Welle hängen kann. Ohne ihn kühlt der erste Barren zu weit ab, bis der zweite durchgeglüht ist, und das Blech wird nicht fertig.",
                    "Wird ein Stück auf dem Amboss zu kalt, etwa weil die Kraft ausfällt, bleibt es liegen, bis du es wieder erhitzt."),
                LexiconPart.Recipes(BlockIds.Millstone, BlockIds.Sawmill, BlockIds.WireDrawer, BlockIds.TripHammer),
                .. WorksParts(), // Guides.Draft.Works.cs
                LexiconPart.See("guide:raeder", "guide:dampfhammer", "guide:stromgeraete", "guide:amboss", "guide:foerdern", "guide:hochofen"),
            ],
            [BlockIds.Millstone, BlockIds.Sawmill, BlockIds.WireDrawer, BlockIds.TripHammer, BlockIds.ScoopWheel, BlockIds.Flume, BlockIds.StampMill]);

        // ---------------- Dampf und Wasser ----------------
        yield return new LexiconPage("guide:dampf", Power, "Dampf und Wasser",
            [
                LexiconPart.Text("Die Dampfmaschine ist die stärkste Kraftquelle. Sie braucht Brennstoff und Wasser. Das Wasser holt eine Pumpe durch Rohre. Solange du noch kein Eisen hast, hebt es ein Schöpfrad (siehe Maschinen)."),
                LexiconPart.Heading("Dampfmaschine"),
                LexiconPart.List(
                    "Rechtsklick öffnet sie: Brennstoff einlegen. Sie nimmt alles, was brennt: jede Kohle, Koks und Holz, auch Stöcke und Trockengras.",
                    "Anzünden: Feuerbohrer oder brennende Fackel in die Hand, rechte Maustaste halten.",
                    $"Mit Wasser gibt sie {Mechanics.SteamEnginePower} Kraft. Ohne Wasser verbrennt sie trotzdem Brennstoff und liefert nichts.",
                    "Die Kraft kommt über die Rückseite; beim Setzen dreht sie sich zu einer Achse daneben.",
                    "Wasser bekommt sie, wenn Wasser direkt neben ihr ist, oder durch ein Rohr an den Speisewasserstutzen. Stehst du so vor ihr, dass die Antriebsseite von dir weg zeigt, ist der Stutzen rechts.",
                    $"Brennend braucht sie {WaterNet.SteamEngineUse:0} Liter Wasser je Minute.",
                    "An einer Dampfleitung läuft sie auch ohne eigenes Feuer und Wasser: Den Dampf macht dann ein Dampfkessel, der viele Maschinen zugleich versorgt (siehe Kesselhaus)."),
                LexiconPart.Recipes(BlockIds.SteamEngine),
                LexiconPart.Heading("Pumpe und Rohre"),
                LexiconPart.List(
                    "Die Pumpe steht direkt am Wasser. Die Kraft kommt von oben (eine Achse von oben).",
                    "Das Wasser verlässt sie nur durch ihren Auslauf; beim Setzen dreht er sich zu Rohr oder Anschluss daneben.",
                    $"Bei voller Kraft fördert sie {WaterNet.PumpFlow:0} Liter je Minute, braucht {Mechanics.Demand(BlockIds.Pump)} Kraft.",
                    "Rohre verbinden nach allen Seiten. Die Abnehmer, die der Pumpe am nächsten sind, bekommen zuerst, bei gleichem Abstand die Dampfmaschine vor dem Rieselrohr. Wer nichts mehr bekommt, bleibt trocken."),
                LexiconPart.Recipes(BlockIds.Pump, BlockIds.WaterPipe),
                LexiconPart.Heading("Rieselrohr"),
                LexiconPart.List(
                    "Das Rieselrohr wird von oben oder von den Seiten an die Leitung angeschlossen, nicht von unten.",
                    $"Mit Wasser ({WaterNet.IrrigatorUse:0} Liter je Minute) hält es Ackerboden im Umkreis von {Farming.IrrigatorRadius} Blöcken feucht, wenn es auf gleicher Höhe wie der Acker oder einen Block höher steht."),
                LexiconPart.Recipes(BlockIds.Irrigator),
                LexiconPart.Text("Auch der Dampfherd braucht Wasser und Dampf (siehe Kochherde). Ein Dampfgenerator direkt an der Dampfmaschine macht aus ihrer Kraft Strom (siehe Strom)."),
                LexiconPart.See("guide:kesselhaus", "guide:raeder", "guide:maschinen", "guide:strom", "guide:ackerbau", "guide:kochherde"),
            ],
            [BlockIds.SteamEngine, BlockIds.Pump, BlockIds.WaterPipe, BlockIds.Irrigator]);
    }
}
