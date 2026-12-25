using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Das Dampfnetz im Spiel: Manometer, Ventil und Dampfhammer mit Klang und Funken, die Zeile beim Anschauen.</summary>
public partial class GameSession
{
    private SteamRenderer _steam = null!;

    /// <summary>Für den Probelauf: der Zeichner des Dampfnetzes, wie oft ein Dampfhammer aufschlug.</summary>
    public SteamRenderer SteamView => _steam;
    public int SteamStrikes { get; private set; }

    private void ConnectSteam()
    {
        AddChild(_steam = new SteamRenderer(_client, _renderer));
        _ambient.Sources.Add(() => _steam.Sounding);
        _steam.Exhausted += at => _audio.Play(Sound.SteamExhaust, at);
        _steam.Struck += pos =>
        {
            var anvil = Steam.HammerAnvil(pos);
            _audio.Play(Sound.SteamStrike, anvil.Center);
            _particles.OnSteamHammerStruck(anvil, _anvils.GlowsAt(anvil));
            SteamStrikes++;
        };
    }

    private (BlockPos Pos, ushort Id, ulong At, string Text) _steamLine;

    /// <summary>Druck im Netz für Kessel und Leitung, was der Dampfhammer gerade tut; leer für alles andere.</summary>
    private string SteamLine(BlockPos pos, ushort id)
    {
        if (Steam.IsHammer(id))
        {
            var foot = Steam.HammerFoot(pos, id);
            var anvil = Steam.HammerAnvil(foot);
            var item = _client.Anvils.TryGetValue(anvil, out var v) ? v.Item : ItemStack.Empty;
            var piece = _client.PieceOn(anvil);
            return Steam.HammerText(TripHammers.State(Anvils.Is(_client.World.GetBlock(anvil)), item, piece, steam: true), _client.WorksRate(foot) > 0, piece?.Wrong() ?? 0);
        }
        if (!Steam.IsMain(id) && !Steam.IsBoiler(id)) return "";
        ulong now = Time.GetTicksMsec();
        // das Netz abzugehen kostet etwas; zweimal je Sekunde reicht
        if (_steamLine.Pos == pos && _steamLine.Id == id && now - _steamLine.At < 500) return _steamLine.Text;
        string text = Steam.Line(_client.World, pos, id, _client.WorksRate);
        _steamLine = (pos, id, now, text);
        return text;
    }
}
