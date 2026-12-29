using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Paket Erze: Körper der Brocken, Edelsteine, Barren und Schamottesteine (Pixel von der Blockecke, Mitte 8), dazu die Prospektierhacke.</summary>
public static partial class TextureAtlas
{
    /// <summary>Das Bild einer Prospektierhacke: ihr Körper, wie bei jedem Werkzeug (TextureAtlas.Hunt.cs).</summary>
    internal static (byte R, byte G, byte B, byte A) OrePickIcon(int tile, int x, int y) => ModelIconPixel(tile, x, y);
}

public static partial class Models
{
    /// <summary>Steinsarg (ein Trog aus Stein, glühend mit Glut am Boden), Deckel und Feuerziegelrost.</summary>
    internal static IReadOnlyList<ModelBox>? CoffinBlock(ushort id)
    {
        int stone = BlockRegistry.TileOvStone, brick = BlockRegistry.TileFireBrickFace, glow = BlockRegistry.TileOvFire;
        switch (id)
        {
            case OreIds.StoneCoffin or OreIds.StoneCoffinLit:
                return
                [
                    new(0, 0, 0, 16, 3, 16, id == OreIds.StoneCoffinLit ? glow : stone),
                    new(0, 3, 0, 2, 16, 16, stone), new(14, 3, 0, 16, 16, 16, stone),
                    new(2, 3, 0, 14, 16, 2, stone), new(2, 3, 14, 14, 16, 16, stone),
                ];
            case OreIds.StoneCoffinLid:
                return [new(0, 0, 0, 16, 3, 16, stone), new(2, 3, 2, 14, 5, 14, stone)];
            case OreIds.FireGrating:
                return GratingOf(brick);
            default: return null;
        }
    }

    /// <summary>Der Rost: zwei Wangen, darüber vier Stäbe mit Luft dazwischen.</summary>
    internal static IReadOnlyList<ModelBox> GratingOf(int brick) =>
    [
        new(0, 0, 0, 2, 13, 16, brick), new(14, 0, 0, 16, 13, 16, brick),
        new(0, 13, 0, 16, 16, 2.5f, brick), new(0, 13, 4.5f, 16, 16, 7, brick), new(0, 13, 9, 16, 16, 11.5f, brick), new(0, 13, 13.5f, 16, 16, 16, brick),
    ];

    internal static IReadOnlyList<ModelBox>? OreItemForm(ushort id, int firstTile)
    {
        if (OreLumps.Is(id)) return OreLumpForm(id); // Zinkblende, Wismutglanz und Chromit in den anderen Güten
        int Tile(int k) => firstTile + k;
        switch (id)
        {
            case OreIds.Diamond: return OreGem(Tile(OreTiles.Chunk0 + 12), 0);
            case OreIds.Emerald: return OreGem(Tile(OreTiles.Chunk0 + 13), 1);
            case OreIds.Peridot: return OreGem(Tile(OreTiles.Chunk0 + 14), 2);
            case OreIds.LooseObsidian: return ItemForm(OreIds.ObsidianChunk); // der lose Block sieht aus wie sein Brocken
        }
        if (OreIds.IsKilnBrick(id)) // ein Ziegel in seinem Farbton; roh noch mit einem Lehmbatzen
        {
            bool raw = id == OreIds.RawRedBrick;
            int t = KilnTiles.TileOf(id);
            var brick = new List<ModelBox> { new(2.5f, 5, 4.5f, 13.5f, raw ? 9.4f : 8.8f, 11.5f, t) };
            if (raw) brick.Add(new(12.2f, 5, 11.5f, 13.8f, 6.2f, 12.6f, t));
            return brick;
        }
        if (OreIds.HelveMetal(id) is { } helve) return OreHelveHead(ToolMaterials.SurfaceTile(helve), ToolMaterials.EdgeTile(helve));
        if (id >= OreIds.SilverNugget && id <= OreIds.MeteorChunk) return OreChunkForm(Tile(OreTiles.Chunk0 + id - OreIds.SilverNugget), id - OreIds.SilverNugget);
        int plain = System.Array.FindIndex(OreMetals.Plain, p => p.Item == id);
        if (plain >= 0) return OreIngotForm(Tile(OreTiles.Ingot0 + plain), Tile(OreTiles.IngotEdge0 + plain), plain);
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            if (id == OreIds.RawRefractory(tier)) return OreBrickForm(Tile(OreTiles.Raw0 + tier - 1), tier, raw: true);
            if (id == OreIds.Refractory(tier)) return OreBrickForm(Tile(OreTiles.Fired0 + tier - 1), tier, raw: false);
        }
        return null;
    }

    /// <summary>Der Kopf des Hammerwerks: ein schwerer Klotz mit dem Auge für den Stiel und einer blanken Schlagfläche.</summary>
    private static List<ModelBox> OreHelveHead(int surface, int edge) =>
    [
        // Maße wie am Amboss geschmiedet: 7 lang, 4 breit, 3 hoch
        new(3, 4.2f, 5.8f, 6.5f, 9.8f, 10.2f, surface), new(9.5f, 4.2f, 5.8f, 12, 9.8f, 10.2f, surface),
        new(6.5f, 4.2f, 5.8f, 9.5f, 9.8f, 7, surface), new(6.5f, 4.2f, 9, 9.5f, 9.8f, 10.2f, surface),
        new(12, 3.7f, 5.5f, 13.5f, 10.3f, 10.5f, edge), new(2, 5.1f, 6.8f, 3, 8.9f, 9.2f, surface),
    ];

    /// <summary>Brocken, Klingen, Köpfe und Pfeilspitze aus Obsidian: geformt wie die aus Feuerstein, in seinen Farben und ohne Rinde.</summary>
    private static (List<ModelBox> Boxes, float Size)? ObsidianForm(ushort id)
    {
        if (StoneAgeMaterials.Of(id) is not { Stuff: StoneAgeStuff.Obsidian, Part: <= StoneAgePart.Arrowhead } glass) return null;
        int face = StoneAgeMaterials.SurfaceTile(glass.Stuff), rim = StoneAgeMaterials.EdgeTile(glass.Stuff);
        if (glass.Part == StoneAgePart.Arrowhead) return (MfKnappedArrowhead(false, face, rim), 10);
        if (glass.Part != StoneAgePart.Chunk) return (StruckStone(id, glass.Part - StoneAgePart.Blade, false, face, rim), 11);
        var knob = new List<ModelBox>();
        MfLump(knob, 53, 0, 0, 0, 3.6f, 2.5f, 3.0f, 5, face, tile2: rim);
        return (knob, 8.5f);
    }

    /// <summary>Ein Brocken aus drei, vier Kanten; je Mineral etwas anders gestapelt.</summary>
    private static List<ModelBox> OreChunkForm(int t, int kind)
    {
        float a = kind % 4 * 0.5f, b = kind / 4 % 4 * 0.45f;
        return
        [
            new(3.5f, 4, 4.5f, 11.5f - a, 9.5f, 11, t),
            new(5 + b, 9.5f, 5.5f, 10, 12 - a, 10, t),
            new(10 - a, 4.5f, 6, 13, 8 + b, 10.5f, t),
            new(5.5f, 4.2f, 10.8f, 9.5f + b, 7.5f, 12.6f - a, t),
        ];
    }

    /// <summary>Ein geschliffen wirkender Kristall: Diamant spitz, Smaragd eckig, Peridot länglich.</summary>
    private static List<ModelBox> OreGem(int t, int shape) => shape switch
    {
        0 => [new(7, 2.5f, 7, 9, 4.5f, 9, t), new(5.5f, 4.5f, 5.5f, 10.5f, 6.5f, 10.5f, t), new(4, 6.5f, 4, 12, 9.5f, 12, t), new(5.5f, 9.5f, 5.5f, 10.5f, 11.5f, 10.5f, t)],
        1 => [new(5.5f, 3, 5.5f, 10.5f, 4.5f, 10.5f, t), new(4.5f, 4.5f, 4.5f, 11.5f, 11, 11.5f, t), new(5.5f, 11, 5.5f, 10.5f, 12.5f, 10.5f, t)],
        _ => [new(6.5f, 2, 7, 9.5f, 4, 9, t), new(5, 4, 5.8f, 11, 11.5f, 10.2f, t), new(6, 11.5f, 6.8f, 10, 13.5f, 9.2f, t)],
    };

    /// <summary>Ein Barren in Stufen; die Kerben obenauf zählen, welches Metall es ist.</summary>
    private static List<ModelBox> OreIngotForm(int surface, int edge, int kind)
    {
        var l = new List<ModelBox>
        {
            new(2, 6, 5.2f, 14, 7.4f, 10.8f, surface),
            new(2.6f, 7.4f, 5.8f, 13.4f, 8.6f, 10.2f, surface),
            new(3.2f, 8.6f, 6.4f, 12.8f, 9.4f, 9.6f, surface, TopTile: edge),
        };
        for (int i = 0; i <= kind % 3; i++) l.Add(new(4.5f + i * 2.6f, 9.4f, 7.2f, 5.7f + i * 2.6f + kind / 3 * 0.6f, 9.9f, 8.8f, edge));
        return l;
    }

    /// <summary>Ein Ziegel; der rohe ist etwas dicker und hat noch Krümel, je Stufe eine Prägung mehr.</summary>
    private static List<ModelBox> OreBrickForm(int t, int tier, bool raw)
    {
        var l = new List<ModelBox> { new(2.5f, 5, 4.5f, 13.5f, raw ? 9.4f : 8.8f, 11.5f, t) };
        float top = raw ? 9.4f : 8.8f;
        for (int i = 0; i < tier; i++) l.Add(new(4 + i * 2.8f, top, 7, 5.6f + i * 2.8f, top + 0.45f, 9, t));
        if (raw) l.Add(new(12.2f, 5, 11.5f, 13.8f, 6.2f, 12.6f, t));
        return l;
    }

    /// <summary>
    /// Die Prospektierhacke wie jedes Werkzeug aufrecht gebaut (Stiel entlang +Y, Pixel um die Mitte), damit die Faust sie am Stiel greift
    /// (Models.Tools.cs): lange Spitze nach +X, kurze Haue nach hinten.
    /// </summary>
    private static List<ModelBox> OrePickTool(Metal metal)
    {
        int s = ToolMaterials.SurfaceTile(metal), e = ToolMaterials.EdgeTile(metal), wood = BlockRegistry.TileToolWood; // nicht die Kachel eines Gegenstands: sonst zeichnet das Bild sich selbst
        return
        [
            new(-0.8f, -10.25f, -0.8f, 0.8f, 7, 0.8f, wood),
            new(-1, -11.25f, -1, 1, -10.25f, 1, wood),
            new(-1.4f, 5.8f, -1.1f, 1.4f, 8.6f, 1.1f, s),
            new(1.4f, 6.5f, -0.75f, 4.8f, 7.9f, 0.75f, s),
            new(4.8f, 6.1f, -0.5f, 6.8f, 7.3f, 0.5f, e),
            new(-4.2f, 6.5f, -0.75f, -1.4f, 7.9f, 0.75f, s),
            new(-5.3f, 5.6f, -0.9f, -4.2f, 8.8f, 0.9f, e),
        ];
    }
}
