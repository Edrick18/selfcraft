using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Tiere und Wesen in der Nähe melden sich ab und zu, jedes nach seinem eigenen Takt; Jungtiere höher. Wölfe heulen nachts.
/// Getroffen klagen sie.
/// </summary>
public partial class Creatures : Node
{
    private const double Reach = 36;

    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly Random _rng = new();
    private readonly Dictionary<int, double> _next = new();
    private readonly Dictionary<EntityKind, double> _quiet = new();
    private double _now, _timer;

    public Creatures(SoundPlayer player, GameClient client)
    {
        _player = player;
        _client = client;
    }

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Night { get; init; }

    private static float Pitch(ClientEntity e) => Sounds.CallPitch(e.Kind, (byte)e.ItemId);

    public void Hurt(int id)
    {
        if (!_client.Entities.TryGetValue(id, out var e) || e.Kind is EntityKind.Item or EntityKind.Cart or EntityKind.MineCart or EntityKind.MineLoco or EntityKind.Bones or EntityKind.Carcass) return;
        var at = e.Position + new Vec3d(0, 0.6, 0);
        _player.Play(Sound.Hit, at);
        var cry = e.Kind == EntityKind.Hare ? Sound.Squeak : Sounds.Call(e.Kind);
        if (cry == Sound.None) return; // Krebse und Quallen sind stumm
        _player.Play(cry, at, 1, Pitch(e) * (e.Kind == EntityKind.Hare ? 1 : 1.25f));
    }

    public override void _Process(double delta)
    {
        _now += delta;
        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.3;
        var here = Listener();
        foreach (var e in _client.Entities.Values)
        {
            var call = Sounds.Call(e.Kind);
            if (call == Sound.None) continue;
            double every = Sounds.CallEvery(e.Kind);
            if (!_next.TryGetValue(e.Id, out var due))
            {
                _next[e.Id] = _now + _rng.NextDouble() * every; // nicht alle zugleich
                continue;
            }
            if (_now < due) continue;
            _next[e.Id] = _now + every * (0.5 + _rng.NextDouble());
            if (e.Kind == EntityKind.Wolf && Night() && _rng.NextDouble() < 0.5) call = Sound.Howl;
            if ((e.Position - here).Length > (call is Sound.CallWhale or Sound.CallGull ? Sounds.Info(call).Range : Math.Min(Reach, Sounds.Info(call).Range)) && call != Sound.Howl) continue;
            if (e.Kind == EntityKind.Frog && !Night()) continue; // Frösche quaken am Abend und in der Nacht, dann viele zugleich
            if (e.Kind != EntityKind.Frog && _quiet.GetValueOrDefault(e.Kind) > _now) continue; // eine Herde redet nicht durcheinander
            _quiet[e.Kind] = _now + 1.4;
            _player.Play(call, e.Position + new Vec3d(0, 0.6, 0), 1, Pitch(e));
        }
        if (_next.Count > _client.Entities.Count + 64)
        {
            var gone = new List<int>();
            foreach (var id in _next.Keys)
                if (!_client.Entities.ContainsKey(id)) gone.Add(id);
            foreach (var id in gone) _next.Remove(id);
        }
    }
}
