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

    /// <summary>Bilder und gedruckte Texte, die der Spieler gesehen hat oder gerade bestellt.</summary>
    public PictureBook Pictures => _pictures ??= new PictureBook(SendContent);
    private PictureBook? _pictures;

    internal void ApplyWriting(ContentMsg msg)
    {
        if (msg is StudioMsg studio)
        {
            Pictures.Apply(studio);
            return;
        }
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
