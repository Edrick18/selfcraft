using System;
using System.Collections.Generic;
using System.IO;

namespace Selfcraft.Game;

/// <summary>
/// Godot hebt die fertig übersetzten Shader der Grafikkarte in einer Datei auf und liest sie bei jedem Start ganz in den Speicher, wirft aber nie etwas heraus:
/// Mit jeder neuen Fassung des Spiels kommen die neuen dazu, die alten bleiben. Nach einem Monat waren es 107 MB, gebraucht werden 4.
/// </summary>
internal static class PipelineCache
{
    /// <summary>Ab dieser Größe (Bytes) fängt die Datei von vorn an. Eine Fassung allein kommt auch mit allen Grafikeinstellungen nicht in die Nähe.</summary>
    public const long Most = 48L << 20;

    /// <summary>Bis zum Ende des Programms offen; dann löscht Windows die Datei.</summary>
    private static readonly List<FileStream> Ending = [];

    /// <summary>
    /// Zu groß gewordene Dateien verschwinden, wenn das Spiel endet. Jetzt hat Godot sie schon gelesen, und beim Beenden schriebe es alles Alte wieder hinein;
    /// deshalb bleibt die Datei bis dahin für alle gesperrt. Der nächste Start übersetzt einmal neu. Gibt zurück, wie viele es sind.
    /// </summary>
    public static int Trim(string folder)
    {
        if (!Directory.Exists(folder)) return 0;
        int count = 0;
        foreach (string file in Directory.GetFiles(folder, "pipelines.*.cache"))
        {
            try
            {
                if (new FileInfo(file).Length <= Most) continue;
                Ending.Add(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None, 1, FileOptions.DeleteOnClose));
                count++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // ein zweites Spiel hat sie offen: beim nächsten Mal
            }
        }
        return count;
    }

    /// <summary>Für den Probelauf: lässt los, was <see cref="Trim"/> festhält; damit sind die Dateien weg.</summary>
    public static void EndForProbe()
    {
        foreach (var file in Ending) file.Dispose();
        Ending.Clear();
    }
}
