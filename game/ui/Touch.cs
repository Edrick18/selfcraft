using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Bedienklänge für Menüs und Fenster: ein Knopf klopft wie Holz, ein Blatt raschelt, ein Gegenstand klingt nach seinem Stoff. Hängt unter
/// <see cref="Main"/> und gilt damit für Hauptmenü und Spiel. Jeder neue Knopf wird von selbst angeschlossen, sobald er in den Baum kommt.
/// </summary>
public partial class Touch : Node
{
    private const int Voices = 3;

    private static Touch? _here;

    private readonly HandlingNoise _noise = new();
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[Voices];
    private readonly Dictionary<(Sound, int), AudioStreamWav> _streams = new();
    private readonly Dictionary<Sound, int> _played = new();
    private readonly Random _rng = new();
    private Callable _tapped;
    private int _next;

    /// <summary>Etwas in der Bedienung soll klingen; geht vor dem Klopfen des Knopfs, der es ausgelöst hat.</summary>
    public static void Play(Sound sound, float gain = 1, float pitch = 1) => _here?._noise.Want(sound, gain, pitch);

    /// <summary>Gleich klingt schon etwas in der Welt (hergestellt, angezogen): kurz still sein.</summary>
    public static void Hush(double seconds) => _here?._noise.Hush(seconds);

    /// <summary>Für den Probelauf: wie oft dieser Bedienklang gespielt wurde.</summary>
    public static int PlayedCount(Sound sound) => _here?._played.GetValueOrDefault(sound) ?? 0;

    public override void _Ready()
    {
        _here = this;
        ProcessMode = ProcessModeEnum.Always;
        AudioBuses.Apply();
        for (int i = 0; i < Voices; i++)
        {
            _voices[i] = new AudioStreamPlayer { Bus = AudioBuses.Of(Sound.WoodTap) };
            AddChild(_voices[i]);
        }
        _tapped = new Callable(this, MethodName.OnTapped);
        GetTree().NodeAdded += OnNodeAdded;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= OnNodeAdded;
        if (_here == this) _here = null;
    }

    private void OnNodeAdded(Node node)
    {
        if (node is BaseButton button && !button.IsConnected(BaseButton.SignalName.Pressed, _tapped)) button.Connect(BaseButton.SignalName.Pressed, _tapped);
    }

    private void OnTapped() => _noise.Want(Sound.WoodTap);

    public override void _Process(double delta)
    {
        if (_noise.Step(delta) is not { } next) return;
        var info = Sounds.Info(next.Sound);
        int variant = _rng.Next(info.Variants);
        if (!_streams.TryGetValue((next.Sound, variant), out var stream)) _streams[(next.Sound, variant)] = stream = SoundPlayer.Wave(next.Sound, variant);
        var voice = _voices[_next];
        _next = (_next + 1) % Voices;
        voice.Stream = stream;
        voice.VolumeDb = Mathf.LinearToDb(Math.Max(info.Gain * next.Gain, 0.001f));
        voice.PitchScale = next.Pitch * (0.96f + (float)_rng.NextDouble() * 0.08f);
        voice.Play();
        _played[next.Sound] = PlayedCount(next.Sound) + 1;
    }
}
