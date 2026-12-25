using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>
/// Spiel an Server: diese Kacheln Fernland fehlen dem Spieler. Jede beantwortet der Server mit einer <see cref="FarTileMsg"/> oder einer
/// <see cref="FarRefuseMsg"/>. <paramref name="Drop"/>: Diese früheren Wünsche haben sich erledigt, auf sie muss keine Antwort mehr kommen.
/// </summary>
public sealed record FarWishMsg(IReadOnlyList<FarKey> Keys, IReadOnlyList<FarKey> Drop) : IMessage
{
    /// <summary>So viele Kacheln darf eine Nachricht nennen, und auf so viele darf ein Spieler zugleich warten.</summary>
    public const int Most = 64, MostOpen = 256;

    public MessageType Type => MessageType.FarWish;
    public void Write(BinaryWriter w)
    {
        FarKeys.Write(w, Keys);
        FarKeys.Write(w, Drop);
    }

    public static FarWishMsg Read(BinaryReader r) => new(FarKeys.Read(r, Most), FarKeys.Read(r, MostOpen));
}

/// <summary>
/// Server an Spiel: eine Kachel Fernland. Wird schon im Empfangs-Thread entpackt. <paramref name="Stand"/> zählt die Änderungen am Land, die der Server kannte,
/// als er die Kachel zu rechnen begann (<see cref="FarStaleMsg"/>).
/// </summary>
public sealed record FarTileMsg(FarTile Tile, int Stand) : IMessage
{
    public MessageType Type => MessageType.FarTile;
    public void Write(BinaryWriter w) { w.Write(Stand); Tile.Write(w); }
    public static FarTileMsg Read(BinaryReader r)
    {
        int stand = r.ReadInt32();
        return new(FarTile.Read(r), stand);
    }
}

/// <summary>Dieselbe Nachricht wie <see cref="FarTileMsg"/> mit einer Kachel, die schon gepackt bereitliegt; beim Spiel kommt sie als jene an.</summary>
public sealed record FarPackedMsg(byte[] Packed, int Stand) : IMessage
{
    public MessageType Type => MessageType.FarTile;
    public void Write(BinaryWriter w) { w.Write(Stand); w.Write(Packed); }

    public static byte[] Pack(FarTile tile)
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        tile.Write(w);
        w.Flush();
        return s.ToArray();
    }
}

/// <summary>
/// Server an Spiel: In diesen Kacheln hat sich das Land geändert. Wer eine davon zeigt, fragt sie neu an und zeigt bis dahin die alte. Eine Kachel mit kleinerem
/// <paramref name="Stand"/>, die noch unterwegs war, kennt die Änderung nicht.
/// </summary>
public sealed record FarStaleMsg(IReadOnlyList<FarKey> Keys, int Stand) : IMessage
{
    public MessageType Type => MessageType.FarStale;
    public void Write(BinaryWriter w) { w.Write(Stand); FarKeys.Write(w, Keys); }
    public static FarStaleMsg Read(BinaryReader r)
    {
        int stand = r.ReadInt32();
        return new(FarKeys.Read(r, ushort.MaxValue), stand);
    }
}

/// <summary>Server an Spiel: Diese Kacheln kommen nicht, weil sie zu weit weg oder zu viele sind oder etwas schiefging. Später noch einmal fragen ist erlaubt.</summary>
public sealed record FarRefuseMsg(IReadOnlyList<FarKey> Keys) : IMessage
{
    public MessageType Type => MessageType.FarRefuse;
    public void Write(BinaryWriter w) => FarKeys.Write(w, Keys);
    public static FarRefuseMsg Read(BinaryReader r) => new(FarKeys.Read(r, FarWishMsg.MostOpen));
}

/// <summary>Listen von Kacheln in den Nachrichten.</summary>
file static class FarKeys
{
    public static void Write(BinaryWriter w, IReadOnlyList<FarKey> keys)
    {
        w.Write((ushort)keys.Count);
        foreach (var k in keys) { w.Write(k.Level); w.Write(k.X); w.Write(k.Z); }
    }

    public static FarKey[] Read(BinaryReader r, int most)
    {
        int n = r.ReadUInt16();
        if (n > most) throw new InvalidDataException("Fernland: zu viele Kacheln auf einmal");
        var keys = new FarKey[n];
        for (int i = 0; i < n; i++) keys[i] = new FarKey(r.ReadByte(), r.ReadInt32(), r.ReadInt32());
        return keys;
    }
}
