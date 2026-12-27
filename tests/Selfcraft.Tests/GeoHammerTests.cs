using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Erzsuche der Kupferzeit: Geologenhammer, drei Proben für die Gegend und Abklopfen für die Nähe.</summary>
public static class GeoHammerTests
{
    private const int Top = 2; // Seite nach oben (StorageParts.FaceOf)

    private static readonly Metal[] All = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    [Test]
    public static void ThreeSamplesLieApartButInOneArea()
    {
        var a = new BlockPos(100, 60, 100);
        Assert.True(!Prospecting.TooClose([], a), "die erste Probe geht überall");
        Assert.True(Prospecting.TooClose([a], a.Offset(Prospecting.SampleGap - 1, 0, 0)), "knapp daneben ist zu nah");
        Assert.True(!Prospecting.TooClose([a], a.Offset(Prospecting.SampleGap, 0, 0)), "ab dem Abstand zählt sie");
        Assert.True(Prospecting.TooClose([a], a.Offset(0, -30, 0)), "tiefer im selben Schacht ist dieselbe Stelle");
        Assert.True(Prospecting.TooClose([a, a.Offset(20, 0, 0)], a.Offset(2, 0, 2)), "der Abstand gilt zu jeder Probe, nicht nur zur letzten");
        Assert.True(Prospecting.InSpread(a, a.X, a.Z + Prospecting.SampleSpread) && !Prospecting.InSpread(a, a.X, a.Z + Prospecting.SampleSpread + 1), "Weite der Gegend");
        Assert.True(Prospecting.StaysNear(a, new Vec3d(a.X + Prospecting.SampleSpread + 10, 0, a.Z)), "ein Umweg kostet die Reihe nicht");
        Assert.Equal((110, 104), Prospecting.Middle([a, a.Offset(20, 5, 0), a.Offset(10, -9, 12)]), "das Ergebnis gilt für die Mitte");
        for (int face = 0; face < 6; face++)
        {
            var (x, y, z) = PowerNet.Dirs[face];
            Assert.Equal((a, x, y, z), Prospecting.HitBlock(Prospecting.HitPoint(a, face)), $"Splitter fliegen von der getroffenen Seite {face}");
        }
    }

    private sealed class Rock(params BlockPos[] ore) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => ore.Contains(new BlockPos(x, y, z)) ? BlockIds.CopperOre : BlockIds.Stone;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void TappingHearsRealOreAndBetterMetalHearsFurther()
    {
        var at = new BlockPos(5, 20, -7);
        TapTone Tone(Metal m, params BlockPos[] ore) => Prospecting.ToneAt(Prospecting.NearestOre(new Rock(ore), at, Prospecting.TapRange(m)));
        for (int i = 0; i < All.Length; i++)
        {
            int range = Prospecting.TapRange(All[i]);
            Assert.True(i == 0 ? range == 6 : range > Prospecting.TapRange(All[i - 1]), $"{All[i]}: hört weiter als das Metall davor ({range})");
            Assert.Equal(TapTone.Dull, Tone(All[i]), $"{All[i]}: nichts da, dumpf");
            Assert.Equal(TapTone.Dull, Tone(All[i], at.Offset(0, -range - 1, 0)), $"{All[i]}: knapp außer Reichweite");
            Assert.Equal(TapTone.Dull, Tone(All[i], at.Offset(range, range, 0)), $"{All[i]}: eine Kugel, kein Würfel");
            Assert.Equal(TapTone.Faint, Tone(All[i], at.Offset(0, 0, range)), $"{All[i]}: am Rand");
            Assert.Equal(TapTone.Ring, Tone(All[i], at.Offset(-Prospecting.RingRange, 0, 0)), $"{All[i]}: nah");
            Assert.Equal(TapTone.Sing, Tone(All[i], at.Offset(0, Prospecting.SingRange, 0), at.Offset(range, 0, 0)), $"{All[i]}: das nächste Erz zählt");
            Assert.Equal(TapTone.Sing, Tone(All[i], at), $"{All[i]}: auf dem Erz selbst");
        }
    }

    /// <summary>Wie hell ein Klang ist (Nulldurchgänge je Sekunde, solange er laut ist) und wie lange er nachhallt (bis zu einem Zwanzigstel).</summary>
    private static (double Hz, double Seconds) Listen(Sound s, int variant)
    {
        var x = Synth.Render(s, variant);
        float peak = x.Max(MathF.Abs);
        int last = Array.FindLastIndex(x, v => MathF.Abs(v) > peak / 20);
        // den Schlag selbst (20 ms) überspringen, er ist überall gleich
        int from = System.Math.Min(Synth.Rate / 50, last / 2), crossings = 0;
        for (int i = from + 1; i <= last; i++)
            if (x[i - 1] < 0 != x[i] < 0) crossings++;
        return (crossings / 2.0 / ((last - from) / (double)Synth.Rate), last / (double)Synth.Rate);
    }

    [Test]
    public static void TheCloserTheOreTheBrighterAndLongerItRings()
    {
        var tones = Enum.GetValues<TapTone>();
        Assert.True(tones.Length == 4 && tones.Select(Sounds.Tap).Distinct().Count() == 4, "vier Antworten, vier Klänge");

        // Der Zufall eines Klangs hängt an seiner Nummer, und die verschiebt sich mit jedem Klang, der davor dazukommt. Darum hört der Test nicht nur
        // die Spielarten von heute, sondern viele: Der tiefste und kürzeste nahe Klang muss den höchsten und längsten fernen noch deutlich schlagen
        const int Seeds = 400;
        var heard = tones.Select(t =>
        {
            var all = new (double Hz, double Seconds)[Seeds];
            Parallel.For(0, Seeds, v => all[v] = Listen(Sounds.Tap(t), v));
            return all;
        }).ToArray();
        for (int i = 0; i < tones.Length; i++)
            Console.WriteLine($"        {tones[i]}: {heard[i].Min(h => h.Hz):0} bis {heard[i].Max(h => h.Hz):0} Hz, {heard[i].Min(h => h.Seconds):0.000} bis {heard[i].Max(h => h.Seconds):0.000} s");
        for (int i = 1; i < tones.Length; i++)
        {
            double hz = heard[i].Min(h => h.Hz) / heard[i - 1].Max(h => h.Hz), seconds = heard[i].Min(h => h.Seconds) / heard[i - 1].Max(h => h.Seconds);
            Console.WriteLine($"        {tones[i]} gegen {tones[i - 1]}: mindestens {hz:0.00}-mal so hoch, {seconds:0.00}-mal so lang");
            Assert.True(hz > 1.4, $"{tones[i]} ist bei jedem Startwert heller als {tones[i - 1]} ({hz:0.00}-mal)");
            Assert.True(seconds > 1.7, $"{tones[i]} klingt bei jedem Startwert länger als {tones[i - 1]} ({seconds:0.00}-mal)");
        }
    }

    [Test]
    public static void OneHammerOfEachMetal()
    {
        var stone = BlockRegistry.Get(BlockIds.Stone);
        var looks = new List<string>();
        for (int i = 0; i < All.Length; i++)
        {
            ushort id = ProspectItems.HammerOf(All[i]);
            Assert.Equal(ItemIds.CopperGeoHammer + i, (int)id, "die Kennungen stehen in Spielständen");
            Assert.Equal(All[i], ProspectItems.HammerMetal(id)!.Value, "hin und zurück");
            var tool = ItemRegistry.Tool(id)!;
            Assert.True(tool.Kind == ToolKind.GeoHammer, "ein eigenes Werkzeug");
            if (i > 0) Assert.True(tool.Durability > ItemRegistry.Tool(ProspectItems.HammerOf(All[i - 1]))!.Durability, $"{All[i]} hält länger");
            Assert.True(!BlockDrops.CanHarvest(stone, tool), "Fels löst nur die Spitzhacke");

            var smith = Forging.For(Metals.Ingot(All[i])).Single(r => r.Output.Id == id);
            Assert.True(smith.Id == id && smith.Ingots == 1 && Forging.Get(smith.Id) == smith, $"{All[i]}: am Amboss aus einem Barren, mit fester Nummer");

            // vorn die Schlagfläche, hinten die flache Schneide quer zum Stiel; jedes Metall sieht anders aus
            var parts = Models.Tool(id)!;
            Assert.True(parts.Count >= 8 && parts.Any(p => p.X0 <= 0 && p.X1 >= 0 && p.Y0 <= Models.ToolGrip && p.Y1 >= Models.ToolGrip), $"{All[i]}: ein Stiel in der Faust");
            Assert.True(parts.Max(p => p.Y1) - Models.ToolGrip > 10, "der Kopf sitzt deutlich über der Faust");
            var face = parts.MaxBy(p => p.X1);
            var blade = parts.MinBy(p => p.X0);
            Assert.True(blade.Z1 - blade.Z0 > (blade.Y1 - blade.Y0) * 2 && blade.Z1 - blade.Z0 > face.Z1 - face.Z0, $"{All[i]}: hinten flach und breit");
            Assert.True(face.Y1 - face.Y0 > (blade.Y1 - blade.Y0) * 2, $"{All[i]}: vorn eine Fläche");
            looks.Add($"{parts.Count}:{string.Join(",", parts.Select(p => p.Tile).Distinct().Order())}");
        }
        Assert.Equal(All.Length, looks.Distinct().Count(), "vier Metalle, vier Bauarten");

        var own = Recipes.All.Where(r => r.Id < Selfcraft.Core.Content.ToolHeads.FirstRecipe).ToList(); // ohne „Kopf auf Stiel“
        var first = own.Single(r => r.Output.Id == ItemIds.CopperGeoHammer);
        Assert.True(first.Tool == ToolKind.Hammer && first.Inputs.Contains(Metals.Ingot(Metal.Copper)), "der erste geht mit dem Steinschlägel, vor dem Amboss");
        Assert.True(!own.Any(r => r.Output.Id > ItemIds.CopperGeoHammer && ProspectItems.HammerMetal(r.Output.Id) is not null), "die besseren schmiedet man");
    }

    [Test]
    public static void MessagesSurviveTheTrip()
    {
        IMessage[] all =
        [
            new HammerStrikeMsg(new BlockPos(-5, 7, 900000), 3, true),
            new HammerStateMsg([], false, []),
            new HammerStateMsg([new BlockPos(1, 2, 3), new BlockPos(-9, 8, 7)], true, []),
            new HammerStateMsg([new BlockPos(1, 2, 3)], false, [0, 1, 2, 3, 4, 5, 0]),
        ];
        foreach (var msg in all)
        {
            var bytes = Protocol.Encode(msg);
            using var r = new BinaryReader(new MemoryStream(bytes, 5, bytes.Length - 5));
            Assert.Equal(msg, Protocol.Read((MessageType)bytes[4], r), $"{msg.Type}");
        }
        Assert.True((byte)MessageType.HammerStrike == 51 && (byte)MessageType.HammerState == 162, "die Nummern sind vergeben");
    }

    // ---------------- Im Spiel ----------------

    private sealed class Work : IDisposable
    {
        public readonly LampTests.Rig Rig = new();
        public readonly List<HammerStateMsg> States = new();
        public readonly List<Sound> Heard = new();
        public readonly BlockPos Feet;

        public Work() => Feet = Rig.Client.StartPosition.ToBlockPos();

        public void Pump() => Rig.Client.Poll(e =>
        {
            if (e is ClientEvent.HammerChanged h) States.Add(h.State);
            if (e is ClientEvent.Chat c) Rig.Chats.Add(c.Text);
            if (e is ClientEvent.SoundPlayed { Sound: >= Sound.RockChip and <= Sound.TapSing } s) Heard.Add(s.Sound);
        });

        /// <summary>Der oberste gewachsene Fels einer Säule (am Start unter vier Blöcken Erde), nach oben freigelegt, mindestens <paramref name="gap"/> Blöcke von den anderen.</summary>
        public BlockPos Outcrop(int gap, params BlockPos[] others)
        {
            for (int r = 0; r <= 20; r++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r) continue;
                var p = Feet.Offset(dx, 0, dz);
                if (others.Any(o => (o.X - p.X) * (o.X - p.X) + (o.Z - p.Z) * (o.Z - p.Z) < gap * gap)) continue;
                for (int y = Feet.Y + 3; y > Feet.Y - 10; y--)
                {
                    var at = new BlockPos(p.X, y, p.Z);
                    if (!Prospecting.IsHammerRock(Rig.Block(at)) || !Rig.Server.IsGrownRockForTest(at)) continue;
                    Rig.Build([.. Enumerable.Range(1, System.Math.Max(6, Feet.Y + 2 - y)).Select(i => (at.Offset(0, i, 0), BlockIds.Air))]);
                    return at;
                }
            }
            throw new Exception("kein Fels in der Nähe");
        }

        /// <summary>Oben auf den Fels treten, auch unten im Schacht: von den Füßen des Starts aus reichte der Arm nicht bis hinunter.</summary>
        public void GoTo(BlockPos rock) => Rig.Client.SendMove(new Vec3d(rock.X + 0.5, rock.Y + 1, rock.Z + 0.5), 0, 0);

        /// <summary>
        /// Ein Werkzeug in die Hand. Nicht <see cref="LampTests.Rig.Hold"/>: Das stellt Anna auf den Bauplatz 14 Blöcke über dem Start, und zweimal von dort in
        /// den Schacht zu fallen überlebt sie nicht.
        /// </summary>
        public void Hold(ushort tool)
        {
            Rig.Server.ClearInventoryForTest("Anna");
            Rig.Server.SetSlotForTest("Anna", 0, new ItemStack(tool, 1));
            Rig.Client.SelectSlot(0);
            Assert.Eventually(() => Rig.Client.Inventory[0].Id == tool, Pump, "in der Hand");
        }

        /// <summary>Ein Schlag auf den Fels unter den Füßen; wartet auf die Antwort des Servers.</summary>
        public HammerStateMsg Strike(BlockPos rock, string what)
        {
            GoTo(rock);
            Thread.Sleep((int)(Prospecting.StrikePause * 1000) + 50);
            int before = States.Count;
            Rig.Client.HammerStrike(rock, Top, false);
            Assert.Eventually(() => States.Count > before, Pump, what);
            return States[^1];
        }

        public Sound Tap(BlockPos rock, string what)
        {
            GoTo(rock);
            Thread.Sleep((int)(Prospecting.TapPause * 1000) + 50);
            int before = Heard.Count;
            Rig.Client.HammerStrike(rock, Top, true);
            Assert.Eventually(() => Heard.Count > before, Pump, what);
            return Heard[^1];
        }

        public void Dispose() => Rig.Dispose();
    }

    [Test]
    public static void ThreeStrikesTellWhatLiesBelow()
    {
        using var w = new Work();
        var server = w.Rig.Server;
        var a = w.Outcrop(0);
        var b = w.Outcrop(Prospecting.SampleGap, a);
        var c = w.Outcrop(Prospecting.SampleGap, a, b);
        w.Hold(ItemIds.CopperGeoHammer);
        w.Rig.Chats.Clear(); // der Gruß beim Betreten der Welt

        var s = w.Strike(a, "erste Probe");
        Assert.True(!s.Bounced && s.Samples.SequenceEqual([a]) && s.Levels.Length == 0 && w.Heard[^1] == Sound.RockChip, "eine Probe, noch kein Ergebnis");
        ushort rock = w.Rig.Block(a);
        s = w.Strike(a, "dieselbe Stelle");
        Assert.True(s.Bounced && s.Samples.Length == 1 && w.Heard[^1] == Sound.RockBounce, "zweimal dieselbe Stelle: der Hammer prallt ab");
        s = w.Strike(b, "zweite Probe");
        Assert.True(!s.Bounced && s.Samples.SequenceEqual([a, b]) && server.LastSampleForTest("Anna") is null, "zwei Proben, noch nichts gemeldet");
        s = w.Strike(c, "dritte Probe");
        var (x, z) = Prospecting.Middle([a, b, c]);
        var levels = server.TracesForTest(x, z);
        Assert.True(s.Samples.Length == 3 && s.Levels.SequenceEqual(levels), "das Ergebnis gilt für die Mitte der drei Stellen");
        Assert.True(levels.Any(l => l > 0), "in dieser Welt liegt am Start etwas in der Nähe, sonst prüft das hier nichts");
        var sample = server.LastSampleForTest("Anna")!;
        Assert.True(sample.Source == SampleSource.Hammer && (sample.X, sample.Z) == (x, z) && sample.Levels.SequenceEqual(levels), "Probe für die Karte");
        Assert.True(w.Rig.Block(a) == rock && w.Rig.Client.Inventory[0].Data == 3, $"der Block bleibt stehen, drei Schläge Abnutzung, Abprallen kostet nichts ({w.Rig.Client.Inventory[0].Data})");

        s = w.Strike(a, "nächste Reihe");
        Assert.True(!s.Bounced && s.Samples.SequenceEqual([a]) && s.Levels.Length == 0, "nach dem Ergebnis beginnt eine neue Reihe");

        // zu lange gewartet: die Reihe verfällt, das Spiel erfährt es ohne eine Meldung im Chat
        w.States.Clear();
        server.AgeHammerSamplesForTest("Anna", Prospecting.SampleWait + 1);
        Assert.Eventually(() => w.States.Any(m => m.Samples.Length == 0), w.Pump, "die Reihe verfällt nach der Zeit");
        // zu weit gegangen: ebenso
        w.Strike(a, "wieder die erste");
        w.States.Clear();
        for (int i = 1; i <= 3; i++) w.Rig.Client.SendMove(new Vec3d(a.X + 0.5 + i * 30, w.Feet.Y + 1, a.Z + 0.5), 0, 0);
        Assert.Eventually(() => w.States.Any(m => m.Samples.Length == 0), w.Pump, "die Reihe verfällt, wenn man die Gegend verlässt");
        Assert.Equal("", string.Join(" | ", w.Rig.Chats), "alles ohne Text");
    }

    [Test]
    public static void TheServerChecksEveryStrike()
    {
        using var w = new Work();
        var server = w.Rig.Server;
        var a = w.Outcrop(0);
        var b = w.Outcrop(Prospecting.SampleGap, a);

        void Ignored(BlockPos pos, int face, bool tap, string what)
        {
            Thread.Sleep((int)(Prospecting.TapPause * 1000) + 50);
            w.Pump();
            (int states, int heard) = (w.States.Count, w.Heard.Count);
            w.Rig.Client.HammerStrike(pos, face, tap);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 350) { w.Pump(); Thread.Sleep(10); }
            Assert.True(w.States.Count == states && w.Heard.Count == heard, what);
        }

        w.Hold(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        w.GoTo(a);
        Ignored(a, Top, false, "mit der Spitzhacke schlägt man keine Probe");
        Ignored(a, Top, true, "und klopft auch nichts ab");
        w.Hold(ItemIds.CopperGeoHammer);
        w.GoTo(a);
        Ignored(a.Offset(0, -3, 0), Top, true, "die Seite liegt nicht frei");
        Ignored(a.Offset(0, 1, 0), Top, false, "Luft");
        w.Rig.Client.SendMove(new Vec3d(a.X + 12.5, w.Feet.Y + 1, a.Z + 0.5), 0, 0);
        Ignored(a, Top, false, "außer Reichweite");

        // Tempo: zwei Schläge gleich nacheinander zählen als einer
        w.GoTo(b);
        w.Strike(b, "ein Schlag");
        int states = w.States.Count;
        Thread.Sleep((int)(Prospecting.StrikePause * 1000) + 50);
        for (int i = 0; i < 4; i++) w.Rig.Client.HammerStrike(b, Top, false);
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (wait.ElapsedMilliseconds < 350) { w.Pump(); Thread.Sleep(10); }
        Assert.Equal(states + 1, w.States.Count, "vier Schläge auf einmal sind einer");

        // gesetzter Stein verrät nichts über die Gegend
        var wall = a.Offset(0, 1, 0);
        w.Rig.Build((wall, BlockIds.Stone));
        Assert.True(w.Strike(wall, "gesetzter Stein").Bounced, "an gesetztem Stein prallt der Hammer ab");
    }

    [Test]
    public static void TappingAnswersFromTheRealRock()
    {
        using var w = new Work();
        var server = w.Rig.Server;
        // ein eigener Klotz Fels hoch in der Luft: ringsum ist kein Erz, das stören könnte
        var o = w.Rig.O.Offset(0, 14, 0);
        w.Rig.Build([.. from x in Enumerable.Range(0, 2) from y in Enumerable.Range(0, 11) select (o.Offset(x, -y, 0), BlockIds.Stone)]);
        void On(ushort hammer)
        {
            w.Rig.Hold(hammer, 1);
            w.Rig.Client.SendMove(new Vec3d(o.X + 0.5, o.Y + 1, o.Z + 0.5), 0, 0);
        }
        Sound Tap(string what)
        {
            Thread.Sleep((int)(Prospecting.TapPause * 1000) + 50);
            int before = w.Heard.Count;
            w.Rig.Client.HammerStrike(o, Top, true);
            Assert.Eventually(() => w.Heard.Count > before, w.Pump, what);
            return w.Heard[^1];
        }
        On(ItemIds.CopperGeoHammer);
        Assert.Equal(Sound.TapDull, Tap("leer"), "kein Erz: dumpf");
        w.Rig.Build((o.Offset(0, -8, 0), BlockIds.CopperOre));
        Assert.Equal(Sound.TapDull, Tap("tief"), "Kupfer hört keine acht Blöcke weit");
        On(ItemIds.BronzeGeoHammer);
        Assert.Equal(Sound.TapFaint, Tap("Bronze"), "Bronze schon");
        On(ItemIds.CopperGeoHammer);
        w.Rig.Build((o.Offset(0, -Prospecting.RingRange, 0), BlockIds.CopperOre));
        Assert.Equal(Sound.TapRing, Tap("nah"), "nah: es klingt");
        w.Rig.Build((o.Offset(1, -1, 0), BlockIds.CopperOre));
        Assert.Equal(Sound.TapSing, Tap("daneben"), "gleich dahinter: es singt");
        Assert.True(w.Rig.Client.Inventory[0].Data == 2 && w.States.Count == 0 && server.LastSampleForTest("Anna") is null, "Abklopfen nutzt ab, gibt aber keine Probe");
    }
}
