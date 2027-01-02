using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Travel (43): Heißluftballon (<see cref="Balloon"/>), Schlittschuhe und Ski (<see cref="Skimming"/>). Ein Ballon ist kein Block und kein Wesen, sondern ein eigenes
/// Ding der Welt wie die Fahrzeuge der Seilbahn; Schlittschuhe und Ski liegen im Feld der Schuhe.
/// </summary>
public sealed partial class TravelPack : ContentPack
{
    public override ContentId Id => ContentId.Travel;
    public override ushort FirstItem => TravelIds.FirstItem;
    public override int ItemSpan => TravelIds.EndItem - TravelIds.FirstItem;
    public override int FirstRecipe => TravelIds.FirstRecipe;
    public override int RecipeSpan => TravelIds.Recipes;
    public override int FirstProbe => TravelIds.FirstProbe;

    /// <summary>Das Paket hat keine Blöcke.</summary>
    public override int BlockSpan => 0;

    // ---------------- Kacheln ----------------

    public const int Wicker = 0, Rim = 1, Linen = 2, Silk = 3, Jute = 4, Bone = 5, Steel = 6, Fell = 7, Ash = 8, Leather = 9, Iron = 10, Rope = 11, Ember = 12, Shade = 13, Lacquer = 14;

    public override int TileCount => 15;

    public static int Tile(int k) => ContentPacks.Of(ContentId.Travel).FirstTile + k;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        static double Noise(int seed, int x, int y)
        {
            uint h = (uint)(seed * 374761393 + (x & 31) * 668265263 + (y & 31) * 2147483647);
            h = (h ^ h >> 13) * 1274126177;
            return ((h ^ h >> 16) & 1023) / 1023.0 - 0.5;
        }
        static (byte, byte, byte, byte) Rgb(double r, double g, double b) =>
            ((byte)System.Math.Clamp(r, 0, 255), (byte)System.Math.Clamp(g, 0, 255), (byte)System.Math.Clamp(b, 0, 255), 255);
        double n = Noise(index + 3, x, y), soft = (Noise(index + 11, x / 4, y / 4) + Noise(index + 19, x / 8, y / 8)) * 0.6;
        switch (index)
        {
            case Wicker: // Weiden über und unter den Staken, jede Rute mit hellem Rücken
            {
                int row = y / 4, over = (x / 8 + row) % 2;
                double back = System.Math.Sin((y % 4 + 0.5) / 4 * System.Math.PI), bend = System.Math.Sin((x % 8 + 0.5) / 8 * System.Math.PI), rod = Noise(61, x / 8, row) * 16;
                double lit = (over == 0 ? 0.62 + 0.38 * bend : 0.42 + 0.2 * (1 - bend)) * (0.55 + 0.45 * back);
                return Rgb(214 * lit + rod + n * 12, 166 * lit + rod * 0.8 + n * 11, 102 * lit + rod * 0.5 + n * 8);
            }
            case Rim: return Rgb(128 + soft * 20 + n * 16, 92 + soft * 16 + n * 14, 52 + soft * 10 + n * 10);
            case Linen or Jute: // Leinwandbindung
            {
                int cell = index == Linen ? 2 : 4;
                bool up = (x / cell + y / cell) % 2 == 0;
                double k = (up ? 1 : 0.9) + soft * 0.06 + n * 0.05;
                return index == Linen ? Rgb(222 * k, 211 * k, 184 * k) : Rgb(166 * k, 138 * k, 94 * k);
            }
            case Silk: // feiner Glanz in schrägen Bahnen
            {
                double sheen = System.Math.Sin((x + y * 2) / 32.0 * 2 * System.Math.PI) * 7 + n * 4;
                return Rgb(236 + sheen, 226 + sheen, 202 + sheen);
            }
            case Bone: return Rgb(224 + soft * 18 + n * 10, 212 + soft * 20 + n * 10, 182 + soft * 24 + n * 10);
            case Steel: return Rgb(172 + Noise(31, x, y / 8) * 34 + n * 6, 178 + Noise(31, x, y / 8) * 34 + n * 6, 186 + Noise(31, x, y / 8) * 34 + n * 6);
            case Fell: // kurze Haare, alle nach hinten
            {
                double hair = Noise(37, x, y / 6) * 46;
                return Rgb(174 + hair + soft * 18, 156 + hair + soft * 18, 126 + hair * 0.9 + soft * 16);
            }
            case Ash: // helles Eschenholz mit gestreckter Maserung
            {
                double grain = Noise(43, x / 2, y / 16) * 26 + Noise(47, x, y / 10) * 14;
                return Rgb(196 + grain + n * 5, 160 + grain + n * 5, 108 + grain * 0.8 + n * 5);
            }
            case Leather: return Rgb(112 + soft * 22 + n * 12, 72 + soft * 16 + n * 9, 42 + soft * 10 + n * 7);
            case Iron:
            {
                double dent = Noise(23, x / 3, y / 3) * 18;
                return Rgb(70 + dent + n * 10, 70 + dent + n * 10, 74 + dent + n * 10);
            }
            case Rope:
            {
                double round = System.Math.Sin(((x + y) % 8 + 0.5) / 8 * System.Math.PI), fibre = Noise(41, (x - y) & 31, (x + y) / 8 & 31);
                return Rgb(118 + round * 88 + n * 16 + fibre * 22, 98 + round * 80 + n * 15 + fibre * 20, 66 + round * 62 + n * 12 + fibre * 16);
            }
            case Ember: // glühende Kohlen mit Aschehaut
            {
                double hot = System.Math.Clamp(0.55 + Noise(53, x / 4, y / 4) * 1.3 + n * 0.3, 0, 1);
                return Rgb(70 + hot * 185, 34 + hot * hot * 130, 24 + hot * hot * hot * 46);
            }
            case Shade: return Rgb(44 + n * 14, 35 + n * 11, 27 + n * 9);
            default: // dunkelrot gebeiztes Holz unter Lack
            {
                double grain = Noise(43, x / 2, y / 16) * 18 + Noise(47, x, y / 10) * 8;
                return Rgb(122 + grain, 38 + grain * 0.6, 32 + grain * 0.5);
            }
        }
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Haltbarkeit in Abnutzungspunkten wie bei Kleidung; die Wärme entspricht dem Schuh, der in der Bindung steckt.</summary>
    private ItemDef Gear(ushort id, string key, string name, int tile, float warmth) => new(id, key, name, FirstTile + tile, Armor: new(ArmorPiece.Boots, 0, 400, Warmth: warmth));

    public override IEnumerable<ItemDef> Items() =>
    [
        new(TravelIds.Basket, "balloon_basket", "Ballonkorb", FirstTile + Wicker),
        new(TravelIds.Burner, "balloon_burner", "Ballonbrenner", FirstTile + Iron),
        new(TravelIds.LinenEnvelope, "balloon_linen", "Ballonhülle aus Leinen", FirstTile + Linen),
        new(TravelIds.SilkEnvelope, "balloon_silk", "Ballonhülle aus Seide", FirstTile + Silk),
        new(TravelIds.Sandbag, "balloon_sandbag", "Sandsack", FirstTile + Jute),
        new(TravelIds.Anchor, "balloon_anchor", "Ballonanker", FirstTile + Iron),
        Gear(TravelIds.BoneSkates, "bone_skates", "Knochenkufen", Bone, 3),
        Gear(TravelIds.IronSkates, "iron_skates", "Eisenkufen", Steel, 4),
        Gear(TravelIds.WoodSkis, "wooden_skis", "Holzski", Ash, 5),
        Gear(TravelIds.WoodSkisSkins, "wooden_skis_skins", "Holzski mit Fellen", Fell, 5),
        Gear(TravelIds.SteelSkis, "steel_skis", "Stahlkantenski", Lacquer, 5),
        Gear(TravelIds.SteelSkisSkins, "steel_skis_skins", "Stahlkantenski mit Fellen", Fell, 5),
        new(TravelIds.Poles, "ski_poles", "Skistöcke", FirstTile + Ash),
        new(TravelIds.Skins, "climbing_skins", "Steigfelle", FirstTile + Fell),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.TravelItem(id);

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [TravelIds.Basket, TravelIds.Burner, TravelIds.LinenEnvelope, TravelIds.SilkEnvelope, TravelIds.Anchor, TravelIds.Poles]),
        (4, [TravelIds.Skins]),
        (16, [TravelIds.Sandbag]),
    ];

    // ---------------- Rezepte ----------------

    private static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
        new(TravelIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public override IEnumerable<Recipe> Recipes()
    {
        ushort iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel), board = Core.Items.Recipes.AnyBoard, rope = ItemIds.Rope, leather = ItemIds.Leather, cord = ItemIds.Cordage;
        yield return R(0, TravelIds.Basket, 1, "#_#/###", (ItemIds.ReedStalk, 8), (ItemIds.ReedStalk, 8), (rope, 2), (board, 6), (rope, 2));
        yield return R(1, TravelIds.Burner, 1, "_#_/###", (ItemIds.Flint, 1), (ItemIds.IronPlate, 2), (leather, 2), (ItemIds.IronPlate, 2));
        yield return R(2, TravelIds.LinenEnvelope, 1, "###/_#_", (ItemIds.Linen, 8), (ItemIds.Linen, 8), (ItemIds.Linen, 8), (rope, 6));
        yield return R(3, TravelIds.SilkEnvelope, 1, "###/_#_", (DyeingIds.SilkCloth, 5), (DyeingIds.SilkCloth, 5), (DyeingIds.SilkCloth, 5), (rope, 6));
        yield return R(4, TravelIds.Sandbag, 2, "#/#/#", (cord, 1), (BlockIds.Sand, 2), (ItemIds.Linen, 1));
        yield return R(5, TravelIds.Anchor, 1, "_#/##", (rope, 6), (iron, 2), (iron, 2));
        yield return R(10, TravelIds.BoneSkates, 1, "###/_#_", (leather, 1), (cord, 2), (leather, 1), (ItemIds.Bone, 2));
        yield return R(11, TravelIds.IronSkates, 1, "###/#_#", (leather, 1), (board, 2), (leather, 1), (iron, 1), (iron, 1));
        yield return R(12, TravelIds.WoodSkis, 1, "#_#/###", (board, 2), (board, 2), (leather, 1), (cord, 2), (leather, 1));
        yield return R(13, TravelIds.WoodSkisSkins, 1, "#/#", (TravelIds.WoodSkis, 1), (TravelIds.Skins, 1));
        yield return R(14, TravelIds.SteelSkis, 1, "###", (steel, 1), (TravelIds.WoodSkis, 1), (steel, 1));
        yield return R(15, TravelIds.SteelSkisSkins, 1, "#/#", (TravelIds.SteelSkis, 1), (TravelIds.Skins, 1));
        yield return R(16, TravelIds.Poles, 1, "#_#/#_#", (leather, 1), (leather, 1), (ItemIds.Stick, 2), (ItemIds.Stick, 2));
        yield return R(17, TravelIds.Skins, 1, "#_#/_#_", (ItemIds.Hide, 1), (ItemIds.Hide, 1), (ItemIds.Resin, 1));
    }

    // ---------------- Nachrichten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        BalloonActMsg.Number => BalloonActMsg.Read(r),
        BalloonMsg.Number => BalloonMsg.Read(r),
        BalloonGoneMsg.Number => BalloonGoneMsg.Read(r),
        SkinsMsg.Number => new SkinsMsg(),
        SpillMsg.Number => SpillMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        switch (msg)
        {
            case BalloonActMsg act: server.BalloonAction(player, act); break;
            case SkinsMsg: server.SwapSkins(player); break;
            case SpillMsg m: server.Spill(player, m.Speed); break;
        }
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyTravel(msg);

    // ---------------- Server ----------------

    public override void Tick(GameServer server) => server.TickBalloons();

    public override void PlayerJoined(GameServer server, int player) => server.BalloonsJoined(player);

    public override void PlayerLeaves(GameServer server, int player) => server.BalloonsLeft(player);

    public override void PlayerDied(GameServer server, int player) => server.BalloonsDied(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveBalloons();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadBalloons(data);

    public override JsonNode? SavePlayer(GameServer server, int player) => server.SaveAloft(player);

    public override void LoadPlayer(GameServer server, int player, JsonElement data) => server.LoadAloft(player, data);
}
