namespace Selfcraft.Core.Items;

/// <summary>
/// Umbau Schritt 7, Teil 1: Meißel wie in Vintage Story, am Amboss aus einem Barren Kupfer, Bronze oder Eisen geschmiedet. Mit dem
/// Meißel in der Hand und einem Hammer in der Nebenhand schlägt man Würfel aus Gestein, Holz und Ziegeln (siehe World.Chiseled).
/// Jeder Schlag kostet den Meißel einen Punkt, den Hammer jeder dritte. Haltbarkeiten vorläufig von Claude.
/// </summary>
public static class Chisels
{
    /// <summary>Die drei alten Meißel (Kennungen ab <see cref="ItemIds.Chisel0"/>); Stahl und neue Materialien stehen in <see cref="ToolMaterials"/>.</summary>
    public static readonly Metal[] Metals_ = [Metal.Copper, Metal.Bronze, Metal.Iron];

    /// <summary>Jeder so vielte Schlag nutzt den Hammer in der Nebenhand ab (wie am Amboss).</summary>
    public const int BlowsPerHammerWear = 3;

    public static bool Is(ushort id) => ItemRegistry.Tool(id)?.Kind == ToolKind.Chisel; // auch die schweren und der aus Stahl

    public static ushort Of(Metal m) => ToolMaterials.Id(m, MaterialPart.Chisel);

    /// <summary>Haltbarkeit (bei den alten Metallen wie im Vintage-Story-Wiki, Seite „Chisel“, Vintage-Treue 8, Teil 4).</summary>
    public static int Durability(Metal m) => ToolMaterials.DurabilityOf(ToolMaterials.Get(m), MaterialPart.Chisel);

    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < Metals_.Length; i++)
        {
            var m = Metals_[i];
            yield return new ItemDef(Of(m), $"{Metals.Key(m)}_chisel", Metals.Prefix(m) + "meißel", World.BlockRegistry.TileChisel0 + i,
                Tool: ToolMaterials.ToolOf(ToolMaterials.Get(m), MaterialPart.Chisel));
        }
    }
}
