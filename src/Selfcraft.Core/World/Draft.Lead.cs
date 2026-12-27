using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Führseil: wie es zwischen Halfter und Hand hängt und wo es am Boden liegt
public static partial class Draft
{
    /// <summary>So lang ist das Führseil (Blöcke): Das Tier folgt ab <see cref="LeadFollow"/>, der Rest hängt durch. Weiter weg spannt es sich.</summary>
    public const double LeadLength = 3.5;

    /// <summary>Halbe Dicke des Seils am Tier (Blöcke); zur Hand hin wird es dünner.</summary>
    public const float LeadHalf = 0.42f / 16;

    /// <summary>So hoch liegt die Mitte des Seils über dem Boden: halbe Dicke und ein Hauch Luft, damit es nicht flimmert.</summary>
    public const double LeadLift = LeadHalf + 0.006;

    /// <summary>Längstes Stück des Seils (Blöcke); so fein tastet es den Boden ab.</summary>
    private const double LeadPiece = 0.12;

    /// <summary>
    /// Die Punkte des Führseils vom Ring am Halfter (<paramref name="ring"/>) bis zur Faust (<paramref name="hand"/>): eine flache Parabel, die nie
    /// unter den Boden taucht. Wo sie tiefer hinge, liegt das Seil auf, und zwar auf dem, was wirklich unter ihm ist: Stufen, Hänge, Stufenblöcke
    /// und Schnee. An einer Kante richtet sich jeder Punkt auch nach dem Boden seiner Nachbarn, so schneidet kein Stück die Kante an. Führt der Weg über
    /// Stufen, strafft es sich, bis es mit seiner Länge auskommt.
    /// </summary>
    public static Vec3d[] LeadPath(IBlockAccess world, Vec3d ring, Vec3d hand)
    {
        var way = hand - ring;
        // so weit hängt ein Seil dieser Länge in der Mitte durch, straff wie ganz locker
        double apart = way.Length, length = System.Math.Max(LeadLength, apart * 1.012), sag = System.Math.Sqrt(3 / 16.0 * (length * length - apart * apart));
        int n = System.Math.Clamp((int)System.Math.Ceiling(apart / LeadPiece), 12, 100);
        var floor = new double[n + 1];
        for (int i = 0; i <= n; i++)
        {
            var p = ring + way * (i / (double)n);
            floor[i] = LeadGround(world, p) + LeadLift;
        }
        var path = Hang(sag);
        if (LengthOf(path) <= length) return [.. path];
        double low = 0, high = sag;
        for (int k = 0; k < 8; k++)
        {
            double mid = (low + high) / 2;
            if (LengthOf(Hang(mid)) > length) high = mid; else low = mid;
        }
        return [.. Hang(low)];

        List<Vec3d> Hang(double sag) => LeadHang(ring, way, n, sag, floor);
    }

    /// <summary>Länge eines Linienzugs (Blöcke).</summary>
    public static double LengthOf(IReadOnlyList<Vec3d> path)
    {
        double sum = 0;
        for (int i = 1; i < path.Count; i++) sum += (path[i] - path[i - 1]).Length;
        return sum;
    }

    /// <summary>Der Linienzug bei einem bestimmten Durchhang <paramref name="sag"/>, nirgends tiefer als <paramref name="floor"/>.</summary>
    private static List<Vec3d> LeadHang(Vec3d ring, Vec3d way, int n, double sag, double[] floor)
    {
        var path = new List<Vec3d>(n + 3);
        for (int i = 0; i <= n; i++)
        {
            double t = i / (double)n;
            var p = ring + way * t;
            double hang = p.Y - 4 * sag * t * (1 - t);
            double near = System.Math.Max(floor[System.Math.Max(0, i - 1)], floor[System.Math.Min(n, i + 1)]);
            // Ring und Faust bleiben, wo sie sind (beim Fressen liegt der Ring auf); steigt der Boden gleich daneben, geht das Seil dort erst senkrecht hoch
            bool first = i == 0, last = i == n;
            double over = System.Math.Max(System.Math.Max(hang, floor[i]), near), end = floor[i] - p.Y > 0.1 ? p.Y : System.Math.Max(p.Y, floor[i]);
            if (last && over > end) path.Add(p with { Y = over });
            path.Add(p with { Y = first || last ? end : over });
            if (first && over > end) path.Add(p with { Y = over });
        }
        return path;
    }

    /// <summary>
    /// Oberkante des Bodens unter einem Punkt des Seils, über die Breite des Seils genommen. Steckt der Punkt selbst im Boden (das Tier steht unter
    /// einer Kante), ist es die Oberkante darüber.
    /// </summary>
    public static double LeadGround(IBlockAccess world, Vec3d p)
    {
        int y = (int)System.Math.Floor(p.Y);
        if (LeadTop(world, p, y) is { } here)
        {
            for (int up = 0; up < 8 && here >= 1 && LeadTop(world, p, y + 1) is { } next; up++) (y, here) = (y + 1, next);
            return y + here;
        }
        for (int down = 1; down <= 16; down++)
            if (LeadTop(world, p, y - down) is { } top) return y - down + top;
        return double.NegativeInfinity; // kein Boden in der Nähe oder noch nicht geladen
    }

    /// <summary>Höhe (0 bis 1), bis zu der der Block an dieser Stelle unter dem Seil gefüllt ist; null: nichts, worauf es liegt.</summary>
    private static double? LeadTop(IBlockAccess world, Vec3d p, int y)
    {
        ushort id = world.GetBlock((int)System.Math.Floor(p.X), y, (int)System.Math.Floor(p.Z));
        double? top = SnowLayers.Is(id) ? SnowLayers.Of(id) * 2 / 16.0 : null; // fest ist er nicht, zu sehen aber schon
        int x0 = (int)System.Math.Floor(p.X - LeadHalf), x1 = (int)System.Math.Floor(p.X + LeadHalf), z0 = (int)System.Math.Floor(p.Z - LeadHalf), z1 = (int)System.Math.Floor(p.Z + LeadHalf);
        bool In(double from, double to)
        {
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                if (Chiseled.SolidIn(world, x, y, z, p.X - LeadHalf, y + from, p.Z - LeadHalf, p.X + LeadHalf, y + to, p.Z + LeadHalf)) return true;
            return false;
        }
        if (!In(0, 1)) return top;
        for (int k = 16; k > 0; k--)
            if (In((k - 1) / 16.0, k / 16.0)) return System.Math.Max(top ?? 0, k / 16.0);
        return top;
    }
}
