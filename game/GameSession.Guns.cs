using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Schusswaffen und Waffenbank im Spiel: Schuss mit Blitz und Rauch, was auf den Bänken liegt, die Wahl des Bauplans und das Umbaufenster.</summary>
public partial class GameSession
{
    private GunRenderer _guns = null!;
    private WeaponBenchRenderer _benches = null!;
    private BenchPicker _benchPicker = null!;
    private GunWindow _gunWindow = null!;

    /// <summary>Für den Probelauf.</summary>
    public GunRenderer GunView => _guns;
    public WeaponBenchRenderer BenchView => _benches;
    public BenchPicker BenchPicker => _benchPicker;
    public GunWindow GunWindow => _gunWindow;

    private bool GunWindowsOpen => _benchPicker.IsOpen || _gunWindow.IsOpen || _wallPicker.IsOpen || _buildWindow.IsOpen;

    private bool GunWindowsCovered { set => _benchPicker.Covered = _gunWindow.Covered = _wallPicker.Covered = _buildWindow.Covered = value; }

    /// <summary>Nach den Teilchen und den Mitspielern, vor den Fenstern.</summary>
    private void ConnectGuns()
    {
        AddChild(_guns = new GunRenderer(_client, _renderer, _particles)
        {
            PointsOf = id => id == _client.PlayerId ? _player.GunPoints : _others.GunPoints(id),
        });
        AddChild(_benches = new WeaponBenchRenderer(_client, _renderer, _particles));
        AddChild(_benchPicker = new BenchPicker(_client));
        AddChild(_gunWindow = new GunWindow(_client));
        _player.RefitRequested += () => OpenGunWindow(null);
        ConnectWalls(); // Muster für Wände (content/Walls.cs)
        ConnectBuild(); // Bauwerkzeuge (content/Modes.Build.cs)
    }

    private void CloseGunWindows()
    {
        _benchPicker.Close();
        _gunWindow.Close();
        _wallPicker.Close();
        _buildWindow.Close();
    }

    private void OpenGunWindow(BlockPos? bench)
    {
        if (_hud.DeathVisible) return;
        if (_inventory.IsOpen) _inventory.Close();
        CloseLexicon(recapture: false);
        _gunWindow.Open(bench);
        if (_gunWindow.IsOpen) MouseCapture.Release();
    }

    private void GunEvent(ClientEvent e)
    {
        switch (e)
        {
            case ClientEvent.BenchOpened { Refit: true } refit:
                OpenGunWindow(refit.Pos);
                break;
            case ClientEvent.BenchOpened choose when !_hud.DeathVisible:
                if (_inventory.IsOpen) _inventory.Close();
                CloseLexicon(recapture: false);
                _benchPicker.Open(choose.Pos);
                MouseCapture.Release();
                break;
            case ClientEvent.BenchChanged bench:
                _benches.Refresh(bench.Pos);
                break;
            case ClientEvent.GunBuildAdded:
                // die Nummer kann vor den Teilen angekommen sein: alles noch einmal ansehen, was eine Waffe zeigt
                _hud.UpdateHotbar(_client.Inventory, _client.OffHand);
                _inventory.Refresh();
                _gunWindow.Refresh();
                break;
            case ClientEvent.InventoryChanged:
                _gunWindow.Refresh();
                _benchPicker.Refresh();
                break;
            case ClientEvent.GunLit lit:
                _guns.OnLit(lit.Player);
                _others.OnGun(lit.Player, 0);
                _mirror.OnGun(lit.Player, 0); // die eigene Figur in der Außenansicht
                break;
            case ClientEvent.GunFired fired:
                _guns.OnShot(fired.Shot);
                _mirror.OnGun(fired.Shot.Player, 1);
                if (fired.Shot.Player == _client.PlayerId) _player.OnOwnShot(fired.Shot.Gun);
                else _others.OnGun(fired.Shot.Player, 1);
                break;
            case ClientEvent.GunCases cases:
                _guns.OnCases(cases.Player, cases.Case, cases.Count);
                break;
            case ClientEvent.BulletsHit hits:
                _guns.OnHits(hits.Hits);
                break;
            case ClientEvent.Died:
                CloseGunWindows();
                break;
        }
    }

    private void StepGuns()
    {
        _player.FlashLight = _guns.Light;
        _guns.ThroughScope = _player.Scoped.Amount;
        _hud.SetScope(_player.Scoped.Amount, _player.Scoped.Fine);
        _hud.OnSights = _player.OnSights;
        _hud.SetAimSpread(_player.AimSpread);
        _hud.AimReady = _player.AimReady;
        StepBuild(); // content/Modes.Build.cs
    }
}
