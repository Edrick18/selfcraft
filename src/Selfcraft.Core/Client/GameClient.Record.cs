using Selfcraft.Core.Net;
using Selfcraft.Core.Players;

namespace Selfcraft.Core.Client;

/// <summary>Die eigene Statistik: Sie kommt nur auf Nachfrage.</summary>
public sealed partial class GameClient
{
    /// <summary>Der letzte Stand vom Server; null: noch nie gefragt.</summary>
    public PlayerRecord? Record { get; private set; }

    /// <summary>Steigt mit jeder Antwort.</summary>
    public int RecordVersion { get; private set; }

    public void AskRecord() => _conn.Send(new AskRecordMsg());
}
