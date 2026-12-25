using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Gestein: alle zwölf nebeneinander roh, als Quader und poliert, was aus ihnen in der Welt liegt, dann aus der echten Welt je eine Felswand der fünf
/// Großräume, lose Steine im Gras und ein Schacht bis fast auf den Grundfels.
/// </summary>
public partial class Probe
{
    /// <summary>Bilder in <c>gestein_*.png</c>.</summary>
    private async Task RocksLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        bool Alive(string where)
        {
            if (!s.Client.IsDead && !s.Hud.DeathVisible) return true;
            Fail($"Gestein: Die Figur ist gestorben ({where})");
            return false;
        }

        async Task Put(Dictionary<BlockPos, ushort> b, string what)
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => b.All(p => At(p.Key) == p.Value), 12, what);
            await Seconds(1);
        }

        // ---------------- Zwölf Wände: roh, Quader, poliert, in der Sonne und in einer Kammer bei Fackeln ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < Rocks.Count; i++)
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 9; y++)
                    b[P(-12 + i * 2 + x, y, -11)] = y < 3 ? Rocks.All[i] : y < 6 ? Masonry.Ashlar(i) : Masonry.Polished(i);
        await Put(b, "Gesteinswände stehen");
        await BuildingShot(s, "gestein_01_alle", V(0, 0, 2), V(0, 4.2, -11), 1.5);
        await BuildingShot(s, "gestein_02_alt", V(-6, 0, -3.5), V(-6, 3.6, -11));
        await BuildingShot(s, "gestein_03_neu", V(6, 0, -3.5), V(6, 3.6, -11));
        b.Clear();
        for (int x = -13; x <= 12; x++)
        for (int z = -11; z <= -2; z++)
        {
            b[P(x, 9, z)] = BlockIds.Planks;
            if (z == -2 || x is -13 or 12)
                for (int y = 0; y < 9; y++) b[P(x, y, z)] = BlockIds.Planks;
        }
        for (int x = -11; x <= 11; x += 2) b[P(x, 0, -8)] = BlockIds.Torch;
        for (int x = -10; x <= 10; x += 4) b[P(x, 3, -3)] = BlockIds.Torch;
        for (int x = -10; x <= 10; x += 4) b[P(x, 2, -3)] = BlockIds.Planks;
        await Put(b, "Kammer mit Fackeln steht");
        for (int i = 0; i < 4; i++)
        {
            await BuildingShot(s, $"gestein_04_kammer_{i + 1}", V(-9 + i * 6, 0, -5.5), V(-9 + i * 6, 2, -11), 1.5);
        }

        // ---------------- Im Freien: Wand, Findlinge, Geröll, lose Steine, Treppen ----------------
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
        await BuildingSite(s);
        b.Clear();
        for (int i = 0; i < Rocks.Count; i++)
        {
            int x = -12 + i * 2;
            for (int y = 0; y < 3; y++) b[P(x, y, -12)] = b[P(x + 1, y, -12)] = Rocks.All[i];
            b[P(x, 0, -8)] = BlockIds.ErraticOf(Rocks.All[i], false);
            b[P(x + 1, 0, -8)] = BlockIds.ErraticOf(Rocks.All[i], true);
            b[P(x, 0, -6)] = BlockIds.RubbleOf(Rocks.All[i]);
            b[P(x, 0, -4)] = Rocks.LooseOf(Rocks.All[i]);
        }
        await Put(b, "Findlinge, Geröll und lose Steine liegen");
        await BuildingShot(s, "gestein_06_frei_alt", V(-6, 1.5, -0.5), V(-6, 0.4, -8));
        await BuildingShot(s, "gestein_07_frei_neu", V(6, 1.5, -0.5), V(6, 0.4, -8));
        await BuildingShot(s, "gestein_08_lose_alt", V(-7, 0, -1.6), V(-7, 0, -4));
        await BuildingShot(s, "gestein_09_lose_neu", V(5, 0, -1.6), V(5, 0, -4));
        await BuildingShot(s, "gestein_10_geroell_neu", V(5, 0, -3.8), V(5, 0, -6));

        // ---------------- Echte Welt ----------------
        var gen = server.Generator;
        int hx = (int)home.X, hz = (int)home.Z;
        bool In(GeoProvince kind, int x, int z) => gen.GeologyAt(x, z) is var g && g.Kind == kind && g.Weight > 0.6;
        // Tafelberge, Schluchten und Karst bestehen überall aus Schichten, Gipfel aus Granit: Das Typische zeigt die jeweils andere Form
        bool Typical(GeoProvince kind, int x, int z) => In(kind, x, z)
            && (gen.LandformAt(x, z).Kind is LandformKind.Mesa or LandformKind.Canyon or LandformKind.Karst) == (kind is GeoProvince.Platform or GeoProvince.Basin);
        foreach (var (kind, name) in new[] { (GeoProvince.Platform, "tafel"), (GeoProvince.Shield, "schild"), (GeoProvince.Fold, "falten"), (GeoProvince.Volcanic, "vulkan"), (GeoProvince.Basin, "becken") })
        {
            await TravelTo(s, ProbeScenery.Cliff(gen, hx, hz, 7000, (x, z) => Typical(kind, x, z)), $"Felswand {name}", "gestein_wand_" + name);
            await TravelTo(s, ProbeScenery.LooseStones(gen, hx, hz, 5000, (x, z) => In(kind, x, z)), $"lose Steine {name}", "gestein_lose_" + name);
            if (!Alive(name)) return;
        }

        // ---------------- Schacht bis fast auf den Grundfels ----------------
        int[] depths = [12, 26, 40, 54, 68, 82];
        foreach (var (kind, name) in new[] { (GeoProvince.Platform, "tafel"), (GeoProvince.Volcanic, "vulkan") })
        {
            if (ProbeScenery.LooseStones(gen, hx, hz, 6000, (x, z) => In(kind, x, z)) is not { } spot || !await TravelTo(s, spot, $"Schacht {name}", $"gestein_schacht_{name}_ort")) continue;
            var top = spot.Feet;
            b.Clear();
            for (int y = 10; y < top.Y + 4; y++)
            for (int x = -2; x <= 2; x++)
            for (int z = -8; z <= -2; z++) b[new BlockPos(top.X + x, y, top.Z + z)] = BlockIds.Air;
            for (int x = -2; x <= 2; x++)
            for (int z = -8; z <= -2; z++) b[new BlockPos(top.X + x, top.Y - 6, top.Z + z)] = BlockIds.Planks; // Deckel: unten ist es finster wie im Berg
            foreach (int deep in depths.Where(d => top.Y - d >= 14)) b[new BlockPos(top.X, top.Y - deep - 1, top.Z - 2)] = Glazing.Block;
            for (int y = 12; y < top.Y - 8; y += 4)
                foreach (int x in new[] { -2, 2 })
                foreach (int z in new[] { -6, -3 })
                {
                    b[new BlockPos(top.X + x, y, top.Z + z)] = BlockIds.Planks;
                    b[new BlockPos(top.X + x, y + 1, top.Z + z)] = BlockIds.Torch;
                }
            await Put(b, "Schacht gegraben");
            var rows = Enumerable.Range(10, top.Y - 12).Reverse().Select(y => gen.HostRock(top.X, y, top.Z - 9)).ToList();
            var parts = new List<string>();
            for (int i = 0, run = 1; i < rows.Count; i++, run++)
                if (i + 1 == rows.Count || rows[i + 1] != rows[i]) { parts.Add($"{BlockRegistry.Get(rows[i]).Name} {run}"); run = 0; }
            Note($"Schacht {name} von oben: " + string.Join(", ", parts));
            foreach (int deep in depths)
            {
                int y = top.Y - deep;
                if (y < 14) break;
                s.Client.SendChat($"/tp {top.X + 0.5} {y + 0.05} {top.Z - 1.4}".Replace(',', '.')); // über den Server, sonst zählt der Weg nach unten als Sturz
                await Until(() => Math.Abs(s.Player.WorldPosition.Y - y) < 1, 10, $"Schacht {name}, {deep} Blöcke tief");
                await BuildingShot(s, $"gestein_schacht_{name}_{deep:00}", new Vec3d(top.X + 0.5, y + 0.02, top.Z - 1.4), new Vec3d(top.X + 0.5, y + 1, top.Z - 8.5), 1.5);
                if (!Alive($"Schacht {name}, {deep} Blöcke tief")) return;
            }
        }

        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }
}
