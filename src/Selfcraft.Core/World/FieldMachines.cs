using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Feldmaschinen (<see cref="FieldMachines"/>): 51200–51299.</summary>
    public const ushort FieldsFrom = 51200, FieldsTo = 51300;

    /// <summary>Dreschmaschine, Feldwinde und Umlenkrolle, je vier Richtungen (<see cref="Facings"/>).</summary>
    public const ushort Thresher = FieldsFrom, FieldWinch = FieldsFrom + 4, RopeSheave = FieldsFrom + 8;
}

/// <summary>Warum eine Feldwinde nicht mäht, das Wichtigste zuerst.</summary>
public enum WinchTrouble : byte { None, NoSheave, Blocked, Gap, NoMower, Full }

/// <summary>Was die Feldwinde gerade tut.</summary>
public enum WinchRun : byte { Waits, Out, Back }

/// <summary>
/// Feldmaschinen: die Sämaschine und die Mähmaschine hinter dem Rind (Gespann wie beim Pflug, <see cref="Draft"/>), die Dreschmaschine an Kurbel oder Welle und die
/// Feldwinde, die eine Mähmaschine an einem Seil über ein Feld zieht. Alle Regeln und Zahlen; vorläufig, Entwurf von Claude. Vintage Story kennt nichts davon.
/// </summary>
public static class FieldMachines
{
    public static bool Is(ushort id) => id is >= BlockIds.FieldsFrom and < BlockIds.FieldsTo;

    public static bool IsThresher(ushort id) => id is >= BlockIds.Thresher and < BlockIds.Thresher + 4;

    public static bool IsWinch(ushort id) => id is >= BlockIds.FieldWinch and < BlockIds.FieldWinch + 4;

    public static bool IsSheave(ushort id) => id is >= BlockIds.RopeSheave and < BlockIds.RopeSheave + 4;

    /// <summary>Erste Kennung einer Richtung, oder 0 (für <see cref="Facings.Base"/>).</summary>
    public static ushort FacingBase(ushort id) => id is >= BlockIds.Thresher and < BlockIds.RopeSheave + 4 ? (ushort)(id - (id - BlockIds.FieldsFrom & 3)) : (ushort)0;

    // ---------------- Blöcke ----------------

    private static IEnumerable<BlockDef> Defs()
    {
        IEnumerable<BlockDef> Faced(ushort first, string key, string name, float hardness, BlockMaterial material, int tile, (byte, byte, byte, byte, byte, byte) box, bool use) =>
            Enumerable.Range(0, 4).Select(f => new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, true, hardness, first, tile, tile, tile)
                { Interactable = use, Material = material, Box = box });
        foreach (var d in Faced(BlockIds.Thresher, "threshing_machine", "Dreschmaschine", 2, BlockMaterial.Wood, BlockRegistry.TileRotorTimber, (0, 0, 0, 16, 16, 16), true)) yield return d;
        foreach (var d in Faced(BlockIds.FieldWinch, "field_winch", "Feldwinde", 3, BlockMaterial.Stone, BlockRegistry.TileSteamCast, (0, 0, 0, 16, 13, 16), true)) yield return d;
        foreach (var d in Faced(BlockIds.RopeSheave, "rope_sheave", "Umlenkrolle", 2, BlockMaterial.Stone, BlockRegistry.TileSteamCast, (2, 0, 2, 14, 13, 14), false)) yield return d;
    }

    /// <summary>Hängt an <paramref name="all"/> die Blöcke der Gruppe an, mit Lücken dazwischen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs())
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Block {def.Key} der Feldmaschinen überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }

    // ---------------- Welle ----------------

    /// <summary>Die Welle geht bei Dreschmaschine und Feldwinde quer durch: So stehen mehrere hintereinander an einer Achse.</summary>
    public static bool HasShaft(ushort id) => IsThresher(id) || IsWinch(id);

    public static int ShaftDir(ushort id) => PowerNet.AxisOf(PowerNet.FacingDir(Facings.Of(id))) == 0 ? 4 : 0;

    public const int ThresherDemand = 3, WinchDemand = 4;

    public static int Demand(ushort id) => IsThresher(id) ? ThresherDemand : IsWinch(id) ? WinchDemand : 0;

    // ---------------- Hinter dem Rind ----------------

    /// <summary>So breit arbeiten Sämaschine und Mähmaschine (Felder nebeneinander), so viele Felder halten sie.</summary>
    public const int Rows = 3, DrillUses = 1500, ReaperUses = 1500;

    /// <summary>So viele Samen fasst der Saatkasten, so viele Garben liegen auf dem Tisch der Mähmaschine, bevor sie ein Bündel abwirft.</summary>
    public const int SeedBox = 128, TableSheaves = 6;

    /// <summary>Hängt man das an ein Tier im Halfter und geht dahinter her?</summary>
    public static bool IsImplement(ushort item) => item == ItemIds.Plow || item == FieldItems.Drill || item == FieldItems.Reaper;

    public static DraftWork WorkOf(ushort item) => item == ItemIds.Plow ? DraftWork.Plow : item == FieldItems.Drill ? DraftWork.Drill : item == FieldItems.Reaper ? DraftWork.Reaper : DraftWork.None;

    /// <summary>Geht jemand am Griff hinter diesem Tier her?</summary>
    public static bool HasGrip(DraftWork work) => work is DraftWork.Plow or DraftWork.Drill or DraftWork.Reaper;

    /// <summary>Wie viele Felder nebeneinander: der Pflug nach dem Tier, die Maschinen immer drei.</summary>
    public static int RowsOf(ushort implement, Entities.EntityKind animal) => implement == ItemIds.Plow ? Draft.PlowRows(animal) : Rows;

    /// <summary>Nur das Rind ist stark genug für die eisernen Maschinen.</summary>
    public static bool Pulls(Entities.EntityKind animal, ushort implement) => implement == ItemIds.Plow || animal == Entities.EntityKind.Cattle;

    /// <summary>
    /// Was durch die Rohre der Sämaschine rieselt. Zu groß sind die Steckhölzer von Maniok, die Schöpfe der Ananas und die Kürbiskerne; der Kürbis braucht außerdem rundum
    /// Platz für seine Ranken.
    /// </summary>
    public static CropDef? DrillCrop(ushort seed) =>
        Farming.PlantedBy(seed) is { } crop && crop != Farming.Pumpkin && crop != Farming.Cassava && crop != Farming.Pineapple ? crop : null;

    /// <summary>Hier fällt ein Korn hinein: offener Acker, auf dem nichts steht außer Unkraut oder einer toten Pflanze.</summary>
    public static bool Sowable(ushort ground, ushort above) => Soil.IsFarmland(ground) && (above is BlockIds.Air or BlockIds.DeadCrop or BlockIds.TallGrass);

    /// <summary>Reif und auf einem Halm: das schneidet der Messerbalken. Rüben, Kohl und Kräuter lässt er stehen.</summary>
    public static bool Reapable(ushort plant) => Farming.CropOf(plant) is { } crop && plant == crop.RipeStage && FieldItems.SheafOf(crop) != 0;

    // ---------------- Dreschmaschine ----------------

    /// <summary>Feld 0: Garben. Dahinter vier Felder für Korn, Samen, Fasern und Stroh.</summary>
    public const int SheafSlot = 0, FirstOut = 1, ThresherSlots = 5, SheavesIn = 32;

    /// <summary>Sekunden je Garbe bei voller Kraft oder an der Kurbel.</summary>
    public const double ThreshSeconds = 2;

    /// <summary>So viel kann höchstens aus einer Garbe kommen: Erst wenn davon in den Feldern noch Platz ist, läuft die nächste durch.</summary>
    public const int MostFromSheaf = 14;

    /// <summary>Halme, die beim Dreschen als Stroh (Trockengras) übrig bleiben; beim Flachs bleiben die Fasern, die er ohnehin gibt.</summary>
    public static int StrawOf(CropDef crop) => crop == Farming.Flax ? 0 : 1;

    /// <summary>Hat die Maschine etwas zu dreschen und Platz für alles, was dabei herauskommt?</summary>
    public static bool Threshes(IReadOnlyList<ItemStack> slots)
    {
        if (slots.Count < ThresherSlots || FieldItems.CropOf(slots[SheafSlot].Id) is not { } crop || slots[SheafSlot].IsEmpty) return false;
        int free = 0, need = 0;
        for (int i = FirstOut; i < ThresherSlots; i++) if (slots[i].IsEmpty) free++;
        foreach (ushort item in ThreshedFrom(crop))
        {
            bool room = false;
            for (int i = FirstOut; i < ThresherSlots; i++) room |= !slots[i].IsEmpty && slots[i].Id == item && slots[i].Count + MostFromSheaf <= ItemRegistry.MaxStack(item);
            if (!room) need++;
        }
        return need <= free;
    }

    /// <summary>Unten am Kornkasten greift man hinein, darüber dreht man die Kurbel (<paramref name="up"/>: Höhe des Blicks im Block).</summary>
    public static bool AtGrainBox(double up) => up < 0.4;

    /// <summary>Alles, was aus einer Garbe werden kann.</summary>
    public static ushort[] ThreshedFrom(CropDef crop) => StrawOf(crop) > 0 ? [.. Estate.Yields(crop), ItemIds.DryGrass] : Estate.Yields(crop);

    /// <summary>
    /// Was alle an einer Dreschmaschine sehen: welche Garben oben liegen, wie voll der Kornkasten ist (0 bis 4), wie viel Stroh hinten liegt (0 bis 4), ob es zu dreschen
    /// gibt und ob gerade jemand an der Kurbel dreht.
    /// </summary>
    public static ItemStack[] ThresherMarker(IReadOnlyList<ItemStack> slots, bool cranked = false)
    {
        var sheaves = slots[SheafSlot];
        int grain = 0, straw = 0;
        for (int i = FirstOut; i < ThresherSlots; i++)
            if (slots[i].IsEmpty) continue;
            else if (slots[i].Id == ItemIds.DryGrass) straw += slots[i].Count;
            else grain += slots[i].Count;
        if (sheaves.IsEmpty && grain == 0 && straw == 0 && !cranked) return [];
        int crop = sheaves.IsEmpty ? 0 : FieldItems.IndexOf(sheaves.Id) + 1;
        return [new ItemStack(BlockIds.Thresher, 1, 0, crop | sheaves.Count << 4 | Level(grain, 64) << 12 | Level(straw, 32) << 15 | (Threshes(slots) ? 1 << 18 : 0) | (cranked ? 1 << 19 : 0))];

        static int Level(int have, int full) => have == 0 ? 0 : System.Math.Clamp(1 + have * 3 / full, 1, 4);
    }

    public static ThresherView Thresher(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && shown[0].Id == BlockIds.Thresher && shown[0].Extra is var x
        ? new((x & 15) - 1, x >> 4 & 255, x >> 12 & 7, x >> 15 & 7, (x >> 18 & 1) != 0, (x >> 19 & 1) != 0) : new(-1, 0, 0, 0, false, false);

    // ---------------- Feldwinde ----------------

    /// <summary>So weit weg darf die Umlenkrolle stehen (Blöcke), so weit mindestens.</summary>
    public const int LongestStrip = 24, ShortestStrip = 4;

    /// <summary>Feld 0: die Mähmaschine am Seil. Dahinter die Garben im Gestell der Winde.</summary>
    public const int MowerSlot = 0, FirstSheaf = 1, WinchSlots = 10;

    /// <summary>So schnell zieht sie bei voller Kraft (Blöcke je Sekunde): beim Mähen und leer zurück.</summary>
    public const double MowSpeed = 0.7, HaulSpeed = 1.4;

    /// <summary>Wo die Mähmaschine wartet und wie nah sie an die Rolle kommt (Blöcke ab der Mitte der Winde und vor der Mitte der Rolle).</summary>
    public const double StartAt = 1.75, StopBefore = 1.35;

    /// <summary>Alle so viele Sekunden sieht die ruhende Winde nach, ob etwas reif ist.</summary>
    public const double LookSeconds = 3;

    /// <summary>Weg des Messerbalkens, wenn er diese Reihe (1 = gleich vor der Winde) geschnitten hat.</summary>
    public static double CutAt(int row, int length) => System.Math.Clamp(row - 0.1, StartAt, length - StopBefore);

    /// <summary>Die drei Felder in dieser Reihe vor der Winde (Pflanzen, also auf ihrer Höhe).</summary>
    public static IEnumerable<BlockPos> Across(BlockPos winch, int facing, int row)
    {
        var (dx, dz) = Facings.Dir(facing);
        for (int side = -1; side <= 1; side++) yield return winch.Offset(dx * row - dz * side, 0, dz * row + dx * side);
    }

    /// <summary>
    /// Der Streifen vor der Winde: wie weit bis zur Umlenkrolle (0 ohne) und was ihn stört. Er muss eben sein: überall Boden darunter und nichts Festes darauf.
    /// </summary>
    public static (int Length, WinchTrouble Trouble, BlockPos At) Strip(IBlockAccess world, BlockPos winch, ushort id)
    {
        int facing = Facings.Of(id);
        var (dx, dz) = Facings.Dir(facing);
        int length = 0;
        for (int n = 1; n <= LongestStrip && length == 0; n++)
            if (world.GetBlock(winch.X + dx * n, winch.Y, winch.Z + dz * n) is var there && IsSheave(there) && ((Facings.Of(there) ^ facing) & 1) == 0) length = n;
        if (length < ShortestStrip) return (0, WinchTrouble.NoSheave, winch);
        for (int row = 1; row < length; row++)
            foreach (var p in Across(winch, facing, row))
            {
                if (BlockRegistry.IsSolid(world.GetBlock(p.X, p.Y, p.Z))) return (length, WinchTrouble.Blocked, p);
                if (!BlockRegistry.IsSolid(world.GetBlock(p.X, p.Y - 1, p.Z))) return (length, WinchTrouble.Gap, p.Offset(0, -1, 0));
            }
        return (length, WinchTrouble.None, winch);
    }

    /// <summary>
    /// Was alle an einer Feldwinde sehen: ob eine Mähmaschine am Seil hängt, wo sie ist (Achtelblöcke), was sie tut, wie viele Garben auf ihrem Tisch und im Gestell liegen
    /// und von welcher Pflanze.
    /// </summary>
    public static ItemStack[] WinchMarker(IReadOnlyList<ItemStack> slots, double at, WinchRun run, int length, int cut)
    {
        if (slots[MowerSlot].IsEmpty && slots.All(s => s.IsEmpty) && length == 0) return [];
        int sheaves = 0, crop = 0;
        for (int i = FirstSheaf; i < slots.Count; i++)
            if (!slots[i].IsEmpty) (sheaves, crop) = (sheaves + slots[i].Count, FieldItems.IndexOf(slots[i].Id) + 1);
        int x = (slots[MowerSlot].IsEmpty ? 0 : 1) | (int)System.Math.Round(at * 8) << 1 | (int)run << 9 | length << 11 | System.Math.Min(cut, TableSheaves) << 16
            | System.Math.Min(sheaves, 255) << 19 | crop << 27;
        return [new ItemStack(BlockIds.FieldWinch, 1, 0, x)];
    }

    public static WinchView Winch(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && shown[0].Id == BlockIds.FieldWinch && shown[0].Extra is var x
        ? new((x & 1) != 0, (x >> 1 & 255) / 8.0, (WinchRun)(x >> 9 & 3), x >> 11 & 31, x >> 16 & 7, x >> 19 & 255, (x >> 27 & 15) - 1) : new(false, StartAt, WinchRun.Waits, 0, 0, 0, -1);

    // ---------------- Anschauen ----------------

    /// <summary>Die Zeile unter dem Namen; null für alles andere. <paramref name="turns"/>: Dreht sich die Welle?</summary>
    public static string? Line(IBlockAccess world, BlockPos pos, ushort id, IReadOnlyList<ItemStack>? shown, bool turns)
    {
        if (IsThresher(id))
        {
            var v = Thresher(shown);
            string sheaves = v.Sheaves == 0 ? "Keine Garben" : $"{v.Sheaves} {ItemRegistry.Get(FieldItems.Sheaf(v.Crop)).Name}";
            return sheaves + (v.Sheaves > 0 && !v.Work ? " · kein Platz mehr für das Korn" : v.Grain > 0 ? " · Korn liegt im Kasten" : "") + $" · braucht {ThresherDemand} Kraft oder eine Hand an der Kurbel";
        }
        if (!IsWinch(id)) return null;
        var w = Winch(shown);
        var (length, trouble, at) = Strip(world, pos, id);
        if (trouble == WinchTrouble.None && !w.Mower) trouble = WinchTrouble.NoMower;
        string say = trouble switch
        {
            WinchTrouble.NoSheave => $"Im {Facings.Name(Facings.Of(id))} fehlt eine Umlenkrolle, {ShortestStrip} bis {LongestStrip} Blöcke weit weg und genauso hoch",
            WinchTrouble.Blocked => $"Bei {at.X} {at.Y} {at.Z} ist etwas im Weg",
            WinchTrouble.Gap => $"Bei {at.X} {at.Y} {at.Z} fehlt der Boden",
            WinchTrouble.NoMower => "Am Seil hängt keine Mähmaschine",
            _ => (w.Run, turns) switch
            {
                (WinchRun.Waits, _) => $"Wartet auf reifes Korn, {length - 1} Blöcke weit",
                (_, false) => "Die Welle steht",
                (WinchRun.Out, _) => "Mäht",
                _ => "Holt die Mähmaschine zurück",
            },
        };
        return say + (w.Sheaves > 0 ? $" · {w.Sheaves} Garben im Gestell" : "") + $" · braucht {WinchDemand} Kraft";
    }

    /// <summary>Was hinter dem Rind auf der Maschine liegt: „Sämaschine: 40 Dinkelsamen“.</summary>
    public static string LoadText(DraftWork work, ItemStack load) => work switch
    {
        DraftWork.Drill => load.IsEmpty ? "Halfter, vor der leeren Sämaschine" : $"Halfter, vor der Sämaschine mit {load.Count} {ItemRegistry.Get(load.Id).Name}",
        DraftWork.Reaper => load.IsEmpty ? "Halfter, vor der Mähmaschine" : $"Halfter, vor der Mähmaschine mit {load.Count} {ItemRegistry.Get(load.Id).Name}",
        _ => "",
    };
}

/// <summary>Eine Dreschmaschine im Bild; <paramref name="Crop"/>: Platz in <see cref="FieldItems.Crops"/>, −1 ohne Garben.</summary>
public readonly record struct ThresherView(int Crop, int Sheaves, int Grain, int Straw, bool Work, bool Cranked);

/// <summary>Eine Feldwinde im Bild; <paramref name="Length"/>: Blöcke bis zur Umlenkrolle, 0 ohne.</summary>
public readonly record struct WinchView(bool Mower, double At, WinchRun Run, int Length, int Table, int Sheaves, int Crop);
