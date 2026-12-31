using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Einstellungen des eigenen Servers (serverconfig.json): wer hereindarf, wo die Welt liegt und alle Regeln der Welt. Die Datei erklärt sich selbst, jede
/// Zeile hat einen Satz darüber. Was nicht stimmt, wird gemeldet und durch die Vorgabe ersetzt; ist sie gar nicht zu lesen, sagt <see cref="Broken"/>, wo.
/// </summary>
public sealed class ServerConfig
{
    public const string FileName = "serverconfig.json";

    public string WorldName { get; set; } = "Welt";
    public string WorldFolder { get; set; } = "worlds/Welt";
    public long? Seed { get; set; }
    public int Port { get; set; } = Protocol.DefaultPort;
    public string BindAddress { get; set; } = "0.0.0.0";
    public int MaxPlayers { get; set; } = 16;
    public string Password { get; set; } = "";
    public bool AnswerQueries { get; set; } = true;
    public bool FindInHomeNetwork { get; set; } = true;
    public int ViewDistance { get; set; } = 12;
    public int AutosaveSeconds { get; set; } = 60;

    /// <summary>So viele Sicherungen der Welt bleiben, und so oft (Minuten) kommt eine dazu; 0 Minuten: nur beim Start.</summary>
    public int Backups { get; set; } = WorldBackups.DefaultCount;

    public int BackupMinutes { get; set; } = (int)WorldBackups.DefaultInterval.TotalMinutes;

    public List<string> Admins { get; set; } = [];
    public PlayerRole DefaultRole { get; set; } = PlayerRole.Player;
    public int ClaimAllowance { get; set; } = 3 * 32 * 32 * 32;
    public int ClaimMaxAreas { get; set; } = 3;
    public bool Pvp { get; set; } = true;

    /// <summary>Die Vorlage einer neuen Welt; danach zählt sie nicht mehr.</summary>
    public WorldPreset Preset { get; set; } = WorldPresets.All[0];

    /// <summary>Ausdrücklich gewählte Stufen. Was nicht darin steht, kommt aus der Vorlage oder bleibt, wie es in der Welt ist.</summary>
    public Dictionary<WorldRule, RuleChoice> Rules { get; } = [];

    /// <summary>Was in der Datei nicht stimmte, je ein Satz.</summary>
    public List<string> Problems { get; } = [];

    /// <summary>Stimmt bei den Regeln etwas nicht? Dann soll keine neue Welt entstehen: Vieles an ihr ließe sich nicht mehr ändern.</summary>
    public bool RulesDoubtful { get; private set; }

    /// <summary>Warum die Datei gar nicht zu lesen ist; null: Sie ist lesbar.</summary>
    public string? Broken { get; private set; }

    /// <summary>Fehlt der Teil mit den Regeln? So sieht eine Datei von früher aus.</summary>
    public bool IsOld { get; private set; }

    /// <summary>Die Einstellungen einer neuen Welt: die Vorlage und darüber, was einzeln gewählt ist.</summary>
    public WorldSettings NewWorld()
    {
        var settings = Preset.Create();
        foreach (var (rule, choice) in Rules) rule.Set(settings, choice.Value);
        return settings;
    }

    // ---------------- Lesen ----------------

    public static ServerConfig Read(string text)
    {
        var config = new ServerConfig();
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 8 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) config.Broken = "Die Datei muss mit einer geschweiften Klammer anfangen und enden.";
            else config.Take(doc.RootElement);
        }
        catch (JsonException e)
        {
            config.Broken = $"Zeile {(e.LineNumber ?? 0) + 1} ist nicht zu lesen. Meist fehlt dort oder in der Zeile davor ein Komma oder ein Anführungszeichen.";
        }
        return config;
    }

    private void Take(JsonElement root)
    {
        IsOld = !root.EnumerateObject().Any(p => p.Name.Equals("Rules", StringComparison.OrdinalIgnoreCase));
        foreach (var p in root.EnumerateObject())
        {
            var v = p.Value;
            switch (p.Name.ToLowerInvariant())
            {
                case "worldname": WorldName = Text(p, WorldName, 64, empty: false); break;
                case "worldfolder": WorldFolder = Folder(p); break;
                case "seed":
                    if (v.ValueKind == JsonValueKind.Null || v.ValueKind == JsonValueKind.String && v.GetString()!.Trim().Length == 0) Seed = null;
                    else if (AsNumber(v) is { } seed && seed == System.Math.Floor(seed) && System.Math.Abs(seed) < 9e18m) Seed = (long)seed;
                    else Wrong(p.Name, Shown(v), "eine ganze Zahl oder null für eine zufällige Welt", "zufällig");
                    break;
                case "port": Port = Number(p, Port, 1, 65535); break;
                case "bindaddress":
                    if (v.ValueKind == JsonValueKind.String && IPAddress.TryParse(v.GetString(), out _)) BindAddress = v.GetString()!;
                    else Wrong(p.Name, Shown(v), "eine Adresse wie 0.0.0.0 (alle Netze) oder 127.0.0.1 (nur dieser Rechner)", BindAddress);
                    break;
                case "maxplayers": MaxPlayers = Number(p, MaxPlayers, 1, 1000); break;
                case "password":
                    if (v.ValueKind is JsonValueKind.String or JsonValueKind.Number) Password = v.ValueKind == JsonValueKind.String ? v.GetString()! : v.GetRawText();
                    else if (v.ValueKind != JsonValueKind.Null) { Problems.Add("Password muss in Anführungszeichen stehen."); Broken = "Das Passwort ist nicht zu lesen. Ohne ein gültiges Passwort startet der Server nicht."; }
                    break;
                case "answerqueries": AnswerQueries = Flag(p, AnswerQueries); break;
                case "findinhomenetwork": FindInHomeNetwork = Flag(p, FindInHomeNetwork); break;
                case "viewdistance": ViewDistance = Number(p, ViewDistance, 2, 64); break;
                case "autosaveseconds": AutosaveSeconds = Number(p, AutosaveSeconds, 10, 86_400); break;
                case "backups": Backups = Number(p, Backups, WorldBackups.MinCount, WorldBackups.MaxCount); break;
                case "backupminutes": BackupMinutes = Number(p, BackupMinutes, 0, 100_000); break;
                case "admins":
                    if (v.ValueKind == JsonValueKind.Array && v.EnumerateArray().All(a => a.ValueKind == JsonValueKind.String)) Admins = [.. v.EnumerateArray().Select(a => a.GetString()!.Trim()).Where(a => a.Length > 0)];
                    else Wrong(p.Name, Shown(v), "eine Liste wie [\"Anna\", \"Bernd\"]", "niemand");
                    break;
                case "defaultrole":
                    if (v.ValueKind == JsonValueKind.String && Enum.GetNames<PlayerRole>().FirstOrDefault(n => n.Equals(v.GetString()!.Trim(), StringComparison.OrdinalIgnoreCase)) is { } role) DefaultRole = Enum.Parse<PlayerRole>(role);
                    else Wrong(p.Name, Shown(v), "visitor, limited, player, moderator oder admin", "player");
                    break;
                case "claimallowance": ClaimAllowance = Number(p, ClaimAllowance, 0, int.MaxValue); break;
                case "claimmaxareas": ClaimMaxAreas = Number(p, ClaimMaxAreas, 0, 10_000); break;
                case "pvp": Pvp = Flag(p, Pvp); break;
                case "preset":
                    string wish = v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
                    if (FindPreset(wish) is { } preset) Preset = preset;
                    else if (wish.Length > 0 || v.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                    {
                        RulesDoubtful = true;
                        Wrong(p.Name, Shown(v), string.Join(", ", WorldPresets.All.Select(w => Lang.Say(w.Key))), Lang.Say(Preset.Key));
                    }
                    break;
                case "rules": TakeRules(v); break;
                default: Problems.Add($"„{Cut(p.Name)}“ kennt der Server nicht. Vertippt?"); break;
            }
        }
    }

    private static WorldPreset? FindPreset(string wish) => WorldPresets.All.FirstOrDefault(w =>
        new[] { w.Key, w.Name, Phrasebook.English.Say(w.Key), Phrasebook.English.Say(w.Name) }.Any(n => n.Equals(wish, StringComparison.OrdinalIgnoreCase)));

    private void TakeRules(JsonElement rules)
    {
        if (rules.ValueKind != JsonValueKind.Object)
        {
            RulesDoubtful = true;
            Problems.Add("„Rules“ muss mit einer geschweiften Klammer anfangen und enden. Es gilt die Vorlage.");
            return;
        }
        bool monsters = false; // steht die Stärke der Monster eigens in der Datei?
        foreach (var p in rules.EnumerateObject())
        {
            if (WorldRules.Find(p.Name.Trim()) is not { } rule)
            {
                RulesDoubtful = true;
                Problems.Add($"Die Regel „{Cut(p.Name)}“ gibt es nicht. Vertippt?");
                continue;
            }
            monsters |= rule == WorldRules.Find("monsterstaerke");
            string wish = p.Value.ValueKind switch
            {
                JsonValueKind.String => p.Value.GetString()!.Trim(),
                JsonValueKind.Number => p.Value.GetRawText(),
                JsonValueKind.True => "an",
                JsonValueKind.False => "aus",
                JsonValueKind.Null => "",
                _ => "?",
            };
            if (wish.Length == 0) continue; // leer: wie in der Vorlage
            if (rule.Match(wish) is { } choice) Rules[rule] = choice;
            else
            {
                RulesDoubtful = true;
                Problems.Add($"„{Cut(wish)}“ geht bei „{rule.Name}“ nicht. Zur Wahl: {string.Join(" · ", rule.Choices.Select(c => c.Text))}");
            }
        }
        // Früher galt eine Stärke für beide: In einer Datei von damals ist auch die der Monster gemeint
        var (animals, wild) = (WorldRules.Find("staerke")!, WorldRules.Find("monsterstaerke")!);
        if (!monsters && Rules.TryGetValue(animals, out var both) && wild.Choices.FirstOrDefault(c => c.Value.Equals(both.Value)) is { } same) Rules[wild] = same;
    }

    private void Wrong(string key, string value, string wanted, string now) => Problems.Add($"{key}: „{Cut(value)}“ geht nicht, erwartet ist {wanted}. Es gilt: {now}");

    private static string Cut(string text) => text.Length <= 60 ? text : text[..60] + "...";

    private static string Shown(JsonElement v) => v.ValueKind == JsonValueKind.String ? v.GetString()! : v.GetRawText();

    private static decimal? AsNumber(JsonElement v) => v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out decimal d) ? d
        : v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out d) ? d : null;

    private int Number(JsonProperty p, int now, int least, int most)
    {
        if (AsNumber(p.Value) is { } n && n == System.Math.Floor(n) && n >= least && n <= most) return (int)n;
        Wrong(p.Name, Shown(p.Value), $"eine ganze Zahl von {least} bis {most}", now.ToString(CultureInfo.InvariantCulture));
        return now;
    }

    private bool Flag(JsonProperty p, bool now)
    {
        if (p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False) return p.Value.GetBoolean();
        Wrong(p.Name, Shown(p.Value), "true oder false", now ? "true" : "false");
        return now;
    }

    private string Text(JsonProperty p, string now, int most, bool empty)
    {
        if (p.Value.ValueKind == JsonValueKind.String && ChatText.Clean(p.Value.GetString()!) is var text && text.Length <= most && (empty || text.Length > 0)) return text;
        Wrong(p.Name, Shown(p.Value), $"ein Text mit 1 bis {most} Zeichen", now);
        return now;
    }

    private string Folder(JsonProperty p)
    {
        if (p.Value.ValueKind == JsonValueKind.String && p.Value.GetString()!.Trim() is { Length: > 0 and <= 200 } folder && folder.IndexOfAny([.. Path.GetInvalidPathChars(), '*', '?', '"', '<', '>', '|']) < 0) return folder;
        Wrong(p.Name, Shown(p.Value), "ein Ordner wie worlds/Welt", WorldFolder);
        return WorldFolder;
    }

    // ---------------- Schreiben ----------------

    /// <summary>Die ganze Datei mit Erklärungen in der Sprache des Rechners.</summary>
    public string Write()
    {
        var text = new StringBuilder("{\n");
        void Note(string line) => text.Append("  // ").Append(Lang.Say(line)).Append('\n');
        void Line(string key, string value) => text.Append("  ").Append(Quote(key)).Append(": ").Append(value).Append(",\n\n");
        string Yes(bool on) => on ? "true" : "false";
        string Count(long n) => n.ToString(CultureInfo.InvariantCulture);

        Note("Einstellungen des Servers. Zeilen mit // sind Erklärungen. Nach dem Ändern speichern und den Server neu starten.");
        text.Append('\n');
        Note("So heißt die Welt, auch in der Serverliste.");
        Line("WorldName", Quote(WorldName));
        Note("Ordner der Welt, von diesem Ordner aus.");
        Line("WorldFolder", Quote(WorldFolder));
        Note("Startzahl einer neuen Welt, null für eine zufällige.");
        Line("Seed", Seed is { } seed ? Count(seed) : "null");
        Note("Passwort zum Beitreten, leer für keins. Es steht nur hier im Klartext, über das Netz geht es nie.");
        Line("Password", Quote(Password));
        Note("So viele Spieler passen zugleich hinein.");
        Line("MaxPlayers", Count(MaxPlayers));
        Note("Spieler, die alles dürfen, etwa [\"Anna\", \"Bernd\"].");
        Line("Admins", "[" + string.Join(", ", Admins.Select(Quote)) + "]");
        Note("Rolle neuer Spieler: visitor (nur ansehen), limited (nichts bauen), player, moderator oder admin.");
        Line("DefaultRole", Quote(DefaultRole.ToString().ToLowerInvariant()));
        Note("Können Spieler einander verletzen?");
        Line("Pvp", Yes(Pvp));
        Note("So viele Blöcke Land darf jeder für sich beanspruchen, und in so vielen Gebieten.");
        text.Append("  \"ClaimAllowance\": ").Append(Count(ClaimAllowance)).Append(",\n");
        Line("ClaimMaxAreas", Count(ClaimMaxAreas));
        Note("Anschluss (TCP) und Adresse, auf der der Server hört: 0.0.0.0 für alle Netze, 127.0.0.1 nur für diesen Rechner.");
        text.Append("  \"Port\": ").Append(Count(Port)).Append(",\n");
        Line("BindAddress", Quote(BindAddress));
        Note("Darf die Serverliste nach Name, Spielerzahl, Version und Passwort (ja oder nein) fragen, bevor jemand beitritt?");
        Line("AnswerQueries", Yes(AnswerQueries));
        Note($"Finden Spiele im selben Heimnetz den Server von selbst (UDP {LanSearch.Port})?");
        Line("FindInHomeNetwork", Yes(FindInHomeNetwork));
        Note("So weit darf ein Spieler höchstens sehen (Chunks zu 32 Blöcken), und so oft wird gespeichert (Sekunden).");
        text.Append("  \"ViewDistance\": ").Append(Count(ViewDistance)).Append(",\n");
        Line("AutosaveSeconds", Count(AutosaveSeconds));
        Note("So viele Sicherungen der Welt bleiben, und so oft (Minuten) kommt eine dazu. 0 Minuten: nur beim Start des Servers.");
        text.Append("  \"Backups\": ").Append(Count(Backups)).Append(",\n");
        Line("BackupMinutes", Count(BackupMinutes));

        text.Append("  // ---------------- ").Append(Lang.Say("Regeln der Welt")).Append(" ----------------\n\n");
        Note("Vorlage einer neuen Welt. Sie gilt für alles, was unten leer bleibt.");
        foreach (var preset in WorldPresets.All) text.Append("  //   ").Append(Lang.Say(preset.Key)).Append(": ").Append(Lang.Say(preset.Hint)).Append('\n');
        Line("Preset", Quote(Lang.Say(Preset.Key)));
        Note("Leer (\"\") heißt: wie in der Vorlage. Gibt es die Welt schon, bleibt es, wie es in ihr steht.");
        Note("Was mit „nur neu“ beginnt, steht fest, sobald es die Welt gibt. Alles andere gilt ab dem nächsten Start und geht auch im Spiel mit /regel.");
        text.Append("  \"Rules\": {\n");
        var last = (RuleGroup?)null;
        for (int i = 0; i < WorldRules.All.Length; i++)
        {
            var rule = WorldRules.All[i];
            if (rule.Group != last) text.Append(i == 0 ? "" : "\n").Append("    // ---- ").Append(Lang.Say(RuleGroups.NameOf(rule.Group))).Append(" ----\n\n");
            last = rule.Group;
            text.Append("    // ").Append(rule.Live ? "" : Lang.Say("nur neu") + ": ").Append(Lang.Say(rule.Name)).Append(". ").Append(Lang.Say(rule.Hint)).Append('\n');
            text.Append("    //   ").Append(string.Join(" | ", rule.Choices.Select(c => Lang.Say(c.Text)))).Append("  (").Append(Lang.Say("Vorgabe")).Append(": ").Append(Lang.Say(rule.Default.Text)).Append(")\n");
            string value = Rules.TryGetValue(rule, out var chosen) ? Lang.Say(chosen.Text) : "";
            text.Append("    ").Append(Quote(Lang.Say(rule.Key))).Append(": ").Append(Quote(value)).Append(i + 1 < WorldRules.All.Length ? ",\n" : "\n");
        }
        return text.Append("  }\n}\n").ToString().Replace("\n", Environment.NewLine);
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Quote(string text) => JsonSerializer.Serialize(text, Plain);
}

public sealed partial class GameServer
{
    /// <summary>
    /// Stellt eine bestehende Welt auf die Regeln der Serverdatei um, soweit das im laufenden Spiel geht (wie /regel). Zurück kommt, was sich geändert hat
    /// oder nicht mehr ändern lässt, je ein Satz.
    /// </summary>
    public IReadOnlyList<string> UseRules(IReadOnlyDictionary<WorldRule, RuleChoice> wanted)
    {
        var said = new List<string>();
        RunOnTick(() =>
        {
            foreach (var rule in WorldRules.All)
            {
                if (!wanted.TryGetValue(rule, out var choice) || rule.Chosen(_info.Settings) is var now && now == choice) continue;
                if (!rule.Live)
                {
                    said.Add($"„{rule.Name}“ steht fest, seit es die Welt gibt. Es bleibt bei: {now.Text}");
                    continue;
                }
                ChangeRule(rule.Key, choice.Value);
                said.Add($"{rule.Name}: {choice.Text}.");
            }
        });
        return said;
    }

    /// <summary>Die Regeln, die gerade gelten (eine Abschrift).</summary>
    public WorldSettings RulesNow()
    {
        WorldSettings now = new();
        RunOnTick(() => now = _info.Settings with { });
        return now;
    }
}
