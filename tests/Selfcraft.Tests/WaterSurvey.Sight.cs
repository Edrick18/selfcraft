using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Was ein Taucher wirklich sieht (<see cref="Sighting"/>): Fische hinter einer Stufe im Grund und winzige Punkte in der Ferne zählen nicht.</summary>
public static partial class WaterSurvey
{
    /// <summary>
    /// Eine Minute schwimmt er oben, dann taucht er in halbe Tiefe. Nach zehn Sekunden blickt er achtmal in eine zufällige Richtung, jede zweite Sekunde
    /// einmal: wie viele Fische dabei größer als zwölf Bildpunkte sind, einzelne und aus den Schwärmen, und wie oft keiner zu sehen ist. Dazu die
    /// einzelnen Fische in drei bis zehn Blöcken ringsum.
    /// </summary>
    [Test]
    public static void SeenWhileDiving()
    {
        if (Seeds == 0) return;
        const int Looks = 8, Wait = 200, Between = 40;
        var all = new Dictionary<Place, (int Sites, double Fish, double Shoal, int Empty, int Worst, double Around, double Small, int Stirred, int WorstStirred, List<string> Bad)>();
        for (int i = 0; i < Seeds; i++)
        {
            string dir = MechanicsTests.TempDir();
            using var server = Open(dir, SeedOf(i));
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            foreach (var kind in Enum.GetValues<Place>())
            {
                if (Find(server.Generator, server.Climate, kind) is not { } at) continue;
                var g = server.Generator.GroundAt(at.X, at.Z);
                void Go(double feet)
                {
                    server.RunCommand(FormattableString.Invariant($"/tp {at.X + 0.5:0.00} {feet:0.00} {at.Z + 0.5:0.00} Anna"));
                    Assert.Eventually(() => server.PositionForTest("Anna") is { } p && (p - new Vec3d(at.X + 0.5, feet, at.Z + 0.5)).Length < 1.5, () => anna.Poll(_ => { }), "angekommen", 20000);
                }
                Go(g.Water + 1.2);
                int cx = at.X >> 5, cz = at.Z >> 5;
                Assert.Eventually(() => Enumerable.Range(-2, 5).All(a => Enumerable.Range(-2, 5).All(b => Enumerable.Range(0, 8).All(k => anna.World.HasChunk(new ChunkPos(cx + a, k, cz + b))))),
                    () => anna.Poll(_ => { }), "Chunks", 60000);
                var shoals = new Shoals(i * 7 + (int)kind);
                // die kleinen Schwärme zweimal: um einen, der stillhält, und um einen, der dabei hin und her schwimmt
                var minnows = new Minnows(i * 11 + (int)kind);
                var around = new Minnows(i * 11 + (int)kind);
                double swum = 0;
                var rng = new Random(i * 31 + (int)kind);
                double eye = System.Math.Max(g.Height + 1.3, g.Height + 1 + (g.Water - g.Height) * 0.5), yaw = 0, mean = kind == Place.MeerWarm ? 25 : 9;
                var from = new Vec3d(at.X + 0.5, g.Water + 2.8, at.Z + 0.5);
                bool under = false;
                void Shoal()
                {
                    var look = new Vec3d(-System.Math.Sin(yaw), 0, -System.Math.Cos(yaw));
                    shoals.Step(anna.World, 0.05, from, under, (_, _) => mean, under ? [new ShoalThreat(from - new Vec3d(0, 0.5, 0), 2.6)] : [], look);
                    minnows.Step(anna.World, 0.05, from, look, under, []);
                    swum += 0.08;
                    around.Step(anna.World, 0.05, under ? from + new Vec3d(System.Math.Sin(swum) * 1.2, 0, System.Math.Cos(swum * 0.7) * 1.2) : from, look, under, []);
                }
                server.RemoveFishesForTest();
                server.TickFishesForTest(1200, (_, _) => Shoal());
                Go(System.Math.Max(g.Height + 1, eye - 1.62));
                (from, under) = (new Vec3d(at.X + 0.5, eye, at.Z + 0.5), true);
                if (!all.TryGetValue(kind, out var sum)) sum = (0, 0, 0, 0, 0, 0, 0, 0, 0, []);
                sum.Sites++;
                int tick = 0, empty = 0, stirred = 0;
                server.TickFishesForTest(Wait + Looks * Between, (fishes, world) =>
                {
                    Shoal();
                    if (++tick <= Wait || (tick - Wait) % Between != 0) return;
                    yaw = rng.NextDouble() * System.Math.Tau;
                    double pitch = -0.25 + rng.NextDouble() * 0.35;
                    int single = fishes.Count(f => Sighting.Pixels(world, from, yaw, pitch, f.At, Fishes.Get(f.Kind).Length * f.Size, f.Yaw) >= Sighting.Clear);
                    int Clear(IEnumerable<Shoal> of) => of.Where(s => s.Shown > 0.5).Sum(s => s.Fish.Count(f => Sighting.Pixels(world, from, yaw, pitch, f.At, f.Size, f.Yaw) >= Sighting.Clear));
                    int many = Clear(shoals.All), small = Clear(minnows.All);
                    sum.Small += small;
                    sum.Fish += single;
                    sum.Shoal += many;
                    sum.Around += fishes.Count(f => (f.At - from).Length is >= 3 and <= 10);
                    if (single + many + small == 0) empty++;
                    if (single + many + Clear(around.All) == 0) stirred++;
                });
                sum.Empty += empty;
                sum.Worst = System.Math.Max(sum.Worst, empty);
                sum.Stirred += stirred;
                sum.WorstStirred = System.Math.Max(sum.WorstStirred, stirred);
                if (empty > 1) sum.Bad.Add($"{SeedOf(i)}: {empty}, {g.Water - g.Height} tief");
                all[kind] = sum;
            }
            anna.Dispose();
            server.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
        Say($"      Je Blick über {Sighting.Clear} Bildpunkte | einzelne Fische | aus großen Schwärmen | aus kleinen | Blicke ohne, von {Looks} je Ort (am schlechtesten Ort) | ebenso, wenn der Taucher umherschwimmt | einzelne in 3 bis 10 Blöcken");
        foreach (var (kind, t) in all)
        {
            double n = t.Sites * Looks;
            Say(FormattableString.Invariant($"      {kind,-9} | {t.Sites} | {t.Fish / n,5:0.0} | {t.Shoal / n,5:0.0} | {t.Small / n,5:0.0} | {(double)t.Empty / t.Sites:0.0} ({t.Worst}) | {(double)t.Stirred / t.Sites:0.0} ({t.WorstStirred}) | {t.Around / n,4:0.0} {(t.Bad.Count > 0 ? "| " + string.Join("; ", t.Bad) : "")}"));
        }
    }
}
