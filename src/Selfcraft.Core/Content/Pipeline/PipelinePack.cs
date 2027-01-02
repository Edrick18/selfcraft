using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Pipeline (42): Flüssigkeiten im Lagersystem und Rohrpost. Kennungen in <see cref="PipeIds"/>, Regeln in <see cref="Scoops"/> und <see cref="Tubes"/>, Formen in
/// Models.Pipeline.cs, der Server in GameServer.Taps.cs und GameServer.Tubes.cs. Eigene Kacheln braucht es keine.
/// </summary>
public sealed partial class PipelinePack : ContentPack
{
    public override ContentId Id => ContentId.Pipeline;

    public override ushort FirstItem => PipeIds.FirstItem;
    public override ushort FirstBlock => PipeIds.First;
    public override int FirstRecipe => PipeIds.FirstRecipe;
    public override int FirstProbe => PipeIds.FirstProbe;
    public override int ItemSpan => PipeIds.EndItem - PipeIds.FirstItem;
    public override int BlockSpan => PipeIds.End - PipeIds.First;
    public override int RecipeSpan => PipeIds.Recipes;

    // ---------------- Dinge ----------------

    public override IEnumerable<ItemDef> Items()
    {
        int clear = GlassworksTiles.WallOf(0);
        yield return new(PipeIds.BottleFull, "bottle_full", "Volle Glasflasche", clear);
        yield return new(PipeIds.BottleMilk, "bottle_milk", "Glasflasche mit Milch", clear);
        yield return new(PipeIds.BottleJuice, "bottle_juice", "Glasflasche mit Saft", clear);
        yield return new(PipeIds.BottleWine, "bottle_wine", "Glasflasche mit Gegorenem", clear);
        yield return new(PipeIds.Granulate, "plastic_granulate", "Kunststoffgranulat", HousePack.Tile(HousePack.TilePlastic));
    }

    private static readonly (string Key, string Name)[] TapNames = [("barrel_link", "Fassanschluss"), ("liquid_intake", "Flüssigkeitseinlass"), ("liquid_outlet", "Flüssigkeitsauslass")];

    private static readonly (string Key, string Name)[] TubeNames = [("brass", "aus Messing"), ("glass", "aus Glas"), ("plastic", "aus Kunststoff")];

    public override IEnumerable<BlockDef> Blocks()
    {
        int brass = BlockRegistry.TileBrass, plastic = HousePack.Tile(HousePack.TilePlastic), pipe = BlockRegistry.TilePipe, oak = Clutter.Tile(Clutter.TileOak);
        for (int k = 0; k < PipeIds.TapKinds; k++)
            for (int face = 0; face < 6; face++)
            {
                ushort id = (ushort)(PipeIds.Taps + k * 6 + face);
                yield return new BlockDef(id, face == 0 ? TapNames[k].Key : $"{TapNames[k].Key}_{face}", TapNames[k].Name, RenderKind.Pipe, false, 0.3f, (ushort)(PipeIds.Taps + k * 6), pipe, pipe, pipe)
                    { Material = BlockMaterial.Wood, Interactable = k != (int)TapKind.Link };
            }
        for (int stuff = 0; stuff < PipeIds.TubeStuffs; stuff++)
            for (int way = 0; way < PipeIds.TubeWays; way++)
            {
                int tile = (TubeStuff)stuff switch { TubeStuff.Brass => brass, TubeStuff.Glass => GlassworksTiles.WallOf(0), _ => plastic };
                ushort item = PipeIds.TubeItem((TubeStuff)stuff);
                var (a, b) = PipeIds.Ways[way];
                int mask = 1 << a | 1 << b;
                byte Low(int plus, int minus) => (byte)((mask >> minus & 1) != 0 ? 0 : 3);
                byte High(int plus, int minus) => (byte)((mask >> plus & 1) != 0 ? 16 : 13);
                yield return new BlockDef((ushort)(item + way), way == 0 ? $"mail_tube_{TubeNames[stuff].Key}" : $"mail_tube_{TubeNames[stuff].Key}_{way}", $"Rohrpostrohr {TubeNames[stuff].Name}", RenderKind.Model, false,
                    stuff == (int)TubeStuff.Glass ? 0.3f : 0.6f, item, tile, tile, tile)
                    { Material = BlockMaterial.None, Box = (Low(0, 1), Low(2, 3), Low(4, 5), High(0, 1), High(2, 3), High(4, 5)) };
            }
        yield return new BlockDef(PipeIds.Switch, "mail_switch", "Rohrpostweiche aus Messing", RenderKind.Pipe, false, 0.8f, PipeIds.Switch, brass, brass, brass) { Material = BlockMaterial.None };
        yield return new BlockDef(PipeIds.PlasticSwitch, "mail_switch_plastic", "Rohrpostweiche aus Kunststoff", RenderKind.Pipe, false, 0.8f, PipeIds.PlasticSwitch, plastic, plastic, plastic) { Material = BlockMaterial.None };
        for (int i = 0; i < PipeIds.MachinesEnd - PipeIds.Sender; i++)
        {
            ushort id = (ushort)(PipeIds.Sender + i);
            int f = PipeIds.FacingOf(id);
            var (key, name) = PipeIds.IsSender(id) ? ("mail_sender", "Sendestation") : PipeIds.IsReceiver(id) ? ("mail_receiver", "Empfangsstation")
                : PipeIds.HasShaft(id) ? ("mail_blower", "Gebläse an der Welle") : PipeIds.IsOn(id) ? ("mail_blower_electric_on", "Elektrisches Gebläse") : ("mail_blower_electric", "Elektrisches Gebläse");
            bool station = PipeIds.IsStation(id);
            int tile = station ? oak : LeisureTiles.Tile(LeisureTiles.Iron);
            yield return new BlockDef(id, f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, false, station ? 1 : 1.5f, PipeIds.ItemOf(id), tile, tile, tile)
                { Material = station ? BlockMaterial.Wood : BlockMaterial.Stone, Interactable = station };
        }
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [PipeIds.BottleFull, PipeIds.BottleMilk, PipeIds.BottleJuice, PipeIds.BottleWine]),
        (4, [PipeIds.Sender, PipeIds.Receiver, PipeIds.Blower, PipeIds.ElectricBlower]),
        (16, [PipeIds.Link, PipeIds.Intake, PipeIds.Outlet, PipeIds.Switch, PipeIds.PlasticSwitch]),
        (32, [.. Enumerable.Range(0, PipeIds.TubeStuffs).Select(i => PipeIds.TubeItem((TubeStuff)i))]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [PipeIds.Granulate];

    /// <summary>In der Flasche hält es sich wie im Eimer und im Krug.</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        PipeIds.BottleMilk => (96, 96, 0),
        PipeIds.BottleJuice => (Drinks.JuiceHours, Drinks.SpoilHours, 0),
        PipeIds.BottleWine => (Drinks.CiderHours, Drinks.SpoilHours, 0),
        _ => null,
    };

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, gear = Grid.AnyGear, nails = Grid.AnyNails, sheet = ItemIds.BrassSheet, iron = ItemIds.IronPlate, copper = ItemIds.CopperPlate, leather = ItemIds.Leather,
            wire = ItemIds.CopperWire, screws = ItemIds.Screws, steel = ItemIds.SteelPlate, grains = PipeIds.Granulate;
        ushort brass = PipeIds.TubeItem(TubeStuff.Brass), glass = PipeIds.TubeItem(TubeStuff.Glass), plastic = PipeIds.TubeItem(TubeStuff.Plastic);
        static Recipe R(int n, ItemStack output, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(PipeIds.FirstRecipe + n, output, [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = parts.All(p => p.Count == 1) ? null : [.. parts.Select(p => p.Count)] };
        static ItemStack One(ushort id, int count = 1) => new(id, count);

        // Anschlüsse: der Fassanschluss zuerst, Ein- und Auslass daraus
        yield return R(0, One(PipeIds.Link, 2), "_#_/###/_T_", ToolKind.Hammer, (leather, 1), (copper, 1), (BlockIds.StoragePipe, 1), (copper, 1));
        yield return R(1, One(PipeIds.Intake), "_#_/###", ToolKind.None, (gear, 1), (ItemIds.BronzePlate, 1), (PipeIds.Link, 1), (nails, 1));
        yield return R(2, One(PipeIds.Outlet), "_#_/###", ToolKind.None, (ItemIds.Stick, 1), (sheet, 1), (PipeIds.Link, 1), (nails, 1));

        // Rohre und Weichen
        yield return R(10, One(brass, 6), "#_#/#_#/#T#", ToolKind.Hammer, (sheet, 1), (sheet, 1), (sheet, 1), (sheet, 1), (screws, 1), (screws, 1));
        yield return R(11, One(glass, 4), "#_#/#_#/#T#", ToolKind.Hammer, (ItemIds.Glass, 1), (ItemIds.Glass, 1), (ItemIds.Glass, 1), (ItemIds.Glass, 1), (sheet, 1), (sheet, 1));
        yield return R(12, One(plastic, 8), "#_#/#_#/#T#", ToolKind.Hammer, (grains, 1), (grains, 1), (grains, 1), (grains, 1), (grains, 1), (grains, 1));
        yield return R(13, One(PipeIds.Switch), "_#_/###/_#_", ToolKind.None, (brass, 1), (sheet, 1), (gear, 1), (sheet, 1), (brass, 1));
        yield return R(14, One(PipeIds.PlasticSwitch), "_#_/###/_#_", ToolKind.None, (plastic, 1), (grains, 1), (gear, 1), (grains, 1), (plastic, 1));

        // Geräte
        yield return R(20, One(PipeIds.Sender), "###/###/###", ToolKind.None, (board, 2), (brass, 1), (board, 2), (sheet, 1), (ItemIds.Glass, 1), (leather, 1), (board, 2), (screws, 2), (board, 2));
        yield return R(21, One(PipeIds.Receiver), "###/###/###", ToolKind.None, (board, 2), (brass, 1), (board, 2), (sheet, 1), (ItemIds.BronzePlate, 1), (leather, 2), (board, 2), (screws, 2), (board, 2));
        yield return R(22, One(PipeIds.Blower), "###/###/_#_", ToolKind.None, (iron, 1), (brass, 1), (iron, 1), (sheet, 2), (BlockIds.Axle, 1), (gear, 2), (iron, 1));
        yield return R(23, One(PipeIds.ElectricBlower), "###/###/_#_", ToolKind.None, (steel, 1), (brass, 1), (steel, 1), (sheet, 2), (BlockIds.ElectricMotor, 1), (wire, 2), (steel, 1));

        // Kunststoff: aus Kalk und Kohle wird Karbid, daraus mit Salz und Säure das Harz
        yield return R(30, One(grains, 8), "##/##", ToolKind.None, (ItemIds.Coal, 2), (ItemIds.Quicklime, 2), (ItemIds.Salt, 1), (Chemistry.ChemistryItems.BucketAcid, 1));
    }

    // ---------------- Formen und Verhalten ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        PipeSettingMsg.Number => PipeSettingMsg.Read(r),
        CapsulesMsg.Number => CapsulesMsg.Read(r),
        CapsulePaceMsg.Number => CapsulePaceMsg.Read(r),
        CapsulesGoneMsg.Number => CapsulesGoneMsg.Read(r),
        _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is PipeSettingMsg m) server.PipeSettings(player, m);
    }

    public override void Apply(GameClient client, ContentMsg msg) => client.ApplyPipeline(msg);

    public override void PlayerJoined(GameServer server, int player) => server.PostJoined(player);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseBottleAt(player, pos, block);

    /// <summary>Wie es klingt, darauf zu treten, es zu setzen und abzubauen.</summary>
    internal static SoundGround GroundOf(ushort id) => PipeIds.IsTap(id) || PipeIds.IsStation(id) ? SoundGround.Wood : PipeIds.IsTube(id) && PipeIds.StuffOf(id) == TubeStuff.Glass ? SoundGround.Glass : SoundGround.Metal;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.PipelineBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.PipelineItem(id);
}
