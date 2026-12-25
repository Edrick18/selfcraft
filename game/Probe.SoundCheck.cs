using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>Kommt jeder Klang so laut heraus, wie es in <see cref="Sounds.Level"/> steht? Einzeln gespielt, aufgenommen und gemessen; dazu, was Laden und Abspielen kosten.</summary>
public partial class Probe
{
    private async Task SoundCheck(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        await Until(() => SoundBank.Report.Seconds > 0, 60, "alle Klänge fertig");
        var report = SoundBank.Report;
        Note($"Klänge: {report.Recorded} aus Dateien, {report.Computed} berechnet, fertig nach {report.Seconds:0.0} s, {report.Late}-mal war einer noch nicht da");

        // Eine stille Kammer im Fels; die Landschaft schweigt
        var room = new BlockPos((int)home.X, 24, (int)home.Z);
        var dug = new List<(BlockPos, ushort)>();
        for (int a = -3; a <= 3; a++)
        for (int b = -3; b <= 3; b++)
        for (int up = -1; up <= 4; up++)
            dug.Add((room.Offset(a, up, b), up is -1 or 4 || Math.Abs(a) == 3 || Math.Abs(b) == 3 ? BlockIds.Granite : BlockIds.Air));
        server.SetBlocks([.. dug]);
        s.Audio.Steady = true; // die Pegel gegen die Tabelle, ohne Streuung
        Node[] loud = s.Listening;
        foreach (var node in loud) node.ProcessMode = ProcessModeEnum.Disabled;
        foreach (var bed in new[] { Sound.LoopRain, Sound.LoopWind, Sound.LoopRoof, Sound.LoopCanopy, Sound.LoopFoliage, Sound.LoopNeedles, Sound.LoopUnder }) s.Audio.SetBed(bed, 0);
        try
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {room.X + 0.5} {room.Y} {room.Z + 0.5}"));
            await Seconds(5);
            s.Audio.Outside = 1; // die Pegel zuerst ohne Raum
            AudioBuses.Reverb(Echo.None);
            AudioBuses.Window(Acoustics.OpenHz);
            FullVolume();
            var (still, rate) = await Record(1);
            Note($"Stille: {Loudness.Of(still, rate, 2):0.0} LUFS, Mischrate {rate} Hz");

            var recorded = Enum.GetValues<Sound>().Where(x => SoundBank.Known(x) && SoundBank.IsRecorded(x)).ToList();
            Sound[] computed = [Sound.StepStone, Sound.BreakWood, Sound.CallWolf, Sound.BirdTit, Sound.Owl, Sound.Thunder, Sound.ItemWood, Sound.CallBear, Sound.DoorOpen];
            var heard = new List<(Sound Sound, double Off)>();
            string others = ""; // was dazwischenklang: Dann gilt die Messung nicht
            foreach (var sound in recorded.Where((x, i) => i % Math.Max(1, recorded.Count / 24) == 0 || x > Sound.KnapPlace).Concat(computed.Where(c => !recorded.Contains(c))).Where(x => !Sounds.Info(x).Loop))
            {
                var level = new List<double>();
                double own = await Hear(() => s.Audio.PlayOwn(sound)), placed = await Hear(() => s.Audio.Play(sound, s.Player.WorldPosition + new Vec3d(-1.2, 1.6, 0)));
                async Task<double> Hear(Action play)
                {
                    double got = 0, lasts = 1, whole = Math.Min(24, SoundBank.Longest(sound)) + 0.5; // ferner Donner ist oft erst nach zehn Sekunden am lautesten
                    for (int go = 0; go < 3; go++)
                    {
                        var before = new Dictionary<Sound, int>(s.Audio.Played);
                        var record = Record(whole);
                        play();
                        lasts = s.Audio.Latest?.Seconds ?? 1;
                        got = Loudness.Of((await record).Samples, rate, 2);
                        var foreign = s.Audio.Played.Where(p => p.Key != sound && p.Value != before.GetValueOrDefault(p.Key)).Select(p => p.Key).ToList();
                        if (foreign.Count == 0) break;
                        others += $"{(others == "" ? "" : ", ")}{string.Join("+", foreign)} bei {sound}";
                        await Seconds(2);
                    }
                    await Seconds(Math.Max(0, lasts * 1.1 - whole)); // ausklingen lassen
                    return got - 10 * Math.Log10(Math.Min(1, lasts / 0.4)); // Kürzeres zählt über seine eigene Länge, hier ist Stille dabei
                }
                heard.Add((sound, own - Sounds.Level(sound)));
                Feed();
                Note($"{sound,-14} {(SoundBank.IsRecorded(sound) ? "Datei" : "berechnet"),-9} soll {Sounds.Level(sound),5:0.0}, selbst {own,5:0.0} ({own - Sounds.Level(sound):+0.0;-0.0}), am Ort {placed,5:0.0} ({placed - Sounds.Level(sound):+0.0;-0.0})");
            }
            foreach (var sound in new[] { Sound.LoopRain, Sound.LoopWind, Sound.LoopRoof, Sound.LoopRumble })
            {
                s.Audio.SetBed(sound, 1);
                await Seconds(3);
                double got = Loudness.Lasting((await Record(Math.Clamp(SoundBank.Longest(sound), 8, 40))).Samples, rate, 2); // die Böen kommen nur hier und da
                s.Audio.SetBed(sound, 0);
                await Seconds(2.5);
                Note($"{sound,-14} rundum soll {Sounds.Level(sound),5:0.0}, ist {got,5:0.0}");
                if (Math.Abs(got - Sounds.Level(sound)) > 2.5) Fail($"{sound}: Lautheit weicht ab");
            }
            Note("Dazwischen klang: " + (others == "" ? "nichts" : others));
            var wrong = heard.Where(h => Math.Abs(h.Off) > 2 && Sounds.Level(h.Sound) < -20).ToList(); // darüber greift der Begrenzer
            if (wrong.Count > 0) Fail("Lautheit weicht ab: " + string.Join(", ", wrong.Select(w => $"{w.Sound} {w.Off:+0.0;-0.0} dB")));

            await Halls(s, rate);
            await Walls(s, rate);

            // Was ein Aufruf kostet, nach Art der Datei, und was davon die Wände sind
            var shots = recorded.Where(x => !Sounds.Info(x).Loop).ToList();
            foreach (var (what, group) in new[] { ("entpackt", shots.Where(x => SoundBank.Longest(x) <= 5 && !SoundFiles.MayBeStereo(x)).ToList()), ("Ogg", shots.Where(x => SoundBank.Longest(x) > 5 || SoundFiles.MayBeStereo(x)).ToList()) })
            {
                if (group.Count == 0) continue;
                var took = new List<double>();
                for (int i = 0; i < 40; i++)
                {
                    ulong from = Time.GetTicksUsec();
                    s.Audio.Play(group[i % group.Count], s.Player.WorldPosition + new Vec3d(-1, 1, 0), 0.01f);
                    took.Add((Time.GetTicksUsec() - from) / 1000.0);
                    await Frame();
                }
                took.Sort();
                Note($"Ein Aufruf ({what}, {group.Count} Klänge): Mitte {took[20]:0.000} ms, der längste {took[^1]:0.00} ms");
            }
            ulong ways = Time.GetTicksUsec();
            for (int i = 0; i < 200; i++) s.Hearing.Walls(s.Player.WorldPosition + new Vec3d(Math.Cos(i) * 24, 6, Math.Sin(i) * 24));
            Note($"Die Wände zu einem Klang in 25 Blöcken: {(Time.GetTicksUsec() - ways) / 200000.0:0.0000} ms");
            ulong start = Time.GetTicksUsec();
            for (int i = 0; i < 100; i++) Acoustics.Feel(s.Client.World, s.Hearing.Ear);
            Note($"Rundum tasten (alle {Acoustics.Rays} Strahlen): {(Time.GetTicksUsec() - start) / 100000.0:0.000} ms");
        }
        finally
        {
            s.Audio.Steady = false;
            foreach (var node in loud) node.ProcessMode = ProcessModeEnum.Inherit;
            Home(s, home);
        }
        await Seconds(3);
    }

    /// <summary>Wie lange der Nachhall wirklich dauert und wie stark er gegen den Klang selbst ist.</summary>
    private async Task Halls(GameSession s, int rate)
    {
        const Sound clap = Sound.QuenchCrack; // kurz und scharf, und immer dieselbe Spielart, sonst misst man deren Unterschiede mit
        s.Audio.OnlyVariant = 0;
        foreach (double seconds in new[] { 0, 0.5, 0.8, 1.6, 3 })
        {
            AudioBuses.Reverb(seconds == 0 ? Echo.None : new Echo(seconds, -12, 0.3));
            double whole = 0, tail = 0, last = 0;
            for (int i = 0; i < 4; i++)
            {
                await Seconds(0.6 + seconds);
                var record = Record(1.5 + seconds);
                s.Audio.PlayOwn(clap);
                var x = (await record).Samples;
                double all = x.Sum(v => (double)v * v), left = all;
                int peak = Array.FindIndex(x, v => Math.Abs(v) >= x.Max(Math.Abs));
                whole += Loudness.ToDb(Math.Sqrt(all)) / 4;
                tail += Loudness.ToDb(Math.Sqrt(x.Skip(peak + rate / 5 * 2).Sum(v => (double)v * v))) / 4; // was nach 200 ms noch kommt
                // rückwärts aufsummiert: Zeit von −8 bis −28 dB, auf 60 dB hochgerechnet
                int from = -1, to = -1;
                for (int k = 0; k < x.Length && to < 0; k++)
                {
                    left -= (double)x[k] * x[k];
                    if (from < 0 && left < all * Math.Pow(10, -0.8)) from = k;
                    if (left < all * Math.Pow(10, -2.8)) to = k;
                }
                last += (to - from) / 2.0 / rate * 3 / 4;
            }
            Note($"Hall {(seconds == 0 ? "aus" : $"soll {seconds:0.0} s, −12 dB")}: ganz {whole:0.0} dB, nach 200 ms noch {tail - whole:0.0} dB, klingt in {last:0.00} s um 60 dB ab");
        }
        AudioBuses.Reverb(Echo.None);
        s.Audio.OnlyVariant = null;
    }

    /// <summary>Derselbe Klang vier Blöcke weiter: frei, hinter Brettern, hinter Granit; dazu frei in 16 Blöcken Abstand.</summary>
    private async Task Walls(GameSession s, int rate)
    {
        var feet = s.Player.WorldPosition.ToBlockPos();
        var hall = new List<(BlockPos, ushort)>();
        for (int a = 2; a <= 22; a++)
        for (int b = -3; b <= 3; b++)
        for (int up = -1; up <= 4; up++)
            hall.Add((feet.Offset(a, up, b), up is -1 or 4 || a == 22 || Math.Abs(b) == 3 ? BlockIds.Granite : BlockIds.Air));
        s.Server!.SetBlocks([.. hall]);
        foreach (var (name, block, far) in new[] { ("frei", BlockIds.Air, 5), ("hinter Brettern", BlockIds.Planks, 5), ("hinter Granit", BlockIds.Granite, 5), ("frei", BlockIds.Air, 17) })
        {
            s.Server.SetBlocks([.. Enumerable.Range(-2, 5).SelectMany(b => Enumerable.Range(0, 4).Select(up => (feet.Offset(3, up, b), block)))]);
            await Seconds(1);
            var at = s.Player.WorldPosition + new Vec3d(far, 1.6, 0);
            double lufs = 0, highs = 0, soll = 0;
            foreach (var sound in new[] { Sound.BreakGravel, Sound.BreakSand, Sound.BreakLeaves, Sound.BreakGravel, Sound.BreakSand, Sound.BreakLeaves })
            {
                var record = Record(2);
                s.Audio.Play(sound, at);
                var x = (await record).Samples;
                double low = 0, dull = 0, sharp = 0, k = 1 - Math.Exp(-2 * Math.PI * 2500 / rate);
                for (int i = 0; i < x.Length; i += 2)
                {
                    low += (x[i] + x[i + 1] - low) * k;
                    dull += low * low;
                    sharp += Math.Pow(x[i] + x[i + 1] - low, 2);
                }
                lufs += (Loudness.Of(x, rate, 2) - Sounds.Level(sound)) / 6;
                soll += Loudness.ToDb(Sounds.Carry(sound, far)) / 6;
                highs += 10 * Math.Log10(sharp / Math.Max(dull, 1e-12)) / 6;
            }
            Note($"{far} Blöcke, {name}: {lufs:0.0} dB unter dem Pegel am Ort (allein die Entfernung {soll:0.0}), Höhen gegen Tiefen {highs:0.0} dB, Wand {s.Hearing.Walls(at):0} dB");
        }
    }
}
