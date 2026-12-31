using System;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Spielt die Stücke aus <c>res://music/</c>, wann und welches, sagt <see cref="Conductor"/>. Gelesen wird nur das eine, das gleich erklingt: im
/// Hintergrund, gepackt, und beim Abspielen Stück für Stück entpackt; danach ist es wieder weg. Wie bei den Klängen liest Godot den Ordner nicht ein.
/// </summary>
public partial class MusicPlayer : Node
{
    private const string Folder = "res://music";

    /// <summary>So lange (Sekunden) muss der Kopf unter Wasser sein; eine Welle über dem Schwimmer zählt nicht.</summary>
    private const double Dive = 1;

    private readonly GameClient _client;
    private readonly Conductor _conductor = new(new Random());
    private AudioStreamPlayer _voice = null!, _old = null!; // die zweite Stimme trägt beim Übergang das alte Stück hinaus
    private Task<AudioStreamOggVorbis?>? _reading;
    private Tune? _tune;
    private double _under, _part = -1, _oldPart = -1, _look;
    private Below _below;

    public MusicPlayer(GameClient client) => _client = client;

    /// <summary>Man steht in der Welt: Vorher läuft auch die Pause vor dem ersten Stück nicht.</summary>
    public required Func<bool> Arrived { get; init; }
    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Underwater { get; init; }

    /// <summary>Anteil der Säulen ringsum, über denen Laub steht.</summary>
    public required Func<float> Cover { get; init; }

    /// <summary>Wie viel von draußen zu hören ist, 0 bis 1 (<see cref="Hearing.Outside"/>).</summary>
    public required Func<float> Outside { get; init; }

    /// <summary>Für den Probelauf: wo unter der Erde man steht, und ob das alte Stück beim Übergang noch klingt.</summary>
    public Below Below => _below;
    public bool Blending => _old.Playing;

    /// <summary>Ein Radio in der Nähe spielt schon: Dieses Stück blendet aus, und es beginnt keines.</summary>
    public Func<bool>? Quiet { get; init; }

    // ---------------- Für den Probelauf ----------------

    public Conductor Conductor => _conductor;

    /// <summary>Wirklich zu hören (geladen und am Laufen), und an welcher Stelle (Sekunden).</summary>
    public bool Sounding => _voice.Playing;
    public double At => _voice.GetPlaybackPosition();

    /// <summary>Hält gerade ein Stück im Speicher.</summary>
    public bool Holding => _voice.Stream is not null || _reading is not null;

    /// <summary>Wie viele Dateien gelesen wurden, und wie lange das letzte Lesen im Hintergrund gedauert hat.</summary>
    public int Read { get; private set; }
    public double ReadMs { get; private set; }

    /// <summary>Im laufenden Stück vorspulen.</summary>
    public void SeekForTest(double seconds) => _voice.Seek((float)seconds);

    public override void _Ready()
    {
        AddChild(_voice = new AudioStreamPlayer { Bus = AudioBuses.Music });
        AddChild(_old = new AudioStreamPlayer { Bus = AudioBuses.Music });
    }

    /// <summary>Was die Welt meldet: Angriffe in der Nähe vertreiben die Musik.</summary>
    public void Hear(ClientEvent e)
    {
        if (Attack(e)) _conductor.Threaten();
    }

    private bool Attack(ClientEvent e) => e switch
    {
        ClientEvent.Hurt hurt => (DamageCause)hurt.Cause is DamageCause.Creature or DamageCause.Player,
        ClientEvent.EntityStrike strike => _client.Entities.TryGetValue(strike.Id, out var beast) && Music.Threatens(beast.Kind) && Near(beast.Position),
        ClientEvent.SoundPlayed sound => Music.Threatens(sound.Sound) && Near(sound.Position),
        _ => false,
    };

    private bool Near(Vec3d at) => (at - Listener()).Length < Music.ThreatReach;

    private RealDelta _clock;

    public override void _Process(double delta)
    {
        delta = _clock.Of(delta); // Musik läuft in der Pause weiter
        if (!Arrived()) return;
        _under = Underwater() ? _under + delta : 0;
        if ((_look -= delta) <= 0)
        {
            _look = 1;
            _below = Underground.Of(_client.World, (Listener() + new Vec3d(0, 1.6, 0)).ToBlockPos(), Outside());
        }
        _conductor.Step(delta, GameSettings.MusicVolume > 0 && GameSettings.Volume > 0, _client.IsDead || _under > Dive || Storm() || Quiet?.Invoke() == true,
            Outdoors.At(_client.Calendar, _client.Stats?.Temperature ?? 15, _client.Weather.Precipitation, 0), Cover(), Outside(), _below);

        if (_conductor.Playing != _tune)
        {
            if (_conductor.Leaving is { } leaving && leaving == _tune && _voice.Playing)
            {
                Clear(_old);
                (_voice, _old) = (_old, _voice);
                (_part, _oldPart) = (-1, -1);
            }
            Begin(_conductor.Playing);
        }
        else if (_reading is { IsCompleted: true } done)
        {
            _reading = null;
            if (done is { IsCompletedSuccessfully: true, Result: { } stream })
            {
                _voice.Stream = stream;
                _voice.Play();
            }
            else _conductor.Ended();
        }
        else if (_tune is not null && _reading is null && !_voice.Playing) _conductor.Ended(); // zu Ende gespielt

        if (_conductor.Leaving is null) Clear(_old);
        else if (_oldPart != _conductor.LeavingPart) _old.VolumeDb = Music.Db(_oldPart = _conductor.LeavingPart);
        if (_part == _conductor.Part) return;
        _voice.VolumeDb = Music.Db(_part = _conductor.Part);
    }

    /// <summary>Ein Gewitter über einem; tief im Berg, wo man es nicht mehr hört, zählt es nicht.</summary>
    private bool Storm() => _client.Weather.Thunder &&
        StormNoise.Rumble(true, _client.Weather.Precipitation, StormNoise.Above(_client.World, (Listener() + new Vec3d(0, 1.6, 0)).ToBlockPos())) > 0;

    private void Begin(Tune? tune)
    {
        _reading = null;
        Clear(_voice);
        _tune = tune;
        if (tune is not { } next) return;
        Read++;
        _reading = Task.Run(() => Load(next));
    }

    private AudioStreamOggVorbis? Load(Tune tune)
    {
        ulong from = Time.GetTicksUsec();
        var stream = ReadTune(tune);
        ReadMs = (Time.GetTicksUsec() - from) / 1000.0;
        return stream;
    }

    /// <summary>Ein Stück aus dem Ordner; auch das Radio spielt daraus. Läuft im Hintergrund.</summary>
    internal static AudioStreamOggVorbis? ReadTune(Tune tune)
    {
        string file = $"{Folder}/{Music.File(tune)}";
        var data = FileAccess.GetFileAsBytes(file);
        var stream = SoundFiles.Read(data) is null ? null : AudioStreamOggVorbis.LoadFromBuffer(data);
        if (stream is null) GD.PushWarning($"{file} lässt sich nicht lesen, es bleibt still");
        return stream;
    }

    private static void Clear(AudioStreamPlayer voice)
    {
        if (voice.Stream is not { } stream) return;
        voice.Stop();
        voice.Stream = null;
        stream.Dispose();
    }

    public override void _ExitTree()
    {
        _reading = null;
        Clear(_voice);
        Clear(_old);
    }
}
