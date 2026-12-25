using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Führseil (<see cref="Draft.LeadPath"/>): Es hängt durch, liegt auf dem Boden und taucht nirgends darunter, auch nicht an Stufen und am Hang.</summary>
public static class LeadTests
{
    /// <summary>Land, dessen Oberkante nur von x abhängt (ganze Blöcke), darauf wahlweise Schnee.</summary>
    private sealed class Land(Func<int, int> top, bool snow = false) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y < top(x) ? BlockIds.Stone : snow && y == top(x) ? BlockIds.SnowLayer : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
        public double Surface(double x) => top((int)System.Math.Floor(x)) + (snow ? 2 / 16.0 : 0);
    }

    /// <summary>
    /// Prüft jedes Stück der Linie in feinen Schritten und liefert, welcher Teil des Seils am Boden aufliegt. <paramref name="reaches"/>: Das Seil
    /// kommt mit seiner Länge über den Weg und darf dann nicht länger gezeichnet werden.
    /// </summary>
    private static double Check(string what, Land land, Vec3d ring, Vec3d hand, bool reaches = true)
    {
        var path = Draft.LeadPath(land, ring, hand);
        Assert.True((path[0] - ring).Length < 0.05 && (path[^1] - hand).Length < 0.05, $"{what}: beginnt am Ring und endet in der Faust");
        double deepest = double.MaxValue, lying = 0, all = 0;
        for (int i = 0; i + 1 < path.Length; i++)
        {
            var step = path[i + 1] - path[i];
            for (int k = 0; k <= 10; k++)
            {
                var p = path[i] + step * (k / 10.0);
                double over = p.Y - land.Surface(p.X);
                deepest = System.Math.Min(deepest, over);
                all += step.Length / 11;
                if (over < Draft.LeadLift + 0.01) lying += step.Length / 11;
            }
        }
        double most = System.Math.Max(Draft.LeadLength, (hand - ring).Length * 1.012); // weiter weg spannt es sich
        Assert.True(!reaches || Draft.LengthOf(path) <= most + 0.05, $"{what}: {Draft.LengthOf(path):0.00} Blöcke Seil, es gibt nur {most:0.00}");
        Assert.True(deepest >= Draft.LeadHalf, $"{what}: Seilmitte {deepest:0.000} über dem Boden, das Seil ist halb {Draft.LeadHalf:0.000} dick");
        return lying / all;
    }

    [Test]
    public static void LeadLiesOnTheGroundAndNeverUnderIt()
    {
        var flat = new Land(_ => 10);
        // Ring und Faust wie im Spiel: der Kopf der Kuh auf 1,1, beim Fressen fast am Boden, die Faust eines Mitspielers auf 0,95, die eigene auf 1,26
        double near = Check("dicht beieinander", flat, new(0.3, 11.1, 0.5), new(1.6, 10.95, 0.7));
        double graze = Check("Kuh frisst", flat, new(0.3, 10.06, 0.5), new(1.9, 10.95, 0.7));
        double far = Check("Seil gespannt", flat, new(0.3, 11.1, 0.5), new(5.1, 11.26, 0.9));
        Assert.True(near > 0.2 && graze > 0.3 && far == 0, $"am Boden liegen {near:P0}, {graze:P0} und {far:P0}");
        Check("Schnee", new Land(_ => 10, snow: true), new(0.3, 10.2, 0.5), new(1.9, 10.95, 0.7));
    }

    [Test]
    public static void LeadFollowsStepsAndSlopes()
    {
        foreach (double shift in new[] { 0, 0.13, 0.37, 0.5, 0.77 })
        {
            // die Hand steht höher, die Hand steht tiefer, dazwischen eine Stufe
            Check($"Stufe hoch, {shift}", new Land(x => x < 1 ? 10 : 11), new(shift - 0.4, 10.1, 0.5), new(1.4 + shift, 11.95, 0.6));
            Check($"Stufe runter, {shift}", new Land(x => x < 1 ? 11 : 10), new(shift - 0.4, 12.1, 0.5), new(1.4 + shift, 10.95, 0.6));
            Check($"Hang hinauf, {shift}", new Land(x => 10 + x), new(0.2 + shift, 10 + System.Math.Floor(0.2 + shift) + 1.1, 0.5), new(2.6 + shift, 10 + System.Math.Floor(2.6 + shift) + 0.95, 0.6));
            Check($"Hang hinab, {shift}", new Land(x => 20 - x), new(0.2 + shift, 20 - System.Math.Floor(0.2 + shift) + 0.1, 0.5), new(2.6 + shift, 20 - System.Math.Floor(2.6 + shift) + 0.95, 0.6));
            Check($"Mulde, {shift}", new Land(x => x == 1 ? 8 : 10), new(0.4, 11.1, 0.5), new(2.2 + shift, 10.95, 0.6));
            Check($"Mauer dazwischen, {shift}", new Land(x => x == 1 ? 12 : 10), new(0.4, 11.1, 0.5), new(2.2 + shift, 10.95, 0.6), reaches: false);
        }
    }
}
