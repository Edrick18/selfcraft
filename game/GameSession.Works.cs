using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Schöpfrad und Pochwerk im Spiel: Wasser und Erz, Klang beim Aufschlag, die Zeile beim Anschauen.</summary>
public partial class GameSession
{
    private WorksRenderer _works = null!;

    /// <summary>Für den Probelauf: der Zeichner von Wasser und Erz, wie oft ein Stempel aufschlug und wie oft davon auf Erz.</summary>
    public WorksRenderer Works => _works;
    public int StampsFallen { get; private set; }
    public int StampsCrushing { get; private set; }

    /// <summary>So weit (Blöcke) sieht man Splitter und Staub am Pochwerk.</summary>
    private const double StampDustRange = 32;

    private void ConnectWorks()
    {
        AddChild(_works = new WorksRenderer(_client, _renderer, _rotors) { Viewer = () => _player.WorldPosition });
        _works.Poured += at => _audio.Play(Sound.ScoopPour, at);
        ConnectRolling(); // Walzwerk (GameSession.Rolling.cs)
        ConnectSteel(); // Puddelofen, Konverter (GameSession.Steel.cs)
        ConnectLeisure(); // Springbrunnen, Glasbecken, Schnee, Feuerwerk (GameSession.Leisure.cs)
        ConnectPantry(); // Rösttrommel, Kupferkessel (GameSession.Pantry.cs)
        ConnectHives(); // Bienenhaltung (GameSession.Hives.cs)
        ConnectWool(); // Spinnerei und Weberei (GameSession.Wool.cs)
        ConnectHearth(); // Kachelofen, Mosaik (content/Hearth.cs)
        ConnectKiln(); // Töpferscheibe und Glasbläserei (content/Kiln.cs)
        ConnectDyeing(); // Färberei, Seide, Seife (GameSession.Dyeing.cs)
        ConnectPipeline(); // Rohrpost (content/Pipeline.cs)
        ConnectMusicPack(); // Instrumente, Plattenspieler, Glocke (content/Music.cs)
        ConnectGames(); // Bretter, Kegelbahn, Zielscheiben (content/Games.cs)
        _rotors.StampFell += (pos, stamp) =>
        {
            ushort id = _client.World.GetBlock(pos);
            var (x, y, z) = Models.Turn(PowerNet.FacingDir(Facings.Of(id)), (Models.StampX(stamp), Models.StampShoeAt, -5.6f));
            var at = pos.Center + new Vec3d(x / 16, y / 16, z / 16);
            bool crushes = _client.Displays.TryGetValue(pos, out var trough) && Draft.StampWorks(trough);
            float pitch = 1 + (stamp - 1) * 0.06f; // jeder Stempel ist etwas anders schwer
            _audio.Play(crushes ? Sound.StampCrush : Sound.StampDrop, at, 1, pitch);
            StampsFallen++;
            if (!crushes) return;
            StampsCrushing++;
            var here = _player.WorldPosition;
            double dx = at.X - here.X, dy = at.Y - here.Y, dz = at.Z - here.Z;
            if (dx * dx + dy * dy + dz * dz < StampDustRange * StampDustRange) _particles.OnStamped(at, trough![0].Id);
        };
    }

    private (BlockPos Pos, ushort Id, ulong At, string Text) _worksLine;

    /// <summary>Was das angeschaute Schöpfrad oder Pochwerk gerade leistet und wie viel Kraft es braucht; leer für alles andere.</summary>
    private (BlockPos Pos, ushort Id, ulong At, string Text) _fieldLine;

    /// <summary>Dreschmaschine und Feldwinde: Den ganzen Streifen abzugehen kostet etwas; zweimal je Sekunde reicht.</summary>
    private string FieldLine(BlockPos pos, ushort id)
    {
        ulong now = Time.GetTicksMsec();
        if (_fieldLine.Pos != pos || _fieldLine.Id != id || now - _fieldLine.At >= 500)
            _fieldLine = (pos, id, now, FieldMachines.Line(_client.World, pos, id, _client.Displays.GetValueOrDefault(pos), _rotors.SpeedAt(pos) > 0) ?? "");
        return _fieldLine.Text;
    }

    private string WorksLine(BlockPos hit, ushort hitId)
    {
        if (Rolling.IsMill(hitId)) return RollingLine(hit, hitId);
        if (Selfcraft.Core.Content.SteelIds.Is(hitId) && !Selfcraft.Core.Content.SteelIds.IsCable(hitId)) return SteelLine(hit, hitId);
        if (Selfcraft.Core.Content.KilnIds.Is(hitId)) return KilnLine(hit, hitId);
        if (Selfcraft.Core.Content.MusicIds.Is(hitId)) return MusicLine(hit, hitId);
        if (Selfcraft.Core.Content.GameIds.Is(hitId)) return GamesLine(hit, hitId);
        if (MachineTools.Is(hitId)) return MachineToolLine(hit, hitId);
        if (Selfcraft.Core.Content.HearthIds.IsStove(hitId)) return HearthLine(hit, hitId);
        if (Selfcraft.Core.Content.LeisureIds.Is(hitId)) return LeisureLine(hit, hitId);
        if (!Draft.IsScoop(hitId) && !Draft.IsStampMill(hitId)) return "";
        var pos = Draft.StampFoot(hit, hitId);
        ushort id = _client.World.GetBlock(pos);
        ulong now = Time.GetTicksMsec();
        // die Felder des Rads abzugehen kostet etwas; zweimal je Sekunde reicht
        if (_worksLine.Pos == pos && _worksLine.Id == id && now - _worksLine.At < 500) return _worksLine.Text;
        _client.Displays.TryGetValue(pos, out var trough);
        string text = Draft.WorksLine(_client.World, pos, id, _client.WorksRate(pos), _rotors.SpeedAt(pos) ?? 0, trough);
        _worksLine = (pos, id, now, text);
        return text;
    }
}
