using System.Diagnostics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Körper der Dinge, die kein voller Block sind (<see cref="Bulk"/>): Man geht nicht mehr durch Gefäße, Geräte und Achsen, und niemand bleibt darin stecken.</summary>
public static class BulkTests
{
    private static readonly BlockPos At = new(5, 101, 5);

    private static ChunkMap Floor()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = -8; x < 24; x++)
        for (int z = -8; z < 24; z++)
        for (int y = 96; y <= 100; y++)
            map.SetBlock(new BlockPos(x, y, z), BlockIds.Stone);
        return map;
    }

    private static string Of(GateBox b) => $"{b.X0},{b.Y0},{b.Z0}–{b.X1},{b.Y1},{b.Z1}";

    /// <summary>
    /// Jeder nicht feste Block ist eingeordnet: mit Körper oder ausdrücklich ohne. Wird der Test bei einem neuen Block rot, gehört dieser in eine Gruppe von
    /// <see cref="Bulk.Groups"/>.
    /// </summary>
    [Test]
    public static void EveryBlockThatIsNotSolidHasAGroup()
    {
        var stray = BlockRegistry.All.Where(d => !d.Solid && Bulk.GroupOf(d.Id) is null).Select(d => $"{d.Id} {d.Key} ({d.Name})").ToList();
        Assert.True(stray.Count == 0, $"ohne Zuordnung in Bulk.Groups (mit Körper oder ausdrücklich ohne?): {string.Join(", ", stray)}");
        var used = BlockRegistry.All.Select(d => Bulk.GroupOf(d.Id)).OfType<BulkGroup>().ToHashSet();
        Assert.Equal("", string.Join(", ", Bulk.Groups.Where(g => !used.Contains(g)).Select(g => g.Name)), "Gruppen ohne einen einzigen Block");
        foreach (var g in Bulk.Groups)
            Assert.True(g.Body is not null || g.Why.Length > 0, $"{g.Name}: ohne Körper braucht es einen Grund");
        foreach (var d in BlockRegistry.All)
            Assert.Equal(Bulk.GroupOf(d.Id) is { Body: not null }, Bulk.Has(d.Id), $"{d.Key}: Tabelle");
        foreach (ushort id in new[] { BlockIds.Vessel, BlockIds.ReedBasket, BlockIds.Trough, BlockIds.FruitPress, BlockIds.Axle, BlockIds.StoragePipe, BlockIds.OilLamp, GroundPiles.From + 1 })
            Assert.True(Bulk.Has(id), $"{BlockRegistry.Get(id).Name} hält auf");
        foreach (ushort id in new[] { BlockIds.Air, BlockIds.Water, BlockIds.TallGrass, BlockIds.BerryBushRipe, BlockIds.Torch, BlockIds.SnowLayer, BlockIds.Lever, BlockIds.LooseSticks, BlockIds.GroundStorage })
            Assert.True(!Bulk.Has(id), $"{BlockRegistry.Get(id).Name} hält nicht auf");
        // die Kästen folgen der Lage: Achse nach Osten und Achse nach Norden liegen quer zueinander
        Assert.Equal("0,6,6–16,10,10 | 6,6,0–10,10,16", string.Join(" | ", new[] { BlockIds.Axle, BlockIds.AxleZ }.Select(id => Of(Bulk.Boxes(new ChunkMap(), 0, 0, 0, id)[0]))), "Achsen");
    }

    /// <summary>
    /// Ein fester Block ohne eigenen Körper hält als voller Block auf. Bei einem flachen (bis 9 Pixel) stieße man deutlich darüber an Luft; der Test nennt ihn. Die Ausnahmen
    /// halten seit jeher voll auf: Heißes und Stacheliges besteigt man nicht, und auf dem Blasebalg steht niemand.
    /// </summary>
    [Test]
    public static void FlatSolidBlocksStopOnlyAsHighAsTheyAre()
    {
        string[] full = ["Siedepfanne", "Räucherpfanne", "Einfacher Blasebalg", "Kugelkaktus"];
        var map = new ChunkMap();
        map.PutChunk(new Chunk(new ChunkPos(0, 0, 0), BlockIds.Air));
        bool StopsAbove(BlockDef d)
        {
            map.SetBlock(new BlockPos(5, 5, 5), d.Id);
            return Chiseled.SolidIn(map, 5, 5, 5, 5.3, 5 + (d.Box.Y1 + 2) / 16.0, 5.3, 5.7, 5.99, 5.7);
        }
        var flat = BlockRegistry.All.Where(d => d.Solid && d.Render == RenderKind.Model && d.Box.Y1 <= 9 && StopsAbove(d)).ToList();
        var stray = flat.Where(d => !full.Any(d.Name.StartsWith)).Select(d => $"{d.Id} {d.Key} ({d.Name}, {d.Box.Y1} Pixel hoch)").ToList();
        Assert.True(stray.Count == 0, $"fest und flach, hält aber als voller Block auf; in Bulk.Groups unter „fest, aber kleiner als ein Block“ eintragen: {string.Join(", ", stray)}");
        Assert.Equal("", string.Join(", ", full.Where(n => !flat.Any(d => d.Name.StartsWith(n)))), "Ausnahmen, die es nicht mehr gibt");
    }

    /// <summary>Der Körper ragt nirgends mehr als zwei Pixel über das hinaus, was man sieht, und ist nicht winzig dagegen; Rohre in jeder Verbindung.</summary>
    [Test]
    public static void BodiesStayInsideWhatOneSees()
    {
        const float most = 2.01f;
        var wrong = new List<string>();
        void Compare(string what, GateBox b, (float X0, float Y0, float Z0, float X1, float Y1, float Z1) seen)
        {
            if (b.X0 < seen.X0 - most || b.Y0 < seen.Y0 - most || b.Z0 < seen.Z0 - most || b.X1 > seen.X1 + most || b.Y1 > seen.Y1 + most || b.Z1 > seen.Z1 + most)
                wrong.Add($"{what}: Körper {Of(b)}, zu sehen {seen.X0:0.0},{seen.Y0:0.0},{seen.Z0:0.0}–{seen.X1:0.0},{seen.Y1:0.0},{seen.Z1:0.0}");
        }
        foreach (var d in BlockRegistry.All)
        {
            if (Bulk.GroupOf(d.Id) is not { Body: { } body } g) continue;
            var forms = body(d.Id);
            foreach (var form in forms)
                foreach (var b in form)
                    Assert.True(b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16, $"{d.Key}: Kasten {Of(b)}");
            if (g.Solid) continue; // Haufen und Taschen zeichnet das Spiel nach ihrem Inhalt
            if (forms.Length == 1)
                foreach (var look in Bulk.Looks(d.Id))
                    foreach (var b in forms[0]) Compare(d.Key, b, look);
            else
                for (int mask = 0; mask < forms.Length; mask++)
                {
                    if (Draft.IsFlume(d.Id) && (mask & 0b1100) != 0 || StorageParts.Is(d.Id) && (mask >> StorageParts.Face(d.Id) & 1) != 0) continue;
                    var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.Connected(d.Id, Selfcraft.Core.Content.HomeIds.IsRailing(d.Id) ? mask << 8 : Selfcraft.Core.Content.LeisureIds.IsBasin(d.Id) ? mask | Selfcraft.Core.Content.LeisureShapes.InPool : mask)); // Geländer: je Richtung der Treppe darunter; Becken: in der Welt immer mit dieser Marke
                    foreach (var b in forms[mask]) Compare($"{d.Key} verbunden {mask:b6}", b, (x0 * 16, y0 * 16, z0 * 16, x1 * 16, y1 * 16, z1 * 16));
                }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Körper ragen heraus:\n{string.Join("\n", wrong.DistinctBy(w => w[..w.IndexOf(' ')]).Take(40))}");
    }

    /// <summary>
    /// Die Gegenrichtung: Wird ein Modell größer als der Kasten im Blockverzeichnis, ginge man in seinen Rand hinein. Der Körper reicht deshalb überall bis auf drei
    /// Pixel an das heran, was man im eigenen Block sieht. Ausgenommen ist, was mit Absicht kleiner ist oder aus einzelnen Stücken besteht; bei Betten zählt nur die
    /// Liegefläche (nicht Kopfbrett und Himmel), bei Brenngruben die Höhe, über die man noch steigt, bei mehreren Abwandlungen nur ihr gemeinsamer Teil.
    /// </summary>
    [Test]
    public static void BodiesFillWhatOneSees()
    {
        const float most = 3.01f;
        string[] smaller = ["Beregner", "Rieselrohr", "Lagerleitung und Wasserrohr", "Lagerleitung mit Platte", "Dampfleitung", "Holzrinne", "Wegweiser", "Pergola und Sonnenschirm"], lower = ["Betten und Schlafsäcke", "Brenngruben", "Tiefer Schnee"];
        Assert.Equal("", string.Join(", ", smaller.Concat(lower).Except(Bulk.Groups.Select(g => g.Name))), "Ausnahmen, die es nicht mehr gibt");
        var wrong = new List<string>();
        foreach (var d in BlockRegistry.All)
        {
            if (Bulk.GroupOf(d.Id) is not { Body: { } body, Solid: false } g || smaller.Contains(g.Name)) continue;
            var boxes = body(d.Id)[0];
            var (x0, y0, z0) = (boxes.Min(b => b.X0), boxes.Min(b => b.Y0), boxes.Min(b => b.Z0));
            var (x1, y1, z1) = (boxes.Max(b => b.X1), boxes.Max(b => b.Y1), boxes.Max(b => b.Z1));
            if (Bulk.Looks(d.Id).ToList() is [var s])
                if (x0 - System.Math.Max(0, s.X0) > most || y0 - System.Math.Max(0, s.Y0) > most || z0 - System.Math.Max(0, s.Z0) > most
                    || System.Math.Min(16, s.X1) - x1 > most || !lower.Contains(g.Name) && System.Math.Min(16, s.Y1) - y1 > most || System.Math.Min(16, s.Z1) - z1 > most)
                    wrong.Add($"{d.Key} ({d.Name}): Körper {x0},{y0},{z0}–{x1},{y1},{z1}, zu sehen {s.X0:0.0},{s.Y0:0.0},{s.Z0:0.0}–{s.X1:0.0},{s.Y1:0.0},{s.Z1:0.0}");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Körper sind kleiner als ihr Modell; BlockDef.Box anpassen:\n{string.Join("\n", wrong.DistinctBy(w => w[..w.IndexOf(' ')]).Take(60))}");
    }

    private static readonly (double Yaw, int X, int Z)[] Ways = [(0, 0, -1), (System.Math.PI, 0, 1), (System.Math.PI / 2, -1, 0), (-System.Math.PI / 2, 1, 0)];

    private static void Walk(ChunkMap map, PlayerBody body, double yaw, double seconds, bool jump = false)
    {
        body.Yaw = yaw;
        for (int i = 0; i < seconds * 60; i++) body.Step(map, new MoveInput(1, 0, jump, false, false), 1.0 / 60);
    }

    /// <summary>
    /// Laufen gegen jeden Körper aus vier Richtungen: Man kommt nicht hindurch, sondern bleibt davor stehen oder steigt auf Niedriges, und immer wieder weg. Wer
    /// darin steht (geladen, gewachsen, hingesetzt), kommt nach jeder Seite heraus.
    /// </summary>
    [Test]
    public static void NobodyWalksThroughAndNobodyIsStuck()
    {
        var map = Floor();
        var seen = new HashSet<string>();
        var wrong = new List<string>();
        int bodies = 0;
        foreach (var d in BlockRegistry.All)
        {
            if (!Bulk.Has(d.Id) || Ladders.Is(d.Id) || Selfcraft.Core.Content.HomeIds.IsRailing(d.Id) || Selfcraft.Core.Content.GardenIds.IsTrellis(d.Id) || Selfcraft.Core.Content.GardenIds.IsSeat(d.Id)) continue; // in der Leiter steigt man hoch, daneben geht man vorbei (LadderTests); das Geländer steht nur an der Kante (HomewareTests), das Rankgitter ebenso; bei Gartenbank und Gartenstuhl steigt man vorn auf den Sitz (GardenTests)
            map.SetBlock(At, d.Id);
            var boxes = Bulk.Boxes(map, At.X, At.Y, At.Z, d.Id);
            if (!seen.Add(string.Join("|", boxes.Select(Of)))) continue; // dieselbe Form schon gelaufen
            bodies++;
            foreach (var (yaw, dx, dz) in Ways)
            {
                // steigt man Kasten für Kasten höchstens einen halben Block (Platte am Boden, dann das Rohr darüber), kommt man hinüber
                double top = 0;
                bool climbs = true;
                foreach (var b in boxes.OrderBy(b => dx > 0 ? b.X0 : dx < 0 ? 16 - b.X1 : dz > 0 ? b.Z0 : 16 - b.Z1).ThenBy(b => b.Y1))
                {
                    climbs &= b.Y1 / 16.0 <= top + PlayerBody.StepHeight;
                    top = System.Math.Max(top, b.Y1 / 16.0);
                }
                // was an einer Wand hängt, hält erst dort auf, wo es anfängt
                double stop = boxes is [var only] ? System.Math.Max(-0.3, (dx > 0 ? only.X0 : dx < 0 ? 16 - only.X1 : dz > 0 ? only.Z0 : 16 - only.Z1) / 16.0 - 0.5 - 0.29) : -0.3;
                var body = new PlayerBody { Position = new Vec3d(At.X + 0.5 - dx * 1.5, At.Y, At.Z + 0.5 - dz * 1.5) };
                double highest = 0;
                bool inside = false;
                body.Yaw = yaw;
                for (int i = 0; i < 90; i++)
                {
                    body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
                    highest = System.Math.Max(highest, body.Position.Y - At.Y);
                    inside |= PlayerBody.Collides(map, body.Position);
                }
                double way = (body.Position.X - At.X - 0.5) * dx + (body.Position.Z - At.Z - 0.5) * dz;
                string from = $"{d.Key} ({string.Join(" | ", boxes.Select(Of))}), Richtung {dx}/{dz}";
                if (inside) wrong.Add($"{from}: steht im Körper");
                if (climbs) { if (way < 0.8 || System.Math.Abs(highest - top) > 0.01) wrong.Add($"{from}: steigt nicht darüber (Weg {way:0.00}, Höhe {highest:0.00} statt {top:0.00})"); }
                else if (way > stop) wrong.Add($"{from}: kommt hindurch (Weg {way:0.00})");
                // zurück geht es immer
                Walk(map, body, yaw + System.Math.PI, 2.5);
                if ((body.Position.X - At.X - 0.5) * dx + (body.Position.Z - At.Z - 0.5) * dz > -0.9) wrong.Add($"{from}: kommt nicht zurück ({body.Position})");

                // mitten darin: heraus nach dieser Seite, und am Ende auf dem Boden
                var caught = new PlayerBody { Position = new Vec3d(At.X + 0.5, At.Y, At.Z + 0.5) };
                Walk(map, caught, yaw, 1.2);
                if ((caught.Position.X - At.X - 0.5) * dx + (caught.Position.Z - At.Z - 0.5) * dz < 0.9 || System.Math.Abs(caught.Position.Y - At.Y) > 0.01)
                    wrong.Add($"{from}: kommt nicht heraus ({caught.Position})");
            }
        }
        Console.WriteLine($"  {bodies} verschiedene Körper aus vier Richtungen");
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n{string.Join("\n", wrong.DistinctBy(w => w[..w.IndexOf(' ')]).Take(40))}");
        Assert.True(bodies > 40, $"nur {bodies} Körper geprüft");
    }

    /// <summary>Hohes überspringt man und steht dann darauf; ein Kürbis, der unter einem wächst, hebt einen erst und lässt einen dann heraus.</summary>
    [Test]
    public static void OneJumpsOntoAVesselAndGrowsOutOfAPumpkin()
    {
        var map = Floor();
        map.SetBlock(At, BlockIds.Vessel);
        var body = new PlayerBody { Position = new Vec3d(At.X - 1, At.Y, At.Z + 0.5) };
        body.Yaw = -System.Math.PI / 2;
        // Es ist so hoch wie ein Block: Man springt und lenkt in der Luft, sonst trägt einen der Schwung darüber hinweg
        for (int i = 0; i < 180; i++) body.Step(map, new MoveInput(body.Position.X < At.X + 0.4 ? 1 : body.Position.X > At.X + 0.6 ? -1 : 0, 0, i < 30, false, false), 1.0 / 60);
        for (int i = 0; i < 60; i++) body.Step(map, new MoveInput(0, 0, false, false, false), 1.0 / 60);
        Assert.True(System.Math.Abs(body.Position.Y - At.Y - 1) < 0.01 && body.OnGround, $"steht nicht auf dem Gefäß ({body.Position})"); // 16 Schichten hoch, wie geformt

        // Barrenhaufen: so hoch, wie er liegt; wer darauf steht, wird mit ihm höher. Zwei Pixel sind noch kein Haufen, gegen den man stößt
        for (int stage = 0; stage < GroundPiles.Stages; stage++)
        {
            map.SetBlock(At, (ushort)(GroundPiles.From + stage));
            for (int i = 0; i < 30; i++) body.Step(map, new MoveInput(0, 0, false, false, false), 1.0 / 60);
            Assert.True(System.Math.Abs(body.Position.Y - At.Y - (stage == 0 ? 0 : 2 * (stage + 1) / 16.0)) < 0.01, $"Haufen Stufe {stage + 1}: Füße bei {body.Position.Y - At.Y:0.000}");
        }

        var farmer = new PlayerBody { Position = new Vec3d(At.X + 0.5, At.Y, At.Z + 0.5) };
        for (int size = 0; size < 4; size++)
        {
            map.SetBlock(At, (ushort)(BlockIds.PumpkinFruit0 + size));
            for (int i = 0; i < 30; i++) farmer.Step(map, new MoveInput(0, 0, false, false, false), 1.0 / 60);
        }
        Assert.True(!PlayerBody.Collides(map, farmer.Position) || farmer.Position.Y == At.Y, $"im Kürbis ({farmer.Position})");
        Walk(map, farmer, 0, 1);
        Assert.True(farmer.Position.Z < At.Z - 0.4, $"kommt vom Kürbis nicht weg ({farmer.Position})");
    }

    /// <summary>Tiere: vor dem Gefäß bleibt eines stehen und springt darüber, ins Legenest steigt die Henne von selbst, unter niedrigem Dach kommt sie wieder heraus.</summary>
    [Test]
    public static void AnimalsJumpOverAndHensReachTheNest()
    {
        var map = Floor();
        EntityBody Beast(double half, double height, Vec3d at) => new(half, height) { Position = at, TallFences = true, StepHeight = PlayerBody.StepHeight };
        bool Go(EntityBody b, double seconds, Func<EntityBody, bool> there)
        {
            for (int i = 0; i < seconds * 20; i++)
            {
                b.Step(map, 1, 0, 2, b.Blocked && b.OnGround, 0.05); // wie GameServer.Move
                if (there(b)) return true;
            }
            return false;
        }
        map.SetBlock(At, BlockIds.Vessel);
        var pig = Beast(0.45, 0.9, new Vec3d(At.X - 1.5, At.Y, At.Z + 0.5));
        bool stopped = false;
        for (int i = 0; i < 20 && !stopped; i++) { pig.Step(map, 1, 0, 2, false, 0.05); stopped = pig.Blocked; }
        Assert.True(stopped && pig.Position.X < At.X, $"Schwein läuft durch das Gefäß ({pig.Position})");
        Assert.True(Go(pig, 6, b => b.Position.X > At.X + 1.5), $"Schwein kommt nicht darüber ({pig.Position})");

        map.SetBlock(At, BlockIds.Henbox);
        var hen = Beast(0.2, 0.5, new Vec3d(At.X - 1.5, At.Y, At.Z + 0.5));
        Assert.True(Go(hen, 4, b => System.Math.Abs(b.Position.X - At.X - 0.5) < 0.2 && b.Position.Y > At.Y + 0.2), $"Henne steigt nicht ins Nest ({hen.Position})");
        // Dach dicht über dem Nest: sie steckt darin und kommt trotzdem heraus
        map.SetBlock(At.Offset(0, 1, 0), BlockIds.Stone);
        var tall = Beast(0.2, 0.7, new Vec3d(At.X + 0.5, At.Y, At.Z + 0.5));
        Assert.True(Go(tall, 4, b => b.Position.X > At.X + 1.3), $"steckt im Nest ({tall.Position})");
        map.SetBlock(At.Offset(0, 1, 0), BlockIds.Air);

        // Monster auf der Flucht: das Gefäß ist im Weg und eine Stufe, der Trog keins von beidem
        Assert.True(Gates.Blocks(BlockIds.Vessel) && Gates.IsStep(BlockIds.Vessel) && !Gates.Blocks(BlockIds.Trough) && !Gates.Blocks(BlockIds.TallGrass), "Wege der Monster");
    }

    /// <summary>Rohre halten nur auf, wo sie sind: zwischen zwei Leitungen hindurch, unter einer Achse auf Kopfhöhe nicht.</summary>
    [Test]
    public static void PipesReachToTheirNeighbours()
    {
        var map = Floor();
        map.SetBlock(At, BlockIds.StoragePipe);
        Assert.Equal(1, Bulk.Boxes(map, At.X, At.Y, At.Z, BlockIds.StoragePipe).Count, "allein: nur das Stück in der Mitte");
        map.SetBlock(At.Offset(1, 0, 0), BlockIds.StoragePipe);
        Assert.Equal("6,6,6–10,10,10 | 10,6,6–16,10,10", string.Join(" | ", Bulk.Boxes(map, At.X, At.Y, At.Z, BlockIds.StoragePipe).Select(Of)), "mit Nachbar im Osten");
        var edge = new Vec3d(At.X + 1, At.Y, At.Z + 0.5);
        Assert.True(PlayerBody.Collides(map, edge) && !PlayerBody.Collides(map, edge with { Z = At.Z + 1.0 }), "zwischen den Stücken ist die Leitung, daneben nichts");
        Assert.True(!BlockRegistry.IsSolid(BlockIds.StoragePipe) && !BlockRegistry.IsSolid(BlockIds.Vessel), "als Block bleiben sie durchlässig: Licht, Räume und Halt ändern sich nicht");
    }

    /// <summary>Setzen auf der eigenen Stelle geht nicht, auch nicht bei Gefäß und stehender Lampe; die Lampe an der Wand schon.</summary>
    [Test]
    public static void NothingIsPutIntoOneself()
    {
        var here = new Vec3d(At.X + 0.5, At.Y, At.Z + 0.5);
        Assert.True(PlayerBody.InWayOf(here, At, BlockIds.Vessel) && PlayerBody.InWayOf(here, At, BlockIds.Stone) && !PlayerBody.InWayOf(here, At, BlockIds.Torch)
            && !PlayerBody.InWayOf(here, At.Offset(1, 0, 0), BlockIds.Vessel), "Regel");
        var lantern = Lamps.ByKey("iron_lantern");
        Assert.True(PlayerBody.InWayOf(here, At, Lamps.Make(lantern, Mount.Floor)) && !PlayerBody.InWayOf(here, At, Lamps.Make(lantern, Mount.Wall, 1)), "Laterne");
    }

    /// <summary>Auch der Server setzt nichts auf jemanden: Gefäß und stehende Laterne nicht, Wandlaterne und Fackel schon, und nichts geht dabei verloren.</summary>
    [Test]
    public static void TheServerPutsNothingOntoAPlayer()
    {
        const int top = 2;
        using var rig = new LampTests.Rig();
        rig.Build((rig.At(0, -1), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone));
        ushort lantern = Lamps.ByKey("iron_lantern").First;
        foreach (ushort item in new[] { BlockIds.Vessel, lantern })
        {
            rig.Hold(item, 2);
            rig.Client.RequestPlace(rig.At(0), top);
            Assert.Equal(2, rig.Settled(item), "nichts verbraucht");
            Assert.True(rig.Block(rig.At(0)) == BlockIds.Air && rig.Client.Inventory[0].Count == 2, $"{ItemRegistry.Get(item).Name} auf der eigenen Stelle");
            rig.Client.RequestPlace(rig.At(1), top);
            Assert.Eventually(() => rig.Block(rig.At(1)) != BlockIds.Air && rig.Client.Inventory[0].Count == 1, rig.Pump, $"{ItemRegistry.Get(item).Name} daneben");
            rig.Build((rig.At(1), BlockIds.Air));
        }
        rig.Build((rig.At(1), BlockIds.Stone));
        rig.Hold(lantern, 1);
        rig.Client.RequestPlace(rig.At(0), 1);
        Assert.Eventually(() => Lamps.Is(rig.Block(rig.At(0))) && Lamps.Placement(rig.Block(rig.At(0))).Mount == Mount.Wall, rig.Pump, "an die Wand neben einem");
    }

    private sealed class Pond(Func<BlockPos, ushort> thing) : IBlockAccess
    {
        public Pond(BlockPos at, ushort id) : this(p => p == at ? id : BlockIds.Air) { }
        public ushort GetBlock(int x, int y, int z) => thing(new BlockPos(x, y, z)) is var t && t != BlockIds.Air ? t : y <= 4 ? BlockIds.Stone : y <= 10 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Boote: unter einer hohen Achse geht es hindurch, eine senkrechte im Wasser hält auf, rückwärts kommt man davon weg, und wer schon darin liegt, fährt hinaus.</summary>
    [Test]
    public static void ABoatStopsAtAnAxleAndGetsAwayAgain()
    {
        var def = Boats.Get(BoatKind.RowBoat);
        BoatBody Launch() => new(def) { Position = new Vec3d(0.5, 10.88 - def.Draft, 0.5) };
        double Far(BoatBody b, IBlockAccess w, double seconds, int forward)
        {
            for (int i = 0; i < seconds * 60; i++) b.Step(w, new BoatInput(forward, 0), 1 / 60.0);
            return 0.5 - b.Position.Z;
        }
        var free = new Pond(new BlockPos(0, 11, -8), BlockIds.Air);
        double open = Far(Launch(), free, 6, 1);
        Assert.True(open > 9, $"ohne Achse freie Fahrt ({open:0.0})");
        Assert.True(Far(Launch(), new Pond(new BlockPos(0, 11, -8), BlockIds.Axle), 6, 1) > open - 0.1, "unter der waagerechten Achse hindurch");
        var barred = new Pond(new BlockPos(0, 11, -8), BlockIds.AxleY);
        var boat = Launch();
        double held = Far(boat, barred, 6, 1);
        Assert.True(held < 8, $"fährt durch die Achse ({held:0.0})");
        Assert.True(Far(boat, barred, 4, -1) < held - 1, $"kommt nicht davon weg ({0.5 - boat.Position.Z:0.0})");
        var around = new Pond(new BlockPos(0, 11, 0), BlockIds.AxleY);
        Assert.True(Far(Launch(), around, 6, 1) > 5, "liegt in der Achse fest");
    }

    /// <summary>
    /// Schilf, Seerosen, Tang und Reusen halten kein Boot auf, und an einem Steg voller Lampen und Gefäße gleitet es entlang wie an einem leeren. Zwischen Pfählen
    /// (senkrechten Wellen) am Steg liegt es fest vertäut und kommt trotzdem wieder heraus.
    /// </summary>
    [Test]
    public static void ReedsTrapsAndPiersHoldNoBoat()
    {
        double Far(BoatBody b, IBlockAccess w, double seconds, double forward, double turn = 0)
        {
            var from = b.Position;
            for (int i = 0; i < seconds * 60; i++) b.Step(w, new BoatInput(forward, turn), 1 / 60.0);
            return (b.Position - from).Length;
        }
        ushort lantern = Lamps.Make(Lamps.ByKey("iron_lantern"), Mount.Floor);
        ushort[] weeds = [.. BlockRegistry.All.Where(d => BlockIds.IsReed(d.Id) || Waterlife.Is(d.Id) || d.Id is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed or >= BlockIds.FishTrap and < BlockIds.FishTrapEnd)
            .Where(d => !d.Solid).Select(d => d.Id)];
        Assert.True(weeds.Length > 5 && weeds.All(id => !Bulk.Has(id)), $"{weeds.Length} Wasserpflanzen und Reusen, keine mit Körper");
        foreach (var kind in new[] { BoatKind.Raft, BoatKind.RowBoat, BoatKind.SailBoat })
        {
            var def = Boats.Get(kind);
            BoatBody Launch(double x, double degrees) => new(def) { Position = new Vec3d(x, 10.88 - def.Draft, 0.5), Yaw = degrees * System.Math.PI / 180 };
            double open = Far(Launch(0.5, 0), new Pond(_ => BlockIds.Air), 5, 1);
            foreach (int level in new[] { 10, 11 })
            {
                var full = new Pond(p => p.Y == level && p.Z < -2 ? weeds[((p.X * 7 + p.Z) % weeds.Length + weeds.Length) % weeds.Length] : BlockIds.Air);
                Assert.True(Far(Launch(0.5, 0), full, 5, 1) > open * 0.95, $"{def.Name}: bleibt im Schilf hängen (Höhe {level})");
            }

            // Steg rechts vom Boot, Oberkante knapp über dem Wasser, darauf Lampen und Gefäße dicht an der Kante; das Boot hält schräg dagegen
            ushort Pier(BlockPos p, bool laden) => p.X < 4 ? BlockIds.Air : p.Y == 10 ? BlockIds.Planks : !laden || p.Y != 11 ? BlockIds.Air : (p.Z & 1) == 0 ? lantern : BlockIds.Vessel;
            foreach (double degrees in new[] { -15.0, -35 })
            {
                double bare = Far(Launch(0.5, degrees), new Pond(p => Pier(p, false)), 8, 1), laden = Far(Launch(0.5, degrees), new Pond(p => Pier(p, true)), 8, 1);
                Assert.True(bare > 4 && laden > bare * 0.8, $"{def.Name} unter {degrees}° am Steg: {laden:0.0} Blöcke weit statt {bare:0.0}");
            }

            // vertäut: Pfähle vor und hinter dem Boot berühren es schon; vor und zurück kommt es los
            int bow = (int)System.Math.Floor(0.5 - def.HalfLength), stern = (int)System.Math.Floor(0.5 + def.HalfLength);
            var posts = new Pond(p => p.X == 0 && p.Y is 10 or 11 && p.X == 0 && (p.Z == bow || p.Z == stern) ? BlockIds.AxleY : BlockIds.Air);
            Assert.True(Far(Launch(0.5, 0), posts, 6, 1) > 3 || Far(Launch(0.5, 0), posts, 6, -1) > 3, $"{def.Name}: zwischen den Pfählen gefangen");
        }
    }

    /// <summary>Was die Frage nach dem Körper kostet: ein Takt mit Spieler und 40 Tieren wird davon höchstens 0,05 ms teurer.</summary>
    [Test]
    public static void AskingForBodiesCostsNothing()
    {
        var map = new Counting(Floor());
        for (int x = -6; x < 22; x += 3)
        for (int z = -6; z < 22; z += 3)
            map.Inner.SetBlock(new BlockPos(x, 101, z), (x + z & 1) == 0 ? BlockIds.TallGrass : BlockIds.Vessel);
        var beasts = Enumerable.Range(0, 40).Select(i => new EntityBody(0.45, 0.9) { Position = new Vec3d(i % 8 * 3 - 4.5, 101, i / 8 * 3 - 4.5), StepHeight = 0.5 }).ToList();
        var player = new PlayerBody { Position = new Vec3d(4.5, 101, 4.5) };
        void Tick(int t)
        {
            double a = t * 0.01;
            for (int k = 0; k < 3; k++) player.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            player.Yaw = a;
            for (int i = 0; i < beasts.Count; i++) beasts[i].Step(map, System.Math.Cos(a + i), System.Math.Sin(a + i), 1.5, beasts[i].Blocked, 0.05);
        }
        for (int t = 0; t < 400; t++) Tick(t);
        map.Calls = 0;
        var watch = Stopwatch.StartNew();
        for (int t = 0; t < 400; t++) Tick(t);
        double tick = watch.Elapsed.TotalMilliseconds / 400;
        long calls = map.Calls / 400;
        ushort[] ids = [BlockIds.Air, BlockIds.TallGrass, BlockIds.Stone, BlockIds.Vessel];
        int hits = 0;
        double best = double.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            watch.Restart();
            for (int i = 0; i < 4_000_000; i++) if (Bulk.Has(ids[i & 3])) hits++;
            best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds / 4_000_000);
        }
        Console.WriteLine($"  Takt mit Spieler und 40 Tieren {tick:0.000} ms, {calls} Blöcke gefragt, davon {calls * best:0.0000} ms für die Frage nach dem Körper");
        Assert.True(hits > 0 && calls * best < 0.05, $"{calls * best:0.000} ms je Takt");
    }

    private sealed class Counting(ChunkMap inner) : IBlockAccess
    {
        public ChunkMap Inner => inner;
        public long Calls;
        public ushort GetBlock(int x, int y, int z) { Calls++; return inner.GetBlock(x, y, z); }
        public bool IsLoaded(int x, int y, int z) => inner.IsLoaded(x, y, z);
    }
}
