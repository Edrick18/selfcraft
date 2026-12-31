using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Riding;

/// <summary>
/// Das Zaumzeug mit Kandare (Vintage Story: bridle mit curb bit), für lange Ritte: einmal vorwärts, und das Tier läuft weiter, bis man bremst. Es liegt im
/// selben Feld wie das gewöhnliche Zaumzeug. Kennungen aus dem Bereich „Winter“ (docs/BEREICHE.md): Gegenstände 29610–29649, Rezepte 54000–54099.
/// </summary>
public static class Curbs
{
    public const ushort FirstItem = 29610, EndItem = 29650;
    public const int FirstRecipe = 54000;

    public const ushort Bridle = FirstItem;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Zaumzeug jeder Art: ohne eines davon kein Reiten.</summary>
    public static bool IsBridle(ushort id) => id == Bridle || id == Tacks.Bridle;

    public static IEnumerable<ItemDef> Defs() => [new(Bridle, "curb_bridle", "Zaumzeug mit Kandare", ContentPacks.Of(ContentId.Riding).FirstTile + TrapTextures.Count + Tacks.Icon + 2)];

    /// <summary>Sieben Leder und zwei Sätze Nägel wie beim Zaumzeug, die Nägel aber oben statt unten (Vintage Story).</summary>
    public static IEnumerable<Recipe> Recipes()
    {
        ushort l = ItemIds.Leather, n = Items.Recipes.AnyNails;
        yield return new Recipe(FirstRecipe, new ItemStack(Bridle, 1), [l, n, l, l, l, l, l, l]) { Shape = "###/#_#/###", Amounts = [1, 2, 1, 1, 1, 1, 1, 1] };
    }

    public static IReadOnlyList<ModelBox> Form(int tiles)
    {
        int leather = tiles + Tacks.Leather, dark = tiles + Tacks.Dark, iron = tiles + Tacks.Iron, bronze = tiles + Tacks.Bronze;
        ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile);
        return
        [
            B(3, 11.5f, 7, 13, 12.7f, 8.4f, dark),                                                              // Stirnriemen
            B(3, 6, 7, 4.2f, 12.7f, 8.4f, dark), B(11.8f, 6, 7, 13, 12.7f, 8.4f, dark),                         // Backenstücke
            B(4.2f, 6, 7, 11.8f, 7.2f, 8.4f, leather),                                                          // Nasenriemen
            B(6.5f, 12.7f, 7.2f, 9.5f, 14.4f, 8.2f, dark),
            B(4.2f, 4, 7.3f, 11.8f, 4.8f, 8.1f, iron), B(6.8f, 4.8f, 7.3f, 9.2f, 5.6f, 8.1f, iron),             // Gebiss mit Zungenfreiheit
            B(2.6f, 0.6f, 6.6f, 3.8f, 6.4f, 7.4f, bronze), B(12.2f, 0.6f, 6.6f, 13.4f, 6.4f, 7.4f, bronze),     // die langen Anzüge
            B(1.6f, 0, 6.4f, 4, 1.2f, 7.6f, bronze), B(12, 0, 6.4f, 14.4f, 1.2f, 7.6f, bronze),
            B(4, 1.8f, 6.8f, 12, 2.6f, 7.4f, iron),                                                             // Kinnkette
        ];
    }
}

/// <summary>
/// Was die Kandare aus den Tasten macht: Einmal vorwärts, und es trabt von selbst weiter; ein Druck auf den Galopp lässt es galoppieren, der nächste wieder
/// traben. Rückwärts bremst bis zum Stand; rückwärts geht es erst, wenn man die Taste danach noch einmal drückt.
/// </summary>
public sealed class CurbRein
{
    private bool _fastDown, _braked;

    /// <summary>Läuft es von selbst, und galoppiert es dabei?</summary>
    public bool Going { get; private set; }
    public bool Fast { get; private set; }

    public void Drop() => (Going, Fast, _braked) = (false, false, false);

    public MountInput Steer(MountInput keys)
    {
        bool fastPressed = keys.Fast && !_fastDown;
        _fastDown = keys.Fast;
        if (keys.Forward < 0)
        {
            if (Going) (Going, Fast, _braked) = (false, false, true);
            return _braked ? keys with { Forward = 0, Fast = false } : keys;
        }
        _braked = false;
        if (keys.Forward > 0 && !Going) (Going, Fast) = (true, keys.Fast);
        else if (Going && fastPressed) Fast = !Fast;
        return Going ? keys with { Forward = 1, Fast = Fast } : keys;
    }
}
