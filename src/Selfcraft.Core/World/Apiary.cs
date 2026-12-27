using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Gruppe „Imkerei“, die Erweiterungen der Bienenstöcke (Entscheidung des Nutzers vom 24.12.2026): Rauchgerät und Imkerkleidung. Reine Regeln für Server,
/// Lexikon und Bild; alle Zahlen vorläufig (Claude).
/// </summary>
public static class Apiary
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.BeeSwarm, "bee_swarm", "Bienenschwarm")
        {
            Container = ContainerKind.Swarm, Material = BlockMaterial.None, Hardness = 0.4f, Solid = false, Tile = TileSwarm, Box = _ => (4, 3, 4, 12, 16, 12),
            Tune = (def, _) => def with { Drop = BlockIds.Air },
        },
        AutoHives.Kind,
    ];

    /// <summary>
    /// Kacheln der Gruppe: gefaltetes Leder des Blasebalgs, Ruß, dicht gedrängte Bienen; dann je Honigsorte außer der ersten (<see cref="Honey"/>) der flüssige
    /// Honig und die Wabe. Danach das Blech der Automatikbeute, dicht mit feinen Lüftungslöchern.
    /// </summary>
    public const int TileBellows = 0, TileSoot = 1, TileSwarm = 2, TileHoney0 = 3, TileComb0 = TileHoney0 + Honey.Kinds - 1, TileSteel = TileComb0 + Honey.Kinds - 1,
        TileWaxCloth = TileSteel + 1, TileWaxFold = TileSteel + 2; // Wachstuch außen mit Muster und umgeschlagen

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Apiary, k);

    // ---------------- Rauchgerät ----------------

    /// <summary>So oft lässt sich das Rauchgerät benutzen, und so lange bleibt ein Volk danach ruhig (Spielstunden).</summary>
    public const int SmokerUses = 100;
    public const double CalmHours = 3;

    /// <summary>Was im Rauchgerät schwelt; je Anwendung eine Handvoll.</summary>
    public static bool Smolders(ushort item) => item == ItemIds.DryGrass;

    /// <summary>Ein Schwarm hat keinen Honig zu verteidigen und sticht nur so oft wie dieser Teil von <see cref="Bees.StingChance"/>.</summary>
    public const double SwarmSting = 0.2;

    // ---------------- Imkerkleidung ----------------

    /// <summary>Welchen Teil der Stiche dieses Kleidungsstück abhält; alle zusammen halten jeden ab.</summary>
    public static double Guard(ushort item) => item switch { ItemIds.BeeHat => 0.45, ItemIds.BeeJacket => 0.4, ItemIds.BeeTrousers => 0.15, _ => 0 };

    /// <summary>Was alles, was jemand trägt, zusammen abhält (0 bis 1). Abgetragene Kleidung hält wie bei der Wärme erst ab der Hälfte weniger ab.</summary>
    public static double Guard(IReadOnlyList<ItemStack> worn) => System.Math.Min(1, worn.Sum(s => s.IsEmpty ? 0 : Guard(s.Id) * Garments.WarmthShare(s)));
}
