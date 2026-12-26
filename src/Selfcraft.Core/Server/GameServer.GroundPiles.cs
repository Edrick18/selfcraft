using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Dinge auf den Boden legen (<see cref="GroundPiles"/>): Umschalt und Rechtsklick legt etwas hin oder dazu, Rechtsklick nimmt es wieder auf, mit Strg
/// jeweils mehr auf einmal. Einzelnes kommt in das Viertel, auf das man zeigt; lange Werkzeuge lehnen an der Wand, auf die man zeigt. Ein voller Haufen
/// wächst nach oben weiter, und genommen wird dann von oben. Verliert Liegendes seinen Halt, rutscht es als Ganzes nach unten.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So hoch wächst ein Turm aus Haufen mit einem Klick auf den untersten.</summary>
    private const int PileTower = 4;

    /// <summary>So tief rutscht Liegendes höchstens, sonst fällt es auseinander.</summary>
    private const int SettleDepth = 48;

    /// <summary>Oben auf festen Boden oder einen Tisch oder an die Wand, nachdem alles andere nichts damit anfangen konnte.</summary>
    private bool UseLayDown(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (!sneak || held.IsEmpty || !GroundPiles.IsGoods(held.Id)) return false;
        if (WallBehind(s.UseFace) is var wall and >= 0) return LeanAgainst(s, pos, wall, held);
        if (!Furniture.IsTable(block) && !BlockRegistry.IsOpaque(block) && !Shapes.FaceFull(block, 2) || BlockRegistry.Get(block).Interactable) return false;
        if (!LayGoods(s, pos.Offset(0, 1, 0), held)) Reply(s, "Oben auf dem Block muss Platz sein.");
        return true;
    }

    /// <summary>In welcher Richtung (0 Norden, 1 Osten, 2 Süden, 3 Westen) die Wand liegt, wenn man vor dieser Seite steht (Nummern wie <c>PowerNet.Dirs</c>); −1 für oben, unten und unbekannt.</summary>
    private static int WallBehind(byte face) => face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };

    private static readonly (int X, int Z)[] WallSteps = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>Ein langes Werkzeug vor der Seite einer Wand abstellen. Falsch, wenn es dort nichts zu lehnen gibt.</summary>
    private bool LeanAgainst(PlayerSession s, BlockPos pillar, int wall, ItemStack held)
    {
        var at = pillar.Offset(-WallSteps[wall].X, 0, -WallSteps[wall].Z);
        if (!GroundPiles.IsLong(held.Id) || !Holds(pillar, wall)) return false;
        if (!Carries(at.Offset(0, -1, 0))) return Reply(s, "Vor der Wand ist kein Boden.");
        if (!LayGoods(s, at, held, (ushort)(GroundPiles.Leaning + wall))) Reply(s, "Vor der Wand ist kein Platz.");
        return true;
    }

    /// <summary>Ist die Seite des Blocks, die einem Ding in Richtung <paramref name="wall"/> gegenüberliegt, eine volle Wand?</summary>
    private bool Holds(BlockPos pillar, int wall)
    {
        ushort block = _world.GetBlock(pillar);
        int face = wall switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };
        return !BlockRegistry.Get(block).Interactable && (BlockRegistry.IsOpaque(block) || Shapes.FaceFull(block, face));
    }

    /// <summary>Kann etwas auf diesem Block liegen? Auch auf einem Tisch und auf einem vollen Haufen, der flach genug ist.</summary>
    private bool Carries(BlockPos below)
    {
        ushort block = _world.GetBlock(below);
        return Chiseled.Supports(_world, below) || Furniture.IsTable(block) || GroundPiles.Is(block) && ContainerAt(below) is { } c && GroundPiles.CarriesMore(c.Slots);
    }

    /// <summary>Hier mit dem aus der Hand eine neue Ablage beginnen. Falsch, wenn kein Platz ist.</summary>
    private bool LayGoods(PlayerSession s, BlockPos at, ItemStack held, ushort block = 0)
    {
        ushort there = _world.GetBlock(at);
        if (!WorldConstants.IsInsideHeight(at.Y) || !_world.HasChunk(at.Chunk) || !BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there)) return false;
        if (block == 0) block = GroundPiles.BlockFor([held.WithCount(1)]);
        _containers.Remove(at);
        _world.SetByPlayer(at, block);
        BroadcastBlock(at, block);
        PutDown(s, ContainerAt(at)!, held);
        return true;
    }

    /// <summary>So viele Stück aus der Hand dazulegen, wie ein Klick legt. Falsch, wenn hier keins mehr hineinpasst.</summary>
    private bool PutDown(PlayerSession s, BlockContainer c, ItemStack held)
    {
        int count = PlaceOnGround(c, held, GroundPiles.PerClick(held.Id, s.UseMany), FieldAt(s, held.Id, _world.GetBlock(c.Pos)));
        if (count == 0) return false;
        s.Inventory.Take(s.Inventory.Selected, count);
        SyncGoods(c);
        EmitPut(held.Id, c.Pos.Center);
        SendInventory(s);
        return true;
    }

    /// <summary>Das Feld unter dem Zielpunkt: bei Langem die Hälfte, sonst das Viertel; −1, wenn man nicht weiß, wohin gezielt wurde.</summary>
    private static int FieldAt(PlayerSession s, ushort item, ushort block)
    {
        var spot = s.UseSpot;
        if (spot == PlaceSpot.None) return -1;
        if (GroundPiles.IsLeaning(block)) return (GroundPiles.WallOf(block) switch { 0 => spot.X, 1 => spot.Z, 2 => 15 - spot.X, _ => 15 - spot.Z }) < 8 ? 0 : 1;
        if (GroundPiles.IsLong(item)) return spot.Z < 8 ? 0 : 1;
        return (spot.X < 8 ? 0 : 1) + (spot.Z < 8 ? 0 : 2);
    }

    /// <summary>
    /// Klick auf etwas, das schon da liegt. Wahr, wenn er damit erledigt ist; Geschirr und die Brenngrube behandelt <see cref="UseGround"/>.
    /// </summary>
    private bool UseGoods(PlayerSession s, BlockContainer c, ItemStack held, bool sneak)
    {
        if (sneak && !held.IsEmpty)
        {
            if (Cooking.IsSealant(held.Id) && c.Slots.Any(x => Cooking.IsCrockMeal(x.Id) && !Cooking.IsSealed(x.Id))) return false; // Wachs und Fett versiegeln den offenen Steintopf
            if (GroundPiles.IsGoods(held.Id))
            {
                if (!PutDown(s, c, held) && !StackHigher(s, c, held)) Reply(s, "Hier ist kein Platz mehr.");
                return true;
            }
            return held.Id == ItemIds.DryGrass && KilnTrouble(c) is { } trouble && Reply(s, trouble);
        }
        return (held.IsEmpty || !sneak && FieldToTake(s, TopOfTower(c)) is var field and >= 0 && held.SameKind(TopOfTower(c).Slots[field])) && TakeGoods(s, c, sneak);
    }

    /// <summary>Aufnehmen, worauf man zeigt, vom Turm das Oberste. Falsch, wenn das kein Ding dieses Wegs ist.</summary>
    private bool TakeGoods(PlayerSession s, BlockContainer c, bool sneak)
    {
        c = TopOfTower(c);
        int field = FieldToTake(s, c);
        if (field < 0 || !GroundPiles.IsGoods(c.Slots[field].Id)) return false;
        var lying = c.Slots[field];
        // Vom Haufen so viele, wie ein Klick nimmt, mit Umschalt einen Stapel; Einzelnes ganz
        int most = GroundPiles.HeapAt(c.Slots) is not { } heap ? lying.Count : sneak ? ItemRegistry.MaxStack(lying.Id) : s.UseMany ? heap.Many : heap.Click;
        var taken = lying.WithCount(System.Math.Min(lying.Count, most));
        c.Slots[field] = lying.WithCount(lying.Count - taken.Count);
        EmitPut(taken.Id, c.Pos.Center, taken: true);
        if (c.IsEmpty) RemoveEmptyGoods(c);
        else
        {
            SyncGoods(c);
            DropUnsupportedAbove(c.Pos);
        }
        if (Tongs.Burns(taken)) Grab(s, taken, c.Pos.Center); // mit der Zange in der Haupthand in die andere; ohne Zange verbrennt man sich (GameServer.Tongs.cs)
        else GiveOrDrop(s, taken, c.Pos.Center);
        return true;
    }

    /// <summary>Was als Nächstes aufgenommen wird: worauf man zeigt, sonst das zuletzt Hingelegte; −1, wenn nichts da ist.</summary>
    private int FieldToTake(PlayerSession s, BlockContainer c)
    {
        ushort block = _world.GetBlock(c.Pos);
        int aimed = GroundPiles.IsHeap(c.Slots) ? 0 : FieldAt(s, GroundPiles.InPairs(c.Slots) ? c.Slots.First(x => !x.IsEmpty).Id : (ushort)0, block);
        return aimed >= 0 && !c.Slots[aimed].IsEmpty ? aimed : Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
    }

    /// <summary>Die letzte Ablage ist leer: Der Block verschwindet, und was darauf lag, rutscht nach.</summary>
    private void RemoveEmptyGoods(BlockContainer c)
    {
        _containers.Remove(c.Pos);
        _world.SetByPlayer(c.Pos, BlockIds.Air);
        BroadcastBlock(c.Pos, BlockIds.Air);
        DropUnsupportedAbove(c.Pos);
    }

    /// <summary>Liegt auf diesem Haufen etwas, ist das oberste Stück des Turms gemeint.</summary>
    private BlockContainer TopOfTower(BlockContainer c)
    {
        for (int up = 1; up < 64 && GroundPiles.Is(_world.GetBlock(c.Pos)); up++)
        {
            var above = c.Pos.Offset(0, 1, 0);
            if (!GroundPiles.IsPlace(_world.GetBlock(above)) || ContainerAt(above) is not { IsEmpty: false } next) break;
            c = next;
        }
        return c;
    }

    /// <summary>Der Haufen ist voll: oben drauf weiter, mit demselben oder mit etwas anderem.</summary>
    private bool StackHigher(PlayerSession s, BlockContainer c, ItemStack held)
    {
        for (int up = 1; up < PileTower && GroundPiles.CarriesMore(c.Slots); up++)
        {
            var at = c.Pos.Offset(0, 1, 0);
            if (!GroundPiles.IsPlace(_world.GetBlock(at)) || ContainerAt(at) is not { } next) return LayGoods(s, at, held);
            if (PutDown(s, next, held)) return true;
            c = next;
        }
        return false;
    }

    /// <summary>
    /// Trockengras deckt nur Ware zu, die gebrannt wird, und nicht mehr davon, als in eine Brenngrube passt; sonst verbrennte, was daneben liegt. Null: Es passt.
    /// </summary>
    private static string? KilnTrouble(BlockContainer c)
    {
        foreach (var x in c.Slots)
        {
            if (x.IsEmpty || !GroundPiles.IsGoods(x.Id)) continue;
            int most = FireRules.KilnBatch(x.Id);
            if (most == 0) return "Hier liegt noch etwas anderes.";
            if (x.Count > most) return $"In eine Brenngrube passen höchstens {most} Stück davon.";
        }
        return null;
    }

    /// <summary>Der Block passt sich dem Inhalt an: der Haufen seiner Menge, die Ablage dem Licht einer Lampe.</summary>
    private void SyncGoods(BlockContainer c)
    {
        // In Welten von früher lagen Dinge zu viert, die heute Haufen bilden: Das letzte davon wird einer
        int only = Array.FindIndex(c.Slots, x => !x.IsEmpty);
        if (only > 0 && GroundPiles.PileSize(c.Slots[only].Id) > 0 && GroundPiles.Only(c.Slots, only)) (c.Slots[0], c.Slots[only]) = (c.Slots[only], ItemStack.Empty);
        ushort now = _world.GetBlock(c.Pos), want = GroundPiles.BlockFor(c.Slots, now);
        if (now != want && GroundPiles.IsPlace(now)) SetContainerBlock(c, want);
    }

    /// <summary>
    /// Liegendes ohne Halt rutscht als Ganzes auf den nächsten Block darunter, der es trägt, und was darauf lag, mit ihm. Falsch, wenn dort kein Platz ist:
    /// dann fällt es auseinander.
    /// </summary>
    private bool SettleGoods(BlockPos at)
    {
        if (!GroundPiles.IsPlace(_world.GetBlock(at)) || ContainerAt(at) is not { IsEmpty: false } c) return false;
        var to = at;
        while (!Carries(to.Offset(0, -1, 0)))
        {
            to = to.Offset(0, -1, 0);
            ushort there = _world.GetBlock(to);
            if (at.Y - to.Y > SettleDepth || !WorldConstants.IsInsideHeight(to.Y) || !BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there)) return false;
        }
        if (to == at) return true;
        CloseViewers(at);
        _containers.Remove(at);
        _world.SetByPlayer(at, BlockIds.Air);
        BroadcastBlock(at, BlockIds.Air);
        ushort block = GroundPiles.BlockFor(c.Slots);
        _containers.Remove(to);
        _world.SetByPlayer(to, block);
        BroadcastBlock(to, block);
        var moved = ContainerAt(to)!;
        for (int i = 0; i < c.Slots.Length && i < moved.Slots.Length; i++) moved.Slots[i] = c.Slots[i];
        EmitPut(moved.Slots.First(x => !x.IsEmpty).Id, to.Center);
        DropUnsupportedAbove(at);
        return true;
    }

    /// <summary>Ist die Wand weg, liegt das Angelehnte flach.</summary>
    private void LetLean(BlockPos wall)
    {
        for (int f = 0; f < 4; f++)
        {
            var at = wall.Offset(-WallSteps[f].X, 0, -WallSteps[f].Z);
            if (_world.GetBlock(at) == GroundPiles.Leaning + f && !Holds(wall, f) && ContainerAt(at) is { } c) SetContainerBlock(c, GroundPiles.BlockFor(c.Slots));
        }
    }
}
