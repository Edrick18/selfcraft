using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket 1 „Reiten und Fallen“ (docs/BEREICHE.md): Fallen für Landtiere (Content/Riding/Traps.cs), Zähmen, Reiten und Sattelzeug.</summary>
public sealed class RidingPack : ContentPack
{
    public override ContentId Id => ContentId.Riding;

    public override int TileCount => TrapTextures.Count + Tacks.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) =>
        index < TrapTextures.Count ? TrapTextures.Texel(index, x, y) : Tacks.Texel(index - TrapTextures.Count, x, y);

    private int TackTiles => FirstTile + TrapTextures.Count;

    public override IEnumerable<ItemDef> Items()
    {
        yield return new ItemDef(Tacks.Saddle, "saddle", "Sattel", TackTiles + Tacks.Icon);
        yield return new ItemDef(Tacks.Bridle, "bridle", "Zaumzeug", TackTiles + Tacks.Icon + 1);
        yield return new ItemDef(Tacks.Saddlebags, "saddlebags", "Satteltaschen", TackTiles + Tacks.Icon + 2);
        for (int d = 0; d < Tacks.Medals.Length; d++)
            yield return new ItemDef(Tacks.Medal(d), "medallion_" + d, $"Medaillon ({Tacks.Medals[d]})", TackTiles + Tacks.Bronze);
        yield return new ItemDef(Tacks.Flute, "bone_flute", "Knochenflöte", TackTiles + Tacks.Bone);
        yield return new ItemDef(Tacks.Pillion, "pillion", "Sozius-Sitz", TackTiles + Tacks.Icon);
        yield return new ItemDef(Tacks.SturdyPillion, "sturdy_pillion", "Fester Sozius-Sitz", TackTiles + Tacks.Dark);
    }

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Tacks.Form(id, TackTiles);

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var (trap, state) in Traps.All)
        {
            bool basket = trap == TrapKind.Basket;
            int tile = FirstTile + (basket ? TrapTextures.Weave : TrapTextures.Plank);
            ushort drop = state == Traps.Broken ? BlockIds.Air : Traps.EmptyOf(trap);
            yield return new BlockDef(Traps.Block(trap, state), Traps.Key(trap, state), Traps.Name(trap, state), RenderKind.Model, false,
                state == Traps.Broken ? 0.2f : basket ? 0.4f : 0.9f, drop, tile, tile, tile)
            {
                NeedsSupport = true, Interactable = true, Material = basket ? BlockMaterial.Plant : BlockMaterial.Wood,
                Box = basket ? ((byte)1, (byte)0, (byte)1, (byte)15, (byte)9, (byte)15) : ((byte)1, (byte)0, (byte)1, (byte)15, (byte)15, (byte)15),
            };
        }
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) =>
        Traps.Of(id) is { } t ? TrapModels.Build(t.Trap, t.State == TrapState.Full ? Traps.FullFrom + t.Prey : (int)t.State, FirstTile) : null;

    public override IEnumerable<Recipe> Recipes() => [.. Traps.Recipes(FirstRecipe), .. Tacks.Recipes(FirstRecipe + 20)];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [.. Traps.All.Where(t => t.State != Traps.Empty).Select(t => Traps.Block(t.Trap, t.State)), Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags,
            .. Enumerable.Range(0, Tacks.Medals.Length).Select(Tacks.Medal), Tacks.Pillion, Tacks.SturdyPillion, Curbs.Bridle]),
        (16, [Tacks.Flute]), // wie im Vorbild
    ];

    public override IEnumerable<ushort> WholeStacks() => [Traps.EmptyOf(TrapKind.Basket), Traps.EmptyOf(TrapKind.Crate)];

    public override string? Source(ushort id) => id == Tacks.Saddle ? "Legt man mit Rechtsklick auf einen halb zahmen oder zahmen Wapiti; ohne Sattel kein Reiten"
        : id == Tacks.Bridle ? "Legt man mit Rechtsklick auf ein Reittier; ohne Zaumzeug kein Reiten"
        : id == Curbs.Bridle ? "Zaumzeug für lange Ritte: einmal vorwärts, und das Tier läuft weiter, bis du bremst. Legt man mit Rechtsklick auf ein Reittier"
        : id == Tacks.Saddlebags ? "Hängt man mit Rechtsklick an ein gesatteltes Reittier: 16 Stapel reisen mit"
        : Tacks.MedalOf(id) >= 0 ? "Legt man mit Rechtsklick an die Stirn eines zahmen Reittiers: Es gehört dann dir und erscheint auf der Karte"
        : id == Tacks.Flute ? "Mit Rechtsklick geblasen ruft sie dein Reittier heran"
        : id == Tacks.Pillion || id == Tacks.SturdyPillion ? "Legt man mit Rechtsklick auf ein gesatteltes Reittier: Hinten kann jemand mitreiten"
        : Traps.Of(id) switch
    {
        { State: TrapState.Empty, Trap: TrapKind.Basket } => "Aufstellen, mit Körnern oder Gemüse beködern und weggehen: Kleine Tiere wie Hühner und Hasen gehen hinein",
        { State: TrapState.Empty } => "Aufstellen, mit Gemüse, Obst oder Fleisch beködern und weggehen: Jungtiere wie Kitze und Lämmer gehen hinein",
        { State: TrapState.Full } => "Ein gefangenes Tier: Mit Rechtsklick auf den Boden lässt du es frei, mit Umschalt stellst du die Falle ab. Nach einem Tag stirbt es",
        _ => null,
    };

    public override bool Explains(ushort id) => Tacks.Is(id) && !Tacks.IsLantern(id) || id == Tacks.Flute || Traps.Of(id) is { State: TrapState.Empty or TrapState.Full };

    public override IEnumerable<LexiconPage> Pages() => [.. TrapPages.All(), .. RidePages.All()];

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        PlaceTrapMsg.Number => PlaceTrapMsg.Read(r),
        ReleaseTrapMsg.Number => ReleaseTrapMsg.Read(r),
        MountUseMsg.Number => MountUseMsg.Read(r),
        MountMoveMsg.Number => MountMoveMsg.Read(r),
        MountLeaveMsg.Number => new MountLeaveMsg(),
        MountStateMsg.Number => MountStateMsg.Read(r),
        MountSeatMsg.Number => MountSeatMsg.Read(r),
        MountCallMsg.Number => new MountCallMsg(),
        MountMarkMsg.Number => MountMarkMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        switch (msg)
        {
            case PlaceTrapMsg p: server.PlaceSnare(player, p.Pos, p.Face); break;
            case ReleaseTrapMsg r: server.ReleaseSnare(player, r.Pos); break;
            case MountUseMsg u: server.UseMount(player, u.Entity, u.Sneak); break;
            case MountMoveMsg m: server.MountMoved(player, m); break;
            case MountLeaveMsg: server.Dismount(player); break;
            case MountCallMsg: server.CallMount(player); break;
        }
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyMounts(msg);

    public override void Tick(GameServer server)
    {
        server.TickSnares();
        server.TickMounts();
    }

    public override void PlayerLeaves(GameServer server, int player) => server.MountLeft(player);

    public override void PlayerDied(GameServer server, int player) => server.MountRiderDied(player);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseSnare(player, pos, block, sneak);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveRiding();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadRiding(data);
}
