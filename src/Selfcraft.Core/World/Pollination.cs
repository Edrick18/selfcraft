using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Bestäubung (Entscheidung des Nutzers): Felder, Beeren, Trauben und Kürbisse in Reichweite eines Bienenvolks tragen mehr. Ohne Bienen bleibt die Ernte,
/// wie sie war. Eine gemeinsame Stelle für jede Ernte; Zahlen vorläufig (Claude).
/// </summary>
public static class Pollination
{
    /// <summary>So viel mehr je Stufe des Volks (<see cref="Colony.StrengthOf"/>); mehrere Völker zählen zusammen, aber nie über die Grenze.</summary>
    public const double PerStrength = 0.05, Most = 0.2;

    /// <summary>Korb und wilder Stock zählen wie ein mittleres Volk.</summary>
    public const int SkepStrength = 2;

    /// <summary>Trägt diese Pflanze mehr, wenn Bienen sie besuchen? Gilt für jede Wuchsstufe.</summary>
    public static bool Takes(ushort id) => Farming.CropOf(id) is not null || Pumpkins.IsFruit(id) || Pumpkins.IsVine(id) && id != Pumpkins.VineWithered
        || id is BlockIds.BerryBush or BlockIds.BerryBushRipe or BlockIds.GrapeVine or BlockIds.GrapeVineRipe or BlockIds.PricklyPear;

    /// <summary>
    /// Wie viel mehr eine Pflanze an dieser Stelle trägt (0 bis <see cref="Most"/>). <paramref name="hive"/> nennt die Stärke des Volks in der Beute an einer
    /// Stelle; dieselbe Reichweite wie beim Sammeln.
    /// </summary>
    public static double Bonus(Func<int, int, int, ushort> block, BlockPos plant, Func<BlockPos, int> hive)
    {
        int strength = 0;
        for (int dy = -Bees.RangeV; dy <= Bees.RangeV; dy++)
        for (int dz = -Bees.RangeH; dz <= Bees.RangeH; dz++)
        for (int dx = -Bees.RangeH; dx <= Bees.RangeH; dx++)
        {
            ushort id = block(plant.X + dx, plant.Y + dy, plant.Z + dz);
            if (!Bees.IsColony(id)) continue;
            strength += Hives.Is(id) || AutoHives.Is(id) ? hive(plant.Offset(dx, dy, dz)) : SkepStrength;
            if (strength * PerStrength >= Most) return Most;
        }
        return strength * PerStrength;
    }

    /// <summary>Kommen Bienen hierher? Dafür reicht, was jeder in der Welt sieht.</summary>
    public static bool Visited(Func<int, int, int, ushort> block, BlockPos plant) => Bonus(block, plant, _ => 1) > 0;
}
