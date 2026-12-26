using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Beeren pflücken oder mit dem Messer einen Steckling schneiden: beim Drücken der rechten Maustaste <paramref name="Finish"/> = false, nach der Haltezeit true.</summary>
public sealed record TendBushMsg(BlockPos Pos, bool Finish) : IMessage
{
    public MessageType Type => MessageType.TendBush;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Finish); }
    public static TendBushMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBoolean());
}

/// <summary>
/// Der angeschaute Beerenstrauch: Tage bis zur nächsten Stufe (ohne Kälte und Hitze gerechnet), Zustand, Eigenschaften, ob er gepflanzt ist, Monate bis zum nächsten
/// Steckling (0 = jetzt) und um wie viel Grad es bei ihm wärmer ist als draußen.
/// </summary>
public sealed record BushInfoMsg(BlockPos Pos, float Days, BushHealth Health, BushTraits Traits, bool Planted, float CuttingMonths, float Warmer) : IMessage
{
    public MessageType Type => MessageType.BushInfo;

    public void Write(BinaryWriter w)
    {
        w.Write(Pos); w.Write(Days); w.Write((byte)Health); w.Write((byte)Traits); w.Write(Planted); w.Write(CuttingMonths); w.Write(Warmer);
    }

    public static BushInfoMsg Read(BinaryReader r) =>
        new(r.ReadBlockPos(), r.ReadFiniteSingle(), (BushHealth)(r.ReadByte() & 3), (BushTraits)r.ReadByte(), r.ReadBoolean(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}
