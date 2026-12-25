using Selfcraft.Core.World;
using System.Numerics;

namespace Selfcraft.Core.Meshing;

/// <summary>Bewegte Teile der Grubenlok außer Rädern und Kupplungen (<see cref="Models.LocoPart"/>).</summary>
public enum LocoPart
{
    /// <summary>Kuppelstange zwischen beiden Rädern einer Seite; das Gelenk läuft mit dem Kurbelzapfen um.</summary>
    CouplingRod,
    /// <summary>Treibstange, Gelenk am hinteren Kurbelzapfen, sie zeigt nach vorn zum Kreuzkopf.</summary>
    MainRod,
    /// <summary>Kreuzkopf mit Kolbenstange, Gelenk in seiner Mitte.</summary>
    Crosshead,
    /// <summary>Oberer Teil des Schornsteins, Gelenk hinten unten: Unter einem Trichter klappt er nach hinten um.</summary>
    Chimney,
    Lever, Needle,
    /// <summary>Wassersäule im Schauglas, vom Boden aus; ihre Höhe folgt dem Vorrat.</summary>
    WaterColumn,
    FireLit, FireOut, LampOn, LampOff,
    /// <summary>Kohle im Kasten, solange Brennstoff da ist.</summary>
    Bunker,
}

/// <summary>Die Grubenlok: niedrig genug, dass sie unter einem Trichter über dem Gleis hindurchpasst (<see cref="Models"/>, Maße in Pixeln).</summary>
public static partial class Models
{
    private const float BoilerY = 9.8f, SmokeboxR = 3.65f, BoilerR = 3.4f, ChimneyZ = -7.4f, ChimneyY = 13.6f, ChimneyHigh = 6.2f;
    private const float LocoHub = (float)Track.RailTop * 16 + 2.7f;

    /// <summary>Radius der Kurbel; Ebenen von Kuppel- und Treibstange neben der Mitte; Länge der Treibstange.</summary>
    private const float Crank = 1.3f, CouplingRodX = 5.72f, MainRodX = 6.2f, MainRodLength = 10.5f;

    /// <summary>Gelenke der festen Drehpunkte im Rahmen der Lok.</summary>
    public static Vector3 LocoPivot(LocoPart part) => part switch
    {
        LocoPart.Chimney => new(0, ChimneyY, ChimneyZ + 1.25f),
        LocoPart.Lever => new(4.7f, 9.5f, 3.2f),
        LocoPart.Needle => new(-1.6f, 11.4f, 5.03f),
        LocoPart.WaterColumn => new(1.5f, 9.9f, 4.86f),
        _ => default,
    };

    /// <summary>Hier tritt der Rauch aus, gemessen vom Gelenk des Schornsteins.</summary>
    public static Vector3 ChimneyMouth => new(0, ChimneyHigh, -1.25f);

    /// <summary>Mitte der Laterne und die Feuertür, im Rahmen der Lok.</summary>
    public static Vector3 LocoLamp => new(0, 14.2f, -10.6f);
    public static Vector3 LocoDoor => new(0, 7.8f, 4.9f);

    /// <summary>Wohin zeigt der Kurbelzapfen einer Seite (1 rechts, −1 links), wenn das Rad um <paramref name="angle"/> um die X-Achse gedreht ist?</summary>
    private static (float Y, float Z) PinAt(int side, float angle)
    {
        var (s, c) = MathF.SinCos(angle);
        return side > 0 ? (-Crank * s, Crank * c) : (Crank * c, Crank * s);
    }

    /// <summary>
    /// Die Triebwerke einer Seite bei diesem Radwinkel, im Rahmen der Lok: Ort der Kuppelstange (Mitte), Ort und Neigung der Treibstange (um X,
    /// Bogenmaß) und Ort des Kreuzkopfs.
    /// </summary>
    public static (Vector3 Coupling, Vector3 Main, float Tilt, Vector3 Crosshead) LocoGear(int side, float angle)
    {
        var (y, z) = PinAt(side, angle);
        float axle = (float)Wagons.Loco.Axle * 16, reach = MathF.Sqrt(MainRodLength * MainRodLength - y * y);
        return (new(side * CouplingRodX, LocoHub + y, z), new(side * MainRodX, LocoHub + y, axle + z), MathF.Atan2(-y, reach), new(side * MainRodX, LocoHub, axle + z - reach));
    }

    /// <summary>Druckmesser: Zeiger um die Achse nach hinten (Bogenmaß), leer links unten, voll rechts.</summary>
    public static float NeedleAngle(float steam) => (-135 + System.Math.Clamp(steam, 0, 1.1f) * 220) * MathF.PI / 180;

    /// <summary>Höhe des Schauglases (Pixel).</summary>
    public const float WaterGlass = 2.3f;

    /// <summary>Neigung des Fahrhebels je Stellung (Bogenmaß).</summary>
    public const float LeverTilt = 0.42f;

    public static IReadOnlyList<ModelBox> LocoForm(LocoPart part) => part switch
    {
        LocoPart.CouplingRod => CouplingRodForm,
        LocoPart.MainRod => MainRodForm,
        LocoPart.Crosshead => CrossheadForm,
        LocoPart.Chimney => ChimneyForm,
        LocoPart.Lever => LeverForm,
        LocoPart.Needle => NeedleForm,
        LocoPart.WaterColumn => WaterForm,
        LocoPart.FireLit => FireLitForm,
        LocoPart.FireOut => FireOutForm,
        LocoPart.LampOn => LampOnForm,
        LocoPart.LampOff => LampOffForm,
        _ => BunkerForm,
    };

    private static IReadOnlyList<ModelBox> Built(Action<WagonShop> build)
    {
        var s = new WagonShop();
        build(s);
        return s.Done();
    }

    private static IReadOnlyList<ModelBox> CouplingRodForm => field ??= Built(s =>
    {
        float axle = (float)Wagons.Loco.Axle * 16;
        s.Box(-0.17f, -0.42f, -axle, 0.17f, 0.42f, axle, WagonTiles.Rod, grain: 2);
        foreach (int e in Ends) s.Drum(0, -0.21f, 0.21f, 0, e * axle, 0.72f, WagonTiles.Rod);
        s.Box(-0.2f, -0.18f, -axle + 0.9f, 0.2f, 0.18f, axle - 0.9f, WagonTiles.Axle, grain: 2); // Rinne in der Stange
    });

    private static IReadOnlyList<ModelBox> MainRodForm => field ??= Built(s =>
    {
        s.Box(-0.16f, -0.36f, -MainRodLength, 0.16f, 0.36f, 0, WagonTiles.Rod, grain: 2);
        s.Box(-0.24f, -0.62f, -0.75f, 0.24f, 0.62f, 0.6f, WagonTiles.Rod);
        s.Box(-0.28f, -0.66f, -0.3f, 0.28f, 0.66f, 0.3f, WagonTiles.Brass);
        s.Drum(0, -0.4f, 0.42f, 0, 0, 0.4f, WagonTiles.Axle);
    });

    private static IReadOnlyList<ModelBox> CrossheadForm => field ??= Built(s =>
    {
        s.Box(-0.3f, -0.55f, -0.62f, 0.34f, 0.62f, 0.62f, WagonTiles.Rod);
        s.Drum(0, -0.4f, 0.46f, 0, 0, 0.32f, WagonTiles.Axle);
        s.Drum(2, -3.5f, -0.4f, 0, 0, 0.26f, WagonTiles.Rod);
    });

    private static IReadOnlyList<ModelBox> ChimneyForm => field ??= Built(s =>
    {
        const float z = -1.25f;
        s.Drum(1, 0.02f, ChimneyHigh - 0.6f, 0, z, 1.08f, WagonTiles.Soot);
        s.Drum(1, 0, 0.7f, 0, z, 1.28f, WagonTiles.Rim);
        s.Drum(1, ChimneyHigh - 1.5f, ChimneyHigh - 0.9f, 0, z, 1.24f, WagonTiles.Brass);
        s.Drum(1, ChimneyHigh - 0.9f, ChimneyHigh, 0, z, 1.42f, WagonTiles.Soot, WagonTiles.Soot);
        // Gelenk und Riegel zum Umklappen
        s.Drum(0, -0.8f, 0.8f, 0.1f, 0, 0.3f, WagonTiles.Rod);
        s.Box(-0.5f, 0.1f, -0.35f, 0.5f, 1.3f, 0.1f, WagonTiles.Rim);
        s.Box(-0.28f, 0.1f, z - 1.55f, 0.28f, 0.95f, z - 1.1f, WagonTiles.Rim);
    });

    private static IReadOnlyList<ModelBox> LeverForm => field ??= Built(s =>
    {
        s.Drum(0, -0.45f, 0.45f, 0, 0, 0.55f, WagonTiles.Axle);
        s.Box(-0.22f, 0, -0.32f, 0.22f, 4.6f, 0.32f, WagonTiles.Rod, grain: 1);
        s.Box(-0.4f, 4.2f, -0.45f, 0.4f, 5.9f, 0.45f, WagonTiles.Beam, WagonTiles.BeamEnd, grain: 1);
        s.Box(-0.26f, 2.7f, -0.62f, 0.26f, 4.5f, -0.4f, WagonTiles.Rim); // Klinke am Griff
    });

    private static IReadOnlyList<ModelBox> NeedleForm => field ??= Built(s =>
    {
        s.Box(-0.1f, -0.2f, 0, 0.1f, 0.78f, 0.05f, WagonTiles.Needle);
        s.Box(-0.17f, -0.17f, 0, 0.17f, 0.17f, 0.14f, WagonTiles.Brass);
    });

    private static IReadOnlyList<ModelBox> WaterForm => field ??= Built(s => s.Box(-0.2f, 0, -0.12f, 0.2f, WaterGlass, 0.14f, WagonTiles.Water));

    private static IReadOnlyList<ModelBox> FireLitForm => field ??= Built(s => s.Box(-1.25f, 6.75f, 4.5f, 1.25f, 8.75f, 4.72f, WagonTiles.Glow));

    private static IReadOnlyList<ModelBox> FireOutForm => field ??= Built(s => s.Box(-1.25f, 6.75f, 4.5f, 1.25f, 8.75f, 4.72f, WagonTiles.Soot));

    private static void LampGlass(WagonShop s, int tile)
    {
        // volle Kachel auf der Scheibe, vorn und an den Seiten
        s.Add(new(-0.8f, 13.4f, -11.42f, 0.8f, 15, -9.7f, WagonTiles.Of(tile), Zoom: 10, Du: 0.5f, Dv: 0.62f));
    }

    private static IReadOnlyList<ModelBox> LampOnForm => field ??= Built(s => LampGlass(s, WagonTiles.Lens));
    private static IReadOnlyList<ModelBox> LampOffForm => field ??= Built(s => LampGlass(s, WagonTiles.LensOff));

    private static IReadOnlyList<ModelBox> BunkerForm => field ??= Built(s =>
    {
        int coal = WagonTiles.Of(WagonTiles.Coal);
        s.Box(-5.35f, 9.3f, 5.4f, -3.75f, 10.5f, 9.8f, WagonTiles.Coal);
        for (int i = 0; i < 9; i++)
        {
            float z = 5.75f + i * 0.47f, x = -4.55f + (i * 5 % 3 - 1) * 0.45f, r = 0.42f + i * 7 % 4 * 0.09f, y = 10.55f + i * 3 % 4 * 0.12f;
            s.Add(new(x - r, y - r, z - r, x + r, y + r * 0.7f, z + r, coal, RotX: i * 37 % 60 - 30, RotY: i * 53 % 90, Ox: x, Oy: y, Oz: z, Du: i * 0.23f));
        }
    });

    /// <summary>Alles Feste an der Lok.</summary>
    public static IReadOnlyList<ModelBox> LocoFrame => field ??= Built(BuildLoco);

    private static void BuildLoco(WagonShop s)
    {
        float axle = (float)Wagons.Loco.Axle * 16;
        // Rahmen, Pufferbohlen, Lager
        s.Pair(2.85f, 4.5f, -10.3f, 3.45f, 7.9f, 10.2f, WagonTiles.Axle, grain: 2);
        s.Box(-2.9f, 4.7f, -2.2f, 2.9f, 6.1f, -1.2f, WagonTiles.Axle);
        s.Box(-2.9f, 4.7f, 1.2f, 2.9f, 6.1f, 2, WagonTiles.Axle);
        foreach (int e in Ends)
        {
            s.End(e, -5.2f, 4.45f, 10.15f, 5.2f, 7.5f, 10.75f, WagonTiles.Red);
            s.Riveted(new(-5.25f, 6.75f, e > 0 ? 10.7f : -10.92f, 5.25f, 7.45f, e > 0 ? 10.92f : -10.7f, WagonTiles.Of(WagonTiles.Strip)), 0, 2, e);
            s.End(e, -1.35f, 4.75f, 10.7f, 1.35f, 6.7f, 11.02f, WagonTiles.Rim);
            s.Pair(4.3f, 4.6f, e > 0 ? 10.7f : -11.05f, 5.1f, 5.4f, e > 0 ? 11.05f : -10.7f, WagonTiles.Rim); // Tritt und Haken an den Ecken
            float z = e * axle;
            s.Pair(2.75f, LocoHub - 1.1f, z - 1.15f, 3.6f, LocoHub + 1, z + 1.15f, WagonTiles.Wheel);
        }

        // Kessel, Rauchkammer mit Tür, Stehkessel
        s.Drum(2, -10.1f, -6.1f, 0, BoilerY, SmokeboxR, WagonTiles.Soot);
        s.Drum(2, -6.2f, 1.7f, 0, BoilerY, BoilerR, WagonTiles.Lagging);
        foreach (float z in (ReadOnlySpan<float>)[-6.1f, -2.6f, 0.95f]) s.Drum(2, z, z + 0.55f, 0, BoilerY, BoilerR + 0.14f, WagonTiles.Rim);
        s.Box(-2.5f, 5.8f, -9.7f, 2.5f, 8, -6.6f, WagonTiles.Soot);
        s.Drum(2, -10.42f, -10, 0, BoilerY, 2.95f, WagonTiles.Soot);
        s.Drum(2, -10.56f, -10.3f, 0, BoilerY, 2.2f, WagonTiles.Soot);
        s.Box(-3.2f, BoilerY + 1.05f, -10.66f, 1.7f, BoilerY + 1.5f, -10.35f, WagonTiles.Rim, grain: 0);
        s.Box(-3.2f, BoilerY - 1.5f, -10.66f, 1.7f, BoilerY - 1.05f, -10.35f, WagonTiles.Rim, grain: 0);
        s.Box(-3.35f, BoilerY - 1.9f, -10.6f, -2.85f, BoilerY + 1.9f, -10.05f, WagonTiles.Axle, grain: 1);
        s.Drum(2, -11, -10.4f, 0, BoilerY, 0.45f, WagonTiles.Rod);
        s.Box(-0.95f, BoilerY - 0.16f, -11.06f, 0.95f, BoilerY + 0.16f, -10.84f, WagonTiles.Rod); // Knebel der Rauchkammertür
        s.Drum(2, 1.6f, 4.4f, 0, BoilerY, SmokeboxR, WagonTiles.Lagging, WagonTiles.Wheel);
        s.Box(-SmokeboxR + 0.05f, 4.9f, 1.62f, SmokeboxR - 0.05f, BoilerY, 4.38f, WagonTiles.Lagging, WagonTiles.Wheel);

        // Schornsteinfuß, Laterne, Dom, Pfeife, Sicherheitsventil
        s.Drum(1, 12.8f, ChimneyY - 0.35f, 0, ChimneyZ, 1.75f, WagonTiles.Soot);
        s.Drum(1, 12.9f, ChimneyY, 0, ChimneyZ, 1.4f, WagonTiles.Soot);
        s.Box(-1.1f, 12.9f, -11.3f, 1.1f, 13.42f, -9.6f, WagonTiles.Rim);
        s.Box(-1, 14.95f, -11.4f, 1, 15.35f, -9.6f, WagonTiles.Brass);
        s.Box(-0.55f, 15.3f, -11, 0.55f, 15.7f, -10, WagonTiles.Brass);
        foreach (float x in (ReadOnlySpan<float>)[-0.98f, 0.78f])
        foreach (float z in (ReadOnlySpan<float>)[-11.45f, -9.82f]) s.Box(x, 13.3f, z, x + 0.2f, 15.05f, z + 0.2f, WagonTiles.Brass);
        s.Box(-0.9f, 13.35f, -9.8f, 0.9f, 15, -9.62f, WagonTiles.Brass);
        s.Drum(1, 12.9f, 14.7f, 0, 1.9f, 1.35f, WagonTiles.Brass);
        s.Drum(1, 14.65f, 15.35f, 0, 1.9f, 1, WagonTiles.Brass, WagonTiles.Brass);
        s.Drum(1, 13, 14.6f, 1.9f, 3.5f, 0.24f, WagonTiles.Brass);
        s.Drum(1, 14.5f, 15.65f, 1.9f, 3.5f, 0.42f, WagonTiles.Brass, WagonTiles.Brass);
        s.Box(1.1f, 14.25f, 3.42f, 1.9f, 14.45f, 3.6f, WagonTiles.Rod);
        s.Drum(1, 13, 14.9f, -1.8f, 3.4f, 0.5f, WagonTiles.Axle, WagonTiles.Brass);
        s.Box(-1.95f, 14.7f, 1.9f, -1.65f, 14.95f, 3.9f, WagonTiles.Rod); // Hebel des Ventils

        // Wasserkästen beiderseits des Kessels, auf Konsolen
        foreach (int side in Ends)
        {
            s.SidePart(side, 3.3f, 9.05f, -5.9f, 5.8f, 12.7f, 0.9f, WagonTiles.Green);
            foreach (var (y0, y1) in ((float, float)[])[(9, 9.75f), (12.05f, 12.8f)])
                s.Riveted(Sided(side, 5.6f, y0, -6, 5.9f, y1, 1, WagonTiles.GreenStrip), 2, 0, side);
            foreach (float z in (ReadOnlySpan<float>)[-6.02f, 0.28f])
                s.Riveted(Sided(side, 5.55f, 9.1f, z, 6.11f, 12.7f, z + 0.75f, WagonTiles.GreenStrip), 1, 0, side);
            s.SidePart(side, 3.2f, 12.62f, -6.1f, 5.98f, 12.95f, 1.1f, WagonTiles.Green);
            s.Drum(1, 12.8f, 13.35f, side * 4.6f, -4.3f, 0.85f, WagonTiles.Brass, WagonTiles.Brass); // Einfüllstutzen
            s.SidePart(side, 4.45f, 13.3f, -4.9f, 4.75f, 13.6f, -3.7f, WagonTiles.Rod);
            s.SidePart(side, 3.3f, 7.8f, -3.3f, 5.5f, 9.1f, -2.7f, WagonTiles.Axle);
            s.SidePart(side, 3.3f, 7.8f, -0.2f, 5.5f, 9.1f, 0.4f, WagonTiles.Axle);
            // Zylinder mit Deckeln und Dampfrohr
            float x = side * (MainRodX + 0.05f);
            s.Drum(2, -10.5f, -7.85f, x, LocoHub, 1.05f, WagonTiles.Lagging);
            s.Drum(2, -10.72f, -10.3f, x, LocoHub, 1.2f, WagonTiles.Axle);
            s.Drum(2, -8.05f, -7.7f, x, LocoHub, 1.2f, WagonTiles.Axle);
            s.Drum(2, -10.9f, -10.6f, x, LocoHub, 0.4f, WagonTiles.Brass);
            s.SidePart(side, 3.3f, LocoHub - 0.8f, -10.1f, 5.6f, LocoHub + 0.8f, -8.35f, WagonTiles.Axle);
            s.SidePart(side, 5.1f, LocoHub + 0.8f, -10, 6.6f, LocoHub + 1.85f, -8.3f, WagonTiles.Lagging); // Schieberkasten
            s.Drum(1, LocoHub + 1.5f, 10.8f, side * 4.6f, -9.1f, 0.4f, WagonTiles.Axle);
            s.SidePart(side, 2.8f, 10.4f, -9.5f, 5, 11.1f, -8.7f, WagonTiles.Axle);
            // Gleitbahn des Kreuzkopfs, vom Zylinder zur Konsole am Wasserkasten
            s.SidePart(side, MainRodX - 0.25f, LocoHub + 0.72f, -7.9f, MainRodX + 0.3f, LocoHub + 1.02f, -3.4f, WagonTiles.Rod, 2);
            s.SidePart(side, MainRodX - 0.25f, LocoHub - 0.95f, -7.9f, MainRodX + 0.3f, LocoHub - 0.65f, -3.4f, WagonTiles.Rod, 2);
            s.SidePart(side, MainRodX - 0.05f, LocoHub - 0.95f, -3.6f, MainRodX + 0.4f, 9.6f, -3.1f, WagonTiles.Axle, 1);
            s.SidePart(side, 5.6f, 9.05f, -3.6f, MainRodX + 0.4f, 9.6f, -3.1f, WagonTiles.Axle);
        }

        // Führerstand: Boden zwischen den Rädern, Kästen über ihnen, Bleche, Rückwand
        s.Box(-3.5f, 4.3f, 4.3f, 3.5f, 4.85f, 10.2f, WagonTiles.Floor, grain: 2);
        foreach (int side in Ends)
        {
            s.SidePart(side, 3.45f, 4.6f, 4.3f, 3.8f, 9.2f, 10.2f, WagonTiles.Green);
            s.SidePart(side, 3.45f, 8.95f, 1.5f, 5.6f, 9.35f, 10.2f, WagonTiles.Rim, 2);
            s.SidePart(side, 5.4f, 9, 5, 5.8f, 11.7f, 10.4f, WagonTiles.Green);
            s.Riveted(Sided(side, 5.35f, 11.35f, 4.95f, 5.98f, 12, 10.5f, WagonTiles.GreenStrip), 2, 0, side);
            s.Drum(1, 9.2f, 13.6f, side * 5.6f, 4.75f, 0.24f, WagonTiles.Brass); // Haltestange am Einstieg
            s.SidePart(side, 5.2f, 6.2f, 8.4f, 5.7f, 9, 8.8f, WagonTiles.Axle, 1);
            s.SidePart(side, 4.1f, 6, 7.8f, 6.1f, 6.3f, 9.4f, WagonTiles.Rim); // Tritt
        }
        s.Box(-5.8f, 7.3f, 10, 5.8f, 11.7f, 10.62f, WagonTiles.Green);
        s.Riveted(new(-5.95f, 11.35f, 9.92f, 5.95f, 12, 10.78f, WagonTiles.Of(WagonTiles.GreenStrip)), 0, 2, 1);
        s.Box(-3.72f, 9.3f, 5.1f, -3.42f, 10.7f, 10.1f, WagonTiles.Green); // Kohlenkasten links
        s.Box(-5.5f, 9.3f, 5.05f, -3.45f, 10.7f, 5.35f, WagonTiles.Green);

        // Rückseite des Kessels: Feuertür, Druckmesser, Schauglas
        s.Box(-1.75f, 6.2f, 4.4f, 1.75f, 6.75f, 4.95f, WagonTiles.Wheel);
        s.Box(-1.75f, 8.75f, 4.4f, 1.75f, 9.3f, 4.95f, WagonTiles.Wheel);
        s.Pair(1.2f, 6.7f, 4.4f, 1.75f, 8.8f, 4.93f, WagonTiles.Wheel);
        foreach (float x in (ReadOnlySpan<float>)[-0.75f, -0.13f, 0.49f]) s.Box(x, 6.7f, 4.68f, x + 0.26f, 8.8f, 4.88f, WagonTiles.Wheel); // Rost der Tür
        s.Box(1.75f, 7.4f, 4.6f, 2.15f, 8.1f, 5.1f, WagonTiles.Rod);
        s.Drum(2, 4.3f, 4.9f, -1.6f, 11.4f, 1.15f, WagonTiles.Brass);
        s.Add(new(-2.55f, 10.45f, 4.85f, -0.65f, 12.35f, 5.01f, WagonTiles.Of(WagonTiles.Dial), Zoom: 16 / 1.9f, Du: 2.55f / 1.9f, Dv: (12.35f - 16) / 1.9f));
        s.Box(1.22f, 9.6f, 4.4f, 1.78f, 9.95f, 5, WagonTiles.Brass);
        s.Box(1.22f, 12.15f, 4.4f, 1.78f, 12.5f, 5, WagonTiles.Brass);
        s.Box(1.27f, 9.9f, 4.4f, 1.73f, 12.2f, 4.7f, WagonTiles.Glass);
        // Bock des Fahrhebels mit Zahnbogen
        s.SidePart(1, 4.1f, 9.2f, 2.4f, 5.3f, 9.75f, 4, WagonTiles.Axle);
        s.SidePart(1, 4.15f, 9.7f, 2.2f, 4.38f, 11.1f, 4.2f, WagonTiles.Rim);
        s.SidePart(1, 4.1f, 11, 1.8f, 4.42f, 11.5f, 4.6f, WagonTiles.Brass, 2);

        static ModelBox Sided(int side, float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
            new(side > 0 ? x0 : -x1, y0, z0, side > 0 ? x1 : -x0, y1, z1, WagonTiles.Of(tile));
    }

    /// <summary>Bewegte Teile der Lok in Ruhe, für den Gegenstand.</summary>
    private static IEnumerable<ModelBox> LocoPocketParts()
    {
        foreach (var part in (LocoPart[])[LocoPart.Chimney, LocoPart.Lever, LocoPart.Needle])
        {
            var p = LocoPivot(part);
            foreach (var b in LocoForm(part)) yield return Shifted(b, p.X, p.Y, p.Z);
        }
        foreach (var part in (LocoPart[])[LocoPart.FireOut, LocoPart.LampOff, LocoPart.Bunker])
            foreach (var b in LocoForm(part)) yield return b;
        foreach (int side in Ends)
        {
            var gear = LocoGear(side, 0);
            foreach (var b in CouplingRodForm) yield return Shifted(b, gear.Coupling.X, gear.Coupling.Y, gear.Coupling.Z);
            foreach (var b in MainRodForm) yield return Shifted(b with { RotX = b.RotX + Deg(gear.Tilt) }, gear.Main.X, gear.Main.Y, gear.Main.Z);
            foreach (var b in CrossheadForm) yield return Shifted(b, gear.Crosshead.X, gear.Crosshead.Y, gear.Crosshead.Z);
        }
    }
}
