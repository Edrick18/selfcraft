using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Eine elektrische Lampe: Licht (0–15), Verbrauch und wo sie sich anbringen lässt.</summary>
public sealed record ElectricLampKind(string Key, string Name, byte Light, double Watts, bool Floor, bool Wall, bool Ceiling, bool Tall = false)
{
    /// <summary>Erste Kennung (aus); zugleich der Gegenstand.</summary>
    public ushort First { get; init; }

    public int Index { get; init; }

    /// <summary>Stellungen: Boden, vier Wände, Decke (soweit vorhanden), bei der Hoflampe der Kopf. Dahinter dieselben noch einmal, an.</summary>
    public int Places => (Floor ? 1 : 0) + (Wall ? 4 : 0) + (Ceiling ? 1 : 0) + (Tall ? 1 : 0);

    public int Variants => Places * 2;

    /// <summary>So viele Blöcke weit hält sie Monster fern (wie bei <see cref="LampKind.SafeRadius"/>; bei der Hoflampe leuchtet der Kopf).</summary>
    public int SafeRadius => Light - 8 - (Tall ? 1 : 0);
}

/// <summary>
/// Elektrische Lampen: Sie leuchten, sobald genug Strom ankommt, und lassen sich über einen Schalter in der Leitung ausschalten. Regen
/// und Wind stören sie nicht. Halt und Anbringen wie bei den übrigen <see cref="Lamps"/>. Zahlen vorläufig.
/// </summary>
public static class ElectricLamps
{
    public static readonly ElectricLampKind[] Kinds = Number(
    [
        new("bulb_lamp", "Glühlampe", 14, 5, true, true, true),
        new("pendant_lamp", "Hängelampe", 15, 8, false, false, true),
        new("floor_lamp", "Stehlampe", 14, 5, true, false, false),
        new("yard_lamp", "Hoflampe", 15, 12, true, false, false, Tall: true),
    ]);

    private static ElectricLampKind[] Number(ElectricLampKind[] kinds)
    {
        int next = BlockIds.ElectricLampFrom;
        for (int i = 0; i < kinds.Length; i++)
        {
            kinds[i] = kinds[i] with { First = (ushort)next, Index = i };
            next += kinds[i].Variants;
        }
        if (next != BlockIds.ElectricEnd) throw new InvalidOperationException($"Elektrische Lampen enden bei {next}, erwartet {BlockIds.ElectricEnd}");
        return kinds;
    }

    /// <summary>Eine der elektrischen Lampen, auch eine von Hand ausgeschaltete.</summary>
    public static bool Is(ushort id) => id >= BlockIds.ElectricLampFrom && id < BlockIds.ElectricEnd || IsSwitchedOff(id);

    // ---------------- Schalter an der Lampe ----------------

    /// <summary>Alle Stellungen aller Arten; so viele Kennungen haben die von Hand ausgeschalteten ab <see cref="Content.HouseIds.LampsOff"/>.</summary>
    public static readonly int AllPlaces = Kinds.Sum(k => k.Places);

    /// <summary>Von Hand ausgeschaltet: bleibt dunkel, auch wenn Strom da ist.</summary>
    public static bool IsSwitchedOff(ushort id) => id >= Content.HouseIds.LampsOff && id < Content.HouseIds.LampsOff + AllPlaces;

    /// <summary>Dieselbe Lampe an derselben Stelle, eingeschaltet und (noch) ohne Strom; andere Kennungen bleiben.</summary>
    public static ushort Plain(ushort id)
    {
        if (!IsSwitchedOff(id)) return id;
        int n = id - Content.HouseIds.LampsOff;
        foreach (var k in Kinds)
        {
            if (n < k.Places) return (ushort)(k.First + n);
            n -= k.Places;
        }
        return id;
    }

    /// <summary>Dieselbe Lampe, von Hand ausgeschaltet.</summary>
    public static ushort SwitchedOff(ushort id)
    {
        if (IsSwitchedOff(id) || Of(id) is not { } kind) return id;
        return (ushort)(Content.HouseIds.LampsOff + Kinds.TakeWhile(k => k != kind).Sum(k => k.Places) + (id - kind.First) % kind.Places);
    }

    public static ElectricLampKind? Of(ushort id)
    {
        id = Plain(id);
        if (!Is(id)) return null;
        foreach (var k in Kinds)
            if (id < k.First + k.Variants) return k;
        return null;
    }

    public static bool IsOn(ushort id) => !IsSwitchedOff(id) && Of(id) is { } k && id - k.First >= k.Places;

    public static ushort With(ushort id, bool on) => IsSwitchedOff(id) ? With(Plain(id), on) : Of(id) is not { } k || IsOn(id) == on ? id : (ushort)(id + (on ? k.Places : -k.Places));

    /// <summary>Anbringung und Richtung (zur Wand); <c>Top</c> ist der Kopf der Hoflampe.</summary>
    public static (Mount Mount, int Facing, bool Top) Placement(ushort id)
    {
        var k = Of(id)!;
        int o = (Plain(id) - k.First) % k.Places;
        if (k.Floor && o-- == 0) return (Mount.Floor, 0, false);
        if (k.Wall)
        {
            if (o < 4) return (Mount.Wall, o, false);
            o -= 4;
        }
        if (k.Ceiling && o-- == 0) return (Mount.Ceiling, 0, false);
        return (Mount.Floor, 0, true);
    }

    public static ushort Make(ElectricLampKind k, Mount mount, int facing = 0, bool top = false, bool on = false) => (ushort)(k.First + (on ? k.Places : 0) + mount switch
    {
        _ when top => k.Places - 1,
        Mount.Floor => 0,
        Mount.Wall => (k.Floor ? 1 : 0) + (facing & 3),
        _ => (k.Floor ? 1 : 0) + (k.Wall ? 4 : 0),
    });

    /// <summary>
    /// Bei der hohen Lampe leuchtet nur der Kopf; der Fuß nimmt den Strom an. Der andere Teil steht darüber oder darunter.
    /// </summary>
    public static BlockPos? OtherHalf(BlockPos pos, ushort id) => Of(id) is { Tall: true } ? pos.Offset(0, Placement(id).Top ? -1 : 1, 0) : null;

    /// <summary>Hat die Lampe an dieser Stelle noch Halt?</summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id)
    {
        var (mount, facing, top) = Placement(id);
        if (OtherHalf(pos, id) is { } other && world.IsLoaded(other.X, other.Y, other.Z)
            && With(world.GetBlock(other.X, other.Y, other.Z), false) != Make(Of(id)!, Mount.Floor, top: !top)) return false;
        if (top) return true;
        if (!world.IsLoaded(pos.X, pos.Y, pos.Z)) return true;
        int dir = mount switch { Mount.Ceiling => 2, Mount.Wall => PowerNet.FacingDir(facing), _ => 3 };
        return Lamps.Solid(world, PowerNet.Step(pos, dir), side: mount == Mount.Wall, dir);
    }

    /// <summary>Kennung beim Setzen (aus): wie <see cref="Lamps.Place"/>. Null: hier hält nichts.</summary>
    public static ushort? Place(IBlockAccess world, BlockPos pos, ushort item, int look, int face)
    {
        if (Of(item) is not { } k) return null;
        bool Solid(int dir) => Lamps.Solid(world, PowerNet.Step(pos, dir), PowerNet.AxisOf(dir) != 1, dir);
        ushort? OnWall(int facing) => k.Wall && Solid(PowerNet.FacingDir(facing)) ? Make(k, Mount.Wall, facing) : null;
        ushort? OnCeiling() => k.Ceiling && Solid(2) ? Make(k, Mount.Ceiling) : null;
        int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        if (clicked >= 0 && OnWall(clicked) is { } side) return side;
        if (face == 3 && OnCeiling() is { } under) return under;
        if (k.Floor && Solid(3)) return Make(k, Mount.Floor);
        foreach (int turn in (int[])[0, 1, 3, 2])
            if (OnWall((look + turn) & 3) is { } wall) return wall;
        return OnCeiling();
    }

    public static string Refusal(ushort item)
    {
        var k = Of(item)!;
        if (k.Tall) return $"{k.Name}: braucht zwei freie Blöcke übereinander auf festem Boden.";
        var places = new List<string>(3);
        if (k.Floor) places.Add("festen Boden");
        if (k.Wall) places.Add("eine feste Wand");
        if (k.Ceiling) places.Add("eine feste Decke");
        return $"{k.Name}: braucht {string.Join(" oder ", places)}.";
    }
}
