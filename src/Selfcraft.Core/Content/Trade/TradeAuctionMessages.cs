using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Trade;

public enum AuctionAction : byte { Place, Buy, Cancel, Collect }

/// <summary>Ein Angebot, wie das Fenster es zeigt; <c>Mine</c>: vom Empfänger selbst.</summary>
public readonly record struct AuctionEntry(int Id, string Seller, ushort Item, int Count, int Data, int Extra, int Price, int Cut, int DaysLeft,
    AuctionState State, bool Mine, byte Hue = 0);

/// <summary>Spiel → Server: im Auktionshaus handeln, beim Händler dieses Lagers. <c>Id</c>: das Angebot; <c>Slot</c>, <c>Price</c>: nur beim Anbieten.</summary>
public sealed record AuctionActionMsg(int CellX, int CellZ, AuctionAction Action, int Id = 0, int Slot = 0, int Price = 0) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(CellX);
        w.Write(CellZ);
        w.Write((byte)Action);
        w.Write(Id);
        w.Write(Slot);
        w.Write(Price);
    }

    public static AuctionActionMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), (AuctionAction)r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
}

/// <summary>Server → Spiel: alle offenen Angebote und die eigenen, die auf Abholung warten.</summary>
public sealed record AuctionViewMsg(int Fee, int CutPercent, bool Shut, AuctionResult Result, IReadOnlyList<AuctionEntry> Entries) : ContentMsg
{
    public const byte Number = 6;
    public override ContentId Pack => ContentId.Trade;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Fee);
        w.Write(CutPercent);
        w.Write(Shut);
        w.Write((byte)Result);
        w.Write((ushort)Entries.Count);
        foreach (var e in Entries)
        {
            w.Write(e.Id);
            w.Write(e.Seller);
            w.Write(e.Item);
            w.Write(e.Count);
            w.Write(e.Data);
            w.Write(e.Extra);
            w.Write(e.Price);
            w.Write(e.Cut);
            w.Write(e.DaysLeft);
            w.Write((byte)e.State);
            w.Write(e.Mine);
            w.Write(e.Hue);
        }
    }

    public static AuctionViewMsg Read(BinaryReader r)
    {
        int fee = r.ReadInt32(), cut = r.ReadInt32();
        bool shut = r.ReadBoolean();
        var result = (AuctionResult)r.ReadByte();
        int count = r.ReadUInt16();
        if (count > AuctionHouse.MostShown) throw new InvalidDataException("Zu viele Angebote");
        var entries = new AuctionEntry[count];
        for (int i = 0; i < count; i++)
            entries[i] = new AuctionEntry(r.ReadInt32(), r.ReadString(), r.ReadUInt16(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(),
                r.ReadInt32(), (AuctionState)r.ReadByte(), r.ReadBoolean(), r.ReadByte());
        return new AuctionViewMsg(fee, cut, shut, result, entries);
    }
}
