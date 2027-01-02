using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Förderband als Bahn: Das Band ist stilles Stück Riemen, nur die Bandrolle nimmt Kraft an, und alle Bänder und Rollen in einer geraden
/// Reihe mit derselben Richtung laufen, sobald eine Rolle darin Kraft hat. Reine Regeln (Reihen, Anschlüsse, Texte) und der Lauf auf dem
/// Server mit Gegenständen.
/// </summary>
public static class BandTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private const int North = 0, East = 1, South = 2, West = 3;

    private static ushort Band(int facing) => Facings.Make(BlockIds.Conveyor, facing);

    private static ushort Roller(int facing) => Facings.Make(BlockIds.BeltRoller, facing);

    /// <summary>Eine Reihe aus Band (B) und Rolle (R) ab <paramref name="start"/> in Richtung <paramref name="facing"/>.</summary>
    private static List<(BlockPos Pos, ushort Id)> Row(BlockPos start, int facing, string pattern)
    {
        var (dx, dz) = Facings.Dir(facing);
        return pattern.Select((c, i) => (start.Offset(dx * i, 0, dz * i), c == 'R' ? Roller(facing) : Band(facing))).ToList();
    }

    /// <summary>Kleines Windrad an der Seite der Rolle (an der Welle quer zur Bahn).</summary>
    private static (BlockPos Pos, ushort Id) Wind(BlockPos roller, int facing) =>
        facing % 2 == 1 ? (roller.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)) : (roller.Offset(1, 0, 0), Rotors.Make(RotorKind.WindSmall, 0, 2));

    // ---------------- reine Regeln ----------------

    [Test]
    public static void RollerIsTheOnlyPartThatTakesPower()
    {
        for (int f = 0; f < 4; f++)
        {
            ushort band = Band(f), roller = Roller(f);
            Assert.Equal(0, PowerNet.Ports(band), $"Band nach {Facings.Name(f)}: kein Anschluss");
            Assert.True(!Mechanics.IsMechanical(band) && !Mechanics.IsTicked(band) && Mechanics.Demand(band) == 0, "Band: kein Kraftteil, kein Bedarf");
            Assert.Equal(f % 2 == 0 ? 0b000011 : 0b110000, PowerNet.Ports(roller), $"Rolle nach {Facings.Name(f)}: Welle quer zur Bahn");
            Assert.True(Mechanics.IsMechanical(roller) && Mechanics.IsTicked(roller) && Mechanics.Demand(roller) > 0, "Rolle: Kraftteil mit Bedarf");
            Assert.True(PowerNet.Spins(band) && PowerNet.Spins(roller), "beide zeichnet der Zeichner bewegt (Leisten, Walze, Welle)");
            Assert.True(Belt.IsLane(band) && Belt.IsLane(roller) && Belt.IsBand(band) && Belt.IsRoller(roller) && !Belt.IsRoller(band), "Teile der Bahn");
            Assert.Equal(BlockIds.BeltRoller, Facings.Base(roller), "Grundkennung der Rolle");
            Assert.Equal(f, Facings.Of(roller), "Richtung der Rolle");
            Assert.Equal(BlockIds.BeltRoller, BlockRegistry.Get(roller).Drop, "gibt beim Abbauen die Rolle");
            Assert.True(BlockRegistry.Get(roller).Render == RenderKind.Model && BlockRegistry.Get(roller).Solid, "Modell, fest wie das Band");
            if (f > 0) Assert.True(!ItemCatalog.Listed.Any(d => d.Id == roller), "nur die erste Rolle steht in der Liste");
        }
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == BlockIds.BeltRoller), "Bandrolle im Nachschlagewerk");
        Assert.True(ItemCatalog.RecipesFor(BlockIds.BeltRoller).Any(), "Bandrolle herstellbar");
        Assert.Equal("Holzrolle", BlockRegistry.Get(BlockIds.BeltRoller).Name, "Name der Rolle aus der Sorte");
        Assert.True(Belt.KindOf(BlockIds.Conveyor) == BeltKind.Wood && Belt.KindOf(BlockIds.BeltRoller) == BeltKind.Wood && Belt.KindOf(BlockIds.Stone) is null,
            "eine Sorte (Holz) für Band und Rolle");
        // die erste Reihe bis zu den Herden, dahinter der Rüstungsständer (954–969 gehörten früheren Herden), dann die zweite Reihe;
        // die Moderne hält je Gruppe Nummern frei, dort prüft ModernTests jede einzelne
        var ids = BlockRegistry.All.Select(d => (int)d.Id).Where(id => id < BlockIds.ModernFrom).ToList();
        int first = ids.Count(id => id < BlockIds.StoveEnd);
        Assert.True(ids.SequenceEqual(Enumerable.Range(0, first)
            .Concat(Enumerable.Range(BlockIds.ArmorStand, ArmorStands.States))
            .Concat(Enumerable.Range(BlockIds.ExtraFrom, BlockIds.ModernFrom - BlockIds.ExtraFrom))), "Kennungen in beiden Reihen lückenlos");
    }

    [Test]
    public static void LanesAreStraightRowsOfTheSameFacing()
    {
        var w = new Blocks();
        var o = new BlockPos(10, 5, 10);
        foreach (var (p, id) in Row(o, East, "RBBBB")) w.Map[p] = id;
        // dahinter, in Reihe, aber nach Westen: eine eigene Bahn; danach ein Band nach Osten: wieder eine andere; eine Stufe höher: nicht verbunden
        w.Map[o.Offset(5, 0, 0)] = Band(West);
        w.Map[o.Offset(6, 0, 0)] = Band(East);
        w.Map[o.Offset(2, 1, 0)] = Band(East);
        w.Map[o.Offset(2, 0, 1)] = Band(East); // daneben, nicht in Reihe
        var lane = Belt.Lane(w, o.Offset(3, 0, 0));
        Assert.True(lane.Count == 5 && lane.All(p => p.Y == o.Y && p.Z == o.Z && p.X is >= 10 and <= 14), "fünf Stücke in Reihe, von jedem Stück aus gleich");
        Assert.True(Belt.Lane(w, o).Count == 5 && Belt.Lane(w, o.Offset(4, 0, 0)).Count == 5, "vom ersten und vom letzten Stück aus dieselbe Bahn");
        Assert.Equal(1, Belt.Lane(w, o.Offset(5, 0, 0)).Count, "Band in Gegenrichtung ist eine eigene Bahn");
        Assert.Equal(1, Belt.Lane(w, o.Offset(6, 0, 0)).Count, "nach der Gegenrichtung beginnt eine neue Bahn");
        Assert.Equal(1, Belt.Lane(w, o.Offset(2, 1, 0)).Count, "eine Stufe höher gehört nicht dazu");
        Assert.Equal(0, Belt.Lane(w, o.Offset(0, 5, 0)).Count, "Luft hat keine Bahn");

        // quer: eine Bahn nach Süden hat ihre Reihe in Z
        var south = Row(new BlockPos(0, 0, 0), South, "BBRB");
        foreach (var (p, id) in south) w.Map[p] = id;
        Assert.True(Belt.Lane(w, new BlockPos(0, 0, 1)).Select(p => p.Z).OrderBy(z => z).SequenceEqual([0, 1, 2, 3]), "Bahn nach Süden läuft in Z");

        // Speed: die schnellste Rolle gilt, Bänder ohne Rolle haben keinen Eintrag
        w.Map[o.Offset(4, 0, 0)] = Roller(East);
        var speeds = Belt.LaneSpeeds(w, [(o, 1f), (o.Offset(4, 0, 0), 2.5f)]);
        Assert.True(speeds.Count == 5 && speeds.Values.All(v => v == 2.5f), "alle fünf Stücke mit der Drehzahl der schnelleren Rolle");
        Assert.True(Belt.LaneSpeeds(w, [(o, 0f)]).Count == 0 && Belt.LaneSpeeds(w, []).Count == 0, "ohne Drehzahl steht alles");
        Assert.True(!speeds.ContainsKey(o.Offset(5, 0, 0)) && !speeds.ContainsKey(o.Offset(2, 1, 0)), "Nachbarn anderer Bahnen laufen nicht mit");

        // höchstens MaxLane Stücke weit von der Rolle
        var longWorld = new Blocks();
        foreach (var (p, id) in Row(new BlockPos(0, 0, 0), East, "R" + new string('B', 79))) longWorld.Map[p] = id;
        Assert.Equal(Belt.MaxLane, Belt.Lane(longWorld, new BlockPos(0, 0, 0)).Count, "Bahn endet nach MaxLane Stücken");
        Assert.Equal(Belt.MaxLane, Belt.LaneSpeeds(longWorld, [(new BlockPos(0, 0, 0), 1f)]).Count, "nur so weit läuft sie mit");
    }

    [Test]
    public static void CarryFollowsTheLaneNotTheBlock()
    {
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            foreach (ushort id in new[] { Band(f), Roller(f) })
            {
                var (x, z) = Belt.Carry(id, PowerNet.SteamSpin);
                Assert.True(System.Math.Abs(x - dx * Belt.Speed(PowerNet.SteamSpin)) < 1e-9 && System.Math.Abs(z - dz * Belt.Speed(PowerNet.SteamSpin)) < 1e-9,
                    $"trägt in Pfeilrichtung nach {Facings.Name(f)}");
                Assert.Equal((0.0, 0.0), Belt.Carry(id, 0), "ohne Drehzahl der Bahn trägt nichts");
            }
        }
        Assert.Equal((0.0, 0.0), Belt.Carry(BlockIds.Stone, PowerNet.SteamSpin), "Stein trägt nicht");
    }

    [Test]
    public static void BandTextsTellWhatIsMissing()
    {
        var w = new Blocks();
        var o = new BlockPos(0, 0, 0);
        w.Map[o] = Band(North);
        string alone = BlockInfo.StateText(w, o, w.Map[o]);
        Assert.True(alone.StartsWith("Zeigt nach Norden") && alone.Contains("ohne Rolle, steht still"), $"Band allein: {alone}");
        foreach (var (p, id) in Row(o, East, "BBR")) w.Map[p] = id;
        string run = BlockInfo.StateText(w, o, w.Map[o]);
        Assert.True(run.StartsWith("Zeigt nach Osten") && run.Contains("3 Stücken") && run.Contains("1 Rolle"), $"Band mit Rolle in der Reihe: {run}");
        string roll = BlockInfo.StateText(w, o.Offset(2, 0, 0), w.Map[o.Offset(2, 0, 0)]);
        Assert.True(roll.Contains("3 Stücken") && roll.Contains("(nicht verbunden)"), $"Rolle ohne Welle: {roll}");
        w.Map[o.Offset(2, 0, 1)] = BlockIds.Axle; // Achse nach Osten–Westen liegt quer zur Bahn nicht passend: AxleZ passt
        w.Map[o.Offset(2, 0, 1)] = BlockIds.AxleZ;
        Assert.True(BlockInfo.StateText(w, o.Offset(2, 0, 0), w.Map[o.Offset(2, 0, 0)]).Contains("(eine Seite verbunden)"), "Achse an der Seite der Rolle verbindet");
    }

    private static bool Near(float a, float b, float tolerance = 0.15f) => System.Math.Abs(a - b) <= tolerance;

    /// <summary>
    /// Eine Schlaufe auf Wellenhöhe ohne Gestell: die obere Bahn bei 13 Pixeln mit einem Riemen von 2,5 Pixel Dicke (14 breit, Leder an den Kanten) und einer Lage von 1 Pixel (10 breit) darunter, die
    /// untere gegenüber bei 3 Pixeln, dazwischen offen; nichts unter der unteren und nichts über der oberen Bahn. Alles reicht über die ganze Länge bis an beide Blockkanten (das Band) oder
    /// läuft ganz um die Trommel (die Rolle ohne Nachbarn). Die Leisten laufen oben vorwärts und unten zurück im Takt der Teilung; die Rolle hat zwei Scheiben (Achteck von 9,2 Pixel
    /// Durchmesser um die Wellenhöhe), Lagerplatten an den Blockseiten und Stummel von vier Pixel Dicke.
    /// </summary>
    [Test]
    public static void BandModelsAreLoopsOnShaftHeight()
    {
        foreach (ushort baseId in new[] { BlockIds.Conveyor, BlockIds.BeltRoller })
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(baseId, f);
            string name = $"{BlockRegistry.Get(id).Name} nach {Facings.Name(f)}";
            bool roller = baseId == BlockIds.BeltRoller;
            var body = Models.Block(id)!;
            var box = Models.Bounds(body);
            Assert.True(body.Count <= (roller ? 40 : 6), $"{name}: wenige feste Quader ({body.Count})");
            Assert.Equal(roller ? Models.BandModel(id, BandPath.Alone).Count : 4, body.Count, $"{name}: Zahl der festen Quader");
            Assert.True(box.X0 >= 0 && box.X1 <= 1 && box.Z0 >= 0 && box.Z1 <= 1, $"{name}: alles im Block");
            Assert.True(Near(box.Y0 * 16, 3, 0.1f) && Near(box.Y1 * 16, 13, 0.1f), $"{name}: nur die Schlaufe von 3 bis 13 Pixel, kein Gestell, keine Beine ({box.Y0 * 16:0.0}..{box.Y1 * 16:0.0})");
            Assert.Equal(13f, Belt.SurfacePx, "obere Kante des Riemens bei 13 Pixeln");
            bool along = f % 2 == 0; // Länge der Bahn auf der z-Achse
            if (!roller)
            {
                Assert.True(Near((along ? box.Z1 - box.Z0 : box.X1 - box.X0) * 16, 16, 0.01f) && Near((along ? box.X1 - box.X0 : box.Z1 - box.Z0) * 16, 14, 0.01f), $"{name}: von Kante zu Kante, 14 breit");
                // dicke Schlaufe: oben 2,5 + 1 Pixel, unten gegenüber; dazwischen 4 Pixel offen
                Assert.True(body.Count(b => Near(b.X1 - b.X0, 14) || Near(b.Z1 - b.Z0, 14)) == 2 && body.Count(b => Near(b.X1 - b.X0, 10) || Near(b.Z1 - b.Z0, 10)) == 2, $"{name}: zwei Lagen oben und unten, 14 und 10 breit");
            }
            else
            {
                Assert.True(box.X1 - box.X0 + box.Z1 - box.Z0 > 0, $"{name}: Rolle");
                Assert.True(Near((along ? box.X1 - box.X0 : box.Z1 - box.Z0) * 16, 15.7f, 0.1f), $"{name}: mit den Lagerplatten fast 16 breit");
            }

            // Leisten (nur wo der Riemen gerade ist: das Band, bei der Rolle zwischen zwei Bändern): oben vorwärts, unten zurück, gleich weit auseinander, von Block zu Block im Takt: die Teilung teilt 16
            var driven = roller ? Models.Driven(id, BandPath.FlatThrough) : Models.Driven(id);
            var runs = driven.Where(p => p.Kind == DriveKind.Run).ToList();
            Assert.True(runs.Count == 2 && Near(runs[0].Axis.Z, 1, 1e-4f) && Near(runs[1].Axis.Z, -1, 1e-4f) && System.Math.Abs(runs[0].Axis.Y) < 1e-4f, $"{name}: eine Leistenreihe vorwärts (oben), eine zurück (unten)");
            foreach (var cleats in runs)
            {
                Assert.True(cleats.Boxes.Count == 16 / (int)Belt.CleatPitch && 16 % (int)Belt.CleatPitch == 0
                    && cleats.Boxes.Select((c, i) => System.Math.Abs(c.Z0 - cleats.Boxes[0].Z0) - i * Belt.CleatPitch).All(d => System.Math.Abs(d) < 1e-4f), $"{name}: Leisten im Abstand der Teilung");
                var cb = Models.Bounds(cleats.Boxes, cleats.Dir);
                Assert.True(System.Math.Abs(cb.Y1) * 16 <= 6.01f && System.Math.Abs(cb.Y0) * 16 <= 6.01f && System.Math.Max(System.Math.Abs(cb.Y0), System.Math.Abs(cb.Y1)) * 16 >= 5, $"{name}: Leisten ragen höchstens ein Pixel über den Riemen ({cb.Y0 * 16:0.0}..{cb.Y1 * 16:0.0})");
            }
            Assert.True(driven.Count == (roller ? 3 : 2), $"{name}: bewegt sind nur die Leisten (und bei der Rolle die Scheiben)");
            if (!roller)
            {
                Assert.True(Models.Spinning(id).Count == 0, $"{name}: nichts dreht sich");
                continue;
            }
            Assert.True(Models.Driven(id).Count(p => p.Kind == DriveKind.Run) == 0, $"{name}: ohne Nachbarn läuft der Riemen ganz um die Trommel, ohne gerades Stück für Leisten");

            // Scheiben: Achteck von 9,2 Pixel Durchmesser um die Wellenhöhe, dreht um die Mitte des Blocks
            var drum = driven.Single(p => p.Kind == DriveKind.Spin);
            var bounds = Models.Bounds(drum.Boxes, drum.Dir);
            Assert.True(Near(bounds.Y1 * 16, 5, 0.5f) && Near(bounds.Y0 * 16, -5, 0.5f), $"{name}: Scheibe 10 Pixel hoch ({(bounds.Y1 - bounds.Y0) * 16:0.0}), um die Wellenhöhe");
            Assert.True(drum.Pivot == (0, 0, 0) && drum.Axis == (1, 0, 0), $"{name}: Scheibe dreht um die Welle quer zur Bahn");
            // Stummel: vier Pixel dick wie die Achse, bis an beide Blockkanten
            var shaft = Models.Spinning(id).Single();
            var rod = Models.Bounds(shaft.Boxes, shaft.Dir);
            float[] thick = shaft.Dir == 0 || shaft.Dir == 3 ? [rod.Y1 - rod.Y0, rod.Z1 - rod.Z0, rod.X1 - rod.X0] : [rod.X1 - rod.X0, rod.Y1 - rod.Y0, rod.Z1 - rod.Z0];
            Assert.True(Near(rod.Y1, 0.125f, 0.01f) || Near(rod.X1, 0.125f, 0.01f), $"{name}: Stummel um die Welle ±2 Pixel ({rod})");
            Assert.True(thick.Count(t => Near(t, 1f, 0.01f)) == 1, $"{name}: Stummel von Blockkante zu Blockkante");
        }
    }

    private static bool BoxFits(ModelBox b) => b.X0 >= 0 && b.X1 <= 16 && b.Y0 >= 0 && b.Y1 <= 16 && b.Z0 >= 0 && b.Z1 <= 16;

    [Test]
    public static void RollerAndConnectorIconsAreDrawn()
    {
        Assert.Equal(BlockRegistry.TileBandRollerIcon, BlockRegistry.Get(BlockIds.BeltRoller).ItemTile, "Symbol der Rolle");
        Assert.Equal(BlockRegistry.TileBandLinkIcon, ItemRegistry.Get(ItemIds.BandLink).Tile, "Symbol des Bandverbinders");
        foreach (int tile in new[] { BlockRegistry.TileBandRollerIcon, BlockRegistry.TileBandLinkIcon })
        {
            int solid = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
                if (TextureAtlas.PixelHi(tile, x, y).A > 0) solid++;
            Assert.True(solid > 250 && solid < TextureAtlas.TileSize * TextureAtlas.TileSize, $"Symbol {tile} hat Umriss ({solid} von {TextureAtlas.TileSize * TextureAtlas.TileSize} Bildpunkten)");
        }
        for (int t = BlockRegistry.TileBandBelt; t <= BlockRegistry.TileBandWrap; t++)
        {
            var seen = new HashSet<int>();
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var p = TextureAtlas.PixelHi(t, x, y);
                Assert.True(p.A == 255, $"Kachel {t} deckt überall");
                seen.Add(p.R * 65536 + p.G * 256 + p.B);
            }
            Assert.True(seen.Count > 12, $"Kachel {t} ist gezeichnet, nicht einfarbig");
        }
        // die Fugen des Riemens laufen längs der Bahn: die Kachel für Nord–Süd hat sie in einer Spalte, die für Ost–West in einer Zeile
        static int Sum(int tile, int x, int y) { var p = TextureAtlas.PixelHi(tile, x, y); return p.R + p.G + p.B; }
        Assert.True(Sum(BlockRegistry.TileBandBelt, 12, 16) < Sum(BlockRegistry.TileBandBelt, 15, 16) - 40 && Sum(BlockRegistry.TileBandBelt, 12, 3) < Sum(BlockRegistry.TileBandBelt, 15, 3) - 40,
            "Fuge des Riemens in einer Spalte, auf jeder Zeile");
        Assert.True(Sum(BlockRegistry.TileBandBeltX, 16, 12) < Sum(BlockRegistry.TileBandBeltX, 16, 15) - 40 && Sum(BlockRegistry.TileBandBeltX, 3, 12) < Sum(BlockRegistry.TileBandBeltX, 3, 15) - 40,
            "Fuge des Riemens in einer Zeile, auf jeder Spalte");
        // Lederkante außen (Spalten 2 und 3), Querleisten heller als der Riemen
        Assert.True(Sum(BlockRegistry.TileBandCleat, 16, 8) > Sum(BlockRegistry.TileBandBelt, 16, 8) + 150, "Querleisten deutlich heller als der Riemen");
    }

    /// <summary>
    /// Die Höhe folgt dem Riemen, nicht dem Block: Auswahl-/Stützkasten 13 Pixel, Füße und Gegenstände stehen auf 13/16; wer tiefer steht, stößt an. Ein
    /// Stück weiter oben im Block ist Luft, darüber auch; ein Block ringsum bleibt voll. Die offene Schlaufe darunter spielt keine Rolle (kein Körper passt
    /// zwischen die Bahnen), und wer neben dem Band geht, bleibt nirgends hängen.
    /// </summary>
    [Test]
    public static void BandIsSolidUpToTheSurface()
    {
        var w = new Blocks();
        var cell = new BlockPos(5, 3, 5);
        foreach (ushort id in new[] { Band(East), Roller(East), Band(North) })
        {
            w.Map[cell] = id;
            var def = BlockRegistry.Get(id);
            Assert.Equal(13, def.Box.Y1, $"{def.Name}: Kasten 13 Pixel hoch (Auswahl und Stütze)");
            Assert.True(def.Solid && Belt.Surface == 13.0 / 16, "fest, Oberfläche bei 13/16");
            double on = cell.Y + Belt.Surface;
            Assert.True(!PlayerBody.Collides(w, new Vec3d(5.5, on, 5.5)), $"{def.Name}: auf dem Riemen steht man frei");
            Assert.True(!PlayerBody.Collides(w, new Vec3d(5.5, on + 0.4, 5.5)), $"{def.Name}: darüber ist Luft");
            Assert.True(PlayerBody.Collides(w, new Vec3d(5.5, on - 0.05, 5.5)), $"{def.Name}: tiefer steckt man im Riemen");
            Assert.True(PlayerBody.Collides(w, new Vec3d(5.5, cell.Y + 0.3, 5.5)), $"{def.Name}: auch unten im Block fest (die Schlaufe ist zu niedrig für eine Gestalt)");
            var item = new EntityBody(0.125, 0.25);
            Assert.True(!item.Collides(w, new Vec3d(5.5, on, 5.5)) && item.Collides(w, new Vec3d(5.5, on - 0.05, 5.5)), $"{def.Name}: ein Gegenstand liegt auf dem Riemen");
            // der Nachbar ist nicht betroffen, und wer daneben steht, wird nicht festgehalten
            Assert.True(!PlayerBody.Collides(w, new Vec3d(6.5, cell.Y, 5.5)), "Luft daneben");
            Assert.True(!PlayerBody.Collides(w, new Vec3d(6.5 + PlayerBody.HalfWidth - 0.01, cell.Y, 5.5)), $"{def.Name}: dicht neben dem Band nirgends festgehalten");
        }
        w.Map[cell] = BlockIds.Stone;
        Assert.True(PlayerBody.Collides(w, new Vec3d(5.5, cell.Y + 0.5, 5.5)), "Stein bleibt ein voller Block");
    }

    /// <summary>Höhen, Größen und die Stellen, an die Stufe 2 (Schrägen) anknüpft.</summary>
    [Test]
    public static void BandSurfaceHeightMatchesTheBlockBox()
    {
        Assert.Equal((double)BlockRegistry.Get(BlockIds.Conveyor).Box.Y1 / 16, Belt.Surface, "Kasten des Bandes = Oberfläche");
        Assert.Equal((double)BlockRegistry.Get(BlockIds.BeltRoller).Box.Y1 / 16, Belt.Surface, "Kasten der Rolle = Oberfläche");
        Assert.True(System.Math.Abs(Belt.RollerRadius - 5) < 0.5f, $"Laufhalbmesser der Trommel ({Belt.RollerRadius:0.00} Pixel) nahe dem Halbmesser der Scheibe (5)");
        Assert.True(System.Math.Abs(Belt.RollerRatio * Belt.RollerRadius / 16 - Belt.Speed(1)) < 1e-4, "Rand der Trommel läuft so schnell wie der Riemen");
        Assert.True(System.Math.Abs(Belt.RollerRatio * 16 - System.Math.Round(Belt.RollerRatio * 16)) < 1e-6, "Übersetzung ein Vielfaches von 1/16: der Wellenwinkel läuft nach 4π von vorn, die achtzähligen Scheiben springen dort nicht");
        Assert.True(System.Math.Abs(Belt.RollerRadius - BandPath.R) < 0.1, $"Laufhalbmesser ({Belt.RollerRadius:0.00}) gleich dem gezeichneten Halbmesser des Riemens ({BandPath.R})");
        // Stufe 2 setzt hier an: Form, Höhe an einer Stelle und der Weg zur nächsten Zelle kommen aus der Kennung
        foreach (ushort id in new[] { Band(North), Band(East), Roller(South), Roller(West) })
        {
            var (dx, dy, dz) = Belt.Run(id);
            var (fx, fz) = Facings.Dir(Facings.Of(id));
            Assert.True(Belt.ShapeOf(id) == Belt.Shape.Flat && dy == 0 && dx == fx && dz == fz, "waagerecht: die nächste Zelle liegt in Laufrichtung, gleich hoch");
            Assert.True(Belt.SurfaceAt(id, -0.5) == Belt.Surface && Belt.SurfaceAt(id, 0.5) == Belt.Surface, "flach: überall dieselbe Höhe");
        }
        Assert.Equal(20, Belt.MaxLinkLength, "längstes Band des Bandverbinders: 20 Blöcke mit beiden Rollen");
    }

    // ---------------- Lauf auf dem Server ----------------

    private sealed class Rig : IDisposable
    {
        public readonly string Dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Client;
        public readonly BlockPos Origin;

        public Rig()
        {
            Server = new GameServer(MechanicsTests.Options(Dir));
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Client = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Origin = MechanicsTests.Area(Client, Pump).Offset(0, 0, 2);
            TestSite.Clear(Server, Client, Origin.Offset(-4, -3, -6), Origin.Offset(26, 24, 10), Pump); // die langen Reihen reichen in die Birken nebenan
        }

        /// <summary>Was der Server dem Spieler im Chat geantwortet hat (der Bandverbinder antwortet dort).</summary>
        public readonly List<string> Chats = new();

        public void Pump() => Client.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });

        /// <summary>Anna hält diesen Gegenstand in der gewählten Hand und hat so viele Förderbänder im Rucksack (löscht vorher alles andere).</summary>
        /// <summary>Die Schrägen stehen in Reihen bis z + 32 nebeneinander und reichen zwanzig Blöcke hoch: Dort steht Wald.</summary>
        public void ClearRows() => TestSite.Clear(Server, Client, Origin.Offset(-2, 0, 10), Origin.Offset(22, 25, 36), Pump);

        public void Equip(ushort held, int bands)
        {
            Server.ClearInventoryForTest("Anna");
            Server.SetSlotForTest("Anna", 0, new ItemStack(held, 1));
            GiveBands(bands);
            Assert.Eventually(() => Client.Inventory[0].Id == held && Client.Inventory.CountOf(BlockIds.Conveyor) == bands, Pump, "Gegenstand in der Hand, Bänder im Rucksack");
        }

        /// <summary>Förderbänder in ein Feld des Rucksacks legen (ohne die Hand anzurühren).</summary>
        public void GiveBands(int bands)
        {
            for (int slot = 1, left = bands; left > 0; slot++, left -= 64) Server.SetSlotForTest("Anna", slot, new ItemStack(BlockIds.Conveyor, System.Math.Min(64, left)));
        }

        public int BandsHeld => Client.Inventory.CountOf(BlockIds.Conveyor);

        /// <summary>
        /// Rechtsklick mit dem Bandverbinder: der Spieler stellt sich in Reichweite neben den Block, und die Antwort des Servers kommt zurück.
        /// Zieht er dabei das Band, schweigt der Server und vergisst nur die Rolle: dann ist die Antwort leer.
        /// </summary>
        public string Click(BlockPos pos)
        {
            Client.SendMove(new Vec3d(pos.X + 0.5, pos.Y, pos.Z + 2.5), 0, 0);
            int before = Chats.Count;
            bool remembered = Client.BandStart is not null;
            Client.UseBlock(pos);
            Assert.Eventually(() => Chats.Count > before || remembered && Client.BandStart is null, Pump, $"der Bandverbinder antwortet oder zieht das Band (bei {pos}, gemerkt {remembered}, zuletzt: {string.Join(" / ", Chats.TakeLast(3))})");
            return Chats.Count > before ? Chats[^1] : "";
        }

        /// <summary>Bauteile setzen und warten, bis auch der Spieler sie sieht (Weg Server → Nachricht → Spieler).</summary>
        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Assert.Eventually(() => parts.All(p => Client.World.HasChunk(p.Pos.Chunk)), Pump, "Chunks geladen");
            Server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => Client.World.GetBlock(p.Pos) == p.Id), Pump, "Bauteile stehen beim Spieler");
        }

        public void Wait(double seconds)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds) { Pump(); Thread.Sleep(10); }
        }

        public void Dispose()
        {
            Client.Dispose();
            Server.Dispose();
            try { Directory.Delete(Dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static Vec3d OnTop(BlockPos p, double along = 0.5) => new(p.X + along, p.Y + Belt.Surface + 0.05, p.Z + 0.5);

    [Test]
    public static void LaneWithoutRollerStandsStill()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var lane = Row(rig.Origin, East, "BBBBBB");
        // ein Windrad neben dem dritten Band gibt dem Band keine Kraft: es hat keinen Anschluss
        var wind = Wind(lane[2].Pos, East);
        rig.Build([.. lane, wind]);
        server.DropItemForTest(OnTop(lane[0].Pos), new ItemStack(BlockIds.Log, 1));
        rig.Wait(2.5);
        Assert.True(lane.All(c => server.BeltSpeedForTest(c.Pos) == 0), "keine Rolle: die Bahn steht");
        Assert.True(!(server.PowerAt(lane[2].Pos) is { Supply: > 0 }), "Band gehört zu keinem Kraftnetz");
        var at = server.LooseItemPositions(BlockIds.Log);
        Assert.True(at.Length == 1 && at[0].X < lane[0].Pos.X + 1 && System.Math.Abs(at[0].Z - (lane[0].Pos.Z + 0.5)) < 0.2, $"Stamm bleibt liegen (x = {at.FirstOrDefault().X:0.00})");
    }

    [Test]
    public static void OneRollerDrivesTenBands()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var lane = Row(rig.Origin, East, "R" + new string('B', 10));
        rig.Build([.. lane, Wind(lane[0].Pos, East)]);
        Assert.Eventually(() => server.PowerAt(lane[0].Pos) is { Supply: > 0, Ratio: > 0 }, rig.Pump, "Rolle hat Kraft vom Windrad");
        Assert.Eventually(() => server.BeltSpeedForTest(lane[10].Pos) > 0, rig.Pump, "das letzte Band läuft mit");
        float speed = server.BeltSpeedForTest(lane[0].Pos);
        Assert.True(speed > 0 && lane.All(c => server.BeltSpeedForTest(c.Pos) == speed), "alle elf Stücke mit derselben Drehzahl wie die Rolle");
        // Bedarf: nur die Rolle braucht Kraft
        Assert.Equal((double)Mechanics.Demand(lane[0].Id), server.PowerAt(lane[0].Pos).Demand - PowerNet.Resistance(Rotors.Make(RotorKind.WindSmall, 1, 2)), "Bedarf nur der Rolle");
        // so schnell trägt sie: derselbe Wert, mit dem Server und Spiel rechnen
        Assert.True(Belt.Speed(speed) > 0.2, $"läuft mit {Belt.Speed(speed):0.00} Blöcken je Sekunde");
    }

    [Test]
    public static void ItemTravelsTheWholeLaneIntoTheChest()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var lane = Row(rig.Origin, East, "R" + new string('B', 8));
        var chest = rig.Origin.Offset(9, 0, 0);
        rig.Build([.. lane, (chest, BlockIds.Chest), Wind(lane[0].Pos, East)]);
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.DropItemForTest(OnTop(lane[0].Pos, 0.3), new ItemStack(ItemIds.Flint, 1));
        double last = lane[0].Pos.X;
        Assert.Eventually(() =>
        {
            foreach (var p in server.LooseItemPositions(ItemIds.Flint))
            {
                Assert.True(p.X >= last - 0.3, "der Gegenstand fährt nach vorn, nicht zurück");
                last = System.Math.Max(last, p.X);
            }
            return server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint);
        }, rig.Pump, "der Gegenstand fährt die ganze Bahn entlang in die Truhe", 60000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
        Assert.True(last > lane[7].Pos.X, "er ist an den hinteren Bändern vorbeigekommen");
    }

    [Test]
    public static void TwoRollersOnlyOnePoweredStillRunsTheLane()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var lane = Row(rig.Origin, East, "RBBBR");
        rig.Build([.. lane, Wind(lane[0].Pos, East)]);
        Assert.Eventually(() => server.BeltSpeedForTest(lane[4].Pos) > 0, rig.Pump, "die Rolle ohne Kraft am anderen Ende läuft mit");
        float speed = server.BeltSpeedForTest(lane[0].Pos);
        Assert.True(speed > 0 && lane.All(c => server.BeltSpeedForTest(c.Pos) == speed), "die ganze Bahn mit der Drehzahl der einen Rolle");
        Assert.True(server.PowerAt(lane[4].Pos).Supply == 0, "die zweite Rolle hat selbst keine Kraft");
        // zweites Windrad an der anderen Rolle: das schnellere gilt, die Bahn läuft nicht langsamer als vorher
        var second = Wind(lane[4].Pos, East);
        rig.Build(second);
        rig.Wait(1.5);
        Assert.True(server.BeltSpeedForTest(lane[2].Pos) >= speed - 1e-4f, "mit zwei Rollen mit Kraft läuft die Bahn nicht langsamer");
    }

    [Test]
    public static void RollerWithoutPowerLaneStandsAndRunsWhenPowerComesAndGoes()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var lane = Row(rig.Origin, East, "RBBB");
        rig.Build(lane.ToArray());
        server.DropItemForTest(OnTop(lane[1].Pos), new ItemStack(ItemIds.Flint, 1));
        rig.Wait(2);
        Assert.True(lane.All(c => server.BeltSpeedForTest(c.Pos) == 0), "Rolle ohne Kraft: die Bahn steht");
        var at = server.LooseItemPositions(ItemIds.Flint);
        Assert.True(at.Length == 1 && at[0].X < lane[1].Pos.X + 1, "der Gegenstand rührt sich nicht");

        var wind = Wind(lane[0].Pos, East);
        rig.Build(wind);
        Assert.Eventually(() => lane.All(c => server.BeltSpeedForTest(c.Pos) > 0), rig.Pump, "mit Kraft läuft die ganze Bahn an");
        rig.Build((wind.Pos, BlockIds.Air));
        Assert.Eventually(() => lane.All(c => server.BeltSpeedForTest(c.Pos) == 0), rig.Pump, "ohne Kraft steht sie wieder");
    }

    [Test]
    public static void BendMakesTwoLanesAndHandsOverAtTheCorner()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var first = Row(rig.Origin, East, "RBBB");
        // die zweite Bahn beginnt gleich hinter der ersten, eine Reihe versetzt: Gegenstände fahren am Ende der ersten auf ihr erstes Band
        var cornerPos = rig.Origin.Offset(4, 0, 0);
        var second = Row(cornerPos, South, "BBB");
        var chest = cornerPos.Offset(0, 0, 3);
        rig.Build([.. first, .. second, (chest, BlockIds.Chest), Wind(first[0].Pos, East)]);
        Assert.Eventually(() => server.BeltSpeedForTest(first[3].Pos) > 0, rig.Pump, "erste Bahn läuft");
        Assert.True(second.All(c => server.BeltSpeedForTest(c.Pos) == 0), "die zweite Bahn hat keine Rolle: sie steht, auch wenn die erste läuft");
        Assert.True(Belt.Lane(rig.Client.World, first[3].Pos).Count == 4 && Belt.Lane(rig.Client.World, second[0].Pos).Count == 3, "zwei Bahnen, nicht eine");

        // jetzt eine Rolle ans Ende der zweiten Bahn, mit eigenem Windrad: sie läuft, und der Stamm fährt von der ersten auf die zweite und in die Truhe
        var rollerPos = second[2].Pos;
        rig.Build((rollerPos, Roller(South)), Wind(rollerPos, South));
        Assert.Eventually(() => second.All(c => server.BeltSpeedForTest(c.Pos) > 0), rig.Pump, "zweite Bahn läuft mit ihrer Rolle");
        server.DropItemForTest(OnTop(first[0].Pos, 0.4), new ItemStack(BlockIds.Log, 1));
        Assert.Eventually(() => server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == BlockIds.Log), rig.Pump,
            "über die Ecke von der ersten auf die zweite Bahn und ans Ende", 90000);
        Assert.Equal(0, server.LooseItemCount(BlockIds.Log), "nichts bleibt liegen");
    }

    [Test]
    public static void ItemRestsOnTheFlatBeltAndEntersAChuteAtTheEnd()
    {
        using var rig = new Rig();
        var server = rig.Server;
        // eine Bahn, dahinter auf gleicher Höhe eine Rutsche nach Osten und in deren Ausgang eine Truhe
        var lane = Row(rig.Origin, East, "RBB");
        var chute = rig.Origin.Offset(3, 0, 0);
        var chest = rig.Origin.Offset(4, 0, 0);
        rig.Build([.. lane, (chute, (ushort)(BlockIds.Chute + 1)), (chest, BlockIds.Chest)]);
        // ohne Kraft: der Gegenstand fällt auf den Riemen und bleibt dort liegen, auf Höhe der Oberfläche
        server.DropItemForTest(new Vec3d(lane[1].Pos.X + 0.5, lane[1].Pos.Y + 1.2, lane[1].Pos.Z + 0.5), new ItemStack(ItemIds.Flint, 1));
        rig.Wait(2.0);
        var at = server.LooseItemPositions(ItemIds.Flint);
        Assert.True(at.Length == 1 && System.Math.Abs(at[0].Y - (lane[1].Pos.Y + Belt.Surface)) < 0.03, $"liegt auf dem Riemen (y = {at.FirstOrDefault().Y - lane[1].Pos.Y:0.000} statt {Belt.Surface})");
        // mit Kraft: er fährt bis ans Ende, geht hinten in die Rutsche und rutscht in die Truhe
        rig.Build(Wind(lane[0].Pos, East));
        Assert.Eventually(() => server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint), rig.Pump,
            "über das flache Band in die Rutsche und in die Truhe dahinter", 60000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
    }

    [Test]
    public static void ClientSeesRollerAndBandAsBlocks()
    {
        // der Weg Server → Nachricht → Spieler: die neuen Kennungen kommen unverändert an, die Bahn lässt sich dort wie auf dem Server finden
        using var rig = new Rig();
        var lane = Row(rig.Origin, South, "BBRBB");
        rig.Build(lane.ToArray());
        Assert.True(lane.All(c => rig.Client.World.GetBlock(c.Pos) == c.Id), "Kennungen kommen an");
        Assert.True(lane.All(c => Belt.Lane(rig.Client.World, c.Pos).Count == 5), "die Bahn hat beim Spieler dieselben fünf Stücke");
        Assert.Equal(1, Belt.LaneSpeeds(rig.Client.World, [(lane[2].Pos, 1f)]).Count(c => c.Key == lane[0].Pos), "die Rolle treibt das erste Band");
    }

    // ---------------- der Bandverbinder ----------------

    /// <summary>
    /// Rechtsklick auf eine Rolle merkt sie, Rechtsklick auf eine zweite füllt alle Plätze dazwischen mit Band: eines je Platz aus dem Rucksack, den
    /// Verbinder verbraucht das nicht; Rollen und Bänder zeigen danach in Richtung Anfang → Ende, gleich wie vorher sie standen.
    /// </summary>
    [Test]
    public static void ConnectorFillsTheLaneBetweenTwoRollers()
    {
        using var rig = new Rig();
        var a = rig.Origin;
        var b = a.Offset(6, 0, 0);
        rig.Build((a, Roller(North)), (b, Roller(South))); // die Rollen zeigen irgendwohin, nicht in Richtung der Bahn
        rig.Equip(ItemIds.BandLink, 10);

        string first = rig.Click(a);
        Assert.True(first.Contains("gemerkt"), $"erste Rolle gemerkt: {first}");
        Assert.Eventually(() => rig.Client.BandStart == a, rig.Pump, "der Spieler weiß, welche Rolle gemerkt ist (Rahmen)");
        Assert.True(rig.Client.World.GetBlock(a.Offset(1, 0, 0)) == BlockIds.Air, "noch nichts gebaut");

        string second = rig.Click(b);
        Assert.Equal("", second, "gezogen, ohne Meldung");
        for (int i = 1; i <= 5; i++) Assert.Equal(Band(East), rig.Client.World.GetBlock(a.Offset(i, 0, 0)), $"Band {i} nach Osten");
        Assert.True(rig.Client.World.GetBlock(a) == Roller(East) && rig.Client.World.GetBlock(b) == Roller(East), "beide Rollen zeigen nach Osten");
        Assert.True(Belt.Lane(rig.Client.World, a).Count == 7, "sieben Stücke in einer Bahn");
        Assert.Eventually(() => rig.BandsHeld == 5 && rig.Client.Inventory[0].Id == ItemIds.BandLink && rig.Client.BandStart is null, rig.Pump,
            "fünf Bänder verbraucht, der Verbinder bleibt in der Hand, die Auswahl ist leer");

        // dieselbe Bahn noch einmal ziehen: nichts mehr zu füllen, nichts verbraucht
        rig.Click(a);
        string again = rig.Click(b);
        Assert.True(again == "" && rig.BandsHeld == 5, $"nochmal: nichts verbraucht {again}");
    }

    /// <summary>Höchstens 20 Blöcke mit beiden Rollen: 20 geht, 21 nicht; die Zahl steht an einer Stelle (<see cref="Belt.MaxLinkLength"/>).</summary>
    [Test]
    public static void ConnectorLengthIsLimitedToTwentyBlocks()
    {
        using var rig = new Rig();
        Assert.Equal(20, Belt.MaxLinkLength, "die Obergrenze");
        var a = rig.Origin;
        var b21 = a.Offset(20, 0, 0); // 21 Blöcke
        var c = a.Offset(0, 0, 4);
        var d20 = c.Offset(19, 0, 0); // 20 Blöcke
        rig.Build((a, Roller(East)), (b21, Roller(East)), (c, Roller(East)), (d20, Roller(East)));
        rig.Equip(ItemIds.BandLink, 40);

        rig.Click(a);
        string tooFar = rig.Click(b21);
        Assert.True(tooFar.Contains("Zu weit") && tooFar.Contains("21"), $"21 Blöcke zu lang: {tooFar}");
        Assert.True(Enumerable.Range(1, 19).All(i => rig.Client.World.GetBlock(a.Offset(i, 0, 0)) == BlockIds.Air) && rig.BandsHeld == 40, "es ist nichts geschehen");
        Assert.True(rig.Client.BandStart == a, "die erste Rolle bleibt gemerkt");
        rig.Click(a); // abwählen
        Assert.Eventually(() => rig.Client.BandStart is null, rig.Pump, "abgewählt"); // die Antwort kommt vor der Meldung, sonst zählt der nächste Klick sie als seine

        rig.Click(c);
        string ok = rig.Click(d20);
        Assert.Equal("", ok, "20 Blöcke gehen");
        Assert.True(Enumerable.Range(1, 18).All(i => rig.Client.World.GetBlock(c.Offset(i, 0, 0)) == Band(East)), "alle 18 Plätze gefüllt");
        Assert.Eventually(() => rig.BandsHeld == 22, rig.Pump, "18 Bänder verbraucht");
    }

    /// <summary>Schiefe Achse, andere Höhe, keine Rolle, dieselbe Rolle: nichts geschieht, die Meldung sagt, warum, die erste Rolle bleibt gemerkt.</summary>
    [Test]
    public static void ConnectorRefusesCrookedLinesAndOtherHeights()
    {
        using var rig = new Rig();
        var a = rig.Origin;
        var crooked = a.Offset(5, 0, 3);
        var higher = a.Offset(5, 1, 0);
        var stone = a.Offset(0, 0, 6);
        rig.Build((a, Roller(East)), (crooked, Roller(East)), (higher, Roller(East)), (stone, BlockIds.Stone));
        rig.Equip(ItemIds.BandLink, 20);
        rig.Click(a);

        string line = rig.Click(crooked);
        Assert.True(line.Contains("nicht in einer geraden Linie"), $"schiefe Achse: {line}");
        string height = rig.Click(higher);
        Assert.True(height.Contains("nicht auf gleicher Höhe"), $"andere Höhe: {height}");
        string none = rig.Click(stone);
        Assert.True(none.Contains("keine Bandrolle"), $"kein Roller: {none}");
        Assert.True(Enumerable.Range(1, 4).All(i => rig.Client.World.GetBlock(a.Offset(i, 0, 0)) == BlockIds.Air && rig.Client.World.GetBlock(a.Offset(i, 1, 0)) == BlockIds.Air)
            && rig.BandsHeld == 20 && rig.Client.BandStart == a, "nichts gebaut, nichts verbraucht, die Rolle bleibt gemerkt");

        // zweimal auf dieselbe Rolle: die Auswahl ist aufgehoben (auch der Rahmen)
        string same = rig.Click(a);
        Assert.True(same.Contains("aufgehoben"), $"dieselbe Rolle noch einmal: {same}");
        Assert.Eventually(() => rig.Client.BandStart is null, rig.Pump, "Auswahl leer");
    }

    /// <summary>Ein Hindernis in der Linie hält den Bau auf (mit Namen und Ort); eigene Bänder derselben Linie sind keines, sie werden nur ausgerichtet.</summary>
    [Test]
    public static void ConnectorStopsAtObstaclesButReusesOwnBands()
    {
        using var rig = new Rig();
        var a = rig.Origin;
        var b = a.Offset(5, 0, 0);
        rig.Build((a, Roller(East)), (b, Roller(East)), (a.Offset(3, 0, 0), BlockIds.Stone), (a.Offset(1, 0, 0), Band(West)));
        rig.Equip(ItemIds.BandLink, 10);
        rig.Click(a);
        string blocked = rig.Click(b);
        string stoneName = BlockRegistry.Get(BlockIds.Stone).Name;
        Assert.True(blocked.Contains("Im Weg") && blocked.Contains(stoneName) && blocked.Contains($"{a.X + 3}, {a.Y}, {a.Z}"), $"Hindernis: {blocked}");
        Assert.True(rig.Client.World.GetBlock(a.Offset(2, 0, 0)) == BlockIds.Air && rig.Client.World.GetBlock(a.Offset(1, 0, 0)) == Band(West) && rig.BandsHeld == 10,
            "nichts verändert: auch das vorhandene Band wurde nicht ausgerichtet, nichts verbraucht");

        // Stein weg: jetzt geht es; das eigene Band an der ersten Stelle bleibt und wird nach Osten gedreht, kostet nichts
        rig.Build((a.Offset(3, 0, 0), BlockIds.Air));
        string ok = rig.Click(b);
        Assert.Equal("", ok, "jetzt frei");
        Assert.True(Enumerable.Range(1, 4).All(i => rig.Client.World.GetBlock(a.Offset(i, 0, 0)) == Band(East)), "alle vier Bänder nach Osten");
        Assert.Eventually(() => rig.BandsHeld == 7, rig.Pump, "drei Bänder verbraucht");

        // ein Band quer zur Linie ist ein Hindernis, kein eigenes Band
        var c = a.Offset(0, 0, 4);
        var d = c.Offset(4, 0, 0);
        rig.Build((c, Roller(East)), (d, Roller(East)), (c.Offset(2, 0, 0), Band(South)));
        rig.Click(c);
        string across = rig.Click(d);
        Assert.True(across.Contains("Im Weg") && rig.BandsHeld == 7, $"Band quer zur Linie: {across}");
    }

    /// <summary>Zu wenige Bänder im Rucksack: nichts geschieht, die Meldung sagt, wie viele fehlen; mit mehr Bändern geht es danach.</summary>
    [Test]
    public static void ConnectorNeedsEnoughBandsAndSaysHowManyAreMissing()
    {
        using var rig = new Rig();
        var a = rig.Origin;
        var b = a.Offset(6, 0, 0);
        rig.Build((a, Roller(East)), (b, Roller(East)));
        rig.Equip(ItemIds.BandLink, 2);
        rig.Click(a);
        string few = rig.Click(b);
        Assert.True(few.Contains("Es fehlen 3 Förderbänder") && few.Contains("gebraucht 5") && few.Contains("dabei 2"), $"zu wenig: {few}");
        Assert.True(Enumerable.Range(1, 5).All(i => rig.Client.World.GetBlock(a.Offset(i, 0, 0)) == BlockIds.Air) && rig.BandsHeld == 2, "nichts gebaut, nichts verbraucht");
        Assert.True(rig.Client.BandStart == a, "die Rolle bleibt gemerkt");

        rig.GiveBands(4); // das Feld des Rucksacks wird überschrieben: jetzt vier, einer fehlt noch
        Assert.Eventually(() => rig.BandsHeld == 4, rig.Pump, "vier Bänder im Rucksack");
        string one = rig.Click(b);
        Assert.True(one.Contains("Es fehlt 1 Förderband "), $"eines fehlt: {one}");
        rig.GiveBands(5);
        Assert.Eventually(() => rig.BandsHeld == 5, rig.Pump, "fünf Bänder im Rucksack");
        string ok = rig.Click(b);
        Assert.True(ok == "" && Enumerable.Range(1, 5).All(i => rig.Client.World.GetBlock(a.Offset(i, 0, 0)) == Band(East)), $"mit genug Bändern geht es: {ok}");
        Assert.Eventually(() => rig.BandsHeld == 0, rig.Pump, "alle fünf verbraucht");
    }

    /// <summary>Wechselt der Spieler die Hand, vergisst der Server die gemerkte Rolle und sagt es dem Spiel (der Rahmen verschwindet).</summary>
    [Test]
    public static void SwitchingTheHeldItemForgetsTheRoller()
    {
        using var rig = new Rig();
        var a = rig.Origin;
        rig.Build((a, Roller(East)));
        rig.Equip(ItemIds.BandLink, 3);
        rig.Click(a);
        Assert.Eventually(() => rig.Client.BandStart == a, rig.Pump, "gemerkt");
        rig.Client.SelectSlot(1); // die Bänder in die Hand
        Assert.Eventually(() => rig.Client.BandStart is null, rig.Pump, "andere Hand: vergessen");
        rig.Client.SelectSlot(0);
        // ohne gemerkte Rolle öffnet der Verbinder nichts und sagt nichts auf Blöcken, die keine Rolle sind
        var chest = a.Offset(0, 0, 1);
        rig.Build((chest, BlockIds.Chest));
        int chats = rig.Chats.Count;
        rig.Client.UseBlock(chest);
        rig.Wait(0.5);
        Assert.Equal(chats, rig.Chats.Count, "auf eine Truhe antwortet der Verbinder nicht, solange keine Rolle gemerkt ist");
    }

    /// <summary>Anfang → Ende bestimmt die Richtung, in allen vier Richtungen und umgekehrt (Planung ohne Server).</summary>
    [Test]
    public static void ConnectorRunsFromStartToEnd()
    {
        var o = new BlockPos(20, 5, 20);
        var cases = new (int Dx, int Dz, int Facing)[] { (0, -4, North), (4, 0, East), (0, 4, South), (-4, 0, West) };
        foreach (var (dx, dz, facing) in cases)
        {
            var w = new Blocks();
            var end = o.Offset(dx, 0, dz);
            w.Map[o] = Roller(South);
            w.Map[end] = Roller(North);
            var plan = BandLink.Plan(w, o, end, 3);
            Assert.True(plan.Ok && plan.Facing == facing && plan.Fill.Count == 3 && plan.Cells.Count == 5 && plan.Cells[0] == o && plan.Cells[^1] == end,
                $"von Anfang nach Ende {Facings.Name(facing)}: {plan.Text}");
            var back = BandLink.Plan(w, end, o, 3);
            Assert.True(back.Ok && back.Facing == (facing + 2) % 4, $"umgekehrt nach {Facings.Name((facing + 2) % 4)}");
        }
        // auf dem Server: von rechts nach links zeigt alles nach Westen
        using var rig = new Rig();
        var a = rig.Origin.Offset(6, 0, 0);
        var b = rig.Origin;
        rig.Build((a, Roller(East)), (b, Roller(East)));
        rig.Equip(ItemIds.BandLink, 5);
        rig.Click(a);
        string text = rig.Click(b);
        Assert.Equal("", text, "nach Westen gezogen");
        Assert.True(Enumerable.Range(0, 7).All(i => Facings.Of(rig.Client.World.GetBlock(b.Offset(i, 0, 0))) == West), "alle sieben Stücke zeigen nach Westen");
    }

    /// <summary>Das gezogene Band trägt: ein Gegenstand fährt die ganze Bahn entlang bis in die Truhe am Ende.</summary>
    [Test]
    public static void ItemTravelsTheLaneDrawnByTheConnector()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var a = rig.Origin;
        var b = a.Offset(8, 0, 0);
        var chest = b.Offset(1, 0, 0);
        rig.Build((a, Roller(East)), (b, Roller(East)), (chest, BlockIds.Chest), Wind(a, East));
        rig.Equip(ItemIds.BandLink, 7);
        rig.Click(a);
        Assert.Equal("", rig.Click(b), "Bahn gezogen");
        Assert.Eventually(() => Enumerable.Range(0, 9).All(i => server.BeltSpeedForTest(a.Offset(i, 0, 0)) > 0), rig.Pump, "die ganze gezogene Bahn läuft mit der Rolle");
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.DropItemForTest(OnTop(a.Offset(1, 0, 0), 0.3), new ItemStack(ItemIds.Flint, 1));
        Assert.Eventually(() => server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint), rig.Pump,
            "der Gegenstand fährt über das gezogene Band bis in die Truhe", 60000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
    }

    /// <summary>Der Spieler kommt auf das Band: die halbe Stufe von selbst reicht nicht (13 Pixel sind mehr), mit einem Sprung schon; oben trägt der Riemen ihn.</summary>
    [Test]
    public static void PlayerCanJumpOntoTheBelt()
    {
        var w = new Blocks();
        for (int x = -4; x <= 8; x++)
        for (int z = -2; z <= 2; z++)
            w.Map[new BlockPos(x, -1, z)] = BlockIds.Stone;
        for (int x = 0; x < 4; x++) w.Map[new BlockPos(x, 0, 0)] = Band(East);
        float spin = PowerNet.SteamSpin;
        PlayerBody Body(double x) => new() { Position = new Vec3d(x, 0, 0.5), Yaw = -System.Math.PI / 2, Ground = p => Belt.Carry(w.GetBlock(p.X, p.Y, p.Z), spin) };
        static void Run(PlayerBody b, IBlockAccess world, double seconds, MoveInput input)
        {
            for (int i = 0; i < seconds * 60; i++) b.Step(world, input, 1.0 / 60);
        }
        Assert.True(Belt.Surface > PlayerBody.StepHeight, $"die Oberfläche ({Belt.Surface:0.000}) ist höher als die Stufe ohne Sprung ({PlayerBody.StepHeight})");
        double jump = PlayerBody.JumpVelocity * PlayerBody.JumpVelocity / (2 * PlayerBody.Gravity);
        Assert.True(jump > Belt.Surface + 0.3, $"ein Sprung ({jump:0.00} Blöcke) reicht mit Luft darüber");

        var walker = Body(-1.5);
        Run(walker, w, 1.2, new MoveInput(1, 0, false, false, false));
        Assert.True(walker.Position.X < 0 && walker.Position.Y == 0, $"ohne Sprung bleibt er vor dem Band stehen (x = {walker.Position.X:0.00}, y = {walker.Position.Y:0.00})");

        // ein Sprung nach vorn (0,4 s lang gehalten), dann nur noch geradeaus: irgendwann steht er auf dem Riemen, in Höhe der Oberfläche
        var jumper = Body(-1.5);
        bool landed = false;
        for (int i = 0; i < 90 && !landed; i++)
        {
            jumper.Step(w, new MoveInput(1, 0, i < 24, false, false), 1.0 / 60);
            landed = jumper.Position.X > 0 && jumper.Position.X < 4 && System.Math.Abs(jumper.Position.Y - Belt.Surface) < 1e-3;
        }
        Assert.True(landed, $"mit Sprung steht er auf dem Band (x = {jumper.Position.X:0.00}, y = {jumper.Position.Y:0.000})");
        double x0 = jumper.Position.X;
        Run(jumper, w, 0.3, new MoveInput(0, 0, false, false, false));
        Assert.True(jumper.Position.X > x0 + 0.3 * Belt.Speed(spin) * 0.8, "oben trägt ihn der Riemen weiter");

        // neben dem Band bleibt man nirgends hängen: am Rand entlang gehen
        var beside = new PlayerBody { Position = new Vec3d(-1.5, 0, 1.4), Yaw = -System.Math.PI / 2 };
        Run(beside, w, 1.5, new MoveInput(1, 0, false, false, false));
        Assert.True(beside.Position.X > 3 && System.Math.Abs(beside.Position.Z - 1.4) < 0.05, $"neben dem Band entlang gegangen (x = {beside.Position.X:0.00})");
    }

    /// <summary>Die neue Nachricht (gemerkte Rolle, vergessen) geht hin und zurück; Gegenstand, Rezept und Hinweis des Verbinders sind da.</summary>
    [Test]
    public static void ConnectorMessageRoundTripAndItem()
    {
        foreach (var m in new[] { new BandLinkMsg(true, new BlockPos(12, -3, 400)), new BandLinkMsg(false, default) })
        {
            var back = Protocol.Decode(Protocol.Encode(m).AsSpan(4));
            Assert.Equal<IMessage>(m, back, "Nachricht hin und zurück");
            Assert.True(back.Type == MessageType.BandLink && (byte)back.Type == 135, "eigene Nachrichtenart");
        }
        Assert.True(Protocol.Version >= 37, "Protokollversion erhöht");
        var def = ItemRegistry.Get(ItemIds.BandLink);
        Assert.True(def.Name == "Bandverbinder" && def.MaxStack == 1 && !def.IsBlock, "Gegenstand Bandverbinder");
        Assert.True(ItemCatalog.RecipesFor(ItemIds.BandLink).Any(), "herstellbar");
        string tip = ItemRegistry.Describe(new ItemStack(ItemIds.BandLink, 1));
        Assert.Equal("Bandverbinder", tip, "am Gegenstand steht nur der Name");
    }

    // ================= Stufe 2: Schrägen =================

    private static ushort Up(int facing) => Facings.Make(BlockIds.ConveyorUp, facing);

    private static ushort Down(int facing) => Facings.Make(BlockIds.ConveyorDown, facing);

    /// <summary>Eine Schräge: Rolle bei <paramref name="start"/>, <c>d − 1</c> Schrägzellen auf der Diagonalen, Rolle bei Abstand d und Höhenunterschied ±d.</summary>
    private static List<(BlockPos Pos, ushort Id)> Incline(BlockPos start, int facing, int d, bool up)
    {
        var (dx, dz) = Facings.Dir(facing);
        return Enumerable.Range(0, d + 1).Select(i => (start.Offset(dx * i, up ? i : -i, dz * i), i == 0 || i == d ? Roller(facing) : up ? Up(facing) : Down(facing))).ToList();
    }

    /// <summary>Kennungen, Form und Höhe der Schrägen: je vier Richtungen, steigend und fallend, 16 Pixel Gefälle je Zelle, die Gerade berührt die Trommeln der Rollen tangential.</summary>
    [Test]
    public static void SlopeIdsShapesAndSurfaceFollowTheDiagonal()
    {
        Assert.True(BlockIds.ConveyorUp == 669 && BlockIds.ConveyorDown == 673, "Kennungen 669 bis 672 (steigend) und 673 bis 676 (fallend)");
        for (int f = 0; f < 4; f++)
        {
            var (fx, fz) = Facings.Dir(f);
            Assert.True(Belt.ShapeOf(Up(f)) == Belt.Shape.Up && Belt.ShapeOf(Down(f)) == Belt.Shape.Down && Belt.ShapeOf(Band(f)) == Belt.Shape.Flat && Belt.ShapeOf(Roller(f)) == Belt.Shape.Flat,
                "Form aus der Kennung");
            Assert.True(Belt.IsSlope(Up(f)) && Belt.IsSlope(Down(f)) && !Belt.IsSlope(Band(f)) && !Belt.IsSlope(Roller(f)), "Schräge ja, Band und Rolle nein");
            Assert.True(Belt.IsBand(Up(f)) && Belt.IsBand(Down(f)) && Belt.IsLane(Up(f)) && !Belt.IsRoller(Up(f)), "eine Schräge ist ein Band (nicht Rolle)");
            Assert.True(Facings.Of(Up(f)) == f && Facings.Base(Down(f)) == BlockIds.ConveyorDown, "Richtung und Grundkennung");
            Assert.True(Belt.Run(Up(f)) == (fx, 1, fz) && Belt.Run(Down(f)) == (fx, -1, fz), "die nächste Zelle liegt in Laufrichtung eins höher oder tiefer");
        }
        // Oberfläche: Gefälle 1:1; die Gerade liegt fünf Pixel (senkrecht gemessen) neben der Wellenlinie, also 5·√2 = 7,07 Pixel über ihr: am Fuß 7,07, in der Mitte
        // 15,07, am Kopf 23,07 Pixel (7 Pixel im Block darüber); die Zellen schließen Stoß an Stoß aneinander
        double lift = 5 * System.Math.Sqrt(2) / 16;
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Up(East), -0.5) - lift) < 1e-9, "steigend: am Fuß 7,07 Pixel");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Up(East), 0) - (0.5 + lift)) < 1e-9, "steigend: in der Mitte 15,07 Pixel");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Up(East), 0.5) - (1 + lift)) < 1e-9, "steigend: am Kopf 23,07 Pixel (7 Pixel im Block darüber)");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Down(East), -0.5) - (1 + lift)) < 1e-9, "fallend: vorn oben 23,07 Pixel");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Down(East), 0.5) - lift) < 1e-9, "fallend: am Ende 7,07 Pixel");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(Up(East), 0.5) - Belt.SurfaceAt(Up(East), -0.5) - 1.0) < 1e-9, "ein Block Anstieg auf einen Block Weg");
        // Rollen an einer Schräge: der Riemen läuft um die Trommel und geht tangential in die Gerade über (keine Stufe, kein Überstand)
        var w = new Blocks();
        foreach (var (pos, id) in Incline(new BlockPos(0, 0, 0), East, 4, true)) w.Map[pos] = id;
        var foot = new BlockPos(0, 0, 0);
        Assert.True(Belt.ProfileAt(w, foot).First > 1 && System.Math.Abs(Belt.ProfileAt(w, foot).First - 3) < 1e-9, "Fuß: hinten beginnt der Riemen an der Trommel (fünf Pixel von der Mitte), nicht am Rand der Zelle");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(w, foot, 0.3) - (12.8 + 5 * System.Math.Sqrt(2)) / 16) < 1e-9, "Fuß: vorn setzt die Rolle die Gerade der Schräge fort");
        var head = new BlockPos(4, 4, 0);
        Assert.True(System.Math.Abs(Belt.SurfaceAt(w, head, -0.3) - (3.2 + 5 * System.Math.Sqrt(2)) / 16) < 1e-9, "Kopf: hinten läuft die Gerade der Schräge bis zur Tangente an die Trommel weiter");
        Assert.True(System.Math.Abs(Belt.SurfaceAt(w, head, 0.0) - Belt.Surface) < 1e-9, "Kopf: über der Trommel oben ist der Riemen 13 Pixel hoch, wie ein flaches Stück");
        Assert.True(System.Math.Abs(Belt.GradeAt(w, foot, 0.3) - 1) < 1e-9 && System.Math.Abs(Belt.GradeAt(w, head, -0.3) - 1) < 1e-9
                    && System.Math.Abs(Belt.GradeAt(w, new BlockPos(2, 2, 0), 0) - 1) < 1e-9, "Steigung 1 auf den Geraden der Schräge und der Rollen daneben");
        Assert.True(Belt.OnIncline(w, foot) && Belt.OnIncline(w, head) && Belt.OnIncline(w, new BlockPos(2, 2, 0)), "Rollen an der Schräge und Schräge: gekrümmt oder geneigt");
        // keine Stufe: die Höhe am Rand der Rolle ist die am Rand der Schräge nebenan (abs.), steigend wie fallend
        Assert.Equal(foot.Y + Belt.SurfaceAt(w, foot, 0.5), 1 + Belt.SurfaceAt(Up(East), -0.5), "Fuß steigend: Rolle und erste Schräge gleich hoch am Rand");
        Assert.Equal(3 + Belt.SurfaceAt(Up(East), 0.5), head.Y + Belt.SurfaceAt(w, head, -0.5), "Kopf steigend: letzte Schräge und Rolle gleich hoch am Rand");
        var v = new Blocks();
        foreach (var (pos, id) in Incline(new BlockPos(0, 4, 0), East, 4, false)) v.Map[pos] = id;
        Assert.Equal(4 + Belt.SurfaceAt(v, new BlockPos(0, 4, 0), 0.5), 3 + Belt.SurfaceAt(Down(East), -0.5), "Kopf fallend: Rolle und erste Schräge gleich hoch am Rand");
        Assert.Equal(1 + Belt.SurfaceAt(Down(East), 0.5), 0 + Belt.SurfaceAt(v, new BlockPos(4, 0, 0), -0.5), "Fuß fallend: letzte Schräge und Rolle gleich hoch am Rand");
    }

    /// <summary>Die Bahn geht von Rolle zu Rolle durch die Schräge und wieder in eine waagerechte Strecke: waagerecht, hinauf, waagerecht, hinab.</summary>
    [Test]
    public static void SlopeLaneIsTracedFromRollerToRoller()
    {
        var w = new Blocks();
        var lane = new List<(BlockPos Pos, ushort Id)>();
        void Add(IEnumerable<(BlockPos Pos, ushort Id)> cells) { foreach (var c in cells) if (!lane.Any(l => l.Pos == c.Pos)) lane.Add(c); }
        Add([(new BlockPos(0, 0, 0), Roller(East)), (new BlockPos(1, 0, 0), Band(East))]);
        Add(Incline(new BlockPos(2, 0, 0), East, 4, true));    // Rolle bei 2 (y 0), Schrägen 3 bis 5, Rolle bei 6 (y 4)
        Add([(new BlockPos(7, 4, 0), Band(East))]);
        Add(Incline(new BlockPos(8, 4, 0), East, 4, false));   // Rolle bei 8 (y 4), Schrägen 9 bis 11, Rolle bei 12 (y 0)
        foreach (var (pos, id) in lane) w.Map[pos] = id;
        Assert.Equal(13, lane.Count, "dreizehn Zellen");
        foreach (var (pos, _) in lane)
            Assert.Equal(13, Belt.Lane(w, pos).Count, $"von jeder Zelle aus dieselbe Bahn ({pos.X}, {pos.Y})");
        var cell = lane[0].Pos;
        for (int i = 1; i < lane.Count; i++)
        {
            var next = Belt.Next(w, cell);
            Assert.True(next == lane[i].Pos, $"nach {cell.X}, {cell.Y} kommt {lane[i].Pos.X}, {lane[i].Pos.Y} (gefunden: {next?.X}, {next?.Y})");
            Assert.True(Belt.Previous(w, next!.Value) == cell, "und zurück");
            cell = next.Value;
        }
        Assert.True(Belt.Next(w, cell) is null && Belt.Previous(w, lane[0].Pos) is null, "an den Enden geht es nicht weiter");

        // eine Rolle am Anfang treibt die ganze Bahn, auch die Schrägen
        var speeds = Belt.LaneSpeeds(w, [(new BlockPos(0, 0, 0), 1.5f)]);
        Assert.True(lane.All(c => speeds.GetValueOrDefault(c.Pos) == 1.5f), "alle dreizehn laufen mit derselben Drehzahl");

        // was nicht zusammengehört, bleibt getrennt: andere Richtung, falsche Neigung, nicht auf der Diagonalen
        var v = new Blocks();
        v.Map[new BlockPos(0, 0, 0)] = Roller(East);
        v.Map[new BlockPos(1, 1, 0)] = Up(East);
        v.Map[new BlockPos(2, 2, 0)] = Down(East); // fallend in einer steigenden Reihe
        v.Map[new BlockPos(3, 2, 0)] = Up(East);   // nicht eine Stufe höher, sondern gleich hoch
        Assert.True(Belt.Lane(v, new BlockPos(0, 0, 0)).Count == 2, "Rolle und erste Schräge, dann ist Schluss (fallende Schräge passt nicht)");
        v.Map[new BlockPos(2, 2, 0)] = Up(North);
        Assert.True(Belt.Lane(v, new BlockPos(0, 0, 0)).Count == 2, "eine Schräge in anderer Richtung gehört nicht zur Bahn");
        v.Map[new BlockPos(2, 2, 0)] = Band(East);
        Assert.True(Belt.Lane(v, new BlockPos(1, 1, 0)).Count == 2, "ein waagerechtes Band an einer Schräge (ohne Rolle dazwischen) gehört nicht dazu");
        var u = new Blocks();
        u.Map[new BlockPos(0, 0, 0)] = Roller(East);
        u.Map[new BlockPos(1, 1, 0)] = Band(East);
        Assert.True(Belt.Lane(u, new BlockPos(0, 0, 0)).Count == 1, "ein waagerechtes Band eine Stufe höher: keine Schräge, keine Bahn");
    }

    /// <summary>Fest bis zur Fläche: ein Körper fällt auf die Schräge und bleibt in Höhe der Oberfläche liegen (höchstens 0,02 darüber: nur der Kern trägt), auch dort, wo sie in den Block darüber reicht.</summary>
    [Test]
    public static void SlopeIsSolidUpToTheDiagonal()
    {
        foreach (bool up in new[] { true, false })
        {
            var w = new Blocks();
            var cell = new BlockPos(5, 3, 5);
            w.Map[cell] = up ? Up(East) : Down(East);
            for (int x = 0; x < 12; x++)
            for (int z = 3; z < 8; z++)
                w.Map[new BlockPos(x, -2, z)] = BlockIds.Stone; // Boden weit darunter: nur die Schräge kann ihn aufhalten
            foreach (double along in new[] { -0.4, -0.1, 0.0, 0.2, 0.45 })
            {
                var body = new PlayerBody { Position = new Vec3d(cell.X + 0.5 + along, cell.Y + 3.0, cell.Z + 0.5) };
                for (int i = 0; i < 90; i++) body.Step(w, new MoveInput(0, 0, false, false, false), 1.0 / 60);
                double surface = cell.Y + Belt.SurfaceAt(w.Map[cell], along);
                double y = body.Position.Y;
                Assert.True(body.OnGround && y >= surface - 1e-6 && y <= surface + 0.02 + 2e-3,
                    $"{(up ? "steigend" : "fallend")}, Stelle {along:0.00}: steht auf Höhe {y:0.000} (Oberfläche {surface:0.000}, höchstens 0,02 darüber)");
                var item = new EntityBody(0.125, 0.25) { Position = new Vec3d(cell.X + 0.5 + along, cell.Y + 3.0, cell.Z + 0.5) };
                for (int i = 0; i < 120; i++) item.Step(w, 0, 0, 0, false, 1.0 / 60);
                Assert.True(item.OnGround && item.Position.Y >= surface - 0.05 && item.Position.Y <= surface + 0.15,
                    $"ein Gegenstand bleibt auf der Schräge liegen ({item.Position.Y:0.000}, Oberfläche {surface:0.000})");
            }
            // daneben und darüber: nichts Festes
            Assert.True(!PlayerBody.Collides(w, new Vec3d(cell.X + 0.5, cell.Y + 2, cell.Z + 0.5)) && !PlayerBody.Collides(w, new Vec3d(cell.X + 2.5, cell.Y, cell.Z + 0.5)), "Luft darüber und daneben");
        }
    }

    private static PlayerBody Walker(Blocks w, Vec3d at, float spin) =>
        new()
        {
            Position = at,
            Yaw = -System.Math.PI / 2,
            Ground = p => Belt.CellUnder(w, p) is { } lane ? Belt.Carry(w.GetBlock(lane.X, lane.Y, lane.Z), spin) : (0, 0),
            Rider = p => Belt.CarryUnder(w, p, _ => spin),
        };

    private static Blocks InclineWorld(int d, bool up)
    {
        var w = new Blocks();
        for (int x = -4; x <= 12; x++)
        for (int z = -2; z <= 2; z++)
            w.Map[new BlockPos(x, -1, z)] = BlockIds.Stone;
        foreach (var (pos, id) in Incline(new BlockPos(0, up ? 0 : d, 0), East, d, up)) w.Map[pos] = id;
        return w;
    }

    /// <summary>
    /// Zu Fuß hinauf (ohne Kraft und gegen den laufenden Riemen) und hinab: der Spieler geht von der Rolle auf die Schräge und bleibt dabei am Riemen;
    /// die letzte halbe Stufe zur oberen Rolle verlangt wie der Aufstieg auf ein Band einen Sprung; bergab springt er nicht vom Riemen.
    /// </summary>
    [Test]
    public static void PlayerWalksUpAndDownTheSlope()
    {
        var w = InclineWorld(4, true);
        var walker = Walker(w, new Vec3d(0.3, Belt.Surface, 0.5), 0);
        double top = 0;
        int air = 0;
        for (int i = 0; i < 60 * 4 && walker.Position.X < 4.5; i++) // bis auf die Trommel der oberen Rolle (der Riemen endet dort rund)
        {
            walker.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            top = System.Math.Max(top, walker.Position.Y);
            if (!walker.OnGround) air++;
        }
        Assert.True(walker.Position.X >= 4.5 && System.Math.Abs(walker.Position.Y - (4 + Belt.Surface)) < 0.03 && walker.OnGround,
            $"zu Fuß, ohne Sprung, von der Rolle am Fuß bis auf die Rolle am Kopf (x = {walker.Position.X:0.00}, y = {walker.Position.Y:0.000})");
        Assert.True(top < 4 + Belt.Surface + 0.03, $"nirgends höher als die Rolle oben (höchste Höhe {top:0.00})");
        Assert.True(air < 40, $"er bleibt dabei am Riemen und springt nicht davon ({air} Bilder in der Luft)");

        // gegen die Laufrichtung: die Bahn läuft, er geht gegen sie an und kommt trotzdem hinauf
        float spin = PowerNet.SteamSpin;
        var against = Walker(w, new Vec3d(0.3, Belt.Surface, 0.5), spin);
        double maxY = 0;
        for (int i = 0; i < 60 * 8; i++)
        {
            against.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            maxY = System.Math.Max(maxY, against.Position.Y);
        }
        Assert.True(maxY > 4 + Belt.Surface - 0.05, $"auch gegen den laufenden Riemen bis auf die obere Rolle (höchste Höhe {maxY:0.00})");

        // hinab zu Fuß von der oberen Rolle gegen die Richtung der Bahn (nach Westen)
        var down = Walker(w, new Vec3d(4.5, 4 + Belt.Surface, 0.5), 0);
        down.Yaw = System.Math.PI / 2;
        int flying = 0;
        double minY = double.MaxValue;
        for (int i = 0; i < 60 * 3; i++)
        {
            down.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            if (!down.OnGround && down.Position.X < 3.5 && down.Position.X > 1.0) flying++;
            if (down.Position.X > 0.7) minY = System.Math.Min(minY, down.Position.Y);
        }
        Assert.True(down.Position.X < 0.6 && minY < 3.0, $"zu Fuß hinab bis an den Fuß (x = {down.Position.X:0.00}, tiefste Höhe auf der Schräge {minY:0.00})");
        Assert.True(flying < 30, $"bergab am Riemen geblieben, nicht gehüpft ({flying} Bilder in der Luft)");
    }

    /// <summary>Der Riemen nimmt den Spieler mit: auf der steigenden Schräge hinauf, auf der fallenden hinab, in Höhe und Weite mit dem Tempo des Riemens.</summary>
    [Test]
    public static void SlopeCarriesThePlayerAlongWithTheBelt()
    {
        float spin = PowerNet.SteamSpin;
        double v = Belt.Speed(spin);
        Assert.True(v > 1, $"das Tempo des Riemens ({v:0.00} Blöcke je Sekunde)");
        foreach (bool up in new[] { true, false })
        {
            var w = InclineWorld(6, up);
            int cellY = up ? 2 : 4; // Zelle 2 mitten auf der Schräge
            var cell = new BlockPos(2, cellY, 0);
            var body = Walker(w, new Vec3d(2.3, cellY + Belt.SurfaceAt(w.Map[cell], -0.2) + 0.2, 0.5), spin);
            for (int i = 0; i < 20; i++) body.Step(w, new MoveInput(0, 0, false, false, false), 1.0 / 60); // erst aufsetzen
            Assert.True(body.OnGround, "steht auf der Schräge");
            double x0 = body.Position.X, y0 = body.Position.Y;
            for (int i = 0; i < 60; i++) body.Step(w, new MoveInput(0, 0, false, false, false), 1.0 / 60);
            double dx = body.Position.X - x0, dy = body.Position.Y - y0;
            double want = v * Belt.SlopeCos;
            Assert.True(System.Math.Abs(dx - want) < want * 0.25, $"{(up ? "hinauf" : "hinab")}: in einer Sekunde {dx:0.00} Blöcke vor (erwartet {want:0.00})");
            Assert.True(System.Math.Abs(dy - (up ? dx : -dx)) < 0.2, $"{(up ? "hinauf" : "hinab")}: um {dy:0.00} Blöcke {(up ? "höher" : "tiefer")}, so viel wie in der Weite");
            Assert.True(System.Math.Abs(Belt.Carry(w.Map[cell], spin).X - want) < 1e-9, "Mitnahme waagerecht: Tempo mal cos 45°");
        }
        var north = Belt.Carry(Up(North), spin);
        Assert.True(north.X == 0 && north.Z < 0, "nach Norden: in Richtung −z");
        Assert.True(Belt.Carry(Up(East), 0) == (0, 0), "ohne Kraft keine Mitnahme");
    }

    /// <summary>Modelle der Schrägen: die Schlaufe um 45° gekippt, zwei laufende Teile (obere Bahn nach vorn, untere zurück), wenige Quader, Wellenwinkel mit Vielfachen von 0,5.</summary>
    [Test]
    public static void SlopeModelsAreTiltedLoopsWithTwoRunningParts()
    {
        foreach (ushort id in new[] { Up(North), Up(East), Up(South), Up(West), Down(North), Down(East), Down(South), Down(West) })
        {
            var def = BlockRegistry.Get(id);
            var block = Models.Block(id);
            Assert.True(block is { Count: >= 4 and <= 60 }, $"{def.Name}: Modell mit wenigen Quadern");
            bool up = Belt.ShapeOf(id) == Belt.Shape.Up;
            var driven = Models.Driven(id);
            float tilt = driven.First(p => p.Kind == DriveKind.Run).Boxes[0].RotX; // im Rahmen des Blocks (vor dem Drehen in die Richtung)
            Assert.True(tilt == (up ? -45 : 45), $"{def.Name}: um 45° {(up ? "hinauf" : "hinab")} gekippt");
            Assert.True(block!.Count(b => System.Math.Abs(b.RotX) is 45 or 135 || System.Math.Abs(b.RotZ) is 45 or 135) >= 4, $"{def.Name}: der Riemen steht schräg im Block");
            Assert.True(driven.Count(p => p.Kind == DriveKind.Run) == 2 && driven.Count(p => p.Kind == DriveKind.Spin) == 0, $"{def.Name}: zwei laufende Teile, keine Welle");
            foreach (var part in driven)
            {
                Assert.True(part.Boxes.Count is >= 1 and <= 60 && part.Ratio * 2 == (int)(part.Ratio * 2) && part.Amount > 0, $"{def.Name}: laufendes Teil (Verhältnis ein Vielfaches von 0,5)");
                Assert.True(part.Boxes.All(b => b.RotX == tilt), $"{def.Name}: Leisten haben dieselbe Neigung wie der Riemen");
            }
            Assert.True(Models.Spinning(id).Count == 0, $"{def.Name}: keine drehenden Teile");
            Assert.True(def.Solid && def.Drop == BlockIds.Conveyor && def.Render == RenderKind.Model, $"{def.Name}: fest, gibt ein Förderband, ein Modell");
            var item = Models.Item(id);
            Assert.True(!item.IsEmpty && Enumerable.Range(0, item.VertexCount).All(i => System.Math.Abs(item.Positions[i * 3 + 1]) <= 0.6f), $"{def.Name}: als Gegenstand klein (zeigt das gerade Band)");
        }
        Assert.True(Models.Block(Up(North))!.First(b => b.RotX != 0).RotX == -Models.Block(Down(North))!.First(b => b.RotX != 0).RotX, "steigend und fallend: entgegengesetzte Neigung");
        Assert.True(Models.Driven(Up(East)).All(p => System.Math.Abs(p.Axis.Y) > 0.5 && System.Math.Abs(p.Axis.Z) > 0.5), "die Leisten laufen entlang der schrägen Fläche (Achse hat Höhen- und Längsanteil)");
    }

    /// <summary>Der Bandverbinder zieht Schrägen: steigend und fallend, mit 1, 2, 5 und 18 Schrägzellen (längste Bahn mit beiden Rollen: 20 Blöcke).</summary>
    [Test]
    public static void ConnectorFillsRisingAndFallingSlopes()
    {
        using var rig = new Rig();
        var o = rig.Origin;
        rig.ClearRows();
        rig.Equip(ItemIds.BandLink, 60);
        int held = 60;
        var cases = new[] { (2, true, 0), (3, true, 4), (6, true, 8), (19, true, 12), (2, false, 16), (3, false, 20), (6, false, 24), (19, false, 28) };
        foreach (var (d, up, row) in cases)
        {
            var a = o.Offset(0, up ? 0 : 19, row);
            var b = a.Offset(d, up ? d : -d, 0);
            rig.Build((a, Roller(North)), (b, Roller(South))); // die Rollen zeigen irgendwohin
            rig.Click(a);
            string text = rig.Click(b);
            int fill = d - 1;
            Assert.Equal("", text, $"{(up ? "steigend" : "fallend")} d = {d}");
            for (int i = 1; i < d; i++)
                Assert.Equal(up ? Up(East) : Down(East), rig.Client.World.GetBlock(a.Offset(i, up ? i : -i, 0)), $"{(up ? "steigend" : "fallend")} d = {d}: Schrägzelle {i}");
            Assert.True(rig.Client.World.GetBlock(a) == Roller(East) && rig.Client.World.GetBlock(b) == Roller(East), "beide Rollen zeigen in Richtung Anfang → Ende");
            Assert.Equal(d + 1, Belt.Lane(rig.Client.World, a).Count, "eine Bahn von Rolle zu Rolle");
            held -= fill;
            Assert.Eventually(() => rig.BandsHeld == held, rig.Pump, $"{fill} Bänder verbraucht");
            // dieselbe Schräge noch einmal: nichts mehr zu füllen
            rig.Click(a);
            Assert.True(rig.Click(b) == "" && rig.BandsHeld == held, "nochmal: nichts verbraucht");
        }
        // von oben nach unten gezogen, dazu eine steigende Schräge auf derselben Diagonalen (nur in die Gegenrichtung gedacht): sie gehört dazu, wird gedreht und kostet nichts
        var p = o.Offset(0, 0, 32);
        var q = p.Offset(4, 4, 0);
        rig.Build((p, Roller(East)), (q, Roller(East)), (p.Offset(2, 2, 0), Up(East)));
        rig.Click(q);
        int before = rig.BandsHeld;
        Assert.Equal("", rig.Click(p), "von oben nach unten: fallend");
        Assert.Eventually(() => rig.BandsHeld == before - 2, rig.Pump, "die vorhandene Schräge zählt nicht mit");
        for (int i = 1; i < 4; i++)
            Assert.Equal(Down(West), rig.Client.World.GetBlock(p.Offset(i, i, 0)), $"Schräge {i} fällt nach Westen (von q nach p)");
        Assert.True(rig.Client.World.GetBlock(q) == Roller(West) && rig.Client.World.GetBlock(p) == Roller(West), "Rollen zeigen nach Westen");
    }

    /// <summary>Länge, falsche Neigung, Hindernisse und die Kopffreiheit: über jeder Schrägzelle und über der Rolle an ihrem Fuß müssen drei Blöcke frei sein (Stufe 4), das sagt die Antwort mit der Zahl; der vierte darf besetzt sein.</summary>
    [Test]
    public static void ConnectorRefusesWrongSlopesTooLongAndBlockedHeadroom()
    {
        using var rig = new Rig();
        var o = rig.Origin;
        rig.ClearRows();
        rig.Equip(ItemIds.BandLink, 60);
        void Check(BlockPos from, BlockPos to, string expect, string what)
        {
            rig.Click(from);
            string text = rig.Click(to);
            Assert.True(text.Contains(expect), $"{what}: {text}");
            Assert.True(rig.BandsHeld == 60 && rig.Client.BandStart == from, $"{what}: nichts gebaut, nichts verbraucht, Rolle bleibt gemerkt");
            rig.Click(from); // abwählen
            Assert.Eventually(() => rig.Client.BandStart is null, rig.Pump, "abgewählt");
        }
        var a = o;
        rig.Build((a, Roller(East)), (a.Offset(5, 3, 0), Roller(East)), (a.Offset(0, 0, 4), Roller(East)), (a.Offset(5, 6, 4), Roller(East)), (a.Offset(0, 0, 8), Roller(East)), (a.Offset(1, 1, 8), Roller(East)));
        Check(a, a.Offset(5, 3, 0), "nicht in einer Schräge von 45 Grad", "drei Blöcke hoch auf fünf Abstand");
        Check(a.Offset(0, 0, 4), a.Offset(5, 6, 4), "nicht in einer Schräge von 45 Grad", "sechs hoch auf fünf Abstand (zu steil)");
        Check(a.Offset(0, 0, 8), a.Offset(1, 1, 8), "zu nah beieinander", "Rollen diagonal nebeneinander: keine Zelle für eine Schräge");

        // Hindernis in der Schräge, mit Namen und Ort; Stein über einer Schrägzelle: Kopffreiheit
        var c = o.Offset(0, 0, 16);
        var d = c.Offset(4, 4, 0);
        rig.Build((c, Roller(East)), (d, Roller(East)), (c.Offset(2, 2, 0), BlockIds.Stone));
        string stone = BlockRegistry.Get(BlockIds.Stone).Name;
        rig.Click(c);
        string blocked = rig.Click(d);
        Assert.True(blocked.Contains("Im Weg") && blocked.Contains(stone) && blocked.Contains($"{c.X + 2}, {c.Y + 2}, {c.Z}"), $"Hindernis in der Schräge: {blocked}");
        rig.Build((c.Offset(2, 2, 0), BlockIds.Air));
        // Stein genau über der dritten Schrägzelle (x 3, y 3), in jeder der drei Reihen darüber: Kopffreiheit, die Antwort nennt Ort und Zahl
        for (int k = 1; k <= 3; k++)
        {
            var over = c.Offset(3, 3 + k, 0);
            rig.Build((over, BlockIds.Stone));
            string head = rig.Click(d);
            Assert.True(head.Contains("Kein Platz über der Schräge") && head.Contains(stone) && head.Contains($"{over.X}, {over.Y}, {over.Z}") && head.Contains("3 Blöcke frei sein"), $"Stein {k} Blöcke über der Zelle: drei müssen frei sein: {head}");
            Assert.True(Enumerable.Range(1, 3).All(i => rig.Client.World.GetBlock(c.Offset(i, i, 0)) == BlockIds.Air) && rig.BandsHeld == 60, "nichts gebaut");
            rig.Build((over, BlockIds.Air));
        }
        // der vierte Block über der Zelle darf besetzt sein
        rig.Build((c.Offset(3, 7, 0), BlockIds.Stone));
        string ok = rig.Click(d);
        Assert.Equal("", ok, "nur die drei Blöcke über der Zelle müssen frei sein");
        Assert.True(Enumerable.Range(1, 3).All(i => rig.Client.World.GetBlock(c.Offset(i, i, 0)) == Up(East)), "die drei Schrägen stehen");

        // die Rolle am Fuß hat dieselbe Fläche: drei Blöcke über ihr; am Kopf (steigend) und an der oberen Rolle der Abfahrt zwei, wie bei jedem Band
        var f = o.Offset(0, 0, 20);
        var g = f.Offset(3, 3, 0);
        rig.Build((f, Roller(East)), (g, Roller(East)), (f.Offset(0, 3, 0), BlockIds.Stone), (g.Offset(0, 3, 0), BlockIds.Stone));
        rig.Click(f);
        string foot = rig.Click(g);
        Assert.True(foot.Contains("Kein Platz über der Schräge") && foot.Contains($"{f.X}, {f.Y + 3}, {f.Z}") && foot.Contains("3 Blöcke frei sein"), $"über der Rolle am Fuß: {foot}");
        rig.Build((f.Offset(0, 3, 0), BlockIds.Air)); // die erste Rolle bleibt gemerkt
        Assert.Equal("", rig.Click(g), "drei Blöcke frei: Schräge zieht (Stein über dem Kopf der Schräge stört nicht)");

        var h = o.Offset(0, 8, 24);
        var i2 = h.Offset(3, -3, 0);
        rig.Build((h, Roller(East)), (i2, Roller(East)), (h.Offset(0, 3, 0), BlockIds.Stone), (i2.Offset(0, 3, 0), BlockIds.Stone));
        rig.Click(h);
        string down = rig.Click(i2);
        Assert.True(down.Contains("Kein Platz über der Schräge") && down.Contains($"{i2.X}, {i2.Y + 3}, {i2.Z}"), $"fallende Schräge: die Rolle am Fuß ist die untere: {down}");
        rig.Build((i2.Offset(0, 3, 0), BlockIds.Air));
        Assert.Equal("", rig.Click(i2), "oben zwei Blöcke frei genügen, unten drei sind frei: Schräge zieht");

        rig.Equip(ItemIds.BandLink, 60);
        // zuletzt, denn von dort oben fällt Anna zu tief; zu lang: Abstand 20 (21 Blöcke) steigend; Abstand 19 (20 Blöcke) ging im anderen Test
        var far = o.Offset(0, 0, 12);
        rig.Build((far, Roller(East)), (far.Offset(20, 20, 0), Roller(East)));
        Check(far, far.Offset(20, 20, 0), "Zu weit", "21 Blöcke");
    }

    /// <summary>
    /// Stufe 4, Überstand: In den Raum über einer fertigen Schräge (drei Blöcke über jeder Schrägzelle und über der Rolle an ihrem Fuß) setzt der Server keinen festen Block: er antwortet mit dem Ort und der Zahl,
    /// der Stein kommt nicht in die Welt und bleibt im Rucksack. Daneben, darüber und über dem Kopf der Schräge geht es, ebenso über einem waagerechten Band.
    /// </summary>
    [Test]
    public static void NothingSolidCanBeBuiltIntoTheRoomAboveASlope()
    {
        using var rig = new Rig();
        var o = rig.Origin;
        rig.Equip(ItemIds.BandLink, 10);
        var a = o;
        var b = a.Offset(3, 3, 0);
        rig.Build((a, Roller(East)), (b, Roller(East)));
        rig.Click(a);
        Assert.Equal("", rig.Click(b), "Schräge steht");
        // Steine in die Hand, ein Stein daneben als Halt (Blöcke setzt man nur an andere Blöcke)
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(BlockIds.Stone, 30));
        Assert.Eventually(() => rig.Client.Inventory[0].Id == BlockIds.Stone, rig.Pump, "Steine in der Hand");
        int stones() => rig.Client.Inventory.CountOf(BlockIds.Stone);
        string Try(BlockPos pos)
        {
            rig.Build((pos.Offset(0, 0, 1), BlockIds.Stone)); // Halt neben dem Platz
            rig.Client.SendMove(new Vec3d(pos.X + 0.5, pos.Y, pos.Z + 2.5), 0, 0);
            int before = rig.Chats.Count, held = stones();
            rig.Client.RequestPlace(pos);
            rig.Wait(0.4);
            bool built = rig.Client.World.GetBlock(pos) == BlockIds.Stone;
            Assert.True(built == (stones() == held - 1), $"{pos}: gebaut und Stein verbraucht gehören zusammen");
            return built ? "gebaut" : rig.Chats.Count > before ? rig.Chats[^1] : "nichts";
        }
        // über jeder Schrägzelle (Zellen 1 und 2) und über der Rolle am Fuß: Reihen 1 bis 3 gesperrt, Reihe 4 frei
        foreach (var cell in new[] { a, a.Offset(1, 1, 0), a.Offset(2, 2, 0) })
        {
            for (int k = 1; k <= 3; k++)
            {
                string reply = Try(cell.Offset(0, k, 0));
                Assert.True(reply.Contains("müssen 3 Blöcke frei bleiben") && reply.Contains($"{cell.X}, {cell.Y}, {cell.Z}"), $"{k} Blöcke über {cell}: abgewiesen mit Ort und Zahl: {reply}");
            }
            Assert.Equal("gebaut", Try(cell.Offset(0, 4, 0)), $"vier Blöcke über {cell}: erlaubt");
        }
        // über dem Kopf der Schräge: zwei Blöcke frei halten wie überall (hier steht die Rolle oben, die erste Reihe darüber ist erlaubt)
        Assert.Equal("gebaut", Try(b.Offset(0, 1, 0)), "direkt über der oberen Rolle: erlaubt");
        // ein Band, das wegfällt, gibt den Raum frei
        rig.Client.RequestBreak(a.Offset(1, 1, 0));
        Assert.Eventually(() => rig.Client.World.GetBlock(a.Offset(1, 1, 0)) == BlockIds.Air, rig.Pump, "Schräge abgebaut");
        Assert.Equal("gebaut", Try(a.Offset(1, 2, 0)), "ohne Schräge frei");
    }

    /// <summary>Der Blickstrahl trifft eine Schräge von oben und von der Seite (voller Kasten), und sie ist abbaubar und gibt ein Förderband.</summary>
    [Test]
    public static void SlopeCanBeAimedAtAndBroken()
    {
        foreach (ushort id in new[] { Up(East), Down(West) })
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def.Solid && def.Hardness > 0 && def.Drop == BlockIds.Conveyor, "fest, abbaubar, gibt ein Förderband");
            var w = new Blocks();
            var cell = new BlockPos(3, 3, 3);
            w.Map[cell] = id;
            var fromAbove = VoxelRaycast.Cast(w, new Vec3d(3.5, 6, 3.5), new Vec3d(0, -1, 0), 6, b => b != BlockIds.Air);
            Assert.True(fromAbove is { } h && h.Block == cell && h.NormalY == 1, "von oben getroffen");
            var fromSide = VoxelRaycast.Cast(w, new Vec3d(0.5, 3.6, 3.5), new Vec3d(1, 0, 0), 6, b => b != BlockIds.Air);
            Assert.True(fromSide is { } s && s.Block == cell && s.NormalX == -1, "von der Seite getroffen");
        }
        using var rig = new Rig();
        var a = rig.Origin;
        rig.Build((a, Up(East)), (a.Offset(1, 0, 0), Down(East)));
        rig.Client.SendMove(new Vec3d(a.X + 0.5, a.Y, a.Z + 2.5), 0, 0);
        rig.Client.RequestBreak(a);
        rig.Client.RequestBreak(a.Offset(1, 0, 0));
        Assert.Eventually(() => rig.Client.World.GetBlock(a) == BlockIds.Air && rig.Client.World.GetBlock(a.Offset(1, 0, 0)) == BlockIds.Air, rig.Pump, "beide Schrägen abgebaut");
    }

    /// <summary>Ein Gegenstand fährt von der unteren Rolle die Schräge hinauf, über die obere Rolle und in die Truhe dahinter: er bleibt auf dem Riemen, rutscht nicht zurück und steigt mit.</summary>
    [Test]
    public static void ItemRisesFromTheFootToTheChestAtTheTop()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var a = rig.Origin;
        var lane = Incline(a, East, 4, true);
        var top = lane[^1].Pos;
        var chest = top.Offset(1, 0, 0);
        rig.Build([.. lane, (chest, BlockIds.Chest), Wind(a, East)]);
        Assert.Eventually(() => lane.All(c => server.BeltSpeedForTest(c.Pos) > 0), rig.Pump, "die ganze Bahn läuft, auch die Schrägen");
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.DropItemForTest(OnTop(a, 0.3), new ItemStack(ItemIds.Flint, 1));
        double lastX = a.X, highest = a.Y;
        Assert.Eventually(() =>
        {
            foreach (var p in server.LooseItemPositions(ItemIds.Flint))
            {
                Assert.True(p.X >= lastX - 0.25, $"der Gegenstand rutscht nicht zurück (x = {p.X:0.00} nach {lastX:0.00})");
                lastX = System.Math.Max(lastX, p.X);
                highest = System.Math.Max(highest, p.Y);
                if (p.X > a.X + 1.3 && p.X < a.X + 3.8)
                {
                    double surface = a.Y + (p.X - a.X) + 5.0 / 16;
                    Assert.True(p.Y > surface - 0.15 && p.Y < surface + 0.6, $"auf der Schräge am Riemen (x = {p.X:0.00}, y = {p.Y:0.00}, Oberfläche {surface:0.00})");
                }
            }
            return server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint);
        }, rig.Pump, "der Gegenstand steigt die Schräge hinauf und fällt oben in die Truhe", 90000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
        Assert.True(highest > top.Y + 0.7, $"er war oben auf der Rolle (höchste Stelle {highest:0.00})");
    }

    /// <summary>Oben geht es waagerecht weiter: Schräge hinauf, obere Rolle, zwei flache Bänder, Truhe; und in eine Rutsche mit Truhe dahinter.</summary>
    [Test]
    public static void ItemHandsOverFromTheSlopeToAFlatBeltAndAChute()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var a = rig.Origin;
        var lane = Incline(a, East, 3, true);
        var top = lane[^1].Pos;
        var flat = new[] { (top.Offset(1, 0, 0), Band(East)), (top.Offset(2, 0, 0), Band(East)) };
        var chest = top.Offset(3, 0, 0);
        var a2 = a.Offset(0, 0, 4);
        var lane2 = Incline(a2, East, 3, true);
        var top2 = lane2[^1].Pos;
        var chute = top2.Offset(1, 0, 0);
        var chest2 = top2.Offset(2, 0, 0);
        rig.Build([.. lane, .. flat, (chest, BlockIds.Chest), Wind(a, East), .. lane2, (chute, Facings.Make(BlockIds.Chute, East)), (chest2, BlockIds.Chest), Wind(a2, East)]);
        Assert.Eventually(() => server.BeltSpeedForTest(flat[1].Item1) > 0 && server.BeltSpeedForTest(top2) > 0, rig.Pump, "beide Bahnen laufen");
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.PutInContainerForTest(chest2, 5, new ItemStack(ItemIds.Stick, 1));
        server.DropItemForTest(OnTop(a, 0.3), new ItemStack(ItemIds.Flint, 1));
        server.DropItemForTest(OnTop(a2, 0.3), new ItemStack(ItemIds.Coal, 1));
        Assert.Eventually(() => server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint), rig.Pump, "über Schräge, Rolle und zwei flache Bänder in die Truhe", 90000);
        Assert.Eventually(() => server.ContainerSlotsForTest(chest2).Any(s => !s.IsEmpty && s.Id == ItemIds.Coal), rig.Pump, "über Schräge, Rolle und Rutsche in die Truhe", 90000);
        Assert.True(server.LooseItemCount(ItemIds.Flint) == 0 && server.LooseItemCount(ItemIds.Coal) == 0, "nichts bleibt liegen");
    }

    /// <summary>Hinab: ein Gegenstand fährt von der oberen Rolle die fallende Schräge hinunter zur unteren Rolle und in die Truhe davor; er fällt nicht vom Riemen.</summary>
    [Test]
    public static void ItemFallsFromTheTopToTheBottom()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var a = rig.Origin.Offset(0, 5, 0);
        var lane = Incline(a, East, 4, false);
        var end = lane[^1].Pos;
        var chest = end.Offset(1, 0, 0);
        rig.Build([.. lane, (chest, BlockIds.Chest), Wind(a, East)]);
        Assert.Eventually(() => lane.All(c => server.BeltSpeedForTest(c.Pos) > 0), rig.Pump, "die ganze Bahn läuft");
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.DropItemForTest(OnTop(a, 0.3), new ItemStack(ItemIds.Flint, 1));
        double lastX = a.X, lowest = a.Y + 2;
        Assert.Eventually(() =>
        {
            foreach (var p in server.LooseItemPositions(ItemIds.Flint))
            {
                Assert.True(p.X >= lastX - 0.25, $"der Gegenstand fährt nach vorn (x = {p.X:0.00})");
                lastX = System.Math.Max(lastX, p.X);
                lowest = System.Math.Min(lowest, p.Y);
                if (p.X > a.X + 1.3 && p.X < a.X + 3.8)
                {
                    double surface = a.Y - (p.X - a.X) + 21.0 / 16;
                    Assert.True(p.Y > surface - 0.15 && p.Y < surface + 0.6, $"auf der fallenden Schräge am Riemen (x = {p.X:0.00}, y = {p.Y:0.00}, Oberfläche {surface:0.00})");
                }
            }
            return server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint);
        }, rig.Pump, "der Gegenstand fährt die Schräge hinunter und in die Truhe", 90000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
        Assert.True(lowest < end.Y + 1.2, $"er war unten (tiefste Stelle {lowest:0.00}, untere Rolle bei {end.Y})");
    }

    /// <summary>Ohne Kraft liegt ein Gegenstand auf der Schräge still und rutscht nicht zurück.</summary>
    [Test]
    public static void ItemsDoNotSlideBackOnAStoppedSlope()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var a = rig.Origin;
        rig.Build([.. Incline(a, East, 4, true)]);
        server.DropItemForTest(new Vec3d(a.X + 2.5, a.Y + 3.0, a.Z + 0.5), new ItemStack(ItemIds.Flint, 1)); // über der mittleren Schräge, fällt darauf
        rig.Wait(1.5);
        var first = server.LooseItemPositions(ItemIds.Flint).Single();
        rig.Wait(2.0);
        var later = server.LooseItemPositions(ItemIds.Flint).Single();
        Assert.True(System.Math.Abs(later.X - first.X) < 0.02 && System.Math.Abs(later.Y - first.Y) < 0.02, $"er bleibt liegen (erst {first.X:0.000}/{first.Y:0.000}, später {later.X:0.000}/{later.Y:0.000})");
        Assert.True(first.Y > a.Y + 2 + 0.2, $"er liegt auf der Schräge, nicht darunter (y = {first.Y:0.00})");
    }

    /// <summary>
    /// Der Greifer holt, was hinter ihm auf einem Bandende oder einer Schräge liegt (13 bis 21 Pixel hoch, dann schon im Block darüber): je drei
    /// Gegenstände auf einer steigenden Schräge, einer Rolle und einer fallenden Schräge.
    /// </summary>
    /// <summary>
    /// Fahrgefühl der Gegenstände (Stufe 3): Ein Gegenstand fährt Takt für Takt eine ganze Bahn waagerecht, hinauf, waagerecht, hinab bis in die Truhe dahinter;
    /// gemessen wird, was bei den Mitspielern ankommt: Höhe ohne Sprünge (nie mehr als der Riemen in einem Takt zurücklegt), auf dem Riemen aufliegend (höchstens
    /// ein Viertel Pixel darüber), Tempo entlang der Fläche gleich dem Tempo des Riemens.
    /// </summary>
    [Test]
    public static void ItemRidesTheWholeLaneWithoutHops()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var o = rig.Origin;
        var cells = new (int X, int Y, ushort Id)[]
        {
            (0, 0, Roller(East)), (1, 0, Band(East)), (2, 0, Band(East)), (3, 0, Roller(East)), (4, 1, Up(East)), (5, 2, Up(East)), (6, 3, Roller(East)),
            (7, 3, Band(East)), (8, 3, Band(East)), (9, 3, Roller(East)), (10, 2, Down(East)), (11, 1, Down(East)), (12, 0, Roller(East)),
        };
        var chest = o.Offset(13, 0, 0);
        var parts = cells.Select(c => (o.Offset(c.X, c.Y, 0), c.Id)).Append((chest, BlockIds.Chest)).Append(Wind(o, East)).ToArray();
        rig.Build(parts);
        Assert.Eventually(() => cells.All(c => server.BeltSpeedForTest(o.Offset(c.X, c.Y, 0)) > 0), rig.Pump, "die ganze Bahn läuft");
        server.PutInContainerForTest(chest, 5, new ItemStack(ItemIds.Stick, 1));
        server.TraceItemForTest(ItemIds.Flint);
        server.DropItemForTest(OnTop(o, 0.6), new ItemStack(ItemIds.Flint, 1));
        Assert.Eventually(() => server.ContainerSlotsForTest(chest).Any(s => !s.IsEmpty && s.Id == ItemIds.Flint), rig.Pump, "der Gegenstand fährt die ganze Bahn bis in die Truhe", 90000);
        double belt = Belt.Speed(server.BeltSpeedForTest(o));
        var t = server.ItemTraceForTest();
        double dt = 0.05, maxJump = 0, maxLag = double.MinValue, minLag = double.MaxValue, maxSpeedErr = 0, maxLagStep = 0, lastLag = double.NaN;
        int onBelt = 0;
        for (int i = 1; i < t.Length; i++)
        {
            var (a, b) = (t[i - 1], t[i]);
            if (a.X < o.X + 0.4 || b.X > o.X + 12.45) continue;
            double dy = b.Y - a.Y;
            maxJump = System.Math.Max(maxJump, System.Math.Abs(dy));
            var cell = new BlockPos((int)System.Math.Floor(b.X), (int)System.Math.Floor(b.Y - 0.05), (int)System.Math.Floor(b.Z));
            if (Belt.CellUnder(rig.Client.World, cell) is { } c)
            {
                double surf = c.Y + Belt.SurfaceAt(rig.Client.World, c, Belt.AlongIn(rig.Client.World, c, b.X, b.Z));
                maxLag = System.Math.Max(maxLag, b.Y - surf);
                minLag = System.Math.Min(minLag, b.Y - surf);
                if (!double.IsNaN(lastLag)) maxLagStep = System.Math.Max(maxLagStep, System.Math.Abs(b.Y - surf - lastLag));
                lastLag = b.Y - surf;
                onBelt++;
            }
            if (a.X > o.X + 1.5 && b.X < o.X + 2.4 || a.X > o.X + 4.1 && b.X < o.X + 5.9 || a.X > o.X + 7.6 && b.X < o.X + 8.9 || a.X > o.X + 10.1 && b.X < o.X + 11.9)
                maxSpeedErr = System.Math.Max(maxSpeedErr, System.Math.Abs(System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + dy * dy) / dt - belt) / belt);
        }
        Console.WriteLine($"Gegenstand: {t.Length * dt:0.0} s, größter Sprung je Takt {maxJump * 16:0.00} Pixel (Riemen {belt * dt * 16:0.00}), Abstand zur Fläche {minLag * 16:0.00} bis {maxLag * 16:0.00} Pixel, Schwankung des Abstands je Takt {maxLagStep * 16:0.00} Pixel, Tempo bis {maxSpeedErr * 100:0.0} % daneben, {onBelt} Takte auf dem Riemen");
        Assert.True(onBelt > 100, $"er war lange genug auf dem Riemen ({onBelt} Takte)");
        Assert.True(maxJump <= belt * dt * 1.05, $"nirgends ein Sprung: höchstens so viel wie der Riemen in einem Takt weiterkommt ({maxJump * 16:0.00} Pixel, Riemen {belt * dt * 16:0.00})");
        Assert.True(minLag > -0.004 && maxLag < 0.025, $"auf der Fläche des Riemens aufliegend ({minLag * 16:0.00} bis {maxLag * 16:0.00} Pixel)");
        Assert.True(maxLagStep < 0.025, $"ohne Auf und Ab: der Abstand zur Fläche ändert sich von Takt zu Takt kaum ({maxLagStep * 16:0.00} Pixel)");
        Assert.True(maxSpeedErr < 0.06, $"entlang der Fläche so schnell wie der Riemen ({maxSpeedErr * 100:0.0} % daneben)");
    }

    [Test]
    public static void GrabberTakesItemsLyingOnTheBeltOrTheSlopeBehindIt()
    {
        using var rig = new Rig();
        var server = rig.Server;
        var g = rig.Origin;
        var rows = new[] { (Id: Up(East), Row: 0), (Id: Roller(East), Row: 4), (Id: Down(East), Row: 8) };
        var parts = new List<(BlockPos, ushort)>();
        foreach (var (src, row) in rows)
        {
            var s = g.Offset(0, 0, row);
            var grabber = s.Offset(1, 0, 0);
            parts.Add((s, src));
            parts.Add((grabber, (ushort)(BlockIds.Grabber + 1)));
            parts.Add((s.Offset(2, 0, 0), BlockIds.Chest));
            parts.Add((grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)));
            parts.Add((grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        }
        rig.Build([.. parts]);
        foreach (var (src, row) in rows)
        {
            var s = g.Offset(0, 0, row);
            // an drei Stellen der Zelle, darunter die, wo die Fläche gerade am Übergang zum Block darüber liegt
            foreach (double along in new[] { -0.25, 0.12, 0.4 })
                server.DropItemForTest(new Vec3d(s.X + 0.5 + along, s.Y + Belt.SurfaceAt(src, along) + 0.3, s.Z + 0.5), new ItemStack(ItemIds.Flint, 1));
        }
        Assert.Eventually(() => rows.All(r => server.ContainerSlotsForTest(g.Offset(2, 0, r.Row)).Where(st => !st.IsEmpty && st.Id == ItemIds.Flint).Sum(st => st.Count) == 3), rig.Pump,
            "der Greifer holt alle drei Gegenstände von der steigenden Schräge, der Rolle und der fallenden Schräge", 90000);
        Assert.Equal(0, server.LooseItemCount(ItemIds.Flint), "nichts bleibt liegen");
    }
}
