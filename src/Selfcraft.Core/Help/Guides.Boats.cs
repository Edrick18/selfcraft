using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: „Boote“ mit Setzen, Bauen, Fahren, Segeln, Laderaum und allen Booten. Zahlen und Werkstoffe aus <see cref="Boats"/>.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> BoatsPages()
    {
        yield return new LexiconPage("guide:boote", Storage, "Boote",
            [
                LexiconPart.Text("Mit einem Boot kommst du rasch über Seen, Flüsse und das Meer, auch zu mehreren und mit Ladung. Auf stillem Wasser und am Ufer bleibt es liegen, mitten im Fluss treibt es ab."),
                LexiconPart.Heading("Ins Wasser setzen"),
                LexiconPart.List(
                    "Floß oder Kiel in die Hand nehmen, auf die Wasserfläche blicken und rechts klicken. Der Rumpf braucht ringsum freies Wasser, sonst ist dort kein Platz.",
                    "Das Floß ist sofort fertig. Bei allen anderen Booten liegt erst der Kiel im Wasser, und du baust daran weiter."),
                LexiconPart.Heading("Bauen"),
                LexiconPart.List(
                    "Mit dem Werkstoff, der als Nächstes an der Reihe ist, rechts auf den Rumpf klicken. Jeder Klick bringt so viele Stücke an, wie der Schritt noch braucht und du in der Hand hast.",
                    "Holzarten darfst du mischen. Fahren kannst du erst, wenn alles daran ist."),
                LexiconPart.Table([
                    "Boot|der Reihe nach",
                    .. Boats.All.Where(b => b.Steps.Length > 0).Select(b => $"{b.Name}|{string.Join(", ", b.Steps.Select(s => $"{s.Count} × {PartName(s.Item)}"))}")]),
                LexiconPart.Heading("Einsteigen und aussteigen"),
                LexiconPart.List(
                    "Rechtsklick auf ein fertiges Boot: einsteigen. Wer zuerst kommt, sitzt am Steuer, die anderen fahren mit und haben die Hände frei.",
                    "Umschalt: aussteigen, ans Ufer, wenn eines nahe ist, sonst neben dem Boot ins Wasser.",
                    "C: auf den nächsten freien Platz wechseln, zum Beispiel ans Steuer."),
                LexiconPart.Heading("Paddeln und rudern"),
                LexiconPart.List(
                    "W und S fahren vor und zurück, A und D drehen. Umschauen kannst du dich dabei frei.",
                    "Das Floß braucht ein Paddel in der Hand oder in der Nebenhand. Ohne Paddel treibt es nur.",
                    "Strg halten: kräftig rudern. Das ist schneller, macht aber auch schneller hungrig.",
                    "Ein Boot gleitet aus. Nimm vor dem Ufer rechtzeitig die Fahrt heraus oder halte S.",
                    "Boote mit einem Ruder am Heck drehen nur gut, solange sie Fahrt haben.",
                    "Unter einer niedrigen Brücke ziehst du den Kopf ein. Wo der Rumpf nicht durchpasst, geht es nicht weiter."),
                LexiconPart.Heading("Segeln"),
                LexiconPart.List(
                    "Leertaste: Segel setzen oder einholen. Mit gesetztem Segel zieht der Wind, ohne dass du etwas drückst, und du lenkst nur noch mit A und D.",
                    "Woher der Wind kommt, siehst du am Gras, am Laub und an den Wolken: Sie ziehen mit ihm. Er dreht im Lauf des Tages, wird stärker und schwächer. Bei Regen weht er kräftiger.",
                    "Am schnellsten bist du, wenn er von der Seite oder schräg von hinten kommt.",
                    "Gegen den Wind schlägt das Tuch nur und zieht nicht. Willst du dorthin, fahr im Zickzack oder hol das Segel ein.",
                    "Bei Flaute und mit eingeholtem Segel bewegst du das Boot mit W und S langsam von Hand.",
                    "Am Mast ist Platz für eine Laterne, groß oder klein: mit der Laterne in der Hand Rechtsklick auf das fertige Segelboot. Eine andere tauscht man genauso, beim Zerlegen kommt sie zurück."),
                LexiconPart.Heading("Laderaum"),
                LexiconPart.List(
                    $"R im Sitzen oder Umschalt+Rechtsklick auf das Boot öffnet den Laderaum. {ListNames(Boats.All.Where(b => b.Storage == 0))} haben keinen.",
                    "Was darin liegt, bleibt beim Boot, auch wenn du das Spiel verlässt."),
                .. BoatEngineParts(),
                .. HoverParts(), // Content/Late
                .. BoatNetParts(),
                .. SounderParts(),
                LexiconPart.Heading("Alle Boote"),
                LexiconPart.Table([
                    "Boot|Zeit|Plätze|Laderaum|Blöcke je Sekunde",
                    .. Boats.All.Select(b => $"{b.Name}|{EpochName(b.Epoch)}|{b.SeatsAtFirst}|{(b.Storage == 0 ? "–" : $"{b.Storage} Felder")}|{b.Speed:0.#}")]),
                LexiconPart.List([.. Boats.All.Select(b => $"{b.Name}: {Purpose(b.Kind)}")]),
                LexiconPart.Text($"Zum Vergleich: Rennend schaffst du {PlayerBody.SprintSpeed * Server.WorldRules.WalkPace(Rules):0.#} Blöcke je Sekunde."),
                LexiconPart.Heading("Winter"),
                LexiconPart.List(
                    "Um ein Boot bleibt immer etwas Wasser offen, es friert nicht ein.",
                    "Durch Eis fährt nur das Dampfboot. Mit jedem anderen hackst du dir eine Rinne oder wartest auf den Frühling."),
                .. BoatIceParts(),
                LexiconPart.Heading("Wieder mitnehmen"),
                LexiconPart.List(
                    "Floß, Schlauchboot und nackter Kiel: Ein Linksklick hebt sie auf.",
                    $"Alles, woran schon gebaut ist, zerlegst du mit einer Säge (Handsäge, {ItemRegistry.Get(ItemIds.CrankSaw).Name} oder {ItemRegistry.Get(ItemIds.Chainsaw).Name}) und einem Linksklick. Du bekommst den Kiel und jedes Teil zurück.",
                    "Es darf niemand darin sitzen, der Laderaum und alle Truhen müssen leer sein, und kein Tier darf mehr angebunden sein."),
                .. Makeable([.. BoatItems.Ids, Content.LateIds.RubberBoat, Content.LateIds.Hovercraft, .. Harbor.Kinds.Select(k => k.First), .. HarborItems.Ids]),
                LexiconPart.See("guide:bootsausbau", "guide:angeln", "guide:karren", "guide:gewaesser", "guide:fluesse", "guide:wetter", "guide:mehrspieler"),
            ],
            [.. BoatItems.Ids, Content.LateIds.RubberBoat, Content.LateIds.Hovercraft, .. Harbor.Kinds.Select(k => k.First), .. HarborItems.Ids]);
    }

    /// <summary>Wofür dieses Boot gut ist, in einem Satz.</summary>
    private static string Purpose(BoatKind kind) => kind switch
    {
        BoatKind.Raft => "der einfachste Weg über einen Fluss. Langsam, aber gleich fertig und überall zusammengepackt.",
        BoatKind.RowBoat => "wendig und flott, für zwei. Gut für schmale Flüsse und kleine Seen.",
        BoatKind.Barge => "trägt am meisten. Schwerfällig und breit, für Baustoffe und Erz.",
        BoatKind.SailBoat => "schnell über weites Wasser, ohne dass es hungrig macht. Braucht Wind und Platz zum Wenden.",
        BoatKind.Trawler => "zieht ein Schleppnetz hinter sich her und fängt in Fahrt. Mehr Laderaum als das Segelboot, dafür etwas langsamer.",
        BoatKind.Steamer => "fährt unabhängig vom Wind, solange jemand heizt, und nimmt fünf Leute und viel Ladung mit. Auf schmalen Flüssen ist es zu groß.",
        BoatKind.Electric => "schnell und wendig, für vier. Es ist so leise, dass die Fische nicht vor ihm fliehen, also das Boot für Angler. Braucht eine Ladesäule.",
        BoatKind.Foil => "das schnellste. In voller Fahrt hebt es sich aus dem Wasser; es braucht viel Platz zum Wenden und eine Ladesäule.",
        BoatKind.Rubber => "passt zusammengepackt in ein Feld und ist fertig, sobald es im Wasser liegt. Die Riemen sind dran, ein Linksklick packt es wieder ein.",
        BoatKind.Hover => "schwebt über Wasser, Eis, Sand und Wiese und kommt über Stufen von einem Block. Dafür rutscht es in der Kurve und braucht auch im Stand Strom.",
        _ => "",
    };

    private static string PartName(ushort item) =>
        item == Recipes.AnyBoard ? "Brett" : item == Recipes.AnyLog ? "Stamm" : item == Recipes.AnyGear ? "Zahnrad" : ItemRegistry.Get(item).Name;

    private static string ListNames(IEnumerable<BoatDef> boats) => string.Join(" und ", boats.Select(b => b.Name));

    /// <summary>Rezeptkarten für alles davon, was sich im Raster herstellen lässt; nichts, wenn es keines gibt.</summary>
    private static IEnumerable<LexiconPart> Makeable(ushort[] items)
    {
        ushort[] made = [.. items.Where(i => ItemCatalog.RecipesFor(i).Any())];
        return made.Length == 0 ? [] : [LexiconPart.Heading("Herstellen"), LexiconPart.Recipes(made)];
    }
}
