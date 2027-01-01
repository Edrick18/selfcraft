using System.IO.Compression;

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder, die man selten braucht, aber schnell wiederhaben will: gepackt ein Drittel bis ein Viertel so groß, das Auspacken kostet Hundertstel einer Millisekunde.</summary>
public static class Packed
{
    public static byte[] Pack(byte[] data)
    {
        using var packed = new MemoryStream();
        using (var z = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        return packed.ToArray();
    }

    /// <param name="length">So lang war es ungepackt.</param>
    public static byte[] Unpack(byte[] packed, int length)
    {
        var data = new byte[length];
        using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        z.ReadExactly(data);
        return data;
    }
}

/// <summary>
/// Ein Vorrat fertiger Netze mit fester Größe; wird er voll, geht das älteste. Für Formen, die schnell wieder gebaut sind und meist nur einmal gebraucht
/// werden: für das Bild im Fach oder auf dem Weg in die Grafikkarte. Nicht threadsicher.
/// </summary>
public sealed class MeshShelf<TKey>(int mostCorners) where TKey : notnull
{
    private readonly Dictionary<TKey, MeshData> _meshes = [];
    private readonly Queue<TKey> _order = new();

    /// <summary>So viele Ecken liegen gerade bereit.</summary>
    public int Corners { get; private set; }

    public bool TryGetValue(TKey key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MeshData? mesh) => _meshes.TryGetValue(key, out mesh);

    public void Put(TKey key, MeshData mesh)
    {
        if (_meshes.TryGetValue(key, out var old)) Corners -= old.VertexCount; // zwei Threads bauten dasselbe zugleich
        else _order.Enqueue(key);
        _meshes[key] = mesh;
        Corners += mesh.VertexCount;
        while (Corners > mostCorners && _order.Count > 1 && _order.Dequeue() is var oldest)
        {
            _meshes.Remove(oldest, out var gone);
            Corners -= gone!.VertexCount;
        }
    }
}
