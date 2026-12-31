using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Grabsteine, Friedhofszaun und Steinbänke (World/Graves.cs) gehören zu diesem Paket: Formen, Texte, Stapel, Lexikon. Ihre Nummern liegen außerhalb der Paketbereiche
// (Blöcke 49200–49599, Rezepte 53700–53799).
public sealed partial class MasonryPack
{
    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.GraveModel(id);

    public override IEnumerable<ushort> WholeStacks() => Graves.Items.Where(i => !Graves.IsFence(i)); // Zäune stehen schon bei den Zäunen

    /// <summary>Rezeptnummern: je Form und Gestein, dann Bänke, Pfeiler, Zäune und die einzelnen Stücke.</summary>
    internal const int GraveRecipe = 53700, GraveRecipeEnd = 53800;

    internal static IEnumerable<Recipe> GraveRecipes()
    {
        const int n = Graves.RockCount;
        Recipe Hewn(int no, ushort output, int made, string shape, int rock) =>
            new(GraveRecipe + no, new ItemStack(output, made), [.. Enumerable.Repeat(StoneWalls.Kinds[Graves.Rocks[rock]], shape.Count(c => c == '#'))], ToolKind.Hammer)
                { Shape = shape, More = [ToolKind.Chisel], Exact = true };

        // je Form eine Figur aus Steinblöcken, Hammer und Meißel daneben
        (string Shape, int Made)[] forms = [("T#T/_#_", 2), ("T#/T#/_#", 3), ("T#T/###/_#_", 4), ("T#T/###/###", 5), ("TT_/###", 3)];
        for (int r = 0; r < n; r++)
        {
            for (int f = 0; f < Graves.Forms; f++) yield return Hewn(f * n + r, Graves.Stone(r, (GraveForm)f), forms[f].Made, forms[f].Shape, r);
            yield return Hewn(50 + r, Graves.Bench(r), 2, "T_T/###/#_#", r);
            yield return Hewn(60 + r, Graves.Pillar(r), 4, "T#T/_#_/###", r);
            yield return new(GraveRecipe + 70 + r, new ItemStack(Graves.Fence(r), 2), [BlockIds.IronFence, BlockIds.IronFence, StoneWalls.Kinds[Graves.Rocks[r]]], ToolKind.Hammer)
                { Shape = "#T#/_#_", Exact = true };
        }
        yield return new(GraveRecipe + 80, new ItemStack(Graves.RustyFence, 2), [Graves.Fence(0), OverlayItems.Rust, Graves.Fence(0)]) { Shape = "###", Exact = true };
        yield return new(GraveRecipe + 81, new ItemStack(Graves.WoodCross, 1), [Recipes_.Board, Recipes_.Board, ItemIds.Rope, Recipes_.Board, Recipes_.Board]) { Shape = "_#_/###/_#_" };
        yield return new(GraveRecipe + 82, new ItemStack(Graves.IronCross, 2), [ItemIds.IronPlate, ItemIds.IronPlate, StoneWalls.Kinds[0]], ToolKind.Hammer) { Shape = "#T#/_#_", Exact = true };
        yield return new(GraveRecipe + 83, new ItemStack(Graves.Wreath, 1), [BlockIds.Fern, BlockIds.Fern, ItemIds.Stick, BlockIds.Fern, BlockIds.Fern]) { Shape = "_#_/###/_#_" };
        yield return new(GraveRecipe + 84, new ItemStack(Graves.Candle, 2), [Nails.Of(Metal.Iron), Glazing.Block, Nails.Of(Metal.Iron)], ToolKind.Hammer) { Shape = "###/_T_", Exact = true };
        yield return new(GraveRecipe + 85, new ItemStack(Graves.CandleLit, 1), [Lamps.Candle, Graves.Candle]) { Shape = "#/#", Exact = true };
        yield return new(GraveRecipe + 86, new ItemStack(Graves.Urn, 1), [StoneWalls.Kinds[0], StoneWalls.Kinds[0]], ToolKind.Hammer) { Shape = "#T/#T", More = [ToolKind.Chisel], Exact = true };
    }

    /// <summary>Die Sammelzutat „irgendein Brett“ unter einem Namen, der nicht mit <see cref="ContentPack.Recipes"/> zusammenfällt.</summary>
    private static class Recipes_
    {
        public const ushort Board = Selfcraft.Core.Items.Recipes.AnyBoard;
    }

    private static string? GraveSource(ushort id)
    {
        const string old = ". Steht auch in alten Friedhöfen";
        if (!Graves.Is(id)) return null;
        if (Graves.IsStone(id))
            return Graves.FormOf(id) switch
            {
                GraveForm.Round => "Ein Stein mit rundem Kopf, Schrifttafel und kleinem Kreuz. Mit Hammer und Meißel aus zwei Blöcken Gestein",
                GraveForm.Pointed => "Eine schmale Stele mit Giebel und Schrifttafel. Mit Hammer und Meißel aus drei Blöcken Gestein übereinander",
                GraveForm.Cross => "Ein Kreuz auf zwei Stufen, auch als Wegkreuz. Mit Hammer und Meißel aus fünf Blöcken Gestein",
                GraveForm.Ringed => "Ein Kreuz, dessen Arme ein Ring verbindet. Mit Hammer und Meißel aus sieben Blöcken Gestein",
                _ => "Eine liegende Platte mit Kreuz und Schrift, man kann darüber gehen. Mit Hammer und Meißel aus drei Blöcken Gestein",
            } + old;
        if (Graves.IsBench(id)) return "Eine Bank aus Stein ohne Lehne; mehrere nebeneinander werden eine lange. Mit Hammer und Meißel aus fünf Blöcken Gestein. Steht auch in alten Klostergärten und Friedhöfen";
        ushort item = Graves.FacingBase(id) is var first and not 0 ? first : id;
        return item switch
        {
            Graves.WoodCross => "Vier Bretter, mit einem Seil über Kreuz gebunden" + old,
            Graves.IronCross => "Ein Kreuz aus geschmiedeten Stäben mit Ranken, auf einem Steinsockel" + old,
            Graves.Wreath => "Vier Farne um einen Stock gewunden, mit Blüten besteckt. Liegt flach vor einem Stein oder auf einer Platte" + old,
            Graves.Candle => "Eine kleine Laterne, in der die Kerze heruntergebrannt ist. Mit einer neuen Kerze brennt sie wieder. Steht auch in alten Friedhöfen",
            Graves.CandleLit => "Ein Grablicht mit neuer Kerze. Es gibt ein kleines, ruhiges Licht und geht nicht aus",
            Graves.Urn => "Ein steinernes Gefäß mit Deckel, nur zur Zierde. Mit Hammer und Meißel aus zwei Blöcken Stein. Steht auch in alten Friedhöfen und auf Brücken",
            _ => null,
        };
    }

    private static LexiconPage GravePage() => new("guide:friedhof", Lexicon.Craft, "Grabsteine und Friedhofszaun",
    [
        LexiconPart.Text("In alten Friedhöfen stehen Grabsteine, Kreuze und Zäune aus dem Gestein der Gegend. Du kannst sie mitnehmen oder selbst machen, aus zehn Gesteinen: "
            + "Hammer und Meißel ins Raster, dazu die Blöcke in der Form, die der Stein bekommen soll."),
        LexiconPart.Heading("Steine und Kreuze"),
        LexiconPart.Recipes([.. Enumerable.Range(0, Graves.Forms).Select(f => Graves.Stone(0, (GraveForm)f)), Graves.WoodCross, Graves.IronCross]),
        LexiconPart.Show([.. Enumerable.Range(0, Graves.RockCount).Select(r => Graves.Stone(r, GraveForm.Round))]),
        LexiconPart.Text("Alle drehen ihre Schriftseite zu dir, wenn du sie setzt. Über eine Grabplatte kann man gehen."),
        LexiconPart.Heading("Zaun und Pfeiler"),
        LexiconPart.List(
            "Der Friedhofszaun hat einen niedrigen Steinsockel und darauf Eisenstäbe. Er hält Mensch und Tier auf wie jeder Zaun.",
            "Der Zaunpfeiler steht an Ecken und neben dem Tor; Zäune aller Art schließen an ihn an.",
            "Dazu passt das Eisentor."),
        LexiconPart.Recipes(Graves.Fence(0), Graves.Pillar(0), Graves.RustyFence, BlockIds.IronGate),
        LexiconPart.Heading("Bank, Urne, Licht und Kranz"),
        LexiconPart.Recipes(Graves.Bench(0), Graves.Urn, Graves.Candle, Graves.CandleLit, Graves.Wreath),
        LexiconPart.See("guide:mauerwerk", "guide:ruinen", "guide:bauen"),
    ], [.. Graves.Items]);
}
