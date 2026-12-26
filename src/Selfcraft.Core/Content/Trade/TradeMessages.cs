using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Trade;

/// <summary>Ein Händler in der Nähe, wie das Spiel ihn zeichnet: sein Lager (Zelle), Art, Standort, Blickrichtung und die Zahl seines Aussehens.</summary>
public readonly record struct TraderSpot(int CellX, int CellZ, TraderKind Kind, Vec3d Position, byte Facing, ulong Look);

/// <summary>Ein Posten, wie ihn das Handelsfenster zeigt.</summary>
public readonly record struct OfferView(ushort Item, int Lot, int Price, int Stock);

/// <summary>Server → Spiel: alle Händler in der Nähe (bei jeder Änderung die ganze Liste).</summary>
public sealed record TradersMsg(IReadOnlyList<TraderSpot> Traders) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Traders.Count);
        foreach (var t in Traders)
        {
            w.Write(t.CellX);
            w.Write(t.CellZ);
            w.Write((byte)t.Kind);
            w.Write(t.Position);
            w.Write(t.Facing);
            w.Write(t.Look);
        }
    }

    public static TradersMsg Read(BinaryReader r) => new([.. Enumerable.Range(0, r.ReadByte()).Select(_ =>
        new TraderSpot(r.ReadInt32(), r.ReadInt32(), (TraderKind)r.ReadByte(), r.ReadVec3d(), r.ReadByte(), r.ReadUInt64()))]);
}

/// <summary>Spiel → Server: mit dem Händler dieses Lagers handeln.</summary>
public sealed record TradeRequestMsg(int CellX, int CellZ) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(CellX);
        w.Write(CellZ);
    }

    public static TradeRequestMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());
}

/// <summary>
/// Server → Spiel: der Stand eines Händlers für das Handelsfenster. <c>Open</c>: das Fenster aufmachen (sonst nur auffrischen); <c>Result</c>: Ausgang des
/// letzten Handels, <see cref="None"/> ohne.
/// </summary>
public sealed record TradeViewMsg(int CellX, int CellZ, TraderKind Trader, int Money, int Revision, int DaysLeft,
    IReadOnlyList<OfferView> Selling, IReadOnlyList<OfferView> Buying, bool Open, byte Result) : ContentMsg
{
    public const byte Number = 2, None = 255;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(CellX);
        w.Write(CellZ);
        w.Write((byte)Trader);
        w.Write(Money);
        w.Write(Revision);
        w.Write((byte)DaysLeft);
        Write(w, Selling);
        Write(w, Buying);
        w.Write(Open);
        w.Write(Result);
    }

    private static void Write(BinaryWriter w, IReadOnlyList<OfferView> offers)
    {
        w.Write((byte)offers.Count);
        foreach (var o in offers)
        {
            w.Write(o.Item);
            w.Write((ushort)o.Lot);
            w.Write((ushort)o.Price);
            w.Write((ushort)o.Stock);
        }
    }

    private static OfferView[] ReadOffers(BinaryReader r) =>
        [.. Enumerable.Range(0, r.ReadByte()).Select(_ => new OfferView(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16()))];

    public static TradeViewMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), (TraderKind)r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadByte(),
        ReadOffers(r), ReadOffers(r), r.ReadBoolean(), r.ReadByte());
}

/// <summary>Spiel → Server: ein Handel als Ganzes, auf dem Stand <c>Revision</c>.</summary>
public sealed record TradeDealMsg(int CellX, int CellZ, int Revision, IReadOnlyList<TradeLine> Buys, IReadOnlyList<TradeLine> Sells) : ContentMsg
{
    public const byte Number = 3, MostLines = 32;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(CellX);
        w.Write(CellZ);
        w.Write(Revision);
        Write(w, Buys);
        Write(w, Sells);
    }

    private static void Write(BinaryWriter w, IReadOnlyList<TradeLine> lines)
    {
        w.Write((byte)System.Math.Min(lines.Count, MostLines));
        foreach (var line in lines.Take(MostLines))
        {
            w.Write((byte)line.Index);
            w.Write((ushort)line.Lots);
        }
    }

    private static TradeLine[] ReadLines(BinaryReader r)
    {
        int count = r.ReadByte();
        if (count > MostLines) throw new InvalidDataException("Zu viele Zeilen im Handel");
        return [.. Enumerable.Range(0, count).Select(_ => new TradeLine(r.ReadByte(), r.ReadUInt16()))];
    }

    public static TradeDealMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), ReadLines(r), ReadLines(r));
}

/// <summary>Spiel → Server: die Schatzskizze in der Hand lesen.</summary>
public sealed record TreasureSketchMsg : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w) { }
}
