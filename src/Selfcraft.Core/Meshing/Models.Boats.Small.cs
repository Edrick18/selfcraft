using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Floß (Steinzeit) und Ruderboot (Kupfer).</summary>
public static partial class Models
{
    // ---------------- Floß ----------------

    private const float RaftLog = 2.1f, RaftPitch = 4.2f; // Halbmesser der Stämme und ihr Abstand

    /// <summary>
    /// Sieben Stämme verschiedener Länge, die mittleren am längsten, drei Querhölzer darüber und an jeder Kreuzung ein Kreuzbund. Zwei Matten zum
    /// Knien, vorn ein aufgeschossenes Seil, hinten der Ankerstein.
    /// </summary>
    private static void BuildRaft(Shipyard y)
    {
        float[] bows = [-14, -18.4f, -20.6f, -21.4f, -20.9f, -18, -14.3f], sterns = [14.2f, 18.2f, 21.2f, 20.4f, 21, 18.6f, 13.8f];
        float[] beams = [-11.6f, 0, 11.6f];
        const float beam = 1.15f, beamY = 4.4f;
        for (int i = 0; i < 7; i++)
        {
            float x = (i - 3) * RaftPitch, dy = i % 2 == 0 ? 0 : 0.12f;
            y.Round(2, bows[i], sterns[i], x, RaftLog + dy, RaftLog, BoatTiles.Bark, BoatTiles.LogEnd);
        }
        // Aststümpfe
        foreach (var (x, z, s) in ((float, float, float)[])[(-8.6f, -6.2f, 1), (4.4f, 5.4f, -1), (8.2f, -15.2f, 1), (0.2f, 16.4f, 1), (-4.6f, -17.4f, -1)])
            y.Add(new(x - 0.55f, 3.6f, z - 0.55f, x + 0.55f, 5, z + 0.55f, BoatTiles.Of(BoatTiles.Bark), BoatTiles.Of(BoatTiles.LogEnd), RotX: 24 * s, RotZ: 14 * s,
                Ox: x, Oy: 3.6f, Oz: z, Grain: 1));
        foreach (float z in beams) y.Round(0, -14.5f, 14.5f, beamY, z, beam, BoatTiles.Bark, BoatTiles.LogEnd);
        // Kreuzbünde: zwei Schläge über Kreuz auf dem Querholz, je einer davor und dahinter um den Stamm
        foreach (float z in beams)
            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * RaftPitch, top = beamY + beam + 0.12f;
                y.Spar(new Vector3(x - 1.5f, top - 0.2f, z - 1.25f), new Vector3(x + 1.5f, top - 0.2f, z + 1.25f), 0.7f, 0.5f, BoatTiles.Cord);
                y.Spar(new Vector3(x - 1.5f, top - 0.1f, z + 1.25f), new Vector3(x + 1.5f, top - 0.1f, z - 1.25f), 0.7f, 0.5f, BoatTiles.Cord);
                foreach (float s in (float[])[-1, 1])
                {
                    y.Box(x - 1.65f, 3.9f, z + s * 1.55f - 0.35f, x + 1.65f, 4.5f, z + s * 1.55f + 0.35f, BoatTiles.Cord, grain: 0);
                    foreach (float e in (float[])[-1.5f, 1.5f]) // herunter bis auf den Stamm
                        y.Box(x + e - 0.35f, 4.2f, z + s * 1.3f - 0.3f, x + e + 0.35f, 5.35f, z + s * 1.3f + 0.3f, BoatTiles.Cord, grain: 1);
                    if (i is 0 or 6) // außen sieht man das Seil um den Stamm laufen
                        y.Box(x - 0.95f, -0.02f, z + s * 1.55f - 0.35f, x + 0.95f, 4.3f, z + s * 1.55f + 0.35f, BoatTiles.Cord, grain: 1);
                    if (i is 0 or 6)
                        y.Box(i == 0 ? x - 2.25f : x + 1.7f, 0.9f, z + s * 1.55f - 0.35f, i == 0 ? x - 1.7f : x + 2.25f, 3.3f, z + s * 1.55f + 0.35f, BoatTiles.Cord, grain: 1);
                }
            }
        // Matten unter den Knien (ihre Oberseite ist die Höhe der Plätze)
        float deck = (float)y.Def.Seats[0].Y * 16;
        foreach (var seat in y.Def.Seats)
        {
            float z = (float)seat.Z * 16, shift = seat.Z > 0 ? 0 : 0.5f;
            float z0 = seat.Z > 0 ? z - 6.6f : z - 1.2f, z1 = z0 + 8.4f;
            z0 = System.Math.Clamp(z0, -9.8f, 9.8f); z1 = System.Math.Clamp(z1, -1.8f, 9.8f);
            y.Box(-5.4f + shift, 4.05f, z0, 5.2f + shift, deck, z1, BoatTiles.Mat);
            foreach (float e in (float[])[z0 + 0.9f, z1 - 1.5f]) y.Box(-5.7f + shift, 4.2f, e, 5.5f + shift, deck + 0.18f, e + 0.6f, BoatTiles.Cord, grain: 0);
        }
        // aufgeschossenes Seil vorn links, Ankerstein hinten rechts; beides steht über den Stämmen
        y.Free();
        Coil(y, -6.6f, 4.25f, -15.2f, 2.3f, 2);
        y.Add(new(6.2f, 4.1f, 14.2f, 10, 6.7f, 17.4f, BlockRegistry.Get(BlockIds.Granite).TileSide, RotY: 18, Ox: 8, Oz: 16));
        y.Add(new(6.8f, 6.4f, 14.8f, 9.4f, 7.3f, 16.8f, BlockRegistry.Get(BlockIds.Granite).TileSide, RotY: 18, Ox: 8, Oz: 16));
        y.Add(new(5.95f, 3.95f, 15.4f, 10.25f, 7, 16.2f, BoatTiles.Of(BoatTiles.Cord), RotY: 18, Ox: 8, Oz: 16, Grain: 0));
        y.Add(new(7.7f, 3.95f, 13.95f, 8.5f, 7.5f, 17.65f, BoatTiles.Of(BoatTiles.Cord), RotY: 18, Ox: 8, Oz: 16, Grain: 2));
        y.Spar(8.4f, 4.5f, 14, 4.6f, 4.45f, 12.6f, 0.55f, BoatTiles.Cord);
    }

    /// <summary>Aufgeschossenes Seil: Ringe aus acht Stücken, jeder etwas kleiner und versetzt.</summary>
    private static void Coil(Shipyard y, float x, float floor, float z, float r, int turns, float thick = 0.8f)
    {
        for (int t = 0; t < turns; t++)
        {
            float ring = r - t * 0.35f, h = floor + thick * (t + 0.5f), turn = t * 0.4f;
            for (int k = 0; k < 8; k++)
            {
                float a = (k + turn) * MathF.PI / 4, b = (k + 1.08f + turn) * MathF.PI / 4;
                y.Spar(new Vector3(x + MathF.Cos(a) * ring, h, z + MathF.Sin(a) * ring), new Vector3(x + MathF.Cos(b) * ring, h, z + MathF.Sin(b) * ring), thick, thick, BoatTiles.Cord);
            }
        }
    }

    // ---------------- Ruderboot ----------------

    /// <summary>Außenlinien des Ruderboots von vorn nach hinten, am Boden und am Dollbord.</summary>
    private static readonly (float Z, float W)[] RowLow = [(-22.5f, 0.8f), (-18, 3.6f), (-12, 6.4f), (-4, 7.4f), (9, 7.2f), (18, 6), (25, 4.4f)],
        RowHigh = [(-26.8f, 0.9f), (-21.6f, 5.6f), (-15, 8.8f), (-6, 10.2f), (9, 10.2f), (19, 8.7f), (26.8f, 6)];

    /// <summary>
    /// Geklinkert: Jeder Gang liegt außen über dem unteren. Vier Gänge, sechs Spanten, drei Bänke, Bodenbretter, Spiegel hinten mit Kerbe; am
    /// Bug ein Ring mit Fangleine, unter der Heckbank der Schöpfeimer.
    /// </summary>
    private static void BuildRowBoat(Shipyard y)
    {
        const float plank = 1.1f;
        (float Y0, float Y1, float T)[] strakes = [(0.9f, 3.5f, 0.12f), (3, 5.6f, 0.42f), (5.1f, 7.7f, 0.72f), (7.2f, 9.6f, 1)];
        var line = strakes.Select(s => LineAt(RowLow, RowHigh, s.T)).ToArray();
        float[] ribs = [-17, -11, -4.2f, 5.4f, 12.4f, 19.6f];

        // Kiel, Vorsteven und Achtersteven
        y.Box(-0.8f, 0, -21, 0.8f, 1.6f, 24.6f, BoatTiles.Frame, grain: 2);
        y.Spar(new Vector3(0, 0.9f, -20.6f), new Vector3(0, 9.6f, -26.6f), 1.6f, 2.2f, BoatTiles.Frame, BoatTiles.LogEnd);
        y.Box(-0.95f, 9, -27.6f, 0.95f, 10.4f, -25.4f, BoatTiles.Frame, grain: 2);
        y.Box(-0.7f, 0.6f, 23.8f, 0.7f, 8.4f, 25.2f, BoatTiles.Frame, grain: 1);

        // Spanten: je Seite eine Bodenwrange und ein Knie, das mit den Gängen nach außen tritt
        for (int r = 0; r < ribs.Length; r++)
            foreach (int side in (int[])[1, -1])
            {
                y.At(0, r * 2 + (side > 0 ? 0 : 1));
                float z = ribs[r];
                void Rib(float x0, float y0, float x1, float y1)
                {
                    if (side < 0) (x0, x1) = (-x1, -x0);
                    y.Box(x0, y0, z - 0.6f, x1, y1, z + 0.6f, BoatTiles.Frame, grain: y1 - y0 > x1 - x0 ? 1 : 0);
                }
                Rib(0, 1.7f, WidthAt(line[0], z) - plank + 0.2f, 3.1f);
                for (int j = 0; j < strakes.Length; j++)
                {
                    float w = WidthAt(line[j], z) - plank + 0.15f;
                    Rib(w - 1.3f, j == 0 ? 2.4f : strakes[j].Y0 + 0.2f, w, strakes[j].Y1 - (j == 3 ? 0.4f : 0));
                }
            }

        // Planken, Stück für Stück: Boden, dann die Gänge links und rechts, Spiegel, Dollborde, Bodenbretter, Bänke
        y.At(1, 0);
        y.Boards(LineAt(RowLow, RowHigh, 0.12f, 0.4f), 0.7f, 1.75f, 2.5f, BoatTiles.Frame, BoatTiles.LogEnd);
        y.At(1, 1); y.Strake(line[0], 1, strakes[0].Y0, strakes[0].Y1, plank, BoatTiles.Clinker, true);
        y.At(1, 2); y.Strake(line[0], -1, strakes[0].Y0, strakes[0].Y1, plank, BoatTiles.Clinker, true);
        y.At(1, 3);
        for (int j = 0; j < strakes.Length; j++) // Spiegel
        {
            var (z, w) = line[j][^1];
            float top = j == 3 ? 9.2f : strakes[j].Y1 - 0.4f, bottom = j == 0 ? 1 : strakes[j].Y0 - 0.1f;
            if (j < 3) y.Box(-w + 0.7f, bottom, z - 1.5f, w - 0.7f, top, z - 0.35f, BoatTiles.Clinker, grain: 0);
            else
            {
                y.Pair(1.5f, bottom, z - 1.5f, w - 0.7f, top, z - 0.35f, BoatTiles.Clinker, grain: 0); // Kerbe zum Wriggen
                y.Box(-1.5f, bottom, z - 1.5f, 1.5f, 8, z - 0.35f, BoatTiles.Clinker, grain: 0);
            }
        }
        for (int j = 1; j < 4; j++)
            foreach (int side in (int[])[1, -1])
            {
                y.At(1, 2 + j * 2 + (side > 0 ? 0 : 1));
                y.Strake(line[j], side, strakes[j].Y0, strakes[j].Y1, plank, BoatTiles.Clinker, true);
            }
        y.At(1, 10);
        // Dollbord: grün gestrichen, innen und außen über den Planken
        var rail = LineAt(RowLow, RowHigh, 1, -0.2f);
        foreach (int side in (int[])[1, -1])
        {
            y.Strake(rail, side, 9.4f, 10.4f, 1.9f, BoatTiles.Green, end: BoatTiles.Green);
            // abgewetzt nur an der Kante: neben den Dollen, wo die Riemen scheuern, und am Heck, wo man einsteigt
            foreach (var (z, len) in side > 0 ? ((float, float)[])[(-13.6f, 1.6f), (-5.2f, 2.2f), (15.5f, 1.3f), (21.4f, 2.6f)] : [(-14.2f, 1.2f), (-5, 1.7f), (9.6f, 1.1f), (20.2f, 1.9f)])
                Worn(y, rail, side, z, len, 10.4f);
        }
        y.Pair(1.5f, 9, 25, 5.6f, 10.3f, 26.8f, BoatTiles.Green, grain: 0);
        y.Box(-WidthAt(rail, -25.2f) + 0.2f, 9.5f, -25.2f, WidthAt(rail, -25.2f) - 0.2f, 10.2f, -22.2f, BoatTiles.Green, grain: 0); // Bugband
        // Bodenbretter mit Fugen; ihre Oberseite ist die Höhe der Plätze
        float floor = (float)y.Def.Seats[0].Y * 16;
        y.Boards(LineAt(RowLow, RowHigh, 0.5f, plank + 0.5f), floor - 0.8f, floor, 2.3f, BoatTiles.Floor, BoatTiles.LogEnd, gap: 0.28f, from: -18.5f, to: 22.5f);
        y.Box(-6.6f, floor - 0.2f, -6.6f, 6.6f, floor + 0.9f, -5.4f, BoatTiles.Frame, grain: 0); // Stemmbrett für die Füße
        y.At(1, 11);
        // Bänke mit Knien: Ruderbank, Heckbank mit Lehne, Bugbank
        float bench = floor + BoatMotion.Bench * 16;
        foreach (var (z0, z1) in ((float, float)[])[((float)y.Def.Seats[0].Z * 16 - 2, (float)y.Def.Seats[0].Z * 16 + 2.4f), (14.2f, 19.4f), (-17.4f, -13.6f)])
        {
            float w = System.Math.Min(WidthAt(line[2], z0), WidthAt(line[2], z1)) - plank + 0.1f, mid = (z0 + z1) / 2;
            y.Box(-w, bench - 1, z0, w, bench, mid - 0.1f, BoatTiles.Floor, grain: 0);
            y.Box(-w, bench - 1, mid + 0.1f, w, bench, z1, BoatTiles.Floor, grain: 0);
            y.Pair(w - 2.4f, bench - 2, mid - 0.6f, w, bench - 0.9f, mid + 0.6f, BoatTiles.Frame, grain: 0);
            y.Pair(w - 1.2f, bench - 0.1f, mid - 0.6f, w + 0.5f, bench + 1.4f, mid + 0.6f, BoatTiles.Frame, grain: 1);
        }
        y.Box(-0.7f, floor - 0.3f, 3, 0.7f, bench - 0.8f, 4.2f, BoatTiles.Frame, grain: 1); // Stütze der Ruderbank
        // Ring und Fangleine im Bug, Eimer im Heck
        y.Box(-0.35f, 9, -28, 0.35f, 9.8f, -27.2f, BoatTiles.Cord, grain: 2);
        Coil(y, 1.6f, bench - 0.05f, -15.6f, 1.5f, 2, 0.65f);
        y.Spar(1, bench + 0.4f, -16.8f, 0.3f, 9.7f, -25.4f, 0.55f, BoatTiles.Cord);
        y.Spar(0, 10.45f, -25.6f, 0, 9.4f, -28, 0.55f, BoatTiles.Cord);
        y.Box(2.6f, floor, 10, 5.4f, floor + 2.5f, 12.8f, BoatTiles.Floor, top: BoatTiles.Frame, grain: 1);
        y.Box(2.45f, floor + 1.6f, 9.85f, 5.55f, floor + 2, 12.95f, BoatTiles.Cord, grain: 0);
        y.Box(3.8f, floor + 2.4f, 9.9f, 4.2f, floor + 3.6f, 10.4f, BoatTiles.Cord, grain: 1);
        y.Box(3.8f, floor + 2.4f, 12.4f, 4.2f, floor + 3.6f, 12.9f, BoatTiles.Cord, grain: 1);
        y.Box(3.8f, floor + 3.3f, 9.9f, 4.2f, floor + 3.7f, 12.9f, BoatTiles.Cord, grain: 2);

        // Abdichten: Pech in den Nähten unter jedem Gang, erst rechts, dann links
        foreach (int side in (int[])[1, -1])
        {
            y.At(2, side > 0 ? 0 : 1);
            for (int j = 0; j < 3; j++) y.Strake(LineAt(RowLow, RowHigh, strakes[j].T, -0.42f), side, strakes[j + 1].Y0 - 0.55f, strakes[j + 1].Y0 + 0.2f, 0.7f, BoatTiles.Pitch);
            y.Strake(LineAt(RowLow, RowHigh, strakes[3].T, plank), side, strakes[3].Y0 - 0.35f, strakes[3].Y0 + 0.1f, 0.5f, BoatTiles.Pitch); // innen
            y.Box(side > 0 ? 0.7f : -1.1f, 0.45f, -20, side > 0 ? 1.1f : -0.7f, 1, 23, BoatTiles.Pitch, grain: 2); // am Kiel
            var (bz, bw) = line[3][^1];
            y.Box(side > 0 ? 0 : -bw + 0.6f, 6.9f, bz - 0.45f, side > 0 ? bw - 0.6f : 0, 7.3f, bz - 0.15f, BoatTiles.Pitch, grain: 0);
        }

        // Riemen in ihren Dollen
        foreach (int side in (int[])[1, -1])
        {
            y.At(3, side > 0 ? 0 : 1);
            Oar(y, side, new Vector3(side * 10.4f, BoatMotion.OarlockHeight((float)y.Def.Seats[0].Y, OarLever(BoatKind.RowBoat), 0.15f) * 16,
                (float)(y.Def.Seats[0].Z + BoatMotion.OarlockFore) * 16), OarLever(BoatKind.RowBoat), 1, BoatTiles.Blade);
        }
        y.Rim = LineAt(RowLow, RowHigh, 0.9f, plank * 0.6f);
        y.Lid = 8.9f;
        y.TightStep = 2;
    }

    /// <summary>Eine Stelle an der oberen Außenkante, an der die Farbe bis aufs Holz durch ist: knapp erhaben, damit nichts flimmert.</summary>
    private static void Worn(Shipyard y, (float Z, float W)[] line, int side, float z, float len, float top)
    {
        const float proud = 0.06f;
        var edge = Cut(line, z, z + len).Select(s => (s.Z, s.W + proud)).ToArray();
        y.Strake(edge, side, top - 0.5f, top + proud, 0.5f, BoatTiles.Ash);
    }

    /// <summary>
    /// Ein Riemen um seine Dolle, das Blatt in Richtung +X, dazu am Rumpf der Klotz mit zwei Dollstiften. Der Griff liegt so weit innen wie die Hand.
    /// </summary>
    private static void Oar(Shipyard y, int side, Vector3 pivot, float lever, float size, int blade)
    {
        y.Free();
        var hull = BoatMover.Hull;
        // Klotz und Stifte am Dollbord
        float inner = System.Math.Abs(pivot.X) - 1.1f, x0 = side > 0 ? inner - 1 : -inner - 1, x1 = x0 + 2;
        y.Box(x0, pivot.Y - 2.6f, pivot.Z - 2.8f, x1, pivot.Y - 0.8f * size, pivot.Z + 2.8f, BoatTiles.Frame, grain: 2);
        foreach (float z in (float[])[-1.75f, 1.75f]) y.Box(x0 + 0.6f, pivot.Y - 1.2f, pivot.Z + z * size - 0.35f, x1 - 0.6f, pivot.Y + 1.42f, pivot.Z + z * size + 0.35f, BoatTiles.Ash, grain: 1);
        // vom Gelenk aus
        float hand = System.Math.Abs(pivot.X) / 16 - BoatMotion.OarHandle(0, 0, 1).X, inboard = hand * 16 * 1.06f, outboard = hand * 16 * lever;
        y.On(side > 0 ? BoatMover.OarRight : BoatMover.OarLeft, pivot);
        float s = 0.55f * size;
        y.Box(-inboard + 1.2f, -s * 0.9f, -s * 0.9f, outboard - 2.6f, s * 0.9f, s * 0.9f, BoatTiles.Ash, BoatTiles.LogEnd, grain: 0);
        y.Box(-inboard - 1.1f, -0.42f, -0.42f, -inboard + 1.6f, 0.42f, 0.42f, BoatTiles.Leather, grain: 0); // Griff
        y.Box(-inboard - 1.4f, -0.55f, -0.55f, -inboard - 0.9f, 0.55f, 0.55f, BoatTiles.Ash, grain: 0);
        y.Box(-1.3f, -s - 0.16f, -s - 0.16f, 1.6f, s + 0.16f, s + 0.16f, BoatTiles.Leather, grain: 0); // Belederung in der Dolle
        y.Box(-2.5f, -s - 0.3f, -s - 0.3f, -1.9f, s + 0.3f, s + 0.3f, BoatTiles.Leather, grain: 0);
        // Blatt: hochkant, zur Spitze breiter, in der Mitte die Rippe
        float b0 = outboard - 4.2f, b1 = outboard + 4.4f;
        y.Add(new(b0, -0.9f * size, -0.26f, b0 + 2, 0.9f * size, 0.26f, BoatTiles.Of(BoatTiles.Ash), Grain: 0));
        y.Add(new(b0 + 1.8f, -1.45f * size, -0.24f, b1, 1.45f * size, 0.24f, BoatTiles.Of(blade), Grain: 0, Du: 0.8f - b1 / 16));
        y.Box(b0, -0.4f, -0.48f, b1 - 2, 0.4f, 0.48f, BoatTiles.Ash, grain: 0);
        y.On(hull);
    }
}
