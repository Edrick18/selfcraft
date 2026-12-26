using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Pilzzucht: Blöcke 14000–14099.</summary>
    public const ushort ShroomFarmFrom = 14000, ShroomFarmTo = 14100;

    /// <summary>Liegender Stamm mit Kerben (<see cref="ShroomLogs"/>), je Holz zwei Achsen: 14000–14023.</summary>
    public const ushort NotchedLog0 = ShroomFarmFrom;

    /// <summary>Strohbeet: drei Stufen beim Auslegen, dahinter das volle Beet in jedem Aussehen (<see cref="ShroomBeds"/>): 14030–14040.</summary>
    public const ushort StrawBed0 = ShroomFarmFrom + 30;

    public const ushort ShroomBox = ShroomFarmFrom + 42;
}

/// <summary>
/// Strohbeet und Pilzkasten. Das Beet legt man aus Trockengras auf Erde; wie viel daliegt, ob es nass ist und wie weit das Geflecht ist, sieht man ihm an, dafür hat jedes Aussehen
/// eine eigene Kennung. Der Kasten ist ein leerer Behälter aus Brettern, sein Inhalt wird wie bei anderen offenen Behältern darin gezeichnet.
/// </summary>
public static class ShroomBeds
{
    // ---------------- Strohbeet ----------------

    /// <summary>Feld des Trockengrases und der Brut im Strohbeet.</summary>
    public const int BedStraw = 0, BedSpawn = 1, BedSlots = 2;

    /// <summary>In so vielen Stufen wächst das Beet beim Auslegen; so hoch ist jede in Bildpunkten.</summary>
    public const int BedStages = 4, BedStep = 2;

    /// <summary>Trockengras je Stufe, so viel legt ein Griff.</summary>
    public const int GrassPerStage = ShroomFarm.GrassPerBed / BedStages;

    /// <summary>Wie das volle Beet aussieht: ohne Brut, frisch beimpft, fein durchzogen, dicht durchwachsen; jedes trocken und nass.</summary>
    public const int Webs = 4;

    private const ushort Full0 = BlockIds.StrawBed0 + BedStages - 1, BedEnd = Full0 + Webs * 2;

    public static bool IsBed(ushort id) => id is >= BlockIds.StrawBed0 and < BedEnd;

    /// <summary>Volles Beet: Es nimmt Brut an.</summary>
    public static bool IsFullBed(ushort id) => id is >= Full0 and < BedEnd;

    /// <summary>Stufe des Beets, 1 bis <see cref="BedStages"/>.</summary>
    public static int StageOf(ushort bed) => System.Math.Min(bed - BlockIds.StrawBed0 + 1, BedStages);

    /// <summary>Geflecht (0 bis <see cref="Webs"/> − 1) eines vollen Beets und ob es nass ist.</summary>
    public static (int Web, bool Wet) LookOf(ushort bed) => IsFullBed(bed) ? ((bed - Full0) / 2, (bed - Full0) % 2 == 1) : (0, false);

    /// <summary>Der Block zu so viel Trockengras; angebrochene Stufen zählen erst, wenn sie voll sind.</summary>
    public static ushort Bed(int grass, int web = 0, bool wet = false) => grass < ShroomFarm.GrassPerBed
        ? (ushort)(BlockIds.StrawBed0 + System.Math.Max(1, grass / GrassPerStage) - 1)
        : (ushort)(Full0 + System.Math.Clamp(web, 0, Webs - 1) * 2 + (wet ? 1 : 0));

    /// <summary>Kann man hier ein Strohbeet auslegen? Auf Erde oder Gras, nicht auf dem Acker, und darüber muss Platz sein.</summary>
    public static bool CanLay(IBlockAccess world, BlockPos ground)
    {
        ushort soil = world.GetBlock(ground.X, ground.Y, ground.Z), above = world.GetBlock(ground.X, ground.Y + 1, ground.Z);
        return Soil.GroundTier(soil) >= 0 && !Soil.IsFarmland(soil) && BlockRegistry.Get(above).Replaceable && !BlockRegistry.IsLiquid(above);
    }

    // ---------------- Pilzkasten ----------------

    /// <summary>Felder des Pilzkastens.</summary>
    public const int BoxCompost = 0, BoxManure = 1, BoxSpawn = 2, BoxEarth = 3, BoxSlots = 4;

    /// <summary>Wie viel dieses Stücks der Kasten jetzt noch nimmt, und in welches Feld: erst Kompost und Mist in beliebiger Reihenfolge, dann die Brut, zuletzt Erde darüber.</summary>
    public static (int Slot, int Count) Takes(IReadOnlyList<ItemStack> box, ItemStack held)
    {
        if (held.IsEmpty) return default;
        if (held.Id == ItemIds.Compost) return (BoxCompost, Room(BoxCompost, ShroomFarm.CompostPerBox));
        if (held.Id == ItemIds.Manure) return (BoxManure, Room(BoxManure, ShroomFarm.ManurePerBox));
        if (held.Id == ItemIds.Spawn) return (BoxSpawn, IsFilled(box) && box[BoxSpawn].IsEmpty && ShroomFarm.Fits(SpawnItems.KindOf(held), MyceliumHost.Box) ? 1 : 0);
        if (Soil.IsDirt(held.Id)) return (BoxEarth, !box[BoxSpawn].IsEmpty && box[BoxEarth].IsEmpty ? 1 : 0);
        return default;

        int Room(int slot, int most) => box[BoxSpawn].IsEmpty ? System.Math.Min(held.Count, most - box[slot].Count) : 0;
    }

    /// <summary>Kompost und Mist sind vollständig darin.</summary>
    public static bool IsFilled(IReadOnlyList<ItemStack> box) => box[BoxCompost].Count >= ShroomFarm.CompostPerBox && box[BoxManure].Count >= ShroomFarm.ManurePerBox;

    // ---------------- Pilze darauf ----------------

    /// <summary>Wo auf Beet und Kasten ein Pilz stehen kann (Bildpunkte): so viele, wie der größte Schub bringt, keiner dem anderen zu nah.</summary>
    public static readonly (float X, float Z)[] Spots = [(3.8f, 3.6f), (8.3f, 3.3f), (12.5f, 4.1f), (5.6f, 7.7f), (10.6f, 8.3f), (3.5f, 12.2f), (7.9f, 12.6f), (12.4f, 12.3f)];

    /// <summary>Hinter dem Aussehen stehen in der Anzeige die Pilze, jeder mit seinem Platz.</summary>
    public static ItemStack Fruit(ushort kind, int spot) => new(kind, 1, 0, spot + 1);

    /// <summary>Welche Pilze zu sehen sind, siehe <see cref="Fruit"/>.</summary>
    public static IEnumerable<(Mushroom Kind, int Spot)> FruitsIn(IReadOnlyList<ItemStack> shown, int slots)
    {
        for (int i = slots + 1; i < shown.Count; i++)
            if (Mushrooms.Of(shown[i].Id) is { } kind && shown[i].Extra is > 0 and var at && at <= Spots.Length) yield return (kind, at - 1);
    }

    // ---------------- Was der Server dazu meldet ----------------

    /// <summary>Hinter den Feldern steht in der Anzeige eines beimpften Behälters ein Stück, das kein Gegenstand ist: Geflecht (Stückzahl − 1) und Nässe.</summary>
    public static ItemStack Look(int web, bool wet) => new(ItemIds.Spawn, web + 1, 0, wet ? 1 : 0);

    /// <summary>Geflecht und Nässe aus der Anzeige, siehe <see cref="Look(int, bool)"/>.</summary>
    public static (int Web, bool Wet) LookAt(IReadOnlyList<ItemStack> shown, int slots) => shown.Count > slots ? (shown[slots].Count - 1, shown[slots].Extra != 0) : (0, false);
}

/// <summary>
/// Liegender Stamm mit Kerben: Das Messer schneidet eine nach der anderen in Rücken und Flanken, in jede kommt Brut, darüber Bienenwachs oder Fett. Wie viele es sind, steht in seiner Form,
/// Brut und Wachs liegen in seinem Behälter.
/// </summary>
public static class ShroomLogs
{
    /// <summary>Felder: die Brut und das Siegel.</summary>
    public const int SpawnSlot = 0, SealSlot = 1, Slots = 2;

    /// <summary>Die Kerben, von einem Ende zum anderen: Mitte längs, Ansatz quer, und an welcher Seite sie sitzen (0 oben, 1 und 2 an den Flanken).</summary>
    public static readonly (int Along, int Across, int Side)[] Notches = [(1, 3, 0), (4, 7, 1), (5, 10, 0), (9, 3, 0), (10, 7, 2), (13, 10, 0)];

    /// <summary>Maße einer Kerbe in Würfeln: längs, quer, tief.</summary>
    public const int Long = 2, Wide = 3, Deep = 2;

    private const int Cells = Long * Wide * Deep;

    public static bool Is(ushort id) => id >= BlockIds.NotchedLog0 && id < BlockIds.NotchedLog0 + LaidLogs.Blocks.Length;

    /// <summary>Der ganze liegende Stamm, aus dem dieser wurde.</summary>
    public static ushort Whole(ushort notched) => LaidLogs.Blocks[notched - BlockIds.NotchedLog0];

    /// <summary>
    /// Der gekerbte Stamm zu einem, der daliegt: gesetzt und liegend oder umgestürzt im Wald. 0: Er steht, ist geschält oder schon zerlegt, da wächst nichts Rechtes.
    /// </summary>
    public static ushort Of(ushort id)
    {
        if (Is(id)) return id;
        if (BlockIds.IsFallenLog(id) && LogWork.Start(id) is > 0 and var worked) id = LaidLogs.Whole(worked);
        return System.Array.IndexOf(LaidLogs.Blocks, id) is >= 0 and var k ? (ushort)(BlockIds.NotchedLog0 + k) : (ushort)0;
    }

    /// <summary>So viele Kerben hat diese Form.</summary>
    public static int Count(byte[]? shape) => shape is null ? 0 : System.Math.Clamp((Chiseled.Cells - Chiseled.Count(shape)) / Cells, 0, Notches.Length);

    /// <summary>Die Form mit so vielen Kerben.</summary>
    public static byte[] Shape(int axis, int notches)
    {
        var bits = Chiseled.Full();
        foreach (var notch in Notches.Take(notches))
        {
            var (x0, y0, z0, x1, y1, z1) = Hole(axis, notch);
            for (int y = y0; y < y1; y++)
            for (int z = z0; z < z1; z++)
            for (int x = x0; x < x1; x++)
                bits[Chiseled.Index(x, y, z) >> 3] &= (byte)~(1 << (Chiseled.Index(x, y, z) & 7));
        }
        return bits;
    }

    /// <summary>Der Hohlraum einer Kerbe in Würfeln (von einschließlich, bis ausschließlich).</summary>
    public static (int X0, int Y0, int Z0, int X1, int Y1, int Z1) Hole(int axis, (int Along, int Across, int Side) notch)
    {
        const int n = Chiseled.Size;
        var (a0, a1) = (notch.Along, notch.Along + Long);
        var (y0, y1, c0, c1) = notch.Side switch
        {
            0 => (n - Deep, n, notch.Across, notch.Across + Wide),
            1 => (notch.Across, notch.Across + Wide, 0, Deep),
            _ => (notch.Across, notch.Across + Wide, n - Deep, n),
        };
        return axis == LaidLogs.AlongX ? (a0, y0, c0, a1, y1, c1) : (c0, y0, a0, c1, y1, a1);
    }

    /// <summary>So lange dauert eine Kerbe in Sekunden, mit jedem Messer; der ganze Stamm so lange wie das Schälen.</summary>
    public const double Pause = LogWork.PeelSeconds / 6;

    /// <summary>
    /// Schneidet das Stück in der Hand hier die nächste Kerbe? Bei Eiche und Akazie schält das Messer sonst die Rinde ab, dort braucht die erste Kerbe Umschalt (<paramref name="sneak"/>); ist der Stamm
    /// angekerbt, geht es mit und ohne weiter. Ob er frei genug liegt, sagt <see cref="LogWork.LogAt"/>.
    /// </summary>
    public static bool Cuts(ItemStack held, ushort block, byte[]? shape, bool sneak)
    {
        if (ItemRegistry.Tool(held)?.Kind != ToolKind.Knife || Of(block) is not (> 0 and var notched)) return false;
        if (Is(block)) return Count(shape) < Notches.Length;
        return LaidLogs.Peeled(LaidLogs.LogOf(Whole(notched))) != 0 == sneak;
    }

    /// <summary>In ihm ist es dunkel: Was in seinen Kerben steckt, wird so hell gezeichnet wie der freie Platz daneben. Bei allen anderen Blöcken der Platz selbst.</summary>
    public static BlockPos LitFrom(IBlockAccess world, BlockPos pos)
    {
        if (!Is(world.GetBlock(pos.X, pos.Y, pos.Z))) return pos;
        foreach (var (dx, dy, dz) in new[] { (0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1) })
            if (BlockRegistry.Opacity(world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz)) < LightRegion.MaxLight) return pos.Offset(dx, dy, dz);
        return pos;
    }

    /// <summary>
    /// Was herauskommt, wenn man ihn abbaut: solange kein Siegel darauf ist, der ganze Stamm, danach nur noch Feuerholz, denn das Geflecht sitzt im Holz.
    /// </summary>
    public static ItemStack Rest(ushort notched, bool isSealed) => LaidLogs.LogOf(Whole(notched)) is var log && isSealed ? new ItemStack(ItemIds.Firewood, LogWork.Firewood(log)) : new ItemStack(log, 1);
}

public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> ShroomFarmBlocks(BlockDef gap, IReadOnlyList<BlockDef> all)
    {
        for (int k = 0; k < LaidLogs.Blocks.Length; k++)
        {
            var log = all[LaidLogs.Blocks[k]];
            yield return log with { Id = (ushort)(BlockIds.NotchedLog0 + k), Key = "notched_" + log.Key, Name = log.Name.Replace(" (liegend)", " mit Kerben"), Render = RenderKind.Chiseled };
        }
        for (int id = BlockIds.NotchedLog0 + LaidLogs.Blocks.Length; id < BlockIds.StrawBed0; id++) yield return gap;
        int beds = ShroomBeds.BedStages - 1 + ShroomBeds.Webs * 2;
        for (int n = 0; n < beds; n++)
        {
            ushort id = (ushort)(BlockIds.StrawBed0 + n);
            var (web, wet) = ShroomBeds.LookOf(id);
            var (top, side) = ShroomTiles.Bed(web, wet);
            yield return new BlockDef(id, n < ShroomBeds.BedStages ? $"mushroom_straw_{n + 1}" : $"mushroom_straw_{ShroomBeds.BedStages}_{web}{(wet ? "_wet" : "")}", "Strohbeet", RenderKind.Model, true, 0.4f, BlockIds.Air,
                top, side, side)
            {
                NeedsSupport = true, Interactable = true, Material = BlockMaterial.Plant, Box = (0, 0, 0, 16, (byte)(ShroomBeds.BedStep * ShroomBeds.StageOf(id)), 16),
            };
        }
        for (int id = BlockIds.StrawBed0 + beds; id < BlockIds.ShroomBox; id++) yield return gap;
        yield return new BlockDef(BlockIds.ShroomBox, "mushroom_box", "Pilzkasten", RenderKind.Model, true, 1.2f, BlockIds.ShroomBox, TilePlanks, TilePlanks, TilePlanks)
            { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood, Box = (0, 0, 0, 16, 9, 16) };
    }
}
