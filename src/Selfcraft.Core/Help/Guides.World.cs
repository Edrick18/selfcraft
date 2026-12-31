using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Artikel über die Welt selbst: Landschaften und Klima, Höhlen, Gewässer und kleine Funde.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> WorldPages()
    {
        yield return new LexiconPage("guide:landschaften", World, "Landschaften und Klima",
        [
            P.Text("Das meiste Land besteht aus Wiesen, Wäldern und sanften Hügeln. Dazwischen liegen Gegenden mit eigenem Gesicht. Sie sind Hunderte Blöcke groß und gehen allmählich ineinander über."),
            P.Heading("Landformen"),
            P.Table(
                "Landschaft|Woran du sie erkennst|Wofür sie taugt",
                "Tafelberge|flache Kuppen mit Wänden in Stufen, meist Sandstein|weite Sicht, sicherer Bauplatz oben",
                "Schluchten|tiefe Einschnitte im hohen Land, oft mit Wasser am Grund|Erz und Gestein liegen in den Wänden offen",
                "Ebenen|weites, fast flaches Land|bestes Land für Haus, Felder und Bänder",
                "Karstland|heller Kalkstein mit Kegeln und Mulden|viel Kalk, viele Tropfsteine darunter",
                "Hochgebirge|steile Grate, oben Firn|Fels aller Art; der Aufstieg braucht Zeit und Vorräte",
                "Hügelland|runde Kuppen dicht an dicht|gute Stellen für Höhleneingänge am Hang"),
            P.List(
                "Schichten im Fels liegen selten waagrecht. Folge einer Schicht mit Erz schräg nach unten oder oben.",
                "Ein schmales, steil stehendes Band aus Basalt, Andesit oder Granit in anderem Gestein ist ein Gang. Er reicht weit in die Tiefe."),
            P.Heading("Klimazonen"),
            P.Text("Welche Zone wo liegt, hängt von Wärme und Regen ab. Nach Süden wird es wärmer, nach Norden kälter, und auf Bergen ist es kälter als im Tal."),
            P.Table(
                "Zone|Woran du sie erkennst|Was du dort findest",
                "Heide|lila Heidekraut, Ginster, heller Sand|Stöcke vom Ginster, Schafe; der Boden ist karg",
                "Savanne|hohes gelbes Gras, rissige Erde, einzelne Akazien|viel Trockengras, wenig Holz",
                "Wüste|Sanddünen, dazwischen Kies und Fels|Sand, Steine, Kakteen; kaum Holz und kein Gras",
                "Tundra|Moos, Flechten, Zwergsträucher, Ringe aus Steinen|manchmal Moosbeeren; Bäume nur in kleinen Gehölzen",
                "Eis und Firn|gefrorene Gewässer, Schnee auch im Sommer|nichts Essbares; warm anziehen"),
            P.List(
                "In der Wüste geben Säulenkakteen und dürre Sträucher Stöcke, Feigenkakteen Kaktusfeigen und Kugelkakteen Trockengras.",
                "Kakteen stechen, wenn du sie berührst. Hackst du einen Säulenkaktus unten ab, fällt die ganze Säule.",
                "Grüne Streifen in Wüste und Savanne zeigen einen Fluss. Dort wachsen Gras und Bäume, und der Boden ist besser.",
                "In der Savanne und im gemäßigten Land triffst du viele Tiere, in der Heide vor allem Schafe und Hasen, in der Tundra nur noch einzelne Herden.",
                "Wüste und Firn sind fast leer. In der Wüste suchst du am besten an grünen Flussufern nach Hasen und Ziegen.",
                "Heideboden, Flechtenboden und rissige Erde lassen sich hacken, sind aber sehr karg (5 %). Moosboden und dürrer Grasboden sind etwas besser (25 %). Ohne Dünger wächst dort alles langsam.",
                "Sand und Firn tragen keinen Acker.",
                "Hohes Savannengras gibt mit Messer oder Sense Trockengras wie gewöhnliches hohes Gras."),
            P.Show(ItemIds.Stick, ItemIds.DryGrass, ItemIds.Berries, BlockIds.Sand),
            P.Heading("Torf"),
            P.List(
                $"Wo es feucht und nicht zu warm ist ({TerrainGenerator.PeatMinTemperature:0} bis {TerrainGenerator.PeatMaxTemperature:0} °C im Jahresmittel), liegt in flachen Senken Torf, am häufigsten im Sumpf. Du erkennst ihn an dunkelbraunem Boden mit schütterem, gelbgrünem Gras.",
                $"Ein Lager ist meist 15 bis 35 Blöcke breit und höchstens drei Blöcke dick. Stich ihn mit der Schaufel: Jeder Block gibt {Peat.PiecesPerBlock - Peat.PiecesSpread:0} bis {Peat.PiecesPerBlock + Peat.PiecesSpread:0} Torfstücke.",
                $"Torfstücke brennen heißer als Feuerholz ({Peat.BurnTemperature:0} statt {Items.Heat.FuelTemperature(ItemIds.Firewood):0} °C), auch in Brenngrube, Herd und Dampfkessel. Für Kupfer reicht es nicht.",
                "Setzlinge und Blumen wachsen auf Torf, Acker wird nicht daraus."),
            P.Show(ItemIds.PeatPiece),
            P.Heading("Eis und Schnee im Jahr"),
            P.List(
                "In kühlen Gegenden frieren Seen im Winter vom Ufer her zu und brechen im Frühling in Schollen wieder auf. Nur im hohen Norden bleibt das Eis das ganze Jahr.",
                "Im Sommer taut an den Bergen der untere Rand des Firns und gibt den Boden frei, im Winter kehrt er zurück.",
                $"Rund um ein Wasserrad oder eine Pumpe ({Server.GameServer.CurrentKeepsOpen} Blöcke weit) hält die Strömung das Wasser offen.",
                "Unter einem Dach friert und taut nichts."),
            P.Heading("Der Startpunkt"),
            P.Text("Eine neue Welt beginnt möglichst auf Gras mit Bäumen in der Nähe, auf Land, das man ohne Klettern erreicht. Das Startklima wählst du beim Anlegen der Welt. In einer eisigen Welt gibt es nicht überall gutes Land: Dort beginnst du in der Tundra."),
            P.See("guide:gestein", "guide:sand", "guide:hoehlen", "guide:gewaesser", "guide:ruinen", "guide:wetter", "guide:ackerbau"),
        ], [BlockIds.CactusStem, BlockIds.CactusArms, BlockIds.CactusTop, BlockIds.BarrelCactus, BlockIds.PricklyPear, BlockIds.OrganCactus, BlockIds.DryShrub,
            BlockIds.DryGrassTuft, BlockIds.SavannaGrass, BlockIds.Heather, BlockIds.Broom, BlockIds.SilverGrass, BlockIds.DwarfShrub, BlockIds.CottonGrass, BlockIds.Lichen,
            BlockIds.Firn, BlockIds.StonySand, BlockIds.CrackedEarth, BlockIds.HeathSoil, BlockIds.MossGround, BlockIds.LichenGround, BlockIds.DryTurf,
            ItemIds.PeatPiece]);

        yield return new LexiconPage("guide:hoehlen", World, "Höhlen",
        [
            P.Text("Unter dem Land liegt ein Netz aus Gängen. Man muss es nicht auf gut Glück ergraben: An vielen Stellen führt ein Eingang hinein."),
            P.Heading("Eingänge"),
            P.List(
                "Am Hang erkennst du einen Eingang als dunkles Tor in nacktem Fels mitten im Grün.",
                "Im flachen Land bricht der Boden manchmal zu einem Trichter ein. Über seine flache Seite kommst du hinunter und wieder hinauf.",
                $"Je Feld von {TerrainGenerator.EntranceCell} × {TerrainGenerator.EntranceCell} Blöcken gibt es höchstens einen. In hügeligem Land hat fast jedes Feld einen, in flachem Land weniger als die Hälfte.",
                $"Nahe der Weltmitte (im Umkreis von {TerrainGenerator.EntranceSpawnGap} Blöcken) gibt es keinen."),
            P.Heading("Was dich unten erwartet"),
            P.List(
                "Manche Gänge öffnen sich zu Hallen mit Geröll und Felspfeilern. In einigen steht ein stiller See.",
                "Schächte und steile Gänge haben Felsabsätze, über die du dich Stück für Stück hinunterlassen kannst. Jeder Sprung kostet etwas Gesundheit, und manche gehen tief: Leuchte, bevor du springst.",
                "Hinauf kommst du dort nur mit Leitern oder eigenen Blöcken. Nimm welche mit, bevor du absteigst.",
                "Durch Kriechgänge kommst du von einer Halle in die nächste.",
                "Tropfsteine wachsen am dichtesten in Kalkstein, Kreide, Marmor und Sandstein. Abgebaut geben sie Steinbrocken.",
                "An den Seeufern liegen Sand und oft auch Ton."),
            P.Heading("Licht unter der Erde"),
            P.List(
                "Blau leuchtende Pilze stehen gern am Rand von Schächten. Wo es am Boden schimmert, sieh nach, wohin du trittst.",
                "Leuchtende Fäden hängen von der Decke, oft über Wasser.",
                "Beide sind zu schwach, um Klüftlinge fernzuhalten. Nimm Fackeln oder die Stirnlampe mit.",
                "Aus den Pilzen machst du später Leuchten und Farbe (siehe Pilzleuchte und Leuchtfarbe)."),
            P.Show(ItemIds.StoneChunk, BlockIds.Torch),
            P.See("guide:landschaften", "guide:licht", "guide:stirnlampe", "guide:leuchtpilze", "guide:leitern", "guide:kampf", "guide:ruinen"),
        ], [BlockIds.GlowShroom, BlockIds.GlowThreads]);

        yield return new LexiconPage("guide:sand", World, "Sand und Kies",
        [
            P.Text("Sand, steiniger Sand und Kies sind lose. Sie halten nur, solange etwas unter ihnen liegt. Alles andere bleibt stehen, auch Erde, Lehm und Fels."),
            P.Heading("Wann sie fallen"),
            P.List(
                "Nimmst du den Block darunter weg, fallen sie, und alles Lose darüber kommt hinterher.",
                "An einer Wand rutschen sie auch zur Seite, je höher sie ist, desto eher. Eine einzelne Stufe bleibt stehen. Kies hält besser als Sand.",
                "Von allein fällt nichts. Loses über einer Höhle liegt still, bis daneben etwas abgebaut oder gebaut wird.",
                "Im Wasser sinken sie langsam und bleiben auf dem Grund liegen."),
            P.Heading("Was sie mitnehmen"),
            P.List(
                "Gras, Schnee, Setzlinge und Fackeln unter ihnen werden umgerissen. Was sie hergeben, liegt danach am Boden.",
                "Was auf ihnen stand, fällt mit herunter.",
                "Truhen, Betten und feste Blöcke tragen sie."),
            P.Heading("Wenn du darunter stehst"),
            P.List(
                "Kies aus großer Höhe schlägt hart auf, Sand tut weniger weh. Ein Helm hilft nicht dagegen.",
                "Reicht dir der Sand nur bis an die Beine, kommst du von selbst obenauf.",
                "Steckt dein Kopf darin, wird es dunkel und die Luft geht dir aus wie unter Wasser. Grab dich nach oben frei: Mit der Schaufel geht es schnell."),
            P.Heading("So gräbst du sicher"),
            P.List(
                "Trage Sand von oben ab, statt ihn von unten auszuhöhlen.",
                "In der Wüste und am Strand stützt du einen Gang mit Brettern oder Stein, bevor du weitergräbst.",
                "Eine hohe Säule kommt von selbst herunter: Nimm immer wieder den untersten Block und bleib daneben stehen."),
            P.Show(BlockIds.Sand, BlockIds.Gravel, BlockIds.StonySand),
            P.Heading("Jedes Gestein hat seinen Sand"),
            P.Text("Sand und Kies haben die Farbe des Felses, aus dem sie zerrieben sind: weiß über Kreide, fast schwarz über Basalt, rot über Bauxit. So siehst du am Ufer, was darunter liegt. Beim Herstellen, Sieben, Waschen und Brennen zählen alle Sorten gleich, auch gemischt."),
            P.Show([.. Enumerable.Range(0, MoreSands.Count).SelectMany(k => new[] { MoreSands.Sand(k), MoreSands.Gravel(k) })]),
            P.List(
                "Matschiger Kies liegt in regenreichen Gegenden am tiefen Grund der Gewässer.",
                "Schmutziger und schlammiger Kies aus alten Ruinen ist zum Verbauen und Auswaschen zu dreckig.",
                "Knochenerde aus Ruinen kommt in die Waschpfanne: Darin stecken Knochen, Pfeilspitzen und manchmal Schmuck."),
            P.See("guide:landschaften", "guide:gestein", "guide:gewaesser", "guide:hoehlen"),
        ], [.. Enumerable.Range(0, MoreSands.Count).SelectMany(k => new[] { MoreSands.Sand(k), MoreSands.Gravel(k) }), MoreEarth.BonySoil]);

        yield return new LexiconPage("guide:fluesse", World, "Flüsse und Strömung",
        [
            P.Text("Das Land liegt in großen Kontinenten, zwischen ihnen weite Meere: Rund zwei Fünftel der Welt sind Wasser. Flüsse entspringen in den Bergen, nehmen unterwegs Bäche auf, werden breiter und enden im Meer oder in einem See."),
            P.Heading("Wohin er führt"),
            P.List(
                "Folge dem Wasser, und du kommst ans Meer oder an einen See. Gegen die Strömung geht es ins Hochland.",
                "Wo das Wasser hinzieht, siehst du an den hellen Fäden auf der Fläche. In der Mitte zieht es am stärksten, am Ufer kaum."),
            P.Heading("Oben und unten"),
            P.List(
                "Oben ist er ein schmaler Bach, der in Stufen von einem Block fällt. Vor und hinter einer Stufe zieht das Wasser schnell. Mit Booten kommst du dort nicht weiter.",
                "Unten im Tal ist er breit und ruhig und liegt so hoch wie das Meer: Von dort fährst du ohne Hindernis bis zur Küste."),
            P.Heading("Hinüberkommen"),
            P.List(
                "In breiten Flüssen gibt es alle paar Hundert Blöcke eine Furt. Dort ist das Wasser nur einen Block tief und hell vom Kies.",
                "Durch einen Bach watest du überall. Wo das Wasser ruhig zieht, stehst du fest. Schnelles Wasser schiebt dich auch dann weiter, wenn du stehst."),
            P.Heading("Was die Strömung mitnimmt"),
            P.List(
                "Wer schwimmt, treibt mit, so schnell wie das Wasser zieht. Dagegen kommst du an, wenn du zügig schwimmst.",
                "Landtiere und Monster treiben genauso und halten dann auf das nächste Ufer zu. Fische und alles, was im Wasser zu Hause ist, hält die Strömung aus.",
                "Treibende Dinge, der Schwimmer der Angel und Boote ziehen ebenfalls mit.",
                "Was am Grund liegt, schiebt die Strömung halb so schnell vor sich her. Eine Wasserrinne trägt also auch Erz und Barren fort.",
                "Ein leeres Boot treibt ab, wenn du es mitten im Fluss verlässt. Am Ufer bleibt es liegen.",
                "Ein Wasserrad dreht sich im Fluss von allein: im ruhigen Unterlauf mit halber Kraft, in einem schnellen Bach mit voller."),
            P.Heading("Im Winter"),
            P.Text("Ein Fluss friert vom Ufer her zu, in der Mitte zuletzt. An den Stufen eines Bachs bleibt er offen. Taut das Eis, fließt er weiter wie zuvor."),
            P.Show(BlockIds.WaterWheel),
            P.See("guide:gewaesser", "guide:landschaften", "guide:boote", "guide:angeln", "guide:raeder"),
        ]);

        yield return new LexiconPage("guide:gewaesser", World, "Seen, Ufer und kleine Funde",
        [
            P.Heading("Seen und Teiche"),
            P.List(
                "Süßwasser gibt es auch weit weg von Meer und Fluss: Seen und kleine Teiche liegen in Mulden, in feuchtem Land mehr als in trockenem.",
                "Hoch oben liegen Bergseen mit Ufern aus Kies und Fels.",
                "Ein See taugt wie jedes Wasser: Er füllt Eimer und Gefäße und bewässert Felder an seinem Ufer.",
                "Gräbst du das Ufer auf, läuft ein Bach heraus. Der See selbst bleibt voll.",
                "Im flachen Wasser liegt in regenreichem Land oft roter Ton."),
            P.Heading("Was schwimmt und was untergeht"),
            P.List(
                "Holz, Pflanzen, Tuch, Leder, Körbe, Eis, Fett und Wachs schwimmen. Metall, Stein, Erz, Ton, Glas und Knochen gehen unter. Fleisch und Fisch sinken langsam. Bei jedem Gegenstand steht es unter „Im Wasser“.",
                $"Was am Grund liegt, bleibt {Rules.DroppedItemsSeconds / 60} Minuten dort wie an Land, gefüllte Taschen länger. Wer gleich hinterhertaucht, holt es noch im Sinken ein."),
            P.Heading("Pflanzen am Wasser"),
            P.List(
                "Rohrkolben und Schilf zeigen dir Süßwasser schon von Weitem. Geschnitten gibt jede Pflanze einen Schilfhalm für Körbe, Matten und Seile; die Sense mäht mehrere auf einmal.",
                "Seggen und Froschlöffel wachsen am Rand, mit den Füßen im Wasser. Auch Seggen geben Trockengras.",
                "Seerosen und Teichrosen wachsen nur auf stillem Wasser, das nicht zu kalt ist.",
                "Auf Teichen schwimmen Wasserlinsen und Krebsscheren. Sie düngen den Acker mit Stickstoff."),
            P.Heading("Eis"),
            P.Text("In dauernder Kälte sind Gewässer gefroren. Das Eis trägt dich. Hackst du es auf, hast du wieder Wasser."),
            P.Heading("Am Boden liegt etwas"),
            P.Table(
                "Fund|Wo|Was er gibt",
                "Muscheln|am Meeresstrand|Muscheln, in der Mühle je 2 Kalk",
                "Kiesel und Geröll|am Ufer und unter Felswänden|Steinbrocken",
                "Reisighaufen, Äste, Treibholz|im Wald, am Strand|Stöcke",
                "umgestürzte Stämme|im Wald|Stämme ihrer Holzart, mit der Axt oder dem Beil",
                "Baumstümpfe|im Wald|Feuerholz, morsche nur Stöcke",
                "Findlinge|überall verstreut|Gestein; du brauchst eine Spitzhacke ab Kupfer"),
            P.Show(ItemIds.Lime, ItemIds.Stick, ItemIds.StoneChunk, ItemIds.Firewood),
            P.See("guide:wasserwelt", "guide:fluesse", "guide:landschaften", "guide:hoehlen", "guide:ackerbau", "guide:erze", "guide:vorraete"),
        ], [BlockIds.Cattail, BlockIds.Reed, BlockIds.WaterLily, BlockIds.WaterLilyBloom, BlockIds.Pondweed, BlockIds.Ice, BlockIds.SnowyIce,
            BlockIds.Shells, BlockIds.Pebbles, BlockIds.Driftwood, BlockIds.BrushPile, BlockIds.FallenBranch, BlockIds.Molehill]);
    }
}
