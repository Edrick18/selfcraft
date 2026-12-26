using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Meiler (siehe World/Charring.cs)
    public const ushort CharcoalLayer = CharringFrom;  // Holzkohlehaufen mit 1–8 Lagen (acht Kennungen)
    public const ushort PitFire = CharringFrom + 8;    // brennende Feuerstelle auf dem Meiler
}

/// <summary>
/// Meiler wie in Vintage Story: Auf einem vollen Feuerholzstapel steht eine Feuerstelle; sie zündet alle Stapel an, die sich berühren
/// (<see cref="BlockIds.PitFire"/>). Bleibt alles dicht, liegt danach Holzkohle in Lagen da, je Lage ein Stück, die man mit der Schaufel
/// von oben abträgt. Der Ablauf steht in GameServer.Charring.cs, die Zahlen in <see cref="FireRules"/>.
/// </summary>
public static class Charring
{
    /// <summary>Lagen Holzkohle in einem vollen Block.</summary>
    public const int Layers = 8;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.CharcoalLayer, "charcoal_layer", "Holzkohlehaufen")
        {
            Extra = Layers, Interactable = false, Hardness = 0.6f, Material = BlockMaterial.Soil,
            Box = n => (0, 0, 0, 16, (byte)(2 * (n + 1)), 16),
            Tune = (def, n) => Coal(def) with { NeedsSupport = true, Drop = ItemIds.Charcoal, Render = n == Layers - 1 ? RenderKind.Opaque : RenderKind.Model },
        },
        new(BlockIds.PitFire, "charcoal_pit_fire", "Brennende Feuerstelle auf dem Meiler")
        {
            Interactable = false, Solid = false, Hardness = 0.4f, Material = BlockMaterial.Wood, Light = 15,
            Tune = (def, _) => def with { NeedsSupport = true, Drop = BlockIds.Air, TileTop = BlockRegistry.TileCampfireLit, TileSide = BlockRegistry.TileCampfireLit, TileBottom = BlockRegistry.TileCampfireLit },
        },
        Blazes.Kind,
    ];

    private static BlockDef Coal(BlockDef def) => def with
    {
        TileTop = BlockRegistry.TileCharcoalPile, TileSide = BlockRegistry.TileCharcoalPile, TileBottom = BlockRegistry.TileCharcoalPile,
    };

    public static bool IsCoal(ushort id) => id is >= BlockIds.CharcoalLayer and < BlockIds.CharcoalLayer + Layers;

    /// <summary>Lagen des Holzkohlehaufens (1–8), 0 wenn der Block keiner ist.</summary>
    public static int LayersOf(ushort id) => IsCoal(id) ? id - BlockIds.CharcoalLayer + 1 : 0;

    /// <summary>Der Block mit so vielen Lagen, höchstens acht; Luft, wenn keine übrig ist.</summary>
    public static ushort Block(int layers) => layers <= 0 ? BlockIds.Air : (ushort)(BlockIds.CharcoalLayer + System.Math.Min(layers, Layers) - 1);

    /// <summary>Höhe der Lagen in Pixeln (2–16), an der man steht: Holzkohle und Feuerholzstapel; 0 für jeden anderen Block.</summary>
    public static int HeightOf(ushort id) => IsCoal(id) ? 2 * LayersOf(id) : Piles.Height(Piles.Stage(id));

    // ---------------- Haken der Gruppe (Modern) ----------------

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}
