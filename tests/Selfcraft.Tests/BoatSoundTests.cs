using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wann ein Boot welchen Klang macht, allein aus dem, was man von ihm sieht. Ob die Klänge selbst sauber sind, prüft <see cref="SoundTests"/>.</summary>
public static class BoatSoundTests
{
    private const double Dt = 1 / 60.0;
    private static readonly Wind Still = new(0, 0.1);

    private sealed class Listener(BoatKind kind)
    {
        public readonly BoatView Boat = new(1, kind, default, 0);
        public readonly Dictionary<Sound, int> Heard = [];
        private BoatNoise? _noise;
        private double _t;

        public BoatNoise Noise => _noise ??= new BoatNoise(Boat, new Random(5));

        /// <summary>Ein fremdes Boot, wie es der Server meldet: 20-mal je Sekunde, dazwischen gleitet es im Bild.</summary>
        public void Run(double seconds, double speed, bool rows = false, in Wind wind = default, bool manned = true, BoatFlags flags = default, float power = 1, double yaw = 0)
        {
            Boat.Apply(new BoatStateMsg(1, flags, (byte)Boat.Def.Steps.Length, 0, power, 1, 0, [.. Boat.Def.Seats.Select((_, i) => manned && i == 0 ? 7 : 0)]));
            for (int i = 0; i < seconds / Dt; i++)
            {
                if (i % 3 == 0)
                {
                    float stroke = rows ? (float)(_t / Selfcraft.Core.Physics.BoatBody.StrokeSeconds % 1) : 0;
                    Boat.Hear(new BoatMoveMsg(1, Boat.Position, (float)yaw, (float)speed, 0, 0, stroke, 0));
                }
                Boat.Glide(Dt);
                Noise.Step(wind.Strength > 0 ? wind : Still, Dt, (s, gain, pitch) =>
                {
                    Assert.True(gain is > 0 and <= 1.01f && pitch is > 0.5f and < 1.6f, $"{s}: Lautstärke {gain:0.00}, Höhe {pitch:0.00}");
                    Heard[s] = Heard.GetValueOrDefault(s) + 1;
                });
                _t += Dt;
            }
        }

        public float Level(Sound s) => Noise.Loops.FirstOrDefault(l => l.Sound == s).Gain;
        public int Count(Sound s) => Heard.GetValueOrDefault(s);
    }

    [Test]
    public static void AStrokeIsHeardOncePerPull()
    {
        foreach (var (kind, sound) in new[] { (BoatKind.Raft, Sound.PaddleStroke), (BoatKind.RowBoat, Sound.OarStroke), (BoatKind.Barge, Sound.OarStroke) })
        {
            var l = new Listener(kind);
            l.Run(12.5, l.Boat.Def.Speed, rows: true);
            Assert.True(l.Count(sound) is >= 9 and <= 11, $"{l.Boat.Def.Name}: {l.Count(sound)} Schläge bei zehn Zügen");
            int before = l.Count(sound);
            l.Run(5, 0);
            Assert.True(l.Count(sound) - before <= 1, "wer nicht rudert, ist nicht zu hören");
        }
    }

    [Test]
    public static void WaterAlongTheHullFollowsTheSpeed()
    {
        foreach (var def in Boats.All)
        {
            var l = new Listener(def.Kind);
            l.Run(3, 0, manned: false);
            Assert.True(l.Noise.Loops.All(x => x.Gain == 0) && l.Heard.Count == 0, $"{def.Name}: leer und still");
            l.Run(3, 1.5);
            float slow = l.Level(Sound.LoopHull);
            if (def.Hovers) // schwebt: kein Wasser am Rumpf, dafür Gebläse und Luftschraube
            {
                Assert.True(slow == 0 && l.Level(Sound.LoopBoatMotor) > 0.4f && l.Level(Sound.LoopFoils) > 0.4f, $"{def.Name}: das Gebläse läuft");
                continue;
            }
            l.Run(3, System.Math.Min(def.Speed, 5));
            Assert.True(slow > 0.05f && l.Level(Sound.LoopHull) > slow + 0.1f, $"{def.Name}: schneller plätschert lauter ({slow:0.00}, {l.Level(Sound.LoopHull):0.00})");
        }
    }

    [Test]
    public static void EnginesRunWhileSomeoneSteers()
    {
        var steam = new Listener(BoatKind.Steamer);
        steam.Run(3, 0);
        float idle = steam.Level(Sound.LoopBoatSteam);
        steam.Run(3, 8.5);
        Assert.True(idle > 0.2f && steam.Level(Sound.LoopBoatSteam) > idle + 0.3f, "die Maschine stampft, in Fahrt lauter");
        steam.Run(3, 8.5, power: 0);
        Assert.Equal(0f, steam.Level(Sound.LoopBoatSteam), "ohne Dampf steht sie");
        steam.Run(3, 0, manned: false);
        Assert.Equal(0f, steam.Level(Sound.LoopBoatSteam), "ohne Mann am Rad auch");

        var foil = new Listener(BoatKind.Foil);
        foil.Run(3, 4);
        Assert.True(foil.Level(Sound.LoopBoatMotor) > 0.3f && foil.Level(Sound.LoopFoils) == 0 && foil.Level(Sound.LoopHull) > 0.5f, "langsam: der Motor summt, der Rumpf liegt im Wasser");
        foil.Run(3, 15.5);
        Assert.True(foil.Level(Sound.LoopFoils) > 0.9f && foil.Level(Sound.LoopHull) < 0.05f, "in voller Fahrt rauschen nur die Tragflügel");
        foreach (var kind in new[] { BoatKind.Raft, BoatKind.RowBoat, BoatKind.SailBoat })
        {
            var l = new Listener(kind);
            l.Run(2, 3);
            Assert.True(l.Noise.Loops.All(x => x.Sound == Sound.LoopHull), $"{l.Boat.Def.Name} hat keinen Motor");
        }
    }

    [Test]
    public static void SailsFlapOnlyAgainstTheWind()
    {
        var wind = new Wind(0, 1);
        int Flaps(double yaw, in Wind w, BoatFlags flags)
        {
            var l = new Listener(BoatKind.SailBoat);
            l.Run(6, 1, wind: w, flags: flags, yaw: yaw);
            return l.Count(Sound.SailFlap);
        }
        Assert.True(Flaps(System.Math.PI, wind, BoatFlags.Sail) > 8, "gegen den Wind schlägt das Tuch");
        Assert.Equal(0, Flaps(1.2, wind, BoatFlags.Sail), "quer zum Wind steht es");
        Assert.Equal(0, Flaps(System.Math.PI, wind, default), "eingeholt ist es still");
        Assert.Equal(0, Flaps(System.Math.PI, new Wind(0, 0.1), BoatFlags.Sail), "in der Flaute hängt es");
        // was zieht, schlägt nicht
        for (double a = 0; a < System.Math.PI; a += 0.1)
            Assert.True(BoatNoise.Flutter(wind, a) < 0.15 || Winds.SailPush(wind.From(a), 1) < 0.15, $"bei {a:0.0} zieht und schlägt es zugleich");
    }

    [Test]
    public static void KnocksAreHeardOnce()
    {
        var l = new Listener(BoatKind.RowBoat);
        l.Run(2, 4.5);
        l.Run(2, 0);
        Assert.Equal(1, l.Count(Sound.HullKnock), "ein Anstoß");
        Assert.Equal(0, l.Count(Sound.StepMetal), "Holz klingt nicht nach Blech");
        var steel = new Listener(BoatKind.Electric);
        steel.Run(2, 9);
        steel.Run(1, 0);
        Assert.True(steel.Count(Sound.HullKnock) == 1 && steel.Count(Sound.StepMetal) == 1, "Stahl schon");
        // am Ufer entlang schrammen: ein Stoß, danach kein Trommeln
        var scrape = new Listener(BoatKind.RowBoat);
        int knocks = 0;
        for (int i = 0; i < 120; i++)
        {
            scrape.Boat.Hear(new BoatMoveMsg(1, default, 0, i % 2 == 0 ? 3 : 1, 0, 0, 0, 0));
            scrape.Noise.Step(Still, Dt, (s, _, _) => knocks += s == Sound.HullKnock ? 1 : 0);
        }
        Assert.Equal(1, knocks, "schrammen");
    }

    [Test]
    public static void EveryPartHasItsSound()
    {
        foreach (var def in Boats.All)
        foreach (var step in def.Steps)
            Assert.True(BoatNoise.Building(step.Item) is Sound.BoatHammer or Sound.AnvilHit or Sound.SailFlap or Sound.ClayPat, $"{def.Name}, {step.Name}");
        Assert.Equal(Sound.BoatHammer, BoatNoise.Building(BlockIds.Planks), "Bretter");
        Assert.Equal(Sound.AnvilHit, BoatNoise.Building(ItemIds.SteelPlate), "Stahlplatte");
        Assert.Equal(Sound.SailFlap, BoatNoise.Building(ItemIds.Sailcloth), "Segeltuch");
        Assert.Equal(Sound.ClayPat, BoatNoise.Building(ItemIds.Tallow), "Talg");
    }
}
