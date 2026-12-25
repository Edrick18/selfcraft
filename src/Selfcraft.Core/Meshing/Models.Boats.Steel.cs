using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Dampfboot (Industrie), Elektroboot (Strom) und Tragflügelboot (Moderne).</summary>
public static partial class Models
{
    /// <summary>Nabe des Steuerrads in Pixeln: Sie liegt vor dem Platz dessen, der steuert (<see cref="BoatMotion.HelmCentre"/>).</summary>
    private static Vector3 HelmAt(Shipyard y)
    {
        var seat = y.Def.Seats[0];
        return (new Vector3((float)seat.X, (float)seat.Y, (float)seat.Z) + BoatMotion.HelmCentre) * 16;
    }

    /// <summary>
    /// Steuerrad um seine Nabe; der Kranz läuft durch die Hände (<see cref="BoatMotion.HelmGrip"/>). <paramref name="spokes"/>: Speichen,
    /// bei <paramref name="handles"/> stehen sie als Griffe über den Kranz hinaus.
    /// </summary>
    private static void HelmWheel(Shipyard y, int rim, int hub, int spokes, bool handles)
    {
        const float r = BoatMotion.HelmGrip * 16;
        y.On(BoatMover.Helm, HelmAt(y));
        y.Free();
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI / 4, b = (k + 1.08f) * MathF.PI / 4;
            y.Spar(new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, 0), new Vector3(MathF.Cos(b) * r, MathF.Sin(b) * r, 0), 0.75f, 0.75f, rim);
        }
        for (int k = 0; k < spokes; k++)
        {
            float a = (k + 0.46f) * MathF.Tau / spokes, far = handles ? r + 1.5f : r;
            y.Spar(new Vector3(MathF.Cos(a) * 0.65f, MathF.Sin(a) * 0.65f, 0), new Vector3(MathF.Cos(a) * far, MathF.Sin(a) * far, 0), 0.5f, 0.5f, handles ? rim : hub);
        }
        y.Round(2, -0.7f, 0.7f, 0, 0, 0.9f, hub, hub);
        y.On(BoatMover.Hull);
    }

    /// <summary>Schraube mit drei Flügeln um die Z-Achse, die Nabe zeigt nach hinten.</summary>
    private static void Screw(Shipyard y, BoatMover mover, Vector3 at, float r, int hand)
    {
        y.On(mover, at);
        y.Round(2, -1, 1.3f, 0, 0, r * 0.26f, BoatTiles.Brass, BoatTiles.Brass);
        for (int k = 0; k < 3; k++)
        {
            // Flügel aus zwei Stufen, schräg angestellt wie eine Treppe
            foreach (var (from, to, wide, z) in ((float, float, float, float)[])[(0.15f, 0.6f, 0.62f, 0), (0.5f, 1, 0.8f, 0.15f)])
            {
                float w = wide * r / 2;
                y.Add(new(-w, from * r, -0.55f + z, 0, to * r, 0.05f + z, BoatTiles.Of(BoatTiles.Brass), RotZ: k * 120, Grain: 1));
                y.Add(new(0, from * r, -0.55f + z + hand * 0.45f, w, to * r - 0.2f, 0.05f + z + hand * 0.45f, BoatTiles.Of(BoatTiles.Brass), RotZ: k * 120, Grain: 1));
            }
        }
        y.On(BoatMover.Hull);
    }

    /// <summary>Scheinwerfer: Gehäuse fest, die Linse einmal dunkel und einmal leuchtend.</summary>
    private static void LampAt(Shipyard y, float x, float low, float z, float half, float high, int housing)
    {
        y.Box(x - half, low, z, x + half, low + high, z + 2.6f, housing);
        y.Box(x - half - 0.25f, low - 0.2f, z - 0.35f, x + half + 0.25f, low + 0.5f, z + 0.5f, BoatTiles.Rubber);
        y.Box(x - half - 0.25f, low + high - 0.5f, z - 0.35f, x + half + 0.25f, low + high + 0.2f, z + 0.5f, BoatTiles.Rubber);
        foreach (var (mover, lens) in ((BoatMover, int)[])[(BoatMover.LampOff, BoatTiles.LampOff), (BoatMover.LampOn, BoatTiles.LampOn)])
        {
            y.On(mover);
            y.Box(x - half + 0.25f, low + 0.4f, z - 0.25f, x + half - 0.25f, low + high - 0.4f, z + 0.3f, lens);
            y.On(BoatMover.Hull);
        }
    }

    // ---------------- Dampfboot ----------------

    // mittschiffs eingezogen: In den Nischen laufen die Räder
    private static readonly (float Z, float W)[] SteamLow = [(-50, 1.2f), (-46.8f, 6), (-41.8f, 11), (-33.5f, 13.2f), (-22.6f, 14), (-19, 11.8f), (7, 11.8f), (10.6f, 13.4f), (28, 13.4f), (38.5f, 10.6f), (49.5f, 4.6f)],
        SteamHigh = [(-55.4f, 1.6f), (-51.6f, 7.8f), (-45.4f, 14), (-36, 17), (-23, 17.8f), (-19, 14.2f), (7, 14.2f), (11, 17.2f), (30, 17.2f), (42, 14.6f), (53.6f, 9)];

    /// <summary>Wo die Wellen der Schaufelräder durch die Bordwand gehen.</summary>
    private static readonly Vector3 PaddleShaft = new(16.8f, 11.6f, -6);

    /// <summary>Genieteter Stahl, unten rot; Kessel mit Feuertür vor dem Steuermann, Maschine mit Kurbelwelle, hoher Schornstein, Räder in roten Radkästen.</summary>
    private static void BuildSteamer(Shipyard y)
    {
        const int red = BoatTiles.RivetedRed, steel = BoatTiles.Riveted;
        var hull = new WoodHull(SteamLow, SteamHigh,
            [(0.9f, 3.9f, 0, red), (3.5f, 6.7f, 0.42f, red), (6.3f, 9.5f, 0.7f, red), (9.1f, 12.5f, 0.86f, steel), (12.1f, 15.5f, 0.95f, steel), (15.1f, 18, 1, steel)], 1.1f);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16;

        y.Box(-1, 0, -47, 1, 1.6f, 48.5f, steel, grain: 2);
        y.Spar(new Vector3(0, 0.8f, -46.6f), new Vector3(0, 18.6f, -54.2f), 1.8f, 2.4f, steel);
        y.Spar(new Vector3(0, 0.8f, 47.8f), new Vector3(0, 17.4f, 52.4f), 1.8f, 1.8f, steel);
        foreach (float z in (float[])[-27, 0, 27]) y.Box(-hull.Inner(0, z), 1.4f, z - 0.6f, hull.Inner(0, z), 2.8f, z + 0.6f, steel, grain: 0);
        Spread(y, 0, Ribs(y, hull, [-40, -31, -24, -13, 1, 13, 25, 37], 1.2f, steel));

        var jobs = Planking(y, hull, 5.6f, red);
        jobs.Add(() => Transom(y, hull, 17.8f));
        jobs.Add(() => // Schandeckel aus Winkeleisen, Ankerklüsen
        {
            foreach (int side in (int[])[1, -1])
            {
                y.Strake(LineAt(SteamLow, SteamHigh, 1, -0.35f), side, 17.6f, 18.4f, 1.9f, steel);
                y.Box(side * 9.4f - 1, 13.4f, -50.2f, side * 9.4f + 1, 15.2f, -48.4f, BoatTiles.Brass);
            }
        });
        Spread(y, 1, jobs);

        jobs = [];
        var inside = LineAt(SteamLow, SteamHigh, 0.6f, 1.8f);
        foreach (var (from, to) in ((float, float)[])[(-48, -30), (-30, -6), (-6, 20), (20, 49)])
            jobs.Add(() => y.Boards(Cut(inside, from, to), floor - 0.9f, floor, 3, BoatTiles.Teak, BoatTiles.LogEnd, gap: 0));
        foreach (int side in (int[])[1, -1])
        {
            jobs.Add(() => y.Strake(LineAt(SteamLow, SteamHigh, 1, -0.1f), side, 18.2f, 19.1f, 2.4f, BoatTiles.Teak, end: BoatTiles.LogEnd)); // Handlauf
            jobs.Add(() => // Konsolen, an denen der Radkasten hängt
            {
                foreach (float z in (float[])[-20.2f, 6.6f]) y.Box(System.Math.Min(side * 16.6f, side * 19.1f), 12, z, System.Math.Max(side * 16.6f, side * 19.1f), 14.2f, z + 1.6f, steel, grain: 0);
            });
        }
        jobs.Add(() => y.Box(-8.2f, 18.2f, 51, 8.2f, 19.1f, 54, BoatTiles.Teak, grain: 0));
        jobs.Add(() => // Vordeck mit Poller und Glocke
        {
            var fore = Cut(LineAt(SteamLow, SteamHigh, 0.97f, 1.2f), -999, -45.5f);
            y.Boards(fore, 15.6f, 16.5f, 2.4f, BoatTiles.Teak);
            y.Box(-WidthAt(fore, -46), 14.8f, -46.2f, WidthAt(fore, -46), 16.7f, -45, BoatTiles.Lagging, grain: 0);
            y.Pair(1.6f, 16.4f, -49.4f, 2.8f, 18.9f, -48.2f, steel, grain: 1);
            y.Box(-3.6f, 17.6f, -49.2f, 3.6f, 18.4f, -48.4f, steel, grain: 0);
            y.Free();
            LampAt(y, 0, 19.2f, -50, 1.8f, 3.2f, BoatTiles.Brass);
            y.Box(-0.8f, 18.3f, -49.3f, 0.8f, 19.3f, -48.1f, steel);
        });
        void Bench(float z)
        {
            float w = hull.Inner(3, z) + 0.2f;
            y.Box(-w, bench - 0.9f, z - 2.4f, w, bench, z - 0.1f, BoatTiles.Teak, grain: 0);
            y.Box(-w, bench - 0.9f, z + 0.1f, w, bench, z + 2.4f, BoatTiles.Teak, grain: 0);
            y.Box(-w, bench + 3.2f, z + 3.4f, w, bench + 5.4f, z + 4.1f, BoatTiles.Teak, grain: 0); // Lehne
            foreach (float x in (float[])[-w + 1.2f, 0, w - 1.2f])
            {
                y.Box(x - 0.6f, floor - 0.1f, z - 0.8f, x + 0.6f, bench - 0.8f, z + 0.8f, steel, grain: 1);
                y.Box(x - 0.5f, floor + 1, z + 2.6f, x + 0.5f, bench + 5.2f, z + 3.5f, steel, grain: 1);
            }
        }
        jobs.Add(() => Bench(-22.4f));
        jobs.Add(() => Bench(-36.8f));
        jobs.Add(() => // Platz des Steuermanns
        {
            y.Box(-6.6f, bench - 1, 27.8f, 6.6f, bench, 33, BoatTiles.Teak, grain: 0);
            y.Box(-5.8f, floor - 0.1f, 28.6f, 5.8f, bench - 0.9f, 32.2f, BoatTiles.Lagging, grain: 0);
            y.Box(-6, bench + 3.4f, 34, 6, bench + 5.8f, 34.8f, BoatTiles.Teak, grain: 0);
            y.Pair(4, bench - 0.8f, 33, 5, bench + 5.6f, 34.1f, steel, grain: 1);
        });
        jobs.Add(() => FuelBins(y, floor)); // Kohlenkästen neben dem Kessel
        jobs.Add(() => // Ladung achtern
        {
            CrateAt(y, -5.4f, floor, 41.4f, 3.6f, 6, 4);
            CrateAt(y, 4.6f, floor, 40.6f, 3.2f, 5, -6);
        });
        jobs.Add(() => BarrelAt(y, 1.4f, floor, 46.4f, 2.6f, 6.6f));
        Spread(y, 2, jobs);

        y.At(3, 0);
        SteamPlant(y, floor);
        TillerlessRudder(y, new Vector3(0, 0, 52.4f), 1, 11, 3.2f, steel);

        // zwei schlanke Schornsteine links und rechts, damit der Steuermann dazwischen hindurchsieht; unten ockergelb, oben schwarz mit Krone
        for (int i = 0; i < 4; i++)
        {
            y.At(4, i);
            y.Free();
            var top = Funnels[i % 2];
            float x = top.X, z = top.Z, s = MathF.Sign(x);
            if (i < 2)
            {
                y.Box(System.Math.Min(s * 1.4f, s * 7.6f), floor + 8.4f, z - 1.6f, System.Math.Max(s * 1.4f, s * 7.6f), floor + 11.2f, z + 1.6f, steel, grain: 0); // Rauchkammer
                y.Round(1, floor + 11, 34, x, z, 1.6f, BoatTiles.Funnel);
                foreach (float h in (float[])[floor + 11, 25.6f, 33.4f]) y.Round(1, h, h + 0.8f, x, z, 1.95f, h > 33 ? BoatTiles.Brass : steel);
                continue;
            }
            y.Round(1, 34, top.Y - 0.6f, x, z, 1.6f, steel);
            for (int k = 0; k < 8; k++) // Krone: ein Kranz Zacken, nach außen geneigt
            {
                float a = k * MathF.PI / 4;
                y.Spar(new Vector3(x + MathF.Cos(a) * 1.5f, top.Y - 2.4f, z + MathF.Sin(a) * 1.5f), new Vector3(x + MathF.Cos(a) * 2.6f, top.Y, z + MathF.Sin(a) * 2.6f), 1.1f, 0.5f, steel);
            }
            y.Round(1, top.Y - 3, top.Y - 2.2f, x, z, 2, BoatTiles.Brass);
            y.Spar(new Vector3(x + s, 38, z), new Vector3(s * 13.8f, 19, -13), 0.4f, 0.4f, steel); // Spannseil
            y.Spar(new Vector3(x - s * 1.2f, 40.6f, z), new Vector3(s * 0.5f, 40.6f, z), 0.7f, 0.7f, steel);
            if (i == 3) y.Round(2, z - 0.5f, z + 0.5f, 0, 40.6f, 1.4f, BoatTiles.Brass, BoatTiles.Brass);
        }

        PaddleWheels(y);
        y.Rim = LineAt(SteamLow, SteamHigh, 0.97f, 0.8f);
        y.Lid = 15;
        y.TightStep = 2;
    }

    /// <summary>Kessel mit Feuertür und Armaturen, davor Zylinder und Kurbelwelle, dahinter die Säule mit dem Steuerrad.</summary>
    private static void SteamPlant(Shipyard y, float floor)
    {
        const int steel = BoatTiles.Riveted, brass = BoatTiles.Brass;
        const float r = 4.9f;
        float cy = floor + 5.7f;
        y.Pair(2, floor - 0.1f, 2, 4.6f, floor + 2, 5, steel, grain: 0);
        y.Pair(2, floor - 0.1f, 14, 4.6f, floor + 2, 17, steel, grain: 0);
        y.Round(2, 1.2f, 18, 0, cy, r, BoatTiles.Lagging, steel);
        foreach (float z in (float[])[0.8f, 6.6f, 12, 16.6f]) y.Round(2, z, z + 1, 0, cy, r + 0.3f, brass);
        y.Round(2, 17.6f, 18.4f, 0, cy, r - 0.3f, steel, steel);
        // Feuertür: außen Rahmen, darin Glut oder Asche, davor drei Roststäbe
        y.Box(-2.9f, floor + 1.4f, 18.2f, 2.9f, floor + 2.3f, 19.2f, steel);
        y.Box(-2.9f, floor + 5.9f, 18.2f, 2.9f, floor + 6.8f, 19.2f, steel);
        y.Pair(2.1f, floor + 1.85f, 18.2f, 3, floor + 6.3f, 19.2f, steel);
        foreach (var (mover, tile) in ((BoatMover, int)[])[(BoatMover.FireOut, BoatTiles.Pitch), (BoatMover.FireLit, BoatTiles.Ember)])
        {
            y.On(mover);
            y.Box(-2.25f, floor + 2, 18.1f, 2.25f, floor + 6.1f, 18.8f, tile);
            y.On(BoatMover.Hull);
        }
        foreach (float x in (float[])[-1.1f, 0, 1.1f]) y.Box(x - 0.2f, floor + 2.2f, 18.6f, x + 0.2f, floor + 6, 19, steel, grain: 1);
        // Wasserstand, Druckmesser, Pfeife und Sicherheitsventil
        y.Box(2.5f, floor + 7, 18.3f, 3.1f, floor + 9.8f, 18.9f, BoatTiles.LampOff);
        y.Free();
        SteamGauge(y, floor);
        y.Round(1, cy + r - 0.4f, cy + r + 2.4f, 0, 10, 1.1f, brass);
        y.Round(1, cy + r + 2, cy + r + 2.8f, 0, 10, 1.5f, steel);
        y.Round(1, cy + r - 0.4f, cy + r + 3.2f, 1.8f, 14.6f, 0.5f, brass);
        y.Round(1, cy + r + 2.4f, cy + r + 3.6f, 1.8f, 14.6f, 0.8f, brass);
        y.Free(false);
        // Maschine: Grundplatte, liegender Zylinder mit Schieberkasten, Lagerböcke der Welle
        y.Box(-5, floor - 0.1f, -14, 5, floor + 1, 0.4f, steel, grain: 2);
        y.Round(2, -4.8f, 0.4f, 0, floor + 3.6f, 2.2f, BoatTiles.RivetedRed, brass);
        y.Box(1.7f, floor + 3.6f, -4, 3.6f, floor + 6, -0.6f, steel);
        y.Spar(new Vector3(2.6f, floor + 5.8f, -1.4f), new Vector3(2.6f, cy + 3, 2), 0.8f, 0.8f, brass); // Dampfrohr
        foreach (int s in (int[])[1, -1])
        {
            y.Box(s * 4.6f - 1, floor + 0.8f, PaddleShaft.Z - 1.4f, s * 4.6f + 1, PaddleShaft.Y + 1.2f, PaddleShaft.Z + 1.4f, steel, grain: 1);
            y.Box(s * 4.6f - 1.2f, PaddleShaft.Y - 0.9f, PaddleShaft.Z - 1.6f, s * 4.6f + 1.2f, PaddleShaft.Y + 0.9f, PaddleShaft.Z + 1.6f, brass);
        }
        y.On(BoatMover.Crank, PaddleShaft with { X = 0 });
        y.Pair(1.3f, -0.6f, -0.6f, 14.8f, 0.6f, 0.6f, steel, grain: 0);
        y.Pair(1.1f, -3, -0.8f, 2, 1, 0.8f, BoatTiles.RivetedRed, grain: 1);  // Wangen
        y.Box(-1.8f, -2.9f, -0.5f, 1.8f, -1.9f, 0.5f, brass, grain: 0);         // Zapfen
        y.Pair(7.4f, -3.4f, -0.9f, 8.5f, 3.4f, 0.9f, BoatTiles.RivetedRed, grain: 1); // Schwungrad aus gekreuzten Balken
        y.Pair(7.5f, -0.9f, -3.4f, 8.4f, 0.9f, 3.4f, BoatTiles.RivetedRed, grain: 2);
        y.On(BoatMover.Hull);
        var hub = HelmAt(y);
        y.Free();
        y.Spar(new Vector3(0, floor - 0.1f, hub.Z - 2.2f), new Vector3(0, hub.Y - 0.8f, hub.Z - 1.1f), 1.3f, 1.3f, brass);
        y.Box(-1.8f, floor - 0.05f, hub.Z - 3.4f, 1.8f, floor + 0.7f, hub.Z - 0.8f, steel);
        HelmWheel(y, BoatTiles.Lagging, brass, 8, true);
    }

    /// <summary>Ruderblatt ohne Pinne, hinter dem Heck; <paramref name="chord"/> lang.</summary>
    private static void TillerlessRudder(Shipyard y, Vector3 pivot, float low, float high, float chord, int tile)
    {
        y.On(BoatMover.Rudder, pivot);
        y.Box(-0.5f, low, -0.5f, 0.5f, high, 0.7f, BoatTiles.Riveted, grain: 1);
        y.Box(-0.4f, low + 0.2f, 0.5f, 0.4f, high - 1.4f, chord, tile, grain: 1);
        y.On(BoatMover.Hull);
    }

    /// <summary>Schaufelräder und Radkästen in acht Stücken: Naben und Kränze, dreimal Schaufeln, der Bogen, der Fächer und das Dach des Kastens.</summary>
    private static void PaddleWheels(Shipyard y)
    {
        const int red = BoatTiles.RivetedRed, step = 5, arms = 8;
        const float half = 2.1f, r = PaddleWheelRadius;
        foreach (int side in (int[])[1, -1])
        {
            y.On(side > 0 ? BoatMover.WheelRight : BoatMover.WheelLeft, PaddleShaft with { X = side * PaddleShaft.X });
            y.At(step, 0);
            y.Round(0, -half - 0.2f, half + 0.2f, 0, 0, 1.7f, BoatTiles.Riveted, BoatTiles.Brass);
            foreach (float x in (float[])[-half + 0.3f, half - 0.3f])
                for (int k = 0; k < arms; k++)
                {
                    y.Add(new(x - 0.35f, 0.8f, -0.45f, x + 0.35f, r - 0.6f, 0.45f, BoatTiles.Of(BoatTiles.Riveted), RotX: k * 360f / arms, Grain: 1));
                    float a = k * MathF.Tau / arms, b = (k + 1.02f) * MathF.Tau / arms, w = r * 0.76f; // Kranz
                    y.Spar(new Vector3(x, MathF.Cos(a) * w, MathF.Sin(a) * w), new Vector3(x, MathF.Cos(b) * w, MathF.Sin(b) * w), 0.55f, 0.8f, red);
                }
            for (int k = 0; k < arms; k++)
            {
                y.At(step, 1 + k % 3);
                y.Add(new(-half, r - 4.2f, -0.55f, half, r, 0.1f, BoatTiles.Of(BoatTiles.Lagging), RotX: k * 360f / arms, Grain: 0, Du: k * 0.17f));
            }
            y.On(BoatMover.Hull);
            float outer = side * 19.4f, inner = side * 14.7f, cy = PaddleShaft.Y, cz = PaddleShaft.Z;
            const float shell = r + 1.2f;
            const int segments = 9;
            for (int k = 0; k < segments; k++) // Bogen über dem Rad, abwechselnd auf zwei Stücke
            {
                y.At(step, 4 + (k % 2 == 0 ? 0 : 1));
                y.Free();
                float a = MathF.PI * (0.06f + 0.88f * k / segments), b = MathF.PI * (0.06f + 0.88f * (k + 1.03f) / segments);
                var from = new Vector3((outer + inner) / 2, cy + MathF.Sin(a) * shell, cz + MathF.Cos(a) * shell);
                var to = new Vector3((outer + inner) / 2, cy + MathF.Sin(b) * shell, cz + MathF.Cos(b) * shell);
                y.Spar(from, to, 5.2f, 0.8f, red);
            }
            y.At(step, 6); // Fächer auf der Außenseite: Dazwischen sieht man das Rad laufen
            y.Free();
            for (int k = 0; k < 7; k++)
            {
                float a = MathF.PI * (0.08f + 0.84f * k / 6);
                y.Spar(new Vector3(outer, cy + 3 * MathF.Sin(a) + 1.4f, cz + 3 * MathF.Cos(a)), new Vector3(outer, cy + MathF.Sin(a) * shell, cz + MathF.Cos(a) * shell), 0.7f, 1.5f, BoatTiles.Cream);
            }
            y.At(step, 7);
            y.Free();
            float o0 = System.Math.Min(outer - 0.55f, outer + 0.55f), o1 = System.Math.Max(outer - 0.55f, outer + 0.55f);
            y.Box(o0, cy + 0.4f, cz - shell - 0.6f, o1, cy + 2.2f, cz + shell + 0.6f, red, grain: 2); // Schwelle
            y.Round(0, o0 - 0.15f, o1 + 0.15f, cy + 2.6f, cz, 2.6f, BoatTiles.Brass, BoatTiles.Brass);
            y.Box(System.Math.Min(outer, inner), cy + shell - 0.2f, cz - 3.4f, System.Math.Max(outer, inner), cy + shell + 0.9f, cz + 3.4f, BoatTiles.Teak, grain: 2);
        }
    }

    // ---------------- Elektroboot ----------------

    private static readonly (float Z, float W)[] ElectricLow = [(-34, 0.9f), (-28, 3.8f), (-19, 7.8f), (-7, 10.4f), (11, 10.9f), (23, 10.4f), (31, 8.6f), (35.4f, 7)],
        ElectricHigh = [(-39.6f, 1), (-33, 6.4f), (-22, 11.6f), (-8, 14.2f), (12, 14.7f), (24, 13.9f), (33, 11), (38, 9)];

    /// <summary>Weiß und glatt mit türkisem Boden und Zierstreifen, Teakdeck, Polster, Akku im Mitteltunnel, Motor offen im Heck.</summary>
    private static void BuildElectric(Shipyard y)
    {
        const int white = BoatTiles.White, tint = BoatTiles.Turquoise;
        var hull = new WoodHull(ElectricLow, ElectricHigh, [(0.7f, 3.3f, 0, tint), (3, 5.9f, 0.52f, tint), (5.6f, 9, 0.84f, white), (8.7f, 12.6f, 1, white)], 1);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16, driver = (float)y.Def.Seats[0].X * 16;

        y.Box(-0.9f, 0, -32, 0.9f, 1.4f, 35.6f, BoatTiles.Riveted, grain: 2);
        y.Spar(new Vector3(0, 0.7f, -31.6f), new Vector3(0, 12.9f, -38.6f), 1.5f, 1.8f, white);
        foreach (var rib in Ribs(y, hull, [-22, -8, 6, 20, 31], 1, BoatTiles.Riveted)) rib();

        var jobs = Planking(y, hull, 5.6f, tint);
        jobs.Add(() => Transom(y, hull, 12.4f));
        jobs.Add(() => // Zierstreifen und Scheuerleiste
        {
            foreach (int side in (int[])[1, -1])
            {
                y.Strake(LineAt(ElectricLow, ElectricHigh, 1, -0.2f), side, 10, 10.9f, 0.6f, tint);
                y.Strake(LineAt(ElectricLow, ElectricHigh, 1, -0.35f), side, 12.3f, 13.1f, 1.7f, BoatTiles.Rubber);
            }
            y.Box(-9.2f, 12.3f, 36.4f, 9.2f, 13.1f, 38.4f, BoatTiles.Rubber, grain: 0);
        });
        Spread(y, 0, jobs);

        jobs = [];
        var inside = LineAt(ElectricLow, ElectricHigh, 0.5f, 1.4f);
        jobs.Add(() => y.Boards(Cut(inside, -12, 12), floor - 0.8f, floor, 3, BoatTiles.Teak, gap: 0));
        jobs.Add(() => y.Boards(Cut(inside, 12, 36.5f), floor - 0.8f, floor, 3, BoatTiles.Teak, gap: 0));
        var deck = LineAt(ElectricLow, ElectricHigh, 1, 1.1f);
        jobs.Add(() => y.Boards(Cut(deck, -999, -20), 11.9f, 12.8f, 3, BoatTiles.Teak));
        jobs.Add(() => y.Boards(Cut(deck, -20, -8), 11.9f, 12.8f, 3, BoatTiles.Teak));
        jobs.Add(() => // Armaturenbrett quer, vor dem Fahrer höher
        {
            float w = WidthAt(deck, -8) - 0.4f;
            y.Box(-w, 11.4f, -8.4f, w, 13.3f, -6.6f, white, grain: 0);
            y.Box(-w, floor + 3.4f, -8.2f, w, 11.6f, -7, white, grain: 0);
            y.Box(-w + 0.4f, 9, -7.1f, w - 0.4f, 9.8f, -6.7f, tint, grain: 0);
        });
        void Seats(float z)
        {
            foreach (float x in (float[])[-6.2f, 6.2f])
            {
                y.Box(x - 3.7f, floor - 0.1f, z - 3, x + 3.7f, bench - 1.6f, z + 3, white, grain: 0);
                y.Box(x - 4, bench - 1.7f, z - 3.5f, x + 4, bench, z + 2.9f, BoatTiles.Cushion, grain: 0);
                y.Box(x - 4, bench - 0.4f, z + 2.8f, x + 4, 14.2f, z + 4.4f, BoatTiles.Cushion, grain: 0);
                y.Box(x - 4.15f, 13.4f, z + 2.6f, x + 4.15f, 14.35f, z + 4.6f, tint, grain: 0);
            }
        }
        jobs.Add(() => Seats((float)y.Def.Seats[0].Z * 16));
        jobs.Add(() => Seats((float)y.Def.Seats[2].Z * 16));
        jobs.Add(() => // Steuerstand
        {
            var hub = HelmAt(y);
            y.Free();
            y.Box(driver - 4.4f, 12.6f, -9.4f, driver + 4.4f, 15.2f, -6.2f, white, grain: 0);
            y.Box(driver - 4.7f, 15, -9.8f, driver + 4.7f, 15.8f, -5.9f, tint, grain: 0);
            y.Box(driver - 3.6f, 13, -6.3f, driver - 0.2f, 14.8f, -5.95f, BoatTiles.Display);
            y.Box(driver + 1, 13.4f, -6.3f, driver + 3.4f, 14.2f, -5.9f, BoatTiles.LampOff);
            y.Free();
            y.Spar(new Vector3(driver, 12.2f, -7), new Vector3(driver, hub.Y - 0.4f, hub.Z - 0.8f), 1.1f, 1.1f, BoatTiles.Rubber);
            ChargePanel(y, driver, 15.8f, -7.4f, white, tint);
            HelmWheel(y, BoatTiles.Rubber, BoatTiles.LampOff, 3, false);
        });
        jobs.Add(() => // Reling am Bug und Scheinwerfer
        {
            y.Free();
            foreach (int s in (int[])[1, -1])
            {
                Vector3 a = new(s * 10.6f, 16.4f, -20), b = new(s * 5.4f, 16.6f, -32.6f), c = new(s * 0.6f, 16.8f, -37.4f);
                y.Spar(new Vector3(s * 11.4f, 12.8f, -17.4f), a, 0.6f, 0.6f, BoatTiles.LampOff);
                y.Spar(a, b, 0.6f, 0.6f, BoatTiles.LampOff);
                y.Spar(b, c, 0.6f, 0.6f, BoatTiles.LampOff);
                y.Box(b.X - 0.3f, 12.6f, b.Z - 0.3f, b.X + 0.3f, 16.6f, b.Z + 0.3f, BoatTiles.LampOff, grain: 1);
            }
            LampAt(y, 0, 13.2f, -34.4f, 1.9f, 2.8f, white);
            y.Box(-0.7f, 12.7f, -33.6f, 0.7f, 13.4f, -32.4f, BoatTiles.Rubber);
        });
        jobs.Add(() => // Klampen und eine Staukiste im Heck
        {
            foreach (float z in (float[])[-24, 30]) y.Pair(WidthAt(deck, z) - 1.6f, 13, z - 1.3f, WidthAt(deck, z) - 0.9f, 13.7f, z + 1.3f, BoatTiles.LampOff, grain: 2);
            y.Pair(5, floor - 0.1f, 27.6f, 8.6f, floor + 5.6f, 33.6f, white, grain: 2);
            y.Pair(4.8f, floor + 5.4f, 27.3f, 8.8f, floor + 6.2f, 33.9f, BoatTiles.Teak, grain: 2);
        });
        Spread(y, 1, jobs);

        // Motor: Gehäuse mit Kühlrippen auf einem Bock, die Welle geht schräg hinaus
        y.At(2, 0);
        y.Box(-2.6f, floor - 0.1f, 27.6f, 2.6f, floor + 1, 34.4f, BoatTiles.Riveted, grain: 2);
        y.Round(2, 27.8f, 34, 0, floor + 3.8f, 2.7f, tint, BoatTiles.Riveted);
        for (int i = 0; i < 5; i++) y.Round(2, 28.6f + i * 1.05f, 29.1f + i * 1.05f, 0, floor + 3.8f, 3.05f, BoatTiles.Riveted);
        y.Round(2, 26.8f, 28, 0, floor + 3.8f, 1.3f, BoatTiles.LampOff);
        y.Box(-1.1f, floor + 6.2f, 30, 1.1f, floor + 7.4f, 32.6f, BoatTiles.Riveted);
        TillerlessRudder(y, new Vector3(0, 0, 38.4f), 0.4f, 9.6f, 1.9f, tint);

        // Kabel: acht Stücke Kupfer vom Steuerstand durch den Boden zum Motor
        for (int i = 0; i < 8; i++)
        {
            y.At(3, i);
            float z0 = -6.4f + i * 4.3f, z1 = z0 + 4.4f;
            y.Pair(2.35f, floor - 0.1f, z0, 3.05f, floor + 0.65f, z1, BoatTiles.Orange, grain: 2);
            y.Pair(2.2f, floor - 0.05f, z0 + 1.7f, 3.2f, floor + 0.85f, z0 + 2.4f, BoatTiles.Rubber);
            if (i == 7) foreach (int s in (int[])[1, -1]) y.Spar(new Vector3(s * 2.7f, floor + 0.3f, 28), new Vector3(s * 0.7f, floor + 7, 30.4f), 0.7f, 0.7f, BoatTiles.Orange);
            if (i == 0) foreach (int s in (int[])[1, -1]) y.Spar(new Vector3(s * 2.7f, floor + 0.3f, -6), new Vector3(s * 2.7f, floor + 4.4f, -6.8f), 0.7f, 0.7f, BoatTiles.Orange);
        }

        // Akku: der Kasten im Mitteltunnel, oben Pole und Ladestand
        y.At(4, 0);
        y.Box(-2, floor - 0.1f, 0.6f, 2, floor + 4.6f, 12.4f, BoatTiles.Riveted, grain: 2);
        y.Box(-2.2f, floor + 4.4f, 0.3f, 2.2f, floor + 5.3f, 12.7f, tint, grain: 2);
        foreach (float z in (float[])[3, 9]) y.Box(-2.15f, floor + 0.6f, z, 2.15f, floor + 3.6f, z + 1.2f, BoatTiles.Rubber);
        y.Box(-1.4f, floor + 5.2f, 5, 1.4f, floor + 5.6f, 7.8f, BoatTiles.Display);
        y.Pair(0.5f, floor + 5.2f, 1.2f, 1.5f, floor + 6.1f, 2.2f, BoatTiles.Brass);
        ShoreSockets(y);

        y.At(5, 0);
        y.Round(2, 33, 36.3f, 0, 2.6f, 0.45f, BoatTiles.LampOff);
        Screw(y, BoatMover.Propeller, new Vector3(0, 2.6f, 37.2f), 2.4f, 1);

        y.Rim = LineAt(ElectricLow, ElectricHigh, 0.92f, 0.8f);
        y.Lid = 11.5f;
        y.TightStep = 1;
    }

    // ---------------- Tragflügelboot ----------------

    private static readonly (float Z, float W)[] FoilLow = [(-38, 0.8f), (-30, 3.4f), (-19, 7), (-6, 9.6f), (12, 10.2f), (27, 9.8f), (36, 8.2f), (41, 7)],
        FoilHigh = [(-46, 0.9f), (-37, 6), (-24, 11.2f), (-8, 14.2f), (12, 14.8f), (26, 14.2f), (36, 11.4f), (43.6f, 8.8f)];

    /// <summary>
    /// Schwarze Kohlefaser mit orangem Band, flacher Bug, getönte Scheibe, Spoiler; unter dem schmalen Rumpf zwei Paar Flügel an Stelzen,
    /// auf denen es bei Tempo über dem Wasser läuft.
    /// </summary>
    private static void BuildFoil(Shipyard y)
    {
        const int carbon = BoatTiles.Carbon, orange = BoatTiles.Orange;
        const float bottom = 3.2f; // darunter ist Platz für die Flügel
        var hull = new WoodHull(FoilLow, FoilHigh, [(bottom, 5.6f, 0, carbon), (5.3f, 7.9f, 0.45f, carbon), (7.6f, 10.2f, 0.76f, carbon), (9.9f, 11.7f, 0.92f, orange), (11.4f, 14, 1, carbon)], 1);
        float floor = (float)y.Def.Seats[0].Y * 16, bench = floor + BoatMotion.Bench * 16, driver = (float)y.Def.Seats[0].X * 16;

        y.Box(-0.9f, bottom - 0.4f, -36, 0.9f, bottom + 0.9f, 41, BoatTiles.Riveted, grain: 2);
        y.Spar(new Vector3(0, bottom, -35.6f), new Vector3(0, 13.8f, -44.8f), 1.4f, 1.8f, carbon);
        foreach (var rib in Ribs(y, hull, [-25, -11, 3, 17, 31], 1, BoatTiles.Riveted)) rib();

        var jobs = Planking(y, hull, 4.8f, carbon, bottom);
        jobs.Add(() => Transom(y, hull, 13.8f));
        var deck = LineAt(FoilLow, FoilHigh, 1, 0.8f);
        jobs.Add(() => // Vordeck in Stufen, in der Mitte ein oranger Streifen
        {
            y.Boards(Cut(deck, -999, -13), 13.2f, 14.1f, 4.6f, carbon);
            y.Box(-1.6f, 14, -42.6f, 1.6f, 14.5f, -15, orange, grain: 2);
            y.Pair(3.4f, 14, -30, 7.4f, 14.9f, -15, carbon, grain: 2);
            y.Pair(4.2f, 14.8f, -26.6f, 6.6f, 15.3f, -19.4f, BoatTiles.Rubber, grain: 0); // Lufteinlässe
        });
        var inside = LineAt(FoilLow, FoilHigh, 0.5f, 1.4f);
        jobs.Add(() => y.Boards(Cut(inside, -14, 39), floor - 0.8f, floor, 4.6f, BoatTiles.Rubber));
        void Seats(float z, int row)
        {
            foreach (float x in (float[])[-6.2f, 6.2f])
            {
                y.Box(x - 3.4f, floor - 0.1f, z - 2.6f, x + 3.4f, bench - 1.4f, z + 3, carbon, grain: 0);
                y.Box(x - 3.9f, bench - 1.5f, z - 3.6f, x + 3.9f, bench, z + 3, BoatTiles.Cushion, grain: 0);
                foreach (int s in (int[])[1, -1]) y.Box(x + s * 3.5f - 0.6f, bench - 0.3f, z - 2.8f, x + s * 3.5f + 0.6f, bench + 1.2f, z + 3.2f, orange, grain: 2); // Seitenwangen
                y.Box(x - 3.6f, bench - 0.3f, z + 2.9f, x + 3.6f, 15.4f, z + 4.5f, BoatTiles.Cushion, grain: 0);
                y.Box(x - 2, 15.2f, z + 3, x + 2, row == 0 ? 15.95f : 15.9f, z + 4.3f, orange, grain: 0);
            }
        }
        jobs.Add(() => Seats((float)y.Def.Seats[0].Z * 16, 0));
        jobs.Add(() => Seats((float)y.Def.Seats[2].Z * 16, 1));
        jobs.Add(() => // Achterdeck mit Lüftungsschlitzen über den Motoren
        {
            y.Boards(Cut(deck, 27.4f, 999), 13, 13.9f, 4.6f, carbon);
            for (int i = 0; i < 4; i++) y.Pair(2.4f, 13.7f, 30 + i * 2.2f, 7, 14.3f, 31.1f + i * 2.2f, BoatTiles.Rubber, grain: 0);
            float w = WidthAt(deck, 27.4f);
            y.Box(-w, floor - 0.1f, 27, w, 13.2f, 28, carbon, grain: 0);
        });
        Spread(y, 0, jobs);

        // Tragflügel: vorn zwei Stelzen mit breitem Flügel und aufgestellten Spitzen, hinten eine Stelze je Schraube
        y.On(BoatMover.Foils);
        y.At(1, 0);
        y.Pair(6.2f, 0.4f, -17.6f, 7.2f, bottom + FoilDrop + 1.6f, -14, orange, grain: 1);
        y.At(1, 1);
        y.Box(-8.4f, 0.15f, -18.4f, 8.4f, 0.95f, -13.4f, carbon, grain: 0);
        y.At(1, 2);
        y.Pair(8.2f, 0.2f, -17.6f, 13.2f, 0.9f, -13.8f, carbon, grain: 0);
        y.Pair(13, 0.2f, -17, 14, 3.4f, -14, orange, grain: 1);
        y.At(1, 3);
        y.Pair(5.6f, 0.4f, 28.3f, 6.6f, bottom + FoilDrop + 1.6f, 30.8f, orange, grain: 1);
        y.At(1, 4);
        y.Box(-7.4f, 0.15f, 26.4f, 7.4f, 0.95f, 31, carbon, grain: 0);
        y.At(1, 5);
        y.Pair(7.2f, 0.2f, 27, 11.6f, 0.9f, 30.6f, carbon, grain: 0);
        y.Pair(11.4f, 0.2f, 27.4f, 12.4f, 3, 30.4f, orange, grain: 1);
        y.On(BoatMover.Hull);

        foreach (int s in (int[])[1, -1]) // Motoren im Heck, darunter die Gondeln der Schrauben
        {
            int piece = s > 0 ? 0 : 1;
            y.At(2, piece);
            y.Round(2, 29, 37, s * 4.2f, floor + 3.6f, 2.5f, orange, BoatTiles.Riveted);
            for (int i = 0; i < 4; i++) y.Round(2, 30 + i * 1.7f, 30.6f + i * 1.7f, s * 4.2f, floor + 3.6f, 2.85f, BoatTiles.Riveted);
            y.Box(s * 4.2f - 1.6f, floor - 0.1f, 29.4f, s * 4.2f + 1.6f, floor + 1.4f, 36.6f, BoatTiles.Riveted, grain: 2);
            y.Box(s * 7.6f - 0.5f, 13.6f, 36, s * 7.6f + 0.5f, 15.2f, 41, orange, grain: 2); // Finnen auf dem Achterdeck
            y.At(3, piece);
            float a = s > 0 ? 0.2f : -2.1f;
            y.Box(a, floor - 0.1f, 0, a + 1.9f, floor + 4.4f, 13, BoatTiles.Riveted, grain: 2);
            y.Box(a - 0.1f, floor + 4.2f, -0.3f, a + 2, floor + 5, 13.3f, orange, grain: 2);
            y.Box(a + 0.45f, floor + 4.9f, 2, a + 1.45f, floor + 5.3f, 8, BoatTiles.Display);
            y.At(4, piece);
            y.On(BoatMover.Foils);
            y.Round(2, 27.6f, 34.4f, s * 5.9f, 1.9f, 0.95f, BoatTiles.LampOff);
            Screw(y, s > 0 ? BoatMover.Propeller : BoatMover.PropellerLeft, new Vector3(s * 5.9f, 1.9f, 35), 1.9f, s);
        }
        y.At(2, 0);
        TillerlessRudder(y, new Vector3(0, 0, 43.9f), 0.3f, 11, 2.2f, carbon);
        foreach (float h in (float[])[4, 9.4f]) y.Box(-0.9f, h, 40.6f, 0.9f, h + 0.9f, 44.8f, BoatTiles.Riveted, grain: 2); // Führung

        FoilScreen(y);

        // Steuerung: Pult mit Schirm und Rad, Scheinwerfer im Bug, Spoiler mit Antenne
        y.At(6, 0);
        var hub = HelmAt(y);
        float wide = WidthAt(deck, -9) - 0.6f;
        y.Box(-wide, 9.6f, -11.6f, wide, 13.8f, -8.4f, carbon, grain: 0);
        y.Box(driver - 4.6f, 13.6f, -11, driver + 4.6f, 15.6f, -7.8f, carbon, grain: 0);
        y.Box(driver - 4.9f, 15.4f, -11.4f, driver + 4.9f, 15.95f, -7.4f, orange, grain: 0);
        y.Box(driver - 4, 13.8f, -7.9f, driver + 4, 15.3f, -7.5f, BoatTiles.Display);
        y.Box(-1.6f, 13.7f, -11, 1.6f, 14.6f, -8.8f, BoatTiles.Rubber);
        y.Box(3, 11, -8.5f, 9, 13, -8.1f, BoatTiles.Display);
        y.Free();
        y.Spar(new Vector3(driver, 12.6f, -8.8f), new Vector3(driver, hub.Y - 0.4f, hub.Z - 0.8f), 1.1f, 1.1f, BoatTiles.Riveted);
        ChargePanel(y, driver, 15.95f, -9, carbon, orange);
        ShoreSockets(y);
        HelmWheel(y, BoatTiles.Rubber, orange, 3, false);
        y.Free();
        LampAt(y, 5.4f, 14.7f, -31.4f, 1.6f, 1.6f, carbon);
        LampAt(y, -5.4f, 14.7f, -31.4f, 1.6f, 1.6f, carbon);
        y.Pair(9.2f, 13.6f, 34, 10.2f, 21.6f, 37, carbon, grain: 1);
        y.Box(-11, 21.2f, 33.4f, 11, 22.2f, 37.8f, orange, grain: 0);
        y.Box(-0.3f, 22, 35, 0.3f, 29, 35.6f, BoatTiles.Rubber, grain: 1);

        y.Rim = LineAt(FoilLow, FoilHigh, 0.9f, 0.8f);
        y.Lid = 12;
        y.TightStep = 1;
    }

    /// <summary>Windschutzscheibe in vier Stücken: zwei schräge vorn, zwei an den Seiten, in schmalen Rahmen.</summary>
    private static void FoilScreen(Shipyard y)
    {
        int glass = Foreign(Glazing.Tile(Glazing.TileGlass));
        const float low = 13.9f, high = 21.4f, front = -14.4f, back = -9.6f;
        foreach (int s in (int[])[1, -1])
        {
            y.At(5, s > 0 ? 0 : 1);
            y.Free();
            y.Spar(new Vector3(s * 5.6f, low, front), new Vector3(s * 5.6f, high, back), 10.4f, 0.4f, glass);
            y.Spar(new Vector3(s * 11.2f, low - 0.3f, front), new Vector3(s * 11.2f, high + 0.2f, back), 0.8f, 0.8f, BoatTiles.Carbon);
            y.Box(System.Math.Min(0, s * 11.4f), high, back - 0.5f, System.Math.Max(0, s * 11.4f), high + 0.7f, back + 0.5f, BoatTiles.Carbon, grain: 0);
            if (s > 0) y.Spar(new Vector3(0, low - 0.3f, front), new Vector3(0, high + 0.2f, back), 0.6f, 0.7f, BoatTiles.Carbon);
            y.At(5, s > 0 ? 2 : 3);
            y.Free();
            y.Spar(new Vector3(s * 11.5f, (low + high) / 2 - 0.4f, back + 0.2f), new Vector3(s * 13.3f, (low + high) / 2 - 1.4f, 3.6f), 0.4f, 6, glass);
            y.Spar(new Vector3(s * 11.3f, high + 0.3f, back - 0.2f), new Vector3(s * 13.3f, high - 2.4f, 4), 0.8f, 0.7f, BoatTiles.Carbon);
            y.Spar(new Vector3(s * 13.3f, high - 2.1f, 3.8f), new Vector3(s * 13.5f, low - 0.2f, 5), 0.8f, 0.7f, BoatTiles.Carbon);
        }
    }
}
