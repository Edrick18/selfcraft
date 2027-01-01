using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Bauwerkzeuge am laufenden Server (Content/Modes/BuildTools): Auswahl, Füllen, Kopieren mit Inhalt, Zurücknehmen, Rechte, große Bereiche.</summary>
public static class BuildToolTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static BagServerTests.Game Start(bool creative = true)
    {
        var g = new BagServerTests.Game();
        if (!creative) return g;
        g.A.SendChat("/gamemode kreativ");
        g.Wait(() => g.A.Creative && g.A.Build.May, "Kreativmodus, und das Spiel weiß, dass es bauen darf");
        return g;
    }

    private static void Do(BagServerTests.Game g, BuildAct act, BlockPos at = default, int a = 0, int b = 0, ushort block = 0, ushort other = 0) =>
        g.A.SendContent(new BuildMsg(act, at, a, b, block, other));

    private static void Select(BagServerTests.Game g, BlockPos a, BlockPos b)
    {
        Do(g, BuildAct.First, a);
        Do(g, BuildAct.Second, b);
        g.Wait(() => g.A.Build.Box == BuildBox.Of(a, b), "ausgewählt");
    }

    /// <summary>Wartet, bis kein Auftrag mehr läuft und der letzte Schritt so heißt.</summary>
    private static void Done(BagServerTests.Game g, string step) =>
        g.Wait(() => g.A.Build.Progress < 0 && g.A.Build.Undo == step, $"{step} ist fertig ({g.A.Build.Doing}, {g.A.Build.Undo})");

    private static bool Said(BagServerTests.Game g, string part) => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains(part, StringComparison.Ordinal));

    private static IEnumerable<BlockPos> Cells(BuildBox b)
    {
        for (int y = b.Min.Y; y <= b.Max.Y; y++) for (int z = b.Min.Z; z <= b.Max.Z; z++) for (int x = b.Min.X; x <= b.Max.X; x++) yield return new(x, y, z);
    }

    /// <summary>Server und Spiel sehen dasselbe, und zwar das.</summary>
    private static void Stands(BagServerTests.Game g, BuildBox box, Func<BlockPos, ushort> want, string what)
    {
        var there = g.Server.BlocksForTest(box);
        foreach (var (p, i) in Cells(box).Select((p, i) => (p, i))) Assert.Equal(want(p), there[i], $"{what}, am Server bei {p.X - g.Feet.X} {p.Y - g.Feet.Y} {p.Z - g.Feet.Z}");
        g.Wait(() => Cells(box).All(p => g.Block(p) == want(p)), what + ", im Spiel");
    }

    [Test]
    public static void FillWallsHullReplaceEmptyAndBack()
    {
        using var g = Start();
        var box = BuildBox.At(g.Feet.Offset(-3, 0, 2), 4, 4, 4);
        bool Inner(BlockPos p) => p.X > box.Min.X && p.X < box.Max.X && p.Z > box.Min.Z && p.Z < box.Max.Z;
        bool Middle(BlockPos p) => Inner(p) && p.Y > box.Min.Y && p.Y < box.Max.Y;
        Select(g, box.Max, box.Min);
        Do(g, BuildAct.Walls, block: BlockIds.Stone);
        Done(g, "Wände");
        Stands(g, box, p => Inner(p) ? BlockIds.Air : BlockIds.Stone, "vier Wände");
        Do(g, BuildAct.Hull, block: BlockIds.Planks);
        Done(g, "Hülle");
        Stands(g, box, p => Middle(p) ? BlockIds.Air : BlockIds.Planks, "Hülle");
        Do(g, BuildAct.Fill, a: (int)BuildMask.Air, block: BlockIds.Dirt);
        Done(g, "Füllen");
        Stands(g, box, p => Middle(p) ? BlockIds.Dirt : BlockIds.Planks, "nur die Luft gefüllt");
        Do(g, BuildAct.Replace, block: BlockIds.Stone, other: BlockIds.Planks);
        Done(g, "Ersetzen");
        Stands(g, box, p => Middle(p) ? BlockIds.Dirt : BlockIds.Stone, "Bretter durch Stein");
        Do(g, BuildAct.Empty);
        Done(g, "Leeren");
        Stands(g, box, _ => BlockIds.Air, "leer");

        foreach (string next in new[] { "Ersetzen", "Füllen", "Hülle", "Wände", "" })
        {
            Do(g, BuildAct.Undo);
            Done(g, next);
        }
        Stands(g, box, _ => BlockIds.Air, "alles zurück");
        foreach (string next in new[] { "Wände", "Hülle" })
        {
            Do(g, BuildAct.Redo);
            Done(g, next);
        }
        Stands(g, box, p => Middle(p) ? BlockIds.Air : BlockIds.Planks, "zwei Schritte wieder vor");
        Assert.Equal("Füllen", g.A.Build.Redo, "und der dritte liegt bereit");
        Assert.Equal(0, g.A.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item), "nichts fiel herunter");
    }

    [Test]
    public static void SidesMoveAndBadSizesAreRefused()
    {
        using var g = Start();
        var box = BuildBox.At(g.Feet, 2, 2, 2);
        Select(g, box.Min, box.Max);
        Do(g, BuildAct.Shift, a: 2, b: 3);
        g.Wait(() => g.A.Build.Box is { SizeY: 5 } b && b.Min == box.Min, "oben drei höher");
        Do(g, BuildAct.Shift, a: 1, b: 1);
        g.Wait(() => g.A.Build.Box is { SizeX: 3 } b && b.Min.X == box.Min.X - 1, "im Westen einer mehr");
        Do(g, BuildAct.Shift, a: 2, b: -9);
        g.Wait(() => Said(g, "Kleiner geht es nicht"), "nicht kleiner als nichts");
        Do(g, BuildAct.Shift, a: 0, b: 256);
        g.Wait(() => Said(g, "zu lang"), "nicht länger als erlaubt");
        Do(g, BuildAct.First, g.Feet.Offset(5000, 0, 0));
        g.Wait(() => Said(g, "zu weit weg"), "keine Ecke in der Ferne");
        Do(g, BuildAct.Fill, block: BlockIds.Bedrock);
        g.Wait(() => Said(g, "kein Bereich füllen"), "nicht jeder Block füllt");
        Do(g, BuildAct.Fill, block: 65000);
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Count(c => c.Text.Contains("kein Bereich füllen")) >= 2, "auch keiner, den es nicht gibt");
        Do(g, BuildAct.Deselect);
        g.Wait(() => g.A.Build.Box is null, "aufgehoben");
        Do(g, BuildAct.Fill, block: BlockIds.Stone);
        g.Wait(() => Said(g, "Setze erst zwei Ecken"), "ohne Auswahl nichts");
    }

    /// <summary>Ein kleines Haus mit allem, was mehr ist als ein Block: gedreht eingefügt steht es vollständig da.</summary>
    [Test]
    public static void ContentsSignsShapesAndDoorsComeAlong()
    {
        using var g = Start();
        var at = g.Feet.Offset(-3, 0, -3); // das Schild in Reichweite
        var chest = at;
        var sign = at.Offset(1, 0, 0);
        var cut = at.Offset(2, 0, 0);
        var door = at.Offset(0, 0, 2);
        var foot = at.Offset(2, 0, 2);
        ushort bed = BlockRegistry.All.First(d => Sleeping.IsFoot(d.Id) && Sleeping.Partner(default, d.Id) is { Pos: { X: 0, Z: -1 } }).Id;
        var head = Sleeping.Partner(foot, bed)!.Value;
        ushort post = (ushort)(Shelves.Sign + 4); // auf einem Pfosten
        ushort wood = Doors.Make(BlockIds.WoodDoor, 1, false, false);
        g.Server.SetBlocks((chest, BlockIds.Chest), (sign, post), (door, wood), (door.Offset(0, 1, 0), (ushort)(wood + 8)), (foot, bed), (head.Pos, head.Id));
        g.Server.PutInContainerForTest(chest, 4, S(ItemIds.Flint, 11));
        var bits = Chiseled.Full();
        for (int z = 0; z < 16; z += 4) Chiseled.Carve(bits, 0, 12, z, 4);
        g.Server.SetChiseledForTest(cut, BlockIds.Stone, bits);
        g.Wait(() => g.Block(head.Pos) == head.Id && g.A.World.ShapeAt(cut) is not null, "das Zimmer steht");
        g.A.EditSign(sign, "Zum Turm");
        g.Wait(() => g.A.SignTexts.GetValueOrDefault(sign) == "Zum Turm", "das Schild ist beschrieben");

        var box = BuildBox.At(at, 3, 2, 3);
        Select(g, box.Min, box.Max);
        Do(g, BuildAct.Copy);
        g.Wait(() => g.A.Clip is { SizeX: 3, SizeY: 2, SizeZ: 3 }, "die Zwischenablage kommt im Spiel an");
        int first = g.A.Build.Stamp;
        Do(g, BuildAct.Turn, a: 1);
        g.Wait(() => g.A.Build.Stamp != first && g.A.Clip is not null, "gedreht");

        var to = g.Feet.Offset(2, 0, 2);
        Do(g, BuildAct.Paste, to, 1);
        Done(g, "Einfügen");
        BlockPos Turned(BlockPos p) => to.Offset(2 - (p.Z - at.Z), p.Y - at.Y, p.X - at.X);
        foreach (var p in Cells(box)) Assert.Equal(Turning.Turn(g.Server.BlockForTest(p)), g.Server.BlockForTest(Turned(p)), $"gedrehtes Zimmer bei {p.X - at.X} {p.Y - at.Y} {p.Z - at.Z}");
        Assert.Equal(S(ItemIds.Flint, 11), g.Server.ContainerSlotsForTest(Turned(chest))[4], "der Feuerstein liegt auch in der neuen Truhe");
        Assert.Equal(S(ItemIds.Flint, 11), g.Server.ContainerSlotsForTest(chest)[4], "und noch in der alten");
        g.Wait(() => g.A.SignTexts.GetValueOrDefault(Turned(sign)) == "Zum Turm", "das neue Schild trägt denselben Text");
        g.Wait(() => g.A.World.ShapeAt(Turned(cut)) is { } s && s.SequenceEqual(Turning.TurnShape(bits)), "die gemeißelte Form, gedreht");

        // Zurück: Die Truhe ist weg, samt Inhalt, und nichts liegt herum
        Do(g, BuildAct.Undo);
        Done(g, "");
        Stands(g, BuildBox.At(to, 3, 2, 3), _ => BlockIds.Air, "der Platz ist wieder frei");
        g.Wait(() => !g.A.SignTexts.ContainsKey(Turned(sign)) || g.A.SignTexts[Turned(sign)].Length == 0, "das Schild ist vergessen");
        Assert.Equal(11, g.Everywhere(ItemIds.Flint, chest), "nur die elf Feuersteine in der ersten Truhe");

        // Leeren und zurück bringt auch das Original wieder, mit Inhalt
        Do(g, BuildAct.Empty);
        Done(g, "Leeren");
        Assert.Equal(0, g.Everywhere(ItemIds.Flint), "beim Leeren fällt nichts heraus");
        Do(g, BuildAct.Undo);
        Done(g, "");
        Assert.Equal(S(ItemIds.Flint, 11), g.Server.ContainerSlotsForTest(chest)[4], "die Truhe steht wieder da, gefüllt");
        g.Wait(() => g.A.SignTexts.GetValueOrDefault(sign) == "Zum Turm" && g.Block(head.Pos) == head.Id && g.Block(door.Offset(0, 1, 0)) == wood + 8 && g.A.World.ShapeAt(cut) is not null, "und alles andere auch");
    }

    [Test]
    public static void MoveRepeatMirrorBallAndCylinder()
    {
        using var g = Start();
        var at = g.Feet.Offset(-5, 0, -5);
        g.Server.SetBlocks((at, BlockIds.Stone), (at.Offset(1, 0, 0), BlockIds.Planks));
        Select(g, at, at.Offset(1, 1, 0));
        Do(g, BuildAct.Move, a: 4, b: 1);
        Done(g, "Verschieben");
        var now = at.Offset(0, 0, 1);
        Assert.True(g.Server.BlockForTest(at) == BlockIds.Air && g.Server.BlockForTest(now) == BlockIds.Stone && g.A.Build.Box!.Value.Min == now, "einen nach Süden, die Auswahl geht mit");
        Do(g, BuildAct.Move, a: 0, b: 1);
        g.Wait(() => g.A.Build.Progress < 0 && g.A.Build.Box!.Value.Min == now.Offset(1, 0, 0), "halb über sich selbst");
        now = now.Offset(1, 0, 0);
        Assert.True(g.Server.BlockForTest(now) == BlockIds.Stone && g.Server.BlockForTest(now.Offset(1, 0, 0)) == BlockIds.Planks && g.Server.BlockForTest(now.Offset(-1, 0, 0)) == BlockIds.Air, "nichts geht dabei verloren");
        Do(g, BuildAct.Repeat, a: 0, b: 3);
        Done(g, "Aneinanderreihen");
        for (int i = 0; i < 8; i++) Assert.Equal(i % 2 == 0 ? BlockIds.Stone : BlockIds.Planks, g.Server.BlockForTest(now.Offset(i, 0, 0)), $"Reihe, Feld {i}");
        Do(g, BuildAct.Copy);
        g.Wait(() => g.A.Clip is not null, "kopiert");
        int stamp = g.A.Build.Stamp;
        Do(g, BuildAct.Mirror);
        g.Wait(() => g.A.Build.Stamp != stamp && g.A.Clip is not null, "gespiegelt");
        Do(g, BuildAct.Paste, now.Offset(0, 0, 2), 1);
        Done(g, "Einfügen");
        Assert.True(g.Server.BlockForTest(now.Offset(0, 0, 2)) == BlockIds.Planks && g.Server.BlockForTest(now.Offset(1, 0, 2)) == BlockIds.Stone, "vertauscht");

        var c = g.Feet.Offset(0, 12, 0);
        Do(g, BuildAct.Ball, c, 3, 1, BlockIds.Stone);
        Done(g, "Kugel");
        Assert.True(g.Server.BlockForTest(c) == BlockIds.Air && g.Server.BlockForTest(c.Offset(3, 0, 0)) == BlockIds.Stone && g.Server.BlockForTest(c.Offset(0, -3, 0)) == BlockIds.Stone
                    && g.Server.BlockForTest(c.Offset(3, 3, 0)) == BlockIds.Air, "hohle Kugel");
        Do(g, BuildAct.Cylinder, c.Offset(0, 6, 0), 2, 4, BlockIds.Planks);
        Done(g, "Zylinder");
        Assert.True(g.Server.BlockForTest(c.Offset(0, 9, 0)) == BlockIds.Planks && g.Server.BlockForTest(c.Offset(2, 6, 0)) == BlockIds.Planks && g.Server.BlockForTest(c.Offset(2, 6, 2)) == BlockIds.Air
                    && g.Server.BlockForTest(c.Offset(0, 10, 0)) == BlockIds.Air, "voller Zylinder");
    }

    [Test]
    public static void TheBrushShapesTheGround()
    {
        using var g = Start();
        var box = BuildBox.At(g.Feet.Offset(-6, -4, -6), 13, 4, 13); // ein Stück ebener Boden: drei Erde, oben Rasen
        ushort grass = BlockIds.Grass;
        g.Server.SetBlocks([.. Cells(box).Select(p => (p, p.Y == box.Max.Y ? grass : BlockIds.Dirt))]);
        g.Wait(() => g.Block(box.Max) == grass, "Wiese");
        var mid = g.Feet.Offset(0, -1, 0);
        Do(g, BuildAct.Brush, mid, 4 | (int)BrushKind.Raise << 8, 3);
        Done(g, "Anheben");
        Assert.True(g.Server.BlockForTest(mid.Offset(0, 3, 0)) == grass && g.Server.BlockForTest(mid.Offset(0, 2, 0)) == BlockIds.Dirt && g.Server.BlockForTest(mid) == BlockIds.Dirt, "in der Mitte drei höher, der Rasen obenauf");
        Assert.Equal(grass, g.Server.BlockForTest(mid.Offset(6, 0, 0)), "draußen unverändert");
        Do(g, BuildAct.Undo);
        Done(g, "");
        Do(g, BuildAct.Brush, mid, 3 | (int)BrushKind.Lower << 8, 2);
        Done(g, "Absenken");
        Assert.True(g.Server.BlockForTest(mid) == BlockIds.Air && g.Server.BlockForTest(mid.Offset(0, -2, 0)) == grass, "eine Mulde mit Rasen");
        for (int i = 0; i < 6; i++)
        {
            Do(g, BuildAct.Brush, mid, 5 | (int)BrushKind.Smooth << 8, 2);
            g.Wait(() => g.A.Build.Progress < 0, "geglättet");
            g.Idle(120);
        }
        Assert.True(g.Server.BlockForTest(mid.Offset(0, -1, 0)) != BlockIds.Air, "die Mulde ist flacher");
        Do(g, BuildAct.Brush, mid, 2 | (int)BrushKind.Cover << 8, 1, BlockIds.Sand);
        Done(g, "Bedecken");
        Assert.True(Cells(BuildBox.At(mid.Offset(0, -2, 0), 1, 3, 1)).Any(p => g.Server.BlockForTest(p) == BlockIds.Sand), "oben liegt Sand");
    }

    [Test]
    public static void OnlyCreativeOrAdminsAndForeignLandStays()
    {
        using var g = Start(creative: false);
        using var bob = g.Join("Bob");
        List<string> said = [];
        void Pump(Func<bool> until, string what) => g.Wait(() => { bob.Poll(e => { if (e is ClientEvent.Chat c) said.Add(c.Text); }); return until(); }, what);
        Pump(() => bob.World.HasChunk(g.Feet.Chunk), "Bob ist da");
        var a = g.Feet;
        bob.SendContent(new BuildMsg(BuildAct.First, a));
        Pump(() => said.Any(t => t.Contains("nur im Kreativmodus")), "im Überleben nicht");
        bob.SendContent(new BuildMsg(BuildAct.Ball, a, 2, 0, BlockIds.Stone));
        foreach (var part in BuildDataMsg.Split(1, new Cutout(1, 1, 1, [BlockIds.Stone], []).ToBytes())) bob.SendContent(part);
        bob.SendChat("/bau kugel 2 Stein");
        Pump(() => said.Count(t => t.Contains("nur im Kreativmodus")) >= 3, "auch kein Befehl");
        Assert.True(g.Server.BlockForTest(a) == BlockIds.Air && !bob.Build.May && bob.Build.Stamp == 0, "nichts geschah");

        // Anna ist Verwalterin: Sie darf auch im Überleben. Wer dabei eingemauert würde, steht danach oben auf
        Select(g, a, a.Offset(1, 0, 1));
        Do(g, BuildAct.Fill, block: BlockIds.Stone);
        Done(g, "Füllen");

        Pump(() => g.Server.PositionForTest("Anna") is { } p && p.Y >= a.Y + 0.99, "Anna steht auf dem Stein, nicht darin");
        g.A.SendMove(new Vec3d(a.X + 0.5, a.Y + 1, a.Z + 0.5), 0, 0);

        // Bob im Kreativmodus, aber auf Annas Land
        g.A.SendChat("/gm 2 Bob");
        Pump(() => bob.Creative && bob.Build.May, "Bob ist kreativ");
        foreach (string line in new[] { "new", "start", "end", "grow east 4", "grow south 4", "grow up 4", "grow down 1", "add", "save Hof" }) g.A.SendChat("/land claim " + line);
        Pump(() => g.Server.ClaimOwnerForTest(a.Offset(1, 0, 1)) == "Anna", "das Land ist beansprucht");
        bob.SendContent(new BuildMsg(BuildAct.First, a.Offset(-2, 0, 0)));
        bob.SendContent(new BuildMsg(BuildAct.Second, a.Offset(1, 0, 1)));
        bob.SendContent(new BuildMsg(BuildAct.Fill, Block: BlockIds.Dirt));
        Pump(() => bob.Build.Undo == "Füllen" && said.Any(t => t.Contains("gehören jemandem")), "Bob füllt, und erfährt, dass etwas stehen blieb");
        Assert.True(g.Server.BlockForTest(a) == BlockIds.Stone && g.Server.BlockForTest(a.Offset(1, 0, 1)) == BlockIds.Stone, "Annas Land bleibt");
        Assert.True(g.Server.BlockForTest(a.Offset(-1, 0, 0)) == BlockIds.Dirt && g.Server.BlockForTest(a.Offset(-2, 0, 1)) == BlockIds.Dirt, "daneben steht Bobs Erde");
        g.A.SendChat("/gm 1 Bob");
        Pump(() => !bob.Creative && !bob.Build.May, "zurück im Überleben ist es vorbei");
    }

    /// <summary>Eine halbe Million Blöcke: Der Takt läuft dabei weiter, am Ende stimmt alles, auch nach dem Zurücknehmen.</summary>
    [Test]
    public static void ALargeAreaDoesNotStopTheServer()
    {
        using var g = Start();
        var box = BuildBox.At(g.Feet.Offset(-40, 20, -40), 80, 80, 80);
        Select(g, box.Min, box.Max);
        // Wie oft setzt der Rechner von sich aus aus (andere Programme, Speicherbereinigung)? Ein zweiter Faden rechnet im gleichen Takt gleich lang und zählt mit
        int spins = 0, lateSpins = 0;
        using var over = new CancellationTokenSource();
        var control = new Thread(() =>
        {
            while (!over.IsCancellationRequested)
            {
                var spin = System.Diagnostics.Stopwatch.StartNew();
                while (spin.Elapsed.TotalMilliseconds < 9) Thread.SpinWait(50);
                spins++;
                if (spin.Elapsed.TotalMilliseconds > 18) lateSpins++;
                Thread.Sleep(30);
            }
        }) { IsBackground = true };
        control.Start();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Do(g, BuildAct.Fill, block: BlockIds.Stone);
        bool seen = false;
        g.Wait(() => { seen |= g.A.Build.Progress is > 0 and < 100; return g.A.Build.Progress < 0 && g.A.Build.Undo == "Füllen"; }, "gefüllt", 120_000);
        double fill = clock.Elapsed.TotalSeconds;
        Assert.True(g.Server.BlocksForTest(box).All(id => id == BlockIds.Stone), "überall Stein");
        clock.Restart();
        Do(g, BuildAct.Undo);
        g.Wait(() => g.A.Build.Progress < 0 && g.A.Build.Undo == "", "zurück", 120_000);
        double back = clock.Elapsed.TotalSeconds;
        Assert.True(g.Server.BlocksForTest(box).All(id => id == BlockIds.Air), "wieder Luft");
        over.Cancel();
        control.Join();
        var ticks = g.Server.BuildTicksForTest;
        double late = (double)ticks.Late / ticks.All, hiccups = (double)lateSpins / spins;
        Console.WriteLine($"512.000 Blöcke: füllen {fill:0.0} s, zurück {back:0.0} s, Takte {ticks.All}, davon zu lang {ticks.Late}; zum Vergleich {lateSpins} von {spins}");
        Assert.True(seen, "der Fortschritt war zu sehen");
        Assert.True(ticks.All > 100 && late < 0.05 + hiccups, $"kein Takt wird lang, von Aussetzern des Rechners abgesehen ({ticks.Late} von {ticks.All}, zum Vergleich {lateSpins} von {spins})");
        Assert.True(fill < 60 && back < 60, $"in erträglicher Zeit ({fill:0} s, {back:0} s)");
    }

    [Test]
    public static void CancelledWorkCanBeTakenBack()
    {
        using var g = Start();
        var box = BuildBox.At(g.Feet.Offset(-32, 20, -32), 64, 64, 64);
        Select(g, box.Min, box.Max);
        Do(g, BuildAct.Fill, block: BlockIds.Stone);
        g.Wait(() => g.A.Build.Progress >= 1, "läuft");
        Do(g, BuildAct.Walls, block: BlockIds.Dirt);
        g.Wait(() => Said(g, "Es läuft noch"), "ein zweiter Auftrag wartet nicht heimlich");
        Do(g, BuildAct.Cancel);
        g.Wait(() => g.A.Build.Progress < 0, "beendet", 60_000);
        if (g.A.Build.Undo.Length == 0) return; // ehe der erste Block stand
        Do(g, BuildAct.Undo);
        g.Wait(() => g.A.Build.Progress < 0 && g.A.Build.Undo == "", "zurück", 60_000);
        Assert.True(g.Server.BlocksForTest(box).All(id => id == BlockIds.Air), "nichts bleibt übrig");
    }

    [Test]
    public static void WaterAndThingsOutsideFollow()
    {
        using var g = Start();
        // Ein Becken, voll gefüllt mit Wasser; nimmt man eine Wand weg, läuft es aus
        var box = BuildBox.At(g.Feet.Offset(-4, 0, -4), 5, 2, 5);
        Select(g, box.Min, box.Max);
        Do(g, BuildAct.Walls, block: BlockIds.Stone);
        Done(g, "Wände");
        Select(g, box.Min.Offset(1, 0, 1), box.Max.Offset(-1, 0, -1));
        Do(g, BuildAct.Fill, block: BlockIds.Water);
        Done(g, "Füllen");
        var outside = box.Max.Offset(1, -1, -2);
        g.Idle(1500);
        Assert.Equal(BlockIds.Air, g.Server.BlockForTest(outside), "das Becken hält dicht");
        Select(g, box.Max.Offset(0, -1, -2), box.Max.Offset(0, 0, -2));
        Do(g, BuildAct.Empty);
        Done(g, "Leeren");
        g.Wait(() => BlockRegistry.IsLiquid(g.Server.BlockForTest(outside)), "durch die Lücke läuft es hinaus");

        // Eine Fackel an einer Wand, die verschwindet: Sie geht mit, und mit dem Schritt zurück kommt sie wieder
        var wall = g.Feet.Offset(4, 1, 4);
        ushort torch = BlockRegistry.All.First(d => d.Key.StartsWith("torch_wall", StringComparison.Ordinal) || d.Id == BlockIds.Torch).Id;
        g.Server.SetBlocks((wall.Offset(0, -1, 0), BlockIds.Stone), (wall, BlockIds.Torch));
        g.Wait(() => g.Block(wall) == BlockIds.Torch, "die Fackel steht auf dem Stein");
        Select(g, wall.Offset(0, -1, 0), wall.Offset(0, -1, 0));
        Do(g, BuildAct.Empty);
        g.Wait(() => g.Server.BlockForTest(wall) == BlockIds.Air && g.A.Build.Progress < 0, $"ohne Halt geht sie mit ({torch})");
        Do(g, BuildAct.Undo);
        g.Wait(() => g.Server.BlockForTest(wall) == BlockIds.Torch && g.Block(wall) == BlockIds.Torch, "und kommt mit zurück");
        Assert.Equal(0, g.A.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == BlockIds.Torch), "keine zweite am Boden");
    }

    [Test]
    public static void TemplatesGoThroughTheFolder()
    {
        string dir = Path.Combine(MechanicsTests.TempDir(), "templates");
        try
        {
            using var g = Start();
            var store = new TemplateStore(dir);
            var desk = new TemplateDesk(g.A, store);
            string? last = null;
            void Until(Func<bool> then, string what) => g.Wait(() => { last = desk.Poll() ?? last; return then(); }, what);
            Assert.Equal("Die Zwischenablage ist leer. Kopiere erst etwas.", desk.Do(TemplateAct.Save, "Turm"), "nichts zu speichern");
            var at = g.Feet.Offset(-4, 0, -4);
            g.Server.SetBlocks((at, BlockIds.Chest), (at.Offset(1, 0, 0), BlockIds.Stone));
            g.Server.PutInContainerForTest(at, 0, S(ItemIds.Flint, 5));
            Select(g, at, at.Offset(1, 0, 0));
            Do(g, BuildAct.Copy);
            g.Wait(() => g.A.Build.Stamp > 0, "kopiert");
            last = desk.Do(TemplateAct.Save, "Turm 1"); // vielleicht noch unterwegs: dann wartet es
            Until(() => last is not null && !desk.Busy, "gespeichert");
            Assert.Equal("Vorlage „Turm 1“ gespeichert.", last, "Meldung");
            Assert.True(store.List() is [{ Name: "Turm 1", Size: (2, 1, 1) }], "in der Liste mit Größe");

            // Eine andere Welt
            using var h = Start();
            var there = new TemplateDesk(h.A, store);
            Assert.True(there.Do(TemplateAct.Load, "Turm 1") is null, "lädt");
            string? came = null;
            h.Wait(() => { came = there.Poll() ?? came; return h.A.Clip is { SizeX: 2 } && came == "Vorlage „Turm 1“ geladen."; }, "in der Zwischenablage der anderen Welt");
            h.A.SendContent(new BuildMsg(BuildAct.Paste, h.Feet.Offset(2, 0, 2), 1));
            h.Wait(() => h.A.Build.Undo == "Einfügen", "eingefügt");
            Assert.Equal(S(ItemIds.Flint, 5), h.Server.ContainerSlotsForTest(h.Feet.Offset(2, 0, 2))[0], "samt Inhalt");

            // Kaputtes und Fremdes
            File.WriteAllText(Path.Combine(dir, "Unsinn.scbau"), "kein Haus");
            var bytes = File.ReadAllBytes(Path.Combine(dir, "Turm 1.scbau"));
            bytes[bytes.Length / 2] ^= 0x55;
            File.WriteAllBytes(Path.Combine(dir, "Kaputt.scbau"), bytes);
            Assert.True(store.List().Count == 3 && store.List().Single(t => t.Name == "Unsinn").Size is null, "die Liste zeigt auch, was nicht geht");
            foreach (string bad in new[] { "Unsinn", "Kaputt", "Gibt es nicht", "../Turm" })
            {
                string? told = there.Do(TemplateAct.Load, bad);
                h.Wait(() => (told ??= there.Poll()) is not null, bad + " wird abgewiesen");
                Assert.True(!told!.Contains("geladen") && !there.Busy && h.A.Clip is { SizeX: 2 }, $"{bad}: {told}, die Zwischenablage bleibt");
            }
            // auch am Spiel vorbei nimmt der Server nichts Kaputtes
            int stamp = h.A.Build.Stamp;
            h.A.UploadTemplate(bytes);
            h.Wait(() => Said(h, "beschädigt"), "der Server prüft selbst");
            Assert.Equal(stamp, h.A.Build.Stamp, "und behält die alte");
            Assert.Equal("Vorlage „Turm 1“ gelöscht.", there.Do(TemplateAct.Delete, "Turm 1"), "gelöscht");
            Assert.True(!store.Has("Turm 1") && store.Has("Kaputt"), "nur diese");
        }
        finally { MechanicsTests.Cleanup(Path.GetDirectoryName(dir)!); }
    }

    [Test]
    public static void CommandsDoTheSame()
    {
        using var g = Start();
        var a = g.Feet.Offset(-2, 0, -2);
        Select(g, a, a.Offset(1, 1, 1));
        g.A.SendChat("/bau füllen Stein");
        Done(g, "Füllen");
        Assert.Equal(BlockIds.Stone, g.Server.BlockForTest(a), "gefüllt");
        g.A.SendChat("/we replace stone with dirt");
        Done(g, "Ersetzen");
        Assert.Equal(BlockIds.Dirt, g.Server.BlockForTest(a), "auch auf Englisch wie in Vintage Story");
        g.A.SendChat("/bau zurück");
        Done(g, "Füllen");
        g.A.SendChat("/bau auswahl 2 oben");
        g.Wait(() => g.A.Build.Box is { SizeY: 4 }, "Auswahl höher");
        g.A.SendChat("/bau kopieren");
        g.Wait(() => g.A.Clip is { SizeY: 4 }, "kopiert");
        g.A.SendChat("/bau speichern Haus 7");
        g.Wait(() => g.Events.OfType<ClientEvent.ContentNews>().Any(n => n.Msg is TemplateMsg { Act: TemplateAct.Save, Name: "Haus 7" }), "das Spiel bekommt den Auftrag, die Datei liegt ja bei ihm");
        g.A.SendChat("/bau füllen Quatschblock");
        g.Wait(() => Said(g, "Quatschblock"), "unbekannter Block");
        g.A.SendChat("/bau");
        g.Wait(() => Said(g, "/bau kopieren"), "die Übersicht");
    }

    [Test]
    public static void TheSaveKnowsWhatWasBuilt()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new BagServerTests.Game(dir))
            {
                at = g.Feet.Offset(-4, 0, -4);
                Select(g, at, at.Offset(2, 2, 2));
                Do(g, BuildAct.Fill, block: BlockIds.Stone);
                Done(g, "Füllen");
            }
            using var again = new BagServerTests.Game(dir);
            again.Wait(() => again.Block(at.Offset(1, 1, 1)) == BlockIds.Stone, "nach dem Laden steht es noch");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
