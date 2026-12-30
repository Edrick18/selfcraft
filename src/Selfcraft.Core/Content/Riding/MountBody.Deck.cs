using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

public sealed partial class MountBody
{
    /// <summary>Die Plattformen in der Nähe (Aufzug).</summary>
    public IReadOnlyList<MovingDeck> Decks { get; set; } = [];

    private MovingDeck? _deck;
    private double _deckTop;

    /// <summary>Nach jedem Schritt: Steht oder fällt das Tier auf eine Plattform, trägt sie es samt Reiter.</summary>
    public void RideDecks(IBlockAccess world, double dt)
    {
        var rode = _deck;
        _deck = null;
        if (Rise > 0.5) return; // es springt
        foreach (var d in Decks)
        {
            // stockte das Bild, ist sie auf einmal ein ganzes Stück weiter
            var from = rode == d ? Position with { Y = Position.Y + d.Top - _deckTop } : Position;
            if (d.Catch(from, -Rise * dt, rode == d) is not { } on) continue;
            on = on with { Y = on.Y + 1e-4 };
            if (Collides(world, on)) on = d.Inside(on, HalfWidth);
            if (Collides(world, on)) continue;
            (Position, Rise, OnGround, _deck, _deckTop) = (on, 0, true, d, d.Top);
            return;
        }
    }
}
