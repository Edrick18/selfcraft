using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Wie sich Draht- und Weidezäune nach ihrer Umgebung richten: waagerecht verbinden sie sich wie jeder Zaun, dazu laufen sie am Hang schräg von einer Stufe
/// zur nächsten, und nur jedes dritte Feld hat einen Pfosten.
/// </summary>
public static class PastureShapes
{
    // ---------------- Maske für das Bild ----------------
    // Bits 0–5 die sechs Seiten wie in Models.Connected, dann je vier Seiten (+X, −X, +Z, −Z): Hang hinauf, Hang hinab, Zuleitung; zuletzt die Stelle in der Reihe

    public const int Up = 6, Down = 10, Lead = 14, PhaseX = 18, PhaseZ = 20;

    /// <summary>So viele Blöcke stehen die Pfosten auseinander.</summary>
    public const int PostStep = 3;

    /// <summary>Die vier Seiten in der Reihenfolge der Bits: +X, −X, +Z, −Z; <c>Dir</c> wie <see cref="PowerNet.Dirs"/>.</summary>
    public static readonly (int Dx, int Dz, int Dir)[] Sides = [(1, 0, 0), (-1, 0, 1), (0, 1, 4), (0, -1, 5)];

    /// <summary>Richten sich diese Blöcke in der Welt nach ihren Nachbarn? Zäune und Geräte, nicht die Tore.</summary>
    public static bool Joins(ushort id) => PastureIds.IsFence(id) || PastureIds.IsDevice(id);

    private static bool Barrier(ushort id) => Fences.Is(id) || Gates.IsFenceGate(id);

    /// <summary>
    /// Läuft der Zaun in diese Richtung schräg hinauf (1) oder hinab (−1)? Oben und unten steht ein Draht- oder Weidezaun, dazwischen nur die Stufe. Beide Enden
    /// kommen zum selben Ergebnis.
    /// </summary>
    public static int Slope(Func<int, int, int, ushort> near, int dx, int dz)
    {
        if (PastureIds.IsFence(near(dx, 1, dz)) && !Barrier(near(dx, 0, dz)) && near(0, 1, 0) is var over && !Barrier(over) && !BlockRegistry.IsOpaque(over)) return 1;
        if (PastureIds.IsFence(near(dx, -1, dz)) && near(dx, 0, dz) is var beside && !Barrier(beside) && !BlockRegistry.IsOpaque(beside) && !Barrier(near(0, -1, 0))) return -1;
        return 0;
    }

    /// <summary>Maske für <see cref="Meshing.Models.Connected"/> ohne die Stelle in der Reihe (<see cref="PhaseAt"/>).</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int mask = 0;
        if (PastureIds.IsDevice(id))
        {
            for (int k = 0; k < Sides.Length; k++)
                if (PastureRules.Feeds(near(Sides[k].Dx, 0, Sides[k].Dz), Sides[k].Dir)) mask |= 1 << Sides[k].Dir;
            return mask;
        }
        for (int k = 0; k < Sides.Length; k++)
        {
            var (dx, dz, dir) = Sides[k];
            int slope = Slope(near, dx, dz);
            if (slope != 0) mask |= 1 << (slope > 0 ? Up : Down) + k;
            else if (Fences.Joins(id, near(dx, 0, dz), dir)) mask |= 1 << dir;
            if (PastureIds.HasStrand(id) && PastureIds.IsDevice(near(dx, 0, dz))) mask |= 1 << Lead + k;
        }
        if (Fences.Joins(id, near(0, 1, 0), 2)) mask |= 1 << 2;
        if (Fences.Joins(id, near(0, -1, 0), 3)) mask |= 1 << 3;
        return mask;
    }

    /// <summary>Die Stelle in der Reihe, als Bits über <see cref="Mask"/>: An jeder dritten steht ein Pfosten.</summary>
    public static int PhaseAt(ushort id, int x, int z) => !PastureIds.IsFence(id) ? 0 : Third(x) << PhaseX | Third(z) << PhaseZ;

    private static int Third(int n) => (n % PostStep + PostStep) % PostStep;

    /// <summary>Verbundene Seiten für die Körper (+X, −X, +Z, −Z): ein Feld am Hang zählt wie eines in der Ebene.</summary>
    public static int SideMask(IBlockAccess world, BlockPos p, ushort id)
    {
        ushort Near(int x, int y, int z) => world.GetBlock(p.X + x, p.Y + y, p.Z + z);
        int mask = 0;
        for (int k = 0; k < Sides.Length; k++)
            if (Fences.Joins(id, Near(Sides[k].Dx, 0, Sides[k].Dz), Sides[k].Dir) || Slope(Near, Sides[k].Dx, Sides[k].Dz) != 0) mask |= 1 << k;
        return mask;
    }

    /// <summary>Steht hier im Bild ein Pfosten? An jeder dritten Stelle, an Ecken, Enden und Abzweigen, am Hang und wo ein Zaun darüber oder darunter steht.</summary>
    public static bool HasPost(int mask)
    {
        if ((mask & 0b1100) != 0 || (mask >> Up & 0xFF) != 0) return true;
        return (mask & 0b110011) switch
        {
            0b000011 => (mask >> PhaseX & 3) == 0,
            0b110000 => (mask >> PhaseZ & 3) == 0,
            _ => true,
        };
    }

    /// <summary>Ist der Pfosten ein Ende oder eine Ecke, an der der Draht zieht? Dort steht eine Strebe, und dort sitzen die Spanner.</summary>
    public static bool Pulls(int mask) => Arms(mask) is var arms && arms != 0 && arms is not (0b0011 or 0b1100 or 0b0111 or 0b1011 or 0b1101 or 0b1110 or 0b1111);

    /// <summary>Die Seiten mit einem Feld (+X, −X, +Z, −Z), gleich ob eben oder am Hang.</summary>
    public static int Arms(int mask) => mask & 3 | mask >> 2 & 0b1100 | mask >> Up & 15 | mask >> Down & 15;
}
