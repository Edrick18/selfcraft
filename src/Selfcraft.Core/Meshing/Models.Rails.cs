using Selfcraft.Core.World;
using Kit = Selfcraft.Core.World.Rails; // „Rails“ heißt hier schon eine Hilfsmethode

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Industrie, Gruppe „Lorenbahn“ (<see cref="Rails"/>). Jede Form ist einmal in einer festen Lage gebaut und wird dann viertelweise gedreht: gerade
/// längs Z, Bogen von Norden nach Osten um die Blockecke (16, 0), Steigung nach Norden, Weiche mit der Spitze nach Süden und dem Abzweig nach Osten,
/// Prellbock von Süden her offen. Schienen, Schwellen und Schotter liegen überall auf denselben Höhen, so gehen Nachbarn ohne Lücke ineinander über.
/// </summary>
public static partial class Models
{
    /// <summary>Oberkante der Schienen und ihr Abstand von der Mitte, wie <see cref="Track"/> es rechnet (Pixel).</summary>
    private const float RailHigh = (float)(Track.RailTop * 16), RailOff = (float)(Track.Gauge * 16);

    private const float RailL = 8 - RailOff, RailR = 8 + RailOff;

    /// <summary>Oberkante des Schotters und seiner Schulter, Oberkante der Schwellen.</summary>
    private const float BedTop = 0.9f, BedLow = 0.5f, SleeperTop = 1.5f;

    /// <summary>Halbe Breite des Kopfs; daneben läuft innen der Spurkranz.</summary>
    private const float HeadHalf = 0.65f, FlangeWay = 1.15f;

    /// <summary>Schiene: Fuß, Steg und Kopf (von, bis, halbe Breite, verdeckte Seiten).</summary>
    private static readonly (float Y0, float Y1, float Half, int Hide)[] RailShape =
        [(SleeperTop, 1.85f, 1.1f, HideDown), (1.85f, 2.35f, 0.3f, HideUp | HideDown), (2.35f, RailHigh, HeadHalf, HideDown)];

    // Seiten in der Reihenfolge von Faces
    private const int HideUp = 1, HideDown = 2, HideNorth = 4, HideSouth = 8, HideWest = 16, HideEast = 32, HideEnds = HideNorth | HideSouth;

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? RailsBlock(ushort id)
    {
        var list = new List<ModelBox>();
        if (Kit.IsRail(id))
        {
            int n = id - Kit.Rail;
            if (n < 2) StraightTrack(list);
            else if (n < 6) SlopedTrack(list);
            else CurvedTrack(list);
            return Quarters(list, n < 2 ? n : n < 6 ? n - 2 : n - 6);
        }
        if (Kit.IsHalt(id))
        {
            HaltTrack(list);
            return Quarters(list, id - Kit.Halt);
        }
        if (Kit.IsBuffer(id))
        {
            BufferStop(list);
            return Quarters(list, id - Kit.Buffer + 2);
        }
        if (!Kit.IsSwitch(id)) return null;
        var (tip, branch, set) = Track.SwitchOf(id);
        SwitchTrack(list, set);
        return Quarters(branch == (tip + 3 & 3) ? list : AcrossX(list), tip + 2);
    }

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? RailsItem(ushort id) => WagonItem(id); // Fahrzeuge: Models.Wagons.cs

    // ---------------- Drehen und Spiegeln ----------------

    /// <summary>
    /// Das Modell um <paramref name="turns"/> Viertel im Uhrzeigersinn um die Blockmitte gedreht (Norden wird Osten). Gerade Kästen tauschen nur ihre
    /// Kanten, damit Schotter und Holz im Raster der Welt bleiben.
    /// </summary>
    private static List<ModelBox> Quarters(List<ModelBox> parts, int turns)
    {
        for (; (turns & 3) != 0; turns--)
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p is { RotX: 0, RotY: 0, RotZ: 0, Cut0: 0, Cut1: 0, Lean0: 0, Lean1: 0 })
                {
                    int hide = p.Hide & (HideUp | HideDown) | (p.Hide & HideNorth) << 3 | (p.Hide & HideEast) >> 2 | (p.Hide & HideSouth) << 1 | (p.Hide & HideWest) >> 2;
                    parts[i] = p with { X0 = 16 - p.Z1, X1 = 16 - p.Z0, Z0 = p.X0, Z1 = p.X1, Hide = hide, Grain = p.Grain < 0 ? -1 : p.Grain == 1 ? 1 : 2 - p.Grain };
                }
                else parts[i] = MovedTo(p, 16 - p.Oz, p.Ox) with { RotY = p.RotY - 90 };
            }
        return parts;
    }

    /// <summary>Derselbe Kasten mit dem Drehpunkt an einer anderen Stelle.</summary>
    private static ModelBox MovedTo(ModelBox p, float ox, float oz) =>
        p with { X0 = p.X0 + ox - p.Ox, X1 = p.X1 + ox - p.Ox, Z0 = p.Z0 + oz - p.Oz, Z1 = p.Z1 + oz - p.Oz, Ox = ox, Oz = oz };

    /// <summary>Um eine senkrechte Achse an dieser Stelle geschwenkt (Zunge der Weiche).</summary>
    private static ModelBox Swung(ModelBox p, float degrees, float x, float z)
    {
        var (s, c) = SinCos(degrees);
        float dx = p.Ox - x, dz = p.Oz - z;
        return MovedTo(p, x + dx * c + dz * s, z - dx * s + dz * c) with { RotY = p.RotY + degrees };
    }

    /// <summary>Links und rechts vertauscht: aus dem Abzweig nach rechts wird einer nach links.</summary>
    private static List<ModelBox> AcrossX(List<ModelBox> parts) => [.. parts.Select(p => p with
    {
        X0 = 16 - p.X1, X1 = 16 - p.X0, Ox = 16 - p.Ox, RotY = -p.RotY, RotZ = -p.RotZ, Cut0 = -p.Cut0, Cut1 = -p.Cut1,
        Hide = p.Hide & (HideUp | HideDown | HideEnds) | (p.Hide & HideWest) << 1 | (p.Hide & HideEast) >> 1,
    })];

    // ---------------- Teile ----------------

    /// <summary>Gerade Schiene längs Z.</summary>
    private static void StraightRail(List<ModelBox> to, float x, float z0, float z1, int hide = 0)
    {
        foreach (var (y0, y1, half, covered) in RailShape)
            to.Add(new ModelBox(x - half, y0, z0, x + half, y1, z1, Kit.Tile(Kit.TileRust), Kit.Tile(Kit.TileSpike), TopTile: y1 == RailHigh ? Kit.Tile(Kit.TileRunning) : -1,
                Hide: covered | hide, Grain: 2, Dv: x / 32));
    }

    /// <summary>
    /// Bogenstück um die Ecke (16, 0) zwischen zwei Halbmessern, von <paramref name="from"/> Grad (0: Nordseite, 90: Ostseite) an, aus geraden Stücken mit
    /// Gehrung. Der Schnitt an den Blockseiten passt genau an ein gerades Gleis.
    /// </summary>
    private static void Arc(List<ModelBox> to, float r0, float r1, float y0, float y1, float from, float until, int pieces, int tile, int top = -1, int end = -1, int hide = 0, int grain = 2)
    {
        float step = (until - from) / pieces;
        var (s, c) = SinCos(step / 2);
        float cut = s / c, middle = (r0 + r1) / 2;
        for (int i = 0; i < pieces; i++)
        {
            float half = middle * s, way = (from + (i + 0.5f) * step) * System.MathF.PI / 180 * middle / 16;
            to.Add(new ModelBox(16 - r1 * c, y0, -half, 16 - r0 * c, y1, half, tile, end, RotY: from + (i + 0.5f) * step, Ox: 16, Oz: 0, TopTile: top,
                Hide: hide | (i > 0 ? HideNorth : 0) | (i < pieces - 1 ? HideSouth : 0), Grain: grain, Du: grain == 2 ? way : 0, Dv: grain == 2 ? 0 : way, Cut0: cut, Cut1: -cut));
        }
    }

    private static void CurvedRail(List<ModelBox> to, float r, float from, float until, int pieces, int hide = 0)
    {
        foreach (var (y0, y1, half, covered) in RailShape)
            Arc(to, r - half, r + half, y0, y1, from, until, pieces, Kit.Tile(Kit.TileRust), y1 == RailHigh ? Kit.Tile(Kit.TileRunning) : -1, Kit.Tile(Kit.TileSpike), covered | hide);
    }

    /// <summary>Schwelle quer zu Z, nie ganz genau wie die nächste.</summary>
    private static void Sleeper(List<ModelBox> to, int k, float z, float x0 = 1.2f, float x1 = 14.8f, float wide = 2.1f)
    {
        float u = U(k, 0) - 0.5f, v = U(k, 1) - 0.5f;
        to.Add(new ModelBox(x0 + u * 0.4f, 0.2f, z - wide / 2, x1 + v * 0.4f, SleeperTop + u * 0.08f, z + wide / 2, Kit.Tile(Kit.TileSleeper), Kit.Tile(Kit.TileSleeperEnd),
            RotY: v * 2.4f, Ox: 8, Oz: z, Hide: HideDown, Grain: 0, Du: k * 0.37f, Dv: k * 0.29f));
    }

    /// <summary>Schwelle im Bogen, sie zeigt zur Ecke (16, 0).</summary>
    private static void SpokeSleeper(List<ModelBox> to, int k, float degrees, float r0, float r1, float wide)
    {
        float u = U(k, 2) - 0.5f;
        to.Add(new ModelBox(16 - r1 + u * 0.4f, 0.2f, -wide / 2, 16 - r0, SleeperTop - 0.02f * k, wide / 2, Kit.Tile(Kit.TileSleeper), Kit.Tile(Kit.TileSleeperEnd),
            RotY: degrees, Ox: 16, Oz: 0, Hide: HideDown, Grain: 0, Du: k * 0.37f, Dv: k * 0.29f));
    }

    private static float U(int k, int what) => (float)Gen.Hashing.Unit(9490, k, what, 1);

    /// <summary>Schienennägel zu beiden Seiten des Fußes; ihr Kopf greift darüber.</summary>
    private static void Spikes(List<ModelBox> to, float x, float z, float turn = 0, float ox = 0, float oz = 0)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float at = x + side * 1.25f;
            to.Add(new ModelBox(at - 0.3f, SleeperTop - 0.1f, z + side * 0.3f - 0.3f, at + 0.3f, 2.12f, z + side * 0.3f + 0.3f, Kit.Tile(Kit.TileSpike), RotY: turn, Ox: ox, Oz: oz, Hide: HideDown));
        }
    }

    /// <summary>Lose Steine am Rand des Schotters, damit er nicht wie mit dem Lineal endet: Ort, Größe, Drehung.</summary>
    private static void Stones(List<ModelBox> to, int seed, params ReadOnlySpan<(float X, float Z)> at)
    {
        for (int k = 0; k < at.Length; k++)
        {
            var (x, z) = at[k];
            float size = 0.45f + U(seed + k, 3) * 0.35f;
            to.Add(new ModelBox(x - size, 0, z - size * 0.8f, x + size, 0.5f + U(seed + k, 4) * 0.55f, z + size * 0.8f, Kit.Tile(Kit.TileBallast), RotY: 20 + U(seed + k, 5) * 50, Ox: x, Oz: z,
                Hide: HideDown, Du: U(seed + k, 6), Dv: U(seed + k, 7)));
        }
    }

    private static void StraightBed(List<ModelBox> to)
    {
        int tile = Kit.Tile(Kit.TileBallast);
        to.Add(new ModelBox(0.4f, 0, 0, 15.6f, BedLow, 16, tile, Hide: HideDown));
        to.Add(new ModelBox(1.7f, BedLow, 0, 14.3f, BedTop, 16, tile, Hide: HideDown));
    }

    // ---------------- Formen ----------------

    private static void StraightTrack(List<ModelBox> to, bool stones = true)
    {
        StraightBed(to);
        if (stones) Stones(to, 0, (1.0f, 3.9f), (0.7f, 8.2f), (1.1f, 12.3f), (15.1f, 1.9f), (14.9f, 7.6f), (15.3f, 11.9f));
        for (int k = 0; k < 4; k++)
        {
            float z = 2 + 4 * k;
            Sleeper(to, k, z);
            Spikes(to, RailL, z);
            Spikes(to, RailR, z);
        }
        StraightRail(to, RailL, 0, 16);
        StraightRail(to, RailR, 0, 16);
    }

    private static void CurvedTrack(List<ModelBox> to)
    {
        int tile = Kit.Tile(Kit.TileBallast);
        Arc(to, 0.4f, 15.6f, 0, BedLow, 0, 90, 6, tile, hide: HideDown, grain: -1);
        Arc(to, 1.7f, 14.3f, BedLow, BedTop, 0, 90, 6, tile, hide: HideDown, grain: -1);
        Stones(to, 20, (1.5f, 3.6f), (2.4f, 7.2f), (5.2f, 11.2f), (9.4f, 13.6f), (13.1f, 14.8f));
        // außen fünf Schwellen, innen ist nur für jede zweite Platz
        for (int k = 0; k < 5; k++)
        {
            float at = 9 + 18 * k;
            bool through = k % 2 == 0;
            SpokeSleeper(to, 4 + k, at, through ? 1.3f : 6.6f, 14.8f, through ? 1.9f : 2.1f);
            Spikes(to, RailL, 0, at, 16);
            if (through) Spikes(to, RailR, 0, at, 16);
        }
        CurvedRail(to, RailR, 0, 90, 8);
        CurvedRail(to, RailL, 0, 90, 4);
    }

    /// <summary>
    /// Steigung nach Norden: ein Rahmen, um 45° gekippt, um die Vorderkante am Boden. Höhen zählen wie beim flachen Gleis senkrecht über der Schräge, die Enden
    /// sind senkrecht geschnitten; so stoßen Schienen und Schotter unten wie oben bündig an.
    /// </summary>
    private static void SlopedTrack(List<ModelBox> to)
    {
        float along = 16 * System.MathF.Sqrt(2), down = System.MathF.Sqrt(0.5f);
        ModelBox Tilted(float x0, float x1, float v0, float v1, int tile, int end = -1, int top = -1, int hide = 0, int grain = -1, float dv = 0)
        {
            float t0 = v0 * down, t1 = v1 * down, middle = (t0 + t1) / 2;
            return new ModelBox(x0, t0, 16 - along - middle, x1, t1, 16 - middle, tile, end, RotX: 45, Ox: 8, Oz: 16, TopTile: top, Hide: hide, Grain: grain, Dv: dv, Lean0: -1, Lean1: -1);
        }
        // Damm: trocken gesetzte Steine zwischen Holzrahmen, darauf der Schotter. Die Teile berühren sich nur: Überdeckten sich ihre Enden an der Blockgrenze,
        // rückte Separate eines davon ein, und zwischen zwei Steigungen bliebe ein Spalt
        int beam = Kit.Tile(Kit.TileBeam), beamEnd = Kit.Tile(Kit.TileBeamEnd), ballast = Kit.Tile(Kit.TileBallast);
        to.Add(new ModelBox(1.6f, 0, 0, 14.4f, 16, 8, Kit.Tile(Kit.TileRubble), Hide: HideDown | HideSouth | HideUp, Lean1: -1));
        to.Add(Tilted(1.6f, 14.4f, 0, BedTop, ballast, hide: HideDown | HideWest | HideEast));
        foreach (float x in (float[])[0.2f, 14.4f])
        {
            to.Add(Tilted(x, x + 1.4f, -2, 1.2f, beam, beamEnd, grain: 2, dv: x / 20));
            foreach (var (z, wide) in ((float, float)[])[(0.4f, 1.7f), (6.2f, 1.5f)])
                to.Add(new ModelBox(x + 0.15f, 0, z, x + 1.25f, 14.9f - z - wide, z + wide, beam, beamEnd, Hide: HideDown | HideUp, Grain: 1, Du: z / 9, Dv: x / 13));
        }
        for (int k = 0; k < 5; k++)
        {
            float z = 16 - along * (k + 0.5f) / 5, u = U(k, 8) - 0.5f;
            to.Add(new ModelBox(1.7f, -0.3f, z - 1.1f, 14.3f, SleeperTop * down + u * 0.05f, z + 1.1f, Kit.Tile(Kit.TileSleeper), RotX: 45, Ox: 8, Oz: 16, Hide: HideDown | HideWest | HideEast, Grain: 0,
                Du: k * 0.37f, Dv: k * 0.29f));
            foreach (float x in (float[])[RailL, RailR])
                for (int side = -1; side <= 1; side += 2)
                    to.Add(new ModelBox(x + side * 1.25f - 0.3f, 0.9f, z + side * 0.3f - 0.3f, x + side * 1.25f + 0.3f, 1.52f, z + side * 0.3f + 0.3f, Kit.Tile(Kit.TileSpike), RotX: 45, Ox: 8, Oz: 16, Hide: HideDown));
        }
        foreach (float x in (float[])[RailL, RailR])
            foreach (var (y0, y1, half, covered) in RailShape)
                to.Add(Tilted(x - half, x + half, y0, y1, Kit.Tile(Kit.TileRust), Kit.Tile(Kit.TileSpike), y1 == RailHigh ? Kit.Tile(Kit.TileRunning) : -1, covered, 2, x / 32));
    }

    /// <summary>
    /// Weiche, Spitze im Süden, Abzweig nach Osten um die Ecke (16, 16). Außen laufen zwei Backenschienen durch, dazwischen liegen zwei Zungen: Steht sie
    /// gerade, liegt die rechte an, sonst die linke. Wo sich die Schienen kreuzen, lässt das Herzstück dem Spurkranz Platz, gegenüber führt je ein Radlenker.
    /// </summary>
    private static void SwitchTrack(List<ModelBox> to, bool set)
    {
        int ballast = Kit.Tile(Kit.TileBallast), rust = Kit.Tile(Kit.TileRust), running = Kit.Tile(Kit.TileRunning), iron = Kit.Tile(Kit.TileSpike), strap = Kit.Tile(Kit.TileStrap);
        StraightBed(to);
        to.Add(new ModelBox(15.6f, 0, 0.4f, 16, BedLow, 15.6f, ballast, Hide: HideDown | HideWest));
        to.Add(new ModelBox(14.3f, BedLow, 1.7f, 16, BedTop, 14.3f, ballast, Hide: HideDown | HideWest));
        Stones(to, 40, (1.0f, 2.3f), (0.8f, 7.6f), (14.9f, 0.8f), (15.2f, 15.1f));

        // Schwellen: links länger für Hebel und Laterne, rechts trägt eine quer liegende den Abzweig
        float[] rows = [13.4f, 9.8f, 5.8f, 2];
        for (int k = 0; k < rows.Length; k++) Sleeper(to, 10 + k, rows[k], k < 3 ? 0.1f : 1.2f, 13.8f);
        var branch = new List<ModelBox>();
        SpokeSleeper(branch, 1, 8, 1.6f, 14.8f, 1.9f);
        CurvedRail(branch, RailL, 0, 90, 4);

        // Backenschienen
        StraightRail(to, RailL, 0, 16);
        foreach (float z in rows) Spikes(to, RailL, z);

        // Kreuzung: wo die äußere Schiene des Abzweigs die gerade schneidet
        float inner = 16 - RailR, wayX = RailR - HeadHalf - FlangeWay;
        float Degrees(float x) => System.MathF.Acos((16 - x) / RailR) * 180 / System.MathF.PI;
        float Cross(float r) => 16 - System.MathF.Sqrt(r * r - inner * inner);
        const float heel = 30, heelZ = 16 - RailR / 2;
        var bend = new List<ModelBox>();
        CurvedRail(bend, RailR, heel, Degrees(wayX), 4);
        CurvedRail(bend, RailR, Degrees(RailR - HeadHalf), 90, 2);
        StraightRail(to, RailR, Cross(RailR - HeadHalf - FlangeWay), heelZ);
        StraightRail(to, RailR, 0, Cross(RailR - HeadHalf));
        float heart = Cross(RailR);
        to.Add(new ModelBox(RailR - 2.4f, SleeperTop - 0.05f, heart - 2.2f, RailR + 2.6f, 1.75f, heart + 2.4f, strap, Hide: HideDown));
        Spikes(to, RailR, rows[1] - 0.6f);
        Spikes(to, RailR, rows[3] - 1);
        Arc(bend, RailL + HeadHalf + 1.05f, RailL + HeadHalf + 1.6f, SleeperTop, 2.9f, 66, 88, 2, rust, running, iron, HideDown);
        to.Add(new ModelBox(RailL + HeadHalf + 1.05f, SleeperTop, 0.7f, RailL + HeadHalf + 1.6f, 2.9f, 6.4f, rust, iron, TopTile: running, Hide: HideDown, Grain: 2));

        // Zungen: an der Spitze dünn, damit sie sich an die Backenschiene schmiegen; am anderen Ende sind sie gelagert
        const float toe = 2.5f, thrown = 14, face = RailR - HeadHalf;
        var left = new List<ModelBox>();
        foreach (var (a, b, wide) in ((float, float, float)[])[(toe, 11, 0.18f), (11, 17, 0.45f), (17, 22.5f, 0.8f), (22.5f, heel, 1.3f)])
            Arc(left, face, face + wide, SleeperTop + 0.1f, 2.95f, a, b, 1, rust, running, iron, HideDown);
        // die Bögen sind um (16, 0) gebaut, hier geht es um die Ecke (16, 16): spiegeln
        foreach (var p in branch.Concat(bend).Concat(left.Select(p => set ? p : Swung(p, -thrown, 16 - RailR * System.MathF.Cos(heel * System.MathF.PI / 180), RailR / 2))))
            to.Add(AcrossZ(p));
        foreach (var (from, until, wide) in ((float, float, float)[])[(0.6f, 1.6f, 0.2f), (1.6f, 2.5f, 0.5f), (2.5f, 6.5f, 1.3f)])
        {
            var blade = new ModelBox(face, SleeperTop + 0.1f, 16 - until, face + wide, 2.95f, 16 - from, rust, iron, TopTile: running, Hide: HideDown, Grain: 2, Ox: RailR, Oz: heelZ);
            to.Add(set ? Swung(blade, -thrown, RailR, heelZ) : blade);
        }
        foreach (float z in (float[])[rows[0], rows[1] + 0.7f])
        {
            to.Add(new ModelBox(RailL - 0.4f, SleeperTop - 0.1f, z - 0.7f, RailL + 3.2f, SleeperTop + 0.1f, z + 0.7f, strap, Hide: HideDown));
            to.Add(new ModelBox(RailR - 2.4f, SleeperTop - 0.1f, z - 0.7f, RailR + 1.2f, SleeperTop + 0.1f, z + 0.7f, strap, Hide: HideDown));
        }

        // Stellstange unter den Schienen hindurch zum Hebel
        float push = set ? -0.5f : 0.5f;
        to.Add(new ModelBox(1.2f + push, 0.95f, 14.85f, RailR + push, 1.4f, 15.4f, strap, Hide: HideDown, Grain: 0));
        to.Add(new ModelBox(0.75f, 0.95f, 12, 1.25f, 1.42f, 15.4f, strap, Hide: HideDown, Grain: 2));

        // Hebel mit Gewicht: liegt nach Norden, wenn es geradeaus geht, sonst zur Spitze hin
        to.Add(new ModelBox(0.15f, SleeperTop - 0.05f, 9, 1.95f, 1.85f, 13.6f, strap, Hide: HideDown));
        foreach (float x in (float[])[0.3f, 1.4f]) to.Add(new ModelBox(x, 1.8f, 10.2f, x + 0.35f, 3.7f, 11.8f, strap, Hide: HideDown));
        float tilt = set ? 36 : -36;
        ModelBox Arm(float half, float y0, float y1, float deep, int tile) => new(1.02f - half, y0, 11 - deep, 1.02f + half, y1, 11 + deep, tile, RotX: tilt, Ox: 1.02f, Oy: 3, Oz: 11, Grain: 1);
        to.Add(Arm(0.26f, 2.4f, 10.4f, 0.32f, Kit.Tile(Kit.TileBright)));
        to.Add(Arm(0.85f, 6.2f, 7.5f, 1.15f, Kit.Tile(Kit.TileWeight)));
        to.Add(Arm(0.8f, 7.5f, 8.6f, 1.05f, Kit.Tile(Kit.TileWhite)));
        to.Add(Arm(0.36f, 10.2f, 11.1f, 0.42f, Kit.Tile(Kit.TileBright)));

        // Laterne: weiß zur Spitze, wenn es geradeaus geht, rot auf Abzweig
        int white = Kit.Tile(Kit.TileWhite), red = Kit.Tile(Kit.TileRed);
        to.Add(new ModelBox(0.7f, SleeperTop - 0.1f, 5.45f, 1.3f, 8, 6.05f, strap, Hide: HideDown | HideUp, Grain: 1));
        to.Add(new ModelBox(0.35f, SleeperTop - 0.1f, 5.1f, 1.65f, 1.9f, 6.4f, strap, Hide: HideDown));
        to.Add(new ModelBox(0.05f, 7.8f, 4.75f, 1.95f, 8.2f, 6.75f, strap));
        to.Add(new ModelBox(0.15f, 8.2f, 4.7f, 1.85f, 9.9f, 6.8f, set ? white : red, set ? red : white));
        to.Add(new ModelBox(0, 9.9f, 4.65f, 2, 10.3f, 6.85f, strap));
        to.Add(new ModelBox(0.5f, 10.3f, 5.2f, 1.5f, 10.9f, 6.3f, strap, Hide: HideDown));
    }

    /// <summary>Norden und Süden vertauscht: Der Bogen um (16, 0) wird einer um (16, 16).</summary>
    private static ModelBox AcrossZ(ModelBox p) => p with
    {
        Z0 = 16 - p.Z1, Z1 = 16 - p.Z0, Oz = 16 - p.Oz, RotX = -p.RotX, RotY = -p.RotY, Cut0 = -p.Cut1, Cut1 = -p.Cut0, Lean0 = -p.Lean1, Lean1 = -p.Lean0,
        Hide = p.Hide & (HideUp | HideDown | HideWest | HideEast) | (p.Hide & HideNorth) << 1 | (p.Hide & HideSouth) >> 1,
    };

    /// <summary>Haltegleis: Bohlen zwischen den Schienen, daneben ein Pfosten mit der Haltetafel.</summary>
    private static void HaltTrack(List<ModelBox> to)
    {
        StraightTrack(to);
        int plank = Kit.Tile(Kit.TilePlank), end = Kit.Tile(Kit.TileBeamEnd), strap = Kit.Tile(Kit.TileStrap);
        for (int k = 0; k < 3; k++)
        {
            float x = RailL + 1.9f + k * 2.1f;
            to.Add(new ModelBox(x, SleeperTop - 0.05f, 0, x + 2, 2.3f + U(k, 9) * 0.12f, 16, plank, end, Hide: HideDown, Grain: 2, Du: k * 0.31f, Dv: k * 0.22f));
        }
        to.Add(new ModelBox(0.55f, 0, 7.55f, 1.45f, 8.4f, 8.45f, Kit.Tile(Kit.TileBeam), Hide: HideDown, Grain: 1));
        to.Add(new ModelBox(0.35f, 0, 7.35f, 1.65f, 1.4f, 8.65f, strap, Hide: HideDown));
        to.Add(new ModelBox(0, 7.6f, 7.7f, 2, 12, 8.3f, Kit.Tile(Kit.TileBoard), Zoom: 2, Dv: -0.05f, Hide: HideWest | HideEast | HideUp | HideDown));
        to.Add(new ModelBox(-0.02f, 7.58f, 7.75f, 2.02f, 12.02f, 8.25f, strap, Hide: HideEnds));
    }

    /// <summary>Prellbock: Die Kupplung stößt in der Blockmitte an den Balken (<see cref="Track.End"/>), Pfosten und Streben stützen ihn.</summary>
    private static void BufferStop(List<ModelBox> to)
    {
        int beam = Kit.Tile(Kit.TileBeam), end = Kit.Tile(Kit.TileBeamEnd), strap = Kit.Tile(Kit.TileStrap), iron = Kit.Tile(Kit.TileSpike);
        StraightBed(to);
        Stones(to, 60, (1.0f, 13.9f), (0.7f, 8.2f), (15.1f, 11.9f), (14.9f, 5.6f), (6.4f, 1.0f), (9.6f, 0.8f));
        for (int k = 0; k < 4; k++) Sleeper(to, 30 + k, 2 + 4 * k);
        foreach (float x in (float[])[RailL, RailR])
        {
            StraightRail(to, x, 1.2f, 16);
            foreach (float z in (float[])[2, 10, 14]) Spikes(to, x, z);
        }
        foreach (float x in (float[])[4.7f, 9.1f])
        {
            to.Add(new ModelBox(x, 0.2f, 3.2f, x + 2.2f, 10, 5.4f, beam, end, Hide: HideDown, Grain: 1, Du: x / 7, Dv: x / 11));
            to.Add(new ModelBox(x + 0.3f, 1.3f, 3.6f, x + 1.9f, 9.2f, 5.2f, beam, end, RotX: 34, Ox: x, Oy: 9, Oz: 4.2f, Hide: HideDown | HideUp, Grain: 1, Du: x / 5));
            to.Add(new ModelBox(x - 0.1f, 3.9f, 5.2f, x + 2.3f, 9.1f, 7.85f, strap));
            foreach (float y in (float[])[4.4f, 8.1f]) to.Add(new ModelBox(x + 0.8f, y, 7.8f, x + 1.4f, y + 0.6f, 8, iron, Hide: HideNorth));
        }
        to.Add(new ModelBox(0.6f, 4.3f, 5.3f, 15.4f, 8.7f, 7.7f, beam, end, Grain: 0));
        foreach (float x in (float[])[0.9f, 13.9f]) to.Add(new ModelBox(x, 4.2f, 5.2f, x + 1.2f, 8.8f, 7.8f, strap));
        to.Add(new ModelBox(6.95f, 5.5f, 7.6f, 9.05f, 7.5f, 8, Kit.Tile(Kit.TileBright)));
    }
}
