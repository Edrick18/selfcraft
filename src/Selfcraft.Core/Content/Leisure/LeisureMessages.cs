using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Feuerwerk, nur fürs Auge und Ohr: Was an <paramref name="Pos"/> losgeht. <paramref name="Rise"/>: wie hoch es steigt. Die Blöcke meldet der Server wie sonst.</summary>
public sealed record FireworkMsg(BlockPos Pos, FireworkAct Act, byte Color, BurstShape Shape, int Seed, float Rise) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Leisure;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write((byte)Act);
        w.Write(Color);
        w.Write((byte)Shape);
        w.Write(Seed);
        w.Write(Rise);
    }

    public static FireworkMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (FireworkAct)r.ReadByte(), r.ReadByte(), (BurstShape)r.ReadByte(), r.ReadInt32(), r.ReadSingle());
}

/// <summary>Jemand hat eine Schneekugel weitergerollt, von <paramref name="From"/> nach <paramref name="To"/>: Das Spiel lässt sie dorthin laufen.</summary>
public sealed record BallRolledMsg(BlockPos From, BlockPos To) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Leisure;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(From);
        w.Write(To);
    }

    public static BallRolledMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBlockPos());
}
