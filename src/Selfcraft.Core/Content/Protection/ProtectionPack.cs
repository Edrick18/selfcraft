using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Protection (15): Verstärken mit Lot und Winkel, Vorhängeschloss, Landanspruch, Rollen, Rausschmiss, Sperre, Gästeliste, Gruppen und Spielernamen
/// mit Schlüssel. Vorbild Vintage Story (BlockReinforcement, /land, /bre).
/// </summary>
public sealed class ProtectionPack : ContentPack
{
    public override ContentId Id => ContentId.Protection;

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items()
    {
        foreach (var m in ProtectionItems.PadlockMetals)
        {
            var tool = ToolMaterials.Get(m);
            yield return new ItemDef(ProtectionItems.PadlockOf(m), tool.Key + "_padlock", $"Vorhängeschloss aus {tool.Name}", ToolMaterials.SurfaceTile(m));
        }
        foreach (var m in ProtectionItems.NailMetals)
        {
            var tool = ToolMaterials.Get(m);
            yield return new ItemDef(ProtectionItems.NailsOf(m), tool.Key + "_nails", $"Nägel und Bänder aus {tool.Name}", ToolMaterials.SurfaceTile(m));
        }
    }

    /// <summary>Das kleine Wasserrad im Bau (18100–18109) und der Radleuchter mit Kerzen (18110–18117) gehören zum Kern; die Nummern liegen im Bereich dieses Pakets, das sonst keine Blöcke hat.</summary>
    public override IEnumerable<BlockDef> Blocks() => BlockRegistry.WheelBuildBlocks().Concat(BlockRegistry.ChandelierBlocks());

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(32, [.. ProtectionItems.ExtraNails])];

    public override IEnumerable<ushort> WholeStacks() => [.. ProtectionItems.Padlocks];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.ProtectionItemForm(id);

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id) => ProtectionItems.IsPadlock(id)
        ? "Am Amboss aus einem Barren. Geduckt mit Rechtsklick auf einen verstärkten Block: Dann öffnet ihn nur noch, wer darf."
        : ProtectionItems.NailMetalOf(id) is { } metal ? metal switch
        {
            Metal.Gold => "Am Amboss aus einem Barren. Verstärkt Blöcke, aber nur wenig.",
            Metal.Silver => "Am Amboss aus einem Barren. Verstärkt Blöcke.",
            _ => "Am Amboss aus einem Barren. Verstärkt Blöcke und hält zusammen, was aus Brettern gebaut wird.",
        } : null;

    public override bool Explains(ushort id) => ProtectionItems.IsPadlock(id) || ProtectionItems.NailMetalOf(id) is not null;

    public override string? Uses(ushort id) =>
        ProtectionItems.StrengthOf(id) is > 0 and var strength ? $"Mit Lot und Winkel verstärkt es einen Block: Er hält dann {strength} Schläge." : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:schutz", Lexicon.Life, "Verstärken, Schloss und Land",
            LexiconPart.Heading("Verstärken"),
            LexiconPart.Text("Mit Lot und Winkel in der Hand und Material im Gepäck verstärkt ein Rechtsklick den Block: Er braucht dann so viele Schläge mehr, wie das "
                + "Material stark ist, und jeder Schlag nimmt einen Punkt weg. Abbauen geht dabei etwas langsamer. Linksklick mit Lot und Winkel nimmt die Verstärkung "
                + "wieder ab; das Material ist verbaut, ein Schloss bekommst du zurück. Das dürfen nur du, wer freigegeben ist und deine Gruppe."),
            LexiconPart.Table("Material|Stärke", "Steinbrocken|50", "Gold (Nägel und Bänder)|25", "Silber (Nägel und Bänder)|100", "Kupfer|150", "Bronze|300",
                "Schwarzbronze|400", "Eisen|800", "Meteoreisen|1000", "Stahl|1200"),
            LexiconPart.Text("Ein Barren wirkt wie die Nägel und Bänder desselben Metalls und kostet viermal so viel; Gold und Silber wirken als Barren nicht. Nicht "
                + "verstärken lassen sich Pflanzen, Laub, Wasser, Schnee, Sand und Kies. Sprengungen nehmen zwei Punkte, Feuer fängt Verstärktes nicht."),
            LexiconPart.Recipes(ToolItems.PlumbAndSquare),
            LexiconPart.Heading("Vorhängeschloss"),
            LexiconPart.Text("Auf einen verstärkten Block, den du verstärkt hast: geduckt Rechtsklick mit dem Schloss. Türen, Truhen, Öfen, Fässer und alles andere "
                + "mit Inhalt öffnet dann nur noch, wer freigegeben ist. Aufbrechen kann man ihn weiterhin, Schlag für Schlag. Fällt die Stärke auf null, ist auch das "
                + "Schloss hin. Einen Schlüssel als Ding gibt es nicht: Wer öffnen darf, steht beim Server."),
            LexiconPart.Recipes([.. ProtectionItems.Padlocks]),
            LexiconPart.Heading("Maschinen, Türen und Fahrzeuge"),
            LexiconPart.List(
                "Trichter, Greifarme, Lagerleitungen, Elektroherde und Fertiger nehmen aus verschlossenen Behältern nur, wenn sie jemandem gehören, der öffnen darf: Verstärke sie oder stelle sie auf sein beanspruchtes Land.",
                "Aus beanspruchtem Land holt nur eine Maschine etwas, die selbst auf Land desselben Besitzers steht.",
                "Ein verschlossenes Tor stellen Türantrieb und Hebel nur für die, die öffnen dürfen.",
                "Karren, Boote, Loren und Tiere auf fremdem Land nutzt nur, wer dort benutzen darf; aufheben darf sie nur, wer dort bauen darf.",
                "Ein Bett, eine große Truhe oder eine Maschine aus mehreren Teilen zählt ganz: Ragt ein Teil auf fremdes Land, geht weder Setzen noch Abbauen."),
            LexiconPart.Heading("Freigeben"),
            LexiconPart.Table("Befehl|Wirkung",
                "/bre grant <Spieler> <Recht>|er darf deine Schlösser öffnen (use) oder deine Verstärkungen auch entfernen (all)",
                "/bre revoke <Spieler>|nimmt das zurück",
                "/bre grantgroup <Gruppe> <Recht>|dasselbe für eine Gruppe (Recht: use oder all)",
                "/bre group <Gruppe>|was du jetzt verstärkst, gehört auch der Gruppe; /bre group aus beendet das",
                "/bre list|wen du freigegeben hast"),
            LexiconPart.Heading("Land beanspruchen"),
            LexiconPart.Text("In beanspruchtem Land baut, gräbt und benutzt nur, wer darf; Verwalter dürfen überall. Gebiete sind Quader mit mindestens 5 Blöcken "
                + "je Seite, zusammen höchstens 3 Gebiete und 98304 Blöcke (drei Würfel mit 32 Blöcken Kante; der Server kann andere Grenzen setzen). "
                + "Mehrere Gebiete eines Anspruchs grenzen aneinander. Sprengungen, die hineinreichen, gehen nicht los, und von außen springt kein Brand hinein."),
            LexiconPart.List(
                "/land claim new, dann an einer Ecke /land claim start und an der anderen /land claim end. Gemeint ist der Block, in dem du stehst.",
                "/land claim grow up 10 (north, east, south, west, up, down) vergrößert die Auswahl, shrink verkleinert sie.",
                "/land claim add nimmt die Auswahl als Gebiet, /land claim save Name beansprucht es.",
                "/land claim load 1 öffnet den ersten Anspruch zum Ändern, /land free 1 confirm gibt ihn auf.",
                "/land list zeigt deine Ansprüche, /land info, wem das Land gehört, auf dem du stehst."),
            LexiconPart.Table("Befehl|Wirkung",
                "/land claim grant <Spieler> traverse|durchgehen: Türen und Tore",
                "/land claim grant <Spieler> use|benutzen: auch Truhen, Öfen und Schalter",
                "/land claim grant <Spieler> all|alles, auch bauen und abbauen",
                "/land claim revoke <Spieler>|nimmt das zurück",
                "/land claim grantgroup <Gruppe> all|Rechte für eine Gruppe (revokegroup nimmt sie)",
                "/land claim allowuseeveryone true|jeder darf benutzen (allowtraverseveryone: nur durchgehen)"),
            LexiconPart.See("guide:verwaltung", "guide:mehrspieler", "guide:schleifen"));

        yield return new LexiconPage("guide:verwaltung", Lexicon.Start, "Spieler verwalten",
            LexiconPart.Heading("Name und Schlüssel"),
            LexiconPart.Text("Dein Spiel hat einen geheimen Schlüssel (identity.key im Spielordner), der nie verschickt wird. Beim ersten Beitritt merkt sich der Server zu "
                + "deinem Namen das passende Gegenstück. Danach kommt unter diesem Namen nur herein, wer den Schlüssel hat. Gehst du auf einen anderen Rechner, nimm die "
                + "Datei mit, oder ein Verwalter gibt den Namen mit /name frei <Spieler> wieder frei."),
            LexiconPart.Heading("Rollen"),
            LexiconPart.Table("Rolle|Darf",
                "besucher|sich umsehen und schreiben, sonst nichts",
                "eingeschränkt|bauen und benutzen, aber kein Land beanspruchen",
                "spieler|das Übliche; neue Spieler sind das",
                "moderator|außerdem hinauswerfen, sperren und die Gästeliste führen",
                "admin|alles, auch in beanspruchtem Land"),
            LexiconPart.Text("Verwalter setzen Rollen mit /spieler <Name> rolle <Rolle>, /op <Name> und /deop <Name>."),
            LexiconPart.Heading("Hinauswerfen und sperren"),
            LexiconPart.Table("Befehl|Wirkung",
                "/kick <Spieler> [Grund]|wirft ihn hinaus; er darf wiederkommen",
                "/ban <Spieler> [Dauer] [Grund]|sperrt ihn, ohne Dauer für immer; Dauer etwa 30m, 12h, 7d oder 2w",
                "/unban <Spieler>|hebt die Sperre auf",
                "/banlist|wer gesperrt ist",
                "/whitelist on|herein kommt nur, wer auf der Gästeliste steht (off: jeder)",
                "/whitelist add <Spieler>|setzt ihn auf die Liste (remove nimmt ihn herunter)",
                "/pvp an|Spieler können einander mit Hand, Klinge, Pfeil, Speer, Schleuder, Schusswaffen und Sprengungen verletzen (/pvp aus: nicht; Bienen und Feuer treffen trotzdem)"),
            LexiconPart.Heading("Gruppen"),
            LexiconPart.Table("Befehl|Wirkung",
                "/gruppe create <Gruppe>|legt eine Gruppe an",
                "/gruppe invite <Gruppe> <Spieler>|lädt ein; er nimmt mit /gruppe annehmen <Gruppe> an",
                "/gruppe leave <Gruppe>|geht wieder",
                "/gruppe list|deine Gruppen und Einladungen (info <Gruppe>: wer dabei ist)",
                "/gruppe kick <Gruppe> <Spieler>|nimmt ihn heraus (op und deop machen Leiter)",
                "/gruppe disband <Gruppe>|löst sie auf",
                "/g <Gruppe> <Text>|schreibt nur der Gruppe; bist du in nur einer, reicht /g <Text>"),
            LexiconPart.See("guide:schutz", "guide:mehrspieler"));
    }

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        IdentityAskMsg.Number => IdentityAskMsg.Read(r),
        IdentityAnswerMsg.Number => IdentityAnswerMsg.Read(r),
        ProtectAskMsg.Number => ProtectAskMsg.Read(r),
        ProtectInfoMsg.Number => ProtectInfoMsg.Read(r),
        UnreinforceMsg.Number => UnreinforceMsg.Read(r),
        KickedMsg.Number => KickedMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.ProtectionReceive(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyProtection(msg);

    // ---------------- Server ----------------

    public override void PlayerJoined(GameServer server, int player) => server.ProtectionJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.ProtectionLeft(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveProtection();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadProtection(data);
}
