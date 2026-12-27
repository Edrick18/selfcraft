using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Thrown;

/// <summary>Die Strohpuppe aus der Hand auf den Block <paramref name="On"/> stellen.</summary>
public sealed record PlaceDummyMsg(BlockPos On) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Thrown;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(On);
    public static PlaceDummyMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Die Strohpuppe <paramref name="Entity"/> wieder einpacken.</summary>
public sealed record TakeDummyMsg(int Entity) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Thrown;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Entity);
    public static TakeDummyMsg Read(BinaryReader r) => new(r.ReadInt32());
}
