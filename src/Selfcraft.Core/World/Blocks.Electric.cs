using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Blöcke der Epoche Strom (Kennungen und Regeln in <see cref="Electrics"/>, Modelle in Models.Electric*.cs).</summary>
public static partial class BlockRegistry
{
    /// <summary>Kacheln: zuerst die Werkstoffe, dahinter je Gegenstand ein Symbol (<see cref="Electrics.IconItems"/>).</summary>
    public const int ElectricSurfaceTiles = 32, ElectricIconTiles = 32, ElectricTiles = ElectricSurfaceTiles + ElectricIconTiles;

    /// <summary>Der offene Rahmen (<see cref="Constructs"/>): geformt wie ein gemeißelter Block, lässt aber Licht hindurch.</summary>
    private static BlockDef ConstructBlock() => new(BlockIds.Construct, "construct", "Konstruktionsblock", RenderKind.Chiseled, true, 0.8f, BlockIds.Construct,
            TilePlanks, TilePlanks, TilePlanks)
        { Material = BlockMaterial.Wood, ItemTile = Electrics.IconTile(BlockIds.Construct) };

    private static IEnumerable<BlockDef> ElectricBlocks()
    {
        static (byte, byte, byte, byte, byte, byte) Flat(int mountDir, byte thick, byte from, byte to) => mountDir switch
        {
            0 => ((byte)(16 - thick), from, from, 16, to, to),
            1 => (0, from, from, thick, to, to),
            2 => (from, (byte)(16 - thick), from, to, 16, to),
            4 => (from, from, (byte)(16 - thick), to, to, 16),
            5 => (from, from, 0, to, to, thick),
            _ => (from, 0, from, to, thick, to),
        };
        // Kasten an der Wand: Breite x0..x1 (mittig), Höhe y0..y1, so weit steht er vor
        static (byte, byte, byte, byte, byte, byte) OnWall(int facing, byte x0, byte y0, byte depth, byte x1, byte y1) => PowerNet.FacingDir(facing) switch
        {
            0 => ((byte)(16 - depth), y0, x0, 16, y1, x1),
            1 => (0, y0, x0, depth, y1, x1),
            4 => (x0, y0, (byte)(16 - depth), x1, y1, 16),
            _ => (x0, y0, 0, x1, y1, depth),
        };
        // Lampen: um ihr Modell herum
        static (byte, byte, byte, byte, byte, byte) LampBox(string key, Mount mount, int facing, bool top) => (key, mount) switch
        {
            ("bulb_lamp", Mount.Floor) => (4, 0, 4, 12, 10, 12),
            ("bulb_lamp", Mount.Wall) => OnWall(facing, 5, 3, 10, 11, 13),
            ("bulb_lamp", _) => (4, 2, 4, 12, 16, 12),
            ("pendant_lamp", _) => (2, 2, 1, 15, 16, 15), // drei Arme, deshalb nicht mittig
            ("floor_lamp", _) => (2, 0, 2, 14, 16, 14),
            _ => top ? ((byte)0, (byte)0, (byte)4, (byte)16, (byte)15, (byte)12) : ((byte)4, (byte)0, (byte)4, (byte)12, (byte)16, (byte)12),
        };

        // Stehende Geräte sind so breit und hoch wie der Block, vorn und hinten bleibt etwas frei: von z0 bis z1, die Vorderseite zählt nach
        // Süden (Richtung 0) und dreht mit; der Wellenstummel hinten ragt wie bei den anderen Maschinen heraus
        static (byte, byte, byte, byte, byte, byte) Standing(int n, byte z0, byte z1) => (n & 3) switch
        {
            1 => ((byte)(16 - z1), 0, 0, (byte)(16 - z0), 16, 16),
            2 => (0, 0, (byte)(16 - z1), 16, 16, (byte)(16 - z0)),
            3 => (z0, 0, 0, z1, 16, 16),
            _ => (0, 0, z0, 16, 16, z1),
        };

        // Kabel: dünn an einer Seite des Blocks, man geht hindurch. Der Kasten reicht fast über die ganze Fläche, denn die Stränge laufen
        // bis zu den Rändern, und man soll sie überall treffen; was dahinter liegt, könnte man hier ohnehin nicht bebauen
        int[] cableTiles = [Electrics.TileCopperWire, Electrics.TileCloth, Electrics.TileSheath];
        foreach (var kind in Cables.Kinds.Take(Cables.Early)) // das Supraleiterkabel steht im Paket Steel
            for (int m = 0; m < 6; m++)
            {
                ushort id = (ushort)(kind.First + m);
                int tile = cableTiles[kind.Index];
                yield return new BlockDef(id, m == 0 ? kind.Key : $"{kind.Key}_{m}", kind.Name, RenderKind.Model, false, 0.15f, kind.First, tile, tile, tile)
                    { ItemTile = Electrics.IconTile(id), Box = Flat(Cables.MountDir(id), 4, 1, 15) };
            }
        yield return new BlockDef(BlockIds.CableDuct, "cable_duct", "Kabeldurchführung", RenderKind.Opaque, true, 1.6f, BlockIds.CableDuct,
                Electrics.TileDuctBrick, Electrics.TileDuctBrick, Electrics.TileDuctBrick)
            { Material = BlockMaterial.Stone, ItemTile = Electrics.IconTile(BlockIds.CableDuct) };

        // Geräte: je vier Richtungen, die meisten aus und an
        BlockDef Device(ushort first, int n, string key, string name, string onName, int tile, float hardness = 1.5f, bool solid = true, byte light = 0,
            BlockMaterial material = BlockMaterial.Stone, bool support = false)
        {
            ushort id = (ushort)(first + n);
            bool on = Electrics.IsOn(id);
            return new BlockDef(id, n == 0 ? key : $"{key}_{n}", on ? onName : name, RenderKind.Model, solid, hardness, first, tile, tile, tile)
            {
                Interactable = true, Material = material, ItemTile = Electrics.IconTile(id), LightEmission = on ? light : (byte)0, NeedsSupport = support,
            };
        }
        for (int n = 0; n < 8; n++)
            yield return Device(BlockIds.PowerSwitch, n, "power_switch", "Stromschalter", "Stromschalter (an)", Electrics.TileCeramic, 0.3f, false, material: BlockMaterial.Wood)
                with { Box = Electrics.IsOn((ushort)(BlockIds.PowerSwitch + n)) ? OnWall(n, 4, 2, 4, 12, 15) : OnWall(n, 4, 2, 12, 12, 14) }; // offen steht der Hebel weit vor
        for (int n = 0; n < 4; n++) yield return Device(BlockIds.Dynamo, n, "dynamo", "Dynamo", "Dynamo", Electrics.TileHousing) with { Box = Standing(n, 4, 15) };
        for (int n = 0; n < 4; n++) yield return Device(BlockIds.SteamGenerator, n, "steam_generator", "Dampfgenerator", "Dampfgenerator", Electrics.TileSteelDark, 2.5f) with { Box = Standing(n, 3, 16) };
        for (int n = 0; n < 5; n++)
            yield return new BlockDef((ushort)(BlockIds.Battery + n), n == 0 ? "battery" : $"battery_{n}", "Akku", RenderKind.Model, true, 1.5f, BlockIds.Battery,
                    Electrics.TileBatteryCase, Electrics.TileBatteryCase, Electrics.TileBatteryCase)
                { Interactable = true, Material = BlockMaterial.Wood, ItemTile = Electrics.IconTile(BlockIds.Battery) };
        for (int n = 0; n < 8; n++) yield return Device(BlockIds.ElectricMotor, n, "electric_motor", "Elektromotor", "Laufender Elektromotor", Electrics.TileHousing) with { Box = Standing(n, 4, 16) };
        for (int n = 0; n < 8; n++)
            yield return Device(BlockIds.DoorDrive, n, "door_drive", "Türantrieb", "Türantrieb (wach)", Electrics.TileBrass, 0.5f, false)
                with { Box = Flat(PowerNet.FacingDir(n), 5, 3, 13), Interactable = false };
        for (int n = 0; n < 8; n++) yield return Device(BlockIds.ElectricFurnace, n, "electric_furnace", "Elektroofen", "Glühender Elektroofen", Electrics.TileSteelDark, 2.5f, light: 9) with { Box = Standing(n, 1, 16) };
        for (int n = 0; n < 8; n++) yield return Device(BlockIds.Fridge, n, "fridge", "Kühlschrank", "Kühlschrank (kühlt)", Electrics.TileEnamel) with { Box = Standing(n, 1, 16) };
        for (int n = 0; n < 8; n++) yield return Device(BlockIds.Charger, n, "charger", "Ladestation", "Ladestation (lädt)", Electrics.TileHousing, light: 4) with { Box = Standing(n, 1, 15) };
        for (int n = 0; n < 8; n++) yield return Device(BlockIds.RadioBoard, n, "radio_board", "Funkbrett", "Funkbrett (an)", Electrics.TileScreenOff, light: 5) with { Box = Standing(n, 1, 15) };
        var stove = Stoves.ByKey("electric_range");
        for (int n = 0; n < 8; n++)
            yield return Device(BlockIds.ElectricStove, n, stove.Key, stove.Name, $"{stove.Name} (heiß)", Electrics.TileEnamel, 1.6f, support: true);

        foreach (var kind in ElectricLamps.Kinds)
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                bool on = ElectricLamps.IsOn(id);
                var (mount, facing, top) = ElectricLamps.Placement(id);
                bool dark = kind.Tall && !top; // der Mast der Hoflampe
                yield return new BlockDef(id, n == 0 ? kind.Key : $"{kind.Key}_{n}", on ? $"{kind.Name} (an)" : kind.Name, RenderKind.Model, false, 0.4f, kind.First,
                    Electrics.TileBrass, Electrics.TileBrass, Electrics.TileBrass)
                {
                    LightEmission = on && !dark ? kind.Light : (byte)0,
                    ItemTile = Electrics.IconTile(id),
                    Box = LampBox(kind.Key, mount, facing, top),
                };
            }
    }
}
