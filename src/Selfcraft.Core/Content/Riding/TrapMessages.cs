using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Die volle Falle in der Hand als Block an <paramref name="Pos"/> abstellen (Umschalt + Rechtsklick).</summary>
public sealed record PlaceTrapMsg(BlockPos Pos, byte Face) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Face);
    }

    public static PlaceTrapMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
}

/// <summary>Das Tier aus der vollen Falle in der Hand bei <paramref name="Pos"/> freilassen.</summary>
public sealed record ReleaseTrapMsg(BlockPos Pos) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Pos);
    public static ReleaseTrapMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}
