using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Schilde für die Nebenhand: drei Größen aus Holz und den vier Metallen. Größer hält mehr ab und länger, bremst beim Blocken aber
/// stärker. Alle Werte sind vorläufig (Entwurf von Claude).
/// </summary>
public static class Shields
{
    public static readonly ShieldSize[] Sizes = [ShieldSize.Buckler, ShieldSize.Round, ShieldSize.Tower];

    /// <summary>Die Werkstoffe in der Reihenfolge der Kennungen; null heißt Holz.</summary>
    public static readonly Metal?[] Stuffs = [null, Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    /// <summary>So viele Gegenstände (und Kacheln) kommen ab <see cref="ItemIds.Shield0"/>.</summary>
    public static readonly int NewItems = Stuffs.Length * Sizes.Length;

    private static readonly (string Key, string Word, float Block, double Lasts, float Walk)[] BySize =
    [
        ("buckler", "buckler", 0.45f, 1, 1),
        ("round_shield", "rundschild", 0.65f, 1.5, 0.85f),
        ("tower_shield", "turmschild", 0.8f, 2.5, 0.6f),
    ];

    private static readonly (string Key, string Word, float Factor, int Durability)[] ByStuff =
    [
        ("wood", "Holz", 0.75f, 60),
        ("copper", "Kupfer", 0.85f, 150),
        ("bronze", "Bronze", 0.92f, 250),
        ("iron", "Eisen", 1, 500),
        ("steel", "Stahl", 1.1f, 1200),
    ];

    /// <summary>Der Schild dieser Größe aus diesem Werkstoff (null heißt Holz).</summary>
    public static ushort Of(Metal? metal, ShieldSize size) =>
        (ushort)(ItemIds.Shield0 + System.Array.IndexOf(Stuffs, metal) * Sizes.Length + (int)size);

    /// <summary>
    /// Die Blockregel, für Server und Spiel dieselbe: Umschalt gehalten, ein Schild in der Nebenhand und in der Haupthand nichts,
    /// das beide Hände braucht (auch keine Armbrust). Gibt den blockenden Schild zurück, sonst null.
    /// </summary>
    public static ShieldInfo? Blocking(bool sneak, ushort offHand, ushort held) =>
        sneak && ItemRegistry.Shield(offHand) is { } shield && !NeedsBothHands(held) ? shield : null;

    public static bool NeedsBothHands(ushort held) =>
        ItemRegistry.Tool(held) is { } tool && (ToolForms.IsTwoHanded(tool) || tool.Kind == ToolKind.Crossbow);

    internal static IEnumerable<ItemDef> Defs()
    {
        for (int m = 0; m < Stuffs.Length; m++)
            foreach (var size in Sizes)
            {
                var s = BySize[(int)size];
                var stuff = ByStuff[m];
                var info = new ShieldInfo(size, Stuffs[m], System.Math.Min(0.9f, s.Block * stuff.Factor),
                    (int)System.Math.Round(stuff.Durability * s.Lasts), s.Walk);
                ushort id = Of(Stuffs[m], size);
                yield return new ItemDef(id, $"{stuff.Key}_{s.Key}", stuff.Word + s.Word,
                    BlockRegistry.TileShields0 + (id - ItemIds.Shield0), Shield: info);
            }
    }
}
