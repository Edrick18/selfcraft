using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Classes;

/// <summary>Der Artikel „Figurenklassen“ im Lexikon.</summary>
public static class ClassPages
{
    public static IEnumerable<LexiconPage> All()
    {
        var parts = new List<LexiconPart>
        {
            LexiconPart.Text("Wer neu in eine Welt kommt, wählt eine Klasse. Sie gibt Vorteile und Nachteile und manchen eigene Rezepte; an der Figur selbst ändert sie nichts."),
            LexiconPart.List(
                "Die Wahl gilt für immer. Ein Admin kann mit /klasse neu eine neue erlauben.",
                "Solange du noch nicht gewählt hast, öffnet /klasse das Fenster wieder.",
                "Wer in einer Welt schon eine Figur hatte, bleibt Bürger.",
                "Ob es Klassen gibt und ob eigene Rezepte nur der Klasse gehören, legen die Regeln der Welt fest."),
        };
        foreach (var c in CharacterClasses.All)
        {
            parts.Add(LexiconPart.Heading(c.Name));
            parts.Add(LexiconPart.Text(c.Text));
            if (c.Traits.Length > 0)
                parts.Add(LexiconPart.Table(["Eigenschaft|Wirkung", .. c.Traits.SelectMany(t => t.Lines.Select((line, i) => $"{(i == 0 ? t.Name : "")}|{line}"))]));
        }
        parts.Add(LexiconPart.Heading("Eigene Rezepte"));
        parts.Add(LexiconPart.Recipes(ItemIds.SimpleBow, ItemIds.CompositeBow, ItemIds.StoneArrow, Thrown.ThrownItems.Sling, ItemIds.GuardBlade, ItemIds.GuardShield,
            ItemIds.SewingKit));
        yield return new LexiconPage("guide:klassen", Lexicon.Life, "Figurenklassen", [.. parts],
            [ItemIds.GuardBlade, ItemIds.GuardShield]);
    }
}
