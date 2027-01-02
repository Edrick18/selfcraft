namespace Selfcraft.Core.Items;

/// <summary>
/// Amboss-Umbau, Teil B: Zangen. Wer eine in der Haupt- oder Nebenhand hat, trägt damit heißes Metall; sie nutzt sich dabei jede Sekunde um
/// eins ab. Ohne Zange verbrennt man sich im selben Augenblick und lässt alles Heiße fallen, gleich in welchem Feld es liegt. Mit der Zange nimmt man
/// das Stück per Rechtsklick aus der Esse und legt es hinein. Haltbarkeit der Metallzangen nach dem Vintage-Story-Wiki („Tongs“), die Holzzange und der
/// Schaden sind vorläufig.
/// </summary>
public static class Tongs
{
    /// <summary>Die drei alten Metallzangen (Kennungen ab <see cref="ItemIds.Tongs0"/>); Stahl und neue Materialien stehen in <see cref="ToolMaterials"/>.</summary>
    public static readonly Metal[] Metals_ = [Metal.Copper, Metal.Bronze, Metal.Iron];

    /// <summary>Ab dieser Temperatur verbrennt Metall die bloße Hand (Vintage Story: 300 °C).</summary>
    public const double HotFrom = 300;

    /// <summary>Schaden je Griff ohne Zange, gleich wie viele heiße Stapel es sind; der Griff allein tötet nie (vorläufig).</summary>
    public const float BurnPerGrip = 2;

    /// <summary>So viel Leben lässt ein Griff mindestens übrig.</summary>
    public const float BurnLeaves = 0.5f;

    /// <summary>So viele Sekunden bleibt Fallengelassenes liegen, bevor es jemand aufsammelt: sonst verbrennte man sich daran in einem fort (vorläufig).</summary>
    public const double DropRest = 2.5;

    /// <summary>Haltbarkeit der Holzzange wie im Vintage-Story-Wiki (Seite „Tongs“).</summary>
    public const int WoodDurability = 35;

    public static bool Is(ushort id) => ItemRegistry.Tool(id)?.Kind == ToolKind.Tongs; // auch die schweren, die aus Stahl und aus Knochen

    public static ushort Of(Metal m) => ToolMaterials.Id(m, MaterialPart.Tongs);

    /// <summary>Haltbarkeit (bei den alten Metallen wie im Vintage-Story-Wiki, Seite „Tongs“).</summary>
    public static int Durability(Metal m) => ToolMaterials.DurabilityOf(ToolMaterials.Get(m), MaterialPart.Tongs);

    /// <summary>Kann diese Hand Heißes halten: eine Zange, und nicht selbst eine frisch geschmiedete?</summary>
    public static bool Ready(ItemStack hand) => !hand.IsEmpty && Is(hand.Id) && !Burns(hand);

    /// <summary>Hat er eine Zange in einer der beiden Hände?</summary>
    public static bool Ready(ItemStack mainHand, ItemStack offHand) => Ready(offHand) || Ready(mainHand);

    /// <summary>Verbrennt dieser Stapel die Hand?</summary>
    public static bool Burns(ItemStack s) => !s.IsEmpty && Heat.CarriesHeat(s.Id) && Heat.Of(s) >= HotFrom && s.Id != Content.SteelIds.FullLadle && s.Id != Content.KilnIds.LoadedPipe; // die Gießpfanne hat lange Stangen, die Pfeife ist lang genug

    internal static IEnumerable<ItemDef> Defs()
    {
        yield return new ItemDef(ItemIds.WoodTongs, "wood_tongs", "Holzzange", World.BlockRegistry.TileWoodTongs,
            Tool: StoneAgeMaterials.ToolOf(StoneAgeStuff.Wood, StoneAgeForm.Tongs));
        for (int i = 0; i < Metals_.Length; i++)
        {
            var m = Metals_[i];
            yield return new ItemDef(Of(m), $"{Metals.Key(m)}_tongs", Metals.Prefix(m) + "zange", World.BlockRegistry.TileTongs0 + i,
                Tool: new ToolInfo(ToolKind.Tongs, 1f, Durability(m), ItemRegistry.FistDamage));
        }
    }
}
