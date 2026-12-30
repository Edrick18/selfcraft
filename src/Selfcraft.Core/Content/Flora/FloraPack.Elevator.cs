using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Content;

// Aufzug (World/Meadow.Elevator.cs): Takt, Nachrichten und Spielstand
public sealed partial class FloraPack
{
    public override void Tick(GameServer server) => server.TickElevators();

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        ElevatorMsg.Number => ElevatorMsg.Read(r),
        ElevatorGoneMsg.Number => ElevatorGoneMsg.Read(r),
        ElevatorUseMsg.Number => ElevatorUseMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is ElevatorUseMsg use) server.PullElevator(player, use);
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyElevator(msg);

    public override void PlayerJoined(GameServer server, int player) => server.ElevatorsFor(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveElevators();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadElevators(data);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveElevatorRider(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadElevatorRider(player, data);
}
