using System;
using Godot;

namespace Selfcraft.Game.Ui;

// Verschüttet: Vor den Augen sind nur noch Körner
public partial class Hud
{
    private const string BuriedShader = """
        shader_type canvas_item;
        uniform vec3 tint = vec3(0.7, 0.6, 0.4);
        uniform float amount = 0.0;

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

        void fragment() {
            // Körner dicht vor dem Auge: grobe und feine, zur Mitte hin fällt noch etwas Licht herein
            float grain = 0.55 * hash(floor(FRAGCOORD.xy / 26.0)) + 0.45 * hash(floor(FRAGCOORD.xy / 9.0) + 7.0);
            float light = (0.2 + 0.16 * grain) * (1.0 - 0.8 * smoothstep(0.05, 0.75, distance(UV, vec2(0.5))));
            COLOR = vec4(tint * light, amount);
        }
        """;

    private ColorRect? _buried;
    private float _buriedNow, _buriedTo;

    /// <summary>Für den Probelauf: wie dicht der Sand vor den Augen gerade ist (0 bis 1).</summary>
    public float BuriedForTest => _buriedNow;

    /// <summary>Steckt der Kopf in Sand oder Kies? Dessen Farbe, sonst null. Luft und Leben bleiben darüber zu sehen.</summary>
    public void SetBuried(Color? color, double delta)
    {
        _buriedTo = color is null ? 0 : 1;
        if (_buriedNow == _buriedTo && color is null) return;
        if (_buried is null)
        {
            _buried = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = BuriedShader } } };
            _buried.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            var root = _sleepVeil.GetParent();
            root.AddChild(_buried);
            root.MoveChild(_buried, 0);
        }
        var look = (ShaderMaterial)_buried.Material;
        _buriedNow = Mathf.MoveToward(_buriedNow, _buriedTo, (float)delta * (_buriedTo > 0 ? 20 : 6)); // schnell dunkel: dahinter sähe man durch die Welt
        if (color is { } c) look.SetShaderParameter("tint", new Vector3(c.R, c.G, c.B));
        look.SetShaderParameter("amount", _buriedNow);
        _buried.Visible = _buriedNow > 0;
    }
}
