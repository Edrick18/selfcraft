using Selfcraft.Core.Net;

namespace Selfcraft.Core.World;

/// <summary>Wie ein Kampf an der Schnur ausgeht.</summary>
public enum FightEnd : byte
{
    None,    // noch im Gange
    Snapped, // die Schnur ist gerissen, Haken und Köder sind weg
    Slipped, // zu lange schlaff: er hat den Haken abgeschüttelt
    Landed,  // müde und herangeholt
}

/// <summary>
/// Kampfweise einer Art. <paramref name="Burst"/> und <paramref name="Rest"/>: so lange dauern Schübe und Pausen (kürzeste, längste Sekunden),
/// <paramref name="Endurance"/>: so viele Sekunden Schub hält ein mittlerer Fisch gegen die Schnur durch, <paramref name="Dart"/>: wie weit er
/// dabei zur Seite schießt (0 geradewegs weg, 1 quer). Alle Zahlen vorläufig.
/// </summary>
public sealed record FightStyle((double Least, double Most) Burst, (double Least, double Most) Rest, double Endurance, double Dart)
{
    /// <summary>Die ersten Arten nach <see cref="FishKind"/>; die späteren tragen ihren Kampf selbst (<see cref="FishDef.Fight"/>).</summary>
    private static readonly FightStyle[] All =
    [
        new((0.5, 1.1), (0.9, 1.8), 4, 0.5),    // Barsch: kurze Rucke
        new((1.6, 3.2), (1.4, 2.8), 14, 0.25),  // Karpfen: lange, gleichmäßige Fluchten
        new((1.2, 2.4), (1.8, 3.4), 18, 0.7),   // Hecht: steht, dann reißt er los
        new((0.5, 1.2), (0.5, 1.2), 7, 0.9),    // Forelle: unruhig hin und her
        new((1.4, 2.8), (1.0, 2.2), 18, 0.6),   // Lachs: schnell und ausdauernd
        new((2.4, 4.8), (1.2, 2.6), 26, 0.15),  // Wels: zieht wie ein Baumstamm
        new((0.3, 0.7), (0.6, 1.2), 3, 0.8),    // Hering: flattert
        new((1.2, 2.2), (1.4, 2.6), 14, 0.2),   // Kabeljau: schwer und stetig, nach unten
        new((0.4, 0.8), (0.9, 1.6), 3, 0.6),    // Höhlenfisch
        new((0.4, 0.9), (0.7, 1.4), 3.5, 0.6),  // Rotauge
        new((0.2, 0.5), (0.6, 1.2), 1.5, 0.8),  // Elritze: kaum zu spüren
        new((0.8, 1.8), (0.4, 1.0), 13, 0.3),   // Aal: windet sich und zieht zum Grund
        new((0.7, 1.5), (0.3, 0.8), 8, 0.95),   // Makrele: rast hin und her
        new((0.8, 1.6), (1.4, 2.6), 6, 0.1),    // Flunder: macht sich breit wie ein Brett
        new((2.8, 5.5), (0.7, 1.6), 34, 0.35),  // Thunfisch: hört nicht auf
        new((0.3, 0.6), (0.7, 1.3), 2, 0.7),    // Falterfisch
        new((0.9, 1.8), (1.0, 2.0), 9, 0.35),   // Papageifisch: will unter die Korallen
        new((0.4, 0.9), (0.5, 1.0), 5, 0.8),    // Doktorfisch
        new((0.2, 0.4), (0.8, 1.5), 1.2, 0.5),  // Anemonenfisch
    ];

    public static FightStyle Of(FishKind kind) => (int)kind < All.Length ? All[(int)kind] : Fishes.Get(kind).Fight!;
}

/// <summary>
/// Der Kampf zwischen Hand, Schnur und Fisch, gerechnet entlang der Schnur. Der Fisch zieht in Schüben und wird davon müde; die Schnur
/// ist eine Feder, deren Zug (<see cref="Tension"/>, im Maß von <see cref="FishDef.Pull"/>) beim Einholen gegen einen Schub über das steigt, was
/// die Schnur hält. Beim Nachgeben läuft sie mit etwas Reibung von der Rute. Hat die Rolle eine Bremse (<see cref="RodDef.Brake"/>), läuft die Schnur
/// auch ohne Zutun ab, bevor sie reißt; wer dagegen weiterkurbelt, reibt sie langsam durch. Keine Welt, keine Uhr: Den Abstand gibt der Aufrufer vor, wie
/// schnell der Fisch schwimmen will, steht danach in <see cref="Speed"/>. Alle Zahlen vorläufig.
/// </summary>
public sealed class LineFight
{
    /// <summary>Zug je Block, den die Schnur gedehnt und die Rute gebogen ist.</summary>
    public const double Stiffness = 2.6;

    /// <summary>Widerstand des Wassers: Zug je Block in der Sekunde, für den kleinsten Fisch und dazu je Block Länge.</summary>
    public const double Drag = 0.42, DragByLength = 0.35;

    /// <summary>Nachgeben: So viel vom Zug des Fischs bleibt an der ablaufenden Schnur, und so schnell läuft sie ab (Blöcke je Sekunde und Zug).</summary>
    public const double Friction = 0.45, PayOut = 3.2;

    /// <summary>Über der Haltekraft reißt sie nicht sofort: je Sekunde und je Anteil darüber so viel, bei 1 ist sie ab. Darunter erholt sie sich.</summary>
    public const double StrainRate = 7, StrainEase = 0.25;

    /// <summary>
    /// Unter diesem Zug hängt die Schnur durch; nach so vielen Sekunden ist er los (kürzeste und längste Zeit, je Kampf gelost). Hängt sie
    /// wieder straff, vergeht das nur so schnell: Wer immer wieder schlaff lässt, lockert den Haken auch.
    /// </summary>
    public const double SlackPull = 0.08, SlackLeast = 1.8, SlackMost = 2.8, SlackEase = 0.35;

    /// <summary>So viel stärker als im Mittel fällt ein Schub höchstens aus.</summary>
    public const double Fury = 0.45;

    /// <summary>Ein Schub beginnt nicht auf einen Schlag, sondern steigt in dieser Zeit an: Das sieht man und kann nachgeben.</summary>
    public const double RampSeconds = 0.4;

    /// <summary>Müde, sobald er nur noch so viel Kraft hat; so nah holt man ihn an Land.</summary>
    public const double TiredAt = 0.3, LandAt = 2.6;

    /// <summary>
    /// Rutschende Bremse: So viel schneller als beim Nachgeben läuft die Schnur über ihr ab. Kurbelt man dabei weiter, scheuert sie: je Sekunde so viel
    /// auf dem Weg zum Riss für jeden Anteil, um den der Fisch über diesem Teil dessen zieht, was die Bremse hält, und höchstens so viel.
    /// </summary>
    public const double BrakeFlow = 1.6, BrakeWear = 1.3, BrakeWearFrom = 0.75, BrakeWearMost = 0.6;

    /// <summary>Kürzer wird die Schnur beim Einholen nicht; liegt er am Ufer an, dehnt man sie höchstens um so viel.</summary>
    public const double ShortestLine = 1.2, BankStretch = 0.4;

    private readonly RodDef _rod;
    private readonly FightStyle _style;
    private readonly Random _rng;
    private readonly double _pull, _drag, _flee, _slackLimit;
    private double _phaseLeft, _ramp, _fury;

    public LineFight(RodDef rod, FishDef fish, double size, double distance, Random rng)
    {
        _rod = rod;
        _rng = rng;
        _style = FightStyle.Of(fish.Kind);
        _pull = fish.Pull * size;
        _drag = Drag + DragByLength * fish.Length * size;
        _flee = fish.Flee;
        _slackLimit = Between((SlackLeast, SlackMost));
        Line = System.Math.Clamp(distance, ShortestLine, rod.Line);
        // Der Anschlag erschreckt ihn: Es beginnt mit einem Schub
        Surge();
    }

    /// <summary>Länge der Schnur zwischen Rute und Fisch.</summary>
    public double Line { get; private set; }

    /// <summary>Kraft, die er noch hat, 1 bis 0.</summary>
    public double Stamina { get; private set; } = 1;

    /// <summary>Zug an der Schnur im Maß von <see cref="FishDef.Pull"/>; <see cref="Load"/> ist er als Anteil dessen, was sie hält.</summary>
    public double Tension { get; private set; }
    public double Load => Tension / _rod.Strength;

    /// <summary>Wie weit die Schnur schon nachgibt; bei 1 reißt sie.</summary>
    public double Strain { get; private set; }

    /// <summary>So lange hängt sie schon durch.</summary>
    public double SlackFor { get; private set; }

    /// <summary>Womit er gerade zieht, und ob es ein Schub ist.</summary>
    public double Force { get; private set; }
    public bool Surging { get; private set; }

    /// <summary>Wohin er in diesem Schub schießt: −1 links, 0 geradewegs weg, 1 rechts (vom Angler aus).</summary>
    public double Side { get; private set; }

    /// <summary>Wie schnell er sich entlang der Schnur bewegt (Blöcke je Sekunde, positiv ist weg vom Angler).</summary>
    public double Speed { get; private set; }

    /// <summary>Läuft die Schnur gerade über die Bremse ab?</summary>
    public bool Slipping { get; private set; }

    public bool Tired => Stamina <= TiredAt;

    /// <summary>Für Tests und den Probelauf.</summary>
    public void TireForTest(double stamina) => Stamina = stamina;

    private double Between((double Least, double Most) span) => span.Least + _rng.NextDouble() * (span.Most - span.Least);

    private void Surge()
    {
        Surging = true;
        // Wer müde ist, flieht nur noch kurz
        _phaseLeft = Between(_style.Burst) * (0.45 + 0.55 * Stamina);
        _ramp = 0;
        _fury = 1 + _rng.NextDouble() * Fury;
        Side = (_rng.NextDouble() * 2 - 1) * _style.Dart;
    }

    private void Pause()
    {
        Surging = false;
        _phaseLeft = Between(_style.Rest) * (1.6 - 0.6 * Stamina);
    }

    /// <summary>
    /// Ein Schritt. <paramref name="distance"/> ist der wirkliche Abstand zwischen Rutenspitze und Fisch (wer geht oder treibt, verändert ihn
    /// auch), <paramref name="input"/> die Hand: Einholen, Nachgeben, sonst wird die Schnur gehalten. <paramref name="atBank"/>: Näher kann er nicht
    /// mehr kommen, dort ist das Ufer.
    /// </summary>
    public FightEnd Step(double dt, ReelInput input, double distance, bool atBank = false)
    {
        bool near = atBank || distance <= LandAt;
        _phaseLeft -= dt;
        if (Surging)
        {
            _ramp = System.Math.Min(1, _ramp + dt / RampSeconds);
            if (_phaseLeft <= 0) Pause();
        }
        else if (_phaseLeft <= 0 || near && !Tired) Surge(); // vor den Füßen noch einmal los, solange er kann

        // In der Pause steht er und lässt sich nur schwer ziehen; von allein zieht er dann nicht
        Force = Surging ? _pull * _fury * (0.4 + 0.6 * Stamina) * _ramp : System.Math.Min(Tension, _pull * (0.05 + 0.13 * Stamina));

        // Die Hand: Einholen geht umso zäher, je mehr Zug drauf ist; beim Nachgeben läuft nur ab, was über der Reibung zieht
        double stretch = System.Math.Max(0, distance - Line) * Stiffness, held = _rod.Brake > 0 ? _rod.Strength * _rod.Brake : double.MaxValue;
        if (input == ReelInput.Pull && stretch < held) // rutscht die Bremse, dreht die Kurbel leer
            Line = System.Math.Max(atBank ? System.Math.Max(ShortestLine, distance - BankStretch) : ShortestLine, Line - _rod.Reel * System.Math.Max(0.12, 1 - stretch / (_rod.Strength * 1.8)) * dt);
        else if (input == ReelInput.Slack && stretch - (Surging ? Force * Friction : 0) is > 0 and var over)
            Line = System.Math.Min(_rod.Line, Line + System.Math.Min(over * PayOut * dt, over / Stiffness));
        double wear = 0, beyond = System.Math.Max(0, distance - Line) * Stiffness - held;
        Slipping = beyond > 0 && Line < _rod.Line;
        if (Slipping)
        {
            Line = System.Math.Min(_rod.Line, Line + System.Math.Min(beyond * PayOut * BrakeFlow * dt, beyond / Stiffness));
            if (input == ReelInput.Pull) wear = System.Math.Clamp(BrakeWear * (Force / held - BrakeWearFrom), 0, BrakeWearMost);
        }
        Tension = System.Math.Max(0, distance - Line) * Stiffness;

        Speed = System.Math.Clamp((Force - Tension) / _drag, -_flee, _flee);

        // müde wird er vom Ziehen gegen die Schnur, beim freien Schwimmen kaum; ruht er bei schlaffer Schnur, erholt er sich etwas
        double against = System.Math.Min(1.2, Tension / _pull);
        double tiring = Surging ? 0.35 + 1.0 * against : 0.45 * against;
        Stamina = System.Math.Clamp(Stamina - tiring / _style.Endurance * dt + (Tension < SlackPull ? 0.02 * dt : 0), 0, 1);

        Strain = System.Math.Max(0, Strain + (Load > 1 ? (Load - 1) * StrainRate + 0.3 : wear > 0 ? wear : -StrainEase) * dt);
        SlackFor = Tension < SlackPull ? SlackFor + dt : System.Math.Max(0, SlackFor - SlackEase * dt);

        if (Strain >= 1) return FightEnd.Snapped;
        if (SlackFor >= _slackLimit) return FightEnd.Slipped;
        return near && Tired ? FightEnd.Landed : FightEnd.None;
    }
}
