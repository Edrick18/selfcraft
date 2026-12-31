using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Das Mauerwerk eines großen Orts: behauener Stein aus dem Gestein der Gegend, größtenteils verwittert. Nur Blöcke, die man auch auf der Karte und im
/// Fernland sieht.
/// </summary>
internal readonly record struct Stonework(int Rock)
{
    /// <summary>Stelle in <see cref="StoneWalls.Kinds"/>.</summary>
    private int Kind => Graves.Rocks[Rock];

    /// <summary>Behauener Stein für Säulen, Ecken und Stürze: überall verwittert, denn frische Quader gäben beim Abbauen Beute, die eine Epoche überspringt.</summary>
    public ushort Ashlar => StoneWalls.Aged(Kind);
    public ushort Aged => StoneWalls.Aged(Kind);
    public ushort Cracked => StoneWalls.Cracked(Kind);
    public ushort Cobble => StoneWalls.Cobble(Kind);
    public ushort Dry => StoneWalls.Dry(Kind);
    public ushort Floor => StoneWalls.AgedPolished(Kind);
    public ushort Raw => StoneWalls.Kinds[Kind];

    /// <summary>Ein Stein der Mauer an dieser Stelle: die Sorte wechselt in kleinen Flecken, unten ist mehr Bruchstein.</summary>
    public ushort At(K v, int x, int y, int z, int salt = 0)
    {
        double patch = v.Roll(x >> 1, y >> 1, z >> 1, salt + 301), one = v.Roll(x, y, z, salt + 302);
        return one < 0.07 ? Cracked : one < (patch < 0.62 ? 0.12 : 0.24) ? Cobble : Aged;
    }

    /// <summary>Treppe aus Bruchstein (Stufen aus Quadern gäben Beute, die eine Epoche überspringt); <paramref name="facing"/> im Plan, dorthin steigt sie an.</summary>
    public ushort Stair(StructureContext c, int facing, bool upsideDown = false) => Shapes.Stair(Material(Cobble), c.WorldFacing(facing), upsideDown);

    public ushort Slab(bool upper = false) => Shapes.Slab(Material(Cobble), upper ? 1 : 0);

    private static int Material(ushort block) => System.Math.Max(0, System.Array.FindIndex(Shapes.Materials, m => m.Block == block));

    /// <summary>Das Gestein der Gegend, auf eines der behaubaren gerundet.</summary>
    public static Stonework Here(TerrainGenerator gen, int x, int z) => new(Graves.Nearest(gen.LocalRock(x, z)));
}

/// <summary>Kleine Bausteine, die mehrere große Orte brauchen.</summary>
internal static class SiteKit
{
    /// <summary>Ranken an freien Seiten von Mauern: hängen in Flecken von oben herab und reißen irgendwo ab.</summary>
    public static void Ivy(K v, int r, int y0, int y1, int salt, double patch = 0.62)
    {
        for (int z = -r; z <= r; z++)
        for (int x = -r; x <= r; x++)
        {
            if (v.Wear(x, z, salt, 5) < patch) continue;
            for (int y = y1; y >= y0; y--)
            {
                if (!v.Empty(x, y, z) || !(Wall(v, x - 1, y, z) || Wall(v, x + 1, y, z) || Wall(v, x, y, z - 1) || Wall(v, x, y, z + 1))) continue;
                if (v.Roll(x, y, z, salt + 1) < (v.Get(x, y + 1, z) == BlockIds.Vine ? 0.85 : 0.14)) v.Set(x, y, z, BlockIds.Vine);
            }
        }
    }

    private static bool Wall(K v, int x, int y, int z) => v.Get(x, y, z) is { } id && BlockRegistry.IsOpaque(id) && BlockRegistry.Get(id).Material == BlockMaterial.Stone;

    /// <summary>Ein Haufen aus Steinen auf dem Gelände: in der Mitte am höchsten, am Rand einzelne Brocken und lose Steine.</summary>
    public static void Heap(K v, int cx, int cz, double rx, double rz, double height, Func<int, int, int, ushort> stone, int salt)
    {
        for (int z = (int)(cz - rz - 1); z <= cz + rz + 1; z++)
        for (int x = (int)(cx - rx - 1); x <= cx + rx + 1; x++)
        {
            double d = System.Math.Sqrt((x - cx) * (x - cx) / (rx * rx) + (z - cz) * (z - cz) / (rz * rz));
            if (d > 1.15) continue;
            int ground = v.TopY(x, z), up = (int)System.Math.Floor(height * (1 - d) + v.Roll(x, 11, z, salt) * 1.5 - 0.35);
            for (int k = 1; k <= up; k++) v.SetIfEmpty(x, ground + k, z, stone(x, ground + k, z));
            if (up <= 0 && v.Roll(x, 12, z, salt) < 0.22) v.SetIfEmpty(x, ground + 1, z, BlockIds.LooseStones);
        }
    }
}

public sealed partial class TerrainGenerator
{
    /// <summary>Das Gestein, das unter dem Boden dieser Säule ansteht (für Bauten aus dem Stein der Gegend).</summary>
    internal ushort LocalRock(int x, int z) => RockUnder(x, z, SurfaceHeight(x, z));

    /// <summary>Wie dicht der Wald hier ohne Bauwerke stünde, 0 (offenes Land) bis 1; danach richten sich die Bäume in einem Dorf.</summary>
    internal double WoodedAt(int x, int z) =>
        SmoothStep(LitterFrom, LitterFull, ForestNoise(x, z)) * (ZoneAt(x, z) is ClimateZone.Desert or ClimateZone.Firn or ClimateZone.Tundra ? 0 : ZoneAt(x, z) is ClimateZone.Temperate ? 1 : 0.25);
}
