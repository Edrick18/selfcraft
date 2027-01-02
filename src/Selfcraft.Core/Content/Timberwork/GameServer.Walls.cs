using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Auflagen auf Blockflächen am Server (<see cref="Overlays"/>): anbringen, malen, meißeln, abkratzen, Stämme schnitzen.</summary>
public sealed partial class GameServer
{
    /// <summary>Aus <see cref="TimberworkPack.Receive"/>.</summary>
    internal void WallMessage(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        switch (msg)
        {
            case OverlayPutMsg put: PutOverlay(s, put); break;
            case OverlayScrapeMsg scrape: ScrapeOverlay(s, scrape.Pos, scrape.Face); break;
            case CarveLogMsg carve: CarveLog(s, carve.Pos, carve.Pattern); break;
        }
    }

    private void PutOverlay(PlayerSession s, OverlayPutMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (m.Face >= Overlays.Faces || !InReach(s, m.Pos) || Overlays.Look(m.Look) is not { } look || !OverlayItems.LooksOf(held.Id).Contains(look)) return;
        bool relief = look.Group == OverlayGroup.Relief, free = Creative(s);
        if (relief && !ChiselReady(s, m.Pos)) return;
        int cost = free ? 0 : OverlayItems.Cost(look);
        if (held.Count < cost)
        {
            Reply(s, $"Dieses Muster kostet {cost} Stück.");
            return;
        }
        var (variant, turn) = Overlays.Scatter(look, m.Pos, m.Face);
        if (!look.Free) turn = Overlays.TurnFor(m.Face, Doors.FacingFromYaw(s.Yaw));
        var cells = Overlays.Layout(look, m.Pos, m.Face, turn, OverlayItems.HueFor(held.Id, look), variant).ToList();
        foreach (var (pos, _) in cells)
        {
            string? why = OverlayRefusal(s, pos, m.Face, look);
            if (why is null) continue;
            Reply(s, look.Cells == 1 ? why : $"Für dieses Bild ist hier kein Platz: Es braucht {look.Wide} × {look.High} freie Felder. {why}");
            return;
        }
        foreach (var (pos, entry) in cells) SetOverlay(pos, m.Face, entry);
        EmitSound(relief ? Sound.Chisel : look.Group is OverlayGroup.Growth ? Sound.StepLeaves : look.Group is OverlayGroup.Plaster ? Sound.ClayPat : look.Group == OverlayGroup.Tracks ? Sound.StepDirt : look.Group == OverlayGroup.Parquet ? Sound.PlaceWood : Sound.SaltScrape,
            m.Pos.Center, 0.6f, relief ? 1 : 1.3f);
        if (free) return;
        if (relief) WearChiselTools(s);
        else if (cost > 0 || Overlays.IsDrawn(look.Group) && _rng.NextDouble() < OverlayItems.PigmentUse)
        {
            int slot = s.Inventory.Selected;
            for (int i = 0; i < System.Math.Max(1, cost); i++) s.Inventory.TakeOne(slot);
            SendInventory(s);
        }
    }

    /// <summary>Warum dieses Muster nicht auf diese Seite kommt; null, wenn es geht.</summary>
    private string? OverlayRefusal(PlayerSession s, BlockPos pos, int face, OverlayLook look)
    {
        ushort block = _world.GetBlock(pos);
        if (!Overlays.Fits(block, look.Group))
            return block == BlockIds.Air ? "Da ist keine Wand." : look.Group == OverlayGroup.Relief ? "Ein Relief braucht einen vollen Block aus Stein."
                : Overlays.Carries(block) ? $"Auf {BlockRegistry.Get(block).Name} hält keine Farbe." : $"Auf {BlockRegistry.Get(block).Name} hält das nicht.";
        if (_world.OverlayAt(pos, face) != 0) return "Da ist schon etwas: erst abwischen oder abkratzen.";
        var (x, y, z) = Overlays.Out(face);
        if (BlockRegistry.Hides(_world.GetBlock(pos.Offset(x, y, z)))) return "Da steht ein Block davor.";
        if (look.Group == OverlayGroup.Relief && Reinforced(pos)) return "Verstärkte Blöcke lassen sich nicht meißeln.";
        return TradeForbids(s, pos) || !MayTouch(s, pos, ClaimRight.All, locks: true) ? "Das gehört jemand anderem." : null;
    }

    /// <summary>Meißel in der Hand, Hammer in der Nebenhand, und die Welt erlaubt es; sonst eine Antwort.</summary>
    private bool ChiselReady(PlayerSession s, BlockPos pos)
    {
        if (!_info.Settings.Chiseling) return !Reply(s, "In dieser Welt wird nicht gemeißelt.");
        return ItemRegistry.Tool(s.OffHand.Id)?.Kind == ToolKind.Hammer || !Reply(s, "Zum Meißeln fehlt ein Hammer in der Nebenhand.");
    }

    private void ScrapeOverlay(PlayerSession s, BlockPos pos, int face)
    {
        if (face >= Overlays.Faces || !InReach(s, pos) || _world.OverlayAt(pos, face) is not (> 0 and var entry)) return;
        var look = Overlays.LookOf(entry);
        var tool = ItemRegistry.Tool(s.Inventory.SelectedStack);
        bool sour = !Creative(s) && Content.PantryRules.Dissolves(s.Inventory.SelectedStack, look.Group); // Paket Pantry: Essig löst Rost
        if (!Creative(s) && !sour && !OverlayItems.Removes(tool?.Kind, look.Group)) return;
        if (look.Group == OverlayGroup.Relief && !ChiselReady(s, pos)) return;
        var stones = Mosaics.PictureAt(_world.OverlaysAt(pos), face);
        SetOverlay(pos, face, 0);
        EmitSound(look.Group == OverlayGroup.Relief ? Sound.Chisel : Sound.SaltScrape, pos.Center, 0.6f, 1.1f);
        if (Creative(s)) return;
        if (sour) SpendVinegar(s);
        if (look.Group == OverlayGroup.Relief) WearChiselTools(s);
        else if (tool is not null && OverlayItems.Removes(tool.Kind, look.Group)) WearSelected(s);
        var (x, y, z) = Overlays.Out(face);
        if (stones is not null)
            foreach (var (color, count) in Mosaics.Bill(stones)) DropFromBlock(pos.Offset(x, y, z), new ItemStack(HearthIds.StoneItem(color), count));
        if (OverlayItems.Scraped(entry) is not (> 0 and var item)) return;
        DropFromBlock(pos.Offset(x, y, z), new ItemStack(item, look.Group == OverlayGroup.Parquet ? OverlayItems.Cost(look) : 1));
    }

    private void CarveLog(PlayerSession s, BlockPos pos, int pattern)
    {
        ushort block = _world.GetBlock(pos);
        if (pattern >= CarvedLogs.Patterns || !InReach(s, pos) || !CarvedLogs.CanCarve(block) || ItemRegistry.Tool(s.Inventory.SelectedStack.Id)?.Kind != ToolKind.Knife) return;
        ushort carved = CarvedLogs.Carved(block, pattern);
        if (carved == block) return;
        if (Reinforced(pos)) { Deny(s, "Verstärkte Blöcke lassen sich nicht beschnitzen."); return; }
        _world.SetByPlayer(pos, carved);
        BroadcastBlock(pos, carved);
        EmitSound(Sound.BenchCarve, pos.Center, 0.8f, 1);
        if (!Creative(s)) WearSelected(s);
    }

    /// <summary>Setzt eine Auflage (0 entfernt sie) und sagt es allen, die den Chunk haben. Fällt der Block, braucht es keine Nachricht: Das Spiel räumt sie mit ihm weg.</summary>
    private void SetOverlay(BlockPos pos, int face, ushort entry, byte[]? mosaic = null)
    {
        var six = Mosaics.With(_world.OverlaysAt(pos), face, entry, mosaic);
        if (!_world.SetOverlaysByPlayer(pos, six)) return;
        var msg = new OverlayMsg(pos, _world.OverlaysAt(pos));
        var cp = pos.Chunk;
        foreach (var p in _players.Values)
            if (p.Sent.Contains(cp)) p.Conn.Send(msg);
    }

    /// <summary>Für Probeläufe: die Auflagen eines Bauwerks, das gerade hingestellt wurde.</summary>
    private void DressForTest(IReadOnlyDictionary<BlockPos, ushort[]> walls) => RunOnTick(() =>
    {
        foreach (var (at, six) in walls)
            for (int face = 0; face < Overlays.Faces; face++) if (six[face] != 0) SetOverlay(at, face, six[face], Mosaics.PictureAt(six, face));
    });

    /// <summary>Für Tests und Probeläufe: ein Muster ohne Prüfung anbringen; <paramref name="turn"/> gilt nur, wenn es sich nicht ohnehin je Stelle dreht.</summary>
    public void SetOverlayForTest(BlockPos pos, int face, string look, int hue = 0, int turn = 0) => RunOnTick(() =>
    {
        var it = Overlays.ByKey(look);
        var (variant, by) = Overlays.Scatter(it, pos, face);
        foreach (var (at, entry) in Overlays.Layout(it, pos, face, it.Free ? by : turn, hue, variant)) SetOverlay(at, face, entry);
    });
}
