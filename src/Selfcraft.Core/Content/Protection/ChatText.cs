using System.Text;

namespace Selfcraft.Core.Content;

/// <summary>Text eines Spielers, den andere zu sehen bekommen: eine Zeile, ohne Steuerzeichen. Sonst schriebe einer eine zweite Zeile, die wie vom Server aussieht.</summary>
public static class ChatText
{
    public static string Clean(string text)
    {
        var s = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            // Zeilenumbrüche (auch die von Unicode) und Tabulator werden zum Leerzeichen; Steuer- und Richtungszeichen fallen weg.
            // Als Zahlen, sonst hielte sie die Schriftprüfung für Zeichen auf dem Bildschirm.
            int n = c;
            if (c is '\r' or '\n' or '\t' or '\v' or '\f' || n is 0x85 or 0x2028 or 0x2029) s.Append(' ');
            else if (!char.IsControl(c) && n is not (>= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069 or 0x200E or 0x200F or 0x061C)) s.Append(c);
        }
        return s.ToString().Trim();
    }
}
