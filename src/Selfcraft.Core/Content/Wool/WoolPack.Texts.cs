using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Paket Wool: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class WoolPack
{
    public override string? Source(ushort id) => id switch
    {
        WoolIds.RawWool => $"Mit der Schere von einem Schaf: rechte Taste {Fleece.Seconds:0} Sekunden halten. Auch beim Ausnehmen eines Schafs. Im Fass mit Wasser wird sie sauber.",
        WoolIds.Washed => "Rohwolle, über Nacht im Fass mit Wasser gewaschen. Nimmt Farbe an.",
        WoolIds.Roving => "Gewaschene Wolle, mit Handkarden oder an der Kardiermaschine gekämmt. Fertig zum Spinnen.",
        WoolIds.Yarn => "Aus kardierter Wolle gesponnen: mit der Handspindel, am Spinnrad oder an der Spinnmaschine.",
        WoolIds.Cloth => "Am Webstuhl aus Wollgarn.",
        WoolIds.Felt => $"Wollstoff aus der Walkmühle. Von Hand: {WoolRecipes.FeltWool} kardierte Wolle auf {WoolRecipes.FeltLiters} Liter Wasser im Fass.",
        WoolIds.Cards => "In die Hand nehmen und die rechte Taste halten: kämmt gewaschene Wolle aus dem Inventar.",
        WoolIds.Spindle => $"In die Hand nehmen und die rechte Taste halten: spinnt kardierte Wolle zu Garn oder {WoolWorks.ByHand[^1].Need} Flachsfasern zu Zwirn.",
        WoolIds.Needles => "Werkzeug im Raster, für alles Gestrickte.",
        WoolIds.Blanket => $"Rechtsklick auf ein Bett legt sie darauf: Darunter schläfst du {GameServer.BlanketWarmth:0} °C wärmer. Umschalt und Rechtsklick mit leerer Hand nimmt sie wieder.",
        _ when !WoolIds.Is(id) => null,
        _ => WoolIds.Of(id).Kind.Part switch
        {
            WoolPart.Wheel => "Spinnt schneller als die Handspindel und holt mehr Garn heraus. Rechtsklick legt Wolle oder Flachs auf, dann die rechte Taste halten.",
            WoolPart.WeightLoom => "Zwei Blöcke hoch. Rechtsklick spannt Garn auf, dann die rechte Taste halten: Das Tuch wächst von oben nach unten.",
            WoolPart.TreadleLoom => "Zwei Blöcke breit und hoch. Webt mehr als doppelt so schnell wie der Gewichtswebstuhl. Rechte Taste halten.",
            WoolPart.Carder => "Zwei Blöcke breit. Braucht Kraft von einer Welle links oder rechts. Greifer und Trichter können sie beschicken.",
            WoolPart.SpinFrame => $"Zwei Blöcke breit und hoch, {Models.WoolSpindles} Spindeln. Braucht Kraft von einer Welle links oder rechts.",
            WoolPart.PowerLoom => "Zwei Blöcke breit und hoch. Braucht Kraft von einer Welle links oder rechts und kommt mit weniger Garn aus.",
            _ => "Zwei Blöcke breit und hoch. Zwei Hämmer schlagen Wollstoff zu Filz. Braucht Kraft von einer Welle links oder rechts.",
        },
    };

    public override bool Explains(ushort id) => WoolIds.IsItem(id) || WoolIds.Is(id) && WoolIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => id is WoolIds.Yarn or WoolIds.Cloth or WoolIds.Felt ? "Die Farbe bleibt beim Weben, Stricken und Nähen erhalten." : null;

    /// <summary>Eine Rasse in der Wolltabelle.</summary>
    private static string WoolRow(byte breed)
    {
        var kind = Fleece.Of(breed);
        string color = kind.Wild == Fleece.White ? "weiß" : kind.Wild == Fleece.Black ? "schwarz" : kind.Wild == Fleece.Orange ? "goldgelb" : kind.Wild == Fleece.Gray ? "grau" : "braun, gezüchtet weiß";
        return $"{Breeds.Of(EntityKind.Sheep, breed)!.Name}|{kind.Base:0.#}|{color}|{(kind.Grade == Fleece.Medium ? "mittel" : Fleece.GradeName(kind.Grade))}";
    }

    public override IEnumerable<LexiconPage> Pages()
    {
        static ushort One(WoolPart part) => WoolIds.Item(part);
        static string Name(ushort id) => ItemRegistry.Get(id).Name;
        static string Row(WoolStep s) => $"{WoolIds.Kind(s.Part).Name}|{s.Need} {Name(s.In)}|{s.Gives} {Name(s.Out)}|{s.Seconds:0.#}";

        yield return new LexiconPage("guide:wolle", Lexicon.Craft, "Vom Schaf zum Tuch",
            [
                LexiconPart.Text("Wolle geht denselben Weg wie Flachs: sauber machen, kämmen, spinnen, weben. Jeder Schritt geht zuerst von Hand, später am Gerät und zuletzt an der Welle."),
                LexiconPart.Heading("Scheren"),
                LexiconPart.List(
                    $"Eine Schere in die Hand, auf das Schaf blicken und die rechte Taste {Fleece.Seconds:0} Sekunden halten. Lämmer haben noch keine Wolle.",
                    "Wilde Schafe wehren sich. Ab der dritten Generation halten sie still.",
                    $"Danach ist das Schaf kahl. Nach {Fleece.GrowDays * Fleece.ShearFrom:0.#} Tagen kannst du wieder scheren, nach {Fleece.GrowDays:0} Tagen ist das Vlies voll. Wie weit es ist, siehst du am Tier, genau sagt es ein Rechtsklick.",
                    "Schwere Tiere und jede Generation in deiner Obhut geben mehr. Gezüchtete Schafe tragen ein dichtes, helles Vlies, wilde Mufflons braunes Haar, Dickhornschafe graues. Hausschafe tragen von Anfang an Wolle.",
                    "Auch beim Ausnehmen bleibt etwas Wolle vom Fell."),
                LexiconPart.Show(WoolIds.RawWool, ToolItems.ShearsOf(ToolItems.ToolMetals[0])),
                LexiconPart.Table(["Rasse|Rohwolle|Farbe|Feinheit", .. Breeds.Of(EntityKind.Sheep).Select(b => WoolRow(b.Id))]),
                LexiconPart.Text("Rohwolle je volle Schur bei einem gut genährten Tier der ersten Generation. Feine Wolle gibt an Spinnrad und Spinnmaschine mehr Garn, grobe weniger. Dafür verfilzt grobe in der Walkmühle leichter und braucht ein Stück weniger."),
                LexiconPart.Heading("Waschen, kämmen, spinnen"),
                LexiconPart.List(
                    $"Rohwolle in ein Fass mit Wasser legen, {WoolRecipes.WashPerLiter} Stück je Liter. Nach {WoolRecipes.WashHours:0} Stunden ist sie sauber.",
                    "Handkarden in die Hand nehmen und die rechte Taste halten: Sie kämmen die Wolle aus deinem Inventar.",
                    "Mit der Handspindel genauso: aus kardierter Wolle wird Garn. Sie spinnt auch Flachsfasern zu Zwirn.",
                    "Das Spinnrad macht aus derselben Wolle mehr Garn."),
                LexiconPart.Recipes(WoolIds.Cards, WoolIds.Spindle, One(WoolPart.Wheel)),
                LexiconPart.Heading("Färben"),
                LexiconPart.Text("Wolle, Garn, Stoff, Filz und fertige Wollkleider nehmen in jedem Farbbad Farbe an, ohne Beize. Je zwei Liter färben vier Garn oder vier Wolle oder ein Stück Stoff. Farbige Wolle hat ihre Farbe schon vom Schaf."),
                LexiconPart.Heading("Weben und walken"),
                LexiconPart.List(
                    "Rechtsklick mit Garn oder Zwirn spannt auf, dann die rechte Taste halten. Am Tuch siehst du, wie weit du bist.",
                    "Mit leerer Hand nimmst du das fertige Tuch, mit Umschalt das restliche Garn.",
                    "Filz ist gewalkter Stoff. Er wärmt am besten und wird zu Hüten, Umhängen und Jacken.",
                    "Leinen kannst du weiter im Raster machen. Am Webstuhl geht es auch, der Maschinenwebstuhl spart dabei Zwirn."),
                LexiconPart.Recipes(One(WoolPart.WeightLoom), One(WoolPart.TreadleLoom), WoolIds.Cloth, WoolIds.Felt),
                LexiconPart.See("guide:spinnerei", "guide:wollkleider", "guide:schafe", "guide:tierpflege", "guide:farben"),
            ], [WoolIds.RawWool, WoolIds.Washed, WoolIds.Roving, WoolIds.Yarn, WoolIds.Cloth, WoolIds.Felt, WoolIds.Cards, WoolIds.Spindle, One(WoolPart.Wheel), One(WoolPart.WeightLoom), One(WoolPart.TreadleLoom)]);

        yield return new LexiconPage("guide:spinnerei", Lexicon.Power, "Spinnerei und Weberei",
            [
                LexiconPart.Text("An der Welle arbeiten die Maschinen allein, solange Kraft da ist: mit Wind, Wasser, Dampf oder einem Elektromotor. Die Welle geht unten quer hindurch, mehrere Maschinen in einer Reihe treiben einander an."),
                LexiconPart.Table(["Gerät|hinein|heraus|Sekunden", .. WoolWorks.Steps.Select(Row)]),
                LexiconPart.Table(["Maschine|Kraft", .. WoolIds.Kinds.Where(k => k.HasShaft).Select(k => $"{k.Name}|{k.Demand}")]),
                LexiconPart.List(
                    $"Jedes Gerät fasst {WoolWorks.MostIn} Stück Material und {WoolWorks.MostOut} fertige.",
                    "Greifer und Trichter legen Material ein und nehmen die fertige Ware heraus.",
                    "Läuft die Welle langsamer, dauert es länger."),
                LexiconPart.Recipes(One(WoolPart.Carder), One(WoolPart.SpinFrame), One(WoolPart.PowerLoom), One(WoolPart.FullingMill)),
                LexiconPart.See("guide:wolle", "guide:raeder", "guide:foerdern"),
            ], [One(WoolPart.Carder), One(WoolPart.SpinFrame), One(WoolPart.PowerLoom), One(WoolPart.FullingMill)]);

        yield return new LexiconPage("guide:wollkleider", Lexicon.Craft, "Kleider und Decken aus Wolle",
            [
                LexiconPart.Text("Gestrickt wird aus Garn mit Stricknadeln, genäht aus Stoff und Filz mit Nähzeug. Beides geht im Raster, und das fertige Stück hat die Farbe von Garn und Stoff."),
                LexiconPart.List(
                    "Wolle wärmt mehr als Leinen. Wird sie nass, trocknet sie bis zu zweieinhalbmal so langsam.",
                    "Fertige Stücke lassen sich im Farbbad umfärben. Die Stücke des Kleiderhändlers behalten ihre Farben, auch wenn du sie selbst nähst.",
                    "Teppiche, Wandbehänge, Kissen und Sofas werden so farbig wie der Stoff, aus dem du sie nähst.",
                    $"Eine Wolldecke auf dem Bett wärmt im Schlaf um {GameServer.BlanketWarmth:0} °C."),
                LexiconPart.Show([.. WoolClothes.Ids]),
                LexiconPart.Recipes([WoolIds.Needles, WoolIds.Blanket, .. WoolClothes.Ids]),
                LexiconPart.See("guide:wolle", "guide:garderobe", "guide:wetter", "guide:schlafen"),
            ], [WoolIds.Needles, WoolIds.Blanket]);
    }
}
