using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Teil „Monster“ des Pakets Wildlife: Beute, Geräte daraus und Trophäen (MonsterLoot.cs).
public sealed partial class WildlifePack
{
    public override string? Uses(ushort id) => MonsterLoot.TrophyKind(id) is not null ? "Schmuck: an die Geweihhalterung oder auf den Boden." : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => id is MonsterLoot.Caltrops or MonsterLoot.LureUrn ? Models.LootForm(id) : null;

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == UseLootMsg.Number ? UseLootMsg.Read(r) : null;

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is UseLootMsg use) server.UseLoot(player, use);
    }

    public override void PlayerLeaves(GameServer server, int player) => server.LootPlayerLeaves(player);

    public override void PlayerDied(GameServer server, int player) => server.LootPlayerLeaves(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveLoot();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadLoot(data);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveLootPlayer(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadLootPlayer(player, data);
}

/// <summary>Der Spieler benutzt das Beutegerät in seiner Hand; angeschaut hat er dabei vielleicht einen Block und dessen Seite (sonst 255).</summary>
public sealed record UseLootMsg(BlockPos At, byte Face) : ContentMsg
{
    public const byte Number = 0, NoFace = 255;

    public override ContentId Pack => ContentId.Wildlife;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(At.X);
        w.Write(At.Y);
        w.Write(At.Z);
        w.Write(Face);
    }

    public static UseLootMsg Read(BinaryReader r) => new(new BlockPos(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), r.ReadByte());
}
