using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Seiten über die Monster der Gegenden und über die Beute aller Monster. Zahlen kommen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> RegionalMonsterPages()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        var rows = new List<string> { "Monster|Wo und wann|Leben|Schaden|Hilft am besten" };
        rows.AddRange(NewMonsters.Defs.Select(c =>
            $"{c.Name}|{NewMonsters.HomeOf(c.Kind)}, frühestens am {RegionalMonsters.FirstDay(c.Kind) + 1}. Tag|{c.Health:0.#}|{c.Damage:0.#}|{DamageTypes.Name(DamageTypes.All.OrderBy(c.ArmorAgainst).First())}"));

        yield return new LexiconPage("guide:gegendmonster", Farm, "Monster der Gegenden",
        [
            P.Text("Sümpfe, Wüsten, Schnee, dichte Wälder, tiefe Höhlenseen und alte Bauwerke haben jeweils ein Monster, das nur dort lebt. Es kommt selten und statt eines gewöhnlichen: "
                   + $"Mehr Monster werden es dadurch nicht, und mehr als {RegionalMonsters.MostTogether} davon leben nie nah beieinander. In den ersten Nächten siehst du keines."),
            P.Text("Auch sie meiden das Licht, holen sichtbar aus und sind langsamer als du, wenn du rennst. Jedes hat eine Schwäche."),
            P.Table([.. rows]),
            P.Heading("Moorschlund"),
            P.List(
                "Er liegt im Sumpf wie eine Bülte mit Rohrkolben. Erst wenn du nahe kommst, klappt er auf, und seine Zunge zieht dich heran.",
                $"Die Zunge schießt geradeaus. Geh zur Seite, sobald er das Maul aufreißt. Triffst du ihn in diesem Augenblick, wirkt der Schlag {NewMonsters.WeakSpot:0.#}-mal so stark, und die Zunge bleibt drin."),
            P.Heading("Dünenpflug"),
            P.List(
                "Er schwimmt unter dem Sand, nur der gezackte Grat schaut heraus. Unter dir bricht er hervor und wirft dich um.",
                "Eingegraben ist er kaum zu verwunden. Stell dich auf Stein oder festen Boden: Dort muss er laufen, ist langsam und nimmt mehr Schaden. Ein Hammer sprengt seine Platten."),
            P.Heading("Firnstelzer"),
            P.List(
                "Er stakst auf vier Eisbeinen über den Schnee und sticht mit einem Vorderbein zu, hart und weit.",
                $"Kurz vor dem Stich zielt er nicht mehr nach. Weichst du dann aus, steckt sein Bein {GameServer.RimestiltStuck:0.#} Sekunden lang im Boden, und jeder Treffer wirkt {NewMonsters.WeakSpot:0.#}-mal so stark."),
            P.Heading("Borkenwicht"),
            P.List(
                "Solange du ihn ansiehst, ist er ein Baumstumpf. Drehst du dich um, kommt er näher.",
                $"Behalte ihn im Blick und geh rückwärts, oder nimm das Beil: Es wirkt gegen ihn {NewMonsters.AxeBite:0.#}-mal so stark wie sonst."),
            P.Heading("Blindkiemer"),
            P.List(
                "Er lebt an Höhlenseen in der Tiefe. Augen hat er keine, dafür hört er dich gehen und noch weiter rennen.",
                "Wer schleicht oder stillsteht, ist für ihn nicht da. Hat er dich gehört, sucht er noch kurz dort, wo das Geräusch war."),
            P.Heading("Urnenkriecher"),
            P.List(
                "In alten Bauwerken steht manche Urne, die keine ist. Kommst du ihr nahe, wachsen ihr Beine und Scheren.",
                $"Klingen gleiten am Ton ab. Nach {NewMonsters.UrnBlows} Schlägen mit Keule oder Hammer springt die Urne. Darunter ist er weich."),
            P.See("guide:monster", "guide:monsterbeute", "guide:kampf", "guide:licht", "guide:ruinen"),
        ],
        []);

        ushort[] made = [.. MonsterLoot.Kinds.Select(MonsterLoot.MadeFrom)], stuff = [.. MonsterLoot.Kinds.Select(MonsterLoot.StuffOf)];
        yield return new LexiconPage("guide:monsterbeute", Farm, "Monsterbeute",
        [
            P.Text("Jedes Monster lässt etwas fallen, das es nur von ihm gibt. Daraus baust du Hilfen für unterwegs. Beute liegt nur da, wenn du es selbst getötet hast."),
            P.Table(["Monster|Stoff|Daraus wird", .. MonsterLoot.Kinds.Select(k => $"{Creatures.Get(k).Name}|{NameOf(MonsterLoot.StuffOf(k))}|{NameOf(MonsterLoot.MadeFrom(k))}")]),
            P.Show(made),
            P.Heading("Benutzen"),
            P.List([.. made.Where(MonsterLoot.IsUsed).Select(id => $"{NameOf(id)}: {MonsterLoot.Source(id)}")]),
            P.Heading("Aufstellen"),
            P.List([.. made.Where(id => !MonsterLoot.IsUsed(id)).Select(id => $"{NameOf(id)}: {MonsterLoot.Source(id)}")]),
            P.Heading("Trophäen"),
            P.Text($"Etwa jedes {(int)(1 / MonsterLoot.TrophyChance)}. Monster hinterlässt seinen Kopf als Trophäe. Sie passt an jede Geweihhalterung und bringt nichts, außer dass man sie sieht."),
            P.See("guide:monster", "guide:gegendmonster", "guide:trophy"),
        ],
        [.. stuff.Where(id => id != ItemIds.Thorn), .. made, .. MonsterLoot.Kinds.Select(MonsterLoot.TrophyOf)]);
    }
}
