using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Sandsturm am Himmel, Blick durchs Fernrohr und die Sternkarte vor Augen (Paket Weather, Gruppe Himmel).</summary>
public partial class GameSession
{
    private TelescopeScreen _telescope = null!;
    private StarChartScreen _starChart = null!;
    private BlockPos _telescopeAt;
    private float _telescopeHealth;

    public TelescopeScreen TelescopeScreen => _telescope;
    public StarChartScreen StarChartScreen => _starChart;

    private bool SkyWindowOpen => _telescope.IsOpen || _starChart.IsOpen;

    private void ConnectHimmel()
    {
        AddChild(_telescope = new TelescopeScreen());
        _telescope.CloseRequested += CloseTelescope;
        _telescope.Turned += _player.TurnTelescope;
        _telescope.TurnedByPad += _player.TurnTelescopeByPad;
        _player.TelescopeRequested += OpenTelescope;
        AddChild(_starChart = new StarChartScreen());
        _starChart.Closed += RecaptureAfterWindows;
        _player.StarChartRequested += OpenStarChart;
    }

    public void OpenTelescope(BlockPos at)
    {
        if (!MayPhoto || WindowOpen) return;
        (_telescopeAt, _telescopeHealth) = (at, _client.Stats?.Health ?? 0);
        _player.StartTelescope(at);
        _telescope.Open();
    }

    public void CloseTelescope()
    {
        if (!_telescope.IsOpen) return;
        _telescope.Close();
        _player.EndTelescope();
        RecaptureAfterWindows();
    }

    public void OpenStarChart()
    {
        if (!MayPhoto || WindowOpen) return;
        (_starChart.Latitude, _starChart.Calendar) = (_sky.ShownLatitude, _client.Calendar);
        _starChart.Open();
        MouseCapture.Release();
    }

    /// <summary>Je Bild vor dem Himmel: Staub, Brille, Breite und was gerade offen ist.</summary>
    private void StepHimmel(double delta)
    {
        _sky.Dust = _weather.Dust;
        _sky.Goggles = Mathf.MoveToward(_sky.Goggles, Sandstorms.CoversEyes(_client.Armor) ? 1 : 0, (float)delta * 2);
        _sky.Latitude = _client.Latitude;
        _sky.Telescope = _telescope.IsOpen ? Mathf.Clamp((34 - _telescope.Fov) / 14, 0, 1) : 0;
        _starChart.Latitude = _sky.ShownLatitude;
        _starChart.Calendar = _client.Calendar;
        if (_starChart.IsOpen && !MayPhoto) _starChart.RequestClose();
        if (!_telescope.IsOpen) return;
        float health = _client.Stats?.Health ?? 0;
        // Wer verletzt wird, ist gleich wieder bei sich; ebenso, wenn jemand das Fernrohr abbaut
        if (!MayPhoto || health < _telescopeHealth - 0.05f || !SkyIds.IsTelescope(_client.World.GetBlock(_telescopeAt)))
        {
            CloseTelescope();
            return;
        }
        _telescopeHealth = health;
        _player.TelescopeFov = _telescope.Fov;
        (_telescope.Latitude, _telescope.Calendar) = (_sky.ShownLatitude, _client.Calendar);
        _telescope.Seeing = (float)Stars.Seeing(_client.Calendar, _client.Weather);
    }
}
