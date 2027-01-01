using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Fragen ans Wasser, die Boote, Fische und Angel gemeinsam haben. Reine Funktionen über die Welt, für Server und Spiel gleich.</summary>
public static class Waters
{
    /// <summary>
    /// Wie voll das Feld mit Wasser ist, 0 bis 1. Das Meer sinkt bei Ebbe, ohne dass sich ein Block ändert (<see cref="Tides"/>): Ein Wasserblock kann darum
    /// ganz leer sein. Wer wissen will, ob irgendwo Wasser steht, fragt hier und nicht nach der Art des Blocks.
    /// </summary>
    public static double Fill(IBlockAccess world, int x, int y, int z) => Fill(world, x, y, z, world.GetBlock(x, y, z));

    private static double Fill(IBlockAccess world, int x, int y, int z, ushort id)
    {
        if (!BlockRegistry.IsLiquid(id)) return 0;
        double full = BlockRegistry.IsLiquid(world.GetBlock(x, y + 1, z)) ? 1 : BlockRegistry.LiquidHeight(id);
        if (y is < Tides.Lowest or > WorldConstants.SeaLevel || world is not ITideAccess tides || !Ebbs(id)) return full;
        double sea = tides.SeaAt(x, z);
        if (sea >= y + full) return full;
        // Reicht das Wasser höher als das Meer (ein Bach, ein Wasserfall), gehört es nicht dazu
        for (int k = y + 1; k <= WorldConstants.SeaLevel + 1 && BlockRegistry.IsLiquid(world.GetBlock(x, k, z)); k++)
            if (k > WorldConstants.SeaLevel) return full;
        return System.Math.Max(0, sea - y);
    }

    /// <summary>Geht dieses Wasser mit dem Meer? Was fließt, folgt seiner eigenen Höhe.</summary>
    public static bool Ebbs(ushort id) => BlockRegistry.IsLiquid(id) && !BlockRegistry.IsFlowingWater(id) && !Streams.Is(id);

    /// <summary>Gehört das Wasser dieses Felds zum Meer oder zu dem, was auf gleicher Höhe steht? Bei Ebbe liegt dessen Fläche tiefer als sonst.</summary>
    public static bool IsSea(IBlockAccess world, int x, int y, int z) => y is >= Tides.Lowest and <= WorldConstants.SeaLevel
        && world.GetBlock(x, WorldConstants.SeaLevel, z) is var id && BlockRegistry.IsStillWater(id) && !Streams.Is(id);

    /// <summary>Steht in diesem Feld Wasser?</summary>
    public static bool IsWet(IBlockAccess world, BlockPos p) => Fill(world, p.X, p.Y, p.Z) > 0;

    public static bool IsWet(IBlockAccess world, int x, int y, int z) => Fill(world, x, y, z) > 0;

    /// <summary>
    /// Höhe der Wasserfläche in der Säule nahe <paramref name="y"/> (bis <paramref name="up"/> Blöcke darüber und <paramref name="down"/> darunter);
    /// null, wenn da kein Wasser ist. Gesucht wird von oben, damit unter einer Brücke nicht das Wasser im Keller zählt.
    /// </summary>
    public static double? SurfaceAt(IBlockAccess world, double x, double y, double z, int up = 1, int down = 2)
    {
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z), by = (int)System.Math.Floor(y);
        for (int k = by + up; k >= by - down; k--)
        {
            ushort id = world.GetBlock(bx, k, bz);
            double fill = Fill(world, bx, k, bz, id);
            if (fill <= 0) continue;
            // von unten her suchen wir weiter nach oben: über der gefundenen Stelle kann noch Wasser stehen
            while (fill == 1 && Fill(world, bx, k + 1, bz) is > 0 and var more) (k, fill) = (k + 1, more);
            return k + fill;
        }
        return null;
    }

    /// <summary>So schnell zieht fließendes Wasser aus einer Quelle (Blöcke je Sekunde), und schneller als so zieht keines.</summary>
    public const double FlowPace = 1, FastestCurrent = Streams.FastPace;

    /// <summary>
    /// Strömung an einer Stelle in Blöcken je Sekunde, waagerecht; null in stehendem Wasser und an Land. Zwischen den Säulen gleitet sie von einer
    /// Richtung in die andere, zum Ufer hin wird sie schwächer. Danach richten sich Boote, Schwimmer der Angel, treibende Dinge und wer schwimmt.
    /// </summary>
    public static Vec3d CurrentAt(IBlockAccess world, Vec3d p)
    {
        int y = (int)System.Math.Floor(p.Y);
        double x = p.X - 0.5, z = p.Z - 0.5;
        int x0 = (int)System.Math.Floor(x), z0 = (int)System.Math.Floor(z);
        double tx = x - x0, tz = z - z0;
        var sum = Vec3d.Zero;
        for (int k = 0; k < 4; k++)
        {
            int cx = x0 + (k & 1), cz = z0 + (k >> 1);
            int cy = IsWet(world, cx, y, cz) ? y : y - 1; // was schwimmt, schaut oben heraus
            sum += CurrentIn(world, new BlockPos(cx, cy, cz)) * (((k & 1) == 0 ? 1 - tx : tx) * ((k >> 1) == 0 ? 1 - tz : tz));
        }
        return sum.Length < 0.02 ? Vec3d.Zero : sum;
    }

    /// <summary>
    /// So viel Strömung (Blöcke je Sekunde) hält aus, wer im Wasser Grund unter den Füßen hat. Der ruhige Unterlauf schiebt ihn also nicht fort, ein
    /// Bach, eine Schnelle und Wasser aus einer Quelle schon.
    /// </summary>
    public const double Foothold = 0.5;

    /// <summary>
    /// Wie die Strömung Spieler, Landtiere und Monster schiebt (Blöcke je Sekunde): Wer schwimmt, treibt mit dem Wasser; wer steht oder watet, den
    /// schiebt nur, was über seinen Halt hinausgeht (<see cref="Foothold"/>).
    /// </summary>
    public static Vec3d PushAt(IBlockAccess world, Vec3d p, bool standing)
    {
        var flow = CurrentAt(world, p);
        if (!standing || flow == Vec3d.Zero) return flow;
        double pace = flow.Length;
        return pace <= Foothold ? Vec3d.Zero : flow * ((pace - Foothold) / pace);
    }

    /// <summary>
    /// Strömung in einem Feld (Blöcke je Sekunde): Flusswasser sagt sie selbst, sonst fließt es von der höheren zur niedrigeren Fläche.
    /// </summary>
    public static Vec3d CurrentIn(IBlockAccess world, BlockPos at)
    {
        ushort here = world.GetBlock(at.X, at.Y, at.Z);
        if (!IsWet(world, at)) return Vec3d.Zero;
        if (Streams.Is(here))
        {
            var (dx, dz) = Streams.DirectionOf(here);
            return new Vec3d(dx, 0, dz) * Streams.PaceOf(here);
        }
        double self = BlockRegistry.LiquidHeight(here), x = 0, z = 0;
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            ushort n = world.GetBlock(at.X + dx, at.Y, at.Z + dz);
            double h = BlockRegistry.IsLiquid(n) ? BlockRegistry.LiquidHeight(n) : BlockRegistry.IsFlowingWater(here) && !BlockRegistry.IsSolid(n) ? self - 0.2 : self;
            x += dx * (self - h);
            z += dz * (self - h);
        }
        var flow = new Vec3d(x, 0, z);
        return flow.Length < 0.02 ? Vec3d.Zero : flow.Normalized() * FlowPace;
    }

    /// <summary>Ist der Punkt unter Wasser?</summary>
    public static bool Contains(IBlockAccess world, Vec3d p)
    {
        var b = p.ToBlockPos();
        double fill = Fill(world, b.X, b.Y, b.Z);
        return fill > 0 && p.Y - b.Y <= fill;
    }

    /// <summary>Wassertiefe in Blöcken unter der Fläche, die <see cref="SurfaceAt"/> findet; 0 ohne Wasser, höchstens <paramref name="most"/>.</summary>
    public static double DepthAt(IBlockAccess world, double x, double y, double z, int most = 24)
    {
        if (SurfaceAt(world, x, y, z) is not { } top) return 0;
        int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z), k = (int)System.Math.Floor(top);
        int n = 0;
        while (n < most && BlockRegistry.IsLiquid(world.GetBlock(bx, k - n, bz))) n++;
        return System.Math.Max(0, n - 1 + top - System.Math.Floor(top));
    }
}
