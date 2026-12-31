namespace Selfcraft.Core.World;

/// <summary>Stück eines Tropfsteins: Gruppe kleiner Zapfen, Spitze, Mitte, dicke Wurzel, und die gleichmäßig dicke Säule dazwischen.</summary>
public enum DripPart : byte
{
    Cluster,
    Tip,
    Middle,
    Thick,
    Pillar,
}

/// <summary>Farbe eines Tropfsteins nach dem Gestein: Kalk hell, Stein und Granit grau, Schiefer und Basalt dunkel.</summary>
public enum DripTone : byte
{
    Lime,
    Grey,
    Dark,
}

// Wildnis, Gruppe Höhlen: Blöcke in Höhlen
public static partial class BlockIds
{
    /// <summary>Je Farbe acht Stücke (hängend und stehend: Gruppe, Spitze, Mitte, Wurzel) und die Säule.</summary>
    private const int DripTones = 3, DripKinds = 9;

    /// <summary>Glühwürmchenfäden an der Decke und Leuchtpilze am Boden, hinter den Tropfsteinen.</summary>
    public const ushort GlowThreads = CaveFrom + DripTones * DripKinds, GlowShroom = GlowThreads + 1;

    /// <summary>Zahl der Blöcke dieser Gruppe; Kennungen ab <see cref="CaveFrom"/>.</summary>
    public const int CaveCount = DripTones * DripKinds + 2;

    /// <summary>Nur in der Welt, nicht als Gegenstand zu bekommen.</summary>
    private static bool CaveOnly(ushort id) => true;

    public static bool IsDripstone(ushort id) => id >= CaveFrom && id < GlowThreads;

    /// <summary>Leuchter mit kühlem, blaugrünem Licht: Leuchtpilz und Glühwürmchen.</summary>
    public static bool IsCaveGlow(ushort id) => id is GlowThreads or GlowShroom or Content.LateIds.ShroomLantern || Content.LateIds.IsPaint(id);

    /// <summary>Tropfstein aus diesem Gestein; die Säule kennt kein Oben und Unten.</summary>
    public static ushort Dripstone(ushort rock, DripPart part, bool hangs)
    {
        var tone = rock switch
        {
            Limestone or Sandstone or Rocks.Chalk or Rocks.Marble => DripTone.Lime,
            Slate or Basalt or Rocks.Andesite => DripTone.Dark,
            _ => DripTone.Grey,
        };
        return (ushort)(CaveFrom + (int)tone * DripKinds + (part == DripPart.Pillar ? DripKinds - 1 : (int)part + (hangs ? 0 : 4)));
    }

    /// <summary>Farbe, Stück und Lage eines Tropfsteins.</summary>
    public static (DripTone Tone, DripPart Part, bool Hangs) DripOf(ushort id)
    {
        int k = id - CaveFrom, kind = k % DripKinds;
        return ((DripTone)(k / DripKinds), kind == DripKinds - 1 ? DripPart.Pillar : (DripPart)(kind & 3), kind < 4);
    }
}

public static partial class BlockRegistry
{
    /// <summary>Zahl der Kacheln dieser Gruppe ab <see cref="TileCave0"/>, gemalt in <c>TextureAtlas.WildsCave.cs</c>.</summary>
    public const int CaveTiles = 3 + 4;

    /// <summary>Kacheln: Tropfstein je Farbe (3), Hut und Stiel des Leuchtpilzes, Faden und Tropfen der Glühwürmchen.</summary>
    public static int TileDripstone(DripTone tone) => TileCave0 + (int)tone;
    public static int TileShroomCap => TileCave0 + 3;
    public static int TileShroomStem => TileCave0 + 4;
    public static int TileGlowThread => TileCave0 + 5;
    public static int TileGlowDrop => TileCave0 + 6;

    /// <summary>Kacheln, die von selbst leuchten (volles Licht in jeder Dunkelheit): Pilzhut und Tropfen der Glühwürmchen.</summary>
    public static bool IsCaveGlow(int tile) => tile == TileShroomCap || tile == TileGlowDrop;

    /// <summary>Licht der Glühwürmchen und Leuchtpilze: gerade so viel, dass eine Höhle schimmert (Kristalle 4, Fackel 14).</summary>
    public const byte GlowThreadLight = 5, GlowShroomLight = 6;

    private static IEnumerable<BlockDef> CaveBlocks()
    {
        string[] keys = ["lime", "grey", "dark"], names = ["Kalk", "Grauer ", "Dunkler "];
        string[] parts = ["cluster", "tip", "middle", "thick"];
        for (ushort id = BlockIds.CaveFrom; id < BlockIds.GlowThreads; id++)
        {
            var (tone, part, hangs) = BlockIds.DripOf(id);
            int tile = TileDripstone(tone);
            bool pillar = part == DripPart.Pillar;
            string key = pillar ? "column" : $"{(hangs ? "stalactite" : "stalagmite")}_{parts[(int)part]}";
            string name = tone == DripTone.Lime ? pillar ? "Kalksäule" : hangs ? "Kalk-Stalaktit" : "Kalk-Stalagmit"
                : names[(int)tone] + (pillar ? "Tropfstein" : hangs ? "Stalaktit" : "Stalagmit");
            var (wide, high) = part switch { DripPart.Cluster => (6, 9), DripPart.Tip => (3, 14), DripPart.Middle => (4, 16), DripPart.Thick => (6, 16), _ => (5, 16) };
            byte x0 = (byte)(8 - wide), x1 = (byte)(8 + wide), y0 = (byte)(hangs ? 16 - high : 0), y1 = (byte)(hangs ? 16 : high);
            // Dünne Stücke geben keinen Halt wie Kristalle und halten nur so breit auf, wie sie sind (Bulk), dicke sind fest. Mit der Hand zu brechen: es gibt einen Steinbrocken wie von
            // losen Steinen, für den ersten Stein muss man also nicht wieder an die Oberfläche
            yield return new BlockDef(id, $"dripstone_{keys[(int)tone]}_{key}", name, RenderKind.Model, part is DripPart.Thick or DripPart.Pillar,
                part is DripPart.Thick or DripPart.Pillar ? 1.6f : 0.7f, Items.ItemIds.StoneChunk, tile, tile, tile)
                { Material = BlockMaterial.Stone, Box = (x0, y0, x0, x1, y1, x1) };
        }
        int drop = TileGlowDrop, cap = TileShroomCap;
        yield return new BlockDef(BlockIds.GlowThreads, "glowworm_threads", "Glühwürmchenfäden", RenderKind.Model, false, 0.1f, BlockIds.Air, drop, drop, drop)
            { Material = BlockMaterial.Plant, Box = (2, 3, 2, 14, 16, 14), LightEmission = GlowThreadLight };
        yield return new BlockDef(BlockIds.GlowShroom, "glow_mushroom", "Leuchtpilz", RenderKind.Model, false, 0.1f, BlockIds.GlowShroom, cap, cap, cap)
            { Material = BlockMaterial.Plant, NeedsSupport = true, Box = (3, 0, 3, 13, 9, 13), LightEmission = GlowShroomLight };
    }
}
