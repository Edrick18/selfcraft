using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Blöcke drehen und spiegeln (Content/Modes/BuildTools/Turning.cs), und die Form einer Vorlage im Ganzen.</summary>
public static class TurningTests
{
    private static string N(ushort id) => $"{BlockRegistry.Get(id).Key} ({id})";

    /// <summary>Alle Blöcke, auf drei Kernen: Von jedem wird ein Netz gebaut.</summary>
    private static List<string> EveryBlock(Action<BlockDef, List<string>> check)
    {
        var wrong = new List<string>();
        Parallel.ForEach(BlockRegistry.All, new ParallelOptions { MaxDegreeOfParallelism = 3 }, d =>
        {
            var mine = new List<string>();
            check(d, mine);
            if (mine.Count > 0) lock (wrong) wrong.AddRange(mine);
        });
        return wrong;
    }

    [Test]
    public static void FourTurnsAndTwoMirrorsLeadBack()
    {
        var wrong = EveryBlock((d, wrong) =>
        {
            ushort four = Turning.Turn(Turning.Turn(Turning.Turn(Turning.Turn(d.Id))));
            if (four != d.Id) wrong.Add($"{N(d.Id)} gedreht: {four}");
            ushort turned = Turning.Turn(d.Id), mirror = Turning.Mirror(d.Id);
            if (!BlockRegistry.Exists(turned) || !BlockRegistry.Exists(mirror)) wrong.Add($"{N(d.Id)}: gibt es nicht");
            else if (BuildRules.ItemOf(turned) != BuildRules.ItemOf(d.Id) || BuildRules.ItemOf(mirror) != BuildRules.ItemOf(d.Id)) wrong.Add($"{N(d.Id)}: wird {N(turned)} oder {N(mirror)} ({BuildRules.ItemOf(d.Id)}, {BuildRules.ItemOf(turned)}, {BuildRules.ItemOf(mirror)})");
            if (Turning.Mirror(mirror) != d.Id && Turning.Fit(d.Id, true) >= 0.99f) wrong.Add($"{N(d.Id)} gespiegelt: {N(mirror)}, zurück {N(Turning.Mirror(mirror))}");
        });
        Assert.True(wrong.Count == 0, $"{wrong.Count}: {string.Join("; ", wrong.Take(25))}");
    }

    /// <summary>Gedreht steht das Modell des neuen Blocks genau da, wo das gedrehte Modell des alten stünde.</summary>
    [Test]
    public static void TurnedBlocksLookTurned()
    {
        var wrong = EveryBlock((d, wrong) =>
        {
            ushort to = Turning.Turn(d.Id);
            float fit = Turning.Fit(d.Id);
            // Wer stehen bleibt, darf kein Geschwister haben, das so aussieht, wie er gedreht aussähe
            if (to == d.Id && fit < 0.9f)
                for (int i = Math.Max(1, d.Id - 16); i < Math.Min(ushort.MaxValue, d.Id + 16); i++)
                    if (i != d.Id && BlockRegistry.Exists((ushort)i) && BlockRegistry.Get((ushort)i) is var o && o.Name == d.Name && o.Render == d.Render && Turning.Fit(d.Id, (ushort)i) is var better && better >= 0.9f)
                    {
                        wrong.Add($"{N(d.Id)} bleibt stehen ({fit:0.00}), wäre aber {N((ushort)i)}: {better:0.00}");
                        break;
                    }
            if (to == d.Id || fit >= 0.94f) return;
            if (Turning.Turn(to) == d.Id && Exact(d.Id)) return; // kennt nur längs und quer (Banner auf dem Ständer), und quer stimmt
            var others = new[] { d.Id, Turning.Turn(to), Turning.Turn(Turning.Turn(to)) }.Select(o => (Id: o, Fit: Turning.Fit(d.Id, o))).MaxBy(o => o.Fit);
            // Bei Maschinen sind manche Flächen je Richtung eigens gezeichnet: Dann genügt es, dass keine andere Richtung besser passt
            if (fit < 0.4f && !Exact(d.Id) || others.Fit > fit + 0.01f) wrong.Add($"{N(d.Id)} wird {to}: {fit:0.00}, {others.Id}: {others.Fit:0.00}");
        });
        Assert.True(wrong.Count == 0, $"{wrong.Count}: {string.Join("; ", wrong.Take(25))}");
    }

    /// <summary>Gibt es auf dem Weg einmal herum einen Schritt, der genau passt? Was nur längs und quer kennt, sieht nach einer halben Drehung anders aus.</summary>
    private static bool Exact(ushort id)
    {
        ushort now = id;
        for (int i = 0; i < 4; i++, now = Turning.Turn(now))
            if (Turning.Turn(now) != now && Turning.Fit(now) >= 0.9f) return true;
        return false;
    }

    /// <summary>Was mehrere Felder belegt, bleibt nach dem Drehen ein Stück: Die Teile finden sich an den gedrehten Stellen wieder.</summary>
    [Test]
    public static void SeveralBlocksStayOneThing()
    {
        foreach (var d in BlockRegistry.All.Where(d => Doors.IsDoor(d.Id) && !Doors.IsUpper(d.Id)))
        {
            ushort upper = (ushort)(d.Id + 8);
            Assert.Equal(Turning.Turn(d.Id) + 8, Turning.Turn(upper), $"{N(d.Id)}: beide Hälften drehen gleich");
            Assert.Equal(Turning.Mirror(d.Id) + 8, Turning.Mirror(upper), $"{N(d.Id)}: und spiegeln gleich");
            Assert.True(Doors.IsOpen(Turning.Turn(d.Id)) == Doors.IsOpen(d.Id), $"{N(d.Id)}: bleibt offen oder zu");
        }
        foreach (var bed in BlockRegistry.All.Where(d => Sleeping.Is(d.Id)))
        {
            if (Sleeping.Partner(default, bed.Id) is not { Pos: var at }) continue;
            Assert.Equal((-at.Z, at.X), (Sleeping.Partner(default, Turning.Turn(bed.Id))!.Value.Pos is var t ? (t.X, t.Z) : default), $"{N(bed.Id)}: die andere Hälfte liegt nach der Drehung um ein Viertel weiter");
            Assert.Equal((-at.X, at.Z), (Sleeping.Partner(default, Turning.Mirror(bed.Id))!.Value.Pos is var m ? (m.X, m.Z) : default), $"{N(bed.Id)}: gespiegelt auf der anderen Seite");
        }
    }

    private static SavedContainer ChestWith(int slot, ushort item, int count)
    {
        var box = SavedContainer.From(new BlockContainer(default, ContainerKind.Chest));
        while (box.Slots.Count <= slot) box.Slots.Add(new());
        box.Slots[slot] = new() { Id = item, Count = count };
        return box;
    }

    private static Cutout Sample()
    {
        ushort stairs = BlockRegistry.All.First(d => Shapes.IsStair(d.Id)).Id;
        var blocks = new ushort[3 * 2 * 4];
        blocks[0] = BlockIds.Stone;
        blocks[2] = stairs;
        blocks[1 * 12 + 3 * 3 + 1] = BlockIds.Chest;
        return new Cutout(3, 2, 4, blocks, new() { [1 * 12 + 3 * 3 + 1] = new CellMore { Box = ChestWith(3, ItemIds.Flint, 7) } });
    }

    [Test]
    public static void ACutoutTurnsAsAWhole()
    {
        var c = Sample();
        var t = c.Turned(1);
        Assert.True(t.SizeX == 4 && t.SizeY == 2 && t.SizeZ == 3, "Länge und Breite getauscht");
        Assert.Equal(BlockIds.Stone, t.At(3, 0, 0), "die Nordwestecke liegt nach einer Vierteldrehung im Nordosten");
        Assert.Equal(Turning.Turn(c.At(2, 0, 0)), t.At(3, 0, 2), "die Treppe auch, und gedreht");
        var back = t.Turned(3);
        for (int y = 0; y < 2; y++) for (int z = 0; z < 4; z++) for (int x = 0; x < 3; x++) Assert.Equal(c.At(x, y, z), back.At(x, y, z), $"{x} {y} {z}");
        var m = c.Mirrored(false);
        Assert.Equal(BlockIds.Stone, m.At(2, 0, 0), "gespiegelt Ost und West");
        Assert.Equal(BlockIds.Stone, c.Mirrored(true).At(0, 0, 3), "gespiegelt Nord und Süd");
        Assert.Equal(c.Filled, m.Filled, "gleich viel");
    }

    [Test]
    public static void ACutoutSurvivesItsFile()
    {
        var c = Sample();
        var bytes = c.ToBytes();
        var back = Cutout.FromBytes(bytes);
        for (int y = 0; y < 2; y++) for (int z = 0; z < 4; z++) for (int x = 0; x < 3; x++) Assert.Equal(c.At(x, y, z), back.At(x, y, z), $"{x} {y} {z}");
        Assert.Equal(new ItemStack(ItemIds.Flint, 7), back.MoreAt(1, 1, 3)!.Box!.ToContainer()!.Slots[3], "der Feuerstein in der Truhe");
        Assert.Equal((3, 2, 4), Cutout.SizeOf(bytes) ?? default, "Größe aus dem Kopf");

        // Jeder einzelne verdrehte oder abgeschnittene Inhalt fällt auf, und zwar mit einem Satz für den Spieler
        var random = new Random(5);
        for (int i = 0; i < 400; i++)
        {
            var bad = (byte[])bytes.Clone();
            if (i % 4 == 0) bad = bad[..random.Next(bad.Length)];
            else bad[random.Next(bad.Length)] ^= (byte)random.Next(1, 256);
            Cutout? read = null;
            try { read = Cutout.FromBytes(bad); }
            catch (InvalidDataException e) { Assert.True(e.Message.Length > 10, "mit Begründung"); }
            // Ein paar Bits hinter dem Ende des gepackten Teils bedeuten nichts: Dann muss aber alles stimmen
            Assert.True(read is null || read.ToBytes().SequenceEqual(bytes), $"kaputte Datei {i} wurde gelesen");
        }
    }

    [Test]
    public static void UnknownAndImpossibleThingsAreTurnedAway()
    {
        ushort nothing = (ushort)Enumerable.Range(1, ushort.MaxValue - 1).First(i => !BlockRegistry.Exists((ushort)i));
        void Refused(Cutout c, string what)
        {
            try { Cutout.FromBytes(c.ToBytes()); }
            catch (InvalidDataException) { return; }
            Assert.True(false, $"{what} wurde angenommen");
        }
        Refused(new Cutout(1, 1, 1, [nothing], []), "eine unbekannte Blockkennung");
        ushort noItem = (ushort)Enumerable.Range(1, ushort.MaxValue - 1).First(i => !ItemRegistry.Exists((ushort)i));
        Refused(new Cutout(1, 1, 1, [BlockIds.Chest], new() { [0] = new CellMore { Box = ChestWith(0, noItem, 1) } }), "ein unbekannter Gegenstand");
        Refused(new Cutout(1, 1, 1, [BlockIds.Chest], new() { [0] = new CellMore { Box = ChestWith(5000, ItemIds.Flint, 1) } }), "eine Truhe mit 5000 Feldern");
        Refused(new Cutout(1, 1, 1, [BlockIds.Stone], new() { [0] = new CellMore { Shape = Chiseled.Full() } }), "eine Form an einem vollen Block");

        var odd = Cutout.FromBytes(new Cutout(1, 1, 1, [BlockIds.Stone], new() { [0] = new CellMore { Box = ChestWith(0, ItemIds.Flint, 3) } }).ToBytes());
        Assert.True(odd.MoreAt(0, 0, 0)?.Box is null, "ein Stein hat keinen Inhalt");
        var much = Cutout.FromBytes(new Cutout(1, 1, 1, [BlockIds.Chest], new() { [0] = new CellMore { Box = ChestWith(0, ItemIds.Flint, 99999) } }).ToBytes());
        Assert.Equal(ItemRegistry.MaxStack(ItemIds.Flint), much.MoreAt(0, 0, 0)!.Box!.Slots[0].Count, "höchstens ein voller Stapel");
    }

    [Test]
    public static void OnlyWholeBlocksFill()
    {
        foreach (ushort id in new[] { BlockIds.Air, BlockIds.Stone, BlockIds.Planks, BlockIds.Water, BlockIds.Chest }) Assert.True(BuildRules.Fills(id), N(id));
        foreach (ushort id in new[] { BlockIds.Bedrock, BlockRegistry.All.First(d => Doors.IsDoor(d.Id)).Id, BlockRegistry.All.First(d => Sleeping.Is(d.Id)).Id })
            Assert.True(!BuildRules.Fills(id), $"{N(id)} füllt nichts");
        ushort stairs = BlockRegistry.All.First(d => Shapes.IsStair(d.Id)).Id;
        Assert.Equal(BlockIds.Stone, BuildRules.Swap(stairs, BlockIds.Stone), "Treppe durch Stein");
        Assert.True(BuildRules.CleanName(" Turm 2 ") == "Turm 2" && BuildRules.CleanName("../weg") is null && BuildRules.CleanName("con") is null && BuildRules.CleanName("") is null, "Namen");
    }
}
