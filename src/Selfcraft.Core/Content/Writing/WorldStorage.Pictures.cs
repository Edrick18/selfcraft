using Selfcraft.Core.Content;

namespace Selfcraft.Core.Server;

// Paket Writing: je Bild eine Datei (PictureFile). Sie geht denselben Weg wie alles im Spielstand: ein Faden schreibt, Unlesbares holt die letzte Sicherung zurück.
public sealed partial class WorldStorage
{
    private string PictureDir => Path.Combine(Directory, PictureFile.Folder);

    private string PicturePath(int id) => Path.Combine(PictureDir, id + PictureFile.Ending);

    public void SavePicture(int id, PictureKind kind, byte[] data)
    {
        System.IO.Directory.CreateDirectory(PictureDir);
        WriteAtomic(PicturePath(id), PictureFile.Pack(kind, data));
    }

    /// <summary>Die Punkte, oder null, wenn es die Datei nicht gibt und auch keine Sicherung sie hat.</summary>
    public byte[]? LoadPicture(int id)
    {
        try { return LoadFile(PicturePath(id), data => PictureFile.Unpack(data).Data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
    }

    /// <summary>Nummer und Art aller Bilddateien; was keine ist, bleibt unbeachtet.</summary>
    public List<(int Id, PictureKind Kind)> Pictures()
    {
        var found = new List<(int, PictureKind)>();
        if (!System.IO.Directory.Exists(PictureDir)) return found;
        foreach (var file in new DirectoryInfo(PictureDir).EnumerateFiles("*" + PictureFile.Ending))
            if (int.TryParse(Path.GetFileNameWithoutExtension(file.Name), out int id) && id >= BookStore.FirstId)
                try
                {
                    using var s = file.OpenRead();
                    var head = new byte[5];
                    if (s.ReadAtLeast(head, 5, false) == 5 && head[4] <= (byte)PictureKind.Map) found.Add((id, (PictureKind)head[4]));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* gerade festgehalten: beim nächsten Laden */ }
        return found;
    }

    /// <summary>Kein Gegenstand nennt dieses Bild mehr. Sicherungen behalten ihre eigene Datei.</summary>
    public void DropPicture(int id) => WorldFiles.Discard(PicturePath(id));
}
