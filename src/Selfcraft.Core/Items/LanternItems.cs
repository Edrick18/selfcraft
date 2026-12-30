using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rezepte der Laternen (<see cref="Lanterns"/>) wie in Vintage Story: ein Blech, acht Nägel und Bänder, vier Glasscheiben oder klarer Quarz und eine Kerze,
/// mit einem zweiten Blech darunter gleich ausgelegt. Rezeptnummern 43024–43125; die Eisenlaterne ohne Futter steht bei den Lampen.
/// Die kleinen (43130–43233) brauchen zwei Scheiben statt vier und keine Nägel.
/// </summary>
public static class LanternItems
{
    public const int First = 43024, SmallFirst = 43130;

    internal static IEnumerable<Recipe> Recipes()
    {
        int id = First;
        ushort candle = Lamps.ByKey("candle").First;
        foreach (var kind in Lanterns.Kinds)
        {
            var metal = kind.Metal!.Value;
            var (sheet, sheets) = Lanterns.Sheet(metal);
            ushort nails = Nails.NailMetals.Contains(metal) ? Nails.Of(metal) : Content.ProtectionItems.NailMetals.Contains(metal) ? Content.ProtectionItems.NailsOf(metal) : Items.Recipes.AnyNails;
            foreach (ushort clear in new[] { Glazing.Pane, ItemIds.Quartz })
            {
                var output = new ItemStack(kind.First, 1);
                if (kind.Lining == Lining.None)
                {
                    yield return new Recipe(id++, output, [clear, candle, clear, nails, sheet, nails]) { Shape = "###/###", Amounts = [2, 1, 2, 4, sheets, 4] };
                    continue;
                }
                var (inside, count) = Lanterns.Sheet(Lanterns.MetalOf(kind.Lining));
                yield return new Recipe(id++, output, [clear, candle, clear, nails, sheet, nails, inside]) { Shape = "###/###/_#_", Amounts = [2, 1, 2, 4, sheets, 4, count] };
            }
        }
        id = SmallFirst;
        foreach (var kind in Lanterns.SmallKinds)
        {
            var (sheet, sheets) = Lanterns.Sheet(kind.Metal!.Value);
            foreach (ushort clear in new[] { Glazing.Pane, ItemIds.Quartz })
            {
                var output = new ItemStack(kind.First, 1);
                if (kind.Lining == Lining.None)
                {
                    yield return new Recipe(id++, output, [clear, candle, clear, sheet]) { Shape = "###/_#_", Amounts = [1, 1, 1, sheets] };
                    continue;
                }
                var (inside, count) = Lanterns.Sheet(Lanterns.MetalOf(kind.Lining));
                yield return new Recipe(id++, output, [clear, candle, clear, sheet, inside]) { Shape = "###/_#_/_#_", Amounts = [1, 1, 1, sheets, count] };
            }
        }
    }
}
