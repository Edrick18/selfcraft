using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

/// <summary>
/// Paket Weather (10): Schnee liegt wie in Vintage Story in bis zu sieben Schichten zu je zwei Pixeln. Die erste ist die alte Schneedecke
/// (<see cref="BlockIds.SnowLayer"/>), die weiteren sind eigene Blöcke; acht Schichten sind ein Schneeblock. Von selbst schneit es höchstens
/// drei Schichten hoch, höher häuft ihn nur die Schneeschaufel.
/// </summary>
public static class SnowLayers
{
    /// <summary>Erste Blockkennung des Pakets: Schichten zwei bis sieben, dahinter der Schneeblock.</summary>
    public const ushort From = (ushort)(BlockIds.ContentFrom + (int)ContentId.Weather * ContentPacks.BlocksPerPack);

    public const ushort SnowBlock = From + 6;

    /// <summary>Höchste Schicht, die Zahl der Schichten eines Schneeblocks und wie hoch es von selbst schneit.</summary>
    public const int Max = 7, Full = 8, NaturalMax = 3;

    public static bool Is(ushort id) => id == BlockIds.SnowLayer || (uint)(id - From) < Max - 1;

    /// <summary>Eine Schicht über der ersten: eigene Blöcke mit Körper.</summary>
    public static bool Deep(ushort id) => (uint)(id - From) < Max - 1;

    /// <summary>Zahl der Schichten, 0 bei allem anderen (auch beim Schneeblock).</summary>
    public static int Of(ushort id) => id == BlockIds.SnowLayer ? 1 : (uint)(id - From) < Max - 1 ? id - From + 2 : 0;

    public static ushort Block(int layers) =>
        layers <= 0 ? BlockIds.Air : layers == 1 ? BlockIds.SnowLayer : layers >= Full ? SnowBlock : (ushort)(From + layers - 2);

    /// <summary>Höhe des Körpers in Pixeln wie in Vintage Story: die erste Schicht gibt nach, dann zwei, ab der fünften vier Pixel.</summary>
    public static int BodyHeight(int layers) => layers <= 1 ? 0 : layers <= 4 ? 2 : 4;

    /// <summary>Jede Schicht bremst um 5 % (Vintage Story walkspeedmultiplier 0,95 bis 0,65).</summary>
    public static double Pace(int layers) => 1 - 0.05 * layers;

    /// <summary>So hoch schneit es auf diesem Grund von selbst: auf Laub und Dächern nur eine Schicht.</summary>
    public static int Cap(ushort ground) => Trees.IsLeaves(ground) || Roofs.Is(ground) ? 1 : NaturalMax;
}
