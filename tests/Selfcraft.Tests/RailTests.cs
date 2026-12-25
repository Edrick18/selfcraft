using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Lorenbahn: Gleise verlegen (<see cref="Rails.Lay"/>, <see cref="Rails.Extend"/>), Weiche, Haltegleis, Prellbock, ihre Formen.</summary>
public static class RailTests
{
    private const int N = 0, E = 1, S = 2, W = 3;

    /// <summary>Angeklickte Seite wie in <see cref="StorageParts.FaceOf"/>: die Oberseite des Bodens.</summary>
    private const int Under = 2;

    /// <summary>Ebener Steinboden bis Höhe 4, darauf liegen die Gleise auf Höhe 5.</summary>
    private sealed class Yard : IBlockAccess
    {
        private readonly Dictionary<(int, int, int), ushort> _blocks = new();
        public ushort GetBlock(int x, int y, int z) => _blocks.GetValueOrDefault((x, y, z), y < 5 ? BlockIds.Stone : BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort this[int x, int y, int z] { get => GetBlock(x, y, z); set => _blocks[(x, y, z)] = value; }
        public ushort this[BlockPos p] { get => GetBlock(p.X, p.Y, p.Z); set => _blocks[(p.X, p.Y, p.Z)] = value; }

        /// <summary>Setzt wie der Server: erst die eigene Lage, dann drehen sich die Nachbarn.</summary>
        public ushort Lay(int x, int y, int z, int look, ushort item = Rails.Rail, bool right = true)
        {
            var at = new BlockPos(x, y, z);
            this[at] = Rails.Lay(this, at, look, item, right);
            foreach (var (n, id) in Rails.Turns(this, at, this[at])) this[n] = id;
            return this[at];
        }
    }

    /// <summary>Eine Stelle neben (0, 5, 0) in dieser Richtung.</summary>
    private static (int X, int Z) Side(int d) => Facings.Dir(d);

    /// <summary>Blickrichtung als Drehung des Spielers.</summary>
    private static double Yaw(int look) => look switch { N => 0, W => System.Math.PI / 2, S => System.Math.PI, _ => -System.Math.PI / 2 };

    // ---------------- Kennungen ----------------

    [Test]
    public static void IdsAreFixed()
    {
        Assert.Equal(BlockIds.RailsFrom, Rails.Rail, "Gleis");
        Assert.Equal(BlockIds.RailsFrom + 16, (int)Rails.Switch, "Weiche");
        Assert.Equal(BlockIds.RailsFrom + 32, (int)Rails.Halt, "Haltegleis");
        Assert.Equal(BlockIds.RailsFrom + 36, (int)Rails.Buffer, "Prellbock");
        for (int d = 0; d < 4; d++)
        {
            Assert.True(Rails.Ends(Rails.Straight(d), d) && Rails.Ends(Rails.Straight(d), d ^ 2), "gerade");
            Assert.True(Track.HighAt(Rails.Slope(d), d) && !Track.HighAt(Rails.Slope(d), d ^ 2), "Steigung hinauf nach dieser Seite");
            Assert.Equal(d + 1 & 3, Track.Exit(Rails.Curve(d, d + 1 & 3), d)!.Value, "Bogen");
            Assert.Equal(Rails.Curve(d, d + 1 & 3), Rails.Curve(d + 1 & 3, d), "gleich, von wo aus");
            Assert.Equal(Track.End, Track.Exit(Rails.Stop(d), d)!.Value, "Prellbock");
            foreach (bool right in (bool[])[false, true])
            {
                var id = Rails.Points(d, right);
                Assert.Equal((d, d + (right ? 3 : 1) & 3, false), Track.SwitchOf(id), "Weiche");
                Assert.Equal((d, d + (right ? 3 : 1) & 3, true), Track.SwitchOf(Rails.Thrown(id)), "umgestellt");
                Assert.Equal(id, Rails.Thrown(Rails.Thrown(id)), "und zurück");
            }
        }
        foreach (var k in Rails.Kinds)
            for (int n = 0; n < k.States; n++)
            {
                var d = BlockRegistry.Get((ushort)(k.First + n));
                Assert.True(d.NeedsSupport && !d.Opaque && d.Drop == k.First && d.Solid == Rails.IsBuffer(d.Id), $"{d.Key}: liegt auf dem Boden, kommt ganz zurück, hält nur als Prellbock auf");
                Assert.Equal(SoundGround.Metal, Sounds.Ground(d.Id), $"{d.Key}: klingt nach Eisen");
            }
    }

    // ---------------- Lage eines neuen Gleises ----------------

    [Test]
    public static void ALoneRailFollowsTheLook()
    {
        for (int look = 0; look < 4; look++)
        {
            Assert.Equal(Rails.Straight(look), new Yard().Lay(0, 5, 0, look), "Gleis");
            Assert.Equal(Rails.Halting(look), new Yard().Lay(0, 5, 0, look, Rails.Halt), "Haltegleis");
            Assert.Equal(Rails.Stop(look ^ 2), new Yard().Lay(0, 5, 0, look, Rails.Buffer), "Prellbock: die offene Seite zum Spieler");
            foreach (bool right in (bool[])[false, true])
                Assert.Equal(Rails.Points(look ^ 2, right), new Yard().Lay(0, 5, 0, look, Rails.Switch, right), "Weiche: Spitze zum Spieler, Abzweig, wohin er zielt");
        }
    }

    [Test]
    public static void RailsContinueALine()
    {
        for (int d = 0; d < 4; d++)
            for (int look = 0; look < 4; look++)
            {
                var y = new Yard();
                var (x, z) = Side(d);
                y[x, 5, z] = Rails.Straight(d);
                Assert.Equal(Rails.Straight(d), y.Lay(0, 5, 0, look), $"hinter einem Gleis im {Facings.Name(d)} geht es gerade weiter, gleich, wohin man schaut");
                Assert.Equal(Rails.Straight(d), y[x, 5, z], "das alte bleibt");
            }
    }

    [Test]
    public static void RailsBendAroundCorners()
    {
        for (int d = 0; d < 4; d++)
        {
            int e = d + 1 & 3;
            var (dx, dz) = Side(d);
            var (ex, ez) = Side(e);
            // zwei Enden zeigen her: Bogen, in allen vier Lagen
            var y = new Yard();
            y[dx, 5, dz] = Rails.Straight(d);
            y[ex, 5, ez] = Rails.Straight(e);
            Assert.Equal(Rails.Curve(d, e), y.Lay(0, 5, 0, d), "Bogen zwischen zwei Enden");
            // eine Strecke aus Richtung d hört an der Ecke auf; das neue Gleis liegt daneben: die Ecke dreht sich
            y = new Yard();
            y[2 * dx, 5, 2 * dz] = y[dx, 5, dz] = Rails.Straight(d);
            Assert.Equal(Rails.Straight(e), y.Lay(dx + ex, 5, dz + ez, e), "das neue liegt quer");
            Assert.Equal(Rails.Curve(d, e), y[dx, 5, dz], "und die Ecke wird zum Bogen");
            Assert.True(Rails.Joined(y, new BlockPos(dx, 5, dz), y[dx, 5, dz], d) && Rails.Joined(y, new BlockPos(dx, 5, dz), y[dx, 5, dz], e), "an beiden Seiten angeschlossen");
        }
    }

    [Test]
    public static void ACircleClosesItself()
    {
        var y = new Yard();
        (int X, int Z, int Look)[] way = [(0, 0, E), (1, 0, E), (2, 0, E), (2, 1, S), (2, 2, S), (1, 2, W), (0, 2, W), (0, 1, N)];
        foreach (var (x, z, look) in way) y.Lay(x, 5, z, look);
        foreach (var (x, z, _) in way)
            Assert.Equal(2, Enumerable.Range(0, 4).Count(d => Rails.Joined(y, new BlockPos(x, 5, z), y[x, 5, z], d)), $"({x}, {z}): zwei Anschlüsse");
        var s = Track.Middle(y, new BlockPos(1, 5, 0), E)!.Value;
        double round = 4 + System.Math.PI;
        var (end, left) = Track.Move(y, s, round);
        Assert.True(left == 0 && end.Pos == s.Pos && System.Math.Abs(end.At - s.At) < 1e-9, "einmal herum");
    }

    [Test]
    public static void FullNeighborsStay()
    {
        for (int look = 0; look < 4; look++)
        {
            var y = new Yard();
            for (int x = -1; x <= 1; x++) y[x, 5, 0] = Rails.Straight(E);
            y.Lay(0, 5, 1, look);
            Assert.Equal(Rails.Straight(look), y[0, 5, 1], "neben einer durchgehenden Strecke zählt der Blick");
            for (int x = -1; x <= 1; x++) Assert.Equal(Rails.Straight(E), y[x, 5, 0], "die Strecke bleibt, wie sie ist");
        }
        // zwei Strecken nebeneinander knicken an ihren Enden nicht zueinander ab
        var two = new Yard();
        for (int x = 0; x < 3; x++) two.Lay(x, 5, 0, E);
        two[0, 5, 1] = two[1, 5, 1] = Rails.Straight(E);
        Assert.Equal(Rails.Straight(E), two.Lay(2, 5, 1, E), "das zweite Gleis läuft neben dem ersten her");
        Assert.Equal(Rails.Straight(E), two[2, 5, 0], "auch das Ende des ersten bleibt gerade");
        // wer dabei zum anderen hinschaut, verbindet sie
        two[2, 5, 1] = BlockIds.Air;
        Assert.Equal(Rails.Curve(W, N), two.Lay(2, 5, 1, N), "mit Blick zum Nachbarn");
        Assert.Equal(Rails.Curve(W, S), two[2, 5, 0], "dreht sich dessen Ende her");
    }

    [Test]
    public static void SlopesClimbToTheNextLevel()
    {
        for (int d = 0; d < 4; d++)
        {
            var (x, z) = Side(d);
            // hinauf: oben liegt schon ein Gleis
            var y = new Yard();
            y[x, 5, z] = BlockIds.Stone;
            y[x, 6, z] = Rails.Straight(d);
            Assert.Equal(Rails.Slope(d), y.Lay(0, 5, 0, d + 1 & 3), $"Steigung nach {Facings.Name(d)}");
            // oben quer und ohne Anschluss: es dreht sich
            y[0, 5, 0] = BlockIds.Air;
            y[x, 6, z] = Rails.Straight(d + 1);
            Assert.Equal(Rails.Slope(d), y.Lay(0, 5, 0, d), "auch zu einem, das noch quer liegt");
            Assert.Equal(Rails.Straight(d), y[x, 6, z], "das sich dazu dreht");
            // das neue Gleis oben: unten wird es zur Steigung, mit und ohne Anschluss dahinter
            foreach (bool line in (bool[])[false, true])
            {
                y = new Yard();
                y[x, 5, z] = BlockIds.Stone;
                y[0, 5, 0] = Rails.Straight(d);
                if (line) y[-x, 5, -z] = Rails.Straight(d);
                Assert.Equal(Rails.Straight(d), y.Lay(x, 6, z, d), "oben gerade");
                Assert.Equal(Rails.Slope(d), y[0, 5, 0], "unten Steigung");
                Assert.True(!line || Rails.Joined(y, new BlockPos(0, 5, 0), y[0, 5, 0], d ^ 2), "die Strecke dahinter bleibt dran");
            }
            // unter einer Decke gibt es keine Steigung
            y = new Yard();
            y[x, 5, z] = y[0, 6, 0] = BlockIds.Stone;
            y[x, 6, z] = Rails.Straight(d);
            Assert.Equal(Rails.Straight(d), y.Lay(0, 5, 0, d), "unter einem Block bleibt das Gleis flach");
            // ein Bogen steigt nicht
            y = new Yard();
            int e = d + 1 & 3;
            var (ex, ez) = Side(e);
            y[ex, 5, ez] = Rails.Straight(e);
            y[0, 5, 0] = Rails.Straight(e);
            y[x, 5, z] = BlockIds.Stone;
            y.Lay(x, 6, z, d);
            Assert.Equal(Rails.Straight(e), y[0, 5, 0], "wer quer angeschlossen ist, steigt nicht");
        }
    }

    [Test]
    public static void SlopesGoOnAndLevelOut()
    {
        // zwei Blöcke hinauf nach Osten, von unten verlegt
        var y = new Yard();
        for (int x = 1; x < 4; x++) y[x, 5, 0] = BlockIds.Stone;
        for (int x = 2; x < 4; x++) y[x, 6, 0] = BlockIds.Stone;
        foreach (var (x, h) in (ReadOnlySpan<(int, int)>)[(-1, 5), (0, 5), (1, 6), (2, 7), (3, 7)]) y.Lay(x, h, 0, E);
        Assert.Equal((Rails.Straight(E), Rails.Slope(E), Rails.Slope(E), Rails.Straight(E), Rails.Straight(E)), (y[-1, 5, 0], y[0, 5, 0], y[1, 6, 0], y[2, 7, 0], y[3, 7, 0]), "zwei Steigungen hintereinander");
        var s = Track.Middle(y, new BlockPos(-1, 5, 0), E)!.Value;
        var (top, left) = Track.Move(y, s, 1 + 2 * System.Math.Sqrt(2) + 1);
        Assert.True(left == 0 && top.Pos == new BlockPos(3, 7, 0), "und man kommt oben an");
        // wird die Stufe abgetragen, legt sich die Steigung wieder flach, sobald daneben ein Gleis liegt
        var flat = new Yard();
        flat[-1, 5, 0] = Rails.Straight(E);
        flat[0, 5, 0] = Rails.Slope(E);
        Assert.Equal(Rails.Straight(E), flat.Lay(1, 5, 0, E), "gerade weiter statt Buckel");
        Assert.Equal(Rails.Straight(E), flat[0, 5, 0], "die alte Steigung liegt wieder flach");
    }

    // ---------------- Weiche, Haltegleis, Prellbock ----------------

    [Test]
    public static void SwitchesJoinAtAllThreeEnds()
    {
        for (int look = 0; look < 4; look++)
            foreach (bool right in (bool[])[false, true])
            {
                int tip = look ^ 2, branch = look + (right ? 1 : 3) & 3;
                var y = new Yard();
                y[0, 5, 0] = Rails.Points(tip, right);
                foreach (int side in (int[])[tip, look, branch])
                {
                    var (x, z) = Side(side);
                    for (int other = 0; other < 4; other++)
                    {
                        y[x, 5, z] = BlockIds.Air;
                        Assert.Equal(Rails.Straight(side), y.Lay(x, 5, z, other), "ein neues Gleis schließt an jedes Ende an");
                    }
                }
                var (bx, bz) = Side(branch ^ 2);
                Assert.Equal(Rails.Straight(look), y.Lay(bx, 5, bz, look), "dem Abzweig gegenüber zählt der Blick");
                // andersherum: die Weiche kommt zwischen liegende Gleise, die noch quer liegen
                y = new Yard();
                foreach (int side in (int[])[tip, look, branch])
                {
                    var (x, z) = Side(side);
                    y[x, 5, z] = Rails.Straight(side + 1);
                }
                Assert.Equal(Rails.Points(tip, right), y.Lay(0, 5, 0, look, Rails.Switch, !right), "der Abzweig geht zum Gleis, auch wenn man anders zielt");
                foreach (int side in (int[])[tip, look, branch])
                {
                    var (x, z) = Side(side);
                    Assert.Equal(Rails.Straight(side), y[x, 5, z], "und die Nachbarn drehen sich her");
                }
            }
        // quer zur Strecke gesetzt, liegt sie trotzdem in der Strecke
        var line = new Yard();
        line[-1, 5, 0] = line[1, 5, 0] = Rails.Straight(E);
        ushort set = line.Lay(0, 5, 0, N, Rails.Switch);
        Assert.True(Rails.Joined(line, new BlockPos(0, 5, 0), set, E) && Rails.Joined(line, new BlockPos(0, 5, 0), set, W), "beide Enden der Strecke hängen dran");
    }

    [Test]
    public static void HaltsAndBuffersFitTheLine()
    {
        for (int d = 0; d < 4; d++)
            for (int look = 0; look < 4; look++)
            {
                var (x, z) = Side(d);
                var y = new Yard();
                y[x, 5, z] = Rails.Straight(d);
                Assert.Equal(Rails.Halting(d), y.Lay(0, 5, 0, look, Rails.Halt), "Haltegleis in der Strecke");
                y[0, 5, 0] = BlockIds.Air;
                Assert.Equal(Rails.Stop(d), y.Lay(0, 5, 0, look, Rails.Buffer), "der Prellbock steht am Ende");
                y[x, 5, z] = BlockIds.Air;
                Assert.Equal(Rails.Straight(d), y.Lay(x, 5, z, look), "ein Gleis schließt an den Prellbock an");
                var (ox, oz) = Side(d ^ 2);
                Assert.Equal(Rails.Straight(look), y.Lay(ox, 5, oz, look), "hinter ihm nicht");
            }
    }

    // ---------------- Verlängern ----------------

    [Test]
    public static void RailsGrowAtTheirFreeEnd()
    {
        for (int look = 0; look < 4; look++)
        {
            var (x, z) = Side(look);
            BlockPos At(int n, int h = 5) => new(n * x, h, n * z);
            var y = new Yard();
            y[At(0)] = Rails.Straight(look);
            Assert.Equal(At(1), Rails.Extend(y, At(0), Rails.Rail, Yaw(look))!.Value.At, "in Blickrichtung");
            Assert.Equal(At(-1), Rails.Extend(y, At(0), Rails.Rail, Yaw(look ^ 2))!.Value.At, "andersherum");
            y[At(1)] = Rails.Straight(look);
            Assert.Equal((At(-1), -1), Rails.Extend(y, At(0), Rails.Rail, Yaw(look))!.Value, "nur hinten ist ein Ende frei");
            Assert.Equal((At(2), 1), Rails.Extend(y, At(0), Rails.Rail, Yaw(look), 1)!.Value, "bei gehaltener Taste geht es vorn weiter");
            Assert.True(Rails.Extend(y, At(1), Rails.Rail, Yaw(look), -1) is null, "auf den Spieler zu ist dieses schon angeschlossen");
            for (int n = -1; n <= 4; n++) y[At(n)] = Rails.Straight(look);
            Assert.Equal(At(5), Rails.Extend(y, At(1), Rails.Rail, Yaw(look))!.Value.At, "mitten in der Strecke: an ihrem Ende");
            y[At(5)] = Rails.Stop(look ^ 2);
            Assert.True(Rails.Extend(y, At(1), Rails.Rail, Yaw(look)) is null, "am Prellbock ist Schluss");

            // bergauf und bergab
            y = new Yard();
            y[At(0)] = Rails.Straight(look);
            y[At(1)] = BlockIds.Stone;
            Assert.Equal(At(1, 6), Rails.Extend(y, At(0), Rails.Rail, Yaw(look))!.Value.At, "die Stufe hinauf");
            y.Lay(x, 6, z, look);
            Assert.Equal(Rails.Slope(look), y[At(0)], "das untere steigt");
            Assert.Equal(At(2), Rails.Extend(y, At(1, 6), Rails.Rail, Yaw(look))!.Value.At, "und wieder hinunter");
            y.Lay(2 * x, 5, 2 * z, look);
            Assert.Equal(Rails.Slope(look ^ 2), y[At(2)], "als Gefälle");
            Assert.Equal(At(3), Rails.Extend(y, At(1, 6), Rails.Halt, Yaw(look))!.Value.At, "angeschlossen: am Ende des Gefälles");
            y[At(2)] = BlockIds.Air;
            Assert.True(Rails.Extend(y, At(1, 6), Rails.Halt, Yaw(look)) is null, "ein Haltegleis liegt nie schräg");
            y[At(2)] = BlockIds.Stone;
            y[At(2, 6)] = BlockIds.Stone;
            y[At(1, 7)] = BlockIds.Stone;
            Assert.True(Rails.Extend(y, At(1, 6), Rails.Rail, Yaw(look)) is null, "unter einer Decke geht es nicht hinauf");
            // vom Bogen aus
            y = new Yard();
            y[At(0)] = Rails.Curve(look ^ 2, look + 1 & 3);
            y[At(-1)] = Rails.Straight(look);
            var (ex, ez) = Side(look + 1);
            Assert.Equal(new BlockPos(ex, 5, ez), Rails.Extend(y, At(0), Rails.Rail, Yaw(look))!.Value.At, "dorthin, wohin der Bogen führt");
        }
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Ein Hof aus Stein vor dem Spieler, sechs mal fünf Blöcke, mit einer Stufe hinten.</summary>
    private static void Paved(Rig rig)
    {
        var parts = new List<(BlockPos, ushort)>();
        for (int x = 1; x <= 5; x++)
            for (int z = -2; z <= 2; z++)
            {
                parts.Add((rig.At(x, -1, z), BlockIds.Stone));
                for (int y = 0; y < 3; y++) parts.Add((rig.At(x, y, z), BlockIds.Air));
            }
        rig.Build([.. parts]);
    }

    [Test]
    public static void PlacingTurnsTheNeighborsAndUsesOneRailEach()
    {
        using var rig = new Rig();
        Paved(rig);
        rig.Build((rig.At(2, 0, 1), BlockIds.TallGrass), (rig.At(4, 0, 0), BlockIds.Stone), (rig.At(4, 0, 1), BlockIds.Stone),
            (rig.At(3, -1), BlockIds.Dirt), (rig.At(3, -1, 1), BlockIds.Dirt));
        rig.Hold(Rails.Rail, 10);
        for (int x = 1; x <= 3; x++) rig.Place(rig.At(x), Under, Rails.Straight(E), "in Blickrichtung nach Osten");
        rig.Place(rig.At(2, 0, 1), Under, Rails.Straight(E), "verdrängt Gras, läuft neben der Strecke her");
        rig.Place(rig.At(3, 0, 1), Under, Rails.Straight(E), "auch neben ihrem freien Ende");
        // eine Stufe höher: das untere wird zur Steigung
        rig.Place(rig.At(4, 1, 1), Under, Rails.Straight(E), "auf der Stufe");
        Assert.Eventually(() => rig.Block(rig.At(3, 0, 1)) == Rails.Slope(E), rig.Pump, "und davor geht es hinauf");
        // um die Ecke
        rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        rig.Place(rig.At(3, 0, -1), Under, Rails.Straight(N), "mit Blick nach Norden quer");
        Assert.Eventually(() => rig.Block(rig.At(3)) == Rails.Curve(W, N), rig.Pump, "das Ende der Strecke dreht sich zum Bogen");
        Assert.Equal(Rails.Straight(E), rig.Block(rig.At(2)), "das volle bleibt");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 3, rig.Pump, "sieben Gleise verbraucht");
        // ohne Boden liegt nichts
        rig.Client.RequestPlace(rig.At(2, 1, 1), Under);
        rig.Client.RequestPlace(rig.At(3, 1, 0), Under);
        rig.Settled(Rails.Rail);
        Assert.True(rig.Block(rig.At(3, 1, 0)) == BlockIds.Air && rig.Block(rig.At(2, 1, 1)) == BlockIds.Air, "in der Luft hält es nicht");
        // Boden weg: es fällt als Gleis herunter, auch als Steigung und Bogen
        foreach (int z in (int[])[0, 1])
        {
            rig.Client.RequestBreak(rig.At(3, -1, z));
            Assert.Eventually(() => rig.Block(rig.At(3, -1, z)) == BlockIds.Air, rig.Pump, "Boden abgebaut");
        }
        Assert.Eventually(() => rig.Block(rig.At(3)) == BlockIds.Air && rig.Block(rig.At(3, 0, 1)) == BlockIds.Air, rig.Pump, "ohne Boden fallen sie");
        Assert.Equal(5, rig.Settled(Rails.Rail), "fünf liegen noch, fünf sind Gegenstände");
    }

    [Test]
    public static void ALineGrowsByClickingOnIt()
    {
        using var rig = new Rig();
        Paved(rig);
        rig.Build((rig.At(4), BlockIds.Stone), (rig.At(5), BlockIds.Stone));
        rig.Hold(Rails.Rail, 5);
        rig.Place(rig.At(1), Under, Rails.Straight(E), "das erste");
        int run = 1;
        foreach (var expected in (BlockPos[])[rig.At(2), rig.At(3), rig.At(4, 1), rig.At(5, 1)])
        {
            // die gedrehten Nachbarn kommen einen Augenblick nach dem neuen Gleis an
            (BlockPos At, int Run)? next = null;
            Assert.Eventually(() => (next = Rails.Extend(rig.Client.World, rig.At(1), Rails.Rail, -System.Math.PI / 2, run))?.At == expected, rig.Pump, "am Ende der Strecke, auch die Stufe hinauf");
            run = next!.Value.Run;
            rig.Client.RequestPlace(expected);
            Assert.Eventually(() => Rails.IsRail(rig.Block(expected)), rig.Pump, "liegt");
        }
        Assert.Eventually(() => rig.Block(rig.At(3)) == Rails.Slope(E), rig.Pump, "die Steigung kommt von selbst");
        var way = Track.Move(rig.Client.World, new TrackSpot(rig.At(1), W, E, 0), 4 + System.Math.Sqrt(2));
        Assert.True(way.Left < 1e-9 && way.Spot.Pos == rig.At(5, 1), "eine durchgehende Strecke");
    }

    [Test]
    public static void TheLeverThrowsTheSwitch()
    {
        using var rig = new Rig();
        Paved(rig);
        var heard = new List<ClientEvent.SoundPlayed>();
        void Pump() => rig.Client.Poll(e => { if (e is ClientEvent.SoundPlayed s) heard.Add(s); });
        rig.Hold(Rails.Switch, 2);
        // Blick nach Osten: rechts ist Süden
        rig.Client.RequestPlace(rig.At(2), Under, new PlaceSpot(8, 0, 14));
        Assert.Eventually(() => rig.Block(rig.At(2)) == Rails.Points(W, right: true), rig.Pump, "Spitze zum Spieler, Abzweig nach rechts, wohin er zielt");
        rig.Client.RequestPlace(rig.At(3, 0, -2), Under, new PlaceSpot(8, 0, 2));
        Assert.Eventually(() => rig.Block(rig.At(3, 0, -2)) == Rails.Points(W, right: false), rig.Pump, "nach links");

        ushort id = rig.Block(rig.At(2));
        Assert.Equal("Geradeaus", Rails.Info(rig.Client.World, rig.At(2), id), "Anzeige");
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, Pump, "leere Hand");
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == Rails.Thrown(id), Pump, "Rechtsklick stellt um");
        Assert.Eventually(() => heard.Any(h => h.Sound == Sound.RailSwitch), Pump, "man hört es");
        Assert.Equal("Nach rechts", Rails.Info(rig.Client.World, rig.At(2), rig.Block(rig.At(2))), "Anzeige");

        // mit Gleisen in der Hand: nur der Hebel selbst
        rig.Hold(Rails.Rail, 4);
        rig.Client.UseBlock(rig.At(2), spot: new PlaceSpot(8, 2, 8));
        rig.Settled(Rails.Rail);
        Assert.Equal(Rails.Thrown(id), rig.Block(rig.At(2)), "ein Klick auf die Schienen stellt nichts um");
        var lever = Rails.Boxes(id)[1];
        rig.Client.UseBlock(rig.At(2), spot: new PlaceSpot((byte)((lever.X0 + lever.X1) / 2), 6, (byte)((lever.Z0 + lever.Z1) / 2)));
        Assert.Eventually(() => rig.Block(rig.At(2)) == id, Pump, "einer auf den Hebel schon");
    }

    [Test]
    public static void OnlyTheBufferStopsPeople()
    {
        foreach (ushort id in All)
        {
            Assert.Equal(Rails.IsBuffer(id), BlockRegistry.IsSolid(id), $"{BlockRegistry.Get(id).Key}: hält auf");
            var boxes = Rails.Boxes(id);
            Assert.True(boxes.Count > 0 && boxes.All(b => b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16), "gültige Kästen");
        }
        for (int d = 0; d < 4; d++)
        {
            // der Balken reicht genau bis dorthin, wo das Gleis für Fahrzeuge aufhört: in die Blockmitte
            var b = Rails.Boxes(Rails.Stop(d))[1];
            double front = d switch { N => b.Z0, E => 16 - b.X1, S => 16 - b.Z1, _ => b.X0 };
            Assert.Equal(8.0, front, "Balken in der Mitte");
        }
    }

    [Test]
    public static void RecipesAreGenerous()
    {
        var mine = Recipes.All.Where(r => r.Id is >= 2600 and < 2625).ToArray();
        Assert.True(mine.Count(r => r.Output.Id == Rails.Rail) == 2 && mine.All(r => Rails.Is(r.Output.Id)), "zweimal Gleise (Bretter oder Stöcke), dann die drei anderen");
        foreach (var r in mine.Where(r => r.Output.Id == Rails.Rail))
            Assert.True(r.Output.Count == RailItems.RailsPerPair && Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] == ItemIds.RailProfile).Sum(r.Amount) == 2, "zwei Profile reichen für acht Gleise");
        foreach (var k in Rails.Kinds) Assert.True(mine.Any(r => r.Output.Id == k.First) && RailItems.Help(k.First).Length > 0, $"{k.Name}: Rezept und Text");
    }

    // ---------------- Formen ----------------

    private static int Tile(int k) => Modern.Tile(ModernGroup.Rails, k);

    private static IEnumerable<ushort> All => Rails.Kinds.SelectMany(k => Enumerable.Range(k.First, k.States)).Select(id => (ushort)id);

    /// <summary>Blanke Laufflächen von oben: Vierecke in Blöcken.</summary>
    private static List<(double X, double Y, double Z)[]> Running(ushort id)
    {
        var m = new MeshData();
        Models.Emit(m, Models.Block(id)!, 0, 0, 0, 1, 0);
        var list = new List<(double, double, double)[]>();
        for (int v = 0; v < m.VertexCount; v += 4)
            if ((int)m.Layers[v] == Tile(Rails.TileRunning) && m.Normals[v * 3 + 1] > 0.5)
                list.Add([.. Enumerable.Range(v, 4).Select(i => ((double)m.Positions[i * 3], (double)m.Positions[i * 3 + 1], (double)m.Positions[i * 3 + 2]))]);
        return list;
    }

    /// <summary>Abstand von der Blockgrenze an dieser Seite und Versatz quer dazu, von der Mitte aus.</summary>
    private static (double In, double Off) AtSide(int side, double x, double z) => side switch
    {
        N => (z, x - 0.5),
        E => (1 - x, z - 0.5),
        S => (1 - z, x - 0.5),
        _ => (x, z - 0.5),
    };

    [Test]
    public static void RailsMeetWithoutAGapAtEveryEnd()
    {
        const double fine = 0.05 / 16, head = 0.65 / 16;
        foreach (ushort id in All)
            for (int side = 0; side < 4; side++)
            {
                var ends = Running(id).SelectMany(q => q).Select(p => (AtSide(side, p.X, p.Z), p.Y)).Where(p => System.Math.Abs(p.Item1.In) < fine)
                    .Select(p => (p.Item1.Off, p.Y)).ToArray();
                if (!Rails.Ends(id, side))
                {
                    Assert.Equal(0, ends.Length, $"{BlockRegistry.Get(id).Key} {Facings.Name(side)}: hier hört keine Schiene auf");
                    continue;
                }
                double top = Track.RailTop + (Track.HighAt(id, side) ? 1 : 0);
                // überall dieselben vier Kanten in derselben Höhe: Damit passt jedes Ende an jedes andere
                foreach (double edge in (double[])[-Track.Gauge - head, -Track.Gauge + head, Track.Gauge - head, Track.Gauge + head])
                    Assert.True(ends.Any(p => System.Math.Abs(p.Off - edge) < fine && System.Math.Abs(p.Y - top) < fine), $"{BlockRegistry.Get(id).Key} {Facings.Name(side)}: Schienenkante bei {edge * 16:0.00} Pixeln");
                Assert.True(ends.All(p => System.Math.Abs(System.Math.Abs(p.Off) - Track.Gauge) < head + fine && System.Math.Abs(p.Y - top) < fine), $"{BlockRegistry.Get(id).Key} {Facings.Name(side)}: nichts steht über");
            }
    }

    [Test]
    public static void NothingStopsJustShortOfTheEdge()
    {
        // ein Balken, der einen Zehntelpixel vor der Blockgrenze aufhört, ließe zwischen zwei Gleisen den Himmel durchscheinen
        foreach (ushort id in All)
            foreach (var part in Models.Block(id)!)
            {
                if (!((int[])[Rails.TileRust, Rails.TileBallast, Rails.TileBeam, Rails.TileRubble, Rails.TilePlank]).Any(k => part.Tile == Tile(k))) continue;
                if (part.Tile == Tile(Rails.TileBallast) && part.X1 - part.X0 < 3) continue; // lose Steine liegen, wo sie wollen
                if (part.RotY % 90 != 0) continue; // Keile der Bögen laufen innen spitz zur Mitte zu; ihre Enden prüft der Test der Übergänge
                var m = new MeshData();
                Models.Emit(m, [part], 0, 0, 0, 1, 0);
                for (int side = 0; side < 4; side++)
                    if (Rails.Ends(id, side) && Enumerable.Range(0, m.VertexCount).Min(v => AtSide(side, m.Positions[v * 3], m.Positions[v * 3 + 2]).In * 16) is > 0.02 and < 0.15)
                        throw new Exception($"{BlockRegistry.Get(id).Key} {Facings.Name(side)}: {part} endet knapp vor der Grenze");
            }
    }

    [Test]
    public static void WheelsRunOnTheRails()
    {
        foreach (ushort id in All)
            for (int from = 0; from < 4; from++)
            {
                if (Track.Exit(id, from) is not { } to) continue;
                // gegen die Spitze stellt das Rad die Zunge selbst um; das zeigt das Bild nicht
                if (Rails.IsSwitch(id) && from != Track.SwitchOf(id).Tip) continue;
                var faces = Running(id);
                double length = Track.Length(id, from, to);
                int missing = 0;
                const int steps = 80;
                for (int i = 1; i < steps; i++)
                {
                    var (at, ahead) = Track.Place(id, new TrackSpot(default, from, to, length * i / steps));
                    double flat = System.Math.Sqrt(ahead.X * ahead.X + ahead.Z * ahead.Z);
                    foreach (int half in (int[])[-1, 1])
                    {
                        double x = at.X - ahead.Z / flat * Track.Gauge * half, z = at.Z + ahead.X / flat * Track.Gauge * half;
                        double? high = faces.Select(q => HeightAt(q, x, z)).Where(h => h is not null).Max();
                        if (high is null) missing++;
                        else Assert.True(System.Math.Abs(high.Value - at.Y - Track.RailTop) < (Rails.IsSwitch(id) ? 0.2 : 0.12) / 16, $"{BlockRegistry.Get(id).Key} {Facings.Name(from)}, Schritt {i}: Schiene {high * 16:0.00}, Rad {(at.Y + Track.RailTop) * 16:0.00} Pixel hoch");
                    }
                }
                // nur am Herzstück der Weiche ist eine Lücke für den Spurkranz
                Assert.True(missing <= (Rails.IsSwitch(id) ? steps / 5 : 0), $"{BlockRegistry.Get(id).Key} von {Facings.Name(from)}: an {missing} von {2 * steps} Stellen fehlt die Schiene");
            }
    }

    /// <summary>Höhe des Vierecks über diesem Punkt, null daneben.</summary>
    private static double? HeightAt((double X, double Y, double Z)[] q, double x, double z)
    {
        int sign = 0;
        for (int i = 0; i < 4; i++)
        {
            var (a, b) = (q[i], q[(i + 1) & 3]);
            double side = (b.X - a.X) * (z - a.Z) - (b.Z - a.Z) * (x - a.X);
            if (System.Math.Abs(side) < 1e-6) continue; // Kante: zählt mit, sonst fiele man in die Fuge zwischen zwei Stücken
            if (sign != 0 && System.Math.Sign(side) != sign) return null;
            sign = System.Math.Sign(side);
        }
        var (o, u, v) = (q[0], q[1], q[3]);
        double ux = u.X - o.X, uz = u.Z - o.Z, vx = v.X - o.X, vz = v.Z - o.Z, det = ux * vz - uz * vx;
        double s = ((x - o.X) * vz - (z - o.Z) * vx) / det, t = (ux * (z - o.Z) - uz * (x - o.X)) / det;
        return o.Y + s * (u.Y - o.Y) + t * (v.Y - o.Y);
    }

    [Test]
    public static void FormsStayInTheirBlockAndUseFewBoxes()
    {
        Assert.True(Models.Block(Rails.Rail)!.Count <= 40, "ein gerades Gleis kommt mit ein paar Dutzend Kästen aus");
        foreach (ushort id in All)
        {
            var parts = Models.Block(id)!;
            var b = Models.Bounds(parts);
            string key = BlockRegistry.Get(id).Key;
            Assert.True(parts.Count <= 110, $"{key}: {parts.Count} Kästen");
            Assert.True(b.X0 > -0.06 && b.Z0 > -0.06 && b.X1 < 1.06 && b.Z1 < 1.06 && b.Y1 < 1.25, $"{key}: ragt nicht in die Nachbarn ({b})");
            Assert.True(parts.All(p => p.Tile >= Tile(0) && p.Tile < Tile(32)), $"{key}: nur eigene Kacheln");
        }
        for (int k = 0; k <= Rails.TileBright; k++)
        {
            var c = TextureAtlas.AverageColor(Tile(k));
            Assert.True(c != TextureAtlas.AverageColor(Tile(31)), $"Kachel {k} ist gemalt");
        }
    }

    [Test]
    public static void SwitchesShowWhereTheyLead()
    {
        for (int n = 0; n < 8; n++)
        {
            var id = (ushort)(Rails.Switch + n);
            var (tip, branch, _) = Track.SwitchOf(id);
            // die Zunge: Laufflächen, die sich beim Umstellen bewegen, um mindestens einen Pixel
            var straight = Running(id).SelectMany(q => q).ToArray();
            var turned = Running(Rails.Thrown(id)).SelectMany(q => q).ToArray();
            double moved = straight.Max(p => turned.Min(q => System.Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z))));
            Assert.True(moved > 1 / 16.0, $"{n}: die Zungen bewegen sich sichtbar ({moved * 16:0.0} Pixel)");
            // der Hebel steht dem Abzweig gegenüber, nahe der Spitze; dort trifft ihn der Blick
            var lever = Rails.Boxes(id)[1];
            double x = (lever.X0 + lever.X1) / 32.0, z = (lever.Z0 + lever.Z1) / 32.0;
            Assert.True(AtSide(branch ^ 2, x, z).In < 0.1 && AtSide(tip, x, z).In < 0.5, $"{n}: Hebel auf der freien Seite");
            Assert.True(Rails.AtLever(id, new PlaceSpot((byte)(x * 16), 8, (byte)(z * 16))) && !Rails.AtLever(id, new PlaceSpot(8, 2, 8)), $"{n}: Klick auf den Hebel, nicht aufs Gleis");
        }
    }
}
