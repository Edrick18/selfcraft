using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

// Anzeige im Spiel: Schrift und Schleier über der Welt, Rahmen der kleinen Karte, Zeilen der Regelliste
public static partial class UiTheme
{
    private static Theme? _overWorld;

    /// <summary>Für Schrift, die ohne Brett darunter über der Welt steht: Der dunkle Saum hält sie vor Himmel und Schnee lesbar, die helle Farbe bei Nacht.</summary>
    public static Theme OverWorld => _overWorld ??= BuildOverWorld();

    private static Theme BuildOverWorld()
    {
        var t = new Theme { DefaultFontSize = 16 };
        t.SetColor("font_color", "Label", new Color("fdf3d9"));
        t.SetColor("font_outline_color", "Label", new Color("140a04"));
        t.SetConstant("outline_size", "Label", 5);
        t.SetColor("font_shadow_color", "Label", Colors.Transparent);
        return t;
    }

    /// <summary>Damit Kreide (<see cref="Stuff.Chalk"/>) in dieser Farbe erscheint. Für Farben, die etwas bedeuten und die es als Stoff nicht gibt.</summary>
    public static Color Dyed(string color)
    {
        var (r, g, b) = Sheet.Rgb(Stuff.Chalk, 6);
        var want = new Color(color);
        return new Color(want.R * 255 / r, want.G * 255 / g, want.B * 255 / b);
    }

    /// <summary>Lederfleck hinter dem Namen des Angeschauten.</summary>
    public static readonly StyleBox LookPatch = new PaintedBox(Carvings.Patch).Inset(14, 6, 8);

    /// <summary>Rahmen der kleinen Karte.</summary>
    public static StyleBox MapBorder(int margin) => new PaintedBox(Glyphs.Border, margin, Glyphs.BorderOver);

    /// <summary>Bretterwand hinter dem Laden.</summary>
    public static readonly StyleBox Backdrop = new PaintedBox(Glyphs.Backdrop, over: Glyphs.BackdropOver);

    // ---------------- Schleier ----------------

    private const string VeilShader = """
        shader_type canvas_item;
        uniform float middle = 1.0; // Deckkraft in der Mitte und am Rand, mal der Farbe
        uniform float rim = 1.0;

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

        void fragment() {
            // In Stufen zum Rand hin dichter, die Grenzen ausgefranst wie aufgetupfte Farbe
            vec2 dot_at = floor(FRAGCOORD.xy / 2.0);
            float grain = 0.6 * hash(dot_at) + 0.4 * hash(floor(dot_at / 3.0) + 5.0);
            float far = smoothstep(0.3, 1.0, distance(UV, vec2(0.5)) * 1.42);
            float tone = floor(far * 7.0 + grain) / 7.0;
            COLOR.a = clamp(COLOR.a * mix(middle, rim, clamp(tone, 0.0, 1.0)), 0.0, 1.0);
        }
        """;

    private static Shader? _veil;

    /// <summary>Farbe über dem ganzen Bild (Tod, Schmerz, Schlaf, Pause), am Rand dichter als in der Mitte. Die Farbe darf sich jedes Bild ändern.</summary>
    public static ColorRect Veil(Color color, float middle, float rim)
    {
        var look = new ShaderMaterial { Shader = _veil ??= new Shader { Code = VeilShader } };
        look.SetShaderParameter("middle", middle);
        look.SetShaderParameter("rim", rim);
        var veil = new ColorRect { Color = color, Material = look, MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return veil;
    }

    // ---------------- Regelliste ----------------

    public static readonly StyleBox RowQuiet = Row(false, false), RowHover = Row(true, false), RowFocus = Row(true, true);

    private static StyleBox Row(bool lit, bool ring)
    {
        var box = new PaintedBox((w, h, seed) => Glyphs.Line(w, h, lit, ring, seed), looks: 6).Inset(6, 3, 5);
        box.ContentMarginLeft = 0;
        return box;
    }

    /// <summary>Rötelstrich vor einer Regel, die von der Vorgabe abweicht.</summary>
    public static readonly StyleBox RowMark = new PaintedBox(Glyphs.Mark, looks: 4);

    /// <summary>Wachssiegel mit der Zahl der geänderten Regeln.</summary>
    public static readonly StyleBox Seal = new PaintedBox(Glyphs.Seal, looks: 4).Inset(8, 1, 3);
}
