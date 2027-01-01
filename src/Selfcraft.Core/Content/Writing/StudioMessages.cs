using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Wofür ein Spiel dem Server ein Bild schicken will.</summary>
public enum PictureUse : byte { Plate = 0, Instant = 1, Map = 2 }

public abstract record StudioMsg(byte Number) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => Number;
}

/// <summary>Spiel an Server: auslösen (an der Kamera auf dem Stativ bei <paramref name="Pos"/>, mit der in der Hand) oder eine Karte zeichnen.</summary>
public sealed record PictureAskMsg(PictureUse Use, BlockPos Pos) : StudioMsg(WritingMessages.PictureAsk)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Use);
        WritingMessages.WritePos(w, Pos);
    }
}

/// <summary>Server an Spiel: Schick das Bild unter dieser Nummer; 0: geht nicht.</summary>
public sealed record PictureGoMsg(int Token) : StudioMsg(WritingMessages.PictureGo)
{
    protected override void WriteBody(BinaryWriter w) => w.Write(Token);
}

/// <summary>Spiel an Server: ein Teil des Bilds, der Reihe nach, alle bis auf den letzten <see cref="Size"/> Bytes lang.</summary>
public sealed record PicturePartMsg(int Token, byte Part, byte[] Data) : StudioMsg(WritingMessages.PicturePart)
{
    public const int Size = 4096;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Token);
        w.Write(Part);
        WritingMessages.WriteData(w, Data);
    }
}

/// <summary>Spiel an Server: diese Bilder kenne ich noch nicht.</summary>
public sealed record PictureWantMsg(IReadOnlyList<int> Ids) : StudioMsg(WritingMessages.PictureWant)
{
    public const int Most = 16;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Ids.Count);
        foreach (int id in Ids) w.Write(id);
    }
}

/// <summary>Server an Spiel: ein Teil eines Bilds. <paramref name="Parts"/> 0: Das Bild gibt es nicht (mehr).</summary>
public sealed record PictureDataMsg(int Id, byte Part, byte Parts, byte[] Data) : StudioMsg(WritingMessages.PictureData)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Part);
        w.Write(Parts);
        WritingMessages.WriteData(w, Data);
    }
}

/// <summary>Server an Spiel: Titel, Verfasser und Tag zu Bildern.</summary>
public sealed record PictureHeadsMsg(IReadOnlyList<(int Id, PictureHead Head)> Heads) : StudioMsg(WritingMessages.PictureHeads)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((ushort)Heads.Count);
        foreach (var (id, head) in Heads)
        {
            w.Write(id);
            w.Write((byte)head.Kind);
            w.Write(head.Title);
            w.Write(head.Author);
            w.Write(head.Day);
        }
    }
}

/// <summary>Spiel an Server: diesen Text brauche ich für ein Flugblatt oder Plakat. Server an Spiel: hier ist er (Titel, Verfasser, erste Seite).</summary>
public sealed record SheetTextMsg(int Id, string Title, string Author, string Text) : StudioMsg(WritingMessages.SheetText)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Title);
        w.Write(Author);
        w.Write(Text);
    }
}

/// <summary>Spiel an Server: Ich arbeite weiter an diesem Gerät (so lange die Taste gehalten wird, ein paar Mal je Sekunde).</summary>
public sealed record StudioWorkMsg(BlockPos Pos) : StudioMsg(WritingMessages.StudioWork)
{
    protected override void WriteBody(BinaryWriter w) => WritingMessages.WritePos(w, Pos);
}

/// <summary>Spiel an Server: das Blatt in der Hand an diese Seite des Blocks heften (Seiten wie in PlaceBlockMsg).</summary>
public sealed record SheetPinMsg(BlockPos Pos, byte Face) : StudioMsg(WritingMessages.SheetPin)
{
    protected override void WriteBody(BinaryWriter w)
    {
        WritingMessages.WritePos(w, Pos);
        w.Write(Face);
    }
}

/// <summary>Spiel an Server: das Bild in der Hand beschriften.</summary>
public sealed record PictureTitleMsg(int Id, string Title) : StudioMsg(WritingMessages.PictureTitle)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Title);
    }
}

/// <summary>Spiel an Server: Der Holzstock in der Hand ist fertig geschnitten.</summary>
public sealed record WoodcutMsg(string Title, byte[] Cut) : StudioMsg(WritingMessages.Woodcut)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Title);
        WritingMessages.WriteData(w, Cut);
    }
}

public enum AlbumDeed : byte { Open = 0, Glue = 1, Peel = 2 }

/// <summary>Spiel an Server: das Album in der Hand öffnen, das Stück aus Feld <paramref name="Index"/> des Gepäcks einkleben oder Bild <paramref name="Index"/> herausnehmen.</summary>
public sealed record AlbumDoMsg(AlbumDeed Deed, int Index) : StudioMsg(WritingMessages.AlbumDo)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Deed);
        w.Write(Index);
    }
}

/// <summary>Server an Spiel: So sieht das Album in der Hand aus.</summary>
public sealed record AlbumMsg(IReadOnlyList<AlbumPage> Pages) : StudioMsg(WritingMessages.AlbumView)
{
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Pages.Count);
        foreach (var p in Pages)
        {
            w.Write(p.Picture);
            w.Write(p.Item);
            w.Write(p.Hue);
        }
    }
}

public static partial class WritingMessages
{
    public const byte PictureAsk = 8, PictureGo = 9, PicturePart = 10, PictureWant = 11, PictureData = 12, PictureHeads = 13, SheetText = 14, StudioWork = 15, SheetPin = 16,
        PictureTitle = 17, Woodcut = 18, AlbumDo = 19, AlbumView = 20;

    internal static void WriteData(BinaryWriter w, byte[] data)
    {
        w.Write((ushort)data.Length);
        w.Write(data);
    }

    /// <summary>Null: länger als ein Teil sein darf oder abgeschnitten.</summary>
    private static byte[]? ReadData(BinaryReader r)
    {
        int n = r.ReadUInt16();
        if (n > PicturePartMsg.Size) return null;
        var data = r.ReadBytes(n);
        return data.Length == n ? data : null;
    }

    private static ContentMsg? ReadStudio(byte kind, BinaryReader r)
    {
        switch (kind)
        {
            case PictureAsk: return (PictureUse)r.ReadByte() is var use && use <= PictureUse.Map ? new PictureAskMsg(use, ReadPos(r)) : null;
            case PictureGo: return new PictureGoMsg(r.ReadInt32());
            case PicturePart:
            {
                int token = r.ReadInt32();
                byte part = r.ReadByte();
                return ReadData(r) is { } data ? new PicturePartMsg(token, part, data) : null;
            }
            case PictureWant:
            {
                int n = r.ReadByte();
                if (n > PictureWantMsg.Most) return null;
                var ids = new int[n];
                for (int i = 0; i < n; i++) ids[i] = r.ReadInt32();
                return new PictureWantMsg(ids);
            }
            case PictureData:
            {
                int id = r.ReadInt32();
                byte part = r.ReadByte(), parts = r.ReadByte();
                return ReadData(r) is { } data ? new PictureDataMsg(id, part, parts, data) : null;
            }
            case PictureHeads:
            {
                int n = r.ReadUInt16();
                var list = new List<(int, PictureHead)>(System.Math.Min(n, 1024));
                for (int i = 0; i < n; i++) list.Add((r.ReadInt32(), new PictureHead((PictureKind)r.ReadByte(), r.ReadString(), r.ReadString(), r.ReadInt32())));
                return new PictureHeadsMsg(list);
            }
            case SheetText: return new SheetTextMsg(r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadString());
            case StudioWork: return new StudioWorkMsg(ReadPos(r));
            case SheetPin: return new SheetPinMsg(ReadPos(r), r.ReadByte());
            case PictureTitle: return new PictureTitleMsg(r.ReadInt32(), r.ReadString());
            case Woodcut:
            {
                string title = r.ReadString();
                return ReadData(r) is { } cut ? new WoodcutMsg(title, cut) : null;
            }
            case AlbumDo: return (AlbumDeed)r.ReadByte() is var deed && deed <= AlbumDeed.Peel ? new AlbumDoMsg(deed, r.ReadInt32()) : null;
            case AlbumView:
            {
                int n = r.ReadByte();
                var pages = new List<AlbumPage>(n);
                for (int i = 0; i < n; i++) pages.Add(new AlbumPage(r.ReadInt32(), r.ReadUInt16(), r.ReadByte()));
                return new AlbumMsg(pages);
            }
            default: return null;
        }
    }
}
