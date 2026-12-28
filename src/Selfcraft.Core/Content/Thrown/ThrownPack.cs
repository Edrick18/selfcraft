using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wurfwaffen und Fahrt (Vintage Story): Schleuder, Bienengranate, Schneebälle, Strohpuppe, Steinanker und Webleinen.</summary>
public sealed class ThrownPack : ContentPack
{
    public override ContentId Id => ContentId.Thrown;

    public override int TileCount => ThrownForms.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ThrownForms.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items()
    {
        yield return new ItemDef(ThrownItems.Sling, "sling", "Schleuder", FirstTile + ThrownForms.Leather,
            Tool: new ToolInfo(ToolKind.None, 1, ThrownItems.SlingDurability, ItemRegistry.FistDamage));
        yield return new ItemDef(ThrownItems.BeenadeOpen, "beenade_open", "Leere Bienengranate", FirstTile + ThrownForms.Clay);
        yield return new ItemDef(ThrownItems.Beenade, "beenade", "Bienengranate", FirstTile + ThrownForms.Bees);
        yield return new ItemDef(ThrownItems.Snowball, "snowball", "Schneeball", FirstTile + ThrownForms.Snow);
        yield return new ItemDef(ThrownItems.StoneSnowball, "stone_snowball", "Schneeball mit Stein", FirstTile + ThrownForms.Stone);
        yield return new ItemDef(ThrownItems.SnowGrenade, "snow_grenade", "Schneegranate", FirstTile + ThrownForms.Snow);
        yield return new ItemDef(ThrownItems.StrawDummy, "straw_dummy", "Strohpuppe", FirstTile + ThrownForms.Straw);
        yield return new ItemDef(ThrownItems.StoneAnchor, "stone_anchor", "Steinanker", FirstTile + ThrownForms.Rock);
        yield return new ItemDef(ThrownItems.Ratlines, "ratlines", "Webleinen", FirstTile + ThrownForms.Rope);
    }

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => ThrownForms.Form(id, FirstTile);

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort rope = ItemIds.Rope, reed = ItemIds.ReedStalk, clay = global::Selfcraft.Core.Items.Recipes.AnyClay, grass = ItemIds.DryGrass;
        yield return new Recipe(FirstRecipe, new ItemStack(ThrownItems.Sling, 1), [rope, ItemIds.Linen]) { Shape = "#/#" };
        yield return new Recipe(FirstRecipe + 1, new ItemStack(ThrownItems.Sling, 1), [rope, ItemIds.Leather]) { Shape = "#/#" };
        yield return new Recipe(FirstRecipe + 2, new ItemStack(ThrownItems.BeenadeOpen, 1), [reed, reed, reed, ItemIds.Honeycomb, reed, clay, ItemIds.Bowl, clay])
        { Shape = "#_#/###/###" };
        yield return new Recipe(FirstRecipe + 3, new ItemStack(ThrownItems.Snowball, 1), [ItemIds.Snow]);
        yield return new Recipe(FirstRecipe + 4, new ItemStack(ThrownItems.StoneSnowball, 1), [ItemIds.StoneChunk, ThrownItems.Snowball]);
        yield return new Recipe(FirstRecipe + 5, new ItemStack(ThrownItems.SnowGrenade, 1), [ThrownItems.Beenade, ThrownItems.Snowball]);
        yield return new Recipe(FirstRecipe + 6, new ItemStack(ThrownItems.StrawDummy, 1), [grass, grass, ItemIds.Stick]) { Shape = "#/#/#", Amounts = [8, 8, 1] };
        yield return new Recipe(FirstRecipe + 7, new ItemStack(ThrownItems.Ratlines, 1), [rope, rope, rope, rope, rope, rope, rope])
        { Shape = "#_#/###/#_#", Amounts = [2, 2, 2, 2, 2, 2, 2] };
        for (int i = 0; i < Rocks.All.Length; i++) // jedes Gestein gibt den Steinanker
            yield return new Recipe(FirstRecipe + 10 + i, new ItemStack(ThrownItems.StoneAnchor, 1), [rope, rope, Rocks.All[i], rope, ItemIds.Firewood, rope], ToolKind.Hammer)
            { More = [ToolKind.Chisel], Shape = "T##/T##/_##", Amounts = [3, 3, 1, 3, 2, 3] };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [ThrownItems.StrawDummy, ThrownItems.StoneAnchor]),
        (2, [ThrownItems.Ratlines]),
        (4, [ThrownItems.BeenadeOpen, ThrownItems.Beenade]),
        (8, [ThrownItems.Snowball, ThrownItems.StoneSnowball, ThrownItems.SnowGrenade]),
    ];

    public override string? Source(ushort id) =>
        id == ThrownItems.Sling ? "Aus einem Seil und Leinen oder Leder: schleudert lose Steine aus dem Gepäck"
        : id == ThrownItems.BeenadeOpen ? "Aus Schilf, Ton, einer Honigwabe und einer Schale; mit ihr an einem Bienenkorb mit Volk fängt man die Bienen"
        : id == ThrownItems.Beenade ? "Eine leere Bienengranate an einem Bienenkorb mit Volk füllen; geworfen lässt sie das Volk los"
        : id == ThrownItems.Snowball ? "Aus Schnee geformt; Schnee sammelt man mit der Schaufel"
        : id == ThrownItems.StoneSnowball ? "Ein Stein in einem Schneeball"
        : id == ThrownItems.SnowGrenade ? "Ein Schneeball um eine volle Bienengranate"
        : id == ThrownItems.StrawDummy ? "Aus Trockengras und einem Stock: zum Üben mit Waffen"
        : id == ThrownItems.StoneAnchor ? "Aus einem Gesteinsblock, Seilen und Feuerholz mit dem Meißel; für das Segelboot"
        : id == ThrownItems.Ratlines ? "Aus Seilen geknüpft; für den Mast des Segelboots"
        : null;

    public override bool Explains(ushort id) => Source(id) is not null;

    public override IEnumerable<LexiconPage> Pages() => ThrownPages.All();

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        PlaceDummyMsg.Number => PlaceDummyMsg.Read(r),
        TakeDummyMsg.Number => TakeDummyMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is PlaceDummyMsg place) server.PlaceDummy(player, place.On);
        else if (msg is TakeDummyMsg take) server.TakeDummy(player, take.Entity);
    }

    public override void Tick(GameServer server) => server.TickThrown();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.CatchBees(player, pos, block);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveDummies();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadDummies(data);
}
