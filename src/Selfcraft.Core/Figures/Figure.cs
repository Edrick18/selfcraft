using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Gelenke einer Figur. Jedes dreht alles, was daran hängt. Beine haben drei Teile: oben (Schulter, Hüfte), unten (ab Vorderfußwurzel oder
/// Sprunggelenk) und Fuß. „Links“ ist −X, vorn ist −Z. Beim Schlickgänger sind die Vorderbeine die Arme; der Klüftling hat ein mittleres
/// Beinpaar, seine Ohren sind Kieferzangen, seine Flügel und sein Schwanz die Platten des Panzers. Beim Dornspucker bewegen Flügel und
/// mittleres Beinpaar Hüllblätter, Dorn und Balg, beim Erzrücken die Schalen und Brocken des Rückens;
/// beim Huscher sind die Flügel die Hautfetzen am Rücken.
/// </summary>
public enum Joint : byte
{
    Body, Neck, Head, Jaw, Eyes, EarLeft, EarRight, Tail, TailTip,
    FrontLeft, FrontRight, BackLeft, BackRight,
    FrontLeftLower, FrontRightLower, BackLeftLower, BackRightLower,
    FrontLeftFoot, FrontRightFoot, BackLeftFoot, BackRightFoot,
    WingLeft, WingRight,
    Beard,
    MidLeft, MidRight, MidLeftLower, MidRightLower, MidLeftFoot, MidRightFoot,
}

/// <summary>Ein Gelenk: woran es hängt (null beim Rumpf) und sein Drehpunkt in Blöcken, gemessen an der stehenden Figur.</summary>
public readonly record struct JointInfo(Joint Joint, Joint? Parent, Vector3 Pivot);

/// <summary>
/// Wie sich ein Wesen fortbewegt: Schritt und Galopp auf vier Beinen, Hoppeln, Laufen auf zwei Beinen; Schlurfen des Schlickgängers, Krabbeln
/// des Klüftlings auf sechs Beinen; am Ende die Wassertiere (<c>AnimalMotion.Water.cs</c>).
/// </summary>
public enum GaitKind : byte { Walker, Hopper, Bird, Shambler, Crawler, Spitter, Scurrier, Hulk, Crab, Frog, Duck, Jelly, Fluke, Shark, Ray, Turtle, Octopus, Seal, Gull, Heron, Bogmaw, Duneplow, Rimestilt, Stumpling, Palegill, Urnback }

/// <summary>Bewegungsart einer Figur, Winkel in Rad (<see cref="AnimalMotion"/>).</summary>
public sealed record Gait(GaitKind Kind)
{
    /// <summary>Beinlänge von Schulter oder Hüfte bis zum Boden in Blöcken; daraus folgt, wie weit ein Schritt trägt.</summary>
    public float LegLength { get; init; } = 0.6f;

    /// <summary>So tief sinkt der Halsansatz beim Fressen (Blöcke): Tiere mit langen Beinen kommen sonst nicht ans Gras.</summary>
    public float GrazeDrop { get; init; }

    /// <summary>Abstand von Schulter oder Hüfte bis zum Fußgelenk, aus den Gelenken der Figur (setzt <see cref="FigureBuilder.Build"/>).</summary>
    public float FrontLeg { get; init; } = 0.6f;

    public float BackLeg { get; init; } = 0.6f;

    /// <summary>So weit steht der Fuß hinter Schulter oder Hüfte.</summary>
    public float FrontFoot { get; init; }

    public float BackFoot { get; init; }

    /// <summary>So weit liegen Schulter und Hüfte hinter dem Drehpunkt des Rumpfs (die Schulter davor, also negativ).</summary>
    public float Shoulder { get; init; }

    public float Hip { get; init; }

    /// <summary>Schrittlänge im Gehen in Blöcken (ein ganzer Umlauf aller Beine); im Galopp gut das Doppelte.</summary>
    public float Stride { get; init; } = 0.9f;

    /// <summary>So weit senken sich Hals und Kopf beim Fressen (negativ: nach unten); null: frisst nicht vom Boden.</summary>
    public (float Neck, float Head)? Graze { get; init; }

    /// <summary>So weit streckt sich der Hals im Galopp nach vorn (negativ: nach unten).</summary>
    public float RunNeck { get; init; } = -0.25f;

    /// <summary>Ausschlag des Schwanzes zur Seite im Stehen; Rehe und Hasen zucken nur.</summary>
    public float TailSwing { get; init; } = 0.15f;

    /// <summary>Hebung des Schwanzes im Galopp (Wildschwein: hoch, Wolf: waagerecht).</summary>
    public float TailRun { get; init; }

    /// <summary>Wie weit der Fuß beim Vorschwingen hängt; breite Tatzen heben sich flacher.</summary>
    public float Droop { get; init; } = 1;

    /// <summary>Wie stark sich der Rumpf im Galopp wiegt.</summary>
    public float Flex { get; init; } = 0.09f;

    /// <summary>So weit (Rad) dreht sich im Liegen der Kopf nach oben, damit ein breites Horn nicht im Boden steckt.</summary>
    public float LieTurn { get; init; }

    /// <summary>Womit das Tier zuschlägt; Hase, Huhn und alle, die nur fliehen, haben keinen Angriff.</summary>
    public StrikeKind Strike { get; init; }

    /// <summary>Läuft seitwärts wie die Strandkrabbe.</summary>
    public bool Sideways { get; init; }

    /// <summary>Vorder- und Hinterbein im Stehen und der Drehpunkt des Rumpfs (Höhe, Z) in Beinlängen (setzt <see cref="FigureBuilder.Build"/>).</summary>
    public AnimalMotion.Limb? FrontLimb { get; init; }

    public AnimalMotion.Limb? BackLimb { get; init; }

    public Vector2 BodyAt { get; init; }

    /// <summary>Drehpunkte aller Gelenke der stehenden Figur, in der Reihenfolge von <see cref="Joint"/> (setzt <see cref="FigureBuilder.Build"/>).</summary>
    public Vector3[] Pivots { get; init; } = [];

    public Vector3 At(Joint joint) => Pivots[(int)joint];

    /// <summary>Ende des Schwanzes der stehenden Figur, im Maß des Bauplans wie <see cref="Pivots"/>: Hund und Katze legen ihn hin.</summary>
    public Vector3 TailEnd { get; init; }

    /// <summary>Spitze des Unterkiefers der stehenden Figur: Damit frisst es am Boden (setzt <see cref="FigureBuilder.Build"/>).</summary>
    public Vector3 Mouth { get; init; }
}

/// <summary>
/// Eine Tierfigur als ein Netz aus Quadern mit Gelenken. Jeder Punkt hängt fest an einem Gelenk (<see cref="Parts"/>). Die Farbe steckt in
/// einem kleinen Bild mit 32 Punkten je Block (<see cref="Pixels"/>, RGB). Dreiecke laufen von außen gesehen im Uhrzeigersinn wie in Godot.
/// </summary>
public sealed class Figure
{
    public required JointInfo[] Joints { get; init; }
    public required Gait Gait { get; init; }

    /// <summary>Größe im Spiel; die Maße der Figur gelten für 1.</summary>
    public required float Scale { get; init; }

    public required Vector3[] Positions { get; init; }
    public required Vector3[] Normals { get; init; }
    public required Vector2[] Uv { get; init; }

    /// <summary>Gelenk jedes Punkts.</summary>
    public required Joint[] Parts { get; init; }

    public required int[] Indices { get; init; }
    public required byte[] Pixels { get; init; }

    /// <summary>Mittlere Farbe der Fläche je Punkt (RGB 0 bis 1), für Tiere in der Ferne.</summary>
    public required Vector3[] Average { get; init; }

    /// <summary>Wie stark die Fläche eines Punkts von selbst leuchtet, 0 bis 1 (Augen der Monster).</summary>
    public required float[] Glow { get; init; }

    public required int TextureWidth { get; init; }
    public required int TextureHeight { get; init; }

    public int IndexOf(Joint joint) => Array.FindIndex(Joints, j => j.Joint == joint);

    /// <summary>Lage jedes Gelenks in einer Haltung: bildet die stehende Figur auf die bewegte ab (ohne <see cref="Scale"/>).</summary>
    public Matrix4x4[] Matrices(AnimalPose pose)
    {
        var all = new Matrix4x4[Joints.Length];
        for (int i = 0; i < Joints.Length; i++)
        {
            var (joint, parent, pivot) = Joints[i];
            var m = Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateScale(pose.ScaleOf(joint)) * Matrix4x4.CreateFromQuaternion(pose.RotationOf(joint))
                * Matrix4x4.CreateTranslation(pivot + pose.ShiftOf(joint));
            all[i] = parent is { } p ? m * all[IndexOf(p)] : m * Matrix4x4.CreateTranslation(pose.Offset);
        }
        return all;
    }

    /// <summary>Punkte und Richtungen der Figur in einer Haltung (für Tests und Vorschaubilder; im Spiel rechnet das die Grafikkarte).</summary>
    public (Vector3[] Positions, Vector3[] Normals) Posed(AnimalPose pose)
    {
        var mats = Matrices(pose);
        var at = Joints.Select((j, i) => (j.Joint, i)).ToDictionary(x => x.Joint, x => mats[x.i]);
        var (pos, nor) = (new Vector3[Positions.Length], new Vector3[Positions.Length]);
        for (int i = 0; i < pos.Length; i++)
        {
            var m = at[Parts[i]];
            pos[i] = Vector3.Transform(Positions[i], m);
            nor[i] = Vector3.Normalize(Vector3.TransformNormal(Normals[i], m));
        }
        return (pos, nor);
    }
}
