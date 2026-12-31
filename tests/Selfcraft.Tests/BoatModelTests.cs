using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Formen, Kacheln, Bauschritte und Rezepte der Boote. Wie sie fahren, prüft <see cref="BoatBodyTests"/>.</summary>
public static class BoatModelTests
{
    private const float Px = 16;

    private static IEnumerable<Vector3> Corners(ModelBox b)
    {
        const float rad = MathF.PI / 180;
        var about = new Vector3(b.Ox, b.Oy, b.Oz);
        var turn = Matrix4x4.CreateRotationX(b.RotX * rad) * Matrix4x4.CreateRotationY(b.RotY * rad) * Matrix4x4.CreateRotationZ(b.RotZ * rad);
        for (int c = 0; c < 8; c++)
        {
            var p = new Vector3((c & 1) == 0 ? b.X0 : b.X1, (c & 2) == 0 ? b.Y0 : b.Y1, (c & 4) == 0 ? b.Z0 : b.Z1);
            yield return Vector3.Transform(p - about, turn) + about;
        }
    }

    /// <summary>Je Boot und Teil (der Text bis zum Doppelpunkt) die Zahl der Funde und die ersten beiden.</summary>
    private static string Summary(List<string> found) => string.Join("", found.GroupBy(f => f[..f.IndexOf(':')])
        .Select(g => $"\n    {g.Count(),4} × {string.Join(" | ", g.Take(2))}"));

    // ---------------- Form und Stoßkörper ----------------

    /// <summary>
    /// Der Rumpf bleibt in dem Rechteck, mit dem das Boot anstößt (vorn und hinten schmaler). Hinausragen dürfen nur Stücke, die dafür vorgesehen
    /// sind: Riemen, Mast, Segel, Leinen und Aufbauten, und die nur über der Wasserlinie. Räder drehen sich im Kasten, das Netz schleppt hinterher.
    /// </summary>
    [Test]
    public static void EveryHullFitsTheBodyThatCollides()
    {
        const float slack = 0.6f; // Pixel: Nieten, Seile und Kanten dürfen auftragen
        var wrong = new List<string>();
        foreach (var def in Boats.All)
        {
            var form = Models.Boat(def.Kind);
            float half = (float)def.HalfLength * Px, wide = (float)def.HalfWidth * Px, high = (float)def.Height * Px, water = (float)def.Draft * Px;
            foreach (var piece in form.Pieces)
            {
                if (piece.Mover is BoatMover.OarRight or BoatMover.OarLeft or BoatMover.NetOut or BoatMover.Boom or BoatMover.Sail or BoatMover.Furled
                    or BoatMover.Sheet or BoatMover.Jib or BoatMover.JibFurled or BoatMover.Pennant) continue;
                foreach (var corner in Corners(piece.Box))
                {
                    var p = corner + form.Pivot(piece.Mover);
                    float along = MathF.Abs(p.Z) / half, room = wide * (1 - 0.45f * MathF.Max(0, along - 0.6f) / 0.4f);
                    bool inside = along * half <= half + slack && MathF.Abs(p.X) <= room + slack && p.Y >= -slack && p.Y <= high + slack;
                    if (inside || piece.Free && p.Y > water) continue;
                    if (piece.Mover is BoatMover.WheelRight or BoatMover.WheelLeft && MathF.Abs(p.Z) < half && MathF.Abs(p.X) <= wide + slack) continue;
                    wrong.Add($"{def.Name}, {piece.Mover}, Schritt {piece.Step}/{piece.Piece}: Ecke ({p.X:0.0}, {p.Y:0.0}, {p.Z:0.0}) px, Platz ±{room:0.0}, bis {high:0.0} hoch, ±{half:0.0} lang");
                    break;
                }
            }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Stücke ragen aus dem Stoßkörper: {Summary(wrong)}");
    }

    /// <summary>Der Rumpf füllt seinen Stoßkörper auch aus, sonst stieße man an Luft.</summary>
    [Test]
    public static void EveryHullFillsItsBody()
    {
        foreach (var def in Boats.All)
        {
            var form = Models.Boat(def.Kind);
            var points = form.Pieces.Where(p => p.Mover == BoatMover.Hull && !p.Free).SelectMany(p => Corners(p.Box)).ToArray();
            float longest = points.Max(p => p.Z) - points.Min(p => p.Z), widest = points.Max(p => p.X) - points.Min(p => p.X);
            Assert.True(longest > def.HalfLength * 2 * Px * 0.92, $"{def.Name}: {longest:0} von {def.HalfLength * 2 * Px:0} px lang");
            Assert.True(widest > def.HalfWidth * 2 * Px * 0.85, $"{def.Name}: {widest:0} von {def.HalfWidth * 2 * Px:0} px breit");
        }
    }

    /// <summary>Unter jedem Platz ist eine Bank in der Höhe, in der die Figur sitzt, und die Füße stehen nicht unter dem Boden.</summary>
    [Test]
    public static void EverySeatHasABench()
    {
        foreach (var def in Boats.All)
        {
            if (def.Drive == BoatDrive.Paddle) continue; // auf dem Floß kniet man
            var boxes = Models.Boat(def.Kind).Boxes(BoatMover.Hull);
            for (int i = 0; i < def.Seats.Length; i++)
            {
                var seat = def.Seats[i];
                if (Selfcraft.Core.Content.Animals.BoatFittings.SlotOfSeat(def.Kind, i) >= 0) boxes = [.. boxes, .. BoatFitTests.Standing(def.Kind, Selfcraft.Core.Content.Animals.BoatFittings.SlotOfSeat(def.Kind, i), Selfcraft.Core.Content.Animals.AnimalIds.BoatSeat)]; // Bank auf dem Stellplatz
                float x = (float)seat.X * Px, z = (float)seat.Z * Px, bench = ((float)seat.Y + BoatMotion.Bench) * Px;
                bool found = boxes.Any(b =>
                {
                    var c = Corners(b).ToArray();
                    return c.Min(p => p.X) <= x && c.Max(p => p.X) >= x && c.Min(p => p.Z) <= z + 2 && c.Max(p => p.Z) >= z - 2 && MathF.Abs(c.Max(p => p.Y) - bench) < 1.2f;
                });
                Assert.True(found, $"{def.Name}, Platz {i}: keine Bank bei ({x:0.0}, {bench:0.0}, {z:0.0}) px");
                // vor der Bank ist Fußboden, und zwar genau dort, wo die Füße stehen
                float feet = (float)seat.Y * Px, front = z - 6, stance = Selfcraft.Core.Content.Animals.BoatFittings.SlotOfSeat(def.Kind, i) >= 0 ? 1.2f : 2; // am Bug läuft der Boden spitz zu
                float under = boxes.Where(b => b.RotX == 0 && b.RotY == 0 && b.RotZ == 0 && b.X0 <= x + stance && b.X1 >= x - stance && b.Z0 <= front && b.Z1 >= front && b.Y1 < bench)
                    .Select(b => b.Y1).DefaultIfEmpty(-99).Max();
                Assert.True(MathF.Abs(under - feet) < 1.2f, $"{def.Name}, Platz {i}: Boden bei {under:0.0} statt {feet:0.0} px: {string.Join(", ", boxes.Where(b => b.RotX == 0 && b.RotY == 0 && b.RotZ == 0 && b.X0 <= x + stance && b.X1 >= x - stance && b.Z0 <= front && b.Z1 >= front && b.Y1 < bench).Select(b => $"{b.X0:0.0}…{b.X1:0.0}/{b.Y0:0.0}…{b.Y1:0.0}/{b.Z0:0.0}…{b.Z1:0.0}"))}");
            }
        }
    }

    /// <summary>Der Quader um 180° um die Hochachse gedreht.</summary>
    private static ModelBox Turned(ModelBox b) =>
        b with { X0 = -b.X1, X1 = -b.X0, Z0 = -b.Z1, Z1 = -b.Z0, Ox = -b.Ox, Oz = -b.Oz, RotX = -b.RotX, RotZ = -b.RotZ };

    [Test]
    public static void NoBoatFlickers()
    {
        var found = new List<string>();
        foreach (var kind in Enum.GetValues<BoatKind>())
        {
            var form = Models.Boat(kind);
            var hull = form.Boxes(BoatMover.Hull);
            // jedes bewegte Teil für sich und in Ruhe am Rumpf; Glut und kalte Asche, Lampe an und aus sieht man nie zugleich
            foreach (var mover in form.Movers)
            {
                var m = new MeshData();
                var labels = new List<string>();
                void Add(IReadOnlyList<ModelBox> boxes, Vector3 at, string what)
                {
                    for (int i = 0; i < boxes.Count; i++)
                    {
                        int before = m.VertexCount / 4;
                        Models.Emit(m, [boxes[i]], at.X / Px, at.Y / Px, at.Z / Px, 1, 0);
                        for (int q = m.VertexCount / 4 - before; q > 0; q--) labels.Add($"{what} #{i}");
                    }
                }
                int own = 0;
                // die Riemen sind gleich gebaut, der linke steht andersherum in seiner Dolle
                Add(mover == BoatMover.OarLeft ? [.. form.Boxes(mover).Select(Turned)] : form.Boxes(mover), form.Pivot(mover), mover.ToString());
                own = labels.Count;
                if (mover != BoatMover.Hull) Add(hull, default, "Rumpf");
                foreach (var hit in FlickerTests.Pairs(m, labels, own)) found.Add($"{Boats.Get(kind).Name}, {mover}: {hit}");
            }
        }
        foreach (ushort id in (ushort[])[.. BoatItems.Ids, Selfcraft.Core.Content.LateIds.RubberBoat, Selfcraft.Core.Content.LateIds.Hovercraft])
        {
            var m = new MeshData();
            var boxes = (Models.ItemForm(id) ?? Models.ModernItem(id))!;
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            foreach (var hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")])) found.Add($"{ItemRegistry.Get(id).Name} als Gegenstand: {hit}");
        }
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen: {Summary(found)}");
    }

    /// <summary>Die Tragflügel reichen auch ausgefahren noch bis in den Rumpf und liegen dann unter der Kante, an der der Rumpf aufhört.</summary>
    [Test]
    public static void FoilsStayInTheHullWhenTheyGoDown()
    {
        var form = Models.Boat(BoatKind.Foil);
        float keel = form.Pieces.Where(p => p.Mover == BoatMover.Hull && p.Step <= 0).Min(p => Corners(p.Box).Min(c => c.Y));
        var struts = form.Boxes(BoatMover.Foils).Where(b => b.Y1 - b.Y0 > Models.FoilDrop + 1).ToArray();
        Assert.Equal(4, struts.Length, "vier Stelzen");
        foreach (var s in struts) Assert.True(s.Y1 - Models.FoilDrop > keel + 0.5f, $"Stelze bei z {s.Z0:0.0} endet {s.Y1 - Models.FoilDrop:0.0} px hoch, der Kiel liegt bei {keel:0.0}");
        Assert.True(form.Boxes(BoatMover.Foils).Any(b => b.Y1 - Models.FoilDrop < -3), "die Flügel tauchen tiefer als der Rumpf");
        Assert.True(struts.Any(b => MathF.Abs((b.X0 + b.X1) / 2 - Models.FoilStrut.X) < 0.6f && MathF.Abs((b.Z0 + b.Z1) / 2 - Models.FoilStrut.Z) < 0.6f), "das Kielwasser beginnt an der vorderen Stelze");
    }

    // ---------------- Bauen ----------------

    /// <summary>Jedes Stück, das man anbringt, sieht man; Bretter zählen zu viert, mit dem ersten jedes Bunds kommt eine Planke dazu.</summary>
    [Test]
    public static void EveryPieceAddedShows()
    {
        foreach (var def in Boats.All)
        {
            var form = Models.Boat(def.Kind);
            int Count(int step, int added) => form.Movers.Sum(m => form.Boxes(m, step, added).Count);
            Assert.True(def.Steps.Length == 0 || Count(0, 0) > 0, $"{def.Name}: der Kiel allein ist zu sehen");
            for (int step = 0; step < def.Steps.Length; step++)
            {
                for (int added = 1; added <= def.Steps[step].Count; added += def.Steps[step].Bundle)
                    Assert.True(Count(step, added) > Count(step, added - 1), $"{def.Name}, {def.Steps[step].Name}: Stück {added} von {def.Steps[step].Count} ändert nichts");
                Assert.Equal(Count(step + 1, 0), Count(step, def.Steps[step].Count), $"{def.Name}, {def.Steps[step].Name}: mit dem letzten Stück ist der Schritt fertig");
            }
            Assert.Equal(form.Pieces.Count, Count(def.Steps.Length, 0), $"{def.Name}: nach allen Schritten ist alles dran");
            Assert.True(def.Steps.Length == 0 || form.TightStep >= 1 && form.TightStep <= def.Steps.Length, $"{def.Name}: wann der Rumpf dicht ist");
        }
    }

    // ---------------- Kacheln und Gegenstände ----------------

    [Test]
    public static void EveryTileIsPaintedAndUnlikeTheOthers()
    {
        int n = TextureAtlas.TileSize;
        var tiles = Enumerable.Range(0, BoatTiles.Count).Select(k => (Name: $"Fläche {k}", Tile: BoatTiles.Of(k)))
            .Concat(BoatItems.Ids.Select(id => (Name: ItemRegistry.Get(id).Name, Tile: Modern.IconTile(id)))).ToArray();
        var pictures = tiles.Select(t => Enumerable.Range(0, n * n).Select(i => TextureAtlas.PixelHi(t.Tile, i % n, i / n)).ToArray()).ToArray();
        for (int a = 0; a < tiles.Length; a++)
        {
            int filled = pictures[a].Count(p => p.A > 0);
            Assert.True(filled > n * n / 8, $"{tiles[a].Name}: nur {filled} Bildpunkte");
            for (int b = 0; b < a; b++)
            {
                int same = Enumerable.Range(0, n * n).Count(i => pictures[a][i] == pictures[b][i] && pictures[a][i].A > 0);
                Assert.True(same < filled / 2, $"{tiles[a].Name} und {tiles[b].Name} sind zu {same * 100 / filled} % gleich");
            }
        }
    }

    [Test]
    public static void EveryItemHasItsOwnForm()
    {
        foreach (ushort id in (ushort[])[.. BoatItems.Ids, Selfcraft.Core.Content.LateIds.RubberBoat, Selfcraft.Core.Content.LateIds.Hovercraft])
        {
            var boxes = (Models.ItemForm(id) ?? Models.ModernItem(id))!;
            string name = ItemRegistry.Get(id).Name;
            Assert.True(boxes.Count >= 7, $"{name}: {boxes.Count} Quader");
            var points = boxes.SelectMany(Corners).ToArray();
            Assert.True(points.All(p => MathF.Min(p.X, MathF.Min(p.Y, p.Z)) > -2 && MathF.Max(p.X, MathF.Max(p.Y, p.Z)) < 18), $"{name}: passt in seinen Block");
            Assert.True(MathF.Abs(points.Average(p => p.X) - 8) < 3 && MathF.Abs(points.Average(p => p.Z) - 8) < 3, $"{name}: liegt in der Mitte");
        }
    }

    // ---------------- Rezepte ----------------

    [Test]
    public static void AStartedBoatSaysWhatIsMissing()
    {
        var row = Boats.Get(BoatKind.RowBoat);
        Assert.Equal($"Planken: noch {row.Steps[1].Count - 4} × " + Recipes.IngredientName(Recipes.AnyBoard), BoatItems.Missing(row, 1, 4), "vier Planken sind schon daran");
        Assert.Equal("", BoatItems.Missing(row, row.Steps.Length, 0), "fertig");
        Assert.Equal("", BoatItems.Missing(Boats.Get(BoatKind.Raft), 0, 0), "das Floß braucht nichts mehr");
    }

    [Test]
    public static void EveryItemCanBeCrafted()
    {
        var recipes = BoatItems.Recipes().ToArray();
        Assert.True(recipes.All(r => r.Id is >= 1540 and <= 1579) && recipes.Select(r => r.Id).Distinct().Count() == recipes.Length, "Nummern 1540 bis 1579, keine doppelt");
        foreach (ushort id in BoatItems.Ids)
        {
            var r = recipes.Single(x => x.Output.Id == id);
            var grid = new ItemStack[Recipes.GridSize];
            Array.Fill(grid, ItemStack.Empty);
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(Recipes.Variants(r.Inputs[i]).First(), r.Amount(i));
            if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(ItemIds.FlintAxe, 1);
            Assert.Equal(id, Recipes.Match(grid)?.Output.Id ?? 0, $"{ItemRegistry.Get(id).Name}: das Raster gibt genau das");
            Assert.True(ItemCatalog.Source(id).Length > 0, $"{ItemRegistry.Get(id).Name}: Hilfetext");
        }
        // Aufs Wasser kommt man ohne Metall
        foreach (ushort id in (ushort[])[ItemIds.Raft, ItemIds.Paddle])
            Assert.True(recipes.Single(r => r.Output.Id == id).Inputs.All(i => i is Recipes.AnyLog or ItemIds.Stick or ItemIds.Rope), $"{ItemRegistry.Get(id).Name}: aus Holz und Seil");
    }

    /// <summary>
    /// Alles, was in Kiel und Bauschritte geht, ist zu bekommen, und zwar in der Epoche des Boots: Stahl erst ab der Industrie, Strom erst ab
    /// der Epoche Strom, Platinen erst in der Moderne.
    /// </summary>
    [Test]
    public static void EveryMaterialBelongsToItsEpoch()
    {
        var first = new Dictionary<ushort, Epoch>
        {
            [ItemIds.Stick] = Epoch.Stone, [ItemIds.Cordage] = Epoch.Stone, [ItemIds.Rope] = Epoch.Stone, [ItemIds.Tallow] = Epoch.Stone, [ItemIds.StoneChunk] = Epoch.Stone,
            [Recipes.AnyLog] = Epoch.Stone, [ItemIds.Paddle] = Epoch.Stone, [Recipes.AnyBoard] = Epoch.Copper, [ItemIds.Linen] = Epoch.Stone,
            [Selfcraft.Core.Content.ToolItems.PlumbAndSquare] = Epoch.Stone, [ItemIds.Firewood] = Epoch.Stone,
            [Metals.Ingot(Metal.Copper)] = Epoch.Copper, [Metals.Ingot(Metal.Bronze)] = Epoch.Bronze, [ItemIds.BronzePlate] = Epoch.Bronze,
            [Metals.Ingot(Metal.Iron)] = Epoch.Iron, [ItemIds.IronPlate] = Epoch.Iron, [Recipes.AnyGear] = Epoch.Mechanics,
            [ItemIds.SteelPlate] = Epoch.Industry, [BlockIds.SteamEngine] = Epoch.Industry, [ItemIds.CastIronPipe] = Epoch.Industry, [ItemIds.CopperWire] = Epoch.Mechanics,
            [BlockIds.ElectricMotor] = Epoch.Electric, [BlockIds.Battery] = Epoch.Electric,
            [Selfcraft.Core.Content.EpochIds.Rubber] = Epoch.Electric, [Selfcraft.Core.Content.LateIds.Bearing] = Epoch.Electric, [Selfcraft.Core.Content.LateIds.TitanSheet] = Epoch.Modern,
            [ItemIds.Glass] = Epoch.Modern, [ItemIds.CircuitBoard] = Epoch.Modern, [ItemIds.ControlBoard] = Epoch.Modern,
        };
        Epoch Needs(ushort item)
        {
            if (first.TryGetValue(item, out var e)) return e;
            var r = BoatItems.Recipes().Concat(Selfcraft.Core.Content.LateItems.Recipes()).SingleOrDefault(x => x.Output.Id == item);
            Assert.True(r is not null, $"{Recipes.IngredientName(item)}: ohne Epoche in diesem Test");
            return r!.Inputs.Select(Needs).Max();
        }
        foreach (var def in Boats.All)
            foreach (ushort item in def.Steps.Select(s => s.Item).Prepend(def.Item))
            {
                Assert.True(Needs(item) <= def.Epoch, $"{def.Name} ({def.Epoch}): {Recipes.IngredientName(item)} gibt es erst ab {Needs(item)}");
                foreach (ushort v in Recipes.Variants(item).Take(1))
                    Assert.True(ItemCatalog.RecipesFor(v).Any() || ItemCatalog.ProcessesFor(v).Any() || ItemCatalog.Source(v).Length > 0, $"{def.Name}: woher kommt {ItemRegistry.Get(v).Name}?");
            }
        foreach (var def in Boats.All.Skip(1)) // außer beim Floß braucht der Kiel etwas aus der Epoche oder wenigstens aus der davor
            Assert.True((int)Needs(def.Item) >= (int)def.Epoch - 1, $"{def.Name}: der Kiel ist schon in {Needs(def.Item)} zu bauen");
    }
}
