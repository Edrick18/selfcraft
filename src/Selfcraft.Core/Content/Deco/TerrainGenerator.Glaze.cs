using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauen und Deko: Nester aus Rosen- und Rauchquarz in Höhlen (Vintage Story: seltene „quartz vugs“, Rosa doppelt so oft wie Rauch). Sie füllen nur
/// Luft in Würfeln, in denen kein Quarznest liegt, mit eigenen Zufallszahlen; alles andere bleibt Block für Block, wie es war. Zahlen vorläufig
/// (Entwurf von Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Anteil der 16er-Würfel mit einem Rosen- oder Rauchquarznest und der Felder darin, auf denen eine Gruppe steht.</summary>
    public const double RoseNestShare = 0.03, SmokyNestShare = 0.015, VugShare = 0.3;

    /// <summary>Anteil der 16er-Würfel mit einem Olivinnest; es wächst nur auf und unter Basalt und Peridotit, dort ist es dann sicher.</summary>
    public const double OlivineNestShare = 0.06;

    /// <summary>Rosen- und Rauchquarz erzeugen? Nur Tests schalten sie aus, um zu vergleichen, was sie verändern.</summary>
    public bool QuartzVugs { get; init; } = true;

    private void QuartzVug(Chunk chunk, int lx, int ly, int lz, int x, int y, int z, bool floor, bool ceiling)
    {
        if (!QuartzVugs) return;
        double nest = Hashing.Unit(Seed + 335, x >> 4, y >> 4, z >> 4);
        if (nest is >= 0.5 and < 0.5 + OlivineNestShare)
        {
            bool Dark(int wy) => chunk.Get(lx, wy, lz) is BlockIds.Basalt or OreIds.Peridotite or OreIds.OlivineOre;
            bool up = Dark(ly + 1) && (!Dark(ly - 1) || Hashing.Unit(Seed + 337, x, y, z) < 0.5);
            if (!up && !Dark(ly - 1) || Hashing.Unit(Seed + 336, x, y, z) >= VugShare) return;
            double form = CrystalForm(x, y, z);
            chunk.Set(lx, ly, lz, MoreCrystals.Id(MoreCrystals.Olivine, form < 0.05 ? MoreCrystals.Large : form < 0.15 ? MoreCrystals.Big : form < 0.35 ? MoreCrystals.Small : MoreCrystals.Cluster, up));
            return;
        }
        if (nest >= RoseNestShare + SmokyNestShare || Hashing.Unit(Seed + 336, x, y, z) >= VugShare) return;
        bool rose = nest < RoseNestShare;
        bool hang = ceiling && (!floor || Hashing.Unit(Seed + 337, x, y, z) < 0.5);
        chunk.Set(lx, ly, lz, MoreCrystals.Grown(rose ? hang ? GlazeIds.RoseCrystalHanging : GlazeIds.RoseCrystal : hang ? GlazeIds.SmokyCrystalHanging : GlazeIds.SmokyCrystal, hang, CrystalForm(x, y, z)));
    }
}
