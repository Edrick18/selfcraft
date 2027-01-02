using Selfcraft.Core.Audio;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Music: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class MusicPack
{
    public override string? Source(ushort id) => id switch
    {
        MusicIds.Ocarina => "Kleine Flöte aus gebranntem Ton. Rechtsklick öffnet die Stücke oder lässt dich frei spielen.",
        MusicIds.RawOcarina => "Aus Ton geformt. Muss noch gebrannt werden, in der Brenngrube oder im Bienenkorbofen.",
        MusicIds.Recorder => "Heller als die Okarina und mit größerem Umfang. Rechtsklick öffnet die Stücke oder lässt dich frei spielen.",
        MusicIds.FrameDrum => "Fell auf einem Holzreifen. Sie gibt anderen den Takt. Rechtsklick öffnet die Stücke oder lässt dich frei schlagen.",
        MusicIds.Lute => "Spielt Melodie und Begleitung zugleich. Rechtsklick öffnet die Stücke oder lässt dich frei spielen.",
        MusicIds.HandBell => "Rechtsklick läutet sie.",
        MusicIds.GutStrings => "Aus Sehnen gedreht, für Laute und Harfe.",
        MusicIds.WireStrings => "Stahlsaiten, die tiefen mit Kupfer umwickelt, für das Klavier.",
        MusicIds.Keyboard => "Tasten und Hämmer für das Klavier.",
        MusicIds.Horn => "Macht das Grammophon laut.",
        MusicIds.SpringDrive => "Dreht die Platte auf dem Grammophon.",
        MusicIds.RawBellMold => "Aus Ton geformt. Muss noch gebrannt werden.",
        MusicIds.BellMold => $"Gebrannte Form für eine Turmglocke. Sie braucht {Casting.CastUnits(MoldShape.Bell)} Einheiten Bronze.",
        MusicIds.BellBody => "Aus Bronze gegossen. Mit einem Glockenstuhl aus Holz wird daraus die Turmglocke.",
        MusicIds.BlankDisc => "Auf den Plattenspieler legen, anlassen und in der Nähe spielen. Danach ist darauf, was zu hören war.",
        MusicIds.OwnDisc => "Darauf ist, was jemand gespielt hat. Läuft auf jedem Plattenspieler.",
        _ when MusicIds.IsTuneDisc(id) => "Gibt es bei Händlern und in alten Truhen. Läuft auf jedem Plattenspieler.",
        _ when !MusicIds.Is(id) => null,
        _ => MusicIds.Of(id).Kind.Part switch
        {
            MusicPart.Harp => "Großes Zupfinstrument mit weichem Klang. Du spielst sie im Sitzen, der Hocker gehört davor.",
            MusicPart.BassDrum => "Große stehende Trommel, weit zu hören. Du spielst sie mit dem Schlägel im Stehen.",
            MusicPart.Piano => "Zwei Blöcke breit. Hat den größten Umfang von allen. Du spielst es im Sitzen, der Hocker gehört davor.",
            MusicPart.Gramophone => "Die Kurbel zieht die Feder auf, Strom braucht es nicht. Spielt und bespielt Platten.",
            MusicPart.RecordPlayer => $"Braucht beim Laufen {MusicRules.DeckWatts:0} Watt. Spielt und bespielt Platten.",
            MusicPart.TowerBell => "Hängt im eigenen Glockenstuhl und ist sehr weit zu hören. Rechtsklick läutet, besser noch mit einem Seil.",
            MusicPart.BellRope => $"Hängt unter der Turmglocke, bis zu {MusicRules.RopeMost} Blöcke lang. Rechtsklick läutet von unten.",
            _ => "Gehört vor Klavier und Harfe und rückt von selbst heran. Du kannst dich auch so daraufsetzen.",
        },
    };

    public override bool Explains(ushort id) => MusicIds.IsItem(id) || MusicIds.Is(id) && MusicIds.ItemOf(id) == id;

    public override IEnumerable<LexiconPage> Pages()
    {
        static ushort One(MusicPart part) => MusicIds.Block(part);
        static string Range(InstrumentDef d) => d.IsDrum ? string.Join(", ", Instruments.Strokes(d.Kind).Select(s => s.Name)) : $"{(d.Highest - d.Lowest) / 12.0:0.#} Oktaven";
        static string Plays(InstrumentDef d) => d.IsDrum ? "den Takt" : d.Chords ? "Melodie mit Begleitung" : "die Melodie";
        static string Row(InstrumentDef d) => $"{d.Name}|{Range(d)}|{Plays(d)}|{(d.Held ? "in der Hand" : d.Seated ? "auf dem Hocker" : "im Stehen davor")}";
        static string PieceRow(Piece p) => $"{p.Title}|{p.Origin}";

        yield return new LexiconPage("guide:musik", Lexicon.Craft, "Instrumente",
            [
                LexiconPart.Text("Alle Instrumente sind echte Aufnahmen. Mitspieler hören dich dort, wo du spielst, und mit der Entfernung leiser."),
                LexiconPart.List(
                    "Rechtsklick mit dem Instrument in der Hand oder auf ein stehendes Instrument öffnet die Stücke. Ein Klick, und deine Figur spielt.",
                    "Noch ein Rechtsklick hört auf. Auch wer das Instrument weglegt oder aufsteht, hört auf.",
                    "An Klavier und Harfe sitzt du auf einem Hocker. Er rückt von selbst heran, wenn er davor steht.",
                    $"Spielt jemand höchstens {Instruments.Together:0} Blöcke weit weg, steht sein Stück in der Liste oben. Wähl es, und du setzt im Takt mit ein. Wer schon Melodie spielt, bekommt von dir Begleitung, die Trommeln schlagen den Takt."),
                LexiconPart.Table(["Instrument|Umfang|spielt|Haltung", .. Instruments.All.Select(Row)]),
                LexiconPart.Heading("Frei spielen"),
                LexiconPart.Text("„Frei spielen“ steht ganz oben in der Liste. Unten erscheint dann eine kleine Klaviatur, bis du aufhörst."),
                LexiconPart.Table(["Eingabe|Maus und Tasten|Gamepad",
                    "Töne|untere und obere Buchstabenreihe, wie auf der Klaviatur beschriftet|Steuerkreuz, dann A, X, B, Y",
                    "Halbton höher|Zifferreihe und mittlere Reihe|RB halten",
                    "Oktave wechseln|Pfeil links und rechts|LT und RT",
                    "Aufhören|Esc oder Rechtsklick|Start"]),
                LexiconPart.Text("Mit der Maus geht es auch: auf die Tasten klicken oder darüberziehen. Die Trommeln haben statt der Klaviatur zwei oder drei Felder. Wie laut Instrumente bei dir klingen, stellst du in den Einstellungen unter Ton ein."),
                LexiconPart.Heading("Herstellen"),
                LexiconPart.Text("Die Okarina formst du aus Ton und brennst sie. Alles andere entsteht an der Werkbank."),
                LexiconPart.Recipes(MusicIds.Recorder, MusicIds.FrameDrum, MusicIds.GutStrings, MusicIds.Lute, One(MusicPart.Harp), One(MusicPart.BassDrum), MusicIds.WireStrings, MusicIds.Keyboard, One(MusicPart.Piano), One(MusicPart.Stool)),
                LexiconPart.Heading("Die Stücke"),
                LexiconPart.Table(["Stück|Herkunft", .. Scores.All.Select(PieceRow)]),
                LexiconPart.See("guide:plattenspieler", "guide:glocke"),
            ], [MusicIds.Ocarina, MusicIds.RawOcarina, MusicIds.Recorder, MusicIds.FrameDrum, MusicIds.Lute, MusicIds.GutStrings, MusicIds.WireStrings, MusicIds.Keyboard,
                One(MusicPart.Harp), One(MusicPart.BassDrum), One(MusicPart.Piano), One(MusicPart.Stool)]);

        yield return new LexiconPage("guide:plattenspieler", Lexicon.Craft, "Plattenspieler",
            [
                LexiconPart.Text("Eine Platte läuft an ihrem Ort, und alle in der Nähe hören sie. Die Hintergrundmusik des Spiels schweigt so lange."),
                LexiconPart.List(
                    "Mit einer Platte in der Hand auf den Plattenspieler klicken: Sie liegt auf. Liegt schon eine da, tauschst du sie.",
                    $"Das Grammophon ziehst du mit Rechtsklick auf. Jeder Zug reicht {MusicRules.SpringPull:0} Sekunden, mehr als {MusicRules.SpringFull / 60:0} Minuten fasst die Feder nicht. Läuft sie ab, wird die Musik langsamer und verstummt.",
                    "Ist die Feder voll, hebt der nächste Rechtsklick die Nadel ab.",
                    $"Der elektrische läuft und hält mit Rechtsklick. Er braucht {MusicRules.DeckWatts:0} Watt.",
                    "Mit Umschalt und leerer Hand nimmst du die Platte herunter."),
                LexiconPart.Recipes(MusicIds.Horn, MusicIds.SpringDrive, One(MusicPart.Gramophone), One(MusicPart.RecordPlayer)),
                LexiconPart.Heading("Eigene Platten"),
                LexiconPart.Text($"Leg eine leere Wachsplatte auf und lass sie laufen. Sie nimmt auf, was im Umkreis von {MusicRules.RecordReach:0} Blöcken gespielt wird, auch mehrere zusammen, höchstens {Recording.MostSeconds / 60:0} Minuten lang. Hältst du an, ist sie bespielt."),
                LexiconPart.Recipes(MusicIds.BlankDisc),
                LexiconPart.Heading("Fertige Platten"),
                LexiconPart.Text("Die Musik des Spiels gibt es auf Schallplatten. Händler führen sie, und manche liegt in alten Truhen."),
                LexiconPart.Show([.. Enumerable.Range(0, MusicIds.Tunes).Select(i => MusicIds.Disc((Tune)i))]),
                LexiconPart.See("guide:musik", "guide:strom"),
            ], [One(MusicPart.Gramophone), One(MusicPart.RecordPlayer), MusicIds.Horn, MusicIds.SpringDrive, MusicIds.BlankDisc, MusicIds.OwnDisc, .. Enumerable.Range(0, MusicIds.Tunes).Select(i => MusicIds.Disc((Tune)i))]);

        yield return new LexiconPage("guide:glocke", Lexicon.Craft, "Glocken",
            [
                LexiconPart.Text($"Die Turmglocke hängt in ihrem eigenen Glockenstuhl und ist {MusicRules.BellHearing:0} Blöcke weit zu hören."),
                LexiconPart.List(
                    "Die Gussform aus Ton formen und brennen.",
                    $"{Casting.CastUnits(MoldShape.Bell)} Einheiten Bronze hineingießen, in so vielen Güssen, wie der Tiegel fasst.",
                    "Den Glockenkörper mit Holz und Eisen zur Turmglocke bauen. Sie braucht zwei Blöcke Höhe.",
                    $"Das Seil hängst du darunter. Mit Seil in der Hand auf das Ende klicken verlängert es, bis zu {MusicRules.RopeMost} Blöcke.",
                    "Rechtsklick auf Glocke oder Seil läutet."),
                LexiconPart.Recipes(One(MusicPart.TowerBell), One(MusicPart.BellRope)),
                LexiconPart.Heading("Stundenschlag"),
                LexiconPart.Text($"Steht im Umkreis von {MusicRules.ClockReach} Blöcken um die Glocke eine Wand- oder Standuhr, kann sie die Stunden schlagen: ein Schlag um eins, zwölf um zwölf. Umschalt und leere Hand schalten das ein und wieder aus."),
                LexiconPart.Heading("Handglocke"),
                LexiconPart.Text("Die kleine Glocke läutet mit Rechtsklick und trägt so weit wie eine Stimme."),
                LexiconPart.Recipes(MusicIds.HandBell),
                LexiconPart.See("guide:musik", "guide:tiegel", "guide:legierungen"),
            ], [MusicIds.HandBell, MusicIds.RawBellMold, MusicIds.BellMold, MusicIds.BellBody, One(MusicPart.TowerBell), One(MusicPart.BellRope)]);
    }
}
