using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;

namespace Selfcraft.Game;

/// <summary>Was sich der Spieler selbst einrichtet: Geräusche als Text und angeheftete Rezepte, beides in <see cref="Ui.Hud"/> zu sehen.</summary>
public partial class GameSession
{
    private readonly RecipePins _pins = new();

    public RecipePins Pins => _pins;

    private void ConnectComfort()
    {
        _hud.Listening = () => (_player.Body.Eye, _player.Body.Yaw);
        _audio.Heard += _hud.Hear;

        string world = MapStore.FolderName(_client.MapKey);
        _pins.Read(GameSettings.PinsOf(world));
        _pins.Changed += () => GameSettings.KeepPins(world, _pins.Write());
        (_hud.Pins, _inventory.Pins, _lexicon.Pins) = (_pins, _pins, _pins);
        _hud.PinStock = PinStock;

        _pause.AskRecord = _client.AskRecord;
        _pause.RecordNow = () => (_client.Record, _client.RecordVersion, _client.Calendar);
    }

    /// <summary>Was im Inventar, in der Nebenhand und gerade im Raster liegt.</summary>
    private Inventory PinStock()
    {
        var have = new Inventory(400);
        var bag = _client.Inventory.Snapshot();
        for (int i = 0; i < bag.Length; i++)
            if (!_client.Inventory.IsBagSlot(i)) have.Add(bag[i]);
        have.Add(_client.OffHand);
        foreach (var s in _client.Grid) have.Add(s);
        return have;
    }
}
