using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game;

/// <summary>
/// Musik (gut zwei Minuten, nur auf Wunsch: „MusicLook“): drei Besuche in einer Welt, verlassen mitten im Stück, beim Lesen und in der Stille; dann das
/// Stück zu jeder Lage, was Gefahr, Regler und Pausenmenü tun und wie laut es herauskommt. „MusicCost“ misst, was es kostet.
/// </summary>
public partial class Probe
{
    private int MusicVoices() => AllBelow(_main).OfType<AudioStreamPlayer>().Count(p => p.Bus == AudioBuses.Music);

    private async Task MusicWorlds()
    {
        string folder = Path.Combine(Main.SavesDirectory, "musik");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        if (MusicVoices() > 0) Fail("Im Hauptmenü gibt es einen Abspieler für Musik");
        string[] how = ["mitten im Stück", "beim Lesen", "in der Stille"];
        for (int visit = 0; visit < how.Length; visit++)
        {
            _main.StartLocal("musik", "Musik", 20261438, "Probe");
            var refs = HoldRefs().Append(("Musik", new WeakReference(_main.Session!.Tunes))).ToArray();
            await Until(() => _main.Session!.Loaded, 60, "die Welt ist geladen");
            await Seconds(1);
            if (_main.Session!.Tunes is not { Conductor: { Playing: null, Pause: > Conductor.FirstAfter - 10 and <= Conductor.FirstUntil }, Read: 0, Holding: false }) Fail($"Besuch {visit + 1}: Es beginnt nicht mit Stille");
            if (visit < 2)
            {
                _main.Session!.Tunes.Conductor.HurryForTest();
                if (visit == 0) await Until(() => _main.Session!.Tunes is { Sounding: true, At: > 1.5 }, 10, "ein Stück erklingt");
                else await Until(() => _main.Session!.Tunes.Holding, 5, "ein Stück wird gelesen");
                if (visit == 1 && _main.Session!.Tunes.Sounding) Note("  das Lesen war schon fertig");
            }
            LeaveForMenu();
            await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht nach der Rückkehr");
            await Seconds(1.5);
            HoldNow();
            var alive = await StillHeld(refs);
            if (alive.Length > 0) Fail($"Verlassen {how[visit]}: noch im Speicher: {string.Join(", ", alive)}");
            if (LoneNodes() is { Count: > 0 } lone) Fail($"Verlassen {how[visit]}: Knoten ohne Eltern: {CountByType(lone)}");
            if (MusicVoices() > 0) Fail($"Verlassen {how[visit]}: im Hauptmenü spielt noch etwas");
            if (alive.Length == 0) Note($"Verlassen {how[visit]}: alles frei, im Menü keine Musik");
        }
        Directory.Delete(folder, true);
    }

    private async Task MusicLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        var (tunes, conductor) = (s.Tunes, s.Tunes.Conductor);
        void Say(string text) => s.Client.SendChat(text);
        s.SetInventoryOpen(false);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 8", "/monat 6" }) Say(say);
        server.AirTemperatureForTest = 18;
        server.KeepPredatorsAwayForTest = true;
        server.RemoveCreaturesNearForTest(home, 60);
        await Until(() => s.Client.Calendar is { Month: 5, HourOfDay: > 7.9 and < 9 } && s.Client.Weather.Precipitation == 0, 6, "ein klarer Junimorgen");
        await Seconds(3);
        if (tunes.Read != 0 || conductor.Pause < 120) Fail($"Schon nach kurzer Zeit gelesen ({tunes.Read}) oder nur noch {conductor.Pause:0} s Stille");
        Note($"Stille seit dem Betreten, das erste Stück käme in {conductor.Pause:0} s");

        // ---- Anspielen, Stück zur Lage ----
        async Task<Tune> Begin(string when, Tune expected)
        {
            int read = tunes.Read;
            conductor.HurryForTest();
            await Until(() => tunes.Sounding && tunes.At > 0.2, 6, $"{when}: es erklingt etwas");
            var tune = conductor.Playing!.Value;
            Note($"{when}: {Music.File(tune)} (gelesen in {tunes.ReadMs:0} ms im Hintergrund, {s.Client.Calendar.ClockText} Uhr, Regen {s.Client.Weather.Precipitation:0.0}, Wald {s.ForestShare:0.00}, draußen {s.Hearing.Outside:0.00})");
            if (tune != expected) Fail($"{when}: {tune} statt {expected}");
            if (tunes.Read != read + 1) Fail($"{when}: {tunes.Read - read} Dateien gelesen statt einer");
            return tune;
        }
        async Task RunOut(Tune tune) // bis kurz vor Schluss vorspulen und zu Ende hören
        {
            tunes.SeekForTest(SoundFiles.Read(Godot.FileAccess.GetFileAsBytes($"res://music/{Music.File(tune)}"))!.Value.Seconds - 1);
            await Until(() => conductor.Playing is null, 5, $"{tune} ist zu Ende");
            await Seconds(0.2);
            if (tunes.Holding || tunes.Sounding) Fail($"{tune} bleibt nach dem Ende im Speicher");
            if (conductor.Pause is < Conductor.ShortestPause - 2 or > Conductor.LongestPause) Fail($"Nach {tune} nur {conductor.Pause:0} s Pause");
        }

        double longest = 0;
        ulong last = Time.GetTicksUsec();
        conductor.HurryForTest();
        while (!tunes.Sounding)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            (longest, last) = (Math.Max(longest, (now - last) / 1000.0), now);
        }
        Note($"Morgens auf der Wiese: {conductor.Playing}, das längste Bild beim Anspielen {longest:0.0} ms");
        if (conductor.Playing != Tune.Morning) Fail($"Morgens spielt {conductor.Playing}");

        // Wechselt die Lage, spielt das Stück zu Ende; erst das nächste passt sich an
        Say("/zeit 13");
        await Seconds(1.5);
        if (conductor.Playing != Tune.Morning || !tunes.Sounding) Fail("Das Stück bricht ab, weil es Mittag wird");
        await MusicLoudness(s, Tune.Morning);
        await RunOut(Tune.Morning);
        var day = await Begin("Mittags auf der Wiese", Music.Choose(MusicNow(s), s.ForestShare, s.Hearing.Outside, Tune.Morning)!.Value);
        if (day is not (Tune.Journey or Tune.Noon)) Fail($"Mittags spielt {day}");
        await RunOut(day);
        await RunOut(await Begin("Mittags noch einmal", day == Tune.Journey ? Tune.Noon : Tune.Journey));
        Say("/zeit 18"); // im Juni steht die Sonne dann schon tief genug
        await Until(() => s.Client.Calendar.HourOfDay > 17.9, 4, "Abend");
        await RunOut(await Begin("Abends", Tune.Evening));
        Say("/zeit 1");
        await Until(() => s.Client.Calendar.HourOfDay < 2, 4, "Nacht");
        await RunOut(await Begin("Nachts", Tune.Night));
        conductor.HurryForTest();
        await Seconds(2);
        if (conductor.Playing is not null || tunes.Read != 5) Fail("In derselben Nacht kommt dasselbe Stück noch einmal");
        Say("/wetter regen");
        await Until(() => s.Client.Weather.Raining, 6, "Regen");
        await Until(() => tunes.Sounding, 6, "im Regen erklingt etwas");
        if (conductor.Playing != Tune.Rain) Fail($"Im Regen spielt {conductor.Playing}");
        Note($"Nachts im Regen: {conductor.Playing}, ohne dass jemand nachhilft, sobald es passt");
        await RunOut(Tune.Rain);
        Say("/wetter klar");
        Say("/zeit 13");
        await Until(() => s.Client.Weather.Precipitation == 0 && s.Client.Calendar.HourOfDay is > 12.9 and < 14, 6, "wieder klar, Mittag");

        // ---- Gefahr ----
        async Task Flee(string what, Func<Task> threaten, Action? meanwhile = null)
        {
            if (s.Client.IsDead) Fail($"{what}: der Spieler ist schon vorher tot, da erklingt nie etwas");
            conductor.HurryForTest();
            await Until(() => tunes.Sounding && tunes.At > 3, 40, $"{what}: vorher erklingt ein Stück");
            await threaten();
            await Until(() => { meanwhile?.Invoke(); return conductor.Part < 1; }, 25, $"{what}: vertreibt die Musik");
            ulong from = Time.GetTicksMsec();
            double before = conductor.Part, step = 0;
            while (conductor.Playing is not null)
            {
                await Frame();
                meanwhile?.Invoke();
                step = Math.Max(step, before - conductor.Part);
                before = conductor.Part;
            }
            double took = (Time.GetTicksMsec() - from) / 1000.0;
            await Seconds(0.2);
            Note($"{what}: ausgeblendet in {took:0.0} s, größter Schritt {step:0.000}, danach {conductor.Pause:0} s Pause");
            if (took is < 4 or > 6) Fail($"{what}: Ausblenden dauert {took:0.0} s");
            if (tunes.Sounding || tunes.Holding || conductor.Pause < Conductor.ShortestPause - 3) Fail($"{what}: danach keine Pause");
        }

        int wolf = -1;
        await Flee("Wolf", async () =>
        {
            server.KeepPredatorsAwayForTest = false;
            wolf = server.SpawnWildForTest(EntityKind.Wolf, s.Player.WorldPosition + new Vec3d(5, 0.2, 0));
            await Seconds(0.1);
        }, () => server.SetHealthForTest("Probe", 100)); // er beißt wirklich: Der dritte Biss wäre tödlich, und einem Toten spielt nichts mehr
        Note($"  Schaden dabei: {(s.HurtLog.Count == 0 ? "keiner" : string.Join(", ", s.HurtLog))}");
        Shot("musik_wolf");
        server.KeepPredatorsAwayForTest = true;
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        Say("/heilen");
        await Seconds(1);

        await Flee("Gewitter", async () =>
        {
            Say("/wetter gewitter");
            await Until(() => s.Client.Weather.Thunder, 6, "es gewittert");
        });
        conductor.HurryForTest();
        await Seconds(2);
        if (conductor.Playing is not null || conductor.Pause < Conductor.CalmSeconds - 1) Fail("Unter dem Gewitter beginnt ein Stück");
        Say("/wetter klar");
        await Until(() => !s.Client.Weather.Thunder, 6, "das Gewitter ist vorbei");

        var pool = new List<(BlockPos At, ushort Was)>();
        for (int a = -2; a <= 2; a++)
        for (int b = -2; b <= 2; b++)
        for (int down = 1; down <= 7; down++)
            pool.Add((feet.Offset(a, -down, b), s.Client.World.GetBlock(feet.Offset(a, -down, b))));
        await Flee("Tauchen", async () =>
        {
            server.SetBlocks([.. pool.Select(p => (p.At, Math.Abs(p.At.X - feet.X) == 2 || Math.Abs(p.At.Z - feet.Z) == 2 || p.At.Y == feet.Y - 7 ? BlockIds.Granite : BlockIds.Water))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(0, -6, 0)) == BlockIds.Water && s.Client.World.GetBlock(feet.Offset(0, -1, 0)) == BlockIds.Water, 5, "Becken");
            // ein kurzer Schwapp über den Kopf stört die Musik nicht
            s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y - 3, feet.Z + 0.5));
            await Seconds(0.4);
            s.Player.Teleport(home);
            await Seconds(0.5);
            if (conductor.Part < 1) Fail("Schon ein kurzer Schwapp blendet aus");
            for (int i = 0; i < 8; i++)
            {
                s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y - 5.9, feet.Z + 0.5));
                await Seconds(0.2);
            }
        });
        s.Player.Teleport(home);
        server.SetBlocks([.. pool.Select(p => (p.At, p.Was))]);
        Say("/heilen");
        await Seconds(1.5);

        await Flee("Tod", async () =>
        {
            server.HurtPlayerForTest("Probe", 500);
            await Until(() => s.Client.IsDead, 4, "gestorben");
        });
        s.Client.Respawn();
        await Until(() => !s.Client.IsDead, 5, "wieder auf");
        Home(s, home);
        Say("/zeit 13");
        await Seconds(2);

        // ---- Pausenmenü und Regler ----
        conductor.HurryForTest();
        await Until(() => tunes.Sounding && tunes.At > 2, 40, "wieder ein Stück");
        s.SetPaused(true);
        double at = tunes.At;
        await Seconds(1);
        if (!tunes.Sounding || tunes.At < at + 0.6 || conductor.Part < 1) Fail("Im Pausenmenü läuft die Musik nicht weiter wie die anderen Klänge");
        await Click(Below<Button>(s.Pause).First(b => b.Text == "Einstellungen"));
        var screen = s.Pause.OpenSettings();
        screen.ShowTab(OptionTab.Sound);
        await Seconds(0.6);
        var row = screen.Row(GameOptions.MusicVolume);
        row.GrabFocus();
        await Seconds(0.3);
        InView(screen.Frame, "Tonmenü mit Musik");
        if (!screen.Explanation.StartsWith("Musik:")) Fail($"Neben dem Regler steht: {screen.Explanation}");
        Shot("musik_tonmenue");
        int bus = AudioServer.GetBusIndex(AudioBuses.Music);
        await Click(row.Handles.More); // mitten auf den Regler
        await Seconds(0.2);
        float half = GameSettings.MusicVolume, db = AudioServer.GetBusVolumeDb(bus);
        Note($"Regler: Klick in die Mitte {half:P0}, Weg der Musik bei {db:0.0} dB, spielt weiter: {tunes.Sounding}");
        if (half is < 0.4f or > 0.6f || Math.Abs(db - Mathf.LinearToDb(half)) > 0.1 || !tunes.Sounding) Fail("Der Regler wirkt nicht");
        Shot("musik_tonmenue_halb");
        GameSettings.Set(GameOptions.MusicVolume, 0);
        await Seconds(0.3);
        int files = tunes.Read;
        if (!AudioServer.IsBusMute(bus) || tunes.Sounding || tunes.Holding || conductor.Playing is not null) Fail("Auf null spielt es weiter");
        Shot("musik_tonmenue_aus");
        conductor.HurryForTest();
        await Seconds(3);
        if (tunes.Read != files || tunes.Holding) Fail("Auf null wird trotzdem gelesen");
        GameSettings.Set(GameOptions.MusicVolume, 1);
        await Until(() => tunes.Sounding, 5, "wieder an");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        s.SetPaused(false);
        Note("Auf null: sofort still, nichts gelesen; wieder an: es geht weiter, wenn die Pause um ist");

        server.AirTemperatureForTest = null;
        Say("/wetter natur");
    }

    private static Outdoors MusicNow(GameSession s) => Outdoors.At(s.Client.Calendar, s.Client.Stats?.Temperature ?? 15, s.Client.Weather.Precipitation, 0);

    /// <summary>Nimmt am Weg der Musik auf, was wirklich herauskommt, und vergleicht es mit derselben Stelle der Datei: Es müssen 12 dB weniger sein.</summary>
    private async Task MusicLoudness(GameSession s, Tune tune)
    {
        const double From = 30, Length = 15;
        int bus = AudioServer.GetBusIndex(AudioBuses.Music);
        var recorder = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits };
        AudioServer.AddBusEffect(bus, recorder);
        s.Tunes.SeekForTest(From);
        await Seconds(0.3);
        double begun = s.Tunes.At;
        recorder.SetRecordingActive(true);
        await Seconds(Length);
        recorder.SetRecordingActive(false);
        var wav = recorder.GetRecording();
        AudioServer.RemoveBusEffect(bus, AudioServer.GetBusEffectCount(bus) - 1);
        wav.SaveToWav(Path.Combine(_dir, "musik_am_ausgang.wav"));
        var bytes = wav.Data;
        var heard = new float[bytes.Length / 2];
        for (int i = 0; i < heard.Length; i++) heard[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;

        var playback = AudioStreamOggVorbis.LoadFromBuffer(Godot.FileAccess.GetFileAsBytes($"res://music/{Music.File(tune)}")).InstantiatePlayback();
        playback.Start(begun);
        var file = new List<float>();
        while (file.Count < heard.Length)
            foreach (var v in playback.MixAudio(1, 4096)) file.AddRange([v.X, v.Y]);
        playback.Stop();
        double got = Loudness.Course(heard, wav.MixRate, 2).Whole, was = Loudness.Course(file.ToArray(), (int)AudioServer.GetMixRate(), 2).Whole;
        Note($"Lautheit {Music.File(tune)}, Sekunde {begun:0} bis {begun + Length:0}: am Ausgang {got:0.0}, in der Datei {was:0.0}, Unterschied {got - was:0.00} dB (soll {Music.Level - Music.Raw:0})");
        if (Math.Abs(got - was - (Music.Level - Music.Raw)) > 0.3) Fail("Die Musik kommt nicht mit der gewollten Lautheit heraus");
    }

    /// <summary>
    /// Was die Musik kostet (gut eine Minute, auf Wunsch „MusicCost“): einmal für sich gemessen, das Entpacken und der Spielcode, und als Bildrate in
    /// vielen kurzen Paaren mit und ohne. Der Unterschied zwischen zwei Hälften ohne Musik sagt, wie viel davon bloßes Rauschen ist.
    /// </summary>
    private async Task MusicCost(GameSession s)
    {
        const int Rounds = 24;
        var server = s.Server!;
        s.SetInventoryOpen(false);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 9" }) s.Client.SendChat(say);
        server.KeepPredatorsAwayForTest = true;
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        await Seconds(3);

        // Das Entpacken macht Godot im Tonfaden, nicht im Bild; hier von Hand, um es zu messen
        var playback = AudioStreamOggVorbis.LoadFromBuffer(Godot.FileAccess.GetFileAsBytes($"res://music/{Music.File(Tune.Journey)}")).InstantiatePlayback();
        playback.Start(30);
        int second = (int)AudioServer.GetMixRate();
        double unpack = double.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            ulong from = Time.GetTicksUsec();
            playback.MixAudio(1, second);
            unpack = Math.Min(unpack, (Time.GetTicksUsec() - from) / 1000.0);
        }
        playback.Stop();

        s.Tunes.Conductor.HurryForTest();
        await Until(() => s.Tunes.Sounding, 40, "Musik für die Messung");
        const int Calls = 2000;
        long garbage = GC.GetAllocatedBytesForCurrentThread();
        ulong begun = Time.GetTicksUsec();
        for (int i = 0; i < Calls; i++) s.Tunes._Process(0);
        double each = (Time.GetTicksUsec() - begun) / (double)Calls;
        garbage = GC.GetAllocatedBytesForCurrentThread() - garbage;
        Note($"Eine Sekunde Musik entpacken: {unpack:0.0} ms im Tonfaden; Spielcode je Bild {each / 1000:0.0000} ms, {garbage / (double)Calls:0.0} Byte");
        if (garbage > Calls) Fail("Der Spielcode der Musik legt je Bild Neues an");

        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var (with, without) = (new List<FrameLoad>(), new List<FrameLoad>());
        try
        {
            await MeasureLoad(viewport, 1);
            for (int half = 0; half < Rounds * 2; half++)
            {
                bool on = half % 4 is 0 or 3; // mit, ohne, ohne, mit: Was sich langsam ändert, trifft beide gleich
                GameSettings.Set(GameOptions.MusicVolume, on ? 1 : 0);
                s.Tunes.Conductor.HurryForTest();
                if (on) await Until(() => s.Tunes.Sounding, 6, "Musik für die Messung");
                await Seconds(0.25);
                (on ? with : without).Add(await MeasureLoad(viewport, 1));
            }
        }
        finally
        {
            GameSettings.Set(GameOptions.MusicVolume, 1);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        static double Mid(IEnumerable<double> of)
        {
            double[] all = [.. of.Order()];
            return (all[(all.Length - 1) / 2] + all[all.Length / 2]) / 2;
        }
        static string Tell(List<FrameLoad> of) =>
            $"{1000 / Mid(of.Select(l => l.Mean)):0} Bilder/s, Bild {Mid(of.Select(l => l.Middle)):0.00} ms ({of.Min(l => l.Middle):0.00} bis {of.Max(l => l.Middle):0.00}), langsamstes Prozent {Mid(of.Select(l => l.Slow)):0.0} ms";
        Note($"Mit Musik:  {Tell(with)}");
        Note($"Ohne Musik: {Tell(without)}");
        double more = Mid(with.Zip(without, (a, b) => a.Middle - b.Middle));
        double noise = Mid(without.Where((_, i) => i % 2 == 0).Zip(without.Where((_, i) => i % 2 == 1), (a, b) => Math.Abs(a.Middle - b.Middle)));
        int slower = with.Zip(without, (a, b) => a.Middle > b.Middle).Count(x => x);
        Note($"Unterschied je Paar, Mitte aus {Rounds}: {more:+0.000;-0.000} ms; mit Musik langsamer in {slower} von {Rounds}; zwei Messungen ohne Musik liegen {noise:0.000} ms auseinander");
        server.KeepPredatorsAwayForTest = false;
        s.Client.SendChat("/wetter natur");
    }
}
