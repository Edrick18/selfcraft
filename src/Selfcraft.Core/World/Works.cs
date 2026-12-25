namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Fabrikbau (siehe World/Works.cs): jeder Baustein mit seiner gemeißelten Fassung gleich dahinter
    public const ushort SlagBrick = WorksFrom, SlagBrickCut = WorksFrom + 1;
}

/// <summary>
/// Fabrikbau: was aus den Abfällen der Öfen wird. Der Schlackenstein ist eine Mauer wie Ziegel und Feuerziegel, aus Schlacke gegossen und
/// mit Mörtel gesetzt; das Thomasmehl steht in <see cref="Items.WorksItems"/>. Bausteine liegen paarweise am Anfang der Gruppe: der volle
/// Block, dahinter derselbe gemeißelt (<see cref="Chiseled"/>, sein zweiter Zustand). Neue Bausteine nur hinten anfügen, andere Blöcke
/// der Gruppe ab Kennung <see cref="MasonryIds"/>.
/// </summary>
public static class Works
{
    /// <summary>Platz für Bausteine (Paare aus vollem und gemeißeltem Block) am Anfang der Gruppe.</summary>
    public const int MasonryIds = 64;

    /// <summary>Letzte vergebene gemeißelte Fassung; mit jedem neuen Baustein weiterrücken.</summary>
    private const ushort LastCut = BlockIds.SlagBrickCut;

    // Kacheln der Gruppe
    public const int TileSlagBrick = 0, TileThomasMeal = 1;

    public static readonly ModernKind[] Kinds =
    [
        Masonry(BlockIds.SlagBrick, "slag_brick", "Schlackenstein", 2.4f, TileSlagBrick), // so hart wie die Feuerziegelmauer
    ];

    private static ModernKind Masonry(ushort first, string key, string name, float hardness, int tile) => new(first, key, name)
    {
        Extra = 2, Render = RenderKind.Opaque, Interactable = false, Hardness = hardness, Material = BlockMaterial.Stone, Tile = tile,
        Tune = (def, n) => n == 0 ? def : def with { Key = "chiseled_" + key, Name = name + " (gemeißelt)", Render = RenderKind.Chiseled },
    };

    /// <summary>Ist das die gemeißelte Fassung eines Bausteins? Ihr Material ist die Kennung davor.</summary>
    public static bool IsCut(ushort id) => id >= BlockIds.WorksFrom && id <= LastCut && (id - BlockIds.WorksFrom & 1) != 0;

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Works, k);
}
