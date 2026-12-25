using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Das Ohr im Raum: tastet mit einigen Strahlen je Bild ab, was ringsum steht (<see cref="Acoustics"/>), und stellt danach Nachhall und das Dumpfe
/// von draußen, weich überblendet. Fragt außerdem für jeden Klang, was zwischen ihm und dem Ohr steht.
/// </summary>
public partial class Hearing : Node
{
    private readonly GameClient _client;
    private readonly SoundPlayer _player;
    private double _settle;
    private bool _dry;

    public Hearing(GameClient client, SoundPlayer player)
    {
        _client = client;
        _player = player;
    }

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Underwater { get; init; }

    /// <summary>Die Strahlen; wer den Raum ändert, weckt sie (<see cref="RoomScan.Stir(BlockPos)"/>).</summary>
    public RoomScan Scan { get; } = new();

    public Vec3d Ear => Listener() + new Vec3d(0, 1.62, 0);

    /// <summary>Was zuletzt ringsum war.</summary>
    public Surroundings Around { get; private set; } = Surroundings.Field;

    /// <summary>Der Nachhall, wie er gerade eingestellt ist.</summary>
    public Echo Echo { get; private set; } = Echo.None;

    /// <summary>Wie laut draußen hier gerade ist, 0 bis 1; unter Wasser nichts.</summary>
    public float Outside { get; private set; } = 1;

    private double _hz = Acoustics.OpenHz;

    /// <summary>Was Wände einem Klang an dieser Stelle nehmen, in dB; beim Tauchen zählt die Wasserfläche mit, auch für das, was an ihr rauscht wie die Brandung.</summary>
    public double Walls(Vec3d at) => Acoustics.Between(_client.World, Ear, at) + (Underwater() && !Sunk(at.ToBlockPos()) ? Acoustics.Surface : 0);

    private bool Sunk(BlockPos p) => BlockRegistry.IsLiquid(_client.World.GetBlock(p)) && BlockRegistry.IsLiquid(_client.World.GetBlock(p.Offset(0, 1, 0)));

    public override void _Process(double delta)
    {
        bool under = Underwater();
        AudioBuses.Under = under;
        bool jumped = Scan.Step(_client.World, Ear, delta);
        if ((_settle -= delta) > 0 && !jumped) return;
        double dt = 0.05 - Math.Max(_settle, -0.1);
        _settle = 0.05;
        Around = Acoustics.Sum(Scan.Rays);
        double near = jumped ? 1 : 1 - Math.Exp(-dt / 0.35);

        double outside = under ? 0 : Around.Outside;
        Outside = Math.Abs(outside - Outside) < 0.003 ? (float)outside : Mathf.Lerp(Outside, (float)outside, (float)near);
        _hz *= Math.Pow(Around.OutsideCutoff / _hz, near);
        _player.Outside = Outside;
        AudioBuses.Window(_hz);

        var want = under ? Echo.None : Acoustics.Hall(Around);
        double db = Mathf.Lerp(Math.Max(Echo.Db, -60), Math.Max(want.Db, -60), near);
        if (Echo.Db < -46 || want.Db < -46) want = want.Db < -46 ? Echo with { Db = db } : want with { Db = db }; // Größe nur ändern, solange man sie hört
        else want = new Echo(Mathf.Lerp(Echo.Seconds, want.Seconds, near), db, Mathf.Lerp(Echo.Damping, want.Damping, near));
        Echo = want;
        if (Echo.Db < -46 && _dry) return;
        _dry = Echo.Db < -46;
        AudioBuses.Reverb(Echo);
    }

    public override void _ExitTree()
    {
        AudioBuses.Under = false;
        AudioBuses.Reverb(Echo.None);
        AudioBuses.Window(Acoustics.OpenHz);
    }
}
