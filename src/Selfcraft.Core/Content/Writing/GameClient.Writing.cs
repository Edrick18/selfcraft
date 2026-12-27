using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Paket Writing (13): was das Spiel von den Schriftstücken und Wegweisern weiß.
public sealed partial class GameClient
{
    /// <summary>Titel und Verfasser der Stücke, die der Spieler bei sich oder vor sich hatte, nach Nummer.</summary>
    public Dictionary<int, BookHead> BookHeads { get; } = new();

    /// <summary>Die beschrifteten Wegweiser, nach dem unteren Block.</summary>
    public Dictionary<BlockPos, SignpostData> Signposts { get; } = new();

    internal void ApplyWriting(ContentMsg msg)
    {
        switch (msg)
        {
            case BookHeadsMsg heads:
                foreach (var (id, head) in heads.Heads) BookHeads[id] = head;
                break;
            case SignpostMsg sign:
                if (sign.Texts.All(t => t.Length == 0)) Signposts.Remove(sign.Pos);
                else Signposts[sign.Pos] = new SignpostData([.. sign.Texts], sign.Pigment);
                break;
        }
    }
}
