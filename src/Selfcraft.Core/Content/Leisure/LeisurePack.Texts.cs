using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Leisure: Herkunft, Hinweise und die Lexikonseiten zu Springbrunnen, Glasbecken, Schneemann, Feuerwerk und Gartenschmuck.</summary>
public sealed partial class LeisurePack
{
    public override string? Source(ushort id) => LeisureIds.Is(id) ? SourceOf(LeisureIds.ItemOf(id)) : id switch
    {
        LeisureIds.Paper => "Aus zerriebenem Leinen und Wasser geschöpft. Auch drei Papierfetzen aus Ruinen ergeben einen Bogen.",
        LeisureIds.Tube => "Gerolltes Papier mit Mehlkleister. Hülle für Raketen, Römische Lichter und die Batterie.",
        LeisureIds.LiveFrog => "Mit dem Kescher am Ufer gefangen. Lebt im Glasbecken, trocken oder mit Wasser.",
        LeisureIds.LiveCrayfish => "Mit dem Kescher im Süßwasser gefangen. Lebt im Glasbecken mit Wasser.",
        LeisureIds.LiveCrab => "Mit dem Kescher am Strand gefangen. Lebt im Glasbecken mit Wasser.",
        LeisureIds.TankChest or LeisureIds.TankTower or LeisureIds.TankRoot or LeisureIds.TankJar => "Zierat für das Glasbecken: in die Hand nehmen und mit Rechtsklick hineinstellen.",
        _ when LeisureIds.IsStar(id) => $"Leuchtkugeln für Feuerwerk. Die Farbe kommt vom Salz darin. {Fireworks.Colors[id - LeisureIds.Star].Why}.",
        _ => null,
    };

    private static string? SourceOf(ushort id) => id switch
    {
        LeisureIds.Snowman => "Wird in der Welt gebaut: Schneekugeln rollen und aufeinandersetzen.",
        LeisureIds.Wheel => $"An eine Wand oder einen Pfosten setzen und anzünden. Es dreht sich {Fireworks.WheelSeconds:0} Sekunden.",
        LeisureIds.Banger => "Ein Knall, sonst nichts. Er erschreckt Tiere, beschädigt aber nichts.",
        LeisureIds.Battery => $"{Fireworks.BatteryShots} Schüsse in allen Farben, nacheinander aus einem Kasten.",
        LeisureIds.Cord => "Auf den Boden legen: Sie brennt von Block zu Block und zündet jedes Feuerwerk, an dem sie vorbeiläuft. Auch Stufen nimmt sie.",
        _ when LeisureIds.IsBasin(id) => "Becken nebeneinander wachsen zu einem zusammen. Mit einem Eimer füllen oder an eine Wasserleitung anschließen.",
        _ when LeisureIds.IsColumn(id) => "Steht im Becken und führt das Wasser nach oben. Trägt Schale oder Düse.",
        _ when LeisureIds.IsBowl(id) => "Auf eine Säule setzen. Bekommt sie Wasser, läuft es ringsum über den Rand.",
        _ when LeisureIds.IsSpout(id) => "Hängt an einer Wand, einer Säule oder einem Wasserrohr und speit in das Becken davor oder darunter.",
        _ when LeisureIds.IsNozzle(id) => "Oben auf Säule oder Rohr, oder mitten ins Becken. Rechtsklick wechselt das Wasserbild: Strahl, Kranz oder Glocke.",
        _ when LeisureIds.IsTank(id) => "Mehrere nebeneinander oder übereinander werden ein großes Becken. Mit Wasser für Fische, trocken für Frösche und Falter.",
        _ when LeisureIds.IsBall(id) => "Umschalt + Rechtsklick mit einem Schneeball auf Schnee, dann mit Rechtsklick durch den Schnee rollen. So wächst sie.",
        _ when LeisureIds.IsIce(id) => "Aus Eisbrocken gemeißelt. Unter 0 °C hält sie ewig, in der Wärme schmilzt sie.",
        _ when LeisureIds.IsRocket(id) => $"Hinstellen und mit Fackel oder Feuerbohrer anzünden. Sie steigt etwa {Fireworks.RocketRise:0} Blöcke, wenn der Himmel über ihr frei ist.",
        _ when LeisureIds.IsFount(id) => $"Sprüht {Fireworks.FountainSeconds:0} Sekunden lang Funken. Leise genug, dass Tiere bleiben.",
        _ when LeisureIds.IsCandle(id) => $"Wirft nacheinander {Fireworks.CandleShots} Leuchtkugeln in die Luft.",
        _ when LeisureIds.IsSundial(id) => "Unter freiem Himmel aufstellen. Der Schatten wandert mit der Sonne, Rechtsklick liest die Zeit ab.",
        _ when LeisureIds.IsChime(id) => "Hängt unter Decke, Balken oder Laub und klingt im Wind. Je stärker er weht, desto öfter.",
        _ when LeisureIds.IsBirdbath(id) => "Der Regen füllt es, ein Eimer auch. Bei Tag kommen Vögel zum Baden.",
        _ => null,
    };

    /// <summary>Was Herkunft heißt, sagt bei fast allem hier, was es tut.</summary>
    public override bool Explains(ushort id) => LeisureIds.IsItem(id) || LeisureIds.Is(id) && LeisureIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => id == LeisureIds.Paper ? "Für Papierhülsen, Feuerfontänen und Böller" : LeisureIds.IsStar(id) ? "Für Raketen, Feuerfontänen und Römische Lichter in dieser Farbe" : null;

    private static ushort[] All(int first, int count, int step = 1) => [.. Kinds(first, count, step)];

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] basins = All(LeisureIds.Basin, LeisureIds.Stuffs, 4), columns = All(LeisureIds.Column, LeisureIds.Stuffs, 4), bowls = All(LeisureIds.Bowl, LeisureIds.Stuffs, 4),
            spouts = All(LeisureIds.Spout, LeisureIds.Stuffs, 16), nozzles = All(LeisureIds.Nozzle, LeisureIds.NozzleMetals, 12), tanks = All(LeisureIds.Tank, LeisureIds.TankFrames),
            decor = [LeisureIds.TankChest, LeisureIds.TankTower, LeisureIds.TankRoot, LeisureIds.TankJar], live = [LeisureIds.LiveFrog, LeisureIds.LiveCrayfish, LeisureIds.LiveCrab],
            balls = All(LeisureIds.Ball, LeisureIds.BallSizes), ice = All(LeisureIds.Ice, LeisureIds.IceShapes, 12), stars = All(LeisureIds.Star, LeisureIds.Colors),
            rockets = All(LeisureIds.Rocket, LeisureIds.RocketEnd - LeisureIds.Rocket), founts = All(LeisureIds.Fount, LeisureIds.Colors), candles = All(LeisureIds.Candle, LeisureIds.Colors),
            others = [LeisureIds.Wheel, LeisureIds.Banger, LeisureIds.Battery, LeisureIds.Cord], dials = All(LeisureIds.Sundial, LeisureIds.StoneStuffs), chimes = All(LeisureIds.Chime, 3),
            baths = All(LeisureIds.Birdbath, LeisureIds.StoneStuffs, 3), shown = [.. Enumerable.Range(0, LeisureIds.BurstShapes).Select(k => LeisureIds.RocketOf((BurstShape)k, k))]; // die anderen Farben gehen genauso

        yield return new LexiconPage("guide:springbrunnen", Lexicon.Craft, "Springbrunnen",
        [
            LexiconPart.Text("Ein Springbrunnen entsteht aus Teilen: Becken, Säule, Schale, Düse und Wasserspeier, in fünf Gesteinen und drei Metallen. Alle passen zueinander."),
            LexiconPart.Heading("Aufbauen"),
            LexiconPart.List(
                "Becken nebeneinander setzen, sie wachsen zu einem zusammen. In die Mitte kommt eine Säule.",
                "Auf die Säule eine Schale oder Düse setzen. Auch Schale, Säule, kleinere Schale übereinander geht.",
                "Ein Wasserspeier hängt an der Wand oder an der Säule. Sein Strahl füllt das Becken davor oder bis zu sechs Blöcke darunter.",
                "Rechtsklick auf die Düse wechselt zwischen hohem Strahl, Kranz und Wasserglocke."),
            LexiconPart.Heading("Wasser"),
            LexiconPart.List(
                "Wasser kommt über Kupferrohre, wie bei Beregner und Bad. Das Rohr darf unter dem Becken oder hinter dem Speier enden, die Brunnenteile geben das Wasser untereinander weiter.",
                "Ein Eimer Wasser füllt ein Becken auch ohne Leitung. Dann steht es still.",
                $"Unter {LeisureRules.FreezeAt:0} °C friert der Brunnen ein, im Frühjahr läuft er wieder an."),
            LexiconPart.Recipes([.. ((ushort[][])[basins, columns, bowls, spouts]).SelectMany(x => (ushort[])[x[0], x[5]]), nozzles[0]])
        ], [.. basins, .. columns, .. bowls, .. spouts, .. nozzles]);

        yield return new LexiconPage("guide:glasbecken", Lexicon.Craft, "Aquarium und Terrarium",
        [
            LexiconPart.Text("Ein Glasbecken wird mit Wasser zum Aquarium und trocken zum Terrarium. Setzt du mehrere aneinander, fallen die Scheiben dazwischen weg."),
            LexiconPart.Heading("Einrichten"),
            LexiconPart.List(
                "Boden: Kies, Sand oder Erde in die Hand nehmen und mit Rechtsklick einstreuen, je Block einmal.",
                $"Zierat: bis zu {LeisureRules.DecorPlaces} Stücke je Block. Es passen Wasserpflanzen, Korallen, Seesterne, Muscheln, Farne, Blumen, Pilze und die kleinen Zierstücke unten.",
                $"Wasser: Ein Eimer füllt einen Block. Es verteilt sich über das ganze Becken.",
                "Umschalt + Rechtsklick mit leerer Hand nimmt das letzte Stück wieder heraus, ein leerer Eimer das Wasser."),
            LexiconPart.Heading("Tiere"),
            LexiconPart.List(
                "Frisch geangelte Fische schwimmen weiter, sobald du sie einsetzt. Große brauchen ein langes Becken.",
                "Der Kescher fängt Falter, Frösche, Flusskrebse und Strandkrabben lebend. Mit ihm holst du sie auch aus dem Becken.",
                "Falter wollen es trocken, Fische und Krebse brauchen Wasser, der Frosch nimmt beides.",
                $"Füttern mit Würmern, Teig, Fleisch oder Mehl, das hält {LeisureRules.FedHours:0} Stunden. Hungrige Tiere werden träge, sterben aber nicht.",
                "Wasser mit Tieren wird langsam trüb. Wasserpflanzen verzögern es, ein Eimer frisches Wasser klärt es."),
            LexiconPart.Recipes([.. tanks, .. decor])
        ], [.. tanks, .. decor, .. live]);

        yield return new LexiconPage("guide:schneemann", Lexicon.World, "Schneemann und Eisfiguren",
        [
            LexiconPart.Text("Ein Schneemann wird gerollt, nicht hergestellt. Du brauchst Schnee am Boden und einen Schneeball."),
            LexiconPart.List(
                "Umschalt + Rechtsklick mit dem Schneeball auf Schnee legt eine kleine Kugel hin.",
                "Rechtsklick mit leerer Hand rollt sie von dir weg. Jedes verschneite Feld macht sie größer und hinterlässt eine Spur.",
                "Rolle sie gegen eine andere, dann setzt sie sich darauf. Umschalt + Rechtsklick hebt sie hoch. Drei Kugeln genügen, oben nie größer als unten.",
                "Schmücken mit Rechtsklick: Hut, Schal, Möhre als Nase, dreimal Kohle für Augen, Mund und Knöpfe, zwei Stöcke als Arme, dazu ein Werkzeug in den Arm.",
                "Umschalt + Rechtsklick mit leerer Hand nimmt den Schmuck wieder ab."),
            LexiconPart.Heading("Schmelzen"),
            LexiconPart.Text("Über 0 °C sackt er zusammen, je wärmer, desto schneller, im Regen noch dreimal so schnell. Schneebälle bessern ihn aus, fallender Schnee auch. Zuletzt liegt nur noch da, was er trug. Eisfiguren schmelzen ebenso."),
            LexiconPart.Recipes(ice)
        ], [LeisureIds.Snowman, .. balls, .. ice]);

        yield return new LexiconPage("guide:feuerwerk", Lexicon.Craft, "Feuerwerk",
        [
            LexiconPart.Text("Schwarzpulver treibt, Salpeter gibt den Sauerstoff, und das Metallsalz im Sternsatz macht die Farbe. Es sind die echten Flammenfarben."),
            LexiconPart.Table(["Farbe|Woher sie kommt", .. Fireworks.Colors.Select(c => $"{c.Name}|{c.Why}")]),
            LexiconPart.Heading("Was es gibt"),
            LexiconPart.List(
                "Raketen zeigen sechs Bilder: Kugel, Ring, Palme, Trauerweide, doppelte Kugel und Knistern.",
                "Feuerfontäne und Feuerrad sprühen am Boden und an der Wand, das Römische Licht wirft einzelne Leuchtkugeln.",
                "Die Feuerwerksbatterie schießt von selbst eine ganze Folge ab."),
            LexiconPart.Heading("Anzünden"),
            LexiconPart.List(
                $"Mit Fackel oder Feuerbohrer. Die Lunte brennt {Fireworks.FuseSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("de-DE"))} Sekunden.",
                "Zündschnur verbindet mehrere Stücke zu einer Reihe. Sie zündet auch Bomben.",
                "Im Regen geht die Lunte aus, unter einem Dach nicht.",
                "Den Knall hörst du erst nach dem Blitz, je weiter weg, desto später."),
            LexiconPart.Text("Feuerwerk beschädigt weder Bauten noch Spieler. Tiere laufen vor dem Knall davon."),
            LexiconPart.Recipes([LeisureIds.Paper, LeisureIds.Tube, .. stars, .. shown, LeisureIds.Fount, LeisureIds.Candle, .. others])
        ], [LeisureIds.Paper, LeisureIds.Tube, .. stars, .. rockets, .. founts, .. candles, .. others]);

        yield return new LexiconPage("guide:gartenschmuck", Lexicon.Craft, "Sonnenuhr, Windspiel, Vogelbad",
        [
            LexiconPart.List(
                "Die Sonnenuhr zeigt die Zeit mit ihrem Schatten. Nachts und bei Regen zeigt sie nichts.",
                "Das Windspiel hängt unter Decke, Balken oder Laub. Bambus klackt, Kupferrohre klingen lange nach, Muscheln klirren.",
                "Das Vogelbad füllt sich im Regen oder mit einem Eimer. Steht Wasser darin, baden am Tag Vögel, solange niemand zu nah kommt."),
            LexiconPart.Recipes([dials[0], .. chimes, baths[0]])
        ], [.. dials, .. chimes, .. baths]);
    }
}
