using Godot;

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
    private void ShowCross() => _cross.Visible = !_deathScreen.Visible && ScopeForTest < 0.5f && !_onSights;
}
