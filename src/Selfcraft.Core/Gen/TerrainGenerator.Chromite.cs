using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Chromerz: dünne, dunkle Lagen übereinander, tief in Gneis, Basalt und Andesit. In der Natur sinken die schweren Körner in einer Schmelze zu Boden und
/// bilden solche Bänder, vor allem in alten Schilden, im Vulkanland und in Faltengürteln. Wo ein Feld liegt, plant TerrainGenerator.OreFields.cs mit
/// einem eigenen Gitter und eigenen Zufallszahlen. In den Chunk kommt es nach allen anderen und nur an Stelle seines Gesteins: Die bleiben Block für Block,
/// wie sie ohne Chromerz wären.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Liegt in dieser Welt Chromerz (Tests vergleichen damit)?</summary>
    public bool ChromiteBeds { get; init; } = true;


    /// <summary>Kantenlänge der Maschen; daraus folgen die Wege zum nächsten Feld.</summary>
    public const int ChromiteCell = 1000;

    /// <summary>So viele Blöcke unter der Oberfläche liegen die Lagen.</summary>
    public const int ChromiteShallow = 45, ChromiteDeep = 95;

    /// <summary>Weiter von der Mitte seines Felds liegt kein Lager: Die Lagen gehören zu einer Folge.</summary>
    private const int ChromiteRadius = 60;

    /// <summary>Dunkles Tiefengestein, in dem Chromerz liegt.</summary>
    internal static bool InChromeRock(ushort rock) => rock == Rocks.Gneiss || IsLava(rock);

    private static BodyPlan ChromiteLayer => new(2, 4, ChromiteShallow, ChromiteDeep, 80, 180, 0.55, 0.9, InChromeRock) { Seam = true, Ore = Minerals.ChromiteOre };

    // Vorlieben: Tafel, Schild, Becken, Faltengürtel, Vulkanland. Unter jedem Großraum steht tief genug Gneis, darum bringt kein Feld sein Gestein mit
    private static FieldPlan ChromitePlan => new(DepositKind.Chromite, ChromiteCell, ChromiteRadius, [0.5, 1, 0.3, 0.8, 0.9],
        [ChromiteLayer], ChromiteLayer with { Least = 2, Most = 2, Deep = ChromiteDeep + 15 }, 0);

    private void PlaceChromite(Chunk chunk, int x0, int y0, int z0, IReadOnlyList<Deposit> deposits)
    {
        foreach (var d in deposits)
        {
            if (d.Kind != DepositKind.Chromite || d.Y + d.RadiusV < y0 || d.Y - d.RadiusV >= y0 + S) continue;
            for (int z = System.Math.Max(z0, d.Z - d.HalfZ); z <= System.Math.Min(z0 + S - 1, d.Z + d.HalfZ); z++)
            for (int x = System.Math.Max(x0, d.X - d.HalfX); x <= System.Math.Min(x0 + S - 1, d.X + d.HalfX); x++)
            {
                var slice = SliceOf(d, x, z);
                for (int y = System.Math.Max(y0, slice.From); y <= System.Math.Min(y0 + S - 1, slice.To); y++)
                    if (slice.Holds(y) && InChromeRock(chunk.Get(x - x0, y - y0, z - z0))) chunk.Set(x - x0, y - y0, z - z0, d.Ore);
            }
        }
    }
}
