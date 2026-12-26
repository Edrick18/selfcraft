using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>
/// Server an Spiel, gleich nach <see cref="WelcomeMsg"/> und nach jedem ersten Bissen einer Art: wie die Pilze in dieser Welt heißen (<paramref name="Names"/>: je Art die Nummer
/// ihres Namens in der Tabelle) und was die anrichten, die dieser Spieler schon gegessen hat. Von allen anderen steht hier nichts, auch nicht, dass sie harmlos wären.
/// </summary>
public sealed record ShroomsMsg(byte[] Names, IReadOnlyList<(int Kind, ShroomEffect Effect)> Known) : IMessage
{
    public MessageType Type => MessageType.Shrooms;

    public static ShroomsMsg Of(ShroomLore seen) => new(seen.NameNumbers, [.. seen.Known]);

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Names.Length);
        w.Write(Names);
        w.Write((byte)Known.Count);
        foreach (var (kind, effect) in Known)
        {
            w.Write((byte)kind);
            w.Write(effect.Harm);
            w.Write(effect.High);
        }
    }

    public static ShroomsMsg Read(BinaryReader r)
    {
        var names = r.ReadBytes(r.ReadByte());
        var known = new (int, ShroomEffect)[r.ReadByte()];
        for (int i = 0; i < known.Length; i++) known[i] = (r.ReadByte(), new ShroomEffect(r.ReadSingle(), r.ReadSingle()));
        return new ShroomsMsg(names, known);
    }
}
