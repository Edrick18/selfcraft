using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Protection: Verstärken mit Lot und Winkel, Vorhängeschloss, und was das Spiel beim Ansehen erfährt (Vintage Story, BlockReinforcement).
public sealed partial class GameServer
{
    /// <summary>Lot und Winkel oder ein Schloss in der Hand, Rechtsklick auf einen Block in Reichweite.</summary>
    internal bool ProtectionUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        ushort held = s.Inventory.SelectedStack.IsEmpty ? (ushort)0 : s.Inventory.SelectedStack.Id;
        if (held == ToolItems.PlumbAndSquare)
        {
            Reinforce(s, pos, block);
            return true;
        }
        // ohne Umschalt geht der Rechtsklick an Tür oder Kiste (Vintage Story)
        if (!ProtectionItems.IsPadlock(held) || !sneak || !ProtectionItems.Lockable(block)) return false;
        LockBlock(s, pos);
        return true;
    }

    /// <summary>Das Feld des ersten Materials zum Verstärken: Nebenhand (-2), sonst das Gepäck; -1: nichts dabei.</summary>
    private static int ReinforcerSlot(PlayerSession s)
    {
        if (!s.OffHand.IsEmpty && ProtectionItems.StrengthOf(s.OffHand.Id) > 0) return -2;
        for (int i = 0; i < s.Inventory.Size; i++)
            if (!s.Inventory[i].IsEmpty && ProtectionItems.StrengthOf(s.Inventory[i].Id) > 0)
                return i;
        return -1;
    }

    private void Reinforce(PlayerSession s, BlockPos pos, ushort block)
    {
        if (!MayTouch(s, pos, ClaimRight.All, locks: false)) return;
        if (!ProtectionItems.Reinforceable(block))
        {
            Deny(s, "Das lässt sich nicht verstärken.");
            return;
        }
        if (Reinforced(pos))
        {
            Deny(s, "Der Block ist schon verstärkt.");
            return;
        }
        int slot = ReinforcerSlot(s);
        if (slot == -1)
        {
            Deny(s, "Zum Verstärken brauchst du Steinbrocken, Nägel und Bänder oder einen Barren dabei.");
            return;
        }
        var material = slot == -2 ? s.OffHand : s.Inventory[slot];
        var entry = new Reinforcement
        {
            Owner = Low(s.Name), OwnerName = s.Name, Strength = ProtectionItems.StrengthOf(material.Id),
            Group = _groupFor.TryGetValue(Low(s.Name), out var group) && InGroup(s.Name, group) ? group : "",
        };
        _protection.Reinforced[AnchorOf(pos)] = entry;
        if (!Creative(s))
        {
            if (slot == -2) s.OffHand = material.Count > 1 ? material.WithCount(material.Count - 1) : ItemStack.Empty;
            else s.Inventory.Take(slot, 1);
            SendInventory(s);
        }
        EmitSound(Sound.AnvilHit, pos.Center, 0.4f, 1.6f);
    }

    /// <summary>Die Verstärkung wieder abnehmen (Vintage Story: linke Taste); das Material ist verbaut, ein Schloss kommt zurück.</summary>
    private void Unreinforce(PlayerSession s, BlockPos pos)
    {
        if (s.Dead || s.Inventory.SelectedStack.Id != ToolItems.PlumbAndSquare || !WorldConstants.IsInsideHeight(pos.Y) || !_world.HasChunk(pos.Chunk)
            || !InRange(s, pos) || !InSight(s, pos) || !MayTouch(s, pos, ClaimRight.All, locks: false)) return;
        if (!ReinforcedAt(pos, out var anchor, out var r))
        {
            Deny(s, "Hier ist nichts verstärkt.");
            return;
        }
        if (!(s.IsAdmin && Creative(s)) && !HasAccess(s.Name, r, ClaimRight.All))
        {
            Deny(s, "Das darf nur entfernen, wer es verstärkt hat oder dafür freigegeben ist.");
            return;
        }
        _protection.Reinforced.Remove(anchor);
        if (r.Lock != 0) GiveOrDrop(s, new ItemStack(r.Lock, 1), pos.Center);
        EmitSound(Sound.AnvilHit, pos.Center, 0.4f, 1.2f);
    }

    private void LockBlock(PlayerSession s, BlockPos pos)
    {
        if (!MayTouch(s, pos, ClaimRight.All, locks: false)) return;
        if (!ReinforcedAt(pos, out var anchor, out var r))
        {
            Deny(s, "Nicht verschließbar: Der Block ist nicht mit Lot und Winkel verstärkt.");
            return;
        }
        // nur der Besitzer, bei einer Gruppe auch deren Leiter (Vintage Story)
        bool mine = Low(s.Name) == r.Owner || r.Group.Length > 0 && FindGroup(r.Group)?.Leads(Low(s.Name)) == true;
        if (r.Lock != 0 || !mine)
        {
            Deny(s, "Schon verschlossen oder von jemand anderem verstärkt.");
            return;
        }
        r.Lock = s.Inventory.SelectedStack.Id;
        if (!Creative(s))
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }
        CloseViewers(anchor);
        if (pos != anchor) CloseViewers(pos);
        EmitSound(Sound.AnvilHit, pos.Center, 0.5f, 0.8f);
    }

    /// <summary>Verstärkung zum Ansehen (Vintage Story: Blockinfo).</summary>
    private void TellReinforcement(PlayerSession s, BlockPos pos)
    {
        if (!InRange(s, pos) || !WorldConstants.IsInsideHeight(pos.Y) || !_world.HasChunk(pos.Chunk)) return;
        SendContent(s.Id, ReinforcedAt(pos, out _, out var r)
            ? new ProtectInfoMsg(pos, r.Strength, r.OwnerName, r.Group, r.Lock != 0)
            : new ProtectInfoMsg(pos, 0, "", "", false));
    }

    internal void ProtectionReceive(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { } s) return;
        switch (msg)
        {
            case ProtectAskMsg ask: TellReinforcement(s, ask.Pos); break;
            case UnreinforceMsg u: Unreinforce(s, u.Pos); break;
            case IdentityAnswerMsg answer: IdentityAnswered(s, answer); break;
        }
    }
}
