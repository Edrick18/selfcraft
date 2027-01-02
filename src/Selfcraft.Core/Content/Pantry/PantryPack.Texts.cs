using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Content.PantryIds;
using R = Selfcraft.Core.Content.PantryRules;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Pantry: Herkunft, Hinweise und die Lexikonseiten zu Kaffee, Schokolade, Zucker und Essig.</summary>
public sealed partial class PantryPack
{
    public override string? Source(ushort id) => id switch
    {
        P.Cherries => "Wilde Kaffeesträucher wachsen in warmen, feuchten Gegenden zwischen 20 und 32 °C im Jahresmittel. Rechtsklick auf reife Kirschen pflückt sie, auf Erde gesetzt werden sie zum Strauch. Er wächst ab 12 °C, sonst im Gewächshaus.",
        P.WashedBeans => $"Kaffeekirschen {R.WashHours:0} Spielstunden ins Wasserfass legen, je Liter {R.PerLiter}. Danach auf dem Trockengestell trocknen.",
        P.GreenCoffee => "Gewaschene Bohnen auf dem Trockengestell. Roh schmecken sie nicht, erst das Rösten macht Kaffee daraus.",
        P.RoastLight or P.RoastMedium or P.RoastDark => "In Röstpfanne oder Rösttrommel geröstet. Je länger, desto dunkler und kräftiger. Zum Brühen in der Mühle mahlen.",
        P.Burnt => "Zu lange geröstet. Taugt nur noch als Dünger.",
        P.GroundLight or P.GroundMedium or P.GroundDark => "In Handmühle oder Mühle gemahlen. Eines je Becher, im Kochtopf, in Filterkanne, Espressokocher oder Kaffeemaschine.",
        P.Grounds => "Bleibt nach dem Brühen im Sieb. Ein milder Dünger für den Acker.",
        P.CupEspresso => "Aus dem Espressokocher. Macht am muntersten, wärmt aber wenig.",
        P.CupMilk => "Kaffee mit einem Schuss Milch, in der Kanne oder im Becher gemischt.",
        P.CupChocolate => "Im Kupferkessel gerührt. Macht satt und wärmt am besten.",
        _ when P.IsCup(id) => "Frisch gebrüht. Macht für eine Weile wach und wärmt den Körper.",
        P.Pod => "Wilde Kakaobäume stehen im Regenwald ab 26 °C. Rechtsklick auf reife Schoten am Stamm nimmt sie ab. Auf Erde gesetzt wächst ein neuer Baum, er braucht 18 °C und vier Blöcke Platz nach oben.",
        P.Fermented => $"Früchte in der Gärkiste, {R.FermentHours:0} Spielstunden lang. Dabei entsteht der Geschmack. Danach auf dem Trockengestell trocknen.",
        P.CocoaBeans => "Vergorene Bohnen vom Trockengestell. In Pfanne oder Trommel rösten.",
        P.RoastedCocoa => "Bereit für die Mühle. Sie macht Kakaomasse daraus.",
        P.CocoaMass => "Gemahlene Kakaobohnen. Im Kupferkessel mit Zucker und Milch wird Schokolade daraus.",
        P.MoltenDark or P.MoltenMilk => $"Über {R.MeltsFrom:0} °C geschmolzen. Je {R.BarsPerPortion} im Kupferkessel geben wieder eine Form voll, oder gleich auslöffeln.",
        _ when R.IsChocolate(id) => $"Im Kupferkessel gerührt, in die Form gegossen und gekühlt. Über {R.MeltsFrom:0} °C schmilzt sie.",
        P.CaneStalk => "Zuckerrohr wächst wild in heißen, offenen, feuchten Gegenden ab 24 °C. Ein Stück Halm in die Erde gesteckt treibt neu aus. Die Presse macht Zuckersaft daraus.",
        P.SugarBeet => "Feldfrucht für gemäßigte Gegenden, wächst dort auch wild. Die Presse macht Zuckersaft daraus.",
        P.BeetSeeds => "Von wilden oder selbst gezogenen Zuckerrüben. Auf dem Acker säen.",
        P.BucketSap or P.SapLiquid => $"Aus Zuckerrohr oder Zuckerrüben gepresst. {R.CanePerPress} Stück geben {R.CaneLiters} Liter. Im Kupferkessel einkochen.",
        P.BucketSyrup or P.SyrupLiquid => "Im Kupferkessel eingekochter Zuckersaft. Süßt wie Honig, kandiert Obst im Fass und wird weitergekocht zu Zucker.",
        P.Sugar => "Aus dem Zuckerhut gemahlen. Ersetzt Honig in Marmelade, Brei, Kompott, Kuchen und Eis.",
        P.SugarLoaf => $"Zuckermasse, die {R.LoafHours:0} Spielstunden in der Form abgetropft ist. Die Mühle macht {R.SugarPerLoaf} Zucker daraus, der Hammer {R.SugarPerLoaf - 2}.",
        P.BucketMolasses or P.MolassesLiquid => "Tropft aus dem Zuckerhut in den Untersatz. Süßt Eintopf, Brei und Kompott.",
        P.Caramels or P.HerbCandy or P.FruitCandy => "Zucker mit Butter, Kräutern oder Obst geschmolzen und in der Pralinenform erkaltet.",
        P.CandiedFruit => $"Obst {R.CandyHours:0} Spielstunden im Fass mit Zuckersirup, je Liter {R.PerLiter}. Hält ein halbes Jahr.",
        P.BucketVinegar or P.VinegarLiquid => "Wein, Bier oder Met im offenen Essigtopf. Auch was im Fass zu alt wird, schlägt in Essig um.",
        P.VinegarPickles => $"Gemüse {R.PickleHours:0} Spielstunden im Essigfass, je Liter {R.PicklesPerLiter}. Hält viel länger als in Salzlake.",
        P.Salad => "Kohl oder Fenchel mit Möhre, Zwiebel oder Rübe, angemacht mit einem Liter Essig.",
        _ when P.Is(id) => SourceOf(P.ItemOf(id)),
        _ => null,
    };

    private static string? SourceOf(ushort id) => id switch
    {
        P.Coffee => "Wächst in warmen, feuchten Gegenden oder im Gewächshaus.",
        P.Cane => "Wächst in heißen, offenen Gegenden oder im Gewächshaus.",
        P.Cocoa => "Wächst im Regenwald oder im Gewächshaus.",
        P.Beet => "Wächst in gemäßigten Gegenden und auf dem Acker.",
        P.Kettle => $"Auf Feuerstelle oder Herd stellen und Wasser eingießen. Umschalt + Rechtsklick nimmt ihn samt Wasser in die Hand, er bleibt etwa {R.HotMinutes} Spielminuten heiß.",
        P.RoastPan => $"Auf Feuerstelle oder Herd stellen, bis zu {R.PanRoom} Bohnen einfüllen und rechtzeitig herausnehmen.",
        P.Drum => $"Fasst {R.DrumRoom} Bohnen. Brennstoff in die Wanne legen, anzünden und mit gehaltener Taste drehen. Ohne Drehen röstet nichts, es brennt aber auch nichts an.",
        P.Jug => $"Bis zu {R.BrewCups} Kaffeepulver in den Filter geben und mit dem heißen Wasserkessel aufgießen. Einschenken mit leerem Becher.",
        P.Moka => $"Wasser und bis zu {R.MokaCups} Kaffeepulver hinein, dann auf Feuerstelle oder Herd stellen.",
        P.Brewer => $"Braucht {R.BrewerWatts} W. Wasser und Kaffeepulver einfüllen und mit leerer Hand einschalten. Ist sie fertig, schaltet sie sich ab.",
        P.FermentBox => $"Fasst {R.BoxPods} Kakaofrüchte. Ab und zu mit leerer Hand wenden, dann gärt es schneller.",
        P.Cauldron => "Auf Feuerstelle oder Herd stellen. Kocht Zuckersaft ein, schmilzt Bonbonmasse und rührt Schokolade.",
        P.BarMold => $"In die Hand nehmen und am Kupferkessel ausgießen. Unter {R.SetBelow:0} °C wird die Schokolade darin in {R.SetHours:0} Spielstunden fest, auch im Keller oder Kühlschrank.",
        P.PralineMold => "Für Pralinen und Bonbons. Solange die Schokolade noch weich ist, kommt die Füllung hinein.",
        P.LoafMold => "Ein Tonkegel über einem Untersatz. Die Melasse tropft ab, der Zuckerhut bleibt stehen.",
        P.VinegarCrock => $"Fasst {R.CrockLiters} Liter. Ein offener Topf, damit Luft an den Wein kommt. Ein Rest Essig darin beschleunigt den nächsten Ansatz.",
        _ => null,
    };

    /// <summary>Was Herkunft heißt, sagt bei den Geräten und Zutaten vor allem, was man damit tut.</summary>
    public override bool Explains(ushort id) => P.IsGear(id) ? P.ItemOf(id) == id : P.IsItem(id) && !P.IsCup(id);

    public override string? Uses(ushort id) => id switch
    {
        P.Sugar => "Süßt Marmelade, Brei, Kompott, Rührkuchen und Eis",
        P.BucketSyrup => "Für kandierte Früchte im Fass, zum Süßen im Kochtopf und für Zuckerhüte",
        P.BucketMolasses => "Zum Süßen im Kochtopf",
        P.BucketVinegar => "Zum Einlegen von Gemüse, für Salat und um Rostflecken von Wänden und Böden zu wischen",
        P.Grounds => "Dünger: etwas Stickstoff und Kalium",
        _ when P.IsGround(id) => "Für Kaffee im Kochtopf, in Filterkanne, Espressokocher und Kaffeemaschine",
        _ => null,
    };

    private static ushort[] Forms(ushort first, int count) => [.. Enumerable.Range(0, count).Select(i => (ushort)(first + i))];
    private static string Hours(double awake) => (awake * Server.GameServer.AwakeShare).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
    private static string Warmth(double warm) => warm.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] roasts = [P.RoastLight, P.RoastMedium, P.RoastDark], grounds = [P.GroundLight, P.GroundMedium, P.GroundDark], cups = [.. R.Cups.Select(c => c.Id)], candies = [P.Caramels, P.HerbCandy, P.FruitCandy],
            chocolate = [P.BarDark, P.BarMilk, P.PralinePlain, P.PralineNut, P.PralineFruit, P.PralineCaramel], coffeeGear = [P.Kettle, P.RoastPan, P.Drum, P.Jug, P.Moka, P.Brewer];

        yield return new LexiconPage("guide:kaffee", Lexicon.Craft, "Kaffee",
        [
            LexiconPart.Text("Kaffee macht für eine Weile wach und wärmt. Von der Kirsche bis zum Becher sind es sechs Schritte."),
            LexiconPart.List(
                "Pflücken: Kaffeesträucher stehen wild, wo es das ganze Jahr warm und feucht ist. Im Gewächshaus wachsen sie überall.",
                $"Waschen: {R.PerLiter} Kirschen je Liter Wasser ins Fass, {R.WashHours:0} Spielstunden.",
                $"Trocknen: auf dem Trockengestell, {R.DryHours:0} Spielstunden bei gutem Wetter.",
                "Rösten: in der Pfanne auf dem Feuer oder in der Trommel. Die Farbe zeigt den Röstgrad.",
                "Mahlen: in Handmühle oder Mühle.",
                "Brühen: ein Pulver und ein Liter Wasser je Becher."),
            LexiconPart.Heading("Rösten"),
            LexiconPart.Table(["Röstgrad|Pfanne|Rösttrommel", .. Enumerable.Range(0, 3).Select(i => $"{(i == 0 ? "hell" : i == 1 ? "mittel" : "dunkel")}|{R.PanRoast[i]:0} bis {R.PanRoast[i + 1]:0} s|{R.DrumRoast[i]:0} bis {R.DrumRoast[i + 1]:0} s"),
                $"verbrannt|ab {R.PanRoast[3]:0} s|ab {R.DrumRoast[3]:0} s"]),
            LexiconPart.Heading("Brühen"),
            LexiconPart.List(
                "Kochtopf: Kaffeepulver und einen Eimer Wasser hinein, dann mit dem Becher schöpfen.",
                "Filterkanne: Pulver in den Filter, mit dem heißen Wasserkessel in der Hand aufgießen. Sie lässt sich mit Umschalt + Rechtsklick an den Tisch tragen.",
                $"Espressokocher: Wasser und Pulver hinein, auf das Feuer stellen. Er macht {R.MokaCups} Becher.",
                "Kaffeemaschine: am Stromnetz, mit leerer Hand einschalten.",
                "Ein Liter Milch reicht für die ganze Kanne. Den alten Kaffeesatz klopfst du mit leerer Hand aus, er düngt den Acker."),
            LexiconPart.Text("Das Kaffeegeschirr mit den drei Tassen lässt sich aus Kanne, Espressokocher oder Becher füllen. Mit leerer Hand trinkst du daraus."),
            LexiconPart.Heading("Was er bewirkt"),
            LexiconPart.Table(["Becher|Weniger müde um|Wärmt um", .. R.Cups.Select(c => $"{c.Name}|{Hours(c.Awake)} Stunden|{Warmth(c.Warmth)} °C")]),
            LexiconPart.Recipes([.. coffeeGear, .. cups.Take(5)])
        ], [P.Cherries, P.WashedBeans, P.GreenCoffee, .. roasts, P.Burnt, .. grounds, P.Grounds, .. cups.Take(5), .. coffeeGear, .. Forms(P.Coffee, P.CoffeeStages)]);

        yield return new LexiconPage("guide:schokolade", Lexicon.Craft, "Kakao und Schokolade",
        [
            LexiconPart.Text("Kakaobäume tragen ihre Früchte am Stamm. Sie stehen im heißen Regenwald oder in einem hohen Gewächshaus."),
            LexiconPart.List(
                $"Früchte in die Gärkiste legen. Nach {R.FermentHours:0} Spielstunden sind die Bohnen braun. Ist es Zeit zum Wenden, hilft ein Rechtsklick mit leerer Hand.",
                "Auf dem Trockengestell trocknen, in Pfanne oder Trommel rösten und zu Kakaomasse mahlen.",
                "Im Kupferkessel auf dem Feuer mit Zucker verrühren: leere Hand, Rechtsklick halten.",
                $"Mit der leeren Form in der Hand ausgießen und unter {R.SetBelow:0} °C stehen lassen. Keller und Kühlschrank gehen immer."),
            LexiconPart.Heading("Im Kupferkessel"),
            LexiconPart.Table("Ergebnis|Zutaten",
                $"Zartbitter, eine Form|{R.MassPerPortion} Kakaomasse, 1 Zucker",
                $"Vollmilch, eine Form|{R.MassPerPortion} Kakaomasse, 1 Zucker, 1 l Milch",
                "Trinkschokolade, zwei Becher|2 Kakaomasse, 1 Zucker, 2 l Milch"),
            LexiconPart.Text($"Die Tafelform gibt {R.BarsPerPortion} Tafeln, die Pralinenform {R.PralinesPerPortion} Pralinen. Nüsse, Obst oder Karamellbonbons drückst du ein, solange die Schokolade weich ist."),
            LexiconPart.Heading("Hitze"),
            LexiconPart.Text($"Über {R.MeltsFrom:0} °C wird Schokolade weich und ist nach {Warmth(R.MeltSoftHours)} Spielstunden geschmolzen, in der Truhe wie im Gepäck. Im Keller und im Kühlschrank bleibt sie fest."),
            LexiconPart.Recipes([P.FermentBox, P.Cauldron, P.BarMold, P.PralineMold, P.CupChocolate, .. chocolate])
        ], [P.Pod, P.Fermented, P.CocoaBeans, P.RoastedCocoa, P.CocoaMass, .. chocolate, P.MoltenDark, P.MoltenMilk, P.CupChocolate, P.FermentBox, P.Cauldron, P.BarMold, P.BarMold + 4, P.PralineMold, P.PralineMold + 4,
            .. Forms(P.Cocoa, P.CocoaForms)]);

        yield return new LexiconPage("guide:zucker", Lexicon.Craft, "Zucker und Süßes",
        [
            LexiconPart.Text("Zuckerrohr wächst in heißen Gegenden, die Zuckerrübe in gemäßigten. Beide kommen in die Fruchtpresse."),
            LexiconPart.List(
                $"Pressen: {R.CanePerPress} Stück geben {R.CaneLiters} Liter Zuckersaft.",
                $"Einkochen: im Kupferkessel auf dem Feuer. Aus {R.SapPerBatch} Litern Saft werden {R.SyrupPerBatch} Liter Sirup, daraus Zuckermasse. Bleibt sie auf dem Feuer, verbrennt sie.",
                $"Formen: die Zuckermasse in die Zuckerhutform gießen. Nach {R.LoafHours:0} Spielstunden ist der Hut trocken, unten steht Melasse.",
                $"Mahlen: Ein Zuckerhut gibt {R.SugarPerLoaf} Zucker."),
            LexiconPart.Text("Geschnittenes Rohr treibt aus der Stoppel neu aus. Schneide es mit leerer Hand, dann bleibt die Wurzel stehen."),
            LexiconPart.Heading("Statt Honig"),
            LexiconPart.List(
                "Zucker, Sirup und Melasse süßen im Kochtopf wie Honig, auch für Marmelade.",
                "Kompott: Obst mit Zucker und einem Eimer Wasser kochen.",
                "Rührkuchen: Zucker in die Schüssel geben.",
                "Speiseeis mit Obst geht auch mit Zucker."),
            LexiconPart.Heading("Naschwerk"),
            LexiconPart.List(
                $"Bonbons: im Kupferkessel {R.SugarPerCandy} Zucker je Form schmelzen, dazu Butter, Kräuter oder Obst, in die Pralinenform gießen und erkalten lassen.",
                $"Kandierte Früchte: Obst {R.CandyHours:0} Spielstunden ins Fass mit Zuckersirup."),
            LexiconPart.Recipes([P.Cauldron, P.LoafMold, P.SugarLoaf, P.Sugar, .. candies, P.CandiedFruit])
        ], [P.CaneStalk, P.SugarBeet, P.BeetSeeds, P.BucketSap, P.BucketSyrup, P.Sugar, P.SugarLoaf, P.BucketMolasses, .. candies, P.CandiedFruit, P.LoafMold, P.LoafMold + 4, .. Forms(P.Cane, P.CaneForms), .. Forms(P.Beet, P.BeetStages)]);

        yield return new LexiconPage("guide:essig", Lexicon.Craft, "Essig",
        [
            LexiconPart.Text("Steht Gegorenes offen an der Luft, wird es sauer. Das geht mit Wein, Bier und Met, nicht mit Gebranntem."),
            LexiconPart.List(
                $"Bis zu {R.CrockLiters} Liter in den Essigtopf gießen. Bei {R.VinegarWarm:0} °C dauert es {R.VinegarHours:0} Spielstunden, in der Kälte länger.",
                "Am Topf bleibt die Essigmutter. Sie macht den nächsten Essig doppelt so schnell.",
                "Auch Gegorenes, das in Fass oder Eimer zu alt wird, schlägt in Essig um."),
            LexiconPart.Heading("Einlegen: Salz oder Essig"),
            LexiconPart.Table("Weg|Braucht|Hält frisch",
                $"Salzlake|Wasser und Salz im Fass|{Farming.Perish(ItemIds.PickledVegetables).FreshHours / 24:0} Tage",
                $"Essig|Essig im Fass, {R.PickleHours:0} Spielstunden|{R.VinegarKeepsHours / 24:0} Tage"),
            LexiconPart.Heading("Sonst noch"),
            LexiconPart.List(
                "Salat: Kohl oder Fenchel mit Wurzelgemüse in der Schüssel, angemacht mit einem Liter Essig.",
                "Rostflecken an Wänden und Böden: mit dem Essigeimer in der Hand abwischen, das kostet einen Liter je Fleck."),
            LexiconPart.Recipes([P.VinegarCrock, P.BucketVinegar, P.VinegarPickles, P.Salad])
        ], [P.BucketVinegar, P.VinegarPickles, P.Salad, P.VinegarCrock]);
    }
}
