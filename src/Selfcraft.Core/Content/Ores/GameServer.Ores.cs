using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content
{
    /// <summary>
    /// Die Nahsuche der Prospektierhacke (Vintage Story, „Node Search“): Sie zählt die Erzblöcke im Umkreis, je Erz. Was sie zählt und wie sie
    /// die Menge nennt, steht hier, damit es ohne Server prüfbar ist.
    /// </summary>
    public static class OreSearch
    {
        /// <summary>So weit nach jeder Seite sucht sie, wenn die Welt nichts anderes vorgibt (Welteinstellung „Nahsuche nach Erz“).</summary>
        public const int Radius = 6;

        /// <summary>Wie das Erz heißt, das in diesem Block steckt, oder null.</summary>
        public static string? NameOf(ushort block) => GradedOres.BaseOf(block) switch
        {
            OreIds.SilverQuartz or OreIds.SilverGalena => "Silber",
            OreIds.NickelOre => "Nickel",
            OreIds.IlmeniteOre => "Ilmenit",
            OreIds.RhodochrositeOre => "Rhodochrosit",
            OreIds.CinnabarOre => "Zinnober",
            OreIds.LapisOre => "Lapislazuli",
            OreIds.OlivineOre => "Olivin",
            OreIds.SylviteOre => "Sylvin",
            OreIds.GraphiteOre => "Graphit",
            OreIds.CorundumOre => "Korund",
            OreIds.FluoriteOre => "Flussspat",
            OreIds.DiamondOre => "Diamant",
            OreIds.EmeraldOre => "Smaragd",
            OreIds.PeridotOre => "Peridot",
            OreIds.Meteorite => "Meteoreisen",
            Glazing.QuartzVein => "Quarz",
            _ => OreScan.KindOf(block) is var kind and >= 0 ? OreScan.Kinds[kind].Name : null,
        };

        /// <summary>Wie viel das ist (Stufen wie in Vintage Story).</summary>
        public static string Amount(int blocks) => blocks < 10 ? "Spuren" : blocks < 20 ? "wenig" : blocks < 40 ? "einiges" : blocks < 80 ? "viel"
            : blocks < 160 ? "sehr viel" : "riesige Mengen";

        /// <summary>Alles Erz im Würfel um <paramref name="center"/>, die häufigsten zuerst.</summary>
        public static List<(string Name, int Blocks)> Count(IBlockAccess world, BlockPos center, int radius = Radius)
        {
            var found = new Dictionary<string, int>();
            for (int dy = -radius; dy <= radius; dy++)
            {
                int y = center.Y + dy;
                if (!WorldConstants.IsInsideHeight(y)) continue;
                for (int dz = -radius; dz <= radius; dz++)
                for (int dx = -radius; dx <= radius; dx++)
                    if (NameOf(world.GetBlock(center.X + dx, y, center.Z + dz)) is { } name) found[name] = found.GetValueOrDefault(name) + 1;
            }
            return [.. found.OrderByDescending(f => f.Value).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, f.Value))];
        }
    }
}

namespace Selfcraft.Core.Server
{
    public sealed partial class GameServer
    {
        /// <summary>
        /// So viel länger hält der Brennstoff eines Ofens, dessen Wände (in diesen Lagen um <paramref name="core"/>, 3 × 3, die Mitte nur ganz oben
        /// eine Wand) alle aus Schamotte sind: Die schwächste Stufe zählt. Mit auch nur einer Feuerziegelmauer 1.
        /// </summary>
        internal double RefractoryBonus(BlockPos core, int[] layers)
        {
            int lowest = int.MaxValue;
            foreach (int dy in layers)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                ushort b = _world.GetBlock(core.Offset(dx, dy, dz));
                if (!OreIds.IsFurnaceWall(b) || dx == 0 && dz == 0 && dy == 0) continue;
                lowest = System.Math.Min(lowest, OreIds.WallTier(b));
            }
            return lowest is int.MaxValue or 0 ? 1 : OreIds.FuelBonus(lowest);
        }

        /// <summary>Rechtsklick mit der Prospektierhacke auf Fels oder Erz: Die Nahsuche sagt im Chat, welches Erz im Umkreis steckt.</summary>
        internal bool OreNodeSearch(int player, BlockPos pos, ushort block)
        {
            if (PlayerById(player) is not { } s) return false;
            if (OreIds.PickMetal(s.Inventory.SelectedStack.Id) is null || !(BlockRegistry.IsRock(block) || OreSearch.NameOf(block) is not null)) return false;
            if (_info.Settings.PropickNodeSearchRadius <= 0) return false; // Welteinstellung „Nahsuche nach Erz“: aus
            var found = OreSearch.Count(_world, pos, _info.Settings.PropickNodeSearchRadius);
            if (found.Count == 0) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Keine Erzader in der Nähe."));
            foreach (var (name, blocks) in found) s.Conn.Send(new ChatMsg(ChatKind.Reply, $"In der Nähe: {name}, {OreSearch.Amount(blocks)}."));
            EmitSound(Sound.RockChip, pos.Center);
            WearSelected(s);
            return true;
        }
    }
}
