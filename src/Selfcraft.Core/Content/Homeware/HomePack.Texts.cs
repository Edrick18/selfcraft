using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Homeware: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class HomePack
{
    /// <summary>Decken, die niemand selbst näht: Prinz, König, Hochadel, Alchemist.</summary>
    private static bool Bought(ushort blanket) => blanket - HomeIds.Blanket is 3 or 4 or 5 or 7;

    public override string? Source(ushort id) =>
        HomeIds.IsBlanket(id) ? Bought(id) ? "Beim Luxushändler zu kaufen." : null
        : HomeShields.Is(id) ? HomeShields.IsLeather(id) ? "Mit Leder bespannt fängt er etwas mehr ab und hält länger als blankes Holz."
            : HomeShields.IsPainted(id) ? "Bretter mit Metallreif, das Bild ist mit zwei Farben aufgemalt." : "Bretter mit Reif und Buckel aus Metall. Je besser das Metall, desto länger hält er."
        : HomeIds.IsRope(id) ? $"Schmuck, trägt nichts: Rechtsklick auf zwei Stellen spannt es dazwischen, auch schräg, höchstens {Rope.MaxLength:0} Blöcke. Je {Rope.PerPiece:0} Blöcke kosten ein Stück. Rechtsklick mit einem Messer schneidet es ab."
        : !HomeIds.Is(id) ? null
        : Hangings.Is(id) ? HangingText(Hangings.Of(id))
        : HomeIds.IsCarpet(id) ? Carpets.Of(id) is { Cells: > 1 } big ? $"Gewebtes Bild, {big.Wide} mal {big.Deep} Blöcke. Möbel dürfen darauf stehen, er läuft darunter weiter." : "Gewebtes Bild für einen Block Boden."
        : HomeIds.IsDiamond(id) ? "Mehrere nebeneinander werden ein großer Teppich mit einer Bordüre ringsum."
        : HomeIds.IsRunner(id) ? "Schmaler Teppich für Flure. Hintereinander gelegt werden mehrere eine Bahn mit Fransen an beiden Enden."
        : HomeIds.IsCurtain(id) ? "Hängt vor Wand oder Fenster. Rechtsklick zieht ihn auf und zu, die ganze Reihe zieht mit. Weitere darunter machen ihn länger."
        : HomeIds.IsSeat(id) ? "Rechtsklick: hinsetzen. Man sitzt nach allen Seiten."
        : HomeIds.IsRailing(id) ? "Steht an der Kante eines Blocks: dort, wohin du zielst. Bis zu vier Seiten passen in einen Block, an Treppen läuft es schräg mit."
        : HomeIds.IsShutter(id) ? "Hängt vor einem Fenster. Zwei nebeneinander werden ein Paar, mit Umschalt bleibt jeder für sich. Rechtsklick klappt alle auf oder zu, die zusammengehören."
        : HomeIds.IsFlowerBox(id) ? "Hängt an der Wand, etwa unter einem Fenster. Rechtsklick pflanzt bis zu drei Blumen, Kräuter, Pilze oder Setzlinge hinein, mit leerer Hand nimmst du sie wieder heraus."
        : null;

    private static string HangingText(HangingDef h) => $"Gewebtes Bild: {h.Shows}. {(h.Cells == 1 ? "" : $"{h.Wide} Blöcke breit, {h.High} hoch. ")}Braucht eine Wand hinter jedem Block.";

    public override bool Explains(ushort id) => HomeIds.Is(id) && HomeIds.ItemOf(id) == id || HomeShields.Is(id) || HomeIds.IsBlanket(id) || HomeIds.IsRope(id);

    public override string? Uses(ushort id) => HomeIds.IsBlanket(id) ? "Ziert ein zahmes Reittier unter dem Sattel." : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] carpets = [.. Carpets.All.Select(c => c.First)], curtains = [.. Kinds(HomeIds.Curtain, HomeIds.Cloths, 8)], cushions = [.. Kinds(HomeIds.Cushion, HomeIds.Cloths, 1)],
            poufs = [.. Kinds(HomeIds.Pouf, HomeIds.Cloths, 1)], railings = [.. Kinds(HomeIds.Railing + 1, HomeIds.RailingStuffs, 16)], shutters = [.. Kinds(HomeIds.Shutter, HomeIds.Woods, 24)],
            boxes = [.. Kinds(HomeIds.FlowerBox, HomeIds.Woods, 4)], ropes = [.. Kinds(HomeIds.Rope, HomeIds.Ropes, 1)],
            diamonds = [.. Kinds(HomeIds.Diamond, Dyes.Count, 1)], runners = [.. Kinds(HomeIds.Runner, Dyes.Count, 2)];
        yield return new LexiconPage("guide:bildteppiche", Lexicon.Craft, "Gemusterte Teppiche",
            LexiconPart.Text("Neben den einfarbigen Teppichen gibt es gewebte mit Bildern, Rautenteppiche in allen Farben und schmale Läufer. Wer darauf baut, bekommt den Teppich zurück."),
            LexiconPart.Heading("Bildteppiche"),
            LexiconPart.Text("Kleine sind einen Block groß, mittlere zwei breit, große drei mal zwei. Sie liegen in Blickrichtung. Ein großer braucht so viel freien, festen Boden, Tisch und Stuhl darfst du danach daraufstellen."),
            LexiconPart.Show(carpets),
            LexiconPart.Recipes(carpets),
            LexiconPart.Heading("Rautenteppiche und Läufer"),
            LexiconPart.Text("Rautenteppiche wachsen nach allen Seiten zusammen, Läufer der Länge nach."),
            LexiconPart.Show([.. diamonds, .. runners]),
            LexiconPart.Recipes(diamonds[0], runners[0]));
        yield return new LexiconPage("guide:vorhaenge", Lexicon.Craft, "Vorhänge, Kissen und Hocker",
            LexiconPart.Heading("Vorhänge"),
            LexiconPart.List(
                "Vor eine Wand oder ein Fenster setzen. Gleiche nebeneinander teilen sich eine Stange, gleiche darunter verlängern den Vorhang bis zum Boden.",
                "Rechtsklick zieht alles auf oder zu, was zusammenhängt. Offen rafft er sich an den beiden Enden, das Fenster dazwischen ist frei.",
                "Die Stange trägt bis zu drei Blöcke weit über eine Öffnung ohne Glas."),
            LexiconPart.Show(curtains),
            LexiconPart.Recipes(curtains[0]),
            LexiconPart.Heading("Sitzkissen und Polsterhocker"),
            LexiconPart.Text("Rechtsklick setzt dich darauf, du erholst dich dort schneller. Steht ein Tisch daneben, sitzt du zu ihm."),
            LexiconPart.Show([.. cushions, .. poufs]),
            LexiconPart.Recipes(cushions[0], poufs[0]));
        yield return new LexiconPage("guide:gelaender", Lexicon.Craft, "Geländer, Fensterläden und Blumenkästen",
            LexiconPart.Heading("Geländer"),
            LexiconPart.List(
                "Aus jedem Holz und aus Eisen. Es steht am Rand eines Blocks: Ziele dicht an die Kante, an die es soll, sonst kommt es an die hintere.",
                "Noch eines auf denselben Block gibt eine zweite Seite, so entstehen Ecken. Beim Abbauen kommen alle zurück.",
                "Auf einer Treppe läuft es an den Seiten schräg mit und schließt oben und unten an."),
            LexiconPart.Show(railings),
            LexiconPart.Recipes(railings[0], railings[HomeIds.IronRailing]),
            LexiconPart.Heading("Fensterläden"),
            LexiconPart.List(
                "Vor ein Fenster setzen. Einer allein hat zwei schmale Flügel, zwei nebeneinander werden ein Paar. Mit Umschalt bleibt jeder für sich.",
                "Rechtsklick klappt beide Flügel um, auch alle gleichen darüber und darunter. Offen liegen sie an der Wand; ist dort kein Platz, stehen sie ab."),
            LexiconPart.Show(shutters),
            LexiconPart.Recipes(shutters[0]),
            LexiconPart.Heading("Blumenkästen"),
            LexiconPart.Text("Sie hängen an der Wand, am schönsten unter einem Fenster. Rechtsklick pflanzt hinein, was auch in einen Blumentopf passt, bis zu drei Pflanzen; mit leerer Hand kommt die letzte wieder heraus."),
            LexiconPart.Show(boxes),
            LexiconPart.Recipes(boxes[0]));
        yield return new LexiconPage("guide:trageseile", Lexicon.Craft, "Trageseile",
            LexiconPart.Text("Gespannte Seile in drei Dicken, als Schmuck für Brücken, Kräne, Zelte und Dachstühle. Sie tragen nichts und halten niemanden auf."),
            LexiconPart.List(
                "Rechtsklick auf die erste Stelle, Rechtsklick auf die zweite: Das Seil hängt dazwischen, waagerecht, senkrecht oder schräg.",
                $"Es reicht höchstens {Rope.MaxLength:0} Blöcke, je angefangene {Rope.PerPiece:0} Blöcke braucht es ein Stück. Dazwischen darf kein Block stehen.",
                "Noch ein Klick auf dieselbe Stelle lässt das Seil wieder los.",
                "Rechtsklick mit einem Messer auf das Seil schneidet es ab, alle Stücke kommen zurück. Verschwindet der Block an einem Ende, fällt es herunter."),
            LexiconPart.Show(ropes),
            LexiconPart.Recipes(ropes));
        yield return new LexiconPage("guide:holzschilde", Lexicon.Craft, "Beschlagene Rundschilde",
            LexiconPart.Text("Zwischen dem einfachen Holzschild und dem aus vollem Metall: Bretter mit einem Reif und einem Buckel aus Bronze, Eisen oder Stahl. Eisen hält länger als Bronze, Stahl am längsten."),
            LexiconPart.Heading("Aus blankem Holz"),
            LexiconPart.Text("Aus jedem Holz; Eiche, Purpurherz und Ebenholz halten etwas länger, alte Bretter viel kürzer."),
            LexiconPart.Show([.. Enumerable.Range(0, HomeIds.Woods).Select(w => HomeShields.Wood(w, 0))]),
            LexiconPart.Recipes(HomeShields.Wood(0, 0), HomeShields.Wood(0, 1), HomeShields.Wood(0, 2)),
            LexiconPart.Heading("Mit Leder bespannt"),
            LexiconPart.Text("Leder fängt noch etwas mehr ab."),
            LexiconPart.Show([.. Enumerable.Range(0, HomeShields.Leathers).Select(l => HomeShields.Leather(l, 1))]),
            LexiconPart.Recipes(HomeShields.Leather(HomeShields.Leathers - 1, 1)),
            LexiconPart.Heading("Bemalt"),
            LexiconPart.Show([.. Enumerable.Range(0, HomeShields.Designs.Length).Select(d => HomeShields.Painted(d, 1))]),
            LexiconPart.Recipes([.. Enumerable.Range(0, HomeShields.Designs.Length).Select(d => HomeShields.Painted(d, 1))]),
            LexiconPart.See("guide:kampf"));
    }
}
