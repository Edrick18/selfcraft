using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: das Walzwerk.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> RollingPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string Metal(Metal m) => Items.Metals.Name(m);

        // je Programm eine Zeile; Metalle, aus denen dasselbe wird, stehen zusammen
        var programs = Rolling.Programs.Select(p =>
        {
            var all = Rolling.Recipes.Where(r => r.Program == p).ToList();
            string gives = p == RollProgram.Sheet ? "Blech desselben Metalls" : N(all[0].Output);
            return $"{Rolling.Name(p)}|{string.Join(", ", all.Select(r => Metal(r.Metal)))}|{all[0].InputCount}|{all[0].OutputCount} {gives}";
        }).Prepend("Programm|aus|Barren|gibt").ToArray();
        var heats = Rolling.SheetMetals.Append(Items.Metal.Stainless).Append(Items.Metal.Brass).Select(m => $"{Metal(m)}|{Forging.WorkableFrom(m):0} °C").Prepend("Metall|walzbar ab").ToArray();
        int anvil = Forging.For(Items.Metals.Ingot(Items.Metal.Iron)).First(r => r.Output.Id == ItemIds.IronPlate).Ingots;

        yield return new LexiconPage("guide:walzwerk", Power, "Walzwerk",
            [
                LexiconPart.Text($"Zwei Walzen drücken einen glühenden Barren flach und lang. Ein Barren gibt ein ganzes Blech, Amboss und Hammerwerk brauchen dafür {anvil}. Schienenprofil, Kesselblech und Stahlrohr gibt es nur hier."),
                LexiconPart.Recipes(Rolling.Mill),
                LexiconPart.Heading("Aufbau"),
                LexiconPart.List(
                    "Es ist zwei Blöcke hoch. Beim Setzen steht man vorn, wo die Barren hineingehen; hinten kommt das Fertige heraus.",
                    "Die Welle geht unten quer hindurch, links und rechts passt eine Achse. Liegt dort schon eine, dreht sich das Walzwerk zu ihr.",
                    $"Beim Walzen braucht es {Rolling.Demand} Kraft, eine Dampfmaschine gibt {Mechanics.SteamEnginePower}. Ein kleines Wasserrad allein treibt es nur langsam. Leer läuft es ohne Bedarf."),
                LexiconPart.Heading("Programme"),
                LexiconPart.Text("Rechtsklick mit leerer Hand oben am Handrad wählt das nächste Programm. Der rote Zeiger auf der Messingtafel zeigt, welches."),
                LexiconPart.Table(programs),
                LexiconPart.Heading("Walzen"),
                LexiconPart.List(
                    $"Das Stück läuft {RollMotion.Passes}-mal durch die Walzen, hin und zurück, und wird jedes Mal flacher. Bei voller Kraft dauert das {RollMotion.Seconds:0} Sekunden.",
                    "Nur glühende Barren gehen hinein. Nichts hält sie unterwegs warm, also muss der Weg vom Feuer kurz sein.",
                    "Rechtsklick mit dem Barren legt ihn ein. Dazu gehört die Zange in die andere Hand.",
                    "Fehlt die Kraft zu lange, wird das Stück kalt und bleibt stecken. Rechtsklick mit leerer Hand unten nimmt es heraus; es ist dann wieder ein Barren.",
                    "Das Fertige glüht noch. Kalte Bleche und Schienen rücken in der Truhe zu Stapeln zusammen."),
                LexiconPart.Table(heats),
                LexiconPart.Heading("Walzstraße"),
                LexiconPart.List(
                    "Truhe mit Barren, Greifer, Esse, Greifer, Walzwerk, dahinter Förderband und Truhe.",
                    "Der Greifer holt einen Barren erst aus der Esse, wenn er durchgeglüht ist.",
                    "Auch Band, Rutsche und Trichter legen Barren ein, von jeder Seite und von oben.",
                    "Hinten wirft es auf ein Band oder eine Rutsche, in Trichter, Truhe oder Lagerzugang. Ist dort nichts, fällt das Fertige hin; steht dort eine Wand, wartet es."),
                LexiconPart.Recipes(ItemIds.RailProfile, ItemIds.BoilerPlate, ItemIds.SteelTube),
                LexiconPart.See("guide:raeder", "guide:maschinen", "guide:foerdern", "guide:dampf", PrecisionGuide),
            ],
            [Rolling.Mill, .. RollingItems.Ids]);
    }
}
