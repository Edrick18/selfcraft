using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Spans: was die Dinge tun und die Seiten im Nachschlagewerk.</summary>
public sealed partial class SpanPack
{
    public override string? Source(ushort id) => (SpanIds.Is(id) ? SpanIds.ItemOf(id) : id) switch
    {
        SpanIds.Post or SpanIds.IronPost => "Je zwei auf beiden Seiten einer Schlucht, dazwischen ein oder zwei freie Felder. Mit Seil, Kette oder Stahlseil erst einen Pfosten hier, dann einen drüben anklicken spannt eine Hängebrücke.",
        SpanIds.Chain => "Spannt Hängebrücken zwischen Brückenpfosten und verbindet die Winde einer Zugbrücke mit ihrem Scharnier.",
        SpanIds.SteelRope => "Das Tragseil der Seilbahn. Zwischen Brückenpfosten gespannt gibt es die längsten und ruhigsten Hängebrücken.",
        SpanIds.Hinge => "Ein bis fünf nebeneinander an die Kante des Grabens setzen, bündig mit dem Boden. Rechtsklick mit Brettern baut die Klappe an.",
        SpanIds.Pulley => "Führt die Kette einer Zugbrücke. Über oder neben beide Enden des Scharniers setzen, einen Block höher, als die Klappe lang ist, oder noch höher.",
        SpanIds.Winch => "Hebt und senkt eine Zugbrücke. Rechtsklick gedrückt halten, um zu kurbeln; dreht sich die Welle dahinter, genügt ein Klick.",
        SpanIds.Support => "Trägt ein Tragseil am Ende des Auslegers, zwei Blöcke vor dem Mast. Der Ausleger zeigt von dir weg.",
        SpanIds.SteelSupport => "Trägt ein Tragseil wie die hölzerne Seilstütze.",
        SpanIds.Drive => "Ein Ende der Seilbahn. Die Welle kommt von hinten, gegenüber dem Ausleger; ein Elektromotor an der Welle geht ebenso. Rechtsklick ruft das Fahrzeug oder schickt es los.",
        SpanIds.Turn => "Das andere Ende der Seilbahn. Rechtsklick ruft das Fahrzeug oder schickt es los.",
        SpanIds.Trolley => "Rechtsklick unter einem Tragseil hängt dich ein, das Gefälle trägt dich hinab. Mit den Lauftasten ziehst du dich langsam weiter, Springen oder Schleichen lässt los.",
        SpanIds.Gondola => "Mit Rechtsklick an eine Station der Seilbahn hängen. Zwei Leute haben darin Platz.",
        SpanIds.Basket => "Mit Rechtsklick an eine Station der Seilbahn hängen. Trichter, Rutschen, Bänder und Greifer füllen und leeren ihn, und er pendelt von selbst.",
        SpanIds.Grapple => "Rechtsklick wirft ihn. An der Oberkante fester Blöcke hakt er ein, dann kletterst du am Seil. Umschalt und Rechtsklick auf das Seil holt ihn ein.",
        _ => null,
    };

    public override bool Explains(ushort id) => SpanIds.IsItem(id) || SpanIds.Is(id) && SpanIds.ItemOf(id) == id;

    public override string? Uses(ushort id) =>
        id == ItemIds.Rope ? "Zwischen Brückenpfosten gespannt wird daraus eine Hängebrücke, zwischen Seilstützen ein Seil für die Laufrolle." : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:haengebruecke", Lexicon.Craft, "Hängebrücke",
            LexiconPart.Text("Zwei Seile tragen die Bretter, zwei weitere sind das Geländer. Die Brücke hängt in der Mitte durch und gibt beim Gehen etwas nach."),
            LexiconPart.List(
                "Auf jede Seite gehören zwei Brückenpfosten auf gleicher Höhe, direkt an die Kante, mit ein oder zwei freien Feldern dazwischen. Die schmale Brücke reicht für dich, für Karren und Vieh nimm die breite.",
                $"Seil, Eisenkette oder Stahlseil in die Hand, dann Rechtsklick auf einen Pfosten hier und einen drüben. Hanf reicht {Footbridge.MostLength[0]} Blöcke weit, Kette {Footbridge.MostLength[1]}, Stahlseil {Footbridge.MostLength[2]}.",
                "Die Ufer dürfen etwas versetzt und verschieden hoch sein, aber nicht zu steil.",
                "Mit Brettern in der Hand legst du sie einzeln, in jeder Holzart. Umschalt und Rechtsklick legt alle, die noch fehlen. Ein Brett aus anderem Holz tauscht das alte aus.",
                "Die Brechstange nimmt ein Brett heraus, mit Umschalt die ganze Brücke ab. Alles kommt zurück.",
                "Was breiter ist als die Brücke, bleibt am Ufer stehen. Fällt ein Pfosten, fällt die Brücke."),
            LexiconPart.Recipes(SpanIds.Post, SpanIds.IronPost, SpanIds.Chain, SpanIds.SteelRope),
            LexiconPart.See("guide:zugbruecke", "guide:seilbahn"))
        { About = [SpanIds.Post, SpanIds.IronPost, SpanIds.Chain] };
        yield return new LexiconPage("guide:zugbruecke", Lexicon.Craft, "Zugbrücke",
            LexiconPart.Text("Eine Klappe über dem Graben, die an Ketten hochgeht und dann das Tor verschließt."),
            LexiconPart.List(
                $"Scharnierbalken in einer Reihe an die Kante setzen, bis {Drawbridge.MostWidth} breit, mit dem Blick über den Graben. Rechtsklick mit Brettern darauf baut die Klappe an, Reihe für Reihe bis {Drawbridge.MostLength} Blöcke lang.",
                "Über oder neben beide Enden der Reihe kommt je eine Kettenrolle, einen Block höher, als die Klappe lang ist, oder noch höher.",
                $"Die Brückenwinde steht höchstens {Drawbridge.ChainReach:0} Blöcke von einer Rolle entfernt. Mit der Kette erst die Winde, dann das Scharnier anklicken.",
                "Rechtsklick auf die Winde gedrückt halten kurbelt. Lässt du los, hält die Sperre die Klappe, der nächste Griff kurbelt zurück.",
                "Dreht sich die Welle an der Winde, genügt ein Klick, und ein zweiter hält an.",
                "Steht jemand auf der Klappe oder in ihrem Weg, wartet sie, bis er weg ist.",
                "Die Brechstange nimmt die äußerste Reihe Bretter ab. Reißt die Kette ab, sinkt die Klappe langsam herunter."),
            LexiconPart.Recipes(SpanIds.Hinge, SpanIds.Pulley, SpanIds.Winch, SpanIds.Chain),
            LexiconPart.See("guide:haengebruecke"))
        { About = [SpanIds.Hinge, SpanIds.Pulley, SpanIds.Winch] };
        yield return new LexiconPage("guide:seilbahn", Lexicon.Storage, "Seilbahn",
            LexiconPart.Text("Ein Tragseil von Stütze zu Stütze. Zuerst gleitest du mit der Laufrolle daran hinab, später fahren Gondel und Lastkorb, auch bergauf."),
            LexiconPart.List(
                "Seilstützen tragen das Seil am Ende des Auslegers, zwei Blöcke vor dem Mast. Stell sie so hoch, dass darunter gut drei Blöcke frei sind.",
                $"Seil oder Stahlseil in die Hand, dann eine Stütze und die nächste anklicken. Hanf reicht {Cable.MostHemp:0} Blöcke weit, Stahlseil {Cable.MostSteel:0}. An jede Stütze passen zwei Seile.",
                "Mit der Laufrolle in der Hand gleitest du an jedem Tragseil hinab, über Stützen hinweg.",
                "Für Gondel und Lastkorb muss die Strecke ganz aus Stahlseil sein und an beiden Enden eine Station haben, wenigstens eine davon ein Seilbahnantrieb.",
                "Der Antrieb braucht eine Welle, auch von einem Elektromotor. Ohne Kraft zieht man das Fahrzeug von Hand, das geht langsam.",
                "Rechtsklick auf eine Station ruft das Fahrzeug oder schickt es los. In der Gondel tut das ein Rechtsklick, Umschalt steigt aus.",
                $"Der Lastkorb fasst {CableCar.Slots} Stapel. Er hält vor der Seilscheibe, zwei Blöcke unter dem Ausleger; Trichter, Rutschen, Bänder und Greifer, die dorthin reichen, füllen ihn, ein Trichter darunter leert ihn. Solange die Welle sich dreht, pendelt er von selbst.",
                "Die Brechstange nimmt ein Tragseil ab, Umschalt und Rechtsklick mit leerer Hand ein leeres Fahrzeug."),
            LexiconPart.Recipes(SpanIds.Trolley, SpanIds.Support, SpanIds.SteelSupport, SpanIds.SteelRope, SpanIds.Drive, SpanIds.Turn, SpanIds.Gondola, SpanIds.Basket),
            LexiconPart.See("guide:haengebruecke"))
        { About = [SpanIds.Support, SpanIds.SteelSupport, SpanIds.Drive, SpanIds.Turn, SpanIds.SteelRope, SpanIds.Trolley, SpanIds.Gondola, SpanIds.Basket] };
        yield return new LexiconPage("guide:wurfhaken", Lexicon.Craft, "Wurfhaken",
            LexiconPart.Text("Vier Zinken an einem langen Seil: eine Wand hinauf, wo keine Leiter steht, oder in eine Schlucht hinunter."),
            LexiconPart.List(
                $"Rechtsklick wirft ihn in Blickrichtung. Das Seil ist {HookRope.Rope} Blöcke lang, und weit entfernt fällt er tiefer, also ziele etwas höher.",
                "Er hält nur an der Oberkante fester, voller Blöcke, über denen Platz ist. An Laub, Sand und Kies rutscht er ab und kommt zurück.",
                "Am Seil kletterst du wie an einer Seilleiter: hineinlaufen steigt, schleichen geht hinab.",
                "Zum Abseilen klickst du den Block an der Kante an. Der Haken sitzt dann gleich dort.",
                "Umschalt und Rechtsklick auf das Seil holt ihn ein, von oben oder von unten, aber nicht, solange jemand daran hängt.",
                "Auf fremdem Land hält er nur, wenn du dort bauen darfst."),
            LexiconPart.Recipes(SpanIds.Grapple))
        { About = [SpanIds.Grapple] };
    }
}
