using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

// Paket Protection: Land beanspruchen (/land) und verstärkte Blöcke freigeben (/bre), Befehle wie in Vintage Story.
public sealed partial class GameServer
{
    /// <summary>Ein Gebiet ist in jeder Richtung mindestens so groß (Vintage Story).</summary>
    public const int ClaimMinSize = 5;

    private sealed class ClaimDraft
    {
        public Claim? Editing;
        public List<ClaimArea> Areas = [];
        public BlockPos? Start, End;
    }

    private readonly Dictionary<string, ClaimDraft> _drafts = new(StringComparer.Ordinal);

    private List<Claim> ClaimsOf(string name) => _protection.Claims.Where(c => c.Owner == Low(name)).ToList();

    private static ClaimRight? ParseRight(string word) => word.ToLowerInvariant() switch
    {
        "traverse" or "durchgang" or "durchgehen" => ClaimRight.Traverse,
        "use" or "benutzen" => ClaimRight.Use,
        "all" or "build" or "alles" or "bauen" => ClaimRight.All,
        _ => null,
    };

    private static string RightName(ClaimRight right) => right switch
    {
        ClaimRight.Traverse => "durchgehen",
        ClaimRight.Use => "benutzen",
        ClaimRight.All => "alles",
        _ => "nichts",
    };

    private const string LandHelp = "Land beanspruchen: /land claim new, start, end, grow <Richtung> [Blöcke], shrink, add, save [Name], load <Nr>, cancel; "
        + "/land claim grant <Spieler> traverse|use|all, revoke <Spieler>, grantgroup <Gruppe> <Recht>, allowuseeveryone true|false; /land list, /land info, /land free <Nr> confirm";

    private string LandCommand(PlayerSession? sender, PlayerRole role, string[] parts)
    {
        string what = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
        if (what is "adminfree" or "adminfreehere")
        {
            if (role < PlayerRole.Admin) return "Dazu fehlen dir die Rechte.";
            if (what == "adminfree")
                return parts.Length > 2 && _protection.Claims.RemoveAll(c => c.Owner == Low(parts[2])) is > 0 and var n ? $"{n} Ansprüche von {parts[2]} aufgehoben." : "Nichts aufzuheben.";
            if (sender is null) return "Nur im Spiel.";
            var here = sender.Position.ToBlockPos();
            return _protection.Claims.RemoveAll(c => c.Contains(here)) > 0 ? "Der Anspruch hier ist aufgehoben." : "Dieses Land hat niemand beansprucht.";
        }
        if (sender is null) return "Nur im Spiel.";
        string me = Low(sender.Name);
        var pos = sender.Position.ToBlockPos();
        switch (what)
        {
            case "info":
            {
                if (_protection.Claims.FirstOrDefault(c => c.Contains(pos)) is not { } claim) return "Dieses Land hat niemand beansprucht.";
                return $"Dieses Land gehört {claim.OwnerName}{(claim.Name.Length > 0 ? $" („{claim.Name}“)" : "")}. Du darfst: {RightName(sender.IsAdmin ? ClaimRight.All : claim.RightOf(me, g => InGroup(me, g)))}.";
            }
            case "list" or "liste":
            {
                var mine = ClaimsOf(me);
                if (mine.Count == 0) return "Du hast kein Land beansprucht.";
                return string.Join(" · ", mine.Select((c, i) => $"{i + 1}: {(c.Name.Length > 0 ? c.Name + " " : "")}bei {c.Areas[0].X0} {c.Areas[0].Y0} {c.Areas[0].Z0}, {c.Areas.Count} Gebiete, {c.Volume} Blöcke"));
            }
            case "free" or "frei":
            {
                var mine = ClaimsOf(me);
                if (parts.Length < 3 || !int.TryParse(parts[2], out int n) || n < 1 || n > mine.Count) return "So geht es: /land free <Nr> confirm (Nummern zeigt /land list)";
                if (parts.Length < 4 || parts[3].ToLowerInvariant() is not ("confirm" or "bestätigen" or "bestaetigen"))
                    return $"Wirklich aufgeben? /land free {n} confirm";
                _protection.Claims.Remove(mine[n - 1]);
                if (_drafts.TryGetValue(me, out var open) && open.Editing == mine[n - 1]) _drafts.Remove(me);
                return "Der Anspruch ist aufgehoben.";
            }
            case "claim" or "anspruch":
                return ClaimCommand(sender, role, parts, me, pos);
            default:
                return LandHelp;
        }
    }

    private string ClaimCommand(PlayerSession sender, PlayerRole role, string[] parts, string me, BlockPos pos)
    {
        string what = parts.Length > 2 ? parts[2].ToLowerInvariant() : "";
        if (what.Length == 0) return LandHelp;
        if (role < PlayerRole.Player) return "Mit deiner Rolle kannst du kein Land beanspruchen.";
        if (what is "grant" or "erlauben" or "revoke" or "entziehen" or "grantgroup" or "revokegroup" or "allowuseeveryone" or "allowtraverseveryone")
            return ClaimRights(me, pos, what, parts);
        if (!_info.Settings.AllowLandClaiming) return "Land beanspruchen ist in dieser Welt abgeschaltet.";
        if (what is "new" or "neu")
        {
            _drafts[me] = new ClaimDraft();
            return "Neuer Anspruch: /land claim start an eine Ecke, /land claim end an die andere, dann add und save.";
        }
        if (what is "load" or "laden")
        {
            var mine = ClaimsOf(me);
            if (parts.Length < 4 || !int.TryParse(parts[3], out int n) || n < 1 || n > mine.Count) return "So geht es: /land claim load <Nr>";
            _drafts[me] = new ClaimDraft { Editing = mine[n - 1], Areas = [.. mine[n - 1].Areas] };
            return "Geladen. Gebiete dazu mit start, end und add, dann save.";
        }
        if (!_drafts.TryGetValue(me, out var draft)) return "Erst /land claim new oder load.";
        switch (what)
        {
            case "cancel" or "abbrechen":
                _drafts.Remove(me);
                return "Abgebrochen.";
            case "start":
                draft.Start = pos;
                return SelectionText(draft);
            case "end" or "ende":
                draft.End = pos;
                return SelectionText(draft);
            case "grow" or "wachsen" or "shrink" or "schrumpfen" or "gn" or "ge" or "gs" or "gw" or "gu" or "gd":
                return GrowSelection(draft, what, parts);
            case "add" or "hinzu":
            {
                if (draft.Start is not { } a || draft.End is not { } b) return "Erst mit start und end zwei Ecken wählen.";
                var area = ClaimArea.Between(a, b);
                if (area.Width < ClaimMinSize || area.Height < ClaimMinSize || area.Depth < ClaimMinSize)
                    return $"Zu klein: Jede Seite braucht mindestens {ClaimMinSize} Blöcke ({area.Width} × {area.Height} × {area.Depth}).";
                if (_protection.Claims.Where(c => c != draft.Editing).SelectMany(c => c.Areas).Concat(draft.Areas).Any(o => o.Overlaps(area)))
                    return "Das Gebiet überschneidet sich mit beanspruchtem Land.";
                if (draft.Areas.Count > 0 && !draft.Areas.Any(o => o.Touches(area))) return "Ein weiteres Gebiet muss an eines deiner Gebiete angrenzen.";
                draft.Areas.Add(area);
                if (ClaimLimit(sender, draft) is { } over)
                {
                    draft.Areas.Remove(area);
                    return over;
                }
                (draft.Start, draft.End) = (null, null);
                return $"Gebiet dazu ({area.Volume} Blöcke). Mit save wird es beansprucht.";
            }
            case "save" or "speichern":
            {
                if (draft.Areas.Count == 0) return "Noch kein Gebiet: erst start, end und add.";
                if (ClaimLimit(sender, draft) is { } over) return over;
                if (_protection.Claims.Where(c => c != draft.Editing).SelectMany(c => c.Areas).Any(o => draft.Areas.Any(o.Overlaps)))
                    return "Das Gebiet überschneidet sich mit beanspruchtem Land.";
                string name = ChatText.Clean(string.Join(' ', parts.Skip(3)));
                if (name.Length > 32) name = name[..32];
                var claim = draft.Editing;
                if (claim is null || !_protection.Claims.Contains(claim)) _protection.Claims.Add(claim = new Claim { Owner = me, OwnerName = sender.Name });
                claim.Areas = draft.Areas;
                if (name.Length > 0) claim.Name = name;
                _drafts.Remove(me);
                return "Das Land ist beansprucht.";
            }
            default:
                return LandHelp;
        }
    }

    private static string SelectionText(ClaimDraft draft) => draft.Start is { } a && draft.End is { } b && ClaimArea.Between(a, b) is var s
        ? $"Auswahl: {s.Width} × {s.Height} × {s.Depth} Blöcke." : "Ecke gesetzt. Jetzt die andere.";

    private string GrowSelection(ClaimDraft draft, string what, string[] parts)
    {
        if (draft.Start is not { } a || draft.End is not { } b) return "Erst mit start und end zwei Ecken wählen.";
        bool shrink = what is "shrink" or "schrumpfen";
        string dir;
        int at = 3;
        if (what.Length == 2 && what[0] == 'g') dir = what[1..]; // /land claim gu 4
        else
        {
            dir = parts.Length > 3 ? parts[3].ToLowerInvariant() : "";
            at = 4;
        }
        int n = parts.Length > at && int.TryParse(parts[at], out var v) && v is > 0 and <= 256 ? v : 1;
        if (shrink) n = -n;
        var s = ClaimArea.Between(a, b);
        switch (dir)
        {
            case "n" or "north" or "nord": s.Z0 -= n; break;
            case "s" or "south" or "süd" or "sued": s.Z1 += n; break;
            case "w" or "west": s.X0 -= n; break;
            case "e" or "o" or "east" or "ost": s.X1 += n; break;
            case "u" or "up" or "oben": s.Y1 += n; break;
            case "d" or "down" or "unten": s.Y0 -= n; break;
            default: return "Richtung: north, east, south, west, up oder down.";
        }
        if (s.X0 > s.X1 || s.Y0 > s.Y1 || s.Z0 > s.Z1) return "So klein geht es nicht.";
        (draft.Start, draft.End) = (new BlockPos(s.X0, s.Y0, s.Z0), new BlockPos(s.X1, s.Y1, s.Z1));
        return SelectionText(draft);
    }

    /// <summary>Hält der Entwurf mit den übrigen Ansprüchen die Grenzen ein? Null: ja.</summary>
    private string? ClaimLimit(PlayerSession s, ClaimDraft draft)
    {
        var others = ClaimsOf(s.Name).Where(c => c != draft.Editing).ToList();
        int areas = others.Sum(c => c.Areas.Count) + draft.Areas.Count;
        long volume = others.Sum(c => c.Volume) + draft.Areas.Sum(a => a.Volume);
        if (areas > _options.ClaimMaxAreas) return $"Zu viele Gebiete: höchstens {_options.ClaimMaxAreas}.";
        return volume > _options.ClaimAllowance ? $"Zu viel Land: {volume} von höchstens {_options.ClaimAllowance} Blöcken." : null;
    }

    private string ClaimRights(string me, BlockPos pos, string what, string[] parts)
    {
        var claim = _drafts.TryGetValue(me, out var draft) && draft.Editing is { } editing && _protection.Claims.Contains(editing) ? editing
            : _protection.Claims.FirstOrDefault(c => c.Owner == me && c.Contains(pos));
        if (claim is null) return "Stell dich in dein Land oder lade es mit /land claim load <Nr>.";
        string arg = parts.Length > 3 ? parts[3] : "";
        switch (what)
        {
            case "allowuseeveryone" or "allowtraverseveryone":
                var level = what == "allowuseeveryone" ? ClaimRight.Use : ClaimRight.Traverse;
                if (arg.ToLowerInvariant() is "true" or "an") claim.Everyone = level > claim.Everyone ? level : claim.Everyone;
                else if (arg.ToLowerInvariant() is "false" or "aus") claim.Everyone = level == ClaimRight.Use && claim.Everyone >= ClaimRight.Use ? ClaimRight.Traverse : ClaimRight.None;
                else return $"So geht es: /land claim {what} true|false";
                return $"Jeder darf hier jetzt: {RightName(claim.Everyone)}.";
            case "revoke" or "entziehen":
                return claim.Players.Remove(Low(arg)) ? $"{arg} hat hier keine Rechte mehr." : $"{arg} hatte hier keine Rechte.";
            case "revokegroup":
                return claim.Groups.Remove(arg) ? $"Die Gruppe {arg} hat hier keine Rechte mehr." : $"Die Gruppe {arg} hatte hier keine Rechte.";
            case "grant" or "erlauben":
                if (parts.Length < 5 || ParseRight(parts[4]) is not { } right || !NamePattern.IsMatch(arg)) return "So geht es: /land claim grant <Spieler> traverse|use|all";
                claim.Players[Low(arg)] = right;
                return $"{arg} darf hier jetzt: {RightName(right)}.";
            default: // grantgroup
                if (parts.Length < 5 || ParseRight(parts[4]) is not { } groupRight) return "So geht es: /land claim grantgroup <Gruppe> traverse|use|all";
                if (FindGroup(arg) is not { } group) return $"Die Gruppe {arg} gibt es nicht.";
                claim.Groups[group.Name] = groupRight;
                return $"Die Gruppe {group.Name} darf hier jetzt: {RightName(groupRight)}.";
        }
    }

    // ---------------- Verstärkte Blöcke freigeben ----------------

    private string ReinforcementCommand(PlayerSession? sender, string[] parts)
    {
        const string usage = "So geht es: /bre grant <Spieler> use|all, revoke <Spieler>, grantgroup <Gruppe> use|all, revokegroup <Gruppe>, group <Gruppe>|aus, list";
        if (sender is null) return "Nur im Spiel.";
        string me = Low(sender.Name);
        string what = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
        string arg = parts.Length > 2 ? parts[2] : "";
        var grants = _protection.Grants.GetValueOrDefault(me) ?? new Grants();
        switch (what)
        {
            case "list" or "liste":
                var lines = grants.Players.Select(p => $"{p.Key}: {RightName(p.Value)}").Concat(grants.Groups.Select(g => $"[{g.Key}]: {RightName(g.Value)}")).ToList();
                return lines.Count == 0 ? "Niemand ist für deine verstärkten Blöcke freigegeben." : $"Freigegeben: {string.Join(", ", lines)}";
            case "group" or "gruppe":
                if (arg.ToLowerInvariant() is "" or "aus" or "off")
                {
                    _groupFor.Remove(me);
                    return "Du verstärkst jetzt wieder für dich.";
                }
                if (FindGroup(arg) is not { } mine || !mine.Has(me)) return "Du bist nicht in dieser Gruppe.";
                _groupFor[me] = mine.Name;
                return $"Was du jetzt verstärkst, gehört auch der Gruppe {mine.Name}.";
            case "grant" or "erlauben":
            case "grantgroup":
                if (parts.Length < 4 || arg.Length == 0 || ParseRight(parts[3]) is not { } right || right < ClaimRight.Use) return usage;
                if (what == "grantgroup")
                {
                    if (FindGroup(arg) is not { } group) return $"Die Gruppe {arg} gibt es nicht.";
                    grants.Groups[group.Name] = right;
                }
                else
                {
                    if (!NamePattern.IsMatch(arg)) return usage;
                    grants.Players[Low(arg)] = right;
                }
                _protection.Grants[me] = grants;
                return $"{arg} darf deine verstärkten Blöcke jetzt: {RightName(right)}.";
            case "revoke" or "entziehen" or "revokegroup":
                bool gone = what == "revokegroup" ? grants.Groups.Remove(arg) : grants.Players.Remove(Low(arg));
                if (grants.IsEmpty) _protection.Grants.Remove(me);
                return gone ? $"{arg} ist nicht mehr freigegeben." : $"{arg} war nicht freigegeben.";
            default:
                return usage;
        }
    }
}
