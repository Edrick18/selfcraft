using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Herdbook;

/// <summary>
/// Die Rasse am Stapel: Eier und Felle tragen in <see cref="ItemStack.Hue"/>, von welcher Rasse sie sind. 0 heißt wie immer: Ei vom Landhuhn, gewöhnliches Fell.
/// Beim Ei ist die Zahl die Rasse des Huhns, beim Fell der Platz in <see cref="Coats"/> plus eins. Für Rezepte zählt nur die Kennung, jedes Fell taugt wie jedes andere.
/// </summary>
public static class BreedMarks
{
    /// <summary>Die Rassen mit eigenem Fell. Nur hinten anfügen, die Plätze stehen in Spielständen.</summary>
    public static readonly (EntityKind Kind, byte Breed)[] Coats =
    [
        (EntityKind.Raccoon, Breeds.CrabEater), (EntityKind.Raccoon, Breeds.Cozumel), (EntityKind.Hyena, Breeds.Striped), (EntityKind.Hyena, Breeds.BrownHyena),
        (EntityKind.Gazelle, Breeds.Dorcas), (EntityKind.Gazelle, Breeds.Dama), (EntityKind.Wapiti, Breeds.Roosevelt), (EntityKind.Wapiti, Breeds.Tule),
        (EntityKind.Sheep, Breeds.Merino), (EntityKind.Sheep, Breeds.HeathSheep), (EntityKind.Sheep, Breeds.Karakul), (EntityKind.Sheep, Breeds.FoxSheep),
    ];

    /// <summary>Hühnerrassen mit eigener Eierfarbe: alle nach dem Landhuhn.</summary>
    public const int EggKinds = Breeds.Araucana;

    public static bool IsHide(ushort id) => id is ItemIds.Hide or Chemistry.ChemistryItems.SaltedHide or Chemistry.ChemistryItems.OiledHide or Chemistry.ChemistryItems.Pelt;

    public static bool IsEgg(ushort id) => id is ItemIds.Egg or ItemIds.FertileEgg;

    /// <summary>Kann dieses Ding eine Rasse tragen?</summary>
    public static bool Carries(ushort id) => IsEgg(id) || IsHide(id);

    public static byte CoatOf(EntityKind kind, byte breed) => (byte)(System.Array.IndexOf(Coats, (kind, breed)) + 1);

    /// <summary>Das Ding von einem Tier dieser Rasse.</summary>
    public static ItemStack From(ItemStack s, EntityKind kind, byte breed) =>
        IsHide(s.Id) ? s with { Hue = CoatOf(kind, breed) } : IsEgg(s.Id) && kind == EntityKind.Chicken ? s with { Hue = breed } : s;

    /// <summary>Von welcher Rasse ein Ei oder Fell ist; null, wenn man es ihm nicht ansieht.</summary>
    public static (EntityKind Kind, byte Breed)? Of(ItemStack s) =>
        s.Hue == 0 ? null : IsEgg(s.Id) ? s.Hue <= EggKinds ? (EntityKind.Chicken, s.Hue) : null : IsHide(s.Id) && s.Hue <= Coats.Length ? Coats[s.Hue - 1] : null;

    /// <summary>„Rohfell (Streifenhyäne)“, „Trophäe (Merinowidder)“; steht schon etwas in Klammern, kommt die Rasse davor.</summary>
    public static string Named(ItemStack s, string name)
    {
        if (Wool.Fleece.GradeName(Wool.Fleece.GradeOf(s)) is { Length: > 0 } grade) return $"{name} ({grade})";
        if ((Of(s) is { } from ? Breeds.Of(from.Kind, from.Breed)!.Name : Trophies.Of(s) is { } t ? Breeds.Name(t.Kind, t.Breed, t.Variant) : null) is not { } breed) return name;
        int at = name.IndexOf(" (", System.StringComparison.Ordinal);
        return at < 0 ? $"{name} ({breed})" : $"{name[..(at + 2)]}{breed}, {name[(at + 2)..]}";
    }

    /// <summary>Was aus einem Fell wird, bleibt ein Fell dieser Rasse.</summary>
    public static ItemStack Like(ItemStack source, ItemStack result) => IsHide(source.Id) && IsHide(result.Id) ? result with { Hue = source.Hue } : result;

    /// <summary>Im Raster gesalzen oder gefettet: Die Rasse bleibt.</summary>
    public static ItemStack Crafted(ItemStack output, ReadOnlySpan<ItemStack> grid)
    {
        if (!IsHide(output.Id)) return output;
        foreach (var s in grid)
            if (!s.IsEmpty && IsHide(s.Id)) return Like(s, output);
        return output;
    }
}
