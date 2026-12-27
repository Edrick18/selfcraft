using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Blasting;

/// <summary>Die Lunte brennt: Funken an der Bombe (nur fürs Auge).</summary>
public sealed record FuseMsg(BlockPos Pos) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Blasting;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Pos);
    public static FuseMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Eine Bombe ist hochgegangen: Staubwolke und Funken (nur fürs Auge; die Blöcke meldet der Server wie sonst).</summary>
public sealed record BoomMsg(BlockPos Pos, BombKind Bomb) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Blasting;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write((byte)Bomb);
    }

    public static BoomMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (BombKind)r.ReadByte());
}
