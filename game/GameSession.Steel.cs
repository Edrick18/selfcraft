using System.Collections.Generic;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Puddelofen und Konverter im Spiel (Paket Steel): Zeichner, Klang und Funken, die Zeilen beim Anschauen.</summary>
public partial class GameSession
{
    private SteelRenderer _steel = null!;

    /// <summary>Für den Probelauf.</summary>
    public SteelRenderer Steel => _steel;

    private void ConnectSteel()
    {
        AddChild(_steel = new SteelRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
        _watch.Add(SteelRenderer.Wants, _steel.Refresh);
        _steel.Roars += (at, blown) => _audio.Play(Sound.ConverterRoar, at, 1, (float)(0.85 + 0.25 * Converting.Flame(blown)));
        _steel.Stirred += at => _audio.Play(Sound.PuddleStir, at);
        _steel.Sprays += (mouth, way, count, brown) => _particles.OnConverterBlow(mouth, way, count, brown);
        _steel.Spatters += (at, count) => _particles.OnIronSpatter(at, count);
    }

    /// <summary>Was Puddelofen, Konverter oder Kokille gerade tun.</summary>
    private string SteelLine(BlockPos hit, ushort hitId)
    {
        if (SteelIds.IsMold(hitId)) return Converting.Line(Converting.ViewMold(_client.Displays.GetValueOrDefault(hit)));
        if (SteelIds.IsFurnace(hitId))
            return Puddling.Parts(_client.World.GetBlock, hit).Hearth is { } hearth ? Puddling.Line(Puddling.View(_client.Displays.GetValueOrDefault(hearth))) : "Daneben fehlt der Herd des Puddelofens";
        return Converting.Line(Converting.VesselOf(_client.World.GetBlock, hit) is { } vessel ? Converting.View(_client.Displays.GetValueOrDefault(vessel)) : null);
    }
}
