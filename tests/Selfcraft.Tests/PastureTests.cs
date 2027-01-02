using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Ids = Selfcraft.Core.Content.Animals.PastureIds;
using Rules = Selfcraft.Core.Content.Animals.PastureRules;

namespace Selfcraft.Tests;

/// <summary>Draht- und Weidezäune (Content/Animals/Pasture): Gegenstände, Formen, Spannung, Geschosse, Tiere am Draht, Menschen, Landrechte und Spielstand.</summary>
public static class PastureTests
{
    private static ushort Fence(WireKind wire, bool steel = false) => Ids.Fence(wire, steel);

    // ---------------- Gegenstände und Formen ----------------

    [Test]
    public static void EverythingIsMadeNamedAndExplained()
    {
        ushort[] all = [Ids.Wire, Ids.MeshRoll, Ids.BarbedWire, Ids.Tape, Ids.Knob, Ids.Sign, .. Ids.FenceItems, .. Ids.GateItems, Ids.Energizer, Ids.SolarEnergizer];
        Assert.Equal(all.Length, all.Select(i => ItemRegistry.Get(i).Name).Distinct().Count(), "jedes heißt anders");
        foreach (ushort id in all)
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(id == Ids.Wire ? Mechanics.Recipes.Any(r => r.Output == id) : ItemCatalog.RecipesFor(id).Count() == 1, $"{name}: genau ein Weg dahin");
            Assert.True(Lexicon.Pages.Any(p => p.Category == Lexicon.Farm && p.About.Contains(id)), $"{name}: steht im Lexikon");
        }
        Recipes.CheckDistinct();
        // Günstig für lange Strecken: Ein Barren reicht für mehr als ein Dutzend Blöcke Zaun
        var wired = ItemCatalog.RecipesFor(Fence(WireKind.Plain)).Single();
        Assert.True(wired.Output.Count * AnimalPack.WirePerIngot / 4 >= 16, "ein Barren gibt viele Blöcke Zaun");
        var drops = BlockDrops.Roll(Ids.WithSign(Fence(WireKind.Strand, true), true), null, new Random(1)).ToList();
        Assert.True(drops.Any(d => d.Id == Ids.Sign) && drops.Any(d => d.Id == Fence(WireKind.Strand, true)), "der Zaun mit Schild gibt beides her");
        foreach (bool steel in new[] { false, true })
            Assert.True(Ids.WithSign(Ids.WithSign(Fence(WireKind.Strand, steel), true), false) == Fence(WireKind.Strand, steel), "Schild an und ab");
    }

    /// <summary>Am Hang läuft der Draht schräg, und beide Enden sehen dieselbe Steigung. Jedes dritte Feld hat einen Pfosten, Ecken und Enden haben eine Strebe.</summary>
    [Test]
    public static void WireFollowsTheSlopeAndPostsStandApart()
    {
        var w = new LampWorld();
        ushort id = Fence(WireKind.Plain);
        for (int x = 0; x <= 9; x++) w.Set(x, 0, 0, id);
        w.Set(9, 0, 1, id);
        int At(int x, int y, int z) => Fences.LookAt(id, x, y, z) | PastureShapes.Mask(id, (dx, dy, dz) => w.GetBlock(x + dx, y + dy, z + dz)) | PastureShapes.PhaseAt(id, x, z);
        Assert.Equal(2, Enumerable.Range(1, 8).Count(x => PastureShapes.HasPost(At(x, 0, 0))), "zwischen den Enden steht an jeder dritten Stelle ein Pfosten");
        Assert.True(PastureShapes.HasPost(At(0, 0, 0)) && PastureShapes.Pulls(At(0, 0, 0)) && PastureShapes.HasPost(At(9, 0, 0)) && PastureShapes.Pulls(At(9, 0, 0)) && !PastureShapes.Pulls(At(3, 0, 0)), "Enden und Ecken");
        // eine Treppe im Gelände
        var hill = new LampWorld();
        for (int x = 0; x <= 3; x++) { hill.Set(x, x, 0, id); hill.Set(x, x - 1, 0, BlockIds.Stone); }
        ushort Near(int x, int dx, int dy, int dz) => hill.GetBlock(x + dx, x + dy, dz);
        for (int x = 0; x < 3; x++)
            Assert.True(PastureShapes.Slope((a, b, c) => Near(x, a, b, c), 1, 0) == 1 && PastureShapes.Slope((a, b, c) => Near(x + 1, a, b, c), -1, 0) == -1, $"Stufe {x}: hinauf und hinab");
        Assert.True(PastureShapes.Slope((a, b, c) => Near(3, a, b, c), 1, 0) == 0, "oben ist Schluss");
        hill.Set(1, 2, 0, BlockIds.Stone);
        Assert.Equal(0, PastureShapes.Slope((a, b, c) => Near(1, a, b, c), 1, 0), "durch einen Block läuft kein Draht");
    }

    /// <summary>Nichts flimmert, auch nicht am Hang, mit Zuleitung oder ohne Pfosten.</summary>
    [Test]
    public static void NoShapeFlickers()
    {
        var found = new List<string>();
        void Look(ushort id, int mask)
        {
            var boxes = Models.Connected(id, mask);
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            Assert.True(m.VertexCount > 0, $"{id}/{mask}: hat eine Form");
            foreach (string hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")])) found.Add($"{BlockRegistry.Get(id).Key} {Convert.ToString(mask, 2)}: {hit}");
        }
        foreach (ushort id in Enumerable.Range(Ids.Fences, Ids.SignedEnd - Ids.Fences).Select(i => (ushort)i))
        {
            int leads = Ids.HasStrand(id) ? 16 : 1;
            for (int arms = 0; arms < 81; arms++) // je Seite: nichts, eben, hinauf
                for (int phase = 0; phase < 2; phase++)
                {
                    int mask = phase << PastureShapes.PhaseX | phase << PastureShapes.PhaseZ, n = arms;
                    for (int k = 0; k < 4; k++, n /= 3)
                        mask |= (n % 3) switch { 1 => 1 << PastureShapes.Sides[k].Dir, 2 => 1 << (k % 2 == 0 ? PastureShapes.Up : PastureShapes.Down) + k, _ => 0 };
                    Look(id, mask);
                    for (int lead = 1; lead < leads && phase == 0; lead *= 2) Look(id, mask | lead << PastureShapes.Lead);
                }
        }
        for (ushort id = Ids.Energizer; id < Ids.DevicesEnd; id++)
            foreach (int mask in new[] { 0, 1, 2, 16, 32, 51 }) Look(id, mask);
        Assert.True(found.Count == 0, $"{found.Count} Paare: {string.Join("; ", found.Take(6))}");
    }

    /// <summary>Über die Litze springt ein Spieler, über die anderen Drähte nicht; zu Fuß hält ihn jeder auf.</summary>
    [Test]
    public static void OnlyTheStrandCanBeJumped()
    {
        foreach (ushort id in Ids.FenceItems)
            foreach (bool jump in new[] { false, true })
            {
                var w = new LampWorld();
                for (int x = -6; x <= 6; x++)
                for (int z = -8; z <= 8; z++) w.Set(x, -1, z, BlockIds.Stone);
                for (int x = -6; x <= 6; x++) w.Set(x, 0, 0, id);
                var body = new PlayerBody { Position = new Vec3d(1, 0, 3) };
                for (int i = 0; i < 180; i++) body.Step(w, new MoveInput(1, 0, jump, jump, false), 1.0 / 60);
                Assert.Equal(jump && Ids.HasStrand(id), body.Position.Z < 0, $"{ItemRegistry.Get(id).Name}, {(jump ? "im Sprung" : "zu Fuß")}: {body.Position.Z:0.00}");
            }
    }

    private sealed class LampWorld : IBlockAccess
    {
        private readonly Dictionary<BlockPos, ushort> _map = [];
        public ushort GetBlock(int x, int y, int z) => _map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public void Set(int x, int y, int z, ushort id) => _map[new BlockPos(x, y, z)] = id;
    }

    [Test]
    public static void VoltsFallWithLengthGrowthAndRain()
    {
        Assert.True(Rules.KiloVolts(0, 0, false) == Rules.FullVolts && System.Math.Abs(Rules.KiloVolts(Rules.HalfLength, 0, true) - Rules.FullVolts / 2) < 1e-9, "am Gerät voll, auf halber Länge halb");
        Assert.True(Rules.KiloVolts(Rules.MostFields, 0, false) > Rules.HoldVolts, "sauber hält auch der längste Zaun");
        Assert.True(Rules.KiloVolts(100, 30, true) < Rules.KiloVolts(100, 30, false) && Rules.KiloVolts(100, 30, false) < Rules.KiloVolts(100, 0, false), "Bewuchs zehrt, bei Regen mehr");
        Assert.True(Rules.KiloVolts(100, 100, true) < Rules.HoldVolts && Rules.KiloVolts(100, 100, false) > Rules.HoldVolts, "ganz zugewachsen fällt er im Regen aus");
        Assert.True(Rules.Touches(BlockIds.TallGrass) && !Rules.Touches(BlockIds.Air) && !Rules.Touches(BlockIds.Stone) && !Rules.Touches(Fence(WireKind.Strand)), "hohes Gras zählt, der Zaun selbst nicht");
        Assert.True(Rules.Remembers(1, 0) == 1 && Rules.Remembers(1, Rules.LessonDays / 2) is > 0.4 and < 0.6 && Rules.Remembers(1, Rules.LessonDays * 2) == 0, "was es lernt, verblasst");
    }

    /// <summary>Die Anzeige setzt sich aus Sätzen zusammen; auch auf Englisch bleibt kein deutsches Wort stehen.</summary>
    [Test]
    public static void TheGaugeSpeaksBothLanguages()
    {
        string store = " Akku 40 %.", weak = Rules.Report(2.1, 300, 40, true, store);
        Assert.Equal("2,1 kV. Länge der Litze: 300, davon zugewachsen: 40. Zu schwach, um Tiere zu halten. Der Regen verdoppelt den Verlust. Akku 40 %.", weak.Replace("2.1", "2,1"), "deutsch");
        try
        {
            Core.Language.Lang.Use(Core.Language.GameLanguage.English);
            foreach (string text in new[] { weak, Rules.Report(8, 0, 0, false, store), Rules.Report(7.5, 30, 0, false) })
            {
                string said = Core.Language.Lang.Say(text);
                Assert.True(!new[] { "Litze", "Akku", "Schwach", "schwach", "Regen", "Länge" }.Any(said.Contains), said);
            }
        }
        finally { Core.Language.Lang.Use(Core.Language.GameLanguage.German); }
    }

    [Test]
    public static void TheDeviceTicksAndCracks()
    {
        foreach (var s in new[] { Sound.FenceTick, Sound.FenceShock })
        {
            var clip = Synth.Render(s, 0);
            Assert.True(clip.Length > 1000 && clip.Any(v => System.Math.Abs(v) > 0.02f) && clip.All(float.IsFinite), $"{s}: klingt");
            Assert.True(SoundCaptions.Of(s) is { Length: > 0 }, $"{s}: Untertitel");
        }
    }

    // ---------------- Geschosse ----------------

    [Test]
    public static void ShotsPassWiresButNotMesh()
    {
        foreach (bool steel in new[] { false, true })
        {
            foreach (var wire in new[] { WireKind.Plain, WireKind.Barbed, WireKind.Strand }) Assert.True(!Rules.StopsShots(Fence(wire, steel)) && !Rules.StopsShots(Ids.Gate(wire, steel)), $"{wire}: hindurch");
            Assert.True(Rules.StopsShots(Fence(WireKind.Mesh, steel)) && Rules.StopsShots(Ids.Gate(WireKind.Mesh, steel)), "die Maschen fangen sie");
        }
        Assert.True(Rules.StopsShots(BlockIds.BoardFence) && Rules.StopsShots(BlockIds.Stone) && !Rules.StopsShots(BlockIds.Air), "alles andere wie bisher");
        HuntTests.Run(f =>
        {
            f.Give(0, ItemIds.SimpleBow);
            f.Give(1, ItemIds.FlintArrow, 10);
            f.A.SelectSlot(0);
            f.Wall(8, BlockIds.Stone);
            foreach (var (wire, far) in new[] { (Fence(WireKind.Plain), true), (Fence(WireKind.Mesh), false), (Fence(WireKind.Barbed), true) })
            {
                f.Wall(4, wire);
                var before = f.Shots().Select(e => e.Id).ToHashSet();
                f.Shoot(HuntTests.East, 0.03);
                f.Wait(1.5);
                double x = f.Shots().Where(e => !before.Contains(e.Id)).Select(e => e.Position.X).DefaultIfEmpty(0).Max() - f.Feet.X;
                Assert.True(far ? x is > 6 and < 8.3 : x is > 2 and < 4.9, $"{ItemRegistry.Get(wire).Name}: der Pfeil steckt bei {x:0.0}");
            }
        });
    }

    // ---------------- Strom ----------------

    /// <summary>Ein Ring aus Zaun um die Mitte, halbe Breite <paramref name="r"/>; Gerät und voller Akku stehen innen an der Nordseite.</summary>
    private static BlockPos Ring(BeastTests.Field f, int r, ushort fence, bool power = false, double charge = 1)
    {
        for (int d = -r; d <= r; d++)
            foreach (var (x, z) in new[] { (d, -r), (d, r), (-r, d), (r, d) }) Set(f, x, 0, z, fence);
        var device = f.Feet.Offset(0, 0, -r + 1);
        if (!power) return device;
        Set(f, 0, 0, -r + 1, Ids.Energizer);
        Set(f, 1, 0, -r + 1, BlockIds.Battery);
        f.Server.SetBatteryForTest(device.Offset(1, 0, 0), charge);
        f.Run(3);
        return device;
    }

    private static void Set(BeastTests.Field f, int x, int y, int z, ushort id) => f.Server.FillForTest(f.Feet.Offset(x, y, z), f.Feet.Offset(x, y, z), id);

    [Test]
    public static void TheLineCarriesWhatHangsTogether() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-20, -20));
        ushort strand = Fence(WireKind.Strand);
        var device = Ring(f, 4, strand, power: true);
        var line = f.Server.PastureForTest(device)!.Value;
        Assert.True(line.Fields == 32 && line.Grown == 0 && !line.Wet && System.Math.Abs(line.Volts - Rules.KiloVolts(32, 0, false)) < 1e-6, $"der ganze Ring ({line})");
        Assert.True(Modern.IsOn(f.Server.BlockForTest(device)), "das Gerät tickt");
        // zwei offene Torgriffe schneiden ein Stück ab, zu ist alles wieder da
        ushort handle = Ids.Gate(WireKind.Strand, false);
        foreach (int x in new[] { -2, 2 }) Set(f, x, 0, 4, Gates.FenceGate(0, false, item: handle));
        Assert.Equal(32, f.Server.PastureForTest(device)!.Value.Fields, "eingehängt leitet der Griff");
        foreach (int x in new[] { -2, 2 }) Set(f, x, 0, 4, Gates.FenceGate(0, true, item: handle));
        Assert.Equal(27, f.Server.PastureForTest(device)!.Value.Fields, "ausgehängt fehlen die Griffe und die drei Felder dazwischen");
        foreach (int x in new[] { -2, 2 }) Set(f, x, 0, 4, strand);
        // Hang: eine Stufe hinauf gehört dazu
        Set(f, 5, 0, 0, BlockIds.Stone);
        Set(f, 5, 1, 0, strand);
        Assert.Equal(33, f.Server.PastureForTest(device)!.Value.Fields, "am Hang geht es weiter");
        // Bewuchs
        for (int z = -3; z <= 3; z++) Set(f, -5, 0, z, BlockIds.TallGrass);
        line = f.Server.PastureForTest(device)!.Value;
        Assert.True(line.Grown == 7 && line.Volts < Rules.KiloVolts(33, 0, false), $"Gras zehrt ({line})");
        // leerer Akku: nur noch eine Schnur
        f.Server.SetBatteryForTest(device.Offset(1, 0, 0), 0);
        f.Run(4);
        Assert.True(!Modern.IsOn(f.Server.BlockForTest(device)) && f.Server.PastureForTest(device)!.Value.Volts == 0, "ohne Strom ruht es");
    });

    [Test]
    public static void TheSolarDeviceLivesOnItsOwn() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-20, -20));
        Ring(f, 3, Fence(WireKind.Strand));
        var device = f.Feet.Offset(0, 0, -2);
        Set(f, 0, 0, -2, Ids.SolarEnergizer);
        f.Run(2.5);
        Assert.True(Modern.IsOn(f.Server.BlockForTest(device)) && f.Server.PastureForTest(device)!.Value.Volts > 7, "es läuft gleich los");
        double before = f.Server.SolarChargeForTest(device, 0.5);
        f.Run(60);
        double noon = f.Server.SolarChargeForTest(device);
        Assert.True(noon > before, $"am Mittag lädt es ({before:0.000} → {noon:0.000})");
        f.Server.SetTimeOfDayForTest(23);
        f.Run(2);
        before = f.Server.SolarChargeForTest(device, 0.5);
        f.Run(60);
        double night = f.Server.SolarChargeForTest(device);
        Assert.True(night < before && Modern.IsOn(f.Server.BlockForTest(device)), $"nachts zehrt es ({before:0.000} → {night:0.000})");
        f.Server.SolarChargeForTest(device, 0);
        f.Run(3);
        Assert.True(!Modern.IsOn(f.Server.BlockForTest(device)), "leer bleibt es aus");
    });

    // ---------------- Tiere ----------------

    private static int Shove(BeastTests.Field f, int id, Vec3d to, double seconds, Func<bool>? done = null)
    {
        int turns = 0;
        f.Run(seconds, t =>
        {
            if (!f.Lives(id) || done?.Invoke() == true) return true;
            if (t % 0.5 == 0)
            {
                var at = f.Beast(id).At;
                f.Server.PanicForTest([(id, at - (to - at) * (1 / System.Math.Max(0.1, (to - at).Length)))]); // weg von hinten, also auf das Ziel zu
                turns++;
            }
            return false;
        });
        return turns;
    }

    /// <summary>Ein Schlag tut weh, tötet aber nie. Das Tier lernt, hält Abstand, auch ohne Strom, und vergisst es nach ein paar leeren Berührungen.</summary>
    [Test]
    public static void AnimalsLearnFromTheStrand() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-30, -30));
        var device = Ring(f, 4, Fence(WireKind.Strand), power: true);
        int cow = f.Put(EntityKind.Cattle, Livestock.Female, 0, 1, generation: 3);
        float whole = f.Beast(cow).Health;
        bool Out(int id) => System.Math.Max(System.Math.Abs(f.Beast(id).At.X - f.At(0, 0).X), System.Math.Abs(f.Beast(id).At.Z - f.At(0, 0).Z)) > 4.5;
        Shove(f, cow, f.At(8, 1), 20, () => f.Server.LessonForTest(cow) >= Rules.LessonPerShock);
        Assert.True(f.Server.LessonForTest(cow) >= Rules.LessonPerShock - 0.01 && f.Beast(cow).Health < whole && f.Beast(cow).Health > whole - 3, $"ein Schlag ({f.Beast(cow).Health:0.0} von {whole})");
        Assert.True(!Out(cow), "und sie ist noch drin");
        f.Server.LessonForTest(cow, 1);
        double near = 99;
        f.Run(90, _ => { var at = f.Beast(cow).At - f.At(0, 0); near = System.Math.Min(near, 3.5 - System.Math.Max(System.Math.Abs(at.X), System.Math.Abs(at.Z))); return false; });
        Assert.True(!Out(cow) && near > 0.5, $"sie hält Abstand ({near:0.00} Blöcke)");
        // Strom weg: Sie weiß es noch, aber wer sie nie gespürt hat, geht hindurch
        f.Server.SetBatteryForTest(device.Offset(1, 0, 0), 0);
        f.Run(4);
        int calf = f.Put(EntityKind.Pig, Livestock.Female, 0, 2, generation: 3);
        Shove(f, calf, f.At(9, 2), 12, () => Out(calf));
        Assert.True(Out(calf), "ohne Strom ist er nur eine Schnur");
        Shove(f, cow, f.At(9, 1), 12, () => Out(cow));
        Assert.True(!Out(cow) && f.Server.LessonForTest(cow) > 0.3, "die Kuh traut der Schnur noch nicht");
        f.Server.LessonForTest(cow, 0);
        Shove(f, cow, f.At(9, 1), 12, () => Out(cow));
        Assert.True(Out(cow), "hat sie es vergessen, geht sie hindurch");
    });

    /// <summary>In Panik stößt jedes Vieh an die Litze, bricht aber nicht aus, und niemand stirbt am Strom.</summary>
    [Test]
    public static void TheLiveStrandHoldsAPanickedHerdAndKillsNobody() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        Ring(f, 5, Fence(WireKind.Strand), power: true);
        var herd = new List<int>();
        foreach (var kind in new[] { EntityKind.Cattle, EntityKind.Sheep, EntityKind.Pig, EntityKind.Goat, EntityKind.Deer, EntityKind.Chicken })
            for (int n = 0; n < 2; n++) herd.Add(f.Put(kind, n == 0 ? Livestock.Female : Livestock.Male, n * 2 - 1, 0, generation: 3));
        var rng = new Random(5);
        bool escaped = false;
        f.Run(90, t =>
        {
            if (t % 1 != 0) return false;
            foreach (int id in herd) Assert.True(f.Lives(id), $"niemand stirbt daran ({t} s)");
            foreach (int id in herd)
            {
                var off = f.Beast(id).At - f.At(0, 0);
                escaped |= System.Math.Max(System.Math.Abs(off.X), System.Math.Abs(off.Z)) > 5.6;
            }
            f.Server.PanicForTest(herd.Select(id => (id, f.Beast(id).At + new Vec3d(rng.NextDouble() - 0.5, 0, rng.NextDouble() - 0.5))));
            return false;
        });
        Assert.True(!escaped, "keines kommt hinaus");
        Assert.True(herd.All(id => f.Beast(id).Health >= Rules.LeaveHealth) && herd.Count(id => f.Server.LessonForTest(id) > 0) >= 8, "und fast alle kennen den Schlag");
    });

    /// <summary>Wer durch welchen Draht kommt: Spanndraht hält Vieh und Bär, nicht Huhn und Wolf; Maschendraht hält alle; Litze lässt nur ganz kleine unten durch.</summary>
    [Test]
    public static void EachWireHoldsWhatItShould() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        foreach (var (wire, kind, through) in new[]
                 {
                     (WireKind.Plain, EntityKind.Cattle, false), (WireKind.Plain, EntityKind.Sheep, false), (WireKind.Plain, EntityKind.Bear, false), (WireKind.Plain, EntityKind.Mudwalker, false),
                     (WireKind.Plain, EntityKind.Chicken, true), (WireKind.Plain, EntityKind.Wolf, true), (WireKind.Plain, EntityKind.Hare, true), (WireKind.Mesh, EntityKind.Chicken, false),
                     (WireKind.Mesh, EntityKind.Wolf, false), (WireKind.Mesh, EntityKind.Hare, false), (WireKind.Barbed, EntityKind.Cattle, false), (WireKind.Barbed, EntityKind.Hare, true),
                     (WireKind.Strand, EntityKind.Hare, true), (WireKind.Strand, EntityKind.Cattle, false), (WireKind.Strand, EntityKind.Wolf, false), (WireKind.Strand, EntityKind.Mudwalker, false),
                 })
        {
            f.Server.FillForTest(f.Feet.Offset(-6, 0, -6), f.Feet.Offset(6, 1, 6), BlockIds.Air);
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 40);
            Ring(f, 3, Fence(wire), power: wire == WireKind.Strand);
            f.Server.PastureRollForTest = 0.9; // keiner zwängt sich durch den Stacheldraht
            int id = f.Put(kind, Livestock.Female, 0, 1, generation: 3);
            bool Out() => !f.Lives(id) || (f.Beast(id).At - f.At(0, 0)) is var d && System.Math.Max(System.Math.Abs(d.X), System.Math.Abs(d.Z)) > 3.6;
            Shove(f, id, f.At(9, 1), 10, Out);
            Assert.True(f.Lives(id) && Out() == through, $"{kind} am Zaun {wire}: {(through ? "kommt hindurch" : "bleibt drin")} ({f.Beast(id).At - f.At(0, 0)})");
        }
        f.Server.PastureRollForTest = null;
    });

    /// <summary>Vor dem Stacheldraht lässt das Raubtier ab; fällt der Wurf so, zwängt es sich hindurch. Der Schlag der Litze vertreibt es auch.</summary>
    [Test]
    public static void BarbsAndStrandKeepHuntersOff() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        foreach (bool barbed in new[] { true, false })
        {
            f.Server.FillForTest(f.Feet.Offset(-6, 0, -6), f.Feet.Offset(6, 1, 6), BlockIds.Air);
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 60);
            Ring(f, 4, Fence(barbed ? WireKind.Barbed : WireKind.Strand), power: !barbed);
            f.Server.PastureRollForTest = 0.9;
            int sheep = f.Put(EntityKind.Sheep, Livestock.Female, 0, 1, generation: 3);
            int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 14, 0, fed: 0.05);
            float whole = f.Beast(wolf).Health;
            f.Run(90);
            Assert.True(f.Lives(sheep), $"{(barbed ? "Stacheldraht" : "Litze")}: das Schaf lebt");
            Assert.True((barbed ? f.Beast(wolf).Health < whole : f.Server.LessonForTest(wolf) > 0) && f.Beast(wolf).Health >= Rules.LeaveHealth, $"{(barbed ? "Stacheldraht" : "Litze")}: der Wolf hat es versucht ({f.Beast(wolf).Health:0.0} von {whole:0.0})");
        }
        // Gegenprobe: Er zwängt sich durch den Stacheldraht
        f.Server.FillForTest(f.Feet.Offset(-6, 0, -6), f.Feet.Offset(6, 1, 6), BlockIds.Air);
        f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 60);
        Ring(f, 4, Fence(WireKind.Barbed));
        f.Server.PastureRollForTest = 0;
        int prey = f.Put(EntityKind.Sheep, Livestock.Female, 0, 1, generation: 3);
        f.Put(EntityKind.Wolf, Livestock.Male, 14, 0, fed: 0.05);
        f.Run(120, _ => !f.Lives(prey));
        Assert.True(!f.Lives(prey), "zwängt er sich hindurch, reißt er das Schaf");
    });

    // ---------------- Menschen, Rechte, Spielstand ----------------

    [Test]
    public static void PeopleGetAShortFright() => BeastTests.Run(f =>
    {
        var device = Ring(f, 4, Fence(WireKind.Strand), power: true);
        float whole = f.Server.HealthForTest("Anna");
        f.Walk(f.At(0, 2));
        f.Run(3);
        Assert.Equal(whole, f.Server.HealthForTest("Anna"), "daneben geschieht nichts");
        f.Walk(f.At(0, 3.58)); // an der Litze
        f.Run(4);
        float after = f.Server.HealthForTest("Anna");
        Assert.True(after < whole && after >= whole - Rules.PlayerDamage - 0.01f, $"ein halber Punkt, und nur einmal ({whole} → {after})");
        f.Server.SetHealthForTest("Anna", 0.5f);
        f.Walk(f.At(0, 1));
        f.Run(2);
        f.Walk(f.At(0, 3.58));
        f.Run(2);
        Assert.True(f.Server.HealthForTest("Anna") >= 0.5f, "er nimmt nie das letzte Leben");
        f.Heal();
        f.Server.SetBatteryForTest(device.Offset(1, 0, 0), 0);
        f.Run(4);
        f.Walk(f.At(0, 1));
        f.Run(2);
        whole = f.Server.HealthForTest("Anna");
        f.Walk(f.At(0, 3.58));
        f.Run(2);
        Assert.Equal(whole, f.Server.HealthForTest("Anna"), "ohne Strom ist es eine Schnur");
        Ring(f, 4, Fence(WireKind.Barbed));
        f.Walk(f.At(1.5, 1));
        f.Run(2);
        f.Walk(f.At(1.5, 3.62));
        f.Run(4);
        after = f.Server.HealthForTest("Anna");
        Assert.True(after < whole && after >= whole - Rules.PlayerDamage - 0.01f, $"Stacheldraht kratzt einmal ({whole} → {after})");
    });

    [Test]
    public static void SwitchSignAndLandRights() => HuntTests.Run(f =>
    {
        var device = f.Feet.Offset(2, 0, 2);
        var fence = f.Feet.Offset(3, 0, 2);
        ushort strand = Fence(WireKind.Strand);
        f.Server.SetBlocks((device, Ids.SolarEnergizer), (fence, strand));
        Assert.Eventually(() => Modern.IsOn(f.A.World.GetBlock(device)), f.Pump, "es tickt");
        bool Said(string part) => f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains(part));
        f.A.UseBlock(device);
        Assert.Eventually(() => Said("kV. Länge der Litze: 1, davon zugewachsen: 0. Akku"), f.Pump, "es zeigt die Spannung");
        f.A.UseBlock(device, sneak: true);
        Assert.Eventually(() => Said("ausgeschaltet") && !Modern.IsOn(f.A.World.GetBlock(device)), f.Pump, "aus");
        f.Wait(1.5);
        Assert.True(!Modern.IsOn(f.A.World.GetBlock(device)), "und bleibt aus");
        f.A.UseBlock(device, sneak: true);
        Assert.Eventually(() => Modern.IsOn(f.A.World.GetBlock(device)), f.Pump, "und wieder an");
        f.Give(0, Ids.Sign, 2);
        f.A.SelectSlot(0);
        f.A.UseBlock(fence);
        Assert.Eventually(() => f.A.World.GetBlock(fence) == Ids.WithSign(strand, true) && f.Count(Ids.Sign) == 1, f.Pump, "das Schild hängt");
        // auf fremdem Land schaltet und hängt niemand
        f.Server.SetBlocks((fence, strand));
        ProtectionTests.ClaimBox(f);
        using var bert = GameClient.Connect("127.0.0.1", f.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Both() { f.Pump(); bert.Poll(_ => { }); }
        Assert.Eventually(() => f.Server.PositionForTest("Bert") is not null && bert.World.HasChunk(f.Feet.Chunk), Both, "Bert ist da");
        f.Server.SetSlotForTest("Bert", 0, new ItemStack(Ids.Sign, 1));
        Assert.Eventually(() => bert.Inventory[0].Id == Ids.Sign, Both, "Schild in der Hand");
        bert.SelectSlot(0);
        bert.UseBlock(fence);
        bert.UseBlock(device, sneak: true);
        var until = DateTime.UtcNow.AddSeconds(1.5);
        while (DateTime.UtcNow < until) { Both(); Thread.Sleep(10); }
        Assert.True(f.Server.BlockForTest(fence) == strand && Modern.IsOn(f.Server.BlockForTest(device)), "Bert ändert hier nichts");
    });

    [Test]
    public static void LessonAndChargeSurviveSaving()
    {
        var kept = System.Text.Json.JsonSerializer.Deserialize<SavedAnimal>(System.Text.Json.JsonSerializer.Serialize(new SavedAnimal { Kind = 5, Fright = 0.75 }))!;
        Assert.True(kept.Fright == 0.75 && System.Text.Json.JsonSerializer.Deserialize<SavedAnimal>("""{"Kind":4,"X":1}""")!.Fright is null, "ältere Spielstände haben es nicht");
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new EstateTests.Game(dir))
            {
                at = g.At.Offset(3, 1, 3);
                g.Build((at.Offset(1, 0, 0), Fence(WireKind.Strand)), (at, Ids.SolarEnergizer));
                g.Stand(at.Offset(-1, 0, 0));
                g.Anna.UseBlock(at, sneak: true);
                Assert.True(g.Within(200, () => !Modern.IsOn(g.Server.BlockForTest(at))), "ausgeschaltet");
                g.Server.SolarChargeForTest(at, 0.77);
            }
            using var again = new EstateTests.Game(dir);
            Assert.True(again.Within(400, () => again.Anna.World.HasChunk(at.Chunk)), "geladen");
            again.Ticks(40);
            Assert.True(again.Server.SolarChargeForTest(at) is > 0.6 and < 0.9 && !Modern.IsOn(again.Server.BlockForTest(at)), $"Ladung {again.Server.SolarChargeForTest(at):0.00} und Schalter bleiben");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
