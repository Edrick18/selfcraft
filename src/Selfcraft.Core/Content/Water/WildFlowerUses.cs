using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wozu die Wildblumen gut sind (nach Vintage Story): Schachtelhalm zum Umschlag, Färberwaid und Maiglöckchen zum Färben. Dazu Lexikon und Texte.</summary>
internal static class WildFlowerUses
{
    /// <summary>So viele Schachtelhalme und Schilfhalme geben so viele Umschläge.</summary>
    public const int HorsetailPerBundle = 4, ReedPerBundle = 2, Poultices = 2;

    public static IEnumerable<Recipe> Recipes(int first) =>
    [
        new(first, new ItemStack(ItemIds.Poultice, Poultices), [.. Enumerable.Repeat(WildFlowers.Horsetail, HorsetailPerBundle), .. Enumerable.Repeat(ItemIds.ReedStalk, ReedPerBundle)]),
        new(first + 1, new ItemStack(ItemIds.DyeOf(Dye.Blue), DyeItems.PerPigment), [WildFlowers.Woad, WildFlowers.Woad, Items.Recipes.AnyClay]),
        new(first + 2, new ItemStack(ItemIds.DyeOf(Dye.Green), DyeItems.PerPigment), [WildFlowers.LilyOfTheValley, WildFlowers.LilyOfTheValley, Items.Recipes.AnyClay]),
    ];

    public static string? Source(ushort id) => WildFlowers.Of(id) is not { } f ? null
        : $"Wächst wild {f.Where}. {f.Look}" + (f.Drops ? " Abgebaut gibt sie sich selbst; man kann sie wieder einpflanzen oder in Topf und Schale stellen." : "");

    public static string? Use(ushort id) => id switch
    {
        WildFlowers.Horsetail => $"Im Raster {HorsetailPerBundle} Schachtelhalme und {ReedPerBundle} Schilfhalme: {Poultices} Kräuterumschläge",
        WildFlowers.Woad => $"Im Raster zwei mit Ton: {DyeItems.PerPigment} Schälchen blaue Farbe",
        WildFlowers.LilyOfTheValley => $"Im Raster zwei mit Ton: {DyeItems.PerPigment} Schälchen grüne Farbe",
        _ when WildFlowers.Of(id) is { Bees: true } => "Bienen sammeln daran wie an jeder Blume",
        _ => null,
    };

    public static LexiconPage Page(int firstRecipe) => new("guide:wildblumen", Lexicon.Farm, "Wildblumen",
        LexiconPart.Text("Auf Wiesen, in Wäldern und im Gebirge stehen Blumen in Flecken einer Art. Jede hat ihr Klima: Wer eine sucht, muss dorthin, wo es so warm, "
            + "so nass und so bewaldet ist, wie sie es mag."),
        LexiconPart.Table(["Blume|Wächst", .. WildFlowers.All.Select(f => $"{f.Name}|{f.Where}")]),
        LexiconPart.List("Schachtelhalm bindet man mit Schilf zum Kräuterumschlag, Färberwaid färbt blau, Maiglöckchen färben grün.",
            "Geisterpfeifen zerfallen beim Abpflücken und geben nichts.",
            "Alle anderen kann man wieder einpflanzen und in Töpfe stellen; Bienen sammeln an ihnen, außer an Schachtelhalm und Straußgras."),
        LexiconPart.Uses(WildFlowers.Horsetail, WildFlowers.Woad, WildFlowers.LilyOfTheValley),
        LexiconPart.Show([.. WildFlowers.All.Select(f => f.Id)]));
}
