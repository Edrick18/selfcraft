using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket House: Aufnahme in die Blockliste, Klang, Körper und Sitzplätze.</summary>
public sealed partial class HousePack
{
    /// <summary>Die Blöcke des Pakets und dahinter die von Hand gelöschten Lampen an die Blockliste hängen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var more = Enumerable.Repeat(gap, HouseIds.First - all.Length).ToList();
        void Add(BlockDef def)
        {
            more.AddRange(Enumerable.Repeat(gap, def.Id - all.Length - more.Count));
            more.Add(def);
        }
        foreach (var own in ContentPacks.BlocksOf([ContentPacks.Of(ContentId.House)], all.Select(x => x.Key))) Add(own);
        for (ushort id = HouseIds.LampsOff; ElectricLamps.IsSwitchedOff(id); id++)
        {
            var lamp = all[ElectricLamps.Plain(id)];
            Add(lamp with { Id = id, Key = lamp.Key + "_off", LightEmission = 0 });
        }
        foreach (var def in SnuffedLamps.Blocks(id => all[id])) Add(def);
        return [.. all, .. more];
    }

    /// <summary>Woraus es klingt; null bei allem, was nicht zum Paket gehört.</summary>
    public static SoundGround? GroundOf(ushort id) => !HouseIds.Is(id) ? null : HouseIds.PartOf(id) switch
    {
        HousePart.Sofa or HousePart.TowelRail => SoundGround.Cloth,
        HousePart.Mirror or HousePart.Shower or HousePart.Fairy or HousePart.WallLight or HousePart.Tube => SoundGround.Glass,
        HousePart.Crockery => HouseIds.StyleOf(id) switch { 3 or 4 => SoundGround.Glass, 5 or HouseIds.WareBowl => SoundGround.Wood, _ => SoundGround.Stone },
        HousePart.Basin or HousePart.Tub or HousePart.Toilet or HousePart.Fireplace => SoundGround.Stone,
        _ when HouseIds.IsMetal(id) => SoundGround.Metal,
        _ => SoundGround.Wood,
    };

    /// <summary>Steht im Weg, aber nicht als Klotz: hält an seinem Umriss auf (<see cref="Bulk"/>).</summary>
    public static bool IsBulky(ushort id) => HouseIds.Is(id) && !HouseShapes.HasBoxes(id) && !HouseIds.IsFlat(id) && !HouseIds.IsLoose(id);

    // ---------------- Sitzen ----------------

    private static readonly SeatDef SofaSeat = new(7.4f, -1, 1.5, Arms: 10), ToiletSeat = new(7.6f, -1, 1.1), BathSeat = new(3.6f, 2, 2, Arms: 9.6f, Stretched: true);

    public static SeatDef? SeatOf(ushort id) => !HouseIds.IsSeat(id) ? null : HouseIds.PartOf(id) switch { HousePart.Sofa => SofaSeat, HousePart.Toilet => ToiletSeat, _ => BathSeat };

    /// <summary>Auf Sofa und Toilette schaut man nach vorn, in der Wanne vom Kopfende zum Hahn.</summary>
    public static int SitFacing(IBlockAccess world, BlockPos p, ushort id) => HouseIds.Facing(id) + (HouseIds.IsBath(id) ? 3 : 2) & 3;
}

/// <summary>Waschmaschine: nimmt den Farbstoff wieder aus Leinen und Kleidern. Zahlen vorläufig (Claude), in Vintage Story gibt es keine.</summary>
public static class Laundry
{
    public const int Slots = 6;

    /// <summary>Ein Waschgang für alle Felder: Sekunden, Watt; das Wasser steht bei <see cref="HouseIds.WaterUse"/>.</summary>
    public const double Seconds = 40;

    /// <summary>Gefärbtes Leinen und alles Tragbare, das Farbe annimmt.</summary>
    public static bool Washable(ushort id) => DyeItems.KindOf(id) == DyeItemKind.Linen || Wardrobe.Carries(id) && !Wool.WoolIds.IsColoured(id); // lose Wolle und Tuch gehören ins Fass

    /// <summary>Ist noch Farbe darin?</summary>
    public static bool IsDyed(ItemStack s) => !s.IsEmpty && (DyeItems.KindOf(s.Id) == DyeItemKind.Linen || Wardrobe.DyeOf(s) is not null);

    /// <summary>Dasselbe Stück ohne Farbe: Tuch wird wieder gebeiztes Leinen, die Beize sitzt fest.</summary>
    public static ItemStack Washed(ItemStack s) => !IsDyed(s) ? s : DyeItems.KindOf(s.Id) == DyeItemKind.Linen ? s with { Id = ItemIds.MordantLinen } : s with { Hue = 0 };
}
