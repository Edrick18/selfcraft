using Godot;
using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.Ui;

/// <summary>Auf der Rezeptkarte steht, wenn das Rezept nur einer Klasse gehört (Regel „Klassenrezepte“).</summary>
internal sealed partial class RecipeCards
{
    private static Label? ClassNote(Recipe r)
    {
        if (ClassRecipes.TraitFor(r) is not { } trait || Lexicon.Rules is not { CharacterClasses: true, ClassExclusiveRecipes: true }) return null;
        var note = new Label { Text = $"Nur für die Klasse {CharacterClasses.First(trait).Name}", HorizontalAlignment = HorizontalAlignment.Center };
        note.AddThemeFontSizeOverride("font_size", 13);
        note.AddThemeColorOverride("font_color", UiTheme.Amber);
        return note;
    }
}
