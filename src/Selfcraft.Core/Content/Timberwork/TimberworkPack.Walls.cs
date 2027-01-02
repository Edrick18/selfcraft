using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Auflagen auf Blockflächen (World/Overlays.cs), Malerei, Reliefs und geschnitzte Stämme gehören zu diesem Paket: Nachrichten, Texte, Stapel. Ihre Nummern liegen
// außerhalb der Paketbereiche (Blöcke 48000–49999, Gegenstände 26900–27099, Rezepte 45000–45499).
public sealed partial class TimberworkPack
{
    public override IReadOnlyList<Meshing.ModelBox>? ItemForm(ushort id) => Meshing.Models.WallStuffForm(id);

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        0 => OverlayMsg.Read(r),
        1 => new OverlayPutMsg(r.ReadBlockPos(), r.ReadByte(), r.ReadUInt16()),
        2 => new OverlayScrapeMsg(r.ReadBlockPos(), r.ReadByte()),
        3 => new CarveLogMsg(r.ReadBlockPos(), r.ReadByte()),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.WallMessage(player, msg);

    public override void Apply(GameClient client, ContentMsg msg)
    {
        if (msg is OverlayMsg m) client.World.SetOverlays(m.Pos, m.Sides);
    }

    public override string? Uses(ushort id) => OverlayItems.UsesOf(id);

    private static string? WallSource(ushort id) =>
        CarvedLogs.Is(id) ? "Mit dem Messer in einen geschälten Stamm geschnitten: Rechtsklick auf den stehenden oder liegenden Stamm, F wählt das Muster. Ein geschnitzter Stamm lässt sich noch einmal anders schnitzen."
        : OverlayItems.Help(id);

    private static LexiconPage WallPage() => new("guide:wandspuren", Lexicon.Craft, "Bemalen, Bewuchs und Reliefs",
        LexiconPart.Text("Auf jede Seite eines Blocks passt eine Auflage: Moos, Schmutz, abgebröckelter Putz, eine Zeichnung. Sie nimmt keinen Platz weg, Möbel stehen einfach davor. "
            + "Auf Treppen, Halbblöcken und gemeißelten Blöcken folgt sie der Form. Fällt der Block, ist sie weg."),
        LexiconPart.Heading("Malen"),
        LexiconPart.Text("Kreide malt weiß, Holzkohle schwarz, Hämatit rostrot, Limonit goldgelb. Nimm eines davon in die Hand, wähle mit F ein Bild und klicke mit der rechten Maustaste auf Stein, Holz oder Ziegel. "
            + "Große Bilder reichen über mehrere Blöcke, dafür muss die Wand dort frei sein. Nur manchmal ist danach ein Stück aufgebraucht."),
        LexiconPart.Show([.. OverlayItems.Pigments]),
        LexiconPart.Recipes(OverlayItems.ChalkPiece),
        LexiconPart.Heading("Bewuchs und Spuren"),
        LexiconPart.Text("Moos, Flechten, Schimmel, tote Pilze und Seepocken, dazu Schmutz, Erde, Kiesel, Staub, Rost, Papier und Putz in zehn Farben: in die Hand nehmen, mit F das Muster wählen, Rechtsklick. "
            + "Der Spurenstempel drückt Fußspuren in den Boden."),
        LexiconPart.Show([.. OverlayItems.Ids]),
        LexiconPart.Recipes(OverlayItems.Moss, OverlayItems.Lichen, OverlayItems.Mold, OverlayItems.Grime, OverlayItems.Dust, OverlayItems.Rust, OverlayItems.PlasterOf(Dye.White), OverlayItems.TrackStamp),
        LexiconPart.Heading("Wieder abmachen"),
        LexiconPart.List("Zeichnungen, Schmutz, Staub, Erde, Kiesel und Fußspuren wischt ein Linksklick mit der leeren Hand weg.",
            "Alles andere kratzt man mit Messer oder Meißel ab. Moos, Flechten, Schimmel, Pilze, Seepocken, Papier und Lederbezüge bekommt man dabei zurück und kann sie woanders ansetzen.",
            "Ein Relief glättet nur der Meißel."),
        LexiconPart.Heading("Reliefs und geschnitzte Stämme"),
        LexiconPart.Text("Meißel in die Hand, Hammer in die Nebenhand: Umschalt und F öffnet die Reliefs, Rechtsklick schlägt das gewählte in einen vollen Block aus Stein. Es hat die Farbe des Gesteins. "
            + "Mit der linken Taste meißelst du wie immer Würfel heraus."),
        LexiconPart.Text("Mit dem Messer schnitzt du in geschälte Stämme zehn Muster, vom Säulenfuß bis zum Säulenkopf: F wählt, Rechtsklick schnitzt."),
        LexiconPart.Show([.. Enumerable.Range(0, CarvedLogs.Patterns).Select(p => CarvedLogs.Id(0, p))]),
        LexiconPart.Heading("Fundorte"),
        LexiconPart.Text("In alten Ruinen wachsen Moos, Flechten und Schimmel an den Mauern, es hängen Rostfahnen und Papierfetzen daran, und jemand hat Tage gezählt. "
            + "Selten steht man tief in einer Höhle vor Malereien aus Ocker und Kohle."),
        LexiconPart.See("guide:wandschmuck", "guide:ruinen"));
}

/// <summary>Server an alle in der Nähe: die sechs Auflagen eines Blocks, null = keine mehr.</summary>
public sealed record OverlayMsg(BlockPos Pos, ushort[]? Sides) : ContentMsg
{
    public override ContentId Pack => ContentId.Timberwork;
    public override byte Kind => 0;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        byte used = 0;
        for (int f = 0; Sides is not null && f < Overlays.Faces; f++)
            if (Sides[f] != 0) used |= (byte)(1 << f);
        w.Write(used);
        for (int f = 0; Sides is not null && f < Overlays.Faces; f++)
            if (Sides[f] != 0) w.Write(Sides[f]);
        for (int i = Overlays.Faces; i < (Sides?.Length ?? 0); i++) w.Write(Sides![i]); // die Steine der Mosaike (Content/Hearth/Mosaics.cs)
    }

    public static OverlayMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        byte used = r.ReadByte();
        if (used == 0) return new OverlayMsg(pos, null);
        var six = new ushort[Overlays.Faces];
        for (int f = 0; f < six.Length; f++)
        {
            if ((used >> f & 1) == 0) continue;
            six[f] = r.ReadUInt16();
            if (!Overlays.IsEntry(six[f])) throw new InvalidDataException($"Auflage {six[f]} gibt es nicht");
        }
        if (Mosaics.LengthOf(six) is var length && length > six.Length)
        {
            Array.Resize(ref six, length);
            for (int i = Overlays.Faces; i < length; i++) six[i] = r.ReadUInt16();
            if (!Mosaics.Sound(six)) throw new InvalidDataException("Dieses Mosaik gibt es nicht");
        }
        return new OverlayMsg(pos, six);
    }
}

/// <summary>Spieler: dieses Muster (Stelle in <see cref="Overlays.Looks"/>) mit dem Gegenstand in der Hand auf diese Seite.</summary>
public sealed record OverlayPutMsg(BlockPos Pos, byte Face, ushort Look) : ContentMsg
{
    public override ContentId Pack => ContentId.Timberwork;
    public override byte Kind => 1;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write(Face); w.Write(Look); }
}

/// <summary>Spieler: die Auflage auf dieser Seite abwischen oder abkratzen.</summary>
public sealed record OverlayScrapeMsg(BlockPos Pos, byte Face) : ContentMsg
{
    public override ContentId Pack => ContentId.Timberwork;
    public override byte Kind => 2;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write(Face); }
}

/// <summary>Spieler: dieses Muster mit dem Messer in den Stamm schnitzen (<see cref="CarvedLogs"/>).</summary>
public sealed record CarveLogMsg(BlockPos Pos, byte Pattern) : ContentMsg
{
    public override ContentId Pack => ContentId.Timberwork;
    public override byte Kind => 3;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write(Pattern); }
}
