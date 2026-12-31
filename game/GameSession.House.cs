using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Paket House im Spiel: bewegte Teile, Wasser und Klänge, Radio, Spiegel und die Hinweise unter dem Fadenkreuz.</summary>
public partial class GameSession
{
    private HouseRenderer _house = null!;
    private RadioPlayer _radio = null!;

    public HouseRenderer House => _house;
    public RadioPlayer Radio => _radio;

    /// <summary>Schläge der Standuhren, die noch ausstehen: in wie vielen Sekunden und wo.</summary>
    private readonly List<(double In, BlockPos At)> _strikes = [];

    private void ConnectHouse()
    {
        AddChild(_house = new HouseRenderer(_client, _renderer) { Listener = () => _player.WorldPosition });
        AddChild(_radio = new RadioPlayer(_renderer) { Radios = () => _house.Radios, Listener = () => _player.WorldPosition });
        _ambient.Sources.Add(() => _house.Sounding);
        _watch.Add(HouseRenderer.Wants, _house.Refresh);
        _house.Chimes += (pos, times) =>
        {
            for (int i = 0; i < times; i++) _strikes.Add((i * 1.9, pos));
        };
        _player.LookedInMirror += () => SetCharacterOpen(true);
    }

    private void StepHouse(double delta)
    {
        _house.Daylight = _sky.Daylight;
        for (int i = _strikes.Count - 1; i >= 0; i--)
        {
            var (left, at) = _strikes[i];
            if (left <= 0) _audio.Play(Sound.ClockChime, at.Center + new Vec3d(0, 1, 0));
            if (left <= 0) _strikes.RemoveAt(i);
            else _strikes[i] = (left - delta, at);
        }
    }

    /// <summary>Was ein Rechtsklick auf ein Stück des Pakets tut; null: nichts Besonderes.</summary>
    private static string? HouseHint(ushort block, ushort held)
    {
        if (!HouseIds.Is(block)) return held != 0 ? null : SnuffedLamps.Is(block) ? "anzünden" : SnuffedLamps.Switches(block) ? "auslöschen" : ElectricLamps.Is(block) ? "aus und an" : null;
        var part = HouseIds.PartOf(block);
        if (HouseIds.IsDisplay(block)) return held == 0 ? "herunternehmen" : part == HousePart.CoatRack ? "aufhängen" : "hinlegen";
        bool vessel = Barrels.IsBucket(held) || Stowage.IsJug(held) || held is WaterCans.Empty or WaterCans.Full;
        return part switch
        {
            _ when HouseIds.Kind(part).Phases == 3 => "aus und an",
            HousePart.Sink or HousePart.Basin or HousePart.Tub or HousePart.Shower when held == ItemIds.Cup => "Wasser trinken",
            HousePart.Sink or HousePart.Basin or HousePart.Tub or HousePart.Shower when vessel => held == ItemIds.BucketWater ? "ausgießen" : "füllen",
            HousePart.Tub when HouseIds.IsBath(block) => HouseIds.Of(block).Half == 1 ? "hineinlegen" : "Hahn, mit Umschalt Stöpsel ziehen",
            HousePart.Sink or HousePart.Basin or HousePart.Tub or HousePart.Shower => "Hahn auf und zu",
            HousePart.Toilet => "hinsetzen, mit Umschalt spülen",
            HousePart.TowelRail => "abtrocknen",
            HousePart.WallClock or HousePart.TallClock => "Uhrzeit ablesen",
            HousePart.Mirror when HouseIds.StyleOf(block) != 2 => "sich ansehen",
            _ => null,
        };
    }
}
