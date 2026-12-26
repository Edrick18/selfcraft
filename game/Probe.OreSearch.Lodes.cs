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
/// Lagerstätten im Probelauf: ein Gang quer und der Länge nach, eine Linse, ein Flöz und eine Phosphoritlage im Anschnitt (davor wird das Gelände
/// weggenommen), die Brocken im Gras über den Nestern und die Spur eines Erzfelds in der Waschpfanne.
/// </summary>
public partial class Probe
{
    private async Task LodesLook(GameSession s, BlockPos feet)
    {
        var gen = s.Server!.Generator;
        s.Client.SendChat("/zeit 12");
        s.Server.ClearInventoryForTest("Probe");
        double Far(int x, int z) => Math.Sqrt(Math.Pow(x - feet.X, 2) + Math.Pow(z - feet.Z, 2));
        int Depth(Deposit d) => gen.SurfaceHeight(d.X, d.Z) - d.Y;
        bool Free(Deposit d) => gen.Structures.PlansNear(d.X, d.Z, 30).Count == 0
            && new[] { (0, 0), (18, 0), (-18, 0), (0, 18), (0, -18) }.All(o => gen.GroundAt(d.X + o.Item1, d.Z + o.Item2) is { Flooded: false } g && Math.Abs(g.Height - gen.SurfaceHeight(d.X, d.Z)) < 9);
        var near = gen.DepositsNear(feet.X, feet.Z, 1800).OrderBy(d => Far(d.X, d.Z)).ToList();
        bool Straight(Deposit d) => Math.Max(Math.Abs(d.Ux), Math.Abs(d.Uz)) > 0.93;

        (string Name, Func<Deposit, bool> Is, bool Across)[] cuts =
        [
            ("gang_quer", d => d.Form == DepositForm.Vein && d.Kind == DepositKind.Copper && Straight(d) && Depth(d) <= 36, true),
            ("gang_laengs", d => d is { Form: DepositForm.Vein, Volume: > 60 } && Straight(d) && Depth(d) <= 40, false),
            ("linse", d => d.Form == DepositForm.Lens && d.Variant == OreVariant.Limonite && Straight(d) && Depth(d) <= 20, false),
            ("floez", d => d is { Form: DepositForm.Seam, Kind: DepositKind.Coal, Nest: false } && Straight(d) && Depth(d) <= 30, false),
            ("phosphorit", d => d is { Kind: DepositKind.Phosphorite, Casing: 0, Volume: > 300 } && Depth(d) <= 34, false),
        ];
        var used = new HashSet<Deposit>(); // jeder Anschnitt an einem anderen Lager: Die Grube davor bliebe sonst im Bild
        foreach (var (name, fits, across) in cuts)
        {
            if (near.Where(d => fits(d) && !used.Contains(d) && Free(d)).FirstOrDefault(d => Whole(gen, d)) is not { RadiusH: > 0 } d)
            {
                Fail($"kein Lager für den Anschnitt „{name}“ in der Nähe");
                continue;
            }
            used.Add(d);
            await CutOpen(s, d, across, name);
        }

        // Brocken im Gras: über jedem Nest dieselbe Sorte wie darunter
        foreach (ushort lump in new[] { BlockIds.LooseCopper, Minerals.LooseMalachite, BlockIds.LooseTin, BlockIds.LooseIron, Minerals.LooseLimonite, Minerals.LooseMagnetite, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LooseLignite, Minerals.LoosePyrite, Minerals.LooseCerussite })
        {
            var nest = near.Where(d => d.Nest && d.Hint == lump).FirstOrDefault(Free);
            if (nest.RadiusH > 0) await LumpsLook(s, nest);
            else Note($"kein Nest mit „{BlockRegistry.Get(lump).Name}“ im Umkreis von 1800 Blöcken");
        }
        await FieldTraceLook(s, feet, near);
    }

    /// <summary>Hat keine Höhle und kein Bauwerk das Lager angefressen? Fertige Chunks, nur die Säulen durch die Mitte.</summary>
    private static bool Whole(TerrainGenerator gen, Deposit d)
    {
        var chunks = new Dictionary<ChunkPos, Chunk>();
        int ore = 0, there = 0;
        for (int k = -d.RadiusH; k <= d.RadiusH; k++)
            foreach (var (x, z) in new[] { (d.X + k, d.Z), (d.X, d.Z + k) })
            {
                var slice = gen.SliceOf(d, x, z);
                for (int y = slice.From; y <= slice.To; y++)
                {
                    if (!slice.Holds(y)) continue;
                    var pos = new BlockPos(x, y, z);
                    if (!chunks.TryGetValue(pos.Chunk, out var chunk)) chunks[pos.Chunk] = chunk = gen.Generate(pos.Chunk);
                    ore++;
                    if (OreScan.KindOf(chunk.Get(x & WorldConstants.ChunkMask, y & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask)) == OreTraces.KindOf(d.Kind)) there++;
                }
            }
        return ore > 0 && there >= 0.97 * ore;
    }

    /// <summary>Hinreisen und warten, bis Gelände und Server so weit sind.</summary>
    private async Task GoFar(GameSession s, Vec3d to)
    {
        s.Client.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
        await Until(() => (s.Player.WorldPosition - to).Length < 12, 10, "angekommen");
        await Until(() => s.Renderer.IsMeshed(to.ToBlockPos().Chunk), 40, "Gelände geladen");
        await Seconds(3);
    }

    /// <summary>
    /// Nimmt vor der Mitte des Lagers alles weg und fotografiert die stehen gebliebene Wand; <paramref name="chamber"/>: nur eine Kammer mit Decke, für Lager,
    /// die zu tief für eine offene Grube liegen.
    /// </summary>
    private async Task CutOpen(GameSession s, Deposit d, bool across, string name, bool chamber = false)
    {
        var server = s.Server!;
        int top = server.Generator.SurfaceHeight(d.X, d.Z);
        // Blick entlang der Achse, die am ehesten längs (quer: am ehesten quer) zum Lager liegt
        bool alongX = Math.Abs(d.Ux) >= Math.Abs(d.Uz) == across;
        var big = server.Generator.Grown(d); // so groß steckt es im Boden
        int half = Math.Clamp((alongX ? big.HalfZ : big.HalfX) + 3, 10, 22), room = 15, low = Math.Max(4, d.Y - big.RadiusV - 3), high = Math.Min(WorldConstants.WorldHeight - 2, top + 26);
        BlockPos At(int side, int y, int front) => alongX ? new BlockPos(d.X + front, y, d.Z + side) : new BlockPos(d.X + side, y, d.Z + front);
        if (chamber) // die Kammer umfasst genau das Erz in der Wand, dann reicht das Fackellicht bis dorthin
        {
            int[] seam = [.. Enumerable.Range(-half, 2 * half + 1).Select(side => server.Generator.SliceOf(d, At(side, 0, 0).X, At(side, 0, 0).Z)).SelectMany(p => Enumerable.Range(p.From, Math.Max(0, p.To - p.From + 1)).Where(p.Holds))];
            (low, high) = (seam.Min() - 2, seam.Max() + 3);
        }
        var behind = At(0, 0, -5); // hinter der Wand, dort bleibt der Boden stehen
        await GoFar(s, new Vec3d(behind.X + 0.5, server.Generator.SurfaceHeight(behind.X, behind.Z) + 1.1, behind.Z + 0.5));
        var pit = new List<(BlockPos, ushort)>();
        for (int y = high; y >= low; y--)
        for (int front = 1; front <= room; front++)
        for (int side = -half; side <= half; side++)
            if (s.Client.World.GetBlock(At(side, y, front)) != BlockIds.Air) pit.Add((At(side, y, front), BlockIds.Air));
        for (int front = 1; front <= room; front++)
        for (int side = -half; side <= half; side++) pit.Add((At(side, low - 1, front), BlockIds.Stone));
        // je kleiner das Lager, desto näher heran, und Fackeln vor der Wand: In der Tiefe liegt sie im Schatten
        var stand = At(0, low, Math.Clamp((int)(1.4 * (alongX ? d.HalfZ : d.HalfX)), 7, room - 2));
        server.SetBlocks([.. pit]);
        var torches = Enumerable.Range(-half / 2, half + 1).SelectMany(k => new[] { (At(2 * k, low, 2), BlockIds.Torch), (At(2 * k, low, 4), BlockIds.Torch) }).Where(t => !t.Item1.Equals(stand)).ToArray();
        server.SetBlocks(torches);
        await Until(() => s.Client.World.GetBlock(stand) == BlockIds.Air && s.Client.World.GetBlock(stand.Offset(0, -1, 0)) == BlockIds.Stone, 10, "der Anschnitt ist frei");
        var middle = At(0, d.Y, 1).Center;
        s.Client.SendChat(FormattableString.Invariant($"/tp {stand.X + 0.5} {low + 0.05} {stand.Z + 0.5}")); // versetzen, nicht hinunterfallen
        await Seconds(4);
        LookFrom(s, new Vec3d(stand.X + 0.5, low, stand.Z + 0.5), middle);
        await Seconds(0.4);
        Shot("lager_" + name);
        int ore = 0, seen = 0;
        var slices = Enumerable.Range(-half, 2 * half + 1).Select(side => (side, server.Generator.SliceOf(d, At(side, 0, 0).X, At(side, 0, 0).Z)));
        foreach (var (side, slice) in slices)
            for (int y = slice.From; y <= slice.To; y++)
            {
                if (!slice.Holds(y)) continue;
                ore++;
                if (OreScan.KindOf(s.Client.World.GetBlock(At(side, y, 0))) == OreTraces.KindOf(d.Kind)) seen++;
            }
        Note($"Anschnitt {name}: {BlockRegistry.Get(d.Ore).Name}, Form {d.Form}, {top - d.Y} Blöcke tief, {d.Long:0.0} × {d.Wide:0.0} × {d.Thick:0.0}, Kern rund {d.Volume:0}, gewachsen rund {big.Volume:0} Blöcke; in der Wand {seen} von {ore} Erzblöcken");
        if (seen < ore * 0.7) Fail($"im Anschnitt {name} fehlt Erz ({seen} von {ore})");
    }

    /// <summary>Die Brocken über einem Nest aus der Nähe; unter jedem liegt höchstens zwölf Blöcke tief sein Erz.</summary>
    private async Task LumpsLook(GameSession s, Deposit d)
    {
        var gen = s.Server!.Generator;
        int top = gen.SurfaceHeight(d.X, d.Z);
        await GoFar(s, new Vec3d(d.X + 0.5, top + 1.1, d.Z + 3.4));
        string key = BlockRegistry.Get(d.Hint).Key, name = BlockRegistry.Get(d.Hint).Name;
        var lumps = new List<BlockPos>();
        for (int z = d.Z - d.HalfZ; z <= d.Z + d.HalfZ; z++)
        for (int x = d.X - d.HalfX; x <= d.X + d.HalfX; x++)
        {
            int h = gen.SurfaceHeight(x, z);
            if (s.Client.World.GetBlock(new BlockPos(x, h + 1, z)) != d.Hint) continue;
            lumps.Add(new BlockPos(x, h + 1, z));
            if (!Enumerable.Range(1, TerrainGenerator.HintDepth).Any(k => OreScan.KindOf(s.Client.World.GetBlock(new BlockPos(x, h - k, z))) == OreTraces.KindOf(d.Kind))) Fail($"unter dem Brocken bei {x} {z} liegt kein Erz");
        }
        Note($"Nest {BlockRegistry.Get(d.Ore).Name}, {top - d.Y} Blöcke tief: {lumps.Count} × {name}");
        if (lumps.Count == 0)
        {
            Fail($"kein Brocken über dem Nest ({key})");
            return;
        }
        // Zwei Blöcke vor dem mittleren Brocken, auf der ebensten Seite; das Gras ringsum kommt weg, es verdeckt ihn sonst
        var lump = lumps.MinBy(l => Math.Pow(l.X - d.X, 2) + Math.Pow(l.Z - d.Z, 2));
        var stand = new[] { (X: 0, Z: 2), (X: 2, Z: 0), (X: 0, Z: -2), (X: -2, Z: 0) }.Select(o => new BlockPos(lump.X + o.X, gen.SurfaceHeight(lump.X + o.X, lump.Z + o.Z) + 1, lump.Z + o.Z)).MinBy(o => Math.Abs(o.Y - lump.Y));
        var grass = new List<(BlockPos, ushort)>();
        for (int z = lump.Z - 6; z <= lump.Z + 6; z++)
        for (int x = lump.X - 6; x <= lump.X + 6; x++)
        for (int y = gen.SurfaceHeight(x, z) + 1; y <= gen.SurfaceHeight(x, z) + 3; y++)
        {
            var pos = new BlockPos(x, y, z);
            ushort id = s.Client.World.GetBlock(pos);
            if (id != BlockIds.Air && !BlockRegistry.IsLoose(id) && BlockRegistry.Get(id).Material == BlockMaterial.Plant) grass.Add((pos, BlockIds.Air));
        }
        s.Server.SetBlocks([.. grass]);
        await Until(() => grass.All(g => s.Client.World.GetBlock(g.Item1) == BlockIds.Air), 5, "das Gras ist weg");
        LookFrom(s, new Vec3d(stand.X + 0.5, stand.Y + 0.02, stand.Z + 0.5), new Vec3d(lump.X + 0.5, lump.Y + 0.1, lump.Z + 0.5));
        await Seconds(1.2);
        Shot("lager_brocken_" + key);
    }

    /// <summary>Links in der Hand die Pfanne vom Rand eines Kupferfelds, rechts die von einem Lager darin: erst eine schwache Spur, dann viele Körner.</summary>
    private async Task FieldTraceLook(GameSession s, BlockPos feet, List<Deposit> near)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var field = gen.FieldsNear(feet.X, feet.Z, 1200).Where(f => f is { Kind: DepositKind.Copper, Spare: false }).MinBy(f => Math.Pow(f.X - feet.X, 2) + Math.Pow(f.Z - feet.Z, 2))!;
        var lode = field.Deposits.First(d => !d.Nest);
        var edge = Enumerable.Range(0, 64).Select(i => (X: field.X + (int)(Math.Cos(i * Math.PI / 32) * (field.Radius + 120)), Z: field.Z + (int)(Math.Sin(i * Math.PI / 32) * (field.Radius + 120))))
            .First(p => server.TracesForTest(p.X, p.Z)[OreScan.Copper] == 1);
        byte[] weak = server.TracesForTest(edge.X, edge.Z), strong = server.TracesForTest(lode.X, lode.Z);
        Note($"Kupferfeld {Math.Sqrt(Math.Pow(field.X - feet.X, 2) + Math.Pow(field.Z - feet.Z, 2)):0} Blöcke vom Start, {field.Deposits.Length} Lager; 120 Blöcke vor dem Feld: {string.Join(" ", weak)}, auf dem Lager: {string.Join(" ", strong)}");
        if (strong[OreScan.Copper] != OreTraces.MaxLevel) Fail("auf dem Lager nicht die höchste Stufe");
        int rich = Panning.Grains(strong), poor = Panning.Grains(weak);
        int y = gen.SurfaceHeight(lode.X, lode.Z);
        await GoFar(s, new Vec3d(lode.X + 0.5, y + 1.1, lode.Z + 0.5));
        LookFrom(s, new Vec3d(lode.X + 0.5, y + 1.02, lode.Z + 0.5), new Vec3d(lode.X + 0.5, y + 1.4, lode.Z - 5.5));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WashPan, 1, 0, poor));
        await HandTo(s, 0, new ItemStack(ItemIds.WashPan, 1, 0, rich));
        await Until(() => s.Player.PanShows(rich), 3, "die Körner liegen in der Pfanne");
        await Seconds(0.6);
        Shot("lager_feldspur_pfannen");
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.ClearInventoryForTest("Probe");
    }
}
