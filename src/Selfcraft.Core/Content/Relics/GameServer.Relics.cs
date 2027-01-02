using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Relics am Server: Fossilien freilegen und herausnehmen, versunkene Kisten öffnen, Wandstücke und Skelettteile setzen.</summary>
public sealed partial class GameServer
{
    /// <summary>Angefangene Arbeit an einem Fossil. Wird nicht gespeichert; die erreichte Stufe steht im Block.</summary>
    private readonly Dictionary<BlockPos, int> _fossilStrokes = new();

    internal bool UseRelics(int player, BlockPos pos, ushort block)
    {
        if (PlayerById(player) is not { } s) return false;
        if (RelicIds.IsShutSeaChest(block)) return OpenSeaChest(s, pos, block);
        return RelicIds.IsFossil(block) && WorkFossil(s, pos, block);
    }

    // ---------------- Fossilien ----------------

    private bool WorkFossil(PlayerSession s, BlockPos pos, ushort block)
    {
        var stage = RelicIds.StageOf(block);
        ushort held = s.Inventory.SelectedStack.Id;
        bool chisel = ItemRegistry.Tool(held)?.Kind == ToolKind.Chisel, brush = held == RelicIds.Brush;
        if (!chisel && !brush && stage != FossilStage.Clean) return false;
        if (!ClaimAllows(s, pos, ClaimRight.All)) return true;
        if (Reinforced(pos)) return Reply(s, "Der Block ist verstärkt.");
        if (stage == FossilStage.Clean) return TakeFossil(s, pos, block);
        if (chisel)
        {
            if (stage == FossilStage.Dusty) return true; // mehr Meißel schadet nur; der Pinsel ist dran
            if (ItemRegistry.Tool(s.OffHand.Id)?.Kind != ToolKind.Hammer) return Reply(s, "Zum Meißeln fehlt ein Hammer in der Nebenhand.");
            EmitSound(Sound.Chisel, pos.Center);
            WearChiselTools(s);
        }
        else
        {
            if (stage != FossilStage.Dusty) return Reply(s, "Hier sitzt noch Stein, den löst der Meißel.");
            EmitSound(Sound.Salve, pos.Center, 0.8f, 1.5f);
            WearSelected(s);
        }
        int done = _fossilStrokes.GetValueOrDefault(pos) + 1;
        if (done < (chisel ? Fossils.ChiselStrokes : Fossils.BrushStrokes)) _fossilStrokes[pos] = done;
        else
        {
            _fossilStrokes.Remove(pos);
            SetSteamBlock(pos, RelicIds.WithStage(block, stage + 1));
        }
        SendInventory(s);
        return true;
    }

    private bool TakeFossil(PlayerSession s, BlockPos pos, ushort block)
    {
        ushort piece = Fossils.PieceAt(Generator, pos, RelicIds.FamilyOf(block));
        SetSteamBlock(pos, BlockIds.Air);
        DropStanding(pos, block);
        EmitPut(piece, pos.Center, taken: true);
        GiveOrDrop(s, new ItemStack(piece, 1), pos.Center, send: false);
        SendInventory(s);
        return true;
    }

    // ---------------- Kisten am Meeresgrund ----------------

    /// <summary>Epoche und Güte stehen nicht im Block: das Wrack, in dem sie liegt, kennt sie.</summary>
    private ItemStack[] SeaChestLoot(BlockPos pos)
    {
        var wreck = Generator.Structures.PlanAt(pos.X, pos.Z);
        bool rich = Gen.Hashing.Unit(Generator.Seed + 44200, pos.X, pos.Y, pos.Z) < 0.35;
        return Loot.Fill(wreck?.Epoch ?? Epoch.Stone, rich, Generator.Seed, pos);
    }

    private bool OpenSeaChest(PlayerSession s, BlockPos pos, ushort block)
    {
        if (!ClaimAllows(s, pos, ClaimRight.All)) return true;
        SetSteamBlock(pos, (ushort)(block - RelicIds.SeaChest + RelicIds.SeaChestOpen));
        EmitSound(Sound.Lid, pos.Center, 0.9f, 0.75f);
        foreach (var stack in SeaChestLoot(pos))
            if (!stack.IsEmpty) GiveOrDrop(s, stack, pos.Center, send: false);
        SendInventory(s);
        return true;
    }

    /// <summary>Zerschlagen, ohne geöffnet worden zu sein: Die Beute treibt heraus.</summary>
    private void DropSeaChestLoot(BlockPos pos, ushort block)
    {
        _fossilStrokes.Remove(pos);
        if (!RelicIds.IsShutSeaChest(block)) return;
        foreach (var stack in SeaChestLoot(pos))
            if (!stack.IsEmpty) DropFromBlock(pos, stack);
    }

    // ---------------- Setzen ----------------

    /// <summary>Wandstücke an die angeklickte Wand, sonst an die in Blickrichtung; Skelettteile passend zum Nachbarteil.</summary>
    private ushort? RelicPlaceFor(BlockPos pos, ushort item, int look, byte face, out string refusal)
    {
        refusal = "";
        if (RelicIds.IsPart(item)) return RelicIds.PartId(RelicIds.PartOf(item), Fossils.FacingFor(_world.GetBlock, pos, RelicIds.PartOf(item), look));
        int facing = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        ushort id = (ushort)(RelicIds.FacingBase(item) + facing);
        if (RelicHolds(pos, id)) return id;
        refusal = "Das Fossil braucht eine Wand.";
        return null;
    }

    private bool RelicHolds(BlockPos pos, ushort id)
    {
        int facing = RelicIds.FacingOf(id);
        var (x, z) = Facings.Dir(facing);
        var wall = pos.Offset(x, 0, z);
        ushort behind = _world.GetBlock(wall);
        byte side = facing switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return BlockRegistry.IsOpaque(behind) || Shapes.FaceFull(behind, side) || ChiseledSideHolds(wall, facing);
    }

    /// <summary>Nach jedem Entfernen: Wandstücke an dieser Wand fallen herunter.</summary>
    private void DropRelicsFrom(BlockPos pos)
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = pos.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            if (!RelicIds.IsWall(id) || RelicIds.FacingOf(id) != facing || RelicHolds(at, id)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropFromBlock(at, new ItemStack(RelicIds.ItemOf(id), 1));
        }
    }
}
