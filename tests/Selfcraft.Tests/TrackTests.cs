using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lorenbahn: der Fahrweg auf den Gleisen (<see cref="Track"/>).</summary>
public static class TrackTests
{
    private sealed class Yard : IBlockAccess
    {
        public readonly Dictionary<(int, int, int), ushort> Blocks = new();
        public ushort GetBlock(int x, int y, int z) => Blocks.GetValueOrDefault((x, y, z), BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort this[int x, int y, int z] { set => Blocks[(x, y, z)] = value; }
    }

    private const ushort Z = Rails.Rail, X = Rails.Rail + 1, Up = Rails.Rail + 2, Curve = Rails.Rail + 6;

    private static bool Near(Vec3d a, Vec3d b) => (a - b).Length < 1e-9;

    [Test]
    public static void ACircleClosesAndIsSmooth()
    {
        var w = new Yard();
        // Ecken: n verbindet Richtung n und n + 1
        (w[0, 5, 0], w[2, 5, 0], w[2, 5, 2], w[0, 5, 2]) = (Curve + 1, Curve + 2, Curve + 3, Curve);
        w[1, 5, 0] = w[1, 5, 2] = X;
        w[0, 5, 1] = w[2, 5, 1] = Z;
        double round = 4 + 4 * System.Math.PI / 4;
        var start = Track.Middle(w, new BlockPos(1, 5, 0), 1)!.Value;
        Assert.Equal(1, start.To, "nach Osten");
        var s = start;
        var (at, ahead) = Track.Place(X, s);
        Assert.True(Near(at, new Vec3d(1.5, 5, 0.5)) && Near(ahead, new Vec3d(1, 0, 0)), "Mitte des Gleises, nach vorn");
        for (int i = 0; i < 400; i++)
        {
            (s, double left) = Track.Move(w, s, round / 400);
            Assert.Equal(0.0, left, "der Kreis hört nicht auf");
            var (next, way) = Track.Place(w.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z), s);
            Assert.True((next - at).Length <= round / 400 + 1e-9, "kein Sprung an den Übergängen");
            Assert.True(way.X * ahead.X + way.Y * ahead.Y + way.Z * ahead.Z > 0.99, "und kein Knick");
            (at, ahead) = (next, way);
        }
        Assert.True(Near(at, new Vec3d(1.5, 5, 0.5)), "nach einer Runde wieder am Anfang");
        (s, _) = Track.Move(w, s, -round * 2.25);
        (s, _) = Track.Move(w, s, round * 2.25);
        Assert.True(Near(Track.Place(w.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z), s).At, at) && s.To == start.To, "rückwärts und wieder vor");
    }

    [Test]
    public static void SlopesJoinBothLevels()
    {
        var w = new Yard();
        w[0, 5, 3] = Z;
        w[0, 5, 2] = Up;     // hinauf nach Norden
        w[0, 6, 1] = Up;
        w[0, 7, 0] = Z;
        var s = Track.Middle(w, new BlockPos(0, 5, 3), 0)!.Value;
        double way = 1 + 2 * System.Math.Sqrt(2);
        var (top, left) = Track.Move(w, s, way);
        Assert.True(left == 0 && top.Pos == new BlockPos(0, 7, 0), "oben angekommen");
        Assert.True(Near(Track.Place(Z, top).At, new Vec3d(0.5, 7, 0.5)), "zwei Blöcke höher");
        var (half, _) = Track.Move(w, s, 0.5 + System.Math.Sqrt(2) / 2);
        var (at, ahead) = Track.Place(Up, half);
        Assert.True(Near(at, new Vec3d(0.5, 5.5, 2.5)) && ahead.Y > 0.7, "in der Steigung auf halber Höhe, Nase nach oben");
        var (down, _) = Track.Move(w, top, -way);
        Assert.True(Near(Track.Place(Z, down).At, new Vec3d(0.5, 5, 3.5)), "und wieder hinunter");
        (_, left) = Track.Move(w, top, 3);
        Assert.True(System.Math.Abs(left - 2.5) < 1e-9, "wo das Gleis aufhört, bleibt der Rest übrig");
    }

    [Test]
    public static void SwitchesChooseAtTheTipOnly()
    {
        for (int tip = 0; tip < 4; tip++)
            foreach (bool right in (bool[])[false, true])
            {
                ushort straight = (ushort)(Rails.Switch + tip + (right ? 4 : 0)), set = (ushort)(straight + 8);
                int branch = tip + (right ? 3 : 1) & 3, other = branch ^ 2;
                Assert.Equal(tip ^ 2, Track.Exit(straight, tip)!.Value, "geradeaus");
                Assert.Equal(branch, Track.Exit(set, tip)!.Value, "auf Abzweig gestellt");
                foreach (ushort id in (ushort[])[straight, set])
                {
                    Assert.Equal(tip, Track.Exit(id, branch)!.Value, "vom Abzweig immer zur Spitze");
                    Assert.Equal(tip, Track.Exit(id, tip ^ 2)!.Value, "vom geraden Strang immer zur Spitze");
                    Assert.True(Track.Exit(id, other) is null, "gegenüber dem Abzweig liegt kein Gleis");
                }
                var (dx, dz) = Facings.Dir(tip ^ 2);
                var (bx, bz) = Facings.Dir(branch);
                Assert.True(dx * bz - dz * bx == (right ? 1 : -1), "rechts ist in Fahrtrichtung rechts");
            }
    }

    [Test]
    public static void BuffersEndTheTrack()
    {
        var w = new Yard();
        w[0, 5, 0] = X;
        w[1, 5, 0] = Rails.Buffer + 3; // von Westen hinein
        var s = Track.Middle(w, new BlockPos(0, 5, 0), 1)!.Value;
        var (end, left) = Track.Move(w, s, 5);
        Assert.True(end.To == Track.End && System.Math.Abs(left - 4) < 1e-9, "in der Mitte des Prellbocks ist Schluss");
        Assert.True(Near(Track.Place(w.GetBlock(end.Pos.X, end.Pos.Y, end.Pos.Z), end).At, new Vec3d(1.5, 5, 0.5)), "genau dort");
        var (back, rest) = Track.Move(w, end, -1);
        Assert.True(rest == 0 && Near(Track.Place(w.GetBlock(back.Pos.X, back.Pos.Y, back.Pos.Z), back).At, new Vec3d(0.5, 5, 0.5)), "zurück geht es");
        Assert.True(Track.Next(w, new BlockPos(0, 5, 0), X, 3) is null, "ohne Gleis geht es nicht weiter");
    }
}
