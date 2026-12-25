using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Walzwerk im Spiel: Zeichner, Klang und Funken bei jedem Stich, die Zeile beim Anschauen.</summary>
public partial class GameSession
{
    private RollingRenderer _rolling = null!;

    /// <summary>Für den Probelauf: der Zeichner der Walzwerke und wie viele Stiche schon zu hören waren.</summary>
    public RollingRenderer Mills => _rolling;
    public int PassesHeard { get; private set; }

    private void ConnectRolling()
    {
        AddChild(_rolling = new RollingRenderer(_client, _renderer, _rotors) { Viewer = () => _player.WorldPosition });
        _rolling.PassBegan += (pos, pass, rate) =>
        {
            var gap = pos.Center + new Vec3d(0, Models.MillLine / 16, 0);
            PassesHeard++;
            // je dünner das Stück, desto heller klingt es; mit wenig Kraft zieht es sich
            _audio.Play(Sound.RollPass, gap, 1, (float)System.Math.Clamp(0.9 + pass * 0.04 - (1 - System.Math.Min(1, rate)) * 0.25, 0.6, 1.2));
            var here = _player.WorldPosition;
            if ((gap - here).Length > StampDustRange) return;
            var (x, y, z) = Models.Turn(PowerNet.FacingDir(Facings.Of(_client.World.GetBlock(pos))), (0, 0, RollMotion.Way(pass)));
            var view = Rolling.View(_client.Displays.TryGetValue(pos, out var shown) ? shown : null);
            _particles.OnRollBite(gap, new Vec3d(x, y, z), RollMotion.Shape(view.Program, pass).Wide / 32);
        };
        _rolling.Shed += (gap, way, half, heat) => _particles.OnRolled(gap, way, half, heat);
    }

    /// <summary>Was das angeschaute Walzwerk gerade tut; leer für alles andere.</summary>
    private string RollingLine(BlockPos hit, ushort hitId)
    {
        if (!Rolling.IsMill(hitId)) return "";
        var pos = Rolling.Foot(hit, hitId);
        return Rolling.Line(Rolling.View(_client.Displays.TryGetValue(pos, out var shown) ? shown : null), _rotors.SpeedAt(pos) ?? 0);
    }
}
