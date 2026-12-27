using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Blasting;

/// <summary>Der Artikel „Sprengen“ im Lexikon.</summary>
public static class BlastingPages
{
    public static IEnumerable<LexiconPage> All()
    {
        ushort ore = Bombs.Block(BombKind.Ore), stone = Bombs.Block(BombKind.Stone), scrap = Bombs.Block(BombKind.Scrap);
        yield return new LexiconPage("guide:sprengen", Lexicon.Craft, "Sprengen",
        [
            LexiconPart.Text("Mit Sprengpulver holst du Erz aus dem Fels oder räumst einen ganzen Stollen auf einmal. Eine Bombe stellt man wie einen Block auf den Boden und zündet sie mit Fackel oder Feuerbohrer."),
            LexiconPart.Heading("Zünden"),
            LexiconPart.List(
                "Bombe hinstellen, mit Fackel oder Feuerbohrer die rechte Maustaste eine Sekunde darauf halten.",
                $"Die Lunte brennt {Bombs.FuseSeconds:0} Sekunden. Geh weg: Die Sprengung verletzt im Umkreis von {Bombs.HurtRadius(BombKind.Ore):0} Blöcken, die Schrottbombe im Umkreis von {Bombs.HurtRadius(BombKind.Scrap):0}.",
                "Eine Sprengung zündet andere Bomben in ihrer Nähe."),
            LexiconPart.Heading("Die drei Bomben"),
            LexiconPart.List(
                $"Erzbombe: sprengt Erz und Kristalle im Umkreis von rund {Bombs.Radius:0} Blöcken, anderes nur dicht an der Bombe. Vom Erz bleiben {Bombs.OreDrop * 100:0} % liegen, Kristalle zerspringen meist.",
                $"Gesteinsbombe: räumt alles im Umkreis von rund {Bombs.Radius:0} Blöcken. Vom Erz bleiben nur {Bombs.StoneBombOreDrop * 100:0} %, Kristalle gar keine.",
                $"Schrottbombe: verletzt nur Tiere, Monster und Spieler, Blöcke bleiben ganz."),
            LexiconPart.Heading("Was mitgeht und was bleibt"),
            LexiconPart.List(
                "Truhen, Fässer, Öfen, Maschinen, Türen und Betten gehen mit: Was darin lag, fällt heraus.",
                $"Fels, Erde und Pflanzen geben nur zu {Bombs.RockDrop * 100:0} % etwas her, Gebautes fällt ganz an.",
                "Händlerlager und Wasser bleiben; Sand und Kies rutschen nach."),
            LexiconPart.Recipes(Bombs.Powder, Bombs.IronOxide, ore, stone, scrap),
        ],
        [Bombs.Powder, Bombs.IronOxide, ore, stone, scrap]);
    }
}
