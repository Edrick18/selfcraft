using System;
using Godot;
using Selfcraft.Core.Content;

namespace Selfcraft.Game.Player;

/// <summary>Mitspieler (und in der Außenansicht man selbst) beim Spielen auf einem Instrument.</summary>
public partial class RemotePlayers
{
    /// <summary>Worauf ein Spieler gerade spielt, was seine Hände tun und wohin er dabei schauen muss (Gierwinkel; null: frei); null: Er spielt nicht.</summary>
    public Func<int, (Instrument Kind, Fingers Hands, float? Ahead)?>? PlayingOf { get; set; }

    /// <summary>Wo die Figur steht und wohin sie schaut; null, wenn man sie nicht kennt.</summary>
    public (Core.Math.Vec3d Feet, float Yaw)? PlaceOf(int id) => _figures.TryGetValue(id, out var f) ? (f.Current, f.Yaw) : null;

    /// <summary>Für den Probelauf: Spielt diese Figur?</summary>
    public bool Plays(int id) => _figures.TryGetValue(id, out var f) && f.Playing;

    private void PlayInstrument(int id, Figure f)
    {
        var playing = f.Lying || f.Aboard ? null : PlayingOf?.Invoke(id);
        bool plays = playing is not null;
        // was sie sonst in der Hand hält, ist solange weg; das Instrument selbst zeichnet die Haltung
        if (f.Gesture == Core.Players.Gesture.None) f.Main.Stowed = f.Off.Stowed = plays;
        f.Playing = plays;
        if (playing is not { } p) { f.EndMusic(); return; }
        if (p.Ahead is { } yaw) f.Body.Rotation = new Vector3(0, yaw, 0);
        f.Play(MusicMotion.Pose(p.Kind, p.Hands), p.Kind);
    }

    private sealed partial class Figure
    {
        public bool Playing { get; set; }

        private float _brightness = 1;

        public void Play(in PlayingPose pose, Instrument kind) => _model.PoseMusic(pose, kind, _brightness);

        public void EndMusic() => _model.EndMusic();
    }
}
