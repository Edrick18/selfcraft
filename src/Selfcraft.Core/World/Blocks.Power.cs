namespace Selfcraft.Core.World;

public static partial class BlockRegistry
{
    /// <summary>Vintage-Treue 5: senkrechte Achse und Achse entlang Z (213, 214), Winkelgetriebe je Ausrichtung (215–226).</summary>
    private static IEnumerable<BlockDef> PowerBlocks()
    {
        yield return new BlockDef(BlockIds.AxleY, "axle_y", "Achse (senkrecht)", RenderKind.Rotor, false, 0.8f, BlockIds.Axle, TileAxle, TileAxle, TileAxle)
            { Material = BlockMaterial.Wood, Box = (6, 0, 6, 10, 16, 10) };
        yield return new BlockDef(BlockIds.AxleZ, "axle_z", "Achse (Nord–Süd)", RenderKind.Rotor, false, 0.8f, BlockIds.Axle, TileAxle, TileAxle, TileAxle)
            { Material = BlockMaterial.Wood, Box = (6, 6, 0, 10, 10, 16) };
        for (int i = 0; i < PowerNet.GearCount; i++)
        {
            var id = (ushort)(BlockIds.AngledGear + i);
            var (a, b) = PowerNet.GearDirs(id);
            string key = i == 0 ? "angled_gear" : $"angled_gear_{a}{b}";
            string name = i == 0 ? "Winkelgetriebe" : $"Winkelgetriebe ({PowerNet.DirName(a)}–{PowerNet.DirName(b)})";
            yield return new BlockDef(id, key, name, RenderKind.Rotor, false, 0.8f, BlockIds.AngledGear, TilePlanks, TilePlanks, TilePlanks)
                { Material = BlockMaterial.Wood, Box = (2, 2, 2, 14, 14, 14), ItemTile = TileGear };
        }
    }

    /// <summary>
    /// Alles bewegt sich, Teil 3 (eigene Erfindung): Verteilergetriebe (354). Ein Tellerrad oben im Gestell greift in vier Räder an den
    /// Seiten, die Welle läuft oben und unten durch: alle sechs Seiten gleich schnell.
    /// </summary>
    private static IEnumerable<BlockDef> MotionBlocks()
    {
        yield return new BlockDef(BlockIds.Distributor, "distributor", "Verteilergetriebe", RenderKind.Model, false, 1.0f, BlockIds.Distributor, TilePlanks, TilePlanks, TilePlanks)
            { Material = BlockMaterial.Wood, Box = (1, 0, 1, 15, 16, 15), ItemTile = TileDistributorItem };
    }

    /// <summary>Vintage-Treue 6, Teil 2: großes Zahnrad (234), Bremse (235–238), Übertragung (239–242), Kupplung (243, 244).</summary>
    private static IEnumerable<BlockDef> PowerPartBlocks()
    {
        yield return new BlockDef(BlockIds.LargeGear, "large_gear", "Großes Zahnrad", RenderKind.Rotor, false, 1.2f, BlockIds.LargeGear, TilePlanks, TilePlanks, TilePlanks)
            { Material = BlockMaterial.Wood, Box = (2, 5, 2, 14, 11, 14), ItemTile = TileLargeGearItem };
        for (int i = 0; i < 4; i++)
        {
            bool z = i % 2 == 1, on = i >= 2;
            string dir = z ? " (Nord–Süd)" : "";
            yield return new BlockDef((ushort)(BlockIds.Brake + i), i == 0 ? "brake" : $"brake_{i}", on ? "Bremse (angezogen)" + dir : "Bremse" + dir,
                    RenderKind.Model, false, 1.0f, BlockIds.Brake, TilePlanks, TilePlanks, TilePlanks)
                { Material = BlockMaterial.Wood, Interactable = true, Box = (1, 0, 1, 15, 14, 15), ItemTile = TileBrakeItem };
        }
        for (int i = 0; i < 4; i++)
        {
            bool z = i % 2 == 1, on = i >= 2;
            string dir = z ? " (Nord–Süd)" : "";
            yield return new BlockDef((ushort)(BlockIds.Transmission + i), i == 0 ? "transmission" : $"transmission_{i}",
                    on ? "Übertragung (verbunden)" + dir : "Übertragung (getrennt)" + dir,
                    RenderKind.Model, false, 1.0f, BlockIds.Transmission, TilePlanks, TilePlanks, TilePlanks)
                { Material = BlockMaterial.Wood, Box = (1, 1, 1, 15, 15, 15), ItemTile = TileTransmissionItem };
        }
        yield return new BlockDef(BlockIds.Clutch, "clutch", "Kupplung (ausgerückt)", RenderKind.Model, false, 1.0f, BlockIds.Clutch, TilePlanks, TilePlanks, TilePlanks)
            { Material = BlockMaterial.Wood, Interactable = true, Box = (2, 0, 2, 14, 14, 14), ItemTile = TileClutchItem };
        yield return new BlockDef(BlockIds.ClutchEngaged, "clutch_engaged", "Kupplung (eingerückt)", RenderKind.Model, false, 1.0f, BlockIds.Clutch, TilePlanks, TilePlanks, TilePlanks)
            { Material = BlockMaterial.Wood, Interactable = true, Box = (2, 0, 2, 14, 14, 14), ItemTile = TileClutchItem };
    }
}
