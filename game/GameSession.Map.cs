using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Maps;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Spielsitzung, Teil Karte: Gedächtnis, große Karte (M) und kleine Karte am Rand (F6).</summary>
public partial class GameSession
{
    /// <summary>So viel Zeit bekommt das Eintragen neuer Chunks je Bild höchstens.</summary>
    private const double LearnMilliseconds = 1;

    private MapScreen _map = null!;
    private MiniMap _mini = null!;
    private MapStore _mapStore = null!;
    private MapSheets _mapSheets = null!;
    private readonly Queue<(int X, int Z)> _toLearn = new();
    private readonly HashSet<(int X, int Z)> _learning = [];

    public PauseMenu Pause => _pause;
    public MapScreen MapScreen => _map;
    public MiniMap MiniMap => _mini;
    public MapStore MapStore => _mapStore;
    public MapSheets MapSheets => _mapSheets;

    /// <summary>Was die Karte den Spiel-Thread zuletzt gekostet hat, in Millisekunden: Eintragen, Speichern, Bilder (für den Probelauf).</summary>
    public (double Learn, double Store, double Sheets) MapCosts { get; private set; }

    public double MapMilliseconds => MapCosts.Learn + MapCosts.Store + MapCosts.Sheets;

    /// <summary>Chunk-Säulen, die noch einzutragen sind (für den Probelauf).</summary>
    public int MapWaiting => _toLearn.Count;

    private void ConnectMap()
    {
        _mapStore = new MapStore(Path.Combine(Main.MapsDirectory, MapStore.FolderName(_client.MapKey)));
        _mapSheets = new MapSheets(_mapStore);
        _mini = new MiniMap(_client, _mapSheets) { Me = () => (_player.WorldPosition.X, _player.WorldPosition.Z, (float)_player.Body.Yaw), Others = () => _others.Shown };
        _mini.MakeRoom = _hud.MakeRoomFor;
        _mini.BigMap = () => _map.IsOpen ? _map.Places.Window : default;
        AddChild(_mini);
        _map = new MapScreen(_client, _mapSheets) { Me = _mini.Me, Others = _mini.Others, HeightAt = (x, z) => _mapStore.ColumnAt(x, z)?.Ground };
        AddChild(_map);
        _map.CloseRequested += () => SetMapOpen(false);
        _map.MiniChanged += _mini.ComeForward;
    }

    private void CloseMapStore()
    {
        GameSettings.SaveMap(0, now: true);
        _mapStore.Dispose();
    }

    /// <summary>Große Karte öffnen oder schließen. Verbietet die Welt die Karte, geht sie nicht auf.</summary>
    public void SetMapOpen(bool open)
    {
        if (open)
        {
            if (!_client.MapAllowed || _hud.DeathVisible) return;
            _map.Open();
            MouseCapture.Release();
            return;
        }
        if (!_map.IsOpen) return;
        _map.Close();
        if (!_pause.Visible && !_hud.DeathVisible && !_lexicon.IsOpen) MouseCapture.Capture();
    }

    /// <summary>Große und kleine Karte (M, F6); wahr, wenn die Taste der Karte galt.</summary>
    private bool MapKey(InputEvent e)
    {
        if (KeyMap.Pressed(GameAction.Map, e) && _loaded && (_map.IsOpen || _client.MapAllowed))
        {
            SetMapOpen(!_map.IsOpen);
            return true;
        }
        if (KeyMap.Pressed(GameAction.Minimap, e) && _client.MapAllowed)
        {
            _mini.Shown = !_mini.Shown;
            return true;
        }
        return false;
    }

    // ---------------- Eintragen, was man sieht ----------------

    private void MapEvent(ClientEvent e)
    {
        switch (e)
        {
            case ClientEvent.ChunkLoaded c:
                Learn(c.Pos.X, c.Pos.Z);
                break;
            case ClientEvent.BlockChanged b when _client.MapAllowed && b.OldBlock != b.NewBlock && _mapStore.Concerns(b.Pos):
                Learn(b.Pos.X >> WorldConstants.ChunkShift, b.Pos.Z >> WorldConstants.ChunkShift);
                break;
            case ClientEvent.RulesChanged:
                if (_client.MapAllowed)
                    foreach (var chunk in _client.World.All)
                        if (chunk.Pos.Y == 0) Learn(chunk.Pos.X, chunk.Pos.Z); // was bisher nicht eingetragen werden durfte
                if (!_client.MapAllowed) SetMapOpen(false);
                break;
        }
    }

    private void Learn(int cx, int cz)
    {
        if (_client.MapAllowed && _learning.Add((cx, cz))) _toLearn.Enqueue((cx, cz));
    }

    private void StepMap(double delta)
    {
        long start = Stopwatch.GetTimestamp();
        while (_toLearn.Count > 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds < LearnMilliseconds)
        {
            var (x, z) = _toLearn.Dequeue();
            _learning.Remove((x, z));
            _mapStore.Learn(_client.World, x, z); // fehlt noch ein Chunk der Säule, meldet dessen Ankunft sie wieder an
        }
        double learn = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _mapStore.Step(delta);
        double store = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _mapSheets.Step(delta);
        MapCosts = (learn, store - learn, Stopwatch.GetElapsedTime(start).TotalMilliseconds - store);
        GameSettings.SaveMap(delta);
    }
}
