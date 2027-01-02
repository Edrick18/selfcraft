using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Große Bilder für Wände und Böden: Bretter, Ziegel, Steine und Balken wiederholten sich bisher von Block zu Block. Hier hat jeder Baustoff ein Bild, das mehrere
/// Kacheln breit und hoch ist; welche davon ein Block zeigt, folgt aus seiner Stelle in der Welt (<see cref="Panel.TileAt"/>, gerufen aus
/// <see cref="ChunkMesher"/>). Gezeichnet wird mit denselben Zeichnungen wie die einzelne Kachel (<see cref="TextureAtlas"/>), nur über die größere Fläche. Die einzelne
/// Kachel bleibt für Symbole, Möbel und das Fernland.
/// </summary>
public static class WallPanels
{
    /// <summary>
    /// Wie die Kacheln eines Bilds zu den Blöcken kommen. <paramref name="Rows"/>: jede Blockreihe ist ein Brett- oder Steinlager für sich und nimmt irgendeine Reihe des
    /// Bilds, beliebig verschoben. <paramref name="Posts"/>: dasselbe für senkrecht Gemasertes, Spalte für Spalte. <paramref name="Whole"/>: das Bild liegt fest auf der
    /// Wand, weil Steine über die Blockreihen hinweggehen.
    /// </summary>
    public enum Lie : byte { Rows, Posts, Whole }

    /// <param name="Tile">Die einzelne Kachel, die das Bild ersetzt.</param>
    /// <param name="First">Erste Kachel des Bilds, zeilenweise.</param>
    public sealed record Panel(int Tile, int First, int Wide, int High, Lie Lie)
    {
        /// <summary>
        /// Kachel für einen Block. <paramref name="across"/> zählt nach rechts, <paramref name="down"/> nach unten (Richtungen der Kachel), <paramref name="plane"/>
        /// kennzeichnet die Ebene der Wand.
        /// </summary>
        public int TileAt(int across, int down, int plane)
        {
            int col, row;
            if (Lie == Lie.Whole) (col, row) = (Mod(across, Wide), Mod(down, High));
            else if (Lie == Lie.Rows)
            {
                ulong h = Hashing.Hash(0x7a11, down, plane, 0);
                (col, row) = (Mod(across + (int)(h >> 8 & 0xff), Wide), (int)(h >> 20 & 0xffff) % High);
            }
            else
            {
                ulong h = Hashing.Hash(0x7a12, across, plane, 0);
                (col, row) = ((int)(h >> 20 & 0xffff) % Wide, Mod(down + (int)(h >> 8 & 0xff), High));
            }
            return First + row * Wide + col;
        }

        private static int Mod(int v, int n) => (v % n + n) % n;
    }

    /// <summary>
    /// Zahl der Kacheln. Steht hier als Rechnung, weil <see cref="BlockRegistry"/> sie braucht, bevor die Kacheln der Baustoffe feststehen; <see cref="All"/> prüft sie nach.
    /// Die Kacheln liegen am Ende des Atlas und stehen in keinem Spielstand.
    /// </summary>
    public const int Count = Woods * 12 + 9 * 8 + 9 * 8 + 2 * 8 + CourseTiles * 4 + PatternTiles * 2 + 21 * 8 + 17 * 8 + Woods * 8 + Woods * 8 + Barks * 4 + 8 + 3 * 8 + Woods * 4 + DecoDaubIds.Colors * 8
        + 3 * StoneWalls.Worked * 8 + 8 + Shingles.Count * 4 + Corroded.Count * 8 + 4 + 2 * 8 + Skulls * 12 + 8 + 2 * 8;

    private const int Woods = 12, Barks = 12, Skulls = 6, CourseTiles = BrickCourses.Colours * BrickCourses.Bonds, PatternTiles = BrickPatterns.Bonds * BrickPatterns.Colours;

    private static readonly Lazy<Panel[]> Panels = new(Lay);
    private static readonly Lazy<Panel?[]> ByTile = new(() =>
    {
        var at = new Panel?[BlockRegistry.TileCount];
        foreach (var p in Panels.Value) at[p.Tile] = p;
        return at;
    });
    private static readonly Lazy<Panel?[]> Lying = new(() =>
    {
        var at = new Panel?[BlockRegistry.TileCount];
        for (int w = 0; w < Woods; w++) for (int bare = 0; bare < 2; bare++) at[BuildBlocks.LaidTile(w, bare)] = Of(BuildBlocks.SideTile(w, bare));
        return at;
    });
    private static readonly Lazy<Panel[]> ByPart = new(() => [.. Panels.Value.SelectMany(p => Enumerable.Repeat(p, p.Wide * p.High))]);

    public static IReadOnlyList<Panel> All => Panels.Value;

    /// <summary>Das Bild zu einer einzelnen Kachel; null, wenn sie keins hat.</summary>
    public static Panel? Of(int tile) => (uint)tile < (uint)ByTile.Value.Length ? ByTile.Value[tile] : null;

    /// <summary>Das Bild, das um ein Viertel gedreht an die Stelle der Kachel tritt: Die liegenden Balken der Eckstämme nehmen das der stehenden. Sonst null.</summary>
    public static Panel? LyingOf(int tile) => (uint)tile < (uint)Lying.Value.Length ? Lying.Value[tile] : null;

    /// <summary>Ist das eine Kachel aus einem der Bilder?</summary>
    public static bool IsPart(int tile) => tile >= BlockRegistry.TilePanels0 && tile < BlockRegistry.TilePanels0 + Count;

    /// <summary>Die einzelne Kachel, für die diese steht: bei einem Teil eines Bilds die des Baustoffs, sonst sie selbst.</summary>
    public static int Plain(int tile) => IsPart(tile) ? Owner(tile).Tile : tile;

    /// <summary>Das Bild, zu dem eine seiner Kacheln gehört.</summary>
    public static Panel Owner(int part) => ByPart.Value[part - BlockRegistry.TilePanels0];

    private static Panel[] Lay()
    {
        var all = new List<Panel>();
        int next = BlockRegistry.TilePanels0;
        void Add(int tile, int wide, int high, Lie lie)
        {
            all.Add(new(tile, next, wide, high, lie));
            next += wide * high;
        }
        for (int w = 0; w < Woods; w++) Add(BuildBlocks.PlanksTile(w), 4, 3, Lie.Rows);
        for (int age = 0; age < 6; age++) Add(JoineryPack.OldPlanksTile(age), 4, 2, Lie.Rows);
        for (int k = 0; k < 3; k++) Add(MoreBlocks.Tile(MoreBlocks.TileWoods + k), 4, 2, Lie.Rows); // alte Akazie, altes und morsches Ebenholz
        Add(BlockRegistry.TileBrickWall, 4, 2, Lie.Rows);
        Add(BlockRegistry.TileOvFire, 4, 2, Lie.Rows);
        for (int c = 0; c < 7; c++) Add(KilnTiles.Tile(KilnTiles.Wall0 + c), 4, 2, Lie.Rows);
        Add(BlockRegistry.TileMudBrick, 4, 2, Lie.Rows);
        Add(BlockRegistry.TileMudBrickDark, 4, 2, Lie.Rows);
        for (int k = 0; k < CourseTiles; k++) Add(BuildBlocks.Tile(BuildBlocks.TileCourse + k), 2, 2, Lie.Rows);
        for (int k = 0; k < PatternTiles; k++) Add(HandcraftPack.Tile(HandcraftPack.TileCourse + k), 2, 1, Lie.Rows);
        foreach (int rock in StoneWalls.CobbleRocks) Add(StoneWalls.CobbleTile(rock), 4, 2, Lie.Whole);
        Add(BlockRegistry.TileDryStoneWall, 4, 2, Lie.Whole);
        foreach (int rock in StoneWalls.DryRocks) Add(StoneWalls.DryTile(rock), 4, 2, Lie.Whole);
        for (int w = 0; w < Woods; w++) Add(BuildBlocks.SideTile(w, 1), 2, 4, Lie.Posts);
        for (int p = 0; p < Woods; p++) Add(LaidLogs.PeeledSide(p), 2, 4, Lie.Posts);
        foreach (int bark in TextureAtlas.RibbedBarks) Add(bark, 1, 4, Lie.Posts);
        Add(BlockRegistry.TileCob, 4, 2, Lie.Whole);
        foreach (int daub in (int[])[BlockRegistry.TileWattleDaub, BlockRegistry.TileDaubWattleRaw, BlockRegistry.TileDaubWattleCracked]) Add(daub, 4, 2, Lie.Rows);
        for (int w = 0; w < Woods; w++) Add(BuildBlocks.SideTile(w, 0), 1, 4, Lie.Posts); // Viertelstämme mit Rinde
        for (int c = 0; c < DecoDaubIds.Colors; c++) Add(DecoPack.DaubTile(c), 4, 2, Lie.Whole);
        // Quader, rissig und verwittert, je Gestein: Lagen gehen nie über die Blockreihe hinaus
        for (int rock = 0; rock < StoneWalls.Worked; rock++) Add(Masonry.AshlarTile(rock), 4, 2, Lie.Rows);
        for (int rock = 0; rock < StoneWalls.Worked; rock++) Add(StoneWalls.CrackedTile(rock), 4, 2, Lie.Rows);
        for (int rock = 0; rock < StoneWalls.Worked; rock++) Add(StoneWalls.AgedTile(rock), 4, 2, Lie.Rows);
        Add(StoneWalls.FanTile(StoneWalls.Mixed), 4, 2, Lie.Whole); // einfarbige Fächer sind von Natur aus regelmäßig, im bunten wiederholten sich einzelne Steine
        for (int k = 0; k < Shingles.Count; k++) Add(BuildBlocks.Tile(BuildBlocks.TileShingle + k), 2, 2, Lie.Rows);
        for (int k = 0; k < Corroded.Count; k++) Add(BuildBlocks.Tile(BuildBlocks.TileCorroded + k), 4, 2, Lie.Rows);
        Add(BlockRegistry.Get(BlockIds.SlagBrick).TileSide, 2, 2, Lie.Rows);
        for (int k = 6; k < 8; k++) Add(OreTiles.RockTile(k), 4, 2, Lie.Whole); // roter und grüner Marmor: lange Adern
        for (int k = 0; k < Skulls; k++) Add(MoreEarth.SkullTile(k), 4, 3, Lie.Whole);
        Add(WeatherPack.PathTile, 4, 2, Lie.Whole);
        foreach (ushort ice in (ushort[])[FloraIds.GlacierIce, FloraIds.PackedGlacierIce]) Add(BlockRegistry.Get(ice).TileSide, 4, 2, Lie.Whole); // derselbe Riss in jedem Block
        if (next != BlockRegistry.TilePanels0 + Count) throw new InvalidOperationException($"WallPanels.Count ist {Count}, gebraucht werden {next - BlockRegistry.TilePanels0}");
        return [.. all];
    }
}
