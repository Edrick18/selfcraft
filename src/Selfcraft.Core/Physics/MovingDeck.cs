using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>Eine waagerechte Platte, die sich hebt und senkt und trägt, was darauf steht (Aufzug).</summary>
public sealed class MovingDeck
{
    public double X0, Z0, X1, Z1;

    /// <summary>Oberkante und Dicke.</summary>
    public double Top, Thick;

    public double Bottom => Top - Thick;

    /// <summary>So tief darf jemand schon in der Platte stecken und wird noch auf sie gehoben.</summary>
    public const double Lift = 0.6;

    /// <summary>So weit folgt ihr, wer schon darauf steht, in einem Schritt nach unten.</summary>
    public const double Follow = 0.6;

    public bool Under(Vec3d feet, double half) => feet.X + half > X0 && feet.X - half < X1 && feet.Z + half > Z0 && feet.Z - half < Z1;

    public bool Touches(Vec3d feet, double half, double height) => Under(feet, half) && feet.Y < Top && feet.Y + height > Bottom;

    /// <summary>Ganz über der Platte: So stößt niemand, der am Rand steht, beim Hinauffahren an die Kante der Decke daneben.</summary>
    public Vec3d Inside(Vec3d feet, double half) => feet with
    {
        X = System.Math.Clamp(feet.X, System.Math.Min(X0 + half, (X0 + X1) / 2), System.Math.Max(X1 - half, (X0 + X1) / 2)),
        Z = System.Math.Clamp(feet.Z, System.Math.Min(Z0 + half, (Z0 + Z1) / 2), System.Math.Max(Z1 - half, (Z0 + Z1) / 2)),
    };

    /// <summary>
    /// Für Tiere, Reittiere und Gegenstände nach ihrem eigenen Schritt: Steht oder fällt es auf die Platte, die Stelle auf ihrer Oberkante, sonst null.
    /// <paramref name="fell"/> ist, wie weit es in dem Schritt nach unten kam, <paramref name="rode"/>, ob es schon mitfuhr.
    /// </summary>
    public Vec3d? Catch(Vec3d feet, double fell, bool rode)
    {
        if (!Under(feet, -0.05)) return null;
        double above = feet.Y - Top;
        return above <= (rode ? Follow : 1e-3) && above >= -Lift - System.Math.Max(0, fell) ? feet with { Y = Top } : null;
    }
}

public sealed partial class PlayerBody
{
    /// <summary>Die Plattformen in der Nähe; sie bewegen sich zwischen den Schritten.</summary>
    public IReadOnlyList<MovingDeck> Decks { get; set; } = [];

    private MovingDeck? _deck;

    // Wo ihre Oberkante war, als er zuletzt darauf stand: So folgt er ihr auch, wenn das Bild stockt und sie auf einmal ein ganzes Stück weiter ist
    private double _deckTop;

    /// <summary>Steht der Körper gerade auf einer Plattform?</summary>
    public MovingDeck? OnDeck => OnGround ? _deck : null;

    /// <summary>Stößt der Körper hier an eine Plattform? Wer schon darin steckt (sie kam von der Seite oder von oben), kommt frei hinaus: Niemand wird eingeklemmt.</summary>
    private bool HitsDeck(Vec3d at)
    {
        foreach (var d in Decks)
            if (d.Touches(at, HalfWidth, Height) && !d.Touches(Position, HalfWidth, Height)) return true;
        return false;
    }

    /// <summary>Vor jedem Schritt: Wer auf einer Plattform steht, ist genau auf ihrer Oberkante, wie weit sie sich auch bewegt hat.</summary>
    private void RideDeck(IBlockAccess world)
    {
        foreach (var d in Decks)
        {
            double up = d.Top - Position.Y;
            bool rides = _deck == d && System.Math.Abs(_deckTop - Position.Y) <= MovingDeck.Follow, lifted = up > 0 && up <= MovingDeck.Lift;
            if (!d.Under(Position, HalfWidth) || !rides && !lifted) continue;
            var to = Position with { Y = d.Top + 1e-4 };
            if (Collides(world, to)) to = d.Inside(to, HalfWidth);
            if (Collides(world, to)) continue; // darüber ist zu: Die Plattform fährt durch ihn hindurch, statt ihn zu zerdrücken
            if (!rides) Stepped(up);
            Position = to;
            if (Velocity.Y < 0) Velocity = Velocity with { Y = 0 };
            (_deck, _deckTop) = (d, d.Top);
            return;
        }
    }

    /// <summary>Nach der senkrechten Bewegung: Auf welcher Plattform steht er jetzt?</summary>
    private void FindDeck()
    {
        _deck = null;
        if (Velocity.Y > 0) return;
        foreach (var d in Decks)
        {
            if (System.Math.Abs(Position.Y - d.Top) >= 0.02 || !d.Under(Position, HalfWidth)) continue;
            (_deck, _deckTop) = (d, d.Top);
            if (OnGround) continue;
            // in einem winzigen Schritt fällt er nicht bis an sie heran und steht doch auf ihr
            OnGround = true;
            Velocity = Velocity with { Y = 0 };
        }
    }
}
