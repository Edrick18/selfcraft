using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Garden: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class GardenPack
{
    public override string? Source(ushort id) => id switch
    {
        GardenIds.RawMeal => $"Kalk und Ton, fein gemischt. In einer Feuerstelle mit Holzkohle wird daraus ab {ClinkerHeat:0} °C Zementklinker.",
        GardenIds.Clinker => "Gesinterte, schwarzgraue Brocken. Handmühle oder Mühle machen Zement daraus.",
        GardenIds.Cement => "Mit Sand, Kies und Wasser gemischt wird er zu frischem Beton.",
        GardenIds.WhiteRoadPaint or GardenIds.YellowRoadPaint => "Malt Markierungen auf Asphalt, Beton und Stein: Rechtsklick auf den Boden, F wählt das Muster. Es liegt in deiner Blickrichtung. Mit dem Messer kratzt du es wieder ab.",
        GardenIds.Formwork => $"Kasten aus Brettern. Rechtsklick mit frischem Beton gießt ihn voll, nach {GardenRules.CureHours:0} Stunden nimmst du ihn mit einem Rechtsklick wieder ab. Der Beton behält die Fugen der Bretter.",
        GardenIds.Asphalt => $"Kies und Sand, mit Pech gebunden. Darauf läufst du {(GardenRules.AsphaltPace - 1) * 100:0} % schneller.",
        GardenIds.GlassDoor => "Eine Tür, durch die man sieht und die Licht hereinlässt.",
        GardenIds.SteelGlassDoor => "Schmaler Stahlrahmen, viel Glas.",
        GardenIds.Well => $"Zwei Blöcke hoch, auf gewachsenem Boden. Rechtsklick mit Eimer oder Gießkanne schöpft. Er fasst {GardenRules.WellLiters} l, je Stunde laufen {GardenRules.WellLitersPerHour:0} l nach.",
        GardenIds.RainBarrel => $"Fasst {GardenRules.BarrelLiters} l. Regen läuft durch Fallrohr und Dachrinne vom Dach hinein, unter freiem Himmel auch direkt. Rechtsklick mit Eimer oder Gießkanne schöpft, mit leerer Hand siehst du den Stand.",
        GardenIds.Grill => $"Holzkohle hineinlegen, mit Fackel oder Feuerbohrer anzünden, bis zu {GardenRules.GrillPlaces} Stücke auflegen. Er gart schneller als die Feuerstelle. Im Regen geht er aus, außer unter einem Dach oder einem offenen Sonnenschirm.",
        _ when GardenIds.IsFresh(id) => $"Setzen und warten: Nach {GardenRules.CureHours:0} Stunden ist er fest und glatt. In eine Schalung gegossen wird er Schalungsbeton. Vor dem Aushärten kannst du ihn mit einem Farbstoff einfärben.",
        _ when GardenIds.IsSmooth(id) => "Frischer Beton, der frei stehend fest geworden ist.",
        _ when GardenIds.IsBoarded(id) => "In einer Schalung gegossen, man sieht noch jedes Brett.",
        _ when GardenIds.IsSlider(id) => "Rechtsklick schiebt sie zur Seite. Zwei gleiche nebeneinander gehen zusammen auseinander.",
        _ when GardenIds.IsBlind(id) => "Hängt vor einem Fenster. Rechtsklick stellt alle zusammenhängenden um: geschlossen und dunkel, halb offen mit Streifenlicht, hochgezogen.",
        _ when GardenIds.IsHedge(id) => $"Auf Erde oder Gras gepflanzt wächst sie in einigen Tagen auf Blockhöhe, höchstens {GardenRules.HedgeHeight} übereinander. Rechtsklick mit der Schere schneidet sie, im Schleichen schneidet er einen Durchgang.",
        _ when GardenIds.IsSeedling(id) => "Rechtsklick auf ein Rankgitter oder einen Pergolapfosten über Erde pflanzt sie. Sie wächst nach oben und zur Seite weiter, solange dort etwas zum Klettern ist." + (id == GardenIds.Seedling + 4 ? " Ausgewachsen trägt der Wein Trauben." : ""),
        _ when GardenIds.IsTrellis(id) => "Lehnt an der Wand oder steht frei. Mehrere werden zu einem. Daran klettern Pflanzen im Topf hinauf.",
        _ when GardenIds.IsPergolaPost(id) => "Trägt Pergolabalken. Eine Kletterpflanze an seinem Fuß wächst hinauf und über die Balken.",
        _ when GardenIds.IsPergolaBeam(id) => $"Liegt auf einem Pfosten und reicht bis zu {GardenRules.BeamReach} Blöcke weiter. Seitlich angesetzt läuft er vom angeklickten Block weg.",
        _ when GardenIds.IsGutter(id) => "Hängt unter der Traufe und sammelt den Regen von der Dachfläche dahinter. Über einem Fallrohr läuft er ab.",
        _ when GardenIds.IsDownpipe(id) => "Führt das Wasser aus der Dachrinne hinunter in eine Regentonne.",
        _ when GardenIds.IsBench(id) => "Rechtsklick: hinsetzen. Mehrere nebeneinander werden eine lange Bank.",
        _ when GardenIds.IsChair(id) => "Rechtsklick: hinsetzen.",
        _ when GardenIds.IsTable(id) => "Mehrere nebeneinander werden eine Tafel.",
        _ when GardenIds.IsParasol(id) => "Zwei Blöcke hoch. Rechtsklick spannt ihn auf oder klappt ihn zu. Offen hält er einen Block weit ringsum den Regen vom Grill ab.",
        _ when GardenIds.IsMailbox(id) => $"Gehört dem, der ihn aufstellt: Nur er kann ihn öffnen. Alle anderen werfen mit Rechtsklick ein, was sie in der Hand haben. Das Fähnchen steht, solange etwas darin liegt. Fasst {GardenRules.MailSlots} Stapel.",
        _ => null,
    };

    public override bool Explains(ushort id) => GardenIds.IsItem(id) || GardenIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => null;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] smooth = [.. Kinds(GardenIds.Smooth, GardenIds.Hues, 1)], boarded = [.. Kinds(GardenIds.Boarded, GardenIds.Hues, 1)], blinds = [.. Kinds(GardenIds.Blind, GardenIds.Blinds, 12)],
            hedges = [.. Kinds(GardenIds.Hedge, GardenIds.Hedges, 8)], climbers = [.. Kinds(GardenIds.Seedling, GardenIds.Climbers, 1)],
            trellis = [.. Kinds(GardenIds.Trellis, GardenIds.Finishes, GardenIds.Growths * 4)], posts = [.. Kinds(GardenIds.PergolaPost, GardenIds.Finishes, GardenIds.Growths)],
            beams = [.. Kinds(GardenIds.PergolaBeam, GardenIds.Finishes, 2 * GardenIds.Growths)], gutters = [.. Kinds(GardenIds.Gutter, GardenIds.GutterMetals, 4)],
            pipes = [.. Kinds(GardenIds.Downpipe, GardenIds.GutterMetals, 4)], benches = [.. Kinds(GardenIds.Bench, GardenIds.Finishes, 4)], chairs = [.. Kinds(GardenIds.Chair, GardenIds.Finishes, 4)],
            tables = [.. Kinds(GardenIds.Table, GardenIds.Finishes, 1)], parasols = [.. Kinds(GardenIds.Parasol, GardenIds.Hues, 4)], boxes = [.. Kinds(GardenIds.Mailbox, GardenIds.MailboxColors, 8)];
        yield return new LexiconPage("guide:beton", Lexicon.Craft, "Beton und Asphalt",
            LexiconPart.Text("Beton gießt du aus Zement, Sand, Kies und Wasser. Er kommt weich aus dem Raster und wird erst in der Welt fest."),
            LexiconPart.Heading("Vom Kalk zum Zement"),
            LexiconPart.List(
                "Drei gemahlener Kalk und ein Ton geben vier Rohmehl.",
                $"Rohmehl in der Feuerstelle brennen: Es braucht {ClinkerHeat:0} °C, also Holzkohle oder Steinkohle. Heraus kommt Zementklinker.",
                "Den Klinker in der Handmühle oder der Mühle zu Zement mahlen."),
            LexiconPart.Recipes(GardenIds.RawMeal, GardenIds.Clinker, GardenIds.Cement),
            LexiconPart.Heading("Gießen"),
            LexiconPart.List(
                $"Ein Zement, ein Sand, zwei Kies und ein Liter Wasser geben {ConcretePerCement} frischen Beton. Ein Farbstoff färbt acht davon.",
                $"Einfach hingesetzt ist er nach {GardenRules.CureHours:0} Stunden fest und glatt.",
                "Mit Rechtsklick in eine leere Schalung gegossen bekommt er die Fugen der Bretter. Ist er fest, nimmt ein Rechtsklick die Schalung ab, du kannst sie immer wieder verwenden.",
                "Aus festem Beton werden mit dem Hammer Treppen und Halbblöcke."),
            LexiconPart.Recipes(GardenIds.Fresh, GardenIds.Formwork),
            LexiconPart.Show([.. smooth, .. boarded]),
            LexiconPart.Heading("Asphalt"),
            LexiconPart.Text($"Mit Pech gebundener Splitt. Auf Asphalt läufst du {(GardenRules.AsphaltPace - 1) * 100:0} % schneller als auf Gras, schneller als auf jedem anderen Weg. Auch seine Treppen und Halbblöcke zählen."),
            LexiconPart.Recipes(GardenIds.Asphalt),
            LexiconPart.Text("Straßenfarbe malt Linien, Pfeile, Zebrastreifen und Parkplätze auf den Boden, in Weiß oder Gelb. F wählt das Muster, es liegt in deiner Blickrichtung. Ein Messer kratzt es wieder ab."),
            LexiconPart.Recipes(GardenIds.WhiteRoadPaint, GardenIds.YellowRoadPaint),
            LexiconPart.See("guide:treppen"));
        yield return new LexiconPage("guide:glastueren", Lexicon.Craft, "Glastüren, Schiebetüren und Jalousien",
            LexiconPart.Heading("Türen"),
            LexiconPart.List(
                "Glastüren schwingen wie jede Tür, lassen aber Licht und Blick hindurch.",
                "Schiebetüren gleiten zur Seite und brauchen keinen Platz im Raum. Setzt du zwei gleiche nebeneinander, gehen sie zusammen auseinander und wieder zu."),
            LexiconPart.Recipes(GardenIds.GlassDoor, GardenIds.SteelGlassDoor, GardenIds.GlassSlider, GardenIds.WoodSlider),
            LexiconPart.Heading("Jalousien"),
            LexiconPart.List(
                "Sie hängen vor einem Fenster, an der Wand oder unter einer gleichen. Mehrere werden eine große.",
                "Rechtsklick stellt alle zusammenhängenden um: geschlossen lassen sie kein Licht durch, halb offen etwas, hochgezogen alles."),
            LexiconPart.Show(blinds),
            LexiconPart.Recipes(blinds));
        yield return new LexiconPage("guide:hecken", Lexicon.Farm, "Hecken und Kletterpflanzen",
            LexiconPart.Heading("Hecken"),
            LexiconPart.List(
                "Aus zwei Baumsamen derselben Art und zwei Stöcken. Beim Schneiden fällt Laub ab, aus dreien und drei Stöcken steckst du weitere. Sie wachsen auf Erde und Gras.",
                $"Eine junge Hecke wird in etwa {GardenRules.YoungDays:0} Tagen kniehoch, nach {GardenRules.LowDays:0} weiteren füllt sie den Block. Dann kannst du eine zweite daraufsetzen, höchstens {GardenRules.HedgeHeight} übereinander.",
                $"Rechtsklick mit der Schere schneidet sie glatt, bis zu {GardenRules.TrimBlocks} Blöcke auf einmal. Noch ein Schnitt macht sie niedrig. Nach rund {GardenRules.NeatDays:0} Tagen treibt sie wieder aus.",
                "Mit Umschalt und Schere schneidest du in eine zwei Blöcke hohe Hecke einen Durchgang mit Bogen.",
                "Sie verbinden sich miteinander und mit Mauern. Hindurch kommt niemand."),
            LexiconPart.Show(hedges),
            LexiconPart.Recipes(hedges[0]),
            LexiconPart.Heading("Rankgitter und Pergola"),
            LexiconPart.List(
                "Ein Rankgitter lehnt an der Wand oder steht frei, mehrere werden zu einem.",
                $"Pergolabalken liegen auf Pfosten und reichen bis zu {GardenRules.BeamReach} Blöcke weit."),
            LexiconPart.Show([.. trellis, .. posts, .. beams]),
            LexiconPart.Recipes(trellis[0], posts[0], beams[0]),
            LexiconPart.Heading("Kletterpflanzen"),
            LexiconPart.List(
                "Zieh sie aus wilder Ranke im Topf. Rechtsklick auf ein Gitter oder einen Pfosten, unter dem Erde ist, pflanzt sie ein.",
                $"Alle {GardenRules.ClimbDays:0} Tage wird sie dichter, dann blüht sie und greift auf das nächste Gitter, den Pfosten darüber und die Balken über. Unter {GardenRules.GrowTemperature:0} °C ruht sie.",
                "Die Schere schneidet sie zurück und gibt einen Ableger.",
                "Vom Rankenden Wein pflückst du mit Rechtsklick Trauben, sie wachsen nach."),
            LexiconPart.Show(climbers),
            LexiconPart.Recipes(climbers));
        yield return new LexiconPage("guide:gartenwasser", Lexicon.Craft, "Brunnen, Regentonne und Dachrinne",
            LexiconPart.Heading("Brunnen"),
            LexiconPart.List(
                "Er steht auf gewachsenem Boden, drei Blöcke tief darf nichts hohl sein.",
                $"Rechtsklick mit Eimer oder Gießkanne schöpft. {GardenRules.WellLiters} l stehen darin, wenn er voll ist, je Stunde laufen {GardenRules.WellLitersPerHour:0} l nach."),
            VariantPages.PumpText(),
            LexiconPart.Recipes(GardenIds.Well, VariantIds.HandPump),
            LexiconPart.Heading("Regenwasser vom Dach"),
            LexiconPart.List(
                "Dachrinnen kommen an die Wand unter die Traufe, so dass das Dach dahinter ansteigt.",
                "Unter ein Stück Rinne hängst du Fallrohre bis zum Boden, darunter die Regentonne.",
                $"Jeder Block Dach hinter der Rinne liefert Wasser, bis zu {GardenRules.RoofDepth} Blöcke tief. Rechtsklick auf die Tonne mit leerer Hand sagt dir, wie viele es sind und wie voll sie ist.",
                "Schnee zählt nicht, nur Regen."),
            LexiconPart.Recipes(GardenIds.RainBarrel, gutters[0], pipes[0]),
            LexiconPart.Show([.. gutters, .. pipes]));
        yield return new LexiconPage("guide:gartenmoebel", Lexicon.Craft, "Gartenmöbel, Grill und Briefkasten",
            LexiconPart.Heading("Sitzen im Freien"),
            LexiconPart.Text("Bänke und Tische wachsen nebeneinander zusammen. Auf Bank und Stuhl setzt du dich mit Rechtsklick. Mit weißem oder grünem Farbstoff streichst du sie."),
            LexiconPart.Show([.. benches, .. chairs, .. tables]),
            LexiconPart.Recipes(benches[0], chairs[0], tables[0]),
            LexiconPart.Text("Der Sonnenschirm geht mit Rechtsklick auf und zu."),
            LexiconPart.Show(parasols),
            LexiconPart.Recipes(parasols[0]),
            LexiconPart.Heading("Grill"),
            LexiconPart.List(
                $"Rechtsklick mit Holzkohle oder Kohle füllt den Kessel, höchstens {GardenRules.GrillFuelMost} Stück. Zum Anzünden Fackel oder Feuerbohrer halten.",
                $"Rechtsklick mit Fleisch, Fisch und anderem, das man einzeln gart, legt es auf den Rost. {GardenRules.GrillPlaces} Stücke passen darauf, mit leerer Hand nimmst du sie herunter, das Gare zuerst.",
                "Er gart anderthalbmal so schnell wie die Feuerstelle. Fertiges verbrennt nicht.",
                "Regen löscht ihn. Ein Dach oder ein offener Sonnenschirm daneben hält ihn trocken."),
            LexiconPart.Recipes(GardenIds.Grill),
            LexiconPart.Heading("Briefkasten"),
            LexiconPart.List(
                "Er gehört dem, der ihn aufstellt. Nur er öffnet ihn.",
                "Alle anderen werfen mit Rechtsklick ein, was sie in der Hand haben, auch auf geschütztem Grund. Heraus bekommen sie nichts mehr.",
                "Steht das Fähnchen, ist Post da."),
            LexiconPart.Show(boxes),
            LexiconPart.Recipes(boxes[0]));
    }
}
