using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Jagd, Teil 2: das Bild beim Spannen. Statt des einen Arms sind beide Hände zu sehen: die linke hält den Bogen, die rechte
/// zieht Sehne und Pfeil bis unter das Auge. Die Armbrust liegt in beiden Händen; beim Laden zieht die rechte die Sehne, dreht
/// die Kurbel oder drückt den Hebel. Alle Lagen im Kameraraum (Blöcke, −Z nach vorn).
/// </summary>
public partial class PlayerController
{
    /// <summary>So groß sind Bogen und Armbrust im Bild (1 = wie in der Welt).</summary>
    private const float BowScale = 0.6f, CrossbowScale = 0.5f;

    /// <summary>Dauer des Zurückschnellens nach dem Schuss.</summary>
    private const double ReleaseTime = 0.28;

    private static readonly Vector3 BowGrip = new(0.12f, -0.09f, -1.08f);
    private static readonly Vector3 BowAnchor = new(0.2f, -0.17f, -0.66f); // hier liegt die Hand beim vollen Auszug

    /// <summary>Die Arme im Bild zum Spannen sind schlanker als der eine Arm sonst, damit man Bogen und Pfeil sieht.</summary>
    private const float ArmThick = 0.072f, FistScale = 0.62f;
    // eine Eigenschaft, keine Konstante: WristAt steht in der anderen Datei und wäre sonst vielleicht noch nicht gesetzt
    private static Vector3 FistAt => WristAt + new Vector3(0, -0.005f, -0.04f) * FistScale;

    private Node3D _rig = null!;
    private MeshInstance3D _rigBow = null!, _rigArrow = null!;
    private readonly MeshInstance3D[] _rigString = new MeshInstance3D[2];
    private Node3D _rigLeft = null!, _rigRight = null!;

    private double _rigIn;          // Hereinkommen von unten, 0..1
    private double _release;        // Zeit, die der Bogen noch nach dem Schuss nachschwingt
    private ushort _releaseItem;
    private double _zoom;           // Grad, um die der Blickwinkel enger wird (beim Zielen)
    private double _fullDrawTime;          // so lange steht der Bogen schon ganz gespannt (dann zittert er)

    /// <summary>Für den Probelauf: ist das Bild mit beiden Händen zu sehen, und liegt ein Pfeil oder Bolzen darauf?</summary>
    public bool RigShown => _rig.Visible;

    private void BuildRig()
    {
        _rig = new Node3D { Visible = false };
        _hands.AddChild(_rig);
        _rigBow = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _rigArrow = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _rig.AddChild(_rigBow);
        _rig.AddChild(_rigArrow);
        _rigRod = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; // PlayerController.GunRig.cs
        _rig.AddChild(_rigRod);

        var twine = FigureMaterial.Create(new Color(0.84f, 0.76f, 0.57f), new Vector3(0.0042f, 0.0042f, 1), grain: 0);
        _fingerMats.Add(twine); // wird wie die Finger vom Licht an den Augen getroffen
        for (int i = 0; i < 2; i++)
        {
            _rigString[i] = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.0042f, 0.0042f, 1), Material = twine },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _rig.AddChild(_rigString[i]);
        }

        Node3D Arm(float side)
        {
            var arm = new Node3D();
            var wrist = new Node3D { Position = WristAt, Scale = new Vector3(FistScale, FistScale, FistScale) };
            arm.AddChild(wrist);
            // der Ärmel reicht weit zurück, sein Ende liegt immer außerhalb des Bildes
            DressedArm(arm, wrist, side, ArmThick, 0.51f);
            _rig.AddChild(arm);
            return arm;
        }
        _rigLeft = Arm(-1);
        _rigRight = Arm(1);
    }

    /// <summary>Stellt einen Arm so, dass die Faust an <paramref name="at"/> liegt und der Unterarm von <paramref name="from"/> kommt.</summary>
    private static void PlaceArm(Node3D arm, Vector3 at, Vector3 from)
    {
        var basis = Basis.LookingAt((at - from).Normalized(), Vector3.Up);
        arm.Transform = new Transform3D(basis, at - basis * FistAt);
    }

    private static void Stretch(MeshInstance3D part, Vector3 from, Vector3 to)
    {
        var way = to - from;
        float length = way.Length();
        if (length < 1e-4f) { part.Visible = false; return; }
        part.Visible = true;
        var basis = Basis.LookingAt(way / length, Vector3.Right) * Basis.FromScale(new Vector3(1, 1, length));
        part.Transform = new Transform3D(basis, (from + to) / 2);
    }

    /// <summary>Lage des Modells im Bild: erst drehen (Basis), dann vergrößern, dann an die Stelle.</summary>
    private static Vector3 Pixel(Transform3D model, float x, float y, float z = 0) => model * new Vector3(x / 16, y / 16, z / 16);

    /// <summary>Nach einem Schuss: die Sehne ist vorn, der Bogen kippt kurz nach.</summary>
    private void Recoil(ushort item)
    {
        _release = ReleaseTime;
        _releaseItem = item;
    }

    private void UpdateRig(double delta)
    {
        if (UpdateGunRig(delta)) return;
        var stack = _client.Inventory.SelectedStack;
        var launcher = Hunting.LauncherOf(stack.Id);
        if (_release > 0 && stack.Id != _releaseItem) _release = 0;
        _release = Math.Max(0, _release - delta);

        bool drawing = launcher is not null && _drawing == stack.Id;
        bool loaded = launcher is { Crossbow: true } && Hunting.Loaded(stack).Count > 0;
        // beim Abbauen und Zuschlagen weicht der Anschlag, sonst sähe man den Schlag nicht
        bool busy = _breaking is not null || _cycle > 0;
        bool show = launcher is not null && (drawing || _release > 0 || loaded && !busy) && SleepBlend < 0.01;

        // Zielen verengt den Blick ein wenig
        double zoom = !show ? 0 : loaded && !drawing ? 5 : drawing && !launcher!.Crossbow ? 4 + 8 * DrawProgress : 0;
        _zoom = Mathf.MoveToward((float)_zoom, (float)zoom, (float)delta * 40);

        _rigIn = Mathf.MoveToward((float)_rigIn, show ? 1f : 0f, (float)delta * 7);
        _rig.Visible = show;
        _shoulder.Visible = !show;
        _offShoulder.Visible = !show && _offId != 0 && ItemRegistry.Exists(_offId);
        _fullDrawTime = drawing && DrawProgress >= 1 ? _fullDrawTime + delta : 0;
        if (!show) return;

        // leichtes Wippen beim Gehen, von unten herein, Zittern bei langem Halten
        float walk = _body.OnGround ? (float)Math.Min(1, new Vector2((float)_body.Velocity.X, (float)_body.Velocity.Z).Length() / 4.3f) : 0;
        var bob = new Vector3((float)Math.Cos(_walkPhase) * 0.006f, -(float)Math.Abs(Math.Sin(_walkPhase)) * 0.008f, 0) * walk;
        bob.Y -= (1 - Mathf.Ease((float)_rigIn, 0.5f)) * 0.22f;
        if (_fullDrawTime > 1.5 && !launcher!.Crossbow)
        {
            float shake = (float)Math.Min(1, (_fullDrawTime - 1.5) / 3) * 0.0025f;
            float t = (float)(Time.GetTicksMsec() / 1000.0 % 1000);
            bob += new Vector3(Mathf.Sin(t * 41) * shake, Mathf.Sin(t * 53 + 1) * shake, 0);
        }

        if (launcher!.Crossbow) ShowCrossbow(stack, loaded, drawing, bob);
        else ShowBow(stack, drawing, bob);
        ItemMeshes.SetHeldLight(_rigBow, _heldBright);
        ItemMeshes.SetHeldLight(_rigArrow, _heldBright);
    }

    private void ShowBow(ItemStack stack, bool drawing, Vector3 bob)
    {
        ushort id = stack.Id;
        float p = drawing ? (float)DrawProgress : 0;
        float draw = p * (2 - p); // schnell anziehen, gegen Ende langsamer
        float after = drawing ? 0 : (float)Math.Sin(_release / ReleaseTime * Math.PI);

        // etwas von der Seite und oben nach rechts geneigt: so sind Bügel und Sehne zu sehen, die Bildmitte bleibt frei
        var turn = new Basis(Vector3.Back, -0.2f) * new Basis(Vector3.Up, -1.02f) * new Basis(Vector3.Back, -0.16f * after);
        var grip = BowGrip + bob + new Vector3(0, -0.015f * after, -0.035f * after);
        var model = new Transform3D(turn.Scaled(new Vector3(BowScale, BowScale, BowScale)), grip);
        _rigBow.Mesh = ItemMeshes.Launcher(id, draw, false, withString: false, Models.WoodOf(stack));
        _rigBow.Transform = model;

        var (top, bottom) = Models.StringEnds(id, draw);
        var rest = (Pixel(model, top.X, top.Y) + Pixel(model, bottom.X, bottom.Y)) / 2;
        var nock = rest.Lerp(BowAnchor + bob, draw);
        Stretch(_rigString[0], Pixel(model, top.X, top.Y), nock);
        Stretch(_rigString[1], Pixel(model, bottom.X, bottom.Y), nock);

        ushort arrow = drawing ? FirstAmmo(Hunting.LauncherOf(id)!) : (ushort)0;
        _rigArrow.Visible = arrow != 0;
        if (arrow != 0)
        {
            // der Pfeil liegt links neben dem Griff auf
            var restOn = Pixel(model, -0.9f, 0.9f) + new Vector3(-0.022f, 0, 0);
            var way = (restOn - nock).Normalized();
            const float size = 0.6f, length = 15.6f / 16; // von der Kerbe bis zur Spitze
            _rigArrow.Mesh = ItemMeshes.Projectile(arrow);
            _rigArrow.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, way)) * Basis.FromScale(new Vector3(size, size, size)),
                nock + way * length * size);
        }

        PlaceArm(_rigLeft, Pixel(model, -0.9f, -0.6f), new Vector3(-0.55f, -0.72f, -0.55f));
        // nach dem Schuss fliegt die Hand mit der Sehne zurück
        var hand = drawing ? nock + new Vector3(0.016f, -0.006f, 0.012f) : BowAnchor + bob + new Vector3(0.09f, -0.04f, 0.05f);
        PlaceArm(_rigRight, hand, new Vector3(0.85f, -0.48f, -0.25f));
    }

    private void ShowCrossbow(ItemStack stack, bool loaded, bool drawing, Vector3 bob)
    {
        ushort id = stack.Id;
        float p = drawing ? (float)DrawProgress : 0;
        var kind = Hunting.LauncherOf(id)!.Kind;
        float kick = loaded && _release <= 0 ? 0 : (float)Math.Sin(_release / ReleaseTime * Math.PI);

        // im Anschlag zeigt sie nach vorn zur Bildmitte; beim Laden kippt die Spitze nach unten
        float down = drawing ? -0.22f : 0;
        var turn = new Basis(Vector3.Up, drawing ? 0.12f : 0.09f) * new Basis(Vector3.Right, -Mathf.Pi / 2 + down + 0.02f + 0.13f * kick);
        var at = (drawing ? new Vector3(0.08f, -0.29f, -0.8f) : new Vector3(0.14f, -0.2f, -0.62f)) + bob + new Vector3(0, 0, 0.05f * kick);
        var model = new Transform3D(turn.Scaled(new Vector3(CrossbowScale, CrossbowScale, CrossbowScale)), at);
        _rigBow.Mesh = ItemMeshes.Launcher(id, drawing ? p : loaded ? 1 : 0, loaded, withString: true, Models.WoodOf(stack));
        _rigBow.Transform = model;
        _rigArrow.Visible = false; // der Bolzen ist Teil des Modells
        foreach (var part in _rigString) part.Visible = false;

        PlaceArm(_rigLeft, Pixel(model, -0.3f, kind == BowKind.Repeating ? 1.5f : 2.6f, -1.6f), new Vector3(-0.45f, -0.75f, -0.15f));
        Vector3 right;
        if (drawing)
        {
            var h = Models.LoadHandPoint(id, p);
            right = Pixel(model, h.X, h.Y, h.Z);
        }
        else right = Pixel(model, 0.2f, -7.4f, -1.9f); // am Abzug
        PlaceArm(_rigRight, right, new Vector3(0.55f, -0.7f, 0.15f));
    }
}
