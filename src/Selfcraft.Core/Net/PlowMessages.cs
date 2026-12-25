namespace Selfcraft.Core.Net;

/// <summary>
/// Server an Spiel: Der Karren <paramref name="EntityId"/> rollt hinter dem Tier <paramref name="BehindAnimal"/> (0: hinter keinem), oder beim Tier
/// <paramref name="EntityId"/> vor dem Pflug geht die Schar im Boden (oder ist angehoben).
/// </summary>
public sealed record DraftGearMsg(int EntityId, int BehindAnimal, bool PlowDown) : IMessage
{
    public MessageType Type => MessageType.DraftGear;
    public void Write(BinaryWriter w) { w.Write(EntityId); w.Write(BehindAnimal); w.Write(PlowDown); }
    public static DraftGearMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
}
