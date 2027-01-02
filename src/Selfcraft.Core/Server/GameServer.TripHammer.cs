using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Amboss-Umbau, Teil E: Das Hammerwerk (Vintage Story: Schwanzhammer) schlägt mit Kraft von einer Achse das Stück auf dem Amboss.
/// Seit „Alles bewegt sich“ Teil 4 steht es neben dem Amboss, der Kopf am langen Stiel zeigt auf ihn, und es schlägt so oft, wie die
/// Nocken seiner Welle den Stiel heben (<see cref="HelveMotion"/>). Es arbeitet nur, was man in Vintage Story mit dem Schwanzhammer macht: die Luppe zum Eisenbarren,
/// Blasenstahl zum Stahlbarren und Blech (Vorlage „Blech“, zwei Barren). Das fertige Stück bleibt glühend auf dem Amboss liegen.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// So viele Züge des Lösers schafft der schwere Hammer mit einem Schlag. An der Dampfmaschine (2,4 je Sekunde, vier Nocken) sind
    /// das rund 1,5 Schläge und 6 Züge je Sekunde: ein Blech (rund 170 Züge) wird in etwa 28 s fertig, bevor Kupfer zu kalt wird.
    /// </summary>
    public const int TripHammerMovesPerStrike = 4;

    /// <summary>Was das Hammerwerk über diesem Amboss gerade tun kann (ohne etwas zu ändern).</summary>
    private TripState TripHammerState(BlockPos hammer)
    {
        var anvilPos = PowerNet.HammerAnvil(hammer, _world.GetBlock(hammer));
        if (!Anvils.Is(_world.GetBlock(anvilPos)) || ContainerAt(anvilPos) is not { } c) return TripHammers.State(false, ItemStack.Empty, null);
        return TripHammers.State(true, c.Slots[ContainerRules.AnvilInputSlot], PieceOn(c), soft: Anvils.Tier(_world.GetBlock(anvilPos)) < Anvils.Bronze);
    }

    /// <summary>Ein Takt: <paramref name="strikes"/> Schläge (Bruchteile sammeln sich) auf das Stück auf dem Amboss.</summary>
    private void TickTripHammer(BlockContainer hammer, double strikes) =>
        HammerPiece(hammer, PowerNet.HammerAnvil(hammer.Pos, _world.GetBlock(hammer.Pos)),
            strikes > 0 && TripHammerState(hammer.Pos) == TripState.Works ? strikes : 0, TripHammerMovesPerStrike);

    /// <summary>Hammerwerk und Dampfhammer: so viele Schläge zu je <paramref name="moves"/> Zügen auf das Stück auf diesem Amboss; 0, wenn es nichts zu tun gibt.</summary>
    private void HammerPiece(BlockContainer hammer, BlockPos anvilPos, double strikes, int moves)
    {
        if (strikes <= 0)
        {
            hammer.Progress = 0;
            return;
        }
        var c = ContainerAt(anvilPos)!;
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (!Forging.IsPiece(item.Id))
        {
            StartPiece(c, Forging.For(item.Id).First()); // Luppe und Blasenstahl: die einzige Vorlage gleich wählen
        }
        hammer.Progress += strikes;
        bool changed = false;
        while (hammer.Progress >= 1)
        {
            hammer.Progress -= 1;
            bool struck = false;
            for (int i = 0; i < moves && TripHammerStrike(c); i++) struck = true;
            if (!struck) break;
            changed = true;
        }
        if (changed) ShowAnvil(c);
    }

    /// <summary>Ein Schlag des Hammerwerks: der nächste Zug des Lösers. Falsch, wenn es nichts zu tun gibt.</summary>
    private bool TripHammerStrike(BlockContainer c)
    {
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (PieceOn(c) is not { Template: { } r } piece || SmithSolver.Next(piece) is not { AddIngot: false } m) return false;
        if (!piece.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer)) return false;
        if (piece.Matches())
        {
            _smithPieces.Remove(Forging.PieceId(item));
            c.Slots[ContainerRules.AnvilInputSlot] = Forging.Finished(r, Heat.Of(item));
            CloseSmithAt(c.Pos);
        }
        return true;
    }

    // ---------------- Beschicken und Leeren ----------------

    /// <summary>
    /// Zeigt der Kopf eines Hammerwerks auf diesen Amboss, oder steht ein Dampfhammer darüber? Nur dann beschicken und leeren ihn Greifer, Band
    /// und Trichter.
    /// </summary>
    private bool UnderHammer(BlockPos anvil)
    {
        if (UnderSteamHammer(anvil)) return true;
        for (int facing = 0; facing < 4; facing++)
        {
            var p = Step(anvil, facing);
            if (Loaded(p) && _world.GetBlock(p) is var id && PowerNet.IsHammer(id) && PowerNet.HammerAnvil(p, id) == anvil) return true;
        }
        return false;
    }

    /// <summary>
    /// Die Vorlage, die sich der Amboss für gebrachte Barren gemerkt hat: die letzte von Hand gewählte, wenn das Hammerwerk oder (<paramref name="steam"/>)
    /// der Dampfhammer sie schlägt.
    /// </summary>
    private static SmithRecipe? RememberedRecipe(BlockContainer anvil, bool steam = false) =>
        anvil.Setting > 0 && Forging.Get(anvil.Setting - 1) is { } r && TripHammers.Remembers(r, steam) ? r : null;

    /// <summary>
    /// Ein Greifer, Band, Trichter oder eine Rutsche bringt <paramref name="stack"/> zum Amboss: Vor dem Kopf eines Hammerwerks nimmt er ein
    /// Stück, wenn es sich gleich schlagen lässt (<see cref="TripHammers.Feed"/>). Gibt den Rest zurück.
    /// </summary>
    private ItemStack FeedAnvil(BlockContainer c, ItemStack stack)
    {
        if (!UnderHammer(c.Pos)) return stack;
        bool steam = UnderSteamHammer(c.Pos);
        var piece = PieceOn(c);
        var brought = Forging.IsPiece(stack.Id) ? _smithPieces.GetValueOrDefault(Forging.PieceId(stack)) : null;
        var remembered = RememberedRecipe(c, steam);
        switch (TripHammers.Feed(Anvils.Tier(_world.GetBlock(c.Pos)), c.Slots[ContainerRules.AnvilInputSlot], piece, stack, brought, remembered, steam))
        {
            case AnvilFeed.Lay:
                c.Slots[ContainerRules.AnvilInputSlot] = stack.WithCount(1);
                if (remembered is not null && remembered.Input == stack.Id) StartPiece(c, remembered);
                break;
            case AnvilFeed.Add when piece!.AddIngot(): // Greifer oder Trichter legen nach; das Stück behält seine Wärme
                break;
            default:
                return stack;
        }
        ShowAnvil(c);
        return stack.WithCount(stack.Count - 1);
    }

    /// <summary>
    /// Aus welchen Feldern Greifer und Trichter gerade nehmen dürfen: am Amboss vor einem Hammerwerk das fertige Stück (nicht, solange
    /// jemand dafür eine Vorlage wählt), in der Esse, was durchgeglüht ist, sonst nach <see cref="ContainerRules.OutputSlots"/>.
    /// </summary>
    private IEnumerable<int> OutputsOf(BlockContainer c) => c.Kind switch
    {
        _ when WorksForStore(c.Pos) => [], // das holt der Fertiger (GameServer.Cells.Machines.cs)
        ContainerKind.Anvil when TripHammers.Done(c.Slots[ContainerRules.AnvilInputSlot]) && UnderHammer(c.Pos) && _players.Values.All(p => p.SmithAt != c.Pos) =>
            [ContainerRules.AnvilInputSlot],
        ContainerKind.Forge when Forging.GlowedThrough(c.Slots[ContainerRules.ForgeHeatSlot], c.Temperature) => [ContainerRules.ForgeHeatSlot],
        ContainerKind.MagazineHive => FullFrames(c),
        ContainerKind.Extractor => SpunFrames(c),
        Content.KilnIds.LehrKind => CooledIn(c), // Paket Kiln
        ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine => [Content.Wool.WoolWorks.OutSlot],
        _ => FinishedIn(c) ?? ContainerRules.OutputSlots(c.Kind), // GameServer.Outlets.cs
    };

    /// <summary>Greifer oder Trichter haben etwas herausgenommen: offene Fenster und das Stück auf dem Amboss nachführen.</summary>
    private void AfterTaking(BlockContainer c)
    {
        UpdateViewers(c);
        if (c.Kind == ContainerKind.Anvil) ShowAnvil(c);
        else if (c.Kind == ContainerKind.RollingMill) ShowMill(c);
        else if (Content.SteelIds.IsKind(c.Kind)) ShowSteel(c);
        else if (c.Kind == ContainerKind.MagazineHive) ShowHive(c);
        else if (c.Kind == ContainerKind.Extractor) ShowExtractor(c);
        else if (Content.Wool.WoolIds.IsKind(c.Kind)) ShowNow(c, WoolDisplay(c));
        else if (Content.KilnIds.IsKind(c.Kind)) KilnTaken(c);
        else if (Content.StudioIds.IsKind(c.Kind)) ShowStudio(c);
        else if (c.Kind is ContainerKind.Thresher or ContainerKind.FieldWinch) ShowNow(c, FieldDisplay(c)); // GameServer.Threshing.cs
        else if (MachineTools.ToolOf(c.Kind) is { } tool) ShowTool(c, tool);
        else OutletTaken(c); // GameServer.Outlets.cs
    }

    /// <summary>
    /// Rechtsklick auf das Hammerwerk (jede Ausrichtung): Es hat kein Fenster, sein Stand steht beim Anschauen da. Alte Spielstände: was noch in seinen
    /// früheren Feldern liegt, kommt zurück.
    /// </summary>
    private bool UseTripHammer(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!PowerNet.IsHammer(id) || ContainerAt(pos) is not { } c) return false;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty) continue;
            GiveOrDrop(s, c.Slots[i], pos.Center + new Vec3d(0, 0.6, 0));
            c.Slots[i] = ItemStack.Empty;
        }
        return true;
    }
}
