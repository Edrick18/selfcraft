using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Explore;

/// <summary>Der Spieler öffnet oder schließt seinen Gleitschirm.</summary>
public sealed record GlideMsg(bool On) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Explore;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(On);
    public static GlideMsg Read(BinaryReader r) => new(r.ReadBoolean());
}

/// <summary>Der Spieler <paramref name="Player"/> gleitet (oder nicht mehr); auch beim Beitreten, damit das Spiel seine Anzeige bereitstellt.</summary>
public sealed record GlideStateMsg(int Player, bool On) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Explore;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Player);
        w.Write(On);
    }
    public static GlideStateMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean());
}

/// <summary>Die Schatzkarte in der Hand lesen: sie merkt den nächsten Fundort auf der Karte vor.</summary>
public sealed record ReadMapMsg : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Explore;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
    public static ReadMapMsg Read(BinaryReader r) => new();
}
