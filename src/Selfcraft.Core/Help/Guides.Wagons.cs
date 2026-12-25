using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Lore und Grubenlok, Teil des Artikels „Lorenbahn“ (<see cref="RailPages"/>).</summary>
public static partial class Lexicon
{
    private static LexiconPart[] WagonParts() =>
    [
        LexiconPart.Heading("Lore"),
        LexiconPart.List(
            $"Rechtsklick auf ein Gleis setzt sie darauf, Rechtsklick auf die Lore öffnet ihre {ContainerRules.CartSlots} Fächer. Ist sie leer, hebst du sie mit Linksklick wieder auf.",
            "Lauf dagegen, und sie rollt an. Bergab rollt sie von selbst, in der Ebene und bergauf bleibt sie bald stehen. Volle Loren kommen schwerer in Fahrt.",
            "Umschalt und Rechtsklick auf eine leere Lore: hineinsetzen. Umschalt steigt wieder aus.",
            "Nimmst du ihr das Gleis weg, bleibt sie mit allem darin stehen. Liegt wieder eines unter ihr, rollt sie weiter."),
        LexiconPart.Heading("Kuppeln"),
        LexiconPart.List(
            "Schieb zwei Fahrzeuge aneinander und klicke rechts auf die Kupplung an ihrem Ende: Sie hängen zusammen. Noch ein Klick löst sie.",
            $"Ein Zug hat höchstens eine Lok und {Wagons.MaxCarts} Loren."),
        LexiconPart.Heading("Grubenlok"),
        LexiconPart.List(
            "Rechtsklick mit Brennstoff in der Hand legt nach, mit Fackel oder Feuerbohrer gehalten zündest du den Kessel an. Mit leerer Hand öffnest du sie.",
            $"Der Tank fasst {Wagons.TankLitres:0} Liter, ein Wassereimer gibt {Wagons.BucketLitres:0}. Ein Wasserrohr direkt neben dem Gleis füllt ihn von selbst, solange sie dort steht. Ohne Wasser macht sie keinen Dampf.",
            $"Nach rund {Wagons.RaiseSeconds:0} Sekunden ist der Kessel unter Druck. In der Ebene fährt sie {Wagons.TopSpeed:0} Blöcke je Sekunde, mit vollen Loren und bergauf langsamer.",
            "Umschalt und Rechtsklick: aufsteigen. W und S fahren vor und zurück, R öffnet die Feuerung, Umschalt steigt ab.",
            "Rechtsklick auf den Fahrhebel rechts im Führerstand: Sie fährt allein los. Noch ein Klick hält sie an, mit Umschalt geht es in die andere Richtung."),
        LexiconPart.Heading("Allein pendeln"),
        LexiconPart.List(
            $"Am Haltegleis bleibt jedes Fahrzeug des Zugs einmal stehen, bei mehreren hintereinander auf dem letzten in Fahrtrichtung. Kommt {Wagons.HaltSeconds:0} Sekunden lang nichts mehr hinein oder heraus, geht es weiter.",
            "Am Prellbock und am Gleisende kehrt der Zug um. Mit einem Haltegleis an der Grube und einem im Hof fährt er so den ganzen Tag hin und her.",
            "Steht ein anderer Zug im Weg, wartet er. Lose Loren schiebt er vor sich her."),
        LexiconPart.Heading("Be- und entladen"),
        LexiconPart.List(
            "Ein Trichter über dem Gleis füllt das Fahrzeug darunter, ein Trichter unter dem Gleis leert es.",
            "Ein Greifer neben dem Gleis kann beides. Rutschen und Bänder, die auf das Gleis zeigen, werfen hinein.",
            "Eine Lok nimmt so nur Brennstoff an, und sie gibt ihn nicht wieder her."),
        LexiconPart.Recipes(WagonItems.Ids),
    ];
}
