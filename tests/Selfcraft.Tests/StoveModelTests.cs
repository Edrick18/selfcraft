using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Aussehen der Kochherde: eigener Umriss und Werkstoff, was jeder neu kann sieht man (Kacheln, Wellenanschluss, Rohrstutzen), Glut,
/// Flammen und Dampf (beim Elektroherd nur glühende Platten), Töpfe bündig auf den Ringen, kein Flimmern.
/// </summary>
public static class StoveModelTests
{
    /// <summary>Was in der Pfanne liegen kann; Gebäck und Keimkorn nimmt kein Herd.</summary>
    private static IEnumerable<ushort> Roasts() => ItemRegistry.All.Select(d => d.Id).Where(id =>
        FireRules.Cooked(id) != 0 && !Cooking.IsFireVessel(id) && id is not (ItemIds.Dough or ItemIds.RawPie or ItemIds.RawCake or ItemIds.SoakedGrain));

    [Test]
    public static void EveryStoveHasItsOwnShapeAndMaterial()
    {
        var shapes = new List<(string Name, HashSet<int> Voxels)>();
        foreach (var kind in Stoves.Kinds)
        {
            var boxes = Models.Block(Stoves.Make(kind, false))!;
            static float Area(ModelBox b) => (b.X1 - b.X0) * (b.Y1 - b.Y0) + (b.Y1 - b.Y0) * (b.Z1 - b.Z0) + (b.Z1 - b.Z0) * (b.X1 - b.X0);
            // die ersten fünf aus ihrer eigenen Kachel in der Reihe der Herde, der Elektroherd aus dem Email der Strom-Geräte, der Induktionsherd aus gebürstetem Stahl
            int stuff = kind.Induction ? EpochTiles.Tile(EpochTiles.Brushed) : kind.Electric ? Electrics.TileEnamel : BlockRegistry.TileStove0 + kind.Index;
            float share = boxes.Where(b => b.Tile == stuff).Sum(Area) / boxes.Sum(Area);
            Assert.True(share > 0.15f, $"{kind.Name}: aus seinem Werkstoff gebaut ({share:0.00})");
            var voxels = new HashSet<int>();
            for (int x = 0; x < 16; x++)
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
                if (boxes.Any(b => Inside(b, x + 0.5f, y + 0.5f, z + 0.5f, 0)))
                    voxels.Add(x + 16 * (y + 16 * z));
            foreach (var (name, other) in shapes)
            {
                double differ = 1 - (double)voxels.Intersect(other).Count() / voxels.Union(other).Count();
                // eine Familie mit gemeinsamem Leib (der Bratenwender ist der Gemauerte Herd mit Anbauten): ein Zehntel Unterschied genügt
                Assert.True(differ > 0.1, $"{kind.Name} und {name}: Umrisse zu ähnlich ({differ:0.00})");
            }
            shapes.Add((kind.Name, voxels));
            Assert.True(boxes.Any(b => b.Tile == BlockRegistry.TileStove0 + 5) == (kind.HeatsHouse && !kind.Electric),
                $"{kind.Name}: Ofenkacheln genau an denen, die das Haus mit Feuer oder Dampf heizen");

            static byte[] Icon(StoveKind k) => TextureAtlas.BuildTileRgba(BlockRegistry.Get(k.First).ItemTile);
            var icon = Icon(kind);
            var other0 = Icon(Stoves.Kinds[(kind.Index + 1) % Stoves.Kinds.Length]);
            Assert.True(!icon.SequenceEqual(other0), $"{kind.Name}: eigenes Symbol");
        }
    }

    [Test]
    public static void ShaftAndPipeConnectionsSitWhereTheNeighborMeetsThem()
    {
        var jack = Stoves.ByKey("jack_range");
        var steam = Stoves.ByKey("kitchen_range");
        // Punkte an den Blockseiten, im Modell mit der Vorderseite nach Süden: hinten, links, rechts, vorn
        (float X, float Z)[] shaft = [(8, 0.3f), (0.3f, 8), (15.7f, 8), (8, 15.7f)];
        (float X, float Z)[] flange = [(10.5f, 0.8f), (0.8f, 10.5f), (15.2f, 10.5f), (10.5f, 15.2f)];
        for (int facing = 0; facing < 4; facing++)
        foreach (var kind in Stoves.Kinds)
        {
            var boxes = Models.Block(Stoves.Make(kind, false, facing))!;
            bool Has((float X, float Z) at, float y, int tile)
            {
                var (x, z) = Anvils.Turn(facing, at.X, at.Z);
                return boxes.Any(b => b.Tile == tile && Inside(b, x, y, z, 0));
            }
            for (int side = 0; side < 4; side++)
            {
                // Eisenreif der Welle so groß wie die Muffe am Ende einer Achse (4 × 4 um die Mitte)
                Assert.True(Has(shaft[side], 6.3f, BlockRegistry.TileTransIron) == (kind == jack && side < 3),
                    $"{kind.Name} {facing}: Wellenanschluss auf Seite {side}");
                Assert.True(Has(flange[side], 8, BlockRegistry.TileSteamFlange) == (kind == steam && side == 0),
                    $"{kind.Name} {facing}: Rohrstutzen auf Seite {side}");
            }
        }
    }

    [Test]
    public static void OnlyBurningStovesGlowAndFlicker()
    {
        foreach (var kind in Stoves.Kinds)
        for (int facing = 0; facing < (kind.Faced ? 4 : 1); facing++)
        {
            ushort cold = Stoves.Make(kind, false, facing), lit = Stoves.Make(kind, true, facing);
            var litBoxes = Models.Block(lit)!;
            Assert.True(!Models.Block(cold)!.Any(b => Models.TileGlows(b.Tile)), $"{kind.Name}: kalt leuchtet nichts");
            Assert.True(Flames.Of(cold).Count == 0 && Sounds.Spot(cold) == Sound.None, $"{kind.Name}: kalt still");
            var spots = Flames.Of(lit);
            if (kind.Steam)
            {
                Assert.True(!litBoxes.Any(b => Models.TileGlows(b.Tile)), $"{kind.Name}: unter Dampf glüht nichts");
                Assert.True(spots.Count > 0 && spots.All(f => f.Look == FireLook.Steam && !f.Smoke) && Sounds.Spot(lit) == Sound.None,
                    $"{kind.Name}: nur Dampf, kein Feuer und kein Prasseln");
                Assert.True(!litBoxes.SequenceEqual(Models.Block(cold)!), $"{kind.Name}: der Zeiger steigt");
            }
            else if (kind.Electric)
            {
                // heiß glühen beide Platten von oben sichtbar; keine Flamme, kein Rauch, kein Dampf und kein Prasseln
                Assert.True(spots.Count == 0 && Sounds.Spot(lit) == Sound.None, $"{kind.Name}: kein Feuer");
                foreach (float x in new[] { 4.2f, 11.8f })
                {
                    var (px, pz) = Anvils.Turn(facing, x, 8.5f);
                    var over = litBoxes.Where(b => Inside(b, px, (b.Y0 + b.Y1) / 2, pz, 0)).MaxBy(b => b.Y1);
                    if (kind.Induction) // das Glas bleibt dunkel, es leuchtet nur der Ring darum
                    {
                        var (rx, rz) = Anvils.Turn(facing, x, 8.8f + 2.9f);
                        Assert.True(!Models.TileGlows(over.Tile) && litBoxes.Any(b => Models.TileGlows(b.Tile) && Inside(b, rx, 10.5f, rz, 0)), $"{kind.Name} {facing}: Ring bei {x} leuchtet");
                    }
                    else Assert.True(Models.TileGlows(over.Tile), $"{kind.Name} {facing}: Platte bei {x} glüht");
                }
            }
            else
            {
                Assert.True(litBoxes.Any(b => Models.TileGlows(b.Tile)), $"{kind.Name}: brennend glüht es");
                Assert.True(spots.Count > 0 && spots[0].Look == FireLook.Flame && Sounds.Spot(lit) == Sound.LoopFire, $"{kind.Name}: Flamme und Prasseln");
            }

            var front = Flames.Of(Stoves.Make(kind, true));
            for (int i = 0; i < spots.Count; i++)
            {
                var (x, z) = Anvils.Turn(facing, front[i].X, front[i].Z);
                Assert.True(Math.Abs(spots[i].X - x) < 0.01f && Math.Abs(spots[i].Z - z) < 0.01f, $"{kind.Name} {facing}: Flamme dreht mit");
            }
            foreach (var f in spots.Where(f => f.Look == FireLook.Flame))
            {
                Assert.True(f.X is > 0 and < 16 && f.Z is > 0 and < 16, $"{kind.Name}: Flamme im Block");
                Assert.True(!litBoxes.Any(b => !Models.TileGlows(b.Tile) && Inside(b, f.X, f.Y + f.Height / 2, f.Z, 0)),
                    $"{kind.Name} {facing}: Flamme steckt nicht im Gehäuse");
            }
        }
    }

    [Test]
    public static void PotsSitExactlyOnTheStove()
    {
        var found = new List<string>();
        foreach (var kind in Stoves.Kinds)
        for (int facing = 0; facing < (kind.Faced ? 4 : 1); facing++)
        {
            ushort id = Stoves.Make(kind, false, facing);
            var stove = Models.Block(id)!;
            var cases = new List<(int Slot, ItemStack Stack)>();
            for (int pot = 0; pot < kind.Pots; pot++)
            {
                int slot = pot == 0 ? Stoves.DisplayPotA : Stoves.DisplayPotB;
                cases.Add((slot, new(ItemIds.CookingPot, 1)));
                cases.Add((slot, new(ItemIds.PotMeal0, 1)));
                cases.Add((slot, new(ItemIds.Crucible, 1)));
                foreach (ushort roast in Roasts()) cases.Add((slot, new(roast, 1)));
            }
            foreach (var (slot, stack) in cases)
            {
                string what = $"{kind.Name} {facing}, Feld {slot}, {ItemRegistry.Get(stack.Id).Name}";
                var items = Empty();
                items[slot] = stack;
                var shown = Models.Shown(id, items);
                if (shown.Count == 0) { found.Add($"{what}: nichts zu sehen"); continue; }
                var corners = shown.Select(Corners).ToArray();
                float low = corners.Min(c => c.Min(p => p.Y)), high = corners.Max(c => c.Max(p => p.Y));
                if (corners.Any(c => c.Any(p => p.X < -0.01f || p.X > 16.01f || p.Y > 16.01f || p.Y < 0 || p.Z < -0.01f || p.Z > 16.01f)))
                    found.Add($"{what}: ragt aus dem Block");
                if (shown.Any(b => Samples(b).Any(p => stove.Any(s => Inside(s, p.X, p.Y, p.Z, 0.05f)))))
                    found.Add($"{what}: steckt im Herd");
                // steht: knapp unter seiner Unterseite ist Herd
                var foot = corners.Where(c => c.Min(p => p.Y) <= low + 0.15f).SelectMany(c => c).ToArray();
                float x0 = foot.Min(p => p.X), x1 = foot.Max(p => p.X), z0 = foot.Min(p => p.Z), z1 = foot.Max(p => p.Z);
                int held = 0;
                for (int i = 0; i <= 8; i++)
                for (int k = 0; k <= 8; k++)
                    if (stove.Any(s => Inside(s, x0 + (x1 - x0) * (0.02f + 0.12f * i), low - 0.16f, z0 + (z1 - z0) * (0.02f + 0.12f * k), 0)))
                        held++;
                if (held < 3) found.Add($"{what}: schwebt (unten {low:0.00}, {held} Stützpunkte)");
            }
        }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(',')]))
            Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Fehler beim Aufsetzen");
    }

    [Test]
    public static void FullStovesDoNotFlickerAndEmptyOnesShowNothing()
    {
        var found = new List<string>();
        foreach (var kind in Stoves.Kinds)
        for (int facing = 0; facing < (kind.Faced ? 4 : 1); facing++)
        foreach (bool lit in new[] { false, true })
        {
            ushort id = Stoves.Make(kind, lit, facing);
            Assert.Equal(0, Models.Shown(id, []).Count, $"{kind.Name}: leere Meldung");
            Assert.Equal(0, Models.Shown(id, Empty()).Count, $"{kind.Name}: leere Felder");
            foreach (var (potA, potB) in new[] { (ItemIds.CookingPot, ItemIds.PotMeal0), (ItemIds.RawMeat, ItemIds.RawPoultry), (ItemIds.Egg, ItemIds.Wheat) })
            {
                var items = Empty();
                items[Stoves.DisplayPotA] = new(potA, 1);
                items[Stoves.DisplayPotB] = new(potB, 1);
                var shown = Models.Shown(id, items);
                var mesh = new MeshData();
                var labels = new List<string>();
                void Add(IReadOnlyList<ModelBox> boxes, string what)
                {
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        Models.Emit(mesh, [boxes[b]], 0, 0, 0, 1, 0);
                        while (labels.Count < mesh.VertexCount / 4)
                            labels.Add($"{what} #{b} ({boxes[b].X0:0.##}, {boxes[b].Y0:0.##}, {boxes[b].Z0:0.##})-({boxes[b].X1:0.##}, {boxes[b].Y1:0.##}, {boxes[b].Z1:0.##}) {boxes[b].RotY}°");
                    }
                }
                Add(Models.Block(id)!, "Herd");
                Add(shown, "darauf");
                foreach (var hit in FlickerTests.Pairs(mesh, labels)) found.Add($"{kind.Name} {facing}, {(lit ? "brennt" : "kalt")}: {hit}");
            }
        }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(',')]))
            Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen");
    }

    /// <summary>Das Anzeigefeld eines Herds: Topf A und Topf B.</summary>
    private static ItemStack[] Empty()
    {
        var items = new ItemStack[2];
        Array.Fill(items, ItemStack.Empty);
        return items;
    }

    /// <summary>Die acht Ecken eines Quaders nach seiner Drehung (erst um X, dann Y, dann Z).</summary>
    private static (float X, float Y, float Z)[] Corners(ModelBox b)
    {
        var corners = new (float X, float Y, float Z)[8];
        for (int c = 0; c < 8; c++)
        {
            float x = ((c & 1) == 0 ? b.X0 : b.X1) - b.Ox, y = ((c & 2) == 0 ? b.Y0 : b.Y1) - b.Oy, z = ((c & 4) == 0 ? b.Z0 : b.Z1) - b.Oz;
            (y, z) = Turn(y, z, b.RotX);
            (z, x) = Turn(z, x, b.RotY);
            (x, y) = Turn(x, y, b.RotZ);
            corners[c] = (x + b.Ox, y + b.Oy, z + b.Oz);
        }
        return corners;
    }

    /// <summary>Liegt der Punkt im (gedrehten) Quader, mindestens <paramref name="inset"/> von seinen Seiten entfernt?</summary>
    private static bool Inside(ModelBox b, float x, float y, float z, float inset)
    {
        if (b.Cross) return false;
        x -= b.Ox; y -= b.Oy; z -= b.Oz;
        (x, y) = Turn(x, y, -b.RotZ);
        (z, x) = Turn(z, x, -b.RotY);
        (y, z) = Turn(y, z, -b.RotX);
        x += b.Ox; y += b.Oy; z += b.Oz;
        return x >= b.X0 + inset && x <= b.X1 - inset && y >= b.Y0 + inset && y <= b.Y1 - inset && z >= b.Z0 + inset && z <= b.Z1 - inset;
    }

    /// <summary>Punkte im Inneren eines ungedrehten oder um Y gedrehten Quaders, ein Fünftel Pixel von den Seiten.</summary>
    private static IEnumerable<(float X, float Y, float Z)> Samples(ModelBox b)
    {
        static float At(float a, float c, int i) => c - a <= 0.4f ? (a + c) / 2 : a + 0.2f + (c - a - 0.4f) * i / 4;
        for (int i = 0; i <= 4; i++)
        for (int j = 0; j <= 4; j++)
        for (int k = 0; k <= 4; k++)
        {
            float x = At(b.X0, b.X1, i) - b.Ox, y = At(b.Y0, b.Y1, j) - b.Oy, z = At(b.Z0, b.Z1, k) - b.Oz;
            (y, z) = Turn(y, z, b.RotX);
            (z, x) = Turn(z, x, b.RotY);
            (x, y) = Turn(x, y, b.RotZ);
            yield return (x + b.Ox, y + b.Oy, z + b.Oz);
        }
    }

    private static (float, float) Turn(float a, float b, float degrees)
    {
        if (degrees == 0) return (a, b);
        float r = degrees * MathF.PI / 180, s = MathF.Sin(r), c = MathF.Cos(r);
        return (a * c - b * s, a * s + b * c);
    }
}
