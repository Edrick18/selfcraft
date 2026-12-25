namespace Selfcraft.Core.Net;

// Nachrichten der Angel. Der Server rechnet Schwimmer, Biss und Schnur, das Spiel zeigt sie.

/// <summary>Spiel an Server: die Angel in der Hand in diese Richtung auswerfen (Bogenmaß); <paramref name="Power"/> 0 bis 1.</summary>
public sealed record CastMsg(float Yaw, float Pitch, float Power) : IMessage
{
    public MessageType Type => MessageType.Cast;
    public void Write(BinaryWriter w) { w.Write(Yaw); w.Write(Pitch); w.Write(Power); }
    public static CastMsg Read(BinaryReader r) => new(r.ReadFiniteSingle(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>Was die Hand an der Angel macht; gilt, bis etwas anderes kommt.</summary>
public enum ReelInput : byte
{
    Rest = 0,   // nur halten
    Pull = 1,   // einholen; im richtigen Augenblick ist es der Anschlag
    Slack = 2,  // Schnur nachgeben
    Stop = 3,   // abbrechen: Schnur einholen und fertig
}

public sealed record ReelMsg(ReelInput Input) : IMessage
{
    public MessageType Type => MessageType.Reel;
    public void Write(BinaryWriter w) => w.Write((byte)Input);
    public static ReelMsg Read(BinaryReader r) => new((ReelInput)r.ReadByte());
}

/// <summary>Stand einer Angel.</summary>
public enum FishingPhase : byte
{
    None = 0,   // nicht im Wasser
    Flying = 1, // der Schwimmer fliegt
    Waiting = 2,
    Nibble = 3, // ein Fisch zupft: der Schwimmer zuckt
    Bite = 4,   // er hat gebissen: der Schwimmer taucht ab
    Fight = 5,  // er hängt und zieht
    Landed = 6, // er ist an Land
    Lost = 7,   // ab, oder die Schnur ist gerissen
}

/// <summary>
/// Server an Spiel, an alle in der Nähe: wie es um die Angel eines Spielers steht. <paramref name="BobberId"/> ist das Ding am Ende der
/// Schnur, <paramref name="Tension"/> der Zug an ihr (0 schlaff, 1 reißt), davon biegt sich die Rute.
/// </summary>
public sealed record FishingStateMsg(int PlayerId, FishingPhase Phase, int BobberId, float Tension) : IMessage
{
    public MessageType Type => MessageType.FishingState;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write((byte)Phase); w.Write(BobberId); w.Write(Tension); }
    public static FishingStateMsg Read(BinaryReader r) => new(r.ReadInt32(), (FishingPhase)r.ReadByte(), r.ReadInt32(), r.ReadFiniteSingle());
}
