using Godot;
using Selfcraft.Core.Painting;
using Selfcraft.Core.Players;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Spielerfigur als Vorschau im Menü: ein eigener Viewport mit eigener Welt und Kamera, die Figur auf einer Baumscheibe vor grobem Leinen.
/// Ihr Stoff ist unbeleuchtet, Licht braucht es nicht. Die Vorschau selbst nimmt keine Eingaben an, gedreht und herangeholt
/// wird von außen.
/// </summary>
public partial class FigureView : SubViewportContainer
{
    private const float ZoomPerSecond = 5;

    private static readonly StyleBox Backdrop = new PaintedBox(Meters.Niche);
    private static ImageTexture? _slice;

    private readonly Node3D _turntable = new() { Rotation = new Vector3(0, 0.4f, 0) }; // leicht schräg, so sieht man die Form
    private readonly PlayerModel _model;
    private readonly Camera3D _camera;
    private float _zoom; // 0 ganze Figur, 1 Gesicht

    public FigureView(Appearance look)
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        // Das Leinen malt die Oberfläche, das 3D-Bild liegt durchsichtig darüber
        var niche = new Panel { MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true };
        niche.SetAnchorsPreset(LayoutPreset.FullRect);
        niche.AddThemeStyleboxOverride("panel", Backdrop);
        AddChild(niche);
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, GuiDisableInput = true, TransparentBg = true };
        AddChild(viewport);

        _model = new PlayerModel(look);
        _turntable.AddChild(_model);
        viewport.AddChild(_turntable);

        _slice ??= PaintedBox.Texture(Meters.Slice(64, 64, 1), fine: false);
        var floor = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _slice, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest };
        viewport.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 0.06f, Material = floor },
            Position = new Vector3(0, -0.031f, 0), // knapp unter den Sohlen
        });

        _camera = new Camera3D { Fov = 30, Current = true };
        viewport.AddChild(_camera);
        PlaceCamera();
    }

    /// <summary>Die Kamera auf das Gesicht (wahr) oder die ganze Figur fahren.</summary>
    public bool Face { get; set; }

    public void Apply(Appearance look) => _model.Apply(look);

    /// <summary>Getragene Rüstung und Kleidung zeigen (Felder wie ArmorRules, 0 = leer).</summary>
    public void Wear(System.Collections.Generic.IReadOnlyList<ushort> worn, System.Collections.Generic.IReadOnlyList<Selfcraft.Core.Items.ItemStack>? parts = null) =>
        _model.SetWorn(worn, parts);

    /// <summary>Die Taschen in den vier Taschenplätzen zeigen (0 = keine).</summary>
    public void Carry(System.Collections.Generic.IReadOnlyList<ushort> bags) => _model.SetBags(bags);

    /// <summary>Die Figur um die Hochachse drehen; positiv wandert die Vorderseite nach rechts.</summary>
    public void Turn(float radians) => _turntable.RotateY(radians);

    public override void _Process(double delta)
    {
        float target = Face ? 1 : 0;
        if (_zoom == target) return;
        _zoom = Mathf.MoveToward(_zoom, target, (float)delta * ZoomPerSecond);
        PlaceCamera();
    }

    /// <summary>Die Kamera steht vor der Figur (bei −Z) und schaut nach +Z, bei der ganzen Figur leicht von oben.</summary>
    private void PlaceCamera()
    {
        float t = Mathf.SmoothStep(0, 1, _zoom);
        float height = Mathf.Lerp(0.92f, 1.6f, t), distance = Mathf.Lerp(4.6f, 1.7f, t), pitch = Mathf.Lerp(-0.12f, 0, t);
        _camera.Position = new Vector3(0, height - Mathf.Sin(pitch) * distance, -Mathf.Cos(pitch) * distance);
        _camera.Rotation = new Vector3(pitch, Mathf.Pi, 0);
    }
}
