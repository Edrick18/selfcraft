using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Schild mit eigenem Text (<see cref="Shelves.Sign"/>), an der Wand oder auf einem Pfosten. Der Text steht im <see cref="BlockContainer.Text"/>,
/// die Zeilen mit <c>\n</c> getrennt; der Server prüft ihn mit <see cref="Clean"/>. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class Signs
{
    /// <summary>So viele Zeilen und Zeichen je Zeile passen auf ein Schild.</summary>
    public const int Lines = 4, PerLine = 16;

    /// <summary>Das Schild auf dem Pfosten steht in acht Richtungen, an der Wand in vieren.</summary>
    public const int PostWays = 8;

    /// <summary>Brett in Pixeln, gebaut mit dem Rücken nach Norden: links, unten, rechts, oben.</summary>
    public const float X0 = 0.4f, X1 = 15.6f, WallLow = 2.8f, WallHigh = 13.2f, PostLow = 5.4f, PostHigh = 15.6f;

    /// <summary>Vorderseite des Bretts, von der Wand oder der Blockkante hinten gemessen (Pixel).</summary>
    public const float WallFront = 1.35f, PostFront = 9.8f;

    /// <summary>So breit und hoch darf die Schrift sein (Pixel): Sie bleibt im eingebrannten Rand.</summary>
    public const float TextWide = 11.8f, TextHigh = 8.2f;

    public static bool OnPost(ushort id) => Shelves.IsSign(id) && Modern.StateOf(id) >= 4;

    /// <summary>Kann man darauf schreiben: Holzschild, Schildertruhe, Metalltafel?</summary>
    public static bool IsWritable(ushort id) => Shelves.IsSign(id) || Content.FurnishIds.IsWritten(id);

    /// <summary>Drehung um die Hochachse in Grad, wie <see cref="Meshing.ModelBox.RotY"/>.</summary>
    public static float Yaw(ushort id) => OnPost(id) ? -45 * (Modern.StateOf(id) - 4) : -90 * Modern.FacingOf(id);

    /// <summary>Kennung auf dem Pfosten: Das Schild schaut den an, der es setzt.</summary>
    /// <param name="yaw">Blickrichtung des Spielers (0 = Norden, gegen den Uhrzeiger).</param>
    public static ushort Post(double yaw)
    {
        int way = (int)System.Math.Round(-yaw / (System.Math.PI / 4)) % PostWays;
        return (ushort)(Shelves.Sign + 4 + (way + PostWays) % PostWays);
    }

    /// <summary>Was auf dem Schild stehen darf: höchstens vier Zeilen zu sechzehn Zeichen, keine Steuerzeichen, keine leeren Zeilen am Ende.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var lines = new List<string>();
        foreach (string raw in text.Replace("\r", "").Split('\n').Take(Lines))
        {
            var line = new System.Text.StringBuilder();
            int count = 0;
            foreach (var rune in raw.EnumerateRunes())
            {
                if (rune == System.Text.Rune.ReplacementChar || Hidden(rune)) continue; // halbe und unsichtbare Zeichen
                string piece = System.Text.Rune.IsWhiteSpace(rune) || System.Text.Rune.IsControl(rune) ? " " : rune.ToString();
                if (piece == " " && (line.Length == 0 || line[^1] == ' ')) continue;
                if (count == PerLine) break;
                line.Append(piece);
                count++;
            }
            lines.Add(line.ToString().TrimEnd());
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return string.Join('\n', lines);
    }

    /// <summary>Zeichen, die man nicht sieht, die aber die Schrift umdrehen oder übereinander stapeln.</summary>
    private static bool Hidden(System.Text.Rune rune) => System.Text.Rune.GetUnicodeCategory(rune) is System.Globalization.UnicodeCategory.Format
        or System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.EnclosingMark;
}
