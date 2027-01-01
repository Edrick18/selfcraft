using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Ein Wegweiser: je Richtung ein Text (leer: kein Brett) und die Farbe des Pigments.</summary>
public sealed record SignpostData(string[] Texts, int Pigment)
{
    public static readonly SignpostData Blank = new(Empty(), 0);

    public static string[] Empty() => [.. Enumerable.Repeat("", WritingIds.Directions)];

    /// <summary>Geprüfte Texte, immer acht.</summary>
    public static string[] Clean(IReadOnlyList<string?>? texts) =>
        [.. Enumerable.Range(0, WritingIds.Directions).Select(i => texts is not null && i < texts.Count ? WritingText.Line(texts[i], WritingText.SignMax) : "")];
}

/// <summary>Spiel an Server: die rechte Taste mit einem Buch oder Pergament in der Hand.</summary>
public sealed record BookOpenMsg(ushort Item) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.Open;
    protected override void WriteBody(BinaryWriter w) => w.Write(Item);
}

/// <summary>Server an Spiel: dieses Schriftstück öffnen. <paramref name="Id"/> 0: noch nichts geschrieben.</summary>
public sealed record BookViewMsg(int Id, ushort Item, string Title, string Author, string Transcriber, bool Editable, byte MaxPages, IReadOnlyList<string> Pages) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.View;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Item);
        w.Write(Title);
        w.Write(Author);
        w.Write(Transcriber);
        w.Write(Editable);
        w.Write(MaxPages);
        WritingMessages.WritePages(w, Pages);
    }
}

/// <summary>Spiel an Server: speichern, mit <paramref name="Sign"/> auch signieren. <paramref name="Id"/> ist, was beim Öffnen in der Hand lag.</summary>
public sealed record BookSaveMsg(int Id, ushort Item, string Title, IReadOnlyList<string> Pages, bool Sign) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.Save;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Item);
        w.Write(Title);
        WritingMessages.WritePages(w, Pages);
        w.Write(Sign);
    }
}

/// <summary>Spiel an Server: Seite <paramref name="Page"/> des Schriftstücks in der Hand auf ein leeres Pergament abschreiben.</summary>
public sealed record BookCopyMsg(int Id, byte Page) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.Copy;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Page);
    }
}

/// <summary>Server an Spiel: Titel und Unterschrift der Stücke, die der Spieler bei sich oder vor sich hat (für die Anzeige).</summary>
public sealed record BookHeadsMsg(IReadOnlyList<(int Id, BookHead Head)> Heads) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.Heads;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((ushort)Heads.Count);
        foreach (var (id, head) in Heads)
        {
            w.Write(id);
            w.Write(head.Title);
            w.Write(head.Author);
            w.Write(head.Transcriber);
        }
    }
}

/// <summary>Server an Spiel: diesen Wegweiser beschriften.</summary>
public sealed record SignpostEditMsg(BlockPos Pos, IReadOnlyList<string> Texts) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.EditSign;

    protected override void WriteBody(BinaryWriter w)
    {
        WritingMessages.WritePos(w, Pos);
        WritingMessages.WriteTexts(w, Texts);
    }
}

/// <summary>Spiel an Server: die Texte eines Wegweisers.</summary>
public sealed record SignpostSaveMsg(BlockPos Pos, IReadOnlyList<string> Texts) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.SaveSign;

    protected override void WriteBody(BinaryWriter w)
    {
        WritingMessages.WritePos(w, Pos);
        WritingMessages.WriteTexts(w, Texts);
    }
}

/// <summary>Server an alle: so steht der Wegweiser da; alle Texte leer heißt, er ist weg oder unbeschriftet.</summary>
public sealed record SignpostMsg(BlockPos Pos, byte Pigment, IReadOnlyList<string> Texts) : ContentMsg
{
    public override ContentId Pack => ContentId.Writing;
    public override byte Kind => WritingMessages.Sign;

    protected override void WriteBody(BinaryWriter w)
    {
        WritingMessages.WritePos(w, Pos);
        w.Write(Pigment);
        WritingMessages.WriteTexts(w, Texts);
    }
}

/// <summary>Die Unterarten und das Lesen. Was zu viel ist, wird nicht angenommen.</summary>
public static partial class WritingMessages
{
    public const byte Open = 0, View = 1, Save = 2, Copy = 3, Heads = 4, EditSign = 5, SaveSign = 6, Sign = 7;

    public static ContentMsg? Read(byte kind, BinaryReader r)
    {
        switch (kind)
        {
            case Open: return new BookOpenMsg(r.ReadUInt16());
            case View:
            {
                int id = r.ReadInt32();
                ushort item = r.ReadUInt16();
                string title = r.ReadString(), author = r.ReadString(), by = r.ReadString();
                bool editable = r.ReadBoolean();
                byte max = r.ReadByte();
                return ReadPages(r) is { } pages ? new BookViewMsg(id, item, title, author, by, editable, max, pages) : null;
            }
            case Save:
            {
                int id = r.ReadInt32();
                ushort item = r.ReadUInt16();
                string title = r.ReadString();
                return ReadPages(r) is { } pages ? new BookSaveMsg(id, item, title, pages, r.ReadBoolean()) : null;
            }
            case Copy: return new BookCopyMsg(r.ReadInt32(), r.ReadByte());
            case Heads:
            {
                int n = r.ReadUInt16();
                var list = new List<(int, BookHead)>(System.Math.Min(n, 1024));
                for (int i = 0; i < n; i++) list.Add((r.ReadInt32(), new BookHead(r.ReadString(), r.ReadString(), r.ReadString())));
                return new BookHeadsMsg(list);
            }
            case EditSign: return new SignpostEditMsg(ReadPos(r), ReadTexts(r));
            case SaveSign: return new SignpostSaveMsg(ReadPos(r), ReadTexts(r));
            case Sign:
            {
                var pos = ReadPos(r);
                byte pigment = r.ReadByte();
                return new SignpostMsg(pos, pigment, ReadTexts(r));
            }
            default: return ReadStudio(kind, r);
        }
    }

    internal static void WritePos(BinaryWriter w, BlockPos p)
    {
        w.Write(p.X);
        w.Write(p.Y);
        w.Write(p.Z);
    }

    private static BlockPos ReadPos(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

    internal static void WriteTexts(BinaryWriter w, IReadOnlyList<string> texts)
    {
        for (int i = 0; i < WritingIds.Directions; i++) w.Write(i < texts.Count ? texts[i] : "");
    }

    private static string[] ReadTexts(BinaryReader r)
    {
        var texts = new string[WritingIds.Directions];
        for (int i = 0; i < texts.Length; i++) texts[i] = r.ReadString();
        return texts;
    }

    internal static void WritePages(BinaryWriter w, IReadOnlyList<string> pages)
    {
        w.Write((byte)pages.Count);
        foreach (string page in pages) w.Write(page);
    }

    private static List<string>? ReadPages(BinaryReader r)
    {
        int n = r.ReadByte();
        if (n > WritingText.BookPages) return null;
        var pages = new List<string>(n);
        for (int i = 0; i < n; i++) pages.Add(r.ReadString());
        return pages;
    }
}
