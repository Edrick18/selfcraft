namespace Selfcraft.Core.Content.Classes;

/// <summary>
/// Die Kacheln der Wächterwaffen: angelaufenes, fast schwarzes Eisen (Fläche), eine blanke Kante (Schneide, Rand) und das Bild der Klinge im Fach,
/// aus ihrem Körper gezeichnet wie bei den übrigen Werkzeugen (darum eine eigene Kachel, die der Körper nicht benutzt).
/// </summary>
internal static class ClassTiles
{
    public const int Surface = 0, Edge = 1, BladeIcon = 2;

    private static readonly System.Lazy<byte[]> Blade = new(() => Meshing.TextureAtlas.ToolIconRgba(Items.ItemIds.GuardBlade, 0));

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index == BladeIcon)
        {
            var rgba = Blade.Value;
            int at = (y * 32 + x) * 4;
            return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
        }
        // Hammerschläge: ein grobes Raster, je Feld etwas heller oder dunkler; dazu ein feines Korn
        uint cell = (uint)((x / 5) * 73856093 ^ (y / 4) * 19349663 ^ index * 83492791);
        uint grain = (uint)(x * 2654435761u + y * 40503u + index * 977);
        int shade = (int)(cell % 5) * 4 - 8 + (int)((grain >> 7) % 5) - 2;
        var (r, g, b) = index == 0 ? (48, 50, 58) : (128, 134, 146);
        return ((byte)System.Math.Clamp(r + shade, 0, 255), (byte)System.Math.Clamp(g + shade, 0, 255), (byte)System.Math.Clamp(b + shade, 0, 255), 255);
    }
}
