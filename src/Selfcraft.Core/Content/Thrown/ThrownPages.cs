using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Thrown;

/// <summary>Die Artikel zu Wurfsachen und zum Segelboot-Zubehör im Lexikon.</summary>
public static class ThrownPages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:wurfwaffen", Lexicon.Craft, "Schleuder und Wurfgeschosse",
        [
            LexiconPart.Text("Geworfen wird wie beim Speer: die rechte Maustaste halten und loslassen."),
            LexiconPart.Heading("Schleuder"),
            LexiconPart.List(
                "Ein Seil und ein Stück Leinen oder Leder. Sie verschießt lose Steine aus deinem Gepäck.",
                $"Sie macht {ThrownItems.SlingShot.Damage:0.#} Schaden und hält {ThrownItems.SlingDurability} Würfe. Jeder zweite Stein bleibt heil liegen."),
            LexiconPart.Heading("Schneebälle"),
            LexiconPart.List(
                "Aus Schnee geformt. Er trifft auch Mitspieler und schubst sie ein wenig; mit einem Stein darin tut er etwas weh.",
                "Ein Schneeball um eine volle Bienengranate gibt die Schneegranate."),
            LexiconPart.Heading("Bienengranate"),
            LexiconPart.List(
                "Aus Schilf, Ton, einer Honigwabe und einer gebrannten Schale entsteht die leere Granate.",
                "Mit ihr in der Hand rechts auf einen Bienenkorb mit Volk klicken: Die Bienen ziehen hinein, der Korb ist wieder leer.",
                $"Beim Aufprall bricht sie, und das Volk fliegt {ThrownKinds.BeeSeconds / 60:0} Minuten lang dem Nächsten nach, auch dir. Imkerkleidung schützt, ein Schlag vertreibt die Bienen, im Wasser sind sie weg."),
            LexiconPart.Heading("Strohpuppe"),
            LexiconPart.List(
                "Zum Üben: mit Rechtsklick auf den Boden stellen.",
                "Steht sie näher als du, stechen Bienen sie statt dich.",
                $"Sie hält {ThrownKinds.DummyHealth:0} Schaden aus und fällt dann zurück zu einem Gegenstand. ~sneak~ + Rechtsklick nimmt sie mit."),
            LexiconPart.Recipes(ThrownItems.Sling, ThrownItems.Snowball, ThrownItems.StoneSnowball, ThrownItems.BeenadeOpen, ThrownItems.SnowGrenade, ThrownItems.StrawDummy),
        ],
        [ThrownItems.Sling, ThrownItems.BeenadeOpen, ThrownItems.Beenade, ThrownItems.Snowball, ThrownItems.StoneSnowball, ThrownItems.SnowGrenade, ThrownItems.StrawDummy]);

        yield return new LexiconPage("guide:segelzubehoer", Lexicon.Craft, "Steinanker und Webleinen",
        [
            LexiconPart.Text("Zwei Teile für das Segelboot. Man bringt sie mit Rechtsklick am fertigen Boot an; beim Zerlegen kommen sie zurück."),
            LexiconPart.Heading("Steinanker"),
            LexiconPart.List("Sitzt niemand am Ruder, liegt das Boot fest: Weder Schwung noch Strömung tragen es fort."),
            LexiconPart.Heading("Webleinen"),
            LexiconPart.List("Die Strickleiter am Mast: Mit ~seat~ wechselt man im Boot auch auf den Ausguck oben am Mast. Von dort sieht man weit."),
            LexiconPart.Recipes(ThrownItems.StoneAnchor, ThrownItems.Ratlines),
        ],
        [ThrownItems.StoneAnchor, ThrownItems.Ratlines]);
    }
}
