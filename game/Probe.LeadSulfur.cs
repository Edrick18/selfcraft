using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Blei und Schwefel im Probelauf: Bleiglanz, Weißbleierz, Pyrit und die Schwefelkruste in jedem ihrer Gesteine, Klumpen und Brocken am Boden, auf dem Regal,
/// in der Hand und im Gepäck, das Infofeld, Pfanne, Zettel und Karte, die Krusten in echten Höhlen, angeschnittene Lager und die Brocken im Gras.
/// </summary>
public partial class Probe
{
    private async Task LeadSulfurLook(GameSession s)
    {
        s.SetInventoryOpen(false);
        var home = s.Player.WorldPosition;
        string only = OS.GetEnvironment("BLEI_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        var feet = await BuildingSite(s);
        if (Part("wand")) await LeadSulfurWalls(s, feet);
        if (Part("klumpen")) await LeadSulfurLumps(s, feet);
        if (Part("suche")) await LeadSulfurSearch(s, feet);
        if (Part("hoehle")) await SulfurCaves(s, feet);
        if (Part("lager")) await LeadSulfurLodes(s, feet);
        s.Server!.ClearInventoryForTest("Probe");
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y} {home.Z}"));
        s.Client.SendChat("/zeit 12");
        await Seconds(0.5);
    }

    private static readonly OreGrade[] FourGrades = [OreGrade.Poor, OreGrade.Medium, OreGrade.Rich, OreGrade.Bountiful];

    /// <summary>Je Erz und Gestein ein Feld von fünf mal vier Blöcken: unten die vier Güten, darüber ein Stück Lager.</summary>
    private async Task LeadSulfurWalls(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        (string Name, (ushort Rock, Func<OreGrade, ushort> Ore)[] Parts)[] walls =
        [
            ("bleiglanz_pyrit", [(BlockIds.Limestone, g => Ores.Block(Ores.Lead, g)), (BlockIds.Slate, g => Ores.Block(Ores.Lead, g)), (BlockIds.Slate, g => Ores.Block(Ores.Pyrite, g))]),
            ("weissblei", [(BlockIds.Limestone, g => Minerals.Block(OreVariant.Cerussite, g)), (BlockIds.Slate, g => Minerals.Block(OreVariant.Cerussite, g)),
                (BlockIds.Sandstone, g => Minerals.Block(OreVariant.Cerussite, g)), (Rocks.Chalk, g => Minerals.Block(OreVariant.Cerussite, g))]),
            ("schwefel", [(BlockIds.Basalt, _ => Minerals.SulfurCrust), (Rocks.Andesite, _ => Minerals.SulfurCrust), (BlockIds.Limestone, _ => BlockIds.SaltpeterOre)]),
        ];
        var b = new Dictionary<BlockPos, ushort>();
        foreach (var (name, parts) in walls)
        {
            int left = -parts.Length * 5 / 2;
            for (int x = -11; x <= 11; x++) for (int y = 0; y < 5; y++) for (int z = -8; z <= -7; z++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            for (int p = 0; p < parts.Length; p++)
                for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 5; y++)
                        for (int z = -8; z <= -7; z++)
                            b[feet.Offset(left + p * 5 + x, y, z)] = z == -7 && y == 1 && x < 4 ? parts[p].Ore(FourGrades[x])
                                : z == -7 && (x, y) is ( >= 1 and <= 3, 3) or (2, 4) ? parts[p].Ore(OreGrade.Rich) : parts[p].Rock;
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Seconds(2);
            await BuildingShot(s, $"blei_1_{name}", V(left + parts.Length * 2.5 - 0.5, 0, 0.6), V(left + parts.Length * 2.5 - 0.5, 2.2, -7), 1.2);
            for (int p = 0; p < parts.Length; p++)
                await BuildingShot(s, $"blei_1_{name}_{p + 1}_{BlockRegistry.Get(parts[p].Rock).Key}", V(left + p * 5 + 2, 0, -3.4), V(left + p * 5 + 1.8, 2, -7), 0.8);
        }

        // Infofeld: Kupfer reicht nicht, Bronze schon; die Kruste gibt schon unter Kupfer nach
        for (int k = 0; k < 4; k++)
            server.SetBlocks((feet.Offset(k - 2, 1, -7), new[] { Ores.Block(Ores.Lead, OreGrade.Rich), Minerals.Block(OreVariant.Cerussite, OreGrade.Poor), Ores.Block(Ores.Pyrite, OreGrade.Medium), Minerals.SulfurCrust }[k]));
        s.Player.Teleport(V(0, 0, -4.6));
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1));
        string[] want = ["Reicher Bleiglanz | Mindestens Bronzespitzhacke (Stufe 3) |", "Armes Weißbleierz | Mindestens Bronzespitzhacke (Stufe 3) |", "Pyrit | Mindestens Bronzespitzhacke (Stufe 3) |", "Schwefelkruste |"];
        for (int k = 0; k < 4; k++)
        {
            await AimAt(s, feet.Offset(k - 2, 1, -7), 8, 8, 8);
            await Seconds(0.4);
            string text = s.Hud.LookAtText.Replace("\n", " / ");
            Note("Infofeld: " + text);
            if (!s.Hud.LookAtText.StartsWith(want[k])) Fail($"Infofeld „{want[k]}“: {text}");
            Shot($"blei_2_infofeld_{k + 1}");
        }
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. b.Keys.Select(p => (p, BlockIds.Air))]);
        await Seconds(0.6);
    }

    private async Task LeadSulfurLumps(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var window = s.InventoryScreen;
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        int[] sorts = [OreLumps.GalenaSort, OreLumps.CerussiteSort, OreLumps.PyriteSort];
        ushort[] lumps = [.. sorts.SelectMany(k => FourGrades.Select(g => OreLumps.Of(k, g)))];
        ushort[] chunks = [ItemIds.Galena, ItemIds.Cerussite, ItemIds.Pyrite, ItemIds.Sulfur, ItemIds.LeadIngot];

        // am Boden: je Sorte eine Reihe von arm bis ergiebig, davor die Brocken, der Schwefel und der Barren
        var b = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++) for (int z = -7; z <= -2; z++) b.Add((feet.Offset(x, -1, z), BlockIds.Planks));
        for (int x = -2; x <= 0; x++)
        {
            b.Add((feet.Offset(x, 0, -9), (ushort)(Shelves.Board + 4)));
            for (int y = 0; y < 3; y++) b.Add((feet.Offset(x, y, -10), BlockIds.Planks));
        }
        s.Player.Teleport(V(0, 0, 3)); // so weit weg, dass die Figur nichts aufhebt
        server.SetBlocks([.. b]);
        await Seconds(1);
        for (int k = 0; k < lumps.Length; k++) server.DropItemForTest(V(-0.75 + k % 4 * 0.45, 0.3, -4.2 + k / 4 * 0.55), new ItemStack(lumps[k], 1));
        for (int k = 0; k < chunks.Length; k++) server.DropItemForTest(V(-0.9 + k * 0.4, 0.3, -2.5), new ItemStack(chunks[k], 1));
        await Seconds(1.2);
        await BuildingShot(s, "blei_3_klumpen_boden", V(-0.1, 0, -0.5), V(-0.1, 0, -3.4), 1);
        await BuildingShot(s, "blei_3_klumpen_boden_nah", V(-2.9, 0, -3.6), V(-0.8, 0.05, -3.6), 0.7);
        foreach (double z in new[] { -3.6, -2.6 })
            foreach (double x in new[] { -0.7, 0.5 })
            {
                s.Player.Teleport(V(x, 0, z));
                await Seconds(0.9);
            }
        await Until(() => lumps.Concat(chunks).All(id => server.LooseItemCount(id) == 0), 5, "Klumpen und Brocken aufgehoben");
        server.ClearInventoryForTest("Probe");

        for (int k = 0; k < 3; k++)
            for (int g = 0; g < 4; g++) server.PutInContainerForTest(feet.Offset(k - 2, 0, -9), g, new ItemStack(lumps[k * 4 + g], g == 3 ? 2 : 1));
        await BuildingShot(s, "blei_3_klumpen_regal", V(-1, 0, -6.8), V(-1, 0.4, -9), 1.5);

        // in der Hand: die größten Klumpen und die Brocken
        s.Player.Teleport(V(0, 0, 3));
        s.Player.Body.Pitch = -0.1;
        ushort[] held = [lumps[3], lumps[7], lumps[11], ItemIds.Galena, ItemIds.Cerussite, ItemIds.Pyrite, Minerals.SulfurCrust];
        for (int k = 0; k < held.Length; k++)
        {
            await HandTo(s, k, new ItemStack(held[k], 1));
            await Seconds(0.3);
            Shot($"blei_4_hand_{k + 1}_{ItemRegistry.Get(held[k]).Key}");
        }
        server.ClearInventoryForTest("Probe");

        // Gepäck: Klumpen, Brocken und die Blöcke als Symbole; die Kurzinfo nennt den Inhalt
        ushort[] all = [.. lumps, ItemIds.ChromiteLump, .. chunks, .. FourGrades.SelectMany(g => new[] { Ores.Block(Ores.Lead, g), Minerals.Block(OreVariant.Cerussite, g), Ores.Block(Ores.Pyrite, g) }), Minerals.SulfurCrust, Minerals.LoosePyrite, Minerals.LooseCerussite];
        for (int k = 0; k < all.Length; k++) server.SetSlotForTest("Probe", k, new ItemStack(all[k], 1));
        await Until(() => all.All(id => s.Client.Inventory.CountOf(id) == 1), 3, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        foreach (ushort id in lumps.Append(ItemIds.ChromiteLump))
        {
            window.ProbeMouse = window.SlotCenterForProbe(id);
            string want = ItemRegistry.Describe(new ItemStack(id, 1));
            await Until(() => window.TooltipForProbe.StartsWith(want), 3, $"Kurzinfo „{want}“");
            Note("Kurzinfo: " + window.TooltipForProbe.Replace("\n", " / "));
        }
        await Seconds(0.3);
        Shot("blei_5_gepaeck_chromit");
        window.ProbeMouse = window.SlotCenterForProbe(lumps[2]);
        await Seconds(0.4);
        Shot("blei_5_gepaeck");
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
    }

    private async Task LeadSulfurSearch(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        byte[] Levels(params (int Ore, int Level)[] parts)
        {
            var l = new byte[OreScan.Kinds.Length];
            foreach (var (ore, level) in parts) l[ore] = (byte)level;
            return l;
        }
        // Körner: rechts nur Blei, links Zink und Kupfer daneben
        LookFrom(s, Spot(feet, 0, 0, 2), Spot(feet, 0, 0.4, -4));
        int lead = Panning.Grains(Levels((OreScan.Lead, 5))), mixed = Panning.Grains(Levels((OreScan.Lead, 4), (OreScan.Zinc, 4), (OreScan.Copper, 4)));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WashPan, 1, 0, mixed));
        await HandTo(s, 0, new ItemStack(ItemIds.WashPan, 1, 0, lead));
        await Until(() => s.Player.PanShows(lead), 3, "die Körner liegen in der Pfanne");
        await Seconds(0.6);
        Shot("blei_6_pfanne");
        server.SetOffHandForTest("Probe", ItemStack.Empty);

        await HandTo(s, 0, new ItemStack(ItemIds.CopperGeoHammer, 1));
        s.OreNote.Show(new HammerStateMsg([feet, feet.Offset(8, 0, 0), feet.Offset(0, 0, 8)], false, [.. Enumerable.Range(0, OreScan.Kinds.Length).Select(k => (byte)(k is OreScan.Lead or OreScan.Sulfur ? 5 : 1 + k % 4))]));
        await Seconds(0.8);
        if (!s.OreNote.Lines.Take(2).SequenceEqual(["Schwefel 5", "Blei 5"]) || s.OreNote.Lines.Count != OreScan.Kinds.Length) Fail("Zettel: " + string.Join(", ", s.OreNote.Lines));
        var note = s.OreNote.GetGlobalRect();
        if (note.End.Y > s.OreNote.GetViewportRect().Size.Y || note.Position.Y < 0) Fail($"der Zettel ragt aus dem Bild: {note}");
        Shot("blei_7_zettel");
        server.ClearInventoryForTest("Probe");

        // Karte: Proben um ein Bleilager; im kleinsten Fenster stehen alle Erze in einer Reihe
        for (int gz = -2; gz <= 2; gz++)
        for (int gx = -3; gx <= 3; gx++)
        {
            int x = gx * 34 + (gz & 1) * 13, z = gz * 31;
            server.RecordSampleForTest("Probe", new OreSample(SampleSource.Hammer, feet.X + x, feet.Z + z, Levels((OreScan.Lead, OreTraces.LevelAt(Math.Sqrt((x - 47) * (x - 47) + (z - 31) * (z - 31)) - 8)), (OreScan.Sulfur, gx < -1 ? 4 : 0))));
        }
        await Until(() => s.Client.Samples.Any(p => p.Levels[OreScan.Lead] == OreTraces.MaxLevel), 5, "die Proben kommen an");
        var map = s.MapScreen;
        int window = GameSettings.MapWindow;
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet die Karte");
        foreach (int size in new[] { Core.Maps.MapRules.MinWindow, window })
        {
            GameSettings.MapWindow = size;
            await Seconds(0.6);
            await ClickOn(map.OreButtonForTest(-1));
            string name = size == window ? "gross" : "klein";
            Shot($"blei_8_karte_{name}_alle");
            Button all = map.OreButtonForTest(-1), last = map.OreButtonForTest(OreScan.Kinds.Length - 1);
            // mit Namen dürfen es zwei Reihen sein, die kleinen Punkte stehen in einer
            if (last.GlobalPosition.Y > all.GlobalPosition.Y + (last.Text.Length > 0 ? last.Size.Y + 6 : 1)) Fail($"Karte {name}: Die Erze stehen in zu vielen Reihen");
            Note($"Karte {name}: Kartenfeld {map.MapFieldForTest.Size.X:0} breit, die Erze gehen von {all.GlobalPosition.X - map.MapFieldForTest.GlobalPosition.X:0} bis {last.GetGlobalRect().End.X - map.MapFieldForTest.GlobalPosition.X:0}, ein Knopf {last.Size.X:0} × {last.Size.Y:0}");
            foreach (var (ore, key) in new[] { (OreScan.Lead, "blei"), (OreScan.Sulfur, "schwefel") })
            {
                await ClickOn(map.OreButtonForTest(ore));
                await MouseAt(new Vector2(5, 5));
                Shot($"blei_8_karte_{name}_{key}");
            }
        }
        await ClickOn(map.OreButtonForTest(-1));
        await Tap(Key.Escape);
        await Until(() => !map.IsOpen, 3, "Esc schließt die Karte");
    }

    /// <summary>Je ein Fleck Schwefel im Vulkangestein und in seinem eigenen Schlot, dort, wo der Gang ihn anschneidet: unverändert, nur mit Fackeln davor.</summary>
    private async Task SulfurCaves(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 12");
        server.ClearInventoryForTest("Probe");
        var near = server.Generator.SulfurNear(feet.X, feet.Z, 1500).OrderBy(p => Math.Pow(p.X - feet.X, 2) + Math.Pow(p.Z - feet.Z, 2)).ToList();
        Note($"{near.Count} Schwefelflecken im Umkreis von 1500 Blöcken, das nächste {Math.Sqrt(Math.Pow(near[0].X - feet.X, 2) + Math.Pow(near[0].Z - feet.Z, 2)):0} Blöcke entfernt, {near.Count(p => !p.Pocket)} im Vulkangestein");
        foreach (var (name, pocket) in new[] { ("schlot", true), ("vulkan", false) })
        {
            int shots = 0;
            foreach (var p in near.Where(p => p.Pocket == pocket).Take(5))
            {
                if (shots == 2) break;
                await GoFar(s, new Vec3d(p.X + 0.5, server.Generator.SurfaceHeight(p.X, p.Z) + 1.1, p.Z + 0.5));
                ushort At(int x, int y, int z) => s.Client.World.GetBlock(new BlockPos(x, y, z));
                int reach = p.Radius + 2;
                var crusts = new List<BlockPos>();
                for (int y = p.Y - reach; y <= p.Y + reach; y++) for (int z = p.Z - reach; z <= p.Z + reach; z++) for (int x = p.X - reach; x <= p.X + reach; x++) if (At(x, y, z) == Minerals.SulfurCrust) crusts.Add(new BlockPos(x, y, z));
                // der Platz im Gang, von dem aus die meisten Krusten zu sehen sind
                bool Sees(Vec3d eye, BlockPos crust)
                {
                    double dx = crust.X + 0.5 - eye.X, dy = crust.Y + 0.5 - eye.Y, dz = crust.Z + 0.5 - eye.Z, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (len > 11) return false;
                    for (double t = 0.2; t < len; t += 0.2)
                    {
                        int x = (int)Math.Floor(eye.X + dx / len * t), y = (int)Math.Floor(eye.Y + dy / len * t), z = (int)Math.Floor(eye.Z + dz / len * t);
                        if (new BlockPos(x, y, z).Equals(crust)) return true;
                        if (At(x, y, z) != BlockIds.Air) return false;
                    }
                    return true;
                }
                (int Seen, Vec3d Stand, Vec3d To) best = default;
                for (int y = p.Y - 6; y <= p.Y + 4; y++) for (int z = p.Z - 7; z <= p.Z + 7; z++) for (int x = p.X - 7; x <= p.X + 7; x++)
                {
                    if (At(x, y, z) != BlockIds.Air || At(x, y + 1, z) != BlockIds.Air || At(x, y - 1, z) is BlockIds.Air or BlockIds.Water) continue;
                    var eye = new Vec3d(x + 0.5, y + 1.62, z + 0.5);
                    var seen = crusts.Where(c => Sees(eye, c)).ToList();
                    if (seen.Count == 0) continue;
                    var to = new Vec3d(seen.Average(c => c.X + 0.5), seen.Average(c => c.Y + 0.5), seen.Average(c => c.Z + 0.5));
                    var look = to - eye;
                    int before = seen.Count(c => { var v = new Vec3d(c.X + 0.5, c.Y + 0.5, c.Z + 0.5) - eye; return (v.X * look.X + v.Y * look.Y + v.Z * look.Z) / (v.Length * look.Length + 1e-6) > 0.8 && v.Length > 2; });
                    if (before > best.Seen) best = (before, new Vec3d(x + 0.5, y, z + 0.5), to);
                }
                Note($"Schwefel {name} bei {p.X} {p.Y} {p.Z}: {crusts.Count} Krusten, davon {best.Seen} auf einen Blick");
                if (crusts.Count == 0) Fail($"Fleck Schwefel ohne Kruste bei {p.X} {p.Y} {p.Z}");
                if (best.Seen < 6) continue;
                s.Client.SendChat(FormattableString.Invariant($"/tp {best.Stand.X} {best.Stand.Y + 0.05} {best.Stand.Z}"));
                await Seconds(2);
                // Fackeln am Boden, möglichst nah an den Krusten, wie sie einer aufstellt, der hier abbaut
                var stand = new BlockPos((int)Math.Floor(best.Stand.X), (int)Math.Round(best.Stand.Y), (int)Math.Floor(best.Stand.Z));
                var torches = new List<BlockPos>();
                foreach (var at in Enumerable.Range(0, 13 * 13 * 11).Select(i => stand.Offset(i % 13 - 6, i / 169 - 6, i / 13 % 13 - 6)).OrderBy(a => Math.Pow(a.X + 0.5 - best.To.X, 2) + Math.Pow(a.Y + 0.5 - best.To.Y, 2) + Math.Pow(a.Z + 0.5 - best.To.Z, 2)))
                    if (torches.Count < 7 && Math.Abs(at.X - stand.X) + Math.Abs(at.Z - stand.Z) > 0 && At(at.X, at.Y, at.Z) == BlockIds.Air && At(at.X, at.Y - 1, at.Z) is var floor && (BlockRegistry.IsRock(floor) || floor == Minerals.SulfurCrust)
                        && torches.All(t => Math.Abs(t.X - at.X) + Math.Abs(t.Y - at.Y) + Math.Abs(t.Z - at.Z) > 2)) torches.Add(at);
                server.SetBlocks([.. torches.Select(t => (t, BlockIds.Torch))]);
                await Seconds(1.5);
                LookFrom(s, best.Stand, best.To);
                await Seconds(0.6);
                Shot($"blei_9_hoehle_{name}_{++shots}");
            }
            if (shots == 0) Note($"kein Schwefel im {name} mit sechs Krusten auf einen Blick");
        }
    }

    /// <summary>Bleiglanz, Weißbleierz und Pyrit in echten Lagern, angeschnitten oder als Kammer, dann die Brocken im Gras über ihren Nestern.</summary>
    private async Task LeadSulfurLodes(GameSession s, BlockPos feet)
    {
        var gen = s.Server!.Generator;
        s.Client.SendChat("/zeit 12");
        double Far(int x, int z) => Math.Sqrt(Math.Pow(x - feet.X, 2) + Math.Pow(z - feet.Z, 2));
        int Depth(Deposit d) => gen.SurfaceHeight(d.X, d.Z) - d.Y;
        bool Free(Deposit d) => gen.Structures.PlansNear(d.X, d.Z, 30).Count == 0
            && new[] { (0, 0), (18, 0), (-18, 0), (0, 18), (0, -18) }.All(o => gen.GroundAt(d.X + o.Item1, d.Z + o.Item2) is { Flooded: false } g && Math.Abs(g.Height - gen.SurfaceHeight(d.X, d.Z)) < 9);
        var near = gen.DepositsNear(feet.X, feet.Z, 1800).Where(d => d.Kind is DepositKind.Lead or DepositKind.Pyrite).OrderBy(d => Far(d.X, d.Z)).ToList();
        foreach (var kind in new[] { DepositKind.Lead, DepositKind.Pyrite })
            Note($"{near.Count(d => d.Kind == kind)} Lager und Nester {kind} im Umkreis von 1800 Blöcken, das nächste {near.Where(d => d.Kind == kind).Select(d => Far(d.X, d.Z)).DefaultIfEmpty(9999).First():0} Blöcke entfernt");
        ushort Host(Deposit d) => gen.HostRock(d.X, d.Y, d.Z);
        (string Name, Func<Deposit, bool> Is, bool Chamber)[] cuts =
        [
            ("bleiglanz_kalk", d => d.Kind == DepositKind.Lead && d.Variant != OreVariant.Cerussite && d.Casing == 0 && Host(d) == BlockIds.Limestone, true),
            ("bleiglanz_schiefer", d => d.Kind == DepositKind.Lead && d.Variant != OreVariant.Cerussite && d.Casing == 0 && Host(d) == BlockIds.Slate, true),
            ("weissblei", d => d is { Kind: DepositKind.Lead, Variant: OreVariant.Cerussite, Nest: false } && Free(d) && Depth(d) <= 14, false),
            ("pyrit", d => d is { Kind: DepositKind.Pyrite, Nest: false }, true),
        ];
        var used = new HashSet<Deposit>();
        foreach (var (name, fits, chamber) in cuts)
        {
            if (near.Where(d => fits(d) && !used.Contains(d) && gen.GroundAt(d.X, d.Z) is { Flooded: false }).FirstOrDefault(d => Whole(gen, d)) is not { RadiusH: > 0 } d)
            {
                Note($"kein unversehrtes Lager für „{name}“ im Umkreis von 1800 Blöcken");
                continue;
            }
            used.Add(d);
            await CutOpen(s, d, false, name, chamber);
        }
        foreach (ushort lump in new[] { Minerals.LooseCerussite, Minerals.LoosePyrite })
        {
            var nest = near.Where(d => d.Nest && d.Hint == lump).FirstOrDefault(Free);
            if (nest.RadiusH > 0) await LumpsLook(s, nest);
            else Fail($"kein Nest mit „{BlockRegistry.Get(lump).Name}“ im Umkreis von 1800 Blöcken");
        }
    }
}
