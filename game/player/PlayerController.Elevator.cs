using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Aufzug: mitfahren, Hebel am Pfosten, Plattform und Schienen ansetzen.</summary>
public partial class PlayerController
{
    /// <summary>Vor der Bewegung in jedem Bild: Welche Plattformen tragen oder halten auf?</summary>
    public void BoardElevators()
    {
        _body.Decks = _client.DecksNear(_body.Position);
        _client.MountBody.Decks = _client.MountId == 0 ? [] : _client.DecksNear(_client.MountBody.Position);
    }

    /// <summary>Steht der Spieler gerade auf einer Plattform?</summary>
    public MovingDeck? OnDeck => _body.OnDeck;

    /// <summary>Die Plattform im Blick, wenn nichts davor ist.</summary>
    public (ElevatorView View, ElevatorPart Part)? AimedElevator
    {
        get
        {
            if (_client.Lifts.Count == 0 || TargetCreature is not null) return null;
            return _client.AimElevator(AimEye, AimLook, Reach) is { } a && !(Target is { } t && t.Distance < a.Distance) ? (a.View, a.Part) : null;
        }
    }

    public string ElevatorState((ElevatorView View, ElevatorPart Part) aimed) => aimed.Part switch
    {
        ElevatorPart.Up => "Hebel: hinauf",
        ElevatorPart.Down => "Hebel: hinab",
        _ => _client.Inventory.SelectedStack.IsEmpty && aimed.View.V == 0 ? "Umschalt und Rechtsklick nimmt sie ab" : "",
    };

    private bool ElevatorClick(ItemStack held, RayHit? hit)
    {
        bool sneak = KeyMap.Held(GameAction.Sneak);
        if (AimedElevator is { } aimed)
        {
            if (sneak && held.IsEmpty) _client.TakeElevator(aimed.View.Id);
            else if (!sneak && aimed.Part != ElevatorPart.Deck) _client.PullElevator(aimed.View.Id, aimed.Part);
            else return false;
            _placeTimer = 1e9; // je Druck einmal
            return true;
        }
        if (hit is not { } h || sneak) return false;
        ushort block = _client.World.GetBlock(h.Block);
        bool takes = Meadow.IsElevatorSwitch(block) || Meadow.IsElevatorRail(block) && (held.Id == MeadowItems.ElevatorPlatform || held.Id == BlockIds.ElevatorRail);
        if (!takes) return false;
        _client.UseBlock(h.Block);
        _placeTimer = held.Id == BlockIds.ElevatorRail ? 0.25 : 1e9;
        return true;
    }
}
