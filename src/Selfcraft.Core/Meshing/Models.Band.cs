using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Förderband als Bahn, wie bei Create: Band und Bandrolle sind Stücke einer durchgehenden Schlaufe auf Wellenhöhe, ohne Gestell und ohne Beine. Der Riemen ist
/// dick (außen eine Lage Leder und Bohlen von 2,5 Pixel und 14 Pixel Breite, darunter eine Lage von 1 Pixel und 10 Pixel Breite), die obere Bahn trägt, die untere läuft
/// zurück; dazwischen ist die Schlaufe offen. Seine Form liefert <see cref="BandPath"/> (dieselbe Kurve, nach der Kollision, Gegenstände und Spieler gerechnet werden):
/// Der Riemen läuft in 5 Pixel Abstand um die Welle der Rollen, an einem Ende der Bahn in einem Halbkreis aus sechzehn Facetten, zwischen waagerechtem Stück und Schräge
/// in einem Bogen (oben um die Trommel) oder einer Ausrundung (im Tal), und seine Geraden berühren die Trommel von außen (tangential): keine Lücke, kein Überstand. Eine Rolle sieht deshalb je nach Nachbarn
/// verschieden aus (<see cref="BandContext"/>, Schlüssel ist die Maske von <see cref="BandPath.Mask"/>); ohne Nachbarn (als Gegenstand, im Symbol) läuft der Riemen ganz um sie.
/// Gezeichnet wird im lokalen Rahmen wie bei den anderen Maschinen: Pixel ab Blockmitte, +Z in Laufrichtung, +Y oben, X quer.
/// Helle Querleisten laufen als <see cref="DriveKind.Run"/> mit der Bahn auf jedem geraden Stück der oberen und unteren Bahn (oben vorwärts, unten zurück) und um jede Rundung
/// (Halbkreis am Ende der Bahn, Bogen oben um die Trommel, Ausrundung im Tal) als <see cref="DriveKind.Orbit"/> um den Mittelpunkt des Bogens, mit demselben Takt wie die geraden Stücke: auf jedem
/// Stück liegen sie an denselben Stellen, wie weit die Bahn auch gedreht ist, und gehen deshalb an den Nahtstellen (Tangentenpunkten) ohne Sprung ineinander über; die Leiste, die ein Stück
/// verlässt, ist im selben Augenblick die erste des nächsten. Die Rolle hat zwei Scheiben (Achtecke von 9,2 Pixel Durchmesser, vier Bohlen) neben dem Riemen, an jeder Seite eine
/// Lagerplatte am Block und eine Welle mit Eisenkragen in Höhe des Anschlusses.
/// </summary>
public static partial class Models
{
    /// <summary>Länge einer Querleiste in Laufrichtung, wie weit sie über den Riemen ragt und wie tief sie darin steckt (Pixel).</summary>
    private const float BandCleatLength = 1.1f, BandCleatRise = 0.8f, BandCleatSink = 0.25f;

    /// <summary>
    /// Wo die Leisten liegen: auf jedem geraden Stück an Stellen eines festen Gitters, das an der Zellgrenze (bei einer Schräge: an der halben Zelle entlang der Fläche) beginnt, um dieses Maß davor.
    /// So liegen Leisten in Nachbarzellen im selben Takt, und eine Leiste, die vorn über die Zellgrenze hinausragt, ist hinten im Nachbarn dieselbe (an der Naht sieht man keinen Sprung).
    /// </summary>
    private const float BandCleatLead = -0.55f;

    /// <summary>Wie weit eine Leiste in ihrer weitesten Stellung über das Ende des geraden Stücks hinausragen darf (Pixel).</summary>
    private const float BandCleatOverhang = 0.6f;

    /// <summary>
    /// Die Scheibe der Rolle: Abstand ihrer Innenseite von der Mitte, Dicke einer Bohle und der Versatz je Bohle (Pixel; die vier Bohlen eines Achtecks haben
    /// sonst alle dieselben Seitenflächen, und Flächen in einer Ebene flimmern), Halbmesser bis zu den Flächen des Achtecks (seine Ecken liegen dann bei 4,98,
    /// innerhalb des Riemens von 5), halbe Breite einer Bohle.
    /// </summary>
    private const float BandDiscFrom = 7.0f, BandDiscThick = 0.3f, BandDiscStep = 0.1f, BandDiscRadius = 4.6f, BandDiscHalf = BandDiscRadius * 0.41421356f;

    /// <summary>Die Lagerplatte an der Seite der Rolle: wo sie beginnt und endet (Pixel ab Blockmitte), ihre halbe Kantenlänge; der Kern der Welle geht in ihr in den Kragen über.</summary>
    private const float BandPlateFrom = 7.62f, BandPlateTo = 7.85f, BandPlateHalf = 3.1f;

    /// <summary>Wo im Wellenstummel der Kern endet und der Kragen beginnt (Pixel ab Blockmitte).</summary>
    private const float BandShaftFrom = 7.85f;

    /// <summary>
    /// Abstand der Leisten auf der Schräge entlang des Riemens (Pixel; <see cref="BandPath.SlopePitch"/>, etwas kürzer als <see cref="Belt.CleatPitch"/>). Auch auf der Schräge laufen die Leisten im
    /// Takt des Waagerechten (<see cref="Belt.CleatsPerTurn"/> Teilungen je Wellenumdrehung): so springen sie an jedem Wechsel (Gerade, Bogen, Gerade) im selben Augenblick von einem Stück ins nächste, und
    /// keine taucht auf oder verschwindet. Das macht sie auf der Schräge 5,7 % langsamer als den Riemen (18 · 3,77 statt 72 Pixel je Umdrehung).
    /// </summary>
    private static readonly float BandSlopePitch = (float)BandPath.SlopePitch;

    /// <summary>Winkel zwischen zwei Leisten auf einem Bogen (Grad): acht je Umlauf um die Trommel, auf einem halben Kreis vier; ihr Abstand liegt auf dem Riemen etwa bei der Teilung (3,9 Pixel gegen 4).</summary>
    private const float BandArcStep = 45f;

    /// <summary>Richtung der Welle der Rolle (Richtung im Netz, die Plusseite der Achse), quer zur Bahn.</summary>
    public static int BandShaftDir(ushort id) => PowerNet.AxisOf(BodyDir(id)) == 0 ? 4 : 0;

    /// <summary>Als Gegenstand (Hand, Inventar) zeigt eine Schräge das waagerechte Band: das gekippte Modell ragte weit über den Würfel hinaus.</summary>
    private static ushort BandItem(ushort id) => Belt.IsSlope(id) ? Facings.Make(Belt.KindOf(id)!.Belt, Facings.Of(id)) : id;

    // ---------------- Form nach den Nachbarn ----------------

    private static readonly Dictionary<long, IReadOnlyList<ModelBox>> BandShapes = new();
    private static readonly Dictionary<long, IReadOnlyList<DrivenPart>> BandRuns = new();

    private static long BandKey(ushort id, int mask) => ((long)id << 8) | (uint)mask;

    /// <summary>Hat dieser Block ein Modell, das von seinen Nachbarn abhängt (die Bandrolle: Ende der Bahn, Schräge, waagerecht)?</summary>
    public static bool HasBandContext(ushort id) => Belt.IsRoller(id);

    /// <summary>
    /// Das feste Modell der Rolle zu diesen Nachbarn (<paramref name="at"/> liest einen Block bei einem Versatz von der Rolle).
    /// </summary>
    public static IReadOnlyList<ModelBox> BandContext(ushort id, Func<int, int, int, ushort> at) => BandModel(id, BandPath.MaskAt(at, id));

    /// <summary>Das feste Modell (Riemen und Lagerplatten) eines Stücks der Bahn bei dieser Maske der Nachbarn (<see cref="BandPath.Mask"/>); Band und Schräge haben nur eine Form.</summary>
    public static IReadOnlyList<ModelBox> BandModel(ushort id, int mask)
    {
        if (!Belt.IsRoller(id)) mask = BandPath.FixedMask(id);
        long key = BandKey(id, mask);
        lock (Lock)
        {
            if (BandShapes.TryGetValue(key, out var cached)) return cached;
        }
        var built = Separate(BandShape(id, mask));
        lock (Lock) BandShapes[key] = built;
        return built;
    }

    /// <summary>Die Quader der festen Form dieses Stücks (noch nicht gegen Flimmern geprüft), schon in die Richtung des Blocks gelegt (Pixel 0 bis 16); null für alles, was keine Bahn ist.</summary>
    private static IReadOnlyList<ModelBox>? BandBlock(ushort id) => Belt.IsLane(id) ? BandShape(id, BandPath.FixedMask(id)) : null;

    private static List<ModelBox> BandShape(ushort id, int mask)
    {
        var kind = Belt.KindOf(id)!;
        int dir = BodyDir(id);
        int belt = PowerNet.AxisOf(dir) == 0 ? kind.TileBeltX : kind.TileBelt;      // die Maserung soll längs der Bahn laufen
        int slope = PowerNet.AxisOf(dir) == 0 ? kind.TileSlopeX : kind.TileSlope;
        var list = new List<ModelBox>();
        var (rear, front) = (BandPath.Rear(mask), BandPath.Front(mask));
        foreach (var path in new[] { BandPath.Top(rear, front, true), BandPath.Bottom(rear, front, true) })
            BandSlabs(list, path, kind, belt, slope);
        if (Belt.IsRoller(id))
            foreach (int side in new[] { 1, -1 })
                list.Add(new ModelBox(side > 0 ? BandPlateFrom : -BandPlateTo, -BandPlateHalf, -BandPlateHalf, side > 0 ? BandPlateTo : -BandPlateFrom, BandPlateHalf, BandPlateHalf,
                    BlockRegistry.TileTransCap, BlockRegistry.TileTransCap, TopTile: BlockRegistry.TileTransIron));
        return [.. list.Select(b => Lay(b, dir))];
    }

    /// <summary>
    /// Der Riemen entlang eines Linienzugs: je Stück eine äußere Lage (Leder an den Kanten, Bohlen oben, <see cref="BandPath.Thick"/> dick, 14 breit) und darunter eine innere (1 dick, 10 breit),
    /// um die Mitte des Stücks gedreht, so dass die Außenfläche genau auf dem Linienzug liegt. An einem Knick zur Seite der Außenfläche hin (im Tal, dort sind die Stücke Facetten der Ausrundung) werden die Lagen
    /// ein Stück über die Ecke hinaus verlängert, damit innen keine Lücke bleibt.
    /// </summary>
    private static void BandSlabs(List<ModelBox> list, IReadOnlyList<BandSeg> path, BeltKind kind, int belt, int slope)
    {
        for (int k = 0; k < path.Count; k++)
        {
            var seg = path[k];
            double len = seg.Length;
            if (len < 0.05) continue;
            double alpha = System.Math.Atan2(seg.H1 - seg.H0, seg.S1 - seg.S0);
            // links der Laufrichtung liegt außen; ein Knick nach links (die Außenseite liegt dann auf der Innenseite der Kurve) verlangt Verlängerung
            double e0 = k > 0 ? Turn(path[k - 1], seg) : 0, e1 = k + 1 < path.Count ? Turn(seg, path[k + 1]) : 0;
            float ms = (float)((seg.S0 + seg.S1) / 2), mh = (float)((seg.H0 + seg.H1) / 2), deg = (float)(-alpha * 180 / System.Math.PI);
            bool steep = !seg.Arc && System.Math.Abs(System.Math.Abs(alpha) - System.Math.PI / 4) < 0.02;
            int lid = steep ? slope : belt;
            foreach (var (from, thick, half, tile, top) in new[]
                     {
                         (0.0, BandPath.Thick, BandPath.HalfOuter, kind.TileEdge, lid),
                         (BandPath.Thick, BandPath.InnerThick, BandPath.HalfInner, kind.TileInner, kind.TileInner),
                     })
            {
                float a0 = (float)(len / 2 + (e0 > 0 ? (from + thick) * System.Math.Tan(e0 / 2) : 0)), a1 = (float)(len / 2 + (e1 > 0 ? (from + thick) * System.Math.Tan(e1 / 2) : 0));
                list.Add(new ModelBox((float)-half, mh - (float)(from + thick), ms - a0, (float)half, mh - (float)from, ms + a1, tile, TopTile: top, RotX: deg, Oy: mh, Oz: ms));
            }
        }
    }

    /// <summary>Knick (Bogenmaß) am Ende des Stücks <paramref name="a"/>, wo das Stück <paramref name="b"/> anschließt; positiv nach links (dort die Außenfläche innen).</summary>
    private static double Turn(BandSeg a, BandSeg b)
    {
        double d = System.Math.Atan2(b.H1 - b.H0, b.S1 - b.S0) - System.Math.Atan2(a.H1 - a.H0, a.S1 - a.S0);
        while (d > System.Math.PI) d -= 2 * System.Math.PI;
        while (d < -System.Math.PI) d += 2 * System.Math.PI;
        return d > 0.01 ? d : 0;
    }

    /// <summary>
    /// Wellenstummel der Rolle: ein Kern und ein kurzer Eisenkragen auf jeder Seite, bis an die Blockkante (vier Pixel dick, wie die Achse, die
    /// dort anschließt: <see cref="BlockRegistry.TileTransShaft"/> und die Eisenmuffe); der Kragen steckt in der Lagerplatte und ragt aus ihr heraus.
    /// </summary>
    private static IReadOnlyList<SpinPart>? BandSpin(ushort id)
    {
        if (!Belt.IsRoller(id)) return null;
        int shaft = BlockRegistry.TileTransShaft, cap = BlockRegistry.TileTransCap, up = BlockRegistry.TileTransShaftUp, iron = BlockRegistry.TileTransIron;
        ModelBox[] boxes =
        [
            new(-1.75f, -1.75f, (float)BandPath.HalfInner, 1.75f, 1.75f, BandShaftFrom, shaft, cap, TopTile: up),
            new(-2, -2, BandShaftFrom, 2, 2, 8, cap, iron, TopTile: iron),
            new(-1.75f, -1.75f, -BandShaftFrom, 1.75f, 1.75f, -(float)BandPath.HalfInner, shaft, cap, TopTile: up),
            new(-2, -2, -8, 2, 2, -BandShaftFrom, cap, iron, TopTile: iron),
        ];
        return [new SpinPart(boxes, BandShaftDir(id))];
    }

    // ---------------- Bewegte Teile ----------------

    /// <summary>Bewegte Teile (in Ruhe, bei der Form, die der Block allein hat): die Leisten auf den geraden Stücken und, bei der Rolle, ihre beiden Scheiben.</summary>
    private static IReadOnlyList<DrivenPart> BandDriven(ushort id) => BandDriven(id, BandPath.FixedMask(id));

    /// <summary>
    /// Wie <see cref="Driven(ushort)"/>, aber nach den Nachbarn einer Bandrolle (<see cref="BandPath.Mask"/>): welche Stücke des Riemens gerade sind, trägt Leisten.
    /// Für alles andere gleich <see cref="Driven(ushort)"/>.
    /// </summary>
    public static IReadOnlyList<DrivenPart> Driven(ushort id, int mask)
    {
        if (!Belt.IsRoller(id)) return Driven(id);
        long key = BandKey(id, mask);
        lock (Lock)
        {
            if (BandRuns.TryGetValue(key, out var cached)) return cached;
        }
        // gegen Flimmern auch gegen den festen und die drehenden Teile (in Ruhe)
        var seen = FacesIn(BandModel(id, mask), 4, -8);
        foreach (var s in Spinning(id)) seen.AddRange(FacesIn(s.Boxes, s.Dir, 0));
        IReadOnlyList<DrivenPart> built = [.. BandDriven(id, mask).Select(p => p with { Boxes = Separate(p.Boxes, p.Dir, 0, seen) })];
        lock (Lock) BandRuns[key] = built;
        return built;
    }

    private static IReadOnlyList<DrivenPart> BandDriven(ushort id, int mask)
    {
        var kind = Belt.KindOf(id)!;
        int dir = BodyDir(id);
        var (rear, front) = (BandPath.Rear(mask), BandPath.Front(mask));
        var parts = new List<DrivenPart>();
        BandCleats(parts, BandPath.Top(rear, front, true), kind, dir);
        BandCleats(parts, BandPath.Bottom(rear, front, true), kind, dir);
        BandArcCleats(parts, mask, kind, dir);
        if (Belt.IsRoller(id)) parts.Add(new DrivenPart(BandDiscs(kind), dir, DriveKind.Spin, (1, 0, 0), (0, 0, 0), Ratio: Belt.RollerRatio));
        return parts;
    }

    /// <summary>
    /// Die Leisten auf den Bögen (um die Trommel und in den Ausrundungen): je Bogen ein kreisendes Teil (<see cref="DriveKind.Orbit"/>) um den Mittelpunkt des Bogens, mit je einer Leiste alle
    /// <see cref="BandArcStep"/> Grad ab dem Anfang des Bogens; es dreht um genau diesen Winkel weiter, ehe es zurückspringt (dann ist das Muster dasselbe). Am Anfang und am Ende jedes Bogens liegt
    /// beim Sprung eine Leiste genau auf dem Berührpunkt zur Geraden, an der Stelle des Gitters der Leisten (<see cref="BandPath.FilletRadius"/> sorgt dafür, dass das auch in der Ausrundung stimmt):
    /// die Leiste, die dort von der Geraden kommt, verschwindet im selben Augenblick, in dem das Teil dahinter sie fortsetzt. Der Takt (Teilungen je Wellenumdrehung) ist der der angrenzenden
    /// Geraden (<see cref="Belt.CleatsPerTurn"/>). Leisten gibt es nur auf dem Bogen selbst (höchstens eine halbe Leiste darüber hinaus), nie frei im Raum.
    /// </summary>
    private static void BandArcCleats(List<DrivenPart> parts, int mask, BeltKind kind, int dir)
    {
        foreach (var arc in BandPath.Arcs(mask))
        {
            int slots = (int)System.Math.Round(System.Math.Abs(arc.Sweep) / BandArcStep);
            if (slots == 0) continue;
            bool ccw = arc.Sweep > 0;
            float cy = (float)arc.Ch, cz = (float)arc.Cs, r = (float)arc.Radius, step = (float)(System.Math.Abs(arc.Sweep) / slots);
            var boxes = new List<ModelBox>(slots);
            for (int k = 0; k < slots; k++)
            {
                // gebaut oben am Kreis (um die Trommel, im Uhrzeigersinn) oder unten (Ausrundung: die Außenseite des Riemens zeigt zur Mitte), dann um die Mitte auf ihren Platz gedreht
                float turn = ccw ? -(float)(arc.From + k * step + 90) : (float)(90 - arc.From + k * step);
                float y0 = ccw ? cy - r - BandCleatSink : cy + r - BandCleatSink, y1 = ccw ? cy - r + BandCleatRise : cy + r + BandCleatRise;
                boxes.Add(new ModelBox((float)-BandPath.HalfOuter + 0.5f, y0, cz - BandCleatLength / 2, (float)BandPath.HalfOuter - 0.5f, y1, cz + BandCleatLength / 2,
                    kind.TileCleat, TopTile: kind.TileCleat, RotX: turn, Oy: cy, Oz: cz));
            }
            parts.Add(new DrivenPart(boxes, dir, DriveKind.Orbit, (ccw ? -1 : 1, 0, 0), (0, cy, cz), Amount: step, Ratio: Belt.CleatsPerTurn));
        }
    }

    /// <summary>
    /// Die Leisten auf den geraden Stücken eines Linienzugs: je Stück ein laufendes Teil, das seine Leisten an den Stellen des Gitters (<see cref="BandCleatLead"/>) trägt – waagerecht mit
    /// <see cref="Belt.CleatPitch"/> Abstand, auf der Schräge mit <see cref="BandSlopePitch"/> – und sie um eine Teilung verschiebt, ehe sie zurückspringen. Es kommen nur die Leisten
    /// auf das Stück, die in der weitesten Stellung noch höchstens <see cref="BandCleatOverhang"/> über sein Ende ragen; bei Rundungen gibt es keine (dort läuft der Riemen um die Trommel).
    /// </summary>
    private static void BandCleats(List<DrivenPart> parts, IReadOnlyList<BandSeg> path, BeltKind kind, int dir)
    {
        foreach (var seg in path)
        {
            if (seg.Arc) continue;
            double len = seg.Length, alpha = System.Math.Atan2(seg.H1 - seg.H0, seg.S1 - seg.S0), sa = System.Math.Sin(alpha), ca = System.Math.Cos(alpha);
            bool steep = System.Math.Abs(System.Math.Abs(sa) - System.Math.Sqrt(0.5)) < 0.02 && System.Math.Abs(System.Math.Abs(ca) - System.Math.Sqrt(0.5)) < 0.02;
            float pitch = steep ? BandSlopePitch : Belt.CleatPitch, ratio = Belt.CleatsPerTurn;
            // Weg entlang der Geraden ab ihrem Fußpunkt (dem Punkt der Geraden, der der Wellenmitte am nächsten liegt): dort beginnt das Gitter eine halbe Zelle (entlang der Geraden) davor
            double fs = -BandPath.R * sa, fh = BandPath.R * ca;
            double t0 = (seg.S0 - fs) * ca + (seg.H0 - fh) * sa, t1 = (seg.S1 - fs) * ca + (seg.H1 - fh) * sa;
            double grid = -BandPath.Half / System.Math.Abs(ca) + BandCleatLead;
            int first = (int)System.Math.Ceiling((t0 - BandCleatOverhang - grid) / pitch - 1e-6);
            int last = (int)System.Math.Floor((t1 + BandCleatOverhang - BandCleatLength - pitch - grid) / pitch + 1e-6);
            if (last < first) continue;
            // Läuft das Stück rückwärts (die Rücklaufbahn), ist die Leiste um 180° gespiegelt statt gedreht: so liegt sie im Rahmen des Blocks dort, wo man sie sieht (und läuft mit ihrer Achse)
            bool flip = ca < -1e-9;
            double beta = flip ? alpha - System.Math.PI * System.Math.Sign(alpha) : alpha;
            float ms = (float)((seg.S0 + seg.S1) / 2), mh = (float)((seg.H0 + seg.H1) / 2), deg = (float)(-beta * 180 / System.Math.PI), tm = (float)((t0 + t1) / 2);
            var boxes = new List<ModelBox>(last - first + 1);
            for (int j = first; j <= last; j++)
            {
                float z = ms + (float)(grid + j * pitch) - tm;
                if (flip) z = 2 * ms - z - BandCleatLength;
                boxes.Add(new ModelBox((float)-BandPath.HalfOuter + 0.5f, flip ? mh - BandCleatRise : mh - BandCleatSink, z, (float)BandPath.HalfOuter - 0.5f, flip ? mh + BandCleatSink : mh + BandCleatRise, z + BandCleatLength,
                    kind.TileCleat, TopTile: kind.TileCleat, RotX: deg, Oy: mh, Oz: ms));
            }
            parts.Add(new DrivenPart(boxes, dir, DriveKind.Run, (0, System.Math.Abs(sa) < 1e-9 ? 0 : (float)sa, System.Math.Abs(ca) < 1e-9 ? 0 : (float)ca), (0, 0, 0), Amount: pitch, Ratio: ratio));
        }
    }

    /// <summary>
    /// Die beiden Scheiben der Rolle: je ein Achteck von 9,2 Pixel Durchmesser aus vier Bohlen, um je 45° versetzt (die Mitte jeder Bohle zeigt
    /// den Streifen der Kachel, die vier zusammen eine Scheibe aus Blech mit Eisenreif und Nabe), die Flächen am Rand eisern. Sie drehen
    /// sich um die X-Achse durch die Mitte des Blocks und so schnell, dass ihr Rand mit dem Riemen läuft (<see cref="Belt.RollerRadius"/>).
    /// </summary>
    private static ModelBox[] BandDiscs(BeltKind kind)
    {
        var list = new List<ModelBox>();
        foreach (int side in new[] { 1, -1 })
            for (int k = 0; k < 4; k++)
            {
                // jede Bohle um ein Stück weiter außen: so fallen die Seitenflächen der vier nicht zusammen (kein Flimmern in der Mitte)
                float inner = BandDiscFrom + BandDiscStep * k, outer = inner + BandDiscThick;
                float x0 = side > 0 ? inner : -outer, x1 = side > 0 ? outer : -inner;
                list.Add(new ModelBox(x0, -BandDiscRadius, -BandDiscHalf, x1, BandDiscRadius, BandDiscHalf, kind.TileHub, TopTile: kind.TileWrap, RotX: k * 45f));
            }
        return [.. list];
    }

    // ---------------- Symbole ----------------

    /// <summary>Die Quader, aus denen das Symbol der Rolle gezeichnet wird: die Schlaufe, die Scheiben und die Welle in Ruhe.</summary>
    internal static IReadOnlyList<ModelBox> BandIconShape(ushort block)
    {
        var all = new List<ModelBox>(BandModel(block, BandPath.Alone));
        foreach (var part in BandDriven(block, BandPath.Alone).Where(p => p.Kind is DriveKind.Spin or DriveKind.Orbit))
            all.AddRange(part.Boxes.Select(b => Lay(b, part.Dir)));
        if (BandSpin(block) is { } spin)
            foreach (var part in spin) all.AddRange(part.Boxes.Select(b => Lay(b, part.Dir)));
        return all;
    }

    /// <summary>
    /// Die Quader für das Symbol des Bandverbinders: zwei kleine Rollen (Achtecke aus Eisen mit Hirnholz im Reif an den Enden) mit einem Riemenstück
    /// darüber und darunter und drei hellen Leisten obenauf; in Ruhe, nicht für den Block (der Verbinder ist ein Gegenstand, kein Block).
    /// </summary>
    internal static IReadOnlyList<ModelBox> BandLinkShape()
    {
        var kind = BeltKind.Wood;
        var list = new List<ModelBox>();
        foreach (float z in new[] { -5.5f, 5.5f })
            for (int k = 0; k < 4; k++)
                list.Add(new ModelBox(-5.5f, -3.5f, z - 1.45f, 5.5f, 3.5f, z + 1.45f, BlockRegistry.TileTransIron, BlockRegistry.TileTransCap, TopTile: BlockRegistry.TileTransIron,
                    RotX: k * 45, Oz: z));
        list.Add(new ModelBox(-4.5f, 3.4f, -5.5f, 4.5f, 4.4f, 5.5f, kind.TileEdge, TopTile: kind.TileBelt));
        list.Add(new ModelBox(-4.5f, -4.4f, -5.5f, 4.5f, -3.4f, 5.5f, kind.TileEdge, TopTile: kind.TileBelt));
        foreach (float z in new[] { -3.5f, 0f, 3.5f })
            list.Add(new ModelBox(-4f, 4.4f, z - 0.5f, 4f, 4.9f, z + 0.5f, kind.TileCleat, TopTile: kind.TileCleat));
        return list;
    }
}
