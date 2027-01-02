using System.Linq;
using System.Numerics;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>
/// Die Bilder aller Mosaike in der Nähe (<see cref="MosaicShelf"/>) auf der Grafikkarte: Blätter aus 16 × 16 Bildern, jeder Stein ein Bildpunkt, dazu die Verkleinerungen für die Ferne.
/// Fugen, Ränder und Glanz malt der Shader (BlockMaterials: mosaic_on), sie brauchen keinen Platz. Neue Bilder kommen einmal je Bild der Anzeige dazu; was liegt, wird nie neu geschrieben.
/// </summary>
public static class MosaicSheets
{
    private const int PerRow = 16, PerSheet = PerRow * PerRow, Side = Mosaics.Side, Width = PerRow * Side, Levels = 5;

    private static Texture2DArray? _sheets;
    private static byte[][] _pages = []; // je Blatt alle Stufen hintereinander, wie Godot sie liest
    private static int _shown;

    /// <summary>Für den Probelauf: so viele verschiedene Bilder liegen auf der Grafikkarte, und auf wie vielen Blättern.</summary>
    public static (int Pictures, int Sheets) Load => (_shown, _pages.Length);

    /// <summary>Beim Anlegen eines Materials, das Mosaike zeigt.</summary>
    public static void Give(ShaderMaterial material)
    {
        if (_sheets is null) Grow(1);
        material.SetShaderParameter("mosaics", _sheets!);
    }

    /// <summary>Lädt nach, was seit dem letzten Mal dazugekommen ist.</summary>
    public static void Step()
    {
        int count = MosaicShelf.Count;
        if (count == _shown || _sheets is null) return;
        int first = _shown / PerSheet, last = (count - 1) / PerSheet;
        for (; _shown < count; _shown++)
        {
            if (_shown / PerSheet >= _pages.Length) Grow(System.Math.Min(_pages.Length * 2, (ChunkMesher.MosaicSlots + PerSheet - 1) / PerSheet));
            Paint(_pages[_shown / PerSheet], _shown % PerSheet, MosaicShelf.Picture(_shown));
        }
        for (int s = first; s <= last; s++) _sheets.UpdateLayer(Picture(_pages[s]), s);
    }

    private static void Grow(int pages)
    {
        _pages = [.. _pages, .. Enumerable.Range(0, pages - _pages.Length).Select(_ => new byte[Offset(BitOperations.Log2(Width) + 1)])];
        _sheets ??= new Texture2DArray();
        _sheets.CreateFromImages([.. _pages.Select(Picture)]);
    }

    private static Image Picture(byte[] page) => Image.CreateFromData(Width, Width, true, Image.Format.Rgba8, page);

    /// <summary>Wo eine Stufe im Blatt anfängt.</summary>
    private static int Offset(int level) => Enumerable.Range(0, level).Sum(l => (Width >> l) * (Width >> l) * 4);

    /// <summary>Ein Bild in allen Stufen. Deckkraft: wie viel der Fläche Steine bedecken; in der feinsten Stufe steht dort außerdem, wie stark ein Stein glänzt.</summary>
    private static void Paint(byte[] page, int place, byte[] picture)
    {
        for (int level = 0; level < Levels; level++)
        {
            int n = Side >> level, step = 1 << level, x0 = place % PerRow * n, y0 = place / PerRow * n, start = Offset(level);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Godot.Vector3 sum = default;
                int laid = 0;
                float gloss = 0;
                for (int v = y * step; v < (y + 1) * step; v++)
                for (int u = x * step; u < (x + 1) * step; u++)
                {
                    if (picture[v * Side + u] is not (> 0 and var stone)) continue;
                    var (stuff, rgb) = (Mosaics.Of(stone).Stuff, Mosaics.Of(stone).Rgb);
                    var c = Color.Color8(rgb.R, rgb.G, rgb.B).SrgbToLinear();
                    sum += new Godot.Vector3(c.R, c.G, c.B);
                    laid++;
                    gloss = stuff switch { MosaicStuff.Glass => 1, MosaicStuff.Glaze => 0.55f, MosaicStuff.Stone => 0.2f, _ => 0.05f };
                }
                if (laid == 0) continue;
                sum /= laid;
                var mean = new Color(sum.X, sum.Y, sum.Z).LinearToSrgb();
                int at = start + ((y0 + y) * (Width >> level) + x0 + x) * 4;
                float cover = level == 0 ? 0.4f + 0.6f * gloss : (float)laid / (step * step);
                (page[at], page[at + 1], page[at + 2], page[at + 3]) = (Byte(mean.R), Byte(mean.G), Byte(mean.B), Byte(cover));
            }
        }
    }

    private static byte Byte(float v) => (byte)System.Math.Clamp(v * 255 + 0.5f, 0, 255);
}
