using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Selfcraft")]
[assembly: AssemblyProduct("Selfcraft")]
[assembly: AssemblyDescription("Startet Selfcraft")]

/// <summary>
/// Selfcraft.exe: startet das Spiel, das neben ihr im Ordner „spiel“ liegt, mit Godot und .NET aus „laufzeit“ (start.ps1 -Exe baut alle drei).
/// Übersetzt mit dem C#-Übersetzer, den Windows mitbringt, darum ohne neuere Sprachmittel.
/// </summary>
internal static class Starter
{
    [STAThread]
    private static int Main(string[] args)
    {
        string home = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        string engine = Path.Combine(home, "laufzeit", "Selfcraft-Spiel.exe"), game = Path.Combine(home, "spiel");
        foreach (string needed in new[] { engine, Path.Combine(game, "project.godot") })
            if (!File.Exists(needed)) return Fail("Es fehlt:\n" + needed + "\n\nSelfcraft.exe braucht die Ordner „laufzeit“ und „spiel“ neben sich.",
                "Missing:\n" + needed + "\n\nSelfcraft.exe needs the folders “laufzeit” and “spiel” next to it.");
        try
        {
            var line = new StringBuilder("--path " + Quoted(game));
            foreach (string arg in args) line.Append(' ').Append(Quoted(arg));
            var start = new ProcessStartInfo(engine, line.ToString()) { WorkingDirectory = game, UseShellExecute = false };
            // .NET liegt bei, damit auf dem Rechner nichts eingerichtet sein muss
            string net = Path.Combine(home, "laufzeit", "dotnet");
            if (Directory.Exists(net)) start.EnvironmentVariables["DOTNET_ROOT"] = net;
            using (var process = Process.Start(start))
            {
                // Bricht das Spiel gleich beim Start ab, soll man das sehen; sonst ist hier nichts mehr zu tun
                if (process == null) return Fail("Das Spiel ließ sich nicht starten.", "The game could not be started.");
                if (args.Length > 0) { process.WaitForExit(); return process.ExitCode; }
                if (process.WaitForExit(4000) && process.ExitCode != 0) return Fail("Das Spiel hat sich beim Start beendet (Fehler " + process.ExitCode + ").", "The game quit while starting (error " + process.ExitCode + ").");
                return 0;
            }
        }
        catch (Exception e) { return Fail("Das Spiel ließ sich nicht starten:\n" + e.Message, "The game could not be started:\n" + e.Message); }
    }

    /// <summary>Meldung in der Sprache von Windows: deutsch, sonst englisch.</summary>
    private static int Fail(string german, string english)
    {
        MessageBox.Show(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? german : english, "Selfcraft", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return 1;
    }

    private static string Quoted(string arg)
    {
        return arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0 ? arg : "\"" + arg.Replace("\"", "\\\"") + "\"";
    }
}
