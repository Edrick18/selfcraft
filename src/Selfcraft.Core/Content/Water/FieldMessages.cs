using Selfcraft.Core.Items;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>An alle, die das Tier sehen: was auf der Maschine dahinter liegt, Saatgut im Kasten oder Garben auf dem Tisch (0 Stück: nichts).</summary>
public sealed record FieldLoadMsg(int Entity, ushort Item, ushort Count) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Water;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write(Item); w.Write(Count); }
    public static FieldLoadMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadUInt16(), r.ReadUInt16());

    public ItemStack Load => Count == 0 ? ItemStack.Empty : new ItemStack(Item, Count);
}
