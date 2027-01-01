using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Paket Leisure im Spiel: Zeichner von Springbrunnen, Glasbecken, Schneemännern, Feuerwerk und Gartenschmuck, ihre Klänge und die Zeilen beim Anschauen.</summary>
public partial class GameSession
{
    /// <summary>Auch für den Probelauf.</summary>
    public FountainRenderer Fountains { get; private set; } = null!;
    public TankRenderer Tanks { get; private set; } = null!;
    public SnowmanRenderer SnowFigures { get; private set; } = null!;
    public FireworkRenderer Fireworks { get; private set; } = null!;
    public TrinketRenderer Trinkets { get; private set; } = null!;

    private void ConnectLeisure()
    {
        AddChild(Fountains = new FountainRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
        AddChild(Tanks = new TankRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
        AddChild(SnowFigures = new SnowmanRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
        AddChild(Fireworks = new FireworkRenderer(_client, _renderer) { Listener = () => _player.WorldPosition });
        AddChild(Trinkets = new TrinketRenderer(_client, _renderer) { Viewer = () => _player.WorldPosition });
        _watch.Add(FountainRenderer.Wants, Fountains.Refresh);
        _watch.Add(TankRenderer.Wants, Tanks.Refresh);
        _watch.Add(SnowmanRenderer.Wants, SnowFigures.Refresh);
        _watch.Add(FireworkRenderer.Wants, Fireworks.Refresh);
        _watch.Add(TrinketRenderer.Wants, Trinkets.Refresh);
        Fireworks.Heard += (sound, at, volume, pitch) => _audio.Play(sound, at, volume, pitch);
        Trinkets.Rings += (sound, at, volume, pitch) => _audio.Play(sound, at, volume, pitch);
        _ambient.Sources.Add(() => Fountains.Running.Select(p => (Sound.LoopFountain, p.Center, LeisureIds.IsSpout(_client.World.GetBlock(p)) ? 0.7f : 1f)));
        _ambient.Sources.Add(() => Fireworks.Hissing.Select(p => (Sound.LoopSparks, p.Center, 1f)));
    }

    private void RefreshLeisure(BlockPos pos)
    {
        Fountains.Refresh(pos);
        Tanks.Refresh(pos);
        SnowFigures.Refresh(pos);
        Fireworks.Refresh(pos);
        Trinkets.Refresh(pos);
    }

    private void UnloadLeisure(ChunkPos chunk)
    {
        Fountains.OnChunkUnloaded(chunk);
        Tanks.OnChunkUnloaded(chunk);
        SnowFigures.OnChunkUnloaded(chunk);
        Fireworks.OnChunkUnloaded(chunk);
        Trinkets.OnChunkUnloaded(chunk);
    }

    private void StepLeisure()
    {
        Fountains.Daylight = Tanks.Daylight = SnowFigures.Daylight = Fireworks.Daylight = Trinkets.Daylight = _sky.Daylight;
        Fireworks.OpenAir = _openAir;
    }

    /// <summary>Wie es dem Becken oder dem Schneemann geht.</summary>
    private string LeisureLine(BlockPos hit, ushort id)
    {
        if (LeisureIds.IsTank(id)) return LeisureRules.TankLine(LeisureRules.View(_client.Displays.GetValueOrDefault(hit)), true);
        if (!LeisureIds.IsSnowman(id)) return "";
        var foot = LeisureIds.IsSnowmanTop(id) ? hit.Offset(0, -1, 0) : hit;
        return Snowmen.Line(Snowmen.View(_client.Displays.GetValueOrDefault(foot))) ?? "";
    }
}
