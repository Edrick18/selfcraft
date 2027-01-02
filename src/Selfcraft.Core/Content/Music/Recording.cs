namespace Selfcraft.Core.Content;

/// <summary>Was ein Spieler auf eine Platte gespielt hat: ein Stück aus der Liste (dann nur sein Name und wann es lief) oder einzelne Töne.</summary>
/// <param name="Piece">Nummer in <see cref="Scores.All"/>, <see cref="PlayMsg.Free"/> für freies Spiel.</param>
/// <param name="Offset">Wann das Stück begonnen hat, in Sekunden auf der Platte; negativ, wenn es schon lief.</param>
/// <param name="From">Von hier bis <paramref name="To"/> hat er auf der Platte mitgespielt.</param>
public sealed record RecordTrack(Instrument Kind, byte Piece, Role Role, float Offset, float From, float To, PlayedNote[] Notes)
{
    /// <summary>Die Töne, wie sie auf der Platte liegen.</summary>
    public IReadOnlyList<PlayedNote> OnDisc() => Scores.Of(Piece) is not { } p ? Notes
        : [.. Arranger.Part(p, Kind, Role).Select(n => n with { Start = n.Start + Offset }).Where(n => n.Start >= System.Math.Max(0, From) && n.Start < To)];
}

/// <summary>Eine selbst bespielte Platte.</summary>
public sealed class Recording
{
    /// <summary>So viele Sekunden passen auf eine Platte, so viele Töne und Stimmen; und so viele Platten merkt sich eine Welt.</summary>
    public const double MostSeconds = 180;
    public const int MostNotes = 4000, MostTracks = 12, MostRecords = 200, MostBytes = 64 * 1024;

    public required string By { get; init; }
    public required float Seconds { get; init; }
    public required RecordTrack[] Tracks { get; init; }

    public byte[] Pack()
    {
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write((byte)1);
        w.Write(By);
        w.Write(Seconds);
        w.Write((byte)Tracks.Length);
        foreach (var t in Tracks)
        {
            w.Write((byte)t.Kind);
            w.Write(t.Piece);
            w.Write((byte)t.Role);
            w.Write(t.Offset);
            w.Write(t.From);
            w.Write(t.To);
            w.Write((ushort)t.Notes.Length);
            foreach (var n in t.Notes) { w.Write(n.Start); w.Write(n.Length); w.Write(n.Note); w.Write(n.Force); }
        }
        w.Flush();
        return m.ToArray();
    }

    /// <summary>Null, wenn die Daten nicht stimmen.</summary>
    public static Recording? Unpack(byte[] data)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (r.ReadByte() != 1) return null;
            string by = r.ReadString();
            float seconds = r.ReadSingle();
            var tracks = new RecordTrack[r.ReadByte()];
            for (int i = 0; i < tracks.Length; i++)
            {
                var (kind, piece, role) = (r.ReadByte(), r.ReadByte(), r.ReadByte());
                var (offset, from, to) = (r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var notes = new PlayedNote[r.ReadUInt16()];
                for (int k = 0; k < notes.Length; k++) notes[k] = new(r.ReadSingle(), r.ReadSingle(), r.ReadByte(), r.ReadByte());
                if (Instruments.Try(kind) is null || piece != PlayMsg.Free && Scores.Of(piece) is null || role > (byte)Role.Beat) return null;
                tracks[i] = new((Instrument)kind, piece, (Role)role, offset, from, to, notes);
            }
            return seconds is > 0 and <= (float)MostSeconds + 1 ? new Recording { By = by, Seconds = seconds, Tracks = tracks } : null;
        }
        catch (Exception e) when (e is IOException or ArgumentException or FormatException) { return null; }
    }

    /// <summary>Der ganze Inhalt als ein Klang.</summary>
    public float[] Render(Mixer.Source source, int rate)
    {
        var x = new float[(int)(Seconds * rate)];
        foreach (var t in Tracks) Mixer.Add(x, t.Kind, t.OnDisc(), source, rate);
        return Mixer.Finish(x, rate);
    }
}
