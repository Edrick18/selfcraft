using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Gleise, Loren und die Grubenlok.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> RailPages()
    {
        yield return new LexiconPage("guide:lorenbahn", Storage, "Lorenbahn",
            [
                LexiconPart.Text("Auf Gleisen rollen Loren mit Erz und Kohle aus der Grube nach Hause. Die Schienen kommen aus dem Walzwerk, die Schwellen aus Brettern oder Stöcken."),
                LexiconPart.Heading("Gleise legen"),
                LexiconPart.List(
                    "Ein Gleis braucht festen Boden. Es richtet sich nach seinen Nachbarn und wird gerade, ein Bogen oder eine Steigung. Ein Nachbar mit einem freien Ende dreht sich mit.",
                    "Allein liegt es in Blickrichtung.",
                    "Mit Gleisen in der Hand auf ein liegendes klicken: Das nächste kommt an sein freies Ende. Halte die Taste, und die Strecke wächst weiter, auch Stufen hinauf und hinunter.",
                    "Mit Umschalt und Rechtsklick setzt du ein Gleis daneben, ohne die Strecke zu verlängern."),
                LexiconPart.Heading("Steigung"),
                LexiconPart.Text("Liegt das nächste Gleis einen Block höher, führt eine Steigung hinauf. Für zwei Blöcke Höhe brauchst du zwei Steigungen hintereinander. Ein Bogen kann nicht steigen."),
                LexiconPart.Heading("Weiche"),
                LexiconPart.List(
                    "Die Spitze zeigt zu dir, der Abzweig zu der Seite, auf der schon ein Gleis liegt oder auf die du zielst.",
                    "Rechtsklick auf den Hebel stellt sie um. Die Laterne zeigt zur Spitze Weiß, wenn es geradeaus geht, und Rot auf Abzweig.",
                    "Wer vom Abzweig oder von hinten kommt, fährt immer zur Spitze durch."),
                LexiconPart.Heading("Haltegleis und Prellbock"),
                LexiconPart.List(
                    "Am Haltegleis mit der Tafel halten Züge zum Laden und Entladen.",
                    "Der Prellbock beendet eine Strecke. Er ist fest, Fahrzeuge stoßen an seinen Balken."),
                LexiconPart.Recipes(Rails.Rail, Rails.Switch, Rails.Halt, Rails.Buffer),
                .. WagonParts(), // Guides.Wagons.cs
            ],
            [Rails.Rail, Rails.Switch, Rails.Halt, Rails.Buffer, ItemIds.RailProfile, .. WagonItems.Ids]);
    }
}
