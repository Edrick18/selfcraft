using System.Globalization;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Marker teilen. Einmalig: Der Empfänger bekommt eine Kopie angeboten und behält sie oder lehnt ab. Auf Dauer: Der Marker gehört dann der Gruppe, steht in
/// ihren Daten im Spielstand und erscheint bei jedem, der dabei ist. Es gelten dieselben Grenzen wie für eigene Marker (Karte erlaubt, Tempo, Anzahl);
/// ändern und löschen darf ihn, wer ihn geteilt hat, und wer die Gruppe leitet.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Angebote warten höchstens auf eine Antwort, zusammen und vom selben Absender.</summary>
    public const int MaxOffers = 20, MaxOffersFrom = 5;

    private bool _groupMarksChanged;

    private void HandleShareMark(PlayerSession s, ShareMarkMsg msg)
    {
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        if (!MayMark(s) || s.Marks.Marks.FirstOrDefault(m => m.Id == msg.MarkId) is not { } mark) return;
        if (msg.With == MarkShare.Player)
        {
            if (!NamePattern.IsMatch(msg.Name) || FindPlayer(msg.Name) is not { } other) Say("Diesen Spieler gibt es hier gerade nicht.");
            else if (other == s) Say("Das bist du selbst.");
            else Say(Offer(s, other, "", mark) ? $"Marker an {other.Name} geschickt." : $"{other.Name} hat noch zu viele Marker offen.");
            return;
        }
        string me = Low(s.Name);
        if (!Enum.IsDefined(msg.With) || FindGroup(msg.Name) is not { } group || !group.Has(me)) { Say("Du bist nicht in dieser Gruppe."); return; }
        if (msg.With == MarkShare.Group)
        {
            int sent = _players.Values.Where(p => p != s && group.Has(Low(p.Name))).ToList().Count(p => Offer(s, p, group.Name, mark));
            Say(sent == 0 ? $"Aus der Gruppe {group.Name} ist gerade niemand da, der ihn bekommen kann." : $"Marker an die Gruppe {group.Name} geschickt, Empfänger: {sent}.");
            return;
        }
        if (group.Marks.Count >= SharedMark.MaxPerGroup) { Say($"Die Gruppe {group.Name} hat schon {SharedMark.MaxPerGroup} Marker."); return; }
        if (group.Marks.Any(m => m.By == me && (m.Mark.X, m.Mark.Y, m.Mark.Z, m.Mark.Name) == (mark.X, mark.Y, mark.Z, mark.Name))) { Say($"Diesen Marker hat die Gruppe {group.Name} schon."); return; }
        group.Marks.Add(new SharedMark { By = me, ByName = s.Name, Mark = MarkBook.Valid(mark with { Id = SharedMark.NextId(group), Pinned = false }, death: false) });
        _groupMarksChanged = true;
        Say($"Die Gruppe {group.Name} sieht den Marker jetzt auch.");
    }

    /// <summary>Bietet jemandem eine Kopie an; falsch: Er hat schon zu viele offen.</summary>
    private static bool Offer(PlayerSession from, PlayerSession to, string group, MapMark mark)
    {
        var t = to.Together;
        if (t.Offers.Count >= MaxOffers || t.Offers.Count(o => o.From == from.Name) >= MaxOffersFrom) return false;
        t.Offers.Add(new MarkOffer(t.NextOffer++, from.Name, group, MarkBook.Valid(mark with { Id = 0, Pinned = false }, death: false)));
        to.Conn.Send(new MarkOffersMsg([.. t.Offers]));
        to.Conn.Send(new ChatMsg(ChatKind.System, $"{from.Name} schickt dir einen Marker. Auf der Karte in der Liste oder mit /marker behalten, /marker ablehnen."));
        return true;
    }

    private bool AnswerMark(PlayerSession s, int offerId, bool keep)
    {
        var t = s.Together;
        if (t.Offers.FirstOrDefault(o => o.Id == offerId) is not { } offer) return false;
        if (keep)
        {
            if (!MayMark(s)) return false; // das Angebot bleibt
            if (KeepCopy(s, offer.Mark) is false) return false;
        }
        t.Offers.Remove(offer);
        s.Conn.Send(new MarkOffersMsg([.. t.Offers]));
        return true;
    }

    private static bool KeepCopy(PlayerSession s, MapMark m)
    {
        if (s.Marks.Add(new BlockPos(m.X, m.Y, m.Z), m.Name, m.Rgb, m.Icon, pinned: false) is not { } added)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Mehr als {MapMark.MaxPerPlayer} eigene Marker gehen nicht."));
            return false;
        }
        s.Conn.Send(new MarkChangedMsg(added, false));
        return true;
    }

    private void HandleGroupMark(PlayerSession s, EditGroupMarkMsg msg)
    {
        string me = Low(s.Name);
        if (!MayMark(s) || FindGroup(msg.Group) is not { } group || !group.Has(me) || group.Marks.FirstOrDefault(m => m.Mark.Id == msg.Mark.Id) is not { } shared) return;
        bool may = shared.By == me || group.Leads(me);
        switch (msg.Edit)
        {
            case GroupMarkEdit.Change when may: // der Ort bleibt, wie bei eigenen Markern
                shared.Mark = MarkBook.Valid(shared.Mark with { Name = msg.Mark.Name, Rgb = msg.Mark.Rgb, Icon = msg.Mark.Icon }, death: false);
                break;
            case GroupMarkEdit.Remove when may:
                group.Marks.Remove(shared);
                break;
            case GroupMarkEdit.Keep when KeepCopy(s, shared.Mark):
            case GroupMarkEdit.Hide:
                shared.Hidden.Add(me);
                break;
            default:
                return;
        }
        _groupMarksChanged = true;
    }

    private string MarkerCommand(PlayerSession s, string what, string rest)
    {
        const string usage = "So geht es: /marker behalten, /marker ablehnen, /marker einblenden <Gruppe>. Verschicken geht auf der Karte, im Fenster des Markers.";
        switch (what)
        {
            case "behalten" or "keep" or "ablehnen" or "decline":
                if (s.Together.Offers.Count == 0) return "Es wartet kein Marker auf eine Antwort.";
                var offer = int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= s.Together.Offers.Count ? s.Together.Offers[n - 1] : s.Together.Offers[^1];
                bool keep = what is "behalten" or "keep";
                return !AnswerMark(s, offer.Id, keep) ? "" : keep ? $"Marker von {offer.From} behalten." : $"Marker von {offer.From} abgelehnt.";
            case "einblenden" or "show":
                string me = Low(s.Name);
                if (FindGroup(rest) is not { } group || !group.Has(me)) return "Du bist nicht in dieser Gruppe.";
                foreach (var m in group.Marks) m.Hidden.Remove(me);
                _groupMarksChanged = true;
                return $"Alle Marker der Gruppe {group.Name} sind wieder zu sehen.";
            default:
                return usage;
        }
    }

    /// <summary>Jedem die Marker seiner Gruppen, wenn sich für ihn etwas geändert hat. Verbietet die Welt die Karte, sind es keine.</summary>
    private void SendGroupMarks()
    {
        _groupMarksChanged = false;
        foreach (var s in _players.Values)
        {
            string me = Low(s.Name);
            GroupMark[] now = !_info.Settings.AllowMap ? [] :
                [.. _protection.Groups.Where(g => g.Marks.Count > 0 && g.Has(me)).SelectMany(g => g.Marks.Where(m => !m.Hidden.Contains(me)).Select(m => new GroupMark(g.Name, m.ByName, m.By == me || g.Leads(me), m.Mark)))];
            if (now.AsSpan().SequenceEqual(s.Together.GroupMarksSent)) continue;
            s.Together.GroupMarksSent = now;
            s.Conn.Send(new GroupMarksMsg(now));
        }
    }
}
