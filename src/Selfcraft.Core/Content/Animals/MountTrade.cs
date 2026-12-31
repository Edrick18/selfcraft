using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Ein Reittier kaufen (wie in Vintage Story): Der Schatzsucher verkauft zahme Wapitihirsche, so oft man will. Sattel und Zaumzeug muss man dabeihaben, er behält
/// sie nicht. Das Tier steht danach in der Nähe seines Lagers bereit.
/// </summary>
public static class MountTrade
{
    /// <summary>Münzen (Vintage Story: hundert rostige Zahnräder) und wie weit vom Händler das Tier steht (Blöcke).</summary>
    public const int Price = 100, Nearest = 8, Farthest = 15;

    /// <summary>Verkauft dieser Händler Reittiere?</summary>
    public static bool Sells(TraderKind kind) => kind == TraderKind.TreasureHunter;

    public static bool HasTack(Inventory inv) => Has(inv, Tacks.Saddle) && (Has(inv, Tacks.Bridle) || Has(inv, Curbs.Bridle));

    private static bool Has(Inventory inv, ushort id) => Enumerable.Range(0, inv.Size).Any(i => !inv.IsBagSlot(i) && inv[i].Id == id);
}

/// <summary>Spiel → Server: beim Händler dieses Lagers ein Reittier kaufen.</summary>
public sealed record MountBuyMsg(int CellX, int CellZ) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(CellX); w.Write(CellZ); }
    public static MountBuyMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}
