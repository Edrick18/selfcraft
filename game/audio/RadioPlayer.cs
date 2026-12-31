using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Radios (Paket House): Das nächste, das läuft, spielt die Musik des Spiels, ein Stück nach dem anderen mit einer kurzen Pause. Sie kommt aus dem Gerät, wird mit der Entfernung
/// leiser und klingt schmaler als die Musik der Welt. Solange man eines hört, schweigt die andere (<see cref="MusicPlayer.Quiet"/>).
/// </summary>
public partial class RadioPlayer : Node3D
{
    /// <summary>So weit hört man ein Radio (Blöcke), und so viele Sekunden liegen zwischen zwei Stücken.</summary>
    public const float Reach = 22;
    private const double Break = 3;

    private readonly WorldRenderer _renderer;
    private readonly Random _dice = new();
    private AudioStreamPlayer3D _voice = null!;
    private Task<AudioStreamOggVorbis?>? _reading;
    private BlockPos? _at;
    private double _pause;
    private Tune _tune;

    public RadioPlayer(WorldRenderer renderer) => _renderer = renderer;

    public required Func<IEnumerable<BlockPos>> Radios { get; init; }
    public required Func<Vec3d> Listener { get; init; }

    /// <summary>Man hört gerade ein Radio, auch in der Pause zwischen zwei Stücken.</summary>
    public bool Audible => _at is not null;

    /// <summary>Für den Probelauf: Es ertönt wirklich etwas.</summary>
    public bool Sounding => _voice.Playing;

    public override void _Ready() => AddChild(_voice = new AudioStreamPlayer3D
    {
        Bus = AudioBuses.Music, MaxDistance = Reach, UnitSize = 5, VolumeDb = Music.Db(1) + 5, AttenuationFilterCutoffHz = 5200, AttenuationFilterDb = -14, MaxDb = 0,
        AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
    });

    public override void _Process(double delta)
    {
        var ear = Listener();
        var near = Radios().Select(p => (Pos: p, Far: (p.Center - ear).Length)).Where(x => x.Far < Reach).OrderBy(x => x.Far).Select(x => (BlockPos?)x.Pos).FirstOrDefault();
        if (GameSettings.MusicVolume <= 0) near = null;
        if (near is null)
        {
            if (_at is not null) Clear();
            _at = null;
            return;
        }
        _at = near;
        _voice.Position = _renderer.ToLocal(near.Value) + new Vector3(0.5f, 0.3f, 0.5f);
        if (_reading is { IsCompleted: true } done)
        {
            _reading = null;
            if (done is { IsCompletedSuccessfully: true, Result: { } stream })
            {
                Clear();
                _voice.Stream = stream;
                _voice.Play();
            }
            _pause = Break;
        }
        else if (_reading is null && !_voice.Playing && (_pause -= delta) <= 0)
        {
            var all = Enum.GetValues<Tune>().Where(t => t != _tune).ToArray();
            var next = _tune = all[_dice.Next(all.Length)];
            _reading = Task.Run(() => MusicPlayer.ReadTune(next));
        }
    }

    private void Clear()
    {
        if (_voice.Stream is not { } stream) return;
        _voice.Stop();
        _voice.Stream = null;
        stream.Dispose();
    }

    public override void _ExitTree() => Clear();
}
