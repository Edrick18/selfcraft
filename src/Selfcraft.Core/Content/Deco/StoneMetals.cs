using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bauen und Deko: Metallblöcke wie in Vintage Story (<c>blocktypes/metal/metalblock.json</c>), genietet aus sechs Blechen, glatt für die Metalle,
/// die es dort glatt gibt. Für Chrom, Platin, Titan, Uran und Edelstahl gibt es dort kein Rezept, für die Lote keinen Block.
/// </summary>
public static class StoneMetals
{
    public const ushort Riveted0 = 19030, Plain0 = 19050;

    /// <summary>Genietet. Nur hinten anfügen.</summary>
    public static readonly (Metal Metal, string Name)[] Riveted =
    [
        (Metal.Copper, "Genieteter Kupferblock"), (Metal.Bronze, "Genieteter Bronzeblock"), (Metal.Iron, "Genieteter Eisenblock"), (Metal.Steel, "Genieteter Stahlblock"),
        (Metal.Gold, "Genieteter Goldblock"), (Metal.Silver, "Genieteter Silberblock"), (Metal.Brass, "Genieteter Messingblock"), (Metal.Tin, "Genieteter Zinnblock"),
        (Metal.Lead, "Genieteter Bleiblock"), (Metal.Zinc, "Genieteter Zinkblock"), (Metal.Bismuth, "Genieteter Wismutblock"), (Metal.Nickel, "Genieteter Nickelblock"),
        (Metal.Electrum, "Genieteter Elektrumblock"), (Metal.Cupronickel, "Genieteter Kupfernickelblock"), (Metal.Molybdochalkos, "Genieteter Molybdochalkosblock"),
        (Metal.BlackBronze, "Genieteter Schwarzbronzeblock"), (Metal.MeteoricIron, "Genieteter Meteoreisenblock"),
    ];

    /// <summary>Glatt: nur die Metalle, die die Vorlage glatt kennt (Wismutbronze haben wir nicht als eigenes Metall). Nur hinten anfügen.</summary>
    public static readonly (Metal Metal, string Name)[] Plain =
    [
        (Metal.Copper, "Kupferblock"), (Metal.Bronze, "Bronzeblock"), (Metal.Iron, "Eisenblock"), (Metal.Steel, "Stahlblock"), (Metal.Gold, "Goldblock"),
        (Metal.Silver, "Silberblock"), (Metal.Lead, "Bleiblock"), (Metal.Cupronickel, "Kupfernickelblock"), (Metal.BlackBronze, "Schwarzbronzeblock"),
    ];

    public static ushort RivetedOf(Metal m) => (ushort)(Riveted0 + System.Array.FindIndex(Riveted, r => r.Metal == m));
    public static ushort PlainOf(Metal m) => (ushort)(Plain0 + System.Array.FindIndex(Plain, p => p.Metal == m));

    public static bool IsRiveted(ushort id) => id >= Riveted0 && id < Riveted0 + Riveted.Length;
    public static bool Is(ushort id) => IsRiveted(id) || id >= Plain0 && id < Plain0 + Plain.Length;

    public static Metal MetalOf(ushort id) => IsRiveted(id) ? Riveted[id - Riveted0].Metal : Plain[id - Plain0].Metal;

    /// <summary>Gibt es aus dem Metall Bleche? Sonst nimmt das Rezept je Platz zwei Barren, so viel Metall wie ein Blech.</summary>
    public static ushort? PlateOf(Metal m) => m == Metal.Brass ? ItemIds.BrassSheet
        : m is Metal.Copper or Metal.Bronze or Metal.Iron or Metal.Steel or Metal.Silver or Metal.Gold or Metal.BlackBronze or Metal.MeteoricIron
            ? ToolMaterials.Id(m, MaterialPart.Plate) : null;

    // ---------------- Kacheln: hinter denen der Gesteine, erst die genieteten, dann die glatten ----------------

    public const int TileRiveted0 = StoneRocks.TileMossEnd, TilePlain0 = TileRiveted0 + 17, TileEnd = TilePlain0 + 9;

    public static int TileOf(ushort id) => StoneRocks.Tile(IsRiveted(id) ? TileRiveted0 + id - Riveted0 : TilePlain0 + id - Plain0);
}
