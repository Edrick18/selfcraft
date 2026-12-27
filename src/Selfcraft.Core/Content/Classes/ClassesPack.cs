using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Classes (17): Figurenklassen mit Vor- und Nachteilen wie in Vintage Story (Baulisten: mechaniken.md 1.5). Alles Weitere in Content/Classes.
/// </summary>
public sealed class ClassesPack : ContentPack
{
    public override ContentId Id => ContentId.Classes;

    /// <summary>Fläche und Schneide der Wächterwaffen (dunkles, angelaufenes Eisen) und das Bild der Klinge im Fach.</summary>
    public override int TileCount => 3;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ClassTiles.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items()
    {
        // Vintage Story: blade-blackguard-iron Angriff 5,25, Haltbarkeit 1100; shield-blackguard 5,5 gegen Schläge, 12 gegen Geschosse, 400
        yield return new ItemDef(ItemIds.GuardBlade, "guard_blade", "Wächterklinge", FirstTile + ClassTiles.BladeIcon,
            Tool: new ToolInfo(ToolKind.Sword, 5, 1100, 5.25f, Tier: 4) { Blow = new(0, 2.5, 0.77, 0.27) });
        yield return new ItemDef(ItemIds.GuardShield, "guard_shield", "Wächterschild", FirstTile + ClassTiles.Surface,
            Shield: new ShieldInfo(ShieldSize.Round, Metal.Iron, 5.5f, 12, 400, 0.85f));
    }

    public override IEnumerable<Recipe> Recipes() => ClassRecipes.All();

    public override string? Source(ushort id) => id is ItemIds.GuardBlade or ItemIds.GuardShield ? "Aus Eisenblechen; nur der Wächter kann sie fertigen." : null;

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r)
    {
        switch (kind)
        {
            case 0:
                var (chosen, choosing) = ((ClassId)r.ReadByte(), r.ReadBoolean());
                if (!CharacterClasses.Is(chosen)) throw new InvalidDataException("Klasse unbekannt");
                return new ClassMsg(chosen, choosing);
            case 1:
                var wish = (ClassId)r.ReadByte();
                if (!CharacterClasses.Is(wish)) throw new InvalidDataException("Klasse unbekannt");
                return new ChooseClassMsg(wish);
            default:
                return null;
        }
    }

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.ReceiveClasses(player, msg);

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyClasses(msg);

    public override void PlayerJoined(GameServer server, int player) => server.JoinClasses(player);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveClasses(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadClasses(player, data);

    public override IEnumerable<LexiconPage> Pages() => ClassPages.All();
}
