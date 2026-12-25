using System;
using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Echolot am Steuerstand: das Gerät und seine Scheibe, die mit dem Boot wiegt. Gemessen wird in <see cref="EntityRenderer"/>.</summary>
public sealed partial class BoatRig
{
    /// <summary>So weit steht das leuchtende Bild vor dem dunklen Glas (Pixel).</summary>
    private const float SounderLift = 0.04f;

    /// <summary>Weiter weg zeigt sich nur noch das Gerät, das Bild wäre ein heller Fleck (Blöcke).</summary>
    private const float SounderSeen = 36;

    /// <summary>Helligkeit der Scheibe am Tag und in dunkler Nacht: hell genug gegen die Sonne, ohne nachts zu blenden.</summary>
    private const float SounderDay = 1.15f, SounderNight = 0.72f;

    private MeshInstance3D? _sounder, _sounderGlass;
    private ShaderMaterial? _sounderPicture;
    private ImageTexture? _sounderTexture;
    private (int Sky, int Block) _sounderLight = (-1, -1);
    private double _sounderClock;

    /// <summary>Das Bild, das gerade läuft; null, solange das Gerät aus ist oder keines da ist.</summary>
    public SounderScreen? Screen { get; private set; }

    /// <summary>
    /// In jedem Bild, wenn ein Echolot am Boot ist. <paramref name="runs"/>: Es ist eingeschaltet. <paramref name="measure"/> wird gefragt, wenn eine
    /// Messung fällig ist; null: niemand ist nahe genug, um hinzusehen, dann bleibt das Bild stehen.
    /// </summary>
    public void ShowSounder(bool runs, Func<Sounding?>? measure, double delta)
    {
        if (_sounder is null) FitSounder();
        if (_sounderLight != (_sky, _block)) ItemMeshes.SetLight(_sounder!, _sky, _block);
        _sounderLight = (_sky, _block);
        _sounderGlass!.Visible = runs;
        if (!runs)
        {
            Screen = null;
            return;
        }
        bool fresh = Screen is null;
        Screen ??= new SounderScreen();
        if (fresh) _sounderClock = 0;
        if (measure is null && !fresh) return;
        const double every = 1 / Sounder.PerSecond;
        _sounderClock += delta;
        if (_sounderClock >= every && measure is not null)
        {
            _sounderClock = Math.Min(_sounderClock - every, every); // nach einem Aussetzer nicht nachholen
            Screen.Add(measure());
            fresh = true;
        }
        if (fresh)
        {
            var image = Image.CreateFromData(SounderScreen.Columns, SounderScreen.Rows, false, Image.Format.Rgb8, Screen.Pixels);
            image.GenerateMipmaps();
            if (_sounderTexture is null) _sounderPicture!.SetShaderParameter("picture", _sounderTexture = ImageTexture.CreateFromImage(image));
            else _sounderTexture.Update(image);
        }
        _sounderPicture!.SetShaderParameter("from", (Screen.Oldest + (float)(_sounderClock / every)) / SounderScreen.Columns);
        float light = MathF.Max(_sky / 15f * BlockMaterials.Daylight, _block / 15f * 0.7f);
        _sounderPicture.SetShaderParameter("glow", Mathf.Lerp(SounderNight, SounderDay, light));
    }

    private void FitSounder()
    {
        var data = new MeshData();
        Models.Emit(data, Models.SounderIn(Def.Kind), 0, 0, 0, 1, 0);
        _body.AddChild(_sounder = new MeshInstance3D { Mesh = BlockMaterials.BoatMesh(data) });
        var at = Models.SounderAt(Def.Kind);
        _sounderPicture = BlockMaterials.Sounder(new PlaceholderTexture2D());
        var turn = new Basis(Vector3.Up, at.Yaw) * new Basis(Vector3.Right, at.Tilt);
        _sounderGlass = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(Models.SounderWide, Models.SounderHigh) / 16 }, MaterialOverride = _sounderPicture,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SounderSeen,
            Transform = new Transform3D(turn, new Vector3(at.At.X, at.At.Y, at.At.Z) / 16 + turn * new Vector3(0, 0, SounderLift / 16)),
        };
        _body.AddChild(_sounderGlass);
    }
}
