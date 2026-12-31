using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Landschaft und abgestorbene Bäume: <c>LandShow</c> stellt das tote Holz aus (jede Form von nahem, Symbole, in der Hand, am Boden); <c>LandPlaces</c> fliegt zu den nächsten
/// Inselketten, Felsnadeln, Sümpfen, Überhängen und toten Bäumen und nimmt jeden Ort von nahem, von weitem und von oben auf.
/// </summary>
public partial class Probe
{
    private async Task LandShow(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 16);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 13.5));

        // Je Holz ein Baum: Stamm mit Ästen, reihum mit Rinde, kahl, bemoost
        for (int page = 0; page < 3; page++)
        {
            var put = new List<(BlockPos, ushort)>();
            for (int k = 0; k < 5; k++)
            {
                int wood = page * 5 + k;
                if (wood >= WildWood.Count) break;
                for (int bark = 0; bark < 3; bark++)
                {
                    int x = cx - 11 + k * 5 + bark % 2, z = cz - 2 - bark * 3;
                    ushort trunk = DeadWood.Trunk(wood, (DeadBark)bark), limb = DeadWood.Limb(wood, bark == 1);
                    int height = 4 + bark;
                    for (int y = 1; y <= height; y++) put.Add((new BlockPos(x, g + y, z), trunk));
                    put.Add((new BlockPos(x + 1, g + height - 1, z), limb));
                    put.Add((new BlockPos(x + 2, g + height - 1, z), limb));
                    put.Add((new BlockPos(x + 2, g + height, z), limb));
                    put.Add((new BlockPos(x - 1, g + height - 2, z), limb));
                }
            }
            await ClutterSet(s, put, $"tote Bäume {page}");
            await LandView(s, new Vec3d(cx + 0.5, g + 4.5, cz + 8.5), new Vec3d(cx + 0.5, g + 3, cz - 4), $"tot_baeume_{page}", 70);
            if (page == 0)
            {
                await LandView(s, new Vec3d(cx - 9, g + 2.4, cz + 1.6), new Vec3d(cx - 10.4, g + 1.2, cz - 2), "tot_fuss", 60);
                await LandView(s, new Vec3d(cx - 8.4, g + 6.4, cz + 1.2), new Vec3d(cx - 10.4, g + 4.2, cz - 2), "tot_bruch", 55);
                await LandView(s, new Vec3d(cx - 6.8, g + 3.2, cz - 5.2), new Vec3d(cx - 8.4, g + 2.4, cz - 8), "tot_moos", 60);
            }
            await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        }

        // Liegendes, Stümpfe, trockene Stämme in allen Lagen, Bretter daraus
        var low = new List<(BlockPos, ushort)>();
        for (int wood = 0; wood < WildWood.Count; wood++)
        {
            int x = cx - 9 + wood % 7 * 3, z = cz - wood / 7 * 5;
            low.Add((new BlockPos(x, g + 1, z), DeadWood.Stump(wood)));
            low.Add((new BlockPos(x, g + 1, z - 2), DeadWood.Fallen(wood, false)));
            low.Add((new BlockPos(x + 1, g + 1, z - 2), DeadWood.Fallen(wood, false)));
        }
        await ClutterSet(s, low, "Stümpfe");
        await LandView(s, new Vec3d(cx - 5, g + 3.6, cz + 5), new Vec3d(cx - 5, g + 1, cz - 1), "tot_stuempfe_1", 65);
        await LandView(s, new Vec3d(cx + 5, g + 3.6, cz + 5), new Vec3d(cx + 5, g + 1, cz - 1), "tot_stuempfe_2", 65);
        await ClutterSet(s, [.. low.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        var dry = new List<(BlockPos, ushort)>
        {
            (new BlockPos(cx - 3, g + 1, cz), DeadWood.DryLog), (new BlockPos(cx - 3, g + 2, cz), DeadWood.DryLog), (new BlockPos(cx - 1, g + 1, cz), (ushort)(DeadWood.DryLog + 1)),
            (new BlockPos(cx, g + 1, cz), (ushort)(DeadWood.DryLog + 1)), (new BlockPos(cx + 2, g + 1, cz), (ushort)(DeadWood.DryLog + 2)), (new BlockPos(cx + 4, g + 1, cz), BlockIds.Log),
        };
        await ClutterSet(s, dry, "trockene Stämme");
        await LandView(s, new Vec3d(cx + 0.5, g + 3, cz + 4.6), new Vec3d(cx + 0.5, g + 1.4, cz + 0.5), "tot_staemme", 62);
        await ClutterSet(s, [.. dry.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        s.Hud.Visible = true;

        // Symbole und Hand
        ushort[] items = [DeadWood.DryLog, DeadWoodItems.DryFirewood, ItemIds.Firewood, BlockIds.Log];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 8));
        await Until(() => s.Client.Inventory[items.Length - 1].Id == items[^1], 5, "trockenes Holz im Rucksack");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("tot_symbole");
        s.SetInventoryOpen(false);
        foreach (int slot in new[] { 0, 1 })
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.8);
            Shot($"tot_hand_{slot}");
        }
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Ein Bild von einem Punkt der Welt auf einen anderen, mit Sicht bis ins Fernland.</summary>
    private async Task LandView(GameSession s, Vec3d from, Vec3d to, string name, float fov = 65, double settle = 0.4)
    {
        var camera = new Camera3D { Fov = fov, Near = 0.05f, Far = 5000 };
        AddChild(camera);
        var old = GetViewport().GetCamera3D();
        camera.Current = true;
        double end = Time.GetTicksUsec() / 1e6 + settle;
        do
        {
            camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
            await Frame();
        } while (Time.GetTicksUsec() / 1e6 < end);
        Shot(name);
        if (old is not null) old.Current = true;
        camera.QueueFree();
        await Frame();
    }

    /// <summary>Alle Stellen eines Rasters um die Landestelle, die nächsten zuerst.</summary>
    private static IEnumerable<(int X, int Z)> LandGrid(int hx, int hz, int step, int range)
    {
        for (int r = 0; r * step <= range; r++)
        for (int j = -r; j <= r; j++)
        for (int i = -r; i <= r; i += Math.Abs(j) == r ? 1 : Math.Max(1, 2 * r)) yield return (hx + i * step, hz + j * step);
    }

    private async Task LandPlaces(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Hud.Visible = false;
        int Ground(int x, int z) => Math.Max(gen.SurfaceHeight(x, z), gen.GroundAt(x, z).Water);

        // Ein Ort: der Spieler steht daneben, Bilder von nahem aus Augenhöhe, von weitem und von oben
        async Task Place(string name, int x, int z, double yaw, double near, double far, double up, int lift = 0, bool onlyNear = false)
        {
            s.Client.SendChat("/zeit 11");
            var (dx, dz) = (Math.Sin(yaw), Math.Cos(yaw));
            int g = Ground(x, z), px = (int)(x + dx * near), pz = (int)(z + dz * near);
            Note($"Land, {name}: ({x}, {g}, {z}), {gen.MeanTemperature?.Invoke(x, z):0} °C, {gen.ZoneAt(x, z)}, {gen.LandformAt(x, z)}, {Math.Sqrt(Math.Pow(x - hx, 2) + Math.Pow(z - hz, 2)):0} Blöcke von der Landestelle");
            await RuinsStand(s, new Vec3d(px + 0.5, Ground(px, pz) + 1.05, pz + 0.5));
            await Seconds(7);
            await RuinsSettle(s);
            await Until(() => s.FarLand.Settled, 60, $"{name}: Fernland vollständig");
            var at = new Vec3d(x + 0.5, g + 2 + lift, z + 0.5);
            await LandView(s, new Vec3d(px + 0.5, Ground(px, pz) + 2.7, pz + 0.5), at, $"land_{name}_nah", 70, 0.8);
            if (onlyNear) return;
            await LandView(s, new Vec3d(x + dx * far, g + far * 0.35 + 12, z + dz * far), at, $"land_{name}_fern", 60, 0.8);
            await LandView(s, new Vec3d(x + 0.5 + dx, g + up, z + 0.5 + dz), new Vec3d(x + 0.5, g, z + 0.5), $"land_{name}_oben", 62, 0.8);
        }

        // Überhänge: von unten gesehen, von der offenen Seite
        foreach (var kind in Enum.GetValues<OverhangKind>())
        {
            var bodies = LandGrid(hx, hz, TerrainGenerator.OverhangCell, 4000).Select(p => gen.OverhangIn((int)Math.Floor(p.X / (double)TerrainGenerator.OverhangCell), (int)Math.Floor(p.Z / (double)TerrainGenerator.OverhangCell)))
                .OfType<Overhang>().Where(b => b.Kind == kind).Take(2).ToList();
            if (bodies.Count < 2) Fail($"Land: nur {bodies.Count} mal {kind} im Umkreis");
            for (int k = 0; k < bodies.Count; k++)
            {
                var b = bodies[k];
                // die offene Seite: wo der Boden unter dem Fels am tiefsten liegt, dort steht der Betrachter
                double best = double.MinValue, yaw = 0;
                for (int n = 0; n < 24; n++)
                {
                    double a = n * Math.PI / 12, open = 0;
                    for (int d = 1; d < 22; d++)
                    {
                        int x = b.X + (int)(Math.Sin(a) * d), z = b.Z + (int)(Math.Cos(a) * d), h = gen.SurfaceHeight(x, z);
                        if (kind == OverhangKind.Arch) open -= b.At(x, z) != 0 ? 20 : 0; // quer zum Bogen, durch ihn hindurch
                        open -= b.Solid(x, h + 1, z) || b.Solid(x, h + 2, z) ? 6 : h > b.Level ? h - b.Level : 0;
                        if (kind != OverhangKind.Arch && b.At(x, z) != 0) open += 2;
                    }
                    if (open > best) (best, yaw) = (open, a);
                }
                await Place($"{kind}_{k}", b.X, b.Z, yaw, kind == OverhangKind.Ledge ? 21 : kind == OverhangKind.Arch ? 27 : 19, 60, 55, kind == OverhangKind.Ledge ? -4 : kind == OverhangKind.Arch ? 6 : 3);
            }
        }
        if (System.Environment.GetEnvironmentVariable("SELFCRAFT_LANDNUR") == "fels") return;

        if (LandGrid(hx, hz, 60, 9000).FirstOrDefault(p => gen.LandformAt(p.X, p.Z) is { Kind: LandformKind.Needles, Weight: > 0.97 } && Spires(p.X, p.Z) >= 6) is { X: > 0 } needles)
            await Place("nadeln", needles.X, needles.Z, 0.7, 38, 150, 130, 14);
        else Fail("Land: keine Felsnadeln im Umkreis");
        int Spires(int x, int z) => Enumerable.Range(0, 169).Count(i => gen.SurfaceHeight(x + (i % 13 - 6) * 5, z + (i / 13 - 6) * 5) > WorldConstants.SeaLevel + 34);

        var marshes = LandGrid(hx, hz, 90, 12000).Where(p => gen.MarshAt(p.X, p.Z) > 0.97 && gen.MarshAt(p.X + 200, p.Z) > 0.97 && gen.MarshAt(p.X, p.Z + 200) > 0.97 && gen.IsSwamp(p.X, p.Z, gen.SurfaceHeight(p.X, p.Z)))
            .Take(400).ToList();
        if (marshes.Count == 0) Fail("Land: kein großer Sumpf im Umkreis");
        else
        {
            var first = marshes[0];
            await Place("sumpf", first.X, first.Z, 2.4, 26, 110, 110, 1);
            var other = marshes.FirstOrDefault(p => Math.Abs(p.X - first.X) + Math.Abs(p.Z - first.Z) > 1500);
            if (other.X > 0) await Place("sumpf2", other.X, other.Z, 0.4, 26, 110, 110, 1);
        }

        var chain = LandGrid(hx, hz, TerrainGenerator.ChainCell, 16000).Select(p => gen.ChainIn((int)Math.Floor(p.X / (double)TerrainGenerator.ChainCell), (int)Math.Floor(p.Z / (double)TerrainGenerator.ChainCell)))
            .OfType<IslandChain>().OrderBy(c => Math.Pow(c.X - hx, 2) + Math.Pow(c.Z - hz, 2)).FirstOrDefault();
        if (chain is null) Fail("Land: keine Inselkette im Umkreis");
        else
        {
            var big = chain.Islands.MaxBy(i => i.Radius);
            await Place("insel", (int)big.X, (int)big.Z, 1.1, big.Radius + 6, big.Radius + 90, 170, 2);
        }

        // Tote Bäume, wie sie wirklich dastehen: je Form einer im Wald, im Sumpf und an der Baumgrenze
        var seen = new HashSet<(DeadTreeForm, DeadBark)>();
        foreach (var tree in gen.DeadTreesIn(hx - 700, hz - 700, hx + 700, hz + 700).OrderBy(t => Math.Pow(t.X - hx, 2) + Math.Pow(t.Z - hz, 2)))
        {
            if (!seen.Add((tree.Form, tree.Bark))) continue;
            await Place($"baum_{tree.Form}_{tree.Bark}", tree.X, tree.Z, 0.6, 7, 0, 0, tree.Form == DeadTreeForm.Standing ? 2 : 0, onlyNear: true);
            if (seen.Count >= 8) break;
        }
        s.Hud.Visible = true;
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y + 0.2} {home.Z}"));
        await Seconds(3);
    }
}
