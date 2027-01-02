using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Alle Mosaikbilder, die gerade irgendwo im Netz stehen: Jedes verschiedene Bild hat einen Platz, und die Ecken seiner Flächen tragen nur dessen Nummer. Das Spiel hält die Plätze als
/// Bilder auf der Grafikkarte (game/world/MosaicSheets.cs); ein Boden aus tausend gleichen Feldern braucht höchstens acht (so viele Lagen haben die Steine darunter), und kein Mosaik braucht eine eigene Fläche. Gefüllt wird er von den
/// Fäden, die Chunks bauen, darum hinter einem Schloss.
/// </summary>
public static class MosaicShelf
{
    private static readonly object Lock = new();
    private static readonly Dictionary<Key, int> Places = new();
    private static readonly List<byte[]> Pictures = [];

    private readonly struct Key(byte[] picture) : IEquatable<Key>
    {
        private readonly byte[] _picture = picture;
        private readonly int _hash = Hash(picture);
        private static int Hash(byte[] p)
        {
            var h = new HashCode();
            h.AddBytes(p);
            return h.ToHashCode();
        }

        public bool Equals(Key other) => _hash == other._hash && _picture.AsSpan().SequenceEqual(other._picture);
        public override bool Equals(object? other) => other is Key k && Equals(k);
        public override int GetHashCode() => _hash;
    }

    /// <summary>So viele Plätze sind belegt. Sie werden nie neu vergeben: Was fertig gebaut ist, bleibt richtig.</summary>
    public static int Count { get { lock (Lock) return Pictures.Count; } }

    public static byte[] Picture(int place) { lock (Lock) return Pictures[place]; }

    /// <summary>Der Platz dieses Bilds. Sind alle vergeben (<see cref="ChunkMesher.MosaicSlots"/> verschiedene in einer Sitzung), zeigt es das zuletzt eingereihte.</summary>
    public static int Place(byte[] picture)
    {
        var key = new Key(picture);
        lock (Lock)
        {
            if (Places.TryGetValue(key, out int place)) return place;
            if (Pictures.Count >= ChunkMesher.MosaicSlots) return ChunkMesher.MosaicSlots - 1;
            Places[key] = place = Pictures.Count;
            Pictures.Add(picture);
            return place;
        }
    }
}
