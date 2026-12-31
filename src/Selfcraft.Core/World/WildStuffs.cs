using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Blöcke der Stoffe aus der Natur (<see cref="WildStuffs"/>): 12400–12449.</summary>
    public const ushort StuffBlocksFrom = 12400, StuffBlocksTo = 12450;

    /// <summary>Kiefernstamm, an dem Harz ausgetreten ist, und derselbe, wenn es abgesammelt ist.</summary>
    public const ushort ResinLog = StuffBlocksFrom, ResinLogPicked = StuffBlocksFrom + 1;

    /// <summary>Stoppeln eines geschnittenen Rohrkolbens, am Ufer und im flachen Wasser.</summary>
    public const ushort CattailCut = StuffBlocksFrom + 2, CattailCutInWater = StuffBlocksFrom + 3;
}

/// <summary>
/// Stoffe, die man in der Welt absammelt und die wieder nachwachsen: Harz an Kiefern, Rohrkolben am Ufer. Zahlen aus Vintage Story 1.22.7. Reine Regeln, die Taten stehen in
/// <c>GameServer.Stuffs.cs</c>.
/// </summary>
public static class WildStuffs
{
    public static bool Is(ushort id) => id >= BlockIds.StuffBlocksFrom && id < BlockIds.StuffBlocksTo;

    /// <summary>Abgesammelt und auf dem Weg, wieder zu wachsen (die Zeit misst ein Zeitgeber am Block).</summary>
    public static bool Regrows(ushort id) => RegrowHours(id) > 0;

    /// <summary>So viele Spielstunden dauert es, bis es wieder da ist, 0 = wächst nicht nach.</summary>
    public static double RegrowHours(ushort id) => id switch
    {
        BlockIds.ResinLogPicked or MoreWoods.AcaciaResinPicked => ResinHours,
        BlockIds.CattailCut or BlockIds.CattailCutInWater => CattailHours,
        _ => 0,
    };

    // ---------------- Rohrkolben ----------------

    /// <summary>Stoppeln treiben nach so vielen Spielstunden wieder aus, aber nicht unter dieser Temperatur (°C).</summary>
    public const double CattailHours = 168, CattailMinTemp = 2;

    /// <summary>Stoppeln eines Rohrkolbens?</summary>
    public static bool IsCutCattail(ushort id) => id is BlockIds.CattailCut or BlockIds.CattailCutInWater;

    /// <summary>Was vom Rohrkolben stehen bleibt, wenn man ihn schneidet, 0 bei allem anderen.</summary>
    public static ushort CutTo(ushort id) => id == BlockIds.Cattail ? BlockIds.CattailCut : id == BlockIds.CattailInWater ? BlockIds.CattailCutInWater : (ushort)0;

    /// <summary>Die Pflanze, die aus den Stoppeln wieder wird.</summary>
    public static ushort GrownFrom(ushort cut) => cut == BlockIds.CattailCut ? BlockIds.Cattail : BlockIds.CattailInWater;

    // ---------------- Harz ----------------

    /// <summary>So viele der gewachsenen Kiefernstämme tragen Harz (Vintage Story „otherLogChance“ aller Kiefern).</summary>
    public const double ResinShare = 0.01;

    /// <summary>Abgesammeltes Harz ist nach so vielen Spielstunden wieder da.</summary>
    public const double ResinHours = 168;

    public static bool IsResinLog(ushort id) => id is BlockIds.ResinLog or BlockIds.ResinLogPicked or MoreWoods.AcaciaResin or MoreWoods.AcaciaResinPicked;

    /// <summary>Stamm, von dem man jetzt Harz nehmen kann.</summary>
    public static bool HasResin(ushort id) => id is BlockIds.ResinLog or MoreWoods.AcaciaResin;

    /// <summary>Derselbe Stamm mit abgesammeltem (oder wieder nachgewachsenem) Harz.</summary>
    public static ushort WithResin(ushort id, bool full) => (ushort)((id is BlockIds.ResinLog or BlockIds.ResinLogPicked ? BlockIds.ResinLog : MoreWoods.AcaciaResin) + (full ? 0 : 1));

    /// <summary>
    /// Der gewachsene Stamm an dieser Stelle der Welt: Manche Kiefer und Akazie trägt Harz. Hängt nur an der Stelle, kein anderer Zufall der Weltentstehung verschiebt sich.
    /// </summary>
    public static ushort GrownLog(long seed, int x, int y, int z, ushort log) =>
        log is BlockIds.PineLog or BlockIds.AcaciaLog && Hashing.Unit(seed + 0x4a72, x, y, z) < ResinShare ? log == BlockIds.PineLog ? BlockIds.ResinLog : MoreWoods.AcaciaResin : log;

    /// <summary>Der gewöhnliche Stamm dahinter: Harz ändert nichts daran, zu welchem Baum er gehört.</summary>
    public static ushort PlainLog(ushort id) => !IsResinLog(id) ? DeadWood.Plain(id) : id is BlockIds.ResinLog or BlockIds.ResinLogPicked ? BlockIds.PineLog : BlockIds.AcaciaLog;

    /// <summary>
    /// Kachel des Harzes auf Seite <paramref name="f"/> (0 oben, 1 unten, dann die vier Seiten), 0 keine. Es sitzt auf zwei gegenüberliegenden Seiten, damit man
    /// es von überall her sieht.
    /// </summary>
    public static int ResinCover(ushort id, int f, int x, int y, int z) =>
        f < 2 || !IsResinLog(id) || (f < 4) != (Hashing.Unit(0x4a73, x, y, z) < 0.5) ? 0
            : StuffParts.Tile(HasResin(id) ? StuffParts.ResinBark : StuffParts.ResinScar);
}

public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> StuffBlocks()
    {
        yield return Log(BlockIds.ResinLog, "pine_log_resin", "Kiefernstamm mit Harz", BlockIds.PineLog, TilePineTop, TilePineSide) with { Interactable = true };
        yield return Log(BlockIds.ResinLogPicked, "pine_log_resin_picked", "Kiefernstamm, Harz abgesammelt", BlockIds.PineLog, TilePineTop, TilePineSide);
        int stub = StuffParts.Tile(StuffParts.ReedStub);
        foreach (var (id, key) in new[] { (BlockIds.CattailCut, "cattail_cut"), (BlockIds.CattailCutInWater, "cattail_cut_water") })
            yield return new BlockDef(id, key, "Geschnittener Rohrkolben", RenderKind.Model, false, 0.15f, BlockIds.Air, stub, stub, stub)
                { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant, Box = (2, 0, 2, 14, 6, 14) };
    }
}
