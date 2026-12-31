using System.Globalization;
using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Paket Protection: Rollen, Rausschmiss, Sperre, Gästeliste, Spieler gegen Spieler und Spielergruppen mit eigenem Chat (Vintage Story: /player … role,
// /kick, /ban, /whitelist, /group).
public sealed partial class GameServer
{
    private const string ProtectionHelp =
        "Schutz und Mehrspieler: /land, /bre, /gruppe, /g <Text>, /pm <Name> <Text>, /r <Text>, /geste <Name>, /marker; ab Moderator: /kick, /ban, /unban, /whitelist; Verwalter: /op, /deop, /spieler <Name> rolle <Rolle>, /pvp an|aus, /name frei <Spieler>";

    private static bool IsProtectionCommand(string cmd) => cmd is "land" or "bre" or "gbre" or "gruppe" or "group" or "g" or "gc" or "kick" or "ban" or "unban"
        or "banlist" or "sperrliste" or "whitelist" or "gästeliste" or "gaesteliste" or "op" or "deop" or "spieler" or "player" or "name" or "pvp";

    private PlayerRole SenderRole(PlayerSession? sender) => sender is null ? PlayerRole.Admin : RoleOfName(sender.Name);

    private string ProtectionCommand(PlayerSession? sender, string[] parts, string line)
    {
        string cmd = parts[0].ToLowerInvariant();
        var role = SenderRole(sender);
        switch (cmd)
        {
            case "land": return LandCommand(sender, role, parts);
            case "bre": return ReinforcementCommand(sender, parts);
            case "gbre": return ReinforcementCommand(sender, parts);
            case "gruppe" or "group": return GroupCommand(sender, parts);
            case "g" or "gc": return GroupChat(sender, parts);
        }
        if (cmd is "kick" or "ban" or "unban" or "banlist" or "sperrliste" or "whitelist" or "gästeliste" or "gaesteliste")
        {
            if (role < PlayerRole.Moderator) return "Dazu fehlen dir die Rechte.";
            return cmd switch
            {
                "kick" => KickCommand(sender, role, parts),
                "ban" => BanCommand(sender, role, parts),
                "unban" => UnbanCommand(parts),
                "banlist" or "sperrliste" => BanList(),
                _ => WhitelistCommand(parts, 1),
            };
        }
        if (cmd == "pvp") return PvpCommand(role, parts);
        if (role < PlayerRole.Admin) return "Dazu fehlen dir die Rechte.";
        switch (cmd)
        {
            case "op" or "deop":
                return parts.Length == 2 ? SetRole(parts[1], cmd == "op" ? PlayerRole.Admin : PlayerRole.Player) : $"So geht es: /{cmd} <Spieler>";
            case "name":
                if (parts.Length != 3 || parts[1].ToLowerInvariant() is not ("frei" or "release")) return "So geht es: /name frei <Spieler>";
                return _protection.Keys.Remove(Low(parts[2])) ? $"Der Name {parts[2]} ist wieder frei." : $"Der Name {parts[2]} ist nicht gebunden.";
            default: // spieler, player
                if (parts.Length >= 3 && parts[2].ToLowerInvariant() is "whitelist" or "gästeliste" or "gaesteliste")
                    return WhitelistCommand([parts[0], parts.Length > 3 && parts[3].ToLowerInvariant() is "off" or "aus" ? "remove" : "add", parts[1]], 1);
                if (parts.Length < 3 || parts[2].ToLowerInvariant() is not ("rolle" or "role")) return "So geht es: /spieler <Name> rolle <Rolle>";
                if (parts.Length == 3) return $"{parts[1]} hat die Rolle {RoleName(RoleOfName(parts[1]))}.";
                return ParseRole(parts[3]) is { } wanted ? SetRole(parts[1], wanted)
                    : "Rollen: besucher, eingeschränkt, spieler, moderator, admin.";
        }
    }

    private static PlayerRole? ParseRole(string word) => word.ToLowerInvariant() switch
    {
        "besucher" or "visitor" or "suvisitor" => PlayerRole.Visitor,
        "eingeschränkt" or "eingeschraenkt" or "limited" or "limitedsuplayer" => PlayerRole.Limited,
        "spieler" or "player" or "suplayer" => PlayerRole.Player,
        "moderator" or "mod" or "sumod" => PlayerRole.Moderator,
        "admin" or "verwalter" => PlayerRole.Admin,
        _ => null,
    };

    public static string RoleName(PlayerRole role) => role switch
    {
        PlayerRole.Visitor => "Besucher",
        PlayerRole.Limited => "eingeschränkter Spieler",
        PlayerRole.Player => "Spieler",
        PlayerRole.Moderator => "Moderator",
        _ => "Verwalter",
    };

    private string SetRole(string name, PlayerRole role)
    {
        if (!NamePattern.IsMatch(name)) return "Den Namen gibt es nicht.";
        if (_options.Admins.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase)) && role != PlayerRole.Admin)
            return $"{name} steht in den Einstellungen des Servers als Verwalter und bleibt es.";
        if (role == _options.DefaultRole) _protection.Roles.Remove(Low(name));
        else _protection.Roles[Low(name)] = role;
        if (FindPlayer(name) is { } online)
        {
            online.IsAdmin = role == PlayerRole.Admin;
            online.Conn.Send(new ChatMsg(ChatKind.Reply, $"Deine Rolle ist jetzt {RoleName(role)}."));
        }
        return $"{name} ist jetzt {RoleName(role)}.";
    }

    // ---------------- Rausschmiss und Sperre ----------------

    private void Kick(PlayerSession s, string reason)
    {
        s.Conn.Send(new KickedMsg(reason));
        RemovePlayer(s, reason);
    }

    private string KickCommand(PlayerSession? sender, PlayerRole role, string[] parts)
    {
        if (parts.Length < 2) return "So geht es: /kick <Spieler> [Grund]";
        if (FindPlayer(parts[1]) is not { } target) return $"{parts[1]} ist nicht da.";
        if (!Outranks(sender, role, target.Name)) return $"{target.Name} darfst du nicht hinauswerfen.";
        string name = target.Name;
        string why = ChatText.Clean(string.Join(' ', parts.Skip(2)));
        Kick(target, why.Length > 0 ? $"Du wurdest hinausgeworfen: {why}" : "Du wurdest hinausgeworfen.");
        Broadcast(ChatKind.System, $"{name} wurde hinausgeworfen.");
        return $"{name} wurde hinausgeworfen.";
    }

    /// <summary>Die Konsole darf alles; sonst niemanden mit gleicher oder höherer Rolle, außer man ist Verwalter.</summary>
    private bool Outranks(PlayerSession? sender, PlayerRole role, string name) =>
        !(sender is not null && name.Equals(sender.Name, StringComparison.OrdinalIgnoreCase))
        && !(_options.LocalPlayer?.Equals(name, StringComparison.OrdinalIgnoreCase) == true)
        && (sender is null || role == PlayerRole.Admin || RoleOfName(name) < role);

    /// <summary>„30m“, „12h“, „7d“, „2w“; null: keine Dauer.</summary>
    private static TimeSpan? ParseDuration(string word)
    {
        if (word.Length < 2 || !int.TryParse(word[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n <= 0 || n > 10000) return null;
        return char.ToLowerInvariant(word[^1]) switch
        {
            'm' => TimeSpan.FromMinutes(n),
            'h' => TimeSpan.FromHours(n),
            'd' or 't' => TimeSpan.FromDays(n),
            'w' => TimeSpan.FromDays(7 * n),
            _ => null,
        };
    }

    private string BanCommand(PlayerSession? sender, PlayerRole role, string[] parts)
    {
        if (parts.Length < 2 || !NamePattern.IsMatch(parts[1])) return "So geht es: /ban <Spieler> [30m|12h|7d|2w] [Grund]";
        string name = parts[1];
        if (!Outranks(sender, role, name) || RoleOfName(name) == PlayerRole.Admin) return $"{name} darfst du nicht sperren.";
        var online = FindPlayer(name);
        var span = parts.Length > 2 ? ParseDuration(parts[2]) : null;
        bool forever = parts.Length > 2 && parts[2].ToLowerInvariant() is "immer" or "forever";
        string why = ChatText.Clean(string.Join(' ', parts.Skip(span is not null || forever ? 3 : 2)));
        var ban = new BanEntry
        {
            Name = Low(name), Reason = why, By = sender?.Name ?? "Konsole", Until = span is { } t ? DateTime.UtcNow + t : null,
            Key = online is not null && _playerKeys.TryGetValue(online.Id, out var shown) ? shown : _protection.Keys.GetValueOrDefault(Low(name), ""),
        };
        _protection.Bans.RemoveAll(b => b.Name == ban.Name || !b.Active(DateTime.UtcNow));
        _protection.Bans.Add(ban);
        if (online is not null) Kick(online, BanText(ban));
        Broadcast(ChatKind.System, $"{name} wurde gesperrt.");
        return $"{name} wurde gesperrt.";
    }

    private static string BanText(BanEntry ban) => ban.Until is { } until
        ? $"Du bist bis {until.ToLocalTime():dd.MM.yyyy HH:mm} von diesem Server gesperrt. {ban.Reason}".TrimEnd()
        : $"Du bist von diesem Server gesperrt. {ban.Reason}".TrimEnd();

    private BanEntry? ActiveBan(string name, string? key)
    {
        string low = Low(name);
        var now = DateTime.UtcNow;
        return _protection.Bans.FirstOrDefault(b => b.Active(now) && (b.Name == low || key is not null && b.Key == key));
    }

    private string UnbanCommand(string[] parts)
    {
        if (parts.Length != 2) return "So geht es: /unban <Spieler>";
        return _protection.Bans.RemoveAll(b => b.Name == Low(parts[1])) > 0 ? $"{parts[1]} ist nicht mehr gesperrt." : $"{parts[1]} ist nicht gesperrt.";
    }

    private string BanList()
    {
        var active = _protection.Bans.Where(b => b.Active(DateTime.UtcNow)).Select(b => b.Name).ToList();
        return active.Count == 0 ? "Niemand ist gesperrt." : $"Gesperrt: {string.Join(", ", active)}";
    }

    /// <summary>Darf er herein? Null: ja, sonst warum nicht.</summary>
    private string? ProtectionRefusal(string name, string? key)
    {
        if (ActiveBan(name, key) is { } ban) return BanText(ban);
        bool listed = _protection.Whitelist.Contains(Low(name)) || RoleOfName(name) >= PlayerRole.Moderator
            || _options.LocalPlayer?.Equals(name, StringComparison.OrdinalIgnoreCase) == true;
        return _protection.WhitelistOn && !listed ? "Du stehst nicht auf der Gästeliste dieses Servers." : null;
    }

    private string WhitelistCommand(string[] parts, int at)
    {
        string what = parts.Length > at ? parts[at].ToLowerInvariant() : "";
        switch (what)
        {
            case "an" or "on":
                _protection.WhitelistOn = true;
                return "Die Gästeliste gilt: Herein kommt nur, wer darauf steht.";
            case "aus" or "off":
                _protection.WhitelistOn = false;
                return "Die Gästeliste gilt nicht mehr.";
            case "add" or "dazu" when parts.Length > at + 1:
                _protection.Whitelist.Add(Low(parts[at + 1]));
                return $"{parts[at + 1]} steht auf der Gästeliste.";
            case "remove" or "weg" when parts.Length > at + 1:
                return _protection.Whitelist.Remove(Low(parts[at + 1])) ? $"{parts[at + 1]} steht nicht mehr auf der Gästeliste." : $"{parts[at + 1]} stand nicht auf der Gästeliste.";
            case "" or "liste" or "list":
                return $"Gästeliste {(_protection.WhitelistOn ? "an" : "aus")}: {(_protection.Whitelist.Count == 0 ? "leer" : string.Join(", ", _protection.Whitelist.Order()))}";
            default:
                return "So geht es: /whitelist an|aus|add <Spieler>|remove <Spieler>|list";
        }
    }

    // ---------------- Spieler gegen Spieler ----------------

    private bool PvpOn => _protection.Pvp ?? _options.Pvp;

    private string PvpCommand(PlayerRole role, string[] parts)
    {
        if (parts.Length < 2) return PvpOn ? "Spieler können einander verletzen." : "Spieler können einander nicht verletzen.";
        if (role < PlayerRole.Admin) return "Dazu fehlen dir die Rechte.";
        if (parts[1].ToLowerInvariant() is not ("an" or "on" or "aus" or "off")) return "So geht es: /pvp an|aus";
        _protection.Pvp = parts[1].ToLowerInvariant() is "an" or "on";
        Broadcast(ChatKind.System, PvpOn ? "Spieler können einander jetzt verletzen." : "Spieler können einander jetzt nicht mehr verletzen.");
        return "";
    }

    // ---------------- Gruppen ----------------

    /// <summary>Wer gerade für eine Gruppe verstärkt („/bre gruppe“).</summary>
    private readonly Dictionary<string, string> _groupFor = new(StringComparer.Ordinal);

    private PlayerGroup? FindGroup(string name) => _protection.Groups.FirstOrDefault(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void TellGroup(PlayerGroup group, ChatKind kind, string text)
    {
        foreach (var p in _players.Values)
            if (group.Has(Low(p.Name)))
                p.Conn.Send(new ChatMsg(kind, text));
    }

    private string GroupCommand(PlayerSession? sender, string[] parts)
    {
        if (sender is null) return "Nur im Spiel.";
        string me = Low(sender.Name);
        string what = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
        string arg = parts.Length > 2 ? parts[2] : "";
        const string usage = "So geht es: /gruppe create|invite|annehmen|leave|list|info|rename|kick|op|deop|disband <Gruppe> [Spieler]";
        if (what is "list" or "liste")
        {
            var mine = _protection.Groups.Where(g => g.Has(me)).Select(g => g.Name).ToList();
            var invited = _protection.Groups.Where(g => g.Invited.Contains(me)).Select(g => g.Name).ToList();
            return (mine.Count == 0 ? "Du bist in keiner Gruppe." : $"Deine Gruppen: {string.Join(", ", mine)}")
                + (invited.Count > 0 ? $" Eingeladen in: {string.Join(", ", invited)}" : "");
        }
        if (arg.Length == 0) return usage;
        if (what is "create" or "neu")
        {
            if (!NamePattern.IsMatch(arg)) return "Gruppenname: 1 bis 16 Zeichen, nur Buchstaben, Ziffern, _ und -";
            if (FindGroup(arg) is not null) return "Die Gruppe gibt es schon.";
            if (_protection.Groups.Count(g => g.Owner == me) >= 10) return "Mehr als 10 Gruppen legt niemand an.";
            _protection.Groups.Add(new PlayerGroup { Name = arg, Owner = me });
            return $"Gruppe {arg} angelegt. Schreiben mit /g {arg} <Text>.";
        }
        if (FindGroup(arg) is not { } group) return $"Die Gruppe {arg} gibt es nicht.";
        if (what is "acceptinvite" or "annehmen")
        {
            if (!group.Invited.Remove(me)) return "Du bist dort nicht eingeladen.";
            group.Members.Add(me);
            TellGroup(group, ChatKind.System, $"{sender.Name} ist jetzt in der Gruppe {group.Name}.");
            return "";
        }
        if (!group.Has(me)) return "Du bist nicht in dieser Gruppe.";
        string other = parts.Length > 3 ? Low(parts[3]) : "";
        switch (what)
        {
            case "info":
                return $"Gruppe {group.Name}: {string.Join(", ", new[] { group.Owner }.Concat(group.Members.Order()))}";
            case "leave" or "verlassen":
                if (group.Owner == me) return "Der Besitzer verlässt seine Gruppe nicht; er kann sie mit /gruppe disband auflösen.";
                group.Members.Remove(me);
                group.Ops.Remove(me);
                return $"Du hast die Gruppe {group.Name} verlassen.";
            case "invite" or "einladen":
                if (!group.Leads(me)) return "Das dürfen nur Leiter der Gruppe.";
                if (!NamePattern.IsMatch(other)) return usage;
                if (group.Has(other)) return $"{parts[3]} ist schon dabei.";
                if (group.Invited.Count >= 100) return "Die Gruppe hat schon 100 offene Einladungen.";
                group.Invited.Add(other);
                FindPlayer(other)?.Conn.Send(new ChatMsg(ChatKind.System, $"{sender.Name} lädt dich in die Gruppe {group.Name} ein: /gruppe annehmen {group.Name}"));
                return $"{parts[3]} ist eingeladen.";
            case "kick":
                if (!group.Leads(me)) return "Das dürfen nur Leiter der Gruppe.";
                if (other == group.Owner || group.Ops.Contains(other) && group.Owner != me) return "Das darfst du nicht.";
                if (!group.Members.Remove(other) && !group.Invited.Remove(other)) return "Der ist nicht in der Gruppe.";
                group.Ops.Remove(other);
                return $"{parts[3]} ist nicht mehr in der Gruppe {group.Name}.";
            case "op" or "deop":
                if (group.Owner != me) return "Das darf nur der Besitzer der Gruppe.";
                if (!group.Members.Contains(other)) return "Der ist nicht in der Gruppe.";
                if (what == "op") group.Ops.Add(other);
                else group.Ops.Remove(other);
                return what == "op" ? $"{parts[3]} leitet die Gruppe {group.Name} mit." : $"{parts[3]} leitet die Gruppe {group.Name} nicht mehr.";
            case "rename" or "umbenennen":
                if (group.Owner != me) return "Das darf nur der Besitzer der Gruppe.";
                if (parts.Length < 4 || !NamePattern.IsMatch(parts[3]) || FindGroup(parts[3]) is not null) return "So geht es: /gruppe rename <Gruppe> <neuer Name>";
                RenameGroup(group, parts[3]);
                return $"Die Gruppe heißt jetzt {parts[3]}.";
            case "disband" or "auflösen" or "aufloesen":
                if (group.Owner != me) return "Das darf nur der Besitzer der Gruppe.";
                TellGroup(group, ChatKind.System, $"Die Gruppe {group.Name} ist aufgelöst.");
                _protection.Groups.Remove(group);
                RenameGroup(group, null);
                return "";
            default:
                return usage;
        }
    }

    /// <summary>Rechte, die an der Gruppe hängen, ziehen mit um; null: fallen weg.</summary>
    private void RenameGroup(PlayerGroup group, string? name)
    {
        string old = group.Name;
        foreach (var claim in _protection.Claims)
            if (claim.Groups.Remove(old, out var right) && name is not null) claim.Groups[name] = right;
        foreach (var grants in _protection.Grants.Values)
            if (grants.Groups.Remove(old, out var right) && name is not null) grants.Groups[name] = right;
        foreach (var r in _protection.Reinforced.Values)
            if (r.Group.Equals(old, StringComparison.OrdinalIgnoreCase)) r.Group = name ?? "";
        if (name is not null) group.Name = name;
    }

    private string GroupChat(PlayerSession? sender, string[] parts)
    {
        if (sender is null) return "Nur im Spiel.";
        string me = Low(sender.Name);
        var mine = _protection.Groups.Where(g => g.Has(me)).ToList();
        // /g <Gruppe> <Text>, mit nur einer Gruppe auch /g <Text>
        PlayerGroup? group = parts.Length > 2 ? mine.FirstOrDefault(g => g.Name.Equals(parts[1], StringComparison.OrdinalIgnoreCase)) : null;
        int from = 2;
        if (group is null && mine.Count == 1) (group, from) = (mine[0], 1);
        string text = ChatText.Clean(string.Join(' ', parts.Skip(from)));
        if (group is null) return mine.Count == 0 ? "Du bist in keiner Gruppe." : "So geht es: /g <Gruppe> <Text>";
        if (text.Length == 0) return "";
        Write($"[{group.Name}] <{sender.Name}> {text}");
        TellGroup(group, ChatKind.Player, $"[{group.Name}] <{sender.Name}> {text}");
        return "";
    }
}
