using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.Entities;

// Auf einer Plattform stehen (Aufzug): Der Server setzt den Körper darauf, der eigene Schritt sinkt dann nicht hindurch
public sealed partial class EntityBody
{
    /// <summary>Die Plattform, auf der der Körper steht.</summary>
    public MovingDeck? Deck { get; private set; }

    public void Rest(Vec3d at, MovingDeck deck)
    {
        Position = at;
        Velocity = Velocity with { Y = 0 };
        OnGround = true;
        Deck = deck;
    }

    public void LeaveDeck() => Deck = null;

    /// <summary>Nach der senkrechten Bewegung: Trägt ihn die Plattform?</summary>
    private bool HeldByDeck(double vy)
    {
        if (Deck is not { } d || vy > 0 || !d.Under(Position, 0) || Position.Y > d.Top || Position.Y < d.Top - MovingDeck.Lift) return false;
        Position = Position with { Y = d.Top + 1e-4 };
        return true;
    }
}
