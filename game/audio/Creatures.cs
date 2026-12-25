using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Tiere und Wesen in der Nähe melden sich ab und zu (<see cref="CreatureVoices"/>), und wer in Hörweite läuft, ist zu hören (<see cref="AnimalSteps"/>).
/// Treffer, Klage und Ende meldet der Server: Er weiß, womit getroffen wurde und ob das Tier noch lebt (GameServer.CreatureNoise.cs).
/// </summary>
public partial class Creatures : Node
{
    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly CreatureVoices _voices = new(new Random());
    private readonly AnimalSteps _steps = new();
    private double _now;

    public Creatures(SoundPlayer player, GameClient client)
    {
        _player = player;
        _client = client;
    }

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Night { get; init; }

    /// <summary>Ein Tier setzt an dieser Stelle einen Fuß auf; <paramref name="run"/>: 0 im Schritt, 1 im Galopp.</summary>
    public void Stepped(int id, EntityKind kind, byte variant, Vec3d at, float run)
    {
        if (_steps.Fall(id, kind, variant, run, (at - Listener()).Length, _now) is { } step) _player.Play(step.Sound, at, step.Gain, step.Pitch);
    }

    public override void _Process(double delta)
    {
        _now += delta;
        foreach (var (sound, at, gain, pitch) in _voices.Step(delta, _client.Entities.Values, Listener(), _client.Calendar.HourOfDay, Night())) _player.Play(sound, at, gain, pitch);
    }
}
