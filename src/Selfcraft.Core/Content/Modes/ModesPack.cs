using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Help;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Modes (18): Welt und Modi: Kreativ und Zuschauen, Welteinstellungen, Lava, heiße Quellen, Blitzbrand. Baulisten: mechaniken.md K, items.md 13.1. Bereiche in docs/BEREICHE.md.
/// Gebaut: der Kreativmodus (GameServer.Modes.cs, GameClient.Modes.cs).
/// </summary>
public sealed class ModesPack : ContentPack
{
    public override ContentId Id => ContentId.Modes;

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r)
    {
        switch (kind)
        {
            case 0:
                var (mode, fly, speed) = ((GameMode)r.ReadByte(), (FlyMode)r.ReadByte(), r.ReadSingle());
                if (mode is not (GameMode.Survival or GameMode.Creative) || !Flying.Is(fly)) throw new InvalidDataException("Spielmodus unbekannt");
                return new ModeMsg(mode, fly, Flying.Clamp(speed));
            case 1:
                var (wish, pace) = ((FlyMode)r.ReadByte(), r.ReadSingle());
                if (!Flying.Is(wish)) throw new InvalidDataException("Flugart unbekannt");
                return new FlyMsg(wish, Flying.Clamp(pace));
            case 2:
                var (act, item) = ((CreativeAct)r.ReadByte(), r.ReadUInt16());
                if (act > CreativeAct.Trash) throw new InvalidDataException("Kreativinventar: unbekannt");
                return new CreativeMsg(act, item);
            default:
                return null;
        }
    }

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.ReceiveModes(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyModes(msg);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveModes(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadModes(player, data);

    public override IEnumerable<LexiconPage> Pages() => ModePages.All();
}
