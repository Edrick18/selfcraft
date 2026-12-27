using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

// Paket Protection (docs/BEREICHE.md): Lot und Winkel, Vorhängeschloss, die Zeile zur Verstärkung beim Ansehen und das Schlagen auf Mitspieler.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private BlockPos _guardAsked;
        private ulong _guardAskedAt;

        /// <summary>Wer den angesehenen Block verstärkt hat und wie viel er noch aushält; beim Server wird jede Sekunde nachgefragt. Leer ohne Verstärkung.</summary>
        private string ReinforcementLine(BlockPos pos)
        {
            ulong now = Time.GetTicksMsec();
            if (pos != _guardAsked || now - _guardAskedAt > 1000)
            {
                (_guardAsked, _guardAskedAt) = (pos, now);
                _client.SendContent(new ProtectAskMsg(pos));
            }
            if (_client.Reinforcement is not { Strength: > 0 } r || r.Pos != pos) return "";
            string by = r.Group.Length > 0 ? $"{r.Owner} ({r.Group})" : r.Owner;
            return r.Locked ? $"Verschlossen und verstärkt von {by} · Stärke {r.Strength}" : $"Verstärkt von {by} · Stärke {r.Strength}";
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Verstärktes baut sich so viel langsamer ab (Vintage Story: Abbautempo mal 0,6).</summary>
        private const double ReinforcedMining = 0.6;

        private int _playerAim = -1;      // auf welchen Mitspieler das Fadenkreuz zeigt, sonst -1
        private Vec3d _playerAimAt;       // wo er steht

        private bool HoldsPlumb => !_client.Inventory.SelectedStack.IsEmpty && _client.Inventory.SelectedStack.Id == ToolItems.PlumbAndSquare;

        partial void ProtectionClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done || creature is not null || hit is not { } t || held.IsEmpty) return;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (held.Id != ToolItems.PlumbAndSquare && !(sneak && ProtectionItems.IsPadlock(held.Id) && ProtectionItems.Lockable(_client.World.GetBlock(t.Block)))) return;
            _client.UseBlock(t.Block, sneak: sneak);
            SwingHand();
            _placeTimer = 1e9; // je Druck einmal
            done = true;
        }

        /// <summary>Linke Taste mit Lot und Winkel: die Verstärkung abnehmen (Vintage Story). Abgebaut wird damit nichts.</summary>
        private bool PlumbStrike()
        {
            if (!HoldsPlumb || TargetCreature is not null || Target is not { } t) return false;
            _client.SendContent(new UnreinforceMsg(t.Block));
            SwingHand();
            return true;
        }

        /// <summary>Wie lange das Abbauen des Blocks dauert, verglichen mit sonst: verstärkt länger.</summary>
        private double ReinforcedFactor(BlockPos pos) =>
            _client.Reinforcement is { Strength: > 0 } r && r.Pos == pos ? 1 / ReinforcedMining : 1;

        /// <summary>Steht ein Mitspieler vor dem, was man sonst träfe? Dann gilt die linke Taste ihm.</summary>
        private void AimAtPlayer()
        {
            _playerAim = -1;
            if (OverUi || TargetCreature is not null) return;
            _treatables ??= GetParent()?.GetChildren().OfType<RemotePlayers>().FirstOrDefault();
            if (_treatables is null) return;
            double reach = AttackReach + (ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.ExtraReach ?? 0);
            if (Target is { } t) reach = System.Math.Min(reach, t.Distance);
            if (_treatables.PickPlayer(AimEye, AimLook, reach) is not { } hit) return;
            (_playerAim, _playerAimAt) = (hit.Id, hit.At);
        }

        /// <summary>Der Schwung trifft den Mitspieler im Blick, wenn er nah genug ist.</summary>
        private void StrikePlayer(double reach, double pause)
        {
            if (_playerAim < 0 || Melee.Gap(_body.Position, _body.Eye.Y, _playerAimAt, PlayerBody.HalfWidth, PlayerBody.Height) > reach) return;
            _attackTimer = System.Math.Max(_attackTimer, pause);
            _client.Attack(-_playerAim); // Mitspieler haben für den Angriff ihre Nummer mit Minus
        }
    }

    public partial class RemotePlayers
    {
        /// <summary>Der nächste lebende Mitspieler auf dem Blickstrahl innerhalb von <paramref name="reach"/> Blöcken: Nummer und Standort.</summary>
        public (int Id, Vec3d At)? PickPlayer(Vec3d eye, Vec3d dir, double reach)
        {
            (int Id, Vec3d At)? best = null;
            double nearest = double.MaxValue;
            foreach (var (id, distance, fraction) in Hits(eye, dir, reach))
                if (fraction > 0 && distance < nearest && _figures.TryGetValue(id, out var f)) (best, nearest) = ((id, f.Current), distance);
            return best;
        }
    }
}
