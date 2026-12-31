using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Farbhilfe (<see cref="ComfortOptions.ColorAid"/>): liegt über allem, Welt wie Fenstern, und rechnet das fertige Bild um. Abgeschaltet gibt es sie nicht,
/// dann kostet sie auch nichts.
/// </summary>
public partial class ColorAid : CanvasLayer
{
    private const string Code = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, filter_nearest;
        uniform vec3 red; uniform vec3 green; uniform vec3 blue; // Zeilen der Matrix

        vec3 to_light(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
        vec3 to_dark(vec3 c) { return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }

        void fragment() {
            vec3 c = to_light(texture(screen, SCREEN_UV).rgb);
            COLOR = vec4(to_dark(clamp(vec3(dot(red, c), dot(green, c), dot(blue, c)), 0.0, 1.0)), 1.0);
        }
        """;

    private static ColorAid? _on;
    private readonly ShaderMaterial _look = new() { Shader = new Shader { Code = Code } };

    /// <summary>Für den Probelauf: Liegt sie über dem Bild?</summary>
    public static bool IsOn => _on is not null;

    /// <summary>Für den Probelauf: die mittlere Zeile der Matrix.</summary>
    public static Vector3 Green => _on?._look.GetShaderParameter("green").AsVector3() ?? Vector3.Up;

    public static void Apply(Window window, OptionValues v)
    {
        int aid = v.Int(ComfortOptions.ColorAid);
        if (aid == ComfortOptions.NoAid)
        {
            _on?.QueueFree();
            _on = null;
            return;
        }
        if (_on is null) window.CallDeferred(Node.MethodName.AddChild, _on = new ColorAid { Layer = 120, Name = "Farbhilfe" });
        var m = ColorAidMath.Matrix(aid, v.Float(ComfortOptions.ColorAidStrength));
        _on._look.SetShaderParameter("red", new Vector3(m[0], m[1], m[2]));
        _on._look.SetShaderParameter("green", new Vector3(m[3], m[4], m[5]));
        _on._look.SetShaderParameter("blue", new Vector3(m[6], m[7], m[8]));
    }

    public override void _Ready()
    {
        var veil = new ColorRect { Material = _look, MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(veil);
    }
}
