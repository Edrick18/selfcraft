using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Die Stoffe aus Wolle, jeder mit einer Kachel ungefärbt und einer je Farbton (<see cref="Shades"/>).</summary>
public enum WoolStuff : byte { Fibre, Yarn, Cloth, Felt, Knit, Rib }

/// <summary>Die Kacheln des Pakets Wool (gemalt in TextureAtlas.Wool.cs): je Stoff <see cref="PerStuff"/>, dahinter was an den Maschinen neu ist.</summary>
public static class WoolTiles
{
    public const int PerStuff = 1 + Shades.Count, Stuffs = 6;

    /// <summary>Kratzenbelag (feine Drahthäkchen in Leder) und der dunkelgrüne Lack der gusseisernen Maschinen.</summary>
    public const int Teeth = Stuffs * PerStuff, Paint = Teeth + 1, Count = Paint + 1;

    public static int Tile(int k) => BlockRegistry.TileWool0 + k;

    /// <summary>Kachel eines Stoffs in der Farbe <paramref name="hue"/> (<see cref="Items.ItemStack.Hue"/>, 0 ungefärbt).</summary>
    public static int Of(WoolStuff stuff, byte hue = 0) => Tile((int)stuff * PerStuff + (hue <= Shades.Count ? hue : 0));

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileWool0 && tile < BlockRegistry.TileWool0 + Count;

    /// <summary>Dieselbe Kachel in einer anderen Farbe; null, wenn sie nicht zu einem Wollstoff gehört.</summary>
    public static int? Dyed(int tile, Dye d) => tile - BlockRegistry.TileWool0 is >= 0 and < Teeth and var k ? Tile(k / PerStuff * PerStuff + 1 + (int)d) : null;

    /// <summary>Farbton (0xRRGGBB) ohne Farbe: das helle Naturweiß, je Stoff etwas anders.</summary>
    public static int Plain(WoolStuff stuff) => stuff switch
    {
        WoolStuff.Fibre => 0xE6DDCA,
        WoolStuff.Yarn => 0xDDD2BA,
        WoolStuff.Cloth => 0xD8CCB3,
        WoolStuff.Felt => 0xCCC0A8,
        WoolStuff.Knit => 0xDED3BC,
        _ => 0xC6B99E,
    };

    /// <summary>Kachel der Stoffe, die Wollkleider tragen (<see cref="Fab.Knit"/> und dahinter).</summary>
    public static int Of(Fab f) => Of(f switch { Fab.Knit => WoolStuff.Knit, Fab.KnitHem => WoolStuff.Rib, Fab.Loden => WoolStuff.Cloth, _ => WoolStuff.Felt });
}
