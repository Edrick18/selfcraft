using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Regeln von Instrumenten, Plattenspieler und Glocke, für Server und Spiel gleich. Alle Zahlen vorläufig (Claude).</summary>
public static class MusicRules
{
    // ---------------- Instrumente ----------------

    /// <summary>Wohin ein stehendes Instrument schaut, wer davor spielt: in Richtung seiner Rückseite.</summary>
    public static int Facing(ushort id) => MusicIds.Of(id).Facing;

    /// <summary>
    /// Der freie oder besetzte Sitz vor Klavier oder Harfe, auf dem man zum Instrument schaut; null: keiner. Jeder Hocker tut es, auch ein Stuhl, der richtig herum steht.
    /// </summary>
    public static BlockPos? SeatBefore(IBlockAccess world, BlockPos main, ushort id)
    {
        var s = MusicIds.Of(id);
        var (dx, dz) = Facings.Dir(s.Facing);
        foreach (var (cell, at) in MusicIds.CellsOf(main, s.Kind.Part, s.Facing))
        {
            var p = cell.Offset(-dx, 0, -dz);
            ushort there = world.GetBlock(p.X, p.Y, p.Z);
            if (MusicIds.Of(at).Row == 0 && Furniture.SeatOf(there) is not null && Furniture.SitFacing(world, p, there, s.Facing) == s.Facing) return p;
        }
        return null;
    }

    /// <summary>Wie weit ein herangerückter Hocker vor der Mitte seines Feldes steht, und am Klavier zur Seite (Pixel).</summary>
    public const float StoolAhead = 4, StoolAside = 8;

    /// <summary>Wie der Klavierhocker hier steht: ans Instrument vor ihm gerückt, sonst frei und in Blickrichtung <paramref name="look"/>.</summary>
    public static ushort StoolAt(IBlockAccess world, BlockPos p, int look)
    {
        for (int k = 0; k < 4; k++)
        {
            int f = look + k & 3;
            var (dx, dz) = Facings.Dir(f);
            ushort there = world.GetBlock(p.X + dx, p.Y, p.Z + dz);
            if (MusicIds.StandsAs(there) is not { } kind || !Instruments.Of(kind).Seated || MusicIds.Of(there) is var s && (s.Facing != f || s.Row > 0)) continue;
            return MusicIds.Make(kind == Instrument.Piano ? MusicIds.Of(there).Column == 0 ? MusicPart.StoolToRight : MusicPart.StoolToLeft : MusicPart.StoolNear, f);
        }
        return MusicIds.Make(MusicPart.Stool, look);
    }

    private static readonly SeatDef FreeStool = new(7.4f, 0, 1.2, Turns: true), NearStool = new(7.4f, -StoolAhead, 1.2), RightStool = NearStool with { Aside = StoolAside }, LeftStool = NearStool with { Aside = -StoolAside };

    /// <summary>Der Sitz eines Klavierhockers.</summary>
    public static SeatDef SeatOn(ushort id) => MusicIds.Of(id).Kind.Part switch
    {
        MusicPart.StoolNear => NearStool, MusicPart.StoolToRight => RightStool, MusicPart.StoolToLeft => LeftStool, _ => FreeStool,
    };

    /// <summary>Wer so weit vom Instrument weggeht (Blöcke), hört auf zu spielen.</summary>
    public const double Leash = 2.6;

    // ---------------- Plattenspieler ----------------

    /// <summary>So lange läuft das Grammophon mit voller Feder (Sekunden), und so viel bringt ein Zug an der Kurbel.</summary>
    public const double SpringFull = 240, SpringPull = 60;

    /// <summary>In den letzten Sekunden der Feder dreht sich die Platte immer langsamer.</summary>
    public const double SlowsFrom = 6;

    /// <summary>Strom des elektrischen Plattenspielers, laufend und im Stand (Watt).</summary>
    public const double DeckWatts = 6, DeckIdleWatts = 1;

    /// <summary>So weit ist eine Platte zu hören, und in dieser Nähe schweigt die Musik des Spiels.</summary>
    public const double DeckHearing = 40, Hushes = 32;

    /// <summary>So nah muss man spielen, um auf die Platte zu kommen.</summary>
    public const double RecordReach = 7;

    /// <summary>Geschwindigkeit der Platte, wenn die Feder noch so viele Sekunden hat: 1 ist richtig.</summary>
    public static float Pace(double springLeft) => springLeft >= SlowsFrom ? 1 : (float)System.Math.Clamp(0.35 + 0.65 * springLeft / SlowsFrom, 0.35, 1);

    /// <summary>Länge der Stücke der Hintergrundmusik in Sekunden (wie die Dateien in music/).</summary>
    public static double Seconds(Tune tune) => tune switch
    {
        Tune.Morning => 167.2, Tune.Noon => 133.7, Tune.Evening => 158.4, Tune.Night => 158.6, Tune.Rain => 153.7, Tune.Journey => 149.3, Tune.Cave => 165, Tune.Halls => 150.6, _ => 158.7,
    };

    public static string TuneName(Tune tune) => tune switch
    {
        Tune.Morning => "Morgen", Tune.Noon => "Mittag", Tune.Evening => "Abend", Tune.Night => "Nacht", Tune.Rain => "Regen", Tune.Journey => "Unterwegs", Tune.Cave => "Höhle", Tune.Halls => "Hallen",
        _ => "Tiefe",
    };

    // ---------------- Glocke ----------------

    /// <summary>So weit trägt die Turmglocke (Blöcke), und so viele Sekunden liegen zwischen zwei Stundenschlägen.</summary>
    public const double BellHearing = 220, BellEvery = 2.6;

    /// <summary>Nach einem Zug am Seil schwingt sie so lange, erst dann lässt sie sich wieder ziehen.</summary>
    public const double PullEvery = 1.3;

    /// <summary>So lang darf das Seil höchstens sein, und so weit sucht die Glocke eine Uhr.</summary>
    public const int RopeMost = 24, ClockReach = 12;

    /// <summary>So oft schlägt es zu dieser Stunde: eins bis zwölf.</summary>
    public static int Strokes(int hour) => (hour % 24 + 11) % 12 + 1;

    /// <summary>Ausschlag der Glocke (Bogenmaß) so viele Sekunden nach dem letzten Zug.</summary>
    public static float Swing(double since) => since < 0 || since > 9 ? 0 : (float)(0.62 * System.Math.Exp(-since * 0.42) * System.Math.Sin(since * 2 * System.Math.PI / 1.7));
}
