using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Modes (18): Welt und Modi: Kreativ und Zuschauen, Welteinstellungen, Lava, heiße Quellen, Blitzbrand. Baulisten: mechaniken.md K, items.md 13.1. Bereiche in docs/BEREICHE.md.
/// Gebaut: Kreativ- und Zuschauermodus (GameServer.Modes.cs, GameClient.Modes.cs), Lava, heiße Quellen (GameServer.Geothermal.cs,
/// TerrainGenerator.Geothermal.cs), Blitze mit Brand und Blitzableiter (GameServer.Lightning.cs). Die Welteinstellungen stehen in WorldRules.cs.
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
                if (mode is not (GameMode.Survival or GameMode.Creative or GameMode.Spectator) || !Flying.Is(fly)) throw new InvalidDataException("Spielmodus unbekannt");
                return new ModeMsg(mode, fly, Flying.Clamp(speed));
            case 1:
                var (wish, pace) = ((FlyMode)r.ReadByte(), r.ReadSingle());
                if (!Flying.Is(wish)) throw new InvalidDataException("Flugart unbekannt");
                return new FlyMsg(wish, Flying.Clamp(pace));
            case 2:
                var (act, item) = ((CreativeAct)r.ReadByte(), r.ReadUInt16());
                if (act > CreativeAct.Trash) throw new InvalidDataException("Kreativinventar: unbekannt");
                return new CreativeMsg(act, item);
            case 3:
                return new HiddenMsg(r.ReadInt32(), r.ReadBoolean());
            case 4:
                var at = new Vec3d(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
                if (!double.IsFinite(at.X) || !double.IsFinite(at.Y) || !double.IsFinite(at.Z)) throw new InvalidDataException("Blitz: unbekannter Ort");
                return new LightningMsg(at);
            case 5: return BuildMsg.Read(r); // Bauwerkzeuge (BuildTools/)
            case 6: return BuildStateMsg.Read(r);
            case 7: return BuildDataMsg.Read(r);
            case 8: return TemplateMsg.Read(r);
            case 9: return DamageLogMsg.Read(r);
            default:
                return null;
        }
    }

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.ReceiveModes(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyModes(msg);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveModes(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadModes(player, data);

    public override IEnumerable<LexiconPage> Pages() => ModePages.All();

    public override int TileCount => ModeBlocks.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ModeBlocks.Texel(index, x, y);

    public override IEnumerable<BlockDef> Blocks() => ModeBlocks.Blocks(FirstTile);

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => ModeBlocks.Model(id, FirstTile);

    public override IEnumerable<Recipe> Recipes() => ModeBlocks.Recipes(FirstRecipe);

    /// <summary>Der Fluchtstab liegt im Bereich der Bauwerkzeuge (docs/BEREICHE.md).</summary>
    public override ushort FirstItem => PoleItems.FirstItem;

    public override int ItemSpan => PoleItems.EndItem - PoleItems.FirstItem;

    public override IEnumerable<ItemDef> Items() => PoleItems.Defs();

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(1, [PoleItems.Pole])];

    public override string? Source(ushort id) => id switch
    {
        PoleItems.Pole => "Nur im Kreativinventar. Wählt Bereiche aus und baut sie um.",
        ModeBlocks.Sinter or ModeBlocks.Mat => "Am Rand heißer Quellen.",
        ModeBlocks.Rod => "Drei Kupferbarren übereinander im Herstellraster. Hoch oben aufgestellt zieht er Blitze an.",
        _ => null,
    };

    public override bool Explains(ushort id) => id is ModeBlocks.Rod or PoleItems.Pole;

    /// <summary>Der Blitzableiter stapelt wie in Vintage Story zu 64.</summary>
    public override System.Collections.Generic.IEnumerable<ushort> WholeStacks() => [ModeBlocks.Rod];

    public override void Tick(GameServer server) => server.TickModes();

    public override void PlayerJoined(GameServer server, int player) => server.ModesJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.BuildLeft(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveModesWorld();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadModesWorld(data);
}
