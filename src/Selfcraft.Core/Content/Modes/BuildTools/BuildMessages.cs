using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Net;

/// <summary>Was das Bauwerkzeug und sein Fenster vom Server wollen. In Klammern, was die Felder von <see cref="BuildMsg"/> dabei heißen.</summary>
public enum BuildAct : byte
{
    First,    // erste Ecke (At)
    Second,   // zweite Ecke (At)
    Deselect,
    Shift,    // eine Seite der Auswahl verschieben (A = Seite, B = Blöcke, nach außen positiv)
    Fill,     // füllen (Block, A = BuildMask)
    Replace,  // ersetzen (Other durch Block)
    Empty,
    Walls,    // vier Wände (Block)
    Hull,     // alle sechs Seiten (Block)
    Copy,
    Cut,
    Paste,    // einfügen (At = untere Nordwestecke, A = 1: auch Luft)
    Turn,     // Zwischenablage drehen (A = Vierteldrehungen)
    Mirror,   // Zwischenablage spiegeln (A = 0: Osten und Westen, 1: Norden und Süden)
    Move,     // Inhalt der Auswahl verschieben (A = Richtung, B = Blöcke)
    Repeat,   // Inhalt der Auswahl wiederholen (A = Richtung, B = Anzahl)
    Undo,
    Redo,
    Ball,     // Kugel (At = Mitte, A = Radius, B = 1: hohl, Block)
    Cylinder, // Zylinder (At = Mitte unten, A = Radius, B = Höhe, negativ: hohl, Block)
    Brush,    // Geländepinsel (At, A = Radius | BrushKind << 8, B = Stärke, Block)
    Cancel,   // laufenden Auftrag abbrechen
    SelectClip, // die Auswahl um die Stelle der letzten Kopie
}

/// <summary>Spiel: ein Auftrag an die Bauwerkzeuge. Der Server prüft Recht, Größe und Land.</summary>
public sealed record BuildMsg(BuildAct Act, BlockPos At = default, int A = 0, int B = 0, ushort Block = 0, ushort Other = 0) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 5;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Act);
        w.Write(At);
        w.Write(A);
        w.Write(B);
        w.Write(Block);
        w.Write(Other);
    }

    public static BuildMsg Read(BinaryReader r)
    {
        var act = (BuildAct)r.ReadByte();
        if (act > BuildAct.SelectClip) throw new InvalidDataException("Bauwerkzeug: unbekannter Auftrag");
        return new BuildMsg(act, r.ReadBlockPos(), r.ReadInt32(), r.ReadInt32(), r.ReadUInt16(), r.ReadUInt16());
    }
}

/// <summary>Server: So steht es um deine Bauwerkzeuge.</summary>
/// <param name="May">Darf der Spieler überhaupt.</param>
/// <param name="Stamp">Nummer der Zwischenablage, 0 = leer; ihr Inhalt kommt mit <see cref="BuildDataMsg"/>.</param>
/// <param name="Progress">Anteil des laufenden Auftrags in Hundertsteln, −1 = es läuft keiner.</param>
public sealed record BuildStateMsg(bool May, BlockPos? First, BlockPos? Second, int Stamp, string Undo, string Redo, int Progress, string Doing) : ContentMsg
{
    public static readonly BuildStateMsg None = new(false, null, null, 0, "", "", -1, "");

    /// <summary>Die Auswahl; mit nur einer Ecke ist es dieser Block.</summary>
    public BuildBox? Box => (First ?? Second) is { } a ? BuildBox.Of(a, Second ?? a) : null;

    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 6;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(May);
        w.Write((byte)((First is null ? 0 : 1) | (Second is null ? 0 : 2)));
        if (First is { } a) w.Write(a);
        if (Second is { } b) w.Write(b);
        w.Write(Stamp);
        w.Write(Undo);
        w.Write(Redo);
        w.Write((sbyte)Progress);
        w.Write(Doing);
    }

    public static BuildStateMsg Read(BinaryReader r)
    {
        bool may = r.ReadBoolean();
        int corners = r.ReadByte();
        BlockPos? first = (corners & 1) != 0 ? r.ReadBlockPos() : null, second = (corners & 2) != 0 ? r.ReadBlockPos() : null;
        return new BuildStateMsg(may, first, second, r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadSByte(), r.ReadString());
    }
}

/// <summary>
/// Ein Stück einer Zwischenablage (<see cref="Cutout.ToBytes"/>), in Teilen, damit keine Nachricht über die Grenzen geht: vom Server die eigene, vom Spiel
/// eine geladene Vorlage.
/// </summary>
public sealed record BuildDataMsg(int Stamp, int Part, int Parts, byte[] Data) : ContentMsg
{
    public const int MaxPart = 48 * 1024, MaxParts = Cutout.MaxPacked / MaxPart + 1;

    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 7;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Stamp);
        w.Write((ushort)Part);
        w.Write((ushort)Parts);
        w.Write(Data.Length);
        w.Write(Data);
    }

    public static BuildDataMsg Read(BinaryReader r)
    {
        int stamp = r.ReadInt32(), part = r.ReadUInt16(), parts = r.ReadUInt16(), size = r.ReadInt32();
        if (parts is < 1 or > MaxParts || part >= parts || size is < 0 or > MaxPart) throw new InvalidDataException("Vorlage: unmögliche Größe");
        var data = r.ReadBytes(size);
        return data.Length == size ? new BuildDataMsg(stamp, part, parts, data) : throw new EndOfStreamException();
    }

    /// <summary>Alles in Teilen, in der Reihenfolge des Versands.</summary>
    public static IEnumerable<BuildDataMsg> Split(int stamp, byte[] all)
    {
        int parts = System.Math.Max(1, (all.Length + MaxPart - 1) / MaxPart);
        for (int i = 0; i < parts; i++) yield return new BuildDataMsg(stamp, i, parts, all.AsSpan(i * MaxPart, System.Math.Min(MaxPart, all.Length - i * MaxPart)).ToArray());
    }
}

/// <summary>Setzt die Teile eines <see cref="BuildDataMsg"/> wieder zusammen. Sie kommen der Reihe nach; was nicht dazu passt, beginnt von vorn.</summary>
public sealed class BuildDataParts
{
    private readonly MemoryStream _all = new();
    private int _stamp, _next;

    /// <summary>Der nächste Teil; gibt alles zurück, wenn es der letzte war.</summary>
    public byte[]? Add(BuildDataMsg m)
    {
        if (m.Part == 0) (_stamp, _next) = (m.Stamp, 0);
        if (m.Stamp != _stamp || m.Part != _next) return null;
        if (m.Part == 0) _all.SetLength(0);
        _all.Write(m.Data);
        _next++;
        if (_next < m.Parts) return null;
        var data = _all.ToArray();
        _all.SetLength(0);
        _next = -1;
        return data;
    }
}

/// <summary>Was das Spiel mit den Vorlagen in seinem Ordner tun soll, wenn es jemand als Befehl eingibt.</summary>
public enum TemplateAct : byte
{
    Save,
    Load,
    List,
    Delete,
}

/// <summary>Server: Der Befehl galt einer Vorlage. Die Dateien liegen beim Spieler, darum erledigt es sein Spiel und antwortet im Chat.</summary>
public sealed record TemplateMsg(TemplateAct Act, string Name) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 8;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Act);
        w.Write(Name);
    }

    public static TemplateMsg Read(BinaryReader r) => new((TemplateAct)r.ReadByte(), r.ReadString());
}

/// <summary>Server: eine Zeile im Schadensprotokoll. Ein Treffer, den du einsteckst (<paramref name="Mine"/>) oder austeilst.</summary>
/// <param name="Amount">Lebenspunkte nach Abzug von Rüstung und Schild.</param>
/// <param name="Stopped">Was Rüstung und Schild davon abgehalten haben.</param>
/// <param name="Cause">Wodurch (nur bei eigenem Schaden).</param>
/// <param name="Who">Wer es war oder wen es traf, leer ohne Gegenüber. Ein Tier mit seinem deutschen Namen, ein Spieler mit seinem.</param>
/// <param name="IsPlayer">Ist <paramref name="Who"/> ein Spieler? Dann wird der Name nicht übersetzt.</param>
/// <param name="Killed">Daran gestorben.</param>
public sealed record DamageLogMsg(bool Mine, float Amount, float Stopped, DamageCause Cause, string Who, bool IsPlayer, bool Killed) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 9;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)((Mine ? 1 : 0) | (IsPlayer ? 2 : 0) | (Killed ? 4 : 0)));
        w.Write(Amount);
        w.Write(Stopped);
        w.Write((byte)Cause);
        w.Write(Who);
    }

    public static DamageLogMsg Read(BinaryReader r)
    {
        int flags = r.ReadByte();
        return new DamageLogMsg((flags & 1) != 0, r.ReadFiniteSingle(), r.ReadFiniteSingle(), (DamageCause)r.ReadByte(), r.ReadString(), (flags & 2) != 0, (flags & 4) != 0);
    }
}
