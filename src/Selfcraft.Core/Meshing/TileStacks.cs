using System.Text;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Verteilt die Kacheln auf Texturstapel (in Godot je ein Texture2DArray). Viele Grafikkarten erlauben höchstens
/// <see cref="MaxLayers"/> Lagen je Stapel; mit einem höheren erschienen Blöcke dort falsch oder gar nicht.
/// Die Stapel folgen einfach der Kachelnummer (0–2047, 2048–4095 …). Netze und Modelle kennen nur die Nummer
/// (<see cref="MeshData.Layers"/>), den Stapel wählt der Shader. Kommen Kacheln dazu, entsteht von selbst ein weiterer Stapel.
/// </summary>
public static class TileStacks
{
    /// <summary>So viele Lagen kann jede Grafikkarte, auf der das Spiel laufen soll.</summary>
    public const int MaxLayers = 2048;

    /// <summary>Zahl der Stapel für <paramref name="tiles"/> Kacheln.</summary>
    public static int Count(int tiles) => (tiles + MaxLayers - 1) / MaxLayers;

    /// <summary>Kacheln des Stapels <paramref name="stack"/>: die erste Nummer und wie viele.</summary>
    public static (int First, int Layers) Range(int stack, int tiles)
    {
        int first = stack * MaxLayers;
        return (first, System.Math.Min(MaxLayers, tiles - first));
    }

    /// <summary>Name des Stapels im Shader.</summary>
    public static string Uniform(int stack) => $"tiles{stack}";

    /// <summary>
    /// Shadertext für <paramref name="tiles"/> Kacheln: die Stapel und <c>tile_color(uv, number)</c>, die Farbe der Kachel mit dieser Nummer, dazu
    /// <c>tile_color_grad</c> für Stellen, die je Block gedreht werden und darum ihre Mipmap-Stufe von der ungedrehten brauchen (Fernland).
    /// Alle Ecken eines Dreiecks tragen dieselbe Nummer, also nimmt ein Dreieck immer nur einen Zweig: Es wird je Bildpunkt einmal
    /// gelesen, und die Stufe der Mipmaps stimmt wie ohne Verzweigung.
    /// </summary>
    public static string ShaderCode(int tiles)
    {
        int count = Count(tiles);
        var code = new StringBuilder();
        for (int s = 0; s < count; s++)
            code.Append($"uniform sampler2DArray {Uniform(s)} : source_color, filter_nearest_mipmap, repeat_enable;\n");
        code.Append("vec4 tile_color(vec2 uv, float number) {\n    int tile = int(number + 0.5);\n");
        for (int s = 0; s < count; s++)
        {
            var (first, layers) = Range(s, tiles);
            string choice = s < count - 1 ? $"if (tile < {first + layers}) " : "";
            code.Append($"    {choice}return texture({Uniform(s)}, vec3(uv, float(tile - {first})));\n");
        }
        code.Append("}\nvec4 tile_color_grad(vec2 uv, float number, vec2 dx, vec2 dy) {\n    int tile = int(number + 0.5);\n");
        for (int s = 0; s < count; s++)
        {
            var (first, layers) = Range(s, tiles);
            string choice = s < count - 1 ? $"if (tile < {first + layers}) " : "";
            code.Append($"    {choice}return textureGrad({Uniform(s)}, vec3(uv, float(tile - {first})), dx, dy);\n");
        }
        return code.Append("}\n").ToString();
    }
}
