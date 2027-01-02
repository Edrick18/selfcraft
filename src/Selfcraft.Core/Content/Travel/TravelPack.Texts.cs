using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Travel: was die Dinge tun und die Seiten im Nachschlagewerk.</summary>
public sealed partial class TravelPack
{
    public override string? Source(ushort id) => id switch
    {
        TravelIds.Basket => $"Mit Rechtsklick auf ebenen Boden stellen, dann Brenner und Hülle anbringen. {Balloon.Seats} Leute haben darin Platz.",
        TravelIds.Burner => "Mit Rechtsklick auf den Ballonkorb setzen und mit Kohle, Brennholz, Stämmen oder Torf füllen.",
        TravelIds.LinenEnvelope => "Mit Rechtsklick an den Korb hängen, sobald der Brenner sitzt. Der Brenner richtet sie auf.",
        TravelIds.SilkEnvelope => "Mit Rechtsklick an den Korb hängen, sobald der Brenner sitzt. Seide hält die Wärme länger als Leinen.",
        TravelIds.Sandbag => "Mit Rechtsklick an den Ballonkorb hängen. Abgeworfen macht er den Ballon leichter, der dann rasch steigt.",
        TravelIds.Anchor => "Mit Rechtsklick an den Ballonkorb hängen. Ausgeworfen hält er den Ballon an seinem Seil fest.",
        TravelIds.BoneSkates => "An die Füße: auf Eis bist du schnell, auf allem anderen stakst du. Der Knochen greift nur schwach.",
        TravelIds.IronSkates => "An die Füße: auf Eis schneller als jeder Läufer, mit engen Bögen und festem Halt beim Bremsen.",
        TravelIds.WoodSkis => "An die Füße: Im Schnee sinkst du nicht ein, und bergab trägt dich der Hang.",
        TravelIds.SteelSkis => "An die Füße: Die Stahlkanten halten auch auf hartem Firn und Eis, du fährst schneller, lenkst enger und bremst besser.",
        TravelIds.WoodSkisSkins or TravelIds.SteelSkisSkins => "Die Felle greifen bergauf und nehmen ganze Stufen. Zum Abfahren nimmst du sie ab.",
        TravelIds.Poles => "In die Hand nehmen: Auf Ski schiebst du dich damit in der Ebene kräftiger an.",
        TravelIds.Skins => "Mit ihnen im Gepäck ziehst du sie im Fahren auf die Ski und nimmst sie wieder ab.",
        _ => null,
    };

    public override bool Explains(ushort id) => TravelIds.IsItem(id);

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.Linen => "Aus viel Leinen näht man die Hülle eines Heißluftballons.",
        _ when id == DyeingIds.SilkCloth => "Aus Seidenstoff näht man die beste Hülle für einen Heißluftballon.",
        _ => null,
    };

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:ballon", Lexicon.Craft, "Heißluftballon",
            LexiconPart.Text("Warme Luft trägt ihn, und der Wind nimmt ihn mit. Lenken kannst du nur über die Höhe, denn in jeder Höhe weht es anders."),
            LexiconPart.List(
                "Stell den Korb auf ebenen Boden, wo ringsum Platz ist. Rechtsklick bringt erst den Brenner an, dann die Hülle, dazu Sandsäcke, den Anker und Brennstoff.",
                "Rechtsklick mit leerer Hand steigt ein. Mit ~jump~ oder ~forward~ pumpst du den Blasebalg: Die Hülle füllt sich in knapp einer halben Minute und richtet sich auf, dann hebt der Ballon ab.",
                "Heizen lässt ihn steigen. Ohne Feuer kühlt er langsam aus und sinkt, ~back~ öffnet das Ventil und er sinkt rascher. Er antwortet träge, also heize früh und kurz.",
                "Unten weht der Wind, den du auch am Boden spürst. Mit der Höhe dreht er nach rechts und wird stärker, bis er einmal ganz herum ist. Steig oder sinke, bis die Richtung passt.",
                "Die Anzeige oben nennt Höhe, Wärme, Brennstoff und wohin der Wind dich trägt.",
                "~hold~ wirft einen Sandsack ab, das hebt den Ballon ohne Feuer. ~net~ wirft den Anker aus oder holt ihn ein.",
                "~sneak~ steigt aus, aber nur über festem Boden. Mit Fallschirm oder Gleitschirm auf der Schulter springst du auch in der Luft ab.",
                "Auf Wasser schwimmt der Korb, auf Baumkronen setzt er auf. An einem Hang rutscht er hinauf, solange die Hülle ihn fast trägt.",
                "Steigt der Letzte aus, öffnet sich das Ventil von selbst, und der Ballon bleibt liegen.",
                "Angerührte Farbe färbt die Hülle, mit Umschalt das Muster. Stehst du davor, wählt ~toolmode~ ein anderes Muster.",
                "Umschalt und Rechtsklick mit leerer Hand nimmt ein Teil nach dem anderen ab, die Hülle erst, wenn sie schlaff ist. Farbe und Muster behält sie."),
            LexiconPart.Recipes(TravelIds.Basket, TravelIds.Burner, TravelIds.LinenEnvelope, TravelIds.SilkEnvelope, TravelIds.Sandbag, TravelIds.Anchor))
        { About = [TravelIds.Basket, TravelIds.Burner, TravelIds.LinenEnvelope, TravelIds.SilkEnvelope, TravelIds.Sandbag, TravelIds.Anchor] };
        yield return new LexiconPage("guide:schlittschuhe", Lexicon.Craft, "Schlittschuhe",
            LexiconPart.Text("Geschliffene Knochen unter den Sohlen, später Kufen aus Eisen. Auf einem zugefrorenen See kommst du damit weiter als zu Fuß."),
            LexiconPart.List(
                "Schlittschuhe liegen im Feld für die Schuhe. Auf Eis stößt du dich mit ~forward~ ab und gleitest lange weiter.",
                "Der Blick lenkt: Du fährst einen Bogen, bis die Fahrt wieder dorthin zeigt. Eisen greift enger als Knochen.",
                "~back~ oder ~sneak~ bremst. Auf Gras, Stein und tiefem Schnee stakst du nur.",
                "Wer schnell gegen ein Hindernis fährt, stürzt und liegt einen Augenblick."),
            LexiconPart.Recipes(TravelIds.BoneSkates, TravelIds.IronSkates),
            LexiconPart.See("guide:ski"))
        { About = [TravelIds.BoneSkates, TravelIds.IronSkates] };
        yield return new LexiconPage("guide:ski", Lexicon.Craft, "Ski",
            LexiconPart.Text("Zwei Bretter mit aufgebogenen Spitzen. Sie tragen dich über tiefen Schnee, und jeder Hang wird zur Abfahrt."),
            LexiconPart.List(
                "Ski liegen im Feld für die Schuhe. Sie laufen auf Schnee, Firn und verschneitem Eis.",
                "Bergab trägt dich der Hang, der Blick lenkt den Bogen, und jeder Bogen kostet Tempo. ~back~ oder ~sneak~ stellt den Schneepflug und bremst.",
                "Mit ~sprint~ gehst du in die Hocke und wirst schneller.",
                "In der Ebene schiebst du dich mit ~forward~ an, mit Skistöcken in der Hand kräftiger.",
                "Für den Aufstieg ziehst du Steigfelle auf: ~toolmode~ mit leerer Hand oder den Stöcken. Sie nehmen ganze Stufen und rutschen nicht zurück, bremsen aber die Abfahrt. Noch einmal nimmt sie ab.",
                "Ohne Felle trägt dich nur der Schwung über eine Stufe. Stahlkanten halten enger und bremsen besser.",
                "Eine Wand oder ein Baum bei hohem Tempo heißt Sturz. Bis zu einem schnellen Lauf tut er nicht weh."),
            LexiconPart.Recipes(TravelIds.WoodSkis, TravelIds.SteelSkis, TravelIds.Skins, TravelIds.Poles),
            LexiconPart.See("guide:schlittschuhe"))
        { About = [TravelIds.WoodSkis, TravelIds.WoodSkisSkins, TravelIds.SteelSkis, TravelIds.SteelSkisSkins, TravelIds.Poles, TravelIds.Skins] };
    }
}
