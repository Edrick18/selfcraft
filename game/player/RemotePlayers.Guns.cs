using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Mitspieler mit einer Schusswaffe: Sie tragen sie in beiden Händen schräg vor dem Körper und legen an, sobald es zischt oder knallt. Die Pistole hält die
/// rechte Hand allein.
/// </summary>
public partial class RemotePlayers
{
    /// <summary>So groß ist eine Waffe an der Figur (1 = wie das Netz), und so lange bleibt sie nach einem Schuss im Anschlag (Sekunden).</summary>
    private const float GunSize = 0.72f;
    private const double AimsFor = 1.6;

    /// <summary>Mündung und Pfanne der Waffe dieses Mitspielers (Godot-Raum), null ohne Waffe.</summary>
    public (Vector3 Muzzle, Vector3 Pan, ushort Gun)? GunPoints(int id)
    {
        if (!_figures.TryGetValue(id, out var f) || !f.Main.Item.IsVisibleInTree() || f.Main.Gun is not { } build) return null;
        Vector3 Point((float X, float Y, float Z) p) => f.Main.Item.GlobalTransform * (new Vector3(p.X, p.Y, p.Z) / 16);
        return (Point(Models.MuzzleOf(build)), Point(Models.PanOf(build.Gun)), build.Gun);
    }

    /// <summary>Bei diesem Mitspieler zischt das Zündpulver oder (<paramref name="kick"/> 1) der Schuss ist gefallen.</summary>
    public void OnGun(int id, float kick)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        f.AimLeft = AimsFor;
        if (kick > 0) (f.Kick, f.ShotAge) = (kick, 0);
    }

    /// <summary>Hält die Figur dieses Spielers gerade eine Waffe im Anschlag (für den Probelauf)?</summary>
    public bool AimShown(int id) => _figures.TryGetValue(id, out var f) && f.Aim > 0.9f;

    private static void HoldGun(Figure f, double delta)
    {
        f.AimLeft -= delta;
        f.Aim = Mathf.MoveToward(f.Aim, f.AimLeft > 0 ? 1f : 0f, (float)delta * 5);
        f.Kick = Mathf.MoveToward(f.Kick, 0, (float)delta * 5);
        f.ShotAge += delta;
        var build = f.Main.Gun;
        float open = f.Main.CycleGun(f.ShotAge);
        bool both = build is not null && GunItems.Of(build.Gun) is { Pistol: false } && !f.Lying && !f.Plowing;
        if (both != f.BothHands)
        {
            f.BothHands = both;
            if (!f.Plowing) f.Off.Rest = both || f.Lying; // was die Nebenhand hielt, steckt solange weg
            if (!both && !f.Plowing) f.LetGo();
        }
        if (build is null || f.Lying || f.Plowing) return;
        float aim = Mathf.SmoothStep(0, 1, f.Aim);
        if (!both) { f.Main.PointGun(aim, f.Kick); return; }

        // im Rahmen des Körpers: getragen quer vor der Brust, die Mündung links oben, im Anschlag geradeaus an der Schulter
        var barrel = new Vector3(-0.62f, 0.62f, -0.62f).Lerp(new Vector3(0, 0.03f + 0.18f * f.Kick, -1), aim).Normalized();
        var up = new Vector3(0, 0.5f, -1).Lerp(Vector3.Up, aim);
        var fist = new Vector3(0.24f, 0.92f, -0.27f).Lerp(new Vector3(0.17f, 1.3f, -0.36f + 0.06f * f.Kick), aim);
        var z = (up - barrel * up.Dot(barrel)).Normalized();
        var turn = new Basis(barrel.Cross(z), barrel, z);
        var (left, right) = Models.GunHands(build, open);
        Vector3 At((float X, float Y, float Z) p) => fist + turn * ((new Vector3(p.X, p.Y, p.Z) - new Vector3(0, Models.ToolGrip, 0)) / 16 * GunSize);
        f.Grasp(At(right), At(left));
        f.Main.Carry(new Transform3D(turn.Scaled(Vector3.One * GunSize), At((0, 0, 0))));
    }

    private sealed partial class Arm
    {
        /// <summary>Die Schusswaffe in diesem Arm, null ohne.</summary>
        public GunBuild? Gun { get; private set; }

        /// <summary>Lichtstärke der Lampe an dieser Waffe, 0 ohne oder aus.</summary>
        public int GunLight { get; private set; }

        private GunLook _gunLook;

        private void ShowGun(ItemStack s, GunBook? guns)
        {
            Gun = GunBook.BuildOf(s, guns);
            GunLight = GunStats.LampLevel(s, guns);
            if (Gun is null) return;
            Item.Mesh = ItemMeshes.Gun(_gunLook = GunLook.Of(s, guns));
            PointGun(0, 0);
        }

        /// <summary>Nach dem Schuss: Trommel, Hebel, Kammerstängel, Vorderschaft oder Verschluss bewegen sich einmal. Gibt zurück, wie weit sie offen steht.</summary>
        public float CycleGun(double age)
        {
            if (Gun is null || GunItems.Of(Gun.Gun) is not { } gun) return 0;
            var (open, turn) = GunMotion.AfterShot(gun, age);
            var look = _gunLook with { Open = (byte)Mathf.RoundToInt((float)open * GunLook.Steps), Turn = (byte)(Mathf.RoundToInt((float)turn * 4) % 4) };
            if (look != _gunLook) Item.Mesh = ItemMeshes.Gun(_gunLook = look);
            return (float)open;
        }

        /// <summary>In einer Hand: Der Lauf zeigt nach vorn, im Anschlag ist der Arm gestreckt.</summary>
        public void PointGun(float aim, float kick)
        {
            float angle = Mathf.Lerp(_raised, 1.45f, aim) + 0.25f * kick;
            Shoulder.Rotation = new Vector3(angle, 0, 0);
            // gegen den gehobenen Arm zurückgedreht: Der Lauf liegt waagerecht, in Ruhe etwas gesenkt
            float drop = Mathf.Lerp(-0.35f, 0.02f, aim) + 0.3f * kick - angle;
            var turn = new Basis(Vector3.Right, drop) * new Basis(Vector3.Right, -Mathf.Pi / 2);
            Item.Transform = new Transform3D(turn.Scaled(Vector3.One * GunSize), Hand - turn * (new Vector3(0, Models.ToolGrip, 0) / 16 * GunSize));
        }

        /// <summary>In beiden Händen: Lage im Rahmen des Körpers.</summary>
        public void Carry(Transform3D body) => Item.Transform = Shoulder.Transform.AffineInverse() * body;
    }

    private sealed partial class Figure
    {
        /// <summary>Beide Hände an einer Schusswaffe; wie weit sie angelegt ist, wie lange noch, und der Ruck nach dem Schuss.</summary>
        public bool BothHands { get; set; }
        public float Aim { get; set; }
        public float Kick { get; set; }
        public double AimLeft { get; set; }

        /// <summary>So lange (Sekunden) ist sein letzter Schuss her.</summary>
        public double ShotAge { get; set; } = 99;
    }
}
