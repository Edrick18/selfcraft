using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Preserves (40): die Spielseite. Kessel, Falzmaschine und Gefäße zeichnet Models.Preserves.cs, der Probelauf steht in Probe.Preserves.cs

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        /// <summary>Das Glas oder die Dose auf dem Platz im Regal oder in der Vitrine, auf den man blickt: Inhalt, Zustand, Restzeit.</summary>
        private string PreservedLine(BlockPos pos, ushort id) =>
            _player.PreservePlace(id) is { } place && _client.Displays.TryGetValue(pos, out var shown) && place < shown.Length && PreserveIds.IsFilled(shown[place].Id)
                ? (shown[place].Count > 1 ? $"{shown[place].Count} × " : "") + Canning.Line(shown[place], _client.NowMinutes) : "";

        /// <summary>Was die Benutzen-Taste an Gefäß, Kessel und Falzmaschine tut; null: nichts davon.</summary>
        private string? PreservesHint(BlockPos pos, ushort block, ItemStack held)
        {
            if (PreserveIds.IsKettle(block) && PreserveIds.IsCooker(block) && PreserveIds.KettleState(block) == 2)
                return held.IsEmpty && KeyMap.Held(GameAction.Sneak) ? "Dampf ablassen" : null;
            if (PreserveIds.IsKind(ContainerRules.KindOf(block))) return held.IsEmpty ? "herausnehmen" : "hineinlegen";
            if (!GroundPiles.IsPlace(block) || !_client.Displays.TryGetValue(pos, out var shown)) return null;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            return shown.Take(ContainerRules.GroundSlots).Select(x => Canning.WorkText(Canning.WorkOf(held, x, sneak))).FirstOrDefault(t => t is not null);
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Das Stück in Regal oder Schrank, der Platz in der Vitrine, worauf der Blick zeigt; sonst null.</summary>
        public int? PreservePlace(ushort id) => Target is not { } hit ? null
            : Shelves.IsGlassCase(id) ? Shelves.PlaceAt(id, AimSpot(hit, id)) : Shelves.IsShelf(id) || Cabinets.Is(id) ? AimedPlace : null;
    }
}

namespace Selfcraft.Game.World
{
    public partial class DisplayRenderer
    {
        private readonly Dictionary<string, ArrayMesh> _larder = new();

        /// <summary>Für den Probelauf: so viele verschiedene Netze zeigen die Ablagen an diesen Stellen.</summary>
        public int MeshesAt(IEnumerable<BlockPos> places) => places.Where(_shown.ContainsKey).Select(p => _shown[p].Node.Mesh).Where(m => m is not null).Distinct().Count();

        /// <summary>Für den Probelauf: mit diesem Licht ist die Ablage gezeichnet.</summary>
        public (int Sky, int Block) LightOf(BlockPos pos) => _shown.TryGetValue(pos, out var s) ? s.Light : (-1, -1);

        /// <summary>
        /// Woran man erkennt, dass zwei Ablagen mit Eingemachtem gleich aussehen: Block, Licht und je Platz Stück, Anzahl, Aussehen und Lage. Null, wenn nichts Eingemachtes dabei ist
        /// oder etwas, das sich so nicht beschreiben lässt (Waffen, Lebendiges).
        /// </summary>
        private static string? LarderKey(ushort block, ItemStack[] items, int[]? spots, (int Sky, int Block) light)
        {
            if (!items.Any(x => PreserveIds.IsJar(x.Id) || PreserveIds.IsCan(x.Id)) || ContainerRules.KindOf(block) is var kind && PreserveIds.IsKind(kind)) return null;
            if (items.Any(x => !x.IsEmpty && (GunState.Has(x.Id) || GrowBags.Is(x.Id)))) return null;
            return $"{block};{light.Sky};{light.Block};{string.Join(';', items.Select(x => x.IsEmpty ? "" : $"{x.Id}:{x.Count}:{(PreserveIds.IsFilled(x.Id) ? Core.Meshing.Models.PreserveKey(x) : x.Data ^ x.Extra)}:{x.Hue}"))}{(spots is null ? "" : "|" + string.Join(',', spots))}";
        }
    }
}
