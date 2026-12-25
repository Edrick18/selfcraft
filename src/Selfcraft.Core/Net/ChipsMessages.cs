using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Am Lötplatz den Lötkolben auf einen Punkt der Platine drücken (<see cref="Soldering.Spot"/>) oder ihn abheben.</summary>
public sealed record SolderMsg(BlockPos Pos, int Spot, bool Down) : IMessage
{
    public MessageType Type => MessageType.Solder;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write((short)Spot); w.Write(Down); }
    public static SolderMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadInt16(), r.ReadBoolean());
}

/// <summary>Was auf einem Lötplatz oder im Lötautomaten liegt, an alle Spieler; ohne <paramref name="View"/> nichts mehr.</summary>
public sealed record SolderStateMsg(BlockPos Pos, SolderView? View) : IMessage
{
    public MessageType Type => MessageType.SolderState;

    public static SolderStateMsg Of(BlockPos pos, SolderView? view) => new(pos, view);

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(View is not null);
        if (View is null) return;
        w.Write(View.Board);
        w.Write((byte)View.Chips);
        w.Write((short)View.Points);
        w.Write(View.Working);
        w.Write((short)View.Spot);
        var work = View.Job.Pack();
        w.Write((ushort)work.Length);
        foreach (int n in work) w.Write(n);
    }

    public static SolderStateMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        if (!r.ReadBoolean()) return new SolderStateMsg(pos, null);
        ushort board = r.ReadUInt16();
        int chips = r.ReadByte(), points = r.ReadInt16();
        bool working = r.ReadBoolean();
        int spot = r.ReadInt16();
        var work = new int[r.ReadUInt16()];
        for (int i = 0; i < work.Length; i++) work[i] = r.ReadInt32();
        return new SolderStateMsg(pos, new SolderView(board, chips, points, working, spot, SolderJob.Unpack(work)));
    }
}
