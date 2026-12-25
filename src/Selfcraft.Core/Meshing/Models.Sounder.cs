using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Wo das Echolot in einem Boot sitzt: Mitte der Scheibe in Pixeln im Rahmen des Boots, Drehung um die Hochachse und Neigung nach hinten (Bogenmaß).
/// </summary>
public readonly record struct SounderPlace(Vector3 At, float Yaw, float Tilt)
{
    /// <summary>Rechts, oben und zum Betrachter hin, von der Scheibe aus.</summary>
    public Vector3 Turn(Vector3 v) => Vector3.Transform(Vector3.Transform(v, Quaternion.CreateFromAxisAngle(Vector3.UnitX, Tilt)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw));
}

/// <summary>
/// Echolot (<see cref="Sounder"/>): Kasten mit Scheibe, Sonnenblende und zwei Drehknöpfen in einem Bügel. Am Boot steht er rechts vor dem, der steuert,
/// jedes Boot hat dafür seinen eigenen Fuß; als Gegenstand liegen Kabel und Geber daneben.
/// </summary>
public static partial class Models
{
    /// <summary>Breite und Höhe der Scheibe (Pixel), im Verhältnis des Bilds (<see cref="SounderScreen"/>).</summary>
    public const float SounderWide = 6.4f, SounderHigh = SounderWide * SounderScreen.Rows / SounderScreen.Columns;

    private static readonly IReadOnlyList<ModelBox>?[] SounderBoats = new IReadOnlyList<ModelBox>?[Boats.All.Length];
    private static IReadOnlyList<ModelBox>? _sounderItem;

    /// <summary>Augen dessen, der steuert, im Rahmen des Boots (Pixel).</summary>
    public static Vector3 HelmsmanEye(BoatDef def)
    {
        var seat = def.Seats[0];
        return new Vector3((float)seat.X, (float)(seat.Y + PlayerBody.EyeHeight) - BoatMotion.SeatDrop, (float)seat.Z) * 16;
    }

    public static SounderPlace SounderAt(BoatKind kind)
    {
        var (off, yaw, tilt) = kind switch
        {
            BoatKind.Trawler => (new Vector3(6.1f, -5.8f, -9.6f), 25, 24), // unter der Leine der Winde hindurch
            BoatKind.Steamer => (new Vector3(7.2f, -4, -10.8f), 30, 16),
            BoatKind.Electric => (new Vector3(6.4f, -4.2f, -8.2f), 20, 18), // vor der Ladeanzeige auf dem Pult
            _ => (new Vector3(6.4f, -4.5f, -8.2f), 20, 18), // ebenso; die Scheibe des Tragflügelboots lässt auch nicht mehr Platz
        };
        return new SounderPlace(HelmsmanEye(Boats.Get(kind)) + off, -yaw * MathF.PI / 180, -tilt * MathF.PI / 180);
    }

    /// <summary>Das Gerät mit seinem Fuß, wie es in diesem Boot steht (Pixel, Rahmen des Boots).</summary>
    public static IReadOnlyList<ModelBox> SounderIn(BoatKind kind)
    {
        lock (Lock)
        {
            if (SounderBoats[(int)kind] is { } known) return known;
            var y = new Shipyard(kind);
            var at = SounderAt(kind);
            SounderBody(y, at, Sounder.TileGlass);
            float x = at.At.X, bar = at.At.Y - SounderBar, z = at.At.Z;
            int metal = Foreign(Harbor.TileOf(Sounder.TileBracket)), cable = Foreign(Harbor.TileOf(Sounder.TileCable));
            var foot = at.At + Vector3.Transform(new Vector3(0.8f, 0, -1.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, at.Yaw));
            switch (kind)
            {
                case BoatKind.Trawler: // auf dem Dach des Deckshauses, hinter der Schiene der Schot
                {
                    const float post = 6.1f;
                    y.Box(post - 2.2f, 19.85f, 23.3f, post + 2.2f, 20.6f, 25.4f, metal, grain: 0);
                    y.Round(1, 20.4f, bar + 0.1f, post, 24.4f, 0.9f, metal, metal);
                    y.Box(post - 0.75f, bar - 0.7f, MathF.Min(23.9f, foot.Z - 0.6f), foot.X + 0.7f, bar + 0.05f, MathF.Max(24.9f, foot.Z + 0.6f), metal);
                    y.Spar(new Vector3(post + 1.5f, 20.4f, 23.7f), new Vector3(foot.X + 1, bar + 0.6f, foot.Z - 1.6f), 0.5f, 0.5f, cable);
                    break;
                }
                case BoatKind.Steamer: // Säule neben dem Kessel
                {
                    float floor = (float)Boats.Get(kind).Seats[0].Y * 16;
                    y.Box(foot.X - 1.7f, floor - 0.1f, foot.Z - 1.7f, foot.X + 1.7f, floor + 0.6f, foot.Z + 1.7f, BoatTiles.Riveted);
                    y.Round(1, floor + 0.4f, bar + 0.1f, foot.X, foot.Z, 0.8f, BoatTiles.Brass, BoatTiles.Brass);
                    y.Round(1, floor + 0.5f, floor + 1.4f, foot.X, foot.Z, 1.2f, BoatTiles.Brass, BoatTiles.Brass);
                    y.Round(1, bar - 1.2f, bar - 0.4f, foot.X, foot.Z, 1.2f, BoatTiles.Brass, BoatTiles.Brass);
                    y.Spar(new Vector3(foot.X + 1.2f, floor, foot.Z - 0.6f), new Vector3(foot.X + 1.1f, bar + 0.4f, foot.Z - 0.7f), 0.5f, 0.5f, cable);
                    break;
                }
                default: // Ausleger rechts am Pult
                {
                    bool electric = kind == BoatKind.Electric;
                    float desk = HelmsmanEye(Boats.Get(kind)).X + 3.4f, top = electric ? 15.7f : 15.9f, front = electric ? -5.9f : -7.4f;
                    y.Box(desk - 1.4f, top - 0.1f, front - 1.1f, desk + 0.9f, top + 0.5f, z + 0.2f, metal);
                    y.Box(desk - 0.6f, bar - 0.68f, foot.Z - 0.72f, foot.X + 0.8f, bar + 0.05f, foot.Z + 0.6f, metal, grain: 0);
                    y.Round(1, bar - 1.1f, bar + 0.1f, foot.X, foot.Z, 1, metal, metal);
                    y.Spar(new Vector3(desk + 0.2f, top + 0.3f, z - 1.8f), new Vector3(foot.X - 0.6f, bar + 0.5f, foot.Z - 1.4f), 0.45f, 0.45f, cable);
                    break;
                }
            }
            return SounderBoats[(int)kind] = [.. y.Launch().Pieces.Select(p => p.Box)];
        }
    }

    /// <summary>So weit unter der Mitte der Scheibe liegt der Bügel.</summary>
    private const float SounderBar = 4;

    /// <summary>Kasten und Bügel. Der Kasten neigt sich im Bügel, der Bügel dreht sich nur.</summary>
    private static void SounderBody(Shipyard y, SounderPlace at, int screen)
    {
        int shell = Harbor.TileOf(Sounder.TileCase), trim = Harbor.TileOf(Sounder.TileTrim), knob = Harbor.TileOf(Sounder.TileKnob),
            keys = Harbor.TileOf(Sounder.TileKeys), metal = Harbor.TileOf(Sounder.TileBracket), rubber = BoatTiles.Of(BoatTiles.Rubber);
        var c = at.At;
        float yaw = Deg(at.Yaw), tilt = Deg(at.Tilt);
        void Put(float x0, float y0, float z0, float x1, float y1, float z1, int tile, bool tilts, int grain = -1) =>
            y.Add(new(c.X + x0, c.Y + y0, c.Z + z0, c.X + x1, c.Y + y1, c.Z + z1, tile, RotX: tilts ? tilt : 0, RotY: yaw, Ox: c.X, Oy: c.Y, Oz: c.Z, Grain: grain));
        void Body(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = -1) => Put(x0, y0, z0, x1, y1, z1, tile, true, grain);
        void Yoke(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = -1) => Put(x0, y0, z0, x1, y1, z1, tile, false, grain);

        const float w = SounderWide / 2, h = SounderHigh / 2;
        // Schale mit abgesetzten Kanten, hinten der Buckel mit Kühlrippen
        Body(-4, -2.7f, -1.9f, 5.6f, 2.7f, -0.25f, shell);
        Body(-3.5f, -3.05f, -1.75f, 5.1f, 3.05f, -0.4f, shell);
        Body(-2.4f, -1.9f, -2.5f, 4, 1.7f, -1.8f, shell);
        for (int i = 0; i < 5; i++) Body(-1.9f + i * 1.2f, -1.5f, -2.8f, -1.4f + i * 1.2f, 1.3f, -2.4f, rubber, 1);
        // Gummi an den vier Ecken
        foreach (float x in (float[])[-4.25f, 4.65f])
            foreach (float v in (float[])[-3.3f, 2.1f]) Body(x, v, -2.05f, x + 1.2f, v + 1.2f, -0.1f, trim);
        // Scheibe im Rahmen, darüber die Blende gegen die Sonne
        Body(-w - 0.1f, -h - 0.1f, -0.4f, w + 0.1f, h + 0.1f, 0, Harbor.TileOf(screen));
        Body(-w - 0.55f, h, -0.3f, w + 0.55f, h + 0.5f, 0.32f, rubber, 0);
        Body(-w - 0.55f, -h - 0.55f, -0.3f, w + 0.55f, -h, 0.32f, rubber, 0);
        Body(-w - 0.5f, -h - 0.35f, -0.3f, -w, h + 0.35f, 0.26f, rubber, 1);
        Body(w, -h - 0.35f, -0.3f, w + 0.5f, h + 0.35f, 0.26f, rubber, 1);
        Body(-w - 0.7f, h + 0.35f, -0.35f, w + 0.7f, h + 0.75f, 1.9f, rubber, 0);
        foreach (float x in (float[])[-w - 0.75f, w + 0.5f])
        {
            Body(x, 0.7f, -0.35f, x + 0.25f, h + 0.62f, 1.5f, rubber, 2);
            Body(x, -0.9f, -0.35f, x + 0.25f, 0.95f, 0.8f, rubber, 2);
        }
        // zwei Drehknöpfe und zwei Tasten
        foreach (float v in (float[])[1.35f, -0.35f])
            foreach (var (a, b) in ((float, float)[])[(0.62f, 0.3f), (0.3f, 0.62f), (0.5f, 0.5f)]) Body(4.72f - a, v - b, -0.3f, 4.72f + a, v + b, 0.62f, knob);
        foreach (float x in (float[])[4.1f, 4.8f]) Body(x, -2.15f, -0.3f, x + 0.5f, -1.5f, 0.08f, keys);

        // Bügel mit Flügelschrauben
        const float z0 = -1.55f, z1 = -0.65f;
        foreach (float x in (float[])[-4.95f, 6.05f]) Yoke(x, -SounderBar, z0, x + 0.5f, 0.65f, z1, metal, 1);
        Yoke(-4.95f, -SounderBar - 0.45f, z0 - 0.1f, 6.55f, -SounderBar + 0.05f, z1 + 0.1f, metal, 0);
        foreach (int s in (int[])[1, -1])
        {
            float mid = 0.8f + s * 6.1f;
            Yoke(mid - 0.45f, -0.4f, -1.5f, mid + 0.45f, 0.4f, -0.7f, knob);
            Yoke(mid + s * 0.2f - 0.15f, -0.95f, -1.25f, mid + s * 0.2f + 0.15f, 0.95f, -0.95f, metal);
        }
    }

    private static IReadOnlyList<ModelBox> SounderItem()
    {
        lock (Lock)
            return _sounderItem ??= Crafted(y =>
            {
                SounderBody(y, new SounderPlace(new Vector3(-0.8f, 1.2f, -1), 0, 0), Sounder.TilePicture);
                int metal = Foreign(Harbor.TileOf(Sounder.TileBracket)), cable = Foreign(Harbor.TileOf(Sounder.TileCable)), cone = Foreign(Harbor.TileOf(Sounder.TileCone));
                y.Box(-3.2f, -4, -3.9f, 3.2f, -3.1f, -0.4f, metal, grain: 0); // Fuß
                // der Geber, der unter den Rumpf kommt, und sein aufgerolltes Kabel
                y.Round(1, -4, -2.1f, 4.4f, 3.6f, 1.7f, cone, cone);
                y.Round(1, -2.3f, -1.5f, 4.4f, 3.6f, 0.9f, cable, cable);
                for (int ring = 0; ring < 2; ring++)
                    for (int k = 0; k < 8; k++)
                    {
                        float a = (k + ring * 0.5f) * MathF.PI / 4, b = a + 1.08f * MathF.PI / 4, r = 2.1f - ring * 0.25f, v = -3.7f + ring * 0.5f;
                        y.Spar(new Vector3(-2.6f + MathF.Cos(a) * r, v, 3.6f + MathF.Sin(a) * r), new Vector3(-2.6f + MathF.Cos(b) * r, v, 3.6f + MathF.Sin(b) * r), 0.55f, 0.55f, cable);
                    }
                y.Spar(new Vector3(-0.6f, -3.6f, 4), new Vector3(3.4f, -1.9f, 3.7f), 0.5f, 0.5f, cable);
                y.Spar(new Vector3(-3.4f, -3.6f, 1.8f), new Vector3(-2, -2.6f, -3.6f), 0.5f, 0.5f, cable);
            });
    }
}
