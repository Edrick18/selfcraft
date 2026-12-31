using Selfcraft.Core.Content;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Zusammen spielen: Auskunft, Spielerliste, Privatnachricht, Gesten und geteilte Marker. Nummern 60–69 (Spiel an Server) und 180–189 (Server an Spiel).

/// <summary>
/// Ein Unbekannter fragt nach der Auskunft, statt sich anzumelden. Frage und Antwort müssen sich zwischen verschiedenen Fassungen des Spiels verstehen:
/// Was später dazukommt, steht hinten, und wer es nicht kennt, überliest es.
/// </summary>
public sealed record StatusAskMsg : IMessage
{
    public MessageType Type => MessageType.StatusAsk;
    public void Write(BinaryWriter w) { }
    public static StatusAskMsg Read(BinaryReader r) { TogetherWire.SkipRest(r); return new(); }
}

/// <summary>Die Auskunft über eine offene Welt, mehr erfährt ein Unbekannter nicht: Name, wie viele da sind, die Fassung und ob es ein Passwort braucht.</summary>
public sealed record StatusMsg(int Version, string Name, ushort Players, ushort MaxPlayers, bool HasPassword) : IMessage
{
    public const int MaxName = 64;

    public MessageType Type => MessageType.Status;
    public void Write(BinaryWriter w) { w.Write(Version); w.Write(Name); w.Write(Players); w.Write(MaxPlayers); w.Write(HasPassword); }

    /// <summary>Der Name kommt von einem fremden Rechner: eine Zeile, keine Steuerzeichen, nicht zu lang.</summary>
    public static StatusMsg Read(BinaryReader r)
    {
        var msg = new StatusMsg(r.ReadInt32(), TogetherWire.Short(ChatText.Clean(r.ReadString()), MaxName), r.ReadUInt16(), r.ReadUInt16(), r.ReadBoolean());
        TogetherWire.SkipRest(r);
        return msg;
    }
}

/// <summary>Server an Spiel: Lebenszeichen mit einer Zufallszahl, die gleich zurückkommen soll. Daraus misst der Server den Ping.</summary>
public sealed record PingMsg(int Nonce) : IMessage
{
    public MessageType Type => MessageType.Ping;
    public void Write(BinaryWriter w) => w.Write(Nonce);
    public static PingMsg Read(BinaryReader r) => new(r.ReadInt32());
}

public sealed record PongMsg(int Nonce) : IMessage
{
    public MessageType Type => MessageType.Pong;
    public void Write(BinaryWriter w) => w.Write(Nonce);
    public static PongMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Spiel an Server: Der Spieler hält die Taste für die Spielerliste.</summary>
public sealed record PlayerListAskMsg : IMessage
{
    public MessageType Type => MessageType.PlayerListAsk;
    public void Write(BinaryWriter w) { }
    public static PlayerListAskMsg Read(BinaryReader r) => new();
}

/// <summary>Eine Zeile der Spielerliste. <paramref name="Ping"/> in Millisekunden, −1: noch nicht gemessen. <paramref name="Groups"/>: nur Gruppen, in denen auch der Fragende ist.</summary>
public sealed record PlayerRow(int Id, string Name, int Ping, PlayerRole Role, string[] Groups)
{
    public bool Equals(PlayerRow? other) => other is not null && (Id, Name, Ping, Role) == (other.Id, other.Name, other.Ping, other.Role) && Groups.SequenceEqual(other.Groups);
    public override int GetHashCode() => Id;
}

public sealed record PlayerListMsg(PlayerRow[] Rows, ushort MaxPlayers) : IMessage
{
    public MessageType Type => MessageType.PlayerList;

    public void Write(BinaryWriter w)
    {
        w.Write(MaxPlayers);
        w.Write((ushort)Rows.Length);
        foreach (var row in Rows)
        {
            w.Write(row.Id); w.Write(row.Name); w.Write(row.Ping); w.Write((byte)row.Role);
            w.Write((ushort)row.Groups.Length);
            foreach (string g in row.Groups) w.Write(g);
        }
    }

    public static PlayerListMsg Read(BinaryReader r)
    {
        ushort most = r.ReadUInt16();
        var rows = new PlayerRow[r.ReadUInt16()];
        for (int i = 0; i < rows.Length; i++)
        {
            var (id, name, ping, role) = (r.ReadInt32(), r.ReadString(), r.ReadInt32(), (PlayerRole)r.ReadByte());
            var groups = new string[r.ReadUInt16()];
            for (int g = 0; g < groups.Length; g++) groups[g] = r.ReadString();
            rows[i] = new(id, name, ping, role, groups);
        }
        return new(rows, most);
    }

    public bool Equals(PlayerListMsg? other) => other is not null && MaxPlayers == other.MaxPlayers && Rows.SequenceEqual(other.Rows);
    public override int GetHashCode() => Rows.Length;
}

/// <summary>Server an Spiel: eine Privatnachricht. <paramref name="Mine"/>: die eigene, an <paramref name="Name"/>; sonst kommt sie von ihm.</summary>
public sealed record PrivateChatMsg(string Name, bool Mine, string Text) : IMessage
{
    public MessageType Type => MessageType.PrivateChat;
    public void Write(BinaryWriter w) { w.Write(Name); w.Write(Mine); w.Write(Text); }
    public static PrivateChatMsg Read(BinaryReader r) => new(r.ReadString(), r.ReadBoolean(), r.ReadString());
}

/// <summary>Spiel an Server: eine Geste machen, oder damit aufhören (<see cref="Gesture.None"/>).</summary>
public sealed record GestureMsg(Gesture Gesture) : IMessage
{
    public MessageType Type => MessageType.Gesture;
    public void Write(BinaryWriter w) => w.Write((byte)Gesture);
    public static GestureMsg Read(BinaryReader r) => new((Gesture)r.ReadByte());
}

/// <summary>Server an die Spieler in der Nähe und an ihn selbst: Dieser Spieler macht jetzt diese Geste (<see cref="Gesture.None"/>: keine mehr). <paramref name="Aim"/>: wie hoch er zeigt.</summary>
public sealed record PlayerGestureMsg(int PlayerId, Gesture Gesture, float Aim) : IMessage
{
    public MessageType Type => MessageType.PlayerGesture;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write((byte)Gesture); w.Write(Aim); }
    public static PlayerGestureMsg Read(BinaryReader r) => new(r.ReadInt32(), (Gesture)r.ReadByte(), r.ReadSingle());
}

/// <summary>Wem ein Marker gilt: einem Spieler oder den Leuten einer Gruppe einmalig, oder der Gruppe auf Dauer.</summary>
public enum MarkShare : byte { Player, Group, GroupForGood }

/// <summary>Spiel an Server: den eigenen Marker <paramref name="MarkId"/> verschicken. Wie er aussieht, weiß der Server selbst.</summary>
public sealed record ShareMarkMsg(int MarkId, MarkShare With, string Name) : IMessage
{
    public MessageType Type => MessageType.ShareMark;
    public void Write(BinaryWriter w) { w.Write(MarkId); w.Write((byte)With); w.Write(Name); }
    public static ShareMarkMsg Read(BinaryReader r) => new(r.ReadInt32(), (MarkShare)r.ReadByte(), TogetherWire.Short(r.ReadString(), 32));
}

/// <summary>Spiel an Server: einen angebotenen Marker behalten oder ablehnen.</summary>
public sealed record AnswerMarkMsg(int OfferId, bool Keep) : IMessage
{
    public MessageType Type => MessageType.AnswerMark;
    public void Write(BinaryWriter w) { w.Write(OfferId); w.Write(Keep); }
    public static AnswerMarkMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean());
}

/// <summary>Was ein Spieler mit einem Marker seiner Gruppe tut: ändern und löschen (wer ihn geteilt hat und die Leiter), behalten (als eigenen) oder ablehnen (nur bei sich ausblenden).</summary>
public enum GroupMarkEdit : byte { Change, Remove, Keep, Hide }

public sealed record EditGroupMarkMsg(GroupMarkEdit Edit, string Group, MapMark Mark) : IMessage
{
    public MessageType Type => MessageType.EditGroupMark;
    public void Write(BinaryWriter w) { w.Write((byte)Edit); w.Write(Group); w.Write(Mark); }
    public static EditGroupMarkMsg Read(BinaryReader r) => new((GroupMarkEdit)r.ReadByte(), TogetherWire.Short(r.ReadString(), 32), r.ReadMark());
}

/// <summary>Ein angebotener Marker; <paramref name="Group"/> leer: nur an ihn, sonst an die Leute dieser Gruppe.</summary>
public sealed record MarkOffer(int Id, string From, string Group, MapMark Mark);

/// <summary>Server an Spiel: alle Marker, die noch auf eine Antwort warten.</summary>
public sealed record MarkOffersMsg(MarkOffer[] Offers) : IMessage
{
    public MessageType Type => MessageType.MarkOffers;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Offers.Length);
        foreach (var o in Offers) { w.Write(o.Id); w.Write(o.From); w.Write(o.Group); w.Write(o.Mark); }
    }

    public static MarkOffersMsg Read(BinaryReader r)
    {
        var offers = new MarkOffer[r.ReadUInt16()];
        for (int i = 0; i < offers.Length; i++) offers[i] = new(r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadMark());
        return new(offers);
    }

    public bool Equals(MarkOffersMsg? other) => other is not null && Offers.SequenceEqual(other.Offers);
    public override int GetHashCode() => Offers.Length;
}

/// <summary>Ein Marker, den eine Gruppe gemeinsam hat. <paramref name="MayEdit"/>: Dieser Spieler darf ihn ändern und löschen.</summary>
public sealed record GroupMark(string Group, string By, bool MayEdit, MapMark Mark);

/// <summary>Server an Spiel: alle Marker seiner Gruppen, neu bei jeder Änderung.</summary>
public sealed record GroupMarksMsg(GroupMark[] Marks) : IMessage
{
    public MessageType Type => MessageType.GroupMarks;

    public void Write(BinaryWriter w)
    {
        w.Write(Marks.Length);
        foreach (var m in Marks) { w.Write(m.Group); w.Write(m.By); w.Write(m.MayEdit); w.Write(m.Mark); }
    }

    public static GroupMarksMsg Read(BinaryReader r)
    {
        int n = r.ReadInt32();
        var marks = new List<GroupMark>();
        for (int i = 0; i < n; i++) marks.Add(new(r.ReadString(), r.ReadString(), r.ReadBoolean(), r.ReadMark()));
        return new([.. marks]);
    }

    public bool Equals(GroupMarksMsg? other) => other is not null && Marks.SequenceEqual(other.Marks);
    public override int GetHashCode() => Marks.Length;
}

internal static class TogetherWire
{
    internal static string Short(string text, int most) => text.Length <= most ? text : text[..most];

    /// <summary>Überliest, was eine neuere Fassung angehängt hat.</summary>
    internal static void SkipRest(BinaryReader r) => r.BaseStream.Position = r.BaseStream.Length;
}
