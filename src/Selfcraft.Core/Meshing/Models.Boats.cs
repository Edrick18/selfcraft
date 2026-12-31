using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Teile eines Boots, die sich für sich bewegen. Sie sind um ihr Gelenk gebaut (<see cref="BoatForm.Pivot"/>), der Rumpf um die Mitte des Bodens.</summary>
public enum BoatMover : byte
{
    Hull,
    OarRight, OarLeft,          // Schaft längs X, das Blatt außen
    Rudder,                     // Ruderblatt mit Pinne, um die Hochachse
    Helm,                       // Steuerrad, um seine Nabe
    Boom,                       // Baum mit Gaffel und Schoten, um den Mast
    Furled,                     // gerefftes Segel am Baum
    Sail,                       // gesetztes Segel, bläht sich
    Sheet,                      // Schot zwischen Baum und Deck (SheetEnds), ein Block lang längs +Z
    Jib, JibFurled,             // Fock, um das Vorstag, gesetzt und geborgen
    Pennant,                    // Wimpel im Topp, zeigt längs +Z mit dem Wind
    WheelRight, WheelLeft,      // Schaufelräder, um die X-Achse
    Crank,                      // Kurbel der Maschine zwischen den Rädern
    Propeller,                  // Schraube, um die Z-Achse
    PropellerLeft,
    Winch,                      // Trommel der Netzwinde, um die X-Achse
    NetAboard, NetOut,          // Schleppnetz an Deck und im Wasser
    NetHeap,                    // der Fang im Sack am Ende des Netzes (CodEndMesh), hängt vom Hals nach unten
    NetLine,                    // Leine vom Ausleger zum Sack, ein Block lang längs +Z
    FireOut, FireLit,           // Feuerraum kalt und mit Glut
    LampOff, LampOn,            // Scheinwerfer
    Foils,                      // Tragflügel mit Stelzen, fahren beim Abheben nach unten aus dem Rumpf (FoilDrop)
    FuelPile,                   // Brennstoff in den Kohlenkästen, sinkt mit dem Vorrat (FuelPileRise)
    GaugeNeedle,                // Zeiger des Druckmessers, um die Z-Achse (GaugeSwing)
    Charge1, Charge2, Charge3, Charge4, // leuchtende Felder des Ladestands (ChargeCells)
}

/// <summary>
/// Ein Quader eines Boots und wann er dazukommt: mit Stück <paramref name="Piece"/> (ab 0) von Bauschritt <paramref name="Step"/>; −1 gehört zum Kiel.
/// <paramref name="Free"/>: darf über den Stoßkörper hinausragen (Riemen, Mast, Segel, Aufbauten).
/// </summary>
public readonly record struct BoatPiece(BoatMover Mover, int Step, int Piece, bool Free, ModelBox Box);

/// <summary>Die Form eines Boots in Pixeln (16 je Block), Ursprung in der Mitte des Bodens, vorne ist −Z.</summary>
public sealed class BoatForm
{
    internal BoatForm(BoatKind kind, IReadOnlyList<BoatPiece> pieces, IReadOnlyDictionary<BoatMover, Vector3> pivots, (float Z, float W)[] rim, float lid, int tight)
    {
        (Kind, Pieces, _pivots, Rim, Lid, TightStep) = (kind, pieces, pivots, rim, lid, tight);
        Movers = [.. pieces.Select(p => p.Mover).Distinct()];
    }

    private readonly IReadOnlyDictionary<BoatMover, Vector3> _pivots;

    public BoatKind Kind { get; }
    public IReadOnlyList<BoatPiece> Pieces { get; }
    public IReadOnlyList<BoatMover> Movers { get; }

    /// <summary>Innenrand des Rumpfs von vorn nach hinten: Stelle und halbe Breite in Pixeln. Leer: Der Rumpf ist offen (Floß), Wasser darf dazwischen stehen.</summary>
    public (float Z, float W)[] Rim { get; }

    /// <summary>Höhe, in der <see cref="Rim"/> den Rumpf schließt (Pixel).</summary>
    public float Lid { get; }

    /// <summary>Ab diesem Bauschritt (alle Stücke davor sind dran) hält der Rumpf das Wasser draußen.</summary>
    public int TightStep { get; }

    /// <summary>Gelenk eines beweglichen Teils in Pixeln.</summary>
    public Vector3 Pivot(BoatMover mover) => _pivots.TryGetValue(mover, out var p) ? p : default;

    /// <summary>Die Quader eines Teils beim Baufortschritt <paramref name="step"/> mit <paramref name="added"/> Stücken des laufenden Schritts.</summary>
    public List<ModelBox> Boxes(BoatMover mover, int step = int.MaxValue, int added = 0)
    {
        var list = new List<ModelBox>();
        foreach (var p in Pieces)
            if (p.Mover == mover && (p.Step < step || p.Step == step && p.Piece < added)) list.Add(p.Box);
        return list;
    }
}

/// <summary>Modelle der Gruppe „Boote“ (<see cref="Boats"/>). Die Formen stehen je Bauart in eigenen Dateien (Models.Boats.*.cs).</summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? BoatsBlock(ushort id) => null;

    private static readonly BoatForm?[] BoatForms = new BoatForm?[Boats.All.Length];

    /// <summary>Die ganze Form eines Boots mit allen Bauschritten; einmal gebaut und geteilt.</summary>
    public static BoatForm Boat(BoatKind kind)
    {
        lock (Lock) return BoatForms[(int)kind] ??= BuildBoat(kind);
    }

    /// <summary>Wievielmal so weit wie die Hand die Mitte des Riemenblatts von der Dolle entfernt ist.</summary>
    public static float OarLever(BoatKind kind) => kind == BoatKind.Barge ? 2.5f : 3;

    /// <summary>Halbmesser der Schaufelräder und Oberkante der beiden Schornsteine am Dampfboot (Pixel).</summary>
    public const float PaddleWheelRadius = 11;
    public static readonly Vector3[] Funnels = [new(6, 47, 2), new(-6, 47, 2)];

    /// <summary>So weit fahren die Tragflügel mit Schrauben und Ruder beim Abheben nach unten aus (Pixel); wo die vorderen Stelzen stehen.</summary>
    public const float FoilDrop = 5;
    public static readonly Vector3 FoilStrut = new(6.7f, 0, -15.8f);

    /// <summary>Teile, die der Wind bewegt (<see cref="MarkSail"/>).</summary>
    public static bool IsCloth(BoatMover mover) => mover is BoatMover.Sail or BoatMover.Jib or BoatMover.Pennant;

    /// <summary>Richtung des Vorstags, um das sich die Fock dreht.</summary>
    public static Vector3 JibStay(BoatKind kind) => Vector3.Normalize(new Vector3(0, 1, Jib(kind).Rake));

    private static BoatForm BuildBoat(BoatKind kind)
    {
        var yard = new Shipyard(kind);
        switch (kind)
        {
            case BoatKind.Raft: BuildRaft(yard); break;
            case BoatKind.Barge: BuildBarge(yard); break;
            case BoatKind.SailBoat: BuildSailBoat(yard); break;
            case BoatKind.Trawler: BuildTrawler(yard); break;
            case BoatKind.Steamer: BuildSteamer(yard); break;
            case BoatKind.Electric: BuildElectric(yard); break;
            case BoatKind.Foil: BuildFoil(yard); break;
            case BoatKind.Rubber: BuildRubber(yard); break; // Content/Late
            case BoatKind.Hover: BuildHover(yard); break;
            default: BuildRowBoat(yard); break;
        }
        return yard.Launch();
    }

    /// <summary>
    /// Baut ein Boot aus Brettern, Balken und Seilen. <see cref="At"/> sagt, zu welchem Stück welchen Bauschritts das Folgende gehört,
    /// <see cref="On"/>, an welchem beweglichen Teil es hängt.
    /// </summary>
    private sealed class Shipyard(BoatKind kind)
    {
        private readonly List<BoatPiece> _pieces = [];
        private readonly Dictionary<BoatMover, Vector3> _pivots = [];
        private BoatMover _mover = BoatMover.Hull;
        private int _step = -1, _piece;
        private bool _free;

        public BoatDef Def { get; } = Boats.Get(kind);
        public (float Z, float W)[] Rim { get; set; } = [];
        public float Lid { get; set; }
        public int TightStep { get; set; }

        /// <summary>Was folgt, gehört zu Stück <paramref name="piece"/> (ab 0, bei Brettern zu Bund <paramref name="piece"/>, <see cref="BoatStep.Bundle"/>) des Bauschritts <paramref name="step"/>; −1: zum Kiel.</summary>
        public void At(int step, int piece = 0) => (_step, _piece, _free) = (step, step < 0 ? piece : piece * Def.Steps[step].Bundle, false);

        /// <summary>Was folgt, hängt an diesem Teil; seine Maße gelten vom Gelenk aus.</summary>
        public void On(BoatMover mover, Vector3 pivot = default) { _mover = mover; _pivots[mover] = pivot; }

        /// <summary>Was folgt, darf über den Stoßkörper hinausragen (bis zum nächsten <see cref="At"/>).</summary>
        public void Free(bool free = true) => _free = free;

        public void Add(ModelBox b) => _pieces.Add(new(_mover, _step, _piece, _free, b));

        /// <summary>Eine Stelle der Kachel für dieses Stück, damit nicht jedes Brett dieselbe Maserung zeigt.</summary>
        private float Shift() => (_pieces.Count * 7 % 16) / 16f;

        /// <summary>Gerader Quader; <paramref name="grain"/>: Achse der Maserung.</summary>
        public void Box(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1) =>
            Add(new(x0, y0, z0, x1, y1, z1, T(tile), T(end), TopTile: T(top), Grain: grain, Du: grain < 0 ? 0 : Shift(), Dv: grain < 0 ? 0 : Shift()));

        /// <summary>Dasselbe rechts und links; <paramref name="x0"/> und <paramref name="x1"/> auf der rechten Seite.</summary>
        public void Pair(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1)
        {
            Box(x0, y0, z0, x1, y1, z1, tile, end, top, grain);
            Box(-x1, y0, z0, -x0, y1, z1, tile, end, top, grain);
        }

        /// <summary>Balken, Stange oder Seil von <paramref name="a"/> nach <paramref name="b"/>, gemasert der Länge nach.</summary>
        public void Spar(Vector3 a, Vector3 b, float wide, float high, int tile, int end = -1, float roll = 0)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.01f) return;
            d /= len;
            float pitch = -MathF.Asin(System.Math.Clamp(d.Y, -1, 1)), yaw = MathF.Atan2(d.X, d.Z);
            Add(new(a.X - wide / 2, a.Y - high / 2, a.Z, a.X + wide / 2, a.Y + high / 2, a.Z + len, T(tile), T(end),
                RotX: Deg(pitch), RotY: Deg(yaw), Ox: a.X, Oy: a.Y, Oz: a.Z, Grain: 2, Du: Shift(), Dv: Shift()));
        }

        public void Spar(float ax, float ay, float az, float bx, float by, float bz, float size, int tile, int end = -1) =>
            Spar(new(ax, ay, az), new(bx, by, bz), size, size, tile, end);

        /// <summary>
        /// Rundholz mit abgetreppten Kanten längs einer Achse (0 X, 1 Y, 2 Z) von <paramref name="from"/> bis <paramref name="to"/>; <paramref name="p"/>
        /// und <paramref name="q"/> sind die Mitte in den beiden anderen Achsen. Die Schnittfläche liegt mit ihrer Mitte in der Mitte des Holzes.
        /// </summary>
        public void Round(int axis, float from, float to, float p, float q, float r, int tile, int end = -1)
        {
            foreach (var (w, h) in ((float, float)[])[(r, r * 0.45f), (r * 0.45f, r), (r * 0.77f, r * 0.77f)])
            {
                ModelBox b = axis switch
                {
                    0 => new(from, p - w, q - h, to, p + w, q + h, T(tile), T(end), Du: 0.5f - q / 16, Dv: p / 16 - 0.5f),
                    1 => new(p - w, from, q - h, p + w, to, q + h, T(tile), TopTile: T(end), Du: 0.5f - p / 16, Dv: 0.5f - q / 16),
                    _ => new(p - w, q - h, from, p + w, q + h, to, T(tile), T(end), Du: 0.5f - p / 16, Dv: q / 16 - 0.5f),
                };
                Add(b with { Grain = axis });
            }
        }

        /// <summary>
        /// Ein Plankengang entlang der Linie <paramref name="line"/> (von vorn nach hinten) auf einer Seite (+1 rechts): außen auf der Linie,
        /// <paramref name="thick"/> stark. <paramref name="boards"/>: Die Kachel zeigt Bretter mit Nieten, die unteren liegen auf der unteren Kante. <paramref name="joined"/>: Er
        /// schließt vorn an ein Stück an, das schon da ist.
        /// </summary>
        public void Strake(IReadOnlyList<(float Z, float W)> line, int side, float y0, float y1, float thick, int tile, bool boards = false, int end = -1, bool joined = false)
        {
            float dv = boards ? BoatTiles.BoardPixels / 16f * (1 + _pieces.Count % 4) - (1 - y0 / 16) : Shift(), du = Shift();
            var parts = new List<(float Z, float W, float Len, float Yaw)>();
            for (int i = 0; i + 1 < line.Count; i++)
            {
                float dz = line[i + 1].Z - line[i].Z, dw = line[i + 1].W - line[i].W, len = MathF.Sqrt(dz * dz + dw * dw);
                if (len >= 0.05f) parts.Add((line[i].Z, line[i].W, len, Deg(MathF.Atan2(dw, dz))));
            }
            // An den Stößen keine Stirnflächen: Die Stücke stecken ineinander, dort sähe man sonst dunkle Striche. Wo es fast gerade weitergeht, lägen die
            // Seiten dabei in derselben Ebene und flimmerten: dort reicht ein Hauch
            float Joint(int i) => MathF.Abs(parts[i].Yaw - parts[i + 1].Yaw) < StraightJoint ? JointTouch : JointOverlap;
            for (int i = 0; i < parts.Count; i++)
            {
                var (z, w, len, yaw) = parts[i];
                bool first = i == 0, last = i == parts.Count - 1;
                Add(new(side > 0 ? w - thick : -w, y0, first ? z : z - Joint(i - 1), side > 0 ? w : -w + thick, y1, z + len + (last ? 0 : Joint(i)), T(tile), T(end),
                    RotY: side * yaw, Ox: side * w, Oz: z, Hide: (first && !joined ? 0 : HideFront) | (last ? 0 : HideBack), Grain: 2, Du: du, Dv: dv));
            }
        }

        /// <summary>
        /// Boden aus Brettern längs, jedes so lang, wie die Linie dort Platz lässt. Von der Mitte nach außen; <paramref name="gap"/> bleibt frei.
        /// </summary>
        public void Boards(IReadOnlyList<(float Z, float W)> line, float y0, float y1, float width, int tile, int end = -1, float gap = 0, float from = float.MinValue, float to = float.MaxValue)
        {
            float widest = line.Max(s => s.W);
            int count = System.Math.Max(1, (int)MathF.Ceiling(widest * 2 / width - 0.2f));
            float x = -count * width / 2;
            for (int i = 0; i < count; i++, x += width)
            {
                float a = System.Math.Max(x, -widest) + gap / 2, b = System.Math.Min(x + width, widest) - gap / 2;
                if (b - a < 0.4f || Reach(line, System.Math.Max(MathF.Abs(a), MathF.Abs(b))) is not { } z) continue;
                float z0 = System.Math.Max(z.From, from), z1 = System.Math.Min(z.To, to);
                if (z1 - z0 > 0.5f) Box(a, y0, z0, b, y1, z1, tile, end, grain: 2);
            }
        }

        public BoatForm Launch()
        {
            // gegen Flimmern: gleich liegende Flächen innerhalb eines Teils trennen, einmal für das fertige Boot
            var done = new BoatPiece[_pieces.Count];
            for (int i = 0; i < done.Length; i++) done[i] = _pieces[i];
            foreach (var group in Enumerable.Range(0, done.Length).GroupBy(i => done[i].Mover))
            {
                int[] at = [.. group];
                var apart = Separate([.. at.Select(i => done[i].Box)]);
                for (int k = 0; k < at.Length; k++)
                {
                    // Verdeckte Stirnflächen (Stöße der Planken) nicht einrücken, sonst klafft dort ein Spalt
                    ModelBox was = done[at[k]].Box, now = apart[k];
                    if ((was.Hide & HideFront) != 0) now = now with { Z0 = was.Z0 };
                    if ((was.Hide & HideBack) != 0) now = now with { Z1 = was.Z1 };
                    done[at[k]] = done[at[k]] with { Box = now };
                }
            }
            return new BoatForm(kind, done, _pivots, Rim, Lid, TightStep);
        }

        private static int T(int k) => k < 0 ? -1 : k >= ForeignTile ? k - ForeignTile : BoatTiles.Of(k);
    }

    /// <summary>Kachel aus einer anderen Gruppe für <see cref="Shipyard"/> (Glas, Stein, Eisen).</summary>
    private const int ForeignTile = 1 << 20;

    private static int Foreign(int tile) => ForeignTile + tile;

    /// <summary><see cref="ModelBox.Hide"/>: Fläche nach −Z und nach +Z.</summary>
    private const int HideFront = 1 << 2, HideBack = 1 << 3;
    private const float JointOverlap = 0.12f, JointTouch = 0.0005f, StraightJoint = 1.2f; // Pixel, Pixel, Grad

    private static float Deg(float radians) => radians * (180 / MathF.PI);

    /// <summary>Halbe Breite einer Linie an der Stelle <paramref name="z"/>; 0 außerhalb.</summary>
    private static float WidthAt(IReadOnlyList<(float Z, float W)> line, float z)
    {
        for (int i = 0; i + 1 < line.Count; i++)
            if (z >= line[i].Z && z <= line[i + 1].Z)
                return line[i].W + (line[i + 1].W - line[i].W) * (z - line[i].Z) / System.Math.Max(line[i + 1].Z - line[i].Z, 1e-4f);
        return 0;
    }

    /// <summary>Von wo bis wo die Linie mindestens <paramref name="w"/> breit ist; null: nirgends.</summary>
    private static (float From, float To)? Reach(IReadOnlyList<(float Z, float W)> line, float w)
    {
        float from = float.MaxValue, to = float.MinValue;
        for (int i = 0; i + 1 < line.Count; i++)
        {
            var (z0, w0) = line[i];
            var (z1, w1) = line[i + 1];
            if (System.Math.Max(w0, w1) < w) continue;
            float cross = MathF.Abs(w1 - w0) < 1e-4f ? z0 : z0 + (z1 - z0) * (w - w0) / (w1 - w0);
            from = System.Math.Min(from, w0 >= w ? z0 : cross);
            to = System.Math.Max(to, w1 >= w ? z1 : cross);
        }
        return to > from ? (from, to) : null;
    }

    /// <summary>Linie zwischen einer unteren und einer oberen (<paramref name="t"/> 0 bis 1), um <paramref name="inset"/> nach innen.</summary>
    private static (float Z, float W)[] LineAt((float Z, float W)[] low, (float Z, float W)[] high, float t, float inset = 0)
    {
        var line = new (float Z, float W)[low.Length];
        for (int i = 0; i < line.Length; i++)
            line[i] = (low[i].Z + (high[i].Z - low[i].Z) * t, System.Math.Max(low[i].W + (high[i].W - low[i].W) * t - inset, 0.2f));
        return line;
    }
}
