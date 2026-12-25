using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten der Erzsuche: Geologenhammer

/// <summary>
/// Spiel an Server: Der Geologenhammer trifft diesen Block an dieser Seite (<see cref="StorageParts.FaceOf"/>). Mit <paramref name="Tap"/> klopft er
/// den Fels nur ab, sonst schlägt er eine Probe.
/// </summary>
public sealed record HammerStrikeMsg(BlockPos Pos, byte Face, bool Tap) : IMessage
{
    public MessageType Type => MessageType.HammerStrike;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Face); w.Write(Tap); }
    public static HammerStrikeMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadBoolean());
}

/// <summary>
/// Server an Spiel, nur an den, der klopft: wo die Proben der laufenden Reihe liegen (keine = die Reihe ist verfallen). <paramref name="Bounced"/>:
/// Der letzte Schlag zählte nicht. <paramref name="Levels"/> ist leer, bis die Reihe voll ist, dann die Stufe je Erz (<see cref="OreScan.Kinds"/>).
/// </summary>
public sealed record HammerStateMsg(BlockPos[] Samples, bool Bounced, byte[] Levels) : IMessage
{
    public MessageType Type => MessageType.HammerState;

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Samples.Length);
        foreach (var p in Samples) w.Write(p);
        w.Write(Bounced);
        w.Write((byte)Levels.Length);
        w.Write(Levels);
    }

    public static HammerStateMsg Read(BinaryReader r)
    {
        var samples = new BlockPos[r.ReadByte()];
        for (int i = 0; i < samples.Length; i++) samples[i] = r.ReadBlockPos();
        bool bounced = r.ReadBoolean();
        return new(samples, bounced, r.ReadBytes(r.ReadByte()));
    }

    public bool Equals(HammerStateMsg? other) => other is not null && Bounced == other.Bounced && Samples.SequenceEqual(other.Samples) && Levels.SequenceEqual(other.Levels);
    public override int GetHashCode() => HashCode.Combine(Samples.Length, Bounced, Levels.Length);
}
