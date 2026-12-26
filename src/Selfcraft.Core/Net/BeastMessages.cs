using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Net;

/// <summary>
/// Ein Tier ändert seine Stimmung: Es merkt auf, droht, schleicht, frisst oder ruht. Nur zum Ansehen; beim Erscheinen steht sie schon in der
/// <see cref="EntitySpawnMsg"/> (<see cref="BeastLook"/>).
/// </summary>
public sealed record EntityMoodMsg(int Id, Mood Mood) : IMessage
{
    public MessageType Type => MessageType.EntityMood;
    public void Write(BinaryWriter w) { w.Write(Id); w.Write((byte)Mood); }
    public static EntityMoodMsg Read(BinaryReader r) => new(r.ReadInt32(), (Mood)r.ReadByte());
}

/// <summary>
/// Rasse und Stimmung eines Tiers in <see cref="EntitySpawnMsg.Look"/>, das bei Tieren, Kadavern und Knochen sonst leer ist: unten acht Bits Rasse,
/// darüber acht Bits Stimmung.
/// </summary>
public static class BeastLook
{
    public static int Pack(byte breed, Mood mood) => breed | (byte)mood << 8;

    public static byte Breed(int look) => (byte)look;

    public static Mood MoodOf(int look) => (Mood)(byte)(look >> 8);
}
