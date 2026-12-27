using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Spiel an Server: die Klimakarte rund um mich, mindestens <paramref name="Reach"/> Blöcke weit (Wetter in der Ferne).</summary>
public sealed record ClimateMapWishMsg(int Reach) : IMessage
{
    public MessageType Type => MessageType.ClimateMapWish;
    public void Write(BinaryWriter w) => w.Write(Reach);
    public static ClimateMapWishMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Server an Spiel: die Klimakarte (<see cref="ClimateMap"/>).</summary>
public sealed record ClimateMapMsg(ClimateMap Map) : IMessage
{
    public MessageType Type => MessageType.ClimateMap;

    public void Write(BinaryWriter w)
    {
        w.Write(Map.OriginX); w.Write(Map.OriginZ); w.Write(Map.Step); w.Write(Map.Size);
        w.Write(Map.Data);
    }

    public static ClimateMapMsg Read(BinaryReader r)
    {
        int originX = r.ReadInt32(), originZ = r.ReadInt32(), step = r.ReadInt32(), size = r.ReadInt32();
        if (size < 2 || size > ClimateMap.MaxSize) throw new InvalidDataException("Ungültige Klimakarte");
        return new(new ClimateMap(originX, originZ, step, size, r.ReadBytes(size * size * ClimateMap.PerPoint)));
    }
}
