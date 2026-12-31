namespace Selfcraft.Core.Server;

/// <summary>Die Welt ist schon offen, hier oder in einem anderen Programm.</summary>
public sealed class WorldBusyException() : IOException("Diese Welt ist schon geöffnet, vielleicht in einem zweiten Spiel oder im eigenen Server.");

/// <summary>
/// Hält einen Weltordner fest, solange jemand darin schreibt: Zwei Spiele in derselben Welt überschrieben sich gegenseitig, und Wiederherstellen unter
/// einem laufenden Spiel ginge schief. Nach einem Absturz gibt das Betriebssystem ihn von selbst frei. Lesen und Abschreiben darf man die Welt weiterhin.
/// </summary>
public sealed class WorldLock : IDisposable
{
    private FileStream? _file;

    private WorldLock(FileStream file) => _file = file;

    public static WorldLock Take(string world)
    {
        string path = Path.Combine(world, WorldFiles.Lock);
        for (int i = 1; ; i++)
        {
            try { return new(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 1, FileOptions.DeleteOnClose)); }
            catch (Exception e) when (WorldFiles.IsBusy(e) || e is UnauthorizedAccessException && File.Exists(path)) // im Augenblick des Löschens meldet Windows „kein Zugriff“
            {
                if (i == 5) throw new WorldBusyException();
                Thread.Sleep(50);
            }
        }
    }

    public void Dispose()
    {
        _file?.Dispose();
        _file = null;
    }
}
