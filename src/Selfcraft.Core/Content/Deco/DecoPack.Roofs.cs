using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Teil „Roofs“ von Bauen und Deko: die farbigen Dachziegel samt ihren rohen Sorten, ihre Kacheln, der Bienenkorbofen dazu und das verwitterte
// Strohdach (im Wasserfass). Die Dacharten selbst stehen in Roofs.Kinds, ihre Rezepte in RoofingItems.Prices.
public sealed partial class DecoPack
{
    internal const int RoofTileCount = DecoRoofTiles.Count;

    /// <summary>Kachel der Deckungen im Atlas (<see cref="DecoRoofTiles"/>).</summary>
    internal static int RoofTileOf(int k) =>
        BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Deco) + StoneTileCount + GlazeTileCount + TrophyTileCount + ShelfTileCount + k;

    private static readonly string[] RoofColorKeys = ["black", "brown", "cream", "fire", "gray", "orange", "tan"];

    private static readonly string[] RoofColorNames = ["schwarz", "braun", "cremefarben", "Feuerton", "grau", "orange", "hellbraun"];

    private IEnumerable<ItemDef> RoofItems()
    {
        yield return new ItemDef(DecoRoofIds.RawRed, "raw_roof_tile_red", "Ungebrannter Dachziegel (roter Ton)", BlockRegistry.TileRedClay);
        yield return new ItemDef(DecoRoofIds.RawFire, "raw_roof_tile_fire", "Ungebrannter Dachziegel (Feuerton)", BlockRegistry.TileFireClayFace);
        for (int c = 0; c < DecoRoofIds.Colored.Length; c++)
            yield return new ItemDef(DecoRoofIds.Colored[c], "roof_tile_" + RoofColorKeys[c], $"Dachziegel ({RoofColorNames[c]})", RoofTileOf(c * DecoRoofTiles.PerColor));
    }

    private IEnumerable<ProcessRecipe> RoofProcesses()
    {
        // Die Vorlage der rohen Dachziegel: aus rotem Ton geformt werden es rote (DecoRoofIds.ByClay); 128 Zellen Ton
        yield return new ProcessRecipe(ContainerKind.ClayForming, ItemIds.RedClayBall, DecoRoofIds.RawRed, (128 + Workpieces.VoxelsPerClay - 1) / Workpieces.VoxelsPerClay,
            RoofingItems.TilesFormed, Note: "Roten Tonklumpen in die Hand, Rechtsklick auf festen Boden, die Vorlage der rohen Dachziegel wählen und Schicht für Schicht formen.");
        const string kiln = "Rohe Dachziegel innen abstellen, unter jeden Rost Brennstoff legen, anzünden und die Ofentür schließen. ";
        foreach (ushort raw in new[] { ItemIds.RawRoofTile, DecoRoofIds.RawRed })
            for (int open = 0; open < 4; open++)
                yield return new ProcessRecipe(ContainerKind.BeehiveKiln, raw, DecoRoofIds.BeehiveFired(raw, open), Note: kiln + $"Offene Ofenklappen beim Fertigwerden: {open}.");
        yield return new ProcessRecipe(ContainerKind.BeehiveKiln, DecoRoofIds.RawFire, DecoRoofIds.TileFire, Note: kiln + "Wie viele Klappen offen stehen, ist gleich.");
    }

    private string? RoofSource(ushort id) => id switch
    {
        DecoRoofIds.RawRed => $"Aus rotem Ton geformt, mit derselben Vorlage wie der rohe Dachziegel, {RoofingItems.TilesFormed} auf einmal. In der Brenngrube werden daraus rote Dachziegel, im Bienenkorbofen hellbraune, orange, rote oder braune",
        DecoRoofIds.RawFire => $"Aus Feuerton geformt, {RoofingItems.TilesFormed} auf einmal. Gebrannt werden daraus Dachziegel aus Feuerton",
        DecoRoofIds.TileFire => "Rohe Dachziegel aus Feuerton in der Brenngrube oder im Bienenkorbofen brennen. Für Ziegeldächer",
        DecoRoofIds.TileCream => "Rohe Dachziegel aus blauem Ton im Bienenkorbofen brennen, alle Klappen zu. Für Ziegeldächer",
        DecoRoofIds.TileGray => "Rohe Dachziegel aus blauem Ton im Bienenkorbofen brennen, eine Klappe offen. Für Ziegeldächer",
        DecoRoofIds.TileBlack => "Rohe Dachziegel aus blauem Ton im Bienenkorbofen brennen, zwei oder drei Klappen offen. Für Ziegeldächer",
        DecoRoofIds.TileTan => "Rohe Dachziegel aus rotem Ton im Bienenkorbofen brennen, alle Klappen zu. Für Ziegeldächer",
        DecoRoofIds.TileOrange => "Rohe Dachziegel aus rotem Ton im Bienenkorbofen brennen, eine Klappe offen. Für Ziegeldächer",
        DecoRoofIds.TileBrown => "Rohe Dachziegel aus rotem Ton im Bienenkorbofen brennen, drei Klappen offen. Für Ziegeldächer",
        _ => null,
    };

    private IReadOnlyList<ModelBox>? RoofItemForm(ushort id) => DecoRoofIds.IsItem(id) ? Models.DecoRoofItem(id) : null;
}
