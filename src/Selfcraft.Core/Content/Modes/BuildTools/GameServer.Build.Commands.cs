using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Bauwerkzeuge als Befehle: /bau …, auch /we … mit englischen Wörtern wie in Vintage Story.
public sealed partial class GameServer
{
    private const string BuildHelp = "Bauwerkzeuge, Ecken mit dem Fluchtstab oder /bau 1 und /bau 2, dann:\n"
        + "/bau füllen [Block], ersetzen <Block> durch <Block>, leeren, wände [Block], hülle [Block]\n"
        + "/bau kopieren, ausschneiden, einfügen, drehen [90|180|270], spiegeln [nord|ost]\n"
        + "/bau verschieben <Blöcke> [Richtung], wiederholen <Anzahl> [Richtung], auswahl <Blöcke> [Richtung]\n"
        + "/bau kugel <Radius> [Block] [hohl], zylinder <Radius> <Höhe> [Block] [hohl]\n"
        + "/bau anheben|absenken|glätten|bedecken <Radius> [Stärke] [Block]\n"
        + "/bau speichern|laden|löschen <Name>, vorlagen, zurück, vor, abbruch, aufheben\n"
        + "Ohne Block gilt der in der Hand, ohne Richtung die Blickrichtung.";

    private string BuildCommand(PlayerSession? sender, string[] parts)
    {
        if (sender is not { } s) return "Die Bauwerkzeuge gibt es nur im Spiel.";
        if (parts.Length < 2) return BuildHelp;
        var words = parts.Skip(2).ToList();
        var feet = s.Position.ToBlockPos();
        switch (parts[1].ToLowerInvariant())
        {
            case "1" or "start" or "ecke1": return Do(new(BuildAct.First, feet));
            case "2" or "end" or "ecke2": return Do(new(BuildAct.Second, feet));
            case "aufheben" or "clear": return Do(new(BuildAct.Deselect));
            case "auswahl" or "grow" or "shrink":
                int shift = Number(words) ?? 1;
                return Direction(s, words) is { } side ? Do(new(BuildAct.Shift, default, side, parts[1].Equals("shrink", StringComparison.OrdinalIgnoreCase) ? -shift : shift)) : NoDirection;
            case "füllen" or "fuellen" or "fill": return With(words, block => new(BuildAct.Fill, Block: block));
            case "wände" or "waende" or "walls": return With(words, block => new(BuildAct.Walls, Block: block));
            case "hülle" or "huelle" or "hull": return With(words, block => new(BuildAct.Hull, Block: block));
            case "leeren" or "empty": return Do(new(BuildAct.Empty));
            case "ersetzen" or "replace":
                int split = words.FindIndex(w => w.ToLowerInvariant() is "durch" or "with" or "mit");
                if (split < 1) return "So geht es: /bau ersetzen <Block> durch <Block>";
                if (Material(s, words.Take(split).ToList(), out ushort old) is { } bad) return bad;
                return Material(s, words.Skip(split + 1).ToList(), out ushort to) ?? Do(new(BuildAct.Replace, Block: to, Other: old));
            case "kopieren" or "copy": return Do(new(BuildAct.Copy));
            case "ausschneiden" or "cut": return Do(new(BuildAct.Cut));
            case "einfügen" or "einfuegen" or "paste":
                if (BuildOf(s).Clip is not { } clip) return NoClip;
                return Do(new(BuildAct.Paste, feet.Offset(-clip.SizeX / 2, 0, -clip.SizeZ / 2), Take(words, "ohneluft", "noair") ? 0 : 1));
            case "drehen" or "rotate":
                int degrees = Number(words) ?? 90;
                return degrees % 90 == 0 ? Do(new(BuildAct.Turn, A: degrees / 90 & 3)) : "Drehen geht in Schritten von 90 Grad.";
            case "spiegeln" or "mirror":
                return Direction(s, words) is { } axis ? Do(new(BuildAct.Mirror, A: axis is 4 or 5 ? 1 : 0)) : NoDirection;
            case "verschieben" or "move":
                int by = Number(words) ?? 1;
                return Direction(s, words) is { } way ? Do(new(BuildAct.Move, A: by < 0 ? way ^ 1 : way, B: System.Math.Abs(by))) : NoDirection;
            case "wiederholen" or "repeat":
                int times = Number(words) ?? 1;
                return Direction(s, words) is { } row ? Do(new(BuildAct.Repeat, A: row, B: times)) : NoDirection;
            case "kugel" or "ball" or "sphere":
                if (Number(words) is not { } radius) return "So geht es: /bau kugel <Radius> [Block] [hohl]";
                bool hollow = Take(words, "hohl", "hollow");
                return With(words, block => new(BuildAct.Ball, feet, radius, hollow ? 1 : 0, block));
            case "zylinder" or "cylinder":
                if (Number(words) is not { } around || Number(words) is not { } high) return "So geht es: /bau zylinder <Radius> <Höhe> [Block] [hohl]";
                bool tube = Take(words, "hohl", "hollow");
                return With(words, block => new(BuildAct.Cylinder, feet, around, tube ? -System.Math.Abs(high) : System.Math.Abs(high), block));
            case "anheben" or "raise": return Ground(BrushKind.Raise);
            case "absenken" or "lower": return Ground(BrushKind.Lower);
            case "glätten" or "glaetten" or "smooth": return Ground(BrushKind.Smooth);
            case "bedecken" or "cover": return Ground(BrushKind.Cover);
            case "zurück" or "zurueck" or "undo": return Do(new(BuildAct.Undo));
            case "vor" or "redo": return Do(new(BuildAct.Redo));
            case "abbruch" or "cancel": return Do(new(BuildAct.Cancel));
            case "speichern" or "save": return File(TemplateAct.Save);
            case "laden" or "load": return File(TemplateAct.Load);
            case "löschen" or "loeschen" or "delete": return File(TemplateAct.Delete);
            case "vorlagen" or "list": return File(TemplateAct.List);
            default: return BuildHelp;
        }

        string Do(BuildMsg m) => Build(s, m, tell: true) ?? "";

        string With(List<string> name, Func<ushort, BuildMsg> act) => Material(s, name, out ushort block) ?? Do(act(block));

        string Ground(BrushKind kind)
        {
            int size = Number(words) ?? 4, strength = Number(words) ?? 2;
            var at = feet.Offset(0, -1, 0);
            if (kind != BrushKind.Cover) return Do(new(BuildAct.Brush, at, System.Math.Clamp(size, 0, 255) | (int)kind << 8, strength));
            return With(words, block => new(BuildAct.Brush, at, System.Math.Clamp(size, 0, 255) | (int)kind << 8, strength, block));
        }

        string File(TemplateAct act)
        {
            string name = string.Join(' ', words);
            if (act != TemplateAct.List && BuildRules.CleanName(name) is null) return TemplateStore.BadName;
            if (act == TemplateAct.Save && BuildOf(s).Clip is null) return NoClip;
            if (act is TemplateAct.Save or TemplateAct.Load && CannotBuild(s) is { } no) return no;
            SendContent(s.Id, new TemplateMsg(act, name));
            return "";
        }
    }

    private const string NoDirection = "Diese Richtung kenne ich nicht: nord, ost, süd, west, oben oder unten.";

    /// <summary>Die erste Zahl unter den Wörtern; sie ist danach nicht mehr dabei.</summary>
    private static int? Number(List<string> words)
    {
        int at = words.FindIndex(w => int.TryParse(w, out _));
        if (at < 0) return null;
        int n = int.Parse(words[at]);
        words.RemoveAt(at);
        return System.Math.Clamp(n, -100_000, 100_000);
    }

    private static bool Take(List<string> words, params string[] any) => words.RemoveAll(w => any.Contains(w.ToLowerInvariant())) > 0;

    /// <summary>Die genannte Richtung, ohne Angabe die Blickrichtung; null bei einem unbekannten Wort.</summary>
    private static int? Direction(PlayerSession s, List<string> words)
    {
        if (words.Count == 0)
        {
            var look = Hunting.Direction(s.Yaw, s.Pitch);
            double x = System.Math.Abs(look.X), y = System.Math.Abs(look.Y), z = System.Math.Abs(look.Z);
            return y > x && y > z ? look.Y > 0 ? 2 : 3 : x > z ? look.X > 0 ? 0 : 1 : look.Z > 0 ? 4 : 5;
        }
        return words[0].ToLowerInvariant() switch
        {
            "ost" or "osten" or "east" or "e" or "o" => 0,
            "west" or "westen" or "w" => 1,
            "oben" or "hoch" or "up" or "u" => 2,
            "unten" or "runter" or "down" or "d" => 3,
            "süd" or "sued" or "süden" or "south" or "s" => 4,
            "nord" or "norden" or "north" or "n" => 5,
            _ => null,
        };
    }

    /// <summary>Der Block mit diesem Namen, ohne Namen der in der Hand. Gibt zurück, was nicht stimmt, oder null.</summary>
    private static string? Material(PlayerSession s, List<string> words, out ushort block)
    {
        block = 0;
        if (words.Count == 0)
        {
            var held = s.Inventory.SelectedStack;
            if (!held.IsEmpty && BuildRules.Fills(held.Id)) { block = held.Id; return null; }
            return "Womit? Nenne einen Block oder nimm ihn in die Hand.";
        }
        string name = string.Join(' ', words);
        if (name.ToLowerInvariant() is "luft" or "air") return null;
        if (BuildMaterials.Find(name) is not { } found) return $"Einen Block „{name}“ kenne ich nicht.";
        block = found;
        return null;
    }
}
