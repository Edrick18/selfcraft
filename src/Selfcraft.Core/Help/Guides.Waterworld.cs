using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: „Leben im Wasser“. Alle Tabellen aus <see cref="Waterlife.Places"/>, <see cref="WaterCreatures.Homes"/> und <see cref="WaterlifeItems"/>.</summary>
public static partial class Lexicon
{
    private static readonly (WaterHabitat Water, string Name)[] HabitatNames =
        [(WaterHabitat.Lake, "See"), (WaterHabitat.River, "Fluss"), (WaterHabitat.CoolSea, "kühles Meer"), (WaterHabitat.WarmSea, "warmes Meer")];

    private static string HabitatText(WaterHabitat water) => string.Join(", ", HabitatNames.Where(h => water.HasFlag(h.Water)).Select(h => h.Name));

    private static string DepthText(int from, int to) => to == 0 ? $"ab {from}" : from == to ? $"{from}" : $"{from} bis {to}";

    private static string WaterlifeName(ushort block) => block == BlockIds.Coral0 ? "Korallen" : block == BlockIds.ReefRock ? "Korallenfels" : BlockRegistry.Get(block).Name;

    private static IEnumerable<LexiconPage> WaterworldPages()
    {
        yield return new LexiconPage("guide:wasserwelt", World, "Leben im Wasser",
            [
                LexiconPart.Text("Unter der Fläche wächst und lebt überall etwas, in jedem Gewässer etwas anderes: Kräuter im See, lange Gräser in der Strömung, Tangwälder im kühlen und bunte Riffe im warmen Meer. Auch die dunkle Tiefe ist nicht leer."),
                LexiconPart.Heading("Was am Grund wächst und sitzt"),
                LexiconPart.Table([
                    "Was|Gewässer|Wassertiefe in Blöcken",
                    .. Waterlife.Places.Select(p => $"{WaterlifeName(p.Block)}|{HabitatText(p.Water)}|{DepthText(p.Shallowest, p.Deepest)}")]),
                LexiconPart.List(
                    "Du schwimmst durch die Pflanzen hindurch, Boote und Fische auch. Pflückst du eine, bleibt Wasser zurück.",
                    "Hohes Laichkraut, Hornblatt und Tang wachsen mehrere Blöcke hoch. Schneidest du unten, treibt alles darüber ab.",
                    "Alles lässt sich wieder ins Wasser setzen, auf festen Grund. In der Strömung halten sich nur die Pflanzen aus dem Fluss.",
                    "Halme im Fluss legen sich mit der Strömung. So siehst du, wohin das Wasser zieht.",
                    "Krustenkorallen, Weichkorallen, Seepocken und Algenrasen haften auch an Wänden und unter Überhängen.",
                    "Teichrose, Krebsschere, Wasserlinsen und Treibtang liegen auf dem Wasser. Setzt du sie im Wasser ab, steigen sie an die Fläche."),
                LexiconPart.Heading("Riffe, Tangwälder und die Tiefe"),
                LexiconPart.List(
                    "Riffe stehen im warmen Meer. Ihr Fels ist bunt bewachsen, dazwischen liegen Gassen aus Sand, Bögen und kleine Höhlen. Der Korallenfels lässt sich abbauen und verbauen.",
                    "Im kühlen Meer wächst Tang bis unter die Fläche und breitet dort sein Blätterdach aus. Auf den Klippen dazwischen sitzen Seepocken, Rotalgen und Weichkorallen.",
                    "Weit draußen treiben Teppiche aus Treibtang. Unter ihnen ist das Meer meist tief.",
                    "In der Tiefe stehen Seefedern, Glasschwämme und weiße Kaltwasserkorallen.",
                    "Siehst du unten ein schwaches Leuchten, ist es ein warmer Schlot mit Röhrenwürmern. Seine gelben Krusten geben Schwefel."),
                LexiconPart.Heading("Tiere"),
                LexiconPart.Table([
                    "Tier|Gewässer|Jahresmittel|Was es gibt",
                    .. WaterCreatures.Homes.Select(h => $"{Creatures.Get(h.Kind).Name}|{HabitatText(h.Water)}|{h.MinTemp:0} bis {h.MaxTemp:0} °C|"
                        + string.Join(", ", Creatures.Get(h.Kind).Drops.Select(d => $"{d.Avg:0.#} {ItemRegistry.Get(d.Item).Name}")))]),
                LexiconPart.List(
                    "Flusskrebse sitzen am Tag meist still am Grund und sind nachts unterwegs. Kommst du näher, schießen sie rückwärts davon.",
                    "Strandkrabben laufen seitwärts, im flachen Wasser und über den Strand.",
                    $"Frösche sitzen am Ufer und springen ins Wasser, wenn du kommst. Am Abend und in der Nacht quaken sie, unter {WaterCreatures.FrogAwake:0} °C sieht und hört man keine.",
                    "Enten schwimmen zu mehreren auf Seen und ruhigen Flüssen. Der Erpel hat einen dunkelgrünen Kopf. Eine erlegte Ente nimmst du mit dem Messer aus.",
                    "Quallen treiben im Meer. Sie tun dir nichts, aber ihre Fäden nesseln, wenn du hineinschwimmst.",
                    "Schleichst du, kommst du allen näher."),
                LexiconPart.Heading("Große Tiere und Vögel"),
                LexiconPart.List(
                    "Delfine ziehen zu mehreren durch das tiefe Meer, springen und holen an der Fläche Luft. Fährst du mit dem Boot, kommen sie herbei und schwimmen neben dem Bug her. Wer im Wasser ist, wird neugierig umrundet.",
                    "Robben liegen an kühlen Stränden. Kommst du näher, robben sie ins Wasser und jagen dort Fische; später liegen sie wieder an ihrem Platz.",
                    "Meeresschildkröten weiden im Seegras warmer Meere und kommen zum Atmen hoch. Ihr Panzer hält Klingen und Spitzen ab, ein Hammer bricht ihn.",
                    "Rochen gleiten dicht über den Sand und legen sich zwischendurch flach hinein.",
                    "Kraken sitzen am Tag meist still am Grund. Kommst du zu nahe, stoßen sie Tinte aus und schießen rückwärts davon.",
                    $"Riffhaie sind friedlich. Greifst du einen an, beißt er eine Weile zurück ({Creatures.Get(EntityKind.ReefShark).Damage:0} Schaden).",
                    "Wale leben weit draußen über tiefem Wasser und sind selten. Sie tauchen lange, kommen dann hoch und blasen: Die Fontäne siehst du von weitem.",
                    "Möwen kreisen über der Küste, stoßen nach Fischen und ruhen auf den Wellen oder am Strand. Wo sie hinabstoßen, stehen Fische flach.",
                    "Der Reiher steht still am Seeufer und lauert auf Fische. Kommst du näher, fliegt er an ein anderes Ufer."),
                LexiconPart.Heading("Was man davon hat"),
                LexiconPart.List(
                    $"Krebse, Muschelfleisch und Froschschenkel brätst du an der Feuerstelle oder auf dem Herd. Ein gekochter Krebs sättigt {WaterlifeItems.CookedCrabSatiety:0}, eine Portion Muschelfleisch {WaterlifeItems.CookedMusselSatiety:0}.",
                    $"Tang und Zuckertang trocknen auf dem Trockengestell in {WaterlifeItems.KelpDryHours:0} Spielstunden und halten sich dann lange.",
                    $"Frischer Tang, Blasentang, Zuckertang, Riementang und Treibtang düngen den Acker mit Kalium ({WaterlifeItems.KelpPotassium:0}) und etwas Stickstoff ({WaterlifeItems.KelpNitrogen:0}). Wasserlinsen und Krebsschere bringen Stickstoff ({WaterlifeItems.PondNitrogen:0}).",
                    "Leere Muschelschalen, Schneckenhäuser und Seepocken geben Kalk, eine Riesenmuschel dazu viel Muschelfleisch.",
                    "Rohe Krebse, Muschelfleisch, Froschschenkel und Quallen taugen als Köder.",
                    "Reuse und Schleppnetz fangen Krebse mit, wo welche leben."),
                LexiconPart.See("guide:gewaesser", "guide:fluesse", "guide:fische", "guide:angeln", "guide:boote", "guide:feuerstelle", "guide:ackerbau"),
            ],
            [.. Waterlife.Kinds.Select(k => k.First), .. WaterlifeItems.Ids]);
    }
}
