using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Painting;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Eine Schusswaffe groß im Umbaufenster: eigener Viewport vor grobem Leinen, der Lauf nach rechts, das Schloss zum Betrachter.</summary>
public partial class GunView : SubViewportContainer
{
    private static readonly StyleBox Backdrop = new PaintedBox(Meters.Niche);

    /// <summary>Etwas von oben und von vorn gesehen, sonst wirkte sie wie ausgeschnitten.</summary>
    private const float Turn = -0.22f, Tilt = 0.2f;

    private readonly MeshInstance3D _gun = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Current = true, Position = new Vector3(0, 0, 4), Near = 0.1f, Far = 10 };
    private float _wide = 1.3f, _high = 0.4f;

    public GunView()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        var niche = new Panel { MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true };
        niche.SetAnchorsPreset(LayoutPreset.FullRect);
        niche.AddThemeStyleboxOverride("panel", Backdrop);
        AddChild(niche);
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, GuiDisableInput = true, TransparentBg = true };
        AddChild(viewport);
        viewport.AddChild(_gun);
        viewport.AddChild(_camera);
        ItemMeshes.SetHeldLight(_gun, 1);
        Resized += Fit;
    }

    public void Show(GunLook look)
    {
        _gun.Mesh = ItemMeshes.Gun(look);
        // aufrechtes Netz: Lauf +Y, Visier +Z, Schloss +X; hier Lauf nach rechts, Visier nach oben, Schloss zur Kamera
        var side = new Basis(new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 1, 0));
        var turn = new Basis(Vector3.Right, Tilt) * new Basis(Vector3.Up, Turn) * side;
        var box = _gun.Mesh.GetAabb();
        _gun.Transform = new Transform3D(turn, -(turn * box.GetCenter()));
        var seen = new Transform3D(turn, Vector3.Zero) * box;
        (_wide, _high) = (seen.Size.X, seen.Size.Y);
        Fit();
    }

    /// <summary>So groß, dass ringsum noch Platz für die Felder der Teile bleibt.</summary>
    private void Fit()
    {
        if (Size.Y < 1) return;
        float aspect = Size.X / Size.Y;
        _camera.Size = Mathf.Max(_wide * 1.24f / aspect, _high * 2.1f); // Höhe des Ausschnitts in Blöcken
    }

    /// <summary>Wo dieser Punkt der Waffe (Pixel, aufrecht) im Bild liegt.</summary>
    public Vector2 At(float x, float y, float z)
    {
        var p = _gun.Transform * (new Vector3(x, y, z) / 16);
        float scale = Size.Y / _camera.Size;
        return Size / 2 + new Vector2(p.X, -p.Y) * scale;
    }
}
