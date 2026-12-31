using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Was ein Druck mit dem Lötkolben auf der Platine bewirkt hat.</summary>
public enum SolderTouch : byte
{
    None,
    /// <summary>ein glänzender Lötpunkt auf einer offenen Stelle</summary>
    Joint,
    /// <summary>ein Klecks: daneben oder zu lange gedrückt</summary>
    Blob,
    /// <summary>ein Klecks ist wieder ab</summary>
    Cleared,
}

/// <summary>
/// Löten von Hand am Lötplatz: Lage der Platine auf dem Tisch, ihre Lötstellen und was ein Druck mit dem Lötkolben tut. Gezählt wird in
/// Viertelpixeln der Platine (<see cref="Width"/> × <see cref="Depth"/>), links hinten beginnend, wie der Löter sie sieht. Zahlen vorläufig.
/// </summary>
public static class Soldering
{
    /// <summary>Platine in Viertelpixeln (12 × 9 Pixel).</summary>
    public const int Width = 48, Depth = 36;

    /// <summary>Lage auf dem Tisch in Pixeln, von vorn gesehen (der Löter steht bei +Z): linke hintere Ecke, Tischhöhe, Dicke der Platine.</summary>
    public const float BoardX = 2, BoardZ = 5.5f, TableTop = 11, BoardThick = 0.6f;

    public const int ChipsPerBoard = 2;

    /// <summary>Felder von Lötplatz und Lötautomat; das Fertige hat nur der Automat, am Lötplatz liegt es an der Stelle der Platine.</summary>
    public const int BoardSlot = 0, ChipSlot = 1, TinSlot = 2, OutSlot = 3;

    /// <summary>Gehört das in dieses Feld des Lötautomaten?</summary>
    public static bool Fits(int slot, ushort item) => slot switch
    {
        BoardSlot => item == ItemIds.CircuitBoard,
        ChipSlot => item == ItemIds.Chip,
        TinSlot => PointsOf(item) > 0,
        _ => false,
    };

    /// <summary>
    /// Lötstellen (linke hintere Ecke, je <see cref="PadSize"/> breit): je Chip drei Beinchen hinten und drei vorn, dazu vorn vier Anschlüsse.
    /// </summary>
    public static readonly (int U, int V)[] Pads =
    [
        (2, 2), (10, 2), (18, 2), (2, 24), (10, 24), (18, 24),
        (26, 2), (34, 2), (42, 2), (26, 24), (34, 24), (42, 24),
        (6, 30), (14, 30), (30, 30), (38, 30),
    ];

    /// <summary>Alle Stellen gelötet, je Stelle ein Bit.</summary>
    public static int AllPads => (1 << Pads.Length) - 1;

    /// <summary>Kantenlänge einer Lötstelle; so weit daneben zählt noch als getroffen.</summary>
    public const int PadSize = 4, PadSlack = 1;

    /// <summary>
    /// Körper der Chips: links, hinten, Breite, Tiefe. Darauf haftet kein Zinn. Hinten bleibt Abstand zu den Lötstellen, sonst verdeckte der Chip
    /// sie dem Löter.
    /// </summary>
    public static readonly (int U, int V, int W, int D)[] Bodies = [(2, 12, 20, 10), (26, 12, 20, 10)];

    /// <summary>So nah an einem Klecks gedrückt, nimmt man ihn ab.</summary>
    public const int BlobReach = 3;

    /// <summary>Zinn in Lötpunkten: ein Barren reicht für drei Platinen; ein Klecks kostet mehr als ein Punkt.</summary>
    public const int PointsPerIngot = 48, PointsPerJoint = 1, PointsPerBlob = 2;

    /// <summary>Lötpunkte je Barren: Zinn, oder Weichlot (Blei und Zinn), das leichter fließt und weiter reicht; 0 lötet nicht.</summary>
    public static int PointsOf(ushort item) => item == Metals.Ingot(Metal.Tin) ? PointsPerIngot : item == Content.OreIds.LeadSolder ? PointsPerIngot * 3 / 2 : 0;

    /// <summary>So lange (Sekunden) darf der Kolben auf einer Stelle bleiben, dann läuft das Zinn auseinander.</summary>
    public const double HoldSeconds = 0.8;

    /// <summary>Zinn für eine ganze Platine ohne Klecks.</summary>
    public static int PointsPerBoard => Pads.Length * PointsPerJoint;

    public static int Spot(int u, int v) => v * Width + u;

    public static (int U, int V) At(int spot) => (spot % Width, spot / Width);

    public static bool OnBoard(int spot) => spot >= 0 && spot < Width * Depth;

    /// <summary>Lötstelle unter diesem Punkt oder −1.</summary>
    public static int PadAt(int u, int v)
    {
        for (int i = 0; i < Pads.Length; i++)
            if (u >= Pads[i].U - PadSlack && u < Pads[i].U + PadSize + PadSlack && v >= Pads[i].V - PadSlack && v < Pads[i].V + PadSize + PadSlack) return i;
        return -1;
    }

    public static bool OnChip(int u, int v) => Bodies.Any(b => u >= b.U && u < b.U + b.W && v >= b.V && v < b.V + b.D);

    /// <summary>
    /// Wohin der Blick auf der Platine trifft, oder −1: <paramref name="origin"/> ist das Auge, <paramref name="dir"/> die Blickrichtung,
    /// <paramref name="facing"/> die Richtung des Tisches.
    /// </summary>
    public static int Pick(BlockPos table, int facing, Vec3d origin, Vec3d dir)
    {
        if (dir.Y >= -1e-6) return -1;
        double top = table.Y + (TableTop + BoardThick) / 16, t = (top - origin.Y) / dir.Y;
        if (t < 0) return -1;
        float x = (float)((origin.X + dir.X * t - table.X) * 16), z = (float)((origin.Z + dir.Z * t - table.Z) * 16);
        var (lx, lz) = Anvils.Turn((4 - (facing & 3)) & 3, x, z); // zurück in den Rahmen des Löters
        int u = (int)MathF.Floor((lx - BoardX) * 4), v = (int)MathF.Floor((lz - BoardZ) * 4);
        return u < 0 || v < 0 || u >= Width || v >= Depth ? -1 : Spot(u, v);
    }

    /// <summary>Mitte dieses Punktes auf dem Tisch in Pixeln, im Rahmen des Löters.</summary>
    public static (float X, float Z) Center(int spot)
    {
        var (u, v) = At(spot);
        return (BoardX + (u + 0.5f) / 4, BoardZ + (v + 0.5f) / 4);
    }

    /// <summary>Mitte einer Lötstelle auf dem Tisch in Pixeln.</summary>
    public static (float X, float Z) PadCenter(int pad) => (BoardX + (Pads[pad].U + PadSize / 2f) / 4, BoardZ + (Pads[pad].V + PadSize / 2f) / 4);
}

/// <summary>Der Stand einer Platine unter dem Lötkolben: gelötete Stellen und Kleckse (<see cref="Soldering"/>).</summary>
public sealed class SolderJob
{
    /// <summary>Gelötete Stellen, je Stelle ein Bit.</summary>
    public int Joints { get; private set; }

    /// <summary>Kleckse, als Punkte der Platine.</summary>
    public List<int> Blobs { get; } = [];

    public int Done => System.Numerics.BitOperations.PopCount((uint)Joints);

    public bool IsNew => Joints == 0 && Blobs.Count == 0;

    /// <summary>Alles gelötet und kein Klecks mehr darauf.</summary>
    public bool Ready => Done == Soldering.Pads.Length && Blobs.Count == 0;

    public bool Has(int pad) => (Joints >> pad & 1) != 0;

    /// <summary>Klecks, den man mit einem Druck auf diesen Punkt abnimmt, als Platz in <see cref="Blobs"/>; −1 ohne.</summary>
    public int BlobAt(int spot)
    {
        var (u, v) = Soldering.At(spot);
        return Blobs.FindIndex(b => Soldering.At(b) is var (bu, bv) && System.Math.Abs(bu - u) <= Soldering.BlobReach && System.Math.Abs(bv - v) <= Soldering.BlobReach);
    }

    /// <summary>
    /// Was ein Druck auf diesen Punkt täte: Ein Klecks in der Nähe geht ab, eine offene Stelle wird gelötet, daneben gibt es einen Klecks; auf
    /// den Chips und auf fertigen Punkten geschieht nichts.
    /// </summary>
    public SolderTouch Look(int spot)
    {
        if (BlobAt(spot) >= 0) return SolderTouch.Cleared;
        var (u, v) = Soldering.At(spot);
        int pad = Soldering.PadAt(u, v);
        if (pad >= 0) return Has(pad) ? SolderTouch.None : SolderTouch.Joint;
        return Soldering.OnChip(u, v) ? SolderTouch.None : SolderTouch.Blob;
    }

    /// <summary>Den Kolben auf einen Punkt setzen (<see cref="Look"/>).</summary>
    public SolderTouch Touch(int spot)
    {
        var done = Look(spot);
        var (u, v) = Soldering.At(spot);
        if (done == SolderTouch.Cleared) Blobs.RemoveAt(BlobAt(spot));
        else if (done == SolderTouch.Joint) Joints |= 1 << Soldering.PadAt(u, v);
        else if (done == SolderTouch.Blob) Blobs.Add(spot);
        return done;
    }

    /// <summary>Zu lange auf derselben Stelle: Das Zinn läuft auseinander, die Stelle ist wieder offen.</summary>
    public SolderTouch Burn(int spot)
    {
        var (u, v) = Soldering.At(spot);
        int pad = Soldering.PadAt(u, v);
        if (pad < 0 || !Has(pad)) return SolderTouch.None;
        Joints &= ~(1 << pad);
        Blobs.Add(Soldering.Spot(Soldering.Pads[pad].U + Soldering.PadSize / 2, Soldering.Pads[pad].V + Soldering.PadSize / 2));
        return SolderTouch.Blob;
    }

    /// <summary>Für Spielstand und Netz: zuerst die gelöteten Stellen, dann die Kleckse.</summary>
    public int[] Pack() => [Joints, .. Blobs];

    public static SolderJob Unpack(IReadOnlyList<int>? data)
    {
        var job = new SolderJob();
        if (data is null || data.Count == 0) return job;
        job.Joints = data[0] & (1 << Soldering.Pads.Length) - 1;
        job.Blobs.AddRange(data.Skip(1).Where(Soldering.OnBoard));
        return job;
    }
}

/// <summary>
/// Was auf einem Lötplatz oder im Lötautomaten zu sehen ist: die Platine (oder fertige Steuerplatine), aufgelegte Chips, Zinn in Lötpunkten,
/// wo der Lötkolben gerade ist (−1: im Ständer) und was schon gelötet ist. <paramref name="Working"/>: Der Automat lötet.
/// </summary>
public sealed record SolderView(ushort Board, int Chips, int Points, bool Working, int Spot, SolderJob Job)
{
    /// <summary>Kann man jetzt löten (Platine mit allen Chips darauf)?</summary>
    public bool Open => Board == ItemIds.CircuitBoard && Chips >= Soldering.ChipsPerBoard;

    public bool Same(SolderView o) => Board == o.Board && Chips == o.Chips && Points == o.Points && Working == o.Working && Spot == o.Spot && Job.Pack().SequenceEqual(o.Job.Pack());

    /// <summary>Die Zeile beim Anschauen des Lötplatzes: nur, was gerade ist.</summary>
    public static string Line(SolderView? v, bool on)
    {
        if (v is null || v.Board == 0) return v is { Points: > 0 } ? "Leer · Zinn liegt bereit" : "Leer";
        if (v.Board != ItemIds.CircuitBoard) return "Steuerplatine fertig";
        if (!v.Open) return $"Chips: {v.Chips} von {Soldering.ChipsPerBoard}";
        string blobs = v.Job.Blobs.Count switch { 0 => "", 1 => " · 1 Klecks", var n => $" · {n} Kleckse" };
        return $"Lötstellen: {v.Job.Done} von {Soldering.Pads.Length}{blobs}{(v.Points < Soldering.PointsPerJoint ? " · kein Zinn" : "")}{(on ? "" : " · kein Strom")}";
    }
}
