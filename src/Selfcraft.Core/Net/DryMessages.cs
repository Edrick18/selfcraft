using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Server an alle: Stand eines Trockengestells; ohne <paramref name="View"/> steht dort nichts mehr.</summary>
public sealed record DryStateMsg(BlockPos Pos, DryView? View) : IMessage
{
    public MessageType Type => MessageType.DryState;

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(View is not null);
        if (View is not { } v) return;
        w.Write((byte)v.Stand);
        w.Write((ushort)System.Math.Clamp(v.Hours, 0, ushort.MaxValue));
        w.Write((byte)v.Done);
        w.Write(v.Still);
    }

    public static DryStateMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        return new DryStateMsg(pos, r.ReadBoolean() ? new DryView((DryStand)r.ReadByte(), r.ReadUInt16(), r.ReadByte(), r.ReadBoolean()) : null);
    }
}
