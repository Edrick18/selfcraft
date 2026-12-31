using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Wie ein abgestorbener Stamm aussieht: mit Rinde, ohne, oder mit Moos auf der Rinde.</summary>
public enum DeadBark : byte { Bark, Bare, Mossy }

/// <summary>
/// Abgestorbene Bäume (Vorbild: Vintage Story, „deadtree“ und das gealterte Holz „aged“): stehende Stämme und Äste je Holzart, kahle liegende Stämme, verwitterte Stümpfe
/// und das trockene Holz, das sie geben. Stamm und Ast eines toten Baums zählen beim Fällen als ein Baum ohne Laub (<see cref="Plain"/>); mit lebenden Bäumen
/// seiner Art wächst er nie zusammen. Wo oben oder an einem Ast nichts mehr weitergeht, zeigt das Modell die Bruchstelle (<see cref="Mask"/>), deshalb braucht es
/// für abgebrochene Stämme keinen eigenen Block. Blöcke 48700–49199, vergeben bis 48825.
/// </summary>
public static class DeadWood
{
    public const ushort First = 48700, Room = 49200;

    /// <summary>Stehende Stämme: je Holz (<see cref="WildWood"/>) mit Rinde, ohne Rinde, bemoost.</summary>
    public const ushort Trunk0 = First;

    /// <summary>Äste: je Holz mit und ohne Rinde. Ein Ast reicht zu jedem toten Holz neben ihm.</summary>
    public const ushort Limb0 = First + 40;

    /// <summary>Liegende Stämme ohne Rinde: je Holz längs X und längs Z. Mit Rinde und Moos liegen sie schon lange im Wald (<see cref="BlockIds.FallenLogOf"/>).</summary>
    public const ushort Fallen0 = First + 70;

    /// <summary>Verwitterte Stümpfe ohne Rinde, je Holz.</summary>
    public const ushort Stump0 = First + 100;

    /// <summary>Trockener Stamm, wie man ihn mitnimmt und setzt: aufrecht, längs X, längs Z; dahinter dieselben angefangen (<see cref="LaidLogs.IsWorked"/>).</summary>
    public const ushort DryLog = First + 120, DryRest = DryLog + 3, End = DryRest + 3;

    private const int Barks = 3, LimbBarks = 2;

    public static bool Is(ushort id) => id is >= First and < Room;

    // ---------------- Kennungen ----------------

    public static ushort Trunk(int wood, DeadBark bark) => (ushort)(Trunk0 + wood * Barks + (int)bark);

    public static ushort Limb(int wood, bool bare) => (ushort)(Limb0 + wood * LimbBarks + (bare ? 1 : 0));

    public static ushort Fallen(int wood, bool alongZ) => (ushort)(Fallen0 + wood * 2 + (alongZ ? 1 : 0));

    public static ushort Stump(int wood) => (ushort)(Stump0 + wood);

    public static bool IsTrunk(ushort id) => id >= Trunk0 && id < Trunk0 + WildWood.Count * Barks;

    public static bool IsLimb(ushort id) => id >= Limb0 && id < Limb0 + WildWood.Count * LimbBarks;

    public static bool IsFallen(ushort id) => id >= Fallen0 && id < Fallen0 + WildWood.Count * 2;

    public static bool IsStump(ushort id) => id >= Stump0 && id < Stump0 + WildWood.Count;

    /// <summary>Stamm oder Ast eines stehenden toten Baums.</summary>
    public static bool Stands(ushort id) => IsTrunk(id) || IsLimb(id);

    /// <summary>Trockener Stamm, gesetzt oder liegend, ganz oder angefangen.</summary>
    public static bool IsDry(ushort id) => id is >= DryLog and < End;

    public static bool IsDryRest(ushort id) => id is >= DryRest and < End;

    /// <summary>Achse eines trockenen Stamms (<see cref="LaidLogs.Upright"/> …).</summary>
    public static int DryAxis(ushort id) => (id - DryLog) % 3;

    /// <summary>Steht nur in der Welt: Im Gepäck liegt allein der trockene Stamm.</summary>
    public static bool WorldOnly(ushort id) => Is(id) && id != DryLog;

    /// <summary>Holz eines toten Stamms, Asts oder Stumpfs (Nummer in <see cref="WildWood"/>).</summary>
    public static int WoodOf(ushort id) => IsTrunk(id) ? (id - Trunk0) / Barks : IsLimb(id) ? (id - Limb0) / LimbBarks : IsFallen(id) ? (id - Fallen0) / 2 : IsStump(id) ? id - Stump0 : -1;

    public static DeadBark BarkOf(ushort id) => IsTrunk(id) ? (DeadBark)((id - Trunk0) % Barks) : IsLimb(id) ? (DeadBark)((id - Limb0) % LimbBarks) : DeadBark.Bare;

    /// <summary>Für das Fällen ist alles Holz eines toten Baums eins; jeder andere Block bleibt, was er ist.</summary>
    public static ushort Plain(ushort id) => Stands(id) ? Trunk(WoodOf(id), DeadBark.Bark) : id;

    /// <summary>
    /// Als welcher Stamm ein toter Baum im Fernland steht: mit Rinde wie der lebende seiner Art, ohne Rinde so hell wie eine Birke. Dort ist im Feld des Stamms nur bis 32767 Platz.
    /// </summary>
    public static ushort FarLog(ushort id) => !Stands(id) ? id : BarkOf(id) == DeadBark.Bare ? BlockIds.BirchLog : WildWood.Look(WoodOf(id)).Log;

    // ---------------- Als Baum ----------------

    private static readonly TreeDef[] Trees13 = [.. Enumerable.Range(0, WildWood.Count).Select(w => new TreeDef((TreeKind)w, "Toter Baum", Trunk(w, DeadBark.Bark), DryLog, 0, 0, 0, 0, 0, 0, 0))];

    private static readonly TreeDef Dry = new(TreeKind.Oak, "Trockenes Holz", DryLog, DryLog, 0, 0, 0, 0, 0, 0, Content.JoineryIds.AgedPlanks);

    /// <summary>Die Baumart zu totem Holz (ohne Laub, gibt trockene Stämme), null für alles andere.</summary>
    public static TreeDef? DefOf(ushort id) => Stands(id) ? Trees13[WoodOf(id)] : IsDry(id) ? Dry : null;

    // ---------------- Nachbarn ----------------

    /// <summary>Seiten in der Reihenfolge der Bits von <see cref="Mask"/>.</summary>
    public static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    public const int Up = 1 << 2, Down = 1 << 3;

    /// <summary>
    /// Wohin das Holz weitergeht: je Seite ein Bit, wo ein Stamm oder Ast desselben toten Baums anschließt. Der Stamm fragt nur nach oben und unten, denn seine Äste
    /// kommen zu ihm.
    /// </summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int mask = 0, wood = WoodOf(id);
        bool trunk = IsTrunk(id);
        for (int s = 0; s < Sides.Length; s++)
        {
            var (dx, dy, dz) = Sides[s];
            if (trunk && dy == 0) continue;
            ushort next = near(dx, dy, dz);
            if (Stands(next) && WoodOf(next) == wood && (!trunk || IsTrunk(next))) mask |= 1 << s;
        }
        return mask;
    }

    // ---------------- Beute ----------------

    /// <summary>
    /// Was totes Holz beim Abbauen gibt, null: der eine Gegenstand aus <see cref="BlockDef.Drop"/>. Ein Stumpf gibt halb so viel wie ein Stamm, ein Ast Stöcke.
    /// </summary>
    public static List<ItemStack>? Roll(ushort id, Random rng)
    {
        if (!IsLimb(id) && !IsStump(id)) return null;
        var list = new List<ItemStack>();
        if (IsStump(id) && BlockDrops.Amount(rng, 1.5, 0.5) is > 0 and var wood) list.Add(new ItemStack(DeadWoodItems.DryFirewood, wood));
        if (BlockDrops.Amount(rng, 1.5, 0.5) is > 0 and var sticks) list.Add(new ItemStack(ItemIds.Stick, sticks));
        return list;
    }

    // ---------------- Kacheln ----------------

    /// <summary>Kacheln ab <see cref="BlockRegistry.TileLand0"/>: kahles, vergrautes Holz je Art, dann Bruchfläche, trockener Stamm (Seite, Hirnholz, gespalten) und trockenes Scheit.</summary>
    public const int TileBare = 0, TileBroken = WildWood.Count, TileDrySide = TileBroken + 1, TileDryEnd = TileDrySide + 1, TileDrySplit = TileDryEnd + 1, TileDryWood = TileDrySplit + 1,
        TileCount = TileDryWood + 1;

    public static int Tile(int k) => BlockRegistry.TileLand0 + k;

    // ---------------- Blöcke ----------------

    /// <param name="all">Die Blöcke davor: Härte kommt vom lebenden Stamm derselben Art.</param>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs(all))
        {
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }

    private static IEnumerable<BlockDef> Defs(BlockDef[] all)
    {
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, log, _, _, bark) = WildWood.Look(wood);
            for (int k = 0; k < Barks; k++)
            {
                int side = k == (int)DeadBark.Bare ? Tile(TileBare + wood) : bark;
                yield return new BlockDef(Trunk(wood, (DeadBark)k), $"dead_{key}_trunk{k switch { 0 => "", 1 => "_bare", _ => "_mossy" }}",
                    $"{k switch { 0 => "Abgestorbener", 1 => "Kahler", _ => "Bemooster toter" }} {name}stamm", RenderKind.Model, true, all[log].Hardness, DryLog, Tile(TileBroken), side, Tile(TileBroken))
                    { Material = BlockMaterial.Wood, NeedsTool = true, Box = (1, 0, 1, 15, 16, 15), ItemTile = side };
            }
        }
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, _, _, _, bark) = WildWood.Look(wood);
            for (int k = 0; k < LimbBarks; k++)
            {
                int side = k == 1 ? Tile(TileBare + wood) : bark;
                yield return new BlockDef(Limb(wood, k == 1), $"dead_{key}_limb{(k == 1 ? "_bare" : "")}", $"{(k == 1 ? "Kahler" : "Abgestorbener")} {name}ast", RenderKind.Model, true, 0.7f,
                    ItemIds.Stick, side, side, side) { Material = BlockMaterial.Wood, Box = (4, 4, 4, 12, 12, 12), ItemTile = side };
            }
        }
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, _, _, _, _) = WildWood.Look(wood);
            int side = Tile(TileBare + wood);
            for (int k = 0; k < 2; k++)
                yield return new BlockDef(Fallen(wood, k == 1), $"dead_{key}_fallen_{(k == 0 ? "x" : "z")}", $"Liegender kahler {name}stamm", RenderKind.Model, true, 1.5f, DryLog, side, side, side)
                    { Material = BlockMaterial.Wood, NeedsTool = true, Box = (0, 0, 0, 16, 15, 16), ItemTile = side };
        }
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            var (key, name, _, _, _, _) = WildWood.Look(wood);
            int side = Tile(TileBare + wood);
            yield return new BlockDef(Stump(wood), $"dead_{key}_stump", $"Verwitterter {name}stumpf", RenderKind.Model, true, 1.2f, DeadWoodItems.DryFirewood, Tile(TileBroken), side, side)
                { Material = BlockMaterial.Wood, NeedsTool = true, NeedsSupport = true, Box = (1, 0, 1, 15, 12, 15), ItemTile = side };
        }
        // Vintage Story (woodtyped/log.json, aged): eine Sorte für alle Hölzer, etwas mürber als frisches Holz
        for (int n = 0; n < 6; n++)
        {
            int axis = n % 3;
            bool whole = n < 3, up = axis == LaidLogs.Upright;
            int side = Tile(TileDrySide), end = up ? Tile(TileDryEnd) : side;
            yield return new BlockDef((ushort)(DryLog + n), $"dry_log{(whole ? "" : "_rest")}{(up ? "" : axis == LaidLogs.AlongX ? "_x" : "_z")}",
                "Trockener Stamm" + (!whole ? " (Rest)" : up ? "" : " (liegend)"), whole ? RenderKind.Opaque : RenderKind.Chiseled, true, 1.2f, whole ? DryLog : BlockIds.Air, end, side, end)
                { Material = BlockMaterial.Wood, NeedsTool = true, ItemTile = side };
        }
    }
}
