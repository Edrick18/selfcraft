using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

public enum CraftAction : byte
{
    /// <summary>Das Fenster zeigt „Herstellbar“ (Menge 1) oder nicht mehr (0): Nur dann rechnet der Server die Liste.</summary>
    Watch = 0,

    /// <summary>Wie viele lassen sich davon herstellen? Die Antwort steht in <see cref="CraftStateMsg.Asked"/>; Ding 0 fragt nichts mehr.</summary>
    Ask = 1,

    /// <summary>Auftrag über diese Menge.</summary>
    Order = 2,

    /// <summary>Von diesem Ding immer mindestens so viele im Lager haben; Menge 0 hebt es auf.</summary>
    Keep = 3,

    /// <summary>Den Auftrag oder Vorrat mit dieser Nummer abbrechen.</summary>
    Cancel = 4,
}

/// <summary>Denkendes Lager: was der Spieler am offenen Lagerfenster mit den Aufträgen tut. Der Server prüft alles.</summary>
public sealed record CraftActionMsg(CraftAction Action, ushort Item, int Count, int Order) : IMessage
{
    public MessageType Type => MessageType.CraftAction;

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Action);
        w.Write(Item);
        w.Write(Count);
        w.Write(Order);
    }

    public static CraftActionMsg Read(BinaryReader r)
    {
        var action = (CraftAction)r.ReadByte();
        if (action > CraftAction.Cancel) throw new InvalidDataException("Unbekannte Art von Auftrag");
        return new CraftActionMsg(action, r.ReadUInt16(), r.ReadInt32(), r.ReadInt32());
    }
}

/// <summary>Rechtsklick mit dem Handterminal: das Lager des nächsten Funkbretts öffnen.</summary>
public sealed record HandTerminalMsg : IMessage
{
    public MessageType Type => MessageType.HandTerminal;
    public void Write(BinaryWriter w) { }
    public static HandTerminalMsg Read(BinaryReader r) => new();
}

/// <summary>
/// Ein Auftrag (<paramref name="Keep"/> falsch: <paramref name="Have"/> von <paramref name="Wanted"/> sind fertig) oder ein Vorrat (so
/// viele liegen gerade im Lager, so viele sollen es mindestens sein). <paramref name="Info"/>: was gerade fehlt, sonst leer.
/// </summary>
public readonly record struct CraftOrderInfo(int Id, ushort Item, int Wanted, int Have, bool Keep, string Info);

/// <summary>
/// Zum offenen Lagerfenster: wie viele Speicherzellen und Fertiger am Lager hängen, die Aufträge und die Antwort auf
/// <see cref="CraftAction.Ask"/> (<paramref name="Most"/>: so viele ließen sich jetzt herstellen).
/// </summary>
public sealed record CraftStateMsg(int Cells, int Crafters, CraftOrderInfo[] Orders, ushort Asked, int Most) : IMessage
{
    public MessageType Type => MessageType.CraftState;

    public static CraftStateMsg None => new(0, 0, [], 0, 0);

    public void Write(BinaryWriter w)
    {
        w.Write(Cells);
        w.Write(Crafters);
        w.Write(Asked);
        w.Write(Most);
        w.Write(Orders.Length);
        foreach (var o in Orders)
        {
            w.Write(o.Id);
            w.Write(o.Item);
            w.Write(o.Wanted);
            w.Write(o.Have);
            w.Write(o.Keep);
            w.Write(o.Info);
        }
    }

    public static CraftStateMsg Read(BinaryReader r)
    {
        int cells = r.ReadInt32(), crafters = r.ReadInt32();
        ushort asked = r.ReadUInt16();
        int most = r.ReadInt32(), n = r.ReadInt32();
        if (n < 0 || n > 100_000) throw new InvalidDataException("Zu viele Aufträge");
        var orders = new CraftOrderInfo[n];
        for (int i = 0; i < n; i++)
            orders[i] = new CraftOrderInfo(r.ReadInt32(), r.ReadUInt16(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadString());
        return new CraftStateMsg(cells, crafters, orders, asked, most);
    }

    public bool Equals(CraftStateMsg? o) => o is not null && Cells == o.Cells && Crafters == o.Crafters && Asked == o.Asked && Most == o.Most
        && Orders.AsSpan().SequenceEqual(o.Orders);

    public override int GetHashCode() => HashCode.Combine(Cells, Crafters, Orders.Length, Asked, Most);
}

/// <summary>Was die Fertiger am Lager gerade aus dem Vorrat herstellen können.</summary>
public sealed record CraftableMsg(ushort[] Items) : IMessage
{
    public MessageType Type => MessageType.Craftable;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Items.Length);
        foreach (ushort id in Items) w.Write(id);
    }

    public static CraftableMsg Read(BinaryReader r)
    {
        var items = new ushort[r.ReadUInt16()];
        for (int i = 0; i < items.Length; i++) items[i] = r.ReadUInt16();
        return new CraftableMsg(items);
    }
}
