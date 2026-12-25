using System.Numerics;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Was am Bug eines Eisbrechers splittert und hochkippt, ohne Godot, damit sich prüfen lässt, dass nichts davon in den Rumpf gerät. Der Rahmen des
/// Boots: rechts, hoch, nach hinten (Blöcke), Ursprung in der Mitte des Bodens.
/// </summary>
public static class BowIce
{
    /// <summary>So weit steht die Bordwand mit Handlauf über den Innenrand (<see cref="BoatForm.Rim"/>) hinaus (Blöcke).</summary>
    private const float Wall = 2.5f / 16;

    /// <summary>Halbe Breite des Rumpfs außen an der Stelle <paramref name="z"/> (nach hinten positiv); vor dem Bug und hinter dem Heck 0.</summary>
    public static float Edge(BoatDef def, float z)
    {
        var rim = Models.Boat(def.Kind).Rim;
        if (rim.Length == 0) return System.Math.Abs(z) <= def.HalfLength ? (float)def.HalfWidth : 0;
        float at = z * 16, beyond = Wall * 16;
        if (at < rim[0].Z - beyond || at > rim[^1].Z + beyond) return 0;
        int i = 0;
        while (i < rim.Length - 2 && at > rim[i + 1].Z) i++;
        float share = System.Math.Clamp((at - rim[i].Z) / (rim[i + 1].Z - rim[i].Z), 0, 1);
        return (rim[i].W + (rim[i + 1].W - rim[i].W) * share) / 16 + Wall;
    }

    /// <summary>Dasselbe mit etwas Luft: Der Bug hebt und neigt sich, dabei wandert der Umriss ein wenig.</summary>
    public static float ClearOf(BoatDef def, float z) => MathF.Max(Edge(def, z), MathF.Max(Edge(def, z - Sway), Edge(def, z + Sway))) + Air;

    private const float Sway = 0.12f, Air = 0.05f;

    /// <summary>Ein Splitter oder Tropfen, der am Bug losfliegt: Stelle und Geschwindigkeit im Rahmen des Boots (das Boot steht darin still).</summary>
    public readonly record struct Flying(Vector3 At, Vector3 Speed, float Life, float Size);

    /// <summary>
    /// Er fliegt immer nach außen und etwas voraus. Was langsamer wäre als das Boot, führe es über, und der Splitter läge im Vorschiff.
    /// <paramref name="way"/>: 1 voraus, −1 achteraus; <paramref name="hard"/> 0 bis 1.
    /// </summary>
    public static Flying Splinter(BoatDef def, int side, int way, float hard, Random rng)
    {
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        float size = R(0.03f, 0.1f), z = -way * ((float)def.HalfLength - R(-0.1f, 1)), up = R(1.2f, 2.4f + 1.6f * hard);
        var at = new Vector3(side * (ClearOf(def, z) + size), (float)def.Draft + R(0.05f, 0.2f), z);
        return new Flying(at, new Vector3(side * R(0.9f, 2.6f), up, -way * R(0.3f, 1.4f)), up / 8 + 0.03f, size); // wenn er aufs Eis fällt, ist er verblasst: Liegengebliebenes überführe der Bug
    }
}

/// <summary>
/// Eine Platte, die der Bug hochkippt. Sie liegt im Wasser, das Boot fährt an ihr vorbei: Erst stellt der Rumpf sie auf und schiebt sie vor seiner
/// Bordwand her zur Seite, dann rutscht sie ab, legt sich hin und geht zwischen den Schollen unter.
/// </summary>
public sealed class BowSlab
{
    public const float Life = 1.8f;

    /// <summary>So weit vor der Mitte des Boots (Blöcke) sind Platten untergegangen, die sonst dem Schaufelrad im Weg wären.</summary>
    private const float Wheel = 1.4f;

    /// <summary>Lage im Raum: Mitte und die drei Richtungen der Platte, schon mit ihrer Größe malgenommen.</summary>
    public readonly record struct Pose(Vector3 At, Vector3 X, Vector3 Y, Vector3 Z);

    private readonly record struct Extent(float X0, float Y0, float Z0, float X1, float Z1);

    private static readonly Extent[] Sizes = [.. Enumerable.Range(0, Models.IceSlabs).Select(v =>
    {
        var b = Models.Bounds(Models.IceSlab(v, false));
        return new Extent(b.X0, b.Y0, b.Z0, b.X1, b.Z1);
    })];

    private Vector3 _start, _out, _along;
    private float _age = Life, _lean, _turn, _drift, _size, _aside;

    public int Variant { get; private set; }
    public bool Done => _age >= Life;

    /// <summary>Bricht am Bug los: <paramref name="side"/> 1 rechts, −1 links, <paramref name="way"/> 1 voraus, −1 achteraus.</summary>
    public void Rise(BoatDef def, Vector3 boat, float yaw, int side, int way, Random rng)
    {
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var (right, back) = Axes(yaw);
        float z = -way * ((float)def.HalfLength - R(0.1f, 0.9f));
        Variant = rng.Next(Models.IceSlabs);
        (_out, _along) = (right * side, back * -way);
        _start = boat + _out * Edge(def, z) + Vector3.UnitY * (float)def.Draft + back * z;
        (_age, _lean, _turn, _drift, _size, _aside) = (-R(0, 0.18f), R(0.75f, 1.35f), R(-0.5f, 0.5f), R(0.45f, 0.95f), R(0.8f, 1.15f), 0);
    }

    public void Vanish() => _age = Life;

    /// <summary>Einen Schritt weiter, während das Boot bei <paramref name="boat"/> liegt; null, solange sie nicht zu sehen ist.</summary>
    public Pose? Step(float dt, BoatDef def, Vector3 boat, float yaw)
    {
        if (Done) return null;
        _age += dt;
        if (Done || _age < 0) return null;
        var (right, back) = Axes(yaw);
        float before = Vector3.Dot(_start - boat, _along);
        float up = Smooth(_age / 0.28f), down = Smooth((_age - 0.4f) / 0.6f), sink = MathF.Max(Smooth((_age - 1.2f) / 0.6f), Smooth((Wheel + 0.8f - before) / 0.8f));
        float lean = _lean * up * (1 - down) + 0.09f * MathF.Sin(_age * 6) * down * (1 - sink); // an der Bordwand hoch, außen im Wasser
        var x = Vector3.Transform(_out, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _turn));
        var tip = Quaternion.CreateFromAxisAngle(Vector3.Cross(_out, Vector3.UnitY), -lean); // dreht die Innenseite nach oben
        var pose = new Pose(_start + _out * (_drift * down) + Vector3.UnitY * (0.1f + 0.3f * up * (1 - down) - 0.45f * sink),
            Vector3.Transform(x, tip) * _size, Vector3.Transform(Vector3.UnitY, tip) * _size, Vector3.Transform(Vector3.Cross(x, Vector3.UnitY), tip) * _size);

        // Der Rumpf wird nach hinten breiter und dreht sich: Jede Stelle am Rand der Platte muss vor der Bordwand bleiben, nicht nur ihre Mitte
        float side = Vector3.Dot(_out, right) < 0 ? -1 : 1, need = 0;
        var e = Sizes[Variant];
        const int steps = 6;
        for (int i = 0; i <= steps; i++)
        for (int j = 0; j <= steps; j++)
        {
            if (i % steps != 0 && j % steps != 0) continue;
            float px = e.X0 + (e.X1 - e.X0) * i / steps, pz = e.Z0 + (e.Z1 - e.Z0) * j / steps;
            for (int k = 0; k < 2; k++)
            {
                var off = pose.At + pose.X * px + pose.Y * (k * e.Y0) + pose.Z * pz - boat;
                need = MathF.Max(need, BowIce.ClearOf(def, Vector3.Dot(off, back)) - side * Vector3.Dot(off, right));
            }
        }
        _aside = MathF.Max(_aside, need); // einmal zur Seite geschoben, kommt sie nicht zurück
        return pose with { At = pose.At + right * (side * _aside) };
    }

    private static float Edge(BoatDef def, float z) => BowIce.ClearOf(def, z) + 0.2f;

    /// <summary>Rechts und hinten im Raum bei dieser Drehung, wie <see cref="Boats.ToWorld"/>.</summary>
    private static (Vector3 Right, Vector3 Back) Axes(float yaw) => (new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw)), new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)));

    private static float Smooth(float t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
