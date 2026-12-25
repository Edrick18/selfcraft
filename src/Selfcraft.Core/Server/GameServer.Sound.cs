using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was zu hören ist, sagt der Server: So hören alle in der Nähe dasselbe, auch die Taten der anderen.
/// Schritte und das Klopfen beim Abbauen spielt jedes Spiel selbst.
/// </summary>
public sealed partial class GameServer
{
    private void EmitSound(Sound sound, Vec3d at, float gain = 1, float pitch = 1, PlayerSession? only = null)
    {
        if (sound == Sound.None || _catchingUp && sound is not (Sound.AlarmBell or Sound.Yawn)) return; // sonst hämmerte im Zeitraffer alles 24-mal
        var msg = new SoundMsg(sound, at, gain, pitch);
        if (only is not null)
        {
            only.Conn.Send(msg);
            return;
        }
        double range = Sounds.Info(sound).Range;
        foreach (var p in _players.Values)
            if ((p.Position - at).Length <= range) p.Conn.Send(msg);
    }

    /// <summary>Ein gesetzter Block: ein schwerer, tiefer Schritt auf seinem Material.</summary>
    private void EmitPlaced(BlockPos pos, ushort id) =>
        EmitSound(Sounds.Step(Sounds.Ground(id)), pos.Center, Sounds.PlaceGain, Sounds.PlacePitch);

    /// <summary>Ein Gegenstand wird irgendwo hingelegt, eingesteckt oder aufgenommen: Er klingt nach seinem Stoff, für die in der Nähe.</summary>
    private void EmitPut(ushort item, Vec3d at, bool taken = false) => EmitSound(HandlingNoise.Of(item), at, 1.8f, taken ? 1.08f : 0.94f);

    // ---------------- Deckel und Türen von Behältern ----------------

    /// <summary>Was gerade offen steht: solange jemand hineinschaut.</summary>
    private readonly Dictionary<BlockPos, (Sound Close, float Gain, float Pitch)> _openLids = new();

    private void OpenLid(BlockPos pos, ContainerKind kind)
    {
        if (Sounds.Lids(kind, _world.GetBlock(pos)) is { } lid && _openLids.TryAdd(pos, (lid.Close, lid.Gain, lid.Pitch))) EmitSound(lid.Open, pos.Center, lid.Gain, lid.Pitch);
    }

    /// <summary>In jedem Takt: Schaut niemand mehr hinein, fällt der Deckel zu.</summary>
    private void TickLids()
    {
        if (_openLids.Count == 0) return;
        foreach (var (pos, lid) in _openLids.ToArray())
        {
            if (_players.Values.Any(s => IsViewing(s, pos))) continue;
            _openLids.Remove(pos);
            if (_world.IsLoaded(pos.X, pos.Y, pos.Z) && ContainerRules.KindOf(_world.GetBlock(pos)) != ContainerKind.None) EmitSound(lid.Close, pos.Center, lid.Gain, lid.Pitch * 0.94f);
        }
    }
}
