using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erzsuche: die gemeinsame Regel, wie stark sich ein Erz an einer Stelle verrät.</summary>
public static class OreTracesTests
{
    private static readonly int C = WorldConstants.WorldCenter;

    [Test]
    public static void TheHighestLevelLiesOnTheDepositAndItFadesOutward()
    {
        var gen = new TerrainGenerator(4711);
        int seen = 0;
        foreach (var d in gen.DepositsNear(C, C, 900).Take(40))
        {
            int kind = OreTraces.KindOf(d.Kind);
            Assert.Equal(OreTraces.MaxLevel, (int)OreTraces.At(gen, d.X, d.Z)[kind], $"{d.Kind} bei {d.X},{d.Z}: genau darüber");
            // nur dieses eine Lager zählt: alle anderen gelten als leer
            int last = OreTraces.MaxLevel;
            const int away = 2 * TerrainGenerator.FieldRadius + 2 * TerrainGenerator.BodyReach + 260; // einmal quer durch das Feld und aus seiner Reichweite
            for (int step = 0; step <= away; step += 4)
            {
                int level = OreTraces.At(gen, d.X + step, d.Z, other => other != d)[kind];
                Assert.True(level <= last, $"{d.Kind}: Stufe steigt beim Weggehen wieder ({last} → {level} bei {step})");
                last = level;
            }
            Assert.Equal(0, last, $"{d.Kind}: weit weg keine Spur");
            seen++;
        }
        Assert.True(seen >= 20, $"genug Lager geprüft ({seen})");
    }

    [Test]
    public static void FollowingTheLevelLeadsToADeposit()
    {
        // So sucht der Spieler: vier Proben ringsum, der höchsten Stufe nach, bei Gleichstand geradeaus weiter. Von weitem große Schritte zum
        // Feld, im Feld kleinere zum Lager. Die Karte merkt sich die Proben, darum geht er nicht dorthin zurück, wo er schon stand; ist es
        // ringsum schwächer oder alles schon abgesucht, liegt das Lager näher als ein Schritt, und er probt enger.
        int tries = 0, found = 0, stops = 0;
        foreach (long seed in (long[])[99, 4711, 12345])
        {
            var gen = new TerrainGenerator(seed);
            var rng = new Random(5);
            for (int i = 0; i < 30; i++)
            {
                int x = C + rng.Next(-1500, 1500), z = C + rng.Next(-1500, 1500), dir = rng.Next(4), narrow = 1;
                var been = new List<(int X, int Z)>();
                for (int n = 0; n < 60 && OreTraces.At(gen, x, z)[0] < OreTraces.MaxLevel; n++)
                {
                    stops++;
                    been.Add((x, z));
                    int here = OreTraces.At(gen, x, z)[0], step = Math.Max(2, here switch { >= 4 => 6, 3 => 12, 2 => OreTraces.Reach[2], _ => OreTraces.FieldReach[^1] / 2 } / narrow);
                    int Level(int k) => OreTraces.At(gen, x + Dx[k] * step, z + Dz[k] * step)[0];
                    bool Known(int k) => been.Any(b => Math.Abs(b.X - x - Dx[k] * step) + Math.Abs(b.Z - z - Dz[k] * step) < step / 2);
                    int best = Enumerable.Range(0, 4).OrderByDescending(k => Level(k) * 2 + (k == dir ? 1 : 0) - (Known(k) ? 99 : 0)).First(), there = Level(best);
                    if (here > 0 && (there < here || Known(best)) && step > 2) { narrow *= 2; continue; }
                    if (there > here) narrow = 1;
                    dir = best;
                    x += Dx[best] * step;
                    z += Dz[best] * step;
                }
                tries++;
                if (OreTraces.At(gen, x, z)[0] == OreTraces.MaxLevel) found++;
            }
        }
        Console.WriteLine($"    {found} von {tries} Suchen enden auf einem Kupferlager, im Mittel nach {stops / (double)tries:0} Stellen");
        Assert.True(found >= tries * 0.95, $"wer der Stufe folgt, findet das Lager ({found}/{tries})");
    }

    private static readonly int[] Dx = [1, 0, -1, 0], Dz = [0, 1, 0, -1];

    [Test]
    public static void WeakTracesPointToAFieldStrongOnesToADeposit()
    {
        // Keine Fehlanzeige: Zu jeder Stufe gibt es das, wovon sie spricht, und wo etwas liegt, zeigt sie es auch
        var gen = new TerrainGenerator(4711);
        var rng = new Random(8);
        const int n = 400;
        var counts = new int[OreScan.Kinds.Length, OreTraces.MaxLevel + 1];
        for (int i = 0; i < n; i++)
        {
            int x = C + rng.Next(-2500, 2500), z = C + rng.Next(-2500, 2500);
            var levels = OreTraces.At(gen, x, z);
            for (int k = 0; k < levels.Length; k++) counts[k, levels[k]]++;
            foreach (var kind in TerrainGenerator.FieldKinds)
            {
                int ore = OreTraces.KindOf(kind);
                // Alle Lager, die die Welt an dieser Stelle hat: die bisherigen und die zusätzlichen Fundstellen
                var lodes = gen.DepositsNear(x, z, 100).Concat(gen.ExtraOresIn(x - 100, z - 100, x + 100, z + 100)).Where(d => d.Kind == kind).ToList();
                double deposit = lodes.Where(d => !d.Nest && !d.Faint).Select(d => d.EdgeDistance(x, z)).DefaultIfEmpty(9999).Min();
                // Die kleinen zusätzlichen Linsen: so nah wie ein Nest, und erst als Lager (ab Stufe 3)
                double faint = lodes.Where(d => d.Faint).Select(d => d.EdgeDistance(x, z)).DefaultIfEmpty(9999).Min();
                double nest = lodes.Where(d => d.Nest).Select(d => d.EdgeDistance(x, z)).DefaultIfEmpty(9999).Min();
                double field = gen.FieldsNear(x, z, 400).Where(f => f.Kind == kind && f.Deposits.Length > 0)
                    .Select(f => Math.Sqrt(Math.Pow(x - f.X, 2) + Math.Pow(z - f.Z, 2)) - f.Radius).DefaultIfEmpty(9999).Min();
                string at = $"{kind} bei {x} {z}: Stufe {levels[ore]}, Lager {deposit:0}, Nest {nest:0}, Feld {field:0}";
                int want = Math.Max(field <= OreTraces.FieldReach[0] ? 2 : field <= OreTraces.FieldReach[1] ? 1 : 0,
                    Math.Max(Math.Max(deposit <= 0 ? 5 : deposit <= OreTraces.Reach[1] ? 4 : deposit <= OreTraces.Reach[2] ? 3 : 0,
                        faint <= 0 ? 5 : faint <= OreTraces.NestReach[1] ? 4 : faint <= OreTraces.NestReach[2] ? 3 : 0),
                        nest <= 0 ? 5 : nest <= OreTraces.NestReach[1] ? 4 : nest <= OreTraces.NestReach[2] ? 3 : nest <= OreTraces.NestReach[3] ? 2 : nest <= OreTraces.NestReach[4] ? 1 : 0));
                // Schwefel kommt aus Pyrit und aus den Krusten in Höhlen; die zählen wie Salpeter immer
                int crust = kind != DepositKind.Pyrite ? 0 : gen.SulfurNear(x, z, OreTraces.Reach[^1]).Select(p => (int)OreTraces.LevelAt(Math.Sqrt(Math.Pow(x - p.X, 2) + Math.Pow(z - p.Z, 2)) - p.Radius)).DefaultIfEmpty(0).Max();
                Assert.Equal(Math.Max(want, crust), (int)levels[ore], at);
                // ausgeräumt: weder Lager noch Feld melden sich noch
                Assert.Equal(crust, (int)OreTraces.At(gen, x, z, _ => true)[ore], $"{kind}: leere Lager zählen nicht mehr");
            }
        }
        for (int k = 0; k < OreScan.Kinds.Length; k++)
        {
            Console.WriteLine($"    {OreScan.Kinds[k].Name}: " + string.Join(" / ", Enumerable.Range(0, OreTraces.MaxLevel + 1).Select(l => $"{100 * counts[k, l] / n} %")));
            // Krusten sitzen in jeder Höhle unter Land, und um die Weltmitte ist überall Land: Da sagt erst eine höhere Stufe etwas
            int least = k == OreScan.Sulfur || OreScan.Kinds[k].Name == "Salpeter" ? n / 50 : n / 20;
            Assert.True(counts[k, 0] < n && counts[k, 0] > least, $"{OreScan.Kinds[k].Name} verrät sich irgendwo und nicht überall");
        }
        // Eine schwache Spur sagt etwas: Sie liegt weder überall noch fast nirgends
        foreach (int k in (int[])[OreScan.Copper, OreScan.Tin, OreScan.Iron, OreScan.Coal, OreScan.Zinc, OreScan.Bismuth, OreScan.Lead])
            Assert.True(counts[k, 1] + counts[k, 2] is > n / 10 and < n * 3 / 4, $"{OreScan.Kinds[k].Name}: Spur eines Felds an {100 * (counts[k, 1] + counts[k, 2]) / n} % der Orte");
    }

    /// <summary>An den echten Flüssen der Welt: Die Pfanne zeigt nie weniger als trockener Sand, oft mehr, und braucht dafür keine spürbare Zeit.</summary>
    [Test]
    public static void ThePanReadsTheRealRivers()
    {
        int places = 0, richer = 0;
        double slowest = 0;
        foreach (int seed in new[] { 4711, 20261224 })
        {
            var gen = new TerrainGenerator(seed);
            for (int z = C - 1500; z <= C + 1500; z += 60)
            for (int x = C - 1500; x <= C + 1500; x += 60)
            {
                if (!gen.IsRiver(x, z)) continue;
                OreTraces.At(gen, x, z);
                gen.Upstream(x, z, OreTraces.StreamReach);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                byte[] pan = OreTraces.ForPan(gen, x, z);
                slowest = System.Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                byte[] still = OreTraces.At(gen, x, z);
                Assert.True(pan.Zip(still).All(p => p.First >= p.Second), $"{x},{z}: der Fluss zeigt weniger als trockener Sand");
                places++;
                if (pan.Zip(still).Any(p => p.First > p.Second)) richer++;
            }
        }
        Console.WriteLine($"    Pfanne im Fluss: {places} Stellen, an {100 * richer / System.Math.Max(1, places)} % bringt das Wasser etwas mit, langsamste {slowest:0.0} ms");
        Assert.True(places > 60 && richer > places / 5, $"{richer} von {places} Stellen zeigen etwas von oben");
        var land = new TerrainGenerator(4711);
        for (int i = 0, seen = 0; seen < 20; i++)
        {
            int x = C + i * 37 % 900, z = C - i * 53 % 900;
            if (land.Upstream(x, z, 10).Count > 0) continue;
            seen++;
            Assert.True(OreTraces.ForPan(land, x, z).SequenceEqual(OreTraces.At(land, x, z)), "abseits vom Fluss wie immer");
        }
    }

    [Test]
    public static void ARiverCarriesGrainsDownstream()
    {
        // Der Fluss fließt gerade am Lager vorbei nach Osten; gewaschen wird unterhalb
        var gen = new TerrainGenerator(4711);
        var d = gen.DepositsNear(C, C, 2500).First(d => d.Kind == DepositKind.Tin && !d.Nest);
        int last = OreTraces.MaxLevel;
        for (int way = 0; way <= OreTraces.StreamReach + 60; way += 20)
        {
            int x = d.X + way;
            var upstream = Enumerable.Range(1, 40).Select(i => (x - i * 16, d.Z, i * 16.0));
            byte[] still = OreTraces.At(gen, x, d.Z), stream = OreTraces.InStream(gen, x, d.Z, upstream);
            Assert.True(Enumerable.Range(0, still.Length).All(k => stream[k] >= still[k]), "ein Fluss zeigt nie weniger als trockener Sand");
            Assert.True(stream[OreScan.Saltpeter] == still[OreScan.Saltpeter] && stream[OreScan.Salt] == still[OreScan.Salt], "was sich löst, wandert nicht mit");
            int alone = OreTraces.InStream(gen, x, d.Z, upstream, other => other != d)[OreScan.Tin];
            Assert.True(alone <= last, $"flussabwärts wird die Spur schwächer ({last} → {alone} nach {way} Blöcken)");
            if (way is > 60 and < OreTraces.StreamReach - 40) Assert.True(alone >= 1, $"nach {way} Blöcken noch Körner vom Lager");
            last = alone;
        }
        Assert.Equal(0, OreTraces.CarriedLevel(OreTraces.StreamReach), "am Ende ist nichts mehr da");
        Assert.Equal(OreTraces.MaxLevel - 1, OreTraces.CarriedLevel(0), "dicht unterhalb fast wie am Lager selbst");
        // gegen den Strom sagt der Fluss nichts über das, was unterhalb liegt
        Assert.True(OreTraces.InStream(gen, d.X - 600, d.Z, [], other => other != d)[OreScan.Tin] <= OreTraces.At(gen, d.X - 600, d.Z, other => other != d)[OreScan.Tin], "flussaufwärts nichts Neues");
    }
}
