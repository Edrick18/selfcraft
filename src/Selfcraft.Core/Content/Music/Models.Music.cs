using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.MusicTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Ein beweglicher Teil eines Stücks: Kästen um den Ursprung, und wo er sitzt (Pixel über dem ersten Feld, von vorn gesehen).</summary>
public readonly record struct MusicMove(Vector3 Pivot, IReadOnlyList<ModelBox> Boxes);

/// <summary>Maße eines Plattenspielers (Pixel): Mitte und Oberkante des Tellers, Drehpunkt des Tonarms, seine Länge bis zur Nadel, und wie er neben der Platte liegt (Rad).</summary>
public readonly record struct DeckShape(float X, float Top, float Z, Vector3 Pivot, float Arm, float Rest)
{
    /// <summary>Halbmesser der Platte, der ersten und der letzten Rille.</summary>
    public const float DiscR = 4.5f, First = 4.15f, Last = 1.75f;

    /// <summary>Winkel des Tonarms um die Hochachse (Rad); <paramref name="played"/> läuft von 0 bis 1, negativ liegt er neben der Platte.</summary>
    public float ArmTurn(double played)
    {
        if (played < 0) return Rest;
        float dx = X - Pivot.X, dz = Z - Pivot.Z, d = MathF.Sqrt(dx * dx + dz * dz), r = First + (Last - First) * (float)System.Math.Min(played, 1);
        return MathF.Atan2(dx, dz) + MathF.Acos(System.Math.Clamp((Arm * Arm + d * d - r * r) / (2 * Arm * d), -1, 1));
    }
}

/// <summary>
/// Instrumente, Plattenspieler und Glocken des Pakets Music. Gebaut wird von vorn gesehen: X nach rechts, Y nach oben, +Z zum Betrachter, 16 Pixel je Feld; das erste Feld ist
/// links unten. Was sich bewegt (Teller, Platte, Tonarm, Kurbel, Glocke), zeichnet das Spiel (MusicRenderer).
/// </summary>
public static partial class Models
{
    private static int MuOak => Ck(Clutter.TileOak);
    private static int MuDark => Ck(Clutter.TileDark);
    private static int MuBrass => Ck(Clutter.TileBrass);
    private static int MuRope => Ck(Clutter.TileRope);
    private static int Mu(int k) => T.Tile(k);

    private static readonly ConcurrentDictionary<(MusicPart Part, int Column, int Row), ModelBox[]> MusicFixed = new();
    private static readonly ConcurrentDictionary<MusicPart, ModelBox[]> MusicWholes = new();

    /// <summary>Der feste Teil eines Blocks des Pakets; null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? MusicBlock(ushort id)
    {
        if (!MusicIds.Is(id)) return null;
        var s = MusicIds.Of(id);
        return KTurn(s.Facing, MusicFixed.GetOrAdd((s.Kind.Part, s.Column, s.Row), k => [.. CellOf(k.Part, k.Column, k.Row)]));
    }

    private static ModelBox[] WholeOf(MusicPart part) => MusicWholes.GetOrAdd(part, static p => [.. p switch
    {
        MusicPart.Harp => [.. HarpShape().Select(b => Moved(b, new(HarpAside, 0, 0)))],
        MusicPart.BassDrum => BassDrumShape(),
        MusicPart.Piano => PianoShape(),
        MusicPart.Stool => StoolShape(),
        MusicPart.Gramophone => GramophoneShape(),
        MusicPart.RecordPlayer => RecordPlayerShape(),
        MusicPart.TowerBell => BellFrame(),
        MusicPart.BellRope => RopeShape(false),
        MusicPart.RopeEnd => RopeShape(true),
        _ => [.. StoolShape().Select(b => Moved(b, new(p == MusicPart.StoolToRight ? MusicRules.StoolAside : p == MusicPart.StoolToLeft ? -MusicRules.StoolAside : 0, 0, -MusicRules.StoolAhead)))],
    }]);

    /// <summary>Was vom ganzen Stück in dieses Feld gehört: lange Bretter werden an der Feldgrenze geteilt, damit jedes Feld sein eigenes Licht bekommt.</summary>
    private static IEnumerable<ModelBox> CellOf(MusicPart part, int column, int row)
    {
        var kind = MusicIds.Kinds[(int)part];
        if (kind.Cells == 1) return WholeOf(part);
        var cut = new List<ModelBox>();
        foreach (var b in WholeOf(part)) Cut(b, 0);
        return cut.Select(b => Moved(b, new(-16 * column, -16 * row, 0)));

        void Cut(ModelBox b, int axis)
        {
            bool straight = b.RotX == 0 && b.RotY == 0 && b.RotZ == 0 && b.Lean0 == 0 && b.Lean1 == 0 && b.Cut0 == 0 && b.Cut1 == 0;
            if (straight && axis == 0 && kind.Wide > 1 && b.X0 < 15.9f && b.X1 > 16.1f)
            {
                Cut(b with { X1 = 16, Hide = b.Hide | 32 }, 1);
                Cut(b with { X0 = 16, Hide = b.Hide | 16 }, 1);
                return;
            }
            float x = straight ? (b.X0 + b.X1) / 2 : b.Ox, y = straight ? (b.Y0 + b.Y1) / 2 : b.Oy;
            int c = System.Math.Clamp((int)(x / 16), 0, kind.Wide - 1), r = System.Math.Clamp((int)(y / 16), 0, kind.High - 1);
            if (c == column && r == row) cut.Add(b);
        }
    }

    private static ModelBox Moved(ModelBox b, Vector3 by) => b with
    {
        X0 = b.X0 + by.X, X1 = b.X1 + by.X, Ox = b.Ox + by.X, Y0 = b.Y0 + by.Y, Y1 = b.Y1 + by.Y, Oy = b.Oy + by.Y, Z0 = b.Z0 + by.Z, Z1 = b.Z1 + by.Z, Oz = b.Oz + by.Z,
    };

    /// <summary>Das ganze Stück als Gegenstand, samt allem, was sich in der Welt bewegt.</summary>
    private static List<ModelBox> MusicWhole(MusicPart part)
    {
        List<ModelBox> l = [.. WholeOf(part)];
        void Add(MusicMove m, float turn = 0) => l.AddRange(Laid(m.Boxes, new(m.Pivot, new(MathF.Cos(turn), 0, -MathF.Sin(turn)), Vector3.UnitY, new(MathF.Sin(turn), 0, MathF.Cos(turn)))));
        switch (part)
        {
            case MusicPart.Gramophone or MusicPart.RecordPlayer:
                bool old = part == MusicPart.Gramophone;
                Add(Platter(old));
                Add(ToneArm(old), DeckOf(old).ArmTurn(-1));
                if (old) Add(DeckCrank);
                break;
            case MusicPart.TowerBell: Add(SwingingBell); Add(Clapper); break;
        }
        return l;
    }

    // ---------------- Helfer ----------------

    /// <summary>Ebene Fläche aus Trapezen: halbe Breite und Höhe je Punkt der Linie. Sie schaut längs X der Lage, Y ist oben, die Breite läuft längs Z.</summary>
    private static void Sheet(List<ModelBox> l, TurnAxis at, ReadOnlySpan<(float R, float Y)> line, int tile)
    {
        var part = new List<ModelBox>();
        for (int i = 1; i < line.Length; i++)
        {
            var (a, b) = (line[i - 1], line[i]);
            if (b.Y - a.Y < 1e-3f) continue;
            float mid = (a.R + b.R) / 2, lean = (b.R - a.R) / (b.Y - a.Y);
            part.Add(new(-0.1f, a.Y, -mid, 0, b.Y, mid, tile, Lean0: -lean, Lean1: lean, Hide: OnlyRight));
        }
        l.AddRange(Laid(part, at));
    }

    /// <summary>Kugelige Kuppe oder Knopf.</summary>
    private static void Knob(List<ModelBox> l, Vector3 from, Vector3 axis, float r, float len, int tile, int n = 8) =>
        Lathe(l, TurnAxis.Along(from, axis), [(0, 0), (r * 0.7f, 0), (r, len * 0.35f), (r * 0.9f, len * 0.75f), (r * 0.45f, len), (0, len)], n, tile);

    // ---------------- Harfe ----------------

    private const int HarpStrings = 24;

    /// <summary>Lage des Schallkastens (von unten vorn hinauf zur Schulter des Spielers) und der Bogen des Halses, in der Ebene X = 8.</summary>
    /// <summary>So weit rechts der Mitte steht die Harfe (Pixel): Sie lehnt an der rechten Schulter, man sieht an ihr vorbei.</summary>
    public const float HarpAside = 3;

    private static readonly Vector3 HarpFoot = new(8, 2.1f, 4.6f), HarpShoulder = new(8, 22.6f, 14.2f);
    private static readonly Vector3[] HarpNeck = [new(8, 24, 14.6f), new(8, 23.6f, 12.6f), new(8, 23.1f, 10.6f), new(8, 23.5f, 8.6f), new(8, 25, 6.6f), new(8, 27.4f, 4.9f), new(8, 29.6f, 3.3f)];

    private static Vector3 AlongNeck(float t)
    {
        float at = t * (HarpNeck.Length - 1);
        int i = System.Math.Min((int)at, HarpNeck.Length - 2);
        return Vector3.Lerp(HarpNeck[i], HarpNeck[i + 1], at - i);
    }

    private static List<ModelBox> HarpShape()
    {
        var l = new List<ModelBox>();
        int wood = Mu(T.Walnut), dark = MuDark;
        // Fuß mit vier kurzen Stollen
        l.Add(Wb(5.3f, 0.7f, 1.2f, 10.7f, 2, 8.4f, wood, 0.2f));
        l.Add(Wb(4.9f, 0.5f, 0.8f, 11.1f, 0.95f, 8.8f, dark, 0.5f));
        foreach (float x in (float[])[5.1f, 9.9f]) foreach (float z in (float[])[1, 7.6f]) l.Add(new(x, 0, z, x + 1, 0.5f, z + 1, dark));
        // Schallkasten: gerundeter Rücken zum Spieler, Fichtendecke zu den Saiten
        var up = Vector3.Normalize(HarpShoulder - HarpFoot);
        float len = (HarpShoulder - HarpFoot).Length();
        var box = new TurnAxis(HarpFoot, Vector3.UnitX, up, Vector3.Cross(Vector3.UnitX, up));
        for (int k = 0; k < 7; k++) Lathe(l, box, [(3.3f, 0), (3.1f, len * 0.3f), (1.75f, len)], 12, _ => k % 2 == 0 ? wood : dark, 6 + k, 1);
        Lathe(l, box, [(0, 0), (3.3f, 0)], 12, dark);
        Lathe(l, box, [(1.75f, len), (0, len)], 12, dark);
        var face = new TurnAxis(HarpFoot, -box.Z, up, Vector3.UnitX);
        Sheet(l, face, [(3.4f, 0), (3.2f, len * 0.3f), (1.8f, len)], Mu(T.Spruce));
        var front = face with { O = face.O + face.X * 0.14f };
        Sheet(l, front, [(0.42f, 0.5f), (0.42f, len - 0.6f)], dark); // Saitenleiste
        foreach (float y in (float[])[4.4f, 8.2f, 12]) // Schalllöcher
            foreach (int s in (int[])[-1, 1])
                Lathe(l, TurnAxis.Along(front.O - face.X * 0.1f + up * y + Vector3.UnitX * s * (1.9f - y * 0.06f), face.X), [(0.55f, 0), (0.55f, 0.08f), (0, 0.08f)], 10, Mu(T.Ebony));
        // Säule: gedrechselt, mit Kapitell und Kugel
        Lathe(l, TurnAxis.At(8, 2, 3.1f), [(1.5f, 0), (1.5f, 0.7f), (1.1f, 1), (1.35f, 1.7f), (0.85f, 2.3f), (0.95f, 7), (1.05f, 14), (0.85f, 23), (1.3f, 23.8f), (1, 24.4f), (1.5f, 25.6f), (1.5f, 26.4f)], 12,
            i => i is 2 or 7 or 9 ? MuBrass : wood);
        Lathe(l, TurnAxis.At(8, 28.4f, 3.1f), [(1.5f, 0), (1, 0.5f), (1.2f, 1.2f), (0.9f, 2.1f), (0, 2.5f)], 12, i => i == 0 ? MuBrass : wood);
        // Hals
        Ribbon(l, HarpNeck, Vector3.UnitX, 1.7f, 2.3f, wood);
        Ribbon(l, [.. HarpNeck.Select(p => p + new Vector3(0, 1.25f, 0.25f))], Vector3.UnitX, 2.1f, 0.35f, dark);
        Knob(l, HarpNeck[0] + new Vector3(0, -0.6f, 0), new(0, 0.25f, 1), 1.25f, 1.9f, wood, 10);
        // Saiten, rot C und blau F, mit Wirbeln und Stegstiften
        for (int i = 0; i < HarpStrings; i++)
        {
            float t = (i + 0.5f) / HarpStrings;
            var foot = HarpFoot + up * (1.3f + t * (len - 2.6f)) + face.X * 0.3f;
            var head = AlongNeck(1 - t * 0.97f) + new Vector3(0.95f, -0.2f, 0);
            int step = i % 7, tile = Mu(step == 0 ? T.StringRed : step == 3 ? T.StringBlue : T.Gut);
            WRod(l, foot, head, 0.24f - 0.09f * t, tile);
            WRod(l, head + new Vector3(-0.15f, 0.15f, 0), head + new Vector3(0.6f, 0.15f, 0), 0.34f, MuBrass);
            WRod(l, head + new Vector3(-2.5f, 0.15f, 0), head + new Vector3(-1.8f, 0.15f, 0), 0.34f, MuBrass);
        }
        return l;
    }

    // ---------------- Basstrommel ----------------

    private static List<ModelBox> BassDrumShape()
    {
        var l = new List<ModelBox>();
        int wood = Mu(T.Walnut), dark = MuDark, n = 20;
        const float cy = 8.5f, back = 3.6f, deep = 8.6f, r = 6.7f;
        var at = TurnAxis.Along(new(8, cy, back), Vector3.UnitZ);
        for (int k = 0; k < n; k++) Lathe(l, at, [(r, 0.4f), (r, deep - 0.4f)], n, _ => k % 2 == 0 ? wood : MuOak, k, 1);
        foreach (float y in (float[])[0, deep - 1.3f]) Hoop(l, at, r - 0.1f, r + 0.65f, y, y + 1.3f, n, dark);
        foreach (float y in (float[])[1.3f, deep - 1.5f]) Lathe(l, at, [(r + 0.05f, y), (r + 0.14f, y), (r + 0.14f, y + 0.2f), (r + 0.05f, y + 0.2f)], n, MuBrass);
        // Felle, in der Mitte vom Schlägel blank
        Lathe(l, at, [(0, 0.25f), (r, 0.25f)], n, Mu(T.Skin));
        Lathe(l, at, [(r, deep - 0.25f), (0, deep - 0.25f)], n, Mu(T.Skin));
        // Spannleinen im Zickzack mit Lederschlaufen
        for (int k = 0; k < 10; k++)
        {
            float a = k * MathF.PI / 5 + 0.1f, b = a + MathF.PI / 10, rr = r + 0.45f;
            Vector3 P(float w, float z) => new(8 + MathF.Cos(w) * rr, cy + MathF.Sin(w) * rr, back + z);
            WRod(l, P(a, 1), P(b, deep - 1), 0.28f, MuRope);
            WRod(l, P(b, deep - 1), P(a + MathF.PI / 5, 1), 0.28f, MuRope);
            WRod(l, P(a + 0.06f, 2.2f), P(a + 0.05f, 3.6f), 0.75f, Ck(Clutter.TileLeather));
        }
        // Bock: zwei gekreuzte Beinpaare und eine Leiste
        foreach (float z in (float[])[4.7f, 10.9f]) // mit Abstand zu den Fellen
        {
            l.Add(Wt(Wb(1.2f, 1.7f, z - 0.5f, 9.6f, 2.9f, z + 0.5f, MuOak, z * 0.1f), rz: -27));
            l.Add(Wt(Wb(6.4f, 1.7f, z - 0.42f, 14.8f, 2.9f, z + 0.42f, MuOak, z * 0.2f), rz: 27));
            foreach (float x in (float[])[0.7f, 13.7f]) l.Add(Wb(x, 0, z - 0.8f, x + 1.6f, 0.9f, z + 0.8f, dark, x * 0.1f));
        }
        foreach (float x in (float[])[1.6f, 13.6f]) l.Add(Wb(x, 1, 4.6f, x + 0.8f, 1.8f, 11, dark, x * 0.07f));
        return l;
    }

    /// <summary>Schlägel der Basstrommel: der Griff im Ursprung, der Filzkopf nach +Y.</summary>
    public static readonly ModelBox[] DrumMallet = [.. MalletShape()];

    private static List<ModelBox> MalletShape()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        Lathe(l, at, [(0, -2), (0.42f, -2), (0.5f, -1.2f), (0.4f, 0), (0.32f, 5.4f)], 8, MuOak);
        Lathe(l, at, [(0.3f, 4.6f), (1, 4.8f), (1.35f, 5.6f), (1.35f, 6.6f), (0.95f, 7.3f), (0, 7.5f)], 10, Ck(Clutter.TileWhiteCloth));
        return l;
    }

    // ---------------- Klavier ----------------

    /// <summary>Oberkante der weißen Tasten und wo sie vorn enden (Pixel): Dort liegen die Hände.</summary>
    public const float PianoKeyTop = 11.45f, PianoKeyFront = 14.6f, PianoKeyBack = 9.9f;

    /// <summary>Die Klaviatur: 52 weiße Tasten zwischen den Backen.</summary>
    public const int WhiteKeys = 52;
    private const float KeysFrom = 3.4f, KeysTo = 28.6f;

    /// <summary>Mitte der Taste eines Tons (MIDI-Nummer) von links, in Pixeln über zwei Felder.</summary>
    public static float PianoKeyX(int note)
    {
        int step = (note % 12 + 12) % 12, white = (note / 12 - 1) * 7 + (step switch { 0 or 1 => 0, 2 or 3 => 1, 4 => 2, 5 or 6 => 3, 7 or 8 => 4, 9 or 10 => 5, _ => 6 }) - 5; // A0 (21) ist die erste
        float w = (KeysTo - KeysFrom) / WhiteKeys;
        return System.Math.Clamp(KeysFrom + (white + (Instruments.IsBlack(note) ? 1 : 0.5f)) * w, KeysFrom, KeysTo);
    }

    private static List<ModelBox> PianoShape()
    {
        var l = new List<ModelBox>();
        int body = Mu(T.Lacquer), inlay = Mu(T.Walnut), brass = MuBrass;
        // Korpus: Rückwand, Wangen, Deckel mit Kante
        l.Add(Wb(2, 1, 1, 30, 15.2f, 7.4f, body, 0.1f));
        foreach (float x in (float[])[1.2f, 29.2f]) l.Add(Wb(x, 0.9f, 0.9f, x + 1.6f, 15.2f, 8.2f, body, x * 0.05f));
        l.Add(Wb(0.9f, 15.2f, 0.6f, 31.1f, 15.6f, 8.9f, body, 0.3f));
        l.Add(Wb(0.6f, 15.6f, 0.4f, 31.4f, 16, 9.2f, body, 0.55f));
        // Füllungen oben, mit Rahmen und Leuchtern
        foreach (float x in (float[])[3.4f, 19.4f])
        {
            l.Add(Wb(x, 12.6f, 7.4f, x + 9.2f, 14.8f, 7.6f, inlay, x * 0.09f));
            foreach (float y in (float[])[12.4f, 14.7f]) l.Add(Wb(x - 0.2f, y, 7.4f, x + 9.4f, y + 0.25f, 7.75f, body, 0.2f));
            foreach (float e in (float[])[x - 0.25f, x + 9.2f]) l.Add(Wb(e, 12.4f, 7.4f, e + 0.25f, 14.95f, 7.75f, body, 0.2f));
            float cx = x + 4.6f;
            Knob(l, new(cx, 13.7f, 7.6f), Vector3.UnitZ, 0.5f, 0.5f, brass);
            Ribbon(l, [new(cx, 13.7f, 7.9f), new(cx, 13.1f, 8.7f), new(cx, 13.2f, 9.6f), new(cx, 13.7f, 9.9f)], Vector3.UnitX, 0.28f, 0.28f, brass);
            Lathe(l, TurnAxis.At(cx, 13.7f, 9.9f), [(0, 0), (0.7f, 0.15f), (0.75f, 0.3f), (0.35f, 0.3f), (0.35f, 0.8f)], 10, brass);
            Lathe(l, TurnAxis.At(cx, 14, 9.9f), [(0.28f, 0), (0.28f, 1.7f), (0, 1.75f)], 8, Ck(Clutter.TileCream));
        }
        // Notenpult mit zwei Blättern
        l.Add(Wb(12.9f, 12, 7.6f, 19.1f, 12.35f, 8.9f, body, 0.4f));
        foreach (float x in (float[])[13.1f, 16.1f])
            l.Add(new ModelBox(x, 12.35f, 8.35f, x + 2.85f, 14.95f, 8.45f, Mu(T.Sheet), RotX: -12, Ox: 16, Oy: 12.35f, Oz: 8.4f, Zoom: 0.5f));
        // Tastenbett, Backen, Klappe
        l.Add(Wb(1.4f, 9.2f, 7.4f, 30.6f, 10.5f, 15.3f, body, 0.25f));
        l.Add(Wb(KeysFrom - 0.1f, 10.5f, 7.4f, KeysTo + 0.1f, 11, 14.9f, MuDark, 0.1f));
        foreach (float x in (float[])[1.4f, KeysTo + 0.1f])
        {
            l.Add(Wb(x, 10.5f, 7.4f, x + 1.9f, 12.3f, 13.2f, body, x * 0.1f));
            l.Add(Wb(x, 10.5f, 13.2f, x + 1.9f, 11.7f, 15.2f, body, x * 0.12f));
        }
        l.Add(new ModelBox(KeysFrom - 0.1f, 11, 9.4f, KeysTo + 0.1f, 13.6f, 9.7f, body, RotX: 14, Ox: 16, Oy: 11, Oz: 9.5f, Grain: 0)); // aufgeklappt
        l.Add(new(KeysFrom, 11.2f, 9.72f, KeysTo, 11.5f, 9.9f, Mu(T.Felt)));
        float w = (KeysTo - KeysFrom) / WhiteKeys;
        for (int k = 0; k < WhiteKeys; k++)
        {
            float x = KeysFrom + k * w;
            l.Add(new(x + 0.03f, 11, PianoKeyBack, x + w - 0.03f, PianoKeyTop, PianoKeyFront, Mu(T.Ivory), Hide: 2 | 4, Du: k * 0.13f));
            if (k % 7 is 1 or 4 || k == WhiteKeys - 1) continue; // A ist die erste: nach H und E steht keine schwarze
            l.Add(new(x + w - 0.15f, PianoKeyTop, PianoKeyBack, x + w + 0.15f, PianoKeyTop + 0.42f, PianoKeyBack + 2.9f, Mu(T.Ebony), Du: k * 0.21f));
        }
        // Beine, Sockel, Pedale
        foreach (float x in (float[])[2.3f, 29.7f])
        {
            Lathe(l, TurnAxis.At(x, 0.9f, 14.1f), [(0.75f, 0), (0.55f, 0.6f), (0.85f, 1.5f), (0.55f, 2.4f), (0.7f, 4.4f), (0.95f, 6.4f), (0.6f, 7), (0.95f, 7.7f), (0.95f, 8.3f)], 10, body);
            l.Add(Wb(x - 0.9f, 0, 7.2f, x + 0.9f, 0.9f, 15, body, x * 0.03f));
        }
        l.Add(Wb(1.2f, 0, 0.9f, 30.8f, 1, 8, body, 0.7f));
        foreach (float x in (float[])[4.4f, 17]) l.Add(Wb(x, 2.6f, 7.4f, x + 10.6f, 8, 7.55f, inlay, x * 0.11f));
        foreach (float x in (float[])[14.3f, 16.7f])
        {
            l.Add(new(x, 0.85f, 8, x + 0.95f, 1.05f, 10.6f, brass));
            Lathe(l, TurnAxis.At(x + 0.47f, 0.68f, 10.6f), [(0, 0), (0.75f, 0), (0.75f, 0.34f), (0, 0.4f)], 10, brass);
        }
        return l;
    }

    private static List<ModelBox> StoolShape()
    {
        var l = new List<ModelBox>();
        int body = Mu(T.Lacquer);
        var at = TurnAxis.At(8, 0, 8);
        Lathe(l, at, [(0, 5.6f), (4.3f, 5.6f), (4.5f, 5.9f), (4.5f, 6.3f), (4.2f, 6.45f)], 16, body);
        Lathe(l, at, [(4.2f, 6.45f), (4.35f, 6.8f), (4, 7.25f), (2.6f, 7.4f), (0, 7.4f)], 16, Ck(Clutter.TileDarkLeather));
        for (int k = 0; k < 16; k++) // Ziernägel
        {
            var (s, c) = MathF.SinCos(k * MathF.PI / 8 + 0.2f);
            l.Add(new ModelBox(-0.13f, 6.5f, 4.3f, 0.13f, 6.76f, 4.5f, MuBrass, RotY: k * 22.5f) is var b ? Moved(b with { Ox = 0, Oz = 0 }, new(8, 0, 8)) : b);
        }
        Lathe(l, at, [(0.55f, 4.2f), (0.55f, 5.6f)], 10, MuBrass); // Spindel zum Höherdrehen
        Lathe(l, at, [(0, 1.2f), (0.7f, 1.3f), (1.2f, 1.9f), (1.35f, 2.6f), (0.8f, 3.2f), (1.15f, 3.9f), (1.25f, 4.4f), (0.5f, 4.5f)], 12, body);
        for (int k = 0; k < 3; k++)
        {
            var (s, c) = MathF.SinCos(k * 2 * MathF.PI / 3 + MathF.PI / 2);
            Vector3 P(float r, float y) => new(8 + c * r, y, 8 + s * r);
            Ribbon(l, [P(0.7f, 2.4f), P(2.1f, 2.5f), P(3.3f, 1.7f), P(4.1f, 0.7f), P(5.1f, 0.35f)], new(-s, 0, c), 0.95f, 0.75f, body);
            Lathe(l, TurnAxis.At(P(5.1f, 0).X, 0, P(5.1f, 0).Z), [(0, 0), (0.6f, 0), (0.75f, 0.35f), (0.45f, 0.75f), (0, 0.8f)], 8, body);
        }
        return l;
    }

    // ---------------- Plattenspieler ----------------

    private static readonly DeckShape OldDeck = new(7.3f, 6.35f, 8.6f, new(12.6f, 7.5f, 3.3f), 6.6f, 0.07f), NewDeck = new(6.4f, 6.2f, 7.8f, new(12.9f, 7, 3.9f), 7, -0.03f);

    public static DeckShape DeckOf(bool old) => old ? OldDeck : NewDeck;

    /// <summary>Die Platte um ihre Mitte, Unterseite bei 0: Rand, Rillen, Etikett und Loch.</summary>
    public static ModelBox[] DiscShape(ushort disc) => DiscShapes.GetOrAdd(disc, static id =>
    {
        var l = new List<ModelBox>();
        int shellac = Mu(T.Shellac), label = Mu(T.Label + (MusicIds.IsTuneDisc(id) ? id - MusicIds.DiscFirst : id == MusicIds.OwnDisc ? MusicIds.Tunes + 1 : MusicIds.Tunes));
        int face = id == MusicIds.BlankDisc ? Ck(Clutter.TileTerra) : shellac;
        var at = TurnAxis.At(0, 0, 0);
        Lathe(l, at, [(0, 0), (DeckShape.DiscR, 0), (DeckShape.DiscR, 0.26f), (4.25f, 0.24f)], 24, face);
        // Rillen: abwechselnd geneigte Ringe, sie fangen das Licht verschieden
        float r = 4.25f;
        for (int k = 0; k < 4; k++, r -= 0.62f) Lathe(l, at, [(r, 0.24f), (r - 0.5f, 0.2f), (r - 0.62f, 0.24f)], 24, face);
        Lathe(l, at, [(r, 0.24f), (r, 0.27f), (0.22f, 0.27f)], 24, label);
        Lathe(l, at, [(0.22f, 0.28f), (0, 0.28f)], 8, Mu(T.Ebony));
        foreach (int s in (int[])[-1, 1]) l.Add(new(-0.95f, 0.275f, s * 0.85f - 0.09f, 0.95f, 0.285f, s * 0.85f + 0.09f, Mu(T.Ebony))); // Schrift
        return [.. l];
    });

    private static readonly ConcurrentDictionary<ushort, ModelBox[]> DiscShapes = new();

    /// <summary>Teller mit Filz und Dorn; dreht sich um die Hochachse. Die Platte liegt auf y = 0.</summary>
    public static MusicMove Platter(bool old)
    {
        var d = DeckOf(old);
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        Lathe(l, at, [(0.6f, -0.9f), (0.6f, -0.55f), (4.5f, -0.55f), (4.7f, -0.4f), (4.7f, -0.14f), (4.5f, -0.05f)], 24, old ? MuBrass : StIron);
        Lathe(l, at, [(4.5f, -0.05f), (0, -0.05f)], 24, Mu(old ? T.Felt : T.Shellac));
        Lathe(l, at, [(0.16f, -0.05f), (0.16f, 0.45f), (0, 0.55f)], 8, MuBrass);
        return new(new(d.X, d.Top, d.Z), l);
    }

    /// <summary>Tonarm mit Schalldose oder Tonkopf; zeigt nach +Z, die Nadel berührt die Platte.</summary>
    public static MusicMove ToneArm(bool old)
    {
        var d = DeckOf(old);
        float down = d.Top + 0.3f - d.Pivot.Y;
        var l = new List<ModelBox>();
        if (old)
        {
            Lathe(l, TurnAxis.At(0, 0, 0), [(0, -0.5f), (0.85f, -0.5f), (0.85f, 0.5f), (0, 0.5f)], 10, MuBrass);
            Lathe(l, TurnAxis.Along(new(0, 0, 0.4f), new(0, 0.02f, 1)), [(0.62f, 0), (0.42f, 3), (0.36f, d.Arm - 1.2f), (0, d.Arm - 1.15f)], 10, MuBrass);
            Lathe(l, TurnAxis.Along(new(-0.45f, down + 1.2f, d.Arm - 0.55f), Vector3.UnitX), [(0, 0), (1, 0), (1.12f, 0.18f), (1.12f, 0.6f), (0.9f, 0.75f), (0, 0.7f)], 14, i => i is 0 or 4 ? Ck(Clutter.TileSilver) : MuBrass);
            WRod(l, new(0, down + 0.7f, d.Arm - 0.3f), new(0, down, d.Arm), 0.14f, StIron);
        }
        else
        {
            Lathe(l, TurnAxis.At(0, 0, 0), [(0, -0.45f), (0.9f, -0.45f), (0.9f, 0.3f), (0.6f, 0.45f), (0, 0.45f)], 12, StIron);
            WRod(l, new(0, 0.05f, -2), new(0, 0.05f, d.Arm - 1.6f), 0.36f, Ck(Clutter.TileSilver));
            Lathe(l, TurnAxis.Along(new(0, 0.05f, -2.3f), Vector3.UnitZ), [(0, 0), (0.6f, 0), (0.6f, 1.2f), (0, 1.2f)], 10, StIron);
            l.Add(new(-0.42f, down + 0.28f, d.Arm - 1.8f, 0.42f, 0.32f, d.Arm + 0.15f, Mu(T.Ebony)));
            l.Add(new(0.42f, down + 0.5f, d.Arm - 0.5f, 0.95f, down + 0.62f, d.Arm - 0.25f, Ck(Clutter.TileSilver)));
            WRod(l, new(0, down + 0.35f, d.Arm - 0.3f), new(0, down, d.Arm), 0.12f, Ck(Clutter.TileSilver));
        }
        return new(d.Pivot, l);
    }

    /// <summary>Die Kurbel des Grammophons; dreht sich um die Achse X.</summary>
    public static readonly MusicMove DeckCrank = new(new(14, 3.2f, 8.4f), [.. CrankShape()]);

    private static List<ModelBox> CrankShape()
    {
        var l = new List<ModelBox>();
        Lathe(l, AlongX(0, 0, 0), [(0.3f, -0.6f), (0.3f, 0.9f), (0, 0.9f)], 8, StIron);
        WRod(l, new(0.75f, 0.2f, 0), new(0.75f, -2.5f, 0), 0.42f, StIron);
        Lathe(l, AlongX(0.7f, -2.4f, 0), [(0, 0), (0.25f, 0), (0.45f, 0.3f), (0.5f, 1), (0.42f, 1.7f), (0, 1.8f)], 10, MuDark);
        return l;
    }

    private static List<ModelBox> GramophoneShape()
    {
        var l = new List<ModelBox>();
        int wood = Mu(T.Walnut), dark = MuDark;
        // Kasten mit Sockel, Gesims und Zierleisten
        l.Add(Wb(1.6f, 0, 2, 13.6f, 0.9f, 14.6f, dark, 0.2f));
        l.Add(Wb(2.2f, 0.9f, 2.6f, 13, 4.8f, 14, wood, 0.4f));
        l.Add(Wb(1.8f, 4.8f, 2.2f, 13.4f, 5.3f, 14.4f, dark, 0.6f));
        l.Add(Wb(2.1f, 5.3f, 2.5f, 13.1f, 5.5f, 14.1f, wood, 0.8f));
        foreach (float x in (float[])[2.1f, 12.4f]) Lathe(l, TurnAxis.At(x + 0.35f, 0.9f, 13.9f), [(0.5f, 0), (0.35f, 0.4f), (0.45f, 1.9f), (0.35f, 3.5f), (0.5f, 3.9f)], 8, dark);
        l.Add(Wb(4.2f, 1.7f, 14, 11, 4, 14.15f, dark, 0.3f));
        l.Add(Wb(4.5f, 2, 14.1f, 10.7f, 3.7f, 14.25f, wood, 0.9f));
        Lathe(l, TurnAxis.Along(new(7.6f, 2.85f, 14.2f), Vector3.UnitZ), [(0.75f, 0), (0.75f, 0.12f), (0, 0.15f)], 12, MuBrass); // Schild
        Lathe(l, AlongX(13, 3.2f, 8.4f), [(1, 0), (1, 0.25f), (0.4f, 0.35f)], 10, MuBrass); // Büchse der Kurbel
        Lathe(l, TurnAxis.At(3.4f, 5.5f, 13), [(0, 0), (0.5f, 0), (0.4f, 0.5f), (0, 0.55f)], 8, MuBrass); // Bremse
        // Stütze hinten rechts und der Trichter darauf
        Lathe(l, TurnAxis.At(OldDeck.Pivot.X, 5.5f, OldDeck.Pivot.Z), [(1.1f, 0), (1.1f, 0.3f), (0.65f, 0.6f), (0.65f, 1.5f)], 10, MuBrass);
        Ribbon(l, [new(13.1f, 2, 2.4f), new(13.1f, 5, 1.9f), new(12.6f, 7.5f, 1.5f), new(12.3f, 9.4f, 1.9f)], Vector3.UnitX, 0.7f, 0.4f, StIron);
        var bend = new Vector3[] { new(12.6f, 8, 3.3f), new(12.6f, 9.4f, 3.1f), new(12.1f, 10.7f, 3.1f), new(11.3f, 11.7f, 3.6f), new(10.4f, 12.5f, 4.5f) };
        float[] wide = [0.75f, 0.8f, 0.9f, 1.05f, 1.25f];
        for (int i = 1; i < bend.Length; i++)
            Lathe(l, TurnAxis.Along(bend[i - 1], bend[i] - bend[i - 1]), [(wide[i - 1], -0.12f), (wide[i], (bend[i] - bend[i - 1]).Length() + 0.12f)], 12, MuBrass);
        var way = Vector3.Normalize(new(-0.5f, 0.42f, 0.95f));
        HornShape(l, TurnAxis.Along(bend[^1], way), 1);
        return l;
    }

    /// <summary>Schalltrichter mit gewelltem Rand, innen dunkler lackiert; die enge Seite im Ursprung der Lage.</summary>
    private static void HornShape(List<ModelBox> l, TurnAxis at, float scale)
    {
        (float R, float Y)[] line = [(1.2f, 0), (1.45f, 1.2f), (1.9f, 2.6f), (2.6f, 4), (3.6f, 5.2f), (5, 6.1f), (5.9f, 6.35f)];
        var big = line.Select(p => (p.R * scale, p.Y * scale)).ToArray();
        const int n = 16;
        for (int k = 0; k < n; k++) Lathe(l, at, big, n, _ => k % 2 == 0 ? MuBrass : Ck(Clutter.TileGold), k, 1);
        Lathe(l, at, [.. big.Reverse().Select(p => (p.Item1 - 0.12f, p.Item2 + 0.06f))], n, MuBrass);
        var (r, y) = big[^1];
        Lathe(l, at, [(r - 0.15f, y - 0.1f), (r + 0.1f, y - 0.05f), (r + 0.15f, y + 0.12f), (r - 0.15f, y + 0.15f)], n, MuBrass);
        Lathe(l, at, [(1.3f * scale, 0.5f), (0, 0.45f)], n, Mu(T.Ebony)); // im Schlund ist es dunkel
        Lathe(l, at, [(1.4f * scale, 1), (1.62f * scale, 1), (1.66f * scale, 1.3f), (1.4f * scale, 1.35f)], n, Ck(Clutter.TileGold));
    }

    private static List<ModelBox> RecordPlayerShape()
    {
        var l = new List<ModelBox>();
        int wood = Mu(T.Walnut), dark = Mu(T.Ebony), metal = Ck(Clutter.TileSilver);
        foreach (float x in (float[])[2.2f, 12.8f]) foreach (float z in (float[])[2.8f, 12]) Lathe(l, TurnAxis.At(x + 0.5f, 0, z + 0.5f), [(0, 0), (0.55f, 0), (0.65f, 0.3f), (0.55f, 0.7f)], 8, dark);
        l.Add(Wb(1, 0.7f, 2, 15, 5.3f, 13.2f, wood, 0.15f));
        l.Add(new(1.3f, 5.3f, 2.3f, 14.7f, 5.5f, 12.9f, dark));
        // Front: Lautsprecherstoff im Rahmen, Skala, zwei Knöpfe, Lampe
        l.Add(Wb(1.6f, 1.2f, 13.2f, 10.4f, 4.9f, 13.4f, metal));
        l.Add(new(1.85f, 1.45f, 13.35f, 10.15f, 4.65f, 13.5f, Mu(T.Cloth)));
        l.Add(Wb(10.9f, 1.2f, 13.2f, 14.5f, 4.9f, 13.35f, Ck(Clutter.TileCream)));
        foreach (float x in (float[])[11.8f, 13.6f]) Lathe(l, TurnAxis.Along(new(x, 2.3f, 13.35f), Vector3.UnitZ), [(0.65f, 0), (0.6f, 0.5f), (0.45f, 0.6f), (0, 0.6f)], 12, i => i == 2 ? metal : dark);
        foreach (float x in (float[])[11.8f, 13.6f]) l.Add(new(x - 0.07f, 2.4f, 13.9f, x + 0.07f, 2.9f, 14.05f, Mu(T.Ivory)));
        for (int k = 0; k < 7; k++) l.Add(new(11.3f + k * 0.44f, 3.7f, 13.34f, 11.38f + k * 0.44f, k % 3 == 0 ? 4.4f : 4.1f, 13.45f, dark));
        // aufgeklappter Deckel mit Scharnieren
        var lid = new List<ModelBox> { Wb(1, 0, -0.9f, 15, 10.6f, 0, wood, 0.5f), new(1.4f, 0.4f, 0, 14.6f, 10.2f, 0.12f, Mu(T.Felt)) };
        foreach (float x in (float[])[1, 14.6f]) lid.Add(Wb(x, 0, 0, x + 0.4f, 10.6f, 1.4f, wood, x * 0.1f));
        lid.Add(Wb(1, 10.2f, 0, 15, 10.6f, 1.4f, wood, 0.9f));
        foreach (float x in (float[])[3.5f, 11.5f]) lid.Add(new(x, -0.3f, -0.2f, x + 1.1f, 0.5f, 0.2f, metal));
        float tilt = -14 * MathF.PI / 180;
        l.AddRange(Laid(lid, new(new(0, 5.4f, 2.5f), Vector3.UnitX, new(0, MathF.Cos(tilt), MathF.Sin(tilt)), new(0, -MathF.Sin(tilt), MathF.Cos(tilt)))));
        // Säule und Ablage des Tonarms
        Lathe(l, TurnAxis.At(NewDeck.Pivot.X, 5.5f, NewDeck.Pivot.Z), [(1.2f, 0), (1.2f, 0.35f), (0.75f, 0.5f), (0.75f, 1.1f)], 12, metal);
        l.Add(new(12.48f, 5.5f, 9.2f, 12.98f, 6.5f, 9.6f, dark));
        foreach (float x in (float[])[12.43f, 12.83f]) l.Add(new(x, 6.5f, 9.2f, x + 0.2f, 6.85f, 9.6f, dark));
        l.Add(new(11.9f, 5.5f, 11.3f, 14.1f, 5.65f, 12.3f, metal));
        Lathe(l, TurnAxis.At(12.6f, 5.65f, 11.8f), [(0.3f, 0), (0.25f, 0.35f), (0, 0.4f)], 8, Mu(T.Ebony));
        return l;
    }

    // ---------------- Turmglocke ----------------

    /// <summary>Achse der Glocke (Pixel über dem ersten Feld) und wo ihr Seil hängt.</summary>
    public const float BellAxle = 26.6f, RopeX = 14.9f, RopeZ = 13.4f;
    private const float BellX = 7;
    private const float BellWheelR = RopeZ - 8;

    private static readonly (float R, float Y)[] BellLine =
    [
        (0, -1.35f), (2.2f, -1.5f), (2.7f, -3.6f), (3.05f, -6.3f), (3.75f, -8.5f), (4.55f, -9.9f), (5.15f, -10.7f), (5.4f, -10.35f), (4.95f, -9.3f), (4.6f, -8.75f), (4.66f, -8.5f), (4.35f, -8.15f),
        (3.75f, -6.4f), (3.45f, -4.3f), (3.5f, -4.05f), (3.42f, -3.8f), (3.46f, -3.1f), (3.36f, -2.85f), (3.25f, -1.7f), (2.75f, -1), (1.5f, -0.72f), (0, -0.6f),
    ];

    /// <summary>Glocke um ihre Achse: Joch, Krone, Mantel und das Seilrad daneben. Dreht sich um X.</summary>
    public static MusicMove SwingingBell => new(new(BellX, BellAxle, 8), BellAndYoke.Value);

    private static readonly Lazy<ModelBox[]> BellAndYoke = new(() =>
    {
        var l = new List<ModelBox>();
        BronzeBell(l, TurnAxis.At(0, -1.9f, 0), 1);
        // Joch aus Eiche mit Eisenbändern, darin die Zapfen
        l.Add(Wb(-4.6f, -1.1f, -0.9f, 4.6f, 1.1f, 0.9f, MuDark, 0.3f));
        l.Add(Wb(-3.2f, 1.1f, -0.75f, 3.2f, 2, 0.75f, MuDark, 0.6f));
        foreach (float x in (float[])[-2, 1.4f]) l.Add(new(x, -1.9f, -1.05f, x + 0.6f, 2.15f, 1.05f, StIron));
        Lathe(l, AlongX(0, 0, 0), [(0, -6.1f), (0.5f, -6.1f), (0.5f, 8.6f), (0, 8.6f)], 10, StIron);
        // Seilrad außen
        float x0 = RopeX - BellX;
        Hoop(l, AlongX(x0 - 0.45f, 0, 0), BellWheelR - 0.7f, BellWheelR, 0, 0.9f, 20, MuOak);
        foreach (float x in (float[])[x0 - 0.55f, x0 + 0.35f]) Hoop(l, AlongX(x, 0, 0), BellWheelR - 0.5f, BellWheelR + 0.3f, 0, 0.2f, 20, MuDark);
        for (int k = 0; k < 4; k++) l.Add(new(x0 - 0.3f, -BellWheelR + 0.4f, -0.32f, x0 + 0.3f, BellWheelR - 0.4f, 0.32f, MuOak, RotX: k * 45 + 10, Ox: 0, Grain: 1));
        Lathe(l, AlongX(x0 - 0.7f, 0, 0), [(0, 0), (1, 0), (1, 1.4f), (0, 1.4f)], 10, StIron);
        return [.. l];
    });

    private static void BronzeBell(List<ModelBox> l, TurnAxis at, float scale)
    {
        int bronze = Mu(T.Bell);
        Lathe(l, at, [.. BellLine.Select(p => (p.R * scale, p.Y * scale))], 20, bronze);
        // Krone: Bügel über dem Mittelzapfen
        Lathe(l, at, [(0.7f * scale, -0.7f * scale), (0.6f * scale, 0.5f * scale), (0, 0.5f * scale)], 8, bronze);
        foreach (var side in (Vector3[])[at.X, at.Z])
            foreach (int s in (int[])[-1, 1])
                Ribbon(l, [at.O + side * s * 1.7f * scale - at.Y * 0.8f * scale, at.O + side * s * 1.5f * scale + at.Y * 0.1f * scale, at.O + side * s * 0.5f * scale + at.Y * 0.55f * scale],
                    side == at.X ? at.Z : at.X, 0.6f * scale, 0.5f * scale, bronze);
    }

    /// <summary>Der Klöppel; hängt unter der Achse und schwingt für sich.</summary>
    public static MusicMove Clapper => new(new(BellX, BellAxle, 8), ClapperShape.Value);

    private static readonly Lazy<ModelBox[]> ClapperShape = new(() =>
    {
        var l = new List<ModelBox>();
        WRod(l, new(0, -3.3f, 0), new(0, -11, 0), 0.5f, StIron);
        Lathe(l, TurnAxis.At(0, -12.7f, 0), [(0, 0), (0.5f, 0), (0.45f, 0.8f), (1.05f, 1.4f), (1.1f, 2), (0.4f, 2.8f)], 10, StIron);
        return [.. l];
    });

    /// <summary>Glockenstuhl aus Eichenbalken über zwei Felder.</summary>
    private static List<ModelBox> BellFrame()
    {
        var l = new List<ModelBox>();
        int oak = MuOak, dark = MuDark;
        foreach (float x in (float[])[0.3f, 12])
        {
            l.Add(Wb(x, 0, 0.4f, x + 1.7f, 1.8f, 15.6f, oak, x * 0.07f)); // Schwelle
            foreach (int s in (int[])[-1, 1])
            {
                // schräge Streben hinauf zum Lager
                var foot = new Vector3(x + 0.85f, 1.6f, 8 + s * 6.4f);
                var head = new Vector3(x + 0.85f, 25.6f, 8 + s * 1.4f);
                Ribbon(l, [foot, head], Vector3.UnitX, 1.5f, 1.7f, oak);
                Ribbon(l, [new(x + 0.85f, 10, 8 + s * 4.6f), new(x + 0.85f, 16.5f, 8 + s * 0.3f)], Vector3.UnitX, 1.1f, 1.1f, dark); // Kopfbänder
                l.Add(new(x - 0.15f, 1.9f, 8 + s * 6.3f - 0.9f, x + 1.85f, 2.5f, 8 + s * 6.3f + 0.9f, StIron));
            }
            l.Add(Wb(x + 0.1f, 9.3f, 3.1f, x + 1.6f, 10.7f, 12.9f, dark, x * 0.05f)); // Zange
            l.Add(Wb(x, 24.6f, 5.4f, x + 1.7f, 26, 10.6f, oak, x * 0.09f)); // Lagerholz
            l.Add(new(x + 0.2f, 26, 6.9f, x + 1.5f, 26.9f, 9.1f, MuBrass)); // Lagerschale
            l.Add(new(x + 0.2f, 26.9f, 7.1f, x + 1.5f, 27.4f, 8.9f, StIron));
            foreach (float z in (float[])[6.2f, 9.4f]) l.Add(new(x + 0.6f, 25.8f, z, x + 1.1f, 27.1f, z + 0.4f, StIron));
        }
        foreach (float z in (float[])[0.7f, 13.8f]) l.Add(Wb(2, 0.2f, z, 12, 1.6f, z + 1.5f, oak, z * 0.03f));
        // Seil vom Rad hinab und die Führung an der Schwelle
        WRod(l, new(RopeX, BellAxle, RopeZ), new(RopeX, 0, RopeZ), 0.5f, MuRope);
        l.Add(Wb(13.6f, 1, 12.3f, 16, 1.5f, 14.5f, dark, 0.4f));
        return l;
    }

    private static List<ModelBox> RopeShape(bool end)
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(RopeX, 0, RopeZ);
        if (!end)
        {
            Lathe(l, at, [(0.3f, 0), (0.3f, 16)], 6, MuRope);
            return l;
        }
        Lathe(l, at, [(0.3f, 11.5f), (0.3f, 16)], 6, MuRope);
        // der Griff aus bunter Wolle, unten die Schlaufe
        Lathe(l, at, [(0, 3.6f), (0.45f, 3.7f), (0.75f, 4.3f), (0.82f, 7), (0.78f, 9.8f), (0.55f, 11.2f), (0.3f, 11.6f)], 10, Mu(T.Sally));
        Ribbon(l, [new(RopeX, 3.8f, RopeZ), new(RopeX - 0.8f, 2.6f, RopeZ), new(RopeX - 0.6f, 1.5f, RopeZ), new(RopeX + 0.6f, 1.5f, RopeZ), new(RopeX + 0.8f, 2.6f, RopeZ), new(RopeX, 3.8f, RopeZ)], Vector3.UnitZ, 0.45f, 0.45f, MuRope);
        return l;
    }

    // ---------------- Instrumente für die Hand ----------------

    /// <summary>Laute, aufrecht: das untere Ende bei y = 0, die Decke schaut nach +Z, um die Achse X = Z = 0.</summary>
    public static readonly Lazy<ModelBox[]> LuteShape = new(() =>
    {
        var l = new List<ModelBox>();
        int walnut = Mu(T.Walnut), pale = Ck(Clutter.TilePale), ebony = Mu(T.Ebony);
        (float R, float Y)[] body = [(0, 0), (1.5f, 0.15f), (2.6f, 0.8f), (3.2f, 2), (3.3f, 3.2f), (2.95f, 4.6f), (2.1f, 6.1f), (1.25f, 7.3f), (0.72f, 8.1f)];
        // Schale aus Spänen, hell und dunkel
        var bowl = new TurnAxis(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX);
        for (int k = 0; k < 6; k++) Lathe(l, bowl, body, 12, _ => k % 2 == 0 ? walnut : pale, 3 + k, 1, 0.5f);
        var face = bowl with { O = new(0, 0, 0.12f) };
        Sheet(l, face, [.. body.Select(p => (p.R * 1.05f, p.Y))], Mu(T.Spruce));
        Sheet(l, bowl with { O = new(0, 0, 0.02f) }, [.. body.Select(p => (p.R * 1.09f, p.Y - 0.05f))], ebony); // Randspan
        // Schallloch mit Rosette
        var hole = TurnAxis.Along(new(0, 4.5f, 0.1f), Vector3.UnitZ);
        Lathe(l, hole, [(1.1f, 0.04f), (1.1f, 0.09f), (0.85f, 0.09f)], 14, walnut);
        Lathe(l, hole, [(0.85f, 0.06f), (0, 0.06f)], 14, ebony);
        for (int k = 0; k < 6; k++) l.Add(new(-0.8f, 4.44f, 0.15f, 0.8f, 4.56f, 0.2f, pale, RotZ: k * 30, Ox: 0, Oy: 4.5f, Oz: 0.15f));
        l.Add(Wb(-1.3f, 1.55f, 0.1f, 1.3f, 1.95f, 0.5f, ebony)); // Steg
        // Hals, Griffbrett, Bünde
        Lathe(l, bowl, [(0.6f, 7.6f), (0.5f, 13)], 8, _ => walnut, 2, 4, 0.5f);
        l.Add(Wb(-0.6f, 7, 0.05f, 0.6f, 13.1f, 0.3f, ebony, 0.2f));
        for (int k = 0; k < 9; k++)
        {
            float y = 1.75f + 11.3f * MathF.Pow(2, -(k + 1) / 8f);
            l.Add(new(-0.6f, y, 0.3f, 0.6f, y + 0.09f, 0.38f, MuBrass));
        }
        l.Add(new(-0.6f, 13, 0.1f, 0.6f, 13.2f, 0.45f, Mu(T.Ivory))); // Sattel
        // zurückgeknickter Wirbelkasten mit Wirbeln
        var bent = new TurnAxis(new(0, 13.1f, 0), Vector3.UnitX, Vector3.Normalize(new(0, 1, -0.55f)), Vector3.Normalize(new(0, 0.55f, 1)));
        var head = new List<ModelBox> { Wb(-0.65f, 0, -0.5f, 0.65f, 3, 0.15f, walnut, 0.4f), Wb(-0.5f, 3, -0.4f, 0.5f, 3.4f, 0.05f, ebony, 0.1f) };
        for (int k = 0; k < 4; k++)
        {
            int s = k % 2 == 0 ? 1 : -1;
            float y = 0.55f + k * 0.65f;
            head.Add(new(s > 0 ? 0.65f : -1.25f, y, -0.28f, s > 0 ? 1.25f : -0.65f, y + 0.18f, -0.1f, ebony));
            head.Add(new(s > 0 ? 1.2f : -1.7f, y - 0.2f, -0.26f, s > 0 ? 1.7f : -1.2f, y + 0.38f, -0.12f, ebony));
        }
        l.AddRange(Laid(head, bent));
        for (int k = 0; k < 4; k++)
        {
            float x = (k - 1.5f) * 0.28f;
            WRod(l, new(x * 1.35f, 1.8f, 0.55f), new(x, 13.15f, 0.5f), 0.09f, Mu(T.Gut));
            WRod(l, new(x, 13.15f, 0.5f), new(x, 14.6f, -0.45f), 0.09f, Mu(T.Gut));
        }
        return [.. l];
    });

    /// <summary>Blockflöte, aufrecht: das Mundstück oben bei y = 0, sie hängt nach unten, die Grifflöcher schauen nach +Z.</summary>
    public static readonly Lazy<ModelBox[]> RecorderShape = new(() =>
    {
        var l = new List<ModelBox>();
        int wood = Ck(Clutter.TilePale), dark = Mu(T.Ebony), walnut = Mu(T.Walnut);
        var at = TurnAxis.At(0, 0, 0);
        Lathe(l, at, [(0, -11.6f), (0.42f, -11.6f), (0.62f, -11.3f), (0.55f, -10.6f), (0.75f, -10.2f), (0.75f, -9.8f), (0.48f, -9.5f), (0.45f, -9.2f), (0.56f, -4.2f), (0.58f, -3.7f), (0.8f, -3.5f), (0.8f, -2.9f), (0.66f, -2.7f), (0.62f, -1.1f)], 10,
            i => i is 4 or 5 or 10 or 11 ? walnut : wood);
        // Schnabel: vorn flach abgeschrägt
        l.Add(new ModelBox(-0.5f, -1.2f, -0.55f, 0.5f, 0, 0.15f, wood, RotX: -9, Oy: -1.2f));
        l.Add(new(-0.4f, -0.05f, -0.35f, 0.4f, 0.02f, 0.05f, walnut));
        l.Add(new(-0.3f, -1.95f, 0.5f, 0.3f, -1.5f, 0.68f, dark)); // Aufschnitt
        l.Add(new ModelBox(-0.3f, -2.5f, 0.5f, 0.3f, -1.95f, 0.66f, walnut, RotX: -12, Oy: -2.5f, Oz: 0.66f));
        foreach (float y in (float[])[-4.5f, -5.2f, -5.9f, -6.9f, -7.6f, -8.3f, -9]) Lathe(l, TurnAxis.Along(new(0, y, 0.42f), Vector3.UnitZ), [(0.19f, 0), (0.19f, 0.15f), (0, 0.15f)], 8, dark);
        Lathe(l, TurnAxis.Along(new(0, -4.3f, -0.42f), -Vector3.UnitZ), [(0.19f, 0), (0.19f, 0.15f), (0, 0.15f)], 8, dark);
        return [.. l];
    });

    /// <summary>Okarina: der Bauch liegt längs X um den Ursprung, das Mundstück zeigt nach −Z zum Spieler, die Löcher nach oben.</summary>
    public static ModelBox[] OcarinaShape(bool raw) => (raw ? RawOcarinaShape : FiredOcarinaShape).Value;

    private static readonly Lazy<ModelBox[]> RawOcarinaShape = new(() => [.. ClayFlute(BlockRegistry.TileClay, Ck(Clutter.TileDamp))]), FiredOcarinaShape = new(() => [.. ClayFlute(Ck(Clutter.TileTerra), Mu(T.Ebony))]);

    private static List<ModelBox> ClayFlute(int clay, int hole)
    {
        var l = new List<ModelBox>();
        (float R, float Y)[] body = [(0, -4.6f), (0.7f, -4.35f), (1.35f, -3.5f), (1.9f, -2), (2.15f, -0.4f), (2.1f, 1), (1.75f, 2.4f), (1.1f, 3.7f), (0.5f, 4.4f), (0, 4.6f)];
        Lathe(l, AlongX(0, 0, 0), body, 14, clay);
        // Mundstück: ein flacher, sich verjüngender Schnabel
        foreach (float s in (float[])[0.86f, 1])
            Lathe(l, new(new(-0.9f, 0.25f, -1.5f), new(1, 0, 0), new(0, 0.12f, -1), new(0, 1, 0.12f)), [(0.95f * s, 0), (0.72f * s, 1.5f), (0.62f * s, 2.5f), (0, 2.55f)], s < 1 ? 8 : 4, clay);
        float R(float x)
        {
            for (int i = 1; i < body.Length; i++)
                if (x <= body[i].Y) return body[i - 1].R + (body[i].R - body[i - 1].R) * (x - body[i - 1].Y) / (body[i].Y - body[i - 1].Y);
            return 0;
        }
        foreach (var (x, lean, size) in ((float, float, float)[])[(-3, 0.5f, 0.24f), (-2.1f, 0.62f, 0.28f), (-1.1f, 0.7f, 0.3f), (-0.1f, 0.72f, 0.28f), (1, 0.55f, 0.3f), (1.9f, 0.4f, 0.28f), (2.7f, 0.25f, 0.25f), (3.4f, 0.05f, 0.2f)])
        {
            var outward = new Vector3(0, MathF.Cos(lean), MathF.Sin(lean));
            Lathe(l, TurnAxis.Along(new Vector3(x, 0, 0) + outward * (R(x) - 0.06f), outward), [(size, 0), (size, 0.1f), (0, 0.1f)], 8, hole);
        }
        l.Add(new(-1.2f, -0.3f - 2, -1.1f, -0.5f, -1.95f, -0.4f, hole)); // Aufschnitt unten
        // eingeritzte Ringe
        foreach (float y in (float[])[-2.6f, 2.15f]) Lathe(l, AlongX(0, 0, 0), [(R(y) + 0.02f, y), (R(y) + 0.06f, y + 0.12f), (R(y + 0.25f) + 0.02f, y + 0.25f)], 14, hole);
        return l;
    }

    /// <summary>Rahmentrommel um den Ursprung, das Fell schaut nach +Z.</summary>
    public static readonly Lazy<ModelBox[]> FrameDrumShape = new(() =>
    {
        var l = new List<ModelBox>();
        const int n = 24;
        const float r = 7.2f;
        var at = TurnAxis.Along(new(0, 0, -1.3f), Vector3.UnitZ);
        Lathe(l, at, [(r - 0.45f, 0), (r, 0), (r, 2.5f)], n, MuOak);
        Lathe(l, at, [(r - 0.45f, 2.4f), (r - 0.45f, 0)], n, Ck(Clutter.TilePale));
        Lathe(l, at, [(r + 0.06f, 1.5f), (r + 0.12f, 2.35f), (r - 0.2f, 2.62f), (0, 2.62f)], n, Mu(T.Skin));
        Lathe(l, at, [(0, 2.45f), (r - 0.4f, 2.45f)], n, Mu(T.Skin));
        for (int k = 0; k < 16; k++) // Nägel rundum
        {
            float a = k * MathF.PI / 8 + 0.1f;
            var outward = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
            Lathe(l, TurnAxis.Along(outward * (r + 0.02f) + new Vector3(0, 0, 0.35f), outward), [(0.2f, 0), (0.15f, 0.16f), (0, 0.18f)], 6, MuBrass);
        }
        // Kreuz aus Riemen hinten, dort greift die Hand
        foreach (int s in (int[])[-1, 1]) WRod(l, new(-s * 4.7f, -4.7f, -0.9f), new(s * 4.7f, 4.7f, -0.9f), 0.45f, Ck(Clutter.TileLeather));
        Hoop(l, TurnAxis.Along(new(0, 0, -1.2f), Vector3.UnitZ), 0.6f, 1, 0, 0.5f, 10, Ck(Clutter.TileLeather));
        // bemalter Ring auf dem Fell
        Lathe(l, at, [(5.7f, 2.65f), (5.3f, 2.65f)], n, Ck(Clutter.TileRed));
        return [.. l];
    });

    /// <summary>Handglocke: die Faust im Ursprung am Griff, die Glocke hängt nach unten.</summary>
    public static readonly Lazy<ModelBox[]> HandBellShape = new(() =>
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        Lathe(l, at, [(0, -2.2f), (0.6f, -2.1f), (0.45f, -1.5f), (0.62f, -0.5f), (0.5f, 0.6f), (0.35f, 1.1f), (0.7f, 1.7f), (0.6f, 2.3f), (0, 2.5f)], 10, MuDark);
        var bell = TurnAxis.At(0, -2, 0);
        (float R, float Y)[] line = [.. BellLine.Select(p => (p.R * 0.5f, p.Y * 0.45f))];
        Lathe(l, bell, line, 16, MuBrass);
        WRod(l, new(0, -2.8f, 0), new(0.3f, -6.2f, 0), 0.25f, StIron);
        Knob(l, new(0.3f, -6.9f, 0), Vector3.UnitY, 0.5f, 0.9f, StIron);
        return [.. l];
    });

    // ---------------- Gegenstände ----------------

    private static readonly ConcurrentDictionary<ushort, ModelBox[]> MusicForms = new();

    /// <summary>Form in Hand, Fach und am Boden.</summary>
    public static IReadOnlyList<ModelBox>? MusicItem(ushort id) => !MusicIds.Is(id) && !MusicIds.IsItem(id) ? null : MusicForms.GetOrAdd(id, static k => [.. FormOfMusic(k) ?? []]) is { Length: > 0 } form ? form : null;

    /// <summary>Eine um den Ursprung gebaute Form schräg gestellt, wie Werkzeuge im Fach liegen.</summary>
    private static IEnumerable<ModelBox> Aslant(IEnumerable<ModelBox> parts, float degrees, float nod = 0)
    {
        var (s, c) = MathF.SinCos(degrees * MathF.PI / 180);
        var (ns, nc) = MathF.SinCos(nod * MathF.PI / 180);
        Vector3 X = new(c, s, 0), up = new(-s, c, 0);
        return Laid(parts, new(Vector3.Zero, X, up * nc + Vector3.UnitZ * ns, Vector3.UnitZ * nc - up * ns));
    }

    private static List<ModelBox>? FormOfMusic(ushort id)
    {
        if (MusicIds.Is(id))
        {
            var part = MusicIds.Of(MusicIds.ItemOf(id)).Kind.Part;
            if (part is not (MusicPart.BellRope or MusicPart.RopeEnd)) return MfFit(MusicWhole(part), 15);
            var coil = new List<ModelBox>();
            for (int k = 0; k < 4; k++) Hoop(coil, TurnAxis.Along(new(k * 0.15f, k * 0.95f, k * -0.1f), new(0.05f * k, 1, 0.06f)), 3.9f - k * 0.15f, 4.9f - k * 0.15f, 0, 0.85f, 14, MuRope);
            Lathe(coil, AlongX(0, 4.6f, 1), [(0, -4), (0.6f, -3.9f), (0.9f, -3.2f), (1, 0), (0.9f, 3), (0.5f, 3.9f), (0, 4)], 10, Mu(T.Sally));
            return MfFit(coil, 11);
        }
        if (MusicIds.IsDisc(id)) return MfFit([.. Laid(DiscShape(id), TurnAxis.Along(new(0, 0, 0), new(0, 0.55f, 1)))], 11);
        switch (id)
        {
            case MusicIds.Ocarina or MusicIds.RawOcarina: return MfFit([.. Aslant(OcarinaShape(id == MusicIds.RawOcarina), 14, 32)], 11);
            case MusicIds.Recorder: return MfFit([.. Aslant(RecorderShape.Value, -45)], 14);
            case MusicIds.FrameDrum: return MfFit([.. Aslant(FrameDrumShape.Value, 0, 18)], 14);
            case MusicIds.Lute: return MfFit([.. Aslant(LuteShape.Value, -38)], 15.5f);
            case MusicIds.HandBell: return MfFit([.. Aslant(HandBellShape.Value, -18)], 12);
            case MusicIds.GutStrings or MusicIds.WireStrings:
            {
                var l = new List<ModelBox>();
                bool gut = id == MusicIds.GutStrings;
                int tile = Mu(gut ? T.Gut : T.Wire);
                for (int k = 0; k < 5; k++)
                    Hoop(l, TurnAxis.Along(new(0.2f * (k % 3) - 0.2f, 0.28f * k, 0.15f * (k % 2)), new(0.05f * (k % 3 - 1), 1, 0.07f * (k % 2))), 4.1f + 0.14f * (k % 3), 4.4f + 0.14f * (k % 3), 0, 0.26f, 18, tile);
                foreach (float a in (float[])[0.4f, 2.6f, 4.6f])
                {
                    var outward = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                    var m = outward * 4.3f + Vector3.UnitY * 0.7f;
                    Ribbon(l, [m - outward * 0.55f - Vector3.UnitY * 0.95f, m + outward * 0.55f - Vector3.UnitY * 0.95f, m + outward * 0.55f + Vector3.UnitY * 0.95f, m - outward * 0.55f + Vector3.UnitY * 0.95f, m - outward * 0.55f - Vector3.UnitY * 0.95f],
                        new(-outward.Z, 0, outward.X), 0.7f, 0.16f, Mu(gut ? T.Felt : T.Sheet));
                }
                return MfFit(l, 11);
            }
            case MusicIds.Keyboard:
            {
                var l = new List<ModelBox> { Wb(0, 0, 0, 14.4f, 1, 9, MuOak, 0.2f), Wb(0, 1, 8.4f, 14.4f, 1.6f, 9, MuDark, 0.4f) };
                for (int k = 0; k < 14; k++)
                {
                    float x = 0.2f + k;
                    l.Add(Wb(x + 0.06f, 1, 0.3f, x + 0.94f, 1.5f, 4, Ck(Clutter.TilePale), k * 0.17f));
                    l.Add(new(x + 0.03f, 1.2f, 4, x + 0.97f, 2, 9.4f, Mu(T.Ivory)));
                    if (k % 7 is not (2 or 6)) l.Add(new(x + 0.72f, 2, 4, x + 1.28f, 2.8f, 7.3f, Mu(T.Ebony)));
                    WRod(l, new(x + 0.5f, 1.4f, 0.6f), new(x + 0.5f, 3, 0.4f), 0.18f, MuBrass);
                }
                return MfFit(l, 15);
            }
            case MusicIds.Horn:
            {
                var l = new List<ModelBox>();
                HornShape(l, TurnAxis.Along(Vector3.Zero, new(0.45f, 0.8f, 0.5f)), 1);
                return MfFit(l, 14);
            }
            case MusicIds.SpringDrive:
            {
                var l = new List<ModelBox>();
                foreach (float y in (float[])[0, 5.2f]) l.Add(new(-4.5f, y, -3, 4.5f, y + 0.4f, 3, MuBrass));
                foreach (float x in (float[])[-4, 4]) foreach (float z in (float[])[-2.5f, 2.5f]) Lathe(l, TurnAxis.At(x, 0, z), [(0.35f, 0.4f), (0.35f, 5.2f)], 8, StIron);
                Drum(l, TurnAxis.At(-1.7f, 0, 0), 2.1f, 0.9f, 3.4f, 16, StIron, MuBrass);
                foreach (var (x, z, r, y, teeth) in ((float, float, float, float, int)[])[(-1.7f, 0, 2.3f, 3.7f, 20), (2.1f, 0.6f, 1.5f, 3.7f, 14), (2.1f, 0.6f, 2, 1.6f, 18), (3.2f, -1.7f, 0.7f, 1.6f, 8)])
                {
                    Lathe(l, TurnAxis.At(x, y, z), [(0, 0), (r - 0.25f, 0), (r - 0.25f, 0.5f), (0, 0.5f)], 16, MuBrass);
                    for (int k = 0; k < teeth; k++)
                    {
                        var (s, c) = MathF.SinCos(k * 2 * MathF.PI / teeth);
                        WRod(l, new(x + c * (r - 0.4f), y + 0.25f, z + s * (r - 0.4f)), new(x + c * r, y + 0.25f, z + s * r), 0.36f, MuBrass);
                    }
                }
                Lathe(l, TurnAxis.At(-1.7f, 0, 0), [(0.35f, 5.6f), (0.35f, 7.6f), (0, 7.6f)], 8, StIron);
                Lathe(l, TurnAxis.At(2.1f, 0, 0.6f), [(0.3f, 0.4f), (0.3f, 5.2f)], 8, StIron);
                return MfFit(l, 12);
            }
            case MusicIds.BellBody:
            {
                var l = new List<ModelBox>();
                BronzeBell(l, TurnAxis.At(0, 0, 0), 1);
                return MfFit(l, 14);
            }
        }
        return null;
    }
}
