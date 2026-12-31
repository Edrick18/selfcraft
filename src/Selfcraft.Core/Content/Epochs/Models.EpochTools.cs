using Selfcraft.Core.Content;
using T = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die sechs Akkugeräte (Paket Epochs) aus den Teilen der Elektrowerkzeuge (<see cref="PowerParts"/>): vorn +Y, oben −X, rechts +Z. Sie gehören sichtbar
/// zusammen: Gehäuse in Petrol, schwarzer weicher Griff, orange Bedienteile, hinten der Akkublock mit grüner Ladeanzeige. Durch die Faust geht wie bei
/// Bohrhammer und Kettensäge der senkrechte Holm ganz hinten.
/// </summary>
public static partial class Models
{
    private static List<ModelBox>? EpochTool(ushort id) => id switch
    {
        EpochIds.Spade => SpadeShape(),
        EpochIds.Brushcutter => BrushcutterShape(),
        EpochIds.HedgeTrimmer => HedgeTrimmerShape(),
        EpochIds.Grinder => GrinderShape(),
        EpochIds.Driver => DriverShape(),
        EpochIds.CoreDrill => CoreDrillShape(),
        _ => null,
    };

    /// <summary>Flache runde Scheibe, die auf der Seite liegt (die Achse steht senkrecht), aus fünf Streifen.</summary>
    private static void FlatDisc(PowerParts p, float at, float side, float r, float low, float high, int tile)
    {
        foreach (var (a, b, half) in ((float, float, float)[])[(-0.41f, 0.41f, 1), (0.41f, 0.74f, 0.74f), (-0.74f, -0.41f, 0.74f), (0.74f, 1, 0.41f), (-1, -0.74f, 0.41f)])
            p.Box(at + a * r, at + b * r, low, high, side - half * r, side + half * r, tile);
    }

    /// <summary>Griff mit Abzug: der Holm in der Faust, oben und unten nach vorn an das Gehäuse, das bei <paramref name="to"/> beginnt.</summary>
    private static void EpochHandle(PowerParts p, float to, float top = 2.4f, float low = -1.7f)
    {
        int grip = Et(T.Grip), accent = Et(T.Accent);
        p.Box(-7.5f, -6.5f, low, top, 0.55f, grip);
        for (int k = 0; k < 4; k++) p.Box(-7.62f, -7.4f, low + 0.5f + k * 0.8f, low + 0.9f + k * 0.8f, 0.4f, Et(T.Vent)); // Rillen im Handballen
        p.Strut(-7, top, -6.4f, top + 0.4f, 0.85f, 0.5f, grip);
        p.Strut(-6.4f, top + 0.4f, to, top - 0.1f, 0.85f, 0.5f, grip);
        p.Strut(-7, low, -6.4f, low - 0.3f, 0.65f, 0.45f, grip);
        p.Strut(-6.4f, low - 0.3f, to, low + 0.4f, 0.65f, 0.45f, grip);
        p.Box(-5.9f, -5.3f, top - 1.3f, top - 0.1f, 0.3f, accent); // Abzug
        p.Box(-6.1f, -5, top + 0.55f, top + 0.8f, 0.24f, accent);  // Einschaltsperre
    }

    /// <summary>Akkublock mit zwei Rastnasen, Kontaktschiene und Ladeanzeige, unter dem Gehäuse.</summary>
    private static void EpochPackBlock(PowerParts p, float back, float front, float low, float high, float half)
    {
        p.Box(back, front, low, high, half, Et(T.Battery));
        p.Box(back + 0.25f, front - 0.25f, high - 0.05f, high + 0.35f, half - 0.2f, Et(T.Grip));
        foreach (float s in (float[])[-1, 1])
        {
            float a = s * half, b = s * (half + 0.18f);
            p.Box((back + front) / 2 - 0.5f, (back + front) / 2 + 0.5f, high - 0.75f, high - 0.25f, MathF.Min(a, b), MathF.Max(a, b), Et(T.Accent));
        }
        for (int k = 0; k < 3; k++) p.Box(back - 0.08f, back + 0.1f, low + 0.35f, low + 0.65f, -0.65f + k * 0.45f, -0.35f + k * 0.45f, k < 2 ? Et(T.Led) : Et(T.Grip));
    }

    /// <summary>Lüftungsschlitze zu beiden Seiten.</summary>
    private static void EpochVents(PowerParts p, float at, float low, float high, float half, int count)
    {
        foreach (float s in (float[])[-1, 1])
            for (int k = 0; k < count; k++)
                p.Box(at + k * 0.55f, at + k * 0.55f + 0.28f, low, high, MathF.Min(s * (half - 0.1f), s * (half + 0.06f)), MathF.Max(s * (half - 0.1f), s * (half + 0.06f)), Et(T.Vent));
    }

    /// <summary>Akkuspaten: Schlagwerk im Gehäuse, davor eine kurze Stange und ein breites, leicht gewölbtes Blatt mit blanker Schneide.</summary>
    private static List<ModelBox> SpadeShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), bright = BlockRegistryEdge;
        var p = new PowerParts();
        EpochHandle(p, -3.6f);
        p.Box(-4, 0.4f, -1.4f, 1.6f, 1.35f, shell);
        p.Box(-3.7f, 0.1f, 1.6f, 2.2f, 0.95f, shell);
        p.Box(-3.9f, 0.3f, -0.3f, 0.1f, 1.43f, accent);
        EpochVents(p, -3.2f, 0.5f, 1.2f, 1.35f, 5);
        EpochPackBlock(p, -3.8f, -0.2f, -3.3f, -1.7f, 1.15f);
        p.Drum(0.2f, 1.8f, 1.15f, grip, 0.1f);
        p.Ring(1.5f, 2.1f, 1.3f, 0.4f, accent, 0.1f);
        p.Drum(1.9f, 3.6f, 0.6f, chrome, 0.1f);
        // Zusatzgriff quer über dem Gehäuse
        foreach (float s in (float[])[-1, 1]) p.Box(-0.7f, -0.1f, 1.4f, 3.3f, MathF.Min(s * 1.2f, s * 1.7f), MathF.Max(s * 1.2f, s * 1.7f), grip);
        p.Box(-0.75f, -0.05f, 3.1f, 3.8f, 1.75f, grip);
        // Blatt: Tülle, drei Bahnen (außen hochgezogen), Rippe, vorn schmaler werdend mit heller Schneide
        p.Box(3.2f, 4.9f, -0.5f, 0.6f, 0.75f, chrome);
        p.Box(4.4f, 10.6f, -0.2f, 0.1f, 1.7f, chrome);
        foreach (float s in (float[])[-1, 1])
        {
            p.Piece(7.2f, 0.17f, 2.1f * s, 5.4f, 0.28f, 1.1f, chrome, roll: 20 * s);
            p.Box(4.4f, 5, 0.1f, 0.5f, MathF.Min(s * 1.2f, s * 2.1f), MathF.Max(s * 1.2f, s * 2.1f), chrome); // umgebogene Trittkante
        }
        p.Strut(4.8f, 0.3f, 8.6f, 0.12f, 0.35f, 0.3f, chrome);
        p.Box(9.8f, 10.9f, -0.34f, 0.24f, 2.15f, chrome);
        p.Box(10.7f, 11.5f, -0.21f, 0.11f, 1.75f, bright);
        p.Box(11.4f, 12, -0.09f, 0, 1.05f, bright);
        return p.List;
    }

    private static int BlockRegistryEdge => World.BlockRegistry.TileToolEdge0 + 4;

    /// <summary>Freischneider: langes Rohr, in der Mitte der Bügel für die zweite Hand, vorn Winkelgetriebe, Schutzhaube und ein liegendes Messerblatt.</summary>
    private static List<ModelBox> BrushcutterShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), vent = Et(T.Vent), bright = BlockRegistryEdge;
        var p = new PowerParts();
        EpochHandle(p, -4);
        p.Box(-4.4f, -1.4f, -1.2f, 1.9f, 1.25f, shell);
        p.Box(-4.1f, -1.7f, 1.9f, 2.4f, 0.85f, shell);
        p.Box(-4.3f, -1.5f, -0.1f, 0.25f, 1.33f, accent);
        EpochVents(p, -3.7f, 0.6f, 1.4f, 1.25f, 4);
        EpochPackBlock(p, -4.3f, -1.4f, -3, -1.5f, 1.1f);
        p.Ring(-1.6f, -0.7f, 0.95f, 0.45f, grip, 0.4f);
        p.Drum(-1.5f, 9.2f, 0.42f, chrome, 0.4f);
        p.Ring(1.2f, 2.4f, 0.62f, 0.25f, accent, 0.4f);
        // Rundbügel für die linke Hand
        p.Ring(3.4f, 4, 0.7f, 0.32f, grip, 0.4f);
        foreach (float s in (float[])[-1, 1])
        {
            p.Piece(3.7f, 1.5f, 1.05f * s, 0.55f, 0.5f, 1.7f, grip, roll: 45 * s);
            p.Box(3.42f, 3.98f, 1.8f, 3, MathF.Min(s * 1.35f, s * 1.85f), MathF.Max(s * 1.35f, s * 1.85f), grip);
            p.Piece(3.7f, 3.3f, 1.3f * s, 0.55f, 0.5f, 1.1f, grip, roll: -45 * s);
        }
        p.Box(3.4f, 4, 3.35f, 3.85f, 1.1f, grip);
        // Winkelgetriebe, Schutzhaube zum Mann hin, Messerblatt mit acht Zähnen
        p.Box(8.6f, 10.2f, -0.5f, 1.1f, 0.75f, shell);
        p.Box(8.9f, 9.9f, -1.1f, -0.4f, 0.5f, grip);
        const float hub = 9.4f, low = -1.55f;
        p.Piece(7.6f, -0.75f, 0, 1.4f, 0.22f, 3.8f, vent, -8);
        foreach (float s in (float[])[-1, 1]) p.Piece(7.9f, -0.75f, 2.2f * s, 1, 0.22f, 1.3f, vent, -8);
        p.Box(6.75f, 6.98f, -2, -0.72f, 1.9f, vent);
        FlatDisc(p, hub, 0, 1.9f, low, low + 0.16f, chrome);
        FlatDisc(p, hub, 0, 0.75f, low - 0.2f, low + 0.5f, accent);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos((k * 45 + 22) * MathF.PI / 180);
            p.List.Add(EpochTooth(hub + 2.1f * c, low + 0.07f, 2.1f * s, 0.9f, 0.62f, 0.2f, k * 45 + 40, bright));
        }
        return p.List;
    }

    /// <summary>Zahn eines liegenden Blatts: um die Senkrechte gedreht (<paramref name="turn"/> Grad), Mitte in vorn, oben, rechts.</summary>
    private static ModelBox EpochTooth(float at, float up, float side, float length, float width, float thick, float turn, int tile)
    {
        // gedreht wird um den Ursprung (siehe PowerParts.Piece): die Mitte vorher zurückdrehen
        var (s, c) = MathF.SinCos(turn * MathF.PI / 180);
        (at, side) = (at * c + side * s, -at * s + side * c);
        return new(-up - thick / 2, at - length / 2, side - width / 2, -up + thick / 2, at + length / 2, side + width / 2, tile, RotX: turn);
    }

    /// <summary>Heckenschere: Motorkasten, darüber der breite Bügel, davor die Handschutzscheibe, vorn der lange doppelte Messerbalken mit Zähnen zu beiden Seiten.</summary>
    private static List<ModelBox> HedgeTrimmerShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), vent = Et(T.Vent), clear = Et(T.ClearVisor), bright = BlockRegistryEdge;
        var p = new PowerParts();
        EpochHandle(p, -3.8f);
        p.Box(-4.2f, 0.6f, -1.5f, 1.5f, 1.5f, shell);
        p.Box(-3.8f, 0.2f, 1.5f, 2.1f, 1.1f, shell);
        p.Box(-4.1f, 0.5f, -0.5f, -0.1f, 1.58f, accent);
        EpochVents(p, -3.4f, 0.3f, 1.1f, 1.5f, 6);
        EpochPackBlock(p, -4, -0.6f, -3.3f, -1.8f, 1.2f);
        p.Box(0.4f, 1.6f, -1.2f, 0.6f, 1.15f, grip);
        // Bügel quer über dem Gehäuse
        foreach (float s in (float[])[-1, 1])
        {
            p.Box(-0.9f, -0.25f, 0.6f, 3.1f, MathF.Min(s * 1.5f, s * 2.05f), MathF.Max(s * 1.5f, s * 2.05f), grip);
            p.Piece(-0.58f, 3.4f, 1.55f * s, 0.62f, 0.55f, 1.15f, grip, roll: -45 * s);
        }
        p.Box(-0.9f, -0.25f, 3.4f, 3.95f, 1.35f, grip);
        p.Box(-0.78f, -0.38f, 3.1f, 3.45f, 0.8f, accent); // zweiter Schalter
        // Handschutz, klar
        p.Piece(1.5f, 1.2f, 0, 0.18f, 3.2f, 3.8f, clear, 12);
        p.Piece(1.2f, 2.85f, 0, 0.3f, 0.3f, 4, grip, 12);
        // Messerbalken: unten der stehende, darüber der laufende, Zähne wechselnd versetzt
        const float bar = -0.55f;
        p.Box(1.4f, 12.4f, bar - 0.2f, bar, 0.55f, chrome);
        p.Box(1.4f, 12, bar, bar + 0.2f, 0.4f, vent);
        for (int k = 0; k < 4; k++) p.Box(3.2f + k * 2.5f, 3.6f + k * 2.5f, bar + 0.15f, bar + 0.4f, 0.2f, chrome); // Schrauben
        for (int k = 0; k < 12; k++)
            foreach (float s in (float[])[-1, 1])
            {
                float at = 2.2f + k * 0.87f;
                p.List.Add(EpochTooth(at, bar - 0.1f, 0.95f * s, 0.34f, 1.05f, 0.17f, 14 * s, bright));
                p.List.Add(EpochTooth(at + 0.4f, bar + 0.1f, 0.85f * s, 0.3f, 0.9f, 0.16f, 14 * s, chrome));
            }
        p.Box(12.2f, 12.85f, bar - 0.25f, bar + 0.15f, 0.38f, accent); // Anstoßschutz
        return p.List;
    }

    /// <summary>Winkelschleifer: schlankes Gehäuse, Winkelkopf mit Haube und stehender Scheibe, quer der Zusatzgriff.</summary>
    private static List<ModelBox> GrinderShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), vent = Et(T.Vent);
        const float axis = 0.4f;
        var p = new PowerParts();
        EpochHandle(p, -4);
        EpochPackBlock(p, -5, -1.8f, -3.2f, -1.6f, 1.15f);
        p.Box(-4.6f, -2, -1.4f, 1.8f, 1.2f, shell);
        p.Drum(-2.4f, 1.6f, 1.4f, shell, axis);
        p.Ring(-1.9f, -1.3f, 1.55f, 0.3f, accent, axis);
        p.Ring(0.7f, 1.3f, 1.55f, 0.3f, grip, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180);
            p.Piece(-0.3f, axis + 1.4f * c, 1.4f * s, 1.3f, 0.2f, 0.42f, vent, roll: k * 45);
        }
        // Winkelkopf aus blankem Guss, der Teller sitzt links
        p.Box(1.5f, 4.6f, axis - 1.15f, axis + 1.15f, -0.75f, 1.2f, chrome);
        p.Box(1.8f, 4.2f, axis - 0.8f, axis + 0.8f, 1.15f, 1.5f, grip);
        foreach (float up in (float[])[-0.85f, 0.85f]) foreach (float at in (float[])[1.9f, 4.2f]) p.Box(at - 0.18f, at + 0.18f, axis + up - 0.18f, axis + up + 0.18f, 1.1f, 1.62f, vent);
        p.Disc(3.4f, axis, 0.75f, -1.4f, -0.7f, chrome);
        p.Disc(3.4f, axis, 3.7f, -1.62f, -1.4f, Et(T.Disc));
        p.Disc(3.4f, axis, 1.15f, -1.72f, -1.35f, Et(T.Abrasive));
        p.Disc(3.4f, axis, 0.6f, -2, -1.6f, chrome);
        // Haube über der hinteren Hälfte: außen ein Bogen aus fünf Stücken, innen die Wange
        for (int k = 0; k < 6; k++)
        {
            float turn = 100 + k * 32;
            var (s, c) = MathF.SinCos(turn * MathF.PI / 180);
            p.Piece(3.4f + 3.95f * c, axis + 3.95f * s, -1.4f, 0.22f, 2.35f, 1.15f, shell, turn);
        }
        p.Box(-0.2f, 1.9f, axis - 2.6f, axis + 2.6f, -1.12f, -0.9f, shell);
        p.Box(1.7f, 3.4f, axis + 1, axis + 3.6f, -1.12f, -0.9f, shell);
        p.Box(1.7f, 3.4f, axis - 3.6f, axis - 1, -1.12f, -0.9f, shell);
        // Zusatzgriff nach oben, schräg nach vorn: blanker Hals, weicher Griff mit Bund
        p.Strut(3.1f, 1.4f, 3.3f, 2.2f, 0.6f, 0.3f, chrome, side: 0.3f);
        p.Strut(3.3f, 2.3f, 4.4f, 6, 0.95f, 0.48f, grip, side: 0.3f);
        p.Strut(3.28f, 2.2f, 3.36f, 2.5f, 1.4f, 0.7f, accent, 0, side: 0.3f);
        p.Strut(4.35f, 5.9f, 4.45f, 6.2f, 1.3f, 0.65f, grip, 0, side: 0.3f);
        return p.List;
    }

    /// <summary>Akkuschrauber: Pistolenform. Der Griff geht durch die Faust, darunter der Akku, darüber Motor, Drehmomentring, Futter und Bit.</summary>
    private static List<ModelBox> DriverShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), vent = Et(T.Vent), led = Et(T.Led), bright = BlockRegistryEdge;
        const float axis = 3.5f;
        var p = new PowerParts();
        // Griff, nach unten leicht nach vorn geneigt, mit weicher Rückenleiste
        p.Strut(-7, 2.6f, -6.8f, -2, 1.35f, 0.6f, shell);
        p.Strut(-7.6f, 2.4f, -7.4f, -1.8f, 0.4f, 0.45f, grip);
        for (int k = 0; k < 4; k++) p.Box(-7.85f + k * 0.03f, -7.5f, 1.4f - k * 0.9f, 1.7f - k * 0.9f, 0.38f, vent);
        p.Box(-6.2f, -5.6f, 1.1f, 2.4f, 0.32f, accent); // Abzug
        p.Box(-7.1f, -6.5f, 2.35f, 2.75f, 0.85f, accent); // Umschalter links und rechts
        // Fuß und Akku
        p.Box(-8.4f, -4.4f, -2.7f, -2, 1.15f, shell);
        EpochPackBlock(p, -8.5f, -4.2f, -4.5f, -3, 1.25f);
        p.Box(-4.5f, -4.25f, -2.55f, -2.2f, 0.35f, led); // Arbeitslicht
        // Motor
        p.Drum(-8.4f, -4, 1.55f, shell, axis);
        p.Drum(-8.8f, -8.3f, 1.2f, grip, axis);
        p.Ring(-8.1f, -7.7f, 1.66f, 0.3f, accent, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180);
            if (c > -0.8f) p.Piece(-6.9f, axis + 1.55f * c, 1.55f * s, 1.5f, 0.2f, 0.42f, vent, roll: k * 45);
        }
        // Drehmomentring mit Riefen, Futter in drei Stufen, Bithalter und Bit
        p.Ring(-4.2f, -2.7f, 1.45f, 0.5f, accent, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos((k * 45 + 22.5f) * MathF.PI / 180);
            p.Piece(-3.45f, axis + 1.4f * c, 1.4f * s, 1.1f, 0.25f, 0.25f, grip, roll: k * 45 + 22.5f);
        }
        p.Ring(-2.8f, -1.3f, 1.2f, 0.5f, grip, axis);
        p.Ring(-1.4f, -0.4f, 0.95f, 0.4f, chrome, axis);
        p.Drum(-1.6f, 1.6f, 0.42f, chrome, axis);
        p.Drum(1.4f, 3.4f, 0.27f, vent, axis);
        p.Piece(3.75f, axis, 0, 0.8f, 0.34f, 0.34f, bright, roll: 30);
        return p.List;
    }

    /// <summary>Kernbohrer: schwerer Motor mit Getriebekopf und Rundbügel, vorn die weite, offene Bohrkrone mit Diamantsegmenten.</summary>
    private static List<ModelBox> CoreDrillShape()
    {
        int shell = Et(T.Shell), grip = Et(T.Grip), chrome = Et(T.Chrome), accent = Et(T.Accent), vent = Et(T.Vent), rim = Et(T.DiamondRim);
        const float axis = 0.6f;
        var p = new PowerParts();
        EpochHandle(p, -4, 2.6f, -1.9f);
        p.Drum(-4.4f, -0.4f, 1.9f, shell, axis);
        p.Drum(-4.8f, -4.2f, 1.45f, grip, axis);
        p.Ring(-3.9f, -3.3f, 2.05f, 0.35f, accent, axis);
        p.Ring(-0.7f, 0.2f, 2.05f, 0.5f, grip, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180);
            p.Piece(-2, axis + 1.9f * c, 1.9f * s, 1.5f, 0.2f, 0.5f, vent, roll: k * 45);
        }
        EpochPackBlock(p, -4.4f, -0.6f, -3.6f, -1.7f, 1.3f);
        p.Ring(0, 1.8f, 1.6f, 0.5f, chrome, axis);
        p.Drum(0.2f, 3.4f, 0.75f, chrome, axis);
        p.Ring(2, 2.7f, 1.05f, 0.4f, accent, axis);
        // Rundbügel um den Getriebekopf, zum Mann hin geneigt
        p.Ring(0.5f, 1.2f, 1.85f, 0.3f, grip, axis);
        foreach (float s in (float[])[-1, 1]) p.Strut(0.85f, 1.8f, 0.1f, 4.3f, 0.6f, 0.3f, grip, side: 1.6f * s);
        p.Strut(0.2f, 4, -0.1f, 4.7f, 0.65f, 1.9f, grip, 0);
        // Krone: Boden, Rohr aus acht Bahnen mit Schlitzen, acht Segmente
        p.Drum(2.8f, 4, 2.15f, chrome, axis);
        p.Ring(3.5f, 11.2f, 2.3f, 0.28f, Et(T.Brushed), axis);
        p.Ring(4.4f, 4.9f, 2.4f, 0.2f, accent, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180);
            p.Piece(11.5f, axis + 2.16f * c, 2.16f * s, 1.1f, 0.42f, 1.25f, rim, roll: k * 45);
        }
        for (int k = 0; k < 4; k++) // Rillen für den Schlamm
        {
            var (s, c) = MathF.SinCos((k * 90 + 45) * MathF.PI / 180);
            p.Piece(8, axis + 2.32f * c, 2.32f * s, 4.4f, 0.12f, 0.4f, vent, roll: k * 90 + 45);
        }
        return p.List;
    }
}
