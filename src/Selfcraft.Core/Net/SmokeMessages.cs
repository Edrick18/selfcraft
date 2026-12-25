using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Server an alle: Stand eines Räuchergestells oder einer Räucherpfanne; ohne <paramref name="View"/> steht dort nichts mehr.</summary>
public sealed record SmokeStateMsg(BlockPos Pos, SmokeView? View) : IMessage
{
    public MessageType Type => MessageType.SmokeState;

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(View is not null);
        if (View is not { } v) return;
        w.Write((byte)v.Stand);
        w.Write((byte)v.Space);
        w.Write((ushort)System.Math.Clamp(v.Hours, 0, ushort.MaxValue));
        w.Write((byte)v.Done);
    }

    public static SmokeStateMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        return new SmokeStateMsg(pos, r.ReadBoolean() ? new SmokeView((SmokeStand)r.ReadByte(), (SmokeSpace)r.ReadByte(), r.ReadUInt16(), r.ReadByte()) : null);
    }
}
