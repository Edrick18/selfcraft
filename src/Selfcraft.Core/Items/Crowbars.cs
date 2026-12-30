using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Brechstangen je Metall (Vintage Story: crowbar). Rechtsklick nimmt den zuletzt gesetzten Stützbalken einer Stelle heil ab. Eigene Zutat: Bretter, Balken
/// und Kisten hebelt sie schneller los als das Beil sie zerhackt, und aus morschem Holz der Ruinen kommen noch brauchbare Bretter.
/// </summary>
public static class Crowbars
{
    public const ToolKind Kind = (ToolKind)75;

    public const ushort First = MeadowItems.First + 30;

    /// <summary>In der Reihenfolge der Kennungen (neue nur hinten anfügen).</summary>
    public static readonly Metal[] Metals_ =
        [Metal.Copper, Metal.Bronze, Metal.BismuthBronze, Metal.BlackBronze, Metal.Iron, Metal.MeteoricIron, Metal.Steel, Metal.Silver, Metal.Gold];

    /// <summary>Haltbarkeit nach Vintage Story, in derselben Reihenfolge.</summary>
    private static readonly int[] Durabilities = [250, 400, 500, 600, 900, 1200, 1800, 125, 125];

    public static int Count => Metals_.Length;

    public static ushort Of(Metal m) => (ushort)(First + System.Array.IndexOf(Metals_, m));

    public static bool Is(ushort id) => id >= First && id < First + Metals_.Length;

    public static Metal? MetalOf(ushort id) => Is(id) ? Metals_[id - First] : null;

    /// <summary>Gegenüber dem Beil desselben Metalls: Bretter hebelt man in einem Stück los.</summary>
    public const float AgainstAxe = 1.4f;

    /// <summary>Eine Brechstange aus Eisen ist eine schwere Keule, mehr nicht.</summary>
    private const float DamageShare = 0.35f;

    public static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < Metals_.Length; i++)
        {
            var m = ToolMaterials.Get(Metals_[i]);
            yield return new ItemDef(Of(m.Metal), m.Key + "_crowbar", m.Name + "brechstange", Meadow.Tile(Meadow.TileCrowbar + i),
                Tool: new ToolInfo(Kind, m.Mining.Axe * AgainstAxe, Durabilities[i], System.Math.Max(ItemRegistry.FistDamage, MathF.Round(m.Damage * DamageShare * 4) / 4), Tier: m.Tier));
        }
    }

    public static IEnumerable<SmithRecipe> Forgings(Func<string[], byte[]> parse) =>
        Metals_.Select(m => new SmithRecipe { Id = Of(m), Metal = m, Output = new ItemStack(Of(m), 1), Heights = parse(Shape) });

    /// <summary>Oben die gespaltene Klaue, ein langer dicker Schaft, unten die flache Schneide zur Seite: 36 Würfel, zwei Lagen.</summary>
    private static readonly string[] Shape =
    [
        "1.1..",
        "111..",
        ".22..",
        ".22..",
        ".22..",
        ".22..",
        ".22..",
        ".22..",
        ".22..",
        "..11.",
        "...11",
    ];

    /// <summary>Was sich damit losstemmen lässt: Bretter, Balken, Kisten, Zierat und Trümmer aus Holz; keine Stämme.</summary>
    public static bool Pries(ushort id) => TimberworkPack.IsBeam(id) || Stowage.IsCrate(id) || Boards.OfPlanks(id) != 0 || Trees.IsPlanks(id) || MoreWoods.IsTurnedPlanks(id)
        || JoineryIds.IsOldPlanks(id) || MoreWoods.IsOldPlanks(id) || Clutter.PieceOf(id) is { Stuff: ClutterStuff.Wood } || Wrecks.EntryOf(id) is { Stuff: WreckStuff.Wood };

    /// <summary>Bretter, die aus morschem Zierat und Trümmern noch heil herauskommen; leer, wo nichts zu holen ist. Metall kommt nie heraus.</summary>
    public static List<ItemStack> Salvage(ushort id, Random rng)
    {
        ItemStack Old(int from, int to) => new(ItemIds.OldBoard0, rng.Next(from, to + 1));
        if (Clutter.IsBrittle(id) && Clutter.PieceOf(id) is { Stuff: ClutterStuff.Wood } piece) return [piece.Solid ? Old(2, 4) : Old(1, 2)];
        return Wrecks.EntryOf(id) is { Stuff: WreckStuff.Wood } ? [Old(1, 3)] : [];
    }

    public const string Help = "Am Amboss aus einem Barren. Rechtsklick auf einen Stützbalken, oder auf einen Block, an dem welche sitzen, nimmt den zuletzt gesetzten heil ab.";

    public const string Uses = "Löst Bretter, Balken und Kisten schneller als das Beil. Aus morschen Kisten, Möbeln und Trümmern der Ruinen holt sie alte Bretter";
}
