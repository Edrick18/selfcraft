using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Spieler: dieses Mosaik auf diese Seite des Blocks legen. Steine, die dort schon liegen, kommen erst zurück.</summary>
public sealed record MosaicPutMsg(BlockPos Pos, byte Face, byte[] Picture) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Hearth;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Face);
        w.Write(Picture);
    }

    public static MosaicPutMsg Read(BinaryReader r)
    {
        var m = new MosaicPutMsg(r.ReadBlockPos(), r.ReadByte(), r.ReadBytes(Mosaics.Cells));
        return m.Face < Overlays.Faces && Mosaics.Valid(m.Picture) ? m : throw new InvalidDataException("Dieses Mosaik gibt es nicht");
    }
}
