using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Böden, die Zeit, Wetter und Füße gemacht haben (Vintage Story: dirtygravel, muddygravel, sludgygravel, strawbedding, trampledearth, bonysoil), und der
/// Schädelbruchstein. Außer dem Schlammkies (Grund tiefer Seen) und der Streu (ein Rezept) gibt es alles nur in Ruinen (<see cref="Gen.RuinDecay"/>).
/// </summary>
public static class MoreEarth
{
    private const ushort Dirty0 = BlockIds.MoreFrom + 400, Skull0 = BlockIds.MoreFrom + 440;

    /// <summary>Schmutziger Kies: trocken, feucht, dunkel (je rissig, schlicht, steinig), zuletzt ganz dunkel.</summary>
    public const int DirtyCount = 10;

    public const ushort MuddyGravel = Dirty0 + DirtyCount, SludgyGravel = Dirty0 + 11, StrawBedding = Dirty0 + 12, TrampledEarth = Dirty0 + 13, BonySoil = Dirty0 + 14;

    /// <summary>Feuerton im Boden: Nester in Sand und Kies aus Bauxit (Vintage Story: rawclay-fire).</summary>
    public const ushort FireClay = Dirty0 + 15;

    private const int Grounds = 15;

    public const int Cracked = 0, Plain = 1, Stony = 2;

    /// <param name="wet">0 trocken, 1 feucht, 2 dunkel, 3 ganz dunkel (nur schlicht).</param>
    public static ushort Dirty(int wet, int type) => (ushort)(Dirty0 + (wet >= 3 ? DirtyCount - 1 : wet * 3 + type));

    /// <summary>Schmutziger, matschiger oder schlammiger Kies: fällt wie Kies, taugt aber nicht als Zutat.</summary>
    public static bool IsDirtyGravel(ushort id) => id >= Dirty0 && id <= SludgyGravel;

    private static bool IsGround(ushort id) => id >= Dirty0 && id < Dirty0 + Grounds;

    // ---------------- Schädelbruchstein ----------------

    /// <summary>Gesteine des Schädelbruchsteins, als Stelle in <see cref="StoneWalls.Kinds"/>.</summary>
    public static readonly int[] SkullRocks = [1, 2, 3, 4, 5, 8];

    public static ushort Skull(int k) => (ushort)(Skull0 + k);

    public static int SkullTile(int k) => Tile(Grounds + k);

    public static bool IsSkull(ushort id) => id >= Skull0 && id < Skull0 + SkullRocks.Length;

    // ---------------- Kacheln und Blöcke ----------------

    public const int Looks = 3, TileCount = (Grounds + 7) * Looks;

    /// <summary>Platz des Feuertons in den Kacheln, hinter den Schädeln.</summary>
    internal const int FireClayLook = Grounds + 6;

    private static int Tile(int k) => MoreBlocks.Tile(MoreBlocks.TileEarth + k * Looks);

    private static readonly string[] Wetness = ["", "Feuchter schmutziger Kies", "Dunkler schmutziger Kies"];

    internal static IEnumerable<BlockDef> Defs()
    {
        BlockDef Ground(ushort id, string key, string name, float hardness, bool straw = false)
        {
            int tile = Tile(id - Dirty0);
            return new BlockDef(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = straw ? BlockMaterial.Plant : BlockMaterial.Soil };
        }
        string[] wet = ["dry", "wet", "dark"], type = ["cracked", "plain", "stony"], said = ["rissig", "schlicht", "steinig"];
        for (int w = 0; w < 3; w++)
        for (int t = 0; t < 3; t++)
            yield return Ground(Dirty(w, t), $"dirty_gravel_{wet[w]}_{type[t]}", (w == 0 ? "Schmutziger Kies" : Wetness[w]) + (t == Plain ? "" : $" ({said[t]})"), 0.7f);
        yield return Ground(Dirty(3, Plain), "dirty_gravel_very_dark", "Schwarzer schmutziger Kies", 0.7f);
        yield return Ground(MuddyGravel, "muddy_gravel", "Matschiger Kies", 0.65f);
        yield return Ground(SludgyGravel, "sludgy_gravel", "Schlammiger Kies", 0.65f);
        yield return Ground(StrawBedding, "straw_bedding", "Strohboden", 0.5f);
        yield return Ground(TrampledEarth, "trampled_earth", "Zertrampelte Erde", 0.65f);
        yield return Ground(BonySoil, "bony_soil", "Knochenerde", 0.65f);
        int clay = Tile(FireClayLook);
        yield return new BlockDef(FireClay, "fire_clay_ground", "Feuertonerde", RenderKind.Opaque, true, 0.8f, FireClay, clay, clay, clay) { Material = BlockMaterial.Soil };
        for (int k = 0; k < SkullRocks.Length; k++)
        {
            var (key, _, _) = StoneWalls.Names[SkullRocks[k]];
            int tile = Tile(Grounds + k);
            yield return new BlockDef(Skull(k), "skull_cobble_" + key, "Schädelbruchstein aus " + StoneWalls.Names[SkullRocks[k]].Of, RenderKind.Opaque, true, 2f, Skull(k), tile, tile, tile)
                { Material = BlockMaterial.Stone };
        }
    }

    // ---------------- Rezepte und Texte ----------------

    /// <summary>Rezept 40070: Strohboden (Vintage Story: Erde und Trockengras).</summary>
    internal static IEnumerable<Recipe> Recipes()
    {
        ushort soil = Items.Recipes.AnySoil, grass = ItemIds.DryGrass;
        yield return new Recipe(MoreBlocks.FirstRecipe + 70, new ItemStack(StrawBedding, 4), [grass, grass, grass, soil, soil, soil]) { Shape = "###/###" };
    }

    internal static string? Source(ushort id) => id switch
    {
        MuddyGravel => "Liegt in regenreichen Gegenden am Grund von Seen und Meeren, wo das Wasser tiefer ist; rutscht wie Kies",
        FireClay => "Liegt in hellen Nestern in Sand und Kies aus Bauxit; ein Block gibt 4 bis 5 Klumpen Feuerton",
        SludgyGravel => "Liegt in alten Ruinen, wo Wasser stand; rutscht wie Kies",
        StrawBedding => "Drei Trockengras über drei Erde geben 4. Für Ställe und Hütten",
        TrampledEarth => "Der Boden alter Ruinen, über den lange gelaufen wurde; Gras wächst darauf nicht",
        BonySoil => "Liegt in Gräbern und unter alten Ruinen. In der Waschpfanne kommen Knochen, Pfeilspitzen und manchmal Schmuckstücke heraus",
        _ when IsGround(id) => "Alter Kies aus Ruinen, voll Erde; rutscht wie Kies, ist aber zu schmutzig zum Verbauen und Auswaschen",
        _ when IsSkull(id) => "Nur in alten Ruinen: Bruchstein, in den jemand Schädel gemauert hat",
        _ => null,
    };
}
