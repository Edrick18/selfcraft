using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

// Zielfernrohr: Beim Zielen sieht man nur noch, was im Rohr zu sehen ist
public partial class Hud
{
    private const string ScopeShader = """
        shader_type canvas_item;
        uniform float amount = 0.0;
        uniform float aspect = 1.78;
        uniform float marks = 0.0; // 1: feine Striche auf dem unteren Faden

        float line(float at, float half_width, float soft) { return 1.0 - smoothstep(half_width, half_width + soft, abs(at)); }

        void fragment() {
            vec2 p = (UV - 0.5) * vec2(aspect, 1.0);
            float d = length(p), soft = SCREEN_PIXEL_SIZE.y;
            // das Rohr: außen schwarz, zum Rand hin dunkler, innen am Rand ein schmaler Schein auf dem Metall
            float tube = smoothstep(0.425, 0.432, d);
            float shade = 0.75 * smoothstep(0.3, 0.43, d);
            float glint = 0.16 * smoothstep(0.432, 0.436, d) * (1.0 - smoothstep(0.437, 0.45, d)) * smoothstep(-0.2, 0.9, -p.y / max(d, 0.001));
            // Fäden: außen dick, zur Mitte dünn
            float thin = max(line(p.x, 0.0007, soft), line(p.y, 0.0007, soft));
            float thick = max(line(p.x, 0.004, soft) * step(0.17, abs(p.y)), line(p.y, 0.004, soft) * step(0.17, abs(p.x)));
            float ticks = 0.0;
            if (marks > 0.5 && p.y > 0.02 && p.y < 0.165) {
                float at = mod(p.y, 0.03);
                ticks = line(min(at, 0.03 - at), 0.0007, soft) * step(abs(p.x), 0.012);
            }
            float hair = clamp(max(max(thin, thick), ticks), 0.0, 1.0) * (1.0 - tube);
            float dark = max(max(tube, shade), hair * 0.95);
            COLOR = vec4(vec3(glint) * vec3(0.8, 0.86, 1.0), dark * amount);
        }
        """;

    private ColorRect? _scope;
    private Control _cross = null!;

    /// <summary>Für den Probelauf: wie weit das Rohr vor dem Auge ist (0 bis 1).</summary>
    public float ScopeForTest { get; private set; }

    /// <summary>Wie weit das Auge am Zielfernrohr ist (0 bis 1); <paramref name="fine"/>: das starke mit den Strichen auf dem Faden.</summary>
    public void SetScope(float amount, bool fine)
    {
        if (amount == ScopeForTest) return;
        ScopeForTest = amount;
        if (_scope is null)
        {
            _scope = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = ScopeShader } } };
            _scope.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            var root = _sleepVeil.GetParent();
            root.AddChild(_scope);
            root.MoveChild(_scope, 0);
        }
        var look = (ShaderMaterial)_scope.Material;
        look.SetShaderParameter("amount", amount);
        look.SetShaderParameter("aspect", _scope.Size.Y > 0 ? _scope.Size.X / _scope.Size.Y : 1.78f);
        look.SetShaderParameter("marks", fine ? 1f : 0f);
        _scope.Visible = amount > 0;
        ShowCross();
    }

    private bool _onSights;

    /// <summary>Zielt man über Kimme und Korn oder durch ein Visier? Dann weicht das Fadenkreuz.</summary>
    public bool OnSights
    {
        set
        {
            if (value == _onSights) return;
            _onSights = value;
            ShowCross();
        }
    }

    /// <summary>Im Rohr und über dem Visier sieht man die Mitte ohnehin, und im Tod stünde das Fadenkreuz mitten im Text.</summary>
    private void ShowCross()
    {
        bool seen = !_deathScreen.Visible && ScopeForTest < 0.5f && !_onSights && !_crossAway;
        _cross.Visible = seen && AimSpread is null;
        foreach (var arm in _arms) arm.Visible = seen && AimSpread is not null;
    }

    // ---------------- Zielen mit Bogen, Armbrust und Speer ----------------

    private readonly TextureRect[] _arms = new TextureRect[4]; // oben, unten, links, rechts

    /// <summary>
    /// Wie weit der nächste Schuss danebengehen kann, als Anteil der halben Bildhöhe; null: Man zielt nicht. Die vier Striche des Fadenkreuzes
    /// stehen mit ihrem inneren Ende dort, dazwischen landet er.
    /// </summary>
    public float? AimSpread { get; private set; }

    /// <summary>So blass ist das Fadenkreuz, solange die Waffe noch nicht schießen kann.</summary>
    private const float Pale = 0.3f;

    private bool _aimReady = true;

    /// <summary>Kann die Waffe schießen? Das Fadenkreuz ist dann voll, vorher blass.</summary>
    public bool AimReady
    {
        set
        {
            if (value == _aimReady) return;
            _aimReady = value;
            var shade = new Color(1, 1, 1, value ? 1 : Pale);
            _cross.Modulate = shade;
            foreach (var arm in _arms) arm.Modulate = shade;
        }
    }

    private void BuildArms(Control root)
    {
        for (int i = 0; i < _arms.Length; i++)
        {
            _arms[i] = Picture(Glyphs.CrossArm(upright: i < 2));
            _arms[i].SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _arms[i].Visible = false;
            root.AddChild(_arms[i]);
        }
    }

    public void SetAimSpread(float? spread)
    {
        if (spread == AimSpread) return;
        bool turned = (spread is null) != (AimSpread is null);
        AimSpread = spread;
        if (turned) ShowCross();
        if (spread is not { } far) return;
        var size = _arms[0].Texture.GetSize();
        float off = Mathf.Round(far * ((Control)_arms[0].GetParent()).Size.Y / 2 + size.Y / 2);
        for (int i = 0; i < _arms.Length; i++)
        {
            float x = i switch { 2 => -off, 3 => off, _ => 0 }, y = i switch { 0 => -off, 1 => off, _ => 0 };
            (_arms[i].OffsetLeft, _arms[i].OffsetRight, _arms[i].OffsetTop, _arms[i].OffsetBottom) = (x, x, y, y);
        }
    }
}
