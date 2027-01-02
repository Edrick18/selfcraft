using Selfcraft.Core.Items;

namespace Selfcraft.Core.Items
{
    public static partial class ItemIds
    {
        /// <summary>Gegenstände der weiteren Baustoffe (25000–25009): 0–6 Fliesen (<see cref="World.MoreTiles"/>), 7 die Waschpfanne mit Knochenerde, 8 und 9 altes und uraltes Brett (<see cref="OldBoard0"/>).</summary>
        public const ushort MoreFrom = 25000, WashPanBones = MoreFrom + 7;
    }
}

namespace Selfcraft.Core.World
{

    public static partial class BlockIds
    {
        /// <summary>
        /// Weitere Baustoffe aus Stein, Erde und Holz (40000–41999): die übrigen Gesteine (<see cref="MoreRocks"/>, 40000–40199),
        /// Sand und Kies je Gestein (<see cref="MoreSands"/>, 40200–40299), Fliesen (<see cref="MoreTiles"/>, 40300–40399), alte Böden und
        /// Schädelbruchstein (<see cref="MoreEarth"/>, 40400–40499), Kristalle (<see cref="MoreCrystals"/>, 40500–40599)
        /// und Weiteres aus Holz (<see cref="MoreWoods"/>, 40600–40711), dahinter die Stücke aus alten Brettern (<see cref="WoodVariants.OldFirst"/>, 40800–40969).
        /// </summary>
        public const ushort MoreFrom = 40000, MoreEnd = 42000;
    }

    /// <summary>
    /// Die Blöcke dieses Bereichs in der Reihenfolge der Kennungen, samt ihren Kacheln (ganz hinten im Atlas, gemalt in TextureAtlas.More.cs).
    /// Jede Gruppe steht in ihrer eigenen Datei und nennt hier nur, wie viele Kacheln sie braucht.
    /// </summary>
    public static class MoreBlocks
    {
        /// <summary>Erste Rezeptnummer: 0–39 Gesteine, 40–69 Fliesen, 70 Strohboden, 80–87 Holz, 90–97 alte Bretter (<see cref="Boards"/>).</summary>
        public const int FirstRecipe = 40000;

        // ---------------- Kacheln ----------------

        public const int TileRocks = 0, TileFloor = TileRocks + MoreRocks.TileCount, TileSands = TileFloor + MoreTiles.TileCount,
            TileEarth = TileSands + MoreSands.TileCount, TileCrystal = TileEarth + MoreEarth.TileCount, TileWoods = TileCrystal + MoreCrystals.TileCount,
            TileCount = TileWoods + MoreWoods.TileCount;

        public static int Tile(int k) => BlockRegistry.TileMore0 + k;

        /// <summary>Stelle der Kachel in diesem Bereich, sonst −1.</summary>
        internal static int Local(int tile) => tile >= BlockRegistry.TileMore0 && tile < BlockRegistry.TileMore0 + TileCount ? tile - BlockRegistry.TileMore0 : -1;

        /// <summary>Kachel der Abwandlung 1 oder 2; null: keine Kachel dieses Bereichs.</summary>
        public static int? Variant(int tile, int variant) => Local(tile) switch
        {
            < 0 => null,
            < TileRocks + MoreRocks.TileStain and var k => k % MoreRocks.Looks == 0 ? tile + variant : tile,
            >= TileSands and < TileCrystal and var k => (k - TileSands) % MoreSands.Looks == 0 ? tile + variant : tile,
            _ => tile,
        };

        /// <summary>Wie der Flächenbau die Kachel je Block wenden darf (TextureAtlas.Orientation); null: keine Kachel dieses Bereichs.</summary>
        public static int? Turns(int tile) => Local(tile) switch
        {
            < 0 => null,
            < TileFloor and var k => MoreRocks.Turns(k - TileRocks),
            >= TileSands and < TileEarth and var k => k - TileSands < MoreSands.TileCount / 2 ? 2 : 5, // Sand, Kies
            >= TileEarth and < TileCrystal and var k => (k - TileEarth) / MoreEarth.Looks < 12 ? 5 : (k - TileEarth) / MoreEarth.Looks is < 15 or MoreEarth.FireClayLook ? 2 : 4, // Schädel stehen aufrecht
            _ => 0,
        };

        /// <summary>Sand, Kies und Böden dieses Bereichs werden gedämpft, obwohl sie Naturboden sind: ihre Farben sind die kräftigen des Gesteins.</summary>
        public static bool Softens(int tile) => Local(tile) is >= TileSands and < TileEarth + 15 * MoreEarth.Looks or >= TileEarth + MoreEarth.FireClayLook * MoreEarth.Looks and < TileCrystal;

        /// <summary>Naturboden und Steine aus schon gedämpften Bildern behalten ihre Farbe (TextureAtlas.KeepsItsColor).</summary>
        public static bool KeepsColor(int tile) => Local(tile) switch
        {
            < 0 => false,
            < TileFloor and var k => MoreRocks.KeepsColor(k - TileRocks),
            >= TileEarth + 15 * MoreEarth.Looks and < TileEarth + MoreEarth.FireClayLook * MoreEarth.Looks => true, // Schädelbruchstein nimmt die Farben des Bruchsteins
            _ => false,
        };

        // ---------------- Blöcke ----------------

        internal static IEnumerable<BlockDef> Defs() => [.. MoreRocks.Defs(), .. MoreTiles.Defs(), .. MoreSands.Defs(), .. MoreEarth.Defs(), .. MoreCrystals.Defs(), .. MoreWoods.Defs()];

        /// <summary>Hängt an <paramref name="all"/> die Blöcke an (mit Lücken dazwischen).</summary>
        internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
        {
            var list = new List<BlockDef>(all);
            foreach (var def in Defs().OrderBy(d => d.Id))
            {
                if (list.Count > def.Id || def.Id >= BlockIds.MoreEnd) throw new InvalidOperationException($"Block {def.Key} ({def.Id}) überschneidet sich");
                while (list.Count < def.Id) list.Add(gap);
                list.Add(def);
            }
            return [.. list];
        }

        // ---------------- Gegenstände und Texte ----------------

        public static IEnumerable<Recipe> Recipes() => [.. MoreRocks.Recipes(), .. MoreTiles.Recipes(), .. MoreEarth.Recipes(), .. MoreWoods.Recipes()];

        public static IEnumerable<ItemDef> Items() => 
        [
            .. MoreTiles.ItemDefs(),
            .. Boards.OldDefs(),
            new ItemDef(ItemIds.WashPanBones, "wash_pan_bony_soil", "Waschpfanne mit Knochenerde", BlockRegistry.TileWashPanGravel, Tool: new(ToolKind.Pan, 1f, Panning.Passes, ItemRegistry.FistDamage)),
        ];

        public static bool Is(ushort id) => id >= BlockIds.MoreFrom && id < BlockIds.MoreEnd;

        /// <summary>Ist der Kurztext ein ganzer Satz, der ohne „Fundort:“ davor steht (<see cref="ItemCatalog.Explains"/>)?</summary>
        public static bool Explains(ushort id) => MoreSands.Is(id) || MoreCrystals.Is(id) || MoreEarth.Source(id) is not null || MoreWoods.Source(id) is not null;

        /// <summary>Kurztext: was es ist und woher es kommt; null: gehört nicht hierher.</summary>
        public static string? Source(ushort id) => MoreRocks.Source(id) ?? MoreTiles.Source(id) ?? MoreSands.Source(id) ?? MoreEarth.Source(id) ?? MoreCrystals.Source(id) ?? MoreWoods.Source(id)
            ?? (id == ItemIds.WashPanBones ? $"Mit der leeren Waschpfanne Rechtsklick auf Knochenerde; reicht für {Panning.Passes} Durchgänge, je Durchgang im Wasser stehend die rechte Maustaste halten" : null);
    }
}
