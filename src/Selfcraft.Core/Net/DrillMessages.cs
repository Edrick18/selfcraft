using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten des Handbohrers. Der Server bohrt, das Spiel meldet nur, dass jemand dreht, und zeigt den Stand.

/// <summary>
/// Spiel an Server: am Handbohrer drehen (alle <see cref="PowerNet.HandPingSeconds"/> Sekunden, solange die Taste gehalten wird) oder
/// loslassen. <paramref name="Start"/>: gerade erst angefasst; nur dann sagt der Server, warum es nicht geht.
/// </summary>
public sealed record DrillTurnMsg(BlockPos Pos, bool On, bool Start) : IMessage
{
    public MessageType Type => MessageType.DrillTurn;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(On); w.Write(Start); }
    public static DrillTurnMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBoolean(), r.ReadBoolean());
}

public enum DrillAction : byte
{
    Take, // den Kern aus der Kiste mitnehmen; Hole sagt, welchen man gesehen hat
    Show, // den Bohrkern in der Hand ansehen
}

public sealed record DrillActMsg(DrillAction Action, BlockPos Pos, int Hole) : IMessage
{
    public MessageType Type => MessageType.DrillAct;
    public void Write(BinaryWriter w) { w.Write((byte)Action); w.Write(Pos); w.Write(Hole); }
    public static DrillActMsg Read(BinaryReader r) => new((DrillAction)r.ReadByte(), r.ReadBlockPos(), r.ReadInt32());
}

/// <summary>Server an alle: Stand eines Handbohrers; ohne <paramref name="View"/> steht dort keiner mehr.</summary>
public sealed record DrillStateMsg(BlockPos Pos, DrillView? View) : IMessage
{
    public MessageType Type => MessageType.DrillState;

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(View is not null);
        if (View is null) return;
        w.Write(View.Bit);
        w.Write(View.Rods);
        w.Write(View.Hole);
        w.Write(View.Progress);
        w.Write(View.Speed);
        w.Write(View.Stuck);
        DrillCoreMsg.WriteLayers(w, View.Layers);
    }

    public static DrillStateMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        if (!r.ReadBoolean()) return new DrillStateMsg(pos, null);
        ushort bit = r.ReadUInt16();
        byte rods = r.ReadByte();
        int hole = r.ReadInt32();
        float progress = r.ReadFiniteSingle(), speed = r.ReadFiniteSingle();
        bool stuck = r.ReadBoolean();
        return new DrillStateMsg(pos, new DrillView(bit, rods, hole, DrillCoreMsg.ReadLayers(r), progress, speed, stuck));
    }
}

/// <summary>Server an Spiel: was der Bohrkern in der Hand zeigt.</summary>
public sealed record DrillCoreMsg(DrillCore Core) : IMessage
{
    public MessageType Type => MessageType.DrillCore;

    public void Write(BinaryWriter w)
    {
        w.Write(Core.X);
        w.Write(Core.Top);
        w.Write(Core.Z);
        WriteLayers(w, Core.Layers);
    }

    public static DrillCoreMsg Read(BinaryReader r) => new(new DrillCore(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), ReadLayers(r)));

    internal static void WriteLayers(BinaryWriter w, ushort[] layers)
    {
        w.Write((byte)layers.Length);
        foreach (ushort id in layers) w.Write(id);
    }

    internal static ushort[] ReadLayers(BinaryReader r)
    {
        var layers = new ushort[r.ReadByte()];
        for (int i = 0; i < layers.Length; i++) layers[i] = r.ReadUInt16();
        return layers;
    }
}
