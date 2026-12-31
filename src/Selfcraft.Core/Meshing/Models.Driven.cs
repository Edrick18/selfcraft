using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie ein angetriebener Teil sich mit der Welle bewegt (Alles bewegt sich, Teil 5).</summary>
public enum DriveKind
{
    /// <summary>dreht sich um <see cref="DrivenPart.Axis"/> durch <see cref="DrivenPart.Pivot"/>, <see cref="DrivenPart.Ratio"/>-mal so schnell wie die Welle</summary>
    Spin,
    /// <summary>gleitet entlang <see cref="DrivenPart.Axis"/> um bis zu <see cref="DrivenPart.Amount"/> Pixel hin und her (Kurbel)</summary>
    Slide,
    /// <summary>schwenkt um <see cref="DrivenPart.Axis"/> durch <see cref="DrivenPart.Pivot"/> um ±<see cref="DrivenPart.Amount"/> Grad</summary>
    Swing,
    /// <summary>öffnet sich um <see cref="DrivenPart.Axis"/> bis <see cref="DrivenPart.Amount"/> Grad und schließt wieder (Blasebalg)</summary>
    Breathe,
    /// <summary>Stiel des Hammerwerks: von den Nocken gehoben, fällt (<see cref="HelveMotion"/>)</summary>
    Helve,
    /// <summary>
    /// Schritt 6: läuft entlang <see cref="DrivenPart.Axis"/> immer in eine Richtung durch und springt nach <see cref="DrivenPart.Amount"/>
    /// Pixeln zurück (Leisten auf dem Riemen; ein gleichmäßiges Muster sieht dabei aus, als liefe es endlos). <see cref="DrivenPart.Ratio"/>
    /// ist hier, wie oft das je Wellenumdrehung geschieht (ganzzahlig, damit der Winkel über 2π glatt weiterläuft).
    /// </summary>
    Run,
    /// <summary>
    /// Wie <see cref="Run"/>, aber im Kreis: kreist um <see cref="DrivenPart.Axis"/> durch <see cref="DrivenPart.Pivot"/> immer in eine Richtung und springt nach <see cref="DrivenPart.Amount"/> Grad
    /// zurück (Leisten auf dem Bogen um die Trommel; sind die Leisten um genau diesen Winkel versetzt, sieht es endlos aus). <see cref="DrivenPart.Ratio"/> wie bei <see cref="Run"/>.
    /// </summary>
    Orbit,
    /// <summary>steht still, wird aber vom Zeichner gemalt (Oberbau des Hammerwerks, der über den Block ragt)</summary>
    Fixed,
    /// <summary>Stempel des Pochwerks: von den Nocken gehoben, fällt (<see cref="StampMotion"/>); <see cref="DrivenPart.Phase"/> ist seine Nummer</summary>
    Stamp,
}

/// <summary>
/// Ein Teil, der von einer Welle bewegt wird, ohne selbst eine Welle zu sein: Sägeblatt, Trommel, Kolben, Schwungrad, Rolle, Arm,
/// Hammerstiel. Die Kästen liegen im lokalen Rahmen (Pixel ab Blockmitte, lokales +Z zeigt nach <see cref="Dir"/>), Achse und
/// Drehpunkt ebenso. Wie weit er gerade bewegt ist, sagt <see cref="Drive.Value"/> aus dem Wellenwinkel.
/// </summary>
public sealed record DrivenPart(
    IReadOnlyList<ModelBox> Boxes, int Dir, DriveKind Kind, (float X, float Y, float Z) Axis, (float X, float Y, float Z) Pivot,
    float Amount = 0, float Ratio = 1, float Phase = 0);

/// <summary>Bewegung angetriebener Teile aus dem Wellenwinkel; Spiel und Tests rechnen hiermit.</summary>
public static class Drive
{
    /// <summary>Drehung in Grad (Spin, Swing, Breathe, Helve, Orbit) oder Weg in Pixeln (Slide, Run, Stamp) bei diesem Wellenwinkel (Bogenmaß).</summary>
    public static float Value(DrivenPart p, float shaftAngle)
    {
        float a = shaftAngle * p.Ratio + p.Phase;
        return p.Kind switch
        {
            DriveKind.Spin => a * 180 / System.MathF.PI,
            DriveKind.Slide => p.Amount * (1 - System.MathF.Cos(a)) / 2,
            DriveKind.Swing => p.Amount * System.MathF.Sin(a),
            DriveKind.Breathe => p.Amount * (1 - System.MathF.Cos(a)) / 2,
            DriveKind.Run or DriveKind.Orbit => p.Amount * Frac(a / (2 * System.MathF.PI)),
            DriveKind.Fixed => 0,
            DriveKind.Stamp => StampMotion.Lift(shaftAngle, (int)p.Phase),
            _ => -HelveMotion.Tilt(shaftAngle), // gehoben heißt: der Kopf (lokales +Z) geht nach oben
        };
    }

    private static float Frac(float v) => v - System.MathF.Floor(v);

    /// <summary>
    /// Schritt 6: Dreht der Teil mit dem Drehsinn des Netzes? Das Förderband nicht: Riemen und Walze laufen immer in Pfeilrichtung,
    /// so wie der Server die Gegenstände schiebt. Das Pochwerk auch nicht: Seine Nocken heben, wie herum die Welle auch läuft.
    /// </summary>
    public static bool Signed(DrivenPart p, ushort block) => p.Kind == DriveKind.Spin && !Belt.IsLane(block) && !Draft.IsStampMill(block);
}

public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<DrivenPart>> DrivenCache = new();

    /// <summary>Was an diesem Block von der Welle bewegt wird (neben dem, was sich selbst dreht), oder eine leere Liste.</summary>
    public static IReadOnlyList<DrivenPart> Driven(ushort id)
    {
        lock (Lock)
        {
            if (DrivenCache.TryGetValue(id, out var cached)) return cached;
        }
        // gegen Flimmern auch gegen den festen und die drehenden Teile (in Ruhe)
        var seen = FacesIn(FixedPart(id), 4, -8);
        foreach (var s in Spinning(id)) seen.AddRange(FacesIn(s.Boxes, s.Dir, 0));
        IReadOnlyList<DrivenPart> built = [.. BuildDriven(id).Select(p => p with { Boxes = Separate(p.Boxes, p.Dir, 0, seen) })];
        lock (Lock) DrivenCache[id] = built;
        return built;
    }

    private static IReadOnlyList<DrivenPart> BuildDriven(ushort id)
    {
        if (PowerNet.IsHammer(id))
            return [new DrivenPart(Helve, HelveDir(id), DriveKind.Helve, (1, 0, 0), HelvePivot),
                new DrivenPart(HammerHead, HelveDir(id), DriveKind.Fixed, (0, 1, 0), (0, 0, 0))];
        if (Draft.HasWorksShaft(id)) return Draft.IsStampMill(id) ? StampDriven(id) : []; // Pochwerk (Models.Draft.Works.cs)
        if (Facings.Base(id) == BlockIds.Bellows) return [BellowsLid with { Dir = BodyDir(id) }];
        if (Metalwork.Is(id)) return MetalworkDriven(id); // Models.Bellows.cs
        if (FieldMachines.Is(id)) return FieldDriven(id); // Models.Fields.Works.cs
        int dir = BodyDir(id);
        switch (Facings.Base(id))
        {
            case BlockIds.Sawmill:
                return [ProcSawBlade(dir)];
            case BlockIds.WireDrawer:
                return [ProcWireDrum(dir)];
            case BlockIds.Pump:
                // Kolbenstange außen am Zylinder neben dem Auslauf, hebt und senkt sich je Umdrehung einmal (Models.Steam)
                return SteamPumpDriven(dir);
            case BlockIds.SteamEngine or BlockIds.SteamEngineLit:
                // Schwungrad an der Seite, Kolbenstange mit Kreuzkopf und Gestänge oben (Models.Steam)
                return SteamEngineDriven(dir);
            case BlockIds.Conveyor or BlockIds.ConveyorUp or BlockIds.ConveyorDown or BlockIds.BeltRoller
                or Content.EpochIds.RubberBelt or Content.EpochIds.RubberUp or Content.EpochIds.RubberDown or Content.EpochIds.RubberRoller:
                return BandDriven(id); // Förderband als Bahn (Models.Band.cs): Leisten, bei der Rolle die Walze
            case BlockIds.Grabber:
            {
                // Schritt 6: mechanischer Arm. Drehkranz an der Säule, Oberarm waagerecht zur Seite, Ellbogen, Unterarm hängt hinab, unten
                // die Klaue mit zwei Fingern. In Ruhe zeigt er zur Seite (lokal +X); er schwenkt um ±90° nach hinten (Behälter, aus dem er
                // nimmt) und nach vorn (wo er ablegt).
                ModelBox[] arm = HandGrabberArm();
                return [new DrivenPart(arm, dir, DriveKind.Swing, (0, 1, 0), (0, 0, 0), Amount: 90, Ratio: 0.5f)];
            }
        }
        return [];
    }

    /// <summary>Lokaler Rahmen einer Maschine: +Z zur Rückseite (Anschluss) oder in Laufrichtung; ohne Richtung Süden.</summary>
    public static int BodyDir(ushort id) => Facings.Has(id) || MachineFacings.Is(id) ? PowerNet.FacingDir(Facings.Of(id)) : 4;
}
