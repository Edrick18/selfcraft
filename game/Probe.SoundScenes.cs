using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>
/// Nimmt auf, was aus dem Spiel wirklich herauskommt, und misst es. Der Probelauf bleibt dabei stumm: Auch der Treiber „Dummy“ mischt alles, er gibt
/// es nur nicht aus. Aufgenommen wird am Ende des Hauptbusses, vor seinem Regler; die Werte gelten also für „Alles“ auf 100 %.
/// </summary>
public partial class Probe
{
    private AudioEffectRecord? _recorder;

    /// <summary>So lange aufnehmen; die Werte liegen verschränkt (links, rechts). Mit <paramref name="name"/> kommt die Aufnahme als WAV zu den Fotos.</summary>
    private async Task<(float[] Samples, int Rate)> Record(double seconds, string? name = null)
    {
        if (_recorder is null) AudioServer.AddBusEffect(0, _recorder = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits });
        _recorder.SetRecordingActive(true);
        await Seconds(seconds);
        _recorder.SetRecordingActive(false);
        var wav = _recorder.GetRecording() ?? throw new Exception("nichts aufgenommen");
        if (name is not null) wav.SaveToWav(Path.Combine(_dir, name + ".wav"));
        var bytes = wav.Data;
        var x = new float[bytes.Length / 2];
        for (int i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
        return (wav.Stereo ? x : [.. x.SelectMany(v => new[] { v, v })], wav.MixRate);
    }

    /// <summary>Geht hier etwas schief, laufen die übrigen Klangproben trotzdem.</summary>
    private async Task Tried(string step, Func<Task> run)
    {
        var client = _main.Session!.Client;
        int music = AudioServer.GetBusIndex(AudioBuses.Music);
        bool mute = AudioServer.IsBusMute(music);
        try
        {
            AudioServer.SetBusMute(music, true); // ein Stück mitten in der Aufnahme verdürbe jede Messung
            if (client.IsDead)
            {
                client.Respawn();
                await Until(() => !client.IsDead, 5, "wieder am Leben");
                await Seconds(2);
            }
            Feed();
            await run();
        }
        catch (Exception e) { Fail($"{step} bricht ab: {e.Message}"); }
        finally { AudioServer.SetBusMute(music, mute); }
        if (client.IsDead) Fail($"{step}: die Figur ist tot, was zuletzt gemessen wurde, gilt nicht");
    }

    /// <summary>Satt und gesund: Ein knurrender Magen oder der Hungerschaden klänge sonst in die Aufnahmen.</summary>
    private void Feed()
    {
        _main.Session!.Server!.SetSatietyForTest("Probe", 1400);
        _main.Session.Server.SetHealthForTest("Probe", 15);
    }

    /// <summary>Alle Regler auf voll, damit die Messung von keiner Einstellung abhängt.</summary>
    private static void FullVolume()
    {
        for (int i = 0; i < AudioServer.BusCount; i++) AudioServer.SetBusVolumeDb(i, 0);
    }

    private readonly List<string> _scenes = new();

    /// <summary>
    /// Was der Klang an Rechenzeit kostet: derselbe Blick in kurzen Stücken abwechselnd ganz stumm (niemand sucht Quellen, jede Stimme steht) und mit
    /// allem, dazu zehn Schritte und Handgriffe je Sekunde. Die Reihenfolge ist stumm, laut, laut, stumm: So hebt sich auf, was mit der Zeit mehr oder
    /// weniger wird. Gewöhnliche Szenen (Wald, Regen, Werkstatt) dürfen höchstens 2 % kosten; <paramref name="extreme"/>: danach zehn beliebige Klänge
    /// je Sekunde, auch lange, höchstens 5 %. Ohne den Takt des Bildschirms, sonst misst man nur ihn.
    /// </summary>
    private async Task SoundPrice(GameSession s, string where, bool extreme = false)
    {
        // Alles, was es gibt, auch Donner und Pfeife, belegt viel mehr Stimmen als das, was man zehnmal in der Sekunde wirklich tut
        var all = Enum.GetValues<Sound>().Where(x => SoundBank.Known(x) && SoundBank.IsRecorded(x) && !Sounds.Info(x).Loop).ToList();
        var brief = all.Where(x => x <= Sound.BreakLeaves || Sounds.GroupOf(x) == SoundGroup.Handling || x is Sound.Hit or Sound.HitBlade or Sound.Swing).ToList();
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        try
        {
            // Stumm muss stumm sein, sonst vergleicht man Klang mit Klang
            Still(s, true);
            await Seconds(3);
            float peak = AudioServer.GetBusPeakVolumeLeftDb(0, 0);
            if (peak > -60) Fail($"Preis des Klangs, {where}: stumm ist nicht stumm, {peak:0} dB");
            Still(s, false);
            await Seconds(2);
            await PriceOf(s, $"{where}, zehn Schritte und Handgriffe je Sekunde", brief, 0.02);
            if (extreme) await PriceOf(s, $"{where}, zehn beliebige Klänge je Sekunde", all, 0.05);
        }
        finally
        {
            Still(s, false);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
        }
    }

    /// <summary>Schritt <c>SoundPrice</c>: nur die Rechenzeit, ohne Aufnahmen, in Regen, Werkstatt und Wald. Aussagekräftig allein auf einem ruhigen Rechner.</summary>
    private async Task SoundPrices(GameSession s)
    {
        var home = s.Player.WorldPosition;
        void Say(string text) => s.Client.SendChat(text);
        foreach (string say in new[] { "/heilen", "/zeit 11", "/monat 5", "/wetter regen" }) Say(say);
        s.Server!.AirTemperatureForTest = 18;
        try
        {
            await Seconds(14);
            await SoundPrice(s, "Wiese im Regen");
            Say("/wetter klar");
            await Workshop(s, home.ToBlockPos());
            await Seconds(8);
            await SoundPrice(s, "Werkstatt", extreme: true);
            Say("/zeit 7.5");
            if (await TravelTo(s, ForestScenery.Floor(s.Server.Generator, (int)home.X, (int)home.Z, giant: false), "Wald", "ton_wald"))
            {
                await Until(() => s.Nature.Places.Crowns >= 4, 15, "Kronen gefunden");
                await Seconds(10); // die Landschaft ist geladen, das Rauschen legt sich
                await SoundPrice(s, "Wald am Morgen");
            }
        }
        finally
        {
            s.Server.AirTemperatureForTest = null;
            Say("/wetter natur");
            Home(s, home);
        }
        await Seconds(4);
    }

    /// <summary>Hält alles an, was Klang rechnet, samt den laufenden Stimmen; danach geht es genau dort weiter.</summary>
    private static void Still(GameSession s, bool still)
    {
        var mode = still ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        foreach (var node in s.Listening) node.ProcessMode = mode;
        s.Audio.ProcessMode = mode;
    }

    /// <summary>Was das Einschalten von <paramref name="turn"/> kostet; Anteile an der stummen Seite, Fehler als doppelter Standardfehler.</summary>
    private sealed record Compared(double Cost, double Error, double Frame, double FrameError, PriceSide Still, PriceSide Loud)
    {
        /// <summary>Was der Hauptfaden je Sekunde rechnet, in ms, ohne den Klang.</summary>
        public double Busy => Still.Main / Still.Time * 1000;
    }

    /// <summary>
    /// Kurze Stücke aus, an, an, aus, bis der Fehler klein genug ist (halbes Prozent) oder die Zeit um. Verglichen werden die Takte des Hauptfadens je Bild
    /// und die Bilddauer; es gilt die Mitte aller Paare.
    /// </summary>
    private async Task<Compared> Compare(Action<bool> turn, Action<double> perFrame)
    {
        const int LeastPairs = 40, MorePairs = 120;
        PriceSide still = new(), loud = new();

        async Task Block(bool on)
        {
            turn(on);
            await Weigh(new PriceSide(), 0.1, on ? perFrame : _ => { }); // was das Umschalten selbst kostet, zählt nicht
            await Weigh(on ? loud : still, 0.35, on ? perFrame : _ => { });
        }

        static double Middle(IEnumerable<double> x) { var o = x.Order().ToList(); return (o[(o.Count - 1) / 2] + o[o.Count / 2]) / 2; }
        static (double Value, double Error) Judge(List<double> a, List<double> b)
        {
            var more = a.Zip(b, (x, y) => y / x - 1).ToList();
            double value = Middle(more);
            return (value, 2 * 1.2533 * 1.4826 * Middle(more.Select(x => Math.Abs(x - value))) / Math.Sqrt(more.Count));
        }

        turn(true);
        await Weigh(new PriceSide(), 2, perFrame); // einlaufen
        for (int pair = 0; pair < MorePairs; pair++)
        {
            await Block(pair % 2 == 1);
            await Block(pair % 2 == 0);
            if (pair + 1 >= LeastPairs && Judge(still.Cycles, loud.Cycles).Error < 0.005) break;
        }
        turn(true);
        var (cost, error) = Judge(still.Cycles, loud.Cycles);
        var (frame, frameError) = Judge(still.Frames, loud.Frames);
        return new Compared(cost, error, frame, frameError, still, loud);
    }

    /// <summary>
    /// Klang gegen Stille. Besteht nur, was samt Fehler unter <paramref name="most"/> bleibt; liegt es samt Fehler darüber, fällt es durch, sonst ist nichts
    /// belegt. Daneben dieselbe Zahl aus ihren Teilen: Die lassen sich jeder für sich viel genauer messen (<see cref="NodePrice"/>, <see cref="PartPrices"/>).
    /// </summary>
    private async Task PriceOf(GameSession s, string what, List<Sound> shots, double most)
    {
        double wait = 0;
        int n = 0;
        var voices = new List<int>();
        var c = await Compare(on => Still(s, !on), dt =>
        {
            if ((wait -= dt) > 0) return;
            wait += 0.1;
            s.Audio.Play(shots[n++ * 7 % shots.Count], s.Player.WorldPosition + new Vec3d(-6, 1, 3), 0.2f);
            voices.Add(s.Audio.Running);
        });
        string verdict = c.Cost + c.Error <= most ? "bestanden" : c.Cost - c.Error > most ? "ZU TEUER" : "NICHT BELEGT, die Streuung ist zu groß";
        Note($"Preis des Klangs, {what}: Hauptfaden {c.Cost * 100:+0.0;-0.0} % (± {c.Error * 100:0.0}) von {c.Still.Main / c.Still.Count:0.00} ms je Bild, höchstens {most * 100:0} %: {verdict}; "
            + $"Bilddauer {c.Frame * 100:+0.0;-0.0} % (± {c.FrameError * 100:0.0}) von {c.Still.Time / c.Still.Count:0.00} ms; im Mittel {voices.Average():0} Stimmen, höchstens {voices.Max()}; "
            + $"übrige Fäden {c.Still.Rest / c.Still.Time * 100:0.0} → {c.Loud.Rest / c.Loud.Time * 100:0.0} % eines Kerns; {c.Still.Cycles.Count} Paare");
        if (c.Cost - c.Error > most) Fail($"{what}: der Klang kostet {c.Cost * 100:0.0} % Rechenzeit im Hauptfaden, höchstens {most * 100:0} %");

        try
        {
            var (perVoice, voiceError, perPlay) = _parts ??= await PartPrices(s, shots);
            double nodes = await NodePrice(s), all = nodes + perVoice * voices.Average() + 10 * perPlay, off = voiceError * voices.Average();
            Note($"Preis des Klangs, {what}, aus Teilen: Knoten {nodes:0.0} + Stimmen {perVoice * voices.Average():0.0} (± {off:0.0}) + zehnmal anfangen {10 * perPlay:0.0} = {all:0.0} ms je Sekunde, "
                + $"das sind {all / c.Busy * 100:0.0} % (± {off / c.Busy * 100:0.0}) von {c.Busy:0} ms, die der Hauptfaden je Sekunde rechnet");
        }
        catch (Exception e) { Note($"Preis des Klangs, {what}, aus Teilen: nicht gemessen, {e.Message}"); } // der Vergleich oben gilt trotzdem, und die nächste Szene kommt noch dran
    }

    private (double Voice, double VoiceError, double Play)? _parts;

    /// <summary>
    /// Was eine laufende Stimme mit Ort im Hauptfaden je Sekunde kostet (ms, mit Fehler) und was es kostet, einen Klang anzufangen (ms). Eine Stimme allein
    /// geht im Rauschen unter, also laufen 64 zugleich, fast unhörbar.
    /// </summary>
    private async Task<(double Voice, double VoiceError, double Play)> PartPrices(GameSession s, List<Sound> shots)
    {
        const int Crowd = 64;
        var crowd = new Node3D();
        s.Audio.AddChild(crowd);
        var clip = SoundBank.Take(Sound.LoopFire, 0) ?? throw new Exception("kein Dauerklang zum Messen");
        for (int i = 0; i < Crowd; i++)
        {
            var voice = new AudioStreamPlayer3D { Stream = clip.Stream, VolumeDb = -60, MaxDb = -60, AreaMask = 0, MaxDistance = 40, Bus = AudioBuses.Of(Sound.LoopFire), Position = new Vector3(i % 8 - 4, 2, i / 8 - 4) };
            crowd.AddChild(voice);
            voice.Play();
        }
        var c = await Compare(on => crowd.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled, _ => { });
        int running = crowd.GetChildren().Count(v => ((AudioStreamPlayer3D)v).Playing);
        crowd.QueueFree();
        if (running < Crowd) Fail($"nur {running} von {Crowd} Stimmen liefen beim Messen");
        double perVoice = c.Cost * c.Busy / Crowd, error = c.Error * c.Busy / Crowd;

        var took = new List<double>();
        for (int i = 0; i < 100; i++)
        {
            ulong from = Time.GetTicksUsec();
            s.Audio.Play(shots[i * 7 % shots.Count], s.Player.WorldPosition + new Vec3d(-6, 1, 3), 0.2f);
            took.Add((Time.GetTicksUsec() - from) / 1000.0);
            await Seconds(0.05);
        }
        Note($"Preis des Klangs, Teile: {Crowd} Stimmen {c.Cost * 100:+0.0;-0.0} % (± {c.Error * 100:0.0}), eine {perVoice:0.000} ms je Sekunde (± {error:0.000}); einen Klang anfangen {took.Average():0.000} ms, höchstens {took.Max():0.00}");
        return (Math.Max(0, perVoice), error, took.Average());
    }

    /// <summary>Was unsere eigenen Knoten je Sekunde rechnen (ms), mit der Stoppuhr: Das hängt nicht daran, was der Rechner sonst tut.</summary>
    private async Task<double> NodePrice(GameSession s)
    {
        const double Step = 0.007;
        var shares = new List<string>();
        double all = 0;
        foreach (Node node in s.Listening.Append(s.Audio))
        {
            var took = new List<double>();
            for (int i = 0; i < 240; i++)
            {
                ulong from = Time.GetTicksUsec();
                node._Process(Step);
                took.Add((Time.GetTicksUsec() - from) / 1000.0);
                await Frame();
            }
            all += took.Sum() / (240 * Step);
            shares.Add($"{node.GetType().Name} {took.Sum() / (240 * Step):0.00} (höchstens {took.Max():0.00} auf einmal)");
        }
        Note("Rechenzeit der Knoten in ms je Sekunde: " + string.Join(", ", shares));
        return all;
    }

    /// <summary>Was eine Seite des Vergleichs gebraucht hat: Bilddauer je Runde, Bilder, Zeit und Rechenzeit in ms.</summary>
    private sealed class PriceSide
    {
        public List<double> Frames { get; } = [];
        public List<double> Cycles { get; } = []; // Takte des Hauptfadens je Bild
        public List<int> Voices { get; } = [];
        public double Time { get; set; }
        public double Main { get; set; }
        public double Rest { get; set; }
        public int Count { get; set; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);

    /// <summary>Takte, die dieser Faden bis jetzt gerechnet hat: Die Rechenzeit in ms zählt Windows nur in Schritten von 15.</summary>
    private static ulong Cycles() => QueryThreadCycleTime(GetCurrentThread(), out ulong c) ? c : 0;

    /// <summary>Rechenzeit dieses Fadens und des ganzen Spiels bis jetzt (ms).</summary>
    private static (double Mine, double All) Worked()
    {
        using var me = System.Diagnostics.Process.GetCurrentProcess();
        int id = (int)GetCurrentThreadId();
        double mine = me.Threads.Cast<System.Diagnostics.ProcessThread>().FirstOrDefault(t => t.Id == id)?.TotalProcessorTime.TotalMilliseconds ?? 0;
        return (mine, me.TotalProcessorTime.TotalMilliseconds);
    }

    private async Task Weigh(PriceSide side, double seconds, Action<double> perFrame)
    {
        var before = Worked();
        await Frame();
        ulong start = Time.GetTicksUsec(), last = start, cycles = Cycles();
        int frames = 0;
        while (last - start < seconds * 1e6)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            perFrame((now - last) / 1e6);
            last = now;
            frames++;
        }
        cycles = Cycles() - cycles;
        var after = Worked();
        side.Cycles.Add(cycles / (double)frames);
        double took = (last - start) / 1000.0, mine = after.Mine - before.Mine;
        side.Frames.Add(took / frames);
        side.Count += frames;
        side.Time += took;
        side.Main += mine;
        side.Rest += after.All - before.All - mine;
    }

    private static string RoomNow(GameSession s) =>
        $"draußen {s.Hearing.Outside:0.00}, zu {s.Hearing.Around.Closed:0.00}, weit {s.Hearing.Around.Reach:0.0}, schluckt {s.Hearing.Around.Soak:0.00}, Hall {s.Hearing.Echo.Seconds:0.0} s {s.Hearing.Echo.Db:0} dB; ";

    /// <summary>Werkstatt: brennende Dampfmaschine, Getriebe, Mühlstein, Hammerwerk ohne Stück, Feuerstelle. Gibt das Getriebe zurück.</summary>
    private async Task<BlockPos> Workshop(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos engine = feet.Offset(3, 0, -2), hub = feet.Offset(1, 0, -2), mill = feet.Offset(1, 2, -2);
        server.SetBlocks((engine.Offset(0, -1, 0), BlockIds.Water), (engine.Offset(1, -1, 0), BlockIds.Water), (engine, Facings.Make(BlockIds.SteamEngine, 3)),
            (feet.Offset(4, 0, -2), BlockIds.Pump), (engine.Offset(0, 0, -1), BlockIds.WaterPipe), (feet.Offset(4, 0, -3), BlockIds.WaterPipe),
            (feet.Offset(2, 0, -2), BlockIds.Axle), (hub, BlockIds.Distributor), (hub.Offset(0, 1, 0), BlockIds.Distributor), (mill, BlockIds.Millstone),
            (feet.Offset(2, 1, -2), BlockIds.Axle), (feet.Offset(3, 1, -2), BlockIds.Axle), (feet.Offset(4, 1, -2), PowerNet.Gear(1, 3)),
            (hub.Offset(0, 0, 1), Facings.Make(BlockIds.TripHammer, 3)), (feet.Offset(0, 0, -1), BlockIds.Anvil), (feet.Offset(-2, 0, 2), BlockIds.CampfireLit));
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone, 5, "Werkstatt steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 64));
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        s.Player.Teleport(new Vec3d(feet.X - 0.5, feet.Y, feet.Z + 1.5));
        await Seconds(12);
        return hub;
    }

    /// <summary>
    /// Nimmt eine Szene auf. <paramref name="most"/> (LUFS, gemessen in der Mitte der Fenster von 400 ms): lauter darf sie nicht sein. Der Nutzer fand Wind
    /// und Regen viel zu laut; <c>WeatherStaysInTheBackground</c> hält die Tabelle fest, hier zählt, was wirklich herauskommt.
    /// </summary>
    private async Task Scene(GameSession s, string title, string file, double seconds = 12, double most = -20)
    {
        FullVolume();
        var (x, rate) = await Record(seconds, "ton_" + file);
        var (whole, windows) = Loudness.Course(x, rate, 2);
        Array.Sort(windows);
        double At(double share) => windows.Length == 0 ? Loudness.Silence : windows[(int)(share * (windows.Length - 1))];
        if (At(0.5) > most) Fail($"{title}: {At(0.5):0.0} LUFS, höchstens {most:0}");
        string beds = string.Join(", ", new[] { Sound.LoopRain, Sound.LoopRoof, Sound.LoopCanopy, Sound.LoopWind, Sound.LoopFoliage, Sound.LoopNeedles, Sound.LoopUnder, Sound.LoopRumble, Sound.LoopTorch }
            .Where(b => s.Audio.BedLevel(b) > 0.005f).Select(b => $"{b} {s.Audio.BedLevel(b):0.00}"));
        _scenes.Add($"{title,-22} | {whole,6:0.0} | {At(0.1),6:0.0} | {At(0.5),6:0.0} | {windows.LastOrDefault(Loudness.Silence),6:0.0} | {Loudness.ToDb(x.Max(Math.Abs)),6:0.0}");
        Note($"Ton {title}: {x.Length / 2.0 / rate:0.0} s, ganz {whole:0.0} LUFS, leise {At(0.1):0.0}, Mitte {At(0.5):0.0}, lauteste 400 ms {windows.LastOrDefault(Loudness.Silence):0.0}; Wind {s.Client.Wind.Strength:0.00}, "
            + $"Regen {s.Weather.Precipitation:0.00}; {RoomNow(s)}rundum: {beds}; am Ort: {string.Join(", ", s.Audio.Looping.GroupBy(l => l).Select(g => $"{g.Key} ×{g.Count()} {s.Audio.LoopLevel(g.Key):0.00}"))}");
    }

    /// <summary>
    /// Ein Morgenwald soll leben: 36 Sekunden, und wie viele Vogelrufe wirklich am Ohr ankommen. Gezählt wird, was nach Tabelle, Entfernung und Wänden
    /// lauter ist als <paramref name="least"/> (LUFS). Vögel singen über 2 kHz, also zählt der Höhenverlust voll mit; −56 ist an der Aufnahme aus Probe 1737
    /// abgelesen, was darunter lag, war dort im Rauschen nicht mehr zu finden.
    /// </summary>
    private async Task CalmMorning(GameSession s, double least = -56)
    {
        var seen = Birds.Select(b => Heard(s, b)).ToArray();
        var calls = new List<string>();
        int reached = 0;
        double began = Time.GetTicksMsec() / 1000.0;
        var scene = Scene(s, "Wald, ruhiger Morgen", "wald_ruhig", 36);
        while (!scene.IsCompleted)
        {
            await Frame();
            for (int i = 0; i < Birds.Length; i++)
            {
                if (Heard(s, Birds[i]) == seen[i]) continue;
                seen[i] = Heard(s, Birds[i]);
                if (s.Audio.PlayedAt.GetValueOrDefault(Birds[i]) is not { } at) continue;
                double blocks = (at - s.Hearing.Ear).Length, walls = s.Hearing.Walls(at);
                var (db, highs, _) = Acoustics.Dampen(walls, blocks, Sounds.Near(Birds[i]));
                double here = Sounds.Level(Birds[i]) + Loudness.ToDb(Sounds.Carry(Birds[i], blocks)) + db + (Birds[i] is Sound.BirdDove or Sound.BirdCuckoo ? 0 : highs);
                if (here >= least) reached++;
                calls.Add($"{Time.GetTicksMsec() / 1000.0 - began:0.0} s {Birds[i]} {here:0} LUFS ({blocks:0} Blöcke, Wände {walls:0} dB)");
            }
        }
        await scene;
        Note($"Ruhiger Morgen {s.Client.Calendar.ClockText}, Wind {s.Client.Wind.Strength:0.00}: {calls.Count} Rufe in 36 s, {reached} davon mit mindestens {least:0} LUFS am Ohr, je 12 s {reached / 3.0:0.0}; {string.Join("; ", calls)}");
        if (reached < 6) Fail($"am ruhigen Morgen kommen im Wald nur {reached} Vogelrufe in 36 s an");
    }

    /// <summary>
    /// Orte je zwölf Sekunden, dazu Schritte zum Vergleich: Wiese ruhig, Schritte, Wiese im Regen, Haus im Regen und im Gewitter, Werkstatt, Höhle,
    /// Wald, See, Strand, Sturm auf dem Berg.
    /// </summary>
    private async Task SoundScenes(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        s.SetInventoryOpen(false);
        void Say(string text) => s.Client.SendChat(text);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 11", "/monat 5" }) Say(say);
        server.AirTemperatureForTest = 18;
        _scenes.Clear();
        try
        {
            await Seconds(8);
            await Scene(s, "Wiese ruhig", "wiese");

            // Schritte: eine Bahn aus Gras, Erde, Kies, Brettern und Stein hin und her
            var lane = new List<(BlockPos, ushort)>();
            ushort[] floors = [Soil.Grass(2), BlockIds.Dirt, BlockIds.Gravel, BlockIds.Planks, BlockIds.Granite];
            for (int a = -26; a <= 1; a++)
            for (int side = -1; side <= 1; side++)
            {
                lane.Add((feet.Offset(a, -2, side), BlockIds.Granite));
                lane.Add((feet.Offset(a, -1, side), floors[Math.Clamp(-a / 5, 0, 4)]));
                for (int up = 0; up <= 2; up++) lane.Add((feet.Offset(a, up, side), BlockIds.Air));
            }
            server.SetBlocks([.. lane]);
            await Seconds(1.5);
            s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5));
            s.Player.Body.Yaw = Math.PI / 2;
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Scene(s, "Schritte auf 5 Böden", "schritte", 5.5);
            s.Player.ProbeInput = null;

            s.Player.Teleport(home);
            Say("/wetter regen");
            await Seconds(14);
            await Scene(s, "Wiese im Regen", "regen", most: -35);
            await SoundPrice(s, "Wiese im Regen");

            // Holzhaus mit Dach, Wand und Boden aus Brettern
            var house = new List<(BlockPos, ushort)>();
            for (int a = -4; a <= 4; a++)
            for (int b = -4; b <= 4; b++)
            for (int up = -1; up <= 4; up++)
                house.Add((feet.Offset(a, up, b), up is -1 or 4 || Math.Abs(a) == 4 || Math.Abs(b) == 4 ? BlockIds.Planks : BlockIds.Air));
            server.SetBlocks([.. house]);
            await Seconds(7);
            await Scene(s, "Haus im Regen", "haus", most: -33);
            server.SetBlocks((feet.Offset(4, 0, 0), BlockIds.Air), (feet.Offset(4, 1, 0), BlockIds.Air));
            await Seconds(5);
            await Scene(s, "Haus, Tür offen", "tuer", 6);
            server.SetBlocks((feet.Offset(4, 0, 0), BlockIds.Planks), (feet.Offset(4, 1, 0), BlockIds.Planks));

            // Dasselbe Haus mit zwei Fenstern im Gewitter: Regen an der Scheibe, Grollen, Gebälk
            server.SetBlocks((feet.Offset(-4, 1, 0), Glazing.Block), (feet.Offset(-4, 1, 1), Glazing.Block), (feet.Offset(0, 1, 4), Glazing.Block));
            Say("/wetter gewitter");
            int creaks = Heard(s, Sound.HouseCreak), claps = Heard(s, Sound.Thunder), rolls = Heard(s, Sound.ThunderFar);
            await Seconds(16);
            await Scene(s, "Haus im Gewitter", "gewitterhaus", most: -31);
            if (!s.Audio.Looping.Contains(Sound.LoopPane)) Fail("der Regen schlägt nicht an die Scheiben");
            if (s.Audio.BedLevel(Sound.LoopRumble) < 0.05f) Fail("es grollt nicht");
            for (int k = 0; k < 150 && (Heard(s, Sound.HouseCreak) == creaks || Heard(s, Sound.ThunderFar) == rolls); k++) await Seconds(1);
            Note($"Gewitter im Haus: Wind {s.Client.Wind.Strength:0.00}, Gebälk {Heard(s, Sound.HouseCreak) - creaks}-mal, Donner nah {Heard(s, Sound.Thunder) - claps}-mal, fern {Heard(s, Sound.ThunderFar) - rolls}-mal");
            if (Heard(s, Sound.HouseCreak) == creaks && s.Client.Wind.Strength > StormNoise.CreakFrom) Fail("das Gebälk schweigt im Wind");
            if (Heard(s, Sound.ThunderFar) == rolls) Fail("kein ferner Donner");

            // Flache Höhle unter dem Haus: vier Blöcke Fels über dem Kopf, das Grollen dringt noch durch
            var burrow = new List<(BlockPos, ushort)>();
            for (int a = -4; a <= 4; a++)
            for (int b = -4; b <= 4; b++)
            for (int up = -9; up <= -2; up++)
                burrow.Add((feet.Offset(a, up, b), up is >= -8 and <= -6 && Math.Abs(a) < 4 && Math.Abs(b) < 4 ? BlockIds.Air : BlockIds.Granite));
            server.SetBlocks([.. burrow]);
            await Seconds(1);
            s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y - 8, feet.Z + 0.5));
            await Seconds(10);
            await Scene(s, "Flache Höhle, Gewitter", "grollhoehle", most: -34);
            float deep = s.Audio.BedLevel(Sound.LoopRumble);
            Note($"Grollen in der flachen Höhle: {deep:0.00}, {StormNoise.Above(s.Client.World, s.Hearing.Ear.ToBlockPos())} Blöcke über dem Kopf");
            if (deep is < 0.02f or > 0.9f) Fail("das Grollen dringt nicht in die flache Höhle oder ungedämpft");
            s.Player.Teleport(home);
            Say("/wetter klar");

            var hub = await Workshop(s, feet);
            Shot("ton_werkstatt");
            await Scene(s, "Werkstatt", "werkstatt", most: -25);
            s.Audio.Muted.Add(Sound.Grind);
            await Seconds(1.5);
            await Scene(s, "Werkstatt ohne Mühle", "werkstatt_still", 6, most: -26);
            s.Audio.Muted.Clear();
            Note($"Maschinen: Dampf {s.Audio.LoopPitch(Sound.LoopSteam):0.00}-fach, Getriebe {s.Audio.LoopPitch(Sound.LoopGears):0.00}-fach, Welle {s.RotorView.SpeedAt(hub) ?? 0:0.00} rad/s");
            await SoundPrice(s, "Werkstatt", extreme: true);
            server.SetBlocks([.. house.Where(b => b.Item1.Y >= feet.Y).Select(b => (b.Item1, BlockIds.Air)), .. house.Where(b => b.Item1.Y < feet.Y).Select(b => (b.Item1, Soil.Grass(2)))]);

            // Höhle: ein Raum im Granit weit unten
            var room = new BlockPos(feet.X, 30, feet.Z);
            var dug = new List<(BlockPos, ushort)>();
            for (int a = -8; a <= 8; a++)
            for (int b = -6; b <= 6; b++)
            for (int up = -1; up <= 7; up++)
                dug.Add((room.Offset(a, up, b), up is -1 or 7 || Math.Abs(a) == 8 || Math.Abs(b) == 6 ? BlockIds.Granite : BlockIds.Air));
            server.SetBlocks([.. dug]);
            await Seconds(1);
            Say(FormattableString.Invariant($"/tp {room.X + 0.5} {room.Y} {room.Z + 0.5}"));
            await Seconds(6);
            await Scene(s, "Höhle", "hoehle");
            s.Player.Body.Yaw = Math.PI / 2;
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Scene(s, "Höhle, Schritte", "hoehle_schritte", 3);
            s.Player.ProbeInput = null;

            Say("/zeit 7.5");
            if (await TravelTo(s, ForestScenery.Floor(gen, (int)home.X, (int)home.Z, giant: false), "Wald", "ton_wald"))
            {
                await Seconds(4);
                await Scene(s, "Wald am Morgen", "wald");

                // Derselbe Wald an einem ruhigen Morgen: Der Wind hängt am Tag, also so viele Tage weiter, bis kaum einer geht
                for (int day = 0; day < 20 && s.Client.Wind.Strength > 0.5; day++)
                {
                    Say("/zeit 7.5");
                    await Seconds(0.8);
                }
                await Until(() => s.Nature.Places.Crowns >= 4, 15, "Kronen gefunden");
                await Seconds(5); // das Rauschen legt sich
                await CalmMorning(s);
                await SoundPrice(s, "Wald am Morgen");
            }
            Say("/zeit 14");
            if (await TravelTo(s, ProbeScenery.Lakeside(gen, (int)home.X, (int)home.Z, 2500, l => !l.Rocky && l.Radius is > 9 and < 40), "See", "ton_see"))
            {
                await Seconds(4);
                await Scene(s, "Am See", "see", most: -34);
                Note($"See: {s.Audio.Looping.Count(x => x == Sound.LoopLake)} Stellen, {s.Audio.LoopLevel(Sound.LoopLake):0.00}, Spiegel {NatureNoise.LakeLevel(s.Client.World, s.Player.WorldPosition.ToBlockPos())}");
                if (!s.Audio.Looping.Contains(Sound.LoopLake)) Fail("der See schwappt nicht");
            }
            if (OpenCoast(gen, (int)home.X, (int)home.Z) is { } coast
                && await TravelTo(s, new Viewpoint(new BlockPos(coast.Beach.X, gen.SurfaceHeight(coast.Beach.X, coast.Beach.Z) + 1, coast.Beach.Z), Math.Atan2(-coast.DirX, -coast.DirZ), -0.1), "Strand", "ton_strand"))
            {
                await Seconds(4);
                await Scene(s, "Strand", "strand");
            }
            var peak = Peak(gen, home, 3000);
            Say("/wetter gewitter");
            if (await TravelTo(s, new Viewpoint(new BlockPos((int)Math.Floor(peak.X), (int)peak.Y - 2, (int)Math.Floor(peak.Z)), 0.4, -0.1), "Berg im Sturm", "ton_berg"))
            {
                // erst ohne Donner: Wind und Regen selbst liegen unter den eigenen Schritten
                Sound[] thunder = [Sound.Thunder, Sound.ThunderFar, Sound.PanHiss, Sound.QuenchCrack];
                s.Audio.Muted.UnionWith(thunder);
                await Seconds(22); // was schon rollt, rollt aus
                await Scene(s, "Sturm ohne Donner", "berg_still", most: -35);
                s.Audio.Muted.Clear();
                int near = Heard(s, Sound.Thunder), far = Heard(s, Sound.ThunderFar);
                await Until(() => Heard(s, Sound.Thunder) > near || Heard(s, Sound.ThunderFar) > far, 40, "Donner auf dem Berg");
                await Scene(s, "Sturm auf dem Berg", "berg", 45, most: -25);
                Note($"Sturm auf dem Berg: in 45 s Donner nah {Heard(s, Sound.Thunder) - near}-mal, fern {Heard(s, Sound.ThunderFar) - far}-mal");
            }
        }
        finally
        {
            s.Player.ProbeInput = null;
            server.AirTemperatureForTest = null;
            Say("/wetter natur");
            Home(s, home);
        }
        Note("Szene                  |   ganz |  leise |  Mitte | 400 ms | Spitze (LUFS, Spitze in dBFS)");
        foreach (string line in _scenes) Note(line);
        await Seconds(4);
    }
}
