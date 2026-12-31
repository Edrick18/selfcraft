using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Zusammen spielen: Spielerliste, Gesten, angebotene Marker und die der Gruppen. Was gilt, sagt der Server.</summary>
public sealed partial class GameClient
{
    /// <summary>Die zuletzt geschickte Spielerliste; null: noch keine.</summary>
    public PlayerListMsg? PlayerList { get; private set; }

    /// <summary>Marker, die jemand geschickt hat und auf eine Antwort warten.</summary>
    public IReadOnlyList<MarkOffer> MarkOffers { get; private set; } = [];

    /// <summary>Marker der eigenen Gruppen.</summary>
    public IReadOnlyList<GroupMark> GroupMarks { get; private set; } = [];

    public void AskPlayerList() => _conn.Send(new PlayerListAskMsg());

    public void DoGesture(Gesture gesture) => _conn.Send(new GestureMsg(gesture));

    public void ShareMark(MapMark mark, MarkShare with, string name) => _conn.Send(new ShareMarkMsg(mark.Id, with, name));

    public void AnswerMark(MarkOffer offer, bool keep) => _conn.Send(new AnswerMarkMsg(offer.Id, keep));

    public void EditGroupMark(GroupMark mark, GroupMarkEdit edit, MapMark? look = null) => _conn.Send(new EditGroupMarkMsg(edit, mark.Group, (look ?? mark.Mark) with { Id = mark.Mark.Id }));

    private void HandleTogether(IMessage msg, Action<ClientEvent> onEvent)
    {
        switch (msg)
        {
            case PingMsg ping:
                _conn.Send(new PongMsg(ping.Nonce));
                break;
            case PlayerListMsg list:
                PlayerList = list;
                break;
            case PrivateChatMsg chat:
                onEvent(new ClientEvent.PrivateChat(chat.Name, chat.Mine, chat.Text));
                break;
            case PlayerGestureMsg g:
                onEvent(new ClientEvent.PlayerGesture(g.PlayerId, g.Gesture, g.Aim));
                break;
            case MarkOffersMsg offers:
                MarkOffers = offers.Offers;
                MarksVersion++;
                break;
            case GroupMarksMsg marks:
                GroupMarks = marks.Marks;
                MarksVersion++;
                break;
        }
    }
}
