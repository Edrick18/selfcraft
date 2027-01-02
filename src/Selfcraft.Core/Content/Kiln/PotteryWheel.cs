using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die drei Handgriffe am Ton und das fertige Stück, das noch auf der Scheibe steht. Steht in Spielständen.</summary>
public enum WheelPhase : byte { Center, Open, Pull, Done }

/// <summary>
/// Was die Scheibe hervorbringt: das ungebrannte Stück, seine äußere Linie von der Mitte des Bodens bis zum Rand (Radius und Höhe in Pixeln) und die Dicke der Wand.
/// </summary>
/// <param name="Only">Gibt es nur von der Scheibe.</param>
public sealed record WheelForm(ushort Raw, (float R, float Y)[] Line, float Wall = 0.7f, bool Only = false)
{
    public float Height => Line[^1].Y;
    public float Widest => Line.Max(p => p.R);
}

/// <summary>Was alle von einer Töpferscheibe sehen (<see cref="PotteryWheel.Marker"/>).</summary>
public readonly record struct WheelView(int Form, WheelPhase Phase, double Progress, double Wobble, bool Turns, WorkKind Clay);

/// <summary>
/// Töpferscheibe: Ton zentrieren, öffnen, hochziehen. Gearbeitet wird mit gehaltener Taste, der Blick führt die Hand: Auf dem Ton steht ein nasser Ring, und solange das
/// Fadenkreuz bei ihm bleibt, geht es voran. Wer abrutscht, bringt das Stück zum Eiern; dann sackt es ein Stück zurück. Der Ton geht nie verloren.
/// Vintage Story hat keine Töpferscheibe: Alle Zahlen sind eigene und vorläufig, gemessen an der Zeit beim Formen von selbst.
/// </summary>
public static class PotteryWheel
{
    public const int ClaySlot = 0, OutSlot = 1, Slots = 2;

    /// <summary>Oberkante des Scheibenkopfs (Pixel): Darauf steht der Ton.</summary>
    public const float HeadTop = 12;

    // ---------------- Formen ----------------

    /// <summary>Reihenfolge steckt in Spielständen und Nachrichten: nur hinten anfügen.</summary>
    public static readonly WheelForm[] Forms =
    [
        new(ItemIds.RawBowl, [(0, 0), (1.9f, 0), (2.1f, 0.5f), (3.1f, 1.4f), (3.8f, 2.6f), (4.1f, 3.6f)], 0.5f),
        new(ItemIds.RawCup, [(0, 0), (1.6f, 0), (1.9f, 0.4f), (2, 2.2f), (1.9f, 3.6f), (2.1f, 4.4f)], 0.45f),
        new(ItemIds.RawCookingPot, [(0, 0), (2.8f, 0), (4, 0.9f), (4.7f, 2.6f), (4.6f, 4.3f), (3.7f, 5.5f), (3.6f, 6), (4.2f, 6.6f)], 0.6f),
        new(ItemIds.RawCrock, [(0, 0), (2.6f, 0), (3.1f, 0.5f), (3.4f, 3), (3.3f, 5.2f), (2.7f, 6.1f), (2.7f, 6.6f), (3.1f, 7)], 0.6f),
        new(ItemIds.RawCrucible, [(0, 0), (1.6f, 0), (2, 0.5f), (2.6f, 3), (3, 6.2f)], 0.8f),
        new(ItemIds.RawFlowerPot, [(0, 0), (2.5f, 0), (2.8f, 0.3f), (3.7f, 5), (4.2f, 5.1f), (4.3f, 6.8f)], 0.6f),
        new(ItemIds.RawFlowerBowl, [(0, 0), (3.4f, 0), (3.7f, 0.5f), (5, 1.6f), (5.8f, 3), (6.1f, 4.4f)], 0.7f),
        new(ItemIds.RawVessel, [(0, 0), (3.2f, 0), (4.1f, 1), (5.5f, 4.2f), (5.8f, 7.2f), (5, 9.8f), (3.6f, 11.3f), (3.4f, 12), (4.1f, 12.8f)], 0.8f),
        new(Stowage.RawJug, [(0, 0), (2.4f, 0), (3, 0.6f), (3.7f, 2.8f), (3.6f, 4.8f), (2.5f, 6.7f), (2.2f, 7.6f), (2.7f, 8.8f)], 0.6f),
        // nur von der Scheibe
        new(KilnIds.RawWare(WareForm.BellyVase), [(0, 0), (2.1f, 0), (2.3f, 0.5f), (3.9f, 2.4f), (4.5f, 4.6f), (4, 6.8f), (2.3f, 8.7f), (1.7f, 9.8f), (1.9f, 10.8f), (2.6f, 11.6f)], 0.5f, true),
        new(KilnIds.RawWare(WareForm.SlimVase), [(0, 0), (1.9f, 0), (2, 0.5f), (2.1f, 2), (2.7f, 5.5f), (2.9f, 8.4f), (2.2f, 10.6f), (1.3f, 11.8f), (1.25f, 12.8f), (1.9f, 13.6f)], 0.45f, true),
        new(KilnIds.RawWare(WareForm.SmallAmphora), [(0, 0), (1.5f, 0), (1.7f, 0.7f), (1.4f, 1.2f), (2.8f, 3.4f), (4, 6.2f), (4.1f, 8), (3, 9.6f), (1.6f, 10.4f), (1.5f, 12.2f), (2.1f, 12.5f), (2.1f, 13.2f)], 0.5f, true),
        new(KilnIds.RawWare(WareForm.WineJug), [(0, 0), (2.4f, 0), (2.6f, 0.5f), (3.9f, 2.6f), (4.2f, 4.4f), (3.6f, 6.2f), (2.1f, 7.6f), (1.8f, 8.6f), (1.9f, 9.6f), (2.5f, 10.4f)], 0.5f, true),
        new(KilnIds.RawWare(WareForm.Plate), [(0, 0), (2.5f, 0), (2.7f, 0.35f), (4.2f, 0.7f), (5.6f, 1.5f)], 0.4f, true),
    ];

    /// <summary>Tonklumpen für die Stücke, die es nur hier gibt; die anderen kosten, was ihre Vorlage von Hand kostet.</summary>
    private static readonly Dictionary<ushort, int> OwnClay = new()
    {
        [KilnIds.RawWare(WareForm.BellyVase)] = 6, [KilnIds.RawWare(WareForm.SlimVase)] = 5, [KilnIds.RawWare(WareForm.SmallAmphora)] = 8, [KilnIds.RawWare(WareForm.WineJug)] = 6,
        [KilnIds.RawWare(WareForm.Plate)] = 2,
    };

    public static int FormOf(ushort raw) => Array.FindIndex(Forms, f => f.Raw == raw);

    private static WorkRecipe? ByHand(ushort raw) => Workpieces.Making(raw).FirstOrDefault(r => r.Output.Count == 1);

    public static int Clay(WheelForm form) => OwnClay.TryGetValue(form.Raw, out int own) ? own : ByHand(form.Raw)?.Cost ?? 4;

    /// <summary>Lässt sich dieser Ton zu dieser Form drehen? Feuerton nur zu dem, was es allein von der Scheibe gibt: Von Hand geht der Rest daraus auch nicht.</summary>
    public static bool Takes(WheelForm form, WorkKind clay) => Workpieces.IsClay(clay) && (clay != WorkKind.FireClay || form.Only);

    // ---------------- Tempo ----------------

    /// <summary>So lange braucht das Formen von selbst für dasselbe Stück (jeder Strich <see cref="AutoWork.ClaySeconds"/>).</summary>
    public static double HandSeconds(ushort raw)
    {
        if (ByHand(raw) is not { } r) return 0;
        var w = new Workpiece { Kind = WorkKind.Clay };
        w.Begin(r);
        int strokes = 0;
        while (strokes < 5000 && AutoWork.NextStroke(w) is { } next)
        {
            strokes++;
            if (w.Apply(next.Add, next.X, next.Y, next.Layer, next.Brush) == WorkResult.Done) break;
        }
        return strokes * AutoWork.ClaySeconds;
    }

    /// <summary>Anteil der Handzeit, die kürzeste und die längste Zeit am Stück (Sekunden) auf der bronzenen Scheibe.</summary>
    public const double HandShare = 0.5, Shortest = 2.4, Longest = 16;

    private static readonly Lazy<double[]> Times = new(() => [.. Forms.Select(f => f.Only ? 3 + Clay(f) * 1.2 : System.Math.Clamp(HandSeconds(f.Raw) * HandShare, Shortest, Longest))]);

    /// <summary>Sekunden sauberer Arbeit auf der bronzenen Fußscheibe.</summary>
    public static double Seconds(int form) => Times.Value[form];

    /// <summary>Wie sich die Zeit auf Zentrieren, Öffnen und Hochziehen verteilt.</summary>
    public static double Share(WheelPhase phase) => phase switch { WheelPhase.Center => 0.25, WheelPhase.Open => 0.2, _ => 0.55 };

    /// <summary>Wie schnell das Gerät bei voller Kraft ist und um wie viel es eine unruhige Hand verzeiht.</summary>
    public static (double Speed, double Ease) Pace(KilnPart part) => part switch
    {
        KilnPart.IronWheel => (1.15, 1.1),
        KilnPart.BeltWheel => (1.5, 1.35),
        KilnPart.MotorWheel => (1.6, 1.5),
        _ => (1, 1),
    };

    /// <summary>Was der Motor zieht (Watt): beim Drehen und im Stand.</summary>
    public const double MotorWatts = 60, IdleWatts = 1;

    // ---------------- Geschick ----------------

    /// <summary>So nah (Pixel) muss das Fadenkreuz am Ring sein, damit es mit vollem Tempo weitergeht, und ab da geht nichts mehr.</summary>
    public const double Good = 2, Bad = 4.5;

    /// <summary>Sekunden ganz daneben, bis das Stück sackt; Sekunden sauberer Arbeit, bis es wieder ruhig läuft; so viel vom Handgriff geht beim Sacken verloren.</summary>
    public const double WobbleSeconds = 2.5, SteadySeconds = 3, SagLoss = 0.35;

    /// <summary>So oft geht die Hand beim Hochziehen von unten nach oben.</summary>
    public const int Passes = 3;

    public static double Quality(double off, double ease) => System.Math.Clamp(1 - (off - Good * ease) / ((Bad - Good) * ease), 0, 1);

    /// <summary>Höhe des Tons auf der Scheibe (Pixel).</summary>
    public static float HeightAt(WheelForm f, WheelPhase phase, double progress)
    {
        float lump = LumpHeight(f), squat = MathF.Min(f.Height, MathF.Max(f.Height * 0.3f, 1.4f));
        return phase switch
        {
            WheelPhase.Center => lump * (float)(1.15 - 0.15 * progress),
            WheelPhase.Open => lump + (squat - lump) * (float)progress,
            WheelPhase.Pull => squat + (f.Height - squat) * (float)progress,
            _ => f.Height,
        };
    }

    public static float LumpHeight(WheelForm f) => MathF.Min(7.6f, 2.2f + Clay(f) * 0.28f);

    public static float LumpRadius(WheelForm f) => MathF.Min(5.4f, 2 + Clay(f) * 0.18f); // ein großer Klumpen ragt nicht über den Scheibenkopf

    /// <summary>Wo der nasse Ring steht: Höhe über dem Kopf und Abstand von der Achse (Pixel).</summary>
    public static (float Y, float R) Ring(WheelForm f, WheelPhase phase, double progress)
    {
        // In denselben Stufen, in denen der Stand zum Spieler kommt: Sonst sähe er den Ring am Ende eines Zuges noch oben, während er hier schon wieder unten steht.
        progress = System.Math.Floor(progress * Fine + 1e-6) / Fine;
        float high = HeightAt(f, phase, progress);
        if (phase != WheelPhase.Pull) return (high, 0);
        double pass = progress * Passes % 1;
        float y = (float)(0.12 + 0.8 * pass) * high;
        return (y, RadiusAt(f, progress, y / high));
    }

    /// <summary>Halbmesser der Wand beim Hochziehen in diesem Anteil der Höhe.</summary>
    private static float RadiusAt(WheelForm f, double progress, float share)
    {
        float y = share * f.Height, r = f.Line[^1].R;
        for (int i = 1; i < f.Line.Length; i++)
        {
            var (a, b) = (f.Line[i - 1], f.Line[i]);
            if (y > b.Y || b.Y <= a.Y) continue;
            r = a.R + (b.R - a.R) * (y - a.Y) / (b.Y - a.Y);
            break;
        }
        float wide = MathF.Max(LumpRadius(f), f.Widest * 0.8f);
        return wide + (r - wide) * (float)progress;
    }

    /// <summary>Wohin die Hand soll, in Blöcken von der Ecke der Scheibe aus; beim Hochziehen auf der Seite, auf der man steht.</summary>
    public static Vec3d Target(WheelForm f, WheelPhase phase, double progress, Vec3d eye)
    {
        var (y, r) = Ring(f, phase, progress);
        double dx = eye.X - 0.5, dz = eye.Z - 0.5, far = System.Math.Max(1e-6, System.Math.Sqrt(dx * dx + dz * dz));
        return new Vec3d(0.5 + dx / far * r / 16, (HeadTop + y) / 16, 0.5 + dz / far * r / 16);
    }

    /// <summary>Abstand (Pixel) des Blicks vom Ziel; was hinter einem liegt, zählt als weit daneben.</summary>
    public static double Off(Vec3d eye, Vec3d look, Vec3d target)
    {
        double x = target.X - eye.X, y = target.Y - eye.Y, z = target.Z - eye.Z;
        double along = x * look.X + y * look.Y + z * look.Z;
        if (along <= 0) return 99;
        double sx = x - along * look.X, sy = y - along * look.Y, sz = z - along * look.Z;
        return 16 * System.Math.Sqrt(sx * sx + sy * sy + sz * sz);
    }

    /// <summary>
    /// Ein Stück Arbeit von <paramref name="dt"/> Sekunden, mit dem Blick <paramref name="off"/> Pixel neben dem Ring. Zurück: der neue Stand und ob das Stück gerade sackte.
    /// </summary>
    public static (WheelPhase Phase, double Progress, double Wobble, bool Sagged) Step(int form, WheelPhase phase, double progress, double wobble, double dt, double speed, double ease, double off)
    {
        if (phase == WheelPhase.Done) return (phase, progress, 0, false);
        double q = Quality(off, ease);
        progress += dt * speed * q / (Seconds(form) * Share(phase));
        wobble = System.Math.Max(0, wobble + (1 - q) * dt / WobbleSeconds - q * dt / SteadySeconds);
        if (wobble >= 1) return (phase, System.Math.Max(0, progress - SagLoss), 0.4, true);
        if (progress < 1) return (phase, progress, wobble, false);
        return phase == WheelPhase.Pull ? (WheelPhase.Done, 1, 0, false) : (phase + 1, 0, wobble, false);
    }

    /// <summary>Was von der Scheibe kommt: dasselbe rohe Stück wie von Hand, in der Farbe seines Tons.</summary>
    public static ItemStack Made(int form, WorkKind clay) => Clays.Formed(GlazeIds.ByClay(new ItemStack(Forms[form].Raw, 1), clay), clay);

    // ---------------- Anzeige ----------------

    /// <summary>In so vielen Stufen je Handgriff kommt der Stand im Spiel an.</summary>
    public const int Fine = 200;

    public static ItemStack[] Marker(WheelView v) =>
    [
        new ItemStack(KilnIds.First, 1, 0, v.Form | (int)v.Phase << 5 | System.Math.Clamp((int)(v.Progress * Fine + 1e-6), 0, Fine) << 7 | System.Math.Clamp((int)(v.Wobble * 15), 0, 15) << 15
            | (v.Turns ? 1 << 19 : 0) | (v.Clay switch { WorkKind.RedClay => 1, WorkKind.FireClay => 2, _ => 0 }) << 20),
    ];

    public static WheelView? View(ItemStack[]? shown)
    {
        if (shown is not [{ Id: KilnIds.First } m]) return null;
        int x = m.Extra, form = x & 31;
        if (form >= Forms.Length) return null;
        return new(form, (WheelPhase)(x >> 5 & 3), (x >> 7 & 255) / (double)Fine, (x >> 15 & 15) / 15.0, (x & 1 << 19) != 0, (x >> 20 & 3) switch { 1 => WorkKind.RedClay, 2 => WorkKind.FireClay, _ => WorkKind.Clay });
    }

    public static string PhaseName(WheelPhase phase) => phase switch { WheelPhase.Center => "zentrieren", WheelPhase.Open => "öffnen", WheelPhase.Pull => "hochziehen", _ => "fertig" };
}
