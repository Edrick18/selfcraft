using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Der Stoff der Bauvorschau: die Blöcke, wie sie dort stünden, blass und bläulich. Zwei Gänge: Der erste schreibt nur die Tiefe, der zweite malt nur das
/// Vorderste. Sonst schiene durch jede Wand, was dahinter steht, und man erkennte nichts.
/// </summary>
public static partial class BlockMaterials
{
    private static ShaderMaterial? _ghostDepth, _ghostPaint;
    private static string[]? _ghostShares;

    public static ShaderMaterial Ghost
    {
        get
        {
            if (_ghostDepth is not null) return _ghostDepth;
            _ghostDepth = Make("shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_always, shadows_disabled;\n" + Common + """

                void fragment() {
                    if (tile_color(UV, UV2.x).a < 0.5) discard;
                    ALBEDO = vec3(0.0);
                    ALPHA = 0.0;
                }
                """);
            string paint = OpaqueShader.Replace("render_mode cull_back", "#define BOTH_SIDES\nrender_mode cull_disabled").TrimEnd();
            _ghostPaint = Make(paint[..^1] + """

                    ALBEDO *= 0.8;
                    EMISSION = mix(EMISSION, vec3(0.42, 0.72, 0.95) * (0.25 + 0.75 * dot(EMISSION, vec3(0.33))), 0.35);
                    ALPHA = 0.66;
                }
                """);
            _ghostDepth.RenderPriority = -2;
            _ghostPaint.RenderPriority = -1;
            _ghostDepth.NextPass = _ghostPaint;
            MatchGhost();
            return _ghostDepth;
        }
    }

    /// <summary>Licht, Jahreszeit und Wind wie die Blöcke ringsum. Nur solange eine Vorschau zu sehen ist, darum steht ihr Stoff nicht in den Listen der anderen.</summary>
    public static void MatchGhost()
    {
        if (_ghostDepth is null) return;
        if (_ghostShares is null)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var entry in BothSides.Shader.GetShaderUniformList())
                if (entry.AsGodotDictionary() is var u && (Variant.Type)u["type"].AsInt32() != Variant.Type.Object) names.Add(u["name"].AsString()); // die Kacheln hat er schon
            _ghostShares = [.. names];
        }
        foreach (string name in _ghostShares)
        {
            var value = BothSides.GetShaderParameter(name);
            if (value.VariantType == Variant.Type.Nil) continue;
            _ghostDepth.SetShaderParameter(name, value);
            _ghostPaint!.SetShaderParameter(name, value);
        }
    }
}
