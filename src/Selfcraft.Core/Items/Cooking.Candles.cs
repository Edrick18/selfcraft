using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Kerzen kommen aus dem Kochtopf: Fett oder Bienenwachs schmilzt darin, die Flachsfasern werden die Dochte. Der Topf bleibt stehen, die Kerzen liegen daneben,
/// wie beim Hautleim.
/// </summary>
public static partial class Cooking
{
    /// <summary>
    /// Fett oder Wachs für einen Docht, wie viele Kerzen daraus werden und die Rezeptnummer für den Fertiger. Drei Bienenwachs wie in Vintage Story; das
    /// Talglicht ist wie in echt das billigere.
    /// </summary>
    private static readonly (ushort Fat, int Per, int Candles, int Recipe)[] CandleKinds = [(ItemIds.Tallow, 2, 1, 750), (ItemIds.Beeswax, 3, 1, 751)];

    public const double CandleSeconds = 16, CandleSecondsPerWick = 4;

    private static ushort Candle => Lamps.ByKey("candle").First;

    private static bool IsCandlePart(ushort id) => id == ItemIds.FlaxFibers || Array.Exists(CandleKinds, k => k.Fat == id);

    private static PotResult EvaluateCandles(List<ItemStack> filled, int maxServings)
    {
        if (filled.Any(s => !IsCandlePart(s.Id))) return new(null, 0, 0, "Zu Kerzen gehören nur Fett oder Wachs und Flachsfasern.");
        var kinds = CandleKinds.Where(k => filled.Any(s => s.Id == k.Fat)).ToArray();
        if (kinds.Length == 0) return new(null, 0, 0, "Für Kerzen fehlt Fett oder Bienenwachs.");
        if (kinds.Length > 1) return new(null, 0, 0, "Entweder Fett oder Wachs.");
        var kind = kinds[0];
        int wicks = filled.Where(s => s.Id == ItemIds.FlaxFibers).Sum(s => s.Count), fat = filled.Where(s => s.Id == kind.Fat).Sum(s => s.Count);
        if (wicks == 0) return new(null, 0, 0, "Für den Docht fehlen Flachsfasern.");
        if (fat != wicks * kind.Per) return new(null, 0, 0, $"Auf eine Flachsfaser {(kind.Per == 1 ? "kommt" : "kommen")} {kind.Per} × {ItemRegistry.Get(kind.Fat).Name}.");
        if (wicks > maxServings) return new(null, 0, 0, $"Höchstens {maxServings} Flachsfasern auf einmal.");
        return new(null, wicks, CandleSeconds + CandleSecondsPerWick * wicks, "") { Product = new ItemStack(Candle, kind.Candles * wicks) };
    }

    public static IEnumerable<ProcessRecipe> CandleProcesses() => CandleKinds.Select(k => new ProcessRecipe(ContainerKind.Campfire, k.Fat, Candle, k.Per, k.Candles, ItemIds.CookingPot,
        $"Kochtopf ins Feld „Garen“ stellen, je Kerze {k.Per} {ItemRegistry.Get(k.Fat).Name} und eine Flachsfaser dazu, bis zu {MaxServings} auf einmal. Kocht ab {PotMinTemperature:0} °C, der Topf bleibt.",
        Extra: ItemIds.FlaxFibers, ExtraCount: 1));

    /// <summary>Der Fertiger macht Kerzen weiter ohne Topf, mit denselben Zutaten.</summary>
    public static IEnumerable<CraftRecipe> CrafterRecipes() => CandleKinds.Select(k => new CraftRecipe(
        new Recipe(k.Recipe, new ItemStack(Candle, k.Candles), [k.Fat, ItemIds.FlaxFibers]) { Amounts = [k.Per, 1] }, Candle,
        [new CraftNeed(0, k.Per, k.Fat, [k.Fat]), new CraftNeed(1, 1, ItemIds.FlaxFibers, [ItemIds.FlaxFibers])]));
}
