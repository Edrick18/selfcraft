using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die Figur im Boot: Sie sitzt oder kniet, rudert, paddelt oder steuert. Wo die Hände hingehören, sagt <see cref="BoatMotion"/>, dieselbe Rechnung
/// wie für Riemen, Pinne und Rad; Arme und Beine knicken so, dass Faust und Fuß dort ankommen. Ellbogen hat die Figur nur im Boot, solange die Hände
/// etwas greifen. <see cref="SetLegs"/> stellt sie wieder hin.
/// </summary>
public sealed partial class PlayerModel
{
    /// <summary>Oberarm bis zum Ellbogen und von dort bis in die Faust; so tief sitzen die Augen im Boot tiefer (<see cref="BoatMotion.SeatDrop"/>).</summary>
    private const float UpperArm = 0.3f, LowerArm = BoatMotion.ArmReach - UpperArm;
    private const float Thigh = 0.36f, Shin = 0.4f, KneeRadius = 0.1f;
    private const float ChestFrom = 1.02f; // darüber beginnen Brust, Hals und Kopf

    private readonly Node3D _trunk = new(); // Rumpf mit Kopf und Armen: neigt sich im Boot um die Hüfte
    private readonly Node3D[] _elbows = [new(), new()];
    private MeshInstance3D? _paddle;
    private bool _bent, _seated, _headless;
    private float _paddleSide = 1;
    private ulong _seatTicks;

    /// <summary>Ohne Kopf und Brust: für den eigenen Körper, von dem man im Boot nur Arme und Beine vor sich sieht.</summary>
    public bool Headless
    {
        get => _headless;
        set { if (_headless != value) { _headless = value; Apply(Look); } }
    }

    /// <summary>
    /// So viel tiefer sitzen Rumpf und Schultern als sonst, Beine und Hände bleiben, wo sie sind: für den eigenen Körper, dessen Oberarme sonst vor
    /// den Augen stünden, und wenn man unter einer Brücke den Kopf einzieht.
    /// </summary>
    public float Sunk { get; set; }

    /// <summary>
    /// Auf einem Platz im Boot, die Füße im Ursprung (wo sie auch im Stehen wären). <paramref name="driver"/>: Er rudert, paddelt oder steuert, je
    /// nach <paramref name="drive"/>; sonst sitzt er mit. In jedem Bild aufrufen, statt <see cref="SetLegs"/>.
    /// </summary>
    public void PoseSeat(BoatDrive drive, bool driver, float stroke, float rudder) => PoseAboard(drive, driver, stroke, rudder, null);

    /// <summary>Im Ausguck (<see cref="BoatMotion.Crow"/>).</summary>
    public void PoseCrow(float turn) => PoseAboard(BoatDrive.Sail, false, 0, 0, BoatMotion.Crow(turn));

    private void PoseAboard(BoatDrive drive, bool driver, float stroke, float rudder, SeatPose? fixedPose)
    {
        ulong now = Time.GetTicksMsec();
        float dt = _seated ? MathF.Min(0.1f, (now - _seatTicks) / 1000f) : 0;
        (_seated, _seatTicks) = (true, now);
        CarryBags(false);
        ShowGear(false); // Ski und Kufen schnallt man im Sitzen ab (PlayerModel.Travel.cs)
        _paddleSide = BoatMotion.PaddleSide(_paddleSide, rudder, dt);
        var pose = fixedPose ?? BoatMotion.Pose(drive, driver, stroke, rudder, _paddleSide);
        BendArms(pose.HandRight is not null || pose.HandLeft is not null);

        // Rumpf: um die Hüfte geneigt und so weit herunter, dass sie auf der Bank sitzt
        float hip = PlayerShapes.JointAt(Bone.HipRight, Look.Build).Y, drop = hip - pose.HipHeight;
        var turn = new Basis(Vector3.Up, pose.Twist) * new Basis(Vector3.Right, -pose.Lean);
        var seat = new Vector3(0, pose.HipHeight - Sunk, 0);
        _trunk.Transform = new Transform3D(turn, seat - turn * new Vector3(0, hip, 0));

        TuckCloak();
        Leg(Bone.HipRight, Bone.KneeRight, Bone.SkirtRight, pose.FootRight, pose.Kneel, drop, pose.Splay);
        Leg(Bone.HipLeft, Bone.KneeLeft, Bone.SkirtLeft, pose.FootLeft, pose.Kneel, drop, pose.Splay);
        Hand(ShoulderRight, 0, pose.HandRight, 1, drive);
        Hand(ShoulderLeft, 1, pose.HandLeft, -1, drive);
        HoldPaddle(drive == BoatDrive.Paddle && driver, stroke);
    }

    /// <summary>Aufstehen: gerader Rumpf, gerade Arme, die Hüften wieder oben.</summary>
    private void Unseat()
    {
        if (!_seated) return;
        _seated = false;
        _trunk.Transform = Transform3D.Identity;
        foreach (var bone in (ReadOnlySpan<Bone>)[Bone.HipRight, Bone.HipLeft, Bone.SkirtRight, Bone.SkirtLeft]) _bones[(int)bone].Position = PlayerShapes.JointAt(bone, Look.Build);
        ShoulderRight.Basis = ShoulderLeft.Basis = Basis.Identity;
        HoldPaddle(false, 0);
        BendArms(false);
    }

    private void Leg(Bone hip, Bone knee, Bone skirt, System.Numerics.Vector3 foot, bool kneel, float drop, float splay)
    {
        var rest = PlayerShapes.JointAt(hip, Look.Build);
        _bones[(int)hip].Position = rest with { Y = rest.Y - drop };
        _bones[(int)skirt].Position = PlayerShapes.JointAt(skirt, Look.Build) with { Y = rest.Y - drop };
        float height = rest.Y - drop, thigh, bend;
        if (kneel)
        {
            thigh = MathF.Acos(Math.Clamp((height - KneeRadius) / Thigh, -1, 1));
            bend = -(MathF.PI / 2 + thigh); // der Unterschenkel liegt flach nach hinten
        }
        else
        {
            float dy = height - foot.Y, dz = -foot.Z / MathF.Cos(splay), far = Math.Clamp(MathF.Sqrt(dy * dy + dz * dz), 0.1f, (Thigh + Shin) * 0.998f);
            float toward = MathF.Atan2(dz, dy);
            thigh = toward + MathF.Acos(Math.Clamp((Thigh * Thigh + far * far - Shin * Shin) / (2 * Thigh * far), -1, 1));
            bend = MathF.Acos(Math.Clamp((Thigh * Thigh + Shin * Shin - far * far) / (2 * Thigh * Shin), -1, 1)) - MathF.PI;
        }
        // die Knie etwas nach außen
        float side = rest.X > 0 ? 1 : -1;
        _bones[(int)hip].Basis = new Basis(Vector3.Up, -side * splay) * new Basis(Vector3.Right, thigh);
        _bones[(int)knee].Rotation = new Vector3(bend, 0, 0);
        _bones[(int)skirt].Basis = new Basis(Vector3.Up, -side * splay) * new Basis(Vector3.Right, thigh * 0.92f); // auch gespreizt, etwa im Sattel
    }

    /// <summary>Den Arm so knicken, dass die Faust an <paramref name="target"/> (im Rahmen der Füße) liegt; ohne Ziel ruht sie auf dem Schenkel.</summary>
    private void Hand(Node3D shoulder, int elbow, System.Numerics.Vector3? target, int side, BoatDrive drive)
    {
        if (target is not { } t)
        {
            // wer etwas in der Hand hält, trägt es weiter vor sich
            if (!_bent) { if (!Holds(shoulder)) shoulder.Rotation = new Vector3(drive == BoatDrive.Paddle ? 0.5f : 0.62f, 0, -side * 0.2f); return; }
            t = drive == BoatDrive.Sail ? new(side * 0.2f, BoatMotion.Bench + 0.24f, -0.26f) : new(side * 0.2f, BoatMotion.Bench + 0.26f, -0.28f);
        }
        var goal = _trunk.Transform.AffineInverse() * new Vector3(t.X, t.Y, t.Z);
        var way = goal - shoulder.Position;
        float far = Math.Clamp(way.Length(), MathF.Abs(LowerArm - UpperArm) + 0.02f, (UpperArm + LowerArm) * 0.998f);
        var ahead = way.Normalized();
        // der Ellbogen weicht nach unten und außen aus
        var hint = new Vector3(side * 0.75f, -1, 0.35f);
        var aside = (hint - ahead * hint.Dot(ahead)).Normalized();
        float cos = Math.Clamp((UpperArm * UpperArm + far * far - LowerArm * LowerArm) / (2 * UpperArm * far), -1, 1), sin = MathF.Sqrt(1 - cos * cos);
        var upper = ahead * cos + aside * sin;
        var fore = (ahead * far - upper * UpperArm).Normalized();
        var front = fore - upper * fore.Dot(upper);
        front = front.LengthSquared() > 1e-5f ? front.Normalized() : ahead.Cross(Vector3.Right).Normalized();
        var y = -upper;
        var z = -front;
        shoulder.Basis = new Basis(y.Cross(z), y, z);
        _elbows[elbow].Rotation = new Vector3(MathF.Acos(Math.Clamp(upper.Dot(fore), -1, 1)), 0, 0);
        _gripped[elbow] = true;
    }

    /// <summary>Hängt an dieser Schulter außer dem Arm etwas Sichtbares?</summary>
    private bool Holds(Node3D shoulder)
    {
        foreach (var child in shoulder.GetChildren())
            if (child is Node3D { Visible: true } node && node != _elbows[0] && node != _elbows[1] && !_meshes.Contains(node)) return true;
        return false;
    }

    /// <summary>Schon beim Bau der Figur, nicht erst beim ersten Beugen: Knoten ohne Eltern gibt mit der Figur niemand frei.</summary>
    private void HangElbows()
    {
        ShoulderRight.AddChild(_elbows[0]);
        ShoulderLeft.AddChild(_elbows[1]);
        foreach (var e in _elbows) e.Position = new Vector3(0, -UpperArm, 0);
        _trunk.AddChild(_neck); // PlayerModel.Gestures.cs
        _neck.Position = new Vector3(0, NeckAt, 0);
    }

    /// <summary>Die Arme mit oder ohne Ellbogen bauen.</summary>
    private void BendArms(bool bent)
    {
        bent |= _waves || _plays; // PlayerModel.Gestures.cs, PlayerModel.Music.cs
        if (_bent == bent) return;
        _bent = bent;
        Apply(Look);
    }

    /// <summary>
    /// Ein Klötzchen einordnen: ohne Kopf fällt weg, was darüber sitzt; mit Ellbogen wird ein Stück des Arms dort geteilt, die untere Hälfte
    /// hängt am Unterarm und reicht ein wenig in den oberen hinein, damit beim Beugen keine Lücke klafft.
    /// </summary>
    private void Place(Cuboid part)
    {
        if (_headless && part.Bone == Bone.Body && (part.Min.Y + part.Max.Y) / 2 > ChestFrom) return;
        if (OnHead(part)) { Piece(part with { Min = part.Min - _neck.Position, Max = part.Max - _neck.Position }, _neck); return; } // PlayerModel.Gestures.cs
        if (OnFoot(part)) return; // PlayerModel.Travel.cs
        if (!_bent || part.Bone is not (Bone.ShoulderRight or Bone.ShoulderLeft)) { Piece(part, _bones[(int)part.Bone]); return; }
        var elbow = _elbows[part.Bone == Bone.ShoulderRight ? 0 : 1];
        const float overlap = 0.045f;
        var down = new Vector3(0, UpperArm, 0);
        float mid = (part.Min.Y + part.Max.Y) / 2;
        if (part.Min.Y > -UpperArm - 0.03f || part.Shape is not null && mid > -UpperArm) Piece(part, _bones[(int)part.Bone]);
        else if (part.Max.Y < -UpperArm + 0.03f || part.Shape is not null) Piece(part with { Min = part.Min + down, Max = part.Max + down }, elbow);
        else
        {
            Piece(part with { Min = part.Min with { Y = -UpperArm - overlap } }, _bones[(int)part.Bone]);
            var slim = new Vector3(0.0035f, 0, 0.0035f); // eine Spur schlanker, damit sich die Flächen am Ellbogen nicht decken
            Piece(part with { Min = part.Min + down + slim, Max = (part.Max with { Y = -UpperArm + overlap }) + down - slim }, elbow);
        }
    }

    // ---------------- Paddel ----------------

    /// <summary>Das Paddel in beiden Händen, vom Knauf zum Blatt gerichtet.</summary>
    private void HoldPaddle(bool holds, float stroke)
    {
        if (_paddle is null)
        {
            if (!holds) return;
            AddChild(_paddle = new MeshInstance3D { Mesh = BoatRig.PaddleMesh() });
        }
        _paddle.Visible = holds;
        if (!holds) return;
        var (knob, along) = BoatMotion.Paddle(stroke, _paddleSide);
        var down = new Vector3(along.X, along.Y, along.Z);
        // das Blatt steht quer zur Fahrt: seine Fläche zeigt nach hinten
        var x = down.Cross(Vector3.Back);
        x = x.LengthSquared() > 1e-4f ? x.Normalized() : Vector3.Right;
        _paddle.Transform = new Transform3D(new Basis(x, -down, x.Cross(-down)), new Vector3(knob.X, knob.Y, knob.Z));
    }

    /// <summary>Licht des Paddels (0–15), wie <see cref="BoatRig.SetLight"/>.</summary>
    public void SetPaddleLight(int sky, int block)
    {
        if (_paddle is not null) ItemMeshes.SetLight(_paddle, sky, block);
    }
}
