using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Schlauchboot (Strom) und Luftkissenboot (Moderne): Formen auf dem Wasser und als Gegenstand.</summary>
public static partial class Models
{
    private static int Lt3(int k) => Foreign(LateTiles.Tile(k));

    private static IReadOnlyList<ModelBox>? LateBoatItem(ushort id) => id switch
    {
        LateIds.RubberBoat => Crafted(RubberBoatItem),
        LateIds.Hovercraft => Crafted(HovercraftItem),
        _ => null,
    };

    /// <summary>
    /// Praller Schlauch entlang einer Linie: je Stück drei gekreuzte Balken, die zusammen fast rund sind. Jedes zweite Stück ist einen Hauch dünner,
    /// sonst lägen die Flächen am Knick in einer Ebene.
    /// </summary>
    private static void Tube(Shipyard y, IReadOnlyList<Vector3> line, float r, int tile, float squash = 1)
    {
        for (int i = 0; i + 1 < line.Count; i++)
        {
            float s = r * (i % 2 == 0 ? 1 : 0.975f);
            var way = Vector3.Normalize(line[i + 1] - line[i]);
            var a = line[i] - way * (r * 0.16f);
            var b = line[i + 1] + way * (r * 0.16f);
            y.Spar(a, b, s * 2, s * 0.9f * squash, tile);
            y.Spar(a, b, s * 0.9f, s * 2 * squash, tile);
            y.Spar(a, b, s * 1.54f, s * 1.54f * squash, tile);
        }
    }

    // ---------------- Schlauchboot ----------------

    /// <summary>Mitte des rechten Schlauchs von der Bugspitze bis ans Ende des Kegels hinter dem Spiegel.</summary>
    private static readonly Vector3[] RubberTube =
        [new(0, 4.6f, -23.4f), new(5, 4.4f, -21.6f), new(8.4f, 4, -16), new(9.2f, 3.6f, -8), new(9.2f, 3.6f, 12), new(6.7f, 3.6f, 20.6f)];

    /// <summary>Oranger Schlauch aus Gummituch mit grauem Boden, zwei aufblasbaren Bänken, Greifleine, Ventilen und Riemen in Gummidollen.</summary>
    private static void BuildRubber(Shipyard y)
    {
        int skin = Lt3(LateTiles.Hypalon), grey = Lt3(LateTiles.HypalonGrey);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16;
        const float r = 3.6f;
        var left = RubberTube.Select(p => p with { X = -p.X }).ToArray();

        // Boden mit Luftkammern, darunter der Kiel aus Gummi
        y.Box(-6.6f, 0.9f, -15, 6.6f, floor - 0.15f, 20, grey, grain: 2);
        y.Box(-4.6f, 1, -19.6f, 4.6f, floor - 0.25f, -14.8f, grey, grain: 2);
        for (int i = 0; i < 5; i++) y.Box(-5.7f + i * 2.4f, floor - 0.4f, -14.4f, -3.9f + i * 2.4f, floor, 19.4f, grey, grain: 2);
        y.Box(-0.9f, 0.1f, -18, 0.9f, 1.2f, 19, BoatTiles.Rubber, grain: 2);

        foreach (var line in (Vector3[][])[RubberTube, left])
        {
            Tube(y, line, r, skin);
            // Kegel am Heck
            Tube(y, [line[^1], line[^1] + new Vector3(line[^1].X > 0 ? -0.8f : 0.8f, 0.1f, 4)], 2.5f, grey);
            float s = MathF.Sign(line[^1].X);
            y.Round(2, 24.4f, 26, s * 5.9f, 3.7f, 1.3f, BoatTiles.Rubber, BoatTiles.Rubber);
            // Scheuerleiste außen und graue Manschetten über den Nähten
            y.Box(s > 0 ? 12.4f : -13.1f, 2.9f, -8, s > 0 ? 13.1f : -12.4f, 4.3f, 12, BoatTiles.Rubber, grain: 2);
            foreach (float z in (float[])[-7.4f, 10.4f]) y.Round(2, z, z + 1.4f, s * 9.2f, 3.6f, r + 0.22f, grey, grey);
            // Greifleine in Schlaufen durch vier Augen
            float[] eyes = [-6, -1, 7, 13.6f];
            for (int k = 0; k < eyes.Length; k++)
            {
                float x = s * (k == 3 ? 11 : 11.4f);
                y.Box(x - 0.7f, 5.4f, eyes[k] - 0.7f, x + 0.7f, 6.5f, eyes[k] + 0.7f, BoatTiles.Rubber);
                if (k == 3) continue;
                float mid = (eyes[k] + eyes[k + 1]) / 2;
                y.Spar(x, 6.3f, eyes[k], s * 12.3f, 5.2f, mid, 0.45f, BoatTiles.Cord);
                y.Spar(s * 12.3f, 5.2f, mid, s * (k == 2 ? 11 : 11.4f), 6.3f, eyes[k + 1], 0.45f, BoatTiles.Cord);
            }
            // Ventil mit Kappe
            y.Round(1, 6.9f, 7.6f, s * 7.6f, 15.4f, 1, grey, grey);
            y.Round(1, 7.5f, 8, s * 7.6f, 15.4f, 0.65f, BoatTiles.Brass, BoatTiles.Brass);
        }

        // Spiegel aus lackiertem Holz mit Griffen
        y.Box(-6.4f, 1.6f, 19.6f, 6.4f, 8.2f, 21, BoatTiles.Teak, grain: 0);
        y.Box(-6.5f, 7.8f, 19.4f, 6.5f, 8.7f, 21.2f, BoatTiles.Rubber, grain: 0);
        foreach (float x in (float[])[-3.4f, 3.4f]) y.Box(x - 1.3f, 5.4f, 21, x + 1.3f, 6.2f, 21.7f, BoatTiles.LampOff, grain: 0);

        // zwei aufblasbare Bänke, oben eine Naht
        foreach (var seat in y.Def.Seats)
        {
            float z = (float)seat.Z * 16;
            y.Round(0, -6.8f, 6.8f, bench - 1.9f, z, 1.9f, grey, grey);
            y.Box(-6.2f, bench - 0.5f, z - 1.8f, 6.2f, bench + 0.02f, z + 1.8f, grey, grain: 0);
            foreach (float x in (float[])[-5, 4.4f]) y.Box(x, bench - 3.6f, z - 2.05f, x + 0.6f, bench + 0.12f, z + 2.05f, BoatTiles.Rubber, grain: 2);
        }

        // Bug: Ring, Griff und Fangleine; im Boot Flickzeug und die kleine Pumpe
        y.Box(-1.8f, 7.4f, -23.9f, 1.8f, 8.2f, -21.9f, BoatTiles.Rubber, grain: 0);
        y.Free();
        y.Box(-0.3f, 8, -23.2f, 0.3f, 9.2f, -22.6f, BoatTiles.LampOff, grain: 1);
        Coil(y, 0.4f, floor - 0.05f, -13, 2.2f, 2, 0.65f);
        y.Spar(2, floor + 0.6f, -14, 0.2f, 8.6f, -22.4f, 0.45f, BoatTiles.Cord);
        y.Round(1, floor, floor + 3.6f, 4, -5.6f, 1.2f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Box(3.8f, floor + 3.4f, -5.8f, 4.2f, floor + 5.6f, -5.4f, BoatTiles.LampOff, grain: 1);
        y.Box(2.7f, floor + 5.4f, -6, 5.3f, floor + 6.1f, -5.2f, BoatTiles.Rubber, grain: 0);
        y.Spar(4.8f, floor + 0.6f, -5, 6, floor + 0.4f, 0.4f, 0.55f, BoatTiles.Rubber);

        foreach (int side in (int[])[1, -1])
        {
            var pin = new Vector3(side * 10.2f, BoatMotion.OarlockHeight((float)y.Def.Seats[0].Y, OarLever(BoatKind.Rubber), 0.05f) * 16,
                (float)(y.Def.Seats[0].Z + BoatMotion.OarlockFore) * 16);
            // Dolle: ein Gummifuß auf dem Schlauch
            float x = pin.X;
            y.Free();
            y.Box(x - 1.9f, 6.6f, pin.Z - 2.6f, x + 1.9f, 7.6f, pin.Z + 2.6f, BoatTiles.Rubber);
            y.Box(x - 1.25f, 7.4f, pin.Z - 1.9f, x + 1.25f, pin.Y - 1.6f, pin.Z + 1.9f, grey);
            Oar(y, side, pin, OarLever(BoatKind.Rubber), 1, BoatTiles.Orange);
        }
        y.Rim = [(-20, 1), (-17.6f, 4.4f), (-12, 5.8f), (-7, 6), (12, 6), (19.4f, 5.6f)];
        y.Lid = 5.4f;
    }

    /// <summary>Zusammengerollt und mit zwei Gurten verschnürt, darauf die beiden Riemen, vorn die Pumpe.</summary>
    private static void RubberBoatItem(Shipyard y)
    {
        int skin = Lt3(LateTiles.Hypalon), grey = Lt3(LateTiles.HypalonGrey);
        y.Round(0, -6.2f, 6.2f, -1.6f, 0, 3.9f, skin, grey);
        y.Round(0, -6.7f, 6.7f, -1.6f, 0, 2.7f, grey, skin);
        y.Round(0, -7, 7, -1.6f, 0, 1.2f, skin, grey);
        y.Add(new(-6, -5.7f, 1, 6, -4.4f, 4.7f, LateTiles.Tile(LateTiles.HypalonGrey), RotX: -6, Oy: -5, Grain: 0)); // die lose Lage
        foreach (float x in (float[])[-3.8f, 2.8f])
        {
            y.Round(0, x, x + 1, -1.6f, 0, 4.15f, BoatTiles.Rubber, BoatTiles.Rubber);
            y.Box(x - 0.2f, 1.6f, 2, x + 1.2f, 2.9f, 3.2f, BoatTiles.Brass); // Schnalle
        }
        foreach (var (z, s) in ((float, int)[])[(-1.3f, 1), (1.3f, -1)]) // Riemen, gegeneinander gelegt
        {
            y.Box(-7.6f, 2.9f, z - 0.4f, 7.6f, 3.7f, z + 0.4f, BoatTiles.Ash, grain: 0);
            float a = s > 0 ? 3.2f : -7.8f;
            y.Box(a, 3.05f, z - 1.15f, a + 4.6f, 3.55f, z + 1.15f, BoatTiles.Orange, grain: 0);
        }
        y.Round(0, -2.4f, 2, -4, 4.6f, 0.9f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Box(1.9f, -4.25f, 4.35f, 3.4f, -3.75f, 4.85f, BoatTiles.LampOff, grain: 0);
        y.Box(3.2f, -5, 4.2f, 3.9f, -3, 5, BoatTiles.Rubber);
    }

    // ---------------- Luftkissenboot ----------------

    /// <summary>Außenkante des Decks und Mitte der Schürze, von vorn nach hinten.</summary>
    private static readonly (float Z, float W)[] HoverDeck = [(-40, 4), (-37, 7.6f), (-30, 12), (-20, 16.4f), (22, 16.4f), (33, 11.8f), (39, 8)],
        HoverSkirt = [(-38, 0), (-36.6f, 6), (-30, 11.2f), (-20, 15.2f), (0, 15.2f), (22, 15.2f), (32.4f, 10.6f), (38, 7), (38, 0)];

    /// <summary>Nabe der Luftschraube im Ring am Heck und ihr Halbmesser (Pixel).</summary>
    private static readonly Vector3 HoverFan = new(0, 24, 33);
    private const float HoverFanRadius = 9.4f;

    /// <summary>
    /// Flaches Deck aus Titanblech auf einer schwarzen Schürze mit Fingern, vorn eine schräge Haube mit Hubgebläse und Scheibe, achtern die
    /// Luftschraube im Ring mit zwei Leitblechen dahinter.
    /// </summary>
    private static void BuildHover(Shipyard y)
    {
        int titan = Lt3(LateTiles.Titan), blue = Lt3(LateTiles.TitanBlue), skirt = Lt3(LateTiles.Skirt), hull = Lt3(LateTiles.Hull), bearing = Lt3(LateTiles.LeadBronze);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16, driver = (float)y.Def.Seats[0].X * 16;

        // Rahmen: drei Längsträger, Querträger, vorn der Ring für das Hubgebläse
        y.Box(-1, 4.4f, -38, 1, 5.9f, 38, titan, grain: 2);
        y.Pair(9, 4.4f, -28, 10.6f, 5.9f, 30, titan, grain: 2);
        foreach (float z in (float[])[-27, -12, 3, 18, 29]) y.Box(-13, 4.7f, z - 0.8f, 13, 5.7f, z + 0.8f, titan, grain: 0);

        // Schürze: Wulst und darunter Finger, rundherum auf acht Stücke verteilt
        int part = 0;
        foreach (int side in (int[])[1, -1])
            for (int i = 0; i + 1 < HoverSkirt.Length; i++, part++)
            {
                y.At(0, part % 8);
                var (z0, w0) = HoverSkirt[i];
                var (z1, w1) = HoverSkirt[i + 1];
                Vector3 a = new(side * w0, 4, z0), b = new(side * w1, 4, z1);
                Tube(y, [a, b], part % 2 == 0 ? 2.7f : 2.62f, skirt, 0.8f);
                float len = (b - a).Length();
                int fingers = System.Math.Max(1, (int)MathF.Round(len / 3.4f));
                float turn = Deg(MathF.Atan2(b.X - a.X, b.Z - a.Z));
                for (int k = 0; k < fingers; k++)
                {
                    var at = Vector3.Lerp(a, b, (k + 0.5f) / fingers);
                    float half = len / fingers / 2 - 0.12f, low = k % 2 == 0 ? 0.1f : 0.3f;
                    y.Add(new(at.X - 1.7f, low, at.Z - half, at.X + 1.7f, 2.9f, at.Z + half, LateTiles.Tile(LateTiles.Skirt), RotY: turn, Ox: at.X, Oz: at.Z, Grain: 1, Du: k * 0.17f));
                }
            }

        // Rumpf: Deck in vier Tafeln, die Bordwand, zuletzt Haube und Heck
        y.At(1, 0);
        y.Boards(Cut(HoverDeck, -999, -10), 5.8f, floor - 0.1f, 8.2f, hull);
        y.At(1, 1);
        y.Boards(Cut(HoverDeck, -10, 10), 5.8f, floor - 0.1f, 8.2f, hull);
        y.Box(-12, floor - 0.3f, -8, 12, floor, 24, BoatTiles.Rubber, grain: 2); // Matte
        y.At(1, 2);
        y.Boards(Cut(HoverDeck, 10, 999), 5.8f, floor - 0.1f, 8.2f, hull);
        y.At(1, 3);
        foreach (int s in (int[])[1, -1])
        {
            y.Strake(Cut(HoverDeck, -20, 26), s, floor - 0.4f, 13.6f, 1.1f, titan);
            y.Strake(Cut(HoverDeck, -20, 26), s, 13.4f, 14.4f, 1.7f, blue);
        }
        y.At(1, 4);
        y.Free();
        foreach (int s in (int[])[1, -1]) y.Strake(Cut(HoverDeck, -999, -20), s, floor - 0.4f, 11.6f, 1.1f, titan, joined: true);
        y.Boards(Cut(LineAt(HoverDeck, HoverDeck, 0, 0.4f), -999, -12), 11.4f, 12.4f, 6.2f, titan);
        y.Box(-15.6f, 8, -13, 15.6f, 12.3f, -12, titan, grain: 0);
        y.Pair(3.2f, 12.3f, -37, 4.2f, 12.9f, -29, blue, grain: 2);
        y.At(1, 5);
        y.Free();
        foreach (int s in (int[])[1, -1]) y.Strake(Cut(HoverDeck, 26, 999), s, floor - 0.4f, 13.4f, 1.1f, titan, joined: true);
        y.Box(-8.4f, floor - 0.2f, 38.2f, 8.4f, 13.2f, 39.4f, titan, grain: 0);
        y.Boards(Cut(LineAt(HoverDeck, HoverDeck, 0, 1), 27, 999), 12.6f, 13.5f, 6.2f, hull);
        y.Box(-13, floor, 26.4f, 13, 13.4f, 27.4f, titan, grain: 0);
        for (int row = 0; row < 2; row++) // vier Sitze
            foreach (float x in (float[])[-6.72f, 6.72f])
            {
                float z = (float)y.Def.Seats[row * 2].Z * 16;
                y.Box(x - 3.2f, floor - 0.1f, z - 2.4f, x + 3.2f, bench - 1.3f, z + 2.8f, hull, grain: 0);
                y.Box(x - 3.8f, bench - 1.4f, z - 3.4f, x + 3.8f, bench, z + 2.8f, BoatTiles.Cushion, grain: 0);
                y.Box(x - 3.6f, bench - 0.3f, z + 2.7f, x + 3.6f, 17, z + 4.2f, BoatTiles.Cushion, grain: 0);
                y.Box(x - 3.75f, 16.4f, z + 2.5f, x + 3.75f, 17.4f, z + 4.4f, blue, grain: 0);
            }

        // vier Lager: zwei tragen die Welle der Luftschraube, zwei die des Hubgebläses
        foreach (var (piece, z) in ((int, float)[])[(0, 28.2f), (1, 36.4f)])
        {
            y.At(2, piece);
            y.Free();
            y.Round(2, z, z + 1.6f, 0, HoverFan.Y, 1.7f, bearing, bearing);
            y.Pair(1, 13.2f, z + 0.2f, 2, HoverFan.Y - 0.6f, z + 1.4f, titan, grain: 1);
        }
        foreach (int s in (int[])[1, -1])
        {
            y.At(2, s > 0 ? 2 : 3);
            y.Free();
            y.Round(0, s > 0 ? 5 : -6.4f, s > 0 ? 6.4f : -5, 13.4f, -23, 1.1f, bearing, bearing);
            y.Box(s * 5.7f - 0.9f, 12.2f, -24, s * 5.7f + 0.9f, 12.9f, -22, titan);
        }

        // Motor achtern mit Welle, Schraube, Ring und Gitter
        y.At(3, 0);
        y.Free();
        y.Round(2, 21.6f, 27.8f, 0, 17.4f, 2.9f, blue, BoatTiles.Riveted);
        for (int i = 0; i < 4; i++) y.Round(2, 22.4f + i * 1.3f, 22.9f + i * 1.3f, 0, 17.4f, 3.2f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Box(-2, floor - 0.1f, 22.4f, 2, 15, 27, titan, grain: 1);
        y.Round(2, 27.6f, 28.4f, 0, 17.4f, 1.6f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Pair(1.2f, 17.4f, 27.6f, 1.7f, HoverFan.Y, 28.1f, BoatTiles.Rubber, grain: 1); // Riemen zur Welle
        y.Round(2, 27.4f, 28.3f, 0, HoverFan.Y, 1.55f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Round(2, 28, 38, 0, HoverFan.Y, 0.55f, BoatTiles.LampOff, BoatTiles.LampOff);
        const int ring = 16;
        for (int k = 0; k < ring; k++)
        {
            float a = k * MathF.Tau / ring, b = (k + 1.04f) * MathF.Tau / ring, o = HoverFanRadius + 1.1f;
            Vector3 At(float t, float z, float rad) => new(MathF.Cos(t) * rad, HoverFan.Y + MathF.Sin(t) * rad, z);
            float mid = (a + b) / 2;
            y.Add(new(-(o * MathF.Tau / ring) / 2 - 0.1f, -0.5f, 30.4f, o * MathF.Tau / ring / 2 + 0.1f, 0.5f, 35.8f, LateTiles.Tile(k % 2 == 0 ? LateTiles.Titan : LateTiles.Hull),
                RotZ: Deg(mid) + 90, Grain: 2) { X0 = At(mid, 0, o).X - (o * MathF.Tau / ring) / 2 - 0.1f, X1 = At(mid, 0, o).X + (o * MathF.Tau / ring) / 2 + 0.1f,
                Y0 = At(mid, 0, o).Y - 0.5f, Y1 = At(mid, 0, o).Y + 0.5f, Ox = At(mid, 0, o).X, Oy = At(mid, 0, o).Y });
            y.Spar(At(a, 30.2f, o), At(b, 30.2f, o), 1.3f, 0.7f, blue);
            if (k % 2 == 0) y.Spar(At(a, 30, 1.4f), At(a, 30, o - 0.2f), 0.28f, 0.28f, BoatTiles.LampOff); // Schutzgitter vorn
        }
        foreach (float g in (float[])[4, 7]) // zwei Ringe im Gitter
            for (int k = 0; k < ring; k++)
            {
                float a = k * MathF.Tau / ring, b = (k + 1) * MathF.Tau / ring;
                y.Spar(new Vector3(MathF.Cos(a) * g, HoverFan.Y + MathF.Sin(a) * g, 29.7f), new Vector3(MathF.Cos(b) * g, HoverFan.Y + MathF.Sin(b) * g, 29.7f), 0.25f, 0.25f, BoatTiles.LampOff);
            }
        y.On(BoatMover.Propeller, HoverFan);
        y.Round(2, -1.6f, 1.6f, 0, 0, 1.5f, blue, BoatTiles.Orange);
        for (int k = 0; k < 5; k++)
        {
            y.Add(new(-1.1f, 1, -0.5f, 0.1f, HoverFanRadius - 0.4f, 0.1f, LateTiles.Tile(LateTiles.Hull), RotZ: k * 72, Grain: 1));
            y.Add(new(0, 1.2f, -0.15f, 1.2f, HoverFanRadius - 0.9f, 0.45f, LateTiles.Tile(LateTiles.Hull), RotZ: k * 72, Grain: 1));
            y.Add(new(-1.15f, HoverFanRadius - 1.4f, -0.58f, 0.15f, HoverFanRadius - 0.3f, 0.18f, BoatTiles.Of(BoatTiles.Orange), RotZ: k * 72));
        }
        // zwei Leitbleche hinter dem Ring
        y.On(BoatMover.Rudder, new Vector3(0, HoverFan.Y, 37));
        y.Free();
        y.Pair(3.4f, -8, 0, 3.9f, 8, 3.8f, blue, grain: 1);
        y.Box(-4.2f, -8.4f, 0.4f, 4.2f, -7.7f, 1.2f, BoatTiles.Riveted, grain: 0);
        y.Box(-4.2f, 7.7f, 0.4f, 4.2f, 8.4f, 1.2f, BoatTiles.Riveted, grain: 0);
        y.On(BoatMover.Hull);

        // Hubgebläse unter einem Gitter in der Haube
        y.At(3, 1);
        y.Free();
        y.Round(1, 12.2f, 13.6f, 0, -23, 4.4f, BoatTiles.Rubber, BoatTiles.Rubber);
        y.Round(1, 13.4f, 14, 0, -23, 3.6f, BoatTiles.LampOff, BoatTiles.LampOff);
        for (int i = 0; i < 5; i++) y.Box(-4.2f, 13.9f, -26.4f + i * 1.6f, 4.2f, 14.4f, -25.9f + i * 1.6f, titan, grain: 0);
        y.Box(-5.2f, 13.1f, -23.3f, 5.2f, 13.7f, -22.7f, BoatTiles.LampOff, grain: 0);

        // Akkus zwischen den Sitzen
        for (int i = 0; i < 2; i++)
        {
            y.At(4, i);
            float z = i == 0 ? -2 : 11;
            y.Box(-2.1f, floor - 0.1f, z, 2.1f, floor + 4.6f, z + 10, BoatTiles.Riveted, grain: 2);
            y.Box(-2.3f, floor + 4.4f, z - 0.2f, 2.3f, floor + 5.2f, z + 10.2f, blue, grain: 2);
            y.Box(-1.2f, floor + 5.1f, z + 3, 1.2f, floor + 5.5f, z + 7, BoatTiles.Display);
            y.Pair(0.6f, floor + 5.1f, z + 1, 1.5f, floor + 6, z + 1.9f, BoatTiles.Brass);
        }

        // Scheibe in zwei Hälften
        int glass = Foreign(Glazing.Tile(Glazing.TileGlass));
        foreach (int s in (int[])[1, -1])
        {
            y.At(5, s > 0 ? 0 : 1);
            y.Free();
            y.Spar(new Vector3(s * 6.6f, 12.2f, -15.4f), new Vector3(s * 6.6f, 22.6f, -10.4f), 12.4f, 0.4f, glass);
            y.Spar(new Vector3(s * 13.1f, 12, -15.4f), new Vector3(s * 13.1f, 22.8f, -10.4f), 0.8f, 0.8f, titan);
            y.Box(System.Math.Min(0, s * 13.4f), 22.4f, -10.9f, System.Math.Max(0, s * 13.4f), 23.2f, -9.9f, titan, grain: 0);
            if (s > 0) y.Spar(new Vector3(0, 12, -15.4f), new Vector3(0, 22.8f, -10.4f), 0.6f, 0.7f, titan);
        }

        // Steuerung: Pult mit Schirm, Rad, Ladeanzeige, Dosen und Scheinwerfer
        y.At(6, 0);
        var hub = HelmAt(y);
        y.Free();
        y.Box(-13.6f, 12, -12.4f, 13.6f, 14.8f, -9, hull, grain: 0);
        y.Box(driver - 4.6f, 14.6f, -12, driver + 4.6f, 17, -8.6f, hull, grain: 0);
        y.Box(driver - 4.9f, 16.8f, -12.3f, driver + 4.9f, 17.5f, -8.2f, blue, grain: 0);
        y.Box(driver - 4, 14.9f, -8.7f, driver + 4, 16.6f, -8.3f, BoatTiles.Display);
        y.Box(4, 12.6f, -9.2f, 11, 14.4f, -8.7f, BoatTiles.Display);
        y.Spar(new Vector3(driver, 14.2f, -9.4f), new Vector3(driver, hub.Y - 0.4f, hub.Z - 0.8f), 1.1f, 1.1f, BoatTiles.Riveted);
        ChargePanel(y, driver, 17.5f, -9.6f, hull, blue);
        ShoreSockets(y);
        HelmWheel(y, BoatTiles.Rubber, BoatTiles.LampOff, 3, false);
        y.Free();
        LampAt(y, 0, 14.8f, -33, 1.9f, 2.8f, hull);
        y.Box(-0.8f, 12.3f, -32.4f, 0.8f, 15, -31, BoatTiles.Rubber);

        y.Rim = LineAt(HoverDeck, HoverDeck, 0, 1.4f);
        y.Lid = 8.4f;
        y.TightStep = 2;
    }

    /// <summary>Der Rahmen im Kleinen: drei Längsträger, Querträger, vorn der Ring des Hubgebläses, hinten der Bock für die Luftschraube.</summary>
    private static void HovercraftItem(Shipyard y)
    {
        int titan = Lt3(LateTiles.Titan), blue = Lt3(LateTiles.TitanBlue), hull = Lt3(LateTiles.Hull);
        y.Box(-7.2f, -4.4f, -0.6f, 7.2f, -3.2f, 0.6f, titan, grain: 0);
        foreach (int s in (int[])[1, -1])
        {
            y.Box(-6.4f, -4.3f, s * 3.8f - 0.6f, 4.4f, -3.3f, s * 3.8f + 0.6f, titan, grain: 0);
            y.Spar(new Vector3(4.2f, -3.8f, s * 3.8f), new Vector3(7, -3.8f, s * 0.8f), 0.9f, 0.9f, titan);
        }
        for (int i = 0; i < 4; i++) y.Box(-6.2f + i * 3.2f, -4.1f, -5, -5.2f + i * 3.2f, -3.5f, 5, blue, grain: 2);
        y.Round(1, -3.4f, -2.2f, 3.6f, 0, 2.4f, hull, hull);
        y.Round(1, -2.4f, -1.9f, 3.6f, 0, 1.6f, BoatTiles.LampOff, BoatTiles.LampOff);
        const int ring = 12;
        for (int k = 0; k < ring; k++)
        {
            float a = k * MathF.Tau / ring, b = (k + 1.05f) * MathF.Tau / ring;
            y.Spar(new Vector3(-5.6f, 1.5f + MathF.Sin(a) * 4, MathF.Cos(a) * 4), new Vector3(-5.6f, 1.5f + MathF.Sin(b) * 4, MathF.Cos(b) * 4), 0.8f, 2, k % 2 == 0 ? titan : blue);
        }
        foreach (int s in (int[])[1, -1]) y.Box(-6.1f, -3.4f, s * 2.4f - 0.4f, -5.1f, -1.4f, s * 2.4f + 0.4f, titan, grain: 1);
        y.Round(0, -6.6f, -4.6f, 1.5f, 0, 0.9f, BoatTiles.Orange, BoatTiles.Orange);
        for (int k = 0; k < 5; k++)
            y.Add(new(-5.8f, 2.1f, -0.7f, -5.4f, 5, 0.7f, LateTiles.Tile(LateTiles.Hull), RotX: k * 72, Oy: 1.5f, Grain: 1));
    }
}
