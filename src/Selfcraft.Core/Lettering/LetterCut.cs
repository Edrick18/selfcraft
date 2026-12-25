namespace Selfcraft.Core.Lettering;

/// <summary>
/// Ein Schnitt der Schrift: womit das gemeinsame Skelett (<see cref="LetterShapes"/>) nachgezogen wird. Alle Maße in Tausendsteln der Schriftgröße.
/// </summary>
public sealed record LetterCut
{
    /// <summary>Name des Schnitts in der Schriftdatei.</summary>
    public required string Name { get; init; }

    /// <summary>Breite und Dicke der Feder.</summary>
    public required double NibWidth { get; init; }
    public required double NibDepth { get; init; }

    /// <summary>So schräg liegt die Feder, in Grad.</summary>
    public required double NibAngle { get; init; }

    /// <summary>So viel größer als das Skelett erscheinen die fertigen Buchstaben: Sie sollen nirgends kleiner wirken als die eingebaute Schrift.</summary>
    public const double Size = 1.03;

    /// <summary>So viel breiter als das Skelett werden die Buchstaben gezogen.</summary>
    public required double Stretch { get; init; }

    /// <summary>So viel breiter läuft ein Strich zu seinem gerade abgeschnittenen Ende hin aus.</summary>
    public required double Flare { get; init; }

    /// <summary>Unruhe der Kanten.</summary>
    public required double Rough { get; init; }

    /// <summary>So verschieden sind die Striche eines Buchstabens dick und ihre Enden schief; 0: gar nicht.</summary>
    public required double Uneven { get; init; }

    /// <summary>So weit darf eine Schnittfläche von der Rundung abweichen; 0 lässt Rundungen rund.</summary>
    public required double Facet { get; init; }

    /// <summary>Luft neben einem geraden Stamm.</summary>
    public required double Side { get; init; }

    /// <summary>Breite jeder Ziffer: Alle sind gleich breit, damit Zahlen in Listen untereinander stehen.</summary>
    public required double Digit { get; init; }

    /// <summary>Federbreite des ruhigen Schnitts, für den Tupfen und Zeichen bemessen sind.</summary>
    public const double TextNib = 103;

    /// <summary>Buchstaben, die im selben Wort schon einmal kurz davor standen, bekommen eine zweite, etwas andere Form.</summary>
    public bool Twice { get; init; }

    /// <summary>Für alles, was man liest: Breitfeder, ruhige Kanten.</summary>
    public static readonly LetterCut Text = new()
    {
        Name = "Text", NibWidth = TextNib, NibDepth = 56, NibAngle = 24, Stretch = 1, Flare = 0.05, Rough = 3, Uneven = 0.25, Facet = 0, Side = 84, Digit = 571,
    };

    /// <summary>Für Überschriften und Knöpfe: kräftiger, mit dem Messer geschnitten.</summary>
    public static readonly LetterCut Heading = new()
    {
        Name = "Heading", NibWidth = 142, NibDepth = 72, NibAngle = 24, Stretch = 1.05, Flare = 0.1, Rough = 11, Uneven = 1.25, Facet = 22, Side = 78, Digit = 571, Twice = true,
    };
}
