using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Marker und Erzproben: Der Server hält sie, das Spiel zeigt, was er meldet, und bittet um Änderungen.</summary>
public sealed partial class GameClient
{
    /// <summary>Taste N: ein Marker auf das, was man anschaut, sonst dorthin, wo man steht. Name und Zeichen findet der Server.</summary>
    public void QuickMark(Vec3d eye, Vec3d look)
    {
        if (!MapAllowed) return;
        var block = MarkRules.Aim(World, eye, look);
        int entity = 0;
        if (PickCreature(eye, look, MarkRules.Reach) is { } c && (block is not { } b || c.Distance < (b.Center - eye).Length - 0.5)) entity = c.Id;
        _conn.Send(new QuickMarkMsg(block, entity));
    }

    public void AddMark(int x, int y, int z, string name, int rgb, MarkIcon icon, bool pinned) =>
        _conn.Send(new EditMarkMsg(MarkEdit.Add, new MapMark(0, x, y, z, MarkRules.CleanName(name), rgb, icon, pinned)));

    public void ChangeMark(MapMark mark) => _conn.Send(new EditMarkMsg(MarkEdit.Change, mark with { Name = MarkRules.CleanName(mark.Name) }));

    public void RemoveMark(MapMark mark) => _conn.Send(new EditMarkMsg(MarkEdit.Remove, mark));

    private void HandleMarks(IMessage msg)
    {
        switch (msg)
        {
            case MarksMsg all:
                Marks.Clear();
                Marks.AddRange(all.Marks);
                break;
            case MarkChangedMsg one:
                int at = Marks.FindIndex(m => m.Id == one.Mark.Id);
                if (one.Gone) { if (at >= 0) Marks.RemoveAt(at); }
                else if (at >= 0) Marks[at] = one.Mark;
                else Marks.Add(one.Mark);
                break;
            case SamplesMsg samples:
                Samples.Clear();
                Samples.AddRange(samples.Samples);
                break;
        }
        MarksVersion++;
    }
}
