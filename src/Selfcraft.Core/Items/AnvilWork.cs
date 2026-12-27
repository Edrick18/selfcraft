namespace Selfcraft.Core.Items;

/// <summary>
/// Amboss-Umbau, Teil A: was auf einem Amboss liegt, so wie alle Spieler es sehen. <see cref="Voxels"/> sind die Würfel des Stücks
/// im Raster 16 × 16 × <see cref="AnvilWork.Layers"/> (0 = leer, 1 = Metall, 2 = Schlacke), <see cref="Recipe"/> die gewählte
/// Vorlage oder −1, <see cref="Turns"/> die Vierteldrehungen der Vorlage. Die Temperatur steckt im Gegenstand.
/// </summary>
public sealed record AnvilView(ItemStack Item, int Recipe, byte[] Voxels, int Turns = 0);

/// <summary>Würfel eines Stücks auf dem Amboss: Anordnung, Packen für das Netz und Umrechnen aus den Höhen.</summary>
public static class AnvilWork
{
    public const int Size = Forging.Size, Layers = Forging.MaxHeight, Count = Size * Size * Layers;
    public const byte Empty = 0, Metal = 1, Slag = 2;

    /// <summary>Stelle des Würfels (x entlang des Ambosses zum Horn, y quer dazu, Schicht nach oben).</summary>
    public static int Index(int x, int y, int layer) => (layer * Size + y) * Size + x;

    /// <summary>Säulen aus den Höhen eines Stücks (bis Teil C kennt das Stück nur Höhen).</summary>
    public static byte[] FromHeights(byte[] heights)
    {
        var v = new byte[Count];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            for (int l = 0; l < System.Math.Min((int)heights[y * Size + x], Layers); l++)
                v[Index(x, y, l)] = Metal;
        return v;
    }

    /// <summary>
    /// Amboss-Umbau, Teil C: welchen Würfel der Blick trifft. <paramref name="origin"/> ist das Auge relativ zur unteren Ecke des
    /// Ambossblocks (in Blöcken), <paramref name="dir"/> die Blickrichtung; <paramref name="facing"/> die Richtung des Ambosses.
    /// Ergebnis in Koordinaten des Stücks (x zum Horn, y quer, Schicht nach oben, Normale der getroffenen Fläche) und die
    /// Blickrichtung (<see cref="Forward"/>), auf die sich das Stauchen bezieht.
    /// </summary>
    public static (WorkHit Hit, int Push)? Pick(byte[] voxels, int facing, Math.Vec3d origin, Math.Vec3d dir)
    {
        int inv = (4 - facing) & 3;
        var (ox, oz) = World.Anvils.Turn(inv, (float)(origin.X * Size), (float)(origin.Z * Size));
        var (ax, az) = World.Anvils.Turn(inv, (float)dir.X, (float)dir.Z);
        var (bx, bz) = World.Anvils.Turn(inv, 0, 0);
        double[] o = [ox, origin.Y * Size - World.Anvils.Top, oz];
        double[] d = [ax - bx, dir.Y, az - bz];
        int[] dims = [Size, Layers, Size];
        double tmin = 0, tmax = double.MaxValue;
        int enterAxis = -1;
        for (int a = 0; a < 3; a++)
        {
            if (System.Math.Abs(d[a]) < 1e-12)
            {
                if (o[a] < 0 || o[a] > dims[a]) return null;
                continue;
            }
            double t1 = (0 - o[a]) / d[a], t2 = (dims[a] - o[a]) / d[a];
            if (t1 > t2) (t1, t2) = (t2, t1);
            if (t1 > tmin) { tmin = t1; enterAxis = a; }
            tmax = System.Math.Min(tmax, t2);
        }
        if (tmin > tmax) return null;

        int[] cell = new int[3], step = new int[3];
        double[] tNext = new double[3], tDelta = new double[3];
        for (int a = 0; a < 3; a++)
        {
            double p = o[a] + d[a] * (tmin + 1e-9);
            cell[a] = System.Math.Clamp((int)System.Math.Floor(p), 0, dims[a] - 1);
            step[a] = d[a] > 0 ? 1 : d[a] < 0 ? -1 : 0;
            tDelta[a] = step[a] == 0 ? double.MaxValue : System.Math.Abs(1 / d[a]);
            tNext[a] = step[a] == 0 ? double.MaxValue : ((cell[a] + (step[a] > 0 ? 1 : 0)) - o[a]) / d[a];
        }
        int axis = enterAxis >= 0 ? enterAxis : 1;
        for (int guard = 0; guard < 64; guard++)
        {
            if (voxels[Index(cell[0], cell[2], cell[1])] != Empty)
            {
                int nx = axis == 0 ? -step[0] : 0, ny = axis == 1 ? -step[1] : 0, nz = axis == 2 ? -step[2] : 0;
                return (new WorkHit(cell[0], cell[2], cell[1], nx, ny, nz), Forward(facing, dir));
            }
            axis = tNext[0] < tNext[1] ? (tNext[0] < tNext[2] ? 0 : 2) : (tNext[1] < tNext[2] ? 1 : 2);
            int next = cell[axis] + step[axis];
            if (next < 0 || next >= dims[axis]) return null;
            cell[axis] = next;
            tNext[axis] += tDelta[axis];
        }
        return null;
    }

    /// <summary>
    /// „Vorwärts“ fürs Stauchen: die Richtung (<see cref="SmithPiece.Dir"/>) im Stück, in die der Spieler schaut, auf eine der vier
    /// gerundet. Rechts, zurück und links sind die nächsten im Uhrzeigersinn.
    /// </summary>
    public static int Forward(int facing, Math.Vec3d look)
    {
        int inv = (4 - facing) & 3;
        var (ax, az) = World.Anvils.Turn(inv, (float)look.X, (float)look.Z);
        var (bx, bz) = World.Anvils.Turn(inv, 0, 0);
        double x = ax - bx, z = az - bz;
        return System.Math.Abs(x) >= System.Math.Abs(z) ? SmithPiece.DirOf(System.Math.Sign(x), 0) : SmithPiece.DirOf(0, System.Math.Sign(z));
    }

    /// <summary>Vier Würfel je Byte (je zwei Bit).</summary>
    public static byte[] Pack(byte[] voxels)
    {
        var p = new byte[(voxels.Length + 3) / 4];
        for (int i = 0; i < voxels.Length; i++) p[i >> 2] |= (byte)((voxels[i] & 3) << ((i & 3) * 2));
        return p;
    }

    public static byte[] Unpack(byte[] packed)
    {
        var v = new byte[Count];
        for (int i = 0; i < Count && (i >> 2) < packed.Length; i++) v[i] = (byte)((packed[i >> 2] >> ((i & 3) * 2)) & 3);
        return v;
    }
}
